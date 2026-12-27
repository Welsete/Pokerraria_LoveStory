using Pokerraria.Content.Dusts;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.Scenes;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Battling.BattlePackets;
using Pokerraria.Core.Battling.BattlePackets.Messages;
using Pokerraria.Core.Loaders;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Base class for NPC trainers (such as Gym Leaders) that the player can challenge to a turn-based battle.
/// </summary>
public abstract partial class TrainerNPC : ModNPC, IBattleProvider
{
    /// <summary>
    ///     How far (in pixels) a player has to be for the trainer to count as left alone. 100 tiles.
    /// </summary>
    private const float LonelyDistance = 100 * 16f;

    /// <summary>
    ///     How long (in ticks) a trainer stays with nobody around before leaving.
    /// </summary>
    private const int LonelyTime = 60 * 60;

    /// <summary>
    ///     The team used in the current battle. Built fresh (at full HP) for every battle.
    /// </summary>
    private PokemonData[] _team = [];

    /// <summary>
    ///     Counts up while no player is nearby. Only used on the server (or in singleplayer).
    /// </summary>
    private int _lonelyTimer;

    /// <summary>
    ///     Counts down after a battle ends; the trainer leaves when it reaches zero. -1 when not counting.
    /// </summary>
    private int _leaveTimer = -1;

    /// <summary>
    ///     Set on the winner's client when they beat this trainer, so the end of the battle isn't treated as a loss.
    /// </summary>
    private bool _defeatedByLocalPlayer;

    /// <summary>
    ///     The species and level of each Pokémon this trainer battles with, in order (up to 6).
    /// </summary>
    protected abstract (ushort ID, byte Level)[] TeamSpec { get; }

    /// <summary>
    ///     Hand-picked moves for some of the team, by species, instead of the last ones they learned by level.
    /// </summary>
    protected virtual Dictionary<ushort, MoveID[]> TeamMoves => null;

    /// <summary>
    ///     The moves of one of the team (see <see cref="TeamMoves" />), or null for the last ones it learned by level.
    /// </summary>
    protected virtual MoveID[] MovesOf(ushort id, byte level) => TeamMoves?.GetValueOrDefault(id);

    /// <summary>
    ///     Whether this trainer battles at its best: it almost always picks the move that looks strongest (see
    ///     <see cref="BattleAI" />). Gym Leaders do.
    /// </summary>
    public virtual bool SharpAI => false;

    /// <summary>
    ///     The music of a battle against this trainer, at the point the battle is in (or as it starts, with none).
    /// </summary>
    internal virtual BattleTrack ThemeFor(BattleField field) => BattleTrack.BattleTrainer;

    /// <summary>
    ///     What plays when the player wins.
    /// </summary>
    internal virtual BattleTrack Fanfare => BattleTrack.Victory;

    /// <summary>
    ///     The item given to the player the first time they defeat this trainer, or 0 for none.
    /// </summary>
    protected virtual int RewardItemType => 0;

    /// <summary>
    ///     Extra items given together with <see cref="RewardItemType" /> the first time the player wins.
    /// </summary>
    protected virtual IEnumerable<(int Type, int Stack)> FirstWinRewards(Player player) => [];

    /// <summary>
    ///     The vanilla town NPC this trainer borrows its look (texture and animation) from.
    /// </summary>
    protected virtual int LookAlike => NPCID.Guide;

    /// <summary>
    ///     The range each IV of this trainer's Pokémon is rolled in. Stronger trainers have better trained Pokémon.
    /// </summary>
    protected virtual (int Min, int Max) IVRange => (10, 31);

    /// <summary>
    ///     How long (in ticks) the trainer sticks around after a battle ends before leaving.
    /// </summary>
    protected virtual int LeaveDelayAfterBattle => 30 * 60;

    /// <summary>
    ///     A texture of this trainer's own, used instead of <see cref="LookAlike" />. Either a single standing frame
    ///     or a vertical sheet of <see cref="CustomFrameCount" /> frames (see <see cref="CustomFrameCount" />).
    /// </summary>
    protected virtual string CustomTexture => null;

