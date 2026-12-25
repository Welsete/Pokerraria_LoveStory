using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.GUI.TurnBased;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;
using S = Pokerraria.Content.GUI.TurnBased.BattleScreenPaint;

namespace Pokerraria.Content.GUI.Balloons;

/// <summary>
///     The speech balloon of the mod's characters: a crooked piece of night sky that comes out of whoever speaks, with
///     their face peeking over it, their name and what they say. Everything is in art pixels (see <see cref="Canvas" />);
///     nothing here knows about the game.
/// </summary>
internal static class TalkPaint
{
    public const float TextSize = 6.5f;
    public const int LineStep = 12;
    public const int OptionHeight = 18;

    private const int Pad = 11;
    private const int FaceZoom = 2;

    /// <summary>
    ///     What a balloon looks like at a moment.
    /// </summary>
    public struct Look
    {
        public int Width, Height; // Of its inside, from Measure
        public Vector2 Tip; // Where whoever speaks is, from the top left of the balloon
        public bool Left; // It opens to the left of them instead of to the right
        public string Name, Text;
        public int Letters; // How many are written already
        public IReadOnlyList<(string Word, Color Color)> Marks;
        public Color Trim; // The color of whoever speaks
        public Texture2D Face;
        public bool FaceFlip;
        public float Shown; // 0 to 1, as it opens and closes
        public bool Speaking; // Their face moves
        public bool Waiting; // It's all said: a heart beats in the corner
        public int Seed;
    }

    // The span of each row of a shape, from TopRow on
    private const int Rows = 512, TopRow = -96;
    private static readonly float[] From = new float[Rows], To = new float[Rows];
    private static readonly Vector2[] Body = new Vector2[4], Tail = new Vector2[5];

    /// <summary>
    ///     How big the inside of a balloon has to be for a text, in art pixels.
    /// </summary>
    /// <param name="room">How wide it can be.</param>
    public static (int Width, int Height) Measure(string text, int s, int room)
    {
        var lines = S.Wrap(text, (room - Pad * 2) * s, TextSize * s);
        var widest = 0f;
        foreach (var (start, length) in lines)
            widest = Math.Max(widest, S.Text.Width(text.Substring(start, length), TextSize * s));
        return (Math.Max(72, (int)MathF.Ceiling(widest / s) + Pad * 2 + 2), Math.Max(30, lines.Count * LineStep + 15));
    }

    /// <summary>
    ///     How wide a balloon has to be for the face and the name of whoever speaks.
    /// </summary>
    public static int WidthOfHead(string name, Texture2D face, int s)
        => (face?.Width ?? 0) * FaceZoom + 22 + (int)(BattleOpeningPaint.Title.Width(name ?? string.Empty, NameSize(s)) / s);

    public static int HeightOfHead(Texture2D face) => (face?.Height ?? 0) * FaceZoom - 6;

    private static float NameSize(int s) => 22f * Math.Max(1f, MathF.Round(s * 0.5f));

