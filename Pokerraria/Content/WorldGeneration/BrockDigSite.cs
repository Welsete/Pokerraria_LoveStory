using System.Text;
using Pokerraria.Content.Tiles.Gym;
using Terraria.Localization;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     The way in to Brock's Gym at the surface, in worlds with the caves: the skull of a giant that comes out of a hill,
///     dug out and held open with timber. People walk into its mouth, and the rope goes down its throat (Pewter City is the
///     town of fossils, and what's below is older than the Gym). Worlds made until 0.6.1 have a smaller dig in the same place
///     and of the same size.
///     The design is <c>Assets/Structures/BrockJaw.txt</c>, one letter for each tile, and the picture on its rock is
///     <c>Assets/Gym/Jaw.png</c>, both made by <c>tools/gym/draw_jaw.py</c>. What's seen inside is in
///     <see cref="Depth.JawDepth" />.
/// </summary>
public static class BrockDigSite
{
    public const int Wide = 64, Tall = 19;

    private const int Center = 44; // The rope's column

    private static string[] _plan;

    private static string[] Plan => _plan ??= Encoding.UTF8.GetString(Pokerraria.Instance.GetFileBytes("Assets/Structures/BrockJaw.txt")).Split('\n').Select(row => row.TrimEnd('\r')).Where(row => row.Length > 0).ToArray();

    // Open air outside of it
    private static char At(int x, int y) => x >= 0 && y >= 0 && x < Wide && y < Tall ? Plan[y][x] : ' ';

    // Under a roof, where the inside of the skull is seen
    private static bool Hollow(int x, int y) => At(x, y) is '.' or '|' or '*' or '=' or 'C';

    /// <summary>
    ///     Its tiles, for a rope at <paramref name="shaftX" /> and the ground at <paramref name="surface" />.
    /// </summary>
    public static Rectangle Area(int shaftX, int surface) => new(shaftX - Center, surface - Tall + 1, Wide, Tall);

    /// <summary>
    ///     Where its fires hang, in tiles from its corner.
    /// </summary>
    internal static IEnumerable<Point> Lanterns
    {
        get
        {
            for (var y = 0; y < Tall; y++)
            {
                for (var x = 0; x < Wide; x++)
                {
                    if (At(x, y) == '*')
                        yield return new Point(x, y);
                }
            }
        }
    }

    /// <summary>
    ///     The pieces of it with the inside of the skull behind, in tiles from its corner: what's hollow, and the edge of the
    ///     bone around it, that isn't as square as a tile.
    /// </summary>
    internal static Rectangle[] Inside()
    {
        var parts = new List<Rectangle>();
        bool Seen(int x, int y)
        {
            if (Hollow(x, y) || At(x, y) != '#')
                return Hollow(x, y);
            for (var dx = -1; dx <= 1; dx++)
            {
                for (var dy = -1; dy <= 1; dy++)
                {
                    if (Hollow(x + dx, y + dy))
                        return true;
                }
            }

            return false;
        }

        for (var y = 0; y < Tall; y++)
        {
            for (var x = 0; x < Wide; x++)
            {
                if (!Seen(x, y))
                    continue;
                var from = x;
                while (Seen(x + 1, y))
                    x++;
                parts.Add(new Rectangle(from, y, x - from + 1, 1));
            }
        }

        return parts.ToArray();
    }

    private const int Reach = 36; // How far the ground is changed so people can walk to it

    // The ground at its left goes up or down to its mouth little by little, whatever it was like
    private static void Approach(int left, int floor)
    {
        for (var k = 1; k <= Reach; k++)
        {
            var x = left - k;
            var slope = Math.Max(0, k - 5) * 5 / 8;
            var top = floor;
            // Where the ground is now, near that height
            bool Solid(int y) => Main.tile[x, y].HasTile && Main.tileSolid[Main.tile[x, y].TileType] && !Main.tileSolidTop[Main.tile[x, y].TileType];
            while (top > floor - 34 && (Solid(top) || Solid(top - 1) || Solid(top - 2)))
                top--;
            while (top < floor + 30 && !Solid(top))
                top++;
            if (ProtectedAreas.IsProtected(x, top))
                return;
            var kind = Main.tile[x, top].TileType;
            if (Main.tileFrameImportant[kind] || Main.tileSand[kind] || kind >= TileID.Count)
                kind = TileID.Dirt;
            if (top < floor - slope)
            {
                // Too high: cut, with the trees on it
                for (var y = floor - slope - 1; y >= top - 1; y--)
                {
                    var tile = Main.tile[x, y];
                    if (tile.HasTile && TileID.Sets.IsATreeTrunk[tile.TileType])
                        WorldGen.KillTile(x, y, false, false, true);
                    tile.ClearEverything();
                }

                BrockDungeon.Block(x, floor - slope, kind);
            }
            else if (top > floor + slope)
            {
                // Too low: filled
                for (var y = floor + slope; y < top; y++)
                    BrockDungeon.Block(x, y, y == floor + slope ? kind : TileID.Sets.Grass[kind] ? TileID.Dirt : kind);
                if (TileID.Sets.Grass[kind])
                    Main.tile[x, top].TileType = TileID.Dirt;
            }
        }
    }

