using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.Tiles.Gym;
using Terraria.DataStructures;
using Terraria.IO;
using Terraria.Localization;
using Terraria.Map;
using Terraria.ModLoader.IO;
using Terraria.UI;
using Terraria.WorldBuilding;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     Brock's Gym: a stone hall dug into the caverns not far from spawn, the first stop of the Gym route.
///     Brock waits inside whenever a player walks in.
/// </summary>
public class BrockGymSystem : ModSystem
{
    /// <summary>
    ///     The inside of the gym in tile coordinates, or <see cref="Rectangle.Empty" /> if this world has none.
    /// </summary>
    public static Rectangle Interior { get; internal set; }

    /// <summary>
    ///     Where Brock stands: the tile his feet rest on.
    /// </summary>
    public static Point LeaderSpot { get; internal set; }

    /// <summary>
    ///     The top of the rope shaft at the surface (the first ground row), next to the gym's sign.
    /// </summary>
    public static Point SurfaceEntrance { get; internal set; }

    public static bool Exists => Interior != Rectangle.Empty;

    /// <summary>
    ///     Whether this world's gym has the LoveStory dungeon between the rope and the hall (worlds made from 0.5
    ///     on). Older worlds don't, and the diary page is handed out in the hall instead.
    /// </summary>
    public static bool HasDungeon { get; internal set; }

    /// <summary>
    ///     The dungeon's tiles, or empty if this world has none.
    /// </summary>
    public static Rectangle DungeonArea => HasDungeon && SurfaceEntrance != Point.Zero
        ? BrockDungeon.Area(SurfaceEntrance.X, Interior.Bottom)
        : Rectangle.Empty;

    /// <summary>
    ///     Whether that dungeon is the caves of today (see <see cref="BrockDepths" />). Those of worlds made until 0.6.1 are
    ///     rooms of brick.
    /// </summary>
    public static bool HasDepths { get; internal set; }

    /// <summary>
    ///     The caves' tiles, or empty if this world has none.
    /// </summary>
    public static Rectangle Depths => HasDepths ? DungeonArea : Rectangle.Empty;

    /// <summary>
    ///     The skull at the surface that people go in through (see <see cref="BrockDigSite" />), or empty in worlds with the
    ///     first way in.
    /// </summary>
    public static Rectangle Jaw => HasDepths && SurfaceEntrance != Point.Zero ? BrockDigSite.Area(SurfaceEntrance.X, SurfaceEntrance.Y) : Rectangle.Empty;

    /// <summary>
    ///     The stone steps the leader's chest is on, behind him, or empty in worlds that have it in the dungeon.
    /// </summary>
    public static Rectangle Dais => HasDepths ? new Rectangle(LeaderSpot.X + DaisAway, LeaderSpot.Y - DaisTall, DaisWide, DaisTall) : Rectangle.Empty;

    internal const int DaisAway = 12, DaisWide = 8, DaisTall = 2;

    /// <summary>
    ///     Where the leader's chest is: on its steps behind him, or in the last room of the first dungeon.
    /// </summary>
    public static Rectangle ChestRoom => HasDepths ? new Rectangle(Dais.X, Dais.Y - 3, Dais.Width, 3)
        : HasDungeon ? BrockDungeon.ChestRoom(SurfaceEntrance.X, Interior.Bottom) : Rectangle.Empty;

    /// <summary>
    ///     How many tiles of the inside, from the left, are the low gallery people come in through. The arena opens after it.
    ///     Halls from before 0.6 have none.
    /// </summary>
    public static int Gallery { get; internal set; }

    /// <summary>
    ///     The inside without its gallery: where the mountain is seen behind (see <see cref="Depth.GymDepth" />).
    /// </summary>
    public static Rectangle Arena => new(Interior.X + Gallery, Interior.Y, Interior.Width - Gallery, Interior.Height);

    /// <summary>
    ///     Whether the rock with the giant skeleton goes around the hall. Halls from before 0.6 have plain brick walls.
    /// </summary>
    public static bool HasFrame { get; internal set; }

    /// <summary>
    ///     The tiles of that rock, hall included (see <see cref="GymPicture" />), or empty if this hall has none.
    /// </summary>
    public static Rectangle Frame => HasFrame ? new Rectangle(Interior.X - GymPicture.InsideX, Interior.Y - GymPicture.InsideY, GymPicture.Wide, GymPicture.Tall) : Rectangle.Empty;

