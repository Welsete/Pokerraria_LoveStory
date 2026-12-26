using Microsoft.Xna.Framework.Graphics;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;

namespace Pokerraria.Content.Effects;

/// <summary>
///     What lasts in a battle, as it looks: stats that changed, conditions, walls and traps on one side, the weather and
///     the ground. Positions are in the world's pixels, and each pixel of these drawings takes two of them, like
///     Terraria's own. Only math and a sprite batch: nothing here knows about the game. What is on, and how much, is in
///     <see cref="MoodFx" />.
/// </summary>
internal static class MoodPaint
{
    /// <summary>
    ///     The sheet of <c>tools/effects/draw_moods.py</c>.
    /// </summary>
    public static Texture2D Sheet;

    private const int Px = 2, Cell = 16;

    // The pictures of the sheet, by column and row
    private static readonly Point[] Symbols = [new(0, 0), new(1, 0), new(2, 0), new(3, 0), new(4, 0), new(4, 1), new(5, 1)];
    private static readonly Point Chevron = new(5, 0), Zed = new(0, 1), Skull = new(1, 1), Sprout = new(2, 1), Frond = new(3, 1), Stone = new(0, 2), Shard = new(3, 2), Barb = new(4, 2), Pebble = new(5, 2);

    /// <summary>
    ///     The color of each stat: Attack, Defense, Special Attack, Special Defense, Speed, accuracy and evasion.
    /// </summary>
    public static readonly Color[] Stats = [new(255, 104, 74), new(255, 190, 84), new(214, 120, 255), new(92, 226, 178), new(104, 206, 255), new(255, 240, 120), new(214, 226, 250)];

    /// <summary>
    ///     What goes down is always blue, whichever stat it is.
    /// </summary>
    public static readonly Color Low = new(104, 134, 255);

    private static void Dot(SpriteBatch batch, float x, float y, int w, int h, Color color) => PowerPaint.Dot(batch, x, y, w, h, color);

    private static void Picture(SpriteBatch batch, Point which, Vector2 at, Color color, float zoom = Px, float turn = 0f, SpriteEffects flip = SpriteEffects.None)
        => batch.Draw(Sheet, new Vector2(MathF.Round(at.X), MathF.Round(at.Y)), new Rectangle(which.X * Cell, which.Y * Cell, Cell, Cell), color, turn, new Vector2(Cell / 2f), zoom, flip, 0f);

    // A line as thick as one of these pixels, or a few
    private static void Line(SpriteBatch batch, Vector2 at, float turn, float length, float thick, Color color)
        => batch.Draw(P.Sheets.Pixel, at, new Rectangle(0, 0, 1, 1), color, turn, new Vector2(0.5f), new Vector2(length, thick), SpriteEffects.None, 0f);

    private static float Loop(float value, float around) => value - MathF.Floor(value / around) * around;

    #region Stats

    /// <summary>
    ///     How long a change of stats is told (ticks).
    /// </summary>
    public const float ChangeLength = 58f;

    /// <summary>
    ///     A stat goes up or down: its symbol jumps out over the Pokémon with an arrow for each stage, and then goes into it
    ///     or falls to pieces.
    /// </summary>
    /// <param name="head">Right over its head.</param>
    /// <param name="stat">See <see cref="Stats" />.</param>
    /// <param name="by">How many stages.</param>
    /// <param name="place">Which one of all those that changed at once, and how many they are.</param>
    public static void Change(SpriteBatch batch, Vector2 head, Vector2 middle, int stat, int by, float age, int place, int of)
    {
        age -= place * 3f;
        if (age is < 0f or >= ChangeLength)
            return;
        var up = by > 0;
        var color = up ? Stats[stat] : P.Mix(Stats[stat], new Color(52, 50, 104), 0.3f);
        var spread = (of - 1) * 0.5f;
        var at = head + new Vector2((place - spread) * 34f, -20f);
        var size = P.OutBack(Math.Min(1f, age / 9f), 2.4f);
        var fade = 1f;
        var end = MathHelper.Clamp((age - 40f) / 16f, 0f, 1f);
        if (up)
        {
            // Into the Pokémon
            at = Vector2.Lerp(at, middle, end * end * end) - new Vector2(0f, 3f * MathF.Sin(age * 0.2f));
            size *= 1f - 0.7f * end * end;
            PowerPaint.Glow(batch, at, 30f * size, color, 0.55f * (1f - end));
        }
        else
        {
            // Shaken, and down it goes
            at += new Vector2(MathF.Sin(age * 1.7f) * 2.4f * MathHelper.Clamp(1f - (age - 8f) / 20f, 0f, 1f), end * end * 42f);
            fade = 1f - end;
        }

        Picture(batch, Symbols[stat], at, P.Mix(color, Color.White, up ? 0.35f + 0.4f * MathF.Max(0f, 1f - age / 12f) : 0.12f) * fade, Px * size);
        if (end > 0.5f && up)
            return;

        // One arrow per stage next to it, moving the way the stat goes
        var arrows = Math.Min(3, Math.Abs(by));
        for (var i = 0; i < arrows; i++)
        {
            var step = Loop(age * 0.05f + i / (float)arrows, 1f);
            var y = up ? 12f - step * 26f : -12f + step * 26f;
            Picture(batch, Chevron, at + new Vector2(17f, y), P.Mix(up ? color : Low, Color.White, up ? 0.5f : 0.2f) * (MathF.Sin(step * MathF.PI) * fade), size * 1.4f, 0f, up ? SpriteEffects.None : SpriteEffects.FlipVertically);
        }
    }

    /// <summary>
    ///     The power that climbs around a Pokémon as one of its stats goes up, or that leaves it as it goes down.
    /// </summary>
    public static void Surge(SpriteBatch batch, Vector2 feet, float radius, float tall, Color color, bool up, float age, int seed, bool front)
    {
        const float length = 46f;
        if (age is < 0f or >= length)
            return;
        var t = age / length;
        // A ring on the ground: opens as it goes up, shuts as it goes down
        var r = radius * (up ? 0.5f + 1.1f * P.OutCubic(t) : 1.6f - 1.1f * P.OutCubic(t));
        for (var i = 0; i < 44; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 44f);
            if (sin > 0f == front)
                Dot(batch, feet.X + cos * r, feet.Y + sin * r * 0.27f, i % 3 == 0 ? 2 : 1, 1, P.Additive(color, (1f - t) * 0.9f));
        }

