using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.Items;
using Pokerraria.Content.LoveStory;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.DataStructures;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Someone who's in a Gym before its Leader, like in the games: the first time in a world that they see a player, they
///     call them out, walk up to them and battle. Nobody goes by without beating them (see <see cref="GymGates" />), and they
///     only battle when their Leader does. After that they're there to talk, or for a rematch.
/// </summary>
public abstract class GymTrainer : TrainerNPC
{
    // How far they see and how close they come, in pixels
    private const float Sight = 16f * 15f, Reach = 16f * 4.5f, WalkSpeed = 2f;

    // Ticks: the surprise, the longest walk, and how long the words stay once they're said
    private const int Surprise = 46, LongestWalk = 170, Stays = 62;

    // Who lost to them has to go this far away before they call them out again
    private const float Forgets = 16f * 42f;

    private enum Meeting : byte { None, Surprised, Comes, Speaks }

    private static GymTrainer _holding;

    private Meeting _meeting;
    private int _met;
    private bool _hadEnough;

    /// <summary>
    ///     Where they are in this world (their feet), or null if it has no place for them.
    /// </summary>
    internal abstract Vector2? Post { get; }

    protected override string CustomTexture => $"Pokerraria/Assets/NPCs/Trainers/{GetType().Name}";

    // tools/sprites/draw_gym_trainers.py: standing, six steps, throwing the ball and winning, facing right
    protected override int CustomFrameCount => 9;

    protected override (int First, int Count) CustomWalkFrames => (1, 6);

    protected override int CustomThrowFrame => 7;

    protected override int CustomVictoryFrame => 8;

    protected override bool CustomTextureFacesRight => true;

    protected override double WalkPixelsPerFrame => 6.0;

    // Not as well trained as the Leader's, but made to last
    protected override (int Min, int Max) IVRange => (10, 20);

    protected override Stoutness StoutOf(ushort id) => Stoutness.Trained;

    /// <summary>
    ///     Whether their Leader lets anyone in.
    /// </summary>
    protected abstract bool GymOpen { get; }

    public override bool CanChallenge(Player player) => GymOpen;

    protected override bool BattlesFirst => true;

    // They live there
    protected override int LeaveDelayAfterBattle => -1;

    /// <summary>
    ///     Whether this player can't move because someone is coming to battle them.
    /// </summary>
    internal static bool Holds(Player player) => player.whoAmI == Main.myPlayer && _holding is { NPC.active: true, _meeting: not Meeting.None };

    public override void AI()
    {
        if (Main.dedServ || !Meet(Main.LocalPlayer))
            base.AI();
    }

    protected override void OnLoss(Player player) => _hadEnough = true;

    // They have something else in mind for whoever they haven't battled yet
    internal override bool Hails(Player player) => _meeting == Meeting.None && !GymGates.Veiled && player.GetModPlayer<GymPlayer>() is var gyms && (!CanChallenge(player) || gyms.HasWonHere(Name) || gyms.HasLostHere(Name));

    // Whether they see someone they haven't battled in this world, who can
    private bool Sees(Player player)
    {
        var away = player.Center - NPC.Center;
        if (_hadEnough && away.LengthSquared() > Forgets * Forgets)
            _hadEnough = false;
        if (_hadEnough || !CanChallenge(player) || GymGates.Free || GymGates.Veiled || _holding is { NPC.active: true } || MathF.Abs(away.X) > Sight || MathF.Abs(away.Y) > 40f || player.dead || player.talkNPC >= 0 || player.velocity.Y != 0f ||
            NPC.velocity.Y != 0f || player.GetModPlayer<GymPlayer>().HasWonHere(Name) || AdminPanelUI.IsOpen || Cutscenes.Playing || Echoes.Playing || Cinema.GymScenes.Playing ||
            BattleClient is not { Foe: null } || HomeX == 0f)
            return false;
        var trainer = player.Pokerraria();
        return trainer.HasChosenStarter && trainer.BattleClient is { Foe: null } && trainer.GetActivePokemon() is { HP: > 0 } &&
               Collision.CanHitLine(NPC.position, NPC.width, 8, player.position, player.width, 8);
    }

    // The way from seeing the local player to the battle. Returns false while there's none
    private bool Meet(Player player)
    {
        if (_meeting == Meeting.None)
        {
            if (!Sees(player))
                return false;
            (_holding, _meeting, _met) = (this, Meeting.Surprised, 0);
            Talk.Alert(NPC);
            SoundEngine.PlaySound(TerramonSoundID.TrainerSees, NPC.Center);
            player.RemoveAllGrapplingHooks();
        }

        if (player.dead || !player.active || BattleClient is not { Foe: null })
        {
            Enough();
            return false;
        }

        _met++;
        var way = player.Center.X > NPC.Center.X ? 1 : -1;
        NPC.spriteDirection = NPC.direction = way;
        NPC.velocity.X = 0f;
        player.ChangeDir(-way);
        switch (_meeting)
        {
            case Meeting.Surprised when _met >= Surprise:
                // Online they belong to the server, and call from where they are
                Next(Main.netMode == NetmodeID.SinglePlayer ? Meeting.Comes : Meeting.Speaks);
                break;
            case Meeting.Comes:
                if (MathF.Abs(player.Center.X - NPC.Center.X) <= Reach || _met > LongestWalk || (NPC.velocity.Y == 0f && (_met > 6 && NPC.collideX || !GroundAhead(way))))
                {
                    Next(Meeting.Speaks);
                    break;
                }

                NPC.velocity.X = way * WalkSpeed;
                Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
                break;
            case Meeting.Speaks:
                // Whoever is in a hurry can click
                var hurry = _met > 24 && Main.mouseLeft && Main.mouseLeftRelease;
                if (hurry)
                    Talk.Hurry(NPC);
                if (!hurry && Talk.IsSaying(NPC) && _met < 60 * 9)
                    break;
                Enough();
                TryStartBattle(player);
                return false;
        }

        return true;
    }

