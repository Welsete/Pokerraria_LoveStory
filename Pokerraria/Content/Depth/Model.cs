using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.Depth;

/// <summary>
///     What something of the 3D scenery is made of, in the order of its sheet (<c>tools/gym/draw_stone.py</c>).
/// </summary>
internal enum Stone : byte { Rock, Slabs, Bricks, Frieze, Shaft, Block, Gate, Sand, Crystal, Wood, Ring, Plain, Moss, Ore, Cloth, Dark }

/// <summary>
///     A solid thing built from flat faces. Everything of the scenery uses the world's own directions and pixels: X to the
///     right, Y down, and Z away from the eye, with 0 where Terraria's world is. Only math: nothing here knows about the
///     game.
/// </summary>
internal sealed class Model
{
    public struct Corner
    {
        public Vector3 At, Out; // Out is the way its face looks
        public Vector2 Uv;
        public Color Tint;
        public float Glow; // How much of its light is its own, 0 to 1
    }

    /// <summary>
    ///     How many of the world's pixels a whole picture of a stone covers.
    /// </summary>
    public const float Grain = 256f;

    public static readonly int Kinds = Enum.GetValues<Stone>().Length;

    public readonly List<Corner> Corners = [];
    public readonly List<int>[] Faces = Enumerable.Range(0, Kinds).Select(_ => new List<int>()).ToArray();

    public void Clear()
    {
        Corners.Clear();
        foreach (var list in Faces)
            list.Clear();
    }

    /// <summary>
    ///     A flat piece from its four corners as seen from the side it faces: top left, top right, bottom right and bottom
    ///     left. It's cut in cells so the light can change along it.
    /// </summary>
    /// <param name="u">Which part of the picture it shows from the first corner to the second...</param>
    /// <param name="v">...and from the first to the fourth. In whole pictures.</param>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Stone stone, Color tint, Vector2 u, Vector2 v, float cell = 110f, float glow = 0f)
    {
        var face = Vector3.Cross(d - a, b - a);
        if (face.LengthSquared() < 1e-4f)
            face = Vector3.Cross(a - c, b - c);
        face = Vector3.Normalize(face);
        var across = Math.Clamp((int)MathF.Ceiling(Math.Max(Vector3.Distance(a, b), Vector3.Distance(d, c)) / cell), 1, 60);
        var down = Math.Clamp((int)MathF.Ceiling(Math.Max(Vector3.Distance(a, d), Vector3.Distance(b, c)) / cell), 1, 60);
        var first = Corners.Count;
        for (var j = 0; j <= down; j++)
        {
            for (var i = 0; i <= across; i++)
            {
                float s = i / (float)across, t = j / (float)down;
                Corners.Add(new Corner { At = Vector3.Lerp(Vector3.Lerp(a, b, s), Vector3.Lerp(d, c, s), t), Out = face, Uv = new Vector2(MathHelper.Lerp(u.X, u.Y, s), MathHelper.Lerp(v.X, v.Y, t)), Tint = tint, Glow = glow });
            }
        }

        var faces = Faces[(int)stone];
        for (var j = 0; j < down; j++)
        {
            for (var i = 0; i < across; i++)
            {
                var k = first + j * (across + 1) + i;
                faces.AddRange([k, k + 1, k + across + 2, k, k + across + 2, k + across + 1]);
            }
        }
    }

    /// <summary>
    ///     A flat piece covered with its stone at the size stones have everywhere.
    /// </summary>
    public void Wall(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Stone stone, Color tint, float cell = 110f, float grain = Grain, Vector2 start = default)
        => Quad(a, b, c, d, stone, tint, new Vector2(start.X, start.X + Vector3.Distance(a, b) / grain), new Vector2(start.Y, start.Y + Vector3.Distance(a, d) / grain), cell);

