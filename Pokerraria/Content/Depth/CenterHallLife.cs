using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.Depth;

internal sealed partial class CenterHall
{
    // What the walls are like now: while Joy heals the lamps go down, and each beat of the heart lights the hall
    private Color Room => Color.Lerp(Color.White, Color.Lerp(new Color(112, 96, 158), new Color(255, 184, 204), Beat), Dim);

    private Color Globes => Color.Lerp(Color.White, new Color(150, 120, 130), Dim);

    /// <summary>
    ///     Draws what an eye sees.
    /// </summary>
    public void Draw(Diorama d, Eye eye)
    {
        var room = Room;
        // The floor is polished: first what it shows, upside down, and then the floor itself over it
        d.Below(eye, new Vector3(0f, 0f, Deep));
        View.Draw(d, eye, Time, true);
        var under = Matrix.CreateScale(1f, -1f, 1f);
        d.Draw(_still, room, under);
        d.Draw(_lamps, Globes, under);
        TheHeart(d, true);
        Guests.Draw(d, _glow, room, Time, true);
        d.Draw(_floor, room, Matrix.Identity, 0.66f);
        d.Whole();

        View.Draw(d, eye, Time, false);
        d.Draw(_still, room);
        d.Draw(_lamps, Globes);
        Hands(d);
        Blinks(d);
        TheHeart(d, false);
        Guests.Draw(d, _glow, room, Time, false);
        Shine(d);
    }

    private void Halo(Diorama d, Vector3 at, float size, Color tint)
        => d.Draw(new Standee { Picture = _glow, From = _glow.Bounds, At = at, Origin = _glow.Size() / 2f, Size = new Vector2(size), Tint = tint, Light = true });

