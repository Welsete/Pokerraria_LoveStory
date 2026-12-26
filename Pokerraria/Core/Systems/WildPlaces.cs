using Pokerraria.Core.Loaders;
using Pokerraria.ID;
using static Pokerraria.Core.Systems.WildHour;
using static Pokerraria.Core.Systems.WildPlace;
using static Pokerraria.Core.Systems.WildRarity;

namespace Pokerraria.Core.Systems;

/// <summary>
///     How hard a Pokémon is to find where it lives.
/// </summary>
public enum WildRarity : byte
{
    Common,
    Uncommon,
    Rare,
    VeryRare,

    /// <summary>
    ///     Never drawn with the others: each one is to have an encounter of its own.
    /// </summary>
    Legendary
}

/// <summary>
///     When a Pokémon is around, in the places that have day and night.
/// </summary>
public enum WildHour : byte
{
    Always,
    Day,
    Night
}

/// <summary>
///     What may be going on in the sky that changes who's around.
/// </summary>
public enum WildSky : byte
{
    Rain,
    Blizzard,
    FullMoon,
    BloodMoon,
    SlimeRain
}

/// <summary>
///     The places where wild Pokémon live. A player is always in one of them, and in only one.
/// </summary>
[Flags]
public enum WildPlace
{
    None = 0,
    Forest = 1 << 0,
    Jungle = 1 << 1,
    Beach = 1 << 2,
    Desert = 1 << 3,
    Snow = 1 << 4,

    /// <summary>
    ///     The Corruption or the Crimson.
    /// </summary>
    Evil = 1 << 5,
    Hallow = 1 << 6,
    Meteorite = 1 << 7,
    Space = 1 << 8,
    Graveyard = 1 << 9,
    Underground = 1 << 10,
    Caverns = 1 << 11,
    UndergroundJungle = 1 << 12,
    UndergroundSnow = 1 << 13,
    UndergroundDesert = 1 << 14,
    GlowingMushroom = 1 << 15,
    Marble = 1 << 16,
    Granite = 1 << 17,
    GemCave = 1 << 18,
    Dungeon = 1 << 19,
    Underworld = 1 << 20,
    Anywhere = (1 << 21) - 1
}

/// <summary>
///     What changes for a Pokémon while something goes on in the sky: one more place to find it, whatever the time, or how
///     rare it is.
/// </summary>
public readonly record struct WildMood(WildSky Sky, WildPlace Also = None, WildRarity? Rarity = null);

/// <summary>
///     Where a Pokémon lives, when it's around and how hard it is to find.
/// </summary>
public sealed record WildHome(WildRarity Rarity, WildHour Hour, WildPlace Places)
{
    public WildMood? Mood { get; init; }

    /// <summary>
    ///     It's strong from the start, so it's only found where Pokémon are at least at <see cref="WildPlaces.StrongLevel" />.
    /// </summary>
    public bool Strong { get; init; }
}

/// <summary>
///     Which wild Pokémon live where, and who's around a player right now.
/// </summary>
public static class WildPlaces
{
    /// <summary>
    ///     The least level a strong Pokémon is found at.
    /// </summary>
    public const byte StrongLevel = 10;

    /// <summary>
    ///     The places that have day and night.
    /// </summary>
    public const WildPlace WithHours = Forest | Jungle | Beach | Desert | Snow | Evil | Hallow | Meteorite | Space;

