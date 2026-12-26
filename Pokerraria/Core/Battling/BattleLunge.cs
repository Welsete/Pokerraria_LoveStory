using Pokerraria.Content.Configs;
using Pokerraria.Content.Effects;
using Pokerraria.Content.NPCs;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;

namespace Pokerraria.Core.Battling;

/// <summary>
///     The two of a battle stand far apart, so whoever uses a move that touches the other one runs up to it, hits, and jumps
///     back to its place. Only how it's seen, in the local player's battle: where they stand (see
///     <see cref="BattleGround" />) doesn't change.
/// </summary>
internal static class BattleLunge
{
    private enum Part : byte { Runs, There, Back }

    private sealed class Runner
    {
        public IBattleProvider Who;
        public Part Part;
        public int Time, Length, Stays, Way;
        public float From, Far; // How far from its place, now and once it's there
        public float Hop;
        public bool Heavy, Trips;
    }

    // Ticks to get to the other one, for another blow of the same move, and to go back
    private const int RunTicks = 14, AgainTicks = 6, BackTicks = 17;

    // How long it stays there once the blow has landed: a move that hits many times has more to come
    private const int Lingers = 7, WaitsForMore = 80;

    private static readonly List<Runner> Runners = [];

    // Physical moves done from afar
    private static readonly HashSet<MoveID> FromAfar =
    [
        MoveID.AquaCutter, MoveID.AttackOrder, MoveID.AuraWheel, MoveID.BarbBarrage, MoveID.Barrage, MoveID.BeakBlast, MoveID.BeatUp, MoveID.BlazingTorque, MoveID.BoneClub,
        MoveID.Bonemerang, MoveID.BoneRush, MoveID.Bulldoze, MoveID.BulletSeed, MoveID.CombatTorque, MoveID.DiamondStorm, MoveID.DragonDarts, MoveID.DrumBeating, MoveID.Earthquake,
        MoveID.EggBomb, MoveID.Explosion, MoveID.Feint, MoveID.Fissure, MoveID.Fling, MoveID.FlowerTrick, MoveID.FreezeShock, MoveID.FusionBolt, MoveID.GigatonHammer,
        MoveID.GlacialLance, MoveID.GravApple, MoveID.GunkShot, MoveID.HyperspaceFury, MoveID.IceShard, MoveID.IcicleCrash, MoveID.IcicleSpear, MoveID.IvyCudgel, MoveID.LandsWrath,
        MoveID.LastRespects, MoveID.Leafage, MoveID.MagicalTorque, MoveID.MagnetBomb, MoveID.Magnitude, MoveID.MetalBurst, MoveID.MeteorAssault, MoveID.MountainGale, MoveID.NaturalGift,
        MoveID.NoxiousTorque, MoveID.OrderUp, MoveID.PayDay, MoveID.PetalBlizzard, MoveID.PinMissile, MoveID.PoisonSting, MoveID.Poltergeist, MoveID.PrecipiceBlades, MoveID.Present,
        MoveID.PsychoCut, MoveID.PyroBall, MoveID.RagingFury, MoveID.RazorLeaf, MoveID.RockBlast, MoveID.RockSlide, MoveID.RockThrow, MoveID.RockTomb, MoveID.RockWrecker,
        MoveID.SacredFire, MoveID.SaltCure, MoveID.SandTomb, MoveID.SappySeed, MoveID.ScaleShot, MoveID.SecretPower, MoveID.SeedBomb, MoveID.SelfDestruct, MoveID.ShadowBone,
        MoveID.SkyAttack, MoveID.SmackDown, MoveID.SpikeCannon, MoveID.SpiritShackle, MoveID.StoneEdge, MoveID.ThousandArrows, MoveID.ThousandWaves, MoveID.TripleArrows,
        MoveID.Twineedle, MoveID.WickedTorque,
        // These come from somewhere else, or reach that far
        MoveID.Fly, MoveID.Dig, MoveID.Dive, MoveID.Bounce, MoveID.PhantomForce, MoveID.ShadowForce, MoveID.SkyDrop, MoveID.VineWhip, MoveID.PowerWhip
    ];

