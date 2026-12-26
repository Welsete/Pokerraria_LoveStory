using ReLogic.Content;
using Pokerraria.Content.Configs;
using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;

namespace Pokerraria.Core.Battling;

/// <summary>
///     What the moves light up around them, over their own drawings (see <see cref="MoveVisuals" />): tornadoes, beams,
///     lightning from the sky, the ground breaking, jets of fire or water, trails... and what each type leaves where it
///     hits. The drawing is in <see cref="PowerFx" />; this decides what goes with each move, and when. Nothing here holds
///     the battle back: its pace is <see cref="BattlePlayback" />'s.
/// </summary>
[Autoload(Side = ModSide.Client)]
internal sealed class MoveShows : ModSystem
{
    private enum Show : byte { None, Beam, Tornado, SkyBolts, Bolts, Crackle, Quake, Explosion, Jet, Mind, Drain, Focus }

    /// <summary>
    ///     The moves with something of their own, and how big it is (1 is a strong move's).
    /// </summary>
    private static readonly Dictionary<MoveID, (Show Show, float Size)> Shows = new()
    {
        [MoveID.HyperBeam] = (Show.Beam, 1.3f), [MoveID.SolarBeam] = (Show.Beam, 1.2f), [MoveID.IceBeam] = (Show.Beam, 0.9f), [MoveID.FlashCannon] = (Show.Beam, 0.95f),
        [MoveID.Psybeam] = (Show.Beam, 0.7f), [MoveID.ChargeBeam] = (Show.Beam, 0.7f), [MoveID.AuroraBeam] = (Show.Beam, 0.75f), [MoveID.SignalBeam] = (Show.Beam, 0.75f),
        [MoveID.MeteorBeam] = (Show.Beam, 1.2f), [MoveID.SteelBeam] = (Show.Beam, 1.3f), [MoveID.PrismaticLaser] = (Show.Beam, 1.4f), [MoveID.LightOfRuin] = (Show.Beam, 1.4f),
        [MoveID.MoongeistBeam] = (Show.Beam, 1.1f), [MoveID.TriAttack] = (Show.Beam, 0.8f),

        [MoveID.Gust] = (Show.Tornado, 0.45f), [MoveID.Twister] = (Show.Tornado, 0.8f), [MoveID.Hurricane] = (Show.Tornado, 1.2f), [MoveID.Whirlwind] = (Show.Tornado, 0.9f),
        [MoveID.FireSpin] = (Show.Tornado, 0.6f), [MoveID.MagmaStorm] = (Show.Tornado, 1.1f), [MoveID.Whirlpool] = (Show.Tornado, 0.6f), [MoveID.SandTomb] = (Show.Tornado, 0.6f),
        [MoveID.LeafTornado] = (Show.Tornado, 0.75f), [MoveID.BleakwindStorm] = (Show.Tornado, 1.2f), [MoveID.SandsearStorm] = (Show.Tornado, 1.1f), [MoveID.Aeroblast] = (Show.Tornado, 1.1f),

        [MoveID.Thunder] = (Show.SkyBolts, 1.2f), [MoveID.WildboltStorm] = (Show.SkyBolts, 1.2f), [MoveID.ThunderCage] = (Show.SkyBolts, 1f),
        [MoveID.Thunderbolt] = (Show.Bolts, 1f), [MoveID.ThunderShock] = (Show.Bolts, 0.5f), [MoveID.ShockWave] = (Show.Bolts, 0.7f), [MoveID.VoltSwitch] = (Show.Bolts, 0.8f),
        [MoveID.ZapCannon] = (Show.Bolts, 1.2f), [MoveID.ParabolicCharge] = (Show.Bolts, 0.8f), [MoveID.ElectroBall] = (Show.Bolts, 0.6f),
        [MoveID.Discharge] = (Show.Crackle, 1f), [MoveID.WildCharge] = (Show.Crackle, 0.9f), [MoveID.VoltTackle] = (Show.Crackle, 1.2f), [MoveID.Spark] = (Show.Crackle, 0.6f), [MoveID.Charge] = (Show.Crackle, 0.6f),

        [MoveID.Earthquake] = (Show.Quake, 1.3f), [MoveID.Magnitude] = (Show.Quake, 1f), [MoveID.Bulldoze] = (Show.Quake, 0.75f), [MoveID.Fissure] = (Show.Quake, 1.5f), [MoveID.EarthPower] = (Show.Quake, 1f),
        [MoveID.HighHorsepower] = (Show.Quake, 0.85f), [MoveID.StompingTantrum] = (Show.Quake, 0.8f), [MoveID.PrecipiceBlades] = (Show.Quake, 1.5f), [MoveID.StoneEdge] = (Show.Quake, 1f),

        [MoveID.Explosion] = (Show.Explosion, 2.3f), [MoveID.SelfDestruct] = (Show.Explosion, 1.9f), [MoveID.MistyExplosion] = (Show.Explosion, 1.8f), [MoveID.MindBlown] = (Show.Explosion, 1.7f),
        [MoveID.FinalGambit] = (Show.Explosion, 1.4f), [MoveID.Eruption] = (Show.Explosion, 1.5f),

        [MoveID.Flamethrower] = (Show.Jet, 1f), [MoveID.Overheat] = (Show.Jet, 1.4f), [MoveID.HeatWave] = (Show.Jet, 1.2f), [MoveID.Incinerate] = (Show.Jet, 0.8f), [MoveID.BlastBurn] = (Show.Jet, 1.4f),
        [MoveID.BurnUp] = (Show.Jet, 1.3f), [MoveID.DragonBreath] = (Show.Jet, 0.8f), [MoveID.DragonPulse] = (Show.Jet, 0.9f), [MoveID.WaterGun] = (Show.Jet, 0.5f), [MoveID.HydroPump] = (Show.Jet, 1.2f),
        [MoveID.HydroCannon] = (Show.Jet, 1.4f), [MoveID.BubbleBeam] = (Show.Jet, 0.6f), [MoveID.PowderSnow] = (Show.Jet, 0.5f), [MoveID.IcyWind] = (Show.Jet, 0.7f), [MoveID.Blizzard] = (Show.Jet, 1.3f),
        [MoveID.LeafStorm] = (Show.Jet, 1.3f), [MoveID.PetalDance] = (Show.Jet, 0.9f), [MoveID.MagicalLeaf] = (Show.Jet, 0.5f), [MoveID.RazorLeaf] = (Show.Jet, 0.4f), [MoveID.Acid] = (Show.Jet, 0.4f),
        [MoveID.SludgeWave] = (Show.Jet, 1f), [MoveID.Smog] = (Show.Jet, 0.4f), [MoveID.DarkPulse] = (Show.Jet, 0.9f), [MoveID.AirCutter] = (Show.Jet, 0.5f), [MoveID.AirSlash] = (Show.Jet, 0.6f),
        [MoveID.Swift] = (Show.Jet, 0.5f), [MoveID.OminousWind] = (Show.Jet, 0.6f), [MoveID.SilverWind] = (Show.Jet, 0.6f), [MoveID.SandAttack] = (Show.Jet, 0.3f), [MoveID.MudSlap] = (Show.Jet, 0.3f),

        [MoveID.Psychic] = (Show.Mind, 1.1f), [MoveID.Confusion] = (Show.Mind, 0.6f), [MoveID.Extrasensory] = (Show.Mind, 0.9f), [MoveID.FutureSight] = (Show.Mind, 1.2f), [MoveID.Psyshock] = (Show.Mind, 0.8f),
        [MoveID.Hypnosis] = (Show.Mind, 0.7f), [MoveID.ConfuseRay] = (Show.Mind, 0.6f), [MoveID.Kinesis] = (Show.Mind, 0.5f),

        [MoveID.Absorb] = (Show.Drain, 0.5f), [MoveID.MegaDrain] = (Show.Drain, 0.7f), [MoveID.GigaDrain] = (Show.Drain, 1f), [MoveID.LeechLife] = (Show.Drain, 0.8f), [MoveID.DreamEater] = (Show.Drain, 1f),
        [MoveID.DrainPunch] = (Show.Drain, 0.7f),

        [MoveID.FocusEnergy] = (Show.Focus, 1f)
    };