    // By the first of each family: what it grows into by level is found in the same places, once Pokémon there are at that
    // level. The ones that take an item to evolve aren't here, as they're never found in the wild.
    // Welsete approved this table, line by line, on 2026-12-26 (docs/DECISOES.md): changes to it are up to him
    private static readonly Dictionary<ushort, WildHome> Homes = new()
    {
        [NationalDexID.Bulbasaur] = new(VeryRare, Day, Forest | Jungle),
        [NationalDexID.Charmander] = new(VeryRare, Day, Desert | Underworld),
        [NationalDexID.Squirtle] = new(VeryRare, Day, Beach),
        [NationalDexID.Caterpie] = new(Common, Day, Forest | Hallow),
        [NationalDexID.Weedle] = new(Common, Day, Forest | Jungle),
        [NationalDexID.Pidgey] = new(Common, Day, Forest | Hallow | Space),
        [NationalDexID.Rattata] = new(Common, Always, Forest | Dungeon),
        [NationalDexID.Spearow] = new(Common, Day, Desert | Snow | Space),
        [NationalDexID.Ekans] = new(Common, Always, Jungle | Desert | Evil | UndergroundJungle),
        [NationalDexID.Pikachu] = new(Rare, Day, Forest) { Mood = new WildMood(WildSky.Rain, Rarity: Uncommon) },
        [NationalDexID.Sandshrew] = new(Common, Always, Desert | UndergroundDesert),
        [NationalDexID.NidoranF] = new(Uncommon, Day, Forest | Evil),
        [NationalDexID.NidoranM] = new(Uncommon, Day, Forest | Evil),
        [NationalDexID.Clefairy] = new(Rare, Night, Snow | Hallow | Meteorite | Space | Caverns) { Mood = new WildMood(WildSky.FullMoon, Forest) },
        [NationalDexID.Vulpix] = new(Uncommon, Always, Snow | Hallow | Underworld),
        [NationalDexID.Jigglypuff] = new(Uncommon, Always, Forest | Hallow | Space),
        [NationalDexID.Zubat] = new(Common, Night, Forest | Snow | Evil | Graveyard | Underground | Caverns | UndergroundSnow | Marble | Granite | GemCave),
        [NationalDexID.Oddish] = new(Common, Night, Forest | Jungle | Hallow | GlowingMushroom),
        [NationalDexID.Paras] = new(Common, Always, Underground | Caverns | UndergroundJungle | GlowingMushroom),
        [NationalDexID.Venonat] = new(Common, Night, Forest | Jungle | Hallow | Space | UndergroundJungle | GlowingMushroom),
        [NationalDexID.Diglett] = new(Common, Always, Desert | Underground | UndergroundDesert),
        [NationalDexID.Meowth] = new(Uncommon, Night, Forest | Desert),
        [NationalDexID.Psyduck] = new(Uncommon, Always, Jungle | Beach) { Mood = new WildMood(WildSky.Rain, Forest) },
        [NationalDexID.Mankey] = new(Uncommon, Day, Forest | Jungle),
        [NationalDexID.Growlithe] = new(Uncommon, Day, Desert | Meteorite | Underworld),
        [NationalDexID.Poliwag] = new(Common, Always, Jungle | UndergroundJungle) { Mood = new WildMood(WildSky.Rain, Forest) },
        [NationalDexID.Abra] = new(Rare, Night, Forest | GlowingMushroom | Marble | GemCave),
        [NationalDexID.Machop] = new(Uncommon, Always, Snow | Underground | Caverns | UndergroundSnow | Marble | Granite),
        [NationalDexID.Bellsprout] = new(Common, Day, Forest | Jungle),
        [NationalDexID.Tentacool] = new(Common, Always, Beach),
        [NationalDexID.Geodude] = new(Common, Always, Snow | Meteorite | Underground | Caverns | UndergroundSnow | UndergroundDesert | Marble | Granite | GemCave),
        [NationalDexID.Ponyta] = new(Common, Always, Hallow | Underworld),
        [NationalDexID.Slowpoke] = new(Uncommon, Always, Beach | GlowingMushroom),
        [NationalDexID.Magnemite] = new(Uncommon, Always, Meteorite | Space | Granite) { Mood = new WildMood(WildSky.Rain, Forest) },
        [NationalDexID.Farfetchd] = new(Rare, Day, Forest),
        [NationalDexID.Doduo] = new(Uncommon, Day, Desert),
        [NationalDexID.Seel] = new(Common, Always, Snow | UndergroundSnow),
        [NationalDexID.Grimer] = new(Common, Always, Evil | Dungeon),
        [NationalDexID.Shellder] = new(Uncommon, Always, Beach | Snow | UndergroundSnow),
        [NationalDexID.Gastly] = new(Common, Night, Evil | Graveyard | Space | Dungeon) { Mood = new WildMood(WildSky.BloodMoon, Forest) },
        [NationalDexID.Onix] = new(Rare, Night, Desert | Underground | Caverns | UndergroundDesert | Granite),
        [NationalDexID.Drowzee] = new(Uncommon, Night, Forest | Evil | Graveyard | GlowingMushroom | GemCave),
        [NationalDexID.Krabby] = new(Common, Always, Beach),
        [NationalDexID.Voltorb] = new(Uncommon, Always, Meteorite | Granite | Dungeon),
        [NationalDexID.Exeggcute] = new(Rare, Day, Jungle | Beach),
        [NationalDexID.Cubone] = new(Uncommon, Night, Desert | Graveyard | UndergroundDesert | Dungeon | Underworld),
        [NationalDexID.Hitmonlee] = new(Rare, Always, Marble | Dungeon) { Strong = true },
        [NationalDexID.Hitmonchan] = new(Rare, Always, Marble | Dungeon) { Strong = true },
        [NationalDexID.Lickitung] = new(Rare, Always, Jungle | Evil | UndergroundJungle),
        [NationalDexID.Koffing] = new(Common, Always, Evil | Meteorite | Underworld),
        [NationalDexID.Rhyhorn] = new(Uncommon, Day, Desert | Caverns | UndergroundDesert),
        [NationalDexID.Chansey] = new(VeryRare, Day, Forest | Hallow) { Strong = true },
        [NationalDexID.Tangela] = new(Uncommon, Always, Jungle | UndergroundJungle),
        [NationalDexID.Kangaskhan] = new(VeryRare, Day, Desert) { Strong = true },
        [NationalDexID.Horsea] = new(Uncommon, Always, Beach),
        [NationalDexID.Goldeen] = new(Uncommon, Always, Beach),
        [NationalDexID.Staryu] = new(Uncommon, Night, Beach | Space | GemCave),
        [NationalDexID.MrMime] = new(Rare, Always, Hallow | Marble) { Strong = true },
        [NationalDexID.Scyther] = new(Rare, Day, Jungle | UndergroundJungle) { Strong = true },
        [NationalDexID.Jynx] = new(Rare, Night, Snow | UndergroundSnow) { Strong = true, Mood = new WildMood(WildSky.Blizzard, Rarity: Uncommon) },
        [NationalDexID.Electabuzz] = new(Rare, Always, Space | Granite) { Strong = true, Mood = new WildMood(WildSky.Rain, Forest) },
        [NationalDexID.Magmar] = new(Rare, Always, Meteorite | Underworld) { Strong = true },
        [NationalDexID.Pinsir] = new(Rare, Night, Forest | Jungle | UndergroundJungle) { Strong = true },
        [NationalDexID.Tauros] = new(Rare, Day, Forest | Desert) { Strong = true },
        [NationalDexID.Magikarp] = new(Common, Always, Beach),
        [NationalDexID.Lapras] = new(VeryRare, Always, Beach | Snow | UndergroundSnow) { Strong = true },
        [NationalDexID.Ditto] = new(VeryRare, Always, Anywhere) { Mood = new WildMood(WildSky.SlimeRain, Rarity: Rare) },
        [NationalDexID.Eevee] = new(Rare, Always, Forest | Snow | Hallow),
        [NationalDexID.Porygon] = new(VeryRare, Always, Space | Granite | Dungeon),
        [NationalDexID.Omanyte] = new(Rare, Always, UndergroundDesert),
        [NationalDexID.Kabuto] = new(Rare, Always, UndergroundDesert),
        [NationalDexID.Aerodactyl] = new(VeryRare, Always, Caverns | UndergroundDesert) { Strong = true },
        [NationalDexID.Snorlax] = new(VeryRare, Always, Forest | Snow) { Strong = true },
        [NationalDexID.Articuno] = new(Legendary, Always, None),
        [NationalDexID.Zapdos] = new(Legendary, Always, None),
        [NationalDexID.Moltres] = new(Legendary, Always, None),
        [NationalDexID.Dratini] = new(Rare, Night, Beach | Space) { Mood = new WildMood(WildSky.Rain, Hallow) },
        [NationalDexID.Mewtwo] = new(Legendary, Always, None),
        [NationalDexID.Mew] = new(Legendary, Always, None)
    };

