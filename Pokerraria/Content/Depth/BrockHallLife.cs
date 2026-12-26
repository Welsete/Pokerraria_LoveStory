using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

/// <summary>
///     Gives the pictures of those who act in a 3D scene.
/// </summary>
internal interface IActors
{
    /// <summary>
    ///     The picture of someone at a moment of one of its animations.
    /// </summary>
    /// <param name="tick">How long it has been at it (60 per second).</param>
    /// <param name="once">Whether it stays on the last picture instead of starting over.</param>
    /// <param name="foot">The point of the picture that goes on the ground.</param>
    /// <param name="size">How big each of its pixels is in the world.</param>
    bool Picture(string who, string doing, float tick, bool once, out Texture2D picture, out Rectangle from, out Vector2 foot, out float size);
}

/// <summary>
///     Someone in the scenery.
/// </summary>
internal sealed class Actor
{
    public string Who, Doing = "Idle";
    public Vector3 At;
    public float Since, Size = 1f, Lean, Dark; // Dark is how much of its light is gone
    public bool Once, Right, Hidden;
    public Vector3 Glow; // Light of its own, added to what falls on it
    public float Red; // How much of it is the light that takes it back to its ball
    public float Trail; // How strong the trail it leaves is
    public readonly Vector3[] Past = new Vector3[6];

    public void Do(string what, float now, bool once = false) => (Doing, Since, Once) = (what, now, once);
}

// What moves in the mountain: fires, dust in the light, the gate, rocks, spikes, and those who came to watch
internal sealed partial class BrockHall
{
    private readonly Diorama.Baked[] _leaves = new Diorama.Baked[2];

    private struct Piece
    {
        public Vector3 At, Move, Axis, Size;
        public float Angle, Spin, Age, Length;
        public int Seed;
        public bool Flat; // A piece of the gate
        public bool Round; // A piece of a column
        public Vector4 Part;
    }

    private struct Spike
    {
        public Vector3 Foot, Lean;
        public float Age, Tall, Radius, Stays;
        public int Seed;
    }

    private struct Cloud
    {
        public Vector3 At, Move;
        public float Age, Length, Size;
        public Color Tint;
        public byte Seed;
    }

    // Something small and light: an ember, a leaf, a spark
    private struct Bit
    {
        public Vector3 At, Move;
        public float Age, Length, Size, Fall;
        public Color Tint;
        public Look Look;
        public byte Seed;
        public bool Light;
    }

    // The star of a blow
    private struct Blow
    {
        public Vector3 At;
        public Color Tint;
        public float Age, Size;
        public int Kind;
    }

    private struct Flash
    {
        public Vector3 At, Color;
        public float Reach, Age, Length;
    }

    /// <summary>
    ///     A rock thrown at someone: it flies from one place to another and breaks there.
    /// </summary>
    public sealed class Thrown
    {
        public Vector3 From, To;
        public float Age, Flies, Size, Arc;
        public int Seed;
        public bool Gone;
        public bool Waits; // It floats where it is until it's thrown

        public Vector3 At
        {
            get
            {
                if (Waits)
                    return From + new Vector3(0f, MathF.Sin(Age * 0.07f + Seed) * 9f, 0f);
                var t = Age / Flies;
                return Vector3.Lerp(From, To, t) - new Vector3(0f, MathF.Sin(MathHelper.Clamp(t, 0f, 1f) * MathF.PI) * Arc, 0f);
            }
        }
    }

    private readonly List<Piece> _pieces = [];
    private readonly List<Spike> _spikes = [];
    private readonly List<Cloud> _dust = [];
    private readonly List<Flash> _flashes = [];
    private readonly List<Bit> _bits = [];
    private readonly List<Blow> _blows = [];
    private readonly Model _loose = new();
    private int _seeds;

    public readonly List<Thrown> Rocks = [];
    public readonly List<Actor> Actors = [];
    private readonly List<(Actor Who, float Wait, float Jump)> _crowd = [];

    /// <summary>
    ///     0 with the gate shut, 1 wide open.
    /// </summary>
    public float GateOpen;

    /// <summary>
    ///     How much the gate shakes from what hits it on the other side.
    /// </summary>
    public float GateShake;

    /// <summary>
    ///     How strong the light is that leaks through the middle of the gate.
    /// </summary>
    public float Seam;

    /// <summary>
    ///     Two lights in the dark of the tunnel: where they are, and how bright.
    /// </summary>
    public (Vector3 At, float Shine) Eyes;

    /// <summary>
    ///     Whether the gate was broken to pieces.
    /// </summary>
    public bool GateGone;

    /// <summary>
    ///     Whether the columns in front fell: first the one on the left, then the one on the right.
    /// </summary>
    public readonly bool[] PillarGone = new bool[2];

    /// <summary>
    ///     A ball of light where two forces meet. No size when there's none.
    /// </summary>
    public (Vector3 At, float Size, Color Color, Color Other) Ball;

    /// <summary>
    ///     A prize that turns in the air, drawn from the pixels of its picture. No size when there's none.
    /// </summary>
    public (Vector3 At, float Size, float Turn, float Shine) Prize;

    /// <summary>
    ///     The picture of the prize.
    /// </summary>
    public (Color[] Pixels, int Width, int Height) PrizePicture;

    /// <summary>
    ///     How many of the fires are lit, in order from the entrance. They grow one after another.
    /// </summary>
    public float Lit = 8f;

    /// <summary>
    ///     How much time passes each tick: less than 1 while a scene holds its breath.
    /// </summary>
    public float Pace = 1f;

    public float Time { get; private set; }

