using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.Depth;

/// <summary>
///     What's seen through the glass of the Pokémon Center: Viridian from up the hill, on the night the sky lit up. It's
///     always that night. The pictures are made by <c>tools/center/draw_city.py</c>.
/// </summary>
internal sealed class CenterView(Texture2D sky, Texture2D city, Texture2D shine, Texture2D aurora, Texture2D rift, Texture2D glow, Texture2D walker)
{
    // Its strips, from the farthest to the closest: where each starts in the sheet and how tall it is, how far it is and how
    // much lower than the Center, as seen from it
    private static readonly (int Y, int Tall, float Z, float Sink)[] Strips = [(0, 64, 5200f, 22f), (64, 80, 3200f, 30f), (144, 88, 1900f, 40f), (232, 72, 1150f, 0f)];

    /// <summary>
    ///     How strong the aurora is, 0 to 1.
    /// </summary>
    public float Aurora = 1f;

    /// <summary>
    ///     Someone in a hood, on the other side of the street: how much of them is seen, which way they look and what they're
    ///     doing (0 standing, 1 a hand up).
    /// </summary>
    public (float Shown, float X, bool Right, int Doing) Walker;

    // How much bigger than at the depth of the world something there has to be to look the same
    private static float Far(float z) => (Eye.Usual + z) / Eye.Usual;

    /// <param name="under">Whether it's what the floor shows of it.</param>
    public void Draw(Diorama d, Eye eye, float time, bool under)
    {
        var way = under ? -1f : 1f;
        // The sky moves a little less than what's in front of it
        const float skyZ = 7400f;
        var k = Far(skyZ);
        var middle = eye.At.X * (1f - k * 0.8f);
        d.Draw(new Standee { Picture = sky, From = sky.Bounds, At = new Vector3(middle, (eye.At.Y + 40f * k) * way, skyZ), Origin = new Vector2(sky.Width / 2f, sky.Height), Size = new Vector2(2f, 2f * way) * k, Tint = Color.White, Soft = true });
        if (under)
        {
            // Only its colors, on a floor
            foreach (var (x, y, tint) in (ReadOnlySpan<(float, float, Color)>)[(-240f, -330f, new Color(90, 230, 190)), (220f, -360f, new Color(150, 110, 240))])
                d.Draw(new Standee { Picture = glow, From = glow.Bounds, At = new Vector3(x, -y, 900f), Origin = glow.Size() / 2f, Size = new Vector2(9f, 6f), Tint = tint * (0.55f * Aurora), Light = true });
        }
        else
        {
            Curtains(d, eye, time);
            // The crack all of it came through
            const float z = 6900f;
            var size = Far(z) * 1.7f;
            var beat = 0.8f + 0.2f * MathF.Sin(time * 1.3f);
            foreach (var part in (ReadOnlySpan<int>)[0, 1])
                d.Draw(new Standee { Picture = rift, From = new Rectangle(part * 72, 312, 72, 104), At = new Vector3(eye.At.X * (1f - Far(z) * 0.82f) + 96f * Far(z), eye.At.Y - 118f * Far(z), z), Origin = new Vector2(36f, 52f), Size = new Vector2(size), Tint = Color.White * (part == 0 ? 0.62f * beat : beat), Light = true });
        }

        for (var i = 0; i < Strips.Length; i++)
        {
            var (y, tall, z, sink) = Strips[i];
            k = Far(z);
            var one = 2f * k;
            var wide = city.Width * one;
            // As many as it takes to go from one side of the building to the other
            float left = eye.At.X + (-CenterHall.Wing - eye.At.X) * k, right = eye.At.X + (CenterHall.Wing - eye.At.X) * k;
            for (var x = MathF.Floor((left + wide * (0.3f + i * 0.21f)) / wide) * wide - wide * (0.3f + i * 0.21f); x < right; x += wide)
            {
                var piece = new Standee { Picture = city, From = new Rectangle(0, y, city.Width, tall), At = new Vector3(x, sink * k * way, z), Origin = new Vector2(0f, tall), Size = new Vector2(one, one * way), Tint = Color.White };
                d.Draw(piece);
                piece.Picture = shine;
                piece.At.Z -= 6f;
                piece.Tint = Color.White * (under ? 0.5f : 0.9f);
                piece.Light = true;
                d.Draw(piece);
            }

            if (i == 2 && !under && Walker.Shown > 0f)
            {
                const float street = 1300f;
                d.Draw(new Standee
                {
                    Picture = walker, From = new Rectangle((Walker.Doing == 0 ? 0 : 3) * 24, 0, 24, 30), At = new Vector3(Walker.X * Far(street), 6f, street), Origin = new Vector2(12f, 30f), Size = new Vector2(2f * Far(street)),
                    Tint = new Color(176, 196, 232) * Walker.Shown, Soft = true, Mirrored = Walker.Right
                });
            }
        }
    }

    private readonly (Vector3 Top, Vector3 Bottom, float U, Color Tint)[] _folds = new (Vector3, Vector3, float, Color)[121];

    // Curtains of light that wave behind the mountains, with the same picture as the ones over battles
    private void Curtains(Diorama d, Eye eye, float time)
    {
        const float z = 7100f, wide = 1300f;
        var k = Far(z);
        var middle = eye.At.X * (1f - k * 0.8f);
        for (var c = 0; c < 3; c++)
        {
            for (var i = 0; i < _folds.Length; i++)
            {
                var x = -wide / 2f + wide * i / (_folds.Length - 1f);
                var low = -30f - c * 46f + 24f * MathF.Sin(x * 0.0062f + time * (0.16f + c * 0.05f) + c * 2.1f) + 9f * MathF.Sin(x * 0.019f - time * 0.31f + c);
                var fold = 0.5f + 0.5f * MathF.Sin(x * 0.021f + time * 0.42f + c * 2f) * MathF.Sin(x * 0.0071f - time * 0.19f + c);
                var edge = MathHelper.Clamp(MathF.Min(i, _folds.Length - 1 - i) / 16f, 0f, 1f);
                var at = new Vector3(middle + x * k, eye.At.Y + low * k, z);
                _folds[i] = (at - new Vector3(0f, (92f + 66f * fold) * k, 0f), at, x / 128f + time * 0.012f * (c % 2 == 0 ? 1f : -1f) + c * 0.37f, Color.White * (Aurora * edge * (0.42f + 0.5f * fold) * (1f - c * 0.2f)));
            }

            // Green in the front and violet behind it, or the other way around
            var half = c % 2 == 0 ? 0f : 0.5f;
            d.Ribbon(aurora, _folds, half + 0.02f, half + 0.49f);
        }
    }
}
