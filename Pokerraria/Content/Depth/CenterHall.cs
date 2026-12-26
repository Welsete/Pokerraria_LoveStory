using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.Depth;

/// <summary>
///     The inside of the Pokémon Center: a hall under a vault of glass, with a ward on one side and the room of the PCs on
///     the other. It came from Viridian in one piece, and its back windows still look out on the night it left (see
///     <see cref="CenterView" />). X 0 is the middle of the hall, Y 0 its floor and Z 0 where Terraria's world is. Nothing
///     here knows about the game: it's told what happens.
/// </summary>
internal sealed partial class CenterHall : IDisposable
{
    // What it's made of, in the order of its sheet (tools/center/draw_stuff.py)
    public const Stone Tiles = 0, Panel = (Stone)1, Plaster = (Stone)2, Band = (Stone)3, Steel = (Stone)4, Smooth = (Stone)5, Wood = (Stone)6, Fabric = (Stone)7, Shelf = (Stone)8,
        Leaf = (Stone)9, Rug = (Stone)10, Plain = (Stone)11, Sheet = (Stone)12, Screens = (Stone)13, Signs = (Stone)14, Dark = (Stone)15;

    /// <summary>
    ///     Half of how wide the hall is, and with its two rooms.
    /// </summary>
    public const float Half = 352f, Wing = 512f;

    /// <summary>
    ///     How high the rooms are, how much higher the vault goes over them, and how deep the hall and the rooms are.
    /// </summary>
    public const float Low = -208f, Rise = 304f, Deep = 560f, RoomDeep = 300f;

    private const float Sill = -100f; // Where the great window starts

    // The clock, in the middle of the window
    private static readonly Vector3 Clock = new(0f, -214f, Deep - 14f);

    /// <summary>
    ///     The heart behind the counter.
    /// </summary>
    public static readonly Vector3 HeartAt = new(-8f, -104f, 190f);

    private readonly Diorama.Baked _still, _floor, _lamps, _heart;
    private readonly List<Lamp> _light = [];
    private readonly List<Vector3> _globes = [];
    private readonly Texture2D _glow;
    private readonly Model _loose = new();

    /// <summary>
    ///     What's seen through its glass.
    /// </summary>
    public readonly CenterView View;

    /// <summary>
    ///     In seconds. It's what moves everything.
    /// </summary>
    public float Time;

    /// <summary>
    ///     How bright the heart is, 0 to 1: a little over 0 on a quiet day, and up to 1 with each beat while Joy heals.
    /// </summary>
    public float Beat = 0.2f;

    /// <summary>
    ///     How much of the light is down so the heart is seen, 0 to 1.
    /// </summary>
    public float Dim;

    /// <summary>
    ///     What time the clock shows, in hours. It goes back when it wants to.
    /// </summary>
    public float Hour = 9.1f;

    /// <summary>
    ///     Those who are in it.
    /// </summary>
    public readonly CenterGuests Guests = new();

    public CenterHall(GraphicsDevice device, CenterView view, Texture2D glow)
    {
        (View, _glow) = (view, glow);
        Lights();
        var m = new Model();
        Floor(m);
        _floor = new Diorama.Baked(device, m, Light).Fill();
        m = new Model();
        Walls(m);
        Vault(m);
        Reception(m);
        Waiting(m);
        Corner(m);
        Ward(m);
        Machines(m);
        _still = new Diorama.Baked(device, m, Light).Fill();
        m = new Model();
        Hanging(m);
        _lamps = new Diorama.Baked(device, m, Light).Fill();
        m = new Model();
        Heart(m, Vector3.Zero, 30f, 17f, Plain, new Color(255, 96, 118), 0.9f);
        // Where the light catches its glass
        foreach (var (x, y, w, h) in (ReadOnlySpan<(float, float, float, float)>)[(-17f, -22f, 9f, 5f), (-20f, -16f, 5f, 7f), (9f, -21f, 5f, 4f)])
            m.Quad(new(x, y, -9.5f), new(x + w, y, -9.5f), new(x + w, y + h, -9.5f), new(x, y + h, -9.5f), Plain, new Color(255, 216, 220), Vector2.Zero, Vector2.Zero, 99f, 1f);
        _heart = new Diorama.Baked(device, m, Light).Fill();
    }

    public void Dispose()
    {
        _still.Dispose();
        _floor.Dispose();
        _lamps.Dispose();
        _heart.Dispose();
    }

    private static float Hash(int n) => GUI.TurnBased.BattlePaint.Hash(n);

    private static readonly Color Clear = new(255, 252, 246), Cream = new(250, 238, 222), Coral = new(236, 92, 104), Brass = new(232, 178, 92), Navy = new(96, 108, 164), Mint = new(150, 255, 214), Violet = new(176, 132, 255);

    #region Light

    private void Lights()
    {
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Globe(new Vector3(side * 176f, -318f, 150f));
            Globe(new Vector3(side * 214f, -286f, 400f));
            Globe(new Vector3(side * 432f, -168f, 150f), 0.8f);
        }