    /// <summary>
    ///     One in how many of the wild Pokémon of a place is each one of this rarity, the same everywhere. 0 for common ones,
    ///     that share what the others leave.
    /// </summary>
    public static int OneIn(WildRarity rarity) => rarity switch
    {
        Uncommon => 15,
        Rare => 40,
        VeryRare => 150,
        _ => 0
    };

    /// <summary>
    ///     Where a Pokémon is found, with the least level it can have there. Null when it's never found in the wild, as it
    ///     takes an item to evolve into it.
    /// </summary>
    public static WildHome HomeOf(ushort id, out byte from)
    {
        var home = Homes.GetValueOrDefault(WildPokemonLevels.GetFirstStage(id));
        from = WildPokemonLevels.GetStageBounds(id).Min;
        if (home is { Strong: true } && from < StrongLevel)
            from = StrongLevel;
        return home;
    }

    /// <summary>
    ///     The place a player is in. Where there's more than one, the one that's harder to come by, or that takes over the other.
    /// </summary>
    public static WildPlace PlaceOf(Player player)
    {
        var below = IsBelow(player);
        if (player.ZoneDungeon)
            return Dungeon;
        if (player.ZoneUnderworldHeight)
            return Underworld;
        if (player.ZoneMeteor)
            return Meteorite;
        if (player.ZoneSkyHeight)
            return Space;
        if (player.ZoneGraveyard)
            return Graveyard;
        if (player.ZoneGlowshroom)
            return GlowingMushroom;

        // By the wall behind the player, that could be the one of a house up there
        if (below && player.ZoneGemCave)
            return GemCave;
        if (below && player.ZoneMarble)
            return Marble;
        if (below && player.ZoneGranite)
            return Granite;

        if (player.ZoneBeach)
            return Beach;
        if (player.ZoneCorrupt || player.ZoneCrimson)
            return Evil;
        if (player.ZoneHallow)
            return Hallow;
        if (player.ZoneJungle)
            return below ? UndergroundJungle : Jungle;
        if (player.ZoneSnow)
            return below ? UndergroundSnow : Snow;
        if (player.ZoneDesert)
            return below ? UndergroundDesert : Desert;
        return player.ZoneRockLayerHeight ? Caverns : below ? Underground : Forest;
    }

