using Pokerraria.Core;
using Pokerraria.Content.GUI.TurnBased;
using ReLogic.Content;

namespace Pokerraria.Content.GUI.Dex;

/// <summary>
///     The small drawings of the Pokémon for the Pokédex's list, without the empty room around them and in whole pixels.
///     Most are drawn in blocks of two pixels, some in single ones.
/// </summary>
internal static class DexPictures
{
    // The most room a drawing has in its place, in art pixels
    private const float Wide = DexPaint.SlotWidth - 3f, Tall = DexPaint.SlotHeight - 4f;

    private static readonly Dictionary<(ushort Id, bool Shiny), (Asset<Texture2D> Sheet, Rectangle Source, bool Doubled)> Cuts = [];

    public static DexPaint.Picture Of(ushort id, bool shiny, int s)
    {
        if (!Cuts.TryGetValue((id, shiny), out var cut))
        {
            var path = $"Pokerraria/Assets/Pokemon/{Pokerraria.DatabaseV2.GetPokemonName(id)}_Mini";
            if (!(shiny && ModContent.RequestIfExists<Texture2D>(path + "_S", out var sheet)) && !ModContent.RequestIfExists(path, out sheet))
                return default;
            if (!sheet.IsLoaded)
                return default;
            var (source, doubled) = Measure(sheet.Value);
            Cuts[(id, shiny)] = cut = (sheet, source, doubled);
        }

        if (cut.Sheet.Value is not { IsDisposed: false } texture)
            return default;
        if (cut.Doubled)
            return new DexPaint.Picture(texture, cut.Source, s / 2f);
        var texel = Math.Min(Wide * s / cut.Source.Width, Tall * s / cut.Source.Height);
        return new DexPaint.Picture(texture, cut.Source, Math.Clamp(MathF.Floor(texel), 1f, s));
    }

    /// <summary>
    ///     An item of the mod, half its size, like the rest of what's drawn in blocks of two pixels.
    /// </summary>
    public static DexPaint.Picture OfItem(int type, int s)
        => ItemLoader.GetItem(type) is { } item && ModContent.RequestIfExists<Texture2D>(item.Texture, out var sheet) && sheet.IsLoaded
            ? new DexPaint.Picture(sheet.Value, sheet.Value.Bounds, s / 2f)
            : default;

    /// <summary>
    ///     A Pokémon standing in its place (see <see cref="DexPaint.Scene" />), at a moment of one of its animations. It's as
    ///     big as it can be in whole pixels, up to twice the size of the place's.
    /// </summary>
    /// <param name="age">How long it has been at it, in ticks.</param>
    /// <param name="once">Whether it stays on the last frame instead of starting over.</param>
    /// <param name="above">How much room is left over it, in art pixels.</param>
    public static void Stand(Canvas c, int w, int h, ushort id, bool shiny, PokemonAnimState state, float age, bool once, int above, Color color)
    {
        var set = PokemonAnimations.Get(Pokerraria.DatabaseV2.GetPokemonName(id));
        Texture2D sheet;
        Rectangle source;
        Vector2 origin;
        if (set != null)
        {
            if (!PokemonAnimations.TryGetMoment(set, state, age, once, shiny, out sheet, out source, out origin))
                return;
        }
        else
        {
            if (!PokemonAnimations.TryGetSheetFrame(id, shiny, out sheet, out source))
                return;
            origin = new Vector2(source.Width / 2f, source.Height);
        }

        var tall = Math.Min(origin.Y, Idle(set) ?? origin.Y);
        var texel = Math.Clamp((int)((h - DexPaint.Floor - above) * c.S / Math.Max(1f, tall)), 1, c.S * 2);
        if (set == null)
            texel = Math.Max(1, texel / 2);
        DexPaint.Actor(c, w, h, sheet, source, origin, texel, w / 2f, h - DexPaint.Floor + 1, color, set is { Float: > 0 });
    }

    // How tall it is standing, so it doesn't change size from one animation to another
    private static float? Idle(PokemonAnimations.AnimSet set)
    {
        if (set == null || !set.Anims.TryGetValue(PokemonAnimState.Idle, out var anim))
            return null;
        if (set.Standing > 0f || !anim.Texture.IsLoaded)
            return set.Standing > 0f ? set.Standing : null;
        var pixels = new Color[anim.FrameWidth * anim.FrameHeight];
        anim.Texture.Value.GetData(0, new Rectangle(0, 0, anim.FrameWidth, anim.FrameHeight), pixels, 0, pixels.Length);
        var first = Array.FindIndex(pixels, pixel => pixel.A > 0);
        return set.Standing = Math.Max(1f, anim.FrameHeight / 2f + (anim.Ground ?? set.Ground) - Math.Max(0, first) / anim.FrameWidth);
    }

    public static void Forget() => Cuts.Clear();

    // Where the drawing is in its sheet, and whether it's all blocks of 2x2 (the source starts and ends on whole ones)
    private static (Rectangle Source, bool Doubled) Measure(Texture2D sheet)
    {
        int w = sheet.Width, h = sheet.Height;
        var pixels = new Color[w * h];
        sheet.GetData(pixels);
        int left = w, top = h, right = -1, bottom = -1;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (pixels[y * w + x].A == 0)
                    continue;
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
                (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
            }
        }

        if (right < 0)
            return (sheet.Bounds, true);
        var source = new Rectangle(left, top, right - left + 1, bottom - top + 1);
        var doubled = source.Width % 2 == 0 && source.Height % 2 == 0;
        for (var y = top; doubled && y < bottom; y += 2)
        {
            for (var x = left; doubled && x < right; x += 2)
            {
                var one = pixels[y * w + x];
                doubled = Same(one, pixels[y * w + x + 1]) && Same(one, pixels[(y + 1) * w + x]) && Same(one, pixels[(y + 1) * w + x + 1]);
            }
        }

        return (source, doubled);

        static bool Same(Color a, Color b) => a == b || (a.A == 0 && b.A == 0);
    }
}
