using System.Text;
using Pokerraria.Content.NPCs.Town;
using Pokerraria.Content.Tiles.Center;
using Pokerraria.Content.Tiles.Interactive;
using Terraria.DataStructures;
using Terraria.IO;
using Terraria.Localization;
using Terraria.Map;
using Terraria.ModLoader.IO;
using Terraria.UI;
using Terraria.WorldBuilding;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     The Pokémon Center next to spawn: Viridian's, that fell into this world in one piece, with some of its street and the
///     ground under it (see <c>docs/PLOT_TWIST.md</c>). Nurse Joy heals Pokémon for free at the counter, with Chansey and
///     Blissey helping out, and there's a room of PCs. Its surroundings are a safe zone where wild Pokémon stay weak (see
///     <see cref="Core.Systems.WildPokemonLevels" />). Worlds made until 0.6.1 have an older building, with two floors.
/// </summary>
public class PokemonCenterSystem : ModSystem
{
    /// <summary>
    ///     The inside of the Center in tile coordinates, or <see cref="Rectangle.Empty" /> if this world has none.
    /// </summary>
    public static Rectangle Interior { get; internal set; }

    /// <summary>
    ///     Where Nurse Joy stands: the floor tile under her feet.
    /// </summary>
    public static Point JoySpot { get; internal set; }

    /// <summary>
    ///     The tiles its picture is on (see <see cref="Tiles.Center.CenterPicture" />), or <see cref="Rectangle.Empty" /> if
    ///     this world has none, or the old building.
    /// </summary>
    public static Rectangle Frame { get; internal set; }

    public static bool Exists => Interior != Rectangle.Empty;

    private static int _checkTimer;

    public override void Load()
    {
        // Town NPCs don't move into the Center: it's a public building, and they'd crowd the PC room
        On_WorldGen.StartRoomCheck += (orig, x, y) => !Contains(x, y) && orig(x, y);
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        // Once trees, plants, liquids and the other structures are done, so nothing grows through it or digs into it
        // afterwards; before the final cleanup
        var index = tasks.FindIndex(pass => pass.Name.Equals("Final Cleanup")) - 1;
        if (index < -1)
            index = tasks.Count - 1;
        tasks.Insert(index + 1, new PokemonCenterPass("Pokerraria Pokemon Center", 5f));
        totalWeight += 5f;
    }

    public override void ClearWorld()
    {
        Interior = Frame = Rectangle.Empty;
        JoySpot = Point.Zero;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!Exists)
            return;
        tag["pokemonCenter"] = new[] { Interior.X, Interior.Y, Interior.Width, Interior.Height, JoySpot.X, JoySpot.Y };
        if (!Frame.IsEmpty)
            tag["pokemonCenterFrame"] = new[] { Frame.X, Frame.Y, Frame.Width, Frame.Height };
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (tag.TryGet<int[]>("pokemonCenter", out var data) && data.Length >= 6)
        {
            Interior = new Rectangle(data[0], data[1], data[2], data[3]);
            JoySpot = new Point(data[4], data[5]);
        }