    private void SetUp(GraphicsDevice device)
    {
        for (var side = 0; side < 2; side++)
        {
            var m = new Model();
            float x0 = side == 0 ? -GateHalf : 0f, x1 = side == 0 ? 0f : GateHalf;
            float u0 = side * 0.5f, u1 = u0 + 0.5f;
            m.Quad(new(x0, GateTop, GateZ - 22f), new(x1, GateTop, GateZ - 22f), new(x1, GateFoot, GateZ - 22f), new(x0, GateFoot, GateZ - 22f), Stone.Gate, Color.White, new Vector2(u0, u1), new Vector2(0f, 1f), 60f);
            var edge = side == 0 ? x1 : x0;
            if (side == 0)
                m.Wall(new(edge, GateTop, GateZ - 22f), new(edge, GateTop, GateZ + 22f), new(edge, GateFoot, GateZ + 22f), new(edge, GateFoot, GateZ - 22f), Stone.Block, Warm, 60f, 110f);
            else
                m.Wall(new(edge, GateTop, GateZ + 22f), new(edge, GateTop, GateZ - 22f), new(edge, GateFoot, GateZ - 22f), new(edge, GateFoot, GateZ + 22f), Stone.Block, Warm, 60f, 110f);
            _leaves[side] = new Diorama.Baked(device, m, Light).Fill();
        }

        // Those who came to watch, all of stone and earth like the leader's own
        string[] fans = ["Geodude", "Sandshrew", "Cubone", "Diglett", "Geodude", "Rhyhorn", "Graveler", "Machop", "Omanyte", "Geodude", "Kabuto", "Sandslash", "Dugtrio", "Marowak"];
        var next = 0;
        for (var side = -1; side <= 1; side += 2)
        {
            for (var row = 0; row < Rows; row++)
            {
                var seats = 4 + row;
                for (var i = 0; i < seats; i++)
                {
                    next++;
                    if (Hash(next * 17 + 5) < 0.22f)
                        continue; // Some seats are empty
                    var along = (i + 0.35f + 0.4f * Hash(next * 3)) / seats;
                    _crowd.Add((new Actor { Who = fans[(next * 5 + row) % fans.Length], At = Seat(side, row, along), Right = side < 0, Size = 0.92f, Since = -Hash(next) * 200f }, -1f, 0f));
                }
            }
        }
    }

    public IEnumerable<string> Watching => _crowd.Select(c => c.Who.Who).Distinct();

    #region What happens

    private float Roll(float from, float to) => from + (to - from) * Hash(++_seeds * 7 + 3);

    private Vector3 Any(float reach) => new(Roll(-reach, reach), Roll(-reach, reach), Roll(-reach, reach));

    /// <summary>
    ///     Everything of a scene goes away, and the gate stands again.
    /// </summary>
    public void Reset()
    {
        _pieces.Clear();
        _spikes.Clear();
        _dust.Clear();
        _flashes.Clear();
        _bits.Clear();
        _blows.Clear();
        Rocks.Clear();
        Actors.Clear();
        GateOpen = GateShake = Seam = 0f;
        Eyes = default;
        Ball = default;
        Prize = default;
        Capsule = default;
        GateGone = PillarGone[0] = PillarGone[1] = false;
        Lit = 8f;
        Pace = 1f;
    }

    /// <summary>
    ///     Broken pieces flying from a place.
    /// </summary>
    /// <param name="way">Where they go, on top of flying apart.</param>
    public void Burst(Vector3 at, int many, float size, float force, Vector3 way)
    {
        for (var i = 0; i < many; i++)
        {
            var s = size * Roll(0.35f, 1.1f);
            var out3 = Any(1f);
            _pieces.Add(new Piece
            {
                At = at + out3 * size * 1.4f, Move = out3 * force + way * Roll(0.4f, 1.2f) - new Vector3(0f, force * Roll(0.2f, 0.9f), 0f), Axis = Vector3.Normalize(Any(1f) + new Vector3(0.01f)), Size = new Vector3(s, s * Roll(0.6f, 1f), s), Spin = Roll(-0.24f, 0.24f),
                Length = Roll(80f, 150f), Seed = _seeds
            });
        }

        while (_pieces.Count > 220)
            _pieces.RemoveAt(0);
    }

    public void Puff(Vector3 at, int many, float spread, float size, Color? tint = null)
    {
        for (var i = 0; i < many; i++)
        {
            var off = Any(spread);
            _dust.Add(new Cloud { At = at + new Vector3(off.X, -Math.Abs(off.Y) * 0.5f, off.Z), Move = new Vector3(off.X, -Math.Abs(off.Y) * 0.6f - spread * 0.2f, off.Z) * 0.03f, Length = Roll(40f, 90f), Size = size * Roll(0.6f, 1.3f), Tint = tint ?? new Color(170, 152, 144), Seed = (byte)(_seeds % 251) });
        }

        while (_dust.Count > 160)
            _dust.RemoveAt(0);
    }

    /// <summary>
    ///     Small light things flying from a place: what a type of blow is made of.
    /// </summary>
    /// <param name="type">See <see cref="Elements" />.</param>
    public void Spray(Vector3 at, int type, int many, float force, Vector3 way = default, float length = 46f)
    {
        var look = type switch
        {
            Elements.Fire => Look.Flame, Elements.Water => Look.Drop, Elements.Grass => Look.Leaf, Elements.Ice => Look.Crystal, Elements.Flying => Look.Feather, Elements.Psychic or Elements.Ghost => Look.Wisp,
            Elements.Rock or Elements.Ground => Look.Rock, Elements.Poison => Look.Bubble, Elements.Fairy => Look.Heart, _ => Look.Star
        };
        Color light = Elements.Light(type), other = Elements.Other(type);
        for (var i = 0; i < many; i++)
        {
            // A third of them are sparks, whatever the type
            var spark = i % 3 == 2;
            var solid = !spark && look is Look.Drop or Look.Leaf or Look.Crystal or Look.Feather or Look.Rock;
            _bits.Add(new Bit
            {
                At = at + Any(8f), Move = Any(1f) * force + way * Roll(0.4f, 1.2f), Fall = spark ? 0.02f : look is Look.Flame or Look.Wisp or Look.Bubble ? -0.05f : look == Look.Leaf ? 0.07f : 0.2f, Length = length * Roll(0.5f, 1.3f), Size = Roll(1.8f, 3f),
                Tint = Color.Lerp(Color.Lerp(light, other, Roll(0f, 1f)), Color.White, spark ? 0.5f : 0.15f), Look = spark ? Look.Star : look, Light = !solid, Seed = (byte)(_seeds % 251)
            });
        }

        while (_bits.Count > 260)
            _bits.RemoveAt(0);
    }