    private void Next(Meeting meeting)
    {
        (_meeting, _met) = (meeting, 0);
        if (meeting == Meeting.Speaks)
            Talk.Say(NPC, Dialogue("Spotted"), true, Stays);
    }

    private void Enough()
    {
        _meeting = Meeting.None;
        if (_holding == this)
            _holding = null;
    }
}

/// <summary>
///     Got into Pewter's Gym without paying, to watch a battle from the stands, and was there on the night the whole hall came
///     to this world. She's in the first cave, by the rope, in charge of the turnstile she jumped.
/// </summary>
public class Mica : GymTrainer
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Diglett, 13),
        (NationalDexID.Sandshrew, 14)
    ];

    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Diglett] = [MoveID.MudSlap, MoveID.Astonish, MoveID.FurySwipes, MoveID.Growl],
        [NationalDexID.Sandshrew] = [MoveID.FurySwipes, MoveID.Rollout, MoveID.DefenseCurl, MoveID.PoisonSting]
    };

    protected override bool GymOpen => Terraria.NPC.downedBoss1;

    protected override int WanderRange => 2;

    protected override float WanderSpeed => 1f;

    internal override float FacePart => 0.66f;

    protected override IEnumerable<(int Type, int Stack)> FirstWinRewards(Player player)
    {
        yield return (ModContent.ItemType<SoftSand>(), 1);
        yield return (ModContent.ItemType<Potion>(), 3);
    }

    internal override Vector2? Post
        => BrockGymSystem.HasDepths && BrockGymSystem.Depths is { IsEmpty: false } caves ? new Vector2((caves.X + 17) * 16f + 8f, (caves.Y + BrockDepths.Floor) * 16f) : null;
}

/// <summary>
///     The night guard of Pewter's Museum. He went into the Gym to turn off a light that wasn't a lamp, and two fossils of
///     his came to life with it. So did the mouth of the giant around the hall, a little, and it only opens for him.
/// </summary>
public class Xisto : GymTrainer
{
    // Halls from before 0.6 have no room for a battle away from Brock's place
    private const int Room = 60, Middle = 20, Round = 24;

    // By the wall of the challengers, right before the teeth
    private const int Door = 9;

    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Kabuto, 13),
        (NationalDexID.Omanyte, 14)
    ];

    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Kabuto] = [MoveID.AquaJet, MoveID.MegaDrain, MoveID.MudShot, MoveID.Scratch],
        [NationalDexID.Omanyte] = [MoveID.WaterGun, MoveID.Rollout, MoveID.Bite, MoveID.Withdraw]
    };

    protected override bool GymOpen => Terraria.NPC.downedBoss1;

    protected override (int Min, int Max) IVRange => (10, 25);

    // He knows how to take care of a fossil
    protected override Stoutness StoutOf(ushort id) => Stoutness.Trained with { HP = 1.8f };

    protected override int WanderRange => GymGates.HasMouth ? 1 : 5;

    protected override bool CanTell(string topic) => topic != "Before3" || GymGates.HasMouth;

    protected override IEnumerable<(int Type, int Stack)> FirstWinRewards(Player player)
    {
        yield return (ModContent.ItemType<HardStone>(), 1);
        yield return (ModContent.ItemType<SuperPotion>(), 2);
    }

    internal override Vector2? Post
        => BrockGymSystem.Exists && BrockGymSystem.Arena is { Width: >= Room } arena ? new Vector2((GymGates.HasMouth ? BrockGymSystem.Interior.X + Door : arena.X + Round) * 16f + 8f, arena.Bottom * 16f) : null;

    // The near half of the arena, with Brock and everyone else watching
    internal override Vector2? Stage
        => BrockGymSystem.Exists && BrockGymSystem.Arena is { Width: >= Room } arena && BrockGymSystem.Interior.Contains(NPC.Center.ToTileCoordinates()) ? new Vector2((arena.X + Middle) * 16f, arena.Bottom * 16f) : null;
}

/// <summary>
///     Brings them to their places when someone gets close.
/// </summary>
public class GymTrainers : ModSystem
{
    private const float Near = 16f * 95f;

    private int _timer;

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || ++_timer < 40)
            return;
        _timer = 0;
        foreach (var trainer in ModContent.GetContent<GymTrainer>())
        {
            if (trainer.Post is not { } post || NPC.AnyNPCs(trainer.Type) || !Main.player.Any(player => player.active && !player.dead && player.DistanceSQ(post) < Near * Near))
                continue;
            NPC.NewNPC(new EntitySource_WorldEvent(), (int)post.X, (int)post.Y, trainer.Type);
        }
    }
}

/// <summary>
///     Whoever is called out waits for them, and so does whoever is being taken back to the door.
/// </summary>
public class GymTrainerPlayer : ModPlayer
{
    private bool Held => GymTrainer.Holds(Player) || (Player.whoAmI == Main.myPlayer && GymGates.Veiled);

    public override void SetControls()
    {
        if (!Held)
            return;
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown = Player.controlJump = false;
        Player.controlHook = Player.controlMount = Player.controlUseItem = Player.controlUseTile = Player.controlThrow = false;
    }

    public override void PreUpdate()
    {
        if (!Held)
            return;
        Player.immune = Player.immuneNoBlink = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 4);
    }
}
