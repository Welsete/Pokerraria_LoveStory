using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

/// <summary>
///     What's loose in a piece of 3D scenery: broken stone, dust and steam, spikes that come out of the ground, and lights
///     that come and go. Only math and a graphics device: nothing here knows about the game.
/// </summary>
/// <param name="glow">A soft round light.</param>
/// <param name="motes">The sheet of <see cref="Motes" />.</param>
/// <param name="still">The light that the scenery itself throws on a face at a place.</param>
/// <param name="floor">How far down something falls at a place, before it stops.</param>
internal sealed class Rubble(Texture2D glow, Texture2D motes, Func<Vector3, Vector3, Vector3> still, Func<Vector3, float> floor)
{
    private struct Piece
    {
        public Vector3 At, Move, Axis;
        public float Size, Angle, Spin, Age, Length;
        public int Seed;
    }

    private struct Cloud
    {
        public Vector3 At, Move;
        public float Age, Length, Size, Slows, Shown;
        public Color Tint;
        public bool Lit; // Whether it takes the light around it, or keeps its own color
        public byte Seed;
    }

    private struct Thorn
    {
        public Vector3 Foot, Lean;
        public float Age, Tall, Radius, Stays;
    }

    private struct Flash
    {
        public Vector3 At, Color;
        public float Reach, Age, Length;
    }

    private readonly List<Piece> _pieces = [];
    private readonly List<Cloud> _clouds = [];
    private readonly List<Thorn> _thorns = [];
    private readonly List<Flash> _flashes = [];
    private int _seeds;

    private static readonly Color Pale = new(226, 220, 234), Warm = new(246, 226, 212);

    private float Roll(float from, float to) => from + (to - from) * GUI.TurnBased.BattlePaint.Hash(++_seeds * 7 + 3);

    private Vector3 Any(float reach) => new(Roll(-reach, reach), Roll(-reach, reach), Roll(-reach, reach));

    public void Clear()
    {
        _pieces.Clear();
        _clouds.Clear();
        _thorns.Clear();
        _flashes.Clear();
    }

    /// <summary>
    ///     Broken stone flying from a place.
    /// </summary>
    /// <param name="way">Where it goes, on top of flying apart.</param>
    public void Burst(Vector3 at, int many, float size, float force, Vector3 way = default)
    {
        for (var i = 0; i < many; i++)
        {
            var apart = Any(1f);
            _pieces.Add(new Piece
            {
                At = at + apart * size * 1.4f, Move = apart * force + way * Roll(0.4f, 1.2f) - new Vector3(0f, force * Roll(0.2f, 0.9f), 0f), Axis = Vector3.Normalize(Any(1f) + new Vector3(0.01f)), Size = size * Roll(0.35f, 1.1f), Spin = Roll(-0.24f, 0.24f), Length = Roll(70f, 140f),
                Seed = _seeds
            });
        }

        while (_pieces.Count > 150)
            _pieces.RemoveAt(0);
    }

    public void Puff(Vector3 at, int many, float spread, float size, Color? tint = null)
    {
        for (var i = 0; i < many; i++)
        {
            var off = Any(spread);
            Add(new Cloud { At = at + new Vector3(off.X, -Math.Abs(off.Y) * 0.5f, off.Z), Move = new Vector3(off.X, -Math.Abs(off.Y) * 0.6f - spread * 0.2f, off.Z) * 0.03f, Length = Roll(40f, 90f), Size = size * Roll(0.6f, 1.3f), Slows = 0.03f, Shown = 0.62f, Lit = true, Tint = tint ?? new Color(170, 152, 144), Seed = (byte)(_seeds % 251) });
        }
    }

    /// <summary>
    ///     A bit of steam that goes a way of its own.
    /// </summary>
    public void Steam(Vector3 at, Vector3 move, float length, float size, Color tint, float shown = 0.34f)
        => Add(new Cloud { At = at, Move = move, Length = length * Roll(0.8f, 1.2f), Size = size * Roll(0.7f, 1.3f), Slows = 0.012f, Shown = shown, Tint = tint, Seed = (byte)(++_seeds % 251) });

    private void Add(Cloud cloud)
    {
        _clouds.Add(cloud);
        while (_clouds.Count > 190)
            _clouds.RemoveAt(0);
    }

    /// <summary>
    ///     A spike of rock comes out of the ground.
    /// </summary>
    /// <param name="stays">How long it stands before it sinks back (ticks).</param>
    public void Rise(Vector3 foot, float tall, float stays = 40f, float wait = 0f)
    {
        _thorns.Add(new Thorn { Foot = foot, Tall = tall * Roll(0.75f, 1.2f), Radius = tall * Roll(0.16f, 0.24f), Lean = new Vector3(Roll(-0.1f, 0.6f), 0f, Roll(-0.3f, 0.15f)), Stays = stays, Age = -wait });
        while (_thorns.Count > 70)
            _thorns.RemoveAt(0);
    }

    /// <summary>
    ///     A light that comes and goes.
    /// </summary>
    public void Shine(Vector3 at, Vector3 color, float reach, float length) => _flashes.Add(new Flash { At = at, Color = color, Reach = reach, Length = length });

