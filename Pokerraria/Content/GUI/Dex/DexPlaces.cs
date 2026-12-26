using Pokerraria.Core.Systems;
using Pokerraria.ID;
using ReLogic.Content;
using Air = Pokerraria.Content.GUI.Dex.DexPaint.Air;

namespace Pokerraria.Content.GUI.Dex;

/// <summary>
///     The places of the Pokédex: a picture for each one a Pokémon can live in (see <see cref="WildPlaces" />), what moves
///     in it and how much aurora there is over it.
/// </summary>
internal static class DexPlaces
{
    /// <summary>
    ///     A place in the page of a Pokémon: its name (in <c>Mods.Pokerraria.GUI.Pokedex.Biomes</c>), its picture and when
    ///     the Pokémon is there.
    /// </summary>
    public readonly record struct Spot(string Name, string Picture, WildHour Hour = WildHour.Always);

    private static readonly Dictionary<string, (Air Air, Color Color, float Aurora, bool Lilac)> Moods = new()
    {
        ["Forest"] = (Air.Fireflies, new Color(222, 255, 130), 0.75f, false),
        ["Night"] = (Air.Fireflies, new Color(170, 200, 255), 0.9f, true),
        ["FullMoon"] = (Air.Fireflies, new Color(255, 214, 236), 0.35f, true),
        ["BloodMoon"] = (Air.Wisps, new Color(255, 110, 90), 0f, false),
        ["Rain"] = (Air.Rain, new Color(150, 180, 220), 0f, false),
        ["Surface"] = (Air.Petals, new Color(255, 170, 200), 0f, false),
        ["Jungle"] = (Air.Fireflies, new Color(190, 255, 110), 0f, false),
        ["Beach"] = (Air.Sea, new Color(255, 240, 210), 0.3f, true),
        ["Desert"] = (Air.Dust, new Color(255, 214, 160), 0f, false),
        ["Snow"] = (Air.Snow, Color.White, 0.95f, false),
        ["Space"] = (Air.Glints, new Color(220, 220, 255), 0.45f, true),
        ["Underworld"] = (Air.Embers, new Color(255, 120, 40), 0f, false),
        ["Meteorite"] = (Air.Embers, new Color(255, 130, 70), 0.35f, true),
        ["Caverns"] = (Air.Drops, new Color(150, 200, 230), 0f, false),
        ["Underground"] = (Air.Dust, new Color(230, 180, 130), 0f, false),
        ["UndergroundJungle"] = (Air.Spores, new Color(170, 255, 120), 0f, false),
        ["UndergroundSnow"] = (Air.Glints, new Color(200, 240, 255), 0f, false),
        ["UndergroundDesert"] = (Air.Dust, new Color(255, 206, 140), 0f, false),
        ["GemCave"] = (Air.Glints, new Color(230, 210, 255), 0f, false),
        ["GlowingMushroom"] = (Air.Spores, new Color(100, 190, 255), 0f, false),
        ["Marble"] = (Air.Dust, new Color(235, 238, 250), 0f, false),
        ["Granite"] = (Air.Glints, new Color(110, 190, 255), 0f, false),
        ["Dungeon"] = (Air.Dust, new Color(255, 214, 150), 0f, false),
        ["Corruption"] = (Air.Wisps, new Color(180, 120, 255), 0f, false),
        ["Crimson"] = (Air.Wisps, new Color(255, 100, 90), 0f, false),
        ["Hallow"] = (Air.Petals, new Color(255, 160, 220), 0.4f, true),
        ["HallowRain"] = (Air.Rain, new Color(190, 200, 240), 0f, false),
        ["Graveyard"] = (Air.Mist, new Color(190, 214, 206), 0f, false)
    };

    /// <summary>
    ///     The place of a picture, that is null until it's loaded.
    /// </summary>
    public static DexPaint.Place Of(string name)
    {
        if (name == null || !Moods.TryGetValue(name, out var mood) ||
            !ModContent.RequestIfExists<Texture2D>("Pokerraria/Assets/GUI/Dex/" + name, out var picture))
            return default;
        return new DexPaint.Place { Picture = picture.IsLoaded ? picture.Value : null, Air = mood.Air, Color = mood.Color, Aurora = mood.Aurora, Lilac = mood.Lilac };
    }

    /// <summary>
    ///     Every place a Pokémon is found in.
    /// </summary>
    public static List<Spot> SpotsOf(WildHome home)
    {
        if (home.Places == WildPlace.Anywhere)
            return [new Spot("Anywhere", "Surface")];
        var spots = new List<Spot>();
        for (var place = WildPlace.Forest; place < WildPlace.Anywhere; place = (WildPlace)((int)place << 1))
        {
            if ((home.Places & place) == 0)
                continue;
            var name = place.ToString();
            var hour = (WildPlaces.WithHours & place) != 0 ? home.Hour : WildHour.Always;
            if (place == WildPlace.Evil)
                spots.AddRange([new Spot("Corruption", "Corruption", hour), new Spot("Crimson", "Crimson", hour)]);
            else
                spots.Add(new Spot(name, place == WildPlace.Forest && hour == WildHour.Night ? "Night" : name, hour));
        }

        // One more, only while something goes on in the sky
        if (home.Mood is { Also: not WildPlace.None } mood)
            spots.Add(new Spot($"{mood.Also}{mood.Sky}", mood switch
            {
                { Also: WildPlace.Hallow } => "HallowRain",
                { Sky: WildSky.FullMoon } => "FullMoon",
                { Sky: WildSky.BloodMoon } => "BloodMoon",
                _ => "Rain"
            }));
        return spots;
    }

    /// <summary>
    ///     Behind a legendary Pokémon, that nobody knows where to find.
    /// </summary>
    public static string BehindLegend(ushort id) => id switch
    {
        NationalDexID.Articuno => "Snow",
        NationalDexID.Zapdos => "Rain",
        NationalDexID.Moltres => "Underworld",
        NationalDexID.Mewtwo => "Caverns",
        _ => "Jungle"
    };
}
