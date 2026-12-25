using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.LoveStory;

/// <summary>
///     Draws the hooded figure of an echo (see <see cref="Echoes" />) out of aurora light: mint at the feet, lilac at the
///     hood, flickering, and coming apart into motes when it goes. Only math and a sprite batch, like
///     <see cref="SkyRiftPainter" />. The figure comes from <c>tools/lovestory/draw_echo.py</c>.
/// </summary>
internal static class EchoPainter
{
    public const int FrameWidth = 24;
    public const int FrameHeight = 30;
    private const int Pixel = 2;

    private static readonly Color Feet = new(96, 224, 176);
    private static readonly Color Hood = new(196, 150, 246);

    /// <param name="feet">The middle of its feet, in the sprite batch's own coordinates.</param>
    /// <param name="facingRight">Which way it looks.</param>
    /// <param name="shown">How visible it is, 0 to 1.</param>
    /// <param name="gone">How much of it has come apart, 0 to 1, from the feet up.</param>
    /// <param name="time">Seconds.</param>
    public static void Draw(SpriteBatch batch, Texture2D sheet, Texture2D white, Vector2 feet, int frame,
        bool facingRight, float shown, float gone, float time)
    {
        if (shown <= 0f || gone >= 1f)
            return;
        var left = (int)feet.X - FrameWidth * Pixel / 2;
        var top = (int)feet.Y - FrameHeight * Pixel;
        var flicker = 0.86f + 0.08f * MathF.Sin(time * 9f) + 0.06f * MathF.Sin(time * 23f);
        var effects = facingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

        for (var row = 0; row < FrameHeight; row++)
        {
            var height = 1f - row / (FrameHeight - 1f); // 0 at the feet, 1 at the hood
            // It goes from the feet up; the row that's going slides away
            var left01 = MathHelper.Clamp((height - gone * 1.35f + 0.35f) / 0.35f, 0f, 1f);
            if (left01 <= 0f)
                continue;
            var opacity = shown * flicker * left01 * 0.95f;
            // A line slips sideways now and then, like a picture that doesn't belong here
            var slip = MathF.Sin(row * 12.9f + MathF.Floor(time * 11f) * 7.7f) > 0.965f ? Pixel * 2 : 0;
            var blown = (int)MathF.Round((1f - left01) * (6f + row % 3 * 4f)) * (row % 2 == 0 ? Pixel : -Pixel);
            var tint = Color.Lerp(Feet, Hood, height) * opacity;
            tint.A = (byte)(tint.A * 0.6f);
            batch.Draw(sheet, new Rectangle(left + slip + blown, top + row * Pixel, FrameWidth * Pixel, Pixel),
                new Rectangle(frame * FrameWidth, row, FrameWidth, 1), tint, 0f, Vector2.Zero, effects, 0f);
        }

        // Motes rising from it, more of them while it goes
        var motes = gone > 0f ? 22 : 7;
        for (var i = 0; i < motes; i++)
        {
            var life = (time * (0.35f + i % 4 * 0.09f) + i * 0.618f) % 1f;
            var x = left + (i * 37 % (FrameWidth - 6) + 3) * Pixel + (int)(MathF.Sin(time * 2f + i) * 4f);
            var y = top + FrameHeight * Pixel - (int)((life * 0.9f + i % 5 * 0.12f) * FrameHeight * Pixel * 1.1f);
            var glow = MathF.Sin(life * MathF.PI) * shown * (gone > 0f ? 1f - gone * 0.6f : 0.55f);
            batch.Draw(white, new Rectangle(x, y, Pixel, Pixel), (i % 2 == 0 ? Feet : Hood) with { A = 0 } * glow);
        }
    }

    /// <summary>
    ///     The page it carries: a small sheet of paper with a glow around it.
    /// </summary>
    public static void DrawPage(SpriteBatch batch, Texture2D white, Vector2 center, float shown)
    {
        if (shown <= 0f)
            return;
        var x = (int)center.X;
        var y = (int)center.Y;
        for (var ring = 4; ring > 0; ring--)
            batch.Draw(white, new Rectangle(x - (3 + ring * 2), y - (4 + ring * 2), 6 + ring * 4, 8 + ring * 4),
                new Color(255, 226, 158, 0) * (shown * 0.09f));
        batch.Draw(white, new Rectangle(x - 3, y - 4, 6, 8), new Color(250, 240, 208) * shown);
        batch.Draw(white, new Rectangle(x - 1, y - 2, 2, 2), new Color(150, 118, 84) * shown);
        batch.Draw(white, new Rectangle(x - 1, y + 2, 4, 1), new Color(150, 118, 84) * shown);
    }
}