    // Whether a player was inside last time we looked, so Brock only shows up when someone walks in
    private static bool _occupied;
    private static int _checkTimer;

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        // After caves and other structures are dug out, before the final cleanup
        var index = tasks.FindIndex(pass => pass.Name.Equals("Final Cleanup"));
        if (index < 0)
            index = tasks.Count;
        tasks.Insert(index, new BrockGymPass("Pokerraria Brock Gym", 10f));
        totalWeight += 10f;
    }

    public override void ClearWorld()
    {
        Interior = Rectangle.Empty;
        LeaderSpot = Point.Zero;
        SurfaceEntrance = Point.Zero;
        HasDungeon = HasDepths = false;
        HasFrame = false;
        Gallery = 0;
        _occupied = false;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!Exists)
            return;
        tag["brockGym"] = new[]
        {
            Interior.X, Interior.Y, Interior.Width, Interior.Height, LeaderSpot.X, LeaderSpot.Y, SurfaceEntrance.X,
            SurfaceEntrance.Y, HasDungeon ? 1 : 0, Gallery, HasFrame ? 1 : 0, HasDepths ? 1 : 0
        };
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (tag.TryGet<int[]>("brockGym", out var data) && data.Length >= 6)
        {
            Interior = new Rectangle(data[0], data[1], data[2], data[3]);
            LeaderSpot = new Point(data[4], data[5]);
            SurfaceEntrance = data.Length >= 8 ? new Point(data[6], data[7]) : Point.Zero;
            HasDungeon = data.Length >= 9 && data[8] == 1;
            Gallery = data.Length >= 10 ? data[9] : 0;
            HasFrame = data.Length >= 11 && data[10] == 1;
            HasDepths = data.Length >= 12 && data[11] == 1;
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Interior.X);
        writer.Write(Interior.Y);
        writer.Write(Interior.Width);
        writer.Write(Interior.Height);
        writer.Write(LeaderSpot.X);
        writer.Write(LeaderSpot.Y);
        writer.Write(SurfaceEntrance.X);
        writer.Write(SurfaceEntrance.Y);
        writer.Write(HasDungeon);
        writer.Write((byte)Gallery);
        writer.Write(HasFrame);
        writer.Write(HasDepths);
    }

    public override void NetReceive(BinaryReader reader)
    {
        Interior = new Rectangle(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        LeaderSpot = new Point(reader.ReadInt32(), reader.ReadInt32());
        SurfaceEntrance = new Point(reader.ReadInt32(), reader.ReadInt32());
        HasDungeon = reader.ReadBoolean();
        Gallery = reader.ReadByte();
        HasFrame = reader.ReadBoolean();
        HasDepths = reader.ReadBoolean();
    }

    public override void PostUpdateWorld()
    {
        // Runs on the server or in singleplayer
        if (!Exists || ++_checkTimer < 60)
            return;
        _checkTimer = 0;

        Player visitor = null;
        foreach (var player in Main.ActivePlayers)
        {
            if (!player.dead && Interior.Contains(player.Center.ToTileCoordinates()))
            {
                visitor = player;
                break;
            }
        }

        var walkedIn = visitor != null && !_occupied;
        _occupied = visitor != null;
        if (!walkedIn)
            return;

        var brock = ModContent.NPCType<Brock>();
        if (NPC.AnyNPCs(brock))
            return;

        var spot = LeaderSpot.ToWorldCoordinates(8f, 0f);
        var index = NPC.NewNPC(new EntitySource_WorldEvent(), (int)spot.X, (int)spot.Y, brock);
        if (index >= Main.maxNPCs)
            return;
        var npc = Main.npc[index];
        npc.direction = npc.spriteDirection = visitor.Center.X > npc.Center.X ? 1 : -1;

        var text = Language.GetTextValue("Mods.Pokerraria.BrockGym.Welcome", npc.GivenOrTypeName);
        if (Main.netMode == NetmodeID.Server)
            Terraria.Chat.ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(text), new Color(200, 170, 120));
        else
            Main.NewText(text, new Color(200, 170, 120));
    }

    /// <summary>
    ///     Where to put a player teleporting into the gym (world coordinates of their bottom).
    /// </summary>
    public static Vector2 EntranceSpot => new Point(Interior.X + 6, Interior.Bottom).ToWorldCoordinates(8f, 0f);

    /// <summary>
    ///     Where to put a player teleporting to the start of the dungeon, next to the bottom of the rope.
    /// </summary>
    public static Vector2 DungeonSpot => new Point(SurfaceEntrance.X + 3, Interior.Bottom).ToWorldCoordinates(8f, 0f);

    /// <summary>
    ///     Where to put a player teleporting to the way in at the surface, right outside of it.
    /// </summary>
    public static Vector2 OutsideSpot => new Point(SurfaceEntrance.X - (HasDungeon ? 43 : 4), SurfaceEntrance.Y).ToWorldCoordinates(8f, 0f);
}

/// <summary>
///     Shows the Boulder Badge on the map over Brock's Gym, and over its entrance at the surface, once the player has
///     found them.
/// </summary>
public class BrockGymMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        if (!BrockGymSystem.Exists)
            return;

        var icon = ModContent.Request<Texture2D>("Pokerraria/Assets/Items/Badges/BoulderBadge").Value;
        var gym = BrockGymSystem.Interior.Center.ToVector2();
        if (DiscoveryPlayer.Knows("BrockGym") && context.Draw(icon, gym, Color.White, new SpriteFrame(1, 1, 0, 0), 0.9f, 1.4f, Alignment.Center)
            .IsMouseOver)
            text = Language.GetTextValue("Mods.Pokerraria.BrockGym.MapName");

        if (BrockGymSystem.SurfaceEntrance == Point.Zero || !DiscoveryPlayer.Knows("BrockEntrance"))
            return;
        if (context.Draw(icon, BrockGymSystem.SurfaceEntrance.ToVector2(), Color.White * 0.8f,
                new SpriteFrame(1, 1, 0, 0), 0.6f, 1f, Alignment.Bottom).IsMouseOver)
            text = Language.GetTextValue("Mods.Pokerraria.BrockGym.MapEntrance");
    }
}

/// <summary>
///     Used to tell each player once per world where Brock's Gym is (now the place is found by going there, see DiscoveryPlayer; kept so old saves load).
/// </summary>
public class BrockGymPlayer : ModPlayer
{
    private readonly HashSet<string> _toldWorlds = [];

    public override void SaveData(TagCompound tag)
    {
        if (_toldWorlds.Count > 0)
            tag["brockGymTold"] = _toldWorlds.ToList();
    }

    public override void LoadData(TagCompound tag)
    {
        _toldWorlds.Clear();
        foreach (var world in tag.GetList<string>("brockGymTold"))
            _toldWorlds.Add(world);
    }
}

/// <summary>
///     Finds a spot in the caverns close to spawn and builds Brock's Gym there.
/// </summary>
public class BrockGymPass(string name, float loadWeight) : GenPass(name, loadWeight)
{
    protected override void ApplyPass(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = Language.GetTextValue("Mods.Pokerraria.WorldGen.BrockGymPass");
        BrockGymSystem.Interior = Rectangle.Empty;

        try
        {
            if (!BrockGymBuilder.TryPlaceNearSpawn())
                Pokerraria.Instance.Logger.Warn("Couldn't find a place for Brock's Gym, skipping it.");
        }
        catch (Exception e)
        {
            // A missing gym is better than a world that can't be generated
            Pokerraria.Instance.Logger.Error("Building Brock's Gym failed", e);
        }

        progress.Set(1);
    }
}

public static class BrockGymBuilder
{
    // Size of the hall: 96 x 40 tiles inside, tall enough for the mountain behind it to be seen whole
    public const int Width = 100;
    public const int Height = 45;
    private const int Shell = 2;

    // How much more rock there is over the hall, under it and at its right. At its left is the dungeon
    public const int Over = GymPicture.InsideY - Shell;
    public const int Under = GymPicture.Tall - Height - Over;
    public const int Beside = GymPicture.Wide - Width;

