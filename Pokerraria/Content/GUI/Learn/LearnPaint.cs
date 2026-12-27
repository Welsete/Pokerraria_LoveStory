using Pokerraria.Content.GUI.Dex;
using Pokerraria.Content.GUI.TurnBased;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;
using S = Pokerraria.Content.GUI.TurnBased.BattleScreenPaint;

namespace Pokerraria.Content.GUI.Learn;

/// <summary>
///     The pieces of the screen where a Pokémon learns a move: what it knows are four stars of the night over it, and the
///     new move is one that falls. Everything is in art pixels (see <see cref="Canvas" />); nothing here knows about the
///     game.
/// </summary>
internal static class LearnPaint
{
    // Sizes in art pixels
    public const int Width = 460, Height = 292;
    public const int SceneX = 12, SceneY = 35, SceneWidth = 146, SceneHeight = 104;
    public const int NewX = 164, NewY = 35, NewWidth = 284, NewHeight = 104;
    public const int CardWidth = 215, CardHeight = 42;
    public const int CardsY = 176;

    /// <summary>
    ///     When each thing happens after a move to forget is picked, in ticks: 1, 2, and... poof, the star falls, it's
    ///     learned, and the window goes away.
    /// </summary>
    public const int One = 8, Two = 22, And = 36, Poof = 50, Falls = 56, Learned = 78, Over = 150;

    /// <summary>
    ///     How long the new move takes to go out when it isn't learned.
    /// </summary>
    public const int Gone = 54;

    /// <summary>
    ///     When the new move's star gets to its card as the window opens.
    /// </summary>
    public const int Lands = 26;

    private static readonly Color Dim = new(150, 158, 204);
    private static readonly Color Better = new(120, 255, 150), Worse = new(255, 134, 122);

    /// <summary>
    ///     What's said about a move.
    /// </summary>
    public struct MoveLook
    {
        public string Name, Kind, Stats, Power, Accuracy, Story;

        // 0 for none of its own. An accuracy of 0 never misses
        public int PowerValue, AccuracyValue, PP, MaxPP, Emblem;
        public Color Color;

        /// <summary>
        ///     Of one of the types of the Pokémon.
        /// </summary>
        public bool Same;
    }

    /// <summary>
    ///     What's written on the new move's card besides itself.
    /// </summary>
    public readonly record struct Words(string New, string Same, string Power, string Accuracy);

    public static Point CardAt(int slot) => new(12 + slot % 2 * (CardWidth + 6), CardsY + slot / 2 * (CardHeight + 5));

    /// <summary>
    ///     The middle of the drawing of a card's type.
    /// </summary>
    public static Vector2 HeartOf(int slot) => new(CardAt(slot).X + 19, CardAt(slot).Y + CardHeight / 2);

    public static Vector2 NewHeart => new(NewX + 26, NewY + 27);

    /// <summary>
    ///     The window itself, with its name in the lettering of the journal.
    /// </summary>
    public static void Window(Canvas c, string title, float time)
    {
        P.Panel(c, Width, Height, time, 0.75f, 21, true, 0.8f, 74);
        var size = 22f * Math.Max(1f, MathF.Round(c.S * 0.5f));
        BattleOpeningPaint.Title.Draw(c.Batch, title, new Vector2(c.X + 15 * c.S, c.Y + 19 * c.S - size / 2f), size, P.Cream * c.Opacity, P.Ink * c.Opacity);
    }

    // The night over the Pokémon ----------------------------------------------------------------------------------------

    private static readonly Point[] Sky = [new(22, 29), new(54, 14), new(86, 25), new(118, 12)];

