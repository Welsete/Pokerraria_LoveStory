using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Systems;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI;
using Terraria.Localization;

namespace Pokerraria.Content.NPCs;

// How a wild Pokémon takes a ball that failed to hold it, thrown outside of a battle: it may run away for good, or go
// straight for whoever threw it, as its temper is (see WildTempers). One that beats a whole team leaves too
public partial class PokemonNPC
{
    private enum Reaction : byte
    {
        None,
        Flees,
        Charges,
        Leaves // With its head up: it won
    }

    // How it gets away
    private enum Exit : byte { Runs, Flies, Digs, Dives, Blinks, Fades }

    // Ticks to be startled, to show it's angry, and to get to whoever threw the ball
    private const int StartleTicks = 26, RageTicks = 34, ChargeTicks = 90;

    // Ticks a runner's feet spin before they get a grip
    private const int SpinTicks = 14;

    // Online the last turn is still being shown to the player when the battle ends
    private const int LastTurnTicks = 60 * 5;

    private Reaction _reaction;
    private byte _thrower;
    private int _reactionTime;
    private int _runsTo = 1;
    private Exit _exit;
    private int _brokenOut; // Balls that didn't hold it
    private int _leavesIn; // Ticks until it leaves on its own, 0 if it won't
    private byte _leavesFrom;
    private bool _leavesScared;

    // How it's drawn while it leaves: how wide and tall, how much of it is under the ground, and where it just was
    private Vector2 _shape = Vector2.One;
    private float _buried;
    private readonly Vector2[] _wake = new Vector2[6];

    /// <summary>
    ///     How it takes things, as <see cref="WildTempers" /> has it.
    /// </summary>
    public WildTemper Temper => WildTempers.Of(ID);

    /// <summary>
    ///     How many balls thrown outside of a battle didn't hold it.
    /// </summary>
    internal int BrokenOut => _brokenOut;

    private static readonly HashSet<ushort> Diggers = [NationalDexID.Diglett, NationalDexID.Dugtrio, NationalDexID.Sandshrew, NationalDexID.Sandslash, NationalDexID.Onix, NationalDexID.Cubone],
        Teleporters = [NationalDexID.Abra, NationalDexID.Kadabra, NationalDexID.Alakazam, NationalDexID.Porygon, NationalDexID.Mewtwo, NationalDexID.Mew],
        OnFoot = [NationalDexID.Doduo, NationalDexID.Dodrio, NationalDexID.Gyarados];

    private Exit ExitOf()
    {
        if (Teleporters.Contains(ID))
            return Exit.Blinks;
        if (Schema.Types.Contains(PokemonType.Ghost))
            return Exit.Fades;
        if (NPC.wet && Schema.Types.Contains(PokemonType.Water))
            return Exit.Dives;
        if (NPC.noGravity || Schema.Types.Contains(PokemonType.Flying) && !OnFoot.Contains(ID))
            return Exit.Flies;
        return Diggers.Contains(ID) ? Exit.Digs : Exit.Runs;
    }

    private static int LengthOf(Exit exit) => StartleTicks + exit switch { Exit.Runs => SpinTicks + 44, Exit.Flies => 56, Exit.Digs => 46, Exit.Dives => 34, Exit.Blinks => 30, _ => 48 };

    /// <summary>
    ///     A ball thrown outside of a battle just failed to hold this Pokémon. A shiny one never leaves. Runs on the server or
    ///     in singleplayer.
    /// </summary>
    /// <param name="thrower">The player who threw it.</param>
    /// <param name="balls">How many didn't hold it, this one included.</param>
    public void AfterFailedCatch(int thrower, int balls)
    {
        _brokenOut = balls;
        var (flees, fights) = WildTempers.After(ID, balls);
        if (Data.IsShiny)
            flees = 0f;
        var roll = Main.rand.NextFloat();
        React(roll < flees ? Reaction.Flees : roll < flees + fights && CanFight(Main.player[thrower]) ? Reaction.Charges : Reaction.None, thrower);
    }

