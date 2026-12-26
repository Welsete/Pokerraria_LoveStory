using Pokerraria.ID;
using static Pokerraria.Core.Systems.WildTemper;

namespace Pokerraria.Core.Systems;

/// <summary>
///     How a wild Pokémon takes being thrown a ball that doesn't hold it.
/// </summary>
public enum WildTemper : byte
{
    /// <summary>
    ///     Nearly always stays where it is.
    /// </summary>
    Docile,

    /// <summary>
    ///     May run, and may fight back.
    /// </summary>
    Wary,

    /// <summary>
    ///     Runs away at the first chance.
    /// </summary>
    Skittish,

    /// <summary>
    ///     Tends to go for whoever threw it.
    /// </summary>
    Bold,

    /// <summary>
    ///     Nearly always does.
    /// </summary>
    Fierce
}

/// <summary>
///     The temper of each wild Pokémon, after what the Pokédex tells of them, and what comes of it (see
///     <see cref="Content.NPCs.PokemonNPC.AfterFailedCatch" />).
/// </summary>
public static class WildTempers
{
    private static readonly Dictionary<ushort, WildTemper> Tempers = new()
    {
        [NationalDexID.Bulbasaur] = Docile, [NationalDexID.Ivysaur] = Wary, [NationalDexID.Venusaur] = Bold,
        [NationalDexID.Charmander] = Docile, [NationalDexID.Charmeleon] = Fierce, [NationalDexID.Charizard] = Bold,
        [NationalDexID.Squirtle] = Wary, [NationalDexID.Wartortle] = Wary, [NationalDexID.Blastoise] = Bold,
        [NationalDexID.Caterpie] = Docile, [NationalDexID.Metapod] = Docile, [NationalDexID.Butterfree] = Skittish,
        [NationalDexID.Weedle] = Wary, [NationalDexID.Kakuna] = Docile, [NationalDexID.Beedrill] = Fierce,
        [NationalDexID.Pidgey] = Skittish, [NationalDexID.Pidgeotto] = Bold, [NationalDexID.Pidgeot] = Wary,
        [NationalDexID.Rattata] = Skittish, [NationalDexID.Raticate] = Bold,
        [NationalDexID.Spearow] = Fierce, [NationalDexID.Fearow] = Fierce,
        [NationalDexID.Ekans] = Wary, [NationalDexID.Arbok] = Fierce,
        [NationalDexID.Pikachu] = Wary, [NationalDexID.Raichu] = Bold,
        [NationalDexID.Sandshrew] = Skittish, [NationalDexID.Sandslash] = Wary,
        [NationalDexID.NidoranF] = Docile, [NationalDexID.Nidorina] = Wary, [NationalDexID.Nidoqueen] = Bold,
        [NationalDexID.NidoranM] = Wary, [NationalDexID.Nidorino] = Fierce, [NationalDexID.Nidoking] = Fierce,
        [NationalDexID.Clefairy] = Skittish, [NationalDexID.Clefable] = Skittish,
        [NationalDexID.Vulpix] = Wary, [NationalDexID.Ninetales] = Bold,
        [NationalDexID.Jigglypuff] = Docile, [NationalDexID.Wigglytuff] = Docile,
        [NationalDexID.Zubat] = Skittish, [NationalDexID.Golbat] = Bold,
        [NationalDexID.Oddish] = Skittish, [NationalDexID.Gloom] = Docile, [NationalDexID.Vileplume] = Wary,
        [NationalDexID.Paras] = Docile, [NationalDexID.Parasect] = Wary,
        [NationalDexID.Venonat] = Skittish, [NationalDexID.Venomoth] = Wary,
        [NationalDexID.Diglett] = Skittish, [NationalDexID.Dugtrio] = Skittish,
        [NationalDexID.Meowth] = Wary, [NationalDexID.Persian] = Bold,
        [NationalDexID.Psyduck] = Docile, [NationalDexID.Golduck] = Wary,
        [NationalDexID.Mankey] = Fierce, [NationalDexID.Primeape] = Fierce,
        [NationalDexID.Growlithe] = Bold, [NationalDexID.Arcanine] = Bold,
        [NationalDexID.Poliwag] = Skittish, [NationalDexID.Poliwhirl] = Wary, [NationalDexID.Poliwrath] = Bold,
        [NationalDexID.Abra] = Skittish, [NationalDexID.Kadabra] = Skittish, [NationalDexID.Alakazam] = Wary,
        [NationalDexID.Machop] = Bold, [NationalDexID.Machoke] = Bold, [NationalDexID.Machamp] = Fierce,
        [NationalDexID.Bellsprout] = Docile, [NationalDexID.Weepinbell] = Wary, [NationalDexID.Victreebel] = Bold,
        [NationalDexID.Tentacool] = Wary, [NationalDexID.Tentacruel] = Fierce,
        [NationalDexID.Geodude] = Docile, [NationalDexID.Graveler] = Bold, [NationalDexID.Golem] = Bold,
        [NationalDexID.Ponyta] = Skittish, [NationalDexID.Rapidash] = Skittish,
        [NationalDexID.Slowpoke] = Docile, [NationalDexID.Slowbro] = Docile,
        [NationalDexID.Magnemite] = Wary, [NationalDexID.Magneton] = Bold,
        [NationalDexID.Farfetchd] = Wary, [NationalDexID.Doduo] = Skittish, [NationalDexID.Dodrio] = Bold,
        [NationalDexID.Seel] = Docile, [NationalDexID.Dewgong] = Docile,
        [NationalDexID.Grimer] = Wary, [NationalDexID.Muk] = Wary,
        [NationalDexID.Shellder] = Wary, [NationalDexID.Cloyster] = Bold,
        [NationalDexID.Gastly] = Wary, [NationalDexID.Haunter] = Bold, [NationalDexID.Gengar] = Fierce,
        [NationalDexID.Onix] = Bold,
        [NationalDexID.Drowzee] = Docile, [NationalDexID.Hypno] = Bold,
        [NationalDexID.Krabby] = Wary, [NationalDexID.Kingler] = Bold,
        [NationalDexID.Voltorb] = Bold, [NationalDexID.Electrode] = Fierce,
        [NationalDexID.Exeggcute] = Docile, [NationalDexID.Exeggutor] = Docile,
        [NationalDexID.Cubone] = Skittish, [NationalDexID.Marowak] = Fierce,
        [NationalDexID.Hitmonlee] = Bold, [NationalDexID.Hitmonchan] = Bold,
        [NationalDexID.Lickitung] = Docile,
        [NationalDexID.Koffing] = Wary, [NationalDexID.Weezing] = Wary,
        [NationalDexID.Rhyhorn] = Bold, [NationalDexID.Rhydon] = Fierce,
        [NationalDexID.Chansey] = Skittish, [NationalDexID.Tangela] = Docile, [NationalDexID.Kangaskhan] = Fierce,
        [NationalDexID.Horsea] = Skittish, [NationalDexID.Seadra] = Bold,
        [NationalDexID.Goldeen] = Docile, [NationalDexID.Seaking] = Wary,
        [NationalDexID.Staryu] = Wary, [NationalDexID.Starmie] = Wary,
        [NationalDexID.MrMime] = Wary, [NationalDexID.Scyther] = Fierce, [NationalDexID.Jynx] = Wary,
        [NationalDexID.Electabuzz] = Fierce, [NationalDexID.Magmar] = Fierce, [NationalDexID.Pinsir] = Fierce, [NationalDexID.Tauros] = Fierce,
        [NationalDexID.Magikarp] = Docile, [NationalDexID.Gyarados] = Fierce,
        [NationalDexID.Lapras] = Docile, [NationalDexID.Ditto] = Wary,
        [NationalDexID.Eevee] = Skittish, [NationalDexID.Vaporeon] = Wary, [NationalDexID.Jolteon] = Bold, [NationalDexID.Flareon] = Wary,
        [NationalDexID.Porygon] = Docile,
        [NationalDexID.Omanyte] = Docile, [NationalDexID.Omastar] = Wary,
        [NationalDexID.Kabuto] = Wary, [NationalDexID.Kabutops] = Fierce,
        [NationalDexID.Aerodactyl] = Fierce, [NationalDexID.Snorlax] = Docile,
        [NationalDexID.Articuno] = Bold, [NationalDexID.Zapdos] = Fierce, [NationalDexID.Moltres] = Bold,
        [NationalDexID.Dratini] = Skittish, [NationalDexID.Dragonair] = Docile, [NationalDexID.Dragonite] = Docile,
        [NationalDexID.Mewtwo] = Fierce, [NationalDexID.Mew] = Skittish
    };

