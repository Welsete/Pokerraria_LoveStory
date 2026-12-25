using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.LoveStory;

/// <summary>
///     Draws the aurora and the crack in the sky in big pixels, like the journal's pictures. Only math and a sprite
///     batch: nothing here knows about the game, so it can be looked at outside of it. The textures come from
///     <c>tools/lovestory/draw_sky.py</c>.
/// </summary>
internal static class SkyRiftPainter
{
    private const int StripColumns = 64;
    private const int StripHeight = 48;
    private const int RiftWidth = 72;
    private const int RiftHeight = 104;
    private const int Motes = 26;

    /// <summary>
    ///     How much of the crack is open in each of its drawings. It opens in jumps, from one to the next.
    /// </summary>
    public static readonly float[] Stages = [0.2f, 0.38f, 0.66f, 1f];

    /// <summary>
    ///     How many screen pixels each pixel of the drawing takes: the screen is about 270 of them tall.
    /// </summary>
    public static int PixelSize(int screenHeight) => Math.Max(2, (int)MathF.Round(screenHeight / 270f));

    /// <summary>
    ///     The curtains of light: a lilac one high up, a green one below it and a faint one in front.
    /// </summary>
    /// <param name="drift">How far the view moved, in drawing pixels, so the curtains slide a little with it.</param>
    /// <param name="time">Seconds.</param>
    /// <param name="strength">0 to 1.</param>
    /// <param name="lift">How much higher than usual they hang, in parts of the screen.</param>
    /// <param name="solid">How much of what's behind them they cover, 0 (pure light) to 1.</param>
    public static void DrawAurora(SpriteBatch batch, Texture2D strips, int width, int height, float drift, float time,
        float strength, float lift = 0f, float solid = 0.55f)
    {
        if (strength <= 0f)
            return;
        var size = PixelSize(height);
        var rows = height / (float)size;
        Curtain(batch, strips, 1, width, size, drift * 0.6f, time * 0.8f, rows * (0.25f - lift), 1.15f, strength * 0.8f, 1.7f, solid);
        Curtain(batch, strips, 0, width, size, drift, time, rows * (0.37f - lift), 1f, strength, 0f, solid);
        Curtain(batch, strips, 0, width, size, drift * 1.5f, time * 1.3f, rows * (0.45f - lift), 0.55f, strength * 0.4f, 4.1f, solid);
    }

    private static void Curtain(SpriteBatch batch, Texture2D strips, int band, int width, int size, float drift,
        float time, float baseRow, float tall, float strength, float seed, float solid)
    {
        var columns = width / size + 2;
        var from = (int)MathF.Floor(drift);
        // Where they're only light, even their white edge takes their color, or it would look like fog
        var tint = Vector3.Lerp(band == 1 ? new Vector3(0.78f, 0.56f, 1f) : new Vector3(0.42f, 1f, 0.8f), Vector3.One,
            Math.Min(1f, solid / 0.4f));
        for (var column = 0; column < columns; column++)
        {
            var n = column + from;
            // Slow waves carry the curtain, small ones ripple it
            var wave = 9f * MathF.Sin(n * 0.021f + time * 0.16f + seed) + 4f * MathF.Sin(n * 0.057f - time * 0.27f + seed * 2f) +
                       1.6f * MathF.Sin(n * 0.19f + time * 0.7f);
            var stretch = 1f + 0.32f * MathF.Sin(n * 0.043f - time * 0.21f + seed) + 0.16f * MathF.Sin(n * 0.13f + time * 0.45f);
            // It thins out here and there, so it never looks like a solid ribbon
            var thick = 0.62f + 0.38f * MathF.Sin(n * 0.026f + time * 0.11f + seed * 3f) * MathF.Sin(n * 0.011f - time * 0.07f);
            var opacity = strength * MathHelper.Clamp(thick, 0.12f, 1f);
            var tallRows = Math.Max(4, (int)MathF.Round(StripHeight * tall * stretch));
            var bottom = (int)MathF.Round(baseRow + wave);

            var source = new Rectangle((n % StripColumns + StripColumns) % StripColumns, band * StripHeight, 1, StripHeight);
            var target = new Rectangle(column * size, (bottom - tallRows) * size, size, tallRows * size);
            // Partly added to the light that's already there, so the stars still show through
            batch.Draw(strips, target, source, new Color(opacity * tint.X, opacity * tint.Y, opacity * tint.Z, opacity * solid));
        }
    }

