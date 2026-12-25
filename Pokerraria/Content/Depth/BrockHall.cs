using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

/// <summary>
///     The mountain behind Brock's hall: a round arena carved in the rock, with stands around it, columns, fires, a hole in
///     the roof that lets the light in and, at the back, the great gate. X 0 is the middle of the hall, Y 0 its floor and
///     Z 0 where Terraria's world is. Nothing here knows about the game: it's told what happens.
/// </summary>
internal sealed partial class BrockHall : IDisposable
{
    /// <summary>
    ///     How tall the hall these measures are for is, in the world's pixels.
    /// </summary>
    public const float DrawnFor = 640f;

    // Where things are, for a hall of that height
    public const float ArenaZ = 430f, ArenaRadius = 290f, GateZ = 1080f, GateHalf = 190f, GateFoot = -90f, GateTop = -520f, RoofY = -1180f, RoofHole = 230f;

    private readonly Diorama.Baked _still, _near, _ruin;
    private readonly Diorama.Baked[] _pillars = new Diorama.Baked[2], _stubs = new Diorama.Baked[2];
    private readonly List<Lamp> _lamps = [];
    private readonly List<(Vector3 At, float Size)> _fires = [];
    private readonly Texture2D _glow, _motes;

    /// <summary>
    ///     How big this hall is next to the one the measures are for.
    /// </summary>
    public readonly float Scale;

    /// <summary>
    ///     The light that comes in through the roof.
    /// </summary>
    public Vector3 Sky = new(0.62f, 0.66f, 0.84f);

    private readonly Vector3 _skyBaked;

    /// <param name="height">How tall the hall is, in the world's pixels.</param>
    /// <param name="glow">A soft round light.</param>
    /// <param name="motes">The sheet of <see cref="Motes" />.</param>
    public BrockHall(GraphicsDevice device, float height, Texture2D glow, Texture2D motes)
    {
        Scale = height / DrawnFor;
        (_glow, _motes) = (glow, motes);
        _skyBaked = Sky;
        var m = new Model();
        Lights();
        Ground(m);
        Stands(m);
        Columns(m);
        Facade(m);
        Cave(m);
        _still = new Diorama.Baked(device, m, Light).Fill();
        m = new Model();
        Near(m);
        _near = new Diorama.Baked(device, m, Light).Fill();
        m = new Model();
        Ruin(m);
        _ruin = new Diorama.Baked(device, m, Light).Fill();
        for (var i = 0; i < 2; i++)
        {
            var side = i * 2 - 1;
            m = new Model();
            Column(m, PillarAt(side), PillarRadius, 640 + side);
            Bowl(m, _fires[PillarFires[i]].At, _fires[PillarFires[i]].Size);
            _pillars[i] = new Diorama.Baked(device, m, Light).Fill();
            m = new Model();
            Stub(m, side);
            _stubs[i] = new Diorama.Baked(device, m, Light).Fill();
        }

        SetUp(device);
    }

    public void Dispose()
    {
        _still.Dispose();
        _near.Dispose();
        _ruin.Dispose();
        for (var i = 0; i < 2; i++)
        {
            _pillars[i].Dispose();
            _stubs[i].Dispose();
        }

        foreach (var leaf in _leaves)
            leaf?.Dispose();
    }

    private static float Hash(int n) => GUI.TurnBased.BattlePaint.Hash(n);

    private static readonly Color Pale = new(236, 234, 240), Warm = new(250, 236, 222), Deep = new(196, 190, 214);

    #region Light

    private static readonly Vector3 Fire = new(1.15f, 0.66f, 0.3f);

    private void Lights()
    {
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Brazier(new Vector3(side * 640f, -250f, 176f), 1f);
            Brazier(new Vector3(side * 900f, -300f, 590f), 1.1f);
            Brazier(new Vector3(side * 336f, -196f, 960f), 1.5f);
            Brazier(new Vector3(side * 330f, -560f, 470f), 0.9f);
        }

