using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Depth;

// What moves in the caves: fires, steam, dust, the light of what's molten, and whoever is behind the rock
internal sealed partial class BrockCaves
{
    private readonly Rubble _rubble;
    private readonly Model _loose = new();

    /// <summary>
    ///     How lit each room is, 0 to 1.
    /// </summary>
    public float[] Lit = new float[Rooms];

    /// <summary>
    ///     Something with two eyes in the dark: where it is, how bright they are, and how open (0 while it blinks).
    /// </summary>
    public (Vector3 At, float Shine, float Open) Eyes;

    /// <summary>
    ///     The eye carved over the levers: how open it is, where it looks, from -1 to 1 each way, and how angry it is.
    /// </summary>
    public (float Open, Vector2 Look, float Anger) Eye;

    /// <summary>
    ///     A boulder on its way down the stairs: where its middle is, how big, and how much it has turned. No size when
    ///     there's none.
    /// </summary>
    public (Vector3 At, float Radius, float Turned) Boulder;

    public float Time { get; private set; }

    /// <summary>
    ///     What's loose: whoever makes something happen here throws it around with it.
    /// </summary>
    public Rubble Loose => _rubble;

    public void Reset()
    {
        _rubble.Clear();
        Eyes = default;
        Eye = default;
        Boulder = default;
    }

    public void Update()
    {
        Time += 1f / 60f;
        _rubble.Update();
        if (Lit[(int)Room.Breath] > 0.2f && Hash((int)(Time * 60f)) < 0.05f)
            Spit(Lakes[0].From, Lakes[0].To);
        if (Lit[(int)Room.Run] > 0.2f && Hash((int)(Time * 60f) + 77) < 0.05f)
            Spit(Lakes[1].From, Lakes[1].To);
    }

    // A bubble of what's molten bursts
    private void Spit(float from, float to)
    {
        var at = new Vector3(MathHelper.Lerp(from, to, Hash((int)(Time * 977f))), LakeY - 6f, 200f + 500f * Hash((int)(Time * 1511f)));
        _rubble.Shine(at, new Vector3(1.1f, 0.42f, 0.12f), 60f, 22f);
        for (var i = 0; i < 4; i++)
            _rubble.Steam(at, new Vector3(1.4f * Wave(Time * 7f + i, 5), -1.6f - i * 0.5f, 0f), 46f, 2.4f, new Color(255, 146, 60), 0.6f);
    }

    /// <summary>
    ///     The mountain breathes out through one of its mouths.
    /// </summary>
    /// <param name="at">The middle of the mouth.</param>
    /// <param name="high">How far up its breath goes.</param>
    /// <param name="strength">How strong it is, 0 to 1: a little while it's only about to.</param>
    public void Blow(Vector2 at, float high, float strength)
    {
        var many = strength >= 1f ? 3 : 1;
        for (var i = 0; i < many; i++)
        {
            var n = (int)(Time * 60f) * 3 + i;
            var off = new Vector3((Hash(n * 5) - 0.5f) * 40f, 0f, 26f + 40f * Hash(n * 7));
            var speed = strength >= 1f ? 9.5f + 3f * Hash(n * 11) : 1.8f;
            _rubble.Steam(new Vector3(at, 0f) + off, new Vector3((Hash(n * 13) - 0.5f) * 0.5f, -speed, 0f), strength >= 1f ? high / speed * 1.15f : 26f, strength >= 1f ? 4.4f : 2.4f, new Color(238, 222, 226), strength >= 1f ? 0.4f : 0.26f);
        }
    }

    // The light on what moves: the scenery's own, as lit as its room is
    private Vector3 Now(Vector3 at, Vector3 way) => Light(at, way) * MathHelper.Lerp(0.3f, 1f, Lit[RoomAt(at.X)]);

    #region Drawing

