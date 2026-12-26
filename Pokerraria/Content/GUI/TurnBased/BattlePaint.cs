using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     How a painter writes: the game's fonts in the mod. Sizes are the height of a capital letter in screen pixels, and
///     positions the top left of the capitals.
/// </summary>
internal interface IPaintText
{
    float Width(string text, float size);

    void Draw(SpriteBatch batch, string text, Vector2 at, float size, Color color, Color outline);
}

/// <summary>
///     The textures of the battle's look, from <c>tools/battle/draw_battle.py</c> and <c>tools/art/story_frame.py</c>.
/// </summary>
internal sealed class BattleSheets
{
    public Texture2D Pixel, Dither, Frame, Aurora, Icons, Emblems, Charms, Bursts, Digits;
}

/// <summary>
///     A piece of the screen painted in big square pixels: everything is placed in art pixels from <see cref="X" /> and
///     <see cref="Y" />, each one <see cref="S" /> screen pixels wide.
/// </summary>
internal readonly struct Canvas(SpriteBatch batch, int x, int y, int s, float opacity = 1f)
{
    public readonly SpriteBatch Batch = batch;
    public readonly int X = x, Y = y, S = s;
    public readonly float Opacity = opacity;

    public Canvas At(int x, int y) => new(Batch, X + x * S, Y + y * S, S, Opacity);

    public Canvas Faded(float opacity) => new(Batch, X, Y, S, Opacity * opacity);

    public void Fill(int x, int y, int w, int h, Color color)
    {
        if (w > 0 && h > 0)
            Batch.Draw(BattlePaint.Sheets.Pixel, new Rectangle(X + x * S, Y + y * S, w * S, h * S), new Rectangle(0, 0, 1, 1), color * Opacity);
    }

    public void Sprite(Texture2D sheet, Rectangle source, int x, int y, Color color, int zoom = 1, SpriteEffects flip = SpriteEffects.None)
        => Batch.Draw(sheet, new Rectangle(X + x * S, Y + y * S, source.Width * S * zoom, source.Height * S * zoom), source, color * Opacity, 0f, Vector2.Zero, flip, 0f);
}

/// <summary>
///     The look of the battle screen, in the colors of the LoveStory: panels of night sky with stars and a breath of
///     aurora, brass trims and a heart that beats. Only math and a sprite batch: nothing here knows about the game, so it
///     can be looked at outside of it.
/// </summary>
internal static class BattlePaint
{
    public static BattleSheets Sheets;

    public static readonly Color Ink = new(10, 9, 22);
    public static readonly Color NightHigh = new(40, 50, 112);
    public static readonly Color NightLow = new(17, 17, 46);
    public static readonly Color Gold = new(255, 205, 80);
    public static readonly Color GoldLight = new(255, 240, 180);
    public static readonly Color Brass = new(214, 150, 52);
    public static readonly Color BrassDark = new(128, 86, 36);
    public static readonly Color Cream = new(255, 246, 224);
    public static readonly Color Mint = new(96, 214, 160);
    public static readonly Color MintLight = new(214, 255, 232);
    public static readonly Color Lilac = new(176, 122, 232);
    public static readonly Color LilacLight = new(240, 222, 255);
    public static readonly Color Rose = new(255, 96, 138);

    /// <summary>
    ///     The commands' icons, in the order they are in their sheet.
    /// </summary>
    public enum Icon { Fight, Bag, Team, Run, Book, Back, Skip }

    private enum Charm { Heart, HeartBeat, Star, SmallStar, Chevron }