        for (var i = 0; i < 22; i++)
        {
            if (P.Hash(seed + i) < 0.5f == front)
                continue;
            var own = (age - P.Hash(seed * 3 + i) * 18f) / 26f;
            if (own is <= 0f or >= 1f)
                continue;
            var a = P.Hash(seed * 7 + i) * MathHelper.TwoPi;
            var way = up ? own : 1f - own;
            var high = (int)(3f + P.Hash(i + seed) * 9f);
            Dot(batch, feet.X + MathF.Cos(a) * radius * (1.05f - 0.2f * way), feet.Y - way * (tall + 26f) - high, 1, high, P.Additive(P.Mix(color, Color.White, i % 3 * 0.3f), MathF.Sin(own * MathF.PI)));
        }

        if (!front && up)
            PowerPaint.Glow(batch, feet - new Vector2(0f, tall * 0.45f), radius * 1.9f, color, 0.4f * MathF.Sin(t * MathF.PI));
    }

    /// <summary>
    ///     The stats that aren't as usual, going around it for as long as they are so: arrows in the color of each one, more
    ///     of them the more it changed.
    /// </summary>
    /// <param name="shown">How much each one is seen, 0 to 1.</param>
    public static void Belt(SpriteBatch batch, Vector2 feet, float radius, ReadOnlySpan<int> stages, ReadOnlySpan<float> shown, float time, bool front)
    {
        var all = 0;
        foreach (var one in shown)
            all += one > 0f ? 1 : 0;
        var next = 0;
        for (var stat = 0; stat < shown.Length; stat++)
        {
            if (shown[stat] <= 0f)
                continue;
            var (sin, cos) = MathF.SinCos(time * 0.85f + MathHelper.TwoPi * next++ / all);
            if (sin > 0f != front)
                continue;
            var up = stages[stat] > 0;
            var many = 1 + Math.Min(2, (Math.Abs(stages[stat]) - 1) / 2);
            var near = 0.72f + 0.28f * sin;
            var color = up ? P.Mix(Stats[stat], Color.White, 0.25f) : P.Mix(Stats[stat], Low, 0.7f);
            var at = feet + new Vector2(cos * (radius * 1.12f + 6f), sin * (radius * 0.3f + 2f) - 12f + (up ? -2f : 3f) * MathF.Sin(time * 3f + stat));
            PowerPaint.Glow(batch, at, 11f, color, 0.35f * shown[stat] * near);
            for (var i = 0; i < many; i++)
                Picture(batch, Chevron, at + new Vector2(0f, (i - (many - 1) * 0.5f) * 5f), color * (shown[stat] * near), 1f, 0f, up ? SpriteEffects.None : SpriteEffects.FlipVertically);
        }
    }

    #endregion

    #region Conditions

    private static readonly Vector2[] Ice =
    [
        new(-0.74f, 0f), new(-1f, -0.3f), new(-0.86f, -0.78f), new(-0.42f, -0.94f), new(-0.12f, -1.06f), new(0.34f, -0.97f), new(0.8f, -0.86f), new(1f, -0.44f), new(0.88f, -0.1f), new(0.66f, 0f)
    ];

    private static readonly Vector2[] Shape = new Vector2[10], Facet = new Vector2[4];

    /// <summary>
    ///     A block of ice around it.
    /// </summary>
    /// <param name="shown">How much of it there is, 0 to 1.</param>
    public static void Block(SpriteBatch batch, Vector2 feet, float radius, float tall, float shown, float time)
    {
        if (shown <= 0f)
            return;
        var grown = P.OutBack(shown, 1.4f);
        float w = (radius * 0.95f + 8f) * (0.7f + 0.3f * grown), h = (tall + 16f) * grown;
        for (var i = 0; i < Ice.Length; i++)
            Shape[i] = new Vector2(Ice[i].X * w, Ice[i].Y * h);
        Color deep = new(96, 176, 255), pale = new(196, 240, 255);
        PowerPaint.Glow(batch, feet - new Vector2(0f, h * 0.45f), w * 1.8f, deep, 0.35f * shown);
        PowerPaint.Fill(batch, Shape, feet, 1f, P.Mix(deep, pale, 0.45f) * (0.42f * shown));

        // Its faces: one lit, one dark
        Side(0, 1, 2, new Vector2(-0.4f * w, -0.42f * h), P.Additive(pale, 0.22f * shown));
        Side(2, 3, 4, new Vector2(-0.1f * w, -0.62f * h), P.Additive(Color.White, 0.2f * shown));
        Side(6, 7, 8, new Vector2(0.44f * w, -0.36f * h), deep * (0.3f * shown));

        // Edges, and a gleam that crosses it now and then
        for (var i = 0; i < Shape.Length; i++)
            Edge(batch, feet + Shape[i], feet + Shape[(i + 1) % Shape.Length], P.Mix(pale, Color.White, 0.5f) * (0.9f * shown));
        Edge(batch, feet + Shape[2], feet + new Vector2(-0.4f * w, -0.42f * h), P.Additive(pale, 0.5f * shown));
        Edge(batch, feet + new Vector2(-0.4f * w, -0.42f * h), feet + Shape[0], P.Additive(pale, 0.35f * shown));
        Edge(batch, feet + Shape[6], feet + new Vector2(0.44f * w, -0.36f * h), P.Additive(pale, 0.4f * shown));
        var gleam = Loop(time * 0.42f, 1.6f) - 0.3f;
        for (var y = 0f; y < h; y += Px)
        {
            var x = MathHelper.Lerp(-w, w, gleam) + (y - h * 0.5f) * 0.35f;
            if (MathF.Abs(x) < w * 0.78f)
                Dot(batch, feet.X + x, feet.Y - y, 3, 1, P.Additive(Color.White, 0.34f * shown));
        }

        for (var i = 0; i < 4; i++)
            Picture(batch, Shard, feet + new Vector2((i - 1.5f) * w * 0.52f, -3f), P.Mix(pale, deep, i % 2 * 0.4f) * shown, Px * grown * (0.55f + 0.2f * P.Hash(i + 5)), (i - 1.5f) * 0.28f);

        void Side(int a, int b, int c, Vector2 inside, Color color)
        {
            (Facet[0], Facet[1], Facet[2], Facet[3]) = (Shape[a], Shape[b], Shape[c], inside);
            PowerPaint.Fill(batch, Facet, feet, 1f, color);
        }
    }

    private static void Edge(SpriteBatch batch, Vector2 from, Vector2 to, Color color)
    {
        var line = to - from;
        Line(batch, from + line * 0.5f, MathF.Atan2(line.Y, line.X), line.Length() + 1f, Px, color);
    }

    /// <summary>
    ///     Asleep: big letters that sway up from it, and the bubble of its breath.
    /// </summary>
    /// <param name="nose">Where it breathes, and which way it looks.</param>
    public static void Dreams(SpriteBatch batch, Vector2 head, Vector2 nose, int way, float shown, float time)
    {
        if (shown <= 0f)
            return;
        for (var i = 0; i < 3; i++)
        {
            var t = Loop(time * 0.34f + i / 3f, 1f);
            var at = head + new Vector2(way * (8f + t * 30f) + MathF.Sin(t * 7f) * 5f, -6f - t * 46f);
            Picture(batch, Zed, at, P.Mix(new Color(150, 146, 255), new Color(236, 232, 255), t) * (MathF.Sin(t * MathF.PI) * shown), 0.7f + t * 1.5f, MathF.Sin(t * 6f) * 0.2f);
        }

        var r = 3f + 5f * (0.5f + 0.5f * MathF.Sin(time * 2.2f));
        for (var i = 0; i < 18; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 18f);
            Dot(batch, nose.X + way * (r + 2f) + cos * r, nose.Y + sin * r, 1, 1, new Color(196, 226, 255) * (0.75f * shown));
        }

        Dot(batch, nose.X + way * (r + 2f) - r * 0.4f, nose.Y - r * 0.5f, 1, 1, Color.White * shown);
    }

    /// <summary>
    ///     Poisoned: a skull that comes and goes over it. A worse poison shows it longer, and darker.
    /// </summary>
    public static void Venom(SpriteBatch batch, Vector2 head, bool bad, float shown, float time)
    {
        var t = Loop(time * (bad ? 0.55f : 0.36f), 1f) * (bad ? 1.5f : 2.2f);
        if (shown <= 0f || t >= 1f)
            return;
        var color = bad ? new Color(196, 84, 255) : new Color(222, 150, 255);
        Picture(batch, Skull, head - new Vector2(0f, 14f + t * 16f), P.Mix(color, Color.White, 0.2f) * (MathF.Sin(t * MathF.PI) * 0.9f * shown), Px * (0.7f + 0.2f * t), MathF.Sin(time * 5f) * 0.08f);
    }

    /// <summary>
    ///     Confused: stars and a spiral turning over its head.
    /// </summary>
    public static void Daze(SpriteBatch batch, Vector2 head, float radius, float shown, float time, bool front)
    {
        if (shown <= 0f)
            return;
        var wide = Math.Clamp(radius * 0.62f, 14f, 26f);
        for (var i = 0; i < 40; i++)
        {
            var t = i / 40f;
            var (sin, cos) = MathF.SinCos(t * 12.5f + time * 5f);
            if (sin > 0f == front)
                Dot(batch, head.X + cos * wide * t, head.Y - 8f + sin * wide * t * 0.36f, 1, 1, P.Additive(P.Mix(new Color(255, 214, 90), new Color(255, 130, 190), t), 0.8f * shown * (0.35f + 0.65f * t)));
        }

        for (var i = 0; i < 3; i++)
        {
            var (sin, cos) = MathF.SinCos(time * 3.6f + MathHelper.TwoPi * i / 3f);
            if (sin > 0f != front)
                continue;
            var at = head + new Vector2(cos * (wide + 6f), sin * 7f - 8f);
            batch.Draw(Motes.Sheet, new Vector2(MathF.Round(at.X), MathF.Round(at.Y)), new Rectangle((2 + (int)(time * 8f + i) % 2) * Cell, 0, Cell, Cell), P.Mix(new Color(255, 214, 80), Color.White, 0.3f) * shown, 0f, new Vector2(Cell / 2f), Px, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    ///     It's focused: a sight that turns on the ground under it, and its eyes shine now and then.
    /// </summary>
    public static void Focus(SpriteBatch batch, Vector2 feet, float radius, float tall, int way, float shown, float time, bool front)
    {
        if (shown <= 0f)
            return;
        var gold = new Color(255, 206, 92);
        var wide = radius * 1.2f + 6f + (1f - shown) * 40f;
        var beat = 0.5f + 0.16f * MathF.Sin(time * 3.2f);
        var steps = (int)(wide * 1.7f);
        for (var i = 0; i < steps; i++)
        {
            var a = MathHelper.TwoPi * i / steps;
            if (MathF.Abs(MathF.Sin(a * 2f)) < 0.3f)
                continue;
            var (sin, cos) = MathF.SinCos(a + time * 0.55f);
            if (sin > 0f == front)
                Dot(batch, feet.X + cos * wide, feet.Y + sin * wide * 0.27f, 2, 1, P.Additive(gold, beat * shown));
        }

        for (var arm = 0; arm < 4; arm++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.PiOver2 * arm + time * 0.55f);
            if (sin > 0f != front)
                continue;
            for (var d = wide * 0.84f; d < wide * 1.2f; d += Px)
                Dot(batch, feet.X + cos * d, feet.Y + sin * d * 0.27f, 2, 1, P.Additive(P.Mix(gold, Color.White, 0.4f), (beat + 0.2f) * shown));
        }

        var shine = (time * 0.38f + feet.X * 0.013f) % 1f * 2.63f;
        if (front && shine < 0.3f)
            PowerPaint.Gleam(batch, PowerPaint.EyesOf(feet, radius, tall, way), 22f, MathF.Sin(shine / 0.3f * MathF.PI) * shown, gold);
    }

    /// <summary>
    ///     Leech Seed: vines that climb around it from the ground.
    /// </summary>
    public static void Vines(SpriteBatch batch, Vector2 feet, float radius, float tall, float shown, float time, bool front)
    {
        if (shown <= 0f)
            return;
        Color dark = new(44, 120, 52), light = new(134, 214, 84);
        for (var vine = 0; vine < 3; vine++)
        {
            var steps = (int)(tall * (0.62f + 0.14f * vine) / Px * shown);
            for (var i = 0; i < steps; i++)
            {
                var high = i * Px;
                var a = high * 0.13f + vine * 2.1f + MathF.Sin(time * 1.4f + vine) * 0.12f;
                var (sin, cos) = MathF.SinCos(a);
                if (sin > 0f != front)
                    continue;
                var x = feet.X + cos * radius * (0.78f - high / tall * 0.2f);
                Dot(batch, x, feet.Y - high, 2, 1, P.Mix(dark, light, 0.5f + 0.5f * sin));
                if (i % 9 == 4)
                    Picture(batch, Frond, new Vector2(x + MathF.Sign(cos) * 6f, feet.Y - high), P.Mix(light, dark, 0.2f), 1.3f, MathF.Sign(cos) * -0.4f, cos < 0f ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
            }

            if (front)
                Picture(batch, Sprout, feet + new Vector2((vine - 1) * radius * 0.72f, -8f * shown), P.Mix(light, Color.White, 0.15f), 1.5f * P.OutBack(shown, 2f), MathF.Sin(time * 2f + vine) * 0.1f);
        }
    }

    #endregion

    #region One side

    /// <summary>
    ///     A pane of light in front of a Pokémon, seen at an angle.
    /// </summary>
    /// <param name="foot">The foot of its middle.</param>
    /// <param name="way">Which way it faces.</param>
    /// <param name="bricks">Drawn like bricks (against blows), or like scales (against everything else).</param>
    /// <param name="struck">How much it's lit by a blow, 0 to 1.</param>
    public static void Wall(SpriteBatch batch, Vector2 foot, int way, float tall, Color color, bool bricks, float shown, float struck, float time)
    {
        if (shown <= 0f)
            return;
        const int columns = 13;
        const float deep = 20f, cell = 14f;
        var grown = P.OutCubic(Math.Min(1f, shown * 1.15f));
        var pale = P.Mix(color, Color.White, 0.6f);
        PowerPaint.Glow(batch, foot - new Vector2(0f, tall * 0.5f), tall * 0.75f, color, 0.2f * shown + 0.5f * struck);
        var gleam = Loop(time * 0.45f, 1.9f) - 0.35f;
        for (var i = 0; i <= columns; i++)
        {
            // The end nearer to the eye is lower, and taller
            var t = i / (float)columns;
            var x = foot.X + way * (i - columns * 0.5f) * Px;
            var high = tall * (0.86f + 0.14f * t) * grown;
            var low = foot.Y + (t - 0.5f) * deep;
            var top = low - high;
            var side = i is 0 or columns;
            var lit = 0.5f * struck * (0.5f + 0.5f * P.Hash((int)(time * 30f) + i));
            Block(batch, x, top, Px, high, color * ((side ? 0.55f : 0.24f) * shown));
            Block(batch, x, top, Px, high, P.Additive(side ? pale : color, (side ? 0.5f : 0.12f) * shown + lit));
            Block(batch, x, top - Px, Px, Px * 2f, P.Additive(pale, 0.95f * shown));
            Block(batch, x, low - Px, Px, Px, P.Additive(pale, 0.8f * shown));
            if (side)
                continue;
            var line = P.Additive(pale, (0.4f + 0.5f * struck) * shown);
            for (var k = 0; k * cell < high; k++)
            {
                var y = top + k * cell;
                if (bricks)
                {
                    Inside(x, y, Px, line);
                    if ((i + k % 2 * 3) % 6 == 0)
                        Inside(x, y, cell, line);
                    continue;
                }

                var turn = Loop(i / 6f, 1f) * cell;
                Inside(x, y + turn, Px * 1.5f, line);
                Inside(x, y + cell - turn, Px * 1.5f, line);
            }

            // Light runs up it now and then
            Inside(x, low - high * gleam - t * 26f, 22f, P.Additive(Color.White, 0.34f * shown));

            void Inside(float at, float from, float length, Color light)
            {
                var to = Math.Min(from + length, low);
                from = Math.Max(from, top);
                if (to > from)
                    Block(batch, at, from, Px, to - from, light);
            }
        }
    }

    /// <summary>
    ///     A dome that keeps conditions away.
    /// </summary>
    public static void Dome(SpriteBatch batch, Vector2 feet, float wide, float tall, Color color, float shown, float time, bool front)
    {
        if (shown <= 0f)
            return;
        var grown = P.OutBack(shown, 1.2f);
        (wide, tall) = (wide * grown, tall * grown);
        if (!front)
            PowerPaint.Glow(batch, feet - new Vector2(0f, tall * 0.4f), wide * 1.25f, color, 0.26f * shown);
        // Its ribs turn: those behind first
        for (var rib = 0; rib < 6; rib++)
        {
            var (sin, cos) = MathF.SinCos(time * 0.7f + MathHelper.TwoPi * rib / 6f);
            if (sin > 0f != front)
                continue;
            for (var i = 0; i < 26; i++)
            {
                var (up, along) = MathF.SinCos(i / 26f * MathHelper.PiOver2);
                Dot(batch, feet.X + cos * along * wide, feet.Y - up * tall + sin * along * wide * 0.2f, 1, 2, P.Additive(color, shown * (0.3f + 0.4f * Math.Abs(sin))));
            }
        }

        for (var level = 0; level < 3; level++)
        {
            var (up, along) = MathF.SinCos(level * 0.5f);
            for (var i = 0; i < 46; i++)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 46f + time * 0.7f);
                if (sin > 0f == front && i % 4 != 3)
                    Dot(batch, feet.X + cos * along * wide, feet.Y - up * tall + sin * along * wide * 0.2f, 1, 1, P.Additive(P.Mix(color, Color.White, 0.4f), shown * 0.55f));
            }
        }
    }

    /// <summary>
    ///     The wind at the back of a side.
    /// </summary>
    public static void Wind(SpriteBatch batch, Vector2 feet, int way, float tall, float shown, float time, bool front)
    {
        if (shown <= 0f)
            return;
        const float far = 190f;
        for (var i = 0; i < 16; i++)
        {
            if (i % 2 == 0 != front)
                continue;
            var t = Loop(time * (0.9f + 0.5f * P.Hash(i)) + P.Hash(i + 30), 1f);
            var x = feet.X + way * (t * far * 2f - far * 1.2f);
            // Over the Pokémon the wind goes up a little
            var y = feet.Y - 6f - P.Hash(i + 60) * (tall + 34f) - 10f * MathF.Sin(t * MathF.PI);
            Line(batch, new Vector2(x, y), -way * 0.12f * MathF.Cos(t * MathF.PI), 26f + 46f * P.Hash(i + 90), Px, P.Additive(new Color(206, 240, 255), shown * 0.6f * MathF.Sin(t * MathF.PI)));
        }

        // A curl now and then
        for (var i = 0; i < 2 && front; i++)
        {
            var t = Loop(time * 0.5f + i * 0.5f, 1f);
            var middle = new Vector2(feet.X + way * (t * 130f - 90f), feet.Y - tall * (0.4f + 0.5f * i));
            for (var k = 0; k < 24; k++)
            {
                var (sin, cos) = MathF.SinCos(k * 0.26f * way + t * 8f * way);
                Dot(batch, middle.X + cos * (3f + k * 0.42f), middle.Y + sin * (3f + k * 0.42f) * 0.8f, 1, 1, P.Additive(new Color(226, 248, 255), shown * MathF.Sin(t * MathF.PI) * k / 24f));
            }
        }
    }

    /// <summary>
    ///     Stealth Rock: stones that float around, waiting.
    /// </summary>
    /// <param name="from">Where they come from.</param>
    public static void Stones(SpriteBatch batch, Vector2 feet, Vector2 from, float radius, float tall, float shown, float time, bool front)
    {
        for (var i = 0; i < 6; i++)
        {
            if (i % 2 == 0 != front)
                continue;
            var t = MathHelper.Clamp(shown * 1.8f - i * 0.14f, 0f, 1f);
            if (t <= 0f)
                continue;
            var side = i < 3 ? -1f : 1f;
            // Around it: one low, a big one farther away, and one over it
            var at = feet + new Vector2(side * (i % 3) switch { 0 => radius * 1.1f + 12f, 1 => radius * 1.2f + 34f, _ => radius * 0.8f + 16f },
                (i % 3) switch { 0 => -8f, 1 => -tall * 0.55f - 6f, _ => -tall - 22f } + 4f * MathF.Sin(time * 1.6f + i * 1.9f));
            var u = P.OutCubic(t);
            var now = Vector2.Lerp(from, at, u) - new Vector2(0f, 90f * MathF.Sin(u * MathF.PI));
            var spin = MathF.Sin(time * 0.9f + i) * 0.18f + (1f - u) * 7f;
            Dot(batch, now.X - 7f, feet.Y, 7, 1, Color.Black * (0.3f * u));
            Picture(batch, i % 3 == 1 ? Stone with { X = i / 3 } : Pebble, now, P.Mix(new Color(214, 188, 150), Color.White, 0.12f + 0.12f * MathF.Sin(time * 2f + i)), Px, spin, side > 0f ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
        }
    }

    /// <summary>
    ///     Spikes left on the ground.
    /// </summary>
    public static void Barbs(SpriteBatch batch, Vector2 feet, Vector2 from, int way, float radius, Color color, int skip, float shown, float time)
    {
        for (var i = 0; i < 5; i++)
        {
            var t = MathHelper.Clamp(shown * 1.9f - i * 0.17f, 0f, 1f);
            if (t <= 0f)
                continue;
            var at = feet + new Vector2(way * ((radius + 14f) * (-1f + 0.5f * i) + skip * 11f), 2f + (i + skip) % 2 * 6f);
            var u = P.OutCubic(t);
            var now = Vector2.Lerp(from, at, u) - new Vector2(0f, 74f * MathF.Sin(u * MathF.PI));
            Picture(batch, Barb, now, color, Px, (1f - u) * 9f);
            // One of them shines
            if (u >= 1f && (int)Loop(time * 1.3f, 8f) == i)
                Dot(batch, now.X - 1f, now.Y - 10f, 1, 3, P.Additive(Color.White, 0.9f));
        }
    }

    /// <summary>
    ///     A web on the ground under it.
    /// </summary>
    public static void Web(SpriteBatch batch, Vector2 feet, float radius, float shown, float time)
    {
        if (shown <= 0f)
            return;
        var wide = (radius * 1.35f + 10f) * P.OutBack(shown, 1.3f);
        var color = new Color(236, 236, 252) * (0.85f * shown);
        for (var i = 0; i < 9; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 9f + 0.2f);
            Edge(batch, feet, feet + new Vector2(cos * wide, sin * wide * 0.3f), color * 0.8f);
            for (var ring = 1; ring <= 3; ring++)
            {
                var (sin2, cos2) = MathF.SinCos(MathHelper.TwoPi * (i + 1) / 9f + 0.2f);
                var r = wide * ring / 3.2f;
                // Its threads hang between the spokes
                Vector2 a = new(cos * r, sin * r * 0.3f), b = new(cos2 * r, sin2 * r * 0.3f), middle = (a + b) * 0.44f;
                Edge(batch, feet + a, feet + middle, color);
                Edge(batch, feet + middle, feet + b, color);
            }

            if ((int)Loop(time * 2f, 9f) == i)
                Dot(batch, feet.X + cos * wide * 0.62f, feet.Y + sin * wide * 0.19f, 1, 1, Color.White * shown);
        }
    }

    #endregion

    #region The whole place

    private static readonly Rectangle One = new(0, 0, 1, 1);

    /// <summary>
    ///     How far down from the feet the ground goes before it's seen from its side. Whoever paints says it, since the court of
    ///     a battle is a lot deeper than the land.
    /// </summary>
    public static float Near = Lip;

    public const float Lip = 12f;

    private static void Block(SpriteBatch batch, float x, float y, float w, float h, Color color)
        => batch.Draw(P.Sheets.Pixel, new Rectangle((int)MathF.Round(x), (int)MathF.Round(y), (int)MathF.Ceiling(w), (int)MathF.Ceiling(h)), One, color);

    // The air takes a color, and the earth under those who fight a little of it
    private static void Tint(SpriteBatch batch, Rectangle view, float floor, Color color, float under = 0.4f)
    {
        var line = Math.Clamp(floor + Near, view.Top, view.Bottom);
        Block(batch, view.X, view.Y, view.Width, line - view.Y, color);
        Block(batch, view.X, line, view.Width, view.Bottom - line, color * under);
    }

    // A thin spark, all corners
    public static void Spark(SpriteBatch batch, Vector2 from, Vector2 to, int seed, Color color, float strength)
    {
        var line = to - from;
        var length = line.Length();
        if (length < 4f || strength <= 0f)
            return;
        var side = new Vector2(-line.Y, line.X) / length;
        var steps = Math.Clamp((int)(length / 9f), 3, 14);
        var last = from;
        for (var i = 1; i <= steps; i++)
        {
            var next = from + line * (i / (float)steps) + (i == steps ? Vector2.Zero : side * ((P.Hash(seed * 31 + i * 7) - 0.5f) * 15f));
            var step = next - last;
            var (middle, turn, far) = (last + step * 0.5f, MathF.Atan2(step.Y, step.X), step.Length() + 1f);
            Line(batch, middle, turn, far, Px * 3f, P.Additive(color, 0.34f * strength));
            Line(batch, middle, turn, far, Px, P.Additive(P.Mix(color, Color.White, 0.65f), strength));
            last = next;
        }
    }

    /// <summary>
    ///     Rain, over everything in sight.
    /// </summary>
    /// <param name="view">What the screen shows, in the world.</param>
    /// <param name="floor">How high the ground is.</param>
    /// <param name="heavy">1 for the usual, 2 for a downpour.</param>
    public static void Rain(SpriteBatch batch, Rectangle view, float floor, float shown, float heavy, float time, bool front)
    {
        if (!front)
            Tint(batch, view, floor, new Color(12, 26, 62) * (0.34f * shown));
        var many = (int)((front ? 60 : 190) * heavy * shown);
        var fast = front ? 1500f : 1050f;
        const float lean = 0.24f;
        var tall = floor - view.Y + 120f;
        for (var i = 0; i < many; i++)
        {
            var seed = front ? i + 700 : i;
            var y = Loop(P.Hash(seed * 3) * tall + time * fast * (0.85f + 0.3f * P.Hash(seed)), tall);
            var x = view.X + Loop(P.Hash(seed * 7 + 1) * (view.Width + 260f) - y * lean, view.Width + 260f) - 130f;
            // Each one has its own place to fall on
            if (view.Y - 100f + y > floor + MathHelper.Lerp(-Lip, Near, P.Hash(seed + 5)))
                continue;
            Line(batch, new Vector2(x, view.Y - 100f + y), MathHelper.PiOver2 + lean, front ? 30f : 18f, Px, P.Additive(new Color(150, 196, 255), (front ? 0.36f : 0.5f) * shown));
        }

        if (!front)
            return;
        // Each drop leaves a ring where it falls
        for (var i = 0; i < 34 * heavy; i++)
        {
            var turn = time * 2.6f + P.Hash(i + 200);
            var t = Loop(turn, 1f);
            var x = view.X + P.Hash(i * 13 + (int)MathF.Floor(turn) * 31) * view.Width;
            var r = 2f + 9f * t;
            var y = floor - 4f + (Near + 2f) * P.Hash(i * 5 + (int)MathF.Floor(turn) * 7);
            var color = P.Additive(new Color(170, 212, 255), (1f - t) * 0.7f * shown);
            Dot(batch, x - r, y, 1, 1, color);
            Dot(batch, x + r, y, 1, 1, color);
            Dot(batch, x - r * 0.6f, y - 2f, (int)(r * 0.6f), 1, color);
            if (t < 0.4f)
                Dot(batch, x, y - 4f - 16f * t, 1, 2, color);
        }
    }

    /// <summary>
    ///     A harsh sun: warm light from above, in rays.
    /// </summary>
    public static void Sun(SpriteBatch batch, Rectangle view, float floor, float shown, float time, bool front)
    {
        if (front)
        {
            // Dust in the light
            for (var i = 0; i < 44; i++)
            {
                var t = Loop(time * (0.1f + 0.07f * P.Hash(i)) + P.Hash(i + 9), 1f);
                var x = view.X + Loop(P.Hash(i * 3 + 2) * view.Width + 40f * MathF.Sin(time * 0.7f + i), view.Width);
                var y = MathHelper.Lerp(view.Y, floor - 20f, P.Hash(i * 5 + 4)) + t * 30f;
                Dot(batch, x, y, i % 4 == 0 ? 2 : 1, i % 4 == 0 ? 2 : 1, P.Additive(new Color(255, 226, 140), MathF.Sin(t * MathF.PI) * 0.8f * shown));
            }

            return;
        }

        Tint(batch, view, floor, new Color(126, 74, 20) * (0.2f * shown), 0.6f);
        Tint(batch, view, floor, P.Additive(new Color(255, 164, 60), 0.1f * shown));
        var sun = new Vector2(view.X + view.Width * 0.7f, view.Y + 30f);
        PowerPaint.Glow(batch, sun, view.Height * 0.72f, new Color(255, 196, 96), 0.55f * shown);
        PowerPaint.Glow(batch, sun, view.Height * 0.24f, new Color(255, 244, 206), 0.95f * shown);
        var down = Math.Max(40f, floor - sun.Y);
        for (var i = 0; i < 9; i++)
        {
            // They open as they come down, breathe, and leave a pool of light where they fall
            var a = 0.5f + i * 0.27f + 0.05f * MathF.Sin(time * 0.6f + i * 2f);
            var slope = MathF.Cos(a) / MathF.Sin(a);
            var grow = 0.03f + 0.06f * P.Hash(i + 3);
            var bright = (0.1f + 0.06f * MathF.Sin(time * 1.3f + i * 1.7f)) * shown;
            for (var y = 22f; y < down; y += 4f)
            {
                var wide = 3f + y * grow;
                Block(batch, sun.X + y * slope - wide, sun.Y + y, wide * 2f, 4f, P.Additive(new Color(255, 210, 116), bright * (1f - 0.62f * y / down)));
            }

            PowerPaint.Glow(batch, new Vector2(sun.X + down * slope, floor + 2f), down * grow * 1.9f + 16f, new Color(255, 214, 120), bright * 2.6f, 0.16f);
        }
    }

    /// <summary>
    ///     A sandstorm.
    /// </summary>
    public static void Sand(SpriteBatch batch, Rectangle view, float floor, float shown, float time, bool front)
    {
        Color sand = new(226, 184, 112), dark = new(150, 104, 58);
        if (!front)
            Tint(batch, view, floor, dark * (0.27f * shown));
        else
            Tint(batch, view, floor, sand * (0.06f * shown), 0f);
        var many = (int)((front ? 70 : 150) * shown);
        for (var i = 0; i < many; i++)
        {
            var seed = front ? i + 500 : i;
            var fast = 460f + 620f * P.Hash(seed);
            var x = view.X + Loop(P.Hash(seed * 3) * (view.Width + 200f) + time * fast, view.Width + 200f) - 100f;
            // More of it the lower it blows
            var high = 1f - MathF.Pow(P.Hash(seed * 5 + 1), 1.5f);
            var y = MathHelper.Lerp(view.Y, floor + Near, high) + 14f * MathF.Sin(time * 2f + seed);
            if (y > floor + Near)
                continue;
            Line(batch, new Vector2(x, y), 0.05f * MathF.Sin(time * 2f + seed), 8f + 34f * P.Hash(seed + 40), P.Hash(seed + 80) < 0.2f ? Px * 2 : Px, P.Mix(sand, Color.White, 0.2f * P.Hash(seed + 7)) * ((front ? 0.42f : 0.62f) * shown));
        }

        // Clouds of it rolling by
        for (var i = 0; i < (front ? 4 : 8); i++)
        {
            var x = view.X + Loop(P.Hash(i + (front ? 70 : 20)) * (view.Width + 600f) + time * (150f + 50f * i), view.Width + 600f) - 300f;
            Cloud(batch, new Vector2(x, floor - 18f - 60f * P.Hash(i + 11)), 200f, P.Mix(dark, sand, 0.35f), (front ? 0.2f : 0.42f) * shown, 0.42f);
        }
    }

    // Something soft that hides what's behind it, where a glow would light it up
    private static void Cloud(SpriteBatch batch, Vector2 at, float radius, Color color, float strength, float flat) => PowerPaint.Glow(batch, at, radius, color, strength, flat, true);

    /// <summary>
    ///     Snow, and what it leaves on the ground. With hail, stones of ice too.
    /// </summary>
    public static void Snow(SpriteBatch batch, Rectangle view, float floor, float far, float shown, bool hail, float time, bool front)
    {
        if (!front)
        {
            Tint(batch, view, floor, new Color(60, 92, 150) * (0.24f * shown));
            White(batch, view, floor, far, shown);
        }

        var many = (int)((front ? 40 : 130) * shown);
        var tall = floor - view.Y + 60f;
        for (var i = 0; i < many; i++)
        {
            var seed = front ? i + 300 : i;
            var fast = (hail ? 90f : 52f) + 60f * P.Hash(seed);
            var y = view.Y - 30f + Loop(P.Hash(seed * 3) * tall + time * fast, tall);
            var x = view.X + Loop(P.Hash(seed * 7) * view.Width + time * 26f + 18f * MathF.Sin(time * 1.3f + seed), view.Width);
            if (y > floor + (front ? Near : 0f))
                continue;
            var color = Color.White * ((front ? 0.9f : 0.7f) * shown);
            switch (P.Hash(seed + 60))
            {
                case > 0.74f:
                    batch.Draw(Motes.Sheet, new Vector2(MathF.Round(x), MathF.Round(y)), new Rectangle(seed % 4 * Cell, (int)Look.Flake * Cell, Cell, Cell), color, 0f, new Vector2(Cell / 2f), 1f, SpriteEffects.None, 0f);
                    break;
                case > 0.4f when front:
                    // The nearest ones are round
                    Dot(batch, x - Px, y, 3, 1, color);
                    Dot(batch, x, y - Px, 1, 3, color);
                    break;
                case > 0.4f:
                    Dot(batch, x, y, 2, 2, color);
                    break;
                default:
                    Dot(batch, x, y, 1, 1, color);
                    break;
            }
        }

        if (!hail || !front)
            return;
        for (var i = 0; i < 40; i++)
        {
            var turn = time * 1.5f + P.Hash(i + 17);
            var t = Loop(turn, 1f);
            var x = view.X + P.Hash(i * 11 + (int)MathF.Floor(turn) * 17) * view.Width;
            // Down in a blink, and a hop on the ground
            var y = t < 0.6f ? MathHelper.Lerp(view.Y - 20f, floor, t / 0.6f) : floor - 26f * MathF.Sin((t - 0.6f) / 0.4f * MathF.PI) * P.Hash(i + 5);
            if (t < 0.6f)
                Line(batch, new Vector2(x, y - 12f), MathHelper.PiOver2 + 0.1f, 18f, Px, P.Additive(new Color(190, 230, 255), 0.5f * shown));
            Dot(batch, x, y - 3f, 2, 2, P.Mix(new Color(170, 220, 255), Color.White, 0.5f) * (shown * Math.Min(1f, (1f - t) * 6f)));
        }
    }

    // The ground turns white from the middle outwards: whole where it's far, and in patches where it's near
    private static void White(SpriteBatch batch, Rectangle view, float floor, float far, float shown)
    {
        var half = view.Width * 0.5f * P.OutCubic(shown);
        var rows = (int)((Near - far) / Px) + 1;
        var top = MathF.Floor((floor + far) / Px) * Px;
        for (var row = -1; row < rows; row++)
        {
            var t = Math.Max(0, row) / (float)rows;
            var color = P.Mix(new Color(246, 250, 255), new Color(170, 200, 238), t) * (shown * (0.94f - 0.3f * t));
            // The first one isn't even: snow piles up
            var full = row < 0 ? 0.55f : 1f - 0.72f * t * t;
            for (var x = -half; x < half;)
            {
                var seed = (int)MathF.Floor((view.Center.X + x) / 6f) * 7 + row * 131;
                var run = (row < 0 ? 5f : 9f) + (row < 0 ? 9f : 26f) * P.Hash(seed);
                if (P.Hash(seed + 3) < full)
                    Dot(batch, view.Center.X + x, top + row * Px, (int)(run / Px), 1, color);
                x += run;
            }
        }
    }

    // The floor itself takes a color, and lets go of it little by little at both ends
    private static void Band(SpriteBatch batch, Vector2 middle, float far, float reach, Color color, float strength)
    {
        var rows = (int)((Near - far) / Px);
        for (var row = 0; row < rows; row++)
        {
            for (var part = 0; part < 4; part++)
            {
                var wide = reach * (1f - 0.13f * part) - 24f * P.Hash(row * 7 + part);
                if (wide > 0f)
                    Block(batch, middle.X - wide, middle.Y + far + row * Px, wide * 2f, Px, color * (strength * 0.32f));
            }
        }
    }

    /// <summary>
    ///     The ground of the arena, turned into something else.
    /// </summary>
    /// <param name="middle">The middle of it, on the floor.</param>
    /// <param name="far">Where the ground starts, up from there.</param>
    /// <param name="half">How far it goes to each side.</param>
    /// <param name="kind">See <see cref="MoodFx.Ground" />.</param>
    public static void Ground(SpriteBatch batch, Vector2 middle, float far, float half, MoodFx.Ground kind, float shown, float time, bool front)
    {
        // It spreads from between those who fight
        var reach = half * P.OutCubic(shown);
        var deep = Near - far;
        switch (kind)
        {
            case MoodFx.Ground.Electric:
            {
                Color light = new(255, 222, 60), cold = new(140, 214, 255);
                if (!front)
                {
                    Band(batch, middle, far, reach, new Color(92, 70, 10), 0.8f * shown);
                    PowerPaint.Glow(batch, middle, reach * 1.05f, light, 0.4f * shown, 0.1f);
                    // A net of light on the floor, seen from the side
                    for (var row = 0; row < 4; row++)
                    {
                        var y = middle.Y + far + deep * (0.06f + 0.27f * row);
                        var wide = reach * (0.86f + 0.045f * row);
                        for (var x = -wide; x < wide; x += 12f)
                            Dot(batch, middle.X + x, y, 5, 1, P.Additive(light, (0.3f + 0.6f * Pulse(x, 0.012f, 2.2f)) * shown));
                    }

                    for (var x = -20; x <= 20; x++)
                    {
                        // Its other lines, all from the same far point
                        Vector2 a = middle + new Vector2(x * reach * 0.043f, far + deep * 0.06f), b = middle + new Vector2(x * reach * 0.0498f, far + deep * 0.87f);
                        Edge(batch, a, b, P.Additive(light, (0.2f + 0.4f * Pulse(a.X - middle.X, 0.012f, 2.2f)) * shown));
                    }

                    break;
                }

                for (var i = 0; i < 9; i++)
                {
                    // Sparks that run along it, each one somewhere else every time
                    var turn = time * 2.2f + P.Hash(i * 3);
                    var step = (int)MathF.Floor(turn);
                    if (Loop(turn, 1f) > 0.36f)
                        continue;
                    var x = (P.Hash(i * 17 + step * 5) * 2f - 1f) * reach;
                    var to = x + (P.Hash(i * 19 + step * 3) < 0.5f ? -1f : 1f) * (34f + 60f * P.Hash(i * 23 + step));
                    var y = MathHelper.Lerp(far, Near - 4f, P.Hash(i * 29 + step));
                    Spark(batch, middle + new Vector2(x, y), middle + new Vector2(to, y - 34f * P.Hash(i + step) * P.Hash(i + step * 3)), step * 7 + i + (int)(time * 24f) % 3, i % 3 == 0 ? cold : light, shown);
                }

                Rising(new Color(255, 240, 140), 22, 40f, 0.9f);
                break;
            }

            case MoodFx.Ground.Grassy:
            {
                Color dark = new(30, 116, 50), light = new(150, 236, 96);
                if (!front)
                {
                    Band(batch, middle, far, reach, new Color(18, 86, 34), 0.62f * shown);
                    PowerPaint.Glow(batch, middle, reach * 1.05f, light, 0.3f * shown, 0.1f);
                }

                for (var x = -reach; x < reach; x += front ? 11f : 5f)
                {
                    var seed = (int)MathF.Floor((middle.X + x) / 5f) * 3 + (front ? 77 : 0);
                    // Never too much in front of those who fight
                    if (P.Hash(seed) < (front ? 0.45f : 0.12f))
                        continue;
                    var tall = (int)((front ? 3f : 4f) + 6f * P.Hash(seed + 1));
                    var bend = MathF.Sin(time * 1.8f + x * 0.03f) * 1.6f;
                    var foot = middle.Y + (front ? Near - 3f : far + 11f) + 3f * P.Hash(seed + 2);
                    for (var i = 0; i < tall; i++)
                        Dot(batch, middle.X + x + bend * i / tall * Px, foot - i * Px, 1, 1, P.Mix(dark, light, i / (float)tall) * shown);
                    if (P.Hash(seed + 4) < 0.9f || tall < 6)
                        continue;
                    // A flower now and then
                    var (fx, fy) = (middle.X + x + bend * Px, foot - tall * Px);
                    var petal = (seed % 3) switch { 0 => new Color(255, 170, 206), 1 => new Color(255, 236, 130), _ => new Color(236, 240, 255) };
                    Dot(batch, fx - Px, fy, 3, 1, petal * shown);
                    Dot(batch, fx, fy - Px, 1, 3, petal * shown);
                    Dot(batch, fx, fy, 1, 1, new Color(255, 196, 60) * shown);
                }

                Rising(new Color(190, 255, 130), 20, 60f, 0.4f);
                break;
            }

            case MoodFx.Ground.Misty:
            {
                Color pink = new(255, 176, 226), pale = new(236, 226, 255);
                if (!front)
                    Band(batch, middle, far, reach, new Color(206, 118, 190), 0.5f * shown);
                for (var i = 0; i < (front ? 10 : 16); i++)
                {
                    var seed = front ? i + 40 : i;
                    var x = Loop(P.Hash(seed) * reach * 2f + time * (front ? 24f : -16f) * (0.7f + 0.6f * P.Hash(seed + 3)), reach * 2f) - reach;
                    var edge = MathHelper.Clamp((1f - MathF.Abs(x) / Math.Max(1f, reach)) * 4f, 0f, 1f);
                    var at = middle + new Vector2(x, (front ? Near : -10f) - 10f * P.Hash(seed + 5) + 3f * MathF.Sin(time + seed));
                    Cloud(batch, at, 70f + 46f * P.Hash(seed + 9), i % 2 == 0 ? pink : pale, (front ? 0.46f : 0.7f) * edge * shown, front ? 0.22f : 0.36f);
                }

                if (!front)
                    break;
                for (var i = 0; i < 9; i++)
                {
                    // Stars that come and go in it
                    var turn = time * 0.7f + P.Hash(i * 3);
                    var step = (int)MathF.Floor(turn);
                    var at = middle + new Vector2((P.Hash(i * 13 + step * 7) * 2f - 1f) * reach, -36f * P.Hash(i * 5 + step));
                    batch.Draw(Motes.Sheet, new Vector2(MathF.Round(at.X), MathF.Round(at.Y)), new Rectangle((int)(Loop(turn, 1f) * 4f) * Cell, (int)Look.Star * Cell, Cell, Cell), P.Additive(new Color(255, 220, 248), shown), 0f, new Vector2(Cell / 2f), Px, SpriteEffects.None, 0f);
                }

                break;
            }

            case MoodFx.Ground.Psychic:
            {
                Color violet = new(176, 84, 255), rose = new(255, 110, 214);
                if (!front)
                {
                    Band(batch, middle, far, reach, new Color(58, 18, 104), 0.92f * shown);
                    PowerPaint.Glow(batch, middle, reach * 1.05f, violet, 0.42f * shown, 0.1f);
                    // Rings that keep opening, flat on the floor
                    var core = middle + new Vector2(0f, (far + Near) * 0.5f);
                    for (var ring = 0; ring < 6; ring++)
                    {
                        var t = Loop(time * 0.2f + ring / 6f, 1f);
                        var r = reach * t;
                        var dots = (int)(24f + r * 0.4f);
                        for (var i = 0; i < dots; i++)
                        {
                            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / dots);
                            Dot(batch, core.X + cos * r, core.Y + sin * Math.Min(deep * 0.46f, r * 0.12f), 2, 1, P.Additive(P.Mix(rose, violet, t), MathF.Sin(t * MathF.PI) * 0.95f * shown));
                        }
                    }
                }

                // Stones let go of the ground, and turn as they go up
                for (var i = 0; i < 14; i++)
                {
                    if (i % 2 == 0 != front)
                        continue;
                    var t = Loop(time * (0.09f + 0.06f * P.Hash(i)) + P.Hash(i + 50), 1f);
                    var seen = MathF.Sin(t * MathF.PI) * shown;
                    var at = middle + new Vector2((P.Hash(i * 7) * 2f - 1f) * reach + 6f * MathF.Sin(time + i), far + 8f - P.OutCubic(t) * (50f + 60f * P.Hash(i + 9)));
                    PowerPaint.Glow(batch, at, 20f, rose, 0.5f * seen);
                    Picture(batch, Pebble, at, P.Mix(new Color(150, 108, 206), Color.White, 0.18f) * seen, 1f + P.Hash(i + 20), time * (0.6f + P.Hash(i)) * (i % 4 < 2 ? 1f : -1f) + i);
                }

                if (front)
                    Rising(new Color(255, 170, 236), 18, 70f, 0.35f);
                break;
            }
        }

        float Pulse(float x, float tight, float fast) => 0.5f + 0.5f * MathF.Sin(MathF.Abs(x) * tight * MathHelper.TwoPi - time * fast * 2f);

        // Small lights going up from it
        void Rising(Color color, int many, float high, float fast)
        {
            for (var i = 0; i < many; i++)
            {
                var turn = time * fast * (0.8f + 0.5f * P.Hash(i + 1)) + P.Hash(i + 2);
                var t = Loop(turn, 1f);
                var x = (P.Hash(i * 5 + (int)MathF.Floor(turn) * 3) * 2f - 1f) * reach;
                Dot(batch, middle.X + x + 4f * MathF.Sin(t * 5f + i), middle.Y + 3f - t * high, 1, t < 0.5f ? 2 : 1, P.Additive(color, MathF.Sin(t * MathF.PI) * shown));
            }
        }
    }

    #endregion
}