    /// <summary>
    ///     One that was knocked out comes to and runs. Runs on the server or in singleplayer.
    /// </summary>
    private void WakeAndRun(int from)
    {
        Data.HP = 1;
        _faintTime = _knockedOutTime = 0;
        React(Reaction.Flees, from);
    }

    /// <summary>
    ///     It beat a whole team, and has nothing left to do here. Runs on the server or in singleplayer.
    /// </summary>
    public void LeaveVictorious(int loser)
    {
        if (Data is { IsShiny: false, HP: > 0 })
            (_leavesIn, _leavesFrom, _leavesScared) = (Main.dedServ ? LastTurnTicks : 1, (byte)loser, false);
    }

    /// <summary>
    ///     It left its battle, on its own or scared off. Runs on the server or in singleplayer.
    /// </summary>
    public void LeaveBattle(int foe, bool scared)
    {
        if (Data is { HP: > 0 })
            (_leavesIn, _leavesFrom, _leavesScared) = (Main.dedServ ? LastTurnTicks : 1, (byte)foe, scared);
    }

    private void React(Reaction reaction, int thrower)
    {
        if (reaction == Reaction.None)
            return;
        (_reaction, _thrower, _reactionTime) = (reaction, (byte)thrower, 0);
        NPC.netUpdate = true;
    }

    // The server only knows part of it: in the end it's up to whoever threw it
    private static bool CanFight(Player player)
        => player is { active: true, dead: false } && (Main.netMode == NetmodeID.Server || player.Pokerraria() is { HasChosenStarter: true } trainer &&
            trainer.GetActivePokemon() is { HP: > 0 } && trainer.BattleClient is not { Foe: not null });

    // After everything else decided where it goes
    public override void PostAI()
    {
        if (_leavesIn > 0 && BattleClient?.Foe == null && !BattleGround.Holds(NPC) && --_leavesIn == 0 && !PlasmaState && Main.netMode != NetmodeID.MultiplayerClient)
            React(_leavesScared ? Reaction.Flees : Reaction.Leaves, _leavesFrom);
        if (_reaction == Reaction.None)
            return;
        if (PlasmaState || Data is not { HP: > 0 } || BattleClient?.Foe != null)
        {
            Calm();
            return;
        }

        _reactionTime++;
        if (_reaction == Reaction.Charges)
            Charge();
        else
            RunAway();
    }

    private void Calm()
    {
        _reaction = Reaction.None;
        NPC.alpha = 0;
        NPC.rotation = 0f;
        (_shape, _buried) = (Vector2.One, 0f);
    }

    // Written over it for whoever is around
    private void Tell(string what, BattlePaint.Icon icon, Color color)
    {
        if (!Main.dedServ && NPC.DistanceSQ(Main.LocalPlayer.Center) < 1400f * 1400f)
            WildNotices.Show(Language.GetTextValue("Mods.Pokerraria.Battle." + what, BattleLog.HighlightMon(Data.DisplayName, false)), NPC.Top - new Vector2(0f, 10f), icon, color);
    }

    #region Running away

