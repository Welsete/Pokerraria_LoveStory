using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     The effects of a battle in the world: circles of light under the Pokémon, impacts, numbers, arrows and motes. Also
///     the ones over the whole screen (dark borders, streaks, flashes). Positions are in the pixels of whatever the batch
///     draws on, and each pixel of these drawings takes two of the world's, like Terraria's own. Nothing here knows about
///     the game.
/// </summary>
internal static class BattleFxPaint
{
    private const int Px = 2;

    private static BattleSheets Sheets => BattlePaint.Sheets;

    private static void Dot(SpriteBatch batch, float x, float y, int w, int h, Color color)
        => batch.Draw(Sheets.Pixel, new Rectangle((int)MathF.Round(x / Px) * Px, (int)MathF.Round(y / Px) * Px, w * Px, h * Px), new Rectangle(0, 0, 1, 1), color);

    /// <summary>
    ///     The circle of light a Pokémon stands on.
    /// </summary>
    /// <param name="feet">The middle of the ground under it.</param>
    /// <param name="shown">0 to 1, as it opens.</param>
    /// <param name="flare">How much it flares up (its turn, a hit), 0 to 1.</param>
    /// <param name="front">The half in front of the Pokémon instead of the one behind it.</param>
    public static void Ring(SpriteBatch batch, Vector2 feet, float radius, Color color, float time, float shown, float flare, bool front)
    {
        if (shown <= 0f)
            return;
        radius *= BattlePaint.OutBack(shown, 1.2f) * (1f + flare * 0.12f);
        var light = BattlePaint.Mix(color, Color.White, 0.45f + flare * 0.3f);

        // The floor inside glows a little
        for (var row = -3; row <= 3 && !front; row++)
        {
            var half = radius * MathF.Sqrt(Math.Max(0f, 1f - row * row / 16f)) * 0.9f;
            Dot(batch, feet.X - half, feet.Y + row * Px, (int)(half * 2f / Px), 1, BattlePaint.Additive(color, (0.1f + 0.2f * flare) * shown));
        }

        // Two rings of dashes that turn in opposite ways
        for (var ring = 0; ring < 2; ring++)
        {
            var r = radius * (ring == 0 ? 1f : 0.72f);
            var steps = Math.Max(16, (int)(r * 1.9f));
            for (var i = 0; i < steps; i++)
            {
                var a = MathHelper.TwoPi * i / steps;
                if (MathF.Sin(a) > 0f != front)
                    continue;
                var dash = MathF.Sin(a * (ring == 0 ? 6f : 4f) + time * (ring == 0 ? 2.2f : -3f));
                if (dash < (ring == 0 ? -0.35f : 0.1f))
                    continue;
                var near = 0.55f + 0.45f * MathF.Sin(a); // The side near the camera is brighter
                Dot(batch, feet.X + MathF.Cos(a) * r - 1f, feet.Y + MathF.Sin(a) * r * 0.27f, 1, 1,
                    BattlePaint.Additive(dash > 0.8f ? light : color, shown * near * (ring == 0 ? 0.95f : 0.6f)));
            }
        }

        // Motes of light going up from it
        for (var i = 0; i < 7; i++)
        {
            var life = (time * (0.35f + BattlePaint.Hash(i) * 0.3f) + BattlePaint.Hash(i + 40)) % 1f;
            var a = BattlePaint.Hash(i + 80) * MathHelper.TwoPi;
            if (MathF.Sin(a) > 0f != front)
                continue;
            Dot(batch, feet.X + MathF.Cos(a) * radius * 0.95f, feet.Y + MathF.Sin(a) * radius * 0.25f - life * (26f + 30f * flare), 1, life < 0.4f ? 2 : 1,
                BattlePaint.Additive(light, shown * MathF.Sin(life * MathF.PI) * (0.6f + flare * 0.4f)));
        }
    }