    /// <summary>
    ///     The moves it knows, each a star in the color of its type, with a thread from one to the next.
    /// </summary>
    /// <param name="over">The move under the mouse, or -1.</param>
    /// <param name="picked">The one that's being forgotten, or -1, <paramref name="since" /> ticks ago.</param>
    public static void Constellation(Canvas c, ReadOnlySpan<Color> stars, Color fresh, int over, int picked, float since, float shown, float time)
    {
        if (shown <= 0f)
            return;

        // The sky gets darker behind them
        for (var y = 0; y < 44; y++)
            c.Fill(0, y, SceneWidth - 6, 1, P.Ink * (0.6f * shown * (1f - y / 44f)));

        for (var i = 0; i < 3; i++)
        {
            var broken = (picked == i || picked == i + 1) && since is >= Poof and < Learned;
            Thread(c, Sky[i], Sky[i + 1], P.LilacLight * ((broken ? 0.12f : 0.6f) * shown), time);
        }

        for (var i = 0; i < 4; i++)
        {
            var light = 0.86f + 0.16f * MathF.Sin(time * (1.6f + i * 0.23f) + i * 2.1f);
            var color = stars[i];
            if (picked == i)
            {
                if (since >= Learned)
                    (color, light) = (fresh, 1f + MathF.Max(0f, 1f - (since - Learned) / 30f));
                else
                    light *= since >= Poof ? 0f : 1f - since / Poof * 0.6f + (since > One ? 0.25f * MathF.Sin(since * 1.3f) : 0f);
            }
            else if (over == i)
                light = 1.7f;

            Glow(c, Sky[i].X, Sky[i].Y, color, light * shown);
        }
    }

    private static void Thread(Canvas c, Point from, Point to, Color color, float time)
    {
        var steps = Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
        for (var i = 4; i < steps - 3; i++)
        {
            if ((i + (int)(time * 6f)) % 4 == 3)
                continue;
            c.Fill((int)MathF.Round(MathHelper.Lerp(from.X, to.X, i / (float)steps)), (int)MathF.Round(MathHelper.Lerp(from.Y, to.Y, i / (float)steps)), 1, 1, color);
        }
    }

    // A star of any color, with arms as long as its light
    private static void Glow(Canvas c, float x, float y, Color color, float light)
    {
        if (light <= 0.02f)
            return;
        int cx = (int)MathF.Round(x), cy = (int)MathF.Round(y), arm = (int)MathF.Round(1.6f + light * 2.9f);
        var full = Math.Min(1f, light);
        P.Box(c.At(cx - arm, cy - arm), arm * 2 + 1, arm * 2 + 1, P.Additive(color, 0.13f * full), arm);
        P.Box(c.At(cx - 2, cy - 2), 5, 5, color * (0.55f * full), 2);
        c.Fill(cx - arm, cy, arm * 2 + 1, 1, color * (0.75f * full));
        c.Fill(cx, cy - arm, 1, arm * 2 + 1, color * (0.75f * full));
        c.Fill(cx - 1, cy, 3, 1, P.Mix(color, Color.White, 0.75f) * full);
        c.Fill(cx, cy - 1, 1, 3, P.Mix(color, Color.White, 0.75f) * full);
        c.Fill(cx, cy, 1, 1, Color.White * full);
    }

    // The new move ------------------------------------------------------------------------------------------------------