    private static readonly HashSet<MoveID> ManyBlows =
    [
        MoveID.ArmThrust, MoveID.CometPunch, MoveID.DoubleHit, MoveID.DoubleIronBash, MoveID.DoubleKick, MoveID.DoubleSlap, MoveID.DualChop, MoveID.DualWingbeat, MoveID.FuryAttack,
        MoveID.FurySwipes, MoveID.GearGrind, MoveID.PopulationBomb, MoveID.SurgingStrikes, MoveID.TailSlap, MoveID.TripleAxel, MoveID.TripleDive, MoveID.TripleKick
    ];

    /// <summary>
    ///     Whether a move is done right next to the other one.
    /// </summary>
    private static bool Touches(ushort move)
        => Pokerraria.DatabaseV2.GetMove(move) is { Category: MoveCategory.Physical } ? !FromAfar.Contains((MoveID)move) : (MoveID)move == MoveID.DrainingKiss;

    private static Runner Of(IBattleProvider who)
    {
        foreach (var runner in Runners)
        {
            if (runner.Who == who)
                return runner;
        }

        return null;
    }

    private static bool Local(IBattleProvider who)
        => who != null && BattleClient.LocalBattleOngoing && BattleClient.LocalClient is { } client && (client.Provider == who || client.Foe == who);

    /// <summary>
    ///     How many ticks it takes someone to get to the other one, before the move itself starts. 0 for one done from afar.
    /// </summary>
    public static int RunUp(IBattleProvider who, ushort move)
    {
        if (Main.dedServ || ClientConfig.Instance.ReducedMotion || !Touches(move) || !Local(who))
            return 0;
        return Of(who) switch
        {
            { Part: Part.Runs } runner => runner.Length,
            { Part: Part.There } => AgainTicks,
            _ => RunTicks
        };
    }