    /// <summary>
    ///     A column of light, for a Pokémon coming in or going up a level.
    /// </summary>
    public static void Column(SpriteBatch batch, Vector2 feet, float radius, Color color, float age, float length)
    {
        var t = age / length;
        if (t is < 0f or >= 1f)
            return;
        var width = radius * (t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f);
        var tall = 220f * BattlePaint.OutCubic(t * 2.4f);
        for (var i = 0; i < 4; i++)
        {
            var half = width * (1f - i * 0.23f);
            for (var part = 0; part < 6; part++)
            {
                var from = tall * part / 6f;
                Dot(batch, feet.X - half, feet.Y - from - tall / 6f, (int)(half * 2f / Px), (int)(tall / 6f / Px) + 1,
                    BattlePaint.Additive(i > 1 ? BattlePaint.Mix(color, Color.White, 0.6f) : color, 0.24f * (1f - part / 6f) * (1f - t * 0.6f)));
            }
        }

        for (var i = 0; i < 16; i++)
        {
            var rise = BattlePaint.Hash(i + 7) * 60f + t * (90f + BattlePaint.Hash(i) * 120f);
            Dot(batch, feet.X + (BattlePaint.Hash(i + 21) * 2f - 1f) * radius * 1.3f, feet.Y - rise, 1, 2, BattlePaint.Additive(BattlePaint.Mix(color, Color.White, 0.5f), 1f - t));
        }
    }

    // When each frame of an impact ends (ticks)
    private static readonly int[] BurstEnds = [2, 5, 9, 14, 19, 25];

    public static int BurstLength => BurstEnds[^1];

    /// <summary>
    ///     Which picture of an impact is on at this age.
    /// </summary>
    public static int BurstFrame(float age) => Math.Max(0, Array.FindIndex(BurstEnds, end => age < end));

    /// <summary>
    ///     An impact: a flash, a star that opens and its shards. <paramref name="kind" />: 0 for a normal hit, 1 for a
    ///     strong one, 2 for a critical one.
    /// </summary>
    public static void Burst(SpriteBatch batch, Vector2 at, int kind, float age, Color color, float zoom = 1f)
    {
        var frame = Array.FindIndex(BurstEnds, end => age < end);
        if (frame < 0 || age < 0f)
            return;
        var source = new Rectangle(frame * 64, kind * 64, 64, 64);
        var scale = Px * zoom;
        // The star in the move's color with a white one inside, then only the color
        var tint = frame < 2 ? BattlePaint.Mix(color, Color.White, 0.75f) : BattlePaint.Mix(color, Color.White, 0.25f);
        batch.Draw(Sheets.Bursts, at, source, BattlePaint.Additive(color, 0.55f), 0f, new Vector2(32f), scale * 1.22f, SpriteEffects.None, 0f);
        batch.Draw(Sheets.Bursts, at, source, tint, 0f, new Vector2(32f), scale, SpriteEffects.None, 0f);
        if (frame is 1 or 2)
            batch.Draw(Sheets.Bursts, at, source, Color.White, 0f, new Vector2(32f), scale * 0.62f, SpriteEffects.None, 0f);

        // The ring of the blow, growing over the ground of the hit
        var r = (kind == 0 ? 34f : 54f) * zoom * BattlePaint.OutCubic(age / 18f) * 1.5f;
        var strength = MathHelper.Clamp(1f - age / 20f, 0f, 1f);
        for (var i = 0; i < 72; i++)
        {
            var a = MathHelper.TwoPi * i / 72f;
            if (kind == 0 && i % 3 == 0)
                continue;
            Dot(batch, at.X + MathF.Cos(a) * r, at.Y + MathF.Sin(a) * r, 1, 1, BattlePaint.Additive(BattlePaint.Mix(color, Color.White, 0.4f), strength * 0.8f));
        }
    }

    /// <summary>
    ///     The number of a hit (or a heal): it jumps out, bounces once and fades.
    /// </summary>
    public static void Number(SpriteBatch batch, Vector2 at, string number, float age, Color color, int zoom = 1)
    {
        const float length = 62f;
        if (age is < 0f or > length)
            return;
        var t = age / 16f;
        var jump = t < 1f ? MathF.Sin(t * MathF.PI * 0.62f) * 34f : 30f - MathF.Abs(MathF.Sin(Math.Min(1f, (t - 1f) * 1.1f) * MathF.PI)) * -7f;
        var size = Px * zoom * (age < 5f ? 1.5f - age * 0.1f : 1f);
        var fade = MathHelper.Clamp((length - age) / 14f, 0f, 1f);
        var x = at.X - number.Length * 7f * size / 2f;
        var y = at.Y - jump - (age > 40f ? (age - 40f) * 0.4f : 0f);
        for (var i = 0; i < number.Length; i++)
        {
            var cell = "0123456789-+P".IndexOf(number[i]);
            if (cell < 0)
            {
                x += 4f * size;
                continue;
            }

            var hop = age < 24f ? MathF.Sin(MathHelper.Clamp(age / 9f - i * 0.35f, 0f, 1f) * MathF.PI) * -5f : 0f;
            batch.Draw(Sheets.Digits, new Vector2(MathF.Round(x), MathF.Round(y + hop)), new Rectangle(cell * 9, 0, 9, 12), color * fade, 0f, Vector2.Zero, size, SpriteEffects.None, 0f);
            x += 7f * size;
        }
    }

