using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

/// <summary>
///     The leader's ball in the scenes, and the light it brings a Pokémon back with.
/// </summary>
internal struct Capsule
{
    public Vector3 At;
    public float Size; // Its radius. None when there's no ball
    public float Open; // 0 shut, 1 wide open
    public float Turn, Tip; // Which way its button looks (0 at the eye, a quarter turn to the left or to the right), and how much it leans to a side. In radians
    public float Shine; // How strong the light of its button is, and what comes out of it when it's open
    public Vector3 To; // Where its light goes
    public float Reach; // How much of the way that light has gone. None when it's off
}

// The ball, in three dimensions like the hall itself
internal sealed partial class BrockHall
{
    public Capsule Capsule;

    private static readonly Color BallRed = new(232, 52, 62), BallWhite = new(246, 242, 238), BallBand = new(44, 40, 58), BallInside = new(74, 66, 88), RecallRed = new(255, 44, 54), RecallPink = new(255, 176, 168);

    private void DrawCapsule()
    {
        var ball = Capsule;
        var place = Matrix.CreateRotationZ(ball.Tip) * Matrix.CreateRotationY(ball.Turn);
        // The top half swings back on its hinge
        var hinge = Matrix.CreateTranslation(0f, 0f, -1f) * Matrix.CreateRotationX(-1.75f * ball.Open) * Matrix.CreateTranslation(0f, 0f, 1f);
        Vector3 key = Vector3.Normalize(new Vector3(-0.4f, -0.7f, -0.62f)), own = Now(ball.At, -Vector3.UnitZ);
        var around = new Vector3(0.55f) + own * 0.5f;

        Vector3 Put(Vector3 at, bool top) => ball.At + Vector3.TransformNormal(top ? Vector3.Transform(at, hinge) : at, place) * ball.Size;
        Color Lit(Color color, Vector3 way, bool top, float shiny)
        {
            way = Vector3.TransformNormal(top ? Vector3.TransformNormal(way, hinge) : way, place);
            var by = Vector3.Dot(way, key);
            // In a few steps, like something drawn by hand
            var step = by > 0.94f ? 1.3f : by > 0.42f ? 1f : by > -0.12f ? 0.78f : 0.56f;
            var lit = Vector3.Min(Vector3.One, color.ToVector3() * around * step);
            return Color.Lerp(new Color(lit), Color.White, by > 0.965f ? shiny : 0f);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint) => _loose.Quad(a, b, c, d, Stone.Plain, tint, new Vector2(0.4f, 0.41f), new Vector2(0.4f, 0.41f), 9999f, 1f);

        const int sides = 18, rings = 6;
        const float band = 0.13f; // Half of how tall its belt is, in radians
        static Vector3 Round(float turn, float high)
        {
            var (sin, cos) = MathF.SinCos(turn);
            var (up, flat) = MathF.SinCos(high);
            return new Vector3(sin * flat, -up, -cos * flat);
        }

        for (var half = 0; half < 2; half++)
        {
            var top = half == 0;
            var way = top ? 1f : -1f;
            for (var i = 0; i < sides; i++)
            {
                float a0 = MathHelper.TwoPi * i / sides, a1 = MathHelper.TwoPi * (i + 1) / sides;
                for (var ring = 0; ring <= rings; ring++)
                {
                    // The first one is the belt
                    var h0 = way * (ring == 0 ? 0f : MathHelper.Lerp(band, MathHelper.PiOver2, (ring - 1f) / rings));
                    var h1 = way * (ring == 0 ? band : MathHelper.Lerp(band, MathHelper.PiOver2, ring / (float)rings));
                    var color = ring == 0 ? BallBand : top ? BallRed : BallWhite;
                    Face(Put(Round(a0, h1), top), Put(Round(a1, h1), top), Put(Round(a1, h0), top), Put(Round(a0, h0), top), Lit(color, Round((a0 + a1) / 2f, (h0 + h1) / 2f), top, top ? 0.7f : 1f));
                }

                if (ball.Open <= 0f)
                    continue;
                // What's seen of its inside
                var glow = Color.Lerp(BallInside, RecallPink, ball.Shine);
                Face(Put(Vector3.Zero, top), Put(Vector3.Zero, top), Put(Round(a1, 0f) * 0.96f, top), Put(Round(a0, 0f) * 0.96f, top), glow);
            }
        }

        // The button
        for (var part = 0; part < 3; part++)
        {
            var (r, z, color) = part switch { 0 => (0.36f, -1.0f, BallBand), 1 => (0.25f, -1.05f, BallWhite), _ => (0.13f, -1.08f, Color.Lerp(new Color(206, 200, 206), RecallRed, Math.Min(1f, ball.Shine * 1.4f))) };
            for (var i = 0; i < 12; i++)
            {
                var (s0, c0) = MathF.SinCos(MathHelper.TwoPi * i / 12f);
                var (s1, c1) = MathF.SinCos(MathHelper.TwoPi * (i + 1) / 12f);
                Vector3 one = new(c0 * r, s0 * r, z), two = new(c1 * r, s1 * r, z), middle = new(0f, 0f, z);
                Face(Put(middle, false), Put(middle, false), Put(one, false), Put(two, false), Lit(color, -Vector3.UnitZ, false, 0f));
            }
        }
    }