    /// <summary>
    ///     Someone goes for the other one, to land its blow this many ticks after it's there. Returns the same as
    ///     <see cref="RunUp" />.
    /// </summary>
    public static int Begin(IBattleProvider who, IBattleProvider other, ushort move, bool misses, int blow)
    {
        var ticks = RunUp(who, move);
        // Whoever was still over there makes room
        foreach (var runner in Runners)
        {
            if (runner.Who != who || ticks == 0)
                GoBack(runner);
        }

        if (ticks == 0 || MoveVisuals.Position(who) is not { } from || MoveVisuals.Position(other) is not { } to)
            return 0;
        var (own, its) = (PokemonAnimations.ReachOf(MonOf(who)), PokemonAnimations.ReachOf(MonOf(other)));
        var far = Math.Max(0f, MathF.Abs(to.X - from.X) - own * 0.8f - its * 0.55f - 12f);
        var now = Of(who);
        if (now == null)
            Runners.Add(now = new Runner { Who = who });
        now.From = now.Part == Part.Back ? Place(now).X * now.Way : now.Part == Part.There ? now.Far : 0f;
        now.Way = to.X >= from.X ? 1 : -1;
        now.Far = misses ? far * 0.7f : far;
        now.Heavy = own > 46f;
        now.Hop = now.Heavy ? 3f : 15f;
        now.Trips = misses;
        now.Stays = blow + (!misses && ManyBlows.Contains((MoveID)move) ? WaitsForMore : Lingers);
        (now.Part, now.Time, now.Length) = (Part.Runs, 0, ticks);
        if (ticks < RunTicks)
            return ticks;
        Puff(from, now.Way, 7);
        SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack with { Volume = 0.35f, Pitch = 0.6f, MaxInstances = 2 }, from);
        return ticks;
    }

    private static PokemonData MonOf(IBattleProvider who) => who switch
    {
        TerramonPlayer player => player.ActivePetProjectile?.Data,
        TrainerNPC trainer => trainer.BattlePokemon,
        PokemonNPC wild => wild.Data,
        _ => null
    };

    private static void GoBack(Runner runner)
    {
        if (runner.Part == Part.Back)
            return;
        runner.From = Place(runner).X * runner.Way;
        (runner.Part, runner.Time) = (Part.Back, 0);
    }

    // How far from its place it's drawn
    private static Vector2 Place(Runner runner)
    {
        switch (runner.Part)
        {
            case Part.Runs:
            {
                var t = Math.Min(1f, runner.Time / (float)runner.Length);
                // One more blow: back a little, and in again
                if (runner.Length < RunTicks)
                    return new Vector2((runner.Far - 13f * MathF.Sin(t * MathF.PI)) * runner.Way, 0f);
                const float gathers = 0.3f;
                if (t < gathers)
                    return new Vector2((runner.From - 9f * MathF.Sin(t / gathers * MathHelper.PiOver2)) * runner.Way, 0f);
                var u = (t - gathers) / (1f - gathers);
                return new Vector2(MathHelper.Lerp(runner.From - 9f, runner.Far, MathF.Pow(u, 1.7f)) * runner.Way, -runner.Hop * MathF.Sin(u * MathF.PI));
            }
            case Part.There:
                return new Vector2((runner.Far + (runner.Trips ? 0f : 7f * MathF.Exp(-runner.Time * 0.3f))) * runner.Way, 0f);
            default:
            {
                var t = Math.Min(1f, runner.Time / (float)BackTicks);
                return new Vector2(MathHelper.Lerp(runner.From, 0f, 1f - (1f - t) * (1f - t)) * runner.Way, -runner.Hop * 1.5f * MathF.Sin(t * MathF.PI));
            }
        }
    }

    /// <summary>
    ///     How far from its place someone's Pokémon is drawn, in the world's pixels.
    /// </summary>
    public static Vector2 OffsetOf(IBattleProvider who) => Runners.Count > 0 && Of(who) is { } runner ? Place(runner) : Vector2.Zero;

    /// <summary>
    ///     The last blow of a move has just landed.
    /// </summary>
    public static void Landed()
    {
        foreach (var runner in Runners)
        {
            if (runner.Part == Part.There)
                runner.Stays = Math.Min(runner.Stays, runner.Time + Lingers);
        }
    }

    /// <summary>
    ///     Whoever is still over there goes back to its place: something else is about to happen.
    /// </summary>
    public static void Return()
    {
        foreach (var runner in Runners)
            GoBack(runner);
    }

    public static void Clear() => Runners.Clear();

    public static void Update()
    {
        for (var i = Runners.Count - 1; i >= 0; i--)
        {
            var runner = Runners[i];
            if (!Local(runner.Who))
            {
                Runners.RemoveAt(i);
                continue;
            }

            runner.Time++;
            switch (runner.Part)
            {
                case Part.Runs when runner.Time >= runner.Length:
                    if (runner.Heavy && runner.Length >= RunTicks && MoveVisuals.Position(runner.Who) is { } at)
                    {
                        // The ground feels the big ones
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, Vector2.UnitY, 4f, 9f, 14, 1200f, "PokerrariaLunge"));
                        Puff(at + Place(runner), runner.Way, 6);
                    }

                    (runner.Part, runner.Time) = (Part.There, 0);
                    break;
                case Part.Runs when runner.Length >= RunTicks && runner.Time > runner.Length / 3 && MoveVisuals.Position(runner.Who) is { } from:
                    // The air it leaves behind
                    for (var k = 0; k < 2; k++)
                    {
                        MoveShows.Fx.Motes.Add(new Mote
                        {
                            Look = Look.Line, At = from + Place(runner) + new Vector2(-runner.Way * Main.rand.NextFloat(4f, 22f), Main.rand.NextFloat(-18f, 14f)), Move = new Vector2(runner.Way * 3f, 0f),
                            Drag = 0.86f, Length = 12f, Size = 2f, Color = new Color(200, 220, 255) * 0.7f, Light = true
                        });
                    }

                    break;
                case Part.There when runner.Time >= runner.Stays:
                    GoBack(runner);
                    break;
                case Part.Back when runner.Time >= BackTicks:
                    if (MoveVisuals.Position(runner.Who) is { } home)
                        Puff(home, -runner.Way, 3);
                    Runners.RemoveAt(i);
                    break;
            }
        }
    }

    private static void Puff(Vector2 middle, int way, int many)
    {
        var feet = BattleStage.Ground(middle + new Vector2(0f, 24f));
        for (var i = 0; i < many; i++)
        {
            MoveShows.Fx.Motes.Add(new Mote
            {
                Look = Look.Puff, At = feet + new Vector2(Main.rand.NextFloat(-14f, 14f), -Main.rand.NextFloat(0f, 5f)), Move = new Vector2(-way * Main.rand.NextFloat(0.5f, 2.6f), -Main.rand.NextFloat(0.1f, 0.9f)),
                Drag = 0.92f, Length = Main.rand.NextFloat(16f, 28f), Size = 2f, Color = new Color(232, 226, 214) * 0.8f
            });
        }
    }
}