    private static readonly SoundStyle Focusing = new("Pokerraria/Sounds/battle_focus") { Volume = 0.75f };

    private sealed class Act
    {
        public Show Show;
        public float Size;
        public int Type, Time, Impact, Length;
        public bool Miss, Status;
        public IBattleProvider User, Target;
    }

    internal static readonly PowerFx Fx = new();

    private static readonly List<Act> Acts = [];

    private static bool Calm => ClientConfig.Instance.ReducedMotion;

    public override void Unload()
    {
        Fx.Clear();
        Acts.Clear();
        Motes.Sheet = PowerPaint.Glows = null;
    }

    public override void ClearWorld()
    {
        Fx.Clear();
        Acts.Clear();
    }

    public override void OnWorldUnload() => ClearWorld();

    /// <summary>
    ///     Gives the painters their pictures, once.
    /// </summary>
    internal static void Prepare()
    {
        Motes.Sheet ??= ModContent.Request<Texture2D>("Pokerraria/Assets/Effects/Motes", AssetRequestMode.ImmediateLoad).Value;
        PowerPaint.Glows ??= ModContent.Request<Texture2D>("Pokerraria/Assets/Effects/Glow", AssetRequestMode.ImmediateLoad).Value;
    }

    /// <summary>
    ///     Whether the drawing of a move is left out because what's here takes its place: all of it (tornadoes), or only
    ///     its beam.
    /// </summary>
    internal static bool Replaces(ushort move, bool beam)
        => Shows.TryGetValue((MoveID)move, out var show) && show.Show switch
        {
            Show.Tornado or Show.Focus => true,
            Show.Beam or Show.Jet => beam,
            _ => false
        };