        if (tag.TryGet<int[]>("pokemonCenterFrame", out var frame) && frame.Length >= 4)
            Frame = new Rectangle(frame[0], frame[1], frame[2], frame[3]);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Interior.X);
        writer.Write(Interior.Y);
        writer.Write(Interior.Width);
        writer.Write(Interior.Height);
        writer.Write(JoySpot.X);
        writer.Write(JoySpot.Y);
        writer.Write(Frame.X);
        writer.Write(Frame.Y);
        writer.Write(Frame.Width);
        writer.Write(Frame.Height);
    }

    public override void NetReceive(BinaryReader reader)
    {
        Interior = new Rectangle(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        JoySpot = new Point(reader.ReadInt32(), reader.ReadInt32());
        Frame = new Rectangle(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
    }

    /// <summary>
    ///     Whether this tile is inside the Center (where a PC can always be used).
    /// </summary>
    public static bool Contains(int i, int j) => Exists && Interior.Contains(i, j);

    public override void PostUpdateWorld()
    {
        // Runs on the server or in singleplayer: keeps Joy, Chansey and Blissey at the Center while someone is around
        if (!Exists || ++_checkTimer < 120)
            return;
        _checkTimer = 0;

        var center = Interior.Center.ToWorldCoordinates();
        var someoneNear = false;
        foreach (var player in Main.ActivePlayers)
        {
            if (player.DistanceSQ(center) < 200 * 16 * 200 * 16)
            {
                someoneNear = true;
                break;
            }
        }

        if (!someoneNear)
            return;

        var floor = Interior.Bottom * 16;
        Spawn(ModContent.NPCType<NurseJoy>(), JoySpot.X * 16 + 8, floor);
        Spawn(ModContent.NPCType<CenterChansey>(), (Interior.X + 6) * 16, floor);
        Spawn(ModContent.NPCType<CenterBlissey>(), (Interior.Right - 9) * 16, floor);
    }

    private static void Spawn(int type, int x, int y)
    {
        if (NPC.AnyNPCs(type))
            return;
        var index = NPC.NewNPC(new EntitySource_WorldEvent(), x, y, type);
        if (index < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
    }
}

/// <summary>
///     Plays the Pokémon Center music inside the Center.
/// </summary>
public class PokemonCenterScene : ModSceneEffect
{
    public override int Music => MusicLoader.GetMusicSlot(Mod, "Sounds/Music/PokeCenter");

    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override bool IsSceneEffectActive(Player player)
    {
        var tile = player.Center.ToTileCoordinates();
        return PokemonCenterSystem.Contains(tile.X, tile.Y);
    }
}

/// <summary>
///     Shows a Poké Ball on the map over the Pokémon Center.
/// </summary>
public class PokemonCenterMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        if (!PokemonCenterSystem.Exists || !DiscoveryPlayer.Knows("PokemonCenter"))
            return;

        var icon = ModContent.Request<Texture2D>("Pokerraria/Assets/Items/PokeBalls/PokeBallItem").Value;
        if (context.Draw(icon, PokemonCenterSystem.Interior.Center.ToVector2(), Color.White,
                new SpriteFrame(1, 1, 0, 0), 0.9f, 1.4f, Alignment.Center).IsMouseOver)
            text = Language.GetTextValue("Mods.Pokerraria.PokemonCenter.MapName");
    }
}

/// <summary>
///     Used to tell each player once per world where the Pokémon Center is (now the place is found by going there, see DiscoveryPlayer; kept so old saves load).
/// </summary>
public class PokemonCenterPlayer : ModPlayer
{
    private readonly HashSet<string> _toldWorlds = [];

    public override void SaveData(TagCompound tag)
    {
        if (_toldWorlds.Count > 0)
            tag["pokemonCenterTold"] = _toldWorlds.ToList();
    }

    public override void LoadData(TagCompound tag)
    {
        _toldWorlds.Clear();
        foreach (var world in tag.GetList<string>("pokemonCenterTold"))
            _toldWorlds.Add(world);
    }
}

/// <summary>
///     Builds the Pokémon Center on flat ground a short walk from spawn.
/// </summary>
public class PokemonCenterPass(string name, float loadWeight) : GenPass(name, loadWeight)
{
    protected override void ApplyPass(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = Language.GetTextValue("Mods.Pokerraria.WorldGen.PokemonCenterPass");
        PokemonCenterSystem.Interior = Rectangle.Empty;

        try
        {
            if (!PokemonCenterBuilder.TryPlaceNearSpawn())
                Pokerraria.Instance.Logger.Warn("Couldn't find a place for the Pokémon Center, skipping it.");
        }
        catch (Exception e)
        {
            // A missing Center is better than a world that can't be generated
            Pokerraria.Instance.Logger.Error("Building the Pokémon Center failed", e);
        }

        progress.Set(1);
    }
}

/// <summary>
///     Builds it. The design is <c>Assets/Structures/PokemonCenter.txt</c>, one letter for each tile, made with the picture on
///     its blocks by <c>tools/center/draw_front.py</c>.
/// </summary>
public static class PokemonCenterBuilder
{
    /// <summary>
    ///     Its size with the street and the ground that came along, the row people walk on, and where its outer walls are.
    /// </summary>
    public const int Width = 96, Tall = 55, FloorRow = 43, Left = 14, Right = 82;

    /// <summary>
    ///     How much of it is over the ground, the ground's row included.
    /// </summary>
    public const int Height = FloorRow + 1;

    // The rows of the vault are part of the inside too
    private static readonly Rectangle Inside = new(Left + 2, 11, Right - Left - 4, FloorRow - 11);

    private static string[] _plan;

