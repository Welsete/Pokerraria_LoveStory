using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.GUI.TurnBased;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;
using S = Pokerraria.Content.GUI.TurnBased.BattleScreenPaint;

namespace Pokerraria.Content.GUI.Dex;

/// <summary>
///     The pieces of the Pokédex, in the look of the LoveStory: a window of night sky where each Pokémon obtained lights
///     up. Everything is in art pixels (see <see cref="Canvas" />); nothing here knows about the game.
/// </summary>
internal static class DexPaint
{
    /// <summary>
    ///     The small drawings, from <c>tools/gui/draw_dex.py</c>.
    /// </summary>
    public static Texture2D Marks;

    // Sizes in art pixels
    public const int Width = 600;
    public const int SlotWidth = 42;
    public const int SlotHeight = 40;
    public const int Gap = 3;
    public const int Columns = 6;
    public const int ListWidth = Columns * SlotWidth + (Columns - 1) * Gap;
    public const int PageWidth = 298;

    /// <summary>
    ///     The small drawings, in the order they are in their sheet.
    /// </summary>
    public enum Mark { Ball, Eye, Globe, Sparkle, Lock, Arrow, Order, Funnel, Ruler, Weight, GreatBall, UltraBall, MasterBall, Sun, Moon, Clock, Gem }

    private static readonly Color Dim = new(150, 158, 204);
    private static readonly Color Edge = new(58, 64, 122);
    private static readonly Color Well = new(22, 23, 56);

    public static void DrawMark(Canvas c, Mark mark, int x, int y, Color? color = null, bool flip = false)
        => c.Sprite(Marks, new Rectangle((int)mark * 13, 0, 13, 13), x, y, color ?? Color.White, 1, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None);

    private static Color Lit(Color color, float amount) => P.Mix(color, Color.White, amount);

    private static int Swing(float time, float speed, float size, float offset = 0f) => (int)MathF.Round(MathF.Sin(time * speed + offset) * size);

    // The window ------------------------------------------------------------------------------------------------------

    /// <summary>
    ///     The window itself. Its aurora gets stronger as the Pokédex fills up (<paramref name="filled" />, 0 to 1).
    /// </summary>
    public static void Window(Canvas c, int w, int h, float time, float filled)
        => P.Panel(c, w, h, time, 0.55f + 0.6f * filled, 4, true, 0.8f, 74);

    public static int TabWidth(string text, int s) => (int)(S.Text.Width(text, 6f * s) / s) + 33;

    /// <summary>
    ///     A tab over the window, from its top border up. The open one is part of the window.
    /// </summary>
    public static void Tab(Canvas c, int w, string text, Mark? mark, bool open, float hover, float time)
    {
        var up = open ? 19 : 15 + (int)MathF.Round(hover * 2f);
        var t = c.At(0, -up);
        var h = up + (open ? 4 : 0);
        for (var row = 0; row < h; row++)
        {
            var side = Math.Max(0, 3 - row);
            var shade = open ? P.NightHigh : P.Mix(P.Mix(P.NightHigh, P.NightLow, 0.75f), P.NightHigh, hover * 0.6f);
            t.Fill(side, row, w - side * 2, 1, P.Ink);
            if (row == 0)
                continue;
            t.Fill(side + 1, row, w - side * 2 - 2, 1, open ? row < 3 ? P.Gold : P.Brass : P.Mix(P.BrassDark, P.Gold, hover));
            if (row > 1)
                t.Fill(side + 2, row, w - side * 2 - 4, 1, P.Mix(Lit(shade, 0.1f), shade, row / 9f));
        }

        if (open)
            P.Stars(t.At(2, 2), w - 4, h - 3, 5, time, 70 + w);
        var tone = open ? P.Cream : P.Mix(Dim, P.Cream, hover);
        if (mark is { } drawing)
            DrawMark(t, drawing, 8, 2, open ? Color.White : P.Mix(new Color(150, 150, 190), Color.White, hover));
        else
            P.Heart(t, 9, 4, open ? P.Beat(time, 0.8f) : 0f, open ? Color.White : P.Mix(new Color(150, 150, 190), Color.White, hover));
        S.Write(t, text, 25, 6f, 6f, tone);
    }

    /// <summary>
    ///     How much of the Pokédex is filled: a thread of aurora with a star at its tip.
    /// </summary>
    public static void Progress(Canvas c, int w, float part, float time)
    {
        P.Box(c, w, 7, P.Ink, 2);
        P.Box(c.At(1, 1), w - 2, 5, new Color(38, 34, 72), 1);
        var full = Math.Max(2, (int)MathF.Round((w - 2) * MathHelper.Clamp(part, 0f, 1f)));
        for (var x = 0; x < full; x++)
        {
            var wave = 0.5f + 0.5f * MathF.Sin(x * 0.11f - time * 2.2f);
            var color = P.Mix(P.Mix(P.Lilac, P.Mint, x / (float)w), Color.White, wave * 0.28f);
            var side = x == 0 || x == w - 3 ? 1 : 0;
            c.Fill(1 + x, 1 + side, 1, 5 - side * 2, color);
            c.Fill(1 + x, 1 + side, 1, 1, Lit(color, 0.5f));
        }

        if (full < w - 2)
            P.Star(c, full - 5, -2, P.Additive(P.MintLight, 0.75f + 0.25f * MathF.Sin(time * 4f)), true);
    }

    /// <summary>
    ///     A small plate that can be clicked: a filter, an arrow...
    /// </summary>
    public static Canvas Plate(Canvas c, int w, int h, float hover, bool open = false, bool off = false)
    {
        c = c.At(0, -(int)MathF.Round(hover * 1.2f));
        P.Box(c.At(0, 1), w, h, P.Ink, 2);
        P.Box(c, w, h, P.Ink, 2);
        P.Box(c.At(1, 1), w - 2, h - 2, off ? new Color(48, 50, 84) : open ? P.Gold : P.Mix(P.BrassDark, P.Gold, hover), 1);
        P.Fade(c.At(2, 2), w - 4, h - 4, P.Mix(new Color(46, 54, 112), new Color(74, 84, 160), hover), P.Mix(new Color(28, 30, 74), new Color(48, 54, 116), hover), 1, 3);
        return c;
    }

    /// <summary>
    ///     A filter: what it's about and what's chosen.
    /// </summary>
    public static void Chip(Canvas c, int w, int h, string label, string value, Color tone, Mark mark, int emblem, float hover, bool open)
    {
        c = Plate(c, w, h, hover, open);
        if (emblem >= 0)
            P.DrawEmblem(c, emblem, 3, (h - 14) / 2, tone);
        else
            DrawMark(c, mark, 3, (h - 13) / 2);
        var used = S.Write(c, label, 19, (h - 4.8f) / 2f, 4.8f, Dim, 0f, w * 0.45f);
        S.Write(c, value, 19 + used + 4, (h - 5.6f) / 2f, 5.6f, P.Mix(tone, Color.White, 0.2f), 0f, w - 24 - used - 3);
    }

