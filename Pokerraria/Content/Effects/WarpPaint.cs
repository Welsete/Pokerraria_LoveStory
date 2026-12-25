using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.Effects;

/// <summary>
///     A place where the picture on the screen bends.
/// </summary>
internal struct Lens
{
    /// <summary>
    ///     <see cref="Wave" />: ripples running away from a point. <see cref="Heat" />: the air trembling over a fire.
    ///     <see cref="Pull" />: everything drawn towards a point (or pushed away). <see cref="Swirl" />: the picture
    ///     turning around a point.
    /// </summary>
    public enum Shape { Wave, Heat, Pull, Swirl }

    public Shape Kind;
    public Vector2 At; // In the picture's pixels
    public float Reach; // How far its edge is, in pixels (for a wave, how far it has run)
    public float Width; // How long each ripple of a wave is, in pixels
    public float Push; // How far it moves the picture, in pixels (for a swirl, how much it turns, in radians)
    public float Flat; // How much shorter than wide it is, 0 for a perfect circle

    /// <summary>
    ///     How far from its middle it still moves anything.
    /// </summary>
    public readonly float Edge => Kind == Shape.Wave ? Reach + Width * 0.3f : Reach;

    /// <summary>
    ///     Which part of the picture is seen at a point: how far from it to look, in pixels.
    /// </summary>
    public readonly Vector2 Bend(float x, float y, float time)
    {
        float dx = x - At.X, dy = (y - At.Y) / (1f - Flat);
        var edge = Edge;
        if (dx > edge || dx < -edge || dy > edge || dy < -edge)
            return Vector2.Zero;
        var away = MathF.Sqrt(dx * dx + dy * dy);
        if (away >= edge || away < 0.5f)
            return Vector2.Zero;
        var r = away / Reach;
        switch (Kind)
        {
            case Shape.Wave:
                var behind = (Reach - away) / Width; // In ripples
                if (behind > 4f)
                    return Vector2.Zero;
                var rise = MathHelper.Clamp((behind + 0.3f) / 0.5f, 0f, 1f);
                var strength = Push * rise * MathF.Exp(-Math.Max(0f, behind) * 0.9f) * Math.Min(1f, away / Width * 2f);
                strength *= MathF.Sin(behind * MathHelper.TwoPi) / away;
                return new Vector2(dx * strength, dy * strength * (1f - Flat));
            case Shape.Heat:
                var fade = 1f - r * r;
                fade *= fade * Push;
                return new Vector2(
                    MathF.Sin(y * 0.052f + time * 6.1f + MathF.Sin(x * 0.021f + time * 1.7f) * 2f) * fade,
                    MathF.Sin(y * 0.034f + x * 0.027f + time * 4.7f) * fade * 0.6f);
            case Shape.Pull:
                var pull = Push * (1f - r) * (1f - r) * 6.75f * r / away; // Strongest a third of the way
                return new Vector2(dx * pull, dy * pull * (1f - Flat));
            default:
                var turn = Push * (1f - r) * (1f - r);
                var (sin, cos) = MathF.SinCos(turn);
                return new Vector2(dx * cos - dy * sin - dx, (dx * sin + dy * cos - dy) * (1f - Flat));
        }
    }
}

/// <summary>
///     Bends the picture on the screen: draws it again over itself on a fine net whose knots look a little to the side,
///     so there's no shader to compile and it's the same on every graphics card. Only math and a graphics device:
///     nothing here knows about the game.
/// </summary>
internal static class WarpPaint
{
    private static readonly BlendState[] Channels =
    [
        new() { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero, ColorWriteChannels = ColorWriteChannels.Red },
        new() { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero, ColorWriteChannels = ColorWriteChannels.Green | ColorWriteChannels.Alpha },
        new() { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero, ColorWriteChannels = ColorWriteChannels.Blue }
    ];

    // What's bright gets dark and what's dark gets bright
    private static readonly BlendState Inverse = new()
    {
        ColorSourceBlend = Blend.InverseDestinationColor, ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero
    };

    // Twice as bright as it was
    private static readonly BlendState Twice = new()
    {
        ColorSourceBlend = Blend.DestinationColor, ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero
    };

    private static BasicEffect _effect;
    private static VertexPositionTexture[] _knots = [];
    private static Vector2[] _bends = [];
    private static int[] _threads = [];

    public static void Unload()
    {
        _effect?.Dispose();
        _effect = null;
        _knots = [];
        _bends = [];
        _threads = [];
    }

