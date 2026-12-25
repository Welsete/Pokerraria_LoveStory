using ReLogic.Content;
using Air = Pokerraria.Content.GUI.Dex.DexPaint.Air;

namespace Pokerraria.Content.GUI.Dex;

/// <summary>
///     The places of the Pokédex: a picture for each biome a Pokémon can live in (the keys of
///     <c>NPCSpawnController.HabitatBiomes</c>), what moves in it and how much aurora there is over it.
/// </summary>
internal static class DexPlaces
{
    private static readonly Dictionary<string, (Air Air, Color Color, float Aurora, bool Lilac)> Moods = new()
    {
        ["Forest"] = (Air.Fireflies, new Color(222, 255, 130), 0.75f, false),
        ["Night"] = (Air.Fireflies, new Color(170, 200, 255), 0.9f, true),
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
    ///     A biome's place. Its picture is null until it's loaded.
    /// </summary>
    public static DexPaint.Place Of(string biome)
    {
        if (biome == null || !Moods.TryGetValue(biome, out var mood) ||
            !ModContent.RequestIfExists<Texture2D>("Pokerraria/Assets/GUI/Dex/" + biome, out var picture))
            return default;
        return new DexPaint.Place { Picture = picture.IsLoaded ? picture.Value : null, Air = mood.Air, Color = mood.Color, Aurora = mood.Aurora, Lilac = mood.Lilac };
    }
}
