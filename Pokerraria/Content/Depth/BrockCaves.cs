using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

/// <summary>
///     The mountain seen through the caves before Brock's hall: the rock they're cut from goes back as far as an arm, and
///     past it there's a cavern as long as all of them, with the bones of giants in it. X 0 is the left of the caves, Y 0
///     the floor of the hall and Z 0 where Terraria's world is, all in the world's pixels. Each room has its own part, that
///     lights up on its own. Nothing here knows about the game: it's given the shape of the caves and told what happens.
/// </summary>
internal sealed partial class BrockCaves : IDisposable
{
    public enum Room : byte { Fall, Ribs, Breath, Stairs, Levers, Run, Mouth }

    /// <summary>
    ///     Where each room starts, and where the last one ends.
    /// </summary>
    public static readonly float[] Cuts = [0f, 352f, 1176f, 1768f, 2552f, 2984f, 4208f, 4400f];

    public const int Rooms = 7;

    private const float FarRoof = -800f, FarBack = 1080f;

    // Where the ground of the cavern is behind each room. Three of them are over a chasm
    private static readonly float[] Ground = [14f, 330f, 330f, 60f, 20f, 330f, 20f];

    private readonly Diorama.Baked[] _parts = new Diorama.Baked[Rooms];
    private readonly List<Lamp> _lamps = [];
    private readonly List<(Vector3 At, float Size, float Hangs, int Room)> _fires = [];
    private readonly Texture2D _glow, _motes;

    /// <param name="hollow">Whether a tile of the caves has nothing solid, by its column and its row.</param>
    /// <param name="wide">How many columns there are...</param>
    /// <param name="tall">...and rows.</param>
    /// <param name="floor">The row of the floor of the hall.</param>
    /// <param name="lanterns">The tiles where a fire hangs.</param>
    /// <param name="glow">A soft round light.</param>
    /// <param name="motes">The sheet of <see cref="Motes" />.</param>
    public BrockCaves(GraphicsDevice device, Func<int, int, bool> hollow, int wide, int tall, int floor, IEnumerable<Point> lanterns, Texture2D glow, Texture2D motes)
    {
        (_glow, _motes) = (glow, motes);
        _rubble = new Rubble(glow, motes, Now, at => Ground[RoomAt(at.X)]);
        foreach (var tile in lanterns)
        {
            var roof = tile.Y;
            while (roof > 0 && hollow(tile.X, roof - 1))
                roof--;
            _fires.Add((new Vector3(tile.X * 16f + 8f, (tile.Y - floor) * 16f + 8f, 74f), 0.72f, (tile.Y - roof) * 16f + 8f, RoomAt(tile.X * 16f)));
        }

        Lights();
        for (var room = 0; room < Rooms; room++)
        {
            var m = new Model();
            Cut(m, room, hollow, wide, tall, floor);
            Cavern(m, room);
            foreach (var (at, size, hangs, where) in _fires)
            {
                if (where == room)
                    Pieces.Bowl(m, at, size, hangs);
            }

            switch ((Room)room)
            {
                case Room.Fall: Den(m); break;
                case Room.Ribs: Cage(m); break;
                case Room.Breath: Chimneys(m); break;
                case Room.Stairs: Colonnade(m); break;
                case Room.Levers: Watcher(m); break;
                case Room.Run: Chasm(m); break;
                default: Teeth(m); break;
            }

            _parts[room] = new Diorama.Baked(device, m, Light).Fill();
        }
    }

    public void Dispose()
    {
        foreach (var part in _parts)
            part?.Dispose();
    }

    public static int RoomAt(float x)
    {
        for (var i = Rooms - 1; i > 0; i--)
        {
            if (x >= Cuts[i])
                return i;
        }

        return 0;
    }

    private static float Hash(int n) => GUI.TurnBased.BattlePaint.Hash(n);

    private static float Wave(float x, int seed) => Pieces.Wave(x, seed);