    /// <summary>
    ///     A box without its bottom and back, which are never seen, unless asked for.
    /// </summary>
    public void Box(Vector3 min, Vector3 max, Stone sides, Stone top, Color tint, float cell = 110f, bool all = false, float grain = Grain)
    {
        float x0 = min.X, x1 = max.X, y0 = min.Y, y1 = max.Y, z0 = min.Z, z1 = max.Z;
        var from = new Vector2(x0 / grain, 0f);
        Wall(new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), sides, tint, cell, grain, from);
        Wall(new(x0, y0, z1), new(x0, y0, z0), new(x0, y1, z0), new(x0, y1, z1), sides, tint, cell, grain);
        Wall(new(x1, y0, z0), new(x1, y0, z1), new(x1, y1, z1), new(x1, y1, z0), sides, tint, cell, grain);
        Wall(new(x0, y0, z1), new(x1, y0, z1), new(x1, y0, z0), new(x0, y0, z0), top, tint, cell, grain, from);
        if (!all)
            return;
        Wall(new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1), top, tint, cell, grain);
        Wall(new(x1, y0, z1), new(x0, y0, z1), new(x0, y1, z1), new(x1, y1, z1), sides, tint, cell, grain);
    }

    /// <summary>
    ///     A standing column: as many sides as asked for, each lit on its own.
    /// </summary>
    /// <param name="foot">The middle of its bottom.</param>
    /// <param name="turns">How many pictures go around it.</param>
    public void Column(Vector3 foot, float radius, float topRadius, float height, int sides, Stone stone, Color tint, float turns = 2f, bool cap = true, Stone capStone = Stone.Slabs)
    {
        for (var i = 0; i < sides; i++)
        {
            Vector3 Edge(int n, float r, float y)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * (n + 0.5f) / sides);
                return foot + new Vector3(cos * r, y, sin * r);
            }

            Quad(Edge(i, topRadius, -height), Edge(i + 1, topRadius, -height), Edge(i + 1, radius, 0f), Edge(i, radius, 0f), stone, tint, new Vector2(i, i + 1) * turns / sides, new Vector2(0f, height / Grain), 120f);
            if (cap)
                Tri(Edge(i, topRadius, -height), Edge(i + 1, topRadius, -height), foot - new Vector3(0f, height, 0f), capStone, tint, -Vector3.UnitY);
        }
    }

    /// <summary>
    ///     A round floor with one whole picture on it.
    /// </summary>
    public void Disc(Vector3 at, float radius, int sides, int rings, Stone stone, Color tint)
    {
        var first = Corners.Count;
        for (var ring = 0; ring <= rings; ring++)
        {
            for (var i = 0; i < sides; i++)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / sides);
                var r = ring / (float)rings;
                Corners.Add(new Corner { At = at + new Vector3(cos * r * radius, 0f, sin * r * radius), Out = -Vector3.UnitY, Uv = new Vector2(0.5f + cos * r * 0.5f, 0.5f - sin * r * 0.5f), Tint = tint });
                if (ring == 0)
                    continue;
                int a = first + (ring - 1) * sides + i, b = first + (ring - 1) * sides + (i + 1) % sides, c = a + sides, d = b + sides;
                Faces[(int)stone].AddRange([a, b, d, a, d, c]);
            }
        }
    }

    /// <summary>
    ///     Something round and flat that looks at the eye, with a round part of a picture on it.
    /// </summary>
    /// <param name="middle">The middle of that part, in whole pictures, and how far it goes.</param>
    public void Face(Vector3 at, float radius, int sides, Stone stone, Color tint, Vector2 middle, float reach, float glow = 0f)
    {
        var first = Corners.Count;
        Corners.Add(new Corner { At = at, Out = -Vector3.UnitZ, Uv = middle, Tint = tint, Glow = glow });
        for (var i = 0; i < sides; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / sides);
            Corners.Add(new Corner { At = at + new Vector3(cos * radius, sin * radius, 0f), Out = -Vector3.UnitZ, Uv = middle + new Vector2(cos, sin) * reach, Tint = tint, Glow = glow });
            Faces[(int)stone].AddRange([first, first + 1 + i, first + 1 + (i + 1) % sides]);
        }
    }

    public void Tri(Vector3 a, Vector3 b, Vector3 c, Stone stone, Color tint, Vector3? face = null, float glow = 0f)
    {
        var normal = face ?? Vector3.Normalize(Vector3.Cross(c - a, b - a));
        var first = Corners.Count;
        // The picture is laid flat over it, from whichever side it faces the most
        var flat = MathF.Abs(normal.Y) > 0.6f;
        foreach (var at in (ReadOnlySpan<Vector3>)[a, b, c])
            Corners.Add(new Corner { At = at, Out = normal, Uv = (flat ? new Vector2(at.X, at.Z) : new Vector2(at.X + at.Z, at.Y)) / Grain, Tint = tint, Glow = glow });
        Faces[(int)stone].AddRange([first, first + 1, first + 2]);
    }

    private static readonly Vector3[] BallCorners;
    private static readonly int[] BallFaces;

    static Model()
    {
        // Twenty triangles, each cut in four
        var t = (1f + MathF.Sqrt(5f)) / 2f;
        List<Vector3> at =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1)
        ];
        for (var i = 0; i < at.Count; i++)
            at[i] = Vector3.Normalize(at[i]);
        int[] faces = [0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1];
        var cut = new List<int>();
        var middles = new Dictionary<(int, int), int>();

        int Middle(int a, int b)
        {
            var key = (Math.Min(a, b), Math.Max(a, b));
            if (middles.TryGetValue(key, out var known))
                return known;
            at.Add(Vector3.Normalize(at[a] + at[b]));
            return middles[key] = at.Count - 1;
        }

        for (var i = 0; i < faces.Length; i += 3)
        {
            int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
            cut.AddRange([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca]);
        }

        BallCorners = at.ToArray();
        BallFaces = cut.ToArray();
    }

    private static float Hash(int n)
    {
        unchecked
        {
            var h = (uint)n * 747796405u + 2891336453u;
            h = ((h >> (int)((h >> 28) + 4)) ^ h) * 277803737u;
            return ((h >> 22) ^ h) % 65536u / 65535f;
        }
    }

    /// <summary>
    ///     A rough boulder with flat facets. It's another one with each <paramref name="seed" />.
    /// </summary>
    public void Boulder(Vector3 at, Vector3 size, int seed, Stone stone, Color tint, Matrix? turn = null, float rough = 0.34f, float glow = 0f)
    {
        Span<Vector3> corners = stackalloc Vector3[BallCorners.Length];
        for (var i = 0; i < corners.Length; i++)
        {
            var c = BallCorners[i] * (1f - rough * Hash(seed * 131 + i * 17)) * size;
            corners[i] = (turn is { } m ? Vector3.TransformNormal(c, m) : c) + at;
        }

        for (var i = 0; i < BallFaces.Length; i += 3)
        {
            Vector3 a = corners[BallFaces[i]], b = corners[BallFaces[i + 1]], c = corners[BallFaces[i + 2]];
            var face = Vector3.Cross(b - a, c - a);
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : -Vector3.UnitY;
            if (Vector3.Dot(face, (a + b + c) / 3f - at) < 0f)
                face = -face;
            Tri(a, b, c, stone, tint, face, glow);
        }
    }

    /// <summary>
    ///     A small broken piece: eight faces, each with its own light already in it.
    /// </summary>
    /// <param name="light">The light on a face at a place.</param>
    public void Chip(Vector3 at, Vector3 size, Matrix turn, int seed, Stone stone, Color tint, Func<Vector3, Vector3, Vector3> light)
    {
        Span<Vector3> ends = stackalloc Vector3[6];
        for (var i = 0; i < 6; i++)
        {
            var axis = (i / 2) switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ } * (i % 2 == 0 ? 1f : -1f);
            axis += new Vector3(Hash(seed * 7 + i) - 0.5f, Hash(seed * 11 + i) - 0.5f, Hash(seed * 13 + i) - 0.5f) * 0.7f;
            ends[i] = Vector3.TransformNormal(axis * size, turn);
        }

        for (var i = 0; i < 8; i++)
        {
            Vector3 a = ends[i & 1], b = ends[2 + (i >> 1 & 1)], c = ends[4 + (i >> 2 & 1)];
            var face = Vector3.Cross(c - a, b - a);
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : -Vector3.UnitY;
            if (Vector3.Dot(face, a + b + c) < 0f)
                face = -face;
            var lit = light(at, face);
            Tri(at + a, at + b, at + c, stone, new Color(Math.Min(1f, lit.X) * tint.R / 255f, Math.Min(1f, lit.Y) * tint.G / 255f, Math.Min(1f, lit.Z) * tint.B / 255f), face, 1f);
        }
    }

    /// <summary>
    ///     A piece of a column, turned any way, with its light already in it.
    /// </summary>
    public void Drum(Vector3 at, float radius, float half, Matrix turn, Stone stone, Color tint, Func<Vector3, Vector3, Vector3> light)
    {
        const int sides = 10;
        var up = Vector3.TransformNormal(Vector3.UnitY, turn);

        Color Lit(Vector3 way)
        {
            var lit = light(at, way);
            return new Color(Math.Min(1f, lit.X) * tint.R / 255f, Math.Min(1f, lit.Y) * tint.G / 255f, Math.Min(1f, lit.Z) * tint.B / 255f);
        }

        Color above = Lit(-up), below = Lit(up);
        for (var i = 0; i < sides; i++)
        {
            Vector3 Edge(float n)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / sides);
                return Vector3.TransformNormal(new Vector3(cos, 0f, sin), turn);
            }

            Vector3 a = Edge(i) * radius, b = Edge(i + 1) * radius;
            Quad(at + a - up * half, at + b - up * half, at + b + up * half, at + a + up * half, stone, Lit(Edge(i + 0.5f)), new Vector2(i, i + 1) * 0.2f, new Vector2(0f, half / 128f), 9999f, 1f);
            Tri(at + a - up * half, at + b - up * half, at - up * half, Stone.Slabs, above, -up, 1f);
            Tri(at + a + up * half, at + b + up * half, at + up * half, Stone.Slabs, below, up, 1f);
        }
    }

    /// <summary>
    ///     A flat piece of something with a picture on it, thick as asked, with its light already in it.
    /// </summary>
    /// <param name="part">Which part of the picture, in whole pictures.</param>
    public void Shard(Vector3 at, Vector3 half, Matrix turn, Stone stone, Vector4 part, Func<Vector3, Vector3, Vector3> light)
    {
        for (var side = 0; side < 6; side++)
        {
            var (o, r, d) = side switch
            {
                0 => (-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), 1 => (Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY), 2 => (-Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY),
                3 => (Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY), 4 => (-Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ), _ => (Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ)
            };
            (o, r, d) = (Vector3.TransformNormal(o * half, turn), Vector3.TransformNormal(r * half, turn), Vector3.TransformNormal(d * half, turn));
            var lit = light(at, Vector3.Normalize(o));
            var tint = new Color(Math.Min(1f, lit.X), Math.Min(1f, lit.Y), Math.Min(1f, lit.Z));
            var front = side < 2;
            Quad(at + o - r - d, at + o + r - d, at + o + r + d, at + o - r + d, front ? stone : Stone.Block, tint, front ? new Vector2(part.X, part.Z) : new Vector2(0f, 0.2f), front ? new Vector2(part.Y, part.W) : new Vector2(0f, 0.2f), 9999f, 1f);
        }
    }

    /// <summary>
    ///     A spike of stone or crystal, from its foot to its tip.
    /// </summary>
    /// <param name="shoulder">Where it starts to close, from 0 (at once) to 1.</param>
    public void Spike(Vector3 foot, Vector3 tip, float radius, int sides, Stone stone, Color tint, float shoulder = 0f, float glow = 0f)
    {
        var way = tip - foot;
        if (way.LengthSquared() < 1f)
            return;
        var axis = Vector3.Normalize(way);
        var side = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
        var other = Vector3.Cross(axis, side);
        for (var i = 0; i < sides; i++)
        {
            Vector3 Edge(int n, float r)
            {
                var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / sides);
                return (side * cos + other * sin) * r;
            }

            var neck = foot + way * shoulder;
            Vector3 a = foot + Edge(i, radius * 0.86f), b = foot + Edge(i + 1, radius * 0.86f), c = neck + Edge(i + 1, radius), d = neck + Edge(i, radius);
            var face = Vector3.Normalize(Edge(i, 1f) + Edge(i + 1, 1f) + axis * (shoulder > 0f ? 0f : radius / way.Length()));
            if (shoulder > 0f)
            {
                Tri(a, b, c, stone, tint, face, glow);
                Tri(a, c, d, stone, tint, face, glow);
            }
            else
                (c, d) = (b, a);

            Tri(d, c, tip, stone, tint, Vector3.Normalize(face + axis * 0.35f), glow);
        }
    }
}