    /// <summary>
    ///     Lights leaving a Pokémon: upwards and away when it faints, small stars around it when it heals.
    /// </summary>
    public static void Motes(SpriteBatch batch, Vector2 center, float radius, float age, float length, Color color, bool leaving)
    {
        if (age < 0f || age > length)
            return;
        var count = leaving ? 34 : 16;
        for (var i = 0; i < count; i++)
        {
            var t = (age / length - BattlePaint.Hash(i + 3) * 0.35f) / 0.65f;
            if (t is <= 0f or >= 1f)
                continue;
            var side = (BattlePaint.Hash(i + 11) * 2f - 1f) * radius;
            var x = center.X + side + MathF.Sin(t * 6f + i) * 7f;
            var y = center.Y + (BattlePaint.Hash(i + 29) - 0.3f) * 34f - t * t * (leaving ? 190f : 60f);
            var tint = BattlePaint.Mix(color, Color.White, BattlePaint.Hash(i + 50));
            var fade = MathF.Sin(t * MathF.PI);
            if (i % 4 == 0)
                batch.Draw(Sheets.Charms, new Vector2(MathF.Round(x), MathF.Round(y)), new Rectangle(i % 8 == 0 ? 22 : 33, 0, 11, 11), BattlePaint.Additive(tint, fade), 0f, new Vector2(5.5f), Px, SpriteEffects.None, 0f);
            else
                Dot(batch, x, y, t < 0.6f ? 2 : 1, t < 0.6f ? 2 : 1, BattlePaint.Additive(tint, fade));
        }
    }

    /// <summary>
    ///     Dark (or colored) borders over the whole screen, in big squares that thin out towards the middle.
    /// </summary>
    public static void Borders(SpriteBatch batch, int width, int height, int s, Color color, float strength, int depth = 13)
    {
        if (strength <= 0f)
            return;
        var cell = 8 * s;
        for (var i = 0; i < depth; i++)
        {
            var k = 1f - i / (float)depth;
            var tint = color * (strength * k * k * 0.3f);
            int x = i * cell, y = i * cell, w = width - x * 2, h = height - y * 2;
            if (w <= 0 || h <= 0)
                break;
            var one = new Rectangle(0, 0, 1, 1);
            batch.Draw(Sheets.Pixel, new Rectangle(x, y, w, cell), one, tint);
            batch.Draw(Sheets.Pixel, new Rectangle(x, y + h - cell, w, cell), one, tint);
            batch.Draw(Sheets.Pixel, new Rectangle(x, y + cell, cell, h - cell * 2), one, tint);
            batch.Draw(Sheets.Pixel, new Rectangle(x + w - cell, y + cell, cell, h - cell * 2), one, tint);
        }
    }

    /// <summary>
    ///     Streaks rushing across the screen while an attack is made, thinner near the middle.
    /// </summary>
    public static void Streaks(SpriteBatch batch, int width, int height, int s, int direction, Color color, float age, float length)
    {
        var t = age / length;
        if (t is < 0f or >= 1f)
            return;
        var fade = MathF.Sin(t * MathF.PI);
        for (var i = 0; i < 44; i++)
        {
            var place = BattlePaint.Hash(i * 3 + 5);
            // More of them near the top and the bottom
            var y = (place < 0.5f ? place * place * 2f : 1f - (1f - place) * (1f - place) * 2f) * height;
            var away = MathF.Abs(y / height - 0.5f) * 2f;
            var long_ = (40f + BattlePaint.Hash(i * 7 + 1) * 190f) * s * (0.4f + away);
            var speed = (26f + BattlePaint.Hash(i * 5 + 2) * 30f) * s;
            var x = (BattlePaint.Hash(i * 11 + 3) * (width + long_) + age * speed) % (width + long_) - long_;
            if (direction < 0)
                x = width - x - long_;
            batch.Draw(Sheets.Pixel, new Rectangle((int)x / s * s, (int)y / s * s, (int)long_, (away > 0.6f ? 2 : 1) * s), new Rectangle(0, 0, 1, 1),
                BattlePaint.Additive(BattlePaint.Mix(color, Color.White, BattlePaint.Hash(i) * 0.6f), fade * away * 0.55f));
        }
    }

