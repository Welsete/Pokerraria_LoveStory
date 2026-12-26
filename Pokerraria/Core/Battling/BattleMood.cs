using Pokerraria.Content.Configs;
using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core.Loaders;
using Pokerraria.Helpers;
using Pokerraria.ID;
using ReLogic.Content;
using Showdown.NET.Definitions;
using Terraria.Audio;

namespace Pokerraria.Core.Battling;

/// <summary>
///     Shows what lasts in the local player's battle around those who fight: changed stats, conditions, walls and traps, the
///     weather and the ground (see <see cref="MoodFx" />). It follows what the battle has shown so far, never what it
///     already knows (see <see cref="BattlePlayback" />). Everyone else's battles have the simpler <see cref="ArenaEffects" />.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BattleMood : ModSystem
{
    internal static readonly MoodFx Fx = new();

    private static readonly PokemonData[] Who = new PokemonData[2];
    private static readonly StatID[] Stats = [StatID.Atk, StatID.Def, StatID.SpA, StatID.SpD, StatID.Spe, StatStages.Accuracy, StatStages.Evasion];

    // What's the Pokémon's own, and leaves with it
    private const MoodFx.Cover Its = MoodFx.Cover.Vines | MoodFx.Cover.Daze | MoodFx.Cover.Focus;

    private static MoodFx.Climate _weather;
    private static MoodFx.Ground _ground;
    private static readonly MoodFx.Cover[] Covers = new MoodFx.Cover[2];

    private static readonly SoundStyle Up = new("Pokerraria/Sounds/battle_stat_up") { Volume = 0.55f, MaxInstances = 2 }, Down = new("Pokerraria/Sounds/battle_stat_down") { Volume = 0.55f, MaxInstances = 2 },
        Wall = new("Pokerraria/Sounds/battle_wall") { Volume = 0.5f }, Change = new("Pokerraria/Sounds/battle_ground") { Volume = 0.55f }, Storm = new("Pokerraria/Sounds/battle_weather") { Volume = 0.5f };

    /// <summary>
    ///     Whether what happens to this participant's Pokémon is shown here.
    /// </summary>
    public static bool Shows(IBattleProvider provider)
        => !Main.dedServ && BattleStage.Open && provider != null && BattleClient.LocalClient is { } client && (provider == client.Provider || provider == client.Foe);

    /// <summary>
    ///     How this participant's Pokémon stands there, if it's one of the two shown here.
    /// </summary>
    internal static MoodFx.Body BodyOf(IBattleProvider provider)
        => !Shows(provider) ? null : provider == BattleClient.LocalClient.Provider ? Fx.Own : Fx.Foe;

    /// <summary>
    ///     Whether this is the battle shown here.
    /// </summary>
    internal static bool Shows(BattleField field) => BattleStage.Open && field != null && field == BattleClient.LocalClient?.Battle;

    public override void Unload()
    {
        Fx.Clear();
        MoodPaint.Sheet = null;
    }

    public override void ClearWorld() => Forget();

    public override void OnWorldUnload() => Forget();

    private static void Forget()
    {
        Fx.Clear();
        Array.Clear(Who);
        Array.Clear(Covers);
        (_weather, _ground) = (MoodFx.Climate.None, MoodFx.Ground.None);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
            return;
        var client = BattleClient.LocalClient;
        var field = client?.Battle;
        var open = BattleStage.Open && field is { A: not null, B: not null, LocalSideIndex: > 0 };
        Fx.Calm = ClientConfig.Instance.ReducedMotion;
        if (open)
        {
            var own = field.LocalSideIndex;
            Follow(0, Fx.Own, BattleStage.Fx.Own, BattleStage.Fx.Foe, field, field[own]);
            Follow(1, Fx.Foe, BattleStage.Fx.Foe, BattleStage.Fx.Own, field, field[3 - own]);
            Fx.Middle = new Vector2((Fx.Own.Feet.X + Fx.Foe.Feet.X) * 0.5f, (Fx.Own.Feet.Y + Fx.Foe.Feet.Y) * 0.5f);
            (Fx.Far, Fx.Near) = BattleCourt.Flat ? (BattleCourt.Far, BattleCourt.Near) : (0f, MoodPaint.Lip);
            Place(BattlePlayback.ShownField(field));
        }
        else if (Who[0] != null || Who[1] != null)
        {
            Array.Clear(Who);
            Array.Clear(Covers);
            (_weather, _ground) = (MoodFx.Climate.None, MoodFx.Ground.None);
        }

        if (!open && !Fx.Any)
            return;
        // Only what the screen shows, and a little more: the camera moves
        var zoom = Main.GameViewMatrix.Zoom;
        var seen = new Vector2(Main.screenWidth / zoom.X, Main.screenHeight / zoom.Y);
        var middle = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) / 2f;
        Fx.View = new Rectangle((int)(middle.X - seen.X / 2f) - 40, (int)(middle.Y - seen.Y / 2f) - 40, (int)seen.X + 80, (int)seen.Y + 80);
        Fx.Update(open);
        Shine();
    }

    private static void Follow(int side, MoodFx.Body body, BattleFx.Spot spot, BattleFx.Spot other, BattleField field, BattleSide of)
    {
        body.On = spot.On;
        (body.Feet, body.Radius) = (spot.Feet, spot.Radius);
        body.Way = other.Feet.X >= spot.Feet.X ? 1 : -1;
        var mon = (side == 0 ? TestBattleUI.PlayerPanel : TestBattleUI.FoePanel).DisplayedMon;
        if (mon != Who[side])
        {
            Fx.Forget(body);
            Who[side] = mon;
            body.Tall = HeightOf(mon);
            // Whatever it already had isn't news
            body.Ill = AilmentOf(mon);
        }

        if (mon == null)
            return;
        var stages = BattlePlayback.ShownBoosts(mon);
        for (var i = 0; i < Stats.Length; i++)
            body.Stages[i] = stages[Stats[i]];
        var ill = AilmentOf(mon);
        if (ill != body.Ill)
        {
            body.Ill = ill;
            if (ill != MoodFx.Ailment.None && body.On)
            {
                Fx.Catch(body, ill);
                Hear(ill, body.Middle);
            }
        }

        var has = CoversOf(BattlePlayback.ShownSide(field, of));
        // Those of the Pokémon itself aren't told one by one, so they wait until the whole turn is
        if (!BattlePlayback.IsBusy(field) && of != null)
        {
            ref var own = ref of.ActivePokemon;
            body.Has = body.Has & ~Its | (own.Seeded ? MoodFx.Cover.Vines : 0) | (own.Confused ? MoodFx.Cover.Daze : 0) | (own.Focused ? MoodFx.Cover.Focus : 0);
        }

        body.Has = body.Has & Its | has;
        var fresh = has & ~Covers[side];
        Covers[side] = has;
        if ((fresh & (MoodFx.Cover.Reflect | MoodFx.Cover.LightScreen | MoodFx.Cover.Safeguard | MoodFx.Cover.Mist)) != 0)
            SoundEngine.PlaySound(Wall, body.Middle);
        if ((fresh & (MoodFx.Cover.Stones | MoodFx.Cover.Spikes | MoodFx.Cover.ToxicSpikes | MoodFx.Cover.Web)) != 0)
            SoundEngine.PlaySound(SoundID.DeerclopsRubbleAttack with { Volume = 0.45f, Pitch = 0.5f }, body.Middle);
        if ((fresh & MoodFx.Cover.Tailwind) != 0)
            SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack with { Volume = 0.5f, Pitch = 0.5f }, body.Middle);
    }

    private static void Place((BattleWeather Weather, FieldCondition Terrain) shown)
    {
        Fx.Weather = shown.Weather switch
        {
            BattleWeather.RainDance => MoodFx.Climate.Rain,
            BattleWeather.PrimordialSea or BattleWeather.StormSurge => MoodFx.Climate.Downpour,
            BattleWeather.SunnyDay or BattleWeather.DesolateLand => MoodFx.Climate.Sun,
            BattleWeather.Sandstorm or BattleWeather.DesertedDunes => MoodFx.Climate.Sand,
            BattleWeather.Snowscape => MoodFx.Climate.Snow,
            BattleWeather.Hail => MoodFx.Climate.Hail,
            _ => MoodFx.Climate.None
        };
        // The world already shows its own, so less of it is enough
        var own = WorldWeather.Around(Main.LocalPlayer);
        Fx.WeatherStrength = own != null && own == Fx.Weather switch { MoodFx.Climate.Rain => "raindance", MoodFx.Climate.Sand => "sandstorm", MoodFx.Climate.Snow => "snowscape", _ => null } ? 0.5f : 1f;
        Fx.Floor = shown.Terrain switch
        {
            FieldCondition.ElectricTerrain => MoodFx.Ground.Electric,
            FieldCondition.GrassyTerrain => MoodFx.Ground.Grassy,
            FieldCondition.MistyTerrain => MoodFx.Ground.Misty,
            FieldCondition.PsychicTerrain => MoodFx.Ground.Psychic,
            _ => MoodFx.Ground.None
        };
        if (Fx.Weather != _weather)
        {
            _weather = Fx.Weather;
            if (_weather != MoodFx.Climate.None)
                SoundEngine.PlaySound(Storm with { Pitch = _weather switch { MoodFx.Climate.Sun => 0.6f, MoodFx.Climate.Sand => -0.3f, MoodFx.Climate.Snow => 0.35f, _ => 0f } });
        }

        if (Fx.Floor == _ground)
            return;
        _ground = Fx.Floor;
        if (_ground != MoodFx.Ground.None)
            SoundEngine.PlaySound(Change with { Pitch = _ground switch { MoodFx.Ground.Electric => 0.3f, MoodFx.Ground.Misty => 0.1f, MoodFx.Ground.Psychic => -0.2f, _ => 0f } });
    }

    private static MoodFx.Ailment AilmentOf(PokemonData mon) => mon == null || BattlePlayback.ShownHP(mon) == 0
        ? MoodFx.Ailment.None
        : BattlePlayback.ShownStatus(mon) switch
        {
            NonVolatileStatus.Brn => MoodFx.Ailment.Burn,
            NonVolatileStatus.Psn => MoodFx.Ailment.Poison,
            NonVolatileStatus.Tox => MoodFx.Ailment.BadPoison,
            NonVolatileStatus.Par => MoodFx.Ailment.Paralysis,
            NonVolatileStatus.Slp => MoodFx.Ailment.Sleep,
            NonVolatileStatus.Frz => MoodFx.Ailment.Freeze,
            _ => MoodFx.Ailment.None
        };

    private static MoodFx.Cover CoversOf(uint conditions)
    {
        var has = MoodFx.Cover.None;
        foreach (var (condition, cover) in (ReadOnlySpan<(SideCondition, MoodFx.Cover)>)
                 [
                     (SideCondition.Reflect, MoodFx.Cover.Reflect), (SideCondition.LightScreen, MoodFx.Cover.LightScreen), (SideCondition.Safeguard, MoodFx.Cover.Safeguard), (SideCondition.Mist, MoodFx.Cover.Mist),
                     (SideCondition.Tailwind, MoodFx.Cover.Tailwind), (SideCondition.StealthRock, MoodFx.Cover.Stones), (SideCondition.GMaxVolcalith, MoodFx.Cover.Stones), (SideCondition.Spikes, MoodFx.Cover.Spikes),
                     (SideCondition.GMaxSteelsurge, MoodFx.Cover.Spikes), (SideCondition.ToxicSpikes, MoodFx.Cover.ToxicSpikes), (SideCondition.StickyWeb, MoodFx.Cover.Web)
                 ])
            has |= (conditions & 1u << (int)condition) != 0 ? cover : 0;
        return has;
    }

    // About how tall it is where it stands
    private static float HeightOf(PokemonData mon)
    {
        if (mon == null)
            return 48f;
        var tall = PokemonEntityLoader.IDToNPCType?.TryGetValue(mon.ID, out var type) == true && ContentSamples.NpcsByNetId.TryGetValue(type, out var sample) ? sample.height : 40f;
        return MathHelper.Clamp(Math.Max(tall * 1.1f * (mon.Stout?.Size ?? 1f), PokemonAnimations.ReachOf(mon) * 1.35f), 36f, 118f);
    }

    /// <summary>
    ///     Its stats changed.
    /// </summary>
    internal static void StatsChanged(bool own, StatStages before, StatStages after)
    {
        Span<int> by = stackalloc int[Stats.Length];
        var all = 0;
        for (var i = 0; i < by.Length; i++)
            all += by[i] = after[Stats[i]] - before[Stats[i]];
        var body = own ? Fx.Own : Fx.Foe;
        Fx.Change(body, by);
        SoundEngine.PlaySound((all >= 0 ? Up : Down) with { Pitch = MathHelper.Clamp((Math.Abs(all) - 1) * 0.08f, 0f, 0.3f) }, body.Middle);
    }

    /// <summary>
    ///     It lost HP to a blow, or to something it has.
    /// </summary>
    internal static void Hurt(bool own, bool blow, string from)
    {
        var body = own ? Fx.Own : Fx.Foe;
        if (blow)
            Fx.Strike(body);
        else if (from == "LeechSeed")
            Fx.Drain(body);
    }

    private static void Hear(MoodFx.Ailment what, Vector2 at)
    {
        var sound = what switch
        {
            MoodFx.Ailment.Burn => SoundID.Item20 with { Volume = 0.8f, Pitch = -0.2f },
            MoodFx.Ailment.Poison or MoodFx.Ailment.BadPoison => SoundID.Item85 with { Volume = 0.9f, Pitch = -0.4f },
            MoodFx.Ailment.Paralysis => SoundID.Item93 with { Volume = 0.8f },
            MoodFx.Ailment.Sleep => SoundID.Item35 with { Volume = 0.6f, Pitch = -0.5f },
            _ => SoundID.Item30 with { Volume = 0.8f }
        };
        SoundEngine.PlaySound(sound, at);
    }

    // What of it lights up the world
    private static void Shine()
    {
        foreach (var who in (ReadOnlySpan<MoodFx.Body>)[Fx.Own, Fx.Foe])
        {
            if (who.Ill == MoodFx.Ailment.Burn)
                Lighting.AddLight(who.Middle, 0.7f, 0.35f, 0.12f);
            if ((who.Has & (MoodFx.Cover.Reflect | MoodFx.Cover.LightScreen | MoodFx.Cover.Safeguard)) != 0)
                Lighting.AddLight(who.Middle + new Vector2(who.Way * 40f, 0f), 0.4f, 0.4f, 0.5f);
        }

        var (r, g, b) = _ground switch { MoodFx.Ground.Electric => (0.5f, 0.48f, 0.2f), MoodFx.Ground.Grassy => (0.2f, 0.45f, 0.15f), MoodFx.Ground.Misty => (0.45f, 0.28f, 0.42f), MoodFx.Ground.Psychic => (0.42f, 0.18f, 0.5f), _ => (0f, 0f, 0f) };
        if (_ground == MoodFx.Ground.None && _weather != MoodFx.Climate.Sun)
            return;
        if (_weather == MoodFx.Climate.Sun)
            (r, g, b) = (r + 0.5f, g + 0.4f, b + 0.2f);
        for (var x = -Fx.Half; x <= Fx.Half; x += 60f)
            Lighting.AddLight(Fx.Middle + new Vector2(x, -10f), r, g, b);
    }

    #region Drawing (called by BattleStage)

    private static void Prepare() => MoodPaint.Sheet ??= ModContent.Request<Texture2D>("Pokerraria/Assets/Effects/Moods", AssetRequestMode.ImmediateLoad).Value;

    internal static void DrawBehind(SpriteBatch batch)
    {
        if (!Fx.Any)
            return;
        Prepare();
        Fx.DrawBehind(batch, BattleLook.Time);
    }

    internal static void DrawFront(SpriteBatch batch)
    {
        if (!Fx.Any)
            return;
        Prepare();
        Fx.DrawFront(batch, BattleLook.Time);
    }

    #endregion
}