    // Something flat and lit, facing the eye
    private static void Lit(Model m, float x0, float y0, float x1, float y1, float z, Color tint)
        => m.Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), Plain, tint, new Vector2(0.4f, 0.41f), new Vector2(0.4f, 0.41f), 9999f, 1f);

    private void Hands(Diorama d)
    {
        _loose.Clear();
        foreach (var (turn, far, wide, z) in (ReadOnlySpan<(float, float, float, float)>)[(Hour / 12f, 25f, 3.4f, -5f), (Hour % 1f, 37f, 2.4f, -6f)])
        {
            var (sin, cos) = MathF.SinCos(turn * MathHelper.TwoPi);
            Vector3 way = new(sin, -cos, 0f), side = new(cos, sin, 0f), at = Clock + new Vector3(0f, 0f, z);
            _loose.Quad(at + way * far - side * wide * 0.5f, at + way * far + side * wide * 0.5f, at - way * 6f + side * wide, at - way * 6f - side * wide, Plain, new Color(44, 36, 62), new Vector2(0.4f, 0.41f), new Vector2(0.4f, 0.41f), 9999f, 1f);
        }

        Lit(_loose, Clock.X - 3f, Clock.Y - 3f, Clock.X + 3f, Clock.Y + 3f, Clock.Z - 7f, Coral);
        // The line on the screens keeps going
        foreach (var bed in Beds)
        {
            float x = bed.X + 64f, y = bed.Y + 36f - 51f, at = Time * 0.45f % 1f;
            Lit(_loose, x + 2f + at * 18f, y - 1f, x + 5f + at * 18f, y + 2f, bed.Z + 19f, new Color(226, 255, 244));
        }

        d.Draw(_loose, Light);
    }

    // The lights of the racks, and what goes up and down the pipes
    private void Blinks(Diorama d)
    {
        _loose.Clear();
        for (var i = 0; i < 3; i++)
        {
            for (var k = i == 1 ? 3 : 0; k < 11; k++)
            {
                for (var n = 0; n < 4; n++)
                {
                    var seed = i * 61 + k * 13 + n * 7;
                    if (Hash(seed + (int)(Time * (1.5f + 2f * Hash(seed))) * 31) < 0.42f)
                        continue;
                    var (x, y) = (368f + i * 47f + 8f + n * 5f, -129.5f + k * 12f);
                    Lit(_loose, x, y, x + 2.6f, y + 2.6f, 244f, (seed % 5) switch { 0 => Coral, 1 => new Color(255, 220, 130), _ => Mint });
                }
            }
        }

        d.Draw(_loose, Light);
        foreach (var x in Pipes)
        {
            // Glass
            foreach (var (from, to) in (ReadOnlySpan<(float, float)>)[(-100f, -14f), (Low + 14f, -105f)])
            {
                d.Ray(new(x - 10f, from, 214f), new(x + 10f, from, 214f), new(x + 10f, to, 214f), new(x - 10f, to, 214f), new Color(60, 150, 160) * 0.34f, new Color(60, 150, 160) * 0.34f);
                d.Ray(new(x - 7f, from, 213f), new(x - 4f, from, 213f), new(x - 4f, to, 213f), new(x - 7f, to, 213f), new Color(170, 230, 240) * 0.4f, new Color(170, 230, 240) * 0.4f);
            }

            for (var i = 0; i < 3; i++)
            {
                var at = (Time * 0.22f + i / 3f + x * 0.013f) % 1f;
                if (x > 440f)
                    at = 1f - at;
                Halo(d, new Vector3(x, MathHelper.Lerp(-14f, Low + 12f, at), 212f), 0.24f, Color.Lerp(Mint, Violet, i / 2f) * MathF.Min(1f, MathF.Sin(at * MathF.PI) * 3f));
            }
        }
    }

    private void TheHeart(Diorama d, bool under)
    {
        // It swells with each beat, and turns very slowly
        var size = 1f + 0.10f * Beat + 0.02f * MathF.Sin(Time * 2.2f);
        var at = HeartAt - new Vector3(0f, 14f + 3f * MathF.Sin(Time * 1.1f), 0f);
        var place = Matrix.CreateScale(size) * Matrix.CreateRotationY(0.42f * MathF.Sin(Time * 0.45f)) * Matrix.CreateTranslation(at);
        if (under)
            place *= Matrix.CreateScale(1f, -1f, 1f);
        var bright = 0.84f + 0.16f * Beat;
        d.Draw(_heart, new Color(bright, bright * (0.92f + 0.08f * Beat), bright), place);
        if (under)
            at.Y = -at.Y;
        var warm = new Color(255, 92, 124);
        Halo(d, at - new Vector3(0f, 0f, 24f), (under ? 0.8f : 1.1f) * (1f + Beat), warm * ((under ? 0.25f : 0.42f) + 0.5f * Beat));
        if (Dim > 0.05f)
            Halo(d, at - new Vector3(0f, 0f, 30f), (under ? 2f : 3f) * (0.7f + 0.5f * Beat), warm * (Dim * Beat * 0.5f));
        if (under)
            return;
        // Little hearts of light going up while it heals
        for (var i = 0; i < 6 && Dim > 0.05f; i++)
        {
            var life = (Time * 0.5f + i / 6f) % 1f;
            Halo(d, at + new Vector3(MathF.Sin(i * 2.4f + Time) * (18f + 26f * life), -20f - 90f * life, -20f), 0.10f, new Color(255, 160, 180) * (Dim * (1f - life)));
        }
    }

    // The globes, the line that runs along the walls when the heart beats, and the light on the glass
    private void Shine(Diorama d)
    {
        for (var i = 0; i < _globes.Count; i++)
            Halo(d, _globes[i] - new Vector3(0f, 0f, 14f), 0.95f, new Color(255, 190, 110) * (0.40f * (1f - 0.5f * Dim)));
        if (Beat > 0.3f)
        {
            // From the middle of the back wall to both sides, and along the sides
            var at = 1.5f * (1f - Beat);
            foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                for (var i = 0; i < 3; i++)
                {
                    var go = Math.Max(0f, at - i * 0.07f);
                    var where = go < 1f ? new Vector3(side * go * Half, Sill + 14f, Deep - 6f) : new Vector3(side * (Half - 4f), Sill + 14f, MathHelper.Lerp(Deep, RoomDeep, (go - 1f) * 2f));
                    Halo(d, where, 0.46f - i * 0.1f, Mint * (Beat * (0.9f - i * 0.25f)));
                }
            }
        }

        foreach (var (turn, wide, z) in (ReadOnlySpan<(float, float, float)>)[(0.55f, 0.09f, 40f), (0.72f, 0.03f, 40f), (1.5f, 0.05f, 180f), (2.35f, 0.07f, 80f), (2.52f, 0.025f, 80f)])
        {
            var tint = new Color(150, 190, 240) * 0.07f;
            d.Ray(OnVault(turn, 2f, z), OnVault(turn + wide, 2f, z), OnVault(turn + wide - 0.1f, 2f, z + 360f), OnVault(turn - 0.1f, 2f, z + 360f), tint, Color.Transparent);
        }

        // The light of the aurora falls across the floor
        foreach (var (x, tint) in (ReadOnlySpan<(float, Color)>)[(-150f, new Color(80, 230, 190)), (30f, new Color(120, 170, 230)), (180f, new Color(150, 110, 240))])
            d.Ray(new Vector3(x - 38f, -1f, Deep - 20f), new Vector3(x + 38f, -1f, Deep - 20f), new Vector3(x * 1.35f + 62f, -1f, 210f), new Vector3(x * 1.35f - 62f, -1f, 210f), tint * (0.20f * View.Aurora), Color.Transparent);
    }
}
