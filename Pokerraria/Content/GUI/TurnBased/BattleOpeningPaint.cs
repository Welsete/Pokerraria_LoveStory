using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     How a battle opens: reality cracks around the foe, the night of the LoveStory pours out of the crack over the
///     whole screen, a card shows who it is, and the night clears from the middle out. Nothing here knows about the game.
/// </summary>
internal static class BattleOpeningPaint
{
    /// <summary>
    ///     How titles are written (the old book lettering of the journal).
    /// </summary>
    public static IPaintText Title;

    // Ticks
    public static readonly int[] Cracks = [0, 10, 19];
    public const int PourFrom = 22, Covered = 46;
    public const int CardFrom = 40, CardIn = 54, Unveil = 62, CardOut = 98, CardGone = 110;
    public const int ClearFrom = 102, End = 130;

    /// <summary>
    ///     When the screen's panels come in, while the night clears.
    /// </summary>
    public const int PanelsAt = 112;

    private static readonly float[] Reach = [0.34f, 0.62f, 1.3f];

    /// <summary>
    ///     Who is on the card. Against a wild Pokémon only the second one is.
    /// </summary>
    public struct Card
    {
        public bool Versus;
        public string Name, Line, OwnName, OwnLine, VersusMark;
        public Texture2D Sprite, OwnSprite;
        public Rectangle Frame, OwnFrame;
        public SpriteEffects Flip, OwnFlip;
        public int Feet, OwnFeet; // How far down its frame the sprite stands
        public float Zoom, OwnZoom; // Art pixels for each of the sprite's
        public Color Color, OwnColor;
        public int Emblem; // -1 for none
    }

    private readonly record struct Shard(Point From, Point To, float At, int Thick);

    private static readonly List<Shard> Shards = [];
    private static (Point Focus, int W, int H, int Seed) _shardsFor;

    // The crack: arms that zigzag from the focus to the edges of the screen, with branches
    private static void Break(Point focus, int w, int h, int seed)
    {
        if (_shardsFor == (focus, w, h, seed) && Shards.Count > 0)
            return;
        _shardsFor = (focus, w, h, seed);
        Shards.Clear();
        var far = MathF.Sqrt(w * w + h * h) * 0.5f;
        const int arms = 7;
        for (var arm = 0; arm < arms; arm++)
        {
            var angle = MathHelper.TwoPi * (arm + BattlePaint.Hash(seed + arm) * 0.6f) / arms;
            Grow(focus, angle, 0f, 40, 3, seed + arm * 100, far, w, h);
        }
    }

    private static void Grow(Point from, float angle, float at, int steps, int thick, int seed, float far, int w, int h)
    {
        Vector2 p = new(from.X, from.Y);
        for (var i = 0; i < steps; i++)
        {
            var turn = (BattlePaint.Hash(seed + i * 3) - 0.5f) * 1.5f;
            var length = 7f + BattlePaint.Hash(seed + i * 3 + 1) * 15f;
            var next = p + new Vector2(MathF.Cos(angle + turn), MathF.Sin(angle + turn)) * length;
            var walked = at + length / far;
            var t = Math.Max(1, thick - (int)(walked * 2.6f));
            Shards.Add(new Shard(Whole(p), Whole(next), at, t));
            if (thick > 1 && i % 3 == 2)
            {
                var side = BattlePaint.Hash(seed + i * 3 + 2) > 0.5f ? 1f : -1f;
                Grow(Whole(next), angle + side * (0.6f + BattlePaint.Hash(seed + i) * 0.6f), walked, 3 + (int)(BattlePaint.Hash(seed + i + 9) * 5f), 1, seed + i * 17 + 1, far, w, h);
            }

            (p, at) = (next, walked);
            if (p.X < -20 || p.Y < -20 || p.X > w + 20 || p.Y > h + 20)
                return;
        }
    }

    private static Point Whole(Vector2 at) => new((int)at.X, (int)at.Y);

