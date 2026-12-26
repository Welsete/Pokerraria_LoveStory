using Pokerraria.Content.GUI.TurnBased;
using Terraria.GameContent;
using Terraria.Graphics.Effects;

namespace Pokerraria.Core.Battling;

/// <summary>
///     The ground of a battle fought anywhere but in an arena: a flat court made of whatever the player stands on (see
///     <see cref="CourtPaint" />), always the same, however uneven the land is. The land itself stays behind it as the
///     scenery. Nothing in the world changes: it's only drawn, for the player who battles.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BattleCourt : ModSystem
{
    // It's gone this many ticks after the battle
    private const float FadeTime = 26f;

    private static Texture2D _picture;
    private static readonly Dictionary<int, CourtPaint.Blocks> Sheets = [];
    private static bool _up;
    private static float _shown;
    private static Vector2 _middle;
    private static int _plants;
    private static readonly List<(float X, int Style, bool Flip)> Growing = [];
    private static RenderTarget2D _water, _dry;

    /// <summary>
    ///     Whether it's there.
    /// </summary>
    public static bool Flat => _shown > 0.5f;

    /// <summary>
    ///     How far up from there it starts, and how far down it ends.
    /// </summary>
    public const float Far = (CourtPaint.FarRow - CourtPaint.FeetRow) * 2f, Near = (CourtPaint.NearRow - CourtPaint.FeetRow) * 2f;

    /// <summary>
    ///     How high the ground of it is, in the world.
    /// </summary>
    public static float Level => _middle.Y;

    public override void Load()
    {
        On_OverlayManager.Draw += HideWater;
        On_Main.DrawItems += HideItems;
    }

    public override void Unload()
    {
        Sheets.Clear();
        Main.QueueMainThreadAction(() =>
        {
            _picture?.Dispose();
            _dry?.Dispose();
            (_picture, _dry) = (null, null);
        });
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void ClearWorld() => (_up, _shown) = (false, 0f);

    /// <summary>
    ///     Makes it, all at once.
    /// </summary>
    /// <param name="middle">Between those who fight, on the ground.</param>
    /// <param name="ground">The tile the player stands on.</param>
    internal static void Raise(Vector2 middle, Point ground)
    {
        var (top, under, plants) = MaterialAt(ground);
        var seed = ground.X * 7 + ground.Y;
        _picture ??= new Texture2D(Main.instance.GraphicsDevice, CourtPaint.Width, CourtPaint.Height);
        _picture.SetData(CourtPaint.Bake(Blocks(top), Blocks(under), seed, 106));
        // On the grid of the world's own pixels
        _middle = new Vector2(MathF.Round(middle.X / 2f) * 2f, MathF.Round(middle.Y / 2f) * 2f);
        (_up, _shown) = (true, 1f);

        // What grows there stands behind the court, never right behind those who fight
        Growing.Clear();
        _plants = plants;
        if (plants <= 0)
            return;
        var styles = Math.Max(1, Math.Min(12, Picture(plants).Width / 18));
        for (var i = 0; i < 64; i++)
        {
            var x = (BattlePaint.Hash(seed + i * 3) * 2f - 1f) * CourtPaint.Width;
            if (MathF.Abs(x) < 30f || BattlePaint.Hash(seed + i * 5 + 1) < 0.3f)
                continue;
            Growing.Add((MathF.Round(x / 2f) * 2f, (int)(BattlePaint.Hash(seed + i * 7 + 2) * styles * 0.999f), i % 2 == 0));
        }
    }

    /// <summary>
    ///     Lets the land come back.
    /// </summary>
    internal static void Lower() => _up = false;

    public override void PostUpdateEverything()
    {
        if (!_up)
            _shown = Math.Max(0f, _shown - 1f / FadeTime);
    }

    #region What it's made of

    // The block under someone's feet, what's under that block, and what grows on it
    private static (int Top, int Under, int Plants) MaterialAt(Point ground)
    {
        int top = TileID.WoodBlock;
        for (var y = ground.Y; y < ground.Y + 5; y++)
        {
            if (!WorldGen.InWorld(ground.X, y, 2))
                break;
            var tile = Main.tile[ground.X, y];
            // Not furniture or platforms, but whatever they are on
            if (!tile.HasTile || !Main.tileSolid[tile.TileType] || Main.tileFrameImportant[tile.TileType])
                continue;
            top = tile.TileType;
            break;
        }

        return top switch
        {
            TileID.Grass or TileID.GolfGrass => (TileID.Grass, TileID.Dirt, TileID.Plants),
            TileID.HallowedGrass or TileID.GolfGrassHallowed => (TileID.HallowedGrass, TileID.Dirt, TileID.HallowedPlants),
            TileID.CorruptGrass => (top, TileID.Dirt, TileID.CorruptPlants),
            TileID.CrimsonGrass => (top, TileID.Dirt, TileID.CrimsonPlants),
            TileID.JungleGrass => (top, TileID.Mud, TileID.JunglePlants),
            TileID.CorruptJungleGrass => (top, TileID.Mud, TileID.CorruptPlants),
            TileID.CrimsonJungleGrass => (top, TileID.Mud, TileID.CrimsonPlants),
            TileID.MushroomGrass => (top, TileID.Mud, TileID.MushroomPlants),
            TileID.AshGrass => (top, TileID.Ash, TileID.AshPlants),
            _ => (top, top, 0)
        };
    }

    private static Texture2D Picture(int tile)
    {
        if (tile < TileID.Count && TextureAssets.Tile[tile].State != ReLogic.Content.AssetState.Loaded)
            return Main.Assets.Request<Texture2D>(TextureAssets.Tile[tile].Name, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        return TextureAssets.Tile[tile].Value;
    }

    private static CourtPaint.Blocks Blocks(int tile)
    {
        if (Sheets.TryGetValue(tile, out var known))
            return known;
        var picture = Picture(tile);
        var pixels = new Color[picture.Width * picture.Height];
        picture.GetData(pixels);
        return Sheets[tile] = new CourtPaint.Blocks(pixels, picture.Width, picture.Height);
    }

    #endregion

    #region Drawing

    /// <summary>
    ///     Draws it over the blocks of the world and under everything that moves (called by <see cref="BattleStage" />, with
    ///     the batch in the world's pixels).
    /// </summary>
    internal static void Draw(SpriteBatch batch)
    {
        if (_shown <= 0f || _picture is not { IsDisposed: false })
            return;
        // Not all at once, so it doesn't jump when it goes away
        var shown = MathHelper.SmoothStep(0f, 1f, _shown);

        // The land goes to the background
        if (!Main.drawToScreen)
        {
            var self = Main.instance;
            batch.Draw(self.wallTarget, Main.sceneWallPos, Color.Black * (0.24f * shown));
            batch.Draw(self.tile2Target, Main.sceneTile2Pos, Color.Black * (0.26f * shown));
            batch.Draw(self.tileTarget, Main.sceneTilePos, Color.Black * (0.4f * shown));
        }

        var night = BattleStage.Night;
        var light = Color.Lerp(new Color(255, 252, 246), new Color(222, 230, 255), night);
        const int width = CourtPaint.Width * 2, height = CourtPaint.Height * 2;
        var left = _middle.X - width / 2f;
        var top = _middle.Y - CourtPaint.FeetRow * 2;

        if (_plants > 0)
        {
            var plants = Picture(_plants);
            var back = top + CourtPaint.FarRow * 2 + 2f;
            foreach (var (x, style, flip) in Growing)
            {
                var away = x / 300f;
                var tone = Color.Lerp(light, CourtPaint.Deep, 0.28f + 0.5f * (1f - MathF.Exp(-away * away)));
                batch.Draw(plants, new Vector2(_middle.X + x - 8f, back - 20f), new Rectangle(style * 18, 0, 16, 20), tone * shown, 0f, Vector2.Zero, 1f, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }

        // Wider than any usual screen; mirrored to both sides just in case
        for (var side = -1; side <= 1; side++)
            batch.Draw(_picture, new Vector2(left + side * width, top), null, light * shown, 0f, Vector2.Zero, 2f, side == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)left - width, (int)top + height, width * 3, 1200), new Rectangle(0, 0, 1, 1), CourtPaint.Deep * shown);
    }

    // The water in front of everything is the last thing drawn, with nothing to stop it: for that moment it's an empty picture
    private static void HideWater(On_OverlayManager.orig_Draw orig, OverlayManager self, SpriteBatch batch, RenderLayers layer, bool begin)
    {
        orig(self, batch, layer, begin);
        if (self != Overlays.Scene)
            return;
        if (layer == RenderLayers.Entities && Flat && !Main.drawToScreen && _water == null)
        {
            _dry ??= new RenderTarget2D(Main.instance.GraphicsDevice, 1, 1);
            _water = Main.waterTarget;
            Main.waterTarget = _dry;
        }
        else if (layer == RenderLayers.ForegroundWater && _water != null)
        {
            Main.waterTarget = _water;
            _water = null;
        }
    }

    // What lies on the real ground would be floating
    private static void HideItems(On_Main.orig_DrawItems orig, Main self)
    {
        if (!Flat)
            orig(self);
    }

    #endregion
}

/// <summary>
///     Those who have nothing to do with a battle aren't seen on its court.
/// </summary>
public sealed class BattleCourtNPC : GlobalNPC
{
    private static bool Outsider(NPC npc) => !Main.dedServ && BattleCourt.Flat && !BattleGround.Fights(npc);

    public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => !Outsider(npc);

    public override bool? DrawHealthBar(NPC npc, byte hbPosition, ref float scale, ref Vector2 position) => Outsider(npc) ? false : null;

    public override void PostAI(NPC npc)
    {
        if (!Main.dedServ)
            BattleGround.Hold(npc);
    }
}