    public void Update()
    {
        for (var i = _pieces.Count - 1; i >= 0; i--)
        {
            var p = _pieces[i];
            p.Age++;
            p.Move.Y += 0.42f;
            p.At += p.Move;
            p.Angle += p.Spin;
            var low = floor(p.At) - p.Size * 0.4f;
            if (p.At.Y > low && p.Move.Y > 0f && p.At.Y < low + 60f)
            {
                p.At.Y = low;
                p.Move = new Vector3(p.Move.X * 0.6f, p.Move.Y > 2.5f ? -p.Move.Y * 0.34f : 0f, p.Move.Z * 0.6f);
                p.Spin *= p.Move.Y == 0f ? 0f : 0.7f;
            }

            if (p.Age >= p.Length)
                _pieces.RemoveAt(i);
            else
                _pieces[i] = p;
        }

        for (var i = _clouds.Count - 1; i >= 0; i--)
        {
            var c = _clouds[i];
            c.Age++;
            c.At += c.Move;
            c.Move *= 1f - c.Slows;
            if (c.Age >= c.Length)
                _clouds.RemoveAt(i);
            else
                _clouds[i] = c;
        }

        for (var i = _thorns.Count - 1; i >= 0; i--)
        {
            var t = _thorns[i];
            t.Age++;
            if (t.Age is >= 0f and < 1f)
                Puff(t.Foot, 2, t.Tall * 0.3f, t.Tall * 0.06f);
            if (t.Age > t.Stays + 26f)
                _thorns.RemoveAt(i);
            else
                _thorns[i] = t;
        }

        for (var i = _flashes.Count - 1; i >= 0; i--)
        {
            var f = _flashes[i];
            f.Age++;
            if (f.Age >= f.Length)
                _flashes.RemoveAt(i);
            else
                _flashes[i] = f;
        }
    }

    /// <summary>
    ///     The light on something that moves: the scenery's own, and what is flashing right now.
    /// </summary>
    public Vector3 Light(Vector3 at, Vector3 way)
    {
        var lit = still(at, way);
        foreach (var f in _flashes)
        {
            var to = f.At - at;
            lit += f.Color * (1f - f.Age / f.Length) / (1f + to.LengthSquared() / (f.Reach * f.Reach)) * (0.35f + 0.65f * Math.Max(0f, Vector3.Dot(way, Vector3.Normalize(to + new Vector3(0.01f)))));
        }

        return lit;
    }

    /// <summary>
    ///     Puts what's solid in a model that's drawn later, with <see cref="Light" />.
    /// </summary>
    public void Fill(Model model)
    {
        foreach (var p in _pieces)
            model.Chip(p.At, new Vector3(p.Size * Math.Min(1f, (p.Length - p.Age) / 16f)), Matrix.CreateFromAxisAngle(p.Axis, p.Angle), p.Seed, Stone.Rock, Pale, Light);
        foreach (var t in _thorns)
        {
            if (t.Age < 0f)
                continue;
            var up = t.Age < 6f ? GUI.TurnBased.BattlePaint.OutBack(t.Age / 6f, 2f) : t.Age > t.Stays ? 1f - (t.Age - t.Stays) / 26f : 1f;
            if (up > 0.02f)
                model.Spike(t.Foot + new Vector3(0f, 6f, 0f), t.Foot + new Vector3(t.Lean.X * t.Tall, -t.Tall * up, t.Lean.Z * t.Tall), t.Radius, 5, Stone.Rock, Warm, 0.18f);
        }
    }

    /// <summary>
    ///     Draws what lets the light through: dust and flashes. After everything solid.
    /// </summary>
    public void Draw(Diorama d)
    {
        foreach (var c in _clouds)
        {
            var t = c.Age / c.Length;
            var lit = c.Lit ? Light(c.At, -Vector3.UnitZ) * 1.1f + new Vector3(0.12f) : Vector3.One;
            var tint = new Color(Math.Min(1f, lit.X) * c.Tint.R / 255f, Math.Min(1f, lit.Y) * c.Tint.G / 255f, Math.Min(1f, lit.Z) * c.Tint.B / 255f) * (c.Shown * Math.Min(1f, (1f - t) * 1.6f));
            d.Draw(new Standee { Picture = motes, From = new Rectangle(Math.Min(5, (int)(t * 6f)) * 16, (int)Look.Puff * 16, 16, 16), At = c.At, Origin = new Vector2(8f), Size = new Vector2(c.Size * (0.7f + t * 0.8f)), Tint = tint, Soft = true, Mirrored = (c.Seed & 1) == 0 });
        }

        var round = new Vector2(glow.Width, glow.Height) / 2f;
        foreach (var f in _flashes)
        {
            var t = 1f - f.Age / f.Length;
            d.Draw(new Standee { Picture = glow, From = glow.Bounds, At = f.At, Origin = round, Size = new Vector2(f.Reach / 64f * (1.4f - 0.4f * t)), Tint = new Color(Vector3.Clamp(f.Color * t * 0.8f, Vector3.Zero, Vector3.One)), Light = true });
        }
    }
}