    /// <summary>
    ///     The new move, with all there is to know about it. With one of the others at hand (<paramref name="rival" />), it
    ///     says what would change.
    /// </summary>
    /// <param name="shown">0 to 1, as it lights up when its star lands.</param>
    /// <param name="spent">0 to 1, as it leaves for its place or goes out.</param>
    public static void NewMove(Canvas c, MoveLook move, MoveLook? rival, Words words, float shown, float spent, float time)
    {
        const int w = NewWidth, h = NewHeight, block = 52;
        var light = P.OutCubic(shown) * (1f - spent);
        var color = P.Mix(new Color(58, 64, 122), move.Color, light);

        // Its glow, the frame and a night of its own color
        for (var i = 4; i > 0 && light > 0f; i--)
            P.Box(c.At(-i, -i), w + i * 2, h + i * 2, P.Additive(move.Color, (0.05f + 0.03f * MathF.Sin(time * 2.4f)) * light), 3 + i);
        P.Box(c.At(0, 2), w, h, P.Ink * 0.8f, 3);
        P.Box(c, w, h, P.Ink, 3);
        P.Box(c.At(1, 1), w - 2, h - 2, P.Mix(P.BrassDark, P.Gold, light), 2);
        P.Box(c.At(2, 2), w - 4, h - 4, P.Ink, 2);
        var inside = c.At(3, 3);
        int iw = w - 6, ih = h - 6;
        P.Fade(inside, iw, ih, P.Mix(P.NightHigh, move.Color, 0.16f * light), P.Mix(P.NightLow, move.Color, 0.05f * light), 1, 7);
        for (var x = 0; x < 90 && light > 0f; x++)
            inside.Fill(block + x, 0, 1, ih, P.Additive(move.Color, 0.2f * light * (1f - x / 90f) * (1f - x / 90f)));
        P.Stars(inside, iw, ih, 34, time, 77);

        // Until its star lands, and once it's gone, there's only the night
        if (light <= 0f)
            return;
        (c, inside) = (c.Faded(light), inside.Faded(light));

        // The block of its type, with rays that turn behind the drawing
        for (var row = 0; row < ih; row++)
        {
            var end = block + (ih - 1 - row) / 5;
            var side = row == 0 || row == ih - 1 ? 1 : 0;
            inside.Fill(side, row, end - side, 1, P.Mix(color, P.Ink, 0.12f + 0.4f * row / ih));
            inside.Fill(end, row, 1, 1, P.Mix(color, Color.White, 0.5f));
            inside.Fill(end + 1, row, 1, 1, P.Ink * 0.5f);
        }

        const int hx = 26, hy = 27;
        Rays(c, hx, hy, P.Mix(move.Color, Color.White, 0.55f), light, time);
        P.DrawEmblem(c, move.Emblem, hx - 21, hy - 20, P.Mix(color, P.Ink, 0.6f), 3);
        P.DrawEmblem(c, move.Emblem, hx - 21, hy - 21, P.Mix(new Color(150, 150, 176), Color.White, light), 3);

        // Its PP, under the drawing
        S.Write(c, "PP", hx, 56, 4.6f, P.Mix(color, Color.White, 0.6f), 0.5f);
        S.Write(c, move.MaxPP.ToString(), hx, 64, 10f, P.Cream, 0.5f);
        if (rival is { } old && old.MaxPP != move.MaxPP)
            Change(c, hx, 79, move.MaxPP - old.MaxPP, 0.5f, time);

        const int left = block + 27;
        var wide = S.Write(c, words.New, w - 8, 9, 5f, P.Mix(P.Gold, Color.White, 0.3f + 0.3f * MathF.Sin(time * 4f)), 1f);
        P.Star(c, w - 21 - (int)wide, 6, P.Additive(P.GoldLight, 0.7f + 0.3f * MathF.Sin(time * 4f)), true);
        S.Write(c, move.Name, left, 9, 11f, P.Cream, 0f, w - left - wide - 24);
        var kind = S.Write(c, move.Kind, left, 26, 5.4f, P.Mix(move.Color, Color.White, 0.72f));
        if (move.Same)
        {
            var width = (int)MathF.Ceiling(S.Text.Width(words.Same, 4.6f * c.S) / c.S) + 8;
            P.Pill(c.At(left + (int)kind + 7, 23), width, 11, new Color(56, 150, 112), true);
            S.Write(c, words.Same, left + (int)kind + 7 + width / 2f, 26.2f, 4.6f, Color.White, 0.5f);
        }

        Meter(c, left, 38, w - left - 10, words.Power, move.Power, move.PowerValue / 150f, rival?.PowerValue / 150f, move.PowerValue > 0 && rival is { PowerValue: > 0 } a ? move.PowerValue - a.PowerValue : 0, move.Color, light, time);
        Meter(c, left, 50, w - left - 10, words.Accuracy, move.Accuracy, move.AccuracyValue > 0 ? move.AccuracyValue / 100f : 1f,
            rival is { } b ? b.AccuracyValue > 0 ? b.AccuracyValue / 100f : 1f : null, rival is { } d && move.AccuracyValue > 0 && d.AccuracyValue > 0 ? move.AccuracyValue - d.AccuracyValue : 0, new Color(134, 170, 255), light, time);
        Story(c, move.Story, left, 66, w - left - 9, 5.4f, new Color(222, 226, 248), 3);
    }

    // Rays from a point, each one a line of dots that thins out
    private static void Rays(Canvas c, int x, int y, Color color, float light, float time)
    {
        for (var i = 0; i < 12 && light > 0f; i++)
        {
            var way = (time * 0.35f + i * MathHelper.TwoPi / 12f).ToRotationVector2();
            for (var far = 15; far < 25; far++)
                c.Fill(x + (int)MathF.Round(way.X * far), y + (int)MathF.Round(way.Y * far), 1, 1, P.Additive(color, light * (i % 2 == 0 ? 0.6f : 0.3f) * (1f - (far - 15) / 10f)));
        }
    }