    private static readonly Color Pale = new(226, 220, 234), Warm = new(246, 226, 212), Deep = new(168, 158, 190), Ivory = new(255, 236, 200), Old = new(214, 190, 156);

    #region Light

    private static readonly Vector3 Fire = new(1.2f, 0.7f, 0.34f), Cyan = new(0.24f, 0.66f, 0.95f), Violet = new(0.6f, 0.38f, 1.05f), Molten = new(1.5f, 0.52f, 0.14f);

    private void Lights()
    {
        foreach (var (at, size, _, _) in _fires)
            Lamp(at - new Vector3(0f, 22f, 20f), Fire * 0.95f, 150f * size);

        // The fall
        Lamp(new(60f, -250f, 260f), Cyan * 0.8f, 150f);
        Lamp(new(330f, -40f, 330f), Cyan * 0.7f, 130f);
        // The abyss: light from far below and from the end of the cage
        Lamp(new(760f, 250f, 420f), Cyan * 1.1f, 260f);
        Lamp(new(760f, -160f, 960f), new Vector3(0.55f, 0.72f, 1f), 260f);
        Lamp(new(470f, 120f, 180f), Cyan * 0.55f, 120f);
        Lamp(new(1070f, 60f, 200f), Violet * 0.6f, 130f);
        // The breath comes from the fire below
        Lamp(new(1330f, 250f, 330f), Molten * 1.2f, 210f);
        Lamp(new(1560f, 250f, 420f), Molten * 1.2f, 240f);
        Lamp(new(1500f, -280f, 560f), Violet * 0.7f, 200f);
        // The stairs
        Lamp(new(1960f, -330f, 520f), new Vector3(0.62f, 0.6f, 0.8f), 240f);
        Lamp(new(2330f, -160f, 520f), Violet * 0.7f, 220f);
        // The watcher
        Lamp(new(2768f, -150f, 200f), new Vector3(0.8f, 0.62f, 0.5f), 190f);
        // The run: cold where it starts, and fire under its end
        Lamp(new(3180f, -120f, 460f), Violet * 0.9f, 260f);
        Lamp(new(3480f, 130f, 380f), Violet * 0.6f, 220f);
        Lamp(new(3820f, 260f, 330f), Molten * 1.3f, 240f);
        Lamp(new(4080f, 250f, 380f), Molten * 1.3f, 240f);
        Lamp(new(4300f, -60f, 160f), Fire * 0.7f, 150f);
    }

    private void Lamp(Vector3 at, Vector3 color, float reach) => _lamps.Add(new Lamp { At = at, Color = color, Reach = reach });

    /// <summary>
    ///     The light on a face at a place.
    /// </summary>
    public Vector3 Light(Vector3 at, Vector3 way)
    {
        var up = -way.Y * 0.5f + 0.5f;
        var lit = Vector3.Lerp(new Vector3(0.1f, 0.085f, 0.16f), new Vector3(0.2f, 0.2f, 0.32f), up);
        lit *= 0.84f + 0.24f * Math.Max(0f, -way.Z);
        foreach (var lamp in _lamps)
        {
            var to = lamp.At - at;
            var away = to.Length();
            if (away > lamp.Reach * 5f)
                continue;
            var fall = 1f / (1f + away * away / (lamp.Reach * lamp.Reach)) - 0.038f;
            if (fall > 0f)
                lit += lamp.Color * fall * (0.24f + 0.76f * Math.Max(0f, Vector3.Dot(way, to / Math.Max(1f, away))));
        }

        return lit;
    }

    #endregion

    #region The rock they're cut from

    private static bool Carved(float x) => x is > 1790f and < 2984f or > 4120f;

    // How far back the rock goes behind the edge of a tile
    private static float Back(float x, float y) => 104f + 46f * Wave(x / 190f, 5) + 26f * Wave((x + y * 2f) / 70f, 9);