    public static void Arrow(Canvas c, int w, int h, bool right, float hover, bool off, float time)
    {
        c = Plate(c, w, h, off ? 0f : hover, false, off);
        var push = off ? 0 : (int)MathF.Round(hover * (1f + MathF.Sin(time * 9f)) * (right ? 1f : -1f));
        DrawMark(c, Mark.Arrow, (w - 13) / 2 + push, (h - 13) / 2, off ? new Color(92, 94, 132) : Color.White, right);
    }

    // The list --------------------------------------------------------------------------------------------------------

    /// <summary>
    ///     A Pokémon's place in the list.
    /// </summary>
    public struct SlotLook
    {
        public string Number; // Null to leave it out
        public int State; // 0 not seen yet, 1 seen, 2 obtained
        public Color Color; // Of its type
        public Picture Picture;
        public float Hover, Shown, Glow;
        public bool Picked;
        public int Seed;
    }

    /// <summary>
    ///     A small drawing of a Pokémon and how many screen pixels each of its own takes.
    /// </summary>
    public readonly record struct Picture(Texture2D Sheet, Rectangle Source, float Texel)
    {
        /// <summary>
        ///     Draws it with the middle of its bottom at a point, in art pixels.
        /// </summary>
        public void Draw(Canvas c, float x, float bottom, Color color)
        {
            if (Sheet == null)
                return;
            int w = (int)MathF.Round(Source.Width * Texel), h = (int)MathF.Round(Source.Height * Texel);
            c.Batch.Draw(Sheet, new Rectangle(c.X + (int)MathF.Round(x * c.S - w / 2f), c.Y + (int)MathF.Round(bottom * c.S) - h, w, h), Source, color * c.Opacity);
        }

        public float Tall(int s) => Source.Height * Texel / s;
    }

    // The color of a Pokémon that was only seen: in the moonlight
    private static readonly Color Moonlit = new(104, 118, 184);

    public static void Slot(Canvas c, SlotLook look, float time)
    {
        if (look.Shown <= 0f)
            return;
        const int w = SlotWidth, h = SlotHeight;
        c = c.At(0, (int)((1f - P.OutBack(look.Shown)) * 9f)).Faded(MathHelper.Clamp(look.Shown * 1.6f, 0f, 1f));
        var own = c.At(0, -(int)MathF.Round(look.Hover * 2f));
        var (high, low, edge) = look.State switch
        {
            2 => (P.Mix(look.Color, P.NightLow, 0.4f), P.Mix(look.Color, P.NightLow, 0.8f), P.Mix(P.Brass, look.Color, 0.25f)),
            1 => (new Color(42, 48, 98), new Color(26, 28, 66), new Color(84, 96, 154)),
            _ => (new Color(24, 26, 62), new Color(16, 16, 43), new Color(38, 42, 88))
        };
        var light = Math.Max(look.Hover, look.Picked ? 0.85f : 0f);
        var glow = Math.Max(light * 0.5f, look.Glow * (0.6f + 0.4f * MathF.Sin(time * 7f)));
        for (var i = 2; i > 0 && glow > 0.02f; i--)
            P.Box(own.At(-i, -i), w + i * 2, h + i * 2, P.Additive(look.State == 2 ? Lit(look.Color, 0.3f) : P.Lilac, 0.24f * glow), 2 + i);
        P.Box(c.At(0, 2), w, h, P.Ink * 0.7f, 2);
        P.Box(own, w, h, P.Ink, 2);
        P.Box(own.At(1, 1), w - 2, h - 2, P.Mix(P.Mix(edge, P.Gold, light), P.GoldLight, look.Glow * 0.8f), 1);
        P.Fade(own.At(2, 2), w - 4, h - 4, high, low, 1, 4);

        if (look.State == 0)
        {
            // A star that hasn't lit up
            var twinkle = 0.34f + 0.2f * MathF.Sin(time * (1.1f + P.Hash(look.Seed) * 1.4f) + look.Seed) + look.Hover * 0.4f;
            P.Star(own, w / 2 - 5, h / 2 - 4, new Color(150, 162, 230) * twinkle, P.Hash(look.Seed + 5) < 0.55f);
        }
        else
        {
            if (look.State == 2)
            {
                own.Fill(3, 2, w - 6, 1, P.Additive(Color.White, 0.2f));
                for (var i = 0; i < 3; i++)
                    own.Fill(9 - i * 2 + 2, h - 8 + i, w - 22 + i * 4 - 4, 1, P.Ink * 0.34f);
            }

            var hop = look.Hover > 0.1f ? MathF.Abs(MathF.Sin(time * 7f)) * 2.4f * look.Hover : 0f;
            var tall = look.Picture.Sheet == null ? 0f : look.Picture.Tall(c.S);
            look.Picture.Draw(own, w / 2f, Math.Min(h - 4f, h / 2f + 3f + tall / 2f) - hop, look.State == 2 ? Color.White : P.Mix(Moonlit, Color.White, look.Hover * 0.25f));
        }

        if (look.Number != null)
            S.Write(own, look.Number, 4, 4f, 4.4f, look.State switch { 2 => P.Cream, 1 => new Color(178, 188, 230), _ => new Color(98, 106, 164) });
        if (look.Picked)
            P.Heart(own, w - 8, -4, P.Beat(time, 1.2f));
    }

    /// <summary>
    ///     The tray where a type is picked: its frame. Each type goes on a <see cref="Type" />.
    /// </summary>
    public static void Tray(Canvas c, int w, int h, float time) => P.Panel(c, w, h, time, 0.4f, 8);

    /// <summary>
    ///     A type: its drawing and its name on a plate of its color.
    /// </summary>
    public static void Type(Canvas c, int w, int h, string name, int emblem, Color color, float hover = 0f, bool on = false)
    {
        if (hover > 0.02f || on)
            P.Box(c.At(-1, -1), w + 2, h + 2, on ? P.Gold : P.GoldLight * hover, 3);
        P.Pill(c, w, h, P.Mix(color, P.Ink, 0.12f), hover > 0.5f);
        P.DrawEmblem(c, emblem, 2, (h - 14) / 2 + 1, P.Mix(color, P.Ink, 0.6f));
        P.DrawEmblem(c, emblem, 2, (h - 14) / 2, Color.White);
        S.Write(c, name, 17 + (w - 20) / 2f, (h - 5.2f) / 2f, 5.2f, Color.White, 0.5f, w - 22);
    }