    /// <summary>
    ///     Draws what an eye sees.
    /// </summary>
    public void Draw(Diorama d, Eye eye)
    {
        // How far to each side something is still seen at the end of the cavern
        var far = eye.View.X * 0.5f * (eye.Away + FarBack + 260f) / eye.Away;
        for (var i = 0; i < Rooms; i++)
        {
            // The first and the last one go on past the caves
            float from = i == 0 ? -420f : Cuts[i], to = i == Rooms - 1 ? 4900f : Cuts[i + 1];
            if (from > eye.At.X + far || to < eye.At.X - far)
                continue;
            d.Draw(_parts[i], new Color(Vector3.Lerp(new Vector3(0.2f, 0.21f, 0.34f), Vector3.One, Lit[i])));
        }

        _loose.Clear();
        _rubble.Fill(_loose);
        d.Draw(_loose, _rubble.Light);
        if (Boulder.Radius > 0f)
        {
            // What can hit someone stands out from what can't
            _loose.Clear();
            _loose.Boulder(Boulder.At, new Vector3(Boulder.Radius * 1.12f), 77, Stone.Rock, new Color(255, 232, 214), Matrix.CreateRotationZ(Boulder.Turned), 0.2f);
            d.Draw(_loose, (at, way) => _rubble.Light(at, way) * 1.1f + new Vector3(0.46f, 0.4f, 0.38f) * (0.7f - 0.5f * way.Y));
        }

        DrawEye(d);
        foreach (var (from, to) in Lakes)
            DrawLake(d, from, to);
        DrawFires(d, eye, far);
        DrawAir(d, eye);
        _rubble.Draw(d);
        Pieces.Eyes(d, _glow, Eyes.At, Eyes.Shine, Eyes.Open);
    }