    private const int GalleryLength = 14;
    private const int GalleryHeight = 8;
    private static readonly int EntranceGap = BrockDungeon.Length; // The dungeon between the rope shaft and the left door
    private const int RopeAbove = 2; // How many rope tiles stick out of the shrine's floor at the entrance
    private const int ShrineHalf = 8; // Half width of the entrance shrine's floor and pillars

    private const byte NoPaint = 0;

    /// <summary>
    ///     Tries random spots underground, a short walk from spawn, and builds the gym in the first that fits. If
    ///     nothing fits, the rules are loosened step by step (farther away, more open caves, small structures and then
    ///     the odd chest in the way) so every world still gets its gym.
    /// </summary>
    public static bool TryPlaceNearSpawn()
    {
        (int MaxOffset, int SolidPercent, bool StrictStructures, bool OverChests)[] tiers =
        [
            (200, 45, true, false),
            (350, 30, true, false),
            (500, 15, true, false),
            (800, 15, true, false),
            (800, 0, false, false),
            (800, 0, false, true),
            (Main.maxTilesX / 2, 0, false, true)
        ];

        // The hall is tall: it starts a little over the caverns, so its floor isn't too far down
        var minDepth = (int)Main.worldSurface - 4 + Over;
        // Not too deep: the rope from the surface down to the dungeon should be a climb, not a fall of hundreds of tiles
        var maxDepth = Math.Max(minDepth + 10, Math.Min((int)Main.rockLayer + 60, minDepth + 60));
        // The same as any structure of the game, and the crystals that grow in caves
        var replaceable = (bool[])TileID.Sets.GeneralPlacementTiles.Clone();
        replaceable[TileID.Heart] = replaceable[TileID.ManaCrystal] = true;
        foreach (var (maxOffset, solidPercent, strictStructures, overChests) in tiers)
        {
            for (var attempt = 0; attempt < 1500; attempt++)
            {
                var offset = WorldGen.genRand.Next(50, Math.Max(51, maxOffset));
                var left = Main.spawnTileX + (WorldGen.genRand.NextBool() ? offset : -offset - Width);
                var top = WorldGen.genRand.Next(minDepth, maxDepth);
                if (!CanPlace(left, top, solidPercent, strictStructures ? replaceable : null, overChests))
                    continue;

                var parts = Parts(left, top);
                for (var i = 0; i < Main.maxChests; i++)
                {
                    if (Main.chest[i] is { } chest && parts.Any(part => part.Contains(chest.x, chest.y)))
                        Main.chest[i] = null;
                }

                Build(left, top);
                foreach (var part in parts)
                    GenVars.structures?.AddProtectedStructure(part, 4);
                GenVars.structures?.AddProtectedStructure(
                    BrockDigSite.Area(BrockGymSystem.SurfaceEntrance.X, BrockGymSystem.SurfaceEntrance.Y), 2);
                Pokerraria.Instance.Logger.Info(
                    $"Built Brock's Gym at ({left}, {top}) (offset {maxOffset}, solid {solidPercent}%).");
                return true;
            }
        }

        return false;
    }

    // The hall with the rock around it, and the dungeon next to it. Neither is as tall as the other
    private static Rectangle[] Parts(int left, int top)
    {
        var dungeon = BrockDungeon.Area(left - EntranceGap, top + Height - 1 - Shell);
        return
        [
            new Rectangle(left - 1, top - Over - 2, Width + Beside + 3, Height + Over + Under + 4),
            new Rectangle(dungeon.X - 4, dungeon.Y - 2, left - dungeon.X + 4, dungeon.Height + 4)
        ];
    }

    private static Rectangle Footprint(int left, int top) => Parts(left, top).Aggregate(Rectangle.Union);

    // With what it can take the place of, it stays away from other structures. Without it, only from what would be missed
    private static bool CanPlace(int left, int top, int solidPercent, bool[] replaceable, bool overChests)
    {
        var area = Footprint(left, top);
        if (area.Left < 100 || area.Right > Main.maxTilesX - 100 || area.Bottom > Main.UnderworldLayer - 20)
            return false;
        if (Math.Abs(left + Width / 2 - Main.dungeonX) < 200)
            return false;
        var parts = Parts(left, top);
        if (replaceable != null && GenVars.structures != null && parts.Any(part => !GenVars.structures.CanPlace(part, replaceable)))
            return false;

        // The hall and the dungeon are closed by solid stone, so liquid can only get in through the rope shaft: keep it dry.
        // Liquid inside the footprint itself is drained when building.
        var shaftX = left - EntranceGap;
        for (var x = shaftX - 4; x <= shaftX + 4; x++)
        {
            for (var y = (int)(Main.worldSurface * 0.35); y < parts[1].Top + 4; y++)
            {
                if (Main.tile[x, y].LiquidAmount > 0)
                    return false;
            }
        }

        // Mostly buried in natural ground (a cave running through it is fine), with nothing built in the way
        int solid = 0, all = 0;
        foreach (var part in parts)
        {
            all += part.Width * part.Height;
            for (var x = part.Left; x < part.Right; x++)
            {
                for (var y = part.Top; y < part.Bottom; y++)
                {
                    var tile = Main.tile[x, y];
                    if (!tile.HasTile)
                        continue;
                    if ((TileID.Sets.BasicChest[tile.TileType] && !overChests) || tile.TileType is TileID.LihzahrdBrick
                            or TileID.BlueDungeonBrick or TileID.GreenDungeonBrick or TileID.PinkDungeonBrick
                            or TileID.Hive or TileID.LivingWood or TileID.SandstoneBrick)
                        return false;
                    if (Main.tileSolid[tile.TileType])
                        solid++;
                }
            }
        }

        return solid * 100 >= all * solidPercent;
    }

    /// <summary>
    ///     Builds the gym with its outer top-left corner at (left, top), plus the tunnel and the rope shaft up to
    ///     the surface, and remembers it.
    /// </summary>
    public static void Build(int left, int top)
    {
        // Rebuilding over a gym that's already there (dev panel) has to be able to change its tiles
        var bypass = ProtectedAreas.Bypass;
        ProtectedAreas.Bypass = true;
        try
        {
            BuildHall(left, top);
        }
        finally
        {
            ProtectedAreas.Bypass = bypass;
        }

        Protect(BrockGymSystem.Frame, BrockGymSystem.SurfaceEntrance);
    }