    // The page of a Pokémon -------------------------------------------------------------------------------------------

    /// <summary>
    ///     What's in the air of a place.
    /// </summary>
    public enum Air { None, Fireflies, Rain, Petals, Snow, Embers, Spores, Dust, Glints, Drops, Mist, Wisps, Sea }

    /// <summary>
    ///     A place: its picture, what moves in it, the color of that and how much aurora its sky has.
    /// </summary>
    public struct Place
    {
        public Texture2D Picture;
        public Air Air;
        public Color Color;
        public float Aurora;
        public bool Lilac;
    }

    private const int PlaceWidth = 328, PlaceHeight = 128, PlaceFloor = 104;

    /// <summary>
    ///     How far from the bottom of the scene the floor is.
    /// </summary>
    public const int Floor = PlaceHeight - PlaceFloor;

    /// <summary>
    ///     The window to the place where a Pokémon lives, with it inside. The layers of the place move apart as the mouse
    ///     goes around (<paramref name="look" />, -1 to 1).
    /// </summary>
    /// <param name="shown">0 to 1, as the place comes in.</param>
    /// <param name="inside">Draws the Pokémon, on a canvas that starts at the top left of the place.</param>
    public static void Scene(Canvas c, int w, int h, Place place, float look, float shown, float time, Action<Canvas, int, int> inside)
    {
        P.Box(c, w, h, P.Ink, 3);
        P.Box(c.At(1, 1), w - 2, h - 2, P.BrassDark, 2);
        c.Fill(3, 1, w - 6, 1, P.Brass);
        P.Box(c.At(2, 2), w - 4, h - 4, P.Ink, 1);
        c = c.At(3, 3);
        w -= 6;
        h -= 6;
        c.Fill(0, 0, w, h, P.NightLow);
        if (place.Picture != null)
        {
            Layer(0, 3f);
            if (place.Aurora > 0f)
            {
                P.Aurora(c, 0, w, 0, h * 30 / 100, time, place.Aurora * 0.8f, 11, !place.Lilac);
                P.Aurora(c, 0, w, 0, h * 44 / 100, time * 0.8f, place.Aurora * 0.7f, 14, place.Lilac);
            }

            if (place.Air != Air.Rain && place.Aurora > 0f)
                P.Stars(c, w, h * 40 / 100, 16, time, 640, 0.9f);
            Layer(1, 7f);
            Fill(c, w, h, place, time, false);
        }

        inside?.Invoke(c, w, h);
        if (place.Picture != null)
        {
            Fill(c, w, h, place, time, true);
            Layer(2, 14f);
        }

        // It comes in from the dark
        if (shown < 1f)
            c.Fill(0, 0, w, h, P.Ink * (1f - shown));

        void Layer(int layer, float depth)
        {
            var x = Math.Clamp((PlaceWidth - w) / 2 + (int)MathF.Round(look * depth), 0, PlaceWidth - w);
            c.Sprite(place.Picture, new Rectangle(x, (layer + 1) * PlaceHeight - h, w, h), 0, 0, Color.White);
        }
    }