    // Every edge between rock and air goes back into the mountain
    private static void Cut(Model m, int room, Func<int, int, bool> hollow, int wide, int tall, int floor)
    {
        int from = (int)(Cuts[room] / 16f), to = Math.Min(wide, (int)MathF.Ceiling(Cuts[room + 1] / 16f));
        bool Air(int x, int y) => x >= 0 && y >= 0 && x < wide && y < tall && hollow(x, y);
        float Row(int y) => (y - floor) * 16f;
        const int most = 6;
        for (var y = 0; y < tall; y++)
        {
            for (var x = from; x < to; x++)
            {
                if (!Air(x, y))
                    continue;
                foreach (var under in (ReadOnlySpan<bool>)[true, false])
                {
                    var other = y + (under ? 1 : -1);
                    if (Air(x, other) || (x > from && Air(x - 1, y) && !Air(x - 1, other) && (x - from) % most != 0))
                        continue;
                    var end = x + 1;
                    while (end < to && Air(end, y) && !Air(end, other) && (end - from) % most != 0)
                        end++;
                    float x0 = x * 16f, x1 = end * 16f, at = Row(under ? y + 1 : y), z0 = Back(x0, at), z1 = Back(x1, at);
                    var (u, v) = (new Vector2(x0, x1) / 220f, new Vector2(0f, 0.5f));
                    var carved = Carved(x0);
                    if (under)
                        m.Quad(new(x0, at, z0), new(x1, at, z1), new(x1, at, 0f), new(x0, at, 0f), carved ? Stone.Slabs : Stone.Rock, carved ? Warm : Pale, u, v, 60f);
                    else
                        m.Quad(new(x0, at, 0f), new(x1, at, 0f), new(x1, at, z1), new(x0, at, z0), carved ? Stone.Block : Stone.Rock, Deep, u, v, 60f);
                }
            }
        }

        for (var x = from; x < to; x++)
        {
            for (var y = 0; y < tall; y++)
            {
                if (!Air(x, y))
                    continue;
                foreach (var right in (ReadOnlySpan<bool>)[true, false])
                {
                    var other = x + (right ? 1 : -1);
                    if (Air(other, y) || (y > 0 && Air(x, y - 1) && !Air(other, y - 1) && y % most != 0))
                        continue;
                    var end = y + 1;
                    while (end < tall && Air(x, end) && !Air(other, end) && end % most != 0)
                        end++;
                    float at = (right ? x + 1 : x) * 16f, y0 = Row(y), y1 = Row(end), z0 = Back(at, y0), z1 = Back(at, y1);
                    var (u, v) = (new Vector2(0f, 0.5f), new Vector2(y0, y1) / 220f);
                    var (stone, tint) = Carved(at) ? (Stone.Bricks, Warm) : (Hash(x * 7 + y / most) < 0.2f ? Stone.Ore : Stone.Rock, Pale);
                    if (right)
                        m.Quad(new(at, y0, z0), new(at, y0, 0f), new(at, y1, 0f), new(at, y1, z1), stone, tint, u, v, 60f);
                    else
                        m.Quad(new(at, y0, 0f), new(at, y0, z0), new(at, y1, z1), new(at, y1, 0f), stone, tint, u, v, 60f);
                }
            }
        }
    }

    #endregion

    #region The cavern

