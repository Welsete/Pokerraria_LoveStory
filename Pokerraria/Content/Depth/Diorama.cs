using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.Depth;

/// <summary>
///     A lamp of the 3D scenery.
/// </summary>
internal struct Lamp
{
    public Vector3 At;
    public Vector3 Color; // 1 is as bright as the stone itself
    public float Reach; // Where it's down to half
}

/// <summary>
///     The eye that looks at the 3D scenery. Straight on, everything at a depth of 0 falls exactly where Terraria's own
///     world is; it can also be put anywhere, for the shots of a scene.
/// </summary>
internal struct Eye
{
    public Vector3 At; // Where it is. Straight on, that's Away in front of the world
    public Vector3 To; // What it looks at (only when Free)
    public bool Free;
    public float Tilt; // How much its head leans, in radians
    public Vector2 View; // How much of the world it sees at the distance Away, in the world's pixels
    public float Away;
    public float Lift; // How far over the middle of what it sees it is. What's at a depth of 0 stays where it is

    /// <summary>
    ///     How far from Terraria's world the eye is. The smaller, the more depth is felt.
    /// </summary>
    public const float Usual = 900f;

    /// <param name="lift">How far over the middle it looks from: more of the floor is seen.</param>
    public static Eye Straight(Vector2 middle, Vector2 view, float away = Usual, float lift = 0f) => new() { At = new Vector3(middle.X, middle.Y - lift, -away), View = view, Away = away, Lift = lift };

    public readonly void Matrices(out Matrix view, out Matrix projection)
    {
        // The world's Y goes down, and the eye's goes up
        var flip = Matrix.CreateScale(1f, -1f, 1f);
        var to = Free ? To : At + Vector3.UnitZ;
        var up = Vector3.Up;
        if (Tilt != 0f)
            up = Vector3.TransformNormal(up, Matrix.CreateRotationZ(Tilt));
        // Seen from this side, a right-handed look along +Z has X going left: mirrored back here
        view = flip * Matrix.CreateScale(1f, 1f, -1f) * Matrix.CreateLookAt(new Vector3(At.X, -At.Y, -At.Z), new Vector3(to.X, -to.Y, -to.Z), up);
        const float near = 24f;
        var (half, low) = (View * 0.5f * near / Away, Lift * near / Away);
        projection = Matrix.CreatePerspectiveOffCenter(-half.X, half.X, -half.Y - low, half.Y - low, near, 9000f);
    }

    /// <summary>
    ///     Where something is seen, from -1 to 1 across and down the picture, and how much bigger than in the world. No size
    ///     if it's behind the eye.
    /// </summary>
    public readonly Vector3 See(Vector3 at)
    {
        Matrices(out var view, out var projection);
        var v = Vector4.Transform(new Vector4(at, 1f), view * projection);
        return v.W <= 1f ? Vector3.Zero : new Vector3(v.X / v.W, -v.Y / v.W, Away / v.W);
    }
}

/// <summary>
///     A flat picture that stands in the 3D scenery and always faces the eye: a Pokémon, a flame, a puff of dust.
/// </summary>
internal struct Standee
{
    public Texture2D Picture;
    public Rectangle From;
    public Vector3 At; // Where the point Origin of the picture goes
    public Vector2 Origin;
    public Vector2 Size; // Of each of its pixels
    public Color Tint;
    public bool Mirrored;
    public float Lean;
    public bool Light; // Made of light: added to what's behind, and hides nothing
    public bool Soft; // Half transparent, like dust: hides nothing either
}

/// <summary>
///     Draws 3D scenery as pixel art: on a small picture that is enlarged later, with the light of its lamps already in
///     every corner. Only a graphics device: nothing here knows about the game.
/// </summary>
internal sealed class Diorama : IDisposable
{
    /// <summary>
    ///     How many of the world's pixels each pixel of the picture takes, like everything else in Terraria.
    /// </summary>
    public const int Pixel = 2;

    /// <summary>
    ///     Faces that don't move, with their light in them.
    /// </summary>
    public sealed class Baked(GraphicsDevice device, Model model, Func<Vector3, Vector3, Vector3> light) : IDisposable
    {
        public VertexBuffer Corners;
        public readonly IndexBuffer[] Faces = new IndexBuffer[Model.Kinds];

        public Baked Fill()
        {
            var corners = new VertexPositionColorTexture[Math.Max(1, model.Corners.Count)];
            for (var i = 0; i < model.Corners.Count; i++)
            {
                var c = model.Corners[i];
                corners[i] = new VertexPositionColorTexture(c.At, Shade(c, light), c.Uv);
            }

            Corners = new VertexBuffer(device, VertexPositionColorTexture.VertexDeclaration, corners.Length, BufferUsage.WriteOnly);
            Corners.SetData(corners);
            for (var k = 0; k < Model.Kinds; k++)
            {
                if (model.Faces[k].Count == 0)
                    continue;
                Faces[k] = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, model.Faces[k].Count, BufferUsage.WriteOnly);
                Faces[k].SetData(model.Faces[k].ToArray());
            }