    // The light between the ball and whoever comes back to it
    private void DrawRecall(Diorama d, float time)
    {
        var ball = Capsule;
        var round = new Vector2(_glow.Width, _glow.Height) / 2f;
        if (ball.Shine > 0f)
        {
            d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = ball.At + (d.EyeAt - ball.At) * 0.06f, Origin = round, Size = new Vector2(ball.Size * (0.05f + 0.035f * ball.Open) * (1f + 0.08f * MathF.Sin(time * 47f))), Tint = RecallRed * (0.85f * Math.Min(1f, ball.Shine)), Light = true });
            if (ball.Open > 0f)
                d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = ball.At + (d.EyeAt - ball.At) * 0.07f, Origin = round, Size = new Vector2(ball.Size * 0.034f * ball.Open), Tint = RecallPink * Math.Min(1f, ball.Shine), Light = true });
        }

        if (ball.Reach <= 0f)
            return;
        const int parts = 26;
        var line = (ball.To - ball.At) * ball.Reach;
        var length = line.Length();
        if (length < 2f)
            return;
        var eye = Vector3.Normalize(d.EyeAt - (ball.At + line * 0.5f));
        var across = Vector3.Normalize(Vector3.Cross(line, eye));
        for (var pass = 0; pass < 4; pass++)
        {
            var (wide, tint) = pass switch { 0 => (15f, new Color(150, 8, 26) * 0.55f), 1 => (7.5f, RecallRed), 2 => (3.6f, RecallPink), _ => (1.6f, Color.White) };
            Vector3 last = default;
            var lastWide = 0f;
            for (var i = 0; i <= parts; i++)
            {
                var t = i / (float)parts;
                var held = MathF.Sin(t * MathF.PI); // Both ends stay where they are
                var wave = (MathF.Sin(t * 17f - time * 46f) * 7f + MathF.Sin(t * 41f + time * 71f) * 3f) * held;
                var at = ball.At + line * t + across * wave + eye * (3f + pass);
                var half = wide * (0.42f + 0.58f * t) * (0.85f + 0.15f * MathF.Sin(t * 30f - time * 60f));
                if (i > 0)
                    d.Ray(last - across * lastWide, last + across * lastWide, at + across * half, at - across * half, tint, tint);
                (last, lastWide) = (at, half);
            }
        }

        d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = ball.At + line + eye * 8f, Origin = round, Size = new Vector2(1.1f + 0.12f * MathF.Sin(time * 53f)), Tint = RecallRed * 0.8f, Light = true });
    }

    /// <summary>
    ///     Sparks that run from someone to the ball that takes them back.
    /// </summary>
    public void Stream(Vector3 from, float around)
    {
        var at = from + Any(around);
        var ticks = Roll(12f, 20f);
        // They slow down a little every tick (see Update): fast enough to get there all the same
        var way = (Capsule.At - at) / (ticks * 0.72f);
        _bits.Add(new Bit { At = at, Move = way, Fall = 0f, Length = ticks, Size = Roll(1.8f, 3.2f), Tint = Color.Lerp(RecallRed, RecallPink, Roll(0f, 1f)), Look = Look.Star, Light = true, Seed = (byte)(_seeds % 251) });
    }
}