    /// <summary>
    ///     How many frames <see cref="CustomTexture" /> has, stacked vertically. Frame 0 is the standing (idle)
    ///     frame; when there is more than one, all of them together are the walk cycle.
    /// </summary>
    protected virtual int CustomFrameCount => 1;

    /// <summary>
    ///     The frames of <see cref="CustomTexture" /> that make up the walk cycle: the first one and how many. By
    ///     default the whole sheet, standing frame included.
    /// </summary>
    protected virtual (int First, int Count) CustomWalkFrames => (0, CustomFrameCount);

    /// <summary>
    ///     The frame of <see cref="CustomTexture" /> shown for a moment when this trainer sends out a Pokémon, or -1.
    /// </summary>
    protected virtual int CustomThrowFrame => -1;

    /// <summary>
    ///     The frame of <see cref="CustomTexture" /> shown for a few seconds after this trainer wins a battle, or -1.
    /// </summary>
    protected virtual int CustomVictoryFrame => -1;

    private const int ThrowPoseTicks = 30;
    private const int VictoryPoseTicks = 4 * 60;

    /// <summary>
    ///     Whether <see cref="CustomTexture" /> is drawn facing right (vanilla sprites face left).
    /// </summary>
    protected virtual bool CustomTextureFacesRight => false;

    /// <summary>
    ///     Whether its texture, vanilla or its own, is drawn facing right.
    /// </summary>
    internal bool PictureFacesRight => CustomTexture != null && CustomTextureFacesRight;

    /// <summary>
    ///     The whole-number scale <see cref="CustomTexture" /> is drawn at, so pixel art stays crisp.
    /// </summary>
    protected virtual int CustomTextureScale => 1;

    /// <summary>
    ///     How far (in tiles) the trainer strolls left and right of where it appeared while nobody is talking to or
    ///     battling it. 0 keeps it standing still.
    /// </summary>
    protected virtual int WanderRange => 0;

    /// <summary>
    ///     Walking speed (in pixels per tick) while strolling around.
    /// </summary>
    protected virtual float WanderSpeed => 0.75f;

    /// <summary>
    ///     How many pixels the trainer moves for each frame of the walk cycle, so the feet keep up with the ground.
    /// </summary>
    protected virtual double WalkPixelsPerFrame => 5.0;

    /// <summary>
    ///     The frames of the walk cycle in the order they're shown, when it isn't simply <see cref="CustomWalkFrames" />
    ///     in a row (for example a stride, the legs passing, the other stride, the legs passing again).
    /// </summary>
    protected virtual int[] CustomWalkSequence => null;

    /// <summary>
    ///     A player closer than this (in pixels) makes a strolling trainer stop and look at them, so it's easy to talk
    ///     to. 6 tiles.
    /// </summary>
    private const float GreetDistance = 6 * 16f;

    // Wandering state, kept in NPC.ai so it is synced to every client:
    // ai[0] = ticks left standing before the next stroll (server only), ai[1] = X it is walking to (0 = standing),
    // ai[2] = X of its home spot (where it appeared)
    private ref float WanderWait => ref NPC.ai[0];
    private ref float WanderTargetX => ref NPC.ai[1];
    private protected ref float HomeX => ref NPC.ai[2];

    public override string Texture => CustomTexture ?? $"Terraria/Images/NPC_{LookAlike}";

    /// <summary>
    ///     How far (in pixels) in front of the trainer its Pokémon stands during a battle.
    /// </summary>
    private const float PokemonDistance = 44f;

    /// <summary>
    ///     The middle of the floor this trainer's battles are fought on, in the world, or null to fight right where they
    ///     stand (see <see cref="BattleGround" />).
    /// </summary>
    internal virtual Vector2? Stage => null;

    /// <summary>
    ///     How long (in ticks) a Pokémon takes to come out of its Poké Ball.
    /// </summary>
    private const int SendOutTicks = 18;

    // The battle Pokémon drawn next to the trainer (visual only, on every client): which one is out and since when
    private int _shownSlot = -1;
    private ushort _shownSpecies;
    private uint _sendOutStart;

