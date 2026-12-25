using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI.TurnBased;
using Terraria.GameContent;
using Terraria.Graphics.Capture;
using Terraria.Graphics.Effects;

namespace Pokerraria.Content.Effects;

/// <summary>
///     Bends what the local player sees of the world: ripples running from a blow, hot air trembling over a fire, light
///     pulled into a point. The interface stays as it is, and nothing in the world changes. The drawing itself is in
///     <see cref="WarpPaint" />. Distances are in the world's pixels.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class ScreenWarp : ModSystem
{
    private const int MostAtOnce = 10;

    private sealed class Living
    {
        public Lens.Shape Kind;
        public Vector2 At;
        public Entity Follows;
        public float Reach, Width, Push, Flat, Age, Length;
    }

    private static readonly List<Living> Alive = [];
    private static readonly Lens[] Lenses = new Lens[MostAtOnce];
    private static int _negative, _rested;
    private static bool _listening;

    private static bool Off => Main.dedServ || Main.gameMenu || ClientConfig.Instance.ReducedMotion || !ClientConfig.Instance.ScreenWarps;

    public override void Load() => On_FilterManager.EndCapture += BendBeforeTheEnd;

    public override void Unload()
    {
        Listen(false);
        Alive.Clear();
        _negative = 0;
        Main.QueueMainThreadAction(WarpPaint.Unload);
    }

    public override void ClearWorld()
    {
        Alive.Clear();
        _negative = 0;
    }

    public override void OnWorldUnload() => ClearWorld();

    #region What can be asked for

    /// <summary>
    ///     Ripples that run away from a point.
    /// </summary>
    /// <param name="strength">1 for a strong blow, around 0.4 for a light one, 2 for the biggest things there are.</param>
    /// <param name="flat">Up to 0.8 for ripples along the ground, 0 for all around.</param>
    public static void Wave(Vector2 at, float strength = 1f, float flat = 0f)
        => Add(new Living { Kind = Lens.Shape.Wave, At = at, Reach = 260f + 330f * strength, Width = 66f + 40f * strength, Push = 9f + 11f * strength, Flat = flat, Length = 44f + 34f * strength });

    /// <summary>
    ///     The air trembles in a circle for a while.
    /// </summary>
    public static void Heat(Vector2 at, float radius, int ticks, float strength = 1f, Entity follows = null)
        => Add(new Living { Kind = Lens.Shape.Heat, At = at, Follows = follows, Reach = radius, Push = 3.2f * strength, Length = ticks });

    /// <summary>
    ///     Everything around is drawn towards a point, and let go at the end.
    /// </summary>
    public static void Pull(Vector2 at, float radius, int ticks, float strength = 1f, Entity follows = null)
        => Add(new Living { Kind = Lens.Shape.Pull, At = at, Follows = follows, Reach = radius, Push = radius * 0.16f * strength, Length = ticks });

    /// <summary>
    ///     The picture turns around a point and turns back.
    /// </summary>
    public static void Swirl(Vector2 at, float radius, int ticks, float turn = 1.4f, Entity follows = null)
        => Add(new Living { Kind = Lens.Shape.Swirl, At = at, Follows = follows, Reach = radius, Push = turn, Length = ticks });

    /// <summary>
    ///     The world in its negative for a few ticks: the frame of a decisive blow. Never twice in the same second, and
    ///     never for those who turned the game's intense effects off.
    /// </summary>
    public static void Negative(int ticks = 3)
    {
        if (Off || Main.DisableIntenseVisualEffects || _rested < 60)
            return;
        _negative = ticks;
        _rested = 0;
    }

    /// <summary>
    ///     Where a point of the screen (in its own pixels) is in the world right now.
    /// </summary>
    public static Vector2 FromScreen(Vector2 pixel) => Main.screenPosition + Vector2.Transform(pixel, Matrix.Invert(Main.GameViewMatrix.TransformationMatrix));

    private static void Add(Living one)
    {
        if (Off)
            return;
        if (Alive.Count >= MostAtOnce)
            Alive.RemoveAt(0);
        Alive.Add(one);
    }

    #endregion

    public override void PostUpdateEverything()
    {
        if (Off)
        {
            Alive.Clear();
            _negative = 0;
        }

        for (var i = Alive.Count - 1; i >= 0; i--)
        {
            var one = Alive[i];
            if (one.Follows is { active: true } entity)
                one.At = entity.Center;
            if (++one.Age >= one.Length)
                Alive.RemoveAt(i);
        }

        _rested++;
        if (_negative > 0)
            _negative--;
        Listen(Alive.Count > 0 || _negative > 0);
    }

    // The game only draws the world on a picture of its own (which is what gets bent) when someone wants to see it
    private static void Listen(bool on)
    {
        if (on == _listening)
            return;
        _listening = on;
        if (on)
            Filters.Scene.OnPostDraw += Nothing;
        else
            Filters.Scene.OnPostDraw -= Nothing;
    }

    private static void Nothing()
    {
    }

    private static void BendBeforeTheEnd(On_FilterManager.orig_EndCapture orig, FilterManager self, RenderTarget2D finalTexture,
        RenderTarget2D screenTarget1, RenderTarget2D screenTarget2, Color clearColor)
    {
        if (self._captureThisFrame && _listening && !Main.gameMenu && screenTarget1 is { IsDisposed: false } && screenTarget2 is { IsDisposed: false } &&
            !CaptureManager.Instance.IsCapturing)
            Bend(screenTarget1, screenTarget2);
        orig(self, finalTexture, screenTarget1, screenTarget2, clearColor);
    }

    /// <summary>
    ///     Bends a picture of the world, with the help of another one of the same size.
    /// </summary>
    internal static void Bend(RenderTarget2D picture, RenderTarget2D spare)
    {
        var device = Main.instance.GraphicsDevice;
        var batch = Main.spriteBatch;
        var zoom = Main.GameViewMatrix.Zoom.X;
        var count = 0;
        var split = 0f;
        foreach (var one in Alive)
        {
            var t = one.Age / one.Length;
            // Comes and goes smoothly, but a wave starts at its strongest
            var strength = one.Kind == Lens.Shape.Wave ? (1f - t) * (1f - t) : MathF.Sin(MathF.PI * MathF.Pow(t, one.Kind == Lens.Shape.Pull ? 1.5f : 1f));
            var reach = one.Kind == Lens.Shape.Wave ? one.Reach * BattlePaint.OutCubic(t * 0.9f + 0.06f) : one.Reach;
            Lenses[count++] = new Lens
            {
                Kind = one.Kind,
                At = Vector2.Transform(one.At - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix),
                Reach = reach * zoom,
                Width = one.Width * zoom,
                Push = one.Kind == Lens.Shape.Swirl ? one.Push * strength : one.Push * strength * zoom,
                Flat = one.Flat
            };
            if (one.Kind == Lens.Shape.Wave)
                split = 0.3f;
        }

        device.SetRenderTarget(spare);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(picture, Vector2.Zero, Color.White);
        batch.End();
        if (count > 0)
            WarpPaint.Bend(device, picture, Lenses.AsSpan(0, count), Main.GlobalTimeWrappedHourly, split);
        if (_negative > 0)
            WarpPaint.Negative(batch, TextureAssets.MagicPixel.Value, picture.Width, picture.Height, Main.dayTime ? 1 : 2);
        device.SetRenderTarget(picture);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(spare, Vector2.Zero, Color.White);
        batch.End();
    }
}