    private static void Trace(ReadOnlySpan<Vector2> shape)
    {
        for (var i = 0; i < shape.Length; i++)
        {
            Vector2 a = shape[i], b = shape[(i + 1) % shape.Length];
            if (a.Y > b.Y)
                (a, b) = (b, a);
            int first = Math.Max(TopRow, (int)MathF.Ceiling(a.Y)), last = Math.Min(TopRow + Rows - 1, (int)MathF.Floor(b.Y));
            for (var y = first; y <= last; y++)
            {
                var x = b.Y - a.Y < 0.01f ? a.X : a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X);
                From[y - TopRow] = Math.Min(From[y - TopRow], x);
                To[y - TopRow] = Math.Max(To[y - TopRow], x);
            }
        }
    }

    // Fills the traced shape, made bigger by this many pixels all around
    private static void Fill(Canvas c, int more, Func<int, Color> tint)
    {
        for (var row = 0; row < Rows; row++)
        {
            float from = float.MaxValue, to = float.MinValue;
            for (var d = -more; d <= more; d++)
            {
                if (row + d < 0 || row + d >= Rows || From[row + d] > To[row + d])
                    continue;
                var side = more - Math.Abs(d) * 0.7f;
                from = Math.Min(from, From[row + d] - side);
                to = Math.Max(to, To[row + d] + side);
            }

            if (from <= to)
                c.Fill((int)MathF.Round(from), row + TopRow, (int)MathF.Round(to) - (int)MathF.Round(from) + 1, 1, tint(row + TopRow));
        }
    }

    public static void Balloon(Canvas c, in Look look, float time)
    {
        if (look.Shown <= 0f)
            return;
        int w = look.Width, h = look.Height, seed = look.Seed;
        var left = look.Left;
        var grow = look.Shown >= 1f ? 1f : P.OutBack(look.Shown, 1.8f);
        var tip = look.Tip;
        tip.Y += MathF.Sin(time * 2.3f) * 0.8f;

        // It opens away from whoever speaks, and its corners are never quite still
        Vector2 Corner(float x, float y, int n)
        {
            x += MathF.Sin(time * 1.25f + n * 2.1f + seed) * 1.3f;
            y += MathF.Cos(time * 1.05f + n * 1.7f + seed) * 1.3f;
            var at = new Vector2(left ? w - x : x, y);
            return tip + (at - tip) * grow;
        }

        Body[0] = Corner(0f, 6f, 0);
        Body[1] = Corner(w, -5f, 1);
        Body[2] = Corner(w - 4f, h + 5f, 2);
        Body[3] = Corner(3f, h - 3f, 3);
        // The tail bends on its way to their mouth
        Vector2 a = Corner(5f, h - 12f, 4), d = Corner(25f, h - 1f, 5);
        Tail[0] = a;
        Tail[1] = Vector2.Lerp(a, tip, 0.52f) + new Vector2(0f, -2.5f * grow);
        Tail[2] = tip;
        Tail[3] = Vector2.Lerp(d, tip, 0.46f) + new Vector2(0f, 3.5f * grow);
        Tail[4] = d;
        Array.Fill(From, float.MaxValue);
        Array.Fill(To, float.MinValue);
        Trace(Body);
        Trace(Tail);

        // Their face, peeking from behind it
        if (look.Face != null && grow > 0.5f)
        {
            var up = P.OutBack((look.Shown - 0.5f) * 2f, 2f);
            var hop = look.Speaking ? (int)MathF.Round(MathF.Abs(MathF.Sin(time * 13f)) * 2f) : (int)MathF.Round(MathF.Sin(time * 2.1f) * 0.8f);
            var x = left ? w - 4 - look.Face.Width * FaceZoom : 4;
            var y = (int)(9f - look.Face.Height * FaceZoom * 0.97f * up) - hop;
            c.Sprite(look.Face, look.Face.Bounds, x, y, Color.White, FaceZoom, look.FaceFlip ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
        }

        var trim = look.Trim;
        Fill(c.At(2, 4), 2, _ => Color.Black * 0.32f);
        Fill(c, 3, _ => P.Ink);
        Fill(c, 2, y => P.Mix(P.Mix(trim, P.Cream, 0.78f), trim, y / (float)h));
        Fill(c, 0, y => P.Mix(P.Mix(P.NightHigh, trim, 0.16f), P.NightLow, MathF.Floor(MathHelper.Clamp(y / (float)h, 0f, 1f) * 7f) / 6f));
        if (grow < 0.92f)
            return;

        // The sky inside, away from the crooked sides
        P.Aurora(c, 8, w - 8, 4, (int)(h * 0.46f), time, 0.4f, look.Seed, true);
        P.Aurora(c, 8, w - 8, 4, (int)(h * 0.78f), time * 0.8f, 0.24f, look.Seed + 3);
        P.Stars(c.At(4, 4), w - 8, h - 6, Math.Max(5, w * h / 1100), time, 40 + look.Seed);

        if (!string.IsNullOrEmpty(look.Name))
        {
            var title = BattleOpeningPaint.Title;
            var size = NameSize(c.S);
            var face = (look.Face?.Width ?? 0) * FaceZoom + 10;
            var x = left ? c.X + (w - face) * c.S - title.Width(look.Name, size) : c.X + face * c.S;
            title.Draw(c.Batch, look.Name, new Vector2(x, c.Y - 1.5f * c.S - size), size, P.Mix(P.GoldLight, trim, 0.22f), P.Ink);
        }

        S.Message(c, Pad, 1, w - Pad * 2, h, look.Text, look.Letters, TextSize, P.Cream, look.Marks);
        if (look.Waiting)
            S.Done(c, left ? 7 : w - 17, h - 9, time);
    }

    /// <summary>
    ///     How wide a balloon's option is.
    /// </summary>
    public static int OptionWidth(string label, int s) => Math.Max(46, (int)MathF.Ceiling(S.Text.Width(label, 6.2f * s) / s) + 24);

    /// <summary>
    ///     Something the player can answer, hanging from the balloon.
    /// </summary>
    public static void Option(Canvas c, int w, string label, P.ButtonLook look, float time)
    {
        var b = P.Button(c, w, OptionHeight, look, time, 4);
        S.Write(b, label, (w + 7) / 2f, (OptionHeight - 6.2f) / 2f, 6.2f, P.Mix(P.Cream, Color.White, look.Hover), 0.5f, w - 14);
        P.Pointer(b, OptionHeight, look.Hover, time);
    }

    /// <summary>
    ///     A character's face out of their sheet: the top of them, with a light outline like a sticker's.
    /// </summary>
    /// <param name="frame">Where they stand still in the sheet.</param>
    /// <param name="part">How much of their height to keep, from the top.</param>
    public static Texture2D Face(Texture2D sheet, Rectangle frame, float part = 0.52f)
    {
        var all = new Color[frame.Width * frame.Height];
        sheet.GetData(0, frame, all, 0, all.Length);
        int left = frame.Width, right = -1, top = frame.Height, bottom = -1;
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i].A < 40)
                continue;
            int x = i % frame.Width, y = i / frame.Width;
            (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
        }

        if (right < left)
            return null;
        const int edge = 2;
        int w = right - left + 1 + edge * 2, h = (int)((bottom - top + 1) * part) + edge;
        var made = new Color[w * h];

        bool Solid(int x, int y)
        {
            x += left - edge;
            y += top - edge;
            return x >= 0 && y >= 0 && x < frame.Width && y < frame.Height && all[y * frame.Width + x].A >= 40;
        }

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (Solid(x, y))
                {
                    made[y * w + x] = all[(y + top - edge) * frame.Width + x + left - edge];
                    continue;
                }

                bool near = false, far = false;
                for (var dy = -2; dy <= 2; dy++)
                {
                    for (var dx = -2; dx <= 2; dx++)
                    {
                        if (!Solid(x + dx, y + dy))
                            continue;
                        far |= Math.Abs(dx) + Math.Abs(dy) <= 2;
                        near |= Math.Abs(dx) + Math.Abs(dy) <= 1;
                    }
                }

                made[y * w + x] = near ? P.Cream : far ? P.Ink : Color.Transparent;
            }
        }

        var face = new Texture2D(sheet.GraphicsDevice, w, h);
        face.SetData(made);
        return face;
    }
}