    // What's in the air: some of it behind the Pokémon and some in front
    private static void Fill(Canvas c, int w, int h, Place place, float time, bool front)
    {
        int seed = front ? 500 : 100, floor = h - Floor;
        var color = place.Color;
        switch (place.Air)
        {
            case Air.Fireflies:
                for (var i = 0; i < 11; i++)
                {
                    float a = P.Hash(seed + i), b = P.Hash(seed + i * 3 + 1);
                    var x = a * w + MathF.Sin(time * (0.4f + b * 0.5f) + i * 2f) * 16f;
                    var y = floor - 6 - b * h * 0.55f + MathF.Sin(time * (0.7f + a * 0.6f) + i) * 7f;
                    var light = MathF.Pow(0.5f + 0.5f * MathF.Sin(time * (1.6f + a * 1.4f) + i * 1.9f), 2f);
                    Dot(c, w, h, x, y, color, light);
                }

                break;
            case Air.Rain:
                for (var i = 0; i < 46; i++)
                {
                    var t = (time * (1.5f + P.Hash(seed + i) * 0.7f) + P.Hash(seed + i * 7)) % 1f;
                    var y = (int)(t * (h + 20)) - 14;
                    var x = (int)(P.Hash(seed + i * 5) * (w + 40) - y * 0.22f);
                    for (var k = 0; k < 8; k += 2)
                        Put(c, w, Math.Min(h, floor + 4), x - k / 4, y + k, 1, 2, color * (front ? 0.55f : 0.35f));
                    if (t > 0.86f && i % 2 == 0)
                        Put(c, w, h, x - 1 - i % 3, floor + 1 - i % 2, 3, 1, color * 0.5f);
                }

                // A far lightning, once in a while
                var flash = time % 7.3f;
                if (!front && flash < 0.34f && (flash < 0.08f || flash > 0.15f))
                    c.Fill(0, 0, w, floor, P.Additive(new Color(150, 170, 230), 0.3f * (1f - flash / 0.34f)));
                break;
            case Air.Petals:
            case Air.Snow:
                var snow = place.Air == Air.Snow;
                for (var i = 0; i < (snow ? 34 : 13); i++)
                {
                    var t = (time * (0.07f + P.Hash(seed + i) * 0.09f) + P.Hash(seed + i * 7)) % 1f;
                    var y = t * (h + 6) - 3;
                    var x = P.Hash(seed + i * 5) * w + MathF.Sin(time * (0.8f + P.Hash(seed + i * 2)) + i) * 7f + t * (snow ? 14f : 40f);
                    x = (x % w + w) % w;
                    var size = snow ? i % 5 == 0 ? 2 : 1 : 1;
                    var tone = snow ? Color.White * (0.55f + 0.45f * P.Hash(i)) : P.Mix(color, Color.White, P.Hash(i) * 0.6f);
                    Put(c, w, h, (int)x, (int)y, snow ? size : MathF.Sin(time * 4f + i) > 0f ? 2 : 1, size, tone);
                }

                break;
            case Air.Embers:
            case Air.Spores:
                var ember = place.Air == Air.Embers;
                for (var i = 0; i < 20; i++)
                {
                    var t = (time * (ember ? 0.16f + P.Hash(seed + i) * 0.2f : 0.06f + P.Hash(seed + i) * 0.07f) + P.Hash(seed + i * 7)) % 1f;
                    var x = P.Hash(seed + i * 5) * w + MathF.Sin(time * (1f + P.Hash(seed + i * 2)) + i * 1.3f) * 6f;
                    var light = MathF.Sin(t * MathF.PI);
                    Dot(c, w, h, x, h - t * (h + 4), ember ? P.Mix(color, new Color(255, 240, 170), light * 0.6f) : color, light * (ember ? 1f : 0.85f), i % 4 != 0);
                }

                break;
            case Air.Dust:
                for (var i = 0; i < 16; i++)
                {
                    var t = (time * (0.03f + P.Hash(seed + i) * 0.04f) + P.Hash(seed + i * 7)) % 1f;
                    Put(c, w, h, (int)(t * w), (int)(P.Hash(seed + i * 5) * (floor + 6) + MathF.Sin(time * 0.7f + i) * 5f), i % 6 == 0 ? 2 : 1, 1, color * (0.28f + 0.3f * MathF.Sin(t * MathF.PI)));
                }

                break;
            case Air.Glints:
                for (var i = 0; i < 9; i++)
                {
                    // Each one shines somewhere else every time
                    var beat = time * (0.35f + P.Hash(seed + i) * 0.3f) + P.Hash(seed + i * 3);
                    var turn = (int)beat;
                    var light = MathF.Max(0f, MathF.Sin(beat % 1f * MathF.PI * 1.6f));
                    Twinkle(c, w, h, (int)(P.Hash(seed + i * 11 + turn * 17) * w), (int)(P.Hash(seed + i * 13 + turn * 29) * floor), color, light);
                }

                break;
            case Air.Sea:
                if (front)
                    break;
                for (var i = 0; i < 20; i++)
                {
                    var beat = time * (0.8f + P.Hash(seed + i) * 0.8f) + P.Hash(seed + i * 3);
                    var turn = (int)beat;
                    var y = h - PlaceHeight + 76 + (int)(P.Hash(seed + i * 13 + turn * 29) * 15f);
                    Put(c, w, h, (int)(P.Hash(seed + i * 11 + turn * 17) * w), y, 2 + i % 3, 1, color * (0.8f * MathF.Sin(beat % 1f * MathF.PI)));
                }

                break;
            case Air.Drops:
                for (var i = 0; i < 5; i++)
                {
                    if (i % 2 == (front ? 0 : 1))
                        continue;
                    var t = (time * (0.35f + P.Hash(seed + i) * 0.2f) + P.Hash(seed + i * 7)) % 1f;
                    var x = (int)(w * (0.08f + 0.84f * P.Hash(seed + i * 5)));
                    var fall = t / 0.6f;
                    if (fall < 1f)
                        Put(c, w, h, x, (int)(14 + fall * fall * (floor - 14)), 1, 3, color * 0.9f);
                    else if (t < 0.85f)
                    {
                        var ring = (int)((t - 0.6f) / 0.25f * 7f);
                        Put(c, w, h, x - ring, floor + 1, 2, 1, color * (1f - ring / 8f));
                        Put(c, w, h, x + ring, floor + 1, 2, 1, color * (1f - ring / 8f));
                    }
                }

                break;
            case Air.Mist:
                for (var row = 0; row < 16; row++)
                {
                    var y = floor - 8 + row + (front ? 6 : 0);
                    if (y >= h)
                        break;
                    for (var i = 0; i < 4; i++)
                    {
                        var from = (P.Hash(seed + row * 5 + i) * w * 1.4f + time * (3f + row % 4 * 1.6f) * (front ? 1f : -0.7f)) % (w + 90f);
                        from = (from + w + 90f) % (w + 90f) - 90f;
                        Put(c, w, h, (int)from, y, 40 + (int)(P.Hash(seed + row * 9 + i) * 50f), 1, color * (0.1f + 0.05f * MathF.Sin(row * 0.4f)));
                    }
                }

                break;
            case Air.Wisps:
                for (var i = 0; i < 12; i++)
                {
                    var t = (time * (0.09f + P.Hash(seed + i) * 0.1f) + P.Hash(seed + i * 7)) % 1f;
                    var x = P.Hash(seed + i * 5) * w + MathF.Sin(t * 9f + i) * 8f;
                    var y = floor + 4 - t * h * 0.7f;
                    for (var k = 0; k < 4; k++)
                        Put(c, w, h, (int)(x + MathF.Sin(t * 9f + i - k * 0.5f) * 2f), (int)y + k * 2, 1, 2, P.Additive(color, (1f - k / 4f) * 0.55f * MathF.Sin(t * MathF.PI)));
                }

                break;
        }
    }

    // A pixel or a few, only inside of the scene
    private static void Put(Canvas c, int w, int h, int x, int y, int wide, int tall, Color color)
    {
        int right = Math.Min(w, x + wide), bottom = Math.Min(h, y + tall);
        (x, y) = (Math.Max(0, x), Math.Max(0, y));
        c.Fill(x, y, right - x, bottom - y, color);
    }

    private static void Dot(Canvas c, int w, int h, float x, float y, Color color, float light, bool small = false)
    {
        if (light < 0.04f)
            return;
        int px = (int)x, py = (int)y;
        if (!small)
        {
            Put(c, w, h, px - 2, py - 1, 5, 3, P.Additive(color, 0.12f * light));
            Put(c, w, h, px - 1, py - 2, 3, 5, P.Additive(color, 0.12f * light));
            Put(c, w, h, px - 1, py, 3, 1, P.Additive(color, 0.4f * light));
            Put(c, w, h, px, py - 1, 1, 3, P.Additive(color, 0.4f * light));
        }

        Put(c, w, h, px, py, 1, 1, P.Mix(color, Color.White, 0.6f) * light);
    }

    private static void Twinkle(Canvas c, int w, int h, int x, int y, Color color, float light)
    {
        if (light <= 0f)
            return;
        var arm = (int)(light * 3.4f);
        Put(c, w, h, x - arm, y, arm * 2 + 1, 1, P.Additive(color, 0.7f * light));
        Put(c, w, h, x, y - arm, 1, arm * 2 + 1, P.Additive(color, 0.7f * light));
        Put(c, w, h, x, y, 1, 1, Color.White * light);
    }

