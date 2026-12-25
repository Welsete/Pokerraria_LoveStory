using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Depth;
using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI.TurnBased;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;
using S = Pokerraria.Content.GUI.TurnBased.BattleScreenPaint;

namespace Pokerraria.Content.Cinema;

/// <summary>
///     What goes over the picture of a scene: the bars of a film with what's being said, the big letters, the two halves
///     of stone that hide a change of place, and the keys to press. Everything is in art pixels (see
///     <see cref="Canvas" />); nothing here knows about the game.
/// </summary>
internal static class CinemaPaint
{
    /// <summary>
    ///     The stones of the gym (<c>tools/gym/draw_stone.py</c>).
    /// </summary>
    public static Texture2D Stones;

    /// <summary>
    ///     What the scene's texts and keys are called for whoever plays.
    /// </summary>
    public interface IWords
    {
        string Of(string text);

        /// <summary>
        ///     What's written on a key.
        /// </summary>
        string Of(Key key);
    }

    private const int Cell = 128;

    private static Rectangle Cut(Stone stone, int x, int y, int w, int h) => new((int)stone % 4 * Cell + x, (int)stone / 4 * Cell + y, w, h);

    /// <summary>
    ///     How tall each bar is, in screen pixels.
    /// </summary>
    public static int BarHeight(int height) => (int)(height * 0.115f);

    /// <param name="skip">How long the key that skips has been held, 0 to 1. Less than 0 when nothing can be skipped.</param>
    /// <param name="flush">Writes the words queued so far (they go over what was painted before them).</param>
    public static void Draw(SpriteBatch batch, int width, int height, GymShow show, Eye eye, IWords words, float time, float skip, Action flush)
    {
        var s = Math.Max(2, (int)MathF.Round(height / 360f));
        var c = new Canvas(batch, 0, 0, s);
        int w = width / s + 1, h = height / s + 1;
        if (show.Black > 0f)
            c.Fill(0, 0, w, h, Color.Black * show.Black);
        if (show.Rush > 0f)
            Rush(batch, width, height, show.Rush, show.Ticks);
        if (show.White > 0f)
            c.Fill(0, 0, w, h, new Color(255, 250, 240) * Math.Min(1f, show.White));

        // Those in the back first
        var aside = (X: 0f, Y: 0f, Room: 0f, Shown: 0f);
        var bars = (int)(BarHeight(height) / s * MathHelper.Lerp(show.Bars, 1f, show.Room));
        for (var i = show.Prompts.Count - 1; i >= 0; i--)
        {
            if (show.Prompts[i].Tug)
            {
                Tug(c, w, h - bars, show.Prompts[i], words, show.Own.Type, show.Foe.Type, time);
                continue;
            }

            var at = eye.See(show.Prompts[i].At);
            if (at.Z <= 0f)
                continue;
            var x = MathHelper.Clamp((at.X * 0.5f + 0.5f) * width, width * 0.08f, width * 0.92f);
            var y = MathHelper.Clamp((at.Y * 0.5f + 0.5f) * height, height * 0.2f, height * 0.8f);
            Ask(new Canvas(batch, (int)x, (int)y, Math.Max(1, (int)MathF.Round(s * show.Prompts[i].Size))), show.Prompts[i], words, time);
            if (!show.Prompts[i].Judged)
                aside = (x / s, y / s, 40f * show.Prompts[i].Size, MathHelper.SmoothStep(0f, 1f, show.Prompts[i].Age / 10f));
        }

        flush();
        if (bars > 0)
        {
            c.Fill(0, 0, w, bars, Color.Black);
            c.Fill(0, h - bars, w, bars + 1, Color.Black);
            c.Fill(0, bars, w, 1, P.BrassDark);
            c.Fill(0, h - bars - 1, w, 1, P.BrassDark);
        }

        if (show.Title != null)
            Title(c, w, h, words.Of(show.Title + ".Name"), words.Of(show.Title + ".Line"), show.TitleAge, show.Calm);
        if (show.Shout != null && show.ShoutAge < ShoutLength)
            Shout(c, w, h, words.Of(show.Shout), show.ShoutAge, aside);
        if (show.Guide != null)
            Guide(c, w, h, bars, words.Of("Guides." + show.Guide), words.Of("Stakes." + (show.Demand == Demand.Easy ? "Easy" : show.Guide)), words.Of(show.GuideKey), show.GuideAge);
        else if (show.Line != null)
            Line(c, w, h, bars, words.Of("Speaker"), words.Of(show.Line), show.LineAge);
        if (skip >= 0f)
            Skip(c, w, h, bars, words, skip);
        flush();
        if (show.Wipe > 0f)
            Wipe(c, w, h, show.Wipe, show.Calm);
    }