    public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, MathHelper.Clamp(t, 0f, 1f));

    public static Color Additive(Color color, float amount) => new Color(color.R, color.G, color.B, 0) * amount;

    // A fixed random number for each star, spark...
    public static float Hash(int n)
    {
        unchecked
        {
            var h = (uint)n * 2654435761u;
            h = (h ^ (h >> 15)) * 2246822519u;
            h ^= h >> 13;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    public static float OutBack(float t, float over = 1.5f)
    {
        t = MathHelper.Clamp(t, 0f, 1f) - 1f;
        return t * t * ((over + 1f) * t + over) + 1f;
    }

    public static float OutCubic(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f) - 1f;
        return t * t * t + 1f;
    }

    // How far a row starts from the side, so the corners look cut
    private static int Cut(int row, int h, int cut) => Math.Max(0, cut - Math.Min(row, h - 1 - row));

    /// <summary>
    ///     A box with cut corners in one color.
    /// </summary>
    public static void Box(Canvas c, int w, int h, Color color, int cut = 2)
    {
        for (var row = 0; row < cut; row++)
        {
            var side = Cut(row, h, cut);
            c.Fill(side, row, w - side * 2, 1, color);
            c.Fill(side, h - 1 - row, w - side * 2, 1, color);
        }

        c.Fill(0, cut, w, h - cut * 2, color);
    }

    /// <summary>
    ///     A box that goes from one color down to another in steps, each one breaking into the next in dots.
    /// </summary>
    public static void Fade(Canvas c, int w, int h, Color high, Color low, int cut = 1, int steps = 6)
    {
        for (var i = 0; i < steps; i++)
        {
            int from = h * i / steps, to = h * (i + 1) / steps;
            var color = Mix(high, low, i / (steps - 1f));
            for (var row = from; row < to; row++)
            {
                var side = Cut(row, h, cut);
                if (side == 0 && row >= cut && row < h - cut)
                {
                    var rest = Math.Min(to, h - cut) - row;
                    c.Fill(0, row, w, rest, color);
                    row += rest - 1;
                }
                else
                    c.Fill(side, row, w - side * 2, 1, color);
            }

            if (i == 0)
                continue;
            for (var x = 0; x < w; x += 64)
                c.Sprite(Sheets.Dither, new Rectangle(0, 0, Math.Min(64, w - x), 2), x, from - 1, Mix(high, low, (i - 0.5f) / (steps - 1f)) * 0.8f);
        }
    }

    /// <summary>
    ///     A curtain of aurora inside a box: <paramref name="bottom" /> is the row its bright edge waves around.
    /// </summary>
    public static void Aurora(Canvas c, int x0, int x1, int top, int bottom, float time, float strength, int seed, bool lilac = false)
    {
        for (var x = x0; x < x1; x++)
        {
            var n = x + seed * 37;
            var wave = 3.2f * MathF.Sin(n * 0.031f + time * 0.5f + seed) + 1.6f * MathF.Sin(n * 0.083f - time * 0.8f) + 0.7f * MathF.Sin(n * 0.27f + time * 1.7f);
            var thick = 0.6f + 0.4f * MathF.Sin(n * 0.037f + time * 0.23f + seed * 3f) * MathF.Sin(n * 0.013f - time * 0.17f);
            thick *= Math.Min(1f, Math.Min(x - x0 + 1, x1 - x) / 14f); // Gone before the sides
            var edge = (int)MathF.Round(bottom + wave);
            var h = Math.Min(edge - top, 44);
            if (h < 3)
                continue;
            var source = new Rectangle((n % 64 + 64) % 64, (lilac ? 96 : 48) - h, 1, h);
            c.Sprite(Sheets.Aurora, source, x, edge - h, new Color(255, 255, 255, 130) * (strength * thick));
        }
    }

    public static void Stars(Canvas c, int w, int h, int count, float time, int seed, float strength = 1f)
    {
        for (var i = 0; i < count; i++)
        {
            var twinkle = 0.55f + 0.45f * MathF.Sin(time * (1.2f + Hash(seed + i * 5) * 2.4f) + i * 1.7f);
            int x = 3 + (int)(Hash(seed + i * 5 + 1) * (w - 6)), y = 3 + (int)(Hash(seed + i * 5 + 2) * (h - 6));
            var color = Mix(LilacLight, Hash(seed + i * 5 + 3) > 0.5f ? MintLight : Color.White, 0.6f);
            c.Fill(x, y, 1, 1, color * (strength * twinkle));
            if (twinkle > 0.93f && i % 3 == 0)
            {
                c.Fill(x - 1, y, 3, 1, Additive(color, 0.5f * strength));
                c.Fill(x, y - 1, 1, 3, Additive(color, 0.5f * strength));
            }
        }
    }

    public static void Heart(Canvas c, int x, int y, float beat, Color? color = null)
        => c.Sprite(Sheets.Charms, new Rectangle(beat > 0.5f ? 11 : 0, 0, 11, 11), x, y, color ?? Color.White);

    public static void Star(Canvas c, int x, int y, Color color, bool small = false)
        => c.Sprite(Sheets.Charms, new Rectangle(small ? 33 : 22, 0, 11, 11), x, y, color);

    public static void Chevron(Canvas c, int x, int y, Color color, bool down = false)
        => c.Sprite(Sheets.Charms, new Rectangle(44, 0, 11, 11), x, y, color, 1, down ? SpriteEffects.FlipVertically : SpriteEffects.None);

    public static void DrawIcon(Canvas c, Icon icon, int x, int y, Color? color = null)
        => c.Sprite(Sheets.Icons, new Rectangle((int)icon * 20, 0, 20, 20), x, y, color ?? Color.White);

    /// <summary>
    ///     The drawing of a type: 0 for Normal, then in the order of <c>ID.PokemonType</c>.
    /// </summary>
    public static void DrawEmblem(Canvas c, int type, int x, int y, Color color, int zoom = 1)
        => c.Sprite(Sheets.Emblems, new Rectangle(type * 14, 0, 14, 14), x, y, color, zoom);

    /// <summary>
    ///     How the heart beats: 1 right on the beat, 0 most of the time.
    /// </summary>
    public static float Beat(float time, float perSecond)
    {
        var t = time * perSecond % 1f;
        return t < 0.09f || t is > 0.2f and < 0.27f ? 1f : 0f;
    }

    /// <summary>
    ///     The night sky every panel is made of, inside a brass trim with a light that runs around it.
    /// </summary>
    /// <param name="aurora">How strong the aurora is, 0 to 1.</param>
    /// <param name="ornate">With the story's corners and crest (big boxes).</param>
    /// <param name="heart">How many times the heart of the crest beats per second.</param>
    /// <param name="sky">How many rows the aurora has, from the top. All of them unless it's said.</param>
    public static void Panel(Canvas c, int w, int h, float time, float aurora = 0.5f, int seed = 1, bool ornate = false, float heart = 0.8f, int sky = 0)
    {
        // A soft shadow under it
        Box(c.At(1, 3), w, h, Color.Black * 0.35f, 3);
        Box(c, w, h, Ink, 3);
        Box(c.At(1, 1), w - 2, h - 2, BrassDark, 2);
        c.Fill(3, 1, w - 6, 1, Brass);
        c.Fill(1, 3, 1, h - 6, Brass);
        Box(c.At(2, 2), w - 4, h - 4, Ink, 2);

        var inside = c.At(3, 3);
        int iw = w - 6, ih = h - 6;
        Fade(inside, iw, ih, NightHigh, NightLow);
        if (aurora > 0f)
        {
            var rows = sky > 0 ? sky : ih;
            Aurora(inside, 1, iw - 1, 0, (int)(rows * 0.42f), time, aurora * 0.55f, seed, true);
            Aurora(inside, 1, iw - 1, 0, (int)(rows * 0.66f), time * 0.8f, aurora * 0.42f, seed + 3);
        }

        Stars(inside, iw, ih, Math.Max(4, iw * ih / 900), time, seed * 101);

        // The light that runs along the trim, once in a while
        var run = (int)(time * 90f) % ((w + h) * 5);
        for (var i = 0; i < 14; i++)
        {
            var p = run - i;
            if (p < 3 || p > w + h - 6)
                continue;
            var glow = Additive(GoldLight, 1f - i / 14f);
            if (p < w - 3)
                c.Fill(p, 1, 1, 1, glow);
            else
                c.Fill(w - 2, p - w + 6, 1, 1, glow);
        }

        if (!ornate)
            return;
        var corner = new Rectangle(0, 0, 16, 16);
        c.Sprite(Sheets.Frame, corner, -2, -2, Color.White);
        c.Sprite(Sheets.Frame, corner, w - 14, -2, Color.White, 1, SpriteEffects.FlipHorizontally);
        c.Sprite(Sheets.Frame, corner, -2, h - 14, Color.White, 1, SpriteEffects.FlipVertically);
        c.Sprite(Sheets.Frame, corner, w - 14, h - 14, Color.White, 1, SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically);

        // The crest: a heart that beats between two brass bars
        var middle = w / 2;
        var beat = Beat(time, heart);
        c.Fill(middle - 17, 0, 12, 1, Ink);
        c.Fill(middle - 17, 1, 12, 2, Brass);
        c.Fill(middle - 17, 1, 12, 1, Gold);
        c.Fill(middle + 6, 0, 12, 1, Ink);
        c.Fill(middle + 6, 1, 12, 2, Brass);
        c.Fill(middle + 6, 1, 12, 1, Gold);
        Heart(c, middle - 5, -4, beat);
        if (beat > 0f)
            Star(c, middle - 5, -4, Additive(Rose, 0.35f));
    }

    /// <summary>
    ///     How a button is right now.
    /// </summary>
    public struct ButtonLook
    {
        public Color Color;
        public float Hover; // 0 to 1
        public float Press; // 1 right after the click, down to 0
        public float Shown; // 0 to 1, as it comes in
        public bool Off;
        public int Seed;
    }

    /// <summary>
    ///     A button: a dark plate in its color, with a block for its icon at the left. Under the mouse it lights up, a
    ///     shine crosses it and sparks rise. Returns where to draw on it (it moves).
    /// </summary>
    public static Canvas Button(Canvas c, int w, int h, ButtonLook look, float time, int block)
    {
        var hover = look.Off ? 0f : look.Hover;
        c = c.At((int)((1f - OutBack(look.Shown)) * 26f), (int)MathF.Round(look.Press * 2f - hover * 2f)).Faded(MathHelper.Clamp(look.Shown * 1.6f, 0f, 1f));
        var color = look.Off ? Mix(look.Color, new Color(74, 74, 88), 0.8f) : look.Color;

        if (hover > 0f)
        {
            for (var i = 3; i > 0; i--)
                Box(c.At(-i, -i), w + i * 2, h + i * 2, Additive(color, 0.16f * hover), 3 + i);
        }

        Box(c.At(0, 2), w, h, Ink, 3);
        Box(c, w, h, Ink, 3);
        Box(c.At(1, 1), w - 2, h - 2, Mix(Mix(color, Ink, 0.25f), Gold, hover), 2);
        var inside = c.At(2, 2);
        int iw = w - 4, ih = h - 4;
        Fade(inside, iw, ih, Mix(color, NightLow, 0.52f - 0.2f * hover), Mix(color, NightLow, 0.8f - 0.2f * hover), 1, 5);
        // The icon's block, with a slanted edge
        for (var row = 0; row < ih; row++)
        {
            var end = block + (ih - 1 - row) / 3;
            var side = Cut(row, ih, 1);
            inside.Fill(side, row, end - side, 1, Mix(color, Color.White, row < 2 ? 0.35f : 0.06f * hover) * (row > ih - 3 ? 0.8f : 1f));
            inside.Fill(end, row, 1, 1, Mix(color, Color.White, 0.55f));
            inside.Fill(end + 1, row, 1, 1, Ink * 0.55f);
        }

        inside.Fill(1, 0, iw - 2, 1, Additive(Color.White, 0.16f + 0.16f * hover));

        if (hover > 0f)
        {
            // A shine crossing it, then a pause
            var sweep = (int)(time * 150f) % (iw * 3) - 14;
            for (var row = 0; row < ih; row++)
            {
                var from = Math.Max(1, sweep - row / 2);
                var to = Math.Min(iw - 1, sweep - row / 2 + 9);
                if (to > from)
                    inside.Fill(from, row, to - from, 1, Additive(Color.White, 0.13f * hover));
            }

            for (var i = 0; i < 9; i++)
            {
                var life = (time * (0.5f + Hash(look.Seed + i) * 0.5f) + Hash(look.Seed + i * 3)) % 1f;
                var x = 4 + (int)(Hash(look.Seed + i * 7) * (w - 8) + MathF.Sin(time * 3f + i) * 2f);
                c.Fill(x, (int)(h - 2 - life * (h + 9)), life < 0.5f ? 2 : 1, life < 0.5f ? 2 : 1, Additive(Mix(color, Color.White, 0.5f), hover * MathF.Sin(life * MathF.PI)));
            }
        }

        if (look.Press > 0f)
            Box(inside, iw, ih, Additive(Color.White, look.Press * 0.7f), 1);
        return c;
    }

    /// <summary>
    ///     The heart that points at the button under the mouse.
    /// </summary>
    public static void Pointer(Canvas c, int h, float hover, float time)
    {
        if (hover > 0.05f)
            Heart(c.Faded(hover), -13 + (int)MathF.Round(MathF.Sin(time * 7f) * 1.4f), h / 2 - 5, Beat(time, 1.6f));
    }

    /// <summary>
    ///     A small rounded label, like a type's or a status's.
    /// </summary>
    public static void Pill(Canvas c, int w, int h, Color color, bool lit = false)
    {
        Box(c, w, h, Ink, 2);
        Box(c.At(1, 1), w - 2, h - 2, Mix(color, Ink, 0.28f), 1);
        c.Fill(2, 1, w - 4, Math.Max(1, h / 2 - 2), Mix(color, Color.White, lit ? 0.35f : 0.1f));
    }

    /// <summary>
    ///     The colors of an HP bar: light, body and shade.
    /// </summary>
    public static (Color Light, Color Body, Color Shade) HpColors(float part) => part switch
    {
        > 0.5f => (new Color(206, 255, 214), new Color(86, 220, 140), new Color(34, 148, 116)),
        > 0.2f => (new Color(255, 246, 190), new Color(255, 200, 74), new Color(206, 128, 40)),
        _ => (new Color(255, 206, 206), new Color(255, 92, 110), new Color(178, 36, 84))
    };

    /// <summary>
    ///     An HP bar, slanted like its plate. What was just lost stays lit for a moment behind it.
    /// </summary>
    public static void HpBar(Canvas c, int x, int y, int w, int h, float part, float ghost, float time)
    {
        var low = part is > 0f and <= 0.2f ? 0.5f + 0.5f * MathF.Sin(time * 9f) : 0f;
        var (light, body, shade) = HpColors(part);
        if (low > 0f)
            (light, body) = (Mix(light, Color.White, low * 0.6f), Mix(body, new Color(255, 170, 170), low * 0.5f));
        int full = part > 0f ? Math.Max(1, (int)MathF.Round(w * part)) : 0, lost = (int)MathF.Round(w * ghost);
        for (var row = -1; row <= h; row++)
        {
            var at = x + (h - row) / 2;
            c.Fill(at - 1, y + row, w + 2, 1, Ink);
            if (row < 0 || row == h)
                continue;
            c.Fill(at, y + row, w, 1, row < 2 ? new Color(28, 22, 48) : new Color(44, 36, 70));
            if (lost > full)
                c.Fill(at + full, y + row, lost - full, 1, row < h / 2 ? new Color(255, 250, 230) : new Color(255, 176, 150));
            c.Fill(at, y + row, full, 1, row < h * 0.3f ? light : row < h * 0.72f ? body : shade);
        }

        // Quarter marks, and a glint crossing it once in a while
        for (var i = 1; i < 4; i++)
            for (var row = h / 2; row < h; row++)
                c.Fill(x + (h - row) / 2 + w * i / 4, y + row, 1, 1, Ink * 0.35f);
        var glint = (int)(time * 70f) % (w * 4);
        for (var row = 0; row < h; row++)
        {
            var from = glint - row / 2;
            if (from >= 0 && from + 4 < full)
                c.Fill(x + (h - row) / 2 + from, y + row, 4, 1, Additive(Color.White, 0.35f));
        }
    }

    /// <summary>
    ///     A stone set in the HP bar, where the armor of whoever has one holds: golden until it's broken.
    /// </summary>
    public static void HpMark(Canvas c, int x, int y, int h, bool holds, float time)
    {
        var (light, body, shade) = holds ? (new Color(255, 240, 200), new Color(240, 178, 88), new Color(150, 96, 60)) : (new Color(120, 108, 128), new Color(84, 74, 98), new Color(58, 50, 74));
        for (var row = -3; row < h + 3; row++)
        {
            var half = Math.Min(3, Math.Min(row + 3, h + 2 - row));
            c.Fill(x - half - 1, y + row, half * 2 + 3, 1, Ink);
            if (row is -3 || row == h + 2)
                continue;
            c.Fill(x - half, y + row, half + 1, 1, row < h / 2 ? light : body);
            c.Fill(x + 1, y + row, half, 1, row < h / 2 ? body : shade);
        }

        if (holds)
            c.Fill(x - 1, y + 1, 1, 2, Mix(light, Color.White, 0.5f + 0.5f * MathF.Sin(time * 4f)));
    }

    /// <summary>
    ///     The EXP bar: thin, from lilac to mint, with a spark at its tip.
    /// </summary>
    public static void ExpBar(Canvas c, int x, int y, int w, float part, float time)
    {
        c.Fill(x - 1, y - 1, w + 2, 4, Ink);
        c.Fill(x, y, w, 2, new Color(38, 32, 66));
        var full = (int)MathF.Round(w * MathHelper.Clamp(part, 0f, 1f));
        for (var i = 0; i < full; i += 8)
        {
            var color = Mix(Lilac, Mint, i / (float)w);
            c.Fill(x + i, y, Math.Min(8, full - i), 1, Mix(color, Color.White, 0.45f));
            c.Fill(x + i, y + 1, Math.Min(8, full - i), 1, color);
        }

        if (full > 1 && full < w)
            Star(c, x + full - 6, y - 5, Additive(MintLight, 0.6f + 0.4f * MathF.Sin(time * 5f)), true);
    }

    /// <summary>
    ///     The plate a Pokémon's name and HP are on: night sky leaning to one side, with a trim in the color of its type.
    /// </summary>
    /// <param name="right">Coming out of the right side of the screen instead of the left.</param>
    /// <param name="flash">White of a hit it just took, 0 to 1.</param>
    /// <param name="gray">Knocked out, 0 to 1.</param>
    public static void Plate(Canvas c, int w, int h, bool right, Color trim, float time, float flash, float gray)
    {
        const int past = 8; // It goes on past the edge of the screen, so no gap opens when it bounces
        var lean = h / 2;
        trim = Mix(trim, new Color(96, 96, 110), gray);
        for (var pass = 0; pass < 3; pass++)
        {
            var o = pass == 0 ? c.At(right ? -1 : 1, 3) : c;
            for (var row = 0; row < h; row++)
            {
                var slant = (h - 1 - row) * lean / h;
                int from = right ? slant : -past, to = right ? w + past : w - lean + slant;
                switch (pass)
                {
                    case 0:
                        o.Fill(from, row, to - from, 1, Color.Black * 0.35f);
                        break;
                    case 1:
                        o.Fill(from, row, to - from, 1, Ink);
                        if (row == 0 || row == h - 1)
                            break;
                        // The body, darker down, with the trim along the leaning side
                        var body = Mix(NightHigh, NightLow, MathF.Floor(row * 6f / h) / 5f);
                        body = Mix(body, new Color(40, 40, 52), gray * 0.8f);
                        var lit = row == 1 ? 0.22f : 0f;
                        o.Fill(right ? from + 1 : from, row, to - from - 1, 1, Mix(body, Color.White, lit));
                        if (right)
                        {
                            o.Fill(from + 1, row, 1, 1, Mix(trim, Color.White, 0.5f));
                            o.Fill(from + 2, row, 3, 1, trim);
                            o.Fill(from + 5, row, 1, 1, Ink);
                            o.Fill(from + 6, row, 1, 1, row < h / 2 ? Gold : Brass);
                        }
                        else
                        {
                            o.Fill(to - 2, row, 1, 1, Mix(trim, Color.White, 0.5f));
                            o.Fill(to - 5, row, 3, 1, trim);
                            o.Fill(to - 6, row, 1, 1, Ink);
                            o.Fill(to - 7, row, 1, 1, row < h / 2 ? Gold : Brass);
                        }

                        break;
                }
            }
        }

        // The brass line at the bottom, and the sky inside
        if (right)
            c.Fill(7, h - 2, w - 7, 1, BrassDark);
        else
            c.Fill(0, h - 2, w - lean - 7, 1, BrassDark);
        var sky = c.Faded(1f - gray * 0.8f);
        int x0 = right ? lean + 8 : 0, x1 = right ? w : w - lean - 8;
        Aurora(sky, x0, x1, 1, (int)(h * 0.48f), time, 0.36f, right ? 7 : 2, right);
        Stars(sky.At(x0, 0), x1 - x0, h - 2, 12, time, right ? 900 : 300, 0.9f);
        if (flash <= 0f)
            return;
        for (var row = 1; row < h - 1; row++)
        {
            var slant = (h - 1 - row) * lean / h;
            int from = right ? slant : 0, to = right ? w : w - lean + slant;
            c.Fill(from + 1, row, to - from - 2, 1, Additive(Color.White, flash * 0.75f));
        }
    }
}