    /// <summary>
    ///     The crack, with its glow and the motes of light falling out of it.
    /// </summary>
    /// <param name="center">The middle of its top, in screen pixels.</param>
    /// <param name="opened">How much of it is open, 0 to 1, from the top down (see <see cref="Stages" />).</param>
    /// <param name="flash">Extra light while it opens, 0 to 1.</param>
    public static void DrawRift(SpriteBatch batch, Texture2D rift, Texture2D white, Vector2 center, int screenHeight,
        float time, float strength, float opened, float flash)
    {
        var stage = Stages.Length - 1;
        while (stage >= 0 && opened < Stages[stage])
            stage--;
        if (strength <= 0f || stage < 0)
            return;
        var size = PixelSize(screenHeight);
        var x = (int)MathF.Round(center.X / size) * size - RiftWidth / 2 * size;
        var y = (int)MathF.Round(center.Y / size) * size;
        var target = new Rectangle(x, y, RiftWidth * size, RiftHeight * size);
        var source = new Rectangle(0, stage * RiftHeight, RiftWidth, RiftHeight);

        var pulse = 0.72f + 0.14f * MathF.Sin(time * 1.3f) + 0.08f * MathF.Sin(time * 3.1f) + flash * 0.5f;
        var glow = strength * Math.Min(1.4f, pulse);
        batch.Draw(rift, target, source, new Color(glow, glow, glow, 0f));
        batch.Draw(rift, target, source with { X = RiftWidth }, new Color(strength, strength, strength, strength));

        for (var i = 0; i < Motes; i++)
        {
            // Each one falls over and over on its own clock, from its own height on the crack
            var life = (time * (0.05f + i % 5 * 0.012f) + i * 0.377f) % 1f;
            var start = 10f + i * 53 % 80;
            if (start > RiftHeight * opened)
                continue;
            var mx = RiftWidth / 2f - 4f + (i * 31 % 17 - 8) * 0.7f + MathF.Sin(time * 0.8f + i * 2.1f) * 5f * life +
                     (i % 2 == 0 ? 1f : -1f) * life * 16f;
            var my = start + life * (46f + i % 4 * 12f);
            var fade = strength * MathF.Sin(life * MathF.PI) * (0.55f + 0.45f * MathF.Sin(time * 4f + i));
            var tint = i % 3 == 0 ? new Color(255, 236, 184) : i % 3 == 1 ? new Color(150, 240, 200) : new Color(206, 166, 250);
            var dot = i % 7 == 0 ? 2 : 1;
            batch.Draw(white, new Rectangle(x + (int)mx * size, y + (int)my * size, dot * size, dot * size),
                tint with { A = 0 } * Math.Max(0f, fade));
        }
    }

    /// <summary>
    ///     A breath of green and lilac light over the whole sky.
    /// </summary>
    public static void DrawSheen(SpriteBatch batch, Texture2D white, int width, int height, float strength)
    {
        if (strength <= 0f)
            return;
        const int steps = 18;
        for (var i = 0; i < steps; i++)
        {
            var f = i / (steps - 1f);
            var tint = Color.Lerp(new Color(66, 40, 110), new Color(18, 84, 74), f);
            var from = height * i / steps;
            batch.Draw(white, new Rectangle(0, from, width, height * (i + 1) / steps - from),
                tint with { A = 0 } * (strength * 0.34f * (1f - f * 0.6f)));
        }
    }
}