    /// <summary>
    ///     The star of a blow, and the light it throws around.
    /// </summary>
    /// <param name="kind">0 for a light one, 1 for a strong one, 2 for the strongest.</param>
    public void Hit(Vector3 at, int kind, Color tint, float size = 1f)
    {
        _blows.Add(new Blow { At = at, Kind = kind, Tint = tint, Size = size });
        Shine(at, tint.ToVector3() * (0.9f + 0.4f * kind), 130f + 90f * kind, 12f + 5f * kind);
    }

    /// <summary>
    ///     A light that comes and goes.
    /// </summary>
    public void Shine(Vector3 at, Vector3 color, float reach, float length) => _flashes.Add(new Flash { At = at, Color = color, Reach = reach, Length = length });

    /// <summary>
    ///     The gate flies to pieces towards the eye.
    /// </summary>
    public void BreakGate()
    {
        if (GateGone)
            return;
        GateGone = true;
        const int across = 7, down = 8;
        float w = GateHalf * 2f / across, h = (GateFoot - GateTop) / down;
        for (var j = 0; j < down; j++)
        {
            for (var i = 0; i < across; i++)
            {
                var at = new Vector3(-GateHalf + (i + 0.5f) * w, GateTop + (j + 0.5f) * h, GateZ - 20f);
                var from = at - new Vector3(0f, (GateTop + GateFoot) * 0.5f, GateZ);
                _pieces.Add(new Piece
                {
                    At = at, Move = new Vector3(from.X * Roll(0.03f, 0.07f), from.Y * Roll(0.02f, 0.05f) - Roll(2f, 8f), -Roll(9f, 27f)), Axis = Vector3.Normalize(Any(1f) + new Vector3(0.01f)), Spin = Roll(-0.22f, 0.22f), Size = new Vector3(w * 0.5f, h * 0.5f, 18f), Flat = true,
                    Part = new Vector4(i / (float)across, j / (float)down, (i + 1f) / across, (j + 1f) / down), Length = Roll(150f, 230f), Seed = _seeds
                });
            }
        }

        var middle = new Vector3(0f, (GateTop + GateFoot) * 0.5f, GateZ - 40f);
        Burst(middle, 46, 24f, 9f, new Vector3(0f, -2f, -20f));
        Puff(middle, 34, 230f, 9f);
        Shine(middle, new Vector3(1.6f, 1.2f, 0.8f), 520f, 26f);
    }

    /// <summary>
    ///     One of the columns in front falls to pieces, away from the arena.
    /// </summary>
    /// <param name="side">-1 for the one on the left, 1 for the one on the right.</param>
    public void BreakPillar(int side)
    {
        ref var gone = ref PillarGone[side < 0 ? 0 : 1];
        if (gone)
            return;
        gone = true;
        var foot = PillarAt(side);
        for (var i = 0; i < 6; i++)
        {
            _pieces.Add(new Piece
            {
                At = foot - new Vector3(0f, 120f + i * 92f, 0f), Move = new Vector3(side * (Roll(2f, 5f) + i * 0.8f), -Roll(1f, 4f), Roll(-4f, 1f)), Axis = Vector3.Normalize(new Vector3(Roll(-0.3f, 0.3f), Roll(-0.2f, 0.2f), 1f)),
                Spin = side * (Roll(0.02f, 0.06f) + i * 0.004f),
                Size = new Vector3(43f - i * 0.8f, 44f, 43f), Round = true, Length = 260f, Seed = ++_seeds
            });
        }

        var hit = foot - new Vector3(0f, 200f, 0f);
        Burst(hit, 40, 20f, 9f, new Vector3(3f * side, -4f, -3f));
        Puff(hit, 18, 150f, 9f);
        Shine(hit, new Vector3(1.4f, 1f, 0.7f), 340f, 18f);
    }

    /// <summary>
    ///     Dust and little stones that float up, as if the ground let go of them.
    /// </summary>
    public void Lift(Vector3 at, float around, Color tint)
    {
        var off = Any(around);
        var light = Hash(_seeds + 5) < 0.5f;
        _bits.Add(new Bit { At = at + new Vector3(off.X, -4f, off.Z), Move = new Vector3(0f, -Roll(0.6f, 2.6f), 0f), Fall = -0.02f, Length = Roll(40f, 80f), Size = Roll(1.4f, 2.8f), Tint = light ? tint : new Color(178, 164, 158), Look = light ? Look.Star : Look.Rock, Light = light, Seed = (byte)(_seeds % 251) });
    }

    /// <summary>
    ///     A spike of rock comes out of the ground.
    /// </summary>
    /// <param name="stays">How long it stands before it sinks back (ticks).</param>
    public void Rise(Vector3 foot, float tall, float stays = 40f, float wait = 0f)
    {
        _spikes.Add(new Spike { Foot = foot, Tall = tall * Roll(0.75f, 1.2f), Radius = tall * Roll(0.16f, 0.24f), Lean = new Vector3(Roll(-0.35f, 0.35f), 0f, Roll(-0.3f, 0.15f)), Stays = stays, Age = -wait, Seed = _seeds });
        while (_spikes.Count > 90)
            _spikes.RemoveAt(0);
    }