    private static string[] Plan => _plan ??= Encoding.UTF8.GetString(Pokerraria.Instance.GetFileBytes("Assets/Structures/PokemonCenter.txt")).Split('\n').Select(row => row.TrimEnd('\r')).Where(row => row.Length > 0).ToArray();

    private static char At(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Tall ? Plan[y][x] : ' ';

    private static bool IsHollow(int x, int y) => At(x, y) is '.' or 'P' or 'J';

    // Whether the hall is seen in it: what's hollow, and the blocks around it, which aren't as square as they look
    private static bool Shows(int x, int y)
    {
        if (IsHollow(x, y) || At(x, y) != '#' || y >= FloorRow)
            return IsHollow(x, y);
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (IsHollow(x + dx, y + dy))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     The pieces of it with the hall behind, in tiles from its corner.
    /// </summary>
    internal static Rectangle[] Hollow()
    {
        var parts = new List<Rectangle>();
        for (var y = 0; y < Tall; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (!Shows(x, y))
                    continue;
                var from = x;
                while (Shows(x + 1, y))
                    x++;
                parts.Add(new Rectangle(from, y, x - from + 1, 1));
            }
        }

        return parts.ToArray();
    }

    /// <summary>
    ///     Everything of it with the ground at <paramref name="groundY" />, and a little around.
    /// </summary>
    private static Rectangle Around(int left, int groundY) => new(left - 2, groundY - FloorRow - 1, Width + 4, Tall + 2);

    /// <summary>
    ///     Tries flat ground close to spawn first, then farther, then rougher ground (it gets leveled).
    /// </summary>
    public static bool TryPlaceNearSpawn()
    {
        Rejections.Clear();
        foreach (var (min, max, bumps) in new[] { (15, 120, 6), (15, 250, 12), (15, 500, 20), (15, 800, 30) })
        {
            for (var attempt = 0; attempt < 300; attempt++)
            {
                var offset = WorldGen.genRand.Next(min, max);
                var left = Main.spawnTileX + (WorldGen.genRand.NextBool() ? offset : -offset - Width);
                if (!TryFindGround(left, bumps, out var groundY))
                    continue;

                Build(left, groundY);
                GenVars.structures?.AddProtectedStructure(Around(left, groundY), 4);
                Pokerraria.Instance.Logger.Info($"Built the Pokémon Center at ({left}, {groundY}).");
                return true;
            }
        }

        // Nothing passed every check: take the least bumpy stretch of surface near spawn anyway, since a world
        // without a Center is worse than one with a few leveled hills
        Pokerraria.Instance.Logger.Info("Pokémon Center: no ideal place (" +
                                      string.Join(", ", Rejections.Select(r => $"{r.Key} {r.Value}")) +
                                      "), using the flattest ground near spawn.");
        var best = -1;
        var bestBumps = int.MaxValue;
        var bestGround = 0;
        for (var left = Main.spawnTileX - 600 - Width; left <= Main.spawnTileX + 600; left += 3)
        {
            if (left < 350 || left + Width > Main.maxTilesX - 350 || Math.Abs(left + Width / 2 - Main.dungeonX) < 150)
                continue;
            // Not on the spawn point, where players and the first town NPCs appear
            if (left < Main.spawnTileX + 12 && left + Width > Main.spawnTileX - 12)
                continue;
            var surface = new List<int>();
            for (var x = left; x < left + Width; x++)
                surface.Add(Surface(x, true));
            if (surface.Contains(-1))
                continue;
            var bumps = surface.Max() - surface.Min() + Math.Abs(left + Width / 2 - Main.spawnTileX) / 100;
            if (bumps >= bestBumps)
                continue;
            surface.Sort();
            // Never on top of the Gyms or anything else another pass protected
            if (GenVars.structures != null && !GenVars.structures.CanPlace(Around(left, surface[surface.Count / 2])))
                continue;
            best = left;
            bestBumps = bumps;
            bestGround = surface[surface.Count / 2];
        }

        if (best < 0)
            return false;
        Build(best, bestGround);
        GenVars.structures?.AddProtectedStructure(Around(best, bestGround), 4);
        Pokerraria.Instance.Logger.Info($"Built the Pokémon Center at ({best}, {bestGround}).");
        return true;
    }

    private static readonly Dictionary<string, int> Rejections = [];

    private static bool Reject(string reason)
    {
        Rejections[reason] = Rejections.GetValueOrDefault(reason) + 1;
        return false;
    }

    /// <summary>
    ///     Whether the Center fits with its left edge here: surface ground (not ocean, Dungeon or water) that goes up
    ///     and down by at most <paramref name="bumps" /> tiles, with nothing built in the way. The Center is too wide to
    ///     wait for flat ground, so the ground is leveled when it's built.
    /// </summary>
    private static bool TryFindGround(int left, int bumps, out int groundY)
    {
        groundY = 0;
        var right = left + Width - 1;
        if (left < 350 || right > Main.maxTilesX - 350 || Math.Abs(left + Width / 2 - Main.dungeonX) < 150)
            return Reject("edge or Dungeon");

        var surface = new List<int>();
        for (var x = left; x <= right; x++)
        {
            var y = Surface(x);
            if (y < 0)
                return Reject("no surface");
            surface.Add(y);
        }

        if (surface.Max() - surface.Min() > bumps)
            return Reject("bumpy");
        surface.Sort();
        groundY = surface[surface.Count / 2];

        if (GenVars.structures != null && !GenVars.structures.CanPlace(Around(left, groundY)))
            return Reject("structure");

        for (var x = left - 2; x <= right + 2; x++)
        {
            for (var y = groundY - Height; y <= groundY + 4; y++)
            {
                var tile = Main.tile[x, y];
                if (tile.LiquidAmount > 0 && y <= groundY)
                    return Reject("water");
                if (tile.HasTile && !GymBuildings.IsNaturalGround(tile.TileType) && !IsPlant(tile.TileType))
                    return Reject("tile " + TileID.Search.GetName(tile.TileType));
            }
        }

        return true;
    }

    private static bool IsPlant(ushort type) =>
        type is TileID.Trees or TileID.PalmTree or TileID.Cactus or TileID.Sunflower or TileID.Vines
            or TileID.Plants or TileID.Plants2 or TileID.JunglePlants or TileID.Saplings;

    // The first solid ground from the top of the world, or -1 if there's none or it's a floating island.
    // With anyBlock, floating islands are looked past and any block counts as ground.
    private static int Surface(int x, bool anyBlock = false)
    {
        for (var y = 20; y < Main.worldSurface; y++)
        {
            var tile = Main.tile[x, y];
            if (!tile.HasTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType])
                continue;
            if (anyBlock)
            {
                if (y < GenVars.worldSurfaceLow - 5)
                    continue;
                return y;
            }

            return GymBuildings.IsNaturalGround(tile.TileType) && y >= GenVars.worldSurfaceLow - 5 ? y : -1;
        }

        return -1;
    }

