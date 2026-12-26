using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Cinema;
using Pokerraria.Content.Configs;
using Pokerraria.Helpers;
using ReLogic.Content;
using Terraria.Graphics.Capture;

namespace Pokerraria.Content.Depth;

/// <summary>
///     Puts a piece of 3D scenery behind Terraria's blocks, in a place of the world: it's painted before each frame and shown
///     over the walls of that place.
/// </summary>
internal sealed class Backdrop(Diorama diorama, float lift = 0f) : IDisposable
{
    private readonly Diorama _diorama = diorama;
    private Vector2 _middle; // Where the middle of the picture is in the world

    /// <summary>
    ///     For what's under the mountain, made of its stones.
    /// </summary>
    public Backdrop() : this(new Diorama(Main.instance.GraphicsDevice, Picture("Gym/Stone")) { Haze = new Color(17, 14, 32), HazeFrom = 260f, HazeTo = 1500f })
    {
    }

    /// <summary>
    ///     A picture of the mod's, ready to be used.
    /// </summary>
    public static Texture2D Picture(string path) => ModContent.Request<Texture2D>("Pokerraria/Assets/" + path, AssetRequestMode.ImmediateLoad).Value;

    /// <summary>
    ///     Whether it's being seen in this frame.
    /// </summary>
    public bool Painted { get; private set; }

    /// <summary>
    ///     Paints this frame's picture. From <c>CheckMonoliths</c>, before anything of the world is drawn.
    /// </summary>
    /// <param name="inside">The place it can be seen in, in the world's pixels.</param>
    /// <param name="origin">Where the 0, 0 of the scenery is in the world.</param>
    /// <param name="paint">Draws what an eye sees.</param>
    public void Paint(Rectangle inside, Vector2 origin, Action<Diorama, Eye> paint)
    {
        Painted = false;
        if (Main.gameMenu || Main.mapFullscreen || inside.IsEmpty || !ClientConfig.Instance.GymScenery || GymScenes.Covers || CaptureManager.Instance.IsCapturing)
            return;

        // The zoom of this frame isn't known yet: a little more than the last one saw is painted
        var seen = new Vector2(Main.screenWidth, Main.screenHeight) / Math.Max(0.1f, Main.GameViewMatrix.Zoom.X) * 1.08f;
        var middle = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        if (middle.X + seen.X * 0.5f < inside.Left || middle.X - seen.X * 0.5f > inside.Right || middle.Y + seen.Y * 0.5f < inside.Top || middle.Y - seen.Y * 0.5f > inside.Bottom)
            return;

        // On the grid of the world's own pixels, so nothing trembles as the camera moves
        const int pixel = Diorama.Pixel;
        _middle = new Vector2(MathF.Round(middle.X / pixel), MathF.Round(middle.Y / pixel)) * pixel;
        int w = Fit(seen.X / pixel, _diorama.Picture?.Width ?? 0), h = Fit(seen.Y / pixel, _diorama.Picture?.Height ?? 0);
        var eye = Eye.Straight(_middle - origin, new Vector2(w, h) * pixel, Eye.Usual, lift);
        _diorama.Begin(eye, w, h);
        paint(_diorama, eye);
        Main.instance.GraphicsDevice.SetRenderTarget(null);
        Painted = true;
    }

    // How many pixels to paint of what's seen. In steps, and as many as the last time while they're enough: the camera gets
    // closer little by little, and each other size is a whole new picture
    private static int Fit(float seen, int had)
    {
        const int step = 64;
        var need = (int)MathF.Ceiling(seen / step) * step;
        return had >= seen && had <= need + step && had % 2 == 0 ? had : need;
    }

    /// <summary>
    ///     Shows it over the walls. From <c>DoDraw_WallsAndBlacks</c>, once they're drawn.
    /// </summary>
    /// <param name="parts">The pieces of the world it's seen in, in its pixels.</param>
    public void Show(IEnumerable<Rectangle> parts)
    {
        if (!Painted || _diorama.Picture is not { IsDisposed: false } picture)
            return;
        const int pixel = Diorama.Pixel;
        var corner = _middle - new Vector2(picture.Width, picture.Height) * pixel * 0.5f;
        var batch = Main.spriteBatch;
        batch.End(out var before);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        foreach (var part in parts)
        {
            int left = Math.Max(0, (int)((part.Left - corner.X) / pixel)), top = Math.Max(0, (int)((part.Top - corner.Y) / pixel));
            int right = Math.Min(picture.Width, (int)((part.Right - corner.X) / pixel)), bottom = Math.Min(picture.Height, (int)((part.Bottom - corner.Y) / pixel));
            if (right > left && bottom > top)
                batch.Draw(picture, corner + new Vector2(left, top) * pixel - Main.screenPosition, new Rectangle(left, top, right - left, bottom - top), Color.White, 0f, Vector2.Zero, pixel, SpriteEffects.None, 0f);
        }

        batch.End();
        batch.Begin(before);
    }

    public void Dispose() => _diorama.Dispose();
}
