using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

/// <summary>
///     The inside of the skull people walk into to get to Brock's Gym: the other row of its teeth, the timber that whoever dug
///     it out holds the jaw open with, the throat with the winch of the rope, and what's behind its eye. X 0 is the left of
///     the picture on its rock (<c>tools/gym/draw_jaw.py</c>), Y 0 the ground, and Z 0 where Terraria's world is.
/// </summary>
internal sealed class BrockJaw : IDisposable
{
    // The mouth, and where the rope is
    private const float Lips = 80f, End = 752f, Roof = -64f, Rope = 712f, Far = 196f;

    /// <summary>
    ///     The middle of its eye, that goes all the way in.
    /// </summary>
    public static readonly Vector3 Socket = new(364f, -154f, 0f);

    private readonly Diorama.Baked _mouth, _head;
    private readonly List<Lamp> _lamps = [];
    private readonly Vector3[] _fires;
    private readonly Texture2D _glow, _motes;
    private float _time;

    /// <summary>
    ///     Who looks out of its eye: how bright, and how open.
    /// </summary>
    public (float Shine, float Open, float Side) Eyes;

    /// <summary>
    ///     How much light there is outside, 0 to 1.
    /// </summary>
    public float Day = 1f;

    /// <param name="lanterns">The tiles where a fire hangs, from the left of the picture and from the ground.</param>
    public BrockJaw(GraphicsDevice device, IEnumerable<Point> lanterns, Texture2D glow, Texture2D motes)
    {
        (_glow, _motes) = (glow, motes);
        _fires = lanterns.Select(tile => new Vector3(tile.X * 16f + 8f, tile.Y * 16f + 12f, 62f)).ToArray();
        foreach (var at in _fires)
            _lamps.Add(new Lamp { At = at - new Vector3(0f, 12f, 16f), Color = new Vector3(1.25f, 0.74f, 0.36f), Reach = 74f });
        _lamps.Add(new Lamp { At = new Vector3(20f, -46f, 40f), Color = new Vector3(0.95f, 0.98f, 1.05f), Reach = 130f });
        _lamps.Add(new Lamp { At = Socket + new Vector3(0f, 30f, 60f), Color = new Vector3(0.2f, 0.75f, 1.05f), Reach = 46f });
        _lamps.Add(new Lamp { At = new Vector3(Rope, 40f, 120f), Color = new Vector3(0.16f, 0.5f, 0.8f), Reach = 60f });
        var m = new Model();
        Mouth(m);
        Timber(m);
        Winch(m);
        foreach (var at in _fires)
            Pieces.Bowl(m, at, 0.42f, at.Y - Roof - 6f);
        _mouth = new Diorama.Baked(device, m, Light).Fill();
        m = new Model();
        Skull(m);
        _head = new Diorama.Baked(device, m, Light).Fill();
    }

    public void Dispose()
    {
        _mouth.Dispose();
        _head.Dispose();
    }

    private static float Hash(int n) => GUI.TurnBased.BattlePaint.Hash(n);

    private static readonly Color Ivory = new(255, 236, 200), Old = new(206, 178, 142), Pale = new(226, 220, 234), Wood = new(255, 226, 186);

    private Vector3 Light(Vector3 at, Vector3 way)
    {
        var lit = Vector3.Lerp(new Vector3(0.2f, 0.17f, 0.22f), new Vector3(0.34f, 0.32f, 0.38f), -way.Y * 0.5f + 0.5f);
        foreach (var lamp in _lamps)
        {
            var to = lamp.At - at;
            var away = to.Length();
            var fall = 1f / (1f + away * away / (lamp.Reach * lamp.Reach)) - 0.03f;
            if (fall > 0f)
                lit += lamp.Color * fall * (0.26f + 0.74f * Math.Max(0f, Vector3.Dot(way, to / Math.Max(1f, away))));
        }

        return lit;
    }