    // The part of the cavern behind a room: floor, roof, the far wall and those that divide it from the next ones, all of
    // them uneven
    private static void Cavern(Model m, int room)
    {
        float x0 = room == 0 ? -420f : Cuts[room], x1 = room == Rooms - 1 ? 4900f : Cuts[room + 1];
        const float step = 118f;
        var n = Math.Max(1, (int)MathF.Round((x1 - x0) / step));
        float X(int i) => MathHelper.Lerp(x0, x1, i / (float)n);
        Vector3 Far(float x, float y) => new(x, y, FarBack + 120f * Wave(x / 260f, 21) + 90f * Wave((x * 0.7f + y) / 150f, 33) + 0.12f * MathF.Abs(y));
        var ground = Ground[room];
        var rough = ground > 100f ? 60f : 9f;
        Vector3 Under(float x, float z) => new(x, ground + rough * Wave(x / 170f + z / 340f, 41) - (ground > 100f ? MathF.Max(0f, z - 700f) * 0.5f : MathF.Max(0f, z - 500f) * 0.06f), z);
        Vector3 Over(float x, float z) => new(x, FarRoof + 70f * Wave(x / 150f - z / 260f, 51) + MathF.Max(0f, z - 600f) * 0.4f, z);
        for (var i = 0; i < n; i++)
        {
            float a = X(i), b = X(i + 1);
            var u = new Vector2(a, b) / 330f;
            for (var j = 0; j < 9; j++)
            {
                float y0 = MathHelper.Lerp(FarRoof, 480f, j / 9f), y1 = MathHelper.Lerp(FarRoof, 480f, (j + 1) / 9f);
                m.Quad(Far(a, y0), Far(b, y0), Far(b, y1), Far(a, y1), Stone.Rock, Deep, u, new Vector2(y0, y1) / 330f, 200f);
            }

            for (var j = 0; j < 6; j++)
            {
                float z0 = 60f + j * 190f, z1 = z0 + 190f;
                m.Quad(Under(a, z1), Under(b, z1), Under(b, z0), Under(a, z0), Stone.Rock, Pale, u, new Vector2(z1, z0) / 330f, 200f);
                m.Quad(Over(a, z0), Over(b, z0), Over(b, z1), Over(a, z1), Stone.Rock, Deep, u, new Vector2(z0, z1) / 330f, 200f);
            }

            // What hangs and what stands
            var seed = room * 40 + i;
            var high = 120f + 260f * Hash(seed * 3);
            var at = new Vector3(a + step * Hash(seed), FarRoof - 20f, 320f + 620f * Hash(seed * 5));
            m.Spike(at, at + new Vector3(20f * Wave(seed, 3), high, 0f), 26f + high * 0.14f, 6, Stone.Rock, Deep);
            if (Hash(seed * 7) > 0.45f)
                continue;
            var foot = new Vector3(a + step * Hash(seed * 11), ground + 40f, 420f + 480f * Hash(seed * 13));
            m.Spike(foot, foot - new Vector3(0f, 90f + 170f * Hash(seed * 17), 0f), 34f, 6, Stone.Rock, Pale);
        }

        if (room > 0)
            Divide(m, room, false);
        if (room < Rooms - 1)
            Divide(m, room + 1, true);

        // Crystals at the foot of the far wall
        for (var i = 0; i < 2; i++)
        {
            var at = new Vector3(MathHelper.Lerp(x0, x1, 0.24f + 0.5f * i + 0.12f * Hash(room * 9 + i)), ground - 30f, 640f + 200f * Hash(room * 5 + i));
            Pieces.Crystals(m, at, 5, room * 31 + i, room is 0 or 1 ? new Color(120, 214, 255) : new Color(186, 134, 255), 1.3f);
        }
    }

    // A wall of rock from the front to the end of the cavern, between a room and the one before. Each side of it is part of
    // the room that sees it, and so each room has light of its own
    private static void Divide(Model m, int cut, bool left)
    {
        const float near = 118f, tall = 1140f;
        const int along = 7, up = 8;
        Vector3 P(int i, int j)
        {
            float z = MathHelper.Lerp(near, FarBack + 160f, i / (float)along), y = FarRoof + tall * j / up;
            var thick = 24f + 20f * Wave(y / 130f + z / 210f, 61 + cut) + 9f * Wave(y / 60f, 67 + cut);
            return new Vector3(Cuts[cut] + (left ? -thick : thick), y, z + (i == 0 ? 16f * Wave(y / 90f, 71) : 0f));
        }

        for (var j = 0; j < up; j++)
        {
            var v = new Vector2(j, j + 1) * (tall / up / 330f);
            for (var i = 0; i < along; i++)
            {
                var u = new Vector2(i, i + 1) * 0.42f;
                var stone = Hash(i * 7 + j * 3 + cut) < 0.22f ? Stone.Ore : Stone.Rock;
                if (left)
                    m.Quad(P(i + 1, j), P(i, j), P(i, j + 1), P(i + 1, j + 1), stone, Pale, u, v, 130f);
                else
                    m.Quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1), stone, Pale, u, v, 130f);
            }

