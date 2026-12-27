using Pokerraria.Content.GUI.Common;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.Items;
using Pokerraria.Core.Loaders;
using Pokerraria.Core.Systems;
using Pokerraria.ID;
using Terraria.Localization;

namespace Pokerraria.Content.GUI.Dex;

/// <summary>
///     What the Pokédex says about a Pokémon, already written, so its page only has to draw it.
/// </summary>
internal sealed class DexEntry
{
    public static readonly string[] StatKeys = ["HP", "Attack", "Defense", "SpAtk", "SpDef", "Speed"];

    public ushort Id { get; private init; }
    public PokedexEntryStatus Status { get; private init; }
    public bool Shiny { get; private init; }
    public DexPaint.NameLook Name;

    public string Number, Story;

    // Where it's found, and a line that says when. The ones that aren't out there have no places, only the line, and are
    // pictured in the one behind them
    public List<DexPlaces.Spot> Spots = [];
    public string Behind, When;
    public WildHour Hour;

    // How hard it is to find, null when it's never found in the wild
    public WildRarity? Rarity;
    public string RarityName, RarityHint;

    public List<PokemonAnimState> Poses = [];

    // From the first to the last of its evolutions, each with what it takes to get to it: a level or an item (neither for the
    // first). When the last ones come from the same Pokémon, all but the first of them are beside it
    public readonly List<(ushort Id, byte Level, int Item, bool Beside)> Family = [];

    // What each Pokémon can evolve into
    private static Dictionary<ushort, List<(ushort Id, byte Level, int Item)>> _ways;

    public readonly List<(AbilityID Ability, bool Hidden)> Abilities = [];
    public readonly int[] Stats = new int[6];
    public string Effort, Catch, Growth, Males, Females;
    public float Female;
    public readonly List<(MoveID Move, DexPaint.MoveLook Look)> Moves = [];

    public bool Known => Status == PokedexEntryStatus.Registered;

    public static string Text(string key, params object[] args) => Language.GetTextValue("Mods.Pokerraria.GUI.Pokedex." + key, args);

    /// <summary>
    ///     A Pokémon of the Pokédex that was at least seen.
    /// </summary>
    public static DexEntry Of(ushort id, PokedexEntryStatus status, bool shiny)
    {
        var schema = Pokerraria.DatabaseV2.GetPokemon(id);
        var known = status == PokedexEntryStatus.Registered;
        var types = schema.Types.Where(type => type != PokemonType.None).ToList();
        var entry = new DexEntry
        {
            Id = id,
            Status = status,
            Shiny = shiny,
            Number = $"{Text("NumberPrefix")} {id:000}",
            Poses = PokemonAnimations.Get(schema.Identifier)?.Anims.Keys.Order().ToList() ?? [],
            Name = new DexPaint.NameLook
            {
                Name = Pokerraria.DatabaseV2.GetLocalizedPokemonNameDirect(id),
                Line = known ? $"{Pokerraria.DatabaseV2.GetPokemonSpeciesDirect(id)}  ·  {Measures(schema)}" : Text("SeenOnly"),
                Color = types[0].GetColor(),
                Emblem = ParticipantPanel.EmblemOf(types[0]),
                Types = types.Take(2).Select(type => (TypeName(type), ParticipantPanel.EmblemOf(type), type.GetColor())).ToArray(),
                Shiny = shiny
            }
        };
        entry.AddHome(id);
        if (!known)
        {
            entry.Story = Text("SeenHint");
            return entry;
        }

        entry.Story = Pokerraria.DatabaseV2.GetPokemonDexEntryDirect(id);
        entry.Catch = $"{schema.CatchRate}/255";
        entry.Growth = Text($"GrowthRates.{schema.GrowthRate}");

        // The rate is how many eighths are female, -1 for neither
        entry.Female = schema.GenderRatio < 0 ? -1f : schema.GenderRatio * 0.125f;
        entry.Males = schema.GenderRatio < 0 ? Text("Genderless") : Text("Male", $"{100f - entry.Female * 100f:0.#}");
        entry.Females = schema.GenderRatio < 0 ? string.Empty : Text("Female", $"{entry.Female * 100f:0.#}");

        foreach (var (ability, hidden) in new[] { (schema.Abilities.Ability1, false), (schema.Abilities.Ability2, false), (schema.Abilities.Hidden, true) })
        {
            if (ability != AbilityID.None)
                entry.Abilities.Add((ability, hidden));
        }

        var given = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            entry.Stats[i] = schema.BaseStats.Count > i ? schema.BaseStats[i] : 0;
            var effort = schema.BaseStats.Count > i + 6 ? schema.BaseStats[i + 6] : 0;
            if (effort > 0)
                given.Add($"+{effort} {Text($"Stats.{StatKeys[i]}")}");
        }

        entry.Effort = given.Count > 0 ? $"{Text("EVYield")}: {string.Join(", ", given)}" : null;
        entry.AddFamily(id);
        foreach (var learned in (schema.LevelUpLearnset ?? []).OrderBy(move => move.AtLevel).ThenBy(move => move.ID))
        {
            var move = (MoveID)learned.ID;
            if (Pokerraria.DatabaseV2.GetMove(move) is not { } data || !Enum.IsDefined(move))
                continue;
            entry.Moves.Add((move, new DexPaint.MoveLook
            {
                Level = learned.AtLevel == 0 ? Text("EvolutionMove") : learned.AtLevel.ToString(),
                Name = MoveTooltip.Name(move),
                Kind = Text($"CategoryShort.{data.Category}"),
                Power = MoveTooltip.Power(data),
                Emblem = ParticipantPanel.EmblemOf(data.Type),
                Color = data.Type.GetColor(),
                KindColor = data.Category switch
                {
                    MoveCategory.Physical => new Color(255, 160, 104),
                    MoveCategory.Special => new Color(134, 180, 255),
                    _ => new Color(200, 202, 222)
                }
            }));
        }