    /// <summary>
    ///     It already took its Pokémon back, in a scene: nobody stands next to it until the battle is over.
    /// </summary>
    internal bool TookBack { get; set; }

    private uint _victoryUntil;

    /// <summary>
    ///     Whether the player is allowed to challenge this trainer, e.g. only after a certain boss is defeated.
    /// </summary>
    public virtual bool CanChallenge(Player player) => true;

    protected string Dialogue(string key) => Language.GetTextValue(this.GetLocalizationKey("Dialogue." + key));

    /// <summary>
    ///     The highest level in this trainer's team, used for the prize money.
    /// </summary>
    public int HighestLevel => TeamSpec.Length == 0 ? 1 : TeamSpec.Max(s => s.Level);

    /// <summary>
    ///     How much of the sprite, from the top, is the face shown over the talk balloons. More for whoever wears a tall hat.
    /// </summary>
    internal virtual float FacePart => 0.52f;

    /// <summary>
    ///     The color that goes with this trainer: that of the type of its last Pokémon.
    /// </summary>
    internal Color SignatureColor
        => TeamSpec.Length > 0 && Pokerraria.DatabaseV2.GetPokemon(TeamSpec[^1].ID) is { } schema ? schema.Types[0].GetColor() : BattlePaint.Lilac;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = CustomTexture == null ? Main.npcFrameCount[LookAlike] : CustomFrameCount;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = 18;
        NPC.height = 40;
        NPC.aiStyle = -1; // Stand still
        NPC.lifeMax = 250;
        NPC.friendly = true;
        NPC.dontTakeDamage = true;
        NPC.knockBackResist = 0f;
        NPC.HitSound = SoundID.NPCHit1;
        AnimationType = CustomTexture == null ? LookAlike : -1;