    // The palate, the other gum and the tongue it's walked on
    private static void Mouth(Model m)
    {
        const int n = 14;
        for (var i = 0; i < n; i++)
        {
            float x0 = MathHelper.Lerp(Lips - 40f, End + 20f, i / (float)n), x1 = MathHelper.Lerp(Lips - 40f, End + 20f, (i + 1f) / n);
            var bone = x0 < 540f;
            var (stone, tint) = bone ? (Stone.Sand, Old) : (Stone.Rock, Pale);
            var u = new Vector2(x0, x1) / 220f;
            // It arches up to the middle, with a ridge every now and then
            var ridge = i % 2 == 0 ? 7f : 0f;
            m.Quad(new(x0, Roof, 0f), new(x1, Roof, 0f), new(x1, Roof - 30f + ridge, 70f), new(x0, Roof - 30f + ridge, 70f), stone, tint, u, new Vector2(0f, 0.3f), 40f);
            m.Quad(new(x0, Roof - 30f + ridge, 70f), new(x1, Roof - 30f + ridge, 70f), new(x1, Roof - 6f, Far), new(x0, Roof - 6f, Far), stone, tint, u, new Vector2(0.3f, 0.8f), 40f);
            m.Quad(new(x0, Roof - 60f, Far), new(x1, Roof - 60f, Far), new(x1, 30f, Far + 24f), new(x0, 30f, Far + 24f), Stone.Rock, new Color(150, 140, 168), u, new Vector2(0f, 0.5f), 40f);
            m.Quad(new(x0, 0f, Far), new(x1, 0f, Far), new(x1, 0f, 0f), new(x0, 0f, 0f), stone, tint, u, new Vector2(0f, 0.9f), 40f);
        }

        // Both rows of teeth of each jaw
        for (var i = 0; i < 15; i++)
        {
            var x = Lips + 22f + i * 31f;
            var size = 1f - 0.022f * i;
            m.Spike(new Vector3(x, Roof - 3f, 10f), new Vector3(x - 5f, Roof + (17f + 7f * Hash(i * 3)) * size, 8f), 9f * size, 7, Stone.Sand, Ivory, 0.2f);
            m.Spike(new Vector3(x + 9f, Roof - 8f, Far - 14f), new Vector3(x + 3f, Roof + (25f + 9f * Hash(i * 5)) * size, Far - 20f), 11f * size, 7, Stone.Sand, Ivory, 0.2f);
            m.Spike(new Vector3(x + 22f, 3f, Far - 14f), new Vector3(x + 17f, -(20f + 9f * Hash(i * 7)) * size, Far - 22f), 10f * size, 7, Stone.Sand, Ivory, 0.2f);
        }

        // Then the throat: rings of bone closing in
        for (var i = 0; i < 3; i++)
        {
            var x = 566f + i * 46f;
            Pieces.Tube(m, Pieces.Bend(new(x, 6f, 84f), new(x + 10f, Roof - 70f, 110f + 8f * i), new(x + 4f, 6f, Far - 8f), 12), _ => 6.5f, 6, Stone.Sand, Ivory);
        }
    }

    // Whoever dug it out holds it open with this
    private static void Timber(Model m)
    {
        foreach (var x in (ReadOnlySpan<float>)[118f, 292f, 474f, 646f])
        {
            m.Box(new Vector3(x - 6f, Roof + 4f, 24f), new Vector3(x + 6f, 0f, 36f), Stone.Wood, Stone.Wood, Wood, 40f, true, 90f);
            m.Box(new Vector3(x - 6f, Roof + 4f, 140f), new Vector3(x + 6f, 0f, 152f), Stone.Wood, Stone.Wood, Wood, 40f, true, 90f);
            m.Box(new Vector3(x - 9f, Roof - 6f, 14f), new Vector3(x + 9f, Roof + 5f, 162f), Stone.Wood, Stone.Wood, Wood, 40f, true, 90f);
        }

        // What they left there
        m.Box(new Vector3(392f, -24f, 96f), new Vector3(424f, 0f, 124f), Stone.Wood, Stone.Wood, new Color(236, 196, 150), 40f, false, 70f);
        m.Box(new Vector3(414f, -18f, 70f), new Vector3(438f, 0f, 92f), Stone.Wood, Stone.Wood, new Color(222, 180, 136), 40f, false, 70f);
        m.Boulder(new Vector3(214f, -4f, 118f), new Vector3(22f, 13f, 16f), 3, Stone.Rock, Pale);
        m.Boulder(new Vector3(238f, -2f, 100f), new Vector3(13f, 9f, 11f), 8, Stone.Rock, Pale);
        Pieces.Crystals(m, new Vector3(540f, 0f, 150f), 5, 4, new Color(120, 214, 255), 0.42f);
    }

