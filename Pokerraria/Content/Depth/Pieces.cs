using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

/// <summary>
///     Things that more than one piece of 3D scenery has.
/// </summary>
internal static class Pieces
{
    private static float Hash(int n) => GUI.TurnBased.BattlePaint.Hash(n);

    /// <summary>
    ///     A soft up and down along something, from -1 to 1.
    /// </summary>
    public static float Wave(float x, int seed)
    {
        var i = MathF.Floor(x);
        var t = x - i;
        t = t * t * (3f - 2f * t);
        return MathHelper.Lerp(Hash((int)i * 13 + seed), Hash((int)i * 13 + 13 + seed), t) * 2f - 1f;
    }

    /// <summary>
    ///     A handful of crystals that grow from the same place.
    /// </summary>
    public static void Crystals(Model m, Vector3 at, int many, int seed, Color tint, float size)
    {
        for (var i = 0; i < many; i++)
        {
            var a = Hash(i * 3 + seed) * MathHelper.TwoPi;
            var lean = (18f + 60f * Hash(i * 5 + seed)) * size;
            var tall = (50f + 110f * Hash(i * 7 + seed)) * size;
            var foot = at + new Vector3(MathF.Cos(a) * 24f, 8f, MathF.Sin(a) * 18f) * size;
            m.Spike(foot, foot + new Vector3(MathF.Cos(a) * lean, -tall, MathF.Sin(a) * lean * 0.5f), (8f + tall * 0.06f), 6, Stone.Crystal, tint, 0.74f, 0.55f);
        }
    }

    /// <summary>
    ///     A round thing that follows a line: a bone, a horn, a root.
    /// </summary>
    /// <param name="radius">How thick it is along the way, from 0 at its start to 1 at its end.</param>
    public static void Tube(Model m, IReadOnlyList<Vector3> line, Func<float, float> radius, int sides, Stone stone, Color tint)
    {
        var last = line.Count - 1;
        Vector3 Way(int i) => Vector3.Normalize(line[Math.Min(last, i + 1)] - line[Math.Max(0, i - 1)]);
        Vector3 Edge(int i, int n)
        {
            var way = Way(i);
            var side = Vector3.Normalize(Vector3.Cross(way, MathF.Abs(way.Z) < 0.8f ? Vector3.UnitZ : Vector3.UnitY));
            var other = Vector3.Cross(way, side);
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / sides);
            return line[i] + (side * cos + other * sin) * radius(i / (float)last);
        }

        for (var i = 0; i < last; i++)
        {
            for (var n = 0; n < sides; n++)
            {
                Vector3 a = Edge(i, n), b = Edge(i, n + 1), c = Edge(i + 1, n + 1), d = Edge(i + 1, n), middle = (line[i] + line[i + 1]) * 0.5f, face = Vector3.Normalize((a + b + c + d) * 0.25f - middle);
                m.Tri(a, b, c, stone, tint, face);
                m.Tri(a, c, d, stone, tint, face);
            }
        }
    }

    /// <summary>
    ///     The points of a curve from one place to another, pulled towards a third one.
    /// </summary>
    public static Vector3[] Bend(Vector3 a, Vector3 b, Vector3 c, int n)
        => Enumerable.Range(0, n).Select(i => i / (n - 1f)).Select(t => a * (1f - t) * (1f - t) + b * (2f * t * (1f - t)) + c * (t * t)).ToArray();

    /// <summary>
    ///     A hanging bowl for a fire (see <see cref="Fire" />).
    /// </summary>
    /// <param name="hangs">How long its chains are.</param>
    public static void Bowl(Model m, Vector3 at, float size, float hangs)
    {
        m.Column(at, 12f * size, 25f * size, 19f * size, 10, Stone.Wood, new Color(255, 214, 150), 1f, false);
        m.Column(at - new Vector3(0f, 13f * size, 0f), 20f * size, 20f * size, 4f, 10, Stone.Dark, Color.White, 1f);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            m.Box(at + new Vector3(side * 21f * size - 1.5f, -hangs, -1.5f), at + new Vector3(side * 21f * size + 1.5f, -16f * size, 1.5f), Stone.Block, Stone.Block, new Color(150, 130, 120), 140f, true);
    }

    /// <summary>
    ///     The fire in a bowl.
    /// </summary>
    /// <param name="lit">How strong it is, from 0 to 1. It flares up as it's lit.</param>
    public static void Fire(Diorama d, Texture2D glow, Texture2D motes, Vector3 at, float size, float lit, float time, int seed)
    {
        if (lit <= 0f)
            return;
        var beat = 0.86f + 0.09f * MathF.Sin(time * 11f + seed * 2.1f) + 0.05f * MathF.Sin(time * 23f + seed);
        var flare = 1f + 1.6f * MathF.Sin(lit * MathF.PI);
        d.Draw(new Standee { Picture = glow, From = glow.Bounds, At = at - new Vector3(0f, 34f * size, 30f * size), Origin = new Vector2(glow.Width, glow.Height) / 2f, Size = new Vector2(2.8f * size * beat * lit * flare), Tint = new Color(255, 138, 54) * 0.55f, Light = true });
        for (var k = 0; k < 4; k++)
        {
            var life = (time * (1.5f + 0.2f * k) + k * 0.25f + seed * 0.13f) % 1f;
            d.Draw(new Standee
            {
                Picture = motes, From = new Rectangle(Math.Min(5, (int)(life * 6f)) * 16, (int)Look.Flame * 16, 16, 16), At = at + new Vector3((Hash(k + seed * 5) - 0.5f) * 22f * size + MathF.Sin(time * 7f + k * 2f + seed) * 3f, -(20f + life * 46f) * size, -2f - k),
                Origin = new Vector2(8f), Size = new Vector2(3.6f * size * lit * (0.7f + 0.3f * flare)), Tint = Color.Lerp(new Color(255, 232, 140), new Color(255, 92, 30), life), Light = true, Mirrored = (k & 1) == 1
            });
        }
    }

    /// <summary>
    ///     Two eyes in the dark.
    /// </summary>
    /// <param name="shine">How bright they are, from 0 to 1.</param>
    /// <param name="open">How open: 0 while it blinks.</param>
    public static void Eyes(Diorama d, Texture2D glow, Vector3 at, float shine, float open, float size = 1f)
    {
        if (shine <= 0.01f)
            return;
        for (var side = -1; side <= 1; side += 2)
        {
            var one = at + new Vector3(side * 25f, side * 2f, 0f) * size;
            d.Draw(new Standee { Picture = glow, From = glow.Bounds, At = one, Origin = new Vector2(glow.Width, glow.Height) / 2f, Size = new Vector2(1.7f, 1f) * (size * (0.6f + 0.4f * shine)), Tint = new Color(255, 176, 60) * (0.8f * shine * (0.3f + 0.7f * open)), Light = true });
            if (open > 0.05f)
                d.Draw(new Standee { Picture = glow, From = new Rectangle(56, 56, 16, 16), At = one - new Vector3(0f, 0f, 2f), Origin = new Vector2(8f), Size = new Vector2(1.25f, 0.5f * open) * (size * (0.4f + 0.6f * shine)), Tint = new Color(255, 246, 200) * shine, Light = true, Lean = side * 0.42f });
        }
    }
}