    /// <summary>
    ///     Puts the gym up again where it already is, as it's built today: the hall, the caves before it, the way in from the
    ///     surface and the leader's chest behind him. A world that never had a dungeon only gets the hall.
    /// </summary>
    /// <returns>False when this world has no gym, or there's no room for today's.</returns>
    public static bool Rebuild()
    {
        if (!BrockGymSystem.Exists)
            return false;
        var left = BrockGymSystem.Interior.X - Shell;
        var top = BrockGymSystem.Interior.Bottom + Shell + 1 - Height;
        if (!WorldGen.InWorld(left, top - Over, 45) || !WorldGen.InWorld(left + Width + Beside, top + Height + Under, 45))
            return false;
        var area = new Rectangle(left, top - Over, GymPicture.Wide, GymPicture.Tall);
        var (leaders, caves) = (BrockGymSystem.ChestRoom, BrockGymSystem.DungeonArea);
        // Someone else's chest is in the way
        if (Main.chest.Any(chest => chest != null && area.Contains(chest.x, chest.y) && !leaders.Contains(chest.x, chest.y)))
            return false;

        // Whatever is in the chests that go, be it what they came with or what someone left there, goes to the new ones
        var entrance = BrockGymSystem.SurfaceEntrance;
        var site = BrockGymSystem.HasDungeon && entrance != Point.Zero ? BrockDigSite.Area(entrance.X, entrance.Y) : Rectangle.Empty;
        List<Item[]> In(Func<Chest, bool> where) => Main.chest.Where(chest => chest != null && where(chest)).Select(chest => chest.item.Select(item => item.Clone()).ToArray()).ToList();
        var (own, others, barrels) = (In(chest => leaders.Contains(chest.x, chest.y)), In(chest => caves.Contains(chest.x, chest.y) && !leaders.Contains(chest.x, chest.y)), In(chest => site.Contains(chest.x, chest.y)));
        for (var i = 0; i < Main.maxChests; i++)
        {
            if (Main.chest[i] is { } chest && area.Contains(chest.x, chest.y))
                Main.chest[i] = null;
        }

        // What some pieces of furniture keep apart from their tiles goes with them
        foreach (var piece in TileEntity.ByPosition.Values.Where(piece => area.Contains(piece.Position.X, piece.Position.Y)).ToArray())
        {
            TileEntity.ByID.Remove(piece.ID);
            TileEntity.ByPosition.Remove(piece.Position);
        }

        var bypass = ProtectedAreas.Bypass;
        ProtectedAreas.Bypass = true;
        try
        {
            BuildHall(left, top, false);
            if (!BrockGymSystem.Jaw.IsEmpty)
                BuildShaft(entrance.X, entrance.Y, BrockGymSystem.Interior.Bottom, false);
        }
        finally
        {
            ProtectedAreas.Bypass = bypass;
        }

        BrockDungeon.Refill(BrockGymSystem.ChestRoom, own);
        BrockDungeon.Refill(BrockGymSystem.Depths, others);
        BrockDungeon.Refill(BrockGymSystem.Jaw, barrels);
        Protect(BrockGymSystem.Frame, BrockGymSystem.SurfaceEntrance);
        return true;
    }

    private static void BuildHall(int left, int top, bool wayIn = true)
    {
        var right = left + Width - 1;
        var bottom = top + Height - 1;
        var floorY = bottom - Shell; // First row of the floor; the air ends just above it
        var inLeft = left + Shell;
        var inRight = right - Shell;
        var ceilingY = top + Shell;
        var arenaLeft = inLeft + GalleryLength;
        var middle = (arenaLeft + inRight + 1) / 2;

        BrockGymSystem.Interior = new Rectangle(inLeft, ceilingY, inRight - inLeft + 1, floorY - ceilingY);
        BrockGymSystem.Gallery = GalleryLength;
        BrockGymSystem.HasFrame = true;
        BuildRock(arenaLeft, floorY);
        BuildWalls(arenaLeft, inRight, ceilingY, floorY, middle);

        // Right in front of the great gate
        BrockGymSystem.LeaderSpot = new Point(middle + 9, floorY);

        // The hall itself is done: a failing detail below shouldn't cost the whole gym
        TryStep("doors", () => BuildDoors(left, right, floorY));
        TryStep("mural", () => BuildMural(middle - 15, ceilingY + 10));
        TryStep("wall of the challengers", PlaceChallengers);
        var caves = BrockDungeon.Area(left - EntranceGap, floorY);
        // The one that's there goes by where its rope is, and only in its place
        if (!wayIn && (!BrockGymSystem.HasDungeon || BrockGymSystem.DungeonArea != caves))
        {
            BrockGymSystem.HasDepths = false;
            var hall = BrockGymSystem.Frame;
            WorldGen.RangeFrame(hall.Left - 1, hall.Top - 1, hall.Right + 1, hall.Bottom + 1);
            return;
        }

        if (wayIn)
            BrockGymSystem.HasDungeon = BrockGymSystem.HasDepths = false;
        TryStep("caves", () =>
        {
            BrockDepths.Build(caves);
            BrockGymSystem.HasDungeon = BrockGymSystem.HasDepths = true;
        });
        if (wayIn)
            TryStep("entrance", () => BuildEntrance(left, floorY));
        TryStep("steps of the chest", BuildDais);

        var footprint = Footprint(left, top);
        WorldGen.RangeFrame(footprint.Left, footprint.Top, footprint.Right, footprint.Bottom);

        if (BrockGymSystem.HasDepths)
        {
            TryStep("traps of the caves", () => BrockDepths.BuildTraps(caves));
            TryStep("chest", () => BrockDungeon.Chest(BrockGymSystem.Dais.X + BrockGymSystem.DaisWide / 2 - 1, BrockGymSystem.Dais.Y));
        }

        BrockDungeonDarts.Reset();
    }

    // Two steps of carved stone behind the leader, for what he keeps
    private static void BuildDais()
    {
        var dais = BrockGymSystem.Dais;
        for (var x = 0; x < dais.Width; x++)
        {
            for (var y = 0; y < dais.Height; y++)
            {
                if (y > 0 || x is > 1 and < BrockGymSystem.DaisWide - 2)
                    PlaceBlock(dais.X + x, dais.Y + y, (ushort)ModContent.TileType<GymRock>());
            }
        }
    }