    /// <summary>
    ///     When a move that takes the time of its own show is seen doing what it does, in ticks after it starts. 0 for all
    ///     the others.
    /// </summary>
    internal static int Peak(ushort move) => Shows.TryGetValue((MoveID)move, out var show) && show.Show == Show.Focus ? (int)PowerPaint.FocusLock : 0;

    /// <summary>
    ///     A move starts.
    /// </summary>
    /// <param name="impact">When it's seen hitting, in ticks from now.</param>
    internal static void Begin(IBattleProvider user, IBattleProvider target, ushort move, PokemonType type, MoveCategory category, bool miss, int impact)
    {
        var (show, size) = Shows.GetValueOrDefault((MoveID)move);
        if (show == Show.None && category != MoveCategory.Status)
            return;
        Acts.Add(new Act
        {
            Show = show, Size = size, Type = ParticipantPanel.EmblemOf(type), Impact = impact, Miss = miss, User = user, Target = target, Status = category == MoveCategory.Status,
            Length = impact + (show switch { Show.Drain => 34, Show.SkyBolts => 24, Show.Jet => 12, Show.None => 6, _ => 2 })
        });
    }

    /// <summary>
    ///     The turn a move takes to gather strength.
    /// </summary>
    internal static void Gather(IBattleProvider user, PokemonType type, int ticks)
        => Acts.Add(new Act { User = user, Target = user, Type = ParticipantPanel.EmblemOf(type), Status = true, Impact = ticks, Length = Math.Max(30, ticks) });

    /// <summary>
    ///     Something of a type flying past here. Called every tick.
    /// </summary>
    internal static void Flying(PokemonType type, Vector2 at, Vector2 move) => Elements.Trail(Fx.Motes, ParticipantPanel.EmblemOf(type), at, move, 1f);