    // What's being said, letter by letter, in the bar below
    private static void Line(Canvas c, int w, int h, int bars, string who, string text, float age)
    {
        const float size = 6.5f;
        var room = Math.Min(w - 60, 430);
        var lines = S.Wrap(text, room * c.S, size * c.S);
        var letters = (int)(age * 0.95f);
        var y = h - bars + Math.Max(6, (bars - 8 - lines.Count * 11) / 2 + 4);
        var name = 7.5f;
        var wide = S.Text.Width(who, name * c.S) / c.S;
        var widest = 0f;
        foreach (var (start, length) in lines)
            widest = Math.Max(widest, S.Text.Width(text.Substring(start, length), size * c.S) / c.S);
        var left = (w - widest - wide - 10f) / 2f;
        S.Write(c, who, left, y - 0.5f, name, P.Gold);
        foreach (var (start, length) in lines)
        {
            var shown = Math.Clamp(letters - start, 0, length);
            if (shown > 0)
                S.Write(c, text.Substring(start, shown), left + wide + 10f, y, size, P.Cream);
            y += 11;
        }
    }

    /// <summary>
    ///     What to do now, big, in the bar below: with the key itself in the middle of the words. Under it, what it costs to fail.
    /// </summary>
    private static void Guide(Canvas c, int w, int h, int bars, string text, string stake, string key, float age)
    {
        var shown = P.OutCubic(age / 12f);
        c = c.Faded(shown);
        var size = 11f;
        var cut = text.IndexOf("{0}", StringComparison.Ordinal);
        string before = cut < 0 ? text : text[..cut].TrimEnd(), after = cut < 0 ? string.Empty : text[(cut + 3)..].TrimStart();
        float cap, left, right, whole;
        // Smaller, if it's too long for the screen
        do
        {
            size -= 0.5f;
            cap = cut < 0 ? 0f : S.Text.Width(key, size * 0.8f * c.S) / c.S + 13f;
            left = before.Length == 0 ? 0f : S.Text.Width(before, size * c.S) / c.S;
            right = after.Length == 0 ? 0f : S.Text.Width(after, size * c.S) / c.S;
            whole = left + right + cap + (cut < 0 ? 0f : 8f);
        } while (whole > w - 24f && size > 6f);

        var x = (w - whole) / 2f;
        var y = h - bars + bars * 0.17f + (1f - shown) * 6f;
        S.Write(c, before, x, y, size, P.Cream);
        if (cut >= 0)
        {
            x += left + (left > 0f ? 4f : 0f);
            // It goes down now and then, as the finger has to
            var down = age % 34f < 6f ? 1 : 0;
            int kx = (int)x, ky = (int)(y - 2f), kw = (int)cap, kh = (int)(size + 5f);
            P.Box(c.At(kx - 1, ky - 1 + down), kw + 2, kh + 4 - down, P.Ink, 2);
            P.Box(c.At(kx, ky + 2), kw, kh, P.BrassDark, 2);
            P.Box(c.At(kx, ky + down), kw, kh, P.Gold, 2);
            P.Fade(c.At(kx + 1, ky + 1 + down), kw - 2, kh - 2, new Color(255, 214, 110), new Color(214, 132, 44), 1);
            S.Write(c, key, kx + kw / 2f + 0.5f, ky + kh / 2f - size * 0.36f + down, size * 0.8f, Color.White, 0.5f);
            x += cap + (after.Length > 0 && after[0] is ',' or '.' or '!' ? 1f : 4f);
            S.Write(c, after, x, y, size, P.Cream);
        }

        S.Write(c, stake, w / 2f, y + size + 6f, 8f, new Color(255, 146, 158), 0.5f, w - 24f);
    }