    /// <summary>
    ///     The Pokémon standing in its place, cut where the place ends, with its shadow. <paramref name="texel" /> is how
    ///     many screen pixels each of its own takes.
    /// </summary>
    public static void Actor(Canvas c, int w, int h, Texture2D sheet, Rectangle source, Vector2 origin, int texel, float x, float feet, Color color, bool flying)
    {
        var half = Math.Clamp(source.Width * texel / (float)c.S * 0.26f, 9f, 46f) * (flying ? 0.7f : 1f);
        for (var row = -2; row <= 2; row++)
        {
            var side = (int)(half * MathF.Sqrt(1f - row * row / 7f));
            Put(c, w, h, (int)x - side, (int)feet + row, side * 2, 1, P.Ink * (0.34f * color.A / 255f));
        }

        // Whole pixels of the picture, up to the edges
        int left = c.X + (int)MathF.Round(x * c.S - origin.X * texel), top = c.Y + (int)MathF.Round(feet * c.S - origin.Y * texel);
        int cutLeft = Math.Max(0, CeilDiv(c.X - left, texel)), cutTop = Math.Max(0, CeilDiv(c.Y - top, texel));
        var cutRight = Math.Max(0, CeilDiv(left + source.Width * texel - (c.X + w * c.S), texel));
        var cutBottom = Math.Max(0, CeilDiv(top + source.Height * texel - (c.Y + h * c.S), texel));
        var part = new Rectangle(source.X + cutLeft, source.Y + cutTop, source.Width - cutLeft - cutRight, source.Height - cutTop - cutBottom);
        if (part.Width > 0 && part.Height > 0)
            c.Batch.Draw(sheet, new Rectangle(left + cutLeft * texel, top + cutTop * texel, part.Width * texel, part.Height * texel), part, color * c.Opacity);

        static int CeilDiv(int a, int b) => a <= 0 ? 0 : (a + b - 1) / b;
    }

    /// <summary>
    ///     A dark label over the scene, as its number or how many were caught. Returns how wide it is.
    /// </summary>
    public static int Tag(Canvas c, string text, float size, Color color, float align = 0f, Mark? mark = null, Color? tone = null)
    {
        const int h = 14;
        var room = mark == null ? 0 : 11;
        var w = (int)MathF.Ceiling(S.Text.Width(text, size * c.S) / c.S) + 11 + room;
        c = c.At(-(int)(w * align), 0);
        P.Box(c, w, h, P.Ink * 0.78f, 2);
        P.Box(c.At(1, 1), w - 2, h - 2, P.NightLow * 0.75f, 1);
        if (mark is { } drawing)
            DrawMark(c, drawing, 1, 0, tone);
        S.Write(c, text, 5 + room, (h - size) / 2f, size, color);
        return w;
    }

    /// <summary>
    ///     What the plate with a Pokémon's name says.
    /// </summary>
    public struct NameLook
    {
        public string Name, Line;
        public Color Color;
        public int Emblem;
        public (string Name, int Emblem, Color Color)[] Types;
        public bool Shiny;
        public float Shown;
    }

    public const int NameHeight = 34;

    /// <summary>
    ///     The plate with the name of the Pokémon, in the color of its type.
    /// </summary>
    public static void Name(Canvas c, int w, NameLook look, float time)
    {
        const int h = NameHeight, block = 32;
        c = c.At(-(int)((1f - P.OutCubic(look.Shown)) * 24f), 0).Faded(look.Shown);
        P.Box(c.At(0, 2), w, h, P.Ink * 0.8f, 3);
        P.Box(c, w, h, P.Ink, 3);
        P.Box(c.At(1, 1), w - 2, h - 2, P.Brass, 2);
        var inside = c.At(2, 2);
        int iw = w - 4, ih = h - 4;
        P.Fade(inside, iw, ih, P.Mix(look.Color, P.NightLow, 0.5f), P.Mix(look.Color, P.NightLow, 0.82f), 1, 5);
        P.Aurora(inside, block + 12, iw - 1, 0, 17, time, 0.3f, 21, true);
        for (var row = 0; row < ih; row++)
        {
            var end = block + (ih - 1 - row) / 3;
            var side = row == 0 || row == ih - 1 ? 1 : 0;
            inside.Fill(side, row, end - side, 1, Lit(look.Color, row < 2 ? 0.35f : 0f) * (row > ih - 3 ? 0.8f : 1f));
            inside.Fill(end, row, 1, 1, Lit(look.Color, 0.55f));
            inside.Fill(end + 1, row, 1, 1, P.Ink * 0.55f);
        }

        inside.Fill(1, 0, iw - 2, 1, P.Additive(Color.White, 0.2f));
        P.DrawEmblem(c, look.Emblem, 5, (h - 28) / 2 + 1, P.Mix(look.Color, P.Ink, 0.55f), 2);
        P.DrawEmblem(c, look.Emblem, 5, (h - 28) / 2, Color.White, 2);

        const int pill = 66, tall = 13;
        var types = look.Types ?? [];
        for (var i = 0; i < types.Length; i++)
            Type(c.At(w - pill - 6, types.Length == 1 ? (h - tall) / 2 : 3 + i * (tall + 1)), pill, tall, types[i].Name, types[i].Emblem, types[i].Color);

        var left = block + 17;
        float room = w - left - pill - 14;
        var wide = S.Write(c, look.Name, left, 7f, 10f, look.Shiny ? P.GoldLight : P.Cream, 0f, room);
        if (look.Shiny && wide + 14 < room)
            DrawMark(c, Mark.Sparkle, left + (int)wide + 3, 4 + Swing(time, 3f, 0.8f));
        S.Write(c, look.Line, left, 22f, 5f, P.Mix(look.Color, Color.White, 0.75f), 0f, room);
    }

    /// <summary>
    ///     A tab of the Pokémon's page.
    /// </summary>
    public static void Tab(Canvas c, int w, int h, string text, bool open, bool locked, float hover, float time)
    {
        if (locked)
            hover *= 0.3f;
        P.Box(c, w, h, P.Ink, 2);
        P.Box(c.At(1, 1), w - 2, h - 2, open ? P.Gold : P.Mix(Edge, P.Gold, hover), 1);
        P.Fade(c.At(2, 2), w - 4, h - 4, open ? new Color(84, 74, 160) : P.Mix(new Color(34, 38, 88), new Color(60, 66, 134), hover), open ? new Color(48, 40, 108) : new Color(23, 24, 60), 1, 3);
        var tone = locked ? new Color(108, 114, 160) : open ? P.Cream : P.Mix(Dim, P.Cream, hover);
        var width = S.Write(c, text, w / 2f + (locked ? 6 : 0), (h - 5.8f) / 2f, 5.8f, tone, 0.5f, w - 20);
        if (locked)
            DrawMark(c, Mark.Lock, (int)(w / 2f - width / 2f - 9f), (h - 13) / 2, new Color(170, 170, 200));
        else if (open)
            P.Star(c, w / 2 - 5, h - 6, P.Additive(P.GoldLight, 0.7f + 0.3f * MathF.Sin(time * 3f)), true);
    }

    /// <summary>
    ///     The dark box what's written on a page goes in.
    /// </summary>
    public static void Card(Canvas c, int w, int h)
    {
        P.Box(c, w, h, P.Ink, 2);
        P.Box(c.At(1, 1), w - 2, h - 2, Edge, 1);
        P.Box(c.At(2, 2), w - 4, h - 4, Well, 1);
        c.Fill(3, 2, w - 6, 1, new Color(34, 36, 82));
    }