    /// <summary>
    ///     The rock around the hall, with the gallery people come in through and the way out at the other end. At its sides it
    ///     breaks into the ground around it little by little.
    /// </summary>
    private static void BuildRock(int arenaLeft, int floorY)
    {
        var (rock, wall) = ((ushort)ModContent.TileType<GymRock>(), (ushort)ModContent.WallType<GymWall>());
        var (frame, inside) = (BrockGymSystem.Frame, BrockGymSystem.Interior);
        for (var x = frame.Left; x < frame.Right; x++)
        {
            for (var y = frame.Top; y < frame.Bottom; y++)
            {
                var tile = Main.tile[x, y];
                var arena = x >= arenaLeft && x < inside.Right && y >= inside.Top && y < floorY;
                var gallery = x >= inside.Left && x < arenaLeft && y >= floorY - GalleryHeight && y < floorY;
                var doorway = (x < inside.Left || x >= inside.Right) && y >= floorY - 3 && y < floorY;
                if (arena || gallery || doorway)
                {
                    tile.ClearEverything();
                    if (!arena)
                        tile.WallType = wall;
                    continue;
                }

                var edge = Math.Min(Math.Min(frame.Right - 1 - x, y - frame.Top), frame.Bottom - 1 - y);
                if (edge < 2 && tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileFrameImportant[tile.TileType] && !Main.tileSand[tile.TileType] && WorldGen.genRand.Next(10) < (edge == 0 ? 7 : 3))
                {
                    tile.LiquidAmount = 0;
                    continue;
                }

                tile.ClearEverything();
                PlaceBlock(x, y, rock);
            }
        }
    }

    // What there is to read on the wall of the gallery
    private static void PlaceChallengers()
    {
        var type = (ushort)ModContent.TileType<GymMural>();
        for (var dx = 0; dx < GymMural.Wide; dx++)
        {
            for (var dy = 0; dy < GymMural.Tall; dy++)
            {
                var tile = Main.tile[BrockGymSystem.Frame.X + GymMural.X + dx, BrockGymSystem.Frame.Y + GymMural.Y + dy];
                tile.HasTile = true;
                tile.TileType = type;
                (tile.TileFrameX, tile.TileFrameY) = ((short)(dx * 18), (short)(dy * 18));
            }
        }
    }

    /// <summary>
    ///     Makes the gym, its tunnel and its rope shaft unbreakable (see <see cref="ProtectedAreas" />).
    /// </summary>
    private static void Protect(Rectangle hall, Point surfaceEntrance)
    {
        var left = hall.X;
        var floorY = BrockGymSystem.Interior.Bottom;
        // Older worlds have their shaft only a few tiles from the gym: go by where the rope really is
        var shaftX = surfaceEntrance != Point.Zero
            ? surfaceEntrance.X
            : left - (BrockGymSystem.HasDungeon ? EntranceGap : 6); // 6: the tunnel of the first versions
        ProtectedAreas.Add(hall);
        if (BrockGymSystem.HasDungeon)
            ProtectedAreas.Add(BrockDungeon.Area(shaftX, floorY));
        else
            ProtectedAreas.Add(new Rectangle(shaftX - 1, floorY - 4, left - shaftX + 1, 5));
        if (surfaceEntrance != Point.Zero && surfaceEntrance.X == shaftX && surfaceEntrance.Y < floorY)
        {
            var half = BrockGymSystem.HasDepths ? ThroatHalf : 1;
            ProtectedAreas.Add(new Rectangle(shaftX - half, surfaceEntrance.Y - RopeAbove, half * 2 + 1, floorY - surfaceEntrance.Y + RopeAbove + 1));
        }

        if (BrockGymSystem.HasDungeon && surfaceEntrance != Point.Zero)
            ProtectedAreas.Add(BrockDigSite.Area(surfaceEntrance.X, surfaceEntrance.Y));
    }

    /// <summary>
    ///     Protects the Brock's Gym of a world made before <see cref="ProtectedAreas" /> existed, and its sign.
    /// </summary>
    internal static void ProtectExisting()
    {
        if (!BrockGymSystem.Exists)
            return;
        // Halls have had more than one size
        var interior = BrockGymSystem.Interior;
        Protect(BrockGymSystem.HasFrame ? BrockGymSystem.Frame : new Rectangle(interior.X - Shell, interior.Y - Shell, interior.Width + Shell * 2, interior.Height + Shell * 2 + 1), BrockGymSystem.SurfaceEntrance);

        // The sign used to stand a few tiles right of the shaft
        var entrance = BrockGymSystem.SurfaceEntrance;
        if (entrance == Point.Zero)
            return;
        for (var x = entrance.X + 1; x <= entrance.X + 7; x++)
        {
            for (var y = entrance.Y - 8; y <= entrance.Y + 6; y++)
            {
                if (!WorldGen.InWorld(x, y, 10) || !Main.tile[x, y].HasTile || Main.tile[x, y].TileType != TileID.Signs)
                    continue;
                var sign = Main.tile[x, y];
                ProtectedAreas.Add(new Rectangle(x - sign.TileFrameX % 36 / 18, y - sign.TileFrameY % 36 / 18, 2,
                    3));
                return;
            }
        }
    }

    /// <summary>
    ///     Set when a world from before the entrance was only a sign and a rope is loaded: its stone arch is taken
    ///     down once (see <see cref="RemoveOldArch" />).
    /// </summary>
    internal static bool NeedsArchRemoved { get; set; }

