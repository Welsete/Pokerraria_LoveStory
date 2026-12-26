using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Showdown.NET.Definitions;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     The plate of one of the Pokémon in the local player's battle, following what the battle has shown so far (see
///     <see cref="BattlePlayback" />). How it looks and moves is in <see cref="BattlePlate" />.
/// </summary>
public sealed class ParticipantPanel(bool foe)
{
    private static readonly StatID[] ShownStats = [StatID.Atk, StatID.Def, StatID.SpA, StatID.SpD, StatID.Spe, StatStages.Accuracy, StatStages.Evasion];

    private readonly BattlePlate _plate = new(foe);
    private readonly List<(string Stat, int Stage)> _boosts = [];
    private readonly int[] _balls = new int[6];
    private PokemonData _last;
    private int _ballsOut;

    /// <summary>
    ///     The Pokémon this side has out in the battle.
    /// </summary>
    public PokemonData CurrentMon;

    /// <summary>
    ///     The Pokémon to show: <see cref="CurrentMon" />, unless the battle is still showing the turn in which it was
    ///     sent out.
    /// </summary>
    public PokemonData DisplayedMon
    {
        get
        {
            var client = BattleClient.LocalClient;
            var battle = client?.Battle;
            if (battle?.A == null || battle.B == null)
                return CurrentMon;
            var local = battle.LocalSideIndex;
            if (local == 0)
                return CurrentMon;
            return BattlePlayback.TryGetShownActive(battle, foe ? 3 - local : local, out var shown)
                ? shown
                : CurrentMon;
        }
    }

    /// <summary>
    ///     The team whose Poké Balls go under it. A function that returns null (against a wild Pokémon) hides them.
    /// </summary>
    public Func<IReadOnlyList<PokemonData>> Party;

    /// <summary>
    ///     The fraction of HP its bar shows.
    /// </summary>
    public float HPPart => _plate.HpPart;

    public int Height => _plate.Height;

    public void Reset()
    {
        _plate.Reset();
        _last = null;
        _ballsOut = 0;
    }

    /// <summary>
    ///     One tick.
    /// </summary>
    /// <param name="open">Whether the battle is on the screen, or on its way out.</param>
    public void Update(bool open)
    {
        var values = default(BattlePlate.Values);
        if (open)
        {
            var mon = DisplayedMon;
            if (mon != null)
                values = ValuesOf(mon);
            if (mon != _last)
            {
                _last = mon;
                // Shiny Pokémon twinkle when they come into the battle, like in the main games
                if (mon is { IsShiny: true })
                    SoundEngine.PlaySound(in TerramonSoundID.ShinySparkle);
            }

            _plate.Team = BallsOf(Party?.Invoke());
        }

        _plate.Update(values, open, BattlePlayback.HPDrainPerTick);
        if (foe)
            return;
        if (_plate.LeveledUp)
            BattleStage.LeveledUp();
        // Only the player's own Poké Balls ping, so the sounds don't play twice
        if (open && _plate.BallsOut > _ballsOut)
            SoundEngine.PlaySound(_plate.Team?[_plate.BallsOut - 1] >= 0 ? TerramonSoundID.BattlePing : TerramonSoundID.BattlePingEmpty);
        _ballsOut = _plate.BallsOut;
    }

    private BattlePlate.Values ValuesOf(PokemonData mon)
    {
        var hp = BattlePlayback.ShownHP(mon);
        var (level, exp) = BattlePlayback.ShownExp(mon);
        var types = mon.Schema.Types;
        var status = hp == 0 ? NonVolatileStatus.Fnt : BattlePlayback.ShownStatus(mon);

        // Stat changes, in order
        _boosts.Clear();
        var stages = BattlePlayback.ShownBoosts(mon);
        foreach (var stat in ShownStats)
        {
            if (stages[stat] != 0)
                _boosts.Add((Language.GetTextValue($"Mods.Pokerraria.GUI.Summary.Stat.{StatStages.NameOf(stat)}"), stages[stat]));
        }

        return new BattlePlate.Values
        {
            Who = mon,
            Hp = hp,
            MaxHp = BattlePlayback.ShownMaxHP(mon),
            Level = level,
            ExpPart = ExpPart(mon, level, exp),
            Info = new BattleScreenPaint.PlateInfo
            {
                Name = mon.DisplayName,
                LevelLabel = Language.GetTextValue("Mods.Pokerraria.Battle.LevelLabel"),
                Status = StatusLabel(status),
                StatusColor = StatusVisuals.ColorOf(status) ?? new Color(200, 70, 70),
                Trim = types[0].GetColor(),
                SecondTrim = types[^1].GetColor(),
                Emblem = EmblemOf(types[0]),
                SecondEmblem = types.Count > 1 ? EmblemOf(types[1]) : -1,
                Gender = (int)mon.Gender - 1,
                Shiny = mon.IsShiny,
                ShowExp = !foe,
                Marks = foe ? BattleShell.MarksOf(mon) : null,
                Boosts = _boosts
            }
        };
    }

    // How far it is on its way to the next level
    private static float ExpPart(PokemonData mon, int level, int exp)
    {
        if (level >= Pokerraria.MaxPokemonLevel)
            return 1f;
        var from = ExperienceLookupTable.GetLevelTotalExp(level, mon.Schema.GrowthRate);
        var to = ExperienceLookupTable.GetLevelTotalExp(level + 1, mon.Schema.GrowthRate);
        return to <= from ? 0f : Math.Clamp((exp - from) / (float)(to - from), 0f, 1f);
    }

    /// <summary>
    ///     A type's place among the drawings of <see cref="BattlePaint.DrawEmblem" />.
    /// </summary>
    internal static int EmblemOf(PokemonType type) => type is >= PokemonType.Normal and <= PokemonType.Fairy ? (int)type - 1 : 0;

    /// <summary>
    ///     The short name of a status (PSN, BRN...), or null for none.
    /// </summary>
    internal static string StatusLabel(NonVolatileStatus status)
    {
        var key = $"Mods.Pokerraria.GUI.BattleLog.StatusShort.{status}";
        return status != NonVolatileStatus.None && Language.Exists(key) ? Language.GetTextValue(key) : null;
    }

    private int[] BallsOf(IReadOnlyList<PokemonData> party)
    {
        if (party == null)
            return null;
        for (var i = 0; i < _balls.Length; i++)
        {
            var mon = i < party.Count ? party[i] : null;
            _balls[i] = mon == null ? -1 : BattlePlayback.ShownHP(mon) == 0 || BattlePlayback.ShownStatus(mon) == NonVolatileStatus.Fnt ? 0 : 1;
        }

        return _balls;
    }

    /// <summary>
    ///     Draws it by its side of the screen, its top at <paramref name="y" /> (screen pixels).
    /// </summary>
    internal void Draw(SpriteBatch batch, int y, int s) => _plate.Draw(batch, BattleLook.Width, y, s, BattleLook.Time, BattleLook.Ball);
}