    // The wheel that lets the rope down
    private static void Winch(Model m)
    {
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            m.Box(new Vector3(Rope + side * 34f - 4f, Roof + 2f, 42f), new Vector3(Rope + side * 34f + 4f, 0f, 52f), Stone.Wood, Stone.Wood, Wood, 40f, true, 90f);
        Pieces.Tube(m, [new(Rope - 38f, Roof + 13f, 47f), new(Rope + 38f, Roof + 13f, 47f)], _ => 5f, 8, Stone.Wood, Wood);
        Pieces.Tube(m, [new(Rope - 15f, Roof + 13f, 47f), new(Rope + 15f, Roof + 13f, 47f)], _ => 11f, 10, Stone.Ring, new Color(226, 184, 128));
        // The way down
        m.Wall(new(Rope - 26f, 0f, 90f), new(Rope + 26f, 0f, 90f), new(Rope + 26f, 60f, 90f), new(Rope - 26f, 60f, 90f), Stone.Rock, new Color(120, 112, 140), 30f);
    }

    // The room behind its eye
    private static void Skull(Model m)
    {
        const int parts = 14;
        (float Z, float Wide)[] rings = [(0f, 54f), (56f, 78f), (120f, 70f), (190f, 34f)];
        for (var i = 0; i < parts; i++)
        {
            for (var k = 0; k < rings.Length - 1; k++)
            {
                Vector3 P(int n, int ring)
                {
                    var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / parts);
                    var r = rings[ring].Wide * (0.93f + 0.14f * Hash(n % parts * 5 + ring));
                    return Socket + new Vector3(cos * r, sin * r * 0.86f, rings[ring].Z);
                }

                m.Quad(P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1), Stone.Sand, Old, new Vector2(i, i + 1) * 0.16f, new Vector2(k, k + 1) * 0.3f, 40f);
                if (k == rings.Length - 2)
                    m.Tri(P(i, k + 1), P(i + 1, k + 1), Socket + new Vector3(0f, 0f, rings[k + 1].Z), Stone.Dark, Color.Black, -Vector3.UnitZ, 1f);
            }
        }

        Pieces.Crystals(m, Socket + new Vector3(-20f, 54f, 70f), 5, 21, new Color(120, 214, 255), 0.4f);
        Pieces.Crystals(m, Socket + new Vector3(34f, 48f, 84f), 4, 26, new Color(120, 214, 255), 0.34f);
    }

    public void Update() => _time += 1f / 60f;

    public void Draw(Diorama d, Eye eye)
    {
        // The fires are only in its mouth
        d.Draw(_mouth, new Color(Vector3.Lerp(new Vector3(0.7f, 0.68f, 0.8f), Vector3.One, Day)));
        d.Draw(_head, new Color(Vector3.Lerp(new Vector3(0.3f, 0.32f, 0.5f), Vector3.One, Day)));
        for (var i = 0; i < _fires.Length; i++)
            Pieces.Fire(d, _glow, _motes, _fires[i], 0.42f, 1f, _time, i + 40);
        // Daylight comes in as far as it can
        var sky = Vector3.Lerp(new Vector3(0.08f, 0.12f, 0.26f), new Vector3(0.5f, 0.5f, 0.42f), Day);
        for (var i = 0; i < 6; i++)
        {
            float x = Lips - 34f + i * 26f, z = 30f + i * 24f;
            d.Ray(new(x - 20f, Roof - 6f, z), new(x + 26f, Roof - 6f, z), new(x + 92f, 0f, z), new(x + 26f, 0f, z), new Color(sky * (0.34f - 0.045f * i)), new Color(sky * 0.05f));
        }

        for (var i = 0; i < 26; i++)
        {
            var x = Lips + (Hash(i * 7) * (End - Lips) + _time * (3f + 6f * Hash(i * 3))) % (End - Lips);
            var y = Roof * (0.1f + 0.85f * Hash(i * 11)) + 4f * MathF.Sin(_time * 0.8f + i);
            var glint = 0.2f + 0.6f * MathF.Abs(MathF.Sin(_time * 0.9f + i));
            d.Draw(new Standee { Picture = _glow, From = new Rectangle(60, 60, 8, 8), At = new Vector3(x, y, 16f + 130f * Hash(i * 13)), Origin = new Vector2(4f), Size = new Vector2(0.38f), Tint = new Color(new Vector3(1f, 0.84f, 0.6f) * glint), Light = true });
        }

        // The crystals behind its eye
        var beat = 0.8f + 0.2f * MathF.Sin(_time * 1.3f);
        d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = Socket + new Vector3(0f, 34f, 40f), Origin = new Vector2(_glow.Width, _glow.Height) / 2f, Size = new Vector2(0.86f, 0.6f), Tint = new Color(70, 180, 255) * (0.5f * beat), Light = true });
        Pieces.Eyes(d, _glow, Socket + new Vector3(Eyes.Side * 14f, -4f, 130f), Eyes.Shine, Eyes.Open, 0.72f);
    }
}