    /// <summary>
    ///     Builds it and returns the row where the rope down to the caves starts.
    /// </summary>
    /// <param name="fresh">Whether the ground that leads to it can be changed too: not where someone may have built.</param>
    public static int Build(int shaftX, int surface, bool fresh)
    {
        var area = Area(shaftX, surface);
        var ropeTop = surface;
        var later = new List<(Point At, char What)>();
        var (rock, picture) = ((ushort)ModContent.TileType<GymRock>(), (ushort)ModContent.WallType<GymWall>());
        BrockDepths.Empty(area);

        for (var row = 0; row < Tall; row++)
        {
            for (var col = 0; col < Wide; col++)
            {
                var (x, y) = (area.X + col, area.Y + row);
                var what = At(col, row);
                if (what == ' ' && row == Tall - 1)
                    continue; // The ground around stays as it is

                var tile = Main.tile[x, y];
                if (tile.HasTile && TileID.Sets.IsATreeTrunk[tile.TileType])
                    WorldGen.KillTile(x, y, false, false, true); // Whole trees go, not just the bits in the way
                tile.ClearEverything();
                switch (what)
                {
                    case '#':
                        BrockDungeon.Block(x, y, rock);
                        break;
                    case 'w': // The tip of a horn, the edge of the hill: only a picture
                        tile.WallType = picture;
                        break;
                    case '.' or '*' or '|' or '=' or 'C':
                        tile.WallType = WallID.Stone;
                        if (what is '|')
                            ropeTop = Math.Min(ropeTop, y);
                        break;
                }

                if (what is '|' or '=' or 'C' or 's')
                    later.Add((new Point(x, y), what));
            }
        }

        // Nothing floating: under it and under its sign, stone down to the ground (but not in the shaft)
        for (var col = 0; col < Wide; col++)
        {
            var x = area.X + col;
            if ((At(col, Tall - 1) == ' ' && col > Center) || Math.Abs(col - Center) <= 1)
                continue;
            if (!Main.tile[x, surface].HasTile || !Main.tileSolid[Main.tile[x, surface].TileType])
                BrockDungeon.Block(x, surface, TileID.Stone);
            for (var y = surface + 1; y < surface + 40; y++)
            {
                var tile = Main.tile[x, y];
                if (tile.HasTile && Main.tileSolid[tile.TileType])
                    break;
                tile.ClearTile();
                tile.LiquidAmount = 0;
                BrockDungeon.Block(x, y, TileID.Stone);
            }
        }

        if (fresh)
            Approach(area.Left + 3, surface);
        WorldGen.RangeFrame(area.Left - Reach - 2, area.Top - 20, area.Right + 1, area.Bottom + 20);

        // What hangs or stands on the rest
        foreach (var (at, what) in later.OrderBy(piece => piece.At.Y))
        {
            switch (what)
            {
                case '|':
                    BrockDungeon.Rope(at.X, at.Y);
                    break;
                case '=':
                    WorldGen.PlaceTile(at.X, at.Y, TileID.MinecartTrack, true, true);
                    break;
                case 'C':
                    WorldGen.PlaceChest(at.X, at.Y, TileID.Containers, false, 5); // Barrel
                    break;
                case 's':
                    // Terraria puts its fallen logs back if one was half in the way: then it goes next to it
                    for (var x = at.X; x < at.X + 3 && !BrockDungeon.PlaceSign(x, at.Y + 1, "Mods.Pokerraria.BrockGym.Sign"); x++)
                    {
                    }

                    break;
            }
        }

        return ropeTop;
    }
}