    /// <summary>
    ///     Takes down the stone arch (and its torches) older versions built over the rope at the surface, if it's
    ///     still exactly there, so the entrance is just the sign and the rope. Runs on the server or in singleplayer.
    /// </summary>
    internal static void RemoveOldArch()
    {
        var entrance = BrockGymSystem.SurfaceEntrance;
        if (!BrockGymSystem.Exists || entrance == Point.Zero)
            return;
        var (x0, surface) = (entrance.X, entrance.Y);
        if (!WorldGen.InWorld(x0, surface - 8, 20) || !WorldGen.InWorld(x0, surface, 20))
            return;

        bool Is(int x, int y, ushort type) => Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type;
        if (!Is(x0, surface - 7, TileID.GrayBrick) || !Is(x0, surface - 6, TileID.StoneSlab) ||
            !Is(x0 - 3, surface - 3, TileID.GrayBrick) || !Is(x0 + 3, surface - 3, TileID.GrayBrick))
            return;

        void Clear(int x, int y, ushort type)
        {
            if (Is(x, y, type))
                Main.tile[x, y].ClearTile();
        }

        for (var x = x0 - 3; x <= x0 + 3; x++)
        {
            Clear(x, surface - 6, TileID.StoneSlab);
            if (Math.Abs(x - x0) <= 2)
                Clear(x, surface - 7, TileID.GrayBrick);
        }

        foreach (var x in new[] { x0 - 3, x0 + 3 })
        {
            Clear(x, surface - 7, TileID.Torches);
            for (var y = surface - 5; y < surface; y++)
                Clear(x, y, TileID.GrayBrick);
        }

        // The rope went up into the arch: keep only the part sticking out of the ground
        for (var y = surface - 5; y < surface - 3; y++)
            Clear(x0, y, TileID.Rope);

        WorldGen.RangeFrame(x0 - 4, surface - 8, x0 + 4, surface + 1);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, x0 - 4, surface - 8, 9, 10);
        Pokerraria.Instance.Logger.Info($"Took down the old stone arch over Brock's Gym entrance at {entrance}.");
    }

    private static void TryStep(string name, Action step)
    {
        try
        {
            step();
        }
        catch (Exception e)
        {
            Pokerraria.Instance.Logger.Error($"Brock's Gym: building the {name} failed", e);
        }
    }

    /// <summary>
    ///     Carved cave walls, stone slab and palladium column pillars, and a slab band under the ceiling of the arena:
    ///     they're only seen by those who leave the mountain behind it out.
    /// </summary>
    private static void BuildWalls(int arenaLeft, int inRight, int ceilingY, int floorY, int middle)
    {
        var cave = WallByName("Cave8Unsafe", WallID.Stone);
        var dirt = WallByName("Cave6Unsafe", WallID.DirtUnsafe);
        var pillars = new[] { arenaLeft + 3, middle - 24, middle + 24, inRight - 3 };
        for (var x = arenaLeft; x <= inRight; x++)
        {
            for (var y = ceilingY; y < floorY; y++)
            {
                var tile = Main.tile[x, y];
                tile.WallType = WorldGen.genRand.NextBool(5) ? dirt : cave;
                tile.WallColor = NoPaint;

                var pillar = pillars.Select(p => Math.Abs(p - x)).Min();
                if (pillar == 0)
                    tile.WallType = WallID.StoneSlab;
                else if (pillar == 1)
                {
                    tile.WallType = WallID.PalladiumColumn;
                    tile.WallColor = PaintID.GrayPaint;
                }
                else if (y <= ceilingY + 2 || y == floorY - 9)
                    tile.WallType = WallID.StoneSlab;
            }
        }
    }

    /// <summary>
    ///     The mural of a Poké Ball and the Boulder Badge, drawn tile by tile with gemspark walls (turned off) and paint.
    /// </summary>
    private static void BuildMural(int left, int top)
    {
        const int w = 31;
        const int h = 15;
        var white = WallByName("DiamondGemsparkOff", WallID.MarbleBlock);
        var red = WallByName("RubyGemsparkOff", WallID.MarbleBlock);
        var amber = WallByName("AmberGemsparkOff", WallID.MarbleBlock);
        var marble = WallByName("MarbleBlock", WallID.MarbleBlock);

        for (var i = 0; i < w; i++)
        {
            for (var j = 0; j < h; j++)
            {
                var tile = Main.tile[left + i, top + j];
                ushort wall;
                byte paint = NoPaint;

                if (i == 0 || j == 0 || i == w - 1 || j == h - 1 || i == w / 2)
                    (wall, paint) = (WallID.StoneSlab, NoPaint); // Frame and the line between the halves
                else if (i < w / 2)
                    (wall, paint) = PokeBallPixel(i - 8, j - 7, white, red, marble);
                else
                    (wall, paint) = BadgePixel(i - 23, j - 7, white, amber);

                tile.WallType = wall;
                tile.WallColor = paint;
            }
        }
    }

    private static (ushort, byte) PokeBallPixel(int dx, int dy, ushort white, ushort red, ushort background)
    {
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist > 6.2)
            return (background, PaintID.GrayPaint);
        if (dist > 5.3 || Math.Abs(dy) == 0 || dist <= 2.2 && dist > 1.2)
            return (white, PaintID.BlackPaint); // Outline, middle band and the button's ring
        if (dist <= 1.2)
            return (white, NoPaint); // Button
        return dy < 0 ? (red, NoPaint) : (white, NoPaint);
    }

    private static (ushort, byte) BadgePixel(int dx, int dy, ushort white, ushort amber)
    {
        // An octagon, like the Boulder Badge
        var size = Math.Max(Math.Abs(dx), Math.Abs(dy)) + Math.Min(Math.Abs(dx), Math.Abs(dy)) / 2.0;
        if (Math.Abs(dx) > 6 || Math.Abs(dy) > 6 || size > 7.5)
            return (amber, NoPaint);
        if (Math.Abs(dx) == 6 || Math.Abs(dy) == 6 || size > 6.5)
            return (white, PaintID.BlackPaint);
        if (dx is -3 or -2 && dy is -3 or -2)
            return (white, NoPaint); // Shine
        return (white, PaintID.GrayPaint);
    }

    // The look of a door that goes with the stone around it
    private static int StoneDoor => ItemID.Search.TryGetId("StoneDoor", out var id) || ItemID.Search.TryGetId("GraniteDoor", out id) ? ContentSamples.ItemsByType[id].placeStyle : 0;

    private static void BuildDoors(int left, int right, int floorY)
    {
        foreach (var (x, outer) in new[] { (left + 1, left), (right - 1, right) })
        {
            for (var y = floorY - 3; y < floorY; y++)
            {
                Main.tile[x, y].ClearTile();
                Main.tile[outer, y].ClearTile();
            }

            // For doors, PlaceTile takes the bottom tile of the opening and builds the door upwards from it
            WorldGen.PlaceTile(x, floorY - 1, TileID.ClosedDoor, true, true, -1, StoneDoor);
        }
    }

    /// <summary>
    ///     A short brick tunnel out of the left door, then a shaft with a rope all the way up to the surface, where the
    ///     entrance is just the rope sticking out of the ground and a sign next to it.
    /// </summary>
    private static void BuildEntrance(int left, int floorY)
    {
        var shaftX = left - EntranceGap;

        // Tunnel (worlds with the dungeon have it instead)
        for (var x = shaftX - 1; x < left && !BrockGymSystem.HasDungeon; x++)
        {
            for (var y = floorY - 4; y <= floorY; y++)
            {
                var tile = Main.tile[x, y];
                tile.ClearEverything();
                if (y == floorY || y == floorY - 4)
                    PlaceBlock(x, y, TileID.GrayBrick);
                else
                    tile.WallType = WallID.StoneSlab;
            }
        }

        // Shaft up to the ground's surface. Looking up from the gym (not down from the sky) so a floating island
        // over it is never taken for the ground: the surface is the first solid tile with open sky above it (no blocks
        // and no background walls for a good stretch).
        var surface = -1;
        for (var y = floorY - 8; y > 50 && surface < 0; y--)
        {
            var tile = Main.tile[shaftX, y];
            if (!tile.HasTile || !Main.tileSolid[tile.TileType] || y > Main.worldSurface + 5)
                continue;
            var open = true;
            for (var k = 1; k <= 20 && open; k++)
            {
                var above = Main.tile[shaftX, y - k];
                open = !(above.HasTile && Main.tileSolid[above.TileType]) && above.WallType == WallID.None;
            }

            if (open)
                surface = y;
        }

        if (surface < 0)
        {
            // Nothing like open sky found: the old way, first ground from the top
            surface = floorY - 4;
            for (var y = 40; y < floorY - 4; y++)
            {
                var tile = Main.tile[shaftX, y];
                if (tile.HasTile && Main.tileSolid[tile.TileType] && y > Main.worldSurface * 0.35)
                {
                    surface = y;
                    break;
                }
            }
        }

        BuildShaft(shaftX, surface, floorY, true);

        // The sign inside the shrine, next to the rope (the temple places its own)
        if (!BrockGymSystem.HasDungeon && WorldGen.PlaceObject(shaftX + 3, surface - 1, TileID.Signs, true))
        {
            var sign = Sign.ReadSign(shaftX + 3, surface - 2, true);
            if (sign >= 0)
                Sign.TextSign(sign, Language.GetTextValue("Mods.Pokerraria.BrockGym.Sign"));
        }

        BrockGymSystem.SurfaceEntrance = new Point(shaftX, surface);
    }

    /// <summary>
    ///     What's over the rope at the surface, and the rope all the way down.
    /// </summary>
    /// <param name="fresh">Whether there was nothing there: the ground around can be changed too.</param>
    private static void BuildShaft(int shaftX, int surface, int floorY, bool fresh)
    {
        // With the caves it's a throat: rock, with a ring of bone every now and then. They have walls of their own
        var throat = BrockGymSystem.HasDepths;
        var end = throat ? BrockDungeon.Area(shaftX, floorY).Top : floorY;
        for (var y = surface + 1; y < end; y++)
        {
            var ring = throat && y > surface + 6 && (y - surface) % 11 < 2;
            for (var x = shaftX - 1; x <= shaftX + 1; x++)
            {
                var tile = Main.tile[x, y];
                tile.ClearTile();
                tile.LiquidAmount = 0;
                if (y > surface + 2)
                    tile.WallType = !throat ? WallID.GrayBrick : ring ? WallID.Bone : WallID.Stone;
            }

            if (!throat)
                continue;
            foreach (var x in (ReadOnlySpan<int>)[shaftX - ThroatHalf, shaftX + ThroatHalf])
            {
                var tile = Main.tile[x, y];
                if (ring)
                    PlaceBlock(x, y, TileID.BoneBlock);
                else if (y > surface + 2 && (!tile.HasTile || !Main.tileSolid[tile.TileType] || tile.TileType == TileID.BoneBlock))
                    PlaceBlock(x, y, TileID.Stone);
            }
        }

        WorldGen.RangeFrame(shaftX - 3, surface, shaftX + 3, end);

        // The skull over the rope (the small shrine of the first versions in worlds without the dungeon)
        var ropeTop = surface - RopeAbove;
        if (BrockGymSystem.HasDungeon)
            ropeTop = BrockDigSite.Build(shaftX, surface, fresh);
        else
            BuildShrine(shaftX, surface);

        // Ropes are set directly, top to bottom, so each one hangs from the one above. The top ones stick out of the
        // floor so they are easy to grab.
        for (var y = ropeTop; y < floorY; y++)
            BrockDungeon.Rope(shaftX, y);
    }

    private const int ThroatHalf = 2; // How far from the rope the sides of the throat are

    /// <summary>
    ///     A small stone shrine over the rope at the surface, after the concept picture: a stone slab floor on a mound of stone,
    ///     light pillars with dark trim around a dark stone back wall, a lintel with dark caps, a wide eave with its tips
    ///     turned up, and a pointed gable with dark window slits and a little spire. The rope goes down through the floor.
    /// </summary>
    private static void BuildShrine(int x0, int floor)
    {
        const int pillarHeight = 7;
        const int gable = 6; // Half width of the gable's base
        var lintel = floor - pillarHeight - 1;
        var eave = lintel - 1;
        var top = eave - gable - 4;
        var cave = WallByName("Cave8Unsafe", WallID.Stone);
        var slits = WallByName("ObsidianBrick", WallID.Stone);

        // Clear the space (trees are cut down whole)
        for (var x = x0 - ShrineHalf - 4; x <= x0 + ShrineHalf + 4; x++)
        {
            for (var y = top; y < floor; y++)
            {
                var tile = Main.tile[x, y];
                if (tile.HasTile && (tile.TileType == TileID.Trees || !Main.tileSolid[tile.TileType]))
                    WorldGen.KillTile(x, y, false, false, true);
                tile.ClearEverything();
            }
        }

        // Floor on a mound of stone, which also lines the top of the shaft
        for (var dx = -ShrineHalf - 2; dx <= ShrineHalf + 2; dx++)
        {
            var x = x0 + dx;
            // A hole 3 tiles wide over the shaft, so a player fits through it
            if (Math.Abs(dx) <= 1)
                Main.tile[x, floor].ClearTile();
            else if (Math.Abs(dx) <= ShrineHalf)
                PlaceBlock(x, floor, TileID.StoneSlab);
            var depth = Math.Abs(dx) <= 1 ? 0 : Math.Abs(dx) <= 3 ? 12 : 4 - Math.Abs(dx) / 4;
            for (var y = floor + (Math.Abs(dx) <= ShrineHalf ? 1 : 0); y <= floor + depth; y++)
                PlaceBlock(x, y, TileID.Stone);
        }

        for (var y = floor + 1; y <= floor + 12; y++)
        {
            for (var dx = -1; dx <= 1; dx++)
                Main.tile[x0 + dx, y].WallType = cave;
        }

        // Pillars (light, with dark trim on the inside) and the back wall
        for (var dx = -ShrineHalf; dx <= ShrineHalf; dx++)
        {
            for (var y = lintel; y < floor; y++)
            {
                var tile = Main.tile[x0 + dx, y];
                var edge = Math.Abs(dx);
                tile.WallType = edge >= ShrineHalf - 1 ? WallID.StoneSlab : edge == ShrineHalf - 2 ? WallID.GrayBrick : cave;
            }
        }

        // Lintel: dark caps over the pillars, light in between
        for (var dx = -ShrineHalf; dx <= ShrineHalf; dx++)
            PlaceBlock(x0 + dx, lintel, Math.Abs(dx) >= ShrineHalf - 2 ? TileID.GrayBrick : TileID.StoneSlab);

        // The eave: a wide light ledge with its tips turned up, and a dark band on it
        for (var dx = -ShrineHalf - 3; dx <= ShrineHalf + 3; dx++)
            PlaceBlock(x0 + dx, eave, TileID.StoneSlab);
        foreach (var side in new[] { -1, 1 })
        {
            PlaceBlock(x0 + side * (ShrineHalf + 3), eave - 1, TileID.StoneSlab);
            WorldGen.SlopeTile(x0 + side * (ShrineHalf + 3), eave - 1,
                (int)(side < 0 ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight));
        }

        for (var dx = -ShrineHalf - 1; dx <= ShrineHalf + 1; dx++)
            PlaceBlock(x0 + dx, eave - 1, TileID.GrayBrick);

        // The gable: light sloped edges, a light line inside them, dark brick with window slits
        for (var k = 0; k <= gable; k++)
        {
            var y = eave - 2 - k;
            var half = gable - k;
            for (var dx = -half; dx <= half; dx++)
            {
                if (Math.Abs(dx) == half)
                {
                    PlaceBlock(x0 + dx, y, TileID.StoneSlab);
                    if (half > 0)
                        WorldGen.SlopeTile(x0 + dx, y, (int)(dx < 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft));
                    continue;
                }

                var tile = Main.tile[x0 + dx, y];
                tile.WallType = Math.Abs(dx) == half - 1 ? WallID.StoneSlab
                    : dx % 2 == 0 && k is >= 1 and <= 3 ? slits : WallID.GrayBrick;
            }
        }

        // The spire
        PlaceBlock(x0, eave - 3 - gable, TileID.StoneSlab);
        PlaceBlock(x0, eave - 4 - gable, TileID.GrayBrick);

        // A torch on each pillar
        foreach (var side in new[] { -1, 1 })
            WorldGen.PlaceTile(x0 + side * (ShrineHalf - 1), floor - 4, TileID.Torches, true, false, -1, 0);

        ProtectedAreas.Add(new Rectangle(x0 - ShrineHalf - 3, top, ShrineHalf * 2 + 7, floor + 13 - top));
    }

    /// <summary>
    ///     Looks up a wall by its internal name, so a wall missing from this tModLoader version doesn't break the
    ///     build.
    /// </summary>
    private static ushort WallByName(string name, ushort fallback)
        => WallID.Search.TryGetId(name, out var id) ? (ushort)id : fallback;

    private static void PlaceBlock(int x, int y, ushort type)
    {
        var tile = Main.tile[x, y];
        tile.ClearTile();
        tile.HasTile = true;
        tile.TileType = type;
        tile.Slope = SlopeType.Solid;
        tile.IsHalfBlock = false;
    }
}

