using System.Text;
using Pokerraria.Content.Tiles.Gym;
using Terraria.Localization;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     The caves between the rope and Brock's hall (worlds from 0.6.2 on, and older ones renewed from the test panel): a
///     graveyard of giants, where something big moves behind the rock and doesn't like visitors. They take the exact place
///     of the first dungeon (see <see cref="BrockDungeon" />). Room by room: the fall, the abyss crossed on loose ribs, the
///     mountain's breath that lifts whoever stands in it, the stairs with a boulder behind you, the three levers, the run
///     over a floor that falls, and the mouth of the hall.
///     The design is <c>Assets/Structures/BrockDepths.txt</c>, one letter for each tile (made by
///     <c>tools/gym/plan_depths.py</c>, that says what each letter is), and the picture on its rock is
///     <c>Assets/Gym/Depths.png</c>. What moves is in <see cref="BrockDepthsTraps" />, and what's seen behind in
///     <see cref="Depth.CaveDepth" />.
/// </summary>
public static class BrockDepths
{
    public const int Wide = 275, Tall = 46;

    /// <summary>
    ///     The row of the floor of the hall.
    /// </summary>
    public const int Floor = 28;

    private static string[] _plan;

    private static string[] Plan => _plan ??= Encoding.UTF8.GetString(Pokerraria.Instance.GetFileBytes("Assets/Structures/BrockDepths.txt")).Split('\n').Select(row => row.TrimEnd('\r')).Where(row => row.Length > 0).ToArray();

    /// <summary>
    ///     What's in a place of the design. Rock outside of it.
    /// </summary>
    public static char At(int x, int y) => x >= 0 && y >= 0 && x < Wide && y < Tall ? Plan[y][x] : '#';

    /// <summary>
    ///     Whether nothing solid was ever there.
    /// </summary>
    public static bool Hollow(int x, int y) => At(x, y) is not ('#' or 'o' or 'g' or 'c' or '<' or '>' or 'b');

    /// <summary>
    ///     Every line of the same letter, from left to right: where it starts and how long it is.
    /// </summary>
    public static List<(Point From, int Long)> Runs(char what)
    {
        var runs = new List<(Point, int)>();
        for (var y = 0; y < Tall; y++)
        {
            for (var x = 0; x < Wide; x++)
            {
                if (At(x, y) != what)
                    continue;
                var from = x;
                while (At(x + 1, y) == what && x + 1 < Wide)
                    x++;
                runs.Add((new Point(from, y), x - from + 1));
            }
        }

        return runs.OrderBy(run => run.Item1.X).ToList();
    }

    // The first one of a letter
    private static Point Find(char what) => Runs(what)[0].From;

    #region Building it

    /// <summary>
    ///     Digs them, all of it. The place is <see cref="BrockDungeon.Area" />.
    /// </summary>
    public static void Build(Rectangle area)
    {
        var (rock, teeth, rib) = ((ushort)ModContent.TileType<GymRock>(), (ushort)ModContent.TileType<GymTeeth>(), (ushort)ModContent.TileType<LooseRib>());
        Empty(area);
        for (var x = 0; x < Wide; x++)
        {
            for (var y = 0; y < Tall; y++)
            {
                var (i, j) = (area.X + x, area.Y + y);
                var what = At(x, y);
                var tile = Main.tile[i, j];
                // Over, under and at its left it breaks into the ground around it little by little
                var edge = Math.Min(x, Math.Min(y, Tall - 1 - y));
                if (what == '#' && edge < 2 && tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileFrameImportant[tile.TileType] && !Main.tileSand[tile.TileType] && WorldGen.genRand.Next(10) < (edge == 0 ? 7 : 3))
                {
                    tile.LiquidAmount = 0;
                    continue;
                }

                tile.ClearEverything();
                if (what is not ('#' or 'o' or 'c' or '<' or '>'))
                    tile.WallType = WallAt(x, y);
                switch (what)
                {
                    case '#' or 'o' or 'f' or 'g':
                        BrockDungeon.Block(i, j, rock);
                        if (what == 'g')
                            tile.HasActuator = true;
                        break;
                    case '^':
                        BrockDungeon.Block(i, j, teeth);
                        break;
                    case 'r' or 'p':
                        BrockDungeon.Block(i, j, rib);
                        break;
                    case 'c':
                        BrockDungeon.Block(i, j, TileID.Stone);
                        break;
                    case '|':
                        BrockDungeon.Rope(i, j);
                        break;
                    case 'L':
                        tile.LiquidType = LiquidID.Lava;
                        tile.LiquidAmount = 255;
                        break;
                    case '<' or '>':
                        BrockDungeon.Dart(i, j, what == '>');
                        break;
                }
            }
        }
    }

    // Only those who leave the scenery behind it out ever see it
    private static ushort WallAt(int x, int y) => x is > 112 and < 186 or > 258 ? WallID.StoneSlab : (x * 7 + y * 3) % 11 < 3 ? WallID.RocksUnsafe1 : WallID.CaveUnsafe;

    // Chests and signs of what stood here before keep their things apart from their tiles
    internal static void Empty(Rectangle area)
    {
        for (var i = 0; i < Main.maxChests; i++)
        {
            if (Main.chest[i] is { } chest && area.Contains(chest.x, chest.y))
                Main.chest[i] = null;
        }

        for (var i = 0; i < Main.sign.Length; i++)
        {
            if (Main.sign[i] is { } sign && area.Contains(sign.x, sign.y))
                Main.sign[i] = null;
        }
    }