        return entry;
    }

    public static string TypeName(PokemonType type) => Language.GetTextValue($"Mods.Pokerraria.Types.{type}");

    private static string Measures(DatabaseV2.PokemonSchema schema)
    {
        // From decimeters and hectograms. Feet and pounds only where they're used
        if (Language.ActiveCulture != GameCulture.FromCultureName(GameCulture.CultureName.English))
            return $"{schema.Height / 10f:0.0} m  ·  {schema.Weight / 10f:0.0} kg";
        var inches = (int)MathF.Round(schema.Height * 3.937f);
        return $"{schema.Height / 10f:0.0} m ({inches / 12}'{inches % 12:00}\")  ·  {schema.Weight / 10f:0.0} kg ({schema.Weight * 0.220462f:0.0} lbs)";
    }

    private void AddHome(ushort id)
    {
        var home = WildPlaces.HomeOf(id, out var from);
        if (home == null)
        {
            When = Text("When.Evolving");
            for (var before = id; home == null && (before = Before(before)) > 0;)
                home = WildPlaces.HomeOf(before, out _);
            Behind = home != null ? DexPlaces.SpotsOf(home)[0].Picture : null;
            return;
        }

        Rarity = home.Rarity;
        RarityName = Text($"Rarities.{home.Rarity}");
        RarityHint = Text($"RarityHints.{home.Rarity}", WildPlaces.OneIn(home.Rarity));
        if (home.Rarity == WildRarity.Legendary)
        {
            When = Text("When.Unknown");
            Behind = DexPlaces.BehindLegend(id);
            return;
        }

        Spots = DexPlaces.SpotsOf(home);
        var timed = Spots.Count(spot => spot.Hour != WildHour.Always);
        Hour = timed > 0 ? home.Hour : WildHour.Always;
        var parts = new List<string> { Text($"When.{Hour}{(timed > 0 && timed < Spots.Count ? "Elsewhere" : null)}") };
        if (from > 1)
            parts.Add(Text("When.From", from));
        if (home.Mood is { Rarity: not null } mood)
            parts.Add(Text($"When.{mood.Sky}"));
        When = string.Join("  ·  ", parts);
    }

    /// <summary>
    ///     What this Pokémon evolves from, or 0.
    /// </summary>
    internal static ushort Before(ushort id)
    {
        _ways ??= FindWays();
        return _ways.FirstOrDefault(one => one.Value.Any(way => way.Id == id)).Key;
    }

    // Back to the first of the family, then on to the last. Up to this Pokémon only what leads to it, and from there all it can become
    private void AddFamily(ushort id)
    {
        var line = new List<ushort> { id };
        while (line.Count < 4 && Before(line[0]) is var before and > 0 && !line.Contains(before))
            line.Insert(0, before);
        Family.Add((line[0], 0, 0, false));
        for (var i = 0; i < 4 && _ways.TryGetValue(Family[^1].Id, out var ways); i++)
        {
            var next = ways.Where(way => (i + 1 >= line.Count || way.Id == line[i + 1]) && Family.All(kin => kin.Id != way.Id)).ToList();
            for (var k = 0; k < next.Count; k++)
                Family.Add((next[k].Id, next[k].Level, next[k].Item, k > 0));
            if (next.Count != 1)
                break;
        }
    }

    private static Dictionary<ushort, List<(ushort Id, byte Level, int Item)>> FindWays()
    {
        var all = new Dictionary<ushort, List<(ushort Id, byte Level, int Item)>>();
        var items = ModContent.GetContent<EvolutionaryItem>().ToList();
        var asked = new PokemonData();
        foreach (var (id, schema) in Pokerraria.DatabaseV2.Pokemon)
        {
            if (!Exists(id))
                continue;
            var ways = new List<(ushort Id, byte Level, int Item)>();
            if (schema.Evolution is { AtLevel: > 0 } grown && Exists(grown.ID))
                ways.Add((grown.ID, grown.AtLevel, 0));
            asked.ID = id;
            foreach (var item in items)
            {
                if (item.GetEvolvedSpecies(asked) is var into and > 0 && Exists(into) && ways.All(way => way.Id != into))
                    ways.Add((into, 0, item.Type));
            }

            if (ways.Count > 0)
                all[id] = ways.OrderBy(way => way.Id).ToList();
        }

        return all;

        static bool Exists(ushort id) => PokemonEntityLoader.IDToNPCType.ContainsKey(id);
    }

    public static void Forget() => _ways = null;

    public static Color RarityColor(WildRarity rarity) => rarity switch
    {
        WildRarity.Common => new Color(206, 212, 244),
        WildRarity.Uncommon => BattlePaint.Mint,
        WildRarity.Rare => new Color(104, 176, 255),
        WildRarity.VeryRare => new Color(194, 140, 250),
        _ => BattlePaint.Gold
    };

    /// <summary>
    ///     From red for low ones up to cyan for the very high ones, as in the games.
    /// </summary>
    public static Color StatColor(int value) => value switch
    {
        < 50 => new Color(240, 90, 90),
        < 80 => new Color(245, 160, 70),
        < 100 => new Color(240, 215, 80),
        < 130 => new Color(110, 214, 120),
        _ => new Color(88, 206, 236)
    };
}