/// <summary>
///     Makes sure a wired boulder always drops: if Terraria didn't let it fall (the gym's blocks are protected), it is
///     turned into a falling boulder here, the tick after the wire was hit.
/// </summary>
public class BoulderTrapGlobalTile : GlobalTile
{
    internal static readonly List<Point> Hit = [];

    public override void HitWire(int i, int j, int type)
    {
        if (type == TileID.Boulder)
            Hit.Add(new Point(i, j));
    }
}

public class BoulderTrapSystem : ModSystem
{
    public override void PostUpdateWorld()
    {
        var hit = BoulderTrapGlobalTile.Hit;
        if (hit.Count == 0)
            return;
        foreach (var point in hit.ToArray())
        {
            var (i, j) = (point.X, point.Y);
            var tile = Main.tile[i, j];
            if (!tile.HasTile || tile.TileType != TileID.Boulder)
                continue;
            var x = i - tile.TileFrameX % 36 / 18;
            var y = j - tile.TileFrameY % 36 / 18;
            for (var dx = 0; dx < 2; dx++)
            {
                for (var dy = 0; dy < 2; dy++)
                {
                    var part = Main.tile[x + dx, y + dy];
                    if (part.TileType == TileID.Boulder)
                        part.ClearTile();
                }
            }

            WorldGen.RangeFrame(x - 1, y - 1, x + 3, y + 3);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendTileSquare(-1, x, y, 2, 2);
            Projectile.NewProjectile(new EntitySource_Wiring(x, y), new Vector2(x * 16 + 16, y * 16 + 16), Vector2.Zero,
                ProjectileID.Boulder, 50, 10f, Main.myPlayer);
        }

        hit.Clear();
    }
}
