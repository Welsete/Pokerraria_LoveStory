using Microsoft.Xna.Framework.Graphics;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;

namespace Pokerraria.Content.Effects;

/// <summary>
///     The big lights of a battle: blasts, bolts, beams, tornadoes, the ground breaking. Positions are in the world's
///     pixels, and each pixel of these drawings takes two of them, like Terraria's own. Only math and a sprite batch:
///     nothing here knows about the game.
/// </summary>
internal static class PowerPaint
{
    /// <summary>
    ///     A soft round light, 128 pixels wide.
    /// </summary>
    public static Texture2D Glows;

    private const int Px = 2;

    private static readonly Rectangle One = new(0, 0, 1, 1);
    private static readonly Vector2[] Corners = new Vector2[64];
    private static readonly float[] Cuts = new float[64];

    // A block of w x h of its pixels, on the world's grid
    internal static void Dot(SpriteBatch batch, float x, float y, int w, int h, Color color)
        => batch.Draw(P.Sheets.Pixel, new Rectangle((int)MathF.Round(x / Px) * Px, (int)MathF.Round(y / Px) * Px, w * Px, h * Px), One, color);

    public static void Glow(SpriteBatch batch, Vector2 at, float radius, Color color, float strength, float flat = 1f, bool solid = false)
    {
        if (strength > 0f)
            batch.Draw(Glows, at, null, solid ? color * strength : P.Additive(color, strength), 0f, new Vector2(64f), new Vector2(radius / 64f, radius * flat / 64f), SpriteEffects.None, 0f);
    }