            return this;
        }

        public void Dispose()
        {
            Corners?.Dispose();
            foreach (var faces in Faces)
                faces?.Dispose();
        }
    }

    private readonly GraphicsDevice _device;
    private readonly Texture2D[] _stones;
    private readonly BasicEffect _solid;
    private readonly AlphaTestEffect _cut;
    private VertexPositionColorTexture[] _loose = new VertexPositionColorTexture[1024];
    private int[] _threads = new int[2048];
    private Vector3 _across = Vector3.UnitX;
    private readonly VertexPositionColorTexture[] _card = new VertexPositionColorTexture[4];
    private static readonly short[] CardFaces = [0, 1, 2, 0, 2, 3];

    // Close by every pixel of a stone is seen; far away they melt together instead of sparkling
    private static readonly SamplerState Sharp = new() { Filter = TextureFilter.MinLinearMagPointMipLinear, AddressU = TextureAddressMode.Wrap, AddressV = TextureAddressMode.Wrap, MipMapLevelOfDetailBias = -1.1f };
    private static readonly DepthStencilState Look = new() { DepthBufferEnable = true, DepthBufferWriteEnable = false };
    private static readonly RasterizerState Cut = new() { CullMode = CullMode.None, ScissorTestEnable = true };

    public RenderTarget2D Picture { get; private set; }

    /// <summary>
    ///     Where the eye of this picture is.
    /// </summary>
    public Vector3 EyeAt { get; private set; }

    /// <summary>
    ///     Far things melt into this color.
    /// </summary>
    public Color Haze = new(20, 17, 36);

    public float HazeFrom = 700f, HazeTo = 3000f;

    /// <param name="sheet">The stones, four by four.</param>
    public Diorama(GraphicsDevice device, Texture2D sheet)
    {
        _device = device;
        _stones = new Texture2D[Model.Kinds];
        int cell = sheet.Width / 4;
        var all = new Color[sheet.Width * sheet.Height];
        sheet.GetData(all);
        for (var k = 0; k < _stones.Length; k++)
        {
            var level = new Color[cell * cell];
            for (var y = 0; y < cell; y++)
                Array.Copy(all, (k / 4 * cell + y) * sheet.Width + k % 4 * cell, level, y * cell, cell);
            var stone = new Texture2D(device, cell, cell, true, SurfaceFormat.Color);
            for (int size = cell, mip = 0; size >= 1; size /= 2, mip++)
            {
                stone.SetData(mip, null, level, 0, size * size);
                level = Half(level, size);
            }

            _stones[k] = stone;
        }

        _solid = new BasicEffect(device) { TextureEnabled = true, VertexColorEnabled = true, LightingEnabled = false, World = Matrix.Identity, FogEnabled = true };
        _cut = new AlphaTestEffect(device) { VertexColorEnabled = true, ReferenceAlpha = 100, World = Matrix.Identity, FogEnabled = true };
    }

    private static Color[] Half(Color[] from, int size)
    {
        var half = size / 2;
        var to = new Color[Math.Max(1, half * half)];
        for (var y = 0; y < half; y++)
        {
            for (var x = 0; x < half; x++)
            {
                Color a = from[y * 2 * size + x * 2], b = from[y * 2 * size + x * 2 + 1], c = from[(y * 2 + 1) * size + x * 2], d = from[(y * 2 + 1) * size + x * 2 + 1];
                to[y * half + x] = new Color((a.R + b.R + c.R + d.R) / 4, (a.G + b.G + c.G + d.G) / 4, (a.B + b.B + c.B + d.B) / 4, 255);
            }
        }

        return to;
    }

    public void Dispose()
    {
        Picture?.Dispose();
        _solid.Dispose();
        _cut.Dispose();
        foreach (var stone in _stones)
            stone.Dispose();
    }

    private static Color Shade(in Model.Corner c, Func<Vector3, Vector3, Vector3> light)
    {
        var lit = c.Glow >= 1f ? Vector3.One : Vector3.Lerp(light(c.At, c.Out), Vector3.One, c.Glow);
        return new Color(Math.Min(1f, lit.X) * c.Tint.R / 255f, Math.Min(1f, lit.Y) * c.Tint.G / 255f, Math.Min(1f, lit.Z) * c.Tint.B / 255f);
    }

    /// <summary>
    ///     Gets a small picture of this many pixels ready and starts drawing on it.
    /// </summary>
    public void Begin(Eye eye, int w, int h, Color? empty = null)
    {
        (w, h) = (Math.Clamp(w, 16, 2048), Math.Clamp(h, 16, 2048));
        if (Picture == null || Picture.IsDisposed || Picture.Width != w || Picture.Height != h)
        {
            Picture?.Dispose();
            Picture = new RenderTarget2D(_device, w, h, false, SurfaceFormat.Color, DepthFormat.Depth24);
        }

        _device.SetRenderTarget(Picture);
        _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, empty ?? Haze, 1f, 0);
        EyeAt = eye.At;
        // Flat pictures stand across the way the eye looks
        var look = eye.Free ? eye.To - eye.At : Vector3.UnitZ;
        look.Y = 0f;
        look = look.LengthSquared() > 1f ? Vector3.Normalize(look) : Vector3.UnitZ;
        _across = new Vector3(look.Z, 0f, -look.X);
        eye.Matrices(out var view, out var projection);
        (_solid.View, _solid.Projection) = (_cut.View, _cut.Projection) = (view, projection);
        _solid.FogColor = _cut.FogColor = Haze.ToVector3();
        _solid.FogStart = _cut.FogStart = eye.Away + HazeFrom;
        _solid.FogEnd = _cut.FogEnd = eye.Away + HazeTo;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.BlendState = BlendState.Opaque;
        _device.SamplerStates[0] = Sharp;
    }

    /// <summary>
    ///     From now on only what's lower than this in the picture is drawn, until <see cref="Whole" />: what a floor shows of
    ///     what's over it.
    /// </summary>
    public void Below(Eye eye, Vector3 at)
    {
        var top = (int)MathF.Ceiling((eye.See(at).Y * 0.5f + 0.5f) * Picture.Height);
        top = Math.Clamp(top, 0, Picture.Height - 1);
        _device.ScissorRectangle = new Rectangle(0, top, Picture.Width, Picture.Height - top);
        _device.RasterizerState = Cut;
    }

    public void Whole() => _device.RasterizerState = RasterizerState.CullNone;

    public void Draw(Baked baked, Color tint) => Draw(baked, tint, Matrix.Identity);

    /// <param name="solid">Less than 1 for something polished, that lets what's under it be seen.</param>
    public void Draw(Baked baked, Color tint, Matrix place, float solid = 1f)
    {
        _device.BlendState = solid < 1f ? BlendState.AlphaBlend : BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.SamplerStates[0] = Sharp;
        _device.SetVertexBuffer(baked.Corners);
        _solid.World = place;
        _solid.Alpha = solid;
        _solid.DiffuseColor = tint.ToVector3();
        for (var k = 0; k < Model.Kinds; k++)
        {
            if (baked.Faces[k] is not { } faces)
                continue;
            _solid.Texture = _stones[k];
            _device.Indices = faces;
            _solid.CurrentTechnique.Passes[0].Apply();
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, baked.Corners.VertexCount, 0, faces.IndexCount / 3);
        }

        _solid.World = Matrix.Identity;
        _solid.DiffuseColor = Vector3.One;
        _solid.Alpha = 1f;
        _device.SetVertexBuffer(null);
    }

    /// <summary>
    ///     Draws something that moves, with the light of where it is now.
    /// </summary>
    public void Draw(Model model, Func<Vector3, Vector3, Vector3> light, float glow = 0f)
    {
        if (model.Corners.Count == 0)
            return;
        if (_loose.Length < model.Corners.Count)
            _loose = new VertexPositionColorTexture[model.Corners.Count * 3 / 2];
        for (var i = 0; i < model.Corners.Count; i++)
        {
            var c = model.Corners[i];
            _loose[i] = new VertexPositionColorTexture(c.At, Shade(c, light), c.Uv);
        }

        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.SamplerStates[0] = Sharp;
        for (var k = 0; k < Model.Kinds; k++)
        {
            var faces = model.Faces[k];
            if (faces.Count == 0)
                continue;
            if (_threads.Length < faces.Count)
                _threads = new int[faces.Count * 3 / 2];
            faces.CopyTo(_threads);
            _solid.Texture = _stones[k];
            _solid.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _loose, 0, model.Corners.Count, _threads, 0, faces.Count / 3);
        }
    }

    /// <summary>
    ///     Draws a flat picture standing in the scenery.
    /// </summary>
    public void Draw(Standee s)
    {
        if (s.Picture == null)
            return;
        float left = -s.Origin.X, right = s.From.Width - s.Origin.X, top = -s.Origin.Y, bottom = s.From.Height - s.Origin.Y;
        if (s.Mirrored)
            (left, right) = (-(s.From.Width - s.Origin.X), s.Origin.X);
        var (sin, cos) = MathF.SinCos(s.Lean);

        Vector3 Put(float x, float y)
        {
            x *= s.Size.X;
            y *= s.Size.Y;
            return s.At + _across * (x * cos - y * sin) + new Vector3(0f, x * sin + y * cos, 0f);
        }

        float u0 = s.From.Left / (float)s.Picture.Width, u1 = s.From.Right / (float)s.Picture.Width, v0 = s.From.Top / (float)s.Picture.Height, v1 = s.From.Bottom / (float)s.Picture.Height;
        if (s.Mirrored)
            (u0, u1) = (u1, u0);
        _card[0] = new VertexPositionColorTexture(Put(left, top), s.Tint, new Vector2(u0, v0));
        _card[1] = new VertexPositionColorTexture(Put(right, top), s.Tint, new Vector2(u1, v0));
        _card[2] = new VertexPositionColorTexture(Put(right, bottom), s.Tint, new Vector2(u1, v1));
        _card[3] = new VertexPositionColorTexture(Put(left, bottom), s.Tint, new Vector2(u0, v1));
        Card(s.Picture, s.Light, s.Soft);
    }

    private void Card(Texture2D picture, bool light, bool soft = false)
    {
        _device.SamplerStates[0] = SamplerState.PointClamp;
        if (light || soft)
        {
            _device.BlendState = light ? BlendState.Additive : BlendState.AlphaBlend;
            _device.DepthStencilState = Look;
            _solid.Texture = picture;
            _solid.FogEnabled = false;
            _solid.CurrentTechnique.Passes[0].Apply();
        }
        else
        {
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.Default;
            _cut.Texture = picture;
            _cut.CurrentTechnique.Passes[0].Apply();
        }

        _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _card, 0, 4, CardFaces, 0, 2);
        _solid.FogEnabled = true;
    }

    /// <summary>
    ///     A piece of light with four corners, each as bright as asked: the beams that come in from above.
    /// </summary>
    public void Ray(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color top, Color bottom)
    {
        _card[0] = new VertexPositionColorTexture(a, top, Vector2.Zero);
        _card[1] = new VertexPositionColorTexture(b, top, Vector2.Zero);
        _card[2] = new VertexPositionColorTexture(c, bottom, Vector2.Zero);
        _card[3] = new VertexPositionColorTexture(d, bottom, Vector2.Zero);
        Card(_stones[(int)Stone.Plain], true);
    }

    /// <summary>
    ///     A long piece of light with a picture on it that repeats itself along the way, like a curtain of the aurora.
    /// </summary>
    /// <param name="edges">From one end to the other: its top, its bottom, how much of the picture goes by and its color.</param>
    /// <param name="v0">Which part of the picture's height it shows, from here...</param>
    /// <param name="v1">...to here. In whole pictures.</param>
    public void Ribbon(Texture2D picture, ReadOnlySpan<(Vector3 Top, Vector3 Bottom, float U, Color Tint)> edges, float v0, float v1)
    {
        if (edges.Length < 2)
            return;
        if (_loose.Length < edges.Length * 2)
            _loose = new VertexPositionColorTexture[edges.Length * 3];
        for (var i = 0; i < edges.Length; i++)
        {
            var (top, bottom, u, tint) = edges[i];
            _loose[i * 2] = new VertexPositionColorTexture(top, tint, new Vector2(u, v0));
            _loose[i * 2 + 1] = new VertexPositionColorTexture(bottom, tint, new Vector2(u, v1));
        }

        _device.SamplerStates[0] = SamplerState.PointWrap;
        _device.BlendState = BlendState.Additive;
        _device.DepthStencilState = Look;
        _solid.Texture = picture;
        _solid.FogEnabled = false;
        _solid.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _loose, 0, edges.Length * 2 - 2);
        _solid.FogEnabled = true;
    }

    /// <summary>
    ///     A soft dark patch on the ground under something.
    /// </summary>
    public void Shadow(Texture2D glow, Vector3 at, float wide, float strength)
    {
        var tint = new Color(0, 0, 0) * strength;
        tint.A = (byte)(255 * strength);
        _card[0] = new VertexPositionColorTexture(at + new Vector3(-wide, 0f, wide * 0.6f), tint, new Vector2(0f, 0f));
        _card[1] = new VertexPositionColorTexture(at + new Vector3(wide, 0f, wide * 0.6f), tint, new Vector2(1f, 0f));
        _card[2] = new VertexPositionColorTexture(at + new Vector3(wide, 0f, -wide * 0.6f), tint, new Vector2(1f, 1f));
        _card[3] = new VertexPositionColorTexture(at + new Vector3(-wide, 0f, -wide * 0.6f), tint, new Vector2(0f, 1f));
        _device.SamplerStates[0] = SamplerState.PointClamp;
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = Look;
        _solid.Texture = glow;
        _solid.FogEnabled = false;
        _solid.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _card, 0, 4, CardFaces, 0, 2);
        _solid.FogEnabled = true;
    }
}