        // The aurora comes in through the back
        _light.Add(new Lamp { At = new Vector3(-150f, -330f, Deep + 40f), Color = new Vector3(0.24f, 0.72f, 0.60f), Reach = 210f });
        _light.Add(new Lamp { At = new Vector3(170f, -350f, Deep + 40f), Color = new Vector3(0.50f, 0.32f, 0.86f), Reach = 210f });
        // The machines, the drinks and the ward's window
        _light.Add(new Lamp { At = new Vector3(452f, -110f, 210f), Color = new Vector3(0.14f, 0.46f, 0.52f), Reach = 90f });
        _light.Add(new Lamp { At = new Vector3(306f, -60f, 440f), Color = new Vector3(0.24f, 0.36f, 0.66f), Reach = 80f });
        _light.Add(new Lamp { At = new Vector3(-432f, -140f, 270f), Color = new Vector3(0.26f, 0.42f, 0.56f), Reach = 90f });
        // The heart
        _light.Add(new Lamp { At = HeartAt - new Vector3(0f, 0f, 40f), Color = new Vector3(0.52f, 0.16f, 0.24f), Reach = 90f });
    }

    private void Globe(Vector3 at, float strong = 1f)
    {
        _globes.Add(at);
        _light.Add(new Lamp { At = at + new Vector3(0f, 14f, 0f), Color = new Vector3(0.86f, 0.62f, 0.38f) * strong, Reach = 185f });
    }

    /// <summary>
    ///     The light on a face at a place.
    /// </summary>
    public Vector3 Light(Vector3 at, Vector3 way)
    {
        // What bounces around: everything is clear in here
        var lit = Vector3.Lerp(new Vector3(0.25f, 0.21f, 0.35f), new Vector3(0.40f, 0.37f, 0.52f), -way.Y * 0.5f + 0.5f);
        lit *= 0.86f + 0.22f * Math.Max(0f, -way.Z);
        foreach (var lamp in _light)
        {
            var to = lamp.At - at;
            var away = to.Length();
            var fall = 1f / (1f + away * away / (lamp.Reach * lamp.Reach)) - 0.05f;
            if (fall <= 0f)
                continue;
            var facing = away < 1f ? 1f : Vector3.Dot(way, to / away);
            lit += lamp.Color * (fall * (0.30f + 0.70f * Math.Max(0f, facing)));
        }

        return lit;
    }

    #endregion

    #region What it's made of

    // A flat piece with one part of a stone's picture: from (u0, v0) to (u1, v1), in its pixels
    private static void Part(Model m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Stone stone, Color tint, float u0, float v0, float u1, float v1, float glow = 0f, float cell = 70f)
        => m.Quad(a, b, c, d, stone, tint, new Vector2(u0, u1) / 128f, new Vector2(v0, v1) / 128f, cell, glow);

    // Something flat that looks at the eye
    private static void Front(Model m, float x0, float y0, float x1, float y1, float z, Stone stone, Color tint, float u0, float v0, float u1, float v1, float glow = 0f)
        => Part(m, new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), stone, tint, u0, v0, u1, v1, glow);

    // A strip of the Band along a wall: 0 the heartbeat, 1 the moulding, 2 the skirting and 3 the little hearts
    private static void Strip(Model m, Vector3 from, Vector3 to, float tall, int which, Color tint)
    {
        var down = new Vector3(0f, tall, 0f);
        Part(m, from, to, to + down, from + down, Band, tint, 0f, which * 32f, Vector3.Distance(from, to) / 2f, which * 32f + 31.5f);
    }

    // A wall from the floor up: skirting, panels, the band and, when it goes higher, plaster and little hearts
    private static void Clad(Model m, Vector3 from, Vector3 to, float top)
    {
        Vector3 Up(Vector3 v, float y) => new(v.X, y, v.Z);
        var wide = Vector3.Distance(from, to);
        Strip(m, Up(from, -15f), Up(to, -15f), 15f, 2, Clear);
        Part(m, Up(from, -74f), Up(to, -74f), Up(to, -15f), Up(from, -15f), Panel, Clear, 0f, 2f, wide / 1.5f, 64f);
        Strip(m, Up(from, Sill), Up(to, Sill), 26f, 0, Clear);
        if (top >= Sill)
            return;
        m.Wall(Up(from, top), Up(to, top), Up(to, Sill), Up(from, Sill), Plaster, new Color(246, 226, 222), 60f);
        Strip(m, Up(from, top), Up(to, top), 18f, 3, Clear);
    }

    // A piece of furniture: a body, and a slab of wood over it
    private static void Counter(Model m, float x0, float x1, float z0, float z1, float tall)
    {
        Front(m, x0, -tall, x1, 0f, z0, Panel, new Color(255, 236, 226), 0f, 66f, (x1 - x0) / 1.4f, 124f);
        Strip(m, new Vector3(x0, -tall, z0 - 0.5f), new Vector3(x1, -tall, z0 - 0.5f), 18f, 0, Clear);
        Strip(m, new Vector3(x0, -9f, z0 - 0.5f), new Vector3(x1, -9f, z0 - 0.5f), 9f, 2, Clear);
        foreach (var (x, a, b) in (ReadOnlySpan<(float, float, float)>)[(x0, z1, z0), (x1, z0, z1)])
            Part(m, new(x, -tall, a), new(x, -tall, b), new(x, 0f, b), new(x, 0f, a), Panel, new Color(255, 236, 226), 0f, 66f, (z1 - z0) / 1.4f, 124f);
        m.Box(new Vector3(x0 - 6f, -tall - 6f, z0 - 7f), new Vector3(x1 + 6f, -tall, z1 + 4f), Wood, Wood, Clear, 60f, true);
    }

    // A heart cut out of something thick
    private static void Heart(Model m, Vector3 at, float size, float thick, Stone stone, Color tint, float glow)
    {
        const int n = 28;
        Vector3 Edge(int i, float k, float z)
        {
            var t = MathHelper.TwoPi * i / n;
            var x = 16f * MathF.Pow(MathF.Sin(t), 3f);
            var y = 13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t);
            return at + new Vector3(x * k, -y * k - size * 0.1f, z);
        }

        var one = size / 17f;
        var half = thick / 2f;
        for (var i = 0; i < n; i++)
        {
            // Rounded: the front is smaller than the middle
            Vector3 a = Edge(i, one * 0.72f, -half), b = Edge(i + 1, one * 0.72f, -half), c = Edge(i + 1, one, 0f), d = Edge(i, one, 0f);
            m.Tri(a, b, at + new Vector3(0f, 0f, -half * 1.15f), stone, tint, -Vector3.UnitZ, glow);
            var way = Vector3.Normalize((a + b) * 0.5f - at - new Vector3(0f, 0f, -half * 0.2f));
            m.Tri(a, b, c, stone, tint, way, glow);
            m.Tri(a, c, d, stone, tint, way, glow);
            Vector3 e = Edge(i, one * 0.72f, half), f = Edge(i + 1, one * 0.72f, half);
            m.Tri(d, c, f, stone, tint, way, glow);
            m.Tri(d, f, e, stone, tint, way, glow);
        }
    }

    // A heart cut out of paper: only its front, since there are dozens of them and nobody goes around
    private static void Paper(Model m, Vector3 at, float size, Color tint)
    {
        const int n = 14;
        Vector3 Edge(int i)
        {
            var t = MathHelper.TwoPi * i / n;
            var x = 16f * MathF.Pow(MathF.Sin(t), 3f);
            var y = 13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t);
            return at + new Vector3(x, -y, 0f) * (size / 17f) - new Vector3(0f, size * 0.1f, 0f);
        }

        for (var i = 0; i < n; i++)
            m.Tri(Edge(i), Edge(i + 1), at, Plain, tint, -Vector3.UnitZ, 0.1f);
    }

    private static Vector3 OnVault(float turn, float inset, float z)
    {
        var (sin, cos) = MathF.SinCos(turn);
        return new Vector3(-cos * (Half - inset), Low - sin * (Rise - inset), z);
    }

    // One of the ribs of the vault, as seen from the front and from below
    private static void Rib(Model m, float z, float thick, float deep, Stone stone, Color tint, float from = 0f, float to = MathF.PI)
    {
        const int n = 40;
        for (var i = 0; i < n; i++)
        {
            float a = MathHelper.Lerp(from, to, i / (float)n), b = MathHelper.Lerp(from, to, (i + 1f) / n);
            m.Quad(OnVault(a, -4f, z), OnVault(b, -4f, z), OnVault(b, thick, z), OnVault(a, thick, z), stone, tint, new Vector2(i, i + 1f) * 0.2f, new Vector2(0f, thick / 128f), 90f);
            m.Quad(OnVault(a, thick, z), OnVault(b, thick, z), OnVault(b, thick, z + deep), OnVault(a, thick, z + deep), stone, tint, new Vector2(i, i + 1f) * 0.2f, new Vector2(0f, deep / 128f), 90f);
        }
    }

    private static void Bar(Model m, Vector3 a, Vector3 b, float thick, Stone stone, Color tint, int sides = 4) => Pieces.Tube(m, [a, b], _ => thick, sides, stone, tint);

    #endregion

    #region The building

    private static void Floor(Model m)
    {
        void Lay(float x0, float x1, float z0, float z1)
            => m.Quad(new(x0, 0f, z1), new(x1, 0f, z1), new(x1, 0f, z0), new(x0, 0f, z0), Tiles, Color.White, new Vector2(x0, x1) / 256f, new Vector2(-z1, -z0) / 256f, 46f);
        Lay(-Half, Half, -6f, Deep);
        Lay(-Wing - 150f, -Half, -6f, RoomDeep);
        Lay(Half, Wing + 150f, -6f, RoomDeep);
    }

    private static void Walls(Model m)
    {
        // The back: panels up to the window
        Clad(m, new(-Half, 0f, Deep), new(Half, 0f, Deep), 0f);
        m.Box(new Vector3(-Half, Sill - 7f, Deep - 12f), new Vector3(Half, Sill, Deep), Smooth, Smooth, Cream, 80f);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Vector3 On(float x, float z) => new(side * x, 0f, z);
            // The sides of the hall, past the rooms
            var (near, far) = (On(Half, RoomDeep), On(Half, Deep));
            Clad(m, side < 0f ? near : far, side < 0f ? far : near, Low);
            // The back of the room, and its outer side past the door
            var (inner, outer) = (On(Half, RoomDeep), On(Wing, RoomDeep));
            if (side > 0f)
                Clad(m, inner, outer, Low);
            else
                Window(m, -Wing, -Half);
            (near, far) = (On(Wing, 62f), On(Wing, RoomDeep));
            Clad(m, side < 0f ? near : far, side < 0f ? far : near, Low);
            Clad(m, side < 0f ? On(Wing + 150f, 62f) : On(Wing, 62f), side < 0f ? On(Wing, 62f) : On(Wing + 150f, 62f), Low);
            // Its ceiling
            m.Wall(side < 0f ? new(-Wing - 150f, Low, 0f) : new(Half, Low, 0f), side < 0f ? new(-Half, Low, 0f) : new(Wing + 150f, Low, 0f), side < 0f ? new(-Half, Low, RoomDeep) : new(Wing + 150f, Low, RoomDeep),
                side < 0f ? new(-Wing - 150f, Low, RoomDeep) : new(Half, Low, RoomDeep), Plaster, new Color(226, 206, 214), 60f);
            // The beam and the columns between the room and the hall
            var x0 = side < 0f ? -Half - 14f : Half - 2f;
            m.Box(new Vector3(x0, Low - 2f, 6f), new Vector3(x0 + 16f, Low + 24f, RoomDeep), Smooth, Smooth, Cream, 60f, true);
            var edge = side < 0f ? x0 + 16.5f : x0 - 0.5f;
            Strip(m, new Vector3(edge, Low, side < 0f ? 6f : RoomDeep), new Vector3(edge, Low, side < 0f ? RoomDeep : 6f), 18f, 0, Clear);
            foreach (var z in (ReadOnlySpan<float>)[34f, 164f, RoomDeep - 6f])
                Pillar(m, new Vector3(side * (Half + 6f), 0f, z));
        }

        Clockwork(m);
        Door(m, 196f);
    }

    private static void Pillar(Model m, Vector3 at)
    {
        m.Column(at, 17f, 15f, 12f, 12, Smooth, Brass, 1f, true, Smooth);
        m.Column(at - new Vector3(0f, 12f, 0f), 11f, 10f, 160f, 12, Smooth, Cream, 1f, false);
        m.Column(at - new Vector3(0f, 62f, 0f), 12f, 12f, 26f, 12, Band, Clear, 0.6f, false);
        m.Column(at - new Vector3(0f, 170f, 0f), 11f, 17f, 14f, 12, Smooth, Brass, 1f, false);
    }

    // The ward has a window of its own
    private static void Window(Model m, float x0, float x1)
    {
        const float z = RoomDeep, top = -180f, low = -106f;
        float a = x0 + 26f, b = x1 - 26f;
        Clad(m, new(x0, 0f, z), new(x1, 0f, z), 0f);
        var plaster = new Color(246, 226, 222);
        m.Wall(new(x0, Low, z), new(x1, Low, z), new(x1, top, z), new(x0, top, z), Plaster, plaster, 60f);
        m.Wall(new(x0, top, z), new(a, top, z), new(a, Sill, z), new(x0, Sill, z), Plaster, plaster, 60f);
        m.Wall(new(b, top, z), new(x1, top, z), new(x1, Sill, z), new(b, Sill, z), Plaster, plaster, 60f);
        m.Wall(new(a, low, z), new(b, low, z), new(b, Sill, z), new(a, Sill, z), Plaster, plaster, 60f);
        m.Box(new Vector3(a - 5f, low, z - 12f), new Vector3(b + 5f, low + 6f, z), Wood, Wood, Clear, 60f);
        foreach (var x in (ReadOnlySpan<float>)[a, (a + b) / 2f, b])
            m.Box(new Vector3(x - 3f, top, z - 5f), new Vector3(x + 3f, low, z), Wood, Wood, Clear, 60f);
        m.Box(new Vector3(a - 5f, top - 5f, z - 6f), new Vector3(b + 5f, top + 2f, z), Wood, Wood, Clear, 60f);
        // Curtains, tied to the sides
        Bar(m, new(a - 14f, top - 12f, z - 14f), new(b + 14f, top - 12f, z - 14f), 2.5f, Smooth, Brass);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var x = side < 0f ? a - 6f : b + 6f;
            for (var i = 0; i < 4; i++)
            {
                float p = x - side * i * 7f, q = x - side * (i + 1f) * 7f, foot = low + 14f - i * 9f;
                m.Quad(new(Math.Min(p, q), top - 10f, z - 12f - i % 2 * 5f), new(Math.Max(p, q), top - 10f, z - 12f - (i + 1) % 2 * 5f), new(Math.Max(p, q), foot, z - 12f - (i + 1) % 2 * 5f), new(Math.Min(p, q), foot, z - 12f - i % 2 * 5f), Fabric, new Color(255, 206, 206), new Vector2(0f, 0.06f), new Vector2(0f, 0.7f), 40f);
            }
        }
    }

    // The bars of the great window, and the clock where they meet
    private static void Clockwork(Model m)
    {
        const float z = Deep - 8f;
        var iron = Navy;
        m.Box(new Vector3(-Half, Low - 5f, z - 4f), new Vector3(Half, Low + 5f, z + 4f), Steel, Steel, iron, 80f, true);
        foreach (var x in (ReadOnlySpan<float>)[-264f, -176f, -88f, 88f, 176f, 264f])
            m.Box(new Vector3(x - 3.5f, Low, z - 3f), new Vector3(x + 3.5f, Sill, z + 3f), Steel, Steel, iron, 80f);
        for (var i = 1; i < 8; i++)
        {
            var turn = MathF.PI * i / 8f;
            var (sin, cos) = MathF.SinCos(turn);
            Bar(m, new Vector3(-cos * 48f, Clock.Y - sin * 48f, z), OnVault(turn, 6f, z), i % 2 == 0 ? 4.5f : 3f, Steel, iron);
        }

        // A smaller arch half way
        const int n = 26;
        for (var i = 0; i < n; i++)
        {
            Vector3 At(int k) => new(-MathF.Cos(MathF.PI * k / n) * 196f, Low - MathF.Sin(MathF.PI * k / n) * 170f, z);
            Bar(m, At(i), At(i + 1), 3.5f, Steel, iron);
        }

        // The clock's case
        for (var i = 0; i < 24; i++)
        {
            Vector3 At(int k, float r, float deep) => Clock + new Vector3(MathF.Sin(MathHelper.TwoPi * k / 24f) * r, -MathF.Cos(MathHelper.TwoPi * k / 24f) * r, deep);
            m.Quad(At(i, 58f, 0f), At(i + 1, 58f, 0f), At(i + 1, 50f, -8f), At(i, 50f, -8f), Smooth, Brass, new Vector2(0.1f, 0.2f), new Vector2(0.1f, 0.2f), 90f);
            m.Quad(At(i, 50f, -8f), At(i + 1, 50f, -8f), At(i + 1, 48f, 0f), At(i, 48f, 0f), Smooth, new Color(160, 104, 58), new Vector2(0.1f, 0.2f), new Vector2(0.1f, 0.2f), 90f);
        }

        m.Face(Clock - new Vector3(0f, 0f, 3f), 52f, 28, Signs, Clear, new Vector2(0.75f, 0.25f), 0.238f, 0.6f);
    }

    // The door to the street that isn't there anymore. Someone leaned a chair on it
    private static void Door(Model m, float x)
    {
        const float z = Deep - 3f;
        m.Box(new Vector3(x - 32f, -92f, z - 4f), new Vector3(x + 32f, 0f, z + 3f), Wood, Wood, new Color(186, 150, 156), 60f);
        m.Box(new Vector3(x - 26f, -86f, z - 7f), new Vector3(x + 26f, 0f, z - 4f), Wood, Wood, new Color(255, 214, 196), 60f);
        for (var i = 0; i < 12; i++)
        {
            Vector3 At(int k, float r) => new(x + MathF.Sin(MathHelper.TwoPi * k / 12f) * r, -62f - MathF.Cos(MathHelper.TwoPi * k / 12f) * r, z - 8f);
            m.Tri(At(i, 13f), At(i + 1, 13f), At(0, 0f), Smooth, Brass, -Vector3.UnitZ);
            m.Tri(At(i, 10f) - Vector3.UnitZ, At(i + 1, 10f) - Vector3.UnitZ, At(0, 0f) - Vector3.UnitZ, Plain, new Color(64, 52, 52), -Vector3.UnitZ);
        }

        m.Box(new Vector3(x + 15f, -40f, z - 12f), new Vector3(x + 20f, -34f, z - 7f), Smooth, Smooth, Brass, 60f);
        // The chair
        var chair = new Color(255, 226, 190);
        m.Box(new Vector3(x - 12f, -26f, z - 44f), new Vector3(x + 14f, -21f, z - 18f), Wood, Wood, chair, 60f, true);
        foreach (var (dx, dz) in (ReadOnlySpan<(float, float)>)[(-11f, -43f), (10f, -43f), (-11f, -21f), (10f, -21f)])
            m.Box(new Vector3(x + dx, -21f, z + dz), new Vector3(x + dx + 3f, 0f, z + dz + 3f), Wood, Wood, chair, 60f);
        m.Box(new Vector3(x - 12f, -56f, z - 21f), new Vector3(x + 14f, -44f, z - 17f), Wood, Wood, chair, 60f);
        foreach (var dx in (ReadOnlySpan<float>)[-11f, 10f])
            m.Box(new Vector3(x + dx, -46f, z - 21f), new Vector3(x + dx + 3f, -26f, z - 18f), Wood, Wood, chair, 60f);
    }

    private static void Vault(Model m)
    {
        var iron = new Color(158, 172, 230);
        foreach (var z in (ReadOnlySpan<float>)[130f, 268f, 406f])
            Rib(m, z, 8f, 5f, Steel, iron);
        Rib(m, Deep - 16f, 24f, 16f, Smooth, Cream);
        Rib(m, Deep - 17f, 9f, 1f, Smooth, Coral);
        for (var i = 1; i < 9; i++)
        {
            var turn = MathF.PI * i / 9f;
            Bar(m, OnVault(turn, 2f, 0f), OnVault(turn, 2f, Deep - 10f), i % 3 == 0 ? 3.4f : 2f, Steel, iron);
        }

        // The wall over the rooms, where the glass starts
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            Bar(m, new Vector3(side * (Half - 2f), Low - 3f, 0f), new Vector3(side * (Half - 2f), Low - 3f, Deep), 6f, Smooth, Brass, 6);
        // Paper hearts from one side to the other
        foreach (var (z, high, sag, seed) in (ReadOnlySpan<(float, float, float, int)>)[(70f, -352f, 56f, 0), (290f, -376f, 70f, 7)])
        {
            var reach = (Half - 4f) * MathF.Sqrt(Math.Max(0f, 1f - MathF.Pow((high - Low) / Rise, 2f)));
            Vector3 On(float t) => new(MathHelper.Lerp(-reach, reach, t), high + sag * 4f * t * (1f - t), z);
            const int n = 23;
            for (var i = 0; i < n; i++)
                Bar(m, On(i / (float)n), On((i + 1f) / n), 1.1f, Plain, new Color(120, 104, 140), 3);
            for (var i = 1; i < n; i++)
                Paper(m, On(i / (float)n) + new Vector3(0f, 9f, 0f), 8.5f, ((i + seed) % 4) switch { 0 => Coral, 1 => new Color(255, 214, 140), 2 => new Color(122, 214, 190), _ => new Color(190, 160, 240) });
        }
    }

    #endregion

    #region What's in it

    // Behind Joy: the counter, its screens and what holds the heart
    private static void Reception(Model m)
    {
        const float tall = 46f;
        Counter(m, -168f, 152f, 166f, 214f, tall);
        var top = -tall - 6f;
        // The heart's stand: brass, with a pipe to each side
        var foot = new Vector3(HeartAt.X, top, HeartAt.Z);
        m.Column(foot, 34f, 30f, 8f, 14, Smooth, Cream, 1f, true, Smooth);
        m.Column(foot - new Vector3(0f, 8f, 0f), 22f, 9f, 13f, 12, Smooth, Brass, 1f, true, Smooth);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var bend = Pieces.Bend(foot + new Vector3(side * 28f, -4f, 0f), foot + new Vector3(side * 64f, -46f, 4f), foot + new Vector3(side * 34f, -52f, 0f), 9);
            Pieces.Tube(m, bend, _ => 3f, 6, Smooth, Brass);
            var x = HeartAt.X + side * 96f;
            // A screen on each side, turned to whoever comes
            m.Box(new Vector3(x - 5f, top - 12f, 186f), new Vector3(x + 5f, top, 194f), Smooth, Smooth, Navy, 60f);
            m.Box(new Vector3(x - 27f, top - 50f, 184f), new Vector3(x + 27f, top - 10f, 194f), Smooth, Smooth, new Color(150, 160, 206), 60f);
            Front(m, x - 24f, top - 47f, x + 24f, top - 13f, 183f, Screens, Color.White, side < 0f ? 1f : 65f, 1f, side < 0f ? 63f : 127f, 63f, 0.85f);
        }

        // Towels, a vase and the bell
        for (var i = 0; i < 3; i++)
            m.Box(new Vector3(-152f + i, top - 6f - i * 6f, 176f), new Vector3(-126f - i, top - i * 6f, 200f), Sheet, Sheet, i == 1 ? new Color(255, 214, 220) : Clear, 60f);
        Vase(m, new Vector3(132f, top, 188f), 3);
        m.Column(new Vector3(44f, top, 176f), 7f, 2f, 6f, 10, Smooth, Brass, 1f);
    }

    private static void Vase(Model m, Vector3 at, int seed)
    {
        m.Column(at, 6f, 9f, 18f, 10, Smooth, new Color(150, 200, 232), 1f, false);
        for (var i = 0; i < 7; i++)
        {
            var turn = i * 0.9f + seed;
            var tip = at + new Vector3(MathF.Cos(turn) * (6f + 9f * Hash(i + seed)), -34f - 16f * Hash(i * 3 + seed), MathF.Sin(turn) * 8f);
            Bar(m, at - new Vector3(0f, 14f, 0f), tip, 1f, Leaf, new Color(190, 240, 190), 3);
            m.Boulder(tip, new Vector3(5f), i + seed, Plain, (i % 3) switch { 0 => Coral, 1 => new Color(255, 222, 150), _ => new Color(206, 170, 255) }, null, 0.2f);
        }
    }

    private static void Sofa(Model m, float x0, float x1, float z)
    {
        m.Box(new Vector3(x0, -24f, z), new Vector3(x1, -7f, z + 40f), Fabric, Fabric, Clear, 40f);
        m.Box(new Vector3(x0, -60f, z + 32f), new Vector3(x1, -7f, z + 48f), Fabric, Fabric, new Color(255, 236, 236), 40f);
        foreach (var x in (ReadOnlySpan<float>)[x0 - 12f, x1])
            m.Box(new Vector3(x, -40f, z - 2f), new Vector3(x + 12f, -5f, z + 48f), Fabric, Fabric, new Color(255, 222, 222), 40f);
        foreach (var x in (ReadOnlySpan<float>)[x0 - 9f, x1 + 4f])
            m.Box(new Vector3(x, -6f, z + 2f), new Vector3(x + 5f, 0f, z + 7f), Smooth, Smooth, Brass, 60f);
    }

    private static void Plant(Model m, Vector3 at, float size, int seed, bool long_)
    {
        m.Column(at, 13f * size, 17f * size, 26f * size, 10, Smooth, long_ ? new Color(126, 190, 196) : Coral, 1f, true, Wood);
        var top = at - new Vector3(0f, 24f * size, 0f);
        if (long_)
        {
            for (var i = 0; i < 13; i++)
            {
                var turn = i * 2.4f + seed;
                var far = (22f + 30f * Hash(i + seed * 7)) * size;
                var tall = (84f - far * 0.8f + 26f * Hash(i * 5 + seed)) * size;
                var line = Pieces.Bend(top, top + new Vector3(MathF.Cos(turn) * far * 0.3f, -tall * 0.9f, MathF.Sin(turn) * far * 0.3f), top + new Vector3(MathF.Cos(turn) * far, -tall, MathF.Sin(turn) * far), 6);
                Pieces.Tube(m, line, t => (4.6f - 3.8f * t) * size, 3, Leaf, i % 2 == 0 ? new Color(196, 255, 206) : Clear);
            }

            return;
        }

        for (var i = 0; i < 6; i++)
            m.Boulder(top - new Vector3((Hash(i * 3 + seed) - 0.5f) * 34f, 14f + 34f * Hash(i * 7 + seed), (Hash(i * 5 + seed) - 0.5f) * 26f) * size, new Vector3(19f, 16f, 17f) * size, seed + i, Leaf, i % 2 == 0 ? Clear : new Color(206, 255, 210));
    }

    /// <summary>
    ///     Where the round rug is, and how big.
    /// </summary>
    public static readonly Vector3 RugAt = new(-222f, 0f, 316f);

    public const float RugRadius = 104f;

    // Left of the counter: where people wait
    private static void Waiting(Model m)
    {
        m.Disc(RugAt - new Vector3(0f, 1.5f, 0f), RugRadius, 26, 4, Rug, Color.White);
        Sofa(m, -302f, -170f, 440f);
        foreach (var (x, z) in (ReadOnlySpan<(float, float)>)[(-326f, 356f), (-128f, 372f)])
        {
            m.Column(new Vector3(x, 0f, z), 19f, 20f, 19f, 12, Fabric, new Color(255, 214, 160), 1f, true, Fabric);
            m.Column(new Vector3(x, -1f, z), 20f, 20f, 3f, 12, Smooth, Brass, 1f, false);
        }

        // A low table with magazines
        m.Column(new Vector3(-236f, 0f, 404f), 5f, 5f, 19f, 8, Smooth, Brass, 1f, false);
        m.Column(new Vector3(-236f, -19f, 404f), 27f, 27f, 4f, 14, Wood, Clear, 1f, true, Wood);
        m.Box(new Vector3(-250f, -26f, 396f), new Vector3(-232f, -23f, 408f), Sheet, Sheet, new Color(255, 180, 190), 60f);
        Plant(m, new Vector3(-332f, 0f, 520f), 1.15f, 3, true);
        Plant(m, new Vector3(-122f, 0f, 528f), 0.9f, 11, false);
        // The board with the notices of those who are looking for someone
        const float x0 = -Half + 3f;
        Part(m, new(x0, -176f, 336f), new(x0, -176f, 436f), new(x0, -108f, 436f), new(x0, -108f, 336f), Signs, Clear, 64.5f, 64.5f, 127.5f, 127.5f, 0.1f);
    }

    // Right of it: the map, the drinks and the toys
    private static void Corner(Model m)
    {
        // The map of a place where nobody in here is
        m.Box(new Vector3(96f, -20f, 416f), new Vector3(168f, 0f, 446f), Panel, Wood, Clear, 60f);
        m.Box(new Vector3(88f, -98f, 426f), new Vector3(176f, -18f, 440f), Smooth, Smooth, new Color(150, 160, 206), 60f);
        Front(m, 93f, -93f, 171f, -23f, 425f, Screens, Color.White, 65f, 1f, 127f, 63f, 0.8f);
        // Drinks
        m.Box(new Vector3(276f, -118f, 486f), new Vector3(338f, 0f, 540f), Smooth, Smooth, new Color(92, 128, 206), 60f);
        Front(m, 277f, -117f, 337f, -1f, 485f, Signs, Color.White, 0.5f, 0.5f, 63.5f, 127.5f, 0.55f);
        // Shelves along the wall
        const float x = Half - 26f;
        m.Box(new Vector3(x, -150f, 318f), new Vector3(Half, 0f, 446f), Wood, Wood, new Color(214, 170, 160), 60f);
        Part(m, new(x - 0.6f, -146f, 442f), new(x - 0.6f, -146f, 322f), new(x - 0.6f, -4f, 322f), new(x - 0.6f, -4f, 442f), Shelf, Clear, 0.5f, 0.5f, 127.5f, 127.5f, 0.08f);
        // A mat with toys
        m.Box(new Vector3(158f, -3f, 268f), new Vector3(296f, 0f, 372f), Fabric, Fabric, new Color(150, 170, 255), 40f);
        foreach (var (bx, bz, size, high, hue) in (ReadOnlySpan<(float, float, float, float, int)>)[(268f, 330f, 20f, 0f, 0), (246f, 338f, 20f, 0f, 1), (258f, 334f, 18f, 20f, 2), (176f, 352f, 18f, 0f, 3)])
            m.Box(new Vector3(bx, -high - size - 3f, bz), new Vector3(bx + size, -high - 3f, bz + size), Smooth, Smooth, hue switch { 0 => Coral, 1 => new Color(255, 214, 130), 2 => new Color(126, 214, 190), _ => new Color(180, 150, 240) }, 60f);
        m.Boulder(new Vector3(202f, -14f, 300f), new Vector3(11f), 5, Plain, new Color(255, 150, 140), null, 0f);
        Plant(m, new Vector3(120f, 0f, 530f), 1f, 21, false);
        Plant(m, new Vector3(244f, 0f, 530f), 1.05f, 31, true);
    }

    /// <summary>
    ///     Where someone lies in the ward: the top of each bed.
    /// </summary>
    public static readonly Vector3[] Beds = [new(-424f, -36f, 232f), new(-448f, -36f, 112f)];

    private static void Ward(Model m)
    {
        foreach (var bed in Beds)
        {
            float x0 = bed.X - 46f, x1 = bed.X + 46f, z0 = bed.Z - 22f, z1 = bed.Z + 22f;
            m.Box(new Vector3(x0, -22f, z0), new Vector3(x1, -14f, z1), Smooth, Smooth, Navy, 60f, true);
            m.Box(new Vector3(x0 + 2f, -34f, z0 + 1f), new Vector3(x1 - 2f, -22f, z1 - 1f), Sheet, Sheet, Clear, 40f);
            m.Box(new Vector3(x0 + 32f, -35.5f, z0 - 1f), new Vector3(x1 - 1f, -17f, z1 + 1f), Sheet, Sheet, new Color(176, 226, 232), 40f);
            m.Box(new Vector3(x0 + 5f, -41f, z0 + 6f), new Vector3(x0 + 26f, -33f, z1 - 6f), Smooth, Smooth, Clear, 60f);
            m.Box(new Vector3(x0 - 4f, -56f, z0), new Vector3(x0, 0f, z1), Smooth, Smooth, Cream, 60f, true);
            m.Box(new Vector3(x1, -34f, z0), new Vector3(x1 + 4f, 0f, z1), Smooth, Smooth, Cream, 60f, true);
            // What keeps an eye on whoever is in it
            var s = new Vector3(x1 + 18f, 0f, z1 + 4f);
            m.Column(s, 9f, 3f, 5f, 8, Smooth, Navy, 1f);
            Bar(m, s, s - new Vector3(0f, 84f, 0f), 1.6f, Smooth, new Color(190, 198, 226));
            Bar(m, s - new Vector3(8f, 84f, 0f), s - new Vector3(-8f, 84f, 0f), 1.6f, Smooth, new Color(190, 198, 226));
            m.Box(s + new Vector3(-13f, -80f, -3f), s + new Vector3(-4f, -62f, 1f), Plain, Plain, new Color(196, 240, 232), 60f);
            m.Box(s + new Vector3(-2f, -62f, -5f), s + new Vector3(24f, -40f, 2f), Smooth, Smooth, new Color(150, 160, 206), 60f);
            Front(m, s.X, s.Y - 60f, s.X + 22f, s.Y - 42f, s.Z - 6f, Screens, Color.White, 6f, 14f, 60f, 48f, 0.9f);
        }

        // A lamp and a glass of water by the window
        m.Box(new Vector3(-500f, -44f, 250f), new Vector3(-478f, 0f, 276f), Wood, Wood, Clear, 60f);
        m.Column(new Vector3(-489f, -44f, 262f), 6f, 2f, 10f, 8, Smooth, Brass, 1f);
        m.Column(new Vector3(-489f, -54f, 262f), 12f, 6f, 13f, 10, Plain, new Color(255, 226, 170), 1f, true, Plain);
    }

    // Where the balls go: racks, and the pipes that carry them
    private static void Machines(Model m)
    {
        for (var i = 0; i < 3; i++)
        {
            var x = 368f + i * 47f;
            m.Box(new Vector3(x, -140f, 246f), new Vector3(x + 40f, 0f, 292f), Dark, Dark, new Color(196, 206, 255), 60f);
            m.Box(new Vector3(x - 1f, -144f, 244f), new Vector3(x + 41f, -139f, 292f), Smooth, Smooth, Brass, 60f);
            if (i == 1)
                Front(m, x + 3f, -132f, x + 37f, -100f, 245f, Screens, Color.White, 1f, 65f, 63f, 127f, 0.85f);
            for (var k = i == 1 ? 3 : 0; k < 11; k++)
                m.Box(new Vector3(x + 4f, -132f + k * 12f, 245f), new Vector3(x + 36f, -124f + k * 12f, 246f), Smooth, Smooth, new Color(86, 94, 140), 60f);
        }

        foreach (var x in Pipes)
        {
            var at = new Vector3(x, 0f, 214f);
            m.Column(at, 15f, 13f, 14f, 10, Smooth, Brass, 1f);
            m.Column(new Vector3(x, Low + 14f, 214f), 13f, 15f, 14f, 10, Smooth, Brass, 1f);
            m.Column(at - new Vector3(0f, 100f, 0f), 12f, 12f, 5f, 10, Smooth, Brass, 1f, false);
        }

        // Cables under the ceiling
        for (var i = 0; i < 4; i++)
            Pieces.Tube(m, Pieces.Bend(new Vector3(366f + i * 9f, -144f, 262f), new Vector3(420f, -230f + i * 5f, 250f), new Vector3(504f, -186f + i * 5f, 240f - i * 8f), 10), _ => 2.2f, 5, Plain, (i % 3) switch { 0 => Coral, 1 => new Color(236, 190, 96), _ => new Color(104, 172, 220) });
    }

    private static readonly float[] Pipes = [357f + 26f, 500f];

    private void Hanging(Model m)
    {
        foreach (var at in _globes)
        {
            var roof = MathF.Abs(at.X) > Half ? Low : Low - Rise * MathF.Sqrt(Math.Max(0f, 1f - at.X * at.X / (Half * Half)));
            Bar(m, at - new Vector3(0f, 14f, 0f), new Vector3(at.X, roof, at.Z), 1.4f, Smooth, new Color(190, 146, 86));
            m.Column(at - new Vector3(0f, 11f, 0f), 11f, 4f, 9f, 10, Smooth, Brass, 1f);
            m.Boulder(at, new Vector3(16f, 15f, 16f), 2, Plain, new Color(255, 236, 196), null, 0f, 0.9f);
            m.Column(at + new Vector3(0f, 18f, 0f), 2f, 5f, 4f, 8, Smooth, Brass, 1f, false);
        }
    }

    #endregion
}