    // Fills a shape with rows
    internal static void Fill(SpriteBatch batch, ReadOnlySpan<Vector2> shape, Vector2 at, float scale, Color color)
    {
        float top = float.MaxValue, bottom = float.MinValue;
        foreach (var corner in shape)
        {
            top = Math.Min(top, corner.Y);
            bottom = Math.Max(bottom, corner.Y);
        }

        for (var y = MathF.Floor((at.Y + top * scale) / Px) * Px; y < at.Y + bottom * scale; y += Px)
        {
            var row = (y + Px * 0.5f - at.Y) / scale;
            var cuts = 0;
            for (var i = 0; i < shape.Length; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Length];
                if (a.Y <= row != b.Y <= row && cuts < Cuts.Length)
                    Cuts[cuts++] = a.X + (row - a.Y) / (b.Y - a.Y) * (b.X - a.X);
            }

            Array.Sort(Cuts, 0, cuts);
            for (var i = 0; i + 1 < cuts; i += 2)
            {
                int from = (int)MathF.Round((at.X + Cuts[i] * scale) / Px), to = (int)MathF.Round((at.X + Cuts[i + 1] * scale) / Px);
                if (to > from)
                    batch.Draw(P.Sheets.Pixel, new Rectangle(from * Px, (int)y, (to - from) * Px, Px), One, color);
            }
        }
    }

    public const float BlastLength = 15f;

    /// <summary>
    ///     The flash of a strong blow: a jagged star that crackles, white inside.
    /// </summary>
    /// <param name="reach">How far its long points go.</param>
    public static void Blast(SpriteBatch batch, Vector2 at, float reach, float age, Color color, Color other, int seed)
    {
        if (age is < 0f or >= BlastLength)
            return;
        var t = age / BlastLength;
        var size = age < 2f ? 0.55f + age * 0.25f : 1f - MathF.Pow((age - 2f) / (BlastLength - 2f), 1.6f) * 0.85f;
        Glow(batch, at, reach * 2.1f, color, 0.75f * (1f - t));
        Glow(batch, at, reach * 1.1f, Color.White, 0.6f * (1f - t));

        const int points = 13;
        var step = seed * 31 + (int)(age / 2f) * 7;
        for (var i = 0; i < points * 2; i++)
        {
            var a = MathHelper.TwoPi * (i + P.Hash(step + i) * 0.7f) / (points * 2f);
            var r = i % 2 == 0 ? 0.5f + 0.62f * MathF.Pow(P.Hash(seed * 17 + i), 1.4f) + 0.12f * P.Hash(step + i * 3) : 0.26f + 0.07f * P.Hash(step + i * 5);
            Corners[i] = new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * 0.86f) * reach;
        }

        var shape = Corners.AsSpan(0, points * 2);
        Fill(batch, shape, at, size * 1.22f, P.Additive(other, 0.5f * (1f - t)));
        Fill(batch, shape, at, size, P.Mix(color, other, t));
        Fill(batch, shape, at, size * 0.8f, P.Mix(color, Color.White, 0.65f));
        if (age < BlastLength * 0.7f)
            Fill(batch, shape, at, size * 0.62f, Color.White);
    }

    /// <summary>
    ///     A bolt of lightning, with its branches. It's another one with each <paramref name="seed" />.
    /// </summary>
    /// <param name="thick">1 for a spark, 2 or 3 for one from the sky.</param>
    public static void Bolt(SpriteBatch batch, Vector2 from, Vector2 to, int seed, Color color, float strength, int thick = 1, int branches = 0)
    {
        if (strength <= 0f)
            return;
        var line = to - from;
        var length = line.Length();
        if (length < 6f)
            return;
        var way = line / length;
        var side = new Vector2(-way.Y, way.X);
        var steps = Math.Max(3, (int)(length / 15f));
        var last = from;
        for (var i = 1; i <= steps; i++)
        {
            var t = i / (float)steps;
            var off = i == steps ? 0f : (P.Hash(seed * 53 + i * 7) - 0.5f) * Math.Min(34f, length * 0.24f);
            var next = from + line * t + side * off;
            Thread(batch, last, next, color, strength, thick);
            if (branches > 0 && P.Hash(seed * 71 + i * 13) < branches / (float)steps && i < steps)
            {
                var turn = (P.Hash(seed * 19 + i) - 0.5f) * 2.2f;
                var (sin, cos) = MathF.SinCos(turn);
                var off2 = new Vector2(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos) * length * (0.16f + 0.2f * P.Hash(seed + i * 29));
                Bolt(batch, next, next + off2, seed * 3 + i, color, strength * 0.7f, 1);
            }

            last = next;
        }
    }

    // A straight piece of a bolt: color around, white inside
    private static void Thread(SpriteBatch batch, Vector2 from, Vector2 to, Color color, float strength, int thick)
    {
        var n = Math.Max(1, (int)(Math.Max(MathF.Abs(to.X - from.X), MathF.Abs(to.Y - from.Y)) / Px));
        for (var pass = 0; pass < 3; pass++)
        {
            var wide = pass switch { 0 => thick * 2 + 3, 1 => thick + 2, _ => thick };
            var tint = pass switch { 0 => P.Additive(color, 0.16f * strength), 1 => P.Additive(color, 0.6f * strength), _ => Color.White * strength };
            for (var i = 0; i < n; i++)
            {
                var at = Vector2.Lerp(from, to, i / (float)n);
                Dot(batch, at.X - (wide - 1) * 0.5f * Px, at.Y - (wide - 1) * 0.5f * Px, wide, wide, tint);
            }
        }
    }

    /// <summary>
    ///     A beam: a wavy river of light from one place to another.
    /// </summary>
    /// <param name="width">Half of how thick it is.</param>
    /// <param name="reach">How much of the way it has gone, 0 to 1.</param>
    /// <param name="open">How open it is, 0 to 1.</param>
    /// <param name="lands">Whether it hits something at its end. If it doesn't, it thins out until it's gone.</param>
    public static void Beam(SpriteBatch batch, Vector2 from, Vector2 to, float width, float reach, float open, Color color, Color other, float time, bool lands = true)
    {
        if (open <= 0f || reach <= 0f)
            return;
        var way = to.X >= from.X ? 1 : -1;
        var length = MathF.Abs(to.X - from.X);
        var columns = (int)(length * reach / Px);
        for (var pass = 0; pass < 4; pass++)
        {
            var (part, tint) = pass switch
            {
                0 => (1.75f, P.Additive(other, 0.26f)),
                1 => (1f, color),
                2 => (0.72f, P.Mix(color, Color.White, 0.6f)),
                _ => (0.42f, Color.White)
            };
            for (var i = 0; i < columns; i++)
            {
                var x = i * Px;
                var t = x / length;
                // Narrow where it's born, with a round tip while it flies
                var half = width * open * part * Math.Min(1f, 0.34f + x / 60f);
                half *= 1f + 0.13f * MathF.Sin(x * 0.075f - time * 27f) + 0.09f * MathF.Sin(x * 0.19f - time * 43f + pass);
                if (reach < 1f || !lands)
                    half *= MathF.Sqrt(MathHelper.Clamp((columns * Px - x) / (width * (lands ? 1.2f : 8f)), 0f, 1f));
                var rows = Math.Max(1, (int)MathF.Round(half * 2f / Px));
                Dot(batch, from.X + way * x, MathHelper.Lerp(from.Y, to.Y, t) - rows * Px * 0.5f, 1, rows, tint);
            }
        }

        // Rings running along it
        for (var i = 0; i < 4; i++)
        {
            var t = (time * 1.9f + i / 4f) % 1f;
            if (t > reach)
                continue;
            var middle = Vector2.Lerp(from, to, t);
            var tall = width * open * (1.5f + 0.5f * MathF.Sin(t * MathF.PI));
            for (var a = 0f; a < MathHelper.TwoPi; a += 0.2f)
                Dot(batch, middle.X + MathF.Cos(a) * tall * 0.26f, middle.Y + MathF.Sin(a) * tall, 1, 1, P.Additive(Color.White, 0.75f * MathF.Sin(t * MathF.PI) * open));
        }
    }

    /// <summary>
    ///     The circle a beam comes out of, seen from its side: rings of dashes that turn, with the emblem of the move's
    ///     type in the middle.
    /// </summary>
    /// <param name="open">0 to 1, as it opens and closes.</param>
    public static void Circle(SpriteBatch batch, Vector2 at, float radius, int type, float open, Color color, Color other, float time, float narrow = 0.42f)
    {
        if (open <= 0f)
            return;
        radius *= P.OutBack(open, 1.7f);
        Glow(batch, at, radius * 1.5f, color, 0.5f * open);
        for (var ring = 0; ring < 3; ring++)
        {
            var r = radius * (1f - ring * 0.2f);
            var steps = (int)(r * 2.4f);
            for (var i = 0; i < steps; i++)
            {
                var a = MathHelper.TwoPi * i / steps;
                var dash = ring == 1 ? MathF.Sin(a * 9f + time * 5f) : ring == 2 ? MathF.Sin(a * 4f - time * 7f) : 1f;
                if (dash < 0f)
                    continue;
                Dot(batch, at.X + MathF.Cos(a) * r * narrow, at.Y + MathF.Sin(a) * r, 1, 1, P.Additive(ring == 1 ? other : P.Mix(color, Color.White, 0.5f), open * (ring == 0 ? 1f : 0.8f)));
            }
        }

        for (var i = 0; i < 6; i++)
        {
            // Points of a star between two of the rings
            var a = MathHelper.TwoPi * i / 6f + time * 1.8f;
            var b = a + MathHelper.TwoPi / 3f;
            Vector2 p = new(MathF.Cos(a) * narrow, MathF.Sin(a)), q = new(MathF.Cos(b) * narrow, MathF.Sin(b));
            var n = (int)(Vector2.Distance(p, q) * radius * 0.8f / Px);
            for (var k = 0; k < n; k++)
            {
                var on = at + Vector2.Lerp(p, q, k / (float)n) * radius * 0.8f;
                Dot(batch, on.X, on.Y, 1, 1, P.Additive(other, 0.5f * open));
            }
        }

        batch.Draw(P.Sheets.Emblems, at, new Rectangle(type * 14, 0, 14, 14), P.Additive(P.Mix(other, Color.White, 0.5f), 0.7f * open), 0f, new Vector2(7f), new Vector2(narrow, 1f) * Px * radius / 22f, SpriteEffects.None, 0f);
    }

    /// <summary>
    ///     A tornado standing on the ground. Half of it goes behind what it catches and half in front.
    /// </summary>
    /// <param name="open">0 to 1, as it grows and as it goes.</param>
    public static void Tornado(SpriteBatch batch, Vector2 feet, float height, float radius, float open, Color light, Color other, float time, bool front)
    {
        if (open <= 0f)
            return;
        var levels = (int)(height * Math.Min(1f, open * 1.25f) / 4f);
        var dark = P.Mix(light, P.NightLow, 0.62f);
        if (!front)
            Glow(batch, feet - new Vector2(0f, height * 0.55f), radius * 2.4f, light, 0.34f * open, 1.3f);

        Vector2 Middle(float f) => new(feet.X + (MathF.Sin(time * 3.1f + f * 3.4f) * 0.34f + MathF.Sin(time * 1.7f - f * 2f) * 0.2f) * radius * f, feet.Y - f * height);
        float Wide(float f) => radius * (0.14f + 0.86f * MathF.Pow(f, 1.2f)) * open;

        for (var level = 0; level < levels; level++)
        {
            var f = level * 4f / height;
            var middle = Middle(f);
            var r = Wide(f) * (1f + 0.07f * MathF.Sin(level * 1.9f + time * 9f));
            var pieces = Math.Max(4, (int)(r * 2f / 6f));
            for (var i = 0; i < pieces; i++)
            {
                var u = ((i + 0.5f) / pieces * 2f - 1f) * (front ? 1f : 0.94f);
                var round = MathF.Sqrt(1f - u * u);
                var a = MathF.Acos(u) / MathF.PI;
                // Bands of wind that climb as they turn
                var band = (a * (front ? 1.15f : -1.15f) + f * 2.7f - time * 2.6f + MathF.Sin(f * 17f) * 0.09f) % 1f;
                band = band < 0f ? band + 1f : band;
                if (!front && band > 0.8f)
                    continue;
                if (front && band > 0.72f)
                    continue;
                var tint = band < 0.13f ? P.Mix(light, Color.White, 0.75f) : band < 0.36f ? light : band < 0.58f ? P.Mix(light, dark, 0.55f) : dark;
                if (!front)
                    tint = P.Mix(tint, P.NightLow, 0.42f);
                // The edges turn away from the eye
                tint *= (front ? 0.86f : 0.8f) * Math.Min(1f, open * 1.6f) * (0.55f + 0.45f * round);
                Dot(batch, middle.X + u * r - 3f, middle.Y + (front ? 1f : -1f) * round * r * 0.2f, 3, 2, tint);
            }
        }

        // Ribbons of wind around it, and what it picked up from the ground
        for (var ribbon = 0; ribbon < 6; ribbon++)
        {
            var f = 0.1f + ribbon * 0.16f;
            if (f * height > levels * 4f)
                break;
            var middle = Middle(f);
            var r = Wide(f) * (1.35f + 0.25f * MathF.Sin(ribbon * 2.3f + time)) + 8f;
            var head = time * (8.5f - ribbon * 0.7f) + ribbon * 2.1f;
            for (var k = 0; k < 34; k++)
            {
                var a = head - k * 0.075f;
                if (MathF.Sin(a) > 0f != front)
                    continue;
                Dot(batch, middle.X + MathF.Cos(a) * r, middle.Y + MathF.Sin(a) * r * 0.24f, 2, 1, P.Additive(P.Mix(other, Color.White, 0.5f), (1f - k / 34f) * 0.85f * open));
            }
        }

        for (var i = 0; i < 26; i++)
        {
            var f = (P.Hash(i * 3 + 1) + time * (0.25f + 0.3f * P.Hash(i))) % 1f;
            if (f * height > levels * 4f)
                continue;
            var a = time * (7f + P.Hash(i + 9) * 5f) + i * 1.7f;
            if (MathF.Sin(a) > 0f != front)
                continue;
            var r = Wide(f) * (1.05f + 0.5f * P.Hash(i + 5)) + 4f;
            var at = Middle(f) + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * 0.24f);
            Dot(batch, at.X, at.Y, i % 5 == 0 ? 3 : 2, i % 3 == 0 ? 2 : 1, i % 2 == 0 ? P.Ink * open : P.Mix(new Color(150, 118, 84), light, 0.3f) * open);
        }

        // The ground it tears up
        for (var i = 0; front && i < 12; i++)
        {
            var life = (time * 2.2f + P.Hash(i + 31)) % 1f;
            var side = (P.Hash(i + 77) * 2f - 1f) * radius * 0.8f;
            Dot(batch, feet.X + side * (0.3f + life), feet.Y - MathF.Sin(life * MathF.PI) * 22f, 2, 1, P.Mix(light, Color.White, 0.6f) * (open * (1f - life)));
        }
    }

    /// <summary>
    ///     The ground breaking under someone: wedges of rock burst out of it, leaning away, and sink back.
    /// </summary>
    public static void Quake(SpriteBatch batch, Vector2 feet, float age, float strength, int seed)
    {
        Color earth = new(134, 98, 72), lit = new(206, 164, 116), dark = new(62, 42, 44);
        for (var i = 0; i < 13; i++)
        {
            // From the middle to the sides, the far ones later and shorter
            var place = (i % 2 == 0 ? -1 : 1) * (i + 1) / 2;
            var away = Math.Abs(place) / 6f;
            var t = (age - Math.Abs(place) * 2.2f) / 30f;
            if (t is <= 0f or >= 1f)
                continue;
            var up = t < 0.2f ? P.OutBack(t / 0.2f, 2f) : t < 0.6f ? 1f : 1f - MathF.Pow((t - 0.6f) / 0.4f, 2f);
            var tall = (44f - 22f * away) * (0.7f + 0.5f * P.Hash(seed + i * 5)) * strength * up;
            if (tall < 4f)
                continue;
            var x = feet.X + place * 15f * (0.7f + 0.3f * strength) + (P.Hash(seed + i * 9) - 0.5f) * 8f;
            var half = 6f + 5f * P.Hash(seed + i * 3) * strength;
            var lean = place * 3.4f + (P.Hash(seed + i * 11) - 0.5f) * 8f;
            var foot = new Vector2(x, feet.Y + 3f);
            var tip = new Vector2(lean, -tall);

            Corners[0] = tip + new Vector2(0f, -4f);
            Corners[1] = new Vector2(half + 3f, 0f);
            Corners[2] = new Vector2(-half - 3f, 0f);
            Fill(batch, Corners.AsSpan(0, 3), foot, 1f, dark);
            Corners[0] = tip;
            Corners[1] = new Vector2(half, 0f);
            Corners[2] = new Vector2(-half, 0f);
            Fill(batch, Corners.AsSpan(0, 3), foot, 1f, earth);
            Corners[1] = new Vector2(-half * 0.1f, 0f);
            Fill(batch, Corners.AsSpan(0, 3), foot, 1f, lit);
        }
    }
}