    /// <summary>
    ///     Builds the Center with its left edge at <paramref name="left" /> and the row people walk on at
    ///     <paramref name="groundY" />, and remembers it. The ground beside it goes up or down to its level, and the one under
    ///     it is filled in so it never floats.
    /// </summary>
    public static void Build(int left, int groundY)
    {
        var bypass = ProtectedAreas.Bypass;
        ProtectedAreas.Bypass = true;
        try
        {
            Place(left, groundY - FloorRow);
        }
        finally
        {
            ProtectedAreas.Bypass = bypass;
        }
    }

    /// <summary>
    ///     Builds it again where it is. The old building, with two floors, gives its place to this one.
    /// </summary>
    public static void Renew()
    {
        // The old one was as wide, with its inside 15 tiles from its left edge and one step over the ground
        var (left, ground) = PokemonCenterSystem.Frame is { IsEmpty: false } frame ? (frame.X, frame.Y + FloorRow) : (PokemonCenterSystem.Interior.X - 15, PokemonCenterSystem.Interior.Bottom + 1);
        if (PokemonCenterSystem.Frame.IsEmpty)
        {
            var old = new Rectangle(left, ground - 51, Width, 52);
            ProtectedAreas.Remove(old);
            Clear(old);
        }

        Build(left, ground);
        // Everyone goes back to their places
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is NurseJoy or CenterPokemon)
                npc.active = false;
        }
    }

    private static void Clear(Rectangle area)
    {
        BrockDepths.Empty(area);
        foreach (var entity in TileEntity.ByPosition.Values.Where(entity => area.Contains(entity.Position.X, entity.Position.Y)).ToArray())
        {
            TileEntity.ByID.Remove(entity.ID);
            TileEntity.ByPosition.Remove(entity.Position);
        }

        for (var x = area.Left; x < area.Right; x++)
        {
            for (var y = area.Top; y < area.Bottom; y++)
                Main.tile[x, y].ClearEverything();
        }
    }

    private static void Place(int left, int top)
    {
        var (block, things, wall) = ((ushort)ModContent.TileType<CenterBlock>(), (ushort)ModContent.WallType<CenterThings>(), (ushort)ModContent.WallType<CenterWall>());
        var ground = top + FloorRow;

        // Trees over it, and what's in the way
        for (var x = left - 2; x < left + Width + 2; x++)
        {
            for (var y = Math.Max(10, top - 20); y < ground; y++)
            {
                var tile = Main.tile[x, y];
                if (tile.HasTile && TileID.Sets.IsATreeTrunk[tile.TileType])
                    WorldGen.KillTile(x, y, false, false, true);
            }
        }

        Clear(new Rectangle(left, Math.Max(10, top - 8), Width, ground - Math.Max(10, top - 8)));

        // Known before the PCs go in, since a PC can always be placed inside the Center
        PokemonCenterSystem.Frame = new Rectangle(left, top, Width, Tall);
        PokemonCenterSystem.Interior = new Rectangle(left + Inside.X, top + Inside.Y, Inside.Width, Inside.Height);
        var computers = new List<Point>();
        for (var row = 0; row < Tall; row++)
        {
            for (var col = 0; col < Width; col++)
            {
                var tile = Main.tile[left + col, top + row];
                var what = At(col, row);
                switch (what)
                {
                    case '#':
                        tile.ClearEverything();
                        BrockDungeon.Block(left + col, top + row, block);
                        if (Shows(col, row))
                            tile.WallType = wall;
                        break;
                    case 'w':
                        tile.WallType = things;
                        break;
                    case '.' or 'P' or 'J':
                        tile.WallType = wall;
                        break;
                }

                if (what == 'P')
                    computers.Add(new Point(left + col, top + row));
                else if (what == 'J')
                    PokemonCenterSystem.JoySpot = new Point(left + col, top + row + 1);
            }
        }

        // No floating Center: dirt down to the ground under it
        var deepest = top + Tall;
        for (var x = left; x < left + Width; x++)
        {
            for (var y = ground; y < ground + 52 && y < Main.maxTilesY - 10; y++)
            {
                var tile = Main.tile[x, y];
                if (tile.HasTile && tile.TileType == block)
                    continue;
                if (tile.HasTile && Main.tileSolid[tile.TileType])
                {
                    if (y > top + Tall)
                        break;
                    continue;
                }

                BrockDungeon.Block(x, y, TileID.Dirt);
                deepest = Math.Max(deepest, y);
            }
        }

        // Ground beside it eases into the Center's level instead of leaving a cliff or a pit
        for (var d = 1; d <= 14; d++)
        {
            foreach (var x in new[] { left - d, left + Width - 1 + d })
            {
                for (var y = ground - 40; y < ground - d; y++)
                {
                    var tile = Main.tile[x, y];
                    if (tile.HasTile && (GymBuildings.IsNaturalGround(tile.TileType) || IsPlant(tile.TileType)))
                        tile.ClearTile();
                }

                for (var y = ground + d - 1; y < ground + 40; y++)
                {
                    var tile = Main.tile[x, y];
                    if (tile.HasTile && Main.tileSolid[tile.TileType])
                        break;
                    tile.ClearTile();
                    tile.HasTile = true;
                    tile.TileType = TileID.Dirt;
                    tile.LiquidAmount = 0;
                    deepest = Math.Max(deepest, y);
                }
            }
        }

        WorldGen.RangeFrame(left - 16, top - 20, left + Width + 16, deepest + 1);
        var pc = (ushort)ModContent.TileType<PCRed>();
        foreach (var at in computers)
        {
            // Its corner is the one at the top
            var (x, y) = (at.X, at.Y - 2);
            if (WorldGen.PlaceObject(x, y + 2, pc, true))
                ModContent.GetInstance<PCTileEntity>().Place(x, y);
            else
                Pokerraria.Instance.Logger.Warn("Pokémon Center: a PC didn't fit.");
        }

        ProtectedAreas.Add(new Rectangle(left, top, Width, Tall));
    }
}