    /// <summary>
    ///     What needs the tiles framed first: levers and their wires, boulders, signs and the chest of the cellar.
    /// </summary>
    public static void BuildTraps(Rectangle area)
    {
        var f = area.Y + Floor;
        var gate = area.X + Find('g').X;
        var levers = Runs('a');
        // Three that look the same. One is right, picked for this world: it opens the gate. The others wake up a boulder
        var right = WorldGen.genRand.Next(levers.Count);
        for (var i = 0; i < levers.Count; i++)
        {
            var x = area.X + levers[i].From.X;
            var parts = BrockDungeon.Lever(x, f);
            // One over each, so nobody can tell by looking up
            var bottom = area.Y + BoulderOver(levers[i].From.X);
            BrockDungeon.Boulder(x, bottom);
            if (parts.Count == 0)
                continue;
            if (i == right)
            {
                foreach (var part in parts)
                    BrockDungeon.SetWire(part.X, part.Y, BrockDungeon.WireColor.Red);
                BrockDungeon.Line(x, parts.Max(p => p.Y), x, f + 1, BrockDungeon.WireColor.Red);
                BrockDungeon.Line(x, f + 1, gate, f + 1, BrockDungeon.WireColor.Red);
                BrockDungeon.Line(gate, f + 1, gate, f - 1, BrockDungeon.WireColor.Red);
                BrockDungeon.Line(gate, f - 5, gate + 1, f - 1, BrockDungeon.WireColor.Red);
                // A switch on the other side, to open it again on the way back
                var back = new Point(area.X + Find('i').X, area.Y + Find('i').Y);
                WorldGen.PlaceTile(back.X, back.Y, TileID.Switches, true, true);
                BrockDungeon.Line(gate, f + 1, back.X, f + 1, BrockDungeon.WireColor.Red);
                BrockDungeon.Line(back.X, back.Y, back.X, f + 1, BrockDungeon.WireColor.Red);
                continue;
            }

            var color = i == (right + 1) % levers.Count ? BrockDungeon.WireColor.Blue : BrockDungeon.WireColor.Green;
            foreach (var part in parts)
                BrockDungeon.SetWire(part.X, part.Y, color);
            BrockDungeon.Line(x, parts.Min(p => p.Y), x, bottom, color);
        }

        var signs = Runs('s');
        for (var i = 0; i < signs.Count; i++)
            BrockDungeon.PlaceSign(area.X + signs[i].From.X, f, "Mods.Pokerraria.BrockGym.DepthsSign" + (i + 1));

        var chest = Find('q');
        var index = WorldGen.PlaceChest(area.X + chest.X, area.Y + chest.Y);
        if (index >= 0)
            BrockDungeon.FillCellar(Main.chest[index]);
    }

    // The lowest row of the hollow over a lever
    private static int BoulderOver(int x)
    {
        for (var y = Floor; y > 0; y--)
        {
            if (At(x, y) == 'b')
                return y;
        }

        return 4;
    }

    /// <summary>
    ///     The middle tile of the cracked floor over the cellar.
    /// </summary>
    public static Point CrackedFloor(Rectangle area)
    {
        var (from, wide) = Runs('c')[0];
        return new Point(area.X + from.X + wide / 2, area.Y + from.Y);
    }

    #endregion

    /// <summary>
    ///     Puts every challenge back the way it was built.
    /// </summary>
    public static void Reset(Rectangle area)
    {
        var f = area.Y + Floor;
        foreach (var (lever, _) in Runs('a'))
        {
            var x = area.X + lever.X;
            var parts = BrockDungeon.Find(x, f, TileID.Lever);
            parts.AddRange(BrockDungeon.Find(x, f, TileID.Switches));
            foreach (var part in parts)
                BrockDungeon.LeverOff(part.X, part.Y);
            // The wrong ones have a boulder over them
            if (parts.Any(p => Main.tile[p.X, p.Y].BlueWire || Main.tile[p.X, p.Y].GreenWire))
                BrockDungeon.RestoreBoulder(x, area.Y + BoulderOver(lever.X));
        }

        foreach (var (from, wide) in Runs('g'))
        {
            for (var x = 0; x < wide; x++)
                BrockDungeon.Actuate(area.X + from.X + x, area.Y + from.Y, false);
        }

        var back = Find('i');
        BrockDungeon.LeverOff(area.X + back.X, area.Y + back.Y);
        // A rope with a piece missing gets it back: the first worlds with these caves were made with one like that
        foreach (var (at, _) in Runs('|'))
        {
            var (x, y) = (area.X + at.X, area.Y + at.Y);
            if (Main.tile[x, y].HasTile)
                continue;
            BrockDungeon.Rope(x, y);
            WorldGen.SquareTileFrame(x, y);
        }

        BrockDepthsTraps.Restore(area);
        if (Main.netMode != NetmodeID.Server)
            return;
        for (var x = area.Left; x < area.Right; x += 40)
            NetMessage.SendTileSquare(-1, x, area.Top, Math.Min(40, area.Right - x), area.Height);
    }
}