    private static void Skip(Canvas c, int w, int h, int bars, IWords words, float held)
    {
        var text = words.Of("Skip");
        var wide = S.Text.Width(text, 5f * c.S) / c.S;
        var y = Math.Max(5, bars - 12);
        S.Write(c, text, w - 12f, y, 5f, P.Mix(new Color(150, 146, 170), P.Gold, held), 1f);
        c.Fill((int)(w - 12 - wide), y + 8, (int)(wide * held), 1, P.Gold);
    }

    // Streaks that shoot in from the edges
    private static void Rush(SpriteBatch batch, int width, int height, float strength, int ticks)
    {
        var middle = new Vector2(width / 2f, height / 2f);
        var far = middle.Length();
        for (var i = 0; i < 64; i++)
        {
            var seed = i * 13 + ticks / 2 * 101;
            var a = MathHelper.TwoPi * (i + P.Hash(seed)) / 64f;
            var (sin, cos) = MathF.SinCos(a);
            var from = far * (0.62f + 0.3f * P.Hash(seed + 1));
            var thick = height / 360f * (1.5f + 5f * P.Hash(seed + 2));
            for (var part = 0; part < 3; part++)
            {
                var start = from + part * far * 0.12f;
                batch.Draw(P.Sheets.Pixel, middle + new Vector2(cos, sin) * start, new Rectangle(0, 0, 1, 1), P.Additive(new Color(255, 246, 226), 0.36f * strength * (part + 1) / 3f), a, new Vector2(0f, 0.5f), new Vector2(far * (1f - part * 0.1f), thick * (0.5f + part * 0.5f)), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    ///     A name in letters of stone: they fall one by one and shake the ground.
    /// </summary>
    private static void Title(Canvas c, int w, int h, string name, string line, float age, bool calm)
    {
        var title = BattleOpeningPaint.Title;
        const float gap = 0.075f; // Between letters, for its size
        var size = 72f;
        float width;
        // As big as fits: the lettering only comes in some sizes, so it's measured each time
        do
        {
            size *= 0.92f;
            width = -gap * size;
            foreach (var letter in name)
                width += title.Width(letter.ToString(), size * c.S) / c.S + gap * size;
        } while (width > w * 0.5f && size > 14f);

        var x = Math.Min(w * 0.7f, w - 16f - width / 2f) - width / 2f;
        var y = h * 0.34f;
        // Long names don't take longer to fall
        var each = Math.Min(6f, 42f / name.Length);
        for (var i = 0; i < name.Length; i++)
        {
            var letter = name[i].ToString();
            var since = age - 6f - i * each;
            var own = title.Width(letter, size * c.S) / c.S;
            if (since > 0f)
            {
                var fall = MathHelper.Clamp(since / 6f, 0f, 1f);
                var up = calm ? 0f : (1f - fall * fall) * -h * 0.5f;
                if (fall >= 1f && since < 14f && !calm)
                    up = MathF.Sin((since - 6f) * 1.5f) * 3f * (1f - (since - 6f) / 8f);
                var at = new Vector2(c.X + x * c.S, c.Y + (y + up) * c.S);
                // Thick letters: the same one again and again behind itself
                title.Draw(c.Batch, letter, at + new Vector2(6f, 8f) * c.S, size * c.S, P.Ink, P.Ink);
                for (var d = 7; d > 0; d--)
                {
                    var side = P.Mix(new Color(150, 116, 100), new Color(74, 52, 62), d / 7f);
                    title.Draw(c.Batch, letter, at + new Vector2(d * 0.7f, d) * c.S, size * c.S, side, side);
                }

                title.Draw(c.Batch, letter, at, size * c.S, new Color(238, 230, 224), new Color(92, 66, 70));
                var flash = MathHelper.Clamp(1f - (since - 5f) / 12f, 0f, 1f);
                if (since > 5f && flash > 0f)
                    title.Draw(c.Batch, letter, at, size * c.S, P.Additive(Color.White, flash), Color.Transparent);
                // The dust it raises
                for (var k = 0; k < 7 && since is > 6f and < 30f; k++)
                {
                    var t = (since - 6f) / 24f;
                    var px = x + own * P.Hash(k * 3 + i * 17) + (P.Hash(k * 5 + i) - 0.5f) * 30f * t;
                    var frame = Math.Min(5, (int)(t * 6f));
                    c.Sprite(Motes.Sheet, new Rectangle(frame * 16, (int)Look.Puff * 16, 16, 16), (int)px - 8, (int)(y + size * 0.74f - 10f * t * P.Hash(k + i * 3)) - 4, new Color(190, 172, 160) * (0.8f * (1f - t)));
                }
            }

            x += own + gap * size;
        }

        var after = age - 6f - name.Length * each - 8f;
        if (after <= 0f)
            return;
        var open = P.OutCubic(after / 16f);
        var middle = (int)(x - gap * size - width / 2f);
        var under = (int)(y + size * 1.02f + 12f);
        var half = (int)(width * 0.5f * open);
        c.Fill(middle - half, under, half * 2, 1, P.Gold);
        c.Fill(middle - half, under + 1, half * 2, 1, P.BrassDark);
        S.Write(c.Faded(open), line, middle, under + 7, 8f, P.Cream, 0.5f, w * 0.5f);
    }

    private const float ShoutLength = 58f;

    /// <summary>
    ///     What the trainer shouts.
    /// </summary>
    /// <param name="key">The key being asked for, which it never covers.</param>
    private static void Shout(Canvas c, int w, int h, string text, float age, (float X, float Y, float Room, float Shown) key)
    {
        c = c.Faded(MathHelper.Clamp((ShoutLength - age) / 14f, 0f, 1f));
        var title = BattleOpeningPaint.Title;
        var pop = P.OutBack(age / 9f, 2.4f);
        var size = 30f * (0.5f + 0.5f * pop);
        var width = title.Width(text, size * c.S) / c.S;
        var shake = age < 14f ? (P.Hash((int)age) - 0.5f) * 5f * (1f - age / 14f) : 0f;
        var y = h * 0.17f;
        // To the side with more room when the key is up there too
        var middle = w * 0.5f;
        var clear = key.Room + title.Width(text, 30f * c.S) / c.S / 2f;
        if (key.Room > 0f && MathF.Abs(key.Y - y - 14f) < key.Room + 16f && MathF.Abs(key.X - middle) < clear)
            middle = MathHelper.Lerp(middle, key.X < middle ? Math.Min(key.X + clear, w - clear + key.Room - 12f) : Math.Max(key.X - clear, clear - key.Room + 12f), key.Shown);
        var x = middle - width / 2f + shake;
        // A stroke of light behind it
        var open = P.OutCubic(age / 10f);
        for (var row = 0; row < 26; row++)
        {
            var edge = 1f - MathF.Abs(row - 13f) / 13f;
            var half = (int)((width * 0.62f + 30f) * open * (0.55f + 0.45f * edge));
            c.Fill((int)middle - half + (13 - row) / 2, (int)y - 4 + row, half * 2, 1, P.Ink * (0.62f * edge));
        }

        title.Draw(c.Batch, text, new Vector2(c.X + x * c.S, c.Y + y * c.S), size * c.S, P.Mix(Color.White, P.GoldLight, age / 10f) * c.Opacity, P.Ink * c.Opacity);
    }

    /// <summary>
    ///     The two halves of the gate, shut over everything.
    /// </summary>
    private static void Wipe(Canvas c, int w, int h, float shut, bool calm)
    {
        if (calm)
        {
            c.Fill(0, 0, w, h, Color.Black * shut);
            return;
        }

        const int zoom = 2;
        var half = w / 2 + 1;
        var gate = Math.Max(1, (int)MathF.Ceiling(h / (float)Cell / zoom * 1.0f)) * zoom;
        for (var side = 0; side < 2; side++)
        {
            var x = side == 0 ? (int)(-half * (1f - shut)) : half - 1 + (int)(half * (1f - shut));
            var at = c.At(x, 0);
            var stone = new Color(132, 122, 128);
            for (var ty = 0; ty < h; ty += Cell)
            {
                for (var tx = 0; tx < half; tx += Cell)
                {
                    // Both halves meet at the same stones
                    int pw = Math.Min(Cell, half - tx), ph = Math.Min(Cell, h - ty);
                    at.Sprite(Stones, Cut(Stone.Bricks, 0, 0, pw, ph), side == 0 ? half - tx - pw : tx, ty, stone, 1, side == 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
                }
            }

            // The mountain and its sun, cut in two
            var tall = Cell * zoom;
            var top = (h - tall) / 2;
            at.Fill(side == 0 ? half - tall / 2 - 5 : 0, top - 5, tall / 2 + 5, tall + 10, new Color(26, 20, 30));
            at.Sprite(Stones, Cut(Stone.Gate, side == 0 ? 0 : Cell / 2, 0, Cell / 2, Cell), side == 0 ? half - tall / 2 : 0, top, new Color(206, 180, 164), zoom);
            // Bands of brass, and the edge where they meet
            foreach (var y in (ReadOnlySpan<int>)[h / 9, h - h / 9 - 9])
            {
                at.Fill(0, y, half, 9, P.Ink);
                at.Fill(0, y + 1, half, 7, P.BrassDark);
                at.Fill(0, y + 1, half, 1, P.Gold);
                for (var bolt = 8; bolt < half; bolt += 26)
                    at.Fill(side == 0 ? half - bolt - 3 : bolt, y + 3, 3, 3, P.GoldLight);
            }

            at.Fill(side == 0 ? half - 3 : 0, 0, 3, h, new Color(20, 14, 24));
            at.Fill(side == 0 ? half - 4 : 3, 0, 1, h, new Color(190, 160, 140));
        }

        // Sparks fly where they hit
        if (shut < 1f)
            return;
        c.Fill(w / 2 - 1, 0, 2, h, P.Additive(P.GoldLight, 0.35f));
    }

    #region Keys

    private static void Ring(Canvas c, float radius, int thick, Color color, float from = 0f, float to = 1f)
    {
        var steps = Math.Max(12, (int)(radius * 6.6f));
        for (var i = 0; i < steps; i++)
        {
            var part = i / (float)steps;
            if (part < from || part > to)
                continue;
            var (sin, cos) = MathF.SinCos(part * MathHelper.TwoPi - MathHelper.PiOver2);
            c.Fill((int)MathF.Round(cos * radius - thick * 0.5f), (int)MathF.Round(sin * radius - thick * 0.5f), thick, thick, color);
        }
    }

    private static void Disc(Canvas c, int radius, Color color)
    {
        for (var y = -radius; y <= radius; y++)
        {
            var half = (int)MathF.Round(MathF.Sqrt(radius * radius - y * y + radius * 0.6f));
            c.Fill(-half, y, half * 2 + 1, 1, color);
        }
    }

    private static readonly (int X, int Y)[] Ways = [(0, -1), (0, 1), (-1, 0), (1, 0), (0, -1)];

    /// <summary>
    ///     A key, with the ring that closes on it. The canvas starts at its middle.
    /// </summary>
    private static void Ask(Canvas c, Prompt ask, IWords words, float time)
    {
        const float target = 21f;
        var label = words.Of(ask.Key);
        var wide = Math.Max(22, (int)(S.Text.Width(label, 8f * c.S) / c.S) + 12);
        if (ask.Judged)
        {
            After(c, ask, words, label, wide);
            return;
        }

        var left = ask.Length - ask.Age;
        var shown = Math.Min(1f, ask.Age / 8f);
        var open = P.OutBack(shown, 2f);
        var hammer = ask.Needed > 0;
        var ripe = !hammer && MathF.Abs(left) <= ask.GoodWithin;
        var best = !hammer && MathF.Abs(left) <= ask.PerfectWithin;

        // A seal of stone, with a notch that lights up for each twelfth of the way
        var f = c.Faded(shown);
        Disc(f, (int)((target + 5f) * open), P.Ink * 0.72f);
        Ring(f, target * open, 3, new Color(74, 64, 82));
        Ring(f, target * open, 1, best ? Color.White : ripe ? P.Gold : P.Brass);
        for (var i = 0; i < 12; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 12f - MathHelper.PiOver2);
            var lit = hammer ? ask.Filled * 12f > i : ask.Age / ask.Length * 12f > i;
            f.Fill((int)MathF.Round(cos * (target + 4f) * open) - 1, (int)MathF.Round(sin * (target + 4f) * open) - 1, 2, 2, lit ? P.GoldLight : new Color(92, 80, 98));
        }

        if (hammer)
        {
            // It fills around
            Ring(f, target, 5, new Color(40, 32, 58));
            Ring(f, target, 5, P.Mix(P.Rose, P.Gold, ask.Filled * 1.4f), 0f, ask.Filled);
            Ring(f, target, 1, Color.White * 0.8f, 0f, ask.Filled);
            // And runs out of time
            Ring(f, target + 9f, 1, P.Cream * 0.7f, 0f, MathHelper.Clamp(left / ask.Length, 0f, 1f));
        }
        else if (left > 0f)
        {
            var radius = target + left * 1.5f;
            var near = MathHelper.Clamp(1f - left / 50f, 0f, 1f);
            var color = ripe ? P.GoldLight : P.Mix(new Color(190, 200, 255), Color.White, near);
            Ring(f, radius, ripe ? 3 : 2, color * (0.35f + 0.65f * near));
            Ring(f, radius + 2.5f, 1, P.Additive(color, 0.35f * near));
        }

        // Where it points, moving that way
        var (dx, dy) = Ways[(int)ask.Key];
        var push = (int)(MathF.Abs(MathF.Sin(time * 7f)) * 3f);
        var reach = (dx != 0 ? wide / 2 : 11) + 5 + push;
        Arrow(f, dx * reach, dy * reach, dx, dy, ripe ? Color.White : P.Gold);

        var down = hammer ? ask.SincePress < 5f ? 3 : (int)(MathF.Abs(MathF.Sin(time * 14f)) * 2f) : 0;
        Cap(f, label, wide, down, best ? 2 : ripe ? 1 : 0);
    }

    /// <summary>
    ///     Two that push against each other: a bar with one on each side, always in the same place, and the key to hammer over
    ///     it.
    /// </summary>
    /// <param name="floor">Where the bar of the film starts.</param>
    private static void Tug(Canvas c, int w, int floor, Prompt ask, IWords words, int own, int foe, float time)
    {
        const int tall = 13, emblem = 28;
        var label = words.Of(ask.Key);
        var keys = new Canvas(c.Batch, c.X + w / 2 * c.S, c.Y + (floor - 60) * c.S, c.S * 2, c.Opacity);
        var wide = Math.Max(26, (int)(S.Text.Width(label, 8f * keys.S) / keys.S) + 14);
        if (ask.Judged)
        {
            After(keys, ask, words, label, wide);
            return;
        }

        var shown = P.OutCubic(ask.Age / 12f);
        c = c.Faded(shown);
        var length = Math.Min(w - 130, 300);
        int x = (w - length) / 2, y = floor - 26 + (int)((1f - shown) * 8f);
        var fill = (int)MathF.Round(length * MathHelper.Clamp(ask.Filled, 0f, 1f));
        // It warns when there's little left
        var danger = ask.Filled < 0.28f && time * 5f % 1f < 0.5f;
        Color mine = Elements.Light(own), theirs = Elements.Light(foe);
        P.Box(c.At(x - 4, y - 4), length + 8, tall + 8, P.Ink * 0.85f, 3);
        P.Box(c.At(x - 2, y - 2), length + 4, tall + 4, danger ? P.Rose : P.Brass, 2);
        P.Fade(c.At(x, y), length, tall, P.Mix(theirs, P.Ink, 0.3f), P.Mix(theirs, P.Ink, 0.66f), 1);
        if (fill > 1)
            P.Fade(c.At(x, y), fill, tall, P.Mix(mine, Color.White, 0.3f), P.Mix(mine, P.Ink, 0.18f), 1);
        c.Fill(x, y + 2, length, 1, Color.White * 0.25f);
        // Halfway, and where both meet
        c.Fill(x + length / 2, y - 2, 1, tall + 4, P.Ink * 0.5f);
        var push = ask.SincePress < 5f ? 2 : 0;
        c.Fill(x + fill - 2, y - 5 - push, 4, tall + 10 + push * 2, P.Ink);
        c.Fill(x + fill - 1, y - 4 - push, 2, tall + 8 + push * 2, Color.White);
        for (var i = 1; i < 7; i++)
            c.Fill(x + fill - 1 - i, y, 1, tall, P.Additive(Color.White, 0.5f - i * 0.07f));

        foreach (var side in (ReadOnlySpan<int>)[0, 1])
        {
            var at = side == 0 ? x - emblem - 10 : x + length + 10;
            var glow = side == 0 ? mine : theirs;
            P.Box(c.At(at - 3, y + tall / 2 - 17), emblem + 6, 34, P.Ink, 3);
            P.Box(c.At(at - 2, y + tall / 2 - 16), emblem + 4, 32, side == 0 ? P.Gold : P.BrassDark, 3);
            P.Fade(c.At(at - 1, y + tall / 2 - 15), emblem + 2, 30, P.Mix(glow, P.Ink, 0.45f), P.Mix(glow, P.Ink, 0.72f), 2);
            P.DrawEmblem(c, side == 0 ? own : foe, at, y + tall / 2 - 14, Color.White, 2);
        }

        // The key goes up and down all the time: that's what has to be done
        var f = keys.Faded(MathHelper.Clamp(ask.Age / 10f, 0f, 1f));
        var down = ask.SincePress < 5f ? 3 : time * 7f % 1f < 0.45f ? 3 : 0;
        Cap(f, label, wide, down, down > 0 ? 2 : 1);
        for (var side = -1; side <= 1; side += 2)
        {
            for (var i = 0; i < 3; i++)
            {
                // Strokes of a blow on both sides
                if (down > 0)
                    f.Fill(side * (wide / 2 + 5 + i) - (side < 0 ? 3 : 0), -8 + i * 7, 4, 1, P.GoldLight);
            }
        }
    }

    // A key of the keyboard: 0 for quiet, 1 for soon, 2 for now
    private static void Cap(Canvas c, string label, int wide, int down, int hot, float gray = 0f)
    {
        var x = -wide / 2;
        const int y = -11, tall = 19;
        Color rim = P.Mix(hot == 2 ? Color.White : P.Gold, new Color(120, 116, 128), gray), side = P.Mix(P.BrassDark, new Color(58, 56, 66), gray);
        P.Box(c.At(x - 1, y - 1 + down), wide + 2, tall + 6 - down, P.Ink, 2);
        P.Box(c.At(x, y + 4), wide, tall, side, 2);
        P.Box(c.At(x, y + down), wide, tall, rim, 2);
        P.Fade(c.At(x + 1, y + 1 + down), wide - 2, tall - 2, hot > 0 ? new Color(255, 214, 110) : P.Mix(P.NightHigh, new Color(66, 64, 76), gray), hot > 0 ? new Color(214, 132, 44) : P.Mix(P.NightLow, new Color(40, 38, 48), gray), 1);
        c.Fill(x + 3, y + 2 + down, wide - 6, 1, Color.White * 0.35f);
        S.Write(c, label, 0.5f, y + 6 + down, 8f, P.Mix(Color.White, new Color(150, 146, 156), gray), 0.5f);
    }

    private static void Arrow(Canvas c, int x, int y, int dx, int dy, Color color)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < 5; i++)
            {
                // Wide at its foot, one pixel at its tip
                var half = 4 - i;
                int px = x + dx * i, py = y + dy * i, more = pass == 0 ? 1 : 0;
                if (dx != 0)
                    c.Fill(px - more, py - half - more, 1 + more * 2, half * 2 + 1 + more * 2, pass == 0 ? P.Ink : color);
                else
                    c.Fill(px - half - more, py - more, half * 2 + 1 + more * 2, 1 + more * 2, pass == 0 ? P.Ink : color);
            }
        }
    }

    // How it went
    private static void After(Canvas c, Prompt ask, IWords words, string label, int wide)
    {
        var age = ask.Since;
        var t = age / 50f;
        var fade = MathHelper.Clamp((50f - age) / 16f, 0f, 1f);
        if (ask.Verdict == Verdict.Miss)
        {
            // It breaks in two and falls
            var f = c.Faded(fade);
            var fall = (int)(age * age * 0.045f);
            var shake = age < 10f ? (int)MathF.Round(MathF.Sin(age * 2.4f) * 3f) : 0;
            Cap(f.At(shake, fall), label, wide, 2, 0, 1f);
            for (var i = 0; i < 9; i++)
                f.At(shake, fall).Fill(-4 + (i % 3 == 1 ? 2 : i % 2), -10 + i * 2, 2, 2, P.Ink);
            Word(c, words.Of(ask.Early ? "Early" : "Miss"), age, P.Rose, new Color(255, 190, 206), fade, 15f);
            return;
        }

        var perfect = ask.Verdict == Verdict.Perfect;
        Color tone = perfect ? P.Gold : P.Mint, light = perfect ? P.GoldLight : P.MintLight;
        var grow = P.OutCubic(age / 18f);
        var ring = c.Faded(MathHelper.Clamp(1f - age / 20f, 0f, 1f));
        Ring(ring, 21f + 34f * grow, 3, light);
        Ring(ring, 21f + 22f * grow, 1, tone);
        for (var i = 0; i < (perfect ? 14 : 8); i++)
        {
            // Lines of light, and stars at their ends
            var a = MathHelper.TwoPi * i / (perfect ? 14f : 8f) + 0.2f;
            var (sin, cos) = MathF.SinCos(a);
            for (var k = 0; k < 7; k++)
            {
                var r = 20f + (24f + (i % 2) * 14f) * grow + k * 2f * (1f - grow * 0.6f);
                ring.Fill((int)(cos * r), (int)(sin * r), 2, 2, k > 4 ? Color.White : light);
            }

            if (perfect && age < 34f)
                P.Star(c.Faded(1f - age / 34f), (int)(cos * (34f + 40f * grow)) - 2, (int)(sin * (34f + 40f * grow)) - 2, light, i % 2 == 0);
        }

        if (age < 14f)
            Cap(c.Faded(1f - age / 14f), label, wide, 3, 2);
        Word(c, words.Of(perfect ? "Perfect" : "Good"), age, tone, light, fade, perfect ? 21f : 17f);
    }

    private static void Word(Canvas c, string text, float age, Color tone, Color light, float fade, float size)
    {
        var title = BattleOpeningPaint.Title;
        size *= P.OutBack(age / 8f, 3f) * (1f + 0.5f * MathHelper.Clamp(1f - age / 5f, 0f, 1f));
        var width = title.Width(text, size * c.S);
        var at = new Vector2(c.X - width / 2f, c.Y - (34f + 12f * P.OutCubic(age / 30f)) * c.S - size * c.S * 0.5f);
        title.Draw(c.Batch, text, at + new Vector2(0f, 2f * c.S), size * c.S, P.Mix(tone, P.Ink, 0.62f) * fade, P.Ink * fade);
        title.Draw(c.Batch, text, at, size * c.S, P.Mix(Color.White, age > 6f ? tone : light, age / 10f) * fade, Color.Transparent);
    }

    #endregion
}