    // A bar with its name and number, a notch where the other move's is and how much would change
    private static void Meter(Canvas c, int x, int y, int w, string name, string value, float part, float? other, int change, Color color, float light, float time)
    {
        S.Write(c, name, x, y, 5f, Dim, 0f, 40f);
        const int from = 44;
        var bar = w - from - 62;
        P.Box(c.At(x + from, y - 1), bar, 7, P.Ink, 1);
        c.Fill(x + from + 1, y, bar - 2, 5, new Color(36, 34, 74));
        var full = (int)MathF.Round((bar - 2) * MathHelper.Clamp(part, 0f, 1f) * light);
        for (var i = 0; i < full; i++)
        {
            var tone = P.Mix(P.Mix(color, P.Ink, 0.15f), P.Mix(color, Color.White, 0.35f), i / (float)bar);
            c.Fill(x + from + 1 + i, y, 1, 5, tone);
            c.Fill(x + from + 1 + i, y, 1, 1, P.Mix(tone, Color.White, 0.4f));
        }

        if (other is { } rival)
        {
            var at = x + from + 1 + (int)MathF.Round((bar - 3) * MathHelper.Clamp(rival, 0f, 1f));
            c.Fill(at - 1, y - 2, 3, 9, P.Ink);
            c.Fill(at, y - 2, 1, 9, P.Gold);
        }

        var number = S.Write(c, value, x + from + bar + 5, y - 0.6f, 6f, P.Cream, 0f, change == 0 ? 56f : 30f);
        if (change != 0)
            Change(c, x + from + bar + 5 + number + 5, y - 0.2f, change, 0f, time);
    }

    // "+15" going up in green, "-15" going down in red
    private static void Change(Canvas c, float x, float y, int amount, float align, float time)
    {
        var text = (amount > 0 ? "+" : "") + amount;
        var color = amount > 0 ? Better : Worse;
        S.Write(c, text, x, y + MathF.Round(MathF.Sin(time * 5f) * 0.5f) * (amount > 0 ? -1f : 1f), 5.4f, color, align);
    }