            if (!left)
                continue;
            // Its edge
            Vector3 a = P(0, j), d = P(0, j + 1), b = new(2f * Cuts[cut] - a.X, a.Y, a.Z), c = new(2f * Cuts[cut] - d.X, d.Y, d.Z);
            m.Quad(a, b, c, d, Stone.Rock, Pale, new Vector2(0f, 0.3f), v, 60f);
        }
    }

    #endregion

    #region What each room has

    /// <summary>
    ///     Where something looks from, in the first room.
    /// </summary>
    public static readonly Vector3 DenAt = new(206f, -196f, 560f);

    // A wall with a hole in it, wide enough for something that shouldn't fit
    private static void Den(Model m)
    {
        const int parts = 14;
        var at = DenAt - new Vector3(0f, 0f, 60f);
        for (var i = 0; i < parts; i++)
        {
            Vector3 P(int n, float r, float z)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / parts);
                var rough = 0.88f + 0.24f * Hash(n % parts * 7 + 2);
                var to = at + new Vector3(cos * r * rough, sin * r * 0.86f * rough, z);
                // It ends where the next room starts
                return to with { X = MathF.Min(to.X, Cuts[1]) };
            }

            // The wall around it, its rim and the way in
            m.Quad(P(i, 760f, 60f), P(i + 1, 760f, 60f), P(i + 1, 128f, 0f), P(i, 128f, 0f), Stone.Rock, Pale, new Vector2(i, i + 1) * 0.5f, new Vector2(0f, 2f), 90f);
            m.Quad(P(i, 128f, 0f), P(i + 1, 128f, 0f), P(i + 1, 100f, 420f), P(i, 100f, 420f), Stone.Rock, Deep, new Vector2(i, i + 1) * 0.3f, new Vector2(0f, 1.4f), 90f);
            m.Boulder(P(i, 142f, -6f), new Vector3(34f + 20f * Hash(i * 3), 30f, 30f), i + 700, Stone.Rock, Pale);
            m.Tri(P(i, 104f, 418f), P(i + 1, 104f, 418f), at + new Vector3(0f, 0f, 420f), Stone.Dark, Color.Black, -Vector3.UnitZ, 1f);
        }

        Pieces.Crystals(m, new Vector3(20f, 60f, 330f), 6, 3, new Color(120, 214, 255), 1f);
        Pieces.Crystals(m, new Vector3(360f, 90f, 360f), 6, 8, new Color(120, 214, 255), 1.1f);
    }

    // Inside a giant: its ribs come down on both sides, one after the other, as far as the eye goes
    private static void Cage(Model m)
    {
        const float middle = 764f;
        for (var k = 0; k < 8; k++)
        {
            var z = 165f + k * 108f;
            var size = 1f - 0.03f * k;
            foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                var broken = (k, side) is (2, 1f) or (5, -1f);
                var line = Pieces.Bend(new(middle + side * 20f, -470f, z), new(middle + side * 520f * size, -440f, z + 14f), new(middle + side * 404f * size, 260f, z + 26f), 15);
                Pieces.Tube(m, broken ? line[..9] : line, t => (21f - 10f * t) * size, 7, Stone.Sand, Ivory);
            }

            // The spine they hang from
            m.Boulder(new Vector3(middle, -486f, z), new Vector3(66f, 50f, 40f), 800 + k, Stone.Sand, Ivory, rough: 0.16f);
            m.Spike(new Vector3(middle, -470f, z + 10f), new Vector3(middle, -396f, z + 34f), 20f, 5, Stone.Sand, Old);
        }

        Pieces.Crystals(m, new Vector3(520f, 300f, 300f), 7, 12, new Color(120, 214, 255), 1.5f);
        Pieces.Crystals(m, new Vector3(1010f, 310f, 420f), 7, 17, new Color(120, 214, 255), 1.7f);
        Pieces.Crystals(m, new Vector3(740f, 330f, 620f), 6, 23, new Color(186, 134, 255), 1.6f);
    }

    /// <summary>
    ///     What's molten at the bottom of the cavern: from where to where.
    /// </summary>
    private static readonly (float From, float To)[] Lakes = [(1180f, 1800f), (3700f, 4330f)];

    private const float LakeY = 292f;

    private static void Lake(Model m, float from, float to)
    {
        for (var i = 0; i < 26; i++)
        {
            // Its crust floats on it in pieces
            var at = new Vector3(MathHelper.Lerp(from, to, Hash(i * 3 + (int)from)), LakeY - 2f, 190f + 780f * Hash(i * 7 + (int)from));
            m.Boulder(at, new Vector3(34f + 60f * Hash(i * 5), 7f, 24f + 40f * Hash(i * 11)), i + 900, Stone.Dark, new Color(190, 120, 110));
        }
    }

    // The mountain breathes through three chimneys over a lake of fire
    private static void Chimneys(Model m)
    {
        Lake(m, Lakes[0].From, Lakes[0].To);
        foreach (var (x, top, z) in (ReadOnlySpan<(float, float, float)>)[(1304f, 190f, 190f), (1432f, 60f, 210f), (1560f, -60f, 230f), (1236f, -120f, 520f), (1690f, 40f, 480f)])
        {
            m.Column(new Vector3(x, 420f, z), 92f, 38f, 420f - top, 11, Stone.Rock, Pale, 2f, false);
            for (var i = 0; i < 9; i++)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 9f);
                m.Boulder(new Vector3(x + cos * 38f, top, z + sin * 34f), new Vector3(17f, 13f, 15f), i + (int)x, Stone.Rock, Warm);
            }
        }

        // A shell as big as a house, stuck in the far wall
        var line = new List<Vector3>();
        for (var i = 0; i <= 64; i++)
        {
            var a = i * 0.24f;
            var r = 16f + i * 3f;
            line.Add(new Vector3(1470f + MathF.Cos(a) * r, -170f + MathF.Sin(a) * r, 800f - i * 0.6f));
        }

        Pieces.Tube(m, line, t => 8f + 34f * t, 8, Stone.Sand, Old);
        Pieces.Crystals(m, new Vector3(1640f, -30f, 420f), 5, 41, new Color(186, 134, 255), 1.1f);
    }

    // The stairs were the way into something, once
    private static void Colonnade(Model m)
    {
        float Floor(float x) => MathHelper.Lerp(-224f, 0f, MathHelper.Clamp((x - 1936f) / 416f, 0f, 1f));
        for (var row = 0; row < 2; row++)
        {
            var z = 236f + row * 230f;
            Vector3? last = null;
            for (var i = 0; i < 8; i++)
            {
                var x = 1780f + i * 116f + row * 44f;
                var foot = new Vector3(x, Floor(x) + 14f, z);
                var r = 21f + 3f * row;
                var broken = (row, i) is (0, 3) or (0, 6) or (1, 1);
                var tall = broken ? 70f + 50f * Hash(i * 7) : 260f;
                m.Box(foot + new Vector3(-r * 1.6f, -16f, -r * 1.6f), foot + new Vector3(r * 1.6f, 160f, r * 1.6f), Stone.Block, Stone.Slabs, Warm, 60f, grain: 110f);
                m.Column(foot - new Vector3(0f, 16f, 0f), r * 1.2f, r * 1.05f, 12f, 12, Stone.Block, Warm, 6f);
                m.Column(foot - new Vector3(0f, 28f, 0f), r, r * 0.88f, tall, 12, Stone.Shaft, Pale, 2f, broken, Stone.Rock);
                if (broken)
                {
                    // What's left of it lies by its foot
                    Pieces.Tube(m, [foot + new Vector3(30f, -20f, -50f), foot + new Vector3(120f, 6f, -36f)], _ => r * 0.9f, 10, Stone.Shaft, Pale);
                    last = null;
                    continue;
                }

                var top = foot - new Vector3(0f, 28f + tall, 0f);
                m.Box(top + new Vector3(-r * 1.5f, -20f, -r * 1.5f), top + new Vector3(r * 1.5f, 0f, r * 1.5f), Stone.Block, Stone.Slabs, Warm, 60f, true, 110f);
                // A lintel to the next one
                if (last is { } before)
                    m.Quad(before + new Vector3(0f, -58f, -r), top + new Vector3(0f, -58f, -r), top + new Vector3(0f, -20f, -r), before + new Vector3(0f, -20f, -r), Stone.Frieze, Warm, new Vector2(0f, 1f), new Vector2(0f, 1f), 60f);
                last = top;
            }
        }

        // Steps behind the steps
        for (var i = 0; i < 13; i++)
        {
            var x = 1936f + i * 32f;
            m.Box(new Vector3(x, Floor(x + 16f) + 2f, 90f), new Vector3(x + 33f, Floor(x + 16f) + 120f, 640f), Stone.Bricks, Stone.Slabs, Warm, 80f, grain: 150f);
        }

        m.Box(new Vector3(1768f, -222f, 90f), new Vector3(1937f, -100f, 640f), Stone.Bricks, Stone.Slabs, Warm, 80f, grain: 150f);
        m.Box(new Vector3(2351f, 2f, 90f), new Vector3(2552f, 120f, 640f), Stone.Bricks, Stone.Slabs, Warm, 80f, grain: 150f);
    }

    /// <summary>
    ///     Where the eye carved over the levers is.
    /// </summary>
    public static readonly Vector3 WatcherAt = new(2766f, -196f, 292f);

    // A wall with a snake that bites its tail around an eye. The eye itself moves (see DrawWatcher)
    private static void Watcher(Model m)
    {
        var at = WatcherAt;
        float x0 = Cuts[(int)Room.Levers], x1 = Cuts[(int)Room.Levers + 1];
        m.Wall(new(x0, -520f, 330f), new(x1, -520f, 330f), new(x1, 40f, 330f), new(x0, 40f, 330f), Stone.Bricks, Warm, 70f);
        m.Quad(new(x0, 0f, 340f), new(x1, 0f, 340f), new(x1, 0f, 60f), new(x0, 0f, 60f), Stone.Slabs, Warm, new Vector2(0f, 2.4f), new Vector2(0f, 1.6f), 60f);
        // The disc it's carved on
        const int parts = 40;
        for (var i = 0; i < parts; i++)
        {
            Vector3 P(int n, float r, float z)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / parts);
                return new Vector3(at.X + cos * r, at.Y + sin * r, z);
            }

            m.Quad(P(i, 176f, 330f), P(i + 1, 176f, 330f), P(i + 1, 168f, 306f), P(i, 168f, 306f), Stone.Block, Warm, new Vector2(i, i + 1) * 0.2f, new Vector2(0f, 0.2f));
            m.Tri(P(i, 168f, 306f), P(i + 1, 168f, 306f), at + new Vector3(0f, 0f, 14f), Stone.Slabs, Warm, -Vector3.UnitZ);
            // Scales of the snake, thinner towards the tail, that ends in its mouth
            var t = i / (parts - 1f);
            var a = -MathHelper.PiOver2 + 0.5f + t * (MathHelper.TwoPi - 0.62f);
            var size = 21f - 13f * t;
            m.Boulder(new Vector3(at.X + MathF.Cos(a) * 138f, at.Y + MathF.Sin(a) * 138f, 300f), new Vector3(size, size, size * 0.8f), i + 40, Stone.Sand, Ivory, rough: 0.2f);
        }

        // Its head, over the eye
        var head = new Vector3(at.X + 20f, at.Y - 140f, 294f);
        m.Boulder(head + new Vector3(16f, 0f, 0f), new Vector3(36f, 27f, 24f), 3, Stone.Sand, Ivory, rough: 0.14f);
        m.Boulder(head + new Vector3(-16f, 8f, 0f), new Vector3(28f, 15f, 20f), 5, Stone.Sand, Ivory, rough: 0.14f);
        m.Spike(head + new Vector3(24f, -16f, 0f), head + new Vector3(44f, -60f, 0f), 10f, 5, Stone.Sand, Ivory);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var x = at.X + side * 236f;
            m.Box(new Vector3(x - 30f, -30f, 250f), new Vector3(x + 30f, 40f, 330f), Stone.Block, Stone.Slabs, Warm, 60f, grain: 110f);
            m.Column(new Vector3(x, -30f, 288f), 23f, 20f, 430f, 12, Stone.Shaft, Pale, 2f, false);
        }
    }

    // A long way down, with a spine half buried in it, and fire at the far end
    private static void Chasm(Model m)
    {
        Lake(m, Lakes[1].From, Lakes[1].To);
        for (var i = 0; i < 20; i++)
        {
            var x = 2990f + i * 62f;
            var y = 236f + 26f * Wave(i * 0.5f, 77) - (x > 3700f ? 26f : 0f);
            var at = new Vector3(x, y, 560f + 60f * Wave(i * 0.31f, 91));
            m.Boulder(at, new Vector3(36f, 40f, 44f), i + 60, Stone.Sand, Old, rough: 0.18f);
            m.Spike(at - new Vector3(0f, 24f, 0f), at + new Vector3(30f, -104f, 0f), 13f, 5, Stone.Sand, Old);
            foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
                Pieces.Tube(m, Pieces.Bend(at, at + new Vector3(8f, -110f, side * 96f), at + new Vector3(26f, 30f, side * 168f), 8), t => 11f - 6f * t, 6, Stone.Sand, Old);
        }

        // Old bridges, that lead nowhere now
        foreach (var (x, y, z) in (ReadOnlySpan<(float, float, float)>)[(3180f, -190f, 700f), (3560f, -120f, 860f), (3930f, -210f, 640f)])
        {
            for (var i = -4; i <= 4; i++)
            {
                if (i is 1 or 2)
                    continue;
                var low = i * i * 3.4f;
                m.Box(new Vector3(x + i * 44f - 21f, y + low, z - 40f), new Vector3(x + i * 44f + 21f, y + low + 30f, z + 40f), Stone.Block, Stone.Slabs, Warm, 60f, true, 110f);
            }
        }

        Pieces.Crystals(m, new Vector3(3260f, 250f, 330f), 7, 51, new Color(186, 134, 255), 1.4f);
        Pieces.Crystals(m, new Vector3(3560f, 280f, 420f), 7, 57, new Color(186, 134, 255), 1.5f);
    }

    // Whoever gets here is about to walk into a mouth
    private static void Teeth(Model m)
    {
        for (var row = 0; row < 3; row++)
        {
            var z = 120f + row * 86f;
            for (var i = 0; i < 9; i++)
            {
                var x = 4240f + i * 34f + row * 13f;
                var long_ = 74f + 34f * Hash(i * 3 + row * 7);
                m.Spike(new Vector3(x, -250f, z), new Vector3(x - 8f, -250f + long_ * 1.5f, z - 6f), 19f, 7, Stone.Sand, Ivory, 0.2f);
                if (i % 2 == 0)
                    m.Spike(new Vector3(x + 14f, 30f, z), new Vector3(x + 8f, 30f - long_, z - 4f), 17f, 7, Stone.Sand, Ivory, 0.2f);
            }
        }

        var left = Cuts[(int)Room.Mouth];
        m.Wall(new(left, -420f, 400f), new(4900f, -420f, 400f), new(4900f, 60f, 400f), new(left, 60f, 400f), Stone.Rock, Deep, 90f);
        m.Quad(new(left, 0f, 410f), new(4900f, 0f, 410f), new(4900f, 0f, 60f), new(left, 0f, 60f), Stone.Slabs, Warm, new Vector2(0f, 3f), new Vector2(0f, 1.5f), 70f);
    }

    #endregion
}
