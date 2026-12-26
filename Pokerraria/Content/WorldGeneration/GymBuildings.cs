using Pokerraria.Content.Tiles.Interactive;
using Terraria.ModLoader.IO;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     The first worlds had a small Gym and a Pokémon League on the surface: a hall of bricks each, with a pedestal to call
///     whoever has no place of their own yet. New worlds don't have them (those trainers come with the challenge items, or
///     with a crafted pedestal). This knows where they are in the worlds that still do, and can take them out.
/// </summary>
/// <remarks>Worlds are saved with the name of this class, so it keeps it.</remarks>
public class GymBuildingsSystem : ModSystem
{
    /// <summary>
    ///     Tile position of the Gym pedestal (bottom-left tile), or <see cref="Point.Zero" /> if there's none.
    /// </summary>
    public static Point GymPosition { get; internal set; }

    /// <summary>
    ///     Tile position of the League pedestal (bottom-left tile), or <see cref="Point.Zero" /> if there's none.
    /// </summary>
    public static Point LeaguePosition { get; internal set; }

    public override void ClearWorld()
    {
        GymPosition = Point.Zero;
        LeaguePosition = Point.Zero;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (GymPosition != Point.Zero)
        {
            tag["gymX"] = GymPosition.X;
            tag["gymY"] = GymPosition.Y;
        }

        if (LeaguePosition != Point.Zero)
        {
            tag["leagueX"] = LeaguePosition.X;
            tag["leagueY"] = LeaguePosition.Y;
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        GymPosition = tag.ContainsKey("gymX") ? new Point(tag.GetInt("gymX"), tag.GetInt("gymY")) : Point.Zero;
        LeaguePosition = tag.ContainsKey("leagueX")
            ? new Point(tag.GetInt("leagueX"), tag.GetInt("leagueY"))
            : Point.Zero;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(GymPosition.X);
        writer.Write(GymPosition.Y);
        writer.Write(LeaguePosition.X);
        writer.Write(LeaguePosition.Y);
    }

    public override void NetReceive(BinaryReader reader)
    {
        GymPosition = new Point(reader.ReadInt32(), reader.ReadInt32());
        LeaguePosition = new Point(reader.ReadInt32(), reader.ReadInt32());
    }
}

/// <summary>
///     Used to tell each player once per world where the Gym and the League were built (kept so old saves load).
/// </summary>
public class GymBuildingsPlayer : ModPlayer
{
    // Worlds (by unique id) this player was already told about
    private readonly HashSet<string> _toldWorlds = [];

    public override void SaveData(TagCompound tag)
    {
        if (_toldWorlds.Count > 0)
            tag["gymBuildingsTold"] = _toldWorlds.ToList();
    }

    public override void LoadData(TagCompound tag)
    {
        _toldWorlds.Clear();
        foreach (var world in tag.GetList<string>("gymBuildingsTold"))
            _toldWorlds.Add(world);
    }
}

/// <summary>
///     How those old halls were made, to protect them and to take them out.
/// </summary>
internal static class GymBuildings
{
    private const int Height = 12; // From the floor to the roof, both included
    private const int Deepest = 8; // How far down under the floor their foundation can go

    private readonly record struct Hall(Point Pedestal, int Width, ushort Block, ushort Roof, ushort Wall, int PedestalType)
    {
        // The pedestal was put at (left + width / 2 - 1, floor - 2)
        public int Left => Pedestal.X - Width / 2 + 1;
        public int Right => Left + Width - 1;
        public int Floor => Pedestal.Y + 2;

        /// <summary>
        ///     What <see cref="ProtectedAreas" /> keeps safe of it: from the top of the roof down to the row under the floor,
        ///     one tile past the walls on each side.
        /// </summary>
        public Rectangle Area => new(Left - 1, Floor - Height - 1, Width + 2, Height + 3);
    }

    private static IEnumerable<Hall> Halls()
    {
        if (GymBuildingsSystem.GymPosition != Point.Zero)
            yield return new Hall(GymBuildingsSystem.GymPosition, 23, TileID.GrayBrick, TileID.RedBrick, WallID.GrayBrick, ModContent.TileType<GymPedestal>());
        if (GymBuildingsSystem.LeaguePosition != Point.Zero)
            yield return new Hall(GymBuildingsSystem.LeaguePosition, 27, TileID.MarbleBlock, TileID.GoldBrick, WallID.MarbleBlock, ModContent.TileType<LeaguePedestal>());
    }

    /// <summary>
    ///     Protects those of a world made before <see cref="ProtectedAreas" /> existed.
    /// </summary>
    internal static void ProtectExisting()
    {
        foreach (var hall in Halls())
            ProtectedAreas.Add(hall.Area);
    }