    /// <summary>
    ///     A text over as many lines as it's allowed to, smaller if it takes more. Returns how tall it is.
    /// </summary>
    public static float Story(Canvas c, string text, float x, float y, float w, float size, Color color, int most, float align = 0f)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;
        var lines = S.Wrap(text, w * c.S, size * c.S);
        while (lines.Count > most && size > 4f)
            lines = S.Wrap(text, w * c.S, (size -= 0.3f) * c.S);
        for (var i = 0; i < lines.Count; i++)
            S.Write(c, text.Substring(lines[i].Start, lines[i].Length).Trim(), x, y + i * size * 1.75f, size, color, align, w + 4f);
        return lines.Count * size * 1.75f;
    }

    // The four it knows -------------------------------------------------------------------------------------------------

    /// <summary>
    ///     A move it knows, like in a battle. The one being forgotten shakes, loses its color and is gone with the poof;
    ///     the new one is there from when its star lands.
    /// </summary>
    public static void Known(Canvas c, int slot, MoveLook move, MoveLook fresh, P.ButtonLook look, int picked, float since, float time)
    {
        var at = CardAt(slot);
        var card = c.At(at.X, at.Y);
        if (picked == slot)
        {
            if (since >= Learned)
            {
                look.Press = Math.Max(0f, 1f - (since - Learned) / 16f);
                look.Hover = 1f;
                move = fresh;
            }
            else if (since >= Poof)
            {
                Empty(card, since);
                return;
            }
            else
            {
                var fear = since / Poof;
                card = card.At((int)MathF.Round(MathF.Sin(since * 1.9f) * fear * 1.6f), 0);
                (look.Off, look.Hover) = (since > Two, 0f);
                look.Press = Math.Max(0f, 1f - since / 8f);
                card = card.Faded(1f - 0.7f * fear * fear);
            }
        }
        else if (picked >= 0)
        {
            look.Hover = 0f;
            card = card.Faded(1f - 0.45f * Math.Min(1f, since / 10f) * (since < Learned ? 1f : Math.Max(0f, 1f - (since - Learned) / 12f)));
        }

        look.Color = move.Color;
        S.Move(card, CardWidth, CardHeight, new S.MoveInfo
        {
            Name = move.Name, Kind = move.Kind, Stats = move.Stats, PP = $"{move.PP}/{move.MaxPP}", Emblem = move.Emblem,
            PPLeft = move.MaxPP == 0 ? 0f : move.PP / (float)move.MaxPP, Effectiveness = -1f
        }, look, time);
    }

    // The place of a move that's gone: a hole in the night
    private static void Empty(Canvas c, float since)
    {
        P.Box(c.At(0, 2), CardWidth, CardHeight, P.Ink, 3);
        P.Box(c, CardWidth, CardHeight, P.Ink, 3);
        P.Box(c.At(1, 1), CardWidth - 2, CardHeight - 2, new Color(58, 64, 122), 2);
        P.Fade(c.At(2, 2), CardWidth - 4, CardHeight - 4, new Color(24, 26, 62), new Color(14, 14, 36), 1, 4);
        P.Stars(c.At(2, 2), CardWidth - 4, CardHeight - 4, 9, since / 60f, 300);
    }

    /// <summary>
    ///     1, 2, and... one after the other in the middle of the window, and the poof over the card.
    /// </summary>
    public static void Count(Canvas c, int slot, ReadOnlySpan<string> words, float since)
    {
        if (since >= Learned + 6f)
            return;
        for (var i = 0; i < 3; i++)
        {
            var age = since - (i switch { 0 => One, 1 => Two, _ => And });
            var size = 13f * P.OutBack(MathHelper.Clamp(age / 8f, 0f, 1f), 2.4f);
            if (age >= 0f && size > 1f)
                S.Write(c.Faded(MathHelper.Clamp((Falls + 6f - since) / 8f, 0f, 1f)), words[i], Width / 2f + (i - 1) * 46f, 157f - size / 2f, size, P.Mix(P.GoldLight, P.Cream, i / 2f), 0.5f);
        }

        var at = CardAt(slot);
        float middle = at.X + CardWidth / 2f, y = at.Y + CardHeight / 2f;
        var puff = since - Poof;
        if (puff < 0f)
            return;
        Burst(c, middle, y, puff);
        if (puff < 26f)
        {
            var size = 17f * P.OutBack(Math.Min(1f, puff / 7f), 2.8f);
            if (size > 1f)
                S.Write(c.Faded(MathHelper.Clamp((26f - puff) / 8f, 0f, 1f)), words[3], middle, y - size / 2f - puff * 0.25f, size, Color.White, 0.5f);
        }
    }

    // Little stars and puffs of smoke flying off
    private static void Burst(Canvas c, float x, float y, float age)
    {
        const float life = 34f;
        for (var i = 0; i < 44 && age < life; i++)
        {
            var way = (P.Hash(900 + i) * MathHelper.TwoPi).ToRotationVector2();
            var speed = 0.9f + P.Hash(950 + i) * 3.1f;
            var far = speed * 11f * (1f - MathF.Pow(1f - age / life, 2.2f));
            float px = x + way.X * far * 2.3f + (P.Hash(990 + i) - 0.5f) * 90f, py = y + way.Y * far + age * age * 0.012f;
            var light = 1f - age / life;
            if (i % 3 == 0)
            {
                var puff = (int)(2f + 5f * light + P.Hash(1030 + i) * 3f);
                P.Box(c.At((int)px - puff, (int)py - puff / 2), puff * 2, puff, P.Mix(P.LilacLight, P.NightHigh, age / life) * (0.55f * light), Math.Max(1, puff / 3));
            }
            else
                Glow(c, px, py, i % 2 == 0 ? P.Gold : P.LilacLight, light * 0.9f);
        }
    }

    // Falling stars -----------------------------------------------------------------------------------------------------

    /// <summary>
    ///     A star on its way, with the light it leaves behind.
    /// </summary>
    /// <param name="part">How far it is, 0 to 1. The tail goes on a little after that.</param>
    public static void Comet(Canvas c, Vector2 from, Vector2 to, float bend, float part, Color color)
    {
        if (part is <= 0f or >= 1.35f)
            return;
        var side = new Vector2(from.Y - to.Y, to.X - from.X);
        side = side == Vector2.Zero ? side : Vector2.Normalize(side) * bend;
        Vector2 At(float t) => Vector2.Lerp(from, to, t) + side * (4f * t * (1f - t));

        for (var i = 26; i > 0; i--)
        {
            var t = part - i * 0.013f;
            if (t is < 0f or > 1f)
                continue;
            var light = 1f - i / 27f;
            var at = At(t);
            var thick = light > 0.75f ? 3 : light > 0.4f ? 2 : 1;
            c.Fill((int)at.X - thick / 2 - 1, (int)at.Y - thick / 2 - 1, thick + 2, thick + 2, P.Additive(color, 0.3f * light));
            c.Fill((int)at.X - thick / 2, (int)at.Y - thick / 2, thick, thick, P.Mix(color, Color.White, light * light * 0.7f) * light);
            if (i % 5 == 0)
                c.Fill((int)(at.X + P.Hash(i * 7) * 9f - 4f), (int)(at.Y + P.Hash(i * 11) * 9f - 4f), 1, 1, P.Additive(color, 0.7f * light));
        }

        if (part > 1f)
            return;
        var head = At(part);
        Glow(c, head.X, head.Y, color, 2f);
    }

    /// <summary>
    ///     A ring of light opening from where a star landed.
    /// </summary>
    public static void Ring(Canvas c, Vector2 at, float age, Color color)
    {
        if (age is < 0f or > 22f)
            return;
        var far = 4f + age * 2.3f;
        for (var i = 0; i < 40; i++)
        {
            var way = (i * MathHelper.TwoPi / 40f).ToRotationVector2() * far;
            c.Fill((int)(at.X + way.X), (int)(at.Y + way.Y * 0.8f), 2, 1, P.Additive(P.Mix(color, Color.White, 0.5f), 0.8f * (1f - age / 22f)));
        }
    }

    // What the window says ----------------------------------------------------------------------------------------------

    /// <summary>
    ///     A line in the middle with a star at each side, like a title.
    /// </summary>
    public static void Heading(Canvas c, string text, float y, float size, Color color, bool hearts, float time)
    {
        var wide = S.Write(c, text, Width / 2f, y, size, color, 0.5f, Width - 60f);
        for (var side = -1; side <= 1; side += 2)
        {
            var x = (int)(Width / 2f + side * (wide / 2f + 13f));
            if (hearts)
                P.Heart(c, x - 5, (int)(y + size / 2f) - 5, P.Beat(time, 1.6f));
            else
                P.Star(c, x - 5, (int)(y + size / 2f) - 5, P.Additive(P.GoldLight, 0.55f + 0.35f * MathF.Sin(time * 3f + side)), true);
        }
    }

    /// <summary>
    ///     What would be lost with the move under the mouse.
    /// </summary>
    public static void Loss(Canvas c, string question, string story, Color color)
    {
        S.Write(c, question, Width / 2f, 144.5f, 7f, P.GoldLight, 0.5f, Width - 60f);
        Story(c, story, Width / 2f, 156f, Width - 36f, 5.2f, P.Mix(color, Color.White, 0.78f), 2, 0.5f);
    }

    /// <summary>
    ///     The notice at the bottom of the window and, at its end, how to leave.
    /// </summary>
    /// <param name="leaving">0 to 1, how much of the second one is seen.</param>
    public static void Notice(Canvas c, string text, string leave, float leaving, float time)
    {
        const int w = Width - 24, h = 17;
        c = c.At(12, Height - 24);
        P.Box(c, w, h, P.Ink * 0.7f, 3);
        P.Box(c.At(1, 1), w - 2, h - 2, new Color(84, 74, 160) * 0.8f, 2);
        P.Fade(c.At(2, 2), w - 4, h - 4, new Color(44, 40, 96), new Color(28, 26, 66), 1, 3);
        DexPaint.DrawMark(c, DexPaint.Mark.Sparkle, 5, 2 + (int)MathF.Round(MathF.Sin(time * 3f) * 0.6f));
        var taken = S.Write(c.Faded(leaving), leave, w - 9, 6.2f, 5f, Dim, 1f);
        S.Write(c, text, 22, 5.6f, 6f, P.GoldLight, 0f, w - taken - 44f);
    }

    /// <summary>
    ///     How many moves are waiting: a small plate with a star.
    /// </summary>
    public static void Waiting(Canvas c, string text, float time)
    {
        var w = (int)MathF.Ceiling(S.Text.Width(text, 5.4f * c.S) / c.S) + 25;
        c = c.At(-w, 0);
        P.Pill(c, w, 15, new Color(84, 74, 160));
        DexPaint.DrawMark(c, DexPaint.Mark.Sparkle, 3, 1 + (int)MathF.Round(MathF.Sin(time * 3f) * 0.6f));
        S.Write(c, text, 18, 4.8f, 5.4f, P.GoldLight);
    }
}