    // With each ball it breaks out of it loses more of its patience
    private const float PerBall = 0.35f;

    public static WildTemper Of(ushort id) => Tempers.GetValueOrDefault(id, Wary);

    /// <summary>
    ///     The chances of it running away, and of going for whoever threw the ball, after breaking out of one. What's left is
    ///     it staying there.
    /// </summary>
    /// <param name="balls">How many it has broken out of, this one included.</param>
    public static (float Flees, float Fights) After(ushort id, int balls)
    {
        var (flees, fights) = Of(id) switch
        {
            Docile => (0.06f, 0.05f),
            Skittish => (0.45f, 0.04f),
            Bold => (0.07f, 0.45f),
            Fierce => (0.03f, 0.72f),
            _ => (0.16f, 0.18f)
        };
        // These can't move, and this one is gone before anyone blinks
        if (id is NationalDexID.Metapod or NationalDexID.Kakuna)
            return (0f, 0f);
        if (id == NationalDexID.Abra)
            flees = 0.8f;
        var much = 1f + PerBall * Math.Max(0, balls - 1);
        // One way or another, there's always some chance of another try
        var most = Math.Min(1f, 0.92f / ((flees + fights) * much));
        return (flees * much * most, fights * much * most);
    }

    /// <summary>
    ///     The color its name is written with.
    /// </summary>
    public static Color ColorOf(WildTemper temper) => temper switch
    {
        Docile => new Color(150, 232, 150),
        Skittish => new Color(140, 206, 255),
        Bold => new Color(255, 178, 96),
        Fierce => new Color(255, 110, 96),
        _ => new Color(240, 226, 160)
    };
}