    /// <summary>
    ///     Takes them out of this world and gives the ground back.
    /// </summary>
    /// <returns>How many there were.</returns>
    internal static int Remove()
    {
        var halls = Halls().ToArray();
        var bypass = ProtectedAreas.Bypass;
        ProtectedAreas.Bypass = true;
        try
        {
            foreach (var hall in halls)
            {
                TakeOut(hall);
                ProtectedAreas.Remove(hall.Area);
            }
        }
        finally
        {
            ProtectedAreas.Bypass = bypass;
        }

        GymBuildingsSystem.GymPosition = GymBuildingsSystem.LeaguePosition = Point.Zero;
        return halls.Length;
    }

    private static void TakeOut(Hall hall)
    {
        // The ground was leveled two tiles past its walls
        int left = hall.Left - 2, right = hall.Right + 2, top = hall.Floor - Height - 1, bottom = hall.Floor + Deepest;
        // Only what the hall was made of
        for (var x = left; x <= right; x++)
        {
            for (var y = top; y <= bottom; y++)
            {
                var tile = Main.tile[x, y];
                if (tile.WallType == hall.Wall)
                    tile.WallType = WallID.None;
                if (tile.HasTile && (tile.TileType == hall.Block || tile.TileType == hall.Roof || tile.TileType == hall.PedestalType ||
                                     tile.TileType is TileID.ClosedDoor or TileID.OpenDoor or TileID.Platforms or TileID.Torches))
                    tile.ClearTile();
            }
        }

        // The ground goes on from one side to the other, as it is around there
        int before = GroundAt(left - 1, top), after = GroundAt(right + 1, top);
        if (before < 0 || after < 0)
            (before, after) = (hall.Floor, hall.Floor);
        var (grass, soil) = SoilOf(Main.tile[left - 1, before].TileType);
        var surface = new int[right - left + 1];
        for (var x = left; x <= right; x++)
        {
            var t = (x - left + 1f) / (right - left + 2f);
            var wanted = (int)MathF.Round(MathHelper.SmoothStep(before, after, t) - 0.8f * MathF.Sin(t * MathF.PI * 3f) * MathF.Sin(t * MathF.PI));
            var ground = wanted;
            while (ground < bottom + 6 && !Solid(x, ground))
                ground++;
            for (var y = wanted; y < ground; y++)
                Put(x, y, soil);
            // Higher than that already: it stays
            while (Solid(x, wanted - 1))
                wanted--;
            surface[x - left] = wanted;
            if (Main.tile[x, wanted].TileType == soil)
                Main.tile[x, wanted].TileType = grass;
        }

        WorldGen.RangeFrame(left - 3, top - 2, right + 3, bottom + 6);
        // And what grows on it
        for (var x = left + 3; x < right - 2; x++)
        {
            if (Main.rand.NextBool(5) && WorldGen.GrowTree(x, surface[x - left]))
                x += 3;
        }

        for (var x = left; x <= right; x++)
        {
            var y = surface[x - left] - 1;
            if (grass == TileID.Grass && !Main.tile[x, y].HasTile && Main.rand.Next(5) < 3)
                WorldGen.PlaceTile(x, y, TileID.Plants, true, false, -1, Main.rand.Next(6));
        }
    }

    private static bool Solid(int x, int y) => Main.tile[x, y] is { HasTile: true } tile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType];

    // The first solid tile of a column from this height down
    private static int GroundAt(int x, int from)
    {
        for (var y = from - 10; y < from + 40; y++)
        {
            if (Solid(x, y))
                return y;
        }

        return -1;
    }

    // What the surface is made of there, and what's under it
    private static (ushort Top, ushort Under) SoilOf(ushort type) => type switch
    {
        TileID.JungleGrass or TileID.MushroomGrass or TileID.Mud => (type, TileID.Mud),
        TileID.Grass or TileID.CorruptGrass or TileID.CrimsonGrass or TileID.HallowedGrass or TileID.GolfGrass or TileID.GolfGrassHallowed => (type, TileID.Dirt),
        TileID.SnowBlock or TileID.IceBlock or TileID.Sand or TileID.Ebonsand or TileID.Crimsand or TileID.Pearlsand => (type, type),
        _ => (TileID.Grass, TileID.Dirt)
    };

    private static void Put(int x, int y, ushort type)
    {
        var tile = Main.tile[x, y];
        tile.ClearTile();
        tile.HasTile = true;
        tile.TileType = type;
        tile.Slope = SlopeType.Solid;
        tile.IsHalfBlock = false;
    }

    /// <summary>
    ///     Whether this is something the ground of a new world is made of.
    /// </summary>
    internal static bool IsNaturalGround(ushort type)
    {
        if (TileID.Sets.Ore[type] || Main.tileCut[type])
            return true;

        return type is TileID.Dirt or TileID.Stone or TileID.Grass or TileID.Sand or TileID.Mud
            or TileID.JungleGrass or TileID.ClayBlock or TileID.SnowBlock or TileID.IceBlock or TileID.Ebonstone
            or TileID.CorruptGrass or TileID.Crimstone or TileID.CrimsonGrass or TileID.Ebonsand
            or TileID.Crimsand or TileID.Silt or TileID.Slush or TileID.HardenedSand or TileID.Sandstone
            or TileID.Pearlstone or TileID.HallowedGrass or TileID.Pearlsand;
    }
}