    /// <summary>
    ///     Draws the bent parts of a picture over it.
    /// </summary>
    /// <param name="device">Drawing on something as big as the picture, where it already is as it was.</param>
    /// <param name="split">How far apart the colors go where it bends the most (0 to keep them together).</param>
    public static void Bend(GraphicsDevice device, Texture2D picture, ReadOnlySpan<Lens> lenses, float time, float split)
    {
        int width = picture.Width, height = picture.Height;
        var cell = Math.Max(8, height / 130);
        float left = width, top = height, right = 0f, bottom = 0f;
        foreach (var lens in lenses)
        {
            var edge = lens.Edge;
            left = Math.Min(left, lens.At.X - edge);
            right = Math.Max(right, lens.At.X + edge);
            top = Math.Min(top, lens.At.Y - edge * (1f - lens.Flat));
            bottom = Math.Max(bottom, lens.At.Y + edge * (1f - lens.Flat));
        }

        int x0 = Math.Max(0, (int)(left / cell)), x1 = Math.Min((width + cell - 1) / cell, (int)(right / cell) + 1);
        int y0 = Math.Max(0, (int)(top / cell)), y1 = Math.Min((height + cell - 1) / cell, (int)(bottom / cell) + 1);
        int across = x1 - x0 + 1, down = y1 - y0 + 1;
        if (across < 2 || down < 2)
            return;

        var knots = across * down;
        if (_knots.Length < knots)
        {
            _knots = new VertexPositionTexture[knots];
            _bends = new Vector2[knots];
        }

        var threads = (across - 1) * (down - 1) * 6;
        if (_threads.Length < threads)
            _threads = new int[threads];

        var i = 0;
        for (var row = 0; row < down; row++)
        {
            float y = Math.Min(height, (y0 + row) * cell);
            for (var column = 0; column < across; column++, i++)
            {
                float x = Math.Min(width, (x0 + column) * cell);
                var bend = Vector2.Zero;
                foreach (var lens in lenses)
                    bend += lens.Bend(x, y, time);
                _bends[i] = bend;
                _knots[i].Position = new Vector3(x, y, 0f);
            }
        }

        var n = 0;
        for (var row = 0; row < down - 1; row++)
        {
            for (var column = 0; column < across - 1; column++)
            {
                var a = row * across + column;
                // Where nothing moves there's nothing to draw
                if (_bends[a] == Vector2.Zero && _bends[a + 1] == Vector2.Zero && _bends[a + across] == Vector2.Zero && _bends[a + across + 1] == Vector2.Zero)
                    continue;
                _threads[n++] = a;
                _threads[n++] = a + 1;
                _threads[n++] = a + across;
                _threads[n++] = a + 1;
                _threads[n++] = a + across + 1;
                _threads[n++] = a + across;
            }
        }

        if (n == 0)
            return;

        _effect ??= new BasicEffect(device) { TextureEnabled = true };
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0f, width, height, 0f, 0f, 1f);
        _effect.Texture = picture;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        device.SamplerStates[0] = SamplerState.LinearClamp;
        for (var pass = 0; pass < (split > 0f ? 3 : 1); pass++)
        {
            var much = split > 0f ? 1f + (1 - pass) * split : 1f;
            for (i = 0; i < knots; i++)
            {
                ref var knot = ref _knots[i];
                knot.TextureCoordinate = new Vector2((knot.Position.X + _bends[i].X * much) / width, (knot.Position.Y + _bends[i].Y * much) / height);
            }

            device.BlendState = split > 0f ? Channels[pass] : BlendState.Opaque;
            foreach (var part in _effect.CurrentTechnique.Passes)
            {
                part.Apply();
                device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _knots, 0, knots, _threads, 0, n / 3);
            }
        }
    }

    /// <summary>
    ///     Turns the whole picture into its negative, like a photograph's: the frame of an impact.
    /// </summary>
    /// <param name="harsh">How many times the light is doubled first (dark places need more).</param>
    public static void Negative(SpriteBatch batch, Texture2D pixel, int width, int height, int harsh)
    {
        var all = new Rectangle(0, 0, width, height);
        var one = new Rectangle(0, 0, 1, 1);
        for (var i = 0; i < harsh; i++)
        {
            batch.Begin(SpriteSortMode.Deferred, Twice, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
            batch.Draw(pixel, all, one, Color.White);
            batch.End();
        }

        batch.Begin(SpriteSortMode.Deferred, Inverse, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(pixel, all, one, Color.White);
        batch.End();
    }
}
