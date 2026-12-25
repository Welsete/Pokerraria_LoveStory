namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     Paints the ground a battle is fought on, always the same whatever the land is like: a court seen from its side, made
///     of whatever the player stands on, with its lines, and under it the earth going down into the dark. It works on pixels
///     alone, one for each two of the world's, like Terraria's own; nothing here knows about the game.
/// </summary>
internal static class CourtPaint
{
    /// <summary>
    ///     The size of the picture.
    /// </summary>
    public const int Width = 640, Height = 160;

    /// <summary>
    ///     The row of it where the feet of those who fight go.
    /// </summary>
    public const int FeetRow = 18;

    /// <summary>
    ///     The first row of the ground, where what grows on it stands.
    /// </summary>
    public const int FarRow = FeetRow - 12;

    /// <summary>
    ///     The row where the ground ends, and the earth under it is seen from its side.
    /// </summary>
    public const int NearRow = FeetRow + 19;

    // The row in the middle of the court
    private const int Middle = (FarRow + NearRow) / 2 - 1;

    // How much wider everything on the ground is with each row it comes nearer
    private const float Opens = 0.0105f;

    public static readonly Color Deep = new(9, 9, 24);

    // The pieces of a sheet of Terraria's blocks: 8 of these pixels each, with one between them
    private const int Piece = 8;

    /// <summary>
    ///     A sheet of blocks, with its pixels as they come (two by two).
    /// </summary>
    public readonly record struct Blocks(Color[] Pixels, int Wide, int Tall)
    {
        public Color At(int column, int row, int x, int y)
        {
            int px = (column * (Piece + 1) + x) * 2, py = (row * (Piece + 1) + y) * 2;
            return px < Wide && py < Tall ? Pixels[py * Wide + px] : Color.Transparent;
        }
    }

    private static float Luma(Color c) => c.R * 0.3f + c.G * 0.59f + c.B * 0.11f;

    // The colors of what's on top: what its pieces show where they have nothing over them, without their dark edge
    private static (Color Dark, Color Middle, Color Light) Palette(Blocks blocks)
    {
        var seen = new List<Color>();
        for (var piece = 1; piece <= 3; piece++)
        {
            for (var y = 0; y < 3; y++)
            {
                for (var x = 0; x < Piece; x++)
                {
                    if (blocks.At(piece, 0, x, y) is { A: > 200 } c)
                        seen.Add(c);
                }
            }
        }

        if (seen.Count < 6)
            return (new Color(70, 64, 78), new Color(104, 98, 112), new Color(140, 134, 150));
        seen.Sort((a, b) => Luma(a).CompareTo(Luma(b)));

        Color Part(float from, float to)
        {
            int a = (int)(seen.Count * from), b = Math.Max(a + 1, (int)(seen.Count * to));
            Vector3 sum = Vector3.Zero;
            for (var i = a; i < b; i++)
                sum += seen[i].ToVector3();
            return new Color(sum / (b - a));
        }

        return (Part(0.22f, 0.45f), Part(0.45f, 0.8f), Part(0.8f, 1f));
    }

    // Steps of light that break into each other in dots
    private static readonly float[] Dots = [0f, 8f, 2f, 10f, 12f, 4f, 14f, 6f, 3f, 11f, 1f, 9f, 15f, 7f, 13f, 5f];