    private void RunAway()
    {
        var target = Main.player[_thrower];
        if (_reactionTime == 1)
        {
            _runsTo = target.Center.X < NPC.Center.X ? 1 : -1;
            _exit = ExitOf();
            var scared = _reaction == Reaction.Flees;
            // It jumps, looking at whoever scared it
            if (scared && !NPC.noGravity && !NPC.wet)
                NPC.velocity.Y = -3.4f;
            else if (!scared)
                PokemonAnimations.Play(this, PokemonAnimState.Pose);
            if (!Main.dedServ)
                SoundEngine.PlaySound(Data.GetCry() with { Pitch = scared ? 0.35f : 0f }, NPC.position);
        }

        var t = _reactionTime - StartleTicks;
        if (t <= 0)
        {
            NPC.velocity.X = 0f;
            if (NPC.noGravity)
                NPC.velocity.Y *= 0.8f;
            NPC.spriteDirection = NPC.direction = -_runsTo;
            if (_reaction == Reaction.Flees)
                _shape = Vector2.Lerp(new Vector2(0.86f, 1.16f), Vector2.One, Math.Min(1f, _reactionTime / 14f));
            Array.Fill(_wake, NPC.Bottom);
            return;
        }

        NPC.spriteDirection = NPC.direction = _runsTo;
        if (t == 1)
        {
            Tell("WildFled", BattlePaint.Icon.Run, new Color(98, 122, 226));
            if (!Main.dedServ)
                SoundEngine.PlaySound(TerramonSoundID.BattleRun with { Volume = 0.55f }, NPC.Center);
        }

        for (var i = _wake.Length - 1; i > 0 && t % 2 == 0; i--)
            _wake[i] = _wake[i - 1];
        _wake[0] = NPC.Bottom;
        var length = LengthOf(_exit) - StartleTicks;
        var left = t / (float)length;
        switch (_exit)
        {
            case Exit.Runs:
                Sprint(t);
                break;
            case Exit.Flies:
                TakeOff(t);
                break;
            case Exit.Digs:
                Dig(t, left);
                break;
            case Exit.Dives:
                NPC.velocity = new Vector2(_runsTo * 3.4f, Math.Min(6.5f, -3f + t * 0.42f));
                NPC.rotation = _runsTo * MathHelper.Clamp(NPC.velocity.Y * 0.09f, -0.3f, 0.55f);
                if (t % 3 == 0)
                    Scatter(Look.Bubble, 2, new Color(196, 230, 255), 0.6f, 1.6f, -0.04f);
                break;
            case Exit.Blinks:
                Blink(t);
                break;
            case Exit.Fades:
                NPC.velocity = new Vector2(_runsTo * 0.9f + MathF.Sin(t * 0.3f) * 0.8f, -0.5f);
                if (t % 3 == 0)
                    Scatter(Look.Puff, 1, new Color(150, 110, 210) * 0.7f, 0.5f, 1f, -0.02f);
                break;
        }

        NPC.alpha = (int)(255f * MathHelper.Clamp((left - (_exit is Exit.Digs ? 0.9f : _exit is Exit.Fades ? 0.1f : 0.68f)) * (_exit is Exit.Digs ? 10f : _exit is Exit.Fades ? 1.1f : 3.1f), 0f, 1f));
        if (t < length || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC.active = false;
        if (Main.dedServ)
            NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
    }

    // The feet go first, and then all of it
    private void Sprint(int t)
    {
        if (t <= SpinTicks)
        {
            // Walking on the spot
            NPC.velocity.X = _runsTo * 0.25f;
            NPC.rotation = -_runsTo * 0.16f;
            NPC.gfxOffY = t % 4 < 2 ? 0f : -2f;
            if (t % 2 == 0)
                Scatter(Look.Puff, 1, new Color(226, 218, 200) * 0.8f, 1.2f, 0.7f, 0f, -_runsTo * 2.4f);
            return;
        }

        var u = Math.Min(1f, (t - SpinTicks) / 16f);
        NPC.velocity.X = _runsTo * MathHelper.Lerp(3.5f, 12f, u * u);
        NPC.rotation = _runsTo * 0.1f;
        _shape = Vector2.Lerp(new Vector2(0.86f, 1.1f), new Vector2(1.16f, 0.9f), u);
        if (NPC.collideX && NPC.velocity.Y == 0f)
            NPC.velocity.Y = -6.5f;
        if (t == SpinTicks + 1)
        {
            Scatter(Look.Puff, 9, new Color(232, 224, 206) * 0.85f, 1.6f, 1f, 0f, -_runsTo * 2.6f);
            Whoosh(0.4f);
        }

        if (t % 3 == 0)
            Scatter(Look.Puff, 1, new Color(226, 218, 200) * 0.7f, 0.8f, 0.5f, 0f, -_runsTo * 1.6f);
        if (t % 2 == 0 && !Main.dedServ)
            MoveShows.Fx.Motes.Add(new Mote { Look = Look.Line, At = NPC.Center + new Vector2(-_runsTo * NPC.width, Main.rand.NextFloat(-0.5f, 0.4f) * NPC.height), Move = new Vector2(-_runsTo * 1.4f, 0f), Length = 14f, Size = 2f, Color = new Color(214, 228, 255), Light = true });
    }

    private void TakeOff(int t)
    {
        if (t <= 7)
        {
            // Down, to push itself up
            NPC.velocity = new Vector2(0f, NPC.noGravity ? 0.6f : NPC.velocity.Y);
            _shape = Vector2.Lerp(Vector2.One, new Vector2(1.2f, 0.78f), t / 7f);
            return;
        }

        var u = Math.Min(1f, (t - 7) / 26f);
        NPC.velocity = new Vector2(_runsTo * MathHelper.Lerp(2.5f, 9f, u), MathHelper.Lerp(-7f, -10.5f, u));
        NPC.rotation = -_runsTo * 0.28f;
        _shape = Vector2.Lerp(new Vector2(0.84f, 1.2f), Vector2.One, u);
        if (t == 8)
        {
            Scatter(Schema.Types.Contains(PokemonType.Flying) ? Look.Feather : Look.Dot, 9, Elements.Light(ParticipantPanel.EmblemOf(Schema.Types[0])), 1.4f, 1.6f, 0.02f);
            Scatter(Look.Puff, 8, new Color(236, 232, 224) * 0.7f, 2.2f, 0.5f, 0f);
            Whoosh(0.7f);
        }
        else if (t % 5 == 0 && Schema.Types.Contains(PokemonType.Flying))
            Scatter(Look.Feather, 1, Color.White, 0.5f, 0.3f, 0.03f);
    }

    private void Dig(int t, float left)
    {
        NPC.velocity.X = 0f;
        // It turns around and around on its way down
        NPC.spriteDirection = t / 4 % 2 == 0 ? _runsTo : -_runsTo;
        NPC.gfxOffY = 0f;
        _buried = MathHelper.SmoothStep(0f, 1f, Math.Min(1f, left * 1.12f));
        if (Main.dedServ)
            return;
        if (t % 9 == 1)
            SoundEngine.PlaySound(SoundID.WormDig with { Volume = 0.9f, Pitch = 0.2f, MaxInstances = 3 }, NPC.Bottom);
        for (var i = 0; i < 2; i++)
            Dust.NewDustPerfect(NPC.Bottom + new Vector2(Main.rand.NextFloat(-0.6f, 0.6f) * NPC.width, -2f), DustID.Dirt, new Vector2(Main.rand.NextFloat(-3f, 3f), Main.rand.NextFloat(-5f, -1.5f)), 0, default, Main.rand.NextFloat(1f, 1.5f));
        if (t % 4 == 0)
            Scatter(Look.Rock, 1, new Color(164, 128, 90), 2.2f, 3.4f, 0.16f);
    }

    private void Blink(int t)
    {
        NPC.velocity = Vector2.Zero;
        if (t == 1)
        {
            ScreenWarp.Swirl(NPC.Center, 96f, 30, 1.3f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.3f }, NPC.Center);
        }

        // It flickers, and then it's only a line
        if (t <= 15)
            _shape = t % 4 < 2 ? new Vector2(1.06f, 0.96f) : new Vector2(0.94f, 1.05f);
        else
        {
            var u = Math.Min(1f, (t - 15) / 8f);
            _shape = Vector2.Lerp(Vector2.One, new Vector2(0.03f, 1.9f), u * u);
        }

        if (t != 23)
            return;
        Scatter(Look.Star, 12, new Color(255, 206, 250), 2.6f, 2.6f, 0f);
        ScreenWarp.Wave(NPC.Center, 0.4f);
        _shape = Vector2.Zero;
    }