    /// <summary>
    ///     The title of a part of the page: a star and a word, with a line to the end.
    /// </summary>
    public static void Caption(Canvas c, int w, string text)
    {
        P.Star(c, -1, -3, P.Mint, true);
        var used = S.Write(c, text, 10, 0f, 5f, P.Mint);
        for (var x = (int)used + 15; x < w; x += 3)
            c.Fill(x, 3, 1, 1, P.Mint * (0.55f * (1f - x / (float)w) + 0.12f));
    }

    /// <summary>
    ///     A small word that can be pointed at, as a place or an ability. Returns how wide it is.
    /// </summary>
    public static int Word(Canvas c, string text, Color tone, bool on, float hover, int w = 0, Mark? mark = null)
    {
        const float size = 5.2f;
        if (w == 0)
            w = WordWidth(text, c.S, mark != null);
        var lit = Math.Max(hover, on ? 0.8f : 0f);
        P.Box(c, w, 13, P.Ink, 2);
        P.Box(c.At(1, 1), w - 2, 11, P.Mix(Edge, P.Mix(tone, P.Gold, 0.35f), lit), 1);
        P.Box(c.At(2, 2), w - 4, 9, P.Mix(new Color(32, 35, 82), P.Mix(tone, P.NightLow, 0.6f), lit), 1);
        if (mark is { } drawing)
            DrawMark(c, drawing, 1, 0, P.Mix(new Color(224, 224, 240), Color.White, lit));
        S.Write(c, text, mark != null ? w / 2f + 4.5f : w / 2f, 4f, size, P.Mix(new Color(206, 212, 244), Color.White, lit), 0.5f);
        return w;
    }

    public static int WordWidth(string text, int s, bool marked = false) => (int)MathF.Ceiling(S.Text.Width(text, 5.2f * s) / s) + (marked ? 21 : 13);

    /// <summary>
    ///     One of the family of a Pokémon: its evolutions, from the first to the last.
    /// </summary>
    public static void Kin(Canvas c, int w, int h, string name, SlotLook look, float time)
    {
        look.Shown = 1f;
        look.Number = null;
        var side = (w - SlotWidth) / 2;
        Slot(c.At(side, 0), look, time);
        if (name != null)
            S.Write(c, name, w / 2f, SlotHeight + 5f, 5f, look.Picked ? P.GoldLight : look.State == 0 ? new Color(108, 114, 160) : new Color(206, 212, 244), 0.5f, w);
    }

    /// <summary>
    ///     The way from a Pokémon to its evolution, with the level or the item it takes.
    /// </summary>
    public static void Step(Canvas c, int w, string text, Picture item, bool known, float time)
    {
        if (item.Sheet != null)
            item.Draw(c.At(0, Swing(time, 2.2f, 1f)), w / 2f - 1f, 4f, known ? Color.White : P.Mix(Moonlit, P.Ink, 0.3f));
        else if (text != null)
            S.Write(c, text, w / 2f, 0f, 4.8f, known ? P.Mint : new Color(108, 114, 160), 0.5f, w);
        var run = (int)(time * 14f) % (w - 8);
        for (var x = 0; x < w - 8; x++)
        {
            var light = known ? MathF.Max(0f, 1f - Math.Abs(x - run) / 6f) : 0f;
            c.Fill(4 + x, 10, 1, 2, P.Mix(known ? new Color(58, 110, 116) : new Color(52, 56, 100), P.MintLight, light));
        }

        for (var i = 0; i < 4; i++)
            c.Fill(w - 8 + i, 7 + i, 1, 8 - i * 2, known ? P.Mint : new Color(72, 78, 130));
    }

    /// <summary>
    ///     A base stat: its name, how much it is and a bar that grows as the page opens.
    /// </summary>
    public static void Stat(Canvas c, int w, string name, int value, float grown, Color color, float time)
    {
        const int label = 62, number = 24;
        S.Write(c, name, 0, 1f, 5.2f, new Color(190, 198, 236), 0f, label - 4);
        S.Write(c, ((int)MathF.Round(value * grown)).ToString(), label + number - 6, 1f, 5.6f, Color.White, 1f);
        int from = label + number, room = w - from;
        P.Box(c.At(from, 0), room, 8, P.Ink, 1);
        c.Fill(from + 1, 1, room - 2, 6, new Color(38, 34, 72));
        var full = (int)MathF.Round((room - 2) * MathHelper.Clamp(value / 200f, 0.02f, 1f) * P.OutCubic(grown));
        c.Fill(from + 1, 1, full, 6, color);
        c.Fill(from + 1, 1, full, 2, Lit(color, 0.45f));
        c.Fill(from + 1, 6, full, 1, P.Mix(color, P.Ink, 0.35f));
        for (var x = from + 1 + (room - 2) / 4; x < from + room - 1; x += (room - 2) / 4)
            c.Fill(x, 1, 1, 6, P.Ink * 0.35f);
        if (full > 3)
            c.Fill(from + full, 1, 1, 6, P.Mix(color, Color.White, 0.75f + 0.25f * MathF.Sin(time * 4f)));
    }

    /// <summary>
    ///     How many of a Pokémon are male and female: a bar in two colors. <paramref name="female" /> under 0 for neither.
    /// </summary>
    public static void Genders(Canvas c, int w, float female, string left, string right)
    {
        P.Box(c, w, 9, P.Ink, 2);
        Color blue = new(96, 160, 246), pink = new(255, 132, 176), none = new(120, 124, 164);
        var split = female < 0f ? w - 2 : (int)MathF.Round((w - 2) * (1f - female));
        c.Fill(1, 1, split, 7, female < 0f ? none : blue);
        c.Fill(1, 1, split, 2, Lit(female < 0f ? none : blue, 0.35f));
        c.Fill(1 + split, 1, w - 2 - split, 7, pink);
        c.Fill(1 + split, 1, w - 2 - split, 2, Lit(pink, 0.35f));
        if (split > 1 && split < w - 3)
            c.Fill(split, 1, 1, 7, P.Ink);
        S.Write(c, left, 0, 13f, 4.8f, female < 0f ? new Color(190, 194, 226) : blue, 0f, w * 0.52f);
        S.Write(c, right, w, 13f, 4.8f, pink, 1f, w * 0.46f);
    }

    /// <summary>
    ///     A move in the list of the ones it learns.
    /// </summary>
    public struct MoveLook
    {
        public string Level, Name, Kind, Power;
        public int Emblem;
        public Color Color, KindColor;
    }

    // Where each column of the moves starts
    public const int MoveHeight = 14;
    private const int MoveName = 47, MoveKind = 206;