    public Thrown Throw(Vector3 from, Vector3 to, float ticks, float size, float arc = 60f)
    {
        var rock = new Thrown { From = from, To = to, Flies = ticks, Size = size, Arc = arc, Seed = ++_seeds };
        Rocks.Add(rock);
        return rock;
    }

    /// <summary>
    ///     A thrown rock breaks where it is.
    /// </summary>
    public void Shatter(Thrown rock, Vector3 way)
    {
        if (rock.Gone)
            return;
        rock.Gone = true;
        Burst(rock.At, 16, rock.Size * 0.42f, rock.Size * 0.11f, way);
        Puff(rock.At, 7, rock.Size, rock.Size * 0.11f);
    }

    /// <summary>
    ///     Those who watch jump in their seats.
    /// </summary>
    /// <param name="of">How many of them, 0 to 1.</param>
    public void Cheer(float of = 1f, float jump = 1f)
    {
        for (var i = 0; i < _crowd.Count; i++)
        {
            if (Hash(++_seeds) <= of && _crowd[i].Wait < 0f)
                _crowd[i] = (_crowd[i].Who, Roll(0f, 22f), jump * Roll(0.7f, 1.2f));
        }
    }

    /// <summary>
    ///     One tick.
    /// </summary>
    public void Update()
    {
        var pace = Pace;
        Time += pace / 60f;
        GateShake = Math.Max(0f, GateShake - 0.06f * pace);
        for (var i = _pieces.Count - 1; i >= 0; i--)
        {
            var p = _pieces[i];
            p.Age += pace;
            p.Move.Y += 0.42f * pace;
            p.At += p.Move * pace;
            p.Angle += p.Spin * pace;
            // The landing and the stairs hold up what falls on them
            var floor = p.At.Z > 800f && MathF.Abs(p.At.X) < 300f && p.At.Z < GateZ + 10f ? -Math.Min(90f, (p.At.Z - 800f) / 32f * 15f) : new Vector2(p.At.X, p.At.Z - ArenaZ).Length() < ArenaRadius ? -18f : 0f;
            var low = Math.Min(p.Size.X, p.Size.Y) * 0.5f;
            if (p.Round)
                low = p.Size.X;
            if (p.At.Y > floor - low && p.Move.Y > 0f && (p.At.Z > -60f || p.Round))
            {
                p.At.Y = floor - low;
                p.Move = new Vector3(p.Move.X * 0.6f, p.Move.Y > 2.5f ? -p.Move.Y * 0.34f : 0f, p.Move.Z * 0.6f);
                if (p.Round && MathF.Abs(p.Move.Y) > 1f)
                    Puff(p.At + new Vector3(0f, low, 0f), 4, 60f, 6f);
                p.Spin *= p.Move.Y == 0f ? 0f : 0.7f;
            }

            if (p.Age >= p.Length || p.At.Z < -880f)
                _pieces.RemoveAt(i);
            else
                _pieces[i] = p;
        }

        for (var i = _spikes.Count - 1; i >= 0; i--)
        {
            var s = _spikes[i];
            var before = s.Age;
            s.Age += pace;
            if (before < 0f && s.Age >= 0f)
            {
                Puff(s.Foot, 2, s.Tall * 0.3f, s.Tall * 0.06f);
                Burst(s.Foot, 2, s.Tall * 0.09f, s.Tall * 0.05f, new Vector3(0f, -2f, 0f));
            }

            if (s.Age > s.Stays + 26f)
                _spikes.RemoveAt(i);
            else
                _spikes[i] = s;
        }

        for (var i = _dust.Count - 1; i >= 0; i--)
        {
            var p = _dust[i];
            p.Age += pace;
            p.At += p.Move * pace;
            p.Move *= 1f - 0.03f * pace;
            if (p.Age >= p.Length)
                _dust.RemoveAt(i);
            else
                _dust[i] = p;
        }

        for (var i = _bits.Count - 1; i >= 0; i--)
        {
            var b = _bits[i];
            b.Age += pace;
            b.Move.Y += b.Fall * pace;
            b.Move *= 1f - 0.035f * pace;
            b.At += b.Move * pace;
            if (b.At.Y > -3f && b.Move.Y > 0f)
                (b.At.Y, b.Move) = (-3f, new Vector3(b.Move.X * 0.5f, 0f, b.Move.Z * 0.5f));
            if (b.Age >= b.Length)
                _bits.RemoveAt(i);
            else
                _bits[i] = b;
        }

        for (var i = _blows.Count - 1; i >= 0; i--)
        {
            var b = _blows[i];
            b.Age += pace;
            if (b.Age >= GUI.TurnBased.BattleFxPaint.BurstLength)
                _blows.RemoveAt(i);
            else
                _blows[i] = b;
        }

        for (var i = _flashes.Count - 1; i >= 0; i--)
        {
            var f = _flashes[i];
            f.Age += pace;
            if (f.Age >= f.Length)
                _flashes.RemoveAt(i);
            else
                _flashes[i] = f;
        }

        for (var i = Rocks.Count - 1; i >= 0; i--)
        {
            Rocks[i].Age += pace;
            if (Rocks[i].Gone || (!Rocks[i].Waits && Rocks[i].Age > Rocks[i].Flies * 1.6f))
                Rocks.RemoveAt(i);
        }

        for (var i = 0; i < _crowd.Count; i++)
        {
            var (who, wait, jump) = _crowd[i];
            if (wait < 0f)
                continue;
            wait -= pace;
            if (wait < 0f)
                who.Do("Hop", Time * 60f, true);
            _crowd[i] = (who, wait, jump);
        }

        foreach (var actor in Actors)
        {
            if (actor.Trail <= 0f)
                continue;
            for (var i = actor.Past.Length - 1; i > 0; i--)
                actor.Past[i] = actor.Past[i - 1];
            actor.Past[0] = actor.At;
        }
    }