    /// <param name="top">What the player stands on.</param>
    /// <param name="under">What's under it.</param>
    /// <param name="court">Half of how long the court is where they stand, in these pixels.</param>
    public static Color[] Bake(Blocks top, Blocks under, int seed, int court)
    {
        var picture = new Color[Width * Height];
        var (dark, middle, light) = Palette(top);
        // White lines, or dark ones where white wouldn't be seen
        var chalk = Luma(middle) > 176f ? BattlePaint.Mix(dark, new Color(52, 74, 138), 0.72f) : new Color(238, 242, 232);
        const int center = Width / 2;

        void Put(int x, int y, Color color)
        {
            if (x is >= 0 and < Width && y is >= 0 and < Height)
                picture[y * Width + x] = color;
        }

        // The floor, coarser the nearer it is
        for (var x = 0; x < Width; x++)
        {
            var bump = (int)(BattlePaint.Hash(seed + x / 5 * 7) * 1.6f + BattlePaint.Hash(seed + 91 + x / 2 * 3) * 1.4f);
            Put(x, FarRow - bump - 1, BattlePaint.Mix(dark, BattlePaint.Ink, 0.62f));
            for (var y = FarRow - bump; y < NearRow; y++)
            {
                var near = MathHelper.Clamp((y - FarRow) / (float)(NearRow - FarRow - 1), 0f, 1f);
                var run = 2 + (int)(near * 5f);
                var grain = BattlePaint.Hash(seed + (x + (int)(BattlePaint.Hash(y * 5 + seed) * 9f)) / run * 13 + y * 211);
                var color = BattlePaint.Mix(BattlePaint.Mix(middle, dark, 0.6f), middle, near);
                // In wide stripes that open towards who's looking
                if ((int)MathF.Floor((x - center + 0.5f) / (1f + (y - FeetRow) * Opens) / 23f + 0.5f) % 2 != 0)
                    color = BattlePaint.Mix(color, dark, 0.2f);
                if (grain < 0.24f)
                    color = BattlePaint.Mix(color, dark, 0.55f);
                else if (grain > 0.8f)
                    color = BattlePaint.Mix(color, light, 0.3f + 0.5f * near);
                Put(x, y, color);
            }
        }

        // The lines of the court: it's seen from its side, so its far end is shorter
        void Line(int x, int y, float strength)
        {
            // Worn here and there
            if (x is < 0 or >= Width || y is < 0 or >= Height || BattlePaint.Hash(seed + x * 3 + y * 57) < 0.1f)
                return;
            ref var at = ref picture[y * Width + x];
            at = BattlePaint.Mix(at, chalk, strength);
        }

        const int farLine = FarRow + 2, nearLine = NearRow - 4;
        for (var y = farLine; y <= nearLine; y++)
        {
            var near = (y - farLine) / (float)(nearLine - farLine);
            var open = 1f + (y - FeetRow) * Opens;
            var strength = 0.4f + 0.38f * near;
            var half = (int)MathF.Round(court * open);
            if (y == farLine || y >= nearLine - 1)
            {
                for (var x = -half; x <= half; x++)
                    Line(center + x, y, strength);
            }

            // Both ends, with the place of who sent out each Pokémon marked before them, and the middle, broken by the circle
            foreach (var (away, wide) in (ReadOnlySpan<(float, int)>)[(court, 2), (court - 32f, 1)])
            {
                var x = (int)MathF.Round(away * open);
                for (var i = 0; i < wide + (near > 0.55f ? 1 : 0); i++)
                {
                    Line(center - x + i, y, strength * (i == 0 ? 1f : 0.7f));
                    Line(center + x - i, y, strength * (i == 0 ? 1f : 0.7f));
                }
            }

            if (MathF.Abs(y - Middle) > 8.4f)
            {
                Line(center, y, strength);
                Line(center - 1, y, strength * 0.7f);
            }
        }

        // The circle in the middle, with the button of a ball
        for (var y = -10; y <= 10; y++)
        {
            var open = 1f + (Middle + y - FeetRow) * Opens;
            var strength = 0.6f + 0.02f * y;
            for (var x = -40; x <= 40; x++)
            {
                float outer = Round(33f, 8.6f), inner = Round(9f, 2.6f);
                if (outer is > 0.93f and < 1.07f || inner is > 0.8f and < 1.24f || (y is 0 or -1 && inner >= 1.24f && outer <= 0.93f))
                    Line(center + x, Middle + y, strength);

                float Round(float rx, float ry) => MathF.Sqrt(x * x / (rx * rx * open * open) + y * y / (ry * ry));
            }
        }

        // The earth under it. The first pieces hang over the edge
        for (var column = 0; column < Width / Piece; column++)
        {
            for (var row = 0; NearRow - 1 + row * Piece < Height; row++)
            {
                var piece = 1 + (int)(BattlePaint.Hash(seed + column * 17 + row * 131) * 2.99f);
                for (var y = 0; y < Piece; y++)
                {
                    for (var x = 0; x < Piece; x++)
                    {
                        if ((row == 0 ? top.At(piece, 0, x, y) : under.At(piece, 1, x, y)) is { A: > 200 } c)
                            Put(column * Piece + x, NearRow - 1 + row * Piece + y, c with { A = 255 });
                    }
                }
            }
        }

        // The light falls on those who fight, and fades to the sides and down
        for (var y = 0; y < Height; y++)
        {
            var down = y < NearRow + 2 ? 1f : 0.86f * MathF.Exp(-(y - NearRow - 2) / 40f);
            for (var x = 0; x < Width; x++)
            {
                ref var at = ref picture[y * Width + x];
                if (at.A == 0)
                    continue;
                var away = (x - center) / 190f;
                var lit = (0.56f + 0.44f * MathF.Exp(-away * away)) * down;
                lit = MathHelper.Clamp(MathF.Floor(lit * 15f + Dots[(y & 3) * 4 + (x & 3)] / 16f) / 15f, 0f, 1f);
                at = BattlePaint.Mix(new Color((int)(at.R * lit), (int)(at.G * lit), (int)(at.B * lit)), Deep, (1f - lit) * 0.7f);
                at.A = 255;
            }
        }

        return picture;
    }
}