    public static void MoveTitles(Canvas c, int w, string level, string name, string kind, string power)
    {
        var tone = P.Gold;
        S.Write(c, level, 5, 0f, 4.8f, tone);
        S.Write(c, name, MoveName, 0f, 4.8f, tone);
        S.Write(c, kind, MoveKind, 0f, 4.8f, tone);
        S.Write(c, power, w - 6, 0f, 4.8f, tone, 1f);
    }

    public static void Move(Canvas c, int w, MoveLook move, bool odd, float hover)
    {
        c.Fill(1, 0, w - 2, MoveHeight - 1, odd ? new Color(31, 32, 74) : new Color(26, 27, 64));
        if (hover > 0.02f)
        {
            c.Fill(1, 0, w - 2, MoveHeight - 1, P.Mix(move.Color, P.NightHigh, 0.4f) * (hover * 0.6f));
            c.Fill(1, 0, 2, MoveHeight - 1, move.Color * hover);
        }

        S.Write(c, move.Level, 5, 4f, 5.4f, new Color(220, 226, 250), 0f, 23);
        P.DrawEmblem(c, move.Emblem, MoveName - 18, -1, P.Mix(move.Color, Color.White, 0.15f));
        S.Write(c, move.Name, MoveName, 3.8f, 5.8f, P.Mix(move.Color, Color.White, 0.5f), 0f, MoveKind - MoveName - 6);
        S.Write(c, move.Kind, MoveKind, 4.2f, 5f, move.KindColor, 0f, 42);
        S.Write(c, move.Power, w - 6, 4f, 5.6f, Color.White, 1f);
    }

    /// <summary>
    ///     How far down a list is: <paramref name="from" /> and <paramref name="part" /> go from 0 to 1.
    /// </summary>
    public static void Scroll(Canvas c, int h, float from, float part, float hover)
    {
        c.Fill(0, 0, 5, h, P.Ink);
        c.Fill(1, 1, 3, h - 2, new Color(38, 40, 84));
        var size = Math.Max(10, (int)((h - 2) * part));
        var at = 1 + (int)MathF.Round((h - 2 - size) * from);
        c.Fill(1, at, 3, size, P.Mix(P.Brass, P.Gold, hover));
        c.Fill(1, at, 1, size, P.Mix(P.Gold, P.GoldLight, hover));
    }

    // The sky of the Pokédex ------------------------------------------------------------------------------------------

    /// <summary>
    ///     A star of the sky: a Pokémon.
    /// </summary>
    public struct StarLook
    {
        public int State; // As in SlotLook
        public Color Color;
        public bool Tied; // Together with the next one, both lit: they're of the same family
        public float Hover;
    }

    // The rings of hearts the stars are on, from the outside in
    private static readonly float[] Rings = [1f, 0.77f, 0.55f];
    private static Vector2[] _places = [];

    /// <summary>
    ///     Where each of the stars goes: on hearts, one inside the other, from about -1 to 1.
    /// </summary>
    public static Vector2[] Places(int count)
    {
        if (_places.Length == count)
            return _places;
        var places = new List<Vector2>(count);
        var left = (float)count;
        var rest = Rings.Sum();
        foreach (var ring in Rings)
        {
            var many = Math.Min(count - places.Count, (int)MathF.Round(left * ring / rest));
            left -= many;
            rest -= ring;
            // Evenly along the line of the heart, from its top
            const int steps = 720;
            var way = new float[steps + 1];
            for (var i = 1; i <= steps; i++)
                way[i] = way[i - 1] + Vector2.Distance(Heart(i - 1), Heart(i));
            var at = 0;
            for (var i = 0; i < many; i++)
            {
                var goal = way[steps] * (i + 0.5f) / many;
                while (way[at] < goal)
                    at++;
                places.Add(Heart(at) * ring);
            }

            static Vector2 Heart(int i)
            {
                var t = i / 720f * MathHelper.TwoPi;
                var x = 16f * MathF.Pow(MathF.Sin(t), 3f);
                var y = -(13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t));
                return new Vector2(x, y - 2.4f) / 16f;
            }
        }

