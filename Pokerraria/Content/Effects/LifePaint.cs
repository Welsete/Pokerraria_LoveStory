using Microsoft.Xna.Framework.Graphics;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;

namespace Pokerraria.Content.Effects;

/// <summary>
///     What goes on around the player in a living world: gusts of wind that curl, birds far away, eyes that open in the
///     dark. Only math and a sprite batch: nothing here knows about the game.
/// </summary>
internal static class LifePaint
{
    private static readonly Rectangle One = new(0, 0, 1, 1);

    private static void Dot(SpriteBatch batch, Vector2 at, int size, Color color)
        => batch.Draw(P.Sheets.Pixel, new Rectangle((int)MathF.Round(at.X / 2f) * 2, (int)MathF.Round(at.Y / 2f) * 2, size, size), One, color);

    /// <summary>
    ///     How far a gust goes before it dies, and how much of its way is seen at once, in the world's pixels.
    /// </summary>
    public const float GustWay = 1000f, GustTail = 300f;

    /// <summary>
    ///     Where a gust passes: it rolls up and down, and about halfway it curls into a loop.
    /// </summary>
    /// <param name="gone">How far along its way, from 0 to <see cref="GustWay" />.</param>
    public static Vector2 GustPath(float gone, int way, int seed)
    {
        var radius = 20f + P.Hash(seed) * 20f;
        var curl = GustWay * (0.36f + 0.2f * P.Hash(seed + 5));
        var round = MathHelper.TwoPi * radius;
        var x = gone;
        var lift = 0f;
        if (gone > curl)
        {
            var inside = Math.Min(1f, (gone - curl) / round);
            var a = inside * MathHelper.TwoPi;
            // It climbs, goes back over itself and comes out where it went in
            x = curl + MathF.Sin(a) * radius + inside * radius * 0.7f + Math.Max(0f, gone - curl - round);
            lift = (1f - MathF.Cos(a)) * radius;
        }

        return new Vector2(x * way, MathF.Sin(x * 0.011f + seed) * (14f + 16f * P.Hash(seed + 9)) - lift);
    }

    /// <summary>
    ///     A gust of wind: a thin ribbon of light.
    /// </summary>
    /// <param name="head">How far along its way its front is.</param>
    public static void Gust(SpriteBatch batch, Vector2 from, float head, int way, int seed, Color color)
    {
        var life = MathF.Sin(MathHelper.Clamp(head / (GustWay + GustTail), 0f, 1f) * MathF.PI);
        for (var back = 0f; back < GustTail; back += 2f)
        {
            var gone = head - back;
            if (gone is < 0f or > GustWay)
                continue;
            var t = back / GustTail;
            // Thin at both ends
            var body = MathF.Sin(MathF.Pow(t, 0.6f) * MathF.PI);
            Dot(batch, from + GustPath(gone, way, seed), 2, P.Additive(color, body * life));
        }
    }

    /// <summary>
    ///     A bird so far away that only its shape is seen.
    /// </summary>
    /// <param name="flap">Goes up by one with each beat of its wings.</param>
    /// <param name="size">How long each wing is, in its own pixels.</param>
    /// <param name="way">Which way it flies.</param>
    public static void Bird(SpriteBatch batch, Vector2 at, float flap, int size, int pixel, int way, Color color)
    {
        void Put(int x, int y, int w, int h) => batch.Draw(P.Sheets.Pixel, new Rectangle((int)at.X + x * pixel, (int)at.Y + y * pixel, w * pixel, h * pixel), One, color);

        // It beats a few times and then glides
        var beat = flap % 7f < 4f ? MathF.Sin(flap * MathHelper.TwoPi) : 0.25f;
        Put(way > 0 ? -2 : -1, 0, 4, 2);
        Put(way > 0 ? 2 : -2, 0, 1, 1);
        for (var side = -1; side <= 1; side += 2)
        {
            for (var i = 1; i <= size; i++)
            {
                // Up and out, and down again at the tips
                var y = (int)MathF.Round(-beat * MathF.Sin(i / (float)size * 2.2f) * size * 0.7f);
                Put(side * i, y, 1, i < size * 0.6f ? 2 : 1);
            }
        }
    }

    /// <summary>
    ///     A pair of eyes in the dark. They open, look around, blink and close.
    /// </summary>
    /// <param name="open">0 to 1.</param>
    public static void Eyes(SpriteBatch batch, Vector2 at, float open, float look, Color color)
    {
        var tall = (int)MathF.Round(3f * open);
        if (tall < 1)
            return;
        for (var side = -1; side <= 1; side += 2)
        {
            var x = (int)MathF.Round(at.X / 2f) * 2 + side * 7 - 2;
            var y = (int)MathF.Round(at.Y / 2f) * 2 - tall;
            batch.Draw(P.Sheets.Pixel, new Rectangle(x - 2, y - 2, 8, tall * 2 + 4), One, P.Additive(color, 0.2f * open));
            batch.Draw(P.Sheets.Pixel, new Rectangle(x, y, 4, tall * 2), One, color * open);
            batch.Draw(P.Sheets.Pixel, new Rectangle(x + (look > 0f ? 2 : 0), y + tall - 1, 2, 2), One, P.Ink * open);
        }
    }

    /// <summary>
    ///     Rays of a low sun, slanting down behind everything.
    /// </summary>
    public static void Rays(SpriteBatch batch, int width, int height, float drift, float time, Color color, float strength)
    {
        for (var i = 0; i < 9; i++)
        {
            var wide = 46f + 70f * P.Hash(i * 7 + 2);
            var x = (P.Hash(i * 13 + 1) * 1.4f - 0.2f) * width - drift * (0.4f + 0.3f * P.Hash(i));
            x = (x % (width * 1.4f) + width * 1.4f) % (width * 1.4f) - width * 0.2f;
            var glow = strength * (0.55f + 0.45f * MathF.Sin(time * (0.2f + 0.2f * P.Hash(i + 3)) + i * 1.9f));
            // Several, one inside the other, so their sides are soft
            for (var k = 0; k < 4; k++)
            {
                var w = wide * (1f - k * 0.22f);
                batch.Draw(P.Sheets.Pixel, new Vector2(x, -height * 0.1f), One, P.Additive(color, glow * 0.045f), 0.36f, new Vector2(0.5f, 0f), new Vector2(w, height * 0.95f), SpriteEffects.None, 0f);
            }
        }
    }
}