    private static bool IsBelow(Player player) => !player.ZoneOverworldHeight && !player.ZoneSkyHeight;

    /// <summary>
    ///     Who's around a player where wild Pokémon are at this level, by the first of each family and with how much of all
    ///     the Pokémon there each one is (together, 1).
    /// </summary>
    public static List<(ushort Id, float Part)> Around(Player player, byte level)
    {
        var place = PlaceOf(player);

        // There's no day nor night under the ground. The sea is still the sea, however deep
        var hour = (WithHours & place) == 0 || (place != Beach && IsBelow(player)) ? Always : Main.dayTime ? Day : Night;

        var around = new List<(ushort Id, WildRarity Rarity)>();
        foreach (var (id, home) in Homes)
        {
            var (rarity, here) = (home.Rarity, (home.Places & place) != 0 && (hour == Always || home.Hour == Always || home.Hour == hour));
            if (home.Mood is { } mood && IsUp(mood.Sky, player))
            {
                here |= (mood.Also & place) != 0;
                rarity = mood.Rarity ?? rarity;
            }

            if (here && rarity != Legendary && (!home.Strong || level >= StrongLevel) && PokemonEntityLoader.IDToNPCType.ContainsKey(id))
                around.Add((id, rarity));
        }

        if (around.Count == 0)
            return [];

        // The most common ones there (that are common ones, unless a place has none) share what the others leave
        var most = around.Min(one => one.Rarity);
        var left = 1f - around.Where(one => one.Rarity != most).Sum(one => 1f / OneIn(one.Rarity));
        var share = left / around.Count(one => one.Rarity == most);
        return around.ConvertAll(one => (one.Id, one.Rarity == most ? share : 1f / OneIn(one.Rarity)));
    }

    private static bool IsUp(WildSky sky, Player player) => sky switch
    {
        WildSky.Rain => player.ZoneRain,
        WildSky.Blizzard => player.ZoneRain && player.ZoneSnow,
        WildSky.FullMoon => !Main.dayTime && Main.moonPhase == 0,
        WildSky.BloodMoon => Main.bloodMoon,
        _ => Main.slimeRain
    };
}