    #endregion

    #region Drawing

    // The light on something that moves: the hall's own, and what is flashing right now
    private Vector3 Now(Vector3 at, Vector3 way)
    {
        var lit = Light(at, way) * MathHelper.Lerp(0.42f, 1f, MathHelper.Clamp(Lit / 8f, 0f, 1f));
        foreach (var f in _flashes)
        {
            var to = f.At - at;
            var away = to.LengthSquared();
            lit += f.Color * (1f - f.Age / f.Length) / (1f + away / (f.Reach * f.Reach)) * (0.35f + 0.65f * Math.Max(0f, Vector3.Dot(way, Vector3.Normalize(to + new Vector3(0.01f)))));
        }

        return lit;
    }

    /// <summary>
    ///     Draws it all as seen by an eye that measures in this hall's own pixels (see <see cref="Scale" />).
    /// </summary>
    /// <param name="near">Whether what's on this side of Terraria's world is seen too.</param>
    public void Draw(Diorama d, IActors actors, bool near = false)
    {
        var time = Time;
        var bright = MathHelper.Clamp(Lit / 8f, 0f, 1f);
        var tint = new Color(Vector3.Lerp(new Vector3(0.36f, 0.37f, 0.54f), Vector3.One, bright));
        d.Draw(_still, tint);
        if (near)
            d.Draw(_near, tint);
        if (GateGone)
            d.Draw(_ruin, tint);
        for (var i = 0; i < 2; i++)
            d.Draw(PillarGone[i] ? _stubs[i] : _pillars[i], tint);
        if (!GateGone)
        {
            var shake = GateShake * new Vector3(MathF.Sin(time * 90f) * 5f, MathF.Sin(time * 71f) * 2f, -14f);
            for (var side = 0; side < 2; side++)
            {
                var open = GateOpen + GateShake * 0.05f;
                d.Draw(_leaves[side], tint, Matrix.CreateTranslation(new Vector3((side == 0 ? -1f : 1f) * GateHalf * 0.97f * open, 0f, GateOpen > 0f ? 26f : 0f) + shake));
            }
        }

        DrawLoose(d);

        foreach (var (who, _, jump) in _crowd)
        {
            var up = 0f;
            if (who.Doing == "Hop")
            {
                var t = (time * 60f - who.Since) / 28f;
                if (t < 1f)
                    up = MathF.Sin(t * MathF.PI) * 34f * jump;
                else
                    who.Do("Idle", time * 60f - 40f);
            }

            Draw(d, actors, who, up);
        }

        foreach (var actor in Actors)
            Draw(d, actors, actor, 0f);

        foreach (var p in _dust)
        {
            var t = p.Age / p.Length;
            var lit = Now(p.At, -Vector3.UnitZ) * 1.1f + new Vector3(0.12f);
            var dust = new Color(Math.Min(1f, lit.X) * p.Tint.R / 255f, Math.Min(1f, lit.Y) * p.Tint.G / 255f, Math.Min(1f, lit.Z) * p.Tint.B / 255f) * (0.62f * Math.Min(1f, (1f - t) * 1.6f));
            d.Draw(new Standee { Picture = _motes, From = new Rectangle(Math.Min(5, (int)(t * 6f)) * 16, (int)Look.Puff * 16, 16, 16), At = p.At, Origin = new Vector2(8f), Size = new Vector2(p.Size * (0.7f + t * 0.8f)), Tint = dust, Soft = true, Mirrored = (p.Seed & 1) == 0 });
        }

        DrawLights(d, time);
    }