    /// <summary>
    ///     How long the banner of a battle's result stays (ticks).
    /// </summary>
    public const float ResultLength = 104f;

    /// <summary>
    ///     The banner of a battle's result: a ribbon of night that opens from the middle, with the words stamped on it.
    /// </summary>
    public static void Result(SpriteBatch batch, int width, int height, int s, string words, bool won, float age, float time)
    {
        if (age is < 0f or >= ResultLength)
            return;
        var c = new Canvas(batch, 0, 0, s);
        int w = width / s + 1, h = height / s;
        const int tall = 58;
        var open = BattlePaint.OutCubic(age / 16f) * (1f - MathF.Pow(MathHelper.Clamp((age - 88f) / 16f, 0f, 1f), 2f));
        var half = (int)(w * 0.5f * open);
        var y = (int)(h * 0.36f);
        var light = won ? BattlePaint.Gold : BattlePaint.Lilac;
        for (var row = 0; row < tall; row++)
        {
            var edge = Math.Min(row, tall - 1 - row);
            var color = edge switch
            {
                0 or 3 => BattlePaint.Ink,
                1 or 2 => BattlePaint.Mix(BattlePaint.BrassDark, light, edge == 1 ? 1f : 0.5f),
                _ => BattlePaint.Mix(BattlePaint.NightHigh, BattlePaint.NightLow, MathF.Floor(row * 6f / tall) / 5f)
            };
            // It thins out towards both ends
            for (var part = 0; part < 5; part++)
            {
                var reach = (int)(half * (1f - part * 0.09f));
                c.Fill(w / 2 - reach, y + row, reach * 2, 1, color * (part == 4 ? 0.9f : 0.34f));
            }
        }

        if (half < 60)
            return;
        BattlePaint.Aurora(c.At(0, y + 4), w / 2 - half + 40, w / 2 + half - 40, 0, 30, time * 1.4f, 0.75f, 4, !won);
        BattlePaint.Stars(c.At(w / 2 - half + 30, y + 4), half * 2 - 60, tall - 8, 26, time, 61);

        var title = BattleOpeningPaint.Title;
        var size = 30f * s;
        var full = title.Width(words, size);
        var x = width / 2f - full / 2f;
        for (var i = 0; i < words.Length; i++)
        {
            // Letter by letter, each one stamped in
            var letter = words[i].ToString();
            var t = MathHelper.Clamp((age - 10f - i * 2.2f) / 9f, 0f, 1f);
            if (t > 0f)
            {
                var wave = MathF.Sin(time * 5f - i * 0.6f) * (won ? 1.6f : 0.6f) * s;
                title.Draw(batch, letter, new Vector2(x, (y + 15f) * s - (1f - BattlePaint.OutBack(t, 2.6f)) * 26f * s + wave), size,
                    BattlePaint.Mix(Color.White, won ? BattlePaint.GoldLight : BattlePaint.LilacLight, t) * (t * open), BattlePaint.Ink);
            }

            x += title.Width(letter, size);
        }

        for (var side = -1; side <= 1; side += 2)
        {
            var at = (int)(w / 2f + side * (full / s / 2f + 20f)) - 5;
            if (won)
                BattlePaint.Heart(c.Faded(open), at, y + 24 + (int)(MathF.Sin(time * 5f + side) * 2f), BattlePaint.Beat(time, 1.4f));
        }

        if (!won)
            return;
        for (var i = 0; i < 46; i++)
        {
            // Small stars and squares thrown up from behind the words
            var t = (age - 8f - BattlePaint.Hash(i + 4) * 12f) / 56f;
            if (t is <= 0f or >= 1f)
                continue;
            var way = (BattlePaint.Hash(i + 60) * 2f - 1f) * 190f;
            var px = w / 2f + way * BattlePaint.OutCubic(t);
            var py = y + 30f - MathF.Sin(t * 2.3f) * (50f + BattlePaint.Hash(i + 90) * 50f) + t * t * 66f;
            var tint = (i % 4) switch { 0 => BattlePaint.Gold, 1 => BattlePaint.Mint, 2 => BattlePaint.Rose, _ => BattlePaint.LilacLight };
            if (i % 3 == 0)
                BattlePaint.Star(c, (int)px - 5, (int)py - 5, tint * (1f - t), i % 2 == 0);
            else
                c.Fill((int)px, (int)py, 2, 2, tint * (1f - t));
        }
    }
}