    private static void Crack(Canvas c, float reach, float flash)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            foreach (var (from, to, at, thick) in Shards)
            {
                if (at > reach)
                    continue;
                var part = Math.Min(1f, (reach - at) / 0.05f);
                var grow = pass switch { 0 => 6, 1 => 2, _ => 0 };
                var size = thick + grow;
                var color = pass switch
                {
                    0 => BattlePaint.Additive(BattlePaint.Lilac, 0.10f + 0.14f * flash),
                    1 => BattlePaint.Mix(BattlePaint.Mint, Color.White, flash * 0.6f),
                    _ => BattlePaint.Mix(new Color(255, 244, 206), Color.White, flash)
                };
                int dx = to.X - from.X, dy = to.Y - from.Y;
                var steps = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)) / Math.Max(1, size - 1));
                for (var i = 0; i <= steps * part; i++)
                    c.Fill(from.X + dx * i / steps - size / 2, from.Y + dy * i / steps - size / 2, size, size, color);
            }
        }
    }

    /// <summary>
    ///     A whole screen of the LoveStory's night.
    /// </summary>
    public static void Night(Canvas c, int w, int h, float time, float strength = 1f)
    {
        Color high = new(9, 9, 30), low = new(46, 48, 112);
        const int steps = 12;
        for (var i = 0; i < steps; i++)
        {
            int from = h * i / steps, to = h * (i + 1) / steps;
            c.Fill(0, from, w, to - from, BattlePaint.Mix(high, low, i / (steps - 1f)));
            for (var x = 0; x < w && i > 0; x += 64)
                c.Sprite(BattlePaint.Sheets.Dither, new Rectangle(0, 0, Math.Min(64, w - x), 2), x, from - 1, BattlePaint.Mix(high, low, (i - 0.5f) / (steps - 1f)));
        }

        BattlePaint.Stars(c, w, (int)(h * 0.9f), 150, time, 77, strength);
        // The curtains in bigger pixels, like in the world's sky
        var big = new Canvas(c.Batch, c.X, c.Y, c.S * 2, c.Opacity);
        BattlePaint.Aurora(big, 0, w / 2 + 1, 0, (int)(h * 0.13f), time * 1.6f, 0.75f * strength, 5, true);
        BattlePaint.Aurora(big, 0, w / 2 + 1, 0, (int)(h * 0.2f), time * 1.9f, 0.9f * strength, 9);
        BattlePaint.Aurora(big, 0, w / 2 + 1, 0, (int)(h * 0.4f), time * 1.3f, 0.4f * strength, 14, true);
    }

    // 0 where the night gets first, 1 where it gets last
    private static float Order(int column, int row, float cx, float cy, float far, int seed)
    {
        float dx = column + 0.5f - cx, dy = row + 0.5f - cy;
        return MathF.Sqrt(dx * dx + dy * dy) / far * 0.82f + BattlePaint.Hash(column * 311 + row * 7 + seed) * 0.18f;
    }

    /// <summary>
    ///     Draws the opening at this tick. <paramref name="focus" /> is where it cracks, in screen pixels.
    /// </summary>
    /// <param name="flush">Writes the words queued so far (they go over what was painted before them).</param>
    /// <param name="calm">Without the crack and the squares: the night only fades in and out.</param>
    public static void Draw(SpriteBatch batch, int width, int height, int s, Vector2 focus, float tick, float time, Card card, int seed, Action flush, bool calm = false)
    {
        if (tick >= End)
            return;
        var c = new Canvas(batch, 0, 0, s);
        int w = width / s + 1, h = height / s + 1;
        if (calm)
        {
            var dark = Math.Min(MathHelper.Clamp((tick - 10f) / (Covered - 10f), 0f, 1f), MathHelper.Clamp((End - tick) / (End - ClearFrom), 0f, 1f));
            Night(c.Faded(dark), w, h, time * 0.4f);
            ShowCard(c, w, h, tick, time, card, flush);
            return;
        }

        var at = new Point((int)(focus.X / s), (int)(focus.Y / s));

        // The crack, in jumps
        if (tick < Covered)
        {
            Break(at, w, h, seed);
            var jump = 0;
            while (jump + 1 < Cracks.Length && tick >= Cracks[jump + 1])
                jump++;
            var since = tick - Cracks[jump];
            var before = jump == 0 ? 0f : Reach[jump - 1];
            var reach = MathHelper.Lerp(before, Reach[jump], BattlePaint.OutCubic(since / 5f));
            var flash = MathHelper.Clamp(1f - since / 8f, 0f, 1f);
            c.Fill(0, 0, w, h, BattlePaint.Additive(BattlePaint.LilacLight, flash * 0.3f));
            Crack(c, reach, flash);
        }

        // The night, in squares that grow out of the crack and later open from the middle
        var pouring = tick < Covered;
        var full = tick >= Covered && tick < ClearFrom;
        const int cell = 12;
        if (full)
            Night(c, w, h, time);
        else if (tick >= PourFrom)
        {
            var progress = pouring ? (tick - PourFrom) / (Covered - PourFrom) : (tick - ClearFrom) / (End - ClearFrom);
            float cx = pouring ? at.X / (float)cell : w / 2f / cell, cy = pouring ? at.Y / (float)cell : h * 0.42f / cell;
            var far = MathF.Sqrt(MathF.Pow(Math.Max(cx, w / (float)cell - cx), 2) + MathF.Pow(Math.Max(cy, h / (float)cell - cy), 2));
            for (var row = 0; row * cell < h; row++)
            {
                var color = BattlePaint.Mix(new Color(9, 9, 30), new Color(46, 48, 112), row * cell / (float)h);
                for (var column = 0; column * cell < w; column++)
                {
                    var t = (progress * 1.45f - Order(column, row, cx, cy, far, seed)) / 0.45f;
                    var size = (int)MathF.Round(cell * MathHelper.Clamp(pouring ? t : 1f - t, 0f, 1f));
                    if (size <= 0)
                        continue;
                    var inset = (cell - size) / 2;
                    if (size < cell)
                        c.Fill(column * cell + inset - 1, row * cell + inset - 1, size + 2, size + 2, BattlePaint.Mix(BattlePaint.Lilac, BattlePaint.Mint, BattlePaint.Hash(column + row * 91)));
                    c.Fill(column * cell + inset, row * cell + inset, size, size, color);
                    if (size == cell && BattlePaint.Hash(column * 17 + row * 131) > 0.8f)
                        c.Fill(column * cell + 5, row * cell + 5, 1, 1, Color.White * 0.8f);
                }
            }
        }

        ShowCard(c, w, h, tick, time, card, flush);
    }

    private static void ShowCard(Canvas c, int w, int h, float tick, float time, Card card, Action flush)
    {
        if (tick is < CardFrom or >= CardGone)
            return;
        var enter = BattlePaint.OutCubic((tick - CardFrom) / (CardIn - CardFrom));
        var leave = tick < CardOut ? 0f : MathF.Pow((tick - CardOut) / (CardGone - CardOut), 2f);
        if (card.Versus)
            Versus(c, w, h, tick, time, enter, leave, card, flush);
        else
            Wild(c, w, h, tick, time, enter, leave, card, flush);
    }

    /// <summary>
    ///     A band of light across the screen, with brass edges and streaks of its color rushing by.
    /// </summary>
    private static void Band(Canvas c, int x, int y, int w, int h, Color color, float time, int direction, int lean)
    {
        for (var row = 0; row < h; row++)
        {
            var o = x + (h - row) * lean / h;
            var edge = Math.Min(row, h - 1 - row);
            var fill = edge switch
            {
                0 => BattlePaint.Ink,
                1 => BattlePaint.Brass,
                2 => BattlePaint.Gold,
                3 => BattlePaint.Ink,
                _ => BattlePaint.Mix(BattlePaint.Mix(color, BattlePaint.NightHigh, 0.3f), BattlePaint.Mix(color, BattlePaint.NightLow, 0.9f), MathF.Floor(row * 8f / h) / 7f)
            };
            c.Fill(o, row + y, w, 1, fill);
        }

        for (var i = 0; i < 26; i++)
        {
            var row = 5 + (int)(BattlePaint.Hash(i * 3 + 1) * (h - 11));
            var length = 20 + (int)(BattlePaint.Hash(i * 5 + 2) * 90f);
            var speed = 160f + BattlePaint.Hash(i * 7 + 3) * 320f;
            var along = (int)((BattlePaint.Hash(i * 11 + 4) * (w + length) + time * speed) % (w + length)) - length;
            if (direction < 0)
                along = w - along - length;
            var from = Math.Max(0, along);
            var to = Math.Min(w, along + length);
            c.Fill(x + from + (h - row) * lean / h, y + row, to - from, i % 4 == 0 ? 2 : 1, BattlePaint.Additive(BattlePaint.Mix(color, Color.White, 0.35f), 0.2f + BattlePaint.Hash(i) * 0.3f));
        }
    }

    // A sprite that is only a shape until it's unveiled in a flash
    private static void Portrait(Canvas c, Texture2D sprite, Rectangle frame, int feet, float zoom, SpriteEffects flip, int feetX, int feetY, float tick, Color color)
    {
        if (sprite == null)
            return;
        var size = MathF.Max(1f, MathF.Round(zoom * c.S)); // Whole pixels
        var origin = new Vector2(frame.Width / 2f, feet);

        void Put(float dx, float dy, Color tint)
            => c.Batch.Draw(sprite, new Vector2(c.X + (feetX + dx) * c.S, c.Y + (feetY + dy) * c.S), frame, tint * c.Opacity, 0f, origin, size, flip, 0f);

        // The light behind it
        for (var i = 5; i > 0; i--)
            BattlePaint.Box(c.At(feetX - i * 13, feetY - 46 - i * 9), i * 26, i * 18, BattlePaint.Additive(color, 0.07f), i * 6);
        var since = tick - Unveil;
        if (since < 0f)
        {
            Put(-1.4f, 0f, BattlePaint.Additive(color, 1f));
            Put(1.4f, 0f, BattlePaint.Additive(color, 1f));
            Put(0f, -1.4f, BattlePaint.Additive(color, 1f));
            Put(0f, 0f, new Color(8, 8, 26));
            return;
        }

        var hop = since < 14f ? MathF.Sin(since / 14f * MathF.PI) * -8f : 0f;
        Put(2f, 2f, Color.Black * 0.45f);
        Put(0f, hop, Color.White);
        for (var i = 0; i < 4 && since < 12f; i++)
            Put(0f, hop, BattlePaint.Additive(Color.White, 1f - since / 12f));
    }

    private static void Wild(Canvas c, int w, int h, float tick, float time, float enter, float leave, Card card, Action flush)
    {
        const int tall = 136;
        var y = (h - tall) / 2 - 8;
        var slide = (int)((1f - enter) * (w + 60) - leave * (w + 60));
        // It keeps drifting while it's there
        var drift = (int)((tick - CardIn) * 0.16f);
        Band(c, slide - 40, y, w + 80, tall, card.Color, time, -1, 0);
        var inside = c.At(slide - drift, 0);
        if (card.Emblem >= 0)
            BattlePaint.DrawEmblem(inside, card.Emblem, w * 62 / 100 - 63, y + 5, BattlePaint.Additive(card.Color, 0.2f), 9);
        Portrait(inside, card.Sprite, card.Frame, card.Feet, card.Zoom, card.Flip, w * 68 / 100, y + tall - 18, tick, card.Color);

        var words = c.At(slide + drift, 0);
        var pop = BattlePaint.OutBack((tick - CardIn + 6f) / 12f);
        var left = w * 17 / 100;
        var size = 32f;
        var width = Title.Width(card.Name, size * c.S) / c.S;
        if (width > w * 0.4f)
            size *= w * 0.4f / width;
        Title.Draw(c.Batch, card.Name, new Vector2(words.X + left * c.S, words.Y + (y + 32 + (1f - pop) * 10f) * c.S), size * c.S, BattlePaint.GoldLight * enter, BattlePaint.Ink);
        BattleScreenPaint.Write(words, card.Line, left + 2, y + 84, 10f, BattlePaint.Cream);
        Underline(words, left, y + 104, (int)(w * 0.3f * MathHelper.Clamp((tick - CardIn) / 16f, 0f, 1f)));
        flush();
    }

    private static void Underline(Canvas c, int x, int y, int w)
    {
        c.Fill(x, y, w, 1, BattlePaint.Gold);
        c.Fill(x, y + 1, w, 1, BattlePaint.BrassDark);
        if (w > 12)
            BattlePaint.Heart(c, x + w - 4, y - 5, 0f);
    }

    private static void Versus(Canvas c, int w, int h, float tick, float time, float enter, float leave, Card card, Action flush)
    {
        const int tall = 118;
        int top = h / 2 - tall - 12, low = h / 2 + 2;
        var slide = (int)((1f - enter) * (w + 80) + leave * (w + 80));
        var drift = (int)((tick - CardIn) * 0.2f);
        Band(c, -slide - 40, top, w + 80, tall, card.OwnColor, time, 1, 0);
        Band(c, slide - 40, low, w + 80, tall, card.Color, time, -1, 0);

        var own = c.At(-slide + drift, 0);
        Portrait(own, card.OwnSprite, card.OwnFrame, card.OwnFeet, card.OwnZoom, card.OwnFlip, w * 24 / 100, top + tall - 14, tick, card.OwnColor);
        Name(c, own, w * 36 / 100, top + 30, w, card.OwnName, card.OwnLine);
        var foe = c.At(slide - drift, 0);
        if (card.Emblem >= 0)
            BattlePaint.DrawEmblem(foe, card.Emblem, w * 76 / 100 - 56, low + 3, BattlePaint.Additive(card.Color, 0.2f), 8);
        Portrait(foe, card.Sprite, card.Frame, card.Feet, card.Zoom, card.Flip, w * 76 / 100, low + tall - 14, tick, card.Color);
        Name(c, foe, w * 24 / 100, low + 30, w, card.Name, card.Line);

        // The mark in the middle, stamped in
        var stamp = tick - CardIn;
        if (stamp > 0f && leave < 0.5f)
        {
            var size = 48f * (1f + 1.6f * MathF.Pow(MathHelper.Clamp(1f - stamp / 7f, 0f, 1f), 2f));
            var width = Title.Width(card.VersusMark, size * c.S);
            Title.Draw(c.Batch, card.VersusMark, new Vector2(c.X + w * c.S / 2f - width / 2f, c.Y + (h / 2f - 5f - size / 2f) * c.S), size * c.S, BattlePaint.Gold * MathHelper.Clamp(stamp / 4f, 0f, 1f), BattlePaint.Ink);
            if (stamp < 10f)
                c.Fill(0, 0, w, h, BattlePaint.Additive(Color.White, 0.5f * (1f - stamp / 10f)));
        }

        flush();
    }

    private static void Name(Canvas c, Canvas at, int x, int y, int w, string name, string line)
    {
        var size = 27f;
        var width = Title.Width(name, size * c.S) / c.S;
        if (width > w * 0.34f)
            size *= w * 0.34f / width;
        Title.Draw(c.Batch, name, new Vector2(at.X + x * c.S, at.Y + y * c.S), size * c.S, BattlePaint.GoldLight, BattlePaint.Ink);
        BattleScreenPaint.Write(at, line, x + 2, y + 44, 9f, BattlePaint.Cream);
    }
}