        // The mountain over the gate catches a little of the fires
        _lamps.Add(new Lamp { At = new Vector3(-40f, -760f, 900f), Color = new Vector3(0.72f, 0.5f, 0.36f), Reach = 170f });
        // Crystals at the foot of the cliffs
        _lamps.Add(new Lamp { At = new Vector3(-980f, -60f, 860f), Color = new Vector3(0.5f, 0.3f, 0.95f), Reach = 170f });
        _lamps.Add(new Lamp { At = new Vector3(1010f, -60f, 820f), Color = new Vector3(0.2f, 0.6f, 0.95f), Reach = 170f });
        _lamps.Add(new Lamp { At = new Vector3(560f, -40f, 1010f), Color = new Vector3(0.5f, 0.3f, 0.95f), Reach = 120f });
    }

    private void Brazier(Vector3 at, float size)
    {
        _fires.Add((at, size));
        _lamps.Add(new Lamp { At = at - new Vector3(0f, 26f * size, 16f), Color = Fire * (0.9f + 0.25f * size), Reach = 190f * size });
    }

    /// <summary>
    ///     The light on a face at a place.
    /// </summary>
    public Vector3 Light(Vector3 at, Vector3 way)
    {
        // What bounces around in the cave: cold from above, almost nothing from below
        var up = -way.Y * 0.5f + 0.5f;
        var lit = Vector3.Lerp(new Vector3(0.13f, 0.11f, 0.2f), new Vector3(0.27f, 0.27f, 0.4f), up);
        // Faces that look at the eye are a little clearer than those on the side
        lit *= 0.86f + 0.22f * Math.Max(0f, -way.Z);
        foreach (var lamp in _lamps)
        {
            var to = lamp.At - at;
            var away = to.Length();
            if (away > lamp.Reach * 5f)
                continue;
            var fall = 1f / (1f + away * away / (lamp.Reach * lamp.Reach)) - 0.038f;
            if (fall <= 0f)
                continue;
            lit += lamp.Color * fall * (0.22f + 0.78f * Math.Max(0f, Vector3.Dot(way, to / Math.Max(1f, away))));
        }

        // The column of light under the hole in the roof
        var off = new Vector2(at.X, at.Z - ArenaZ).Length();
        var beam = MathHelper.Clamp(1.35f - off / 330f, 0f, 1f) * (0.25f + 0.75f * Math.Max(0f, -way.Y));
        lit += _skyBaked * beam * 1.05f;
        return lit;
    }

    #endregion

    #region What doesn't move

    private static void Floor(Model m, float x0, float x1, float z0, float z1, float y, Stone stone, Color tint, float cell = 100f, float grain = Model.Grain)
        => m.Wall(new(x0, y, z1), new(x1, y, z1), new(x1, y, z0), new(x0, y, z0), stone, tint, cell, grain, new Vector2(x0, -z1) / grain);

    private static void Ground(Model m)
    {
        Floor(m, -1900f, 1900f, -80f, GateZ, 0f, Stone.Slabs, Pale, 90f);
        // Two low steps up to the arena, and its carved floor
        m.Column(new Vector3(0f, 0f, ArenaZ), ArenaRadius + 46f, ArenaRadius + 46f, 8f, 30, Stone.Block, Warm, 14f);
        m.Column(new Vector3(0f, 0f, ArenaZ), ArenaRadius + 14f, ArenaRadius + 14f, 17f, 30, Stone.Block, Warm, 14f);
        const float r = ArenaRadius;
        m.Disc(new Vector3(0f, -18.5f, ArenaZ), r, 36, 5, Stone.Ring, Warm);
        // Rubble along the way
        for (var i = 0; i < 26; i++)
        {
            var x = (Hash(i * 3) - 0.5f) * 3000f;
            var z = 70f + Hash(i * 7 + 1) * 860f;
            if (new Vector2(x, z - ArenaZ).Length() < ArenaRadius + 80f || (MathF.Abs(x) < 300f && z > 700f))
                continue;
            var size = 9f + 26f * Hash(i * 11 + 2);
            m.Boulder(new Vector3(x, -size * 0.45f, z), new Vector3(size, size * 0.8f, size), i, Stone.Rock, Pale);
        }
    }

    /// <summary>
    ///     How many rows of stands there are, and where each one is.
    /// </summary>
    public const int Rows = 4;

    private const float StandFrom = 0.12f, StandTo = 0.92f; // Radians, from the side towards the gate

    public static float RowRadius(int row) => 440f + row * 74f;

    public static float RowHeight(int row) => 44f + row * 48f;

    /// <summary>
    ///     A seat of the stands.
    /// </summary>
    /// <param name="side">-1 on the left, 1 on the right.</param>
    /// <param name="along">0 by the entrance, 1 by the gate.</param>
    public static Vector3 Seat(int side, int row, float along)
    {
        var (sin, cos) = MathF.SinCos(MathHelper.Lerp(StandFrom, StandTo, along));
        var r = RowRadius(row) + 34f;
        return new Vector3(side * cos * r, -RowHeight(row), ArenaZ + sin * r);
    }

    private static void Stands(Model m)
    {
        const int parts = 9;
        for (var side = -1; side <= 1; side += 2)
        {
            for (var row = 0; row < Rows; row++)
            {
                for (var i = 0; i < parts; i++)
                {
                    float t0 = i / (float)parts, t1 = (i + 1) / (float)parts;
                    Vector3 P(float r, float t, float y)
                    {
                        var (sin, cos) = MathF.SinCos(MathHelper.Lerp(StandFrom, StandTo, t));
                        return new Vector3(side * cos * r, y, ArenaZ + sin * r);
                    }

                    // On the left everything is seen the other way around
                    if (side < 0)
                        (t0, t1) = (t1, t0);
                    float inner = RowRadius(row), outer = row == Rows - 1 ? inner + 96f : RowRadius(row + 1) + 2f, top = -RowHeight(row), low = row == 0 ? 0f : -RowHeight(row - 1);
                    var u = new Vector2(t1, t0) * 2.2f;
                    m.Quad(P(inner, t1, top), P(inner, t0, top), P(inner, t0, low), P(inner, t1, low), row % 2 == 0 ? Stone.Frieze : Stone.Bricks, Warm, u, new Vector2(0f, row % 2 == 0 ? 1f : 0.19f), 80f);
                    m.Quad(P(outer, t1, top), P(outer, t0, top), P(inner, t0, top), P(inner, t1, top), Stone.Slabs, Pale, u, new Vector2(0f, 0.3f), 80f);
                }

                // The end by the entrance, seen from the front
                Vector3 E(float r, float y)
                {
                    var (sin, cos) = MathF.SinCos(StandFrom);
                    return new Vector3(side * cos * r, y, ArenaZ + sin * r);
                }

                float a = RowRadius(row), b = row == Rows - 1 ? a + 96f : RowRadius(row + 1);
                if (side > 0)
                    m.Wall(E(a, -RowHeight(row)), E(b, -RowHeight(row)), E(b, 0f), E(a, 0f), Stone.Block, Warm, 60f, 96f);
                else
                    m.Wall(E(b, -RowHeight(row)), E(a, -RowHeight(row)), E(a, 0f), E(b, 0f), Stone.Block, Warm, 60f, 96f);
            }
        }
    }

    /// <summary>
    ///     The columns that can fall: the two in front, each with its fire.
    /// </summary>
    /// <param name="side">-1 for the one on the left, 1 for the one on the right.</param>
    public static Vector3 PillarAt(int side) => new(side * 640f, 0f, 240f);

    private const float PillarRadius = 44f;

    // Their fires, first the one on the left (see Lights)
    private static readonly int[] PillarFires = [0, 4];

    private static void Columns(Model m)
    {
        foreach (var (x, z, r) in (ReadOnlySpan<(float, float, float)>)[(900f, 660f, 52f), (1230f, 330f, 56f)])
        {
            for (var side = -1; side <= 1; side += 2)
                Column(m, new Vector3(side * x, 0f, z), r, (int)x + side);
        }
    }

    private static void Column(Model m, Vector3 foot, float r, int seed)
    {
        m.Box(foot + new Vector3(-r * 1.6f, -34f, -r * 1.6f), foot + new Vector3(r * 1.6f, 0f, r * 1.6f), Stone.Block, Stone.Slabs, Warm, 60f, grain: 110f);
        m.Column(foot - new Vector3(0f, 34f, 0f), r * 1.24f, r * 1.1f, 20f, 12, Stone.Block, Warm, 6f);
        m.Column(foot - new Vector3(0f, 54f, 0f), r, r * 0.88f, 720f, 14, Stone.Shaft, Pale, 2f, false);
        m.Column(foot - new Vector3(0f, 770f, 0f), r * 0.9f, r * 1.5f, 46f, 12, Stone.Frieze, Warm, 4f);
        m.Box(foot + new Vector3(-r * 1.8f, -870f, -r * 1.8f), foot + new Vector3(r * 1.8f, -814f, r * 1.8f), Stone.Block, Stone.Slabs, Warm, 60f, true, 110f);
        // The living rock takes over from there
        m.Boulder(foot - new Vector3(0f, 1010f, 0f), new Vector3(r * 3f, 220f, r * 3f), seed, Stone.Rock, Deep, rough: 0.2f);
    }

    // What's left of the column once it fell: its foot, and its head hanging from the roof
    private static void Stub(Model m, int side)
    {
        const float r = PillarRadius;
        var foot = PillarAt(side);
        m.Box(foot + new Vector3(-r * 1.6f, -34f, -r * 1.6f), foot + new Vector3(r * 1.6f, 0f, r * 1.6f), Stone.Block, Stone.Slabs, Warm, 60f, grain: 110f);
        m.Column(foot - new Vector3(0f, 34f, 0f), r * 1.24f, r * 1.1f, 20f, 12, Stone.Block, Warm, 6f);
        Broken(m, foot - new Vector3(0f, 54f, 0f), r, -62f, 3);
        Broken(m, foot - new Vector3(0f, 774f, 0f), r * 0.88f, 150f, 8);
        m.Column(foot - new Vector3(0f, 770f, 0f), r * 0.9f, r * 1.5f, 46f, 12, Stone.Frieze, Warm, 4f);
        m.Box(foot + new Vector3(-r * 1.8f, -870f, -r * 1.8f), foot + new Vector3(r * 1.8f, -814f, r * 1.8f), Stone.Block, Stone.Slabs, Warm, 60f, true, 110f);
        m.Boulder(foot - new Vector3(0f, 1010f, 0f), new Vector3(r * 3f, 220f, r * 3f), 640 + side, Stone.Rock, Deep, rough: 0.2f);
        for (var i = 0; i < 12; i++)
        {
            var size = 10f + 24f * Hash(i * 5 + 410);
            m.Boulder(foot + new Vector3((Hash(i * 3 + 410) - 0.5f) * 300f, -size * 0.35f, (Hash(i * 7 + 410) - 0.5f) * 190f), new Vector3(size, size * 0.8f, size), i + 410, i % 3 == 0 ? Stone.Block : Stone.Rock, Pale);
        }
    }

    // A piece of column that ends in points, upwards or downwards
    private static void Broken(Model m, Vector3 from, float r, float tall, int seed)
    {
        const int sides = 14;
        for (var i = 0; i < sides; i++)
        {
            Vector3 Edge(int n, bool end)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * (n + 0.5f) / sides);
                return from + new Vector3(cos * r, end ? tall * (0.45f + 0.9f * Hash(n % sides * 3 + seed)) : 0f, sin * r);
            }

            if (tall < 0f)
                m.Quad(Edge(i, true), Edge(i + 1, true), Edge(i + 1, false), Edge(i, false), Stone.Shaft, Pale, new Vector2(i, i + 1) / 7f, new Vector2(0f, 0.3f));
            else
                m.Quad(Edge(i, false), Edge(i + 1, false), Edge(i + 1, true), Edge(i, true), Stone.Shaft, Pale, new Vector2(i, i + 1) / 7f, new Vector2(0f, 0.5f));
            m.Tri(Edge(i, true), Edge(i + 1, true), from + new Vector3(0f, tall * 0.3f, 0f), Stone.Rock, Pale, tall < 0f ? -Vector3.UnitY : Vector3.UnitY);
        }
    }

    private void Facade(Model m)
    {
        // The stairs, and the landing before the gate
        for (var i = 0; i < 6; i++)
            m.Box(new Vector3(-250f + i * 6f, -(i + 1) * 15f, 800f + i * 32f), new Vector3(250f - i * 6f, 0f, GateZ), Stone.Bricks, Stone.Slabs, Warm, 70f, grain: 150f);
        for (var side = -1; side <= 1; side += 2)
            m.Box(new Vector3(side < 0 ? -300f : 250f, -112f, 830f), new Vector3(side < 0 ? -250f : 300f, 0f, GateZ), Stone.Block, Stone.Slabs, Warm, 70f, grain: 110f);

        // The wall around the gate
        const float far = 1900f;
        for (var side = -1; side <= 1; side += 2)
        {
            float x0 = side < 0 ? -far : GateHalf, x1 = side < 0 ? -GateHalf : far;
            m.Wall(new(x0, -300f, GateZ), new(x1, -300f, GateZ), new(x1, 0f, GateZ), new(x0, 0f, GateZ), Stone.Bricks, Pale, 100f, start: new Vector2(x0 / Model.Grain, 0f));
            m.Quad(new(x0, -400f, GateZ - 6f), new(x1, -400f, GateZ - 6f), new(x1, -300f, GateZ - 6f), new(x0, -300f, GateZ - 6f), Stone.Frieze, Warm, new Vector2(x0, x1) / 128f, new Vector2(0f, 1f), 90f);
            m.Wall(new(x0, RoofY - 60f, GateZ), new(x1, RoofY - 60f, GateZ), new(x1, -400f, GateZ), new(x0, -400f, GateZ), Stone.Bricks, Pale, 120f, start: new Vector2(x0 / Model.Grain, 0f));
            // Pillars of the gate, with their own caps
            float p0 = side < 0 ? -GateHalf - 84f : GateHalf, p1 = side < 0 ? -GateHalf : GateHalf + 84f;
            m.Box(new Vector3(p0, GateTop - 10f, GateZ - 60f), new Vector3(p1, 0f, GateZ), Stone.Shaft, Stone.Slabs, Warm, 70f);
            m.Box(new Vector3(p0 - 12f, GateTop - 46f, GateZ - 74f), new Vector3(p1 + 12f, GateTop - 10f, GateZ), Stone.Block, Stone.Slabs, Warm, 60f, true, 110f);
            // Banners
            var bx = side * 440f;
            m.Quad(new(bx - 62f, -660f, GateZ - 20f), new(bx + 62f, -660f, GateZ - 20f), new(bx + 62f, -416f, GateZ - 26f), new(bx - 62f, -416f, GateZ - 26f), Stone.Cloth, Color.White, new Vector2(0f, 1f), new Vector2(0f, 1f), 40f);
        }

        m.Wall(new(-GateHalf, RoofY - 60f, GateZ), new(GateHalf, RoofY - 60f, GateZ), new(GateHalf, GateTop, GateZ), new(-GateHalf, GateTop, GateZ), Stone.Bricks, Pale, 100f);
        // A lintel, and over it the mountain
        const float w = GateHalf + 130f;
        m.Quad(new(-w, GateTop - 130f, GateZ - 80f), new(w, GateTop - 130f, GateZ - 80f), new(w, GateTop - 46f, GateZ - 80f), new(-w, GateTop - 46f, GateZ - 80f), Stone.Frieze, Warm, new Vector2(-2.5f, 2.5f), new Vector2(0f, 1f), 70f);
        m.Quad(new(-w, GateTop - 130f, GateZ), new(w, GateTop - 130f, GateZ), new(w, GateTop - 130f, GateZ - 80f), new(-w, GateTop - 130f, GateZ - 80f), Stone.Slabs, Warm, new Vector2(0f, 3f), new Vector2(0f, 0.4f));
        m.Quad(new(-w, GateTop - 46f, GateZ - 80f), new(w, GateTop - 46f, GateZ - 80f), new(w, GateTop - 46f, GateZ), new(-w, GateTop - 46f, GateZ), Stone.Block, Warm, new Vector2(0f, 6f), new Vector2(0f, 1f));
        var foot = GateTop - 130f;
        foreach (var (x, half, tall, z, seed) in (ReadOnlySpan<(float, float, float, float, int)>)[(-190f, 150f, 150f, 46f, 1), (196f, 142f, 134f, 46f, 2), (0f, 236f, 300f, 66f, 3)])
        {
            // Each peak in facets, bright on the side of the light
            Vector3 top = new(x, foot - tall, GateZ - z * 0.4f), left = new(x - half, foot, GateZ - z), right = new(x + half, foot, GateZ - z), ridge = new(x + half * 0.12f, foot, GateZ - z - 40f);
            var waist = Vector3.Lerp(top, ridge, 0.5f) + new Vector3(half * 0.06f, 0f, -18f);
            m.Tri(top, waist, left, Stone.Rock, Warm, Vector3.Normalize(new Vector3(-0.6f, -0.5f, -0.6f)));
            m.Tri(waist, ridge, left, Stone.Rock, Warm, Vector3.Normalize(new Vector3(-0.45f, -0.2f, -0.85f)));
            m.Tri(top, right, waist, Stone.Rock, Deep, Vector3.Normalize(new Vector3(0.8f, -0.1f, -0.4f)));
            m.Tri(waist, right, ridge, Stone.Rock, Deep, Vector3.Normalize(new Vector3(0.6f, 0.1f, -0.6f)));
        }

        // What's behind the gate: a tunnel into the mountain
        const float end = 3400f;
        m.Wall(new(-GateHalf, GateFoot, end), new(GateHalf, GateFoot, end), new(GateHalf, GateFoot, GateZ), new(-GateHalf, GateFoot, GateZ), Stone.Rock, Deep, 140f);
        m.Wall(new(-GateHalf, GateTop, GateZ), new(GateHalf, GateTop, GateZ), new(GateHalf, GateTop, end), new(-GateHalf, GateTop, end), Stone.Rock, Deep, 140f);
        m.Wall(new(-GateHalf, GateTop, GateZ), new(-GateHalf, GateTop, end), new(-GateHalf, GateFoot, end), new(-GateHalf, GateFoot, GateZ), Stone.Rock, Deep, 140f);
        m.Wall(new(GateHalf, GateTop, end), new(GateHalf, GateTop, GateZ), new(GateHalf, GateFoot, GateZ), new(GateHalf, GateFoot, end), Stone.Rock, Deep, 140f);

        // Pedestals of the great fires, and the chains of those that hang
        for (var i = 0; i < _fires.Count; i++)
        {
            var (at, size) = _fires[i];
            if (PillarFires.Contains(i))
                continue;
            Bowl(m, at, size);
            if (at.Y < -500f)
            {
                for (var link = 0; link < 34; link++)
                {
                    var y = at.Y - 24f * size - link * 18f;
                    var flat = link % 2 == 0;
                    m.Quad(new(at.X - (flat ? 4f : 1.5f), y - 16f, at.Z), new(at.X + (flat ? 4f : 1.5f), y - 16f, at.Z), new(at.X + (flat ? 4f : 1.5f), y, at.Z), new(at.X - (flat ? 4f : 1.5f), y, at.Z), Stone.Block, new Color(150, 140, 150), new Vector2(0f, 0.1f), new Vector2(0f, 0.2f));
                }
            }
            else if (at.Z > 900f)
                m.Box(new Vector3(at.X - 32f, at.Y, at.Z - 32f), new Vector3(at.X + 32f, 0f, at.Z + 32f), Stone.Block, Stone.Slabs, Warm, 60f, grain: 110f);
        }
    }

    private static void Bowl(Model m, Vector3 at, float size)
    {
        m.Column(at, 13f * size, 27f * size, 20f * size, 10, Stone.Wood, new Color(255, 214, 150), 1f, false);
        m.Column(at - new Vector3(0f, 14f * size, 0f), 22f * size, 22f * size, 4f, 10, Stone.Dark, Color.White, 1f);
        // An arm out of its column
        if (at.Y > -500f && at.Z < 900f)
            m.Box(new Vector3(at.X - 6f, at.Y - 2f, at.Z - 4f), new Vector3(at.X + 6f, at.Y + 10f, at.Z + 40f), Stone.Wood, Stone.Wood, new Color(190, 150, 110), 60f, true);
    }

    // What's on this side of Terraria's world, for the shots of a scene: seen from there, the game's own hall isn't drawn
    private static void Near(Model m)
    {
        Floor(m, -2300f, 2300f, -1700f, -80f, 0f, Stone.Slabs, Pale, 130f);
        for (var side = -1; side <= 1; side += 2)
        {
            Vector2 last = new(1640f, 40f);
            for (var i = 1; i <= 5; i++)
            {
                var at = new Vector2(1640f - 70f * i + (Hash(i * 9 + side) - 0.5f) * 160f, 40f - 330f * i);
                Vector3 far = new(side * last.X, 0f, last.Y), near = new(side * at.X, 0f, at.Y), up = new(0f, RoofY - 80f, 0f);
                var (left, right) = side < 0 ? (near, far) : (far, near);
                m.Wall(left + up, right + up, right, left, i % 2 == 0 ? Stone.Moss : Stone.Rock, Pale, 160f, start: new Vector2(i * 0.6f, 0f));
                last = at;
            }

            // Two more columns, that frame what's seen from here
            var foot = new Vector3(side * 830f, 0f, -230f);
            m.Box(foot + new Vector3(-84f, -34f, -84f), foot + new Vector3(84f, 0f, 84f), Stone.Block, Stone.Slabs, Warm, 60f, grain: 110f);
            m.Column(foot - new Vector3(0f, 34f, 0f), 66f, 58f, 20f, 12, Stone.Block, Warm, 6f);
            m.Column(foot - new Vector3(0f, 54f, 0f), 53f, 46f, 1100f, 14, Stone.Shaft, Pale, 2f, false);
        }

        for (var i = 0; i < 16; i++)
        {
            var size = 7f + 20f * Hash(i * 11 + 91);
            m.Boulder(new Vector3((Hash(i * 3 + 90) - 0.5f) * 2200f, -size * 0.4f, -120f - Hash(i * 7 + 90) * 700f), new Vector3(size, size * 0.7f, size), i + 90, Stone.Rock, Pale);
        }
    }

    private static readonly float[] Stumps = [62f, 34f, 46f, 20f, 38f, 58f, 84f];

    // What's left around the gate once it's gone
    private static void Ruin(Model m)
    {
        for (var side = -1; side <= 1; side += 2)
        {
            // Stumps of it still on their hinges
            var wide = Stumps;
            for (var i = 0; i + 1 < wide.Length; i++)
            {
                float y0 = MathHelper.Lerp(GateTop, GateFoot, i / (wide.Length - 1f)), y1 = MathHelper.Lerp(GateTop, GateFoot, (i + 1f) / (wide.Length - 1f)), z = GateZ - 20f;
                float a = wide[i] * (side < 0 ? 1f : 0.8f), b = wide[i + 1] * (side < 0 ? 1f : 0.8f);
                float edge = side * GateHalf;
                Vector3 o0 = new(edge, y0, z), o1 = new(edge, y1, z), i0 = new(edge - side * a, y0, z), i1 = new(edge - side * b, y1, z);
                float u0 = side < 0 ? 0f : 1f, ua = u0 - side * a / (GateHalf * 2f), v0 = i / (wide.Length - 1f), v1 = (i + 1f) / (wide.Length - 1f);
                if (side < 0)
                    m.Quad(o0, i0, i1, o1, Stone.Gate, Color.White, new Vector2(u0, ua), new Vector2(v0, v1), 60f);
                else
                    m.Quad(i0, o0, o1, i1, Stone.Gate, Color.White, new Vector2(ua, u0), new Vector2(v0, v1), 60f);
            }
        }

        for (var i = 0; i < 22; i++)
        {
            var side = i % 2 == 0 ? -1f : 1f;
            var size = 12f + 30f * Hash(i * 7 + 300);
            var x = side * (GateHalf * 1.02f - 120f * MathF.Pow(Hash(i * 3 + 300), 1.6f));
            m.Boulder(new Vector3(x, GateFoot - size * 0.35f, GateZ - 10f - 90f * Hash(i * 5 + 300)), new Vector3(size, size * 0.8f, size), i + 300, i % 3 == 0 ? Stone.Block : Stone.Rock, Pale);
        }
    }

    private static void Cave(Model m)
    {
        // Cliffs on both sides, coming towards the eye
        for (var side = -1; side <= 1; side += 2)
        {
            Vector2 last = default;
            for (var i = 0; i <= 7; i++)
            {
                var t = i / 7f;
                var at = new Vector2(1120f + 520f * t + (Hash(i * 5 + side) - 0.5f) * 130f, GateZ + 10f - 1060f * t);
                if (i > 0)
                {
                    Vector3 far = new(side * last.X, 0f, last.Y), near = new(side * at.X, 0f, at.Y);
                    var (left, right) = side < 0 ? (near, far) : (far, near);
                    var up = new Vector3(0f, RoofY - 80f, 0f);
                    var lean = new Vector3(side * 90f, 0f, 0f);
                    m.Wall(left * new Vector3(1f, 0f, 1f) + up - lean, right * new Vector3(1f, 0f, 1f) + up - lean, right, left, i % 3 == 1 ? Stone.Ore : i % 3 == 2 ? Stone.Moss : Stone.Rock, Pale, 120f, start: new Vector2(i * 0.7f, 0f));
                }

                last = at;
                var size = 60f + 80f * Hash(i * 13 + side * 3);
                m.Boulder(new Vector3(side * (at.X - 40f), -size * 0.3f, at.Y - 10f), new Vector3(size, size * 0.9f, size), i * 3 + side + 40, i % 2 == 0 ? Stone.Rock : Stone.Moss, Pale);
            }
        }

        // The roof, with its hole
        const int parts = 20;
        for (var i = 0; i < parts; i++)
        {
            Vector3 P(int n, float r, float y)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / parts);
                return new Vector3(cos * r, y, ArenaZ + sin * r);
            }

            float R(int n, float r) => r * (0.9f + 0.2f * Hash(n % parts * 7 + 3));
            // As seen from below
            m.Quad(P(i, R(i, 2500f), RoofY + 60f), P(i + 1, R(i + 1, 2500f), RoofY + 60f), P(i + 1, R(i + 1, RoofHole), RoofY), P(i, R(i, RoofHole), RoofY), Stone.Rock, Deep, new Vector2(i, i + 1) * 0.8f, new Vector2(0f, 6f), 170f);
            m.Quad(P(i, R(i, RoofHole), RoofY - 260f), P(i + 1, R(i + 1, RoofHole), RoofY - 260f), P(i + 1, R(i + 1, RoofHole), RoofY), P(i, R(i, RoofHole), RoofY), Stone.Moss, Color.White, new Vector2(i, i + 1) * 0.4f, new Vector2(0f, 1f), 120f, 0.55f);
        }

        for (var i = 0; i < 30; i++)
        {
            var x = (Hash(i * 3 + 50) - 0.5f) * 2600f;
            var z = 120f + Hash(i * 5 + 60) * 880f;
            if (new Vector2(x, z - ArenaZ).Length() < RoofHole + 60f)
                continue;
            var tall = 70f + 230f * Hash(i * 7 + 70);
            m.Spike(new Vector3(x, RoofY - 10f, z), new Vector3(x + (Hash(i) - 0.5f) * 30f, RoofY + tall, z), 20f + tall * 0.13f, 6, Stone.Rock, Deep);
        }

        // Crystals
        foreach (var (at, tint, many) in (ReadOnlySpan<(Vector3, Color, int)>)[(new(-980f, 0f, 860f), new(186, 128, 255), 9), (new(1010f, 0f, 820f), new(110, 206, 255), 9), (new(560f, 0f, 1030f), new(186, 128, 255), 5), (new(-640f, 0f, 1040f), new(110, 206, 255), 5)])
        {
            for (var i = 0; i < many; i++)
            {
                var a = Hash(i * 3 + (int)at.X) * MathHelper.TwoPi;
                var lean = 26f + 74f * Hash(i * 5 + (int)at.X);
                var tall = 60f + 130f * Hash(i * 7 + (int)at.X);
                var foot = at + new Vector3(MathF.Cos(a) * 30f, 8f, MathF.Sin(a) * 22f);
                m.Spike(foot, foot + new Vector3(MathF.Cos(a) * lean, -tall, MathF.Sin(a) * lean * 0.5f), 9f + tall * 0.07f, 6, Stone.Crystal, tint, 0.74f, 0.62f);
            }
        }
    }

    #endregion
}