    private void Whoosh(float strength)
    {
        if (Main.dedServ)
            return;
        SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack with { Volume = 0.45f, Pitch = 0.65f, MaxInstances = 3 }, NPC.Center);
        ScreenWarp.Wave(NPC.Bottom, strength);
    }

    // Small things thrown around it
    private void Scatter(Look look, int many, Color color, float wide, float high, float fall, float push = 0f)
    {
        if (Main.dedServ)
            return;
        for (var i = 0; i < many; i++)
        {
            MoveShows.Fx.Motes.Add(new Mote
            {
                Look = look, At = NPC.Bottom + new Vector2(Main.rand.NextFloat(-0.5f, 0.5f) * NPC.width, -Main.rand.NextFloat(0f, look is Look.Puff or Look.Rock ? 6f : NPC.height)),
                Move = new Vector2(Main.rand.NextFloat(-wide, wide) + push * Main.rand.NextFloat(0.5f, 1.2f), -Main.rand.NextFloat(0.2f, high)), Fall = fall, Drag = look == Look.Puff ? 0.95f : 0.985f, Length = Main.rand.NextFloat(26f, 46f),
                Size = look == Look.Puff ? 2f : Main.rand.NextFloat(1.4f, 2.2f), Color = color, Light = look is Look.Star or Look.Dot, Sway = look == Look.Feather ? 0.6f : 0f, Spin = 0.12f, Floor = look == Look.Rock ? NPC.Bottom.Y : 0f, Seed = (byte)Main.rand.Next(256)
            });
        }
    }

    #endregion

    private void Charge()
    {
        var target = Main.player[_thrower];
        var way = target.Center.X > NPC.Center.X ? 1 : -1;
        NPC.spriteDirection = NPC.direction = way;
        if (_reactionTime == 1)
        {
            Tell("WildAttacks", BattlePaint.Icon.Fight, new Color(226, 62, 84));
            if (Main.netMode != NetmodeID.MultiplayerClient)
                EmoteBubble.NewBubble(EmoteID.EmotionAnger, new WorldUIAnchor(NPC), RageTicks + 50);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(Data.GetCry() with { Pitch = -0.25f }, NPC.position);
                ScreenWarp.Wave(NPC.Center, 0.35f);
            }
        }

        if (_reactionTime <= RageTicks)
        {
            // Trembling with rage
            NPC.velocity.X = 0f;
            NPC.gfxOffY = _reactionTime % 4 < 2 ? 0f : -2f;
            return;
        }

        var after = _reactionTime - RageTicks;
        var near = Math.Abs(target.Center.X - NPC.Center.X) < 84f + NPC.width / 2f;
        NPC.velocity.X = near ? NPC.velocity.X * 0.7f : way * Math.Min(6.5f, 1.5f + after * 0.4f);
        if (NPC.noGravity)
            NPC.velocity.Y = MathHelper.Clamp((target.Center.Y - NPC.Center.Y) * 0.06f, -4f, 4f);
        else if (NPC.collideX && NPC.velocity.Y == 0f)
            NPC.velocity.Y = -6.5f;
        if (!Main.dedServ && after % 3 == 0 && !near)
            Dust.NewDustDirect(NPC.BottomLeft - new Vector2(0f, 6f), NPC.width, 6, DustID.Smoke, -way * 2f, -0.8f, 90, default, 1.3f).noGravity = true;

        // It's the player's own game that starts their battles. The others wait for it, or for it to give up
        if (Main.myPlayer == _thrower && !Main.dedServ && (near && after > 12 || after >= ChargeTicks))
        {
            var reach = NPC.DistanceSQ(target.Center) < 700f * 700f;
            Calm();
            if (reach && CanFight(target))
                TerramonPlayer.LocalPlayer.StartBattle(this);
        }
        else if (after > ChargeTicks + 60)
            Calm();
    }

    /// <summary>
    ///     Puts its feet where a ball opened, out of the blocks around: a tall one with its middle there would be half
    ///     buried, and fall through the ground.
    /// </summary>
    /// <param name="ball">The middle of the ball.</param>
    public void ComeOut(Vector2 ball)
    {
        NPC.Bottom = ball + new Vector2(0f, 7f);
        var at = NPC.position;
        for (var up = 0; up <= 96; up += 4)
        {
            for (var aside = 0; aside <= 48; aside += 8)
            {
                foreach (var x in (ReadOnlySpan<int>)[aside, -aside])
                {
                    var there = at + new Vector2(x, -up);
                    if (Collision.SolidCollision(there, NPC.width, NPC.height))
                        continue;
                    NPC.position = there;
                    return;
                }
            }
        }
    }

    #region Drawing

    /// <summary>
    ///     What's left of its picture over the ground when it digs itself in, and how far down it is then.
    /// </summary>
    /// <param name="feet">How far down the picture its feet are.</param>
    private float Bury(ref Rectangle source, float feet, float scale)
    {
        if (_buried <= 0f)
            return 0f;
        var down = MathF.Round(feet * _buried);
        source.Height = Math.Max(0, (int)(feet - down));
        return down * scale;
    }

    /// <summary>
    ///     Where it just was, fainter and fainter.
    /// </summary>
    private void DrawWake(SpriteBatch batch, Vector2 screen, Texture2D texture, Vector2 at, Rectangle source, Vector2 origin, Vector2 scale, SpriteEffects effects)
    {
        if (_reaction is not (Reaction.Flees or Reaction.Leaves) || _exit is not (Exit.Runs or Exit.Flies or Exit.Fades) || _reactionTime <= StartleTicks + 6)
            return;
        var tint = _exit == Exit.Fades ? new Color(150, 96, 220, 0) : new Color(140, 176, 255, 0);
        for (var i = _wake.Length - 1; i > 0; i--)
        {
            var away = _wake[i] - _wake[0];
            if (away.LengthSquared() > 9f)
                batch.Draw(texture, at + away, source, tint * (0.42f * (1f - i / (float)_wake.Length) * NPC.Opacity), NPC.rotation, origin, scale, effects, 0f);
        }
    }

    // The mark over its head when something startles it
    private void DrawStartle(SpriteBatch batch, Vector2 screen)
    {
        if (_reaction != Reaction.Flees || _reactionTime is < 2 or > StartleTicks + 6)
            return;
        var pop = BattlePaint.OutBack(Math.Min(1f, (_reactionTime - 1) / 9f), 2.4f);
        var fades = MathHelper.Clamp((StartleTicks + 7 - _reactionTime) / 7f, 0f, 1f);
        var at = NPC.Top - screen + new Vector2(0f, NPC.gfxOffY - 12f);
        var pixel = TextureAssets.MagicPixel.Value;
        var one = new Rectangle(0, 0, 1, 1);

        void Bar(float x, float y, float w, float h, Color color)
            => batch.Draw(pixel, new Vector2(MathF.Round((at.X + x * 2f * pop) / 2f) * 2f, MathF.Round((at.Y + y * 2f * pop) / 2f) * 2f), one, color * fades, 0f, new Vector2(0.5f, 1f), new Vector2(w * 2f, MathF.Round(h * pop) * 2f), SpriteEffects.None, 0f);

        Bar(0f, 1f, 5f, 5f, BattlePaint.Ink);
        Bar(0f, -4f, 6f, 11f, BattlePaint.Ink);
        Bar(0f, 0f, 3f, 3f, new Color(255, 214, 84));
        Bar(0f, -5f, 4f, 5f, new Color(255, 214, 84));
        Bar(0f, -9f, 4f, 5f, new Color(255, 240, 170));
    }

    #endregion
}