    /// <summary>
    ///     A blow lands.
    /// </summary>
    /// <param name="last">Whether that was the end of whoever took it.</param>
    /// <param name="way">Which way it went: 1 to the right, -1 to the left.</param>
    internal static void Landed(PokemonType type, Vector2 at, float floor, BattleFx.Power power, bool last, int way)
    {
        var kind = ParticipantPanel.EmblemOf(type);
        var strength = power switch { BattleFx.Power.Weak => 0.32f, BattleFx.Power.Normal => 0.6f, BattleFx.Power.Strong => 1f, _ => 1.15f } + (last ? 0.25f : 0f);
        if (!Calm)
            Fx.Blast(at, kind, 0.28f + 0.72f * strength);
        Elements.Flare(Fx.Motes, kind, at, floor, Calm ? strength * 0.4f : strength);
        Elements.Leave(Fx.Motes, kind, at, floor, Calm ? strength * 0.5f : strength, way);
        switch (kind)
        {
            case Elements.Fire:
                ScreenWarp.Heat(at - new Vector2(0f, 16f), 84f + 40f * strength, 80, 0.7f + 0.5f * strength);
                break;
            case Elements.Electric:
                for (var i = 0; i < 2 + 3 * strength; i++)
                    Fx.Bolt(at + Main.rand.NextVector2Circular(46f, 36f), at + Main.rand.NextVector2Circular(12f, 14f), kind, 0.6f, 9f, 6f + i * 7f);
                break;
            case Elements.Psychic:
                ScreenWarp.Swirl(at, 100f, 40, 0.8f * strength);
                break;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
            return;
        for (var i = Acts.Count - 1; i >= 0; i--)
        {
            var act = Acts[i];
            if (!Step(act) || ++act.Time > act.Length)
                Acts.RemoveAt(i);
        }

        if (Fx.Any)
            Fx.Update();
    }

    private static void Shake(Vector2 at, float strength, int ticks)
    {
        if (!Calm)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, Vector2.UnitY, strength, 9f, ticks, 1200f, "PokerrariaMoveShow"));
    }

    /// <summary>
    ///     One tick of what goes with a move. Returns false if it can't go on.
    /// </summary>
    private static bool Step(Act act)
    {
        if (MoveVisuals.Position(act.User) is not { } from)
            return false;
        var to = MoveVisuals.Position(act.Target) ?? from + new Vector2(64f, 0f);
        var way = to.X >= from.X ? 1 : -1;
        if (act.Miss)
            to += new Vector2(way * 74f, -30f); // Past it
        var floor = BattleStage.Ground(to).Y;
        var feet = new Vector2(to.X, floor);
        var started = act.Time == 0;
        int type = act.Type, impact = act.Impact;

        switch (act.Show)
        {
            case Show.None:
                // It lights up around whoever does it
                if (act.Status && act.Time % 2 == 0)
                    Elements.Aura(Fx.Motes, type, BattleStage.Ground(from), 26f);
                break;

            case Show.Beam:
            {
                var opens = Math.Clamp(impact - 8, 5, 18);
                if (act.Time == Math.Max(0, impact - 6 - opens))
                    Fx.Beam(from, to, type, act.Size, opens, opens + 34f + 8f * act.Size, !act.Miss);
                if (act.Time != Math.Max(1, impact - 6))
                    break;
                SoundEngine.PlaySound(act.Size >= 1f ? SoundID.Zombie104 with { Volume = 0.32f, Pitch = 0.35f } : SoundID.Item12 with { Volume = 0.8f, Pitch = -0.35f }, from);
                ScreenWarp.Wave(from, 0.45f * act.Size);
                ScreenWarp.Heat(Vector2.Lerp(from, to, 0.5f), Vector2.Distance(from, to) * 0.75f, 44, act.Size);
                Shake(to, 5f * act.Size, 34);
                break;
            }

            case Show.Tornado:
                if (!started)
                    break;
                Fx.Tornado(feet, type, act.Size, 62f + 26f * act.Size);
                SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack with { Volume = 0.7f, Pitch = 0.25f - act.Size * 0.3f }, to);
                ScreenWarp.Swirl(feet - new Vector2(0f, 40f + 40f * act.Size), 110f + 90f * act.Size, 62 + (int)(26f * act.Size), 0.5f + 0.3f * act.Size);
                Shake(to, 3f * act.Size, 60);
                break;

            case Show.SkyBolts:
                for (var i = 0; i < 3; i++)
                {
                    if (act.Time != Math.Max(0, impact - 2) + i * 9)
                        continue;
                    Fx.Bolt(new Vector2(to.X + Main.rand.NextFloat(-90f, 90f), to.Y - 620f), feet + new Vector2((i - 1) * 12f, 0f), type, 2f, 16f);
                    ScreenWarp.Wave(feet, 0.5f * act.Size);
                    Shake(to, 7f, 14);
                    if (i == 0)
                        SoundEngine.PlaySound(SoundID.Thunder with { Volume = 0.8f }, to);
                }

                break;

            case Show.Bolts:
                if (act.Time >= impact - 8 && act.Time % 4 == 0)
                    Fx.Bolt(from + new Vector2(way * 18f, -6f), to + Main.rand.NextVector2Circular(8f, 10f), type, act.Size >= 1f ? 1.4f : 1f, 12f);
                break;

            case Show.Crackle:
                if (act.Time % 3 == 0)
                {
                    var spark = Main.rand.NextVector2CircularEdge(56f, 44f) * (0.6f + 0.5f * act.Size);
                    Fx.Bolt(from, from + spark, type, 0.8f, 9f);
                }

                break;

            case Show.Quake:
                if (act.Time != Math.Max(0, impact - 5))
                    break;
                Fx.Quake(feet, type, act.Size);
                SoundEngine.PlaySound(SoundID.DeerclopsRubbleAttack with { Volume = 0.9f }, to);
                ScreenWarp.Wave(feet, 1.1f * act.Size, 0.72f);
                Shake(to, 9f * act.Size, 34);
                break;

            case Show.Explosion:
                if (act.Time != Math.Max(0, impact - 1))
                    break;
                var middle = from;
                Fx.Blast(middle, type == Elements.Normal ? Elements.Fire : type, act.Size);
                Fx.Blast(middle, type, act.Size * 0.7f, 6f);
                Elements.Flare(Fx.Motes, Elements.Fire, middle, BattleStage.Ground(from).Y, act.Size);
                Elements.Leave(Fx.Motes, Elements.Fire, middle, BattleStage.Ground(from).Y, act.Size, 0);
                Elements.Leave(Fx.Motes, Elements.Rock, middle, BattleStage.Ground(from).Y, act.Size * 0.8f, 0);
                SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 1f, Pitch = -0.25f }, middle);
                SoundEngine.PlaySound(SoundID.Item14, middle);
                ScreenWarp.Negative(4);
                ScreenWarp.Wave(middle, act.Size);
                Shake(middle, 16f, 40);
                break;

            case Show.Jet:
                // Time enough to get there
                if (act.Time >= impact - 13)
                    Elements.Jet(Fx.Motes, type, from + new Vector2(0f, -4f), to, act.Size);
                if (type == Elements.Fire && act.Time == Math.Max(0, impact - 10))
                    ScreenWarp.Heat(Vector2.Lerp(from, to, 0.6f), Vector2.Distance(from, to) * 0.7f, 50, act.Size);
                break;

            case Show.Mind:
                if (act.Time == Math.Max(0, impact - 12))
                    ScreenWarp.Swirl(to, 90f + 60f * act.Size, 46, 1.5f * act.Size);
                if (act.Time % 3 == 0)
                    Elements.Aura(Fx.Motes, type, feet, 30f);
                break;

            case Show.Focus:
                if (started)
                {
                    var (own, foe) = (BattleMood.BodyOf(act.User), BattleMood.BodyOf(act.Target));
                    Fx.Focus(own?.Feet ?? BattleStage.Ground(from), own?.Radius ?? 34f, own?.Tall ?? 48f, foe?.Middle ?? MoveVisuals.Position(act.Target) ?? from + new Vector2(way * 90f, 0f), foe?.Radius ?? 30f);
                    SoundEngine.PlaySound(Focusing, from);
                    ScreenWarp.Pull(from, 170f, (int)PowerPaint.FocusGleam, 0.8f);
                }

                Lighting.AddLight(from, new Vector3(0.9f, 0.72f, 0.4f) * Math.Min(1f, act.Time / PowerPaint.FocusGleam));
                if (act.Time != (int)PowerPaint.FocusGleam)
                    break;
                ScreenWarp.Wave(from, 0.6f);
                Shake(from, 4f, 14);
                break;

            case Show.Drain:
                if (act.Time >= impact && !act.Miss)
                    Elements.Drain(Fx.Motes, type, to, from);
                break;
        }

        return true;
    }
}