        BattleClient = new BattleClient(this);
    }

    // Vanilla despawning is replaced by the timers in AI
    public override bool CheckActive() => false;

    public override void AI()
    {
        var inBattle = BattleClient?.Foe != null;
        if (!Main.dedServ)
            UpdateBattlePokemon();
        var talkedTo = IsBeingTalkedTo();
        var server = Main.netMode != NetmodeID.MultiplayerClient;

        if (server && HomeX == 0f)
        {
            HomeX = NPC.Center.X;
            NPC.netUpdate = true;
        }

        var closest = Player.FindClosest(NPC.position, NPC.width, NPC.height);
        var closestPlayer = Main.player[closest];
        var greeting = closestPlayer.active && !closestPlayer.dead &&
                       closestPlayer.DistanceSQ(NPC.Center) < GreetDistance * GreetDistance;

        // Stroll around only while nobody needs the trainer
        if (WanderRange > 0 && !inBattle && !talkedTo && !greeting)
            Wander(server);
        else
        {
            NPC.velocity.X = 0f;
            if (server && WanderTargetX != 0f)
            {
                WanderTargetX = 0f;
                WanderWait = Main.rand.Next(60, 180);
                NPC.netUpdate = true;
            }
        }

        // Face the closest player while standing and waiting for a challenger
        if (!inBattle && WanderTargetX == 0f && closestPlayer.active)
            NPC.spriteDirection = NPC.direction = closestPlayer.Center.X > NPC.Center.X ? 1 : -1;

        // Only the server (or singleplayer) decides when the trainer leaves
        if (!server)
            return;

        if (inBattle || talkedTo)
        {
            _lonelyTimer = 0;
            _leaveTimer = -1;
            return;
        }

        var playerNearby = Main.player.Any(p =>
            p.active && !p.dead && p.DistanceSQ(NPC.Center) < LonelyDistance * LonelyDistance);
        _lonelyTimer = playerNearby ? 0 : _lonelyTimer + 1;

        if (_leaveTimer > 0)
            _leaveTimer--;

        if (_lonelyTimer >= LonelyTime || _leaveTimer == 0)
            Leave();
    }

    /// <summary>
    ///     Walks towards <see cref="WanderTargetX" />, or stands for a while and then picks a new spot near home.
    ///     Only the server (or singleplayer) picks spots; clients just follow the synced target.
    /// </summary>
    private void Wander(bool server)
    {
        if (WanderTargetX == 0f)
        {
            NPC.velocity.X = 0f;
            if (!server || --WanderWait > 0)
                return;

            // Pick a spot at least 2 tiles away, inside the home range
            var range = WanderRange * 16f;
            var target = HomeX + Main.rand.NextFloat(-range, range);
            if (Math.Abs(target - NPC.Center.X) < 32f)
                target = HomeX + (NPC.Center.X > HomeX ? -1 : 1) * Main.rand.NextFloat(range * 0.5f, range);
            WanderTargetX = target;
            NPC.netUpdate = true;
            return;
        }

        var dx = WanderTargetX - NPC.Center.X;
        var dir = dx > 0 ? 1 : -1;
        NPC.spriteDirection = NPC.direction = dir;

        // Stop when there, when bumping into a wall, or right before a ledge
        if (Math.Abs(dx) < 4f || NPC.collideX || (NPC.velocity.Y == 0f && !GroundAhead(dir)))
        {
            NPC.velocity.X = 0f;
            if (server)
            {
                WanderTargetX = 0f;
                WanderWait = Main.rand.Next(120, 360);
                NPC.netUpdate = true;
            }

            return;
        }

        // Whoever ended up far from their place doesn't stroll back to it
        NPC.velocity.X = dir * (Math.Abs(NPC.Center.X - HomeX) > (WanderRange + 6) * 16f ? Math.Max(WanderSpeed, 1.8f) : WanderSpeed);
        Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed,
            ref NPC.gfxOffY);
    }

    /// <summary>
    ///     Whether there is something to stand on just in front of the trainer's feet.
    /// </summary>
    private protected bool GroundAhead(int dir)
    {
        var x = (int)((NPC.Center.X + dir * (NPC.width / 2f + 6f)) / 16f);
        var feetY = (int)((NPC.Bottom.Y + 2f) / 16f);
        for (var y = feetY; y <= feetY + 1; y++)
        {
            if (!WorldGen.InWorld(x, y))
                return false;
            var tile = Main.tile[x, y];
            if (tile.HasTile && !tile.IsActuated && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                return true;
        }

        return false;
    }

    public override void FindFrame(int frameHeight)
    {
        if (CustomTexture == null || CustomFrameCount <= 1)
            return;

        // Throwing the ball when a Pokémon comes out (or holding it out for one to come back), then the victory pose after
        // beating the challenger
        if (CustomThrowFrame >= 0 && (_sendOutStart > 0 && Main.GameUpdateCount - _sendOutStart < ThrowPoseTicks || HoldsOutBall))
        {
            NPC.frame.Y = CustomThrowFrame * frameHeight;
            return;
        }

        if (CustomVictoryFrame >= 0 && Main.GameUpdateCount < _victoryUntil)
        {
            NPC.frame.Y = CustomVictoryFrame * frameHeight;
            return;
        }

        // Frame 0 while standing, the walk cycle while moving
        if (NPC.velocity.X == 0f || NPC.velocity.Y != 0f)
        {
            NPC.frameCounter = 0;
            NPC.frame.Y = 0;
            return;
        }

        NPC.frameCounter += Math.Abs(NPC.velocity.X);
        var step = (int)(NPC.frameCounter / WalkPixelsPerFrame);
        int frame;
        if (CustomWalkSequence is { Length: > 0 } sequence)
            frame = sequence[step % sequence.Length];
        else
        {
            var (first, count) = CustomWalkFrames;
            frame = first + step % Math.Max(1, count);
        }
        NPC.frame.Y = frame * frameHeight;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (CustomTexture == null)
            return true;

        // Drawn by hand to flip right-facing art and keep the feet exactly on the ground at any scale
        var texture = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        var frameHeight = texture.Height / Math.Max(1, Main.npcFrameCount[Type]);
        var source = new Rectangle(0, NPC.frame.Y, texture.Width, frameHeight);
        var facingRight = NPC.spriteDirection == 1;
        var effects = facingRight == CustomTextureFacesRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        var feet = NPC.Bottom - screenPos + new Vector2(0f, NPC.gfxOffY);
        spriteBatch.Draw(texture, feet.Floor(), source, NPC.GetAlpha(drawColor), 0f,
            new Vector2(texture.Width / 2f, frameHeight), CustomTextureScale, effects, 0f);
        return false;
    }

    #region Battle Pokémon (visual only)

    /// <summary>
    ///     The Pokémon this trainer has out in the current battle, or null outside battle. It is only drawn next to the
    ///     trainer (there is no entity), so it can't be hit, caught or pushed around, and every client shows it the
    ///     same way from the battle it already mirrors.
    /// </summary>
    private PokemonData ActiveBattlePokemon(out int slot)
    {
        slot = -1;
        if (Main.dedServ || BattleClient?.Foe == null)
            return null;

        if (BattleClient.Battle?.A != null && BattleClient.Battle.B != null && BattleClient.Side is { } side)
        {
            // While a turn is being shown, the Pokémon it sends out only comes out at its moment
            var field = BattleClient.Battle;
            if (BattlePlayback.TryGetShownActive(field, field.A == side ? 1 : 2, out var shown))
            {
                for (var i = 0; i < side.Team.Length; i++)
                {
                    if (side.Team[i].Data != shown)
                        continue;
                    slot = i;
                    return shown;
                }
            }

            ref var active = ref side.ActivePokemon;
            if (active.Data != null)
            {
                slot = active.Slot;
                return active.Data;
            }
        }

        // Not mirroring this battle (e.g. someone else's): show the lead
        var team = _team;
        if (team.Length == 0 || team[0] == null)
            return null;
        slot = 0;
        return team[0];
    }

    /// <summary>
    ///     Where the feet of this trainer's battle Pokémon are (world coordinates), on the ground in front of it.
    /// </summary>
    internal Vector2 BattlePokemonFeet
    {
        get
        {
            if (BattleGround.PlaceOf(this) is { } place)
                return place;
            var x = NPC.Center.X + NPC.direction * PokemonDistance;
            var feetY = NPC.Bottom.Y;
            var tileX = (int)(x / 16f);
            var feetTile = (int)((feetY - 1f) / 16f) + 1;
            for (var y = feetTile - 2; y <= feetTile + 3; y++)
            {
                if (!WorldGen.InWorld(tileX, y, 1) || !IsGround(tileX, y) || IsGround(tileX, y - 1))
                    continue;
                return new Vector2(x, y * 16f);
            }

            return new Vector2(x, feetY);
        }
    }

    private static bool IsGround(int x, int y)
    {
        var tile = Main.tile[x, y];
        return tile.HasTile && !tile.IsActuated && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
    }

    /// <summary>
    ///     The Pokémon this trainer has out in a battle, or null.
    /// </summary>
    internal PokemonData BattlePokemon => ActiveBattlePokemon(out _);

    /// <summary>
    ///     The middle of this trainer's battle Pokémon (world coordinates), or null when it has none out. Used to aim
    ///     moves at it and to place the challenger's Pokémon in front of it.
    /// </summary>
    public Vector2? BattlePokemonCenter
        => ActiveBattlePokemon(out _) == null ? null : BattlePokemonFeet - new Vector2(0f, 20f);

    /// <summary>
    ///     Notices when a new Pokémon comes out (start of the battle or a switch) to play its send-out effect.
    /// </summary>
    private void UpdateBattlePokemon()
    {
        var data = ActiveBattlePokemon(out var slot);
        if (data == null)
        {
            _shownSlot = -1;
            _shownSpecies = 0;
            return;
        }

        if (slot == _shownSlot && data.ID == _shownSpecies)
        {
            UpdateRecall(data);
            return;
        }

        // A scene is already telling how it comes in
        if (Cinema.GymScenes.Playing && BattleClient?.Foe == TerramonPlayer.LocalPlayer)
        {
            (_shownSlot, _shownSpecies, _sendOutStart) = (slot, data.ID, 0);
            return;
        }

        // The last one it has left comes out with a few words
        if (_shownSlot >= 0 && BattleClient?.Foe is TerramonPlayer { Player: var rival } && rival.whoAmI == Main.myPlayer && _team.Length > 1 && _team.Count(mon => mon is { HP: > 0 }) == 1)
            Talk.Bark(NPC, "LastPokemon", true, data.DisplayName);

        _shownSlot = slot;
        _shownSpecies = data.ID;
        _sendOutStart = Main.GameUpdateCount;

        // A puff of smoke where the ball opens, and its cry
        var feet = BattlePokemonFeet;
        var dust = ModContent.DustType<SummonCloud>();
        for (var i = 0; i < 8; i++)
        {
            var angle = MathHelper.TwoPi * i / 8f;
            Dust.NewDust(feet - new Vector2(12f, 28f), 24, 24, dust, MathF.Cos(angle), MathF.Sin(angle) - 0.5f);
        }

        SoundEngine.PlaySound(TerramonSoundID.PkmnRecall, feet);
        if (BattlePlayback.ShownHP(data) > 0)
            SoundEngine.PlaySound(data.GetCry(), feet);
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        var data = ActiveBattlePokemon(out _);
        var schema = data?.Schema;
        if (schema == null || TookBack)
            return;

        var feet = BattlePokemonFeet;
        var hovering = BattleGround.Hovers(data.ID);
        if (hovering)
            feet.Y -= BattleGround.Height;

        var light = BattleStage.Lit(this, Lighting.GetColor((int)(feet.X / 16f), (int)((feet.Y - 8f) / 16f)));
        // The HP and status of the turn being shown (see BattlePlayback)
        var status = BattlePlayback.ShownStatus(data);
        var color = StatusVisuals.Tint(status, light);
        var fainted = BattlePlayback.ShownHP(data) == 0;
        var recall = fainted ? RecallAge(data) : -1;
        if (recall >= RecallTicks)
            return;
        if (fainted)
            color = color.MultiplyRGB(new Color(150, 150, 170));

        // Coming out of the ball: grows from a small white shape
        var sendOut = Math.Clamp((Main.GameUpdateCount - _sendOutStart) / (float)SendOutTicks, 0f, 1f);
        var grow = MathHelper.Lerp(0.15f, 1f, 1f - (1f - sendOut) * (1f - sendOut)) * (data.Stout?.Size ?? 1f);
        color = Color.Lerp(Color.White, color, sendOut);

        // Going back to it: all red, smaller and smaller along the light
        var red = MathHelper.Clamp((recall - Lies - Reaches * 0.6f) / 6f, 0f, 1f);
        if (red > 0f)
        {
            var gone = MathHelper.Clamp((recall - Lies - Reaches) / (float)Brought, 0f, 1f);
            gone *= gone;
            color = Color.Lerp(color, new Color(255, 70, 80), red);
            grow *= MathHelper.Lerp(1f, 0.06f, gone);
            feet = Vector2.Lerp(feet, Hand, gone);
        }

        // Running up to the other one, and back
        feet += BattleLunge.OffsetOf(this);

        var effects = NPC.direction == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        var position = (feet - screenPos).Floor();
        var height = 40f;
        var set = PokemonAnimations.Get(schema.Identifier, data);
        if (set != null)
        {
            PokemonAnimations.GetFrame(set, this, data.IsShiny, false, false, true,
                status == NonVolatileStatus.Slp, fainted, out var texture, out var source, out var origin,
                hovering);
            for (var layer = 0; layer <= (red > 0f ? 2 : 0); layer++)
                spriteBatch.Draw(texture, position, source, layer == 0 ? color : new Color(255, 60, 70, 0) * red, 0f, origin, set.WorldScale * grow, effects, 0f);
            height = source.Height * set.WorldScale * (data.Stout?.Size ?? 1f) * 0.6f;
        }
        else if (PokemonAnimations.TryGetSheetFrame(data.ID, data.IsShiny, out var sheet, out var frame))
        {
            for (var layer = 0; layer <= (red > 0f ? 2 : 0); layer++)
                spriteBatch.Draw(sheet, position, frame, layer == 0 ? color : new Color(255, 60, 70, 0) * red, 0f, new Vector2(frame.Width / 2f, frame.Height), grow, effects, 0f);
            height = frame.Height;
        }

        if (recall >= Lies)
        {
            DrawRecall(spriteBatch, screenPos, feet - new Vector2(0f, height * 0.5f * grow), recall);
            return;
        }

        if (sendOut < 1f)
            return;
        if (fainted)
            StatusVisuals.DrawDizzyStars(spriteBatch, feet - new Vector2(0f, height * 0.6f), screenPos, NPC.whoAmI);
        else if (status == NonVolatileStatus.Slp && !BattleMood.Shows(this))
            StatusVisuals.DrawSleepZ(spriteBatch, feet - new Vector2(0f, height), screenPos, NPC.whoAmI);
    }

    #endregion

    private bool IsBeingTalkedTo()
    {
        foreach (var player in Main.ActivePlayers)
        {
            if (player.talkNPC == NPC.whoAmI)
                return true;
        }

        return false;
    }

    /// <summary>
    ///     Removes the trainer from the world. Called on the server (or in singleplayer).
    /// </summary>
    private void Leave()
    {
        NPC.active = false;
        NPC.life = 0;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
    }

    public override bool CanChat() => true;

    private protected void TryStartBattle(Player player)
    {
        var modPlayer = player.Pokerraria();

        if (!CanChallenge(player))
        {
            Main.npcChatText = Dialogue("Locked");
            return;
        }

        if (!modPlayer.HasChosenStarter)
        {
            Main.npcChatText = Language.GetTextValue("Mods.Pokerraria.Misc.RequireStarter");
            return;
        }

        if (modPlayer.GetActivePokemon() == null)
        {
            Main.npcChatText = Language.GetTextValue("Mods.Pokerraria.Misc.NoActivePokemon");
            return;
        }

        if (BattleClient.Foe != null)
        {
            Main.npcChatText = Language.GetTextValue("Mods.Pokerraria.NPCs.Trainers.Busy", DisplayName.Value);
            return;
        }

        if (modPlayer.BattleClient is null || modPlayer.BattleClient.Foe != null)
            return;

        // Close the chat window before the battle starts
        player.SetTalkNPC(-1);
        Main.npcChatText = string.Empty;

        SoundEngine.PlaySound(in SoundID.MenuTick);
        Introduce(player, () =>
        {
            if (NPC.active && !player.dead && BattleClient.Foe == null && modPlayer.BattleClient is { Foe: null } && modPlayer.GetActivePokemon() != null)
                modPlayer.StartBattle(this);
        });
    }

    /// <summary>
    ///     What happens between accepting the challenge and the battle, on the challenger's client. It has to run
    ///     <paramref name="fight" /> at the end.
    /// </summary>
    protected virtual void Introduce(Player player, Action fight) => fight();

    /// <summary>
    ///     Which of their lines (<c>Dialogue.*</c>) they say the first time someone beats them in a world.
    /// </summary>
    protected virtual string DefeatedLine => "Defeated";

    /// <summary>
    ///     Called on the winning player's client after they defeat this trainer.
    /// </summary>
    public void OnDefeatedBy(TerramonPlayer winner)
    {
        var player = winner.Player;

        // Rewards are only handed out by the winner's own game, so nothing is duplicated in multiplayer
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return;

        _defeatedByLocalPlayer = true;

        // The first time in each world counts: whoever they are there never saw the player before
        var gyms = player.GetModPlayer<GymPlayer>();
        var firstWin = gyms.Badges.Add(Name) | gyms.WinHere(Name);
        var source = player.GetSource_GiftOrReward();

        if (firstWin)
        {
            var line = Dialogue(DefeatedLine);
            Main.NewText($"{DisplayName.Value}: {line}", Color.Gold);
            Talk.Say(NPC, line, true, 60 * 6);
            if (RewardItemType > 0)
                player.QuickSpawnItem(source, RewardItemType);
            foreach (var (type, stack) in FirstWinRewards(player))
            {
                if (type > 0 && stack > 0)
                    player.QuickSpawnItem(source, type, stack);
            }
        }

        // Prize money for every win, doubled the first time
        long money = (long)HighestLevel * HighestLevel * 20;
        if (firstWin)
            money *= 2;
        League.GiveMoney(player, money);
        Main.NewText(Language.GetTextValue("Mods.Pokerraria.NPCs.Trainers.PrizeMoney", League.FormatMoney(money)),
            Color.LightGoldenrodYellow);

        OnWin(player, firstWin);
    }

    /// <summary>
    ///     Called on the local player's client after they beat this trainer (after the rewards were given).
    /// </summary>
    protected virtual void OnWin(Player player, bool firstWin)
    {
    }

    /// <summary>
    ///     Called on the local player's client when their battle against this trainer ends without a win
    ///     (they lost, forfeited or it was a tie).
    /// </summary>
    protected virtual void OnLoss(Player player)
    {
    }

    private PokemonData[] BuildTeam()
    {
        var (min, max) = IVRange;
        return TeamSpec
            .Take(6)
            .Select(s =>
            {
                var data = PokemonData.Create(s.ID, s.Level).Build();
                data.IVs = new PokemonIVs(RollIV(min, max), RollIV(min, max), RollIV(min, max),
                    RollIV(min, max), RollIV(min, max), RollIV(min, max));
                data.Stout = StoutOf(s.ID);
                data.HP = data.MaxHP; // IVs changed the max HP
                if (MovesOf(s.ID, s.Level) is { } moves)
                    data.Moves = new PokemonMoves(moves);
                return data;
            })
            .ToArray();
    }

    /// <summary>
    ///     What makes this one of their team last longer than others like it, or null.
    /// </summary>
    protected virtual Stoutness StoutOf(ushort id) => null;

    private static byte RollIV(int min, int max) => (byte)Math.Clamp(Main.rand.Next(min, max + 1), 0, 31);

    public void AutoBattleChoice()
    {
        // TODO: Smarter move selection (type matchups, switching out)
        BattleClient.MakeChoice(BattleChoice.Default);
    }

    #region IBattleProvider

    public BattleProviderType ProviderType => BattleProviderType.TrainerNPC;

    public BattleClient BattleClient { get; private set; }

    public Entity SyncedEntity => NPC;

    public string BattleName => DisplayName.Value;

    public PokemonData[] GetBattleTeam()
    {
        if (_team.Length == 0)
            _team = BuildTeam();
        return _team;
    }

    public void StartBattleEffects(bool before)
    {
        // Turn towards the challenger
        NPC.spriteDirection = NPC.direction = BattleClient.Foe.SyncedEntity.position.X > NPC.position.X ? 1 : -1;
        _defeatedByLocalPlayer = false;
    }

    public void StopBattleEffects()
    {
        // Heal up for the next challenger
        _team = [];
        TookBack = false;
        _lonelyTimer = 0;
        _leaveTimer = LeaveDelayAfterBattle;

        // Runs on every machine before the foe is cleared; only the challenger's own game reacts to a loss
        if (Main.netMode != NetmodeID.Server && BattleClient?.Foe is TerramonPlayer foe &&
            foe.Player.whoAmI == Main.myPlayer)
        {
            if (!_defeatedByLocalPlayer)
            {
                _victoryUntil = Main.GameUpdateCount + VictoryPoseTicks;
                Cheer(foe.Player);
                OnLoss(foe.Player);
            }
            _defeatedByLocalPlayer = false;
        }
    }

    public void SetActiveSlot(byte newSlot)
    {
        var team = GetBattleTeam();
        if (BattleClient.LocalClient.Foe == this && newSlot < team.Length)
            TestBattleUI.FoePanel.CurrentMon = team[newSlot];
    }

    public void Reply(BattleMessage m)
    {
        switch (m)
        {
            case ChallengeQuestion:

                // Trainers always accept a challenge
                m.Return(new ChallengeAnswer(yes: true));
                break;
            case ChallengeAnswer c:

                if (c.Yes)
                    m.Return(new SlotChoice(slot: 1));

                break;
            case SlotChoice:
                var pick = new SlotChoice(slot: 1)
                {
                    Sender = this
                };
                pick.Send();
                break;
            case TeamQuestion:
                m.Return(new TeamAnswer(this.GetNetTeam()));
                break;
        }
    }

    public void Witness(BattleMessage message)
    {
    }

    #endregion
}