    // The heat of what's molten: light that goes up from it, brighter in some places than in others
    private void DrawLake(Diorama d, float from, float to)
    {
        var room = RoomAt((from + to) * 0.5f);
        var lit = 0.25f + 0.75f * Lit[room];
        var round = new Vector2(_glow.Width, _glow.Height) / 2f;
        const int parts = 7;
        for (var j = 0; j < 4; j++)
        {
            var z = 170f + j * 230f;
            for (var i = 0; i < parts; i++)
            {
                var beat = 0.72f + 0.28f * MathF.Sin(Time * (0.7f + 0.13f * i) + i * 1.9f + j * 2.3f);
                float x0 = MathHelper.Lerp(from, to, i / (float)parts), x1 = MathHelper.Lerp(from, to, (i + 1f) / parts);
                var hot = new Color(new Vector3(1f, 0.42f, 0.1f) * (0.34f * beat * lit));
                d.Ray(new(x0, LakeY - 170f, z), new(x1, LakeY - 170f, z), new(x1, LakeY, z), new(x0, LakeY, z), Color.Black, hot);
            }

            for (var i = 0; i < 5; i++)
            {
                var at = new Vector3(MathHelper.Lerp(from, to, (i + 0.5f + 0.3f * Wave(Time * 0.2f + i, j)) / 5f), LakeY, z);
                d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = at, Origin = round, Size = new Vector2(3.4f, 0.7f), Tint = new Color(new Vector3(1f, 0.55f, 0.16f) * (0.7f * lit)), Light = true });
            }
        }
    }

    private void DrawFires(Diorama d, Eye eye, float far)
    {
        for (var i = 0; i < _fires.Count; i++)
        {
            var (at, size, _, room) = _fires[i];
            if (MathF.Abs(at.X - eye.At.X) < far)
                Pieces.Fire(d, _glow, _motes, at, size, MathHelper.Clamp(Lit[room] * 1.6f - 0.3f, 0f, 1f), Time, i);
        }
    }

    // The light that finds a way in, and what floats in it
    private static readonly (float X, float Lean, float Wide, float Z, Vector3 Color)[] Beams =
    [
        (90f, 0.25f, 60f, 300f, new(0.34f, 0.55f, 0.72f)), (700f, 0.2f, 90f, 640f, new(0.3f, 0.5f, 0.7f)), (900f, 0.16f, 60f, 420f, new(0.26f, 0.44f, 0.62f)), (1500f, -0.2f, 70f, 620f, new(0.42f, 0.3f, 0.6f)),
        (1990f, 0.3f, 80f, 470f, new(0.5f, 0.48f, 0.62f)), (2300f, 0.26f, 60f, 360f, new(0.46f, 0.42f, 0.58f)), (3130f, 0.2f, 80f, 560f, new(0.42f, 0.32f, 0.66f)), (3500f, 0.2f, 60f, 700f, new(0.4f, 0.3f, 0.62f))
    ];

    private void DrawAir(Diorama d, Eye eye)
    {
        for (var i = 0; i < Beams.Length; i++)
        {
            var (x, lean, wide, z, color) = Beams[i];
            var sway = (0.7f + 0.3f * MathF.Sin(Time * (0.3f + 0.05f * i) + i * 2f)) * (0.35f + 0.65f * Lit[RoomAt(x)]);
            var tint = color * 0.34f * sway;
            var low = Ground[RoomAt(x)];
            d.Ray(new(x - wide, FarRoof, z), new(x + wide * 0.6f, FarRoof, z), new(x + lean * 1100f + wide * 1.7f, low, z), new(x + lean * 1100f - wide * 1.4f, low, z), new Color(tint), new Color(tint * 0.16f));
        }

        for (var i = 0; i < 64; i++)
        {
            // Always around the eye, wherever it goes
            const float across = 1500f, down = 760f;
            float x = Hash(i * 7) * across + Time * (4f + 9f * Hash(i * 3)), y = Hash(i * 11) * down - Time * (2f + 5f * Hash(i * 5));
            x = eye.At.X - across / 2f + ((x - eye.At.X) % across + across) % across;
            y = eye.At.Y - down / 2f + ((y - eye.At.Y) % down + down) % down;
            var room = RoomAt(x);
            var glint = (0.25f + 0.75f * MathF.Abs(MathF.Sin(Time * 0.9f + i))) * (0.3f + 0.7f * Lit[room]);
            var tint = room switch { 0 or 1 => new Vector3(0.5f, 0.8f, 1f), 2 => new Vector3(1f, 0.62f, 0.36f), 5 => new Vector3(0.8f, 0.6f, 1f), _ => new Vector3(1f, 0.86f, 0.66f) };
            d.Draw(new Standee { Picture = _glow, From = new Rectangle(60, 60, 8, 8), At = new Vector3(x, y, 60f + 420f * Hash(i * 13)), Origin = new Vector2(4f), Size = new Vector2(0.5f), Tint = new Color(tint * glint * 0.8f), Light = true });
        }
    }

    // Two lids of stone over a light. Between them something looks around
    private void DrawEye(Diorama d)
    {
        const float wide = 96f, tall = 52f;
        var at = WatcherAt - new Vector3(0f, 0f, 10f);
        var (open, look, anger) = Eye;
        var lit = 0.3f + 0.7f * Lit[(int)Room.Levers];
        const int parts = 16;
        _loose.Clear();

        // How far a lid is from the middle, from one corner of the eye to the other
        float Curve(float t) => MathF.Sin(t * MathF.PI) * tall;
        for (var i = 0; i < parts; i++)
        {
            float t0 = i / (float)parts, t1 = (i + 1f) / parts, x0 = at.X + (t0 * 2f - 1f) * wide, x1 = at.X + (t1 * 2f - 1f) * wide;
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                // Its lash line goes from one side of the eye to its rim as it opens
                float Edge(float t) => at.Y + MathHelper.Lerp(Curve(t) * 0.42f, way * Curve(t), way < 0f ? open : 0.55f + 0.45f * open);
                float Rim(float t) => at.Y + way * (Curve(t) + 7f);
                Vector3 a = new(x0, Rim(t0), at.Z), b = new(x1, Rim(t1), at.Z), c = new(x1, Edge(t1), at.Z - 12f), e = new(x0, Edge(t0), at.Z - 12f);
                if (way < 0f)
                    _loose.Quad(a, b, c, e, Stone.Block, new Color(214, 184, 170), new Vector2(t0, t1), new Vector2(0f, 0.3f), 60f);
                else
                    _loose.Quad(e, c, b, a, Stone.Block, new Color(186, 158, 150), new Vector2(t0, t1), new Vector2(0f, 0.3f), 60f);
            }

            // Behind them
            _loose.Quad(new(x0, at.Y - Curve(t0), at.Z + 6f), new(x1, at.Y - Curve(t1), at.Z + 6f), new(x1, at.Y + Curve(t1), at.Z + 6f), new(x0, at.Y + Curve(t0), at.Z + 6f), Stone.Plain, new Color(26, 12, 14), new Vector2(0.4f, 0.41f), new Vector2(0.4f, 0.41f), 60f, 1f);
        }

        // The iris is all light, in rings like the rest of the pixel art here, with a slit in it. The lids are in front of it
        var iris = at + new Vector3(look.X * 38f, look.Y * 13f, 3f);
        var beat = 0.94f + 0.06f * MathF.Sin(Time * 2.3f) - 0.12f * anger * MathF.Abs(MathF.Sin(Time * 17f));
        if (open > 0.03f)
        {
            const int rays = 24;
            for (var i = 0; i < rays; i++)
            {
                Vector3 P(int n, float r)
                {
                    var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * n / rays);
                    return iris + new Vector3(cos * r, sin * r, 0f);
                }

                for (var ring = 0; ring < IrisRings.Length; ring++)
                {
                    var (r0, r1, calm, angry) = IrisRings[ring];
                    var tint = Color.Lerp(calm, angry, anger) * (beat * (0.82f + 0.18f * Hash(i * 5 + ring * 3)));
                    _loose.Quad(P(i, r1), P(i + 1, r1), P(i + 1, r0), P(i, r0), Stone.Plain, tint with { A = 255 }, new Vector2(0.4f, 0.41f), new Vector2(0.4f, 0.41f), 999f, 1f);
                }
            }

            // The slit closes when there's more light, and when it's angry
            var slit = MathHelper.Lerp(9f, 4f, anger) * (1f + 0.1f * MathF.Sin(Time * 1.7f));
            for (var i = 0; i < 8; i++)
            {
                float y0 = -44f + i * 11f, y1 = y0 + 11f;
                float Wide(float y) => slit * MathF.Sqrt(Math.Max(0f, 1f - y * y / (44f * 44f)));
                var z = new Vector3(0f, 0f, -1.5f);
                _loose.Quad(iris + z + new Vector3(-Wide(y0), y0, 0f), iris + z + new Vector3(Wide(y0), y0, 0f), iris + z + new Vector3(Wide(y1), y1, 0f), iris + z + new Vector3(-Wide(y1), y1, 0f), Stone.Plain, new Color(18, 6, 12), new Vector2(0.4f, 0.41f), new Vector2(0.4f, 0.41f), 999f, 1f);
            }
        }

        d.Draw(_loose, (p, way) => Light(p, way) * lit);
        if (open <= 0.03f)
            return;

        // What comes out of it, on the wall and in the air
        var round = new Vector2(_glow.Width, _glow.Height) / 2f;
        var glow = Color.Lerp(new Color(255, 146, 50), new Color(255, 40, 30), anger) * (open * beat);
        d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = iris - new Vector3(0f, 0f, 24f), Origin = round, Size = new Vector2(1.7f), Tint = glow * 0.5f, Light = true });
        d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = at - new Vector3(0f, 0f, 30f), Origin = round, Size = new Vector2(4.6f, 3.2f), Tint = glow * (0.2f + 0.24f * anger), Light = true });
        d.Draw(new Standee { Picture = _glow, From = new Rectangle(60, 60, 8, 8), At = iris + new Vector3(-13f, -15f, -26f), Origin = new Vector2(4f), Size = new Vector2(1.1f, 0.8f), Tint = new Color(255, 244, 214) * open, Light = true });
    }

    private static readonly (float From, float To, Color Calm, Color Angry)[] IrisRings =
    [
        (0f, 15f, new(255, 238, 168), new(255, 222, 150)), (15f, 27f, new(255, 200, 92), new(255, 128, 60)), (27f, 38f, new(238, 134, 44), new(222, 48, 34)), (38f, 47f, new(150, 58, 24), new(118, 16, 22))
    ];

    #endregion
}