        return _places = places.ToArray();
    }

    /// <summary>
    ///     Where a star is in a sky of this size.
    /// </summary>
    public static Point PlaceOf(int star, int count, int w, int h)
    {
        var size = Math.Min(w * 0.44f, h * 0.5f);
        var place = Places(count)[star];
        // A little out of line, as stars are
        return new Point((int)MathF.Round(w / 2f + place.X * size + (P.Hash(star * 7) - 0.5f) * 2.4f), (int)MathF.Round(h / 2f + place.Y * size * 0.98f + (P.Hash(star * 11 + 3) - 0.5f) * 2.4f));
    }

    /// <summary>
    ///     The sky of the Pokédex: a star for each Pokémon, that lights up once it's obtained. All together they're a heart.
    /// </summary>
    public static void Sky(Canvas c, int w, int h, IReadOnlyList<StarLook> stars, float filled, string percent, Color tone, float time)
    {
        P.Box(c, w, h, P.Ink, 3);
        P.Box(c.At(1, 1), w - 2, h - 2, P.BrassDark, 2);
        P.Box(c.At(2, 2), w - 4, h - 4, P.Ink, 1);
        c = c.At(3, 3);
        w -= 6;
        h -= 6;
        P.Fade(c, w, h, new Color(12, 12, 40), new Color(40, 34, 92), 0, 8);
        P.Aurora(c, 0, w, 0, 36, time, 0.4f + 0.7f * filled, 31, true);
        P.Aurora(c, 0, w, 0, 58, time * 0.8f, 0.25f + 0.8f * filled, 34);
        P.Stars(c, w, h, 46, time, 7700, 0.42f);

        // The hills at the bottom, with someone looking up
        for (var x = 0; x < w; x++)
        {
            var far = 15f + MathF.Sin(x * 0.021f + 1f) * 5f + MathF.Sin(x * 0.053f) * 2.4f;
            var near = 8f + MathF.Sin(x * 0.017f + 3.4f) * 4f + MathF.Sin(x * 0.061f + 2f) * 1.3f;
            c.Fill(x, h - (int)far, 1, (int)far, new Color(36, 34, 92));
            c.Fill(x, h - (int)near, 1, (int)near, new Color(14, 14, 42));
            if (x == w * 68 / 100)
                Looker(c.At(x, h - (int)near));
        }

        var beat = P.Beat(time, 0.8f);
        for (var i = 0; i < stars.Count; i++)
        {
            if (!stars[i].Tied || i + 1 >= stars.Count)
                continue;
            Point a = PlaceOf(i, stars.Count, w, h), b = PlaceOf(i + 1, stars.Count, w, h);
            var steps = Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
            for (var k = 2; k < steps - 1; k++)
                c.Fill(a.X + (b.X - a.X) * k / steps, a.Y + (b.Y - a.Y) * k / steps, 1, 1, P.Additive(P.Mix(stars[i].Color, P.GoldLight, 0.5f), 0.5f));
        }

        for (var i = 0; i < stars.Count; i++)
        {
            var star = stars[i];
            var at = PlaceOf(i, stars.Count, w, h);
            var twinkle = 0.7f + 0.3f * MathF.Sin(time * (1.4f + P.Hash(i) * 2f) + i * 2.1f);
            var reach = star.Hover * 3f;
            if (star.State == 2)
            {
                var glow = P.Mix(star.Color, tone, 0.35f);
                var arm = (int)(2f + twinkle * 1.6f + reach);
                c.Fill(at.X - 2, at.Y - 1, 5, 3, P.Additive(glow, 0.3f));
                c.Fill(at.X - 1, at.Y - 2, 3, 5, P.Additive(glow, 0.3f));
                c.Fill(at.X - arm, at.Y, arm * 2 + 1, 1, P.Additive(glow, 0.6f * twinkle));
                c.Fill(at.X, at.Y - arm, 1, arm * 2 + 1, P.Additive(glow, 0.6f * twinkle));
                c.Fill(at.X - 1, at.Y, 3, 1, P.GoldLight);
                c.Fill(at.X, at.Y - 1, 1, 3, P.GoldLight);
                c.Fill(at.X, at.Y, 1, 1, Color.White);
            }
            else
            {
                var seen = star.State == 1;
                c.Fill(at.X, at.Y, 1, 1, (seen ? new Color(190, 202, 255) : new Color(92, 98, 164)) * (seen ? twinkle : 0.75f));
                if (seen || star.Hover > 0.05f)
                {
                    var arm = 1 + (int)reach;
                    c.Fill(at.X - arm, at.Y, arm * 2 + 1, 1, P.Additive(new Color(140, 156, 240), 0.35f * twinkle + star.Hover * 0.4f));
                    c.Fill(at.X, at.Y - arm, 1, arm * 2 + 1, P.Additive(new Color(140, 156, 240), 0.35f * twinkle + star.Hover * 0.4f));
                }
            }
        }

        // A shooting star, once in a while
        var turn = (int)(time / 6f);
        var fly = time % 6f / 0.7f;
        if (fly < 1f)
        {
            float x0 = P.Hash(turn * 3 + 1) * w * 0.7f + w * 0.2f, y0 = P.Hash(turn * 3 + 2) * h * 0.25f + 6f;
            for (var i = 0; i < 16; i++)
                Put(c, w, h, (int)(x0 - fly * 70f + i * 1.7f), (int)(y0 + fly * 34f - i * 0.8f), 1, 1, P.Additive(P.GoldLight, (1f - i / 16f) * MathF.Sin(fly * MathF.PI)));
        }

        var middle = h / 2f - 4f;
        P.Heart(c, w / 2 - 5, (int)middle - 14, beat);
        S.Write(c, percent, w / 2f, middle, 9f, filled >= 1f ? P.GoldLight : P.Cream, 0.5f, w * 0.3f);
    }

    // Someone sitting on the hill, looking up, next to a tree
    private static readonly string[] Shape =
    [
        "....................####........",
        ".................##########.....",
        "...............##############...",
        "..............################..",
        "..............#################.",
        "...............###############..",
        "................############....",
        "...................##..##.......",
        "...................##.##........",
        "...................####.........",
        "...###.............###..........",
        "...####............##...........",
        "...###.............##...........",
        "...##..............##...........",
        "..#####............##...........",
        ".##.###..###.......##...........",
        "##..#######.#......###..........",
        "#...#######.##....#####........."
    ];

    private static void Looker(Canvas c)
    {
        for (var y = 0; y < Shape.Length; y++)
        {
            for (var x = 0; x < Shape[y].Length; x++)
            {
                if (Shape[y][x] == '#')
                    c.Fill(x, y - Shape.Length + 3, 1, 1, new Color(14, 14, 42));
            }
        }
    }

    /// <summary>
    ///     A few words in the middle of a line, with a star at each side.
    /// </summary>
    public static void Heading(Canvas c, int w, string text, float size, Color color)
    {
        var used = S.Write(c, text, w / 2f, 0f, size, color, 0.5f, w - 30);
        P.Star(c, (int)(w / 2f - used / 2f - 14f), (int)(size / 2f) - 5, color, true);
        P.Star(c, (int)(w / 2f + used / 2f + 3f), (int)(size / 2f) - 5, color, true);
    }

    // What's under the mouse ------------------------------------------------------------------------------------------

    private static readonly List<(string Word, Color Color)> TipMarks = [];

    /// <summary>
    ///     A few words next to the mouse, always inside of the screen. Chat color tags are allowed, and its first line is
    ///     a title when there are more.
    /// </summary>
    /// <param name="c">The whole screen, from its top left.</param>
    /// <param name="mouse">In art pixels.</param>
    public static void Tip(Canvas c, int screenWidth, int screenHeight, Point mouse, string text, int room, float time)
    {
        var clean = S.Untag(text, TipMarks);
        const float size = 5.4f;
        const int pad = 9, step = 10;
        var cut = clean.IndexOf('\n');
        string title = cut < 0 ? clean : clean[..cut], rest = cut < 0 ? null : clean[(cut + 1)..].TrimEnd();
        var titleSize = cut < 0 ? 5.8f : 7f;
        room = Math.Max(room, (int)MathF.Ceiling(S.Text.Width(title, titleSize * c.S) / c.S));
        var lines = rest == null ? [] : S.Wrap(rest, room * c.S, size * c.S);
        var widest = S.Text.Width(title, titleSize * c.S);
        foreach (var (start, length) in lines)
            widest = Math.Max(widest, S.Text.Width(rest!.Substring(start, length), size * c.S));
        int w = (int)MathF.Ceiling(widest / c.S) + pad * 2, h = (int)(pad * 2 + titleSize) - 2 + (lines.Count > 0 ? lines.Count * step + 2 : 0);
        var x = mouse.X + 12 + w > screenWidth - 3 ? mouse.X - w - 6 : mouse.X + 12;
        var y = Math.Clamp(mouse.Y + 10, 3, Math.Max(3, screenHeight - h - 5));
        c = c.At(Math.Max(3, x), y);
        P.Panel(c, w, h, time, 0.35f, 6);
        S.Message(c, pad, pad - 2, w, (int)titleSize + 2, title, int.MaxValue, titleSize, P.Cream, TipMarks);
        if (lines.Count > 0)
            S.Message(c, pad, (int)(pad + titleSize), room + 1, lines.Count * step + 2, rest, int.MaxValue, size, new Color(214, 220, 248), TipMarks);
    }
}