    private void DrawLoose(Diorama d)
    {
        _loose.Clear();
        foreach (var p in _pieces)
        {
            // What flies right by the eye would cover everything
            if (Vector3.DistanceSquared(p.At, d.EyeAt) < 210f * 210f)
                continue;
            var turn = Matrix.CreateFromAxisAngle(p.Axis, p.Angle);
            // They shrink away at the end instead of vanishing
            var size = p.Size * Math.Min(1f, (p.Length - p.Age) / 16f);
            if (p.Round)
                _loose.Drum(p.At, size.X, size.Y, turn, Stone.Shaft, Pale, Now);
            else if (p.Flat)
                _loose.Shard(p.At, size, turn, Stone.Gate, p.Part, Now);
            else
                _loose.Chip(p.At, size, turn, p.Seed, Stone.Rock, Pale, Now);
        }

        foreach (var s in _spikes)
        {
            if (s.Age < 0f)
                continue;
            var up = s.Age < 6f ? GUI.TurnBased.BattlePaint.OutBack(s.Age / 6f, 2f) : s.Age > s.Stays ? 1f - (s.Age - s.Stays) / 26f : 1f;
            if (up <= 0.02f)
                continue;
            var tip = s.Foot + new Vector3(s.Lean.X * s.Tall, -s.Tall * up, s.Lean.Z * s.Tall);
            _loose.Spike(s.Foot + new Vector3(0f, 6f, 0f), tip, s.Radius, 5, Stone.Rock, Warm, 0.18f);
            var side = s.Radius * 1.3f * (Hash(s.Seed) < 0.5f ? -1f : 1f);
            _loose.Spike(s.Foot + new Vector3(side, 6f, -s.Radius * 0.4f), s.Foot + new Vector3(side * 2.1f, -s.Tall * 0.46f * up, -s.Radius), s.Radius * 0.6f, 5, Stone.Rock, Deep, 0.18f);
        }

        foreach (var rock in Rocks)
        {
            if (rock.Gone)
                continue;
            var turn = Matrix.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1f, 0.3f, 0.5f)), rock.Age * 0.09f);
            _loose.Boulder(rock.At, new Vector3(rock.Size), rock.Seed, Stone.Rock, Pale, turn);
        }

        if (Prize.Size > 0f)
            DrawPrize();
        if (Capsule.Size > 0f)
            DrawCapsule();

        d.Draw(_loose, Now);
    }

    // Each pixel of its picture is a little block
    private void DrawPrize()
    {
        var (pixels, w, h) = PrizePicture;
        if (pixels == null)
            return;
        var turn = Matrix.CreateRotationY(Prize.Turn);
        var size = Prize.Size;
        Vector3 Put(float x, float y, float z) => Prize.At + Vector3.TransformNormal(new Vector3((x - w * 0.5f) * size, (y - h * 0.5f) * size, z * size), turn);
        bool Full(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && pixels[y * w + x].A > 100;
        // The light sweeps over it as it turns
        var sweep = Prize.Turn / MathHelper.Pi % 1f * (w + h) * 2.2f - (w + h) * 0.4f;
        Vector3 front = Vector3.TransformNormal(-Vector3.UnitZ, turn), side = Vector3.TransformNormal(Vector3.UnitX, turn), key = Vector3.Normalize(new Vector3(-0.35f, -0.5f, -0.8f));
        float On(Vector3 way) => 0.42f + 0.72f * Math.Max(0f, Vector3.Dot(way, key));
        float back = On(-front), face = On(front), right = On(side), left = On(-side), top = On(-Vector3.UnitY), under = 0.34f;
        const float thick = 2.2f;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (!Full(x, y))
                    continue;
                var color = pixels[y * w + x];
                var gleam = MathHelper.Clamp(1f - MathF.Abs(x + y - sweep) / 5f, 0f, 1f) * 0.75f;
                Color Lit(float by, float shine = 0f) => Color.Lerp(new Color(color.R / 255f * by, color.G / 255f * by, color.B / 255f * by), Color.White, shine);
                void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 e, Color tint) => _loose.Quad(a, b, c, e, Stone.Plain, tint, new Vector2(0.4f, 0.41f), new Vector2(0.4f, 0.41f), 9999f, 1f);
                Side(Put(x, y, -thick), Put(x + 1, y, -thick), Put(x + 1, y + 1, -thick), Put(x, y + 1, -thick), Lit(face, front.Z < 0f ? gleam : 0f));
                Side(Put(x + 1, y, thick), Put(x, y, thick), Put(x, y + 1, thick), Put(x + 1, y + 1, thick), Lit(back, front.Z > 0f ? gleam : 0f));
                if (!Full(x - 1, y))
                    Side(Put(x, y, thick), Put(x, y, -thick), Put(x, y + 1, -thick), Put(x, y + 1, thick), Lit(left));
                if (!Full(x + 1, y))
                    Side(Put(x + 1, y, -thick), Put(x + 1, y, thick), Put(x + 1, y + 1, thick), Put(x + 1, y + 1, -thick), Lit(right));
                if (!Full(x, y - 1))
                    Side(Put(x, y, thick), Put(x + 1, y, thick), Put(x + 1, y, -thick), Put(x, y, -thick), Lit(top));
                if (!Full(x, y + 1))
                    Side(Put(x, y + 1, -thick), Put(x + 1, y + 1, -thick), Put(x + 1, y + 1, thick), Put(x, y + 1, thick), Lit(under));
            }
        }
    }

    private void Draw(Diorama d, IActors actors, Actor who, float up)
    {
        if (who.Hidden || actors == null || !actors.Picture(who.Who, who.Doing, Time * 60f - who.Since, who.Once, out var picture, out var from, out var foot, out var size))
            return;
        size *= who.Size;
        var middle = who.At - new Vector3(0f, 26f * size, 0f);
        var lit = Vector3.Lerp(Now(middle, Vector3.Normalize(new Vector3(0f, -0.35f, -1f))) * 1.18f + new Vector3(0.1f), Vector3.Zero, who.Dark) + who.Glow;
        var tint = Color.Lerp(new Color(Vector3.Clamp(lit, Vector3.Zero, Vector3.One)), new Color(214, 26, 42), who.Red);
        var ground = new Vector2(who.At.X, who.At.Z - ArenaZ).Length() < ArenaRadius ? -20f : -1.5f;
        if (up == 0f && who.At.Y > -34f && who.At.Z < 820f)
            d.Shadow(_glow, new Vector3(who.At.X, ground, who.At.Z), 24f * size, 0.6f * (1f - who.Dark));
        for (var i = who.Past.Length - 1; who.Trail > 0f && i >= 0; i--)
        {
            if (who.Past[i] == default)
                continue;
            d.Draw(new Standee { Picture = picture, From = from, At = who.Past[i] + new Vector3(0f, 0f, 3f + i), Origin = foot, Size = new Vector2(size), Tint = (who.Red > 0f ? new Color(255, 70, 74) : tint) * (who.Trail * (1f - i / (float)who.Past.Length) * 0.4f), Mirrored = who.Right, Lean = who.Lean, Soft = who.Red <= 0f, Light = who.Red > 0f });
        }

        d.Draw(new Standee { Picture = picture, From = from, At = who.At - new Vector3(0f, up, 0f), Origin = foot, Size = new Vector2(size), Tint = tint, Mirrored = who.Right, Lean = who.Lean });
        // Over and over until there's only light
        for (var i = 0; i < 4 && who.Red > i * 0.25f; i++)
        {
            var more = Math.Min(1f, who.Red * 4f - i) * (i < 3 ? 1f : 0.35f);
            d.Draw(new Standee { Picture = picture, From = from, At = who.At - new Vector3(0f, up, 1f + i), Origin = foot, Size = new Vector2(size), Tint = (i < 3 ? new Color(255, 30, 40) : new Color(255, 200, 190)) * more, Mirrored = who.Right, Lean = who.Lean, Light = true });
        }
    }

    private void DrawLights(Diorama d, float time)
    {
        var round = new Vector2(_glow.Width, _glow.Height) / 2f;
        for (var i = 0; i < _fires.Count; i++)
        {
            var (at, size) = _fires[i];
            var lit = MathHelper.Clamp(Lit - i, 0f, 1f);
            if (lit <= 0f || (Array.IndexOf(PillarFires, i) is var column and >= 0 && PillarGone[column]))
                continue;
            var beat = 0.86f + 0.09f * MathF.Sin(time * 11f + i * 2.1f) + 0.05f * MathF.Sin(time * 23f + i);
            // It flares up as it's lit
            var flare = 1f + 1.6f * MathF.Sin(lit * MathF.PI);
            d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = at - new Vector3(0f, 34f * size, 30f), Origin = round, Size = new Vector2(2.6f * size * beat * lit * flare), Tint = new Color(255, 138, 54) * 0.55f, Light = true });
            for (var k = 0; k < 4; k++)
            {
                var life = (time * (1.5f + 0.2f * k) + k * 0.25f + i * 0.13f) % 1f;
                var frame = Math.Min(5, (int)(life * 6f));
                d.Draw(new Standee
                {
                    Picture = _motes, From = new Rectangle(frame * 16, (int)Look.Flame * 16, 16, 16), At = at + new Vector3((Hash(k + i * 5) - 0.5f) * 22f * size + MathF.Sin(time * 7f + k * 2f + i) * 3f, -(20f + life * 46f) * size, -2f - k),
                    Origin = new Vector2(8f), Size = new Vector2(3.6f * size * lit * (0.7f + 0.3f * flare)), Tint = Color.Lerp(new Color(255, 232, 140), new Color(255, 92, 30), life), Light = true, Mirrored = (k & 1) == 1
                });
            }
        }

        // The light that comes in through the roof, and the dust in it
        for (var i = 0; i < 6; i++)
        {
            var side = (i - 2.5f) / 2.5f;
            var sway = 0.75f + 0.25f * MathF.Sin(time * (0.3f + 0.1f * i) + i * 2f);
            float top = side * RoofHole * 0.7f, low = side * ArenaRadius * 1.05f, wide = 40f + 16f * (i % 3);
            var z = ArenaZ + (i % 2 == 0 ? -40f : 60f);
            var tint = new Color(Sky * 0.2f * sway);
            d.Ray(new(top - wide * 0.8f, RoofY, z), new(top + wide * 0.8f, RoofY, z), new(low + wide * 1.5f, -20f, z), new(low - wide * 1.5f, -20f, z), tint, new Color(tint.ToVector3() * 0.22f));
        }

        for (var i = 0; i < 70; i++)
        {
            var fall = (Hash(i * 3) + time * (0.012f + 0.02f * Hash(i))) % 1f;
            var a = Hash(i * 7) * MathHelper.TwoPi + time * 0.12f;
            var r = 280f * MathF.Sqrt(Hash(i * 11));
            var glint = MathF.Sin(fall * MathF.PI) * (0.4f + 0.6f * MathF.Abs(MathF.Sin(time * 0.9f + i)));
            d.Draw(new Standee { Picture = _glow, From = new Rectangle(60, 60, 8, 8), At = new Vector3(MathF.Cos(a) * r, -1050f + fall * 1040f, ArenaZ + MathF.Sin(a) * r * 0.8f), Origin = new Vector2(4f), Size = new Vector2(0.5f), Tint = new Color(Sky * glint), Light = true });
        }

        if (Seam > 0f)
        {
            // What's on the other side leaks through the middle
            var z = GateZ - 26f;
            var wide = 5f + 9f * Seam;
            Color core = new Color(255, 214, 140) * Math.Min(1f, Seam), side = new Color(255, 120, 40) * (0.35f * Math.Min(1f, Seam));
            d.Ray(new(-wide * 5f, GateTop, z), new(wide * 5f, GateTop, z), new(wide * 7f, GateFoot, z), new(-wide * 7f, GateFoot, z), side, side);
            d.Ray(new(-wide, GateTop, z - 1f), new(wide, GateTop, z - 1f), new(wide * 1.4f, GateFoot, z - 1f), new(-wide * 1.4f, GateFoot, z - 1f), core, core);
        }

        if (Eyes.Shine > 0f)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                var at = Eyes.At + new Vector3(side * 25f, side * 2f, 0f);
                d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = at, Origin = round, Size = new Vector2(1.5f, 0.9f) * (0.6f + 0.4f * Eyes.Shine), Tint = new Color(255, 176, 60) * (0.8f * Eyes.Shine), Light = true });
                d.Draw(new Standee { Picture = _glow, From = new Rectangle(56, 56, 16, 16), At = at - new Vector3(0f, 0f, 2f), Origin = new Vector2(8f), Size = new Vector2(1.15f, 0.42f) * Eyes.Shine, Tint = new Color(255, 246, 200), Light = true, Lean = side * 0.42f });
            }
        }

        if (Ball.Size > 0f)
        {
            var beat = 1f + 0.08f * MathF.Sin(time * 41f) + 0.06f * MathF.Sin(time * 67f);
            var size = Ball.Size * beat;
            for (var i = 0; i < 14; i++)
            {
                // Blades of light turning around it, some each way
                var a = time * (i % 2 == 0 ? 2.1f : -1.6f) + i * 1.9f;
                var far = size * (1.5f + 1.3f * MathF.Abs(MathF.Sin(time * 5f + i * 2.7f)));
                Vector3 way = new(MathF.Cos(a), MathF.Sin(a), 0f), across = new(-way.Y, way.X, 0f);
                var blade = Color.Lerp(i % 2 == 0 ? Ball.Color : Ball.Other, Color.White, 0.3f);
                var at = Ball.At - new Vector3(0f, 0f, 12f);
                d.Ray(at + across * size * 0.13f, at - across * size * 0.13f, at + way * far - across * 1.5f, at + way * far + across * 1.5f, blade * 0.8f, Color.Black);
            }

            d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = Ball.At - new Vector3(0f, 0f, 14f), Origin = round, Size = new Vector2(size / 26f), Tint = Color.Lerp(Ball.Color, Ball.Other, 0.5f + 0.5f * MathF.Sin(time * 23f)) * 0.75f, Light = true });
            for (var i = 0; i < 2; i++)
                d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = Ball.At - new Vector3(0f, 0f, 16f + i), Origin = round, Size = new Vector2(size / (i == 0 ? 34f : 56f)), Tint = Color.White, Light = true });
            // A star that never stops breaking in the middle
            var star = new Rectangle((1 + (int)(time * 20f) % 2) * 64, (int)(time * 10f) % 3 * 64, 64, 64);
            for (var i = 0; i < 2; i++)
            {
                d.Draw(new Standee
                {
                    Picture = GUI.TurnBased.BattlePaint.Sheets.Bursts, From = star, At = Ball.At - new Vector3(0f, 0f, 18f + i), Origin = new Vector2(32f), Size = new Vector2(size / (i == 0 ? 17f : 26f)),
                    Tint = i == 0 ? Color.Lerp(Ball.Color, Color.White, 0.35f) : Color.White, Soft = true, Mirrored = (int)(time * 15f) % 2 == 0
                });
            }
        }

        if (Capsule.Size > 0f)
            DrawRecall(d, time);

        if (Prize.Shine > 0f)
        {
            // Rays behind the prize
            var at = Prize.At + new Vector3(0f, 0f, 60f);
            for (var i = 0; i < 18; i++)
            {
                var a = time * 0.35f * (i % 2 == 0 ? 1f : -0.7f) + MathHelper.TwoPi * i / 18f;
                Vector3 one = new(MathF.Cos(a - 0.07f), MathF.Sin(a - 0.07f), 0f), two = new(MathF.Cos(a + 0.07f), MathF.Sin(a + 0.07f), 0f);
                var far = 330f + 90f * (i % 3);
                var gold = (i % 2 == 0 ? new Color(255, 214, 110) : new Color(255, 150, 90)) * (0.42f * Prize.Shine);
                d.Ray(at + one * 20f, at + two * 20f, at + two * far, at + one * far, gold, Color.Black);
            }

            d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = at - new Vector3(0f, 0f, 4f), Origin = round, Size = new Vector2(3.1f), Tint = new Color(255, 222, 150) * (0.8f * Prize.Shine), Light = true });
        }

        foreach (var b in _bits)
        {
            var t = b.Age / b.Length;
            var shown = Math.Min(1f, (1f - t) / 0.3f);
            var frame = b.Look switch
            {
                Look.Star => (int)MathHelper.Clamp(MathF.Sin(t * MathF.PI) * (2.4f + b.Seed % 5), 0f, 6f), Look.Flame => Math.Min(5, (int)(t * 6f)), Look.Drop => b.Move.Y > 1.4f ? 1 : b.Seed % 2 * 2, Look.Heart => b.Seed % 2, Look.Bubble => b.Seed % 3,
                Look.Crystal or Look.Rock => (int)(b.Seed + b.Age * 0.2f) % 4, _ => (int)(b.Seed + b.Age * 0.16f) % 6
            };
            d.Draw(new Standee { Picture = _motes, From = new Rectangle(frame * 16, (int)b.Look * 16, 16, 16), At = b.At, Origin = new Vector2(8f), Size = new Vector2(b.Size), Tint = b.Tint * shown, Light = b.Light, Soft = !b.Light, Mirrored = (b.Seed & 8) != 0 });
        }

        foreach (var b in _blows)
        {
            var frame = GUI.TurnBased.BattleFxPaint.BurstFrame(b.Age);
            var from = new Rectangle(frame * 64, b.Kind * 64, 64, 64);
            var sheet = GUI.TurnBased.BattlePaint.Sheets.Bursts;
            var at = b.At - new Vector3(0f, 0f, 30f);
            d.Draw(new Standee { Picture = sheet, From = from, At = at, Origin = new Vector2(32f), Size = new Vector2(2.9f * b.Size), Tint = b.Tint * 0.6f, Light = true });
            d.Draw(new Standee { Picture = sheet, From = from, At = at - new Vector3(0f, 0f, 1f), Origin = new Vector2(32f), Size = new Vector2(2.3f * b.Size), Tint = Color.Lerp(b.Tint, Color.White, frame < 2 ? 0.75f : 0.25f), Soft = true });
            if (frame is 1 or 2)
                d.Draw(new Standee { Picture = sheet, From = from, At = at - new Vector3(0f, 0f, 2f), Origin = new Vector2(32f), Size = new Vector2(1.4f * b.Size), Tint = Color.White, Soft = true });
        }

        foreach (var f in _flashes)
        {
            var t = 1f - f.Age / f.Length;
            d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = f.At, Origin = round, Size = new Vector2(f.Reach / 64f * (1.4f - 0.4f * t)), Tint = new Color(Vector3.Clamp(f.Color * t * 0.8f, Vector3.Zero, Vector3.One)), Light = true });
        }
    }

    #endregion
}
