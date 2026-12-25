using Pokerraria.Content.Depth;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.WorldGeneration;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.Tiles.Gym;

/// <summary>
///     The rock around the hall of Brock's Gym, with the skeleton of a giant that goes all the way around it. It's a single
///     picture (made by <c>tools/gym/draw_frame.py</c>): each block and wall shows the piece of it for the place it's in,
///     under the light of the world.
/// </summary>
internal static class GymPicture
{
    /// <summary>
    ///     How big it is, in tiles, and where the inside of the gym starts in it.
    /// </summary>
    public const int Wide = 109, Tall = 62, InsideX = 2, InsideY = 10;

    private static Asset<Texture2D> _picture, _glow;

    // For each of its tiles: the light it gives, its color on the map and whether it shines by itself
    private static Vector3[] _light;
    private static byte[] _kind;
    private static bool[] _shines;
    private static Color[] _slices = new Color[9];

    /// <summary>
    ///     The colors its tiles have on the map: rock, cut stone, bone, trimmings, crystals and what's behind.
    /// </summary>
    public static readonly Color[] OnTheMap = [new(74, 66, 84), new(104, 94, 112), new(214, 194, 158), new(150, 106, 92), new(150, 124, 226), new(52, 45, 60)];

    /// <summary>
    ///     Which of its tiles is in this place of the world, if any.
    /// </summary>
    private static bool Find(int i, int j, out int x, out int y)
    {
        var frame = BrockGymSystem.Frame;
        (x, y) = (i - frame.X, j - frame.Y);
        return x >= 0 && y >= 0 && x < frame.Width && y < frame.Height;
    }

    // Only when it's about to be seen, from the main thread
    private static void Ready()
    {
        if (_light != null)
            return;
        _picture = ModContent.Request<Texture2D>("Pokerraria/Assets/Gym/Frame", AssetRequestMode.ImmediateLoad);
        _glow = ModContent.Request<Texture2D>("Pokerraria/Assets/Gym/FrameGlow", AssetRequestMode.ImmediateLoad);
        var cells = ModContent.Request<Texture2D>("Pokerraria/Assets/Gym/FrameCells", AssetRequestMode.ImmediateLoad).Value;
        var pixels = new Color[Wide * Tall * 2];
        cells.GetData(pixels);
        var light = new Vector3[Wide * Tall];
        (_kind, _shines) = (new byte[Wide * Tall], new bool[Wide * Tall]);
        for (var i = 0; i < light.Length; i++)
        {
            light[i] = pixels[i].ToVector3();
            var more = pixels[i + light.Length];
            (_kind[i], _shines[i]) = (more.R, more.G > 0);
        }

        _light = light;
    }

    public static void Forget() => (_picture, _glow, _light, _kind, _shines) = (null, null, null, null, null);

    /// <summary>
    ///     Draws the piece for this place of the world.
    /// </summary>
    /// <returns>False when it isn't part of the picture.</returns>
    public static bool Draw(SpriteBatch batch, int i, int j)
    {
        if (!Find(i, j, out var x, out var y))
            return false;
        Ready();
        var at = new Vector2(i * 16 - (int)Main.screenPosition.X, j * 16 - (int)Main.screenPosition.Y) + (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));
        var light = Lighting.GetColor(i, j);
        Lighting.GetColor4Slice(i, j, ref _slices);
        if (Near(_slices[0], light) && Near(_slices[1], light) && Near(_slices[2], light) && Near(_slices[3], light))
            batch.Draw(_picture.Value, at, new Rectangle(x * 16, y * 16, 16, 16), light);
        else
        {
            // Four quarters, each in its own light, like Terraria's blocks
            for (var k = 0; k < 4; k++)
            {
                int dx = k % 2 * 8, dy = k / 2 * 8;
                batch.Draw(_picture.Value, at + new Vector2(dx, dy), new Rectangle(x * 16 + dx, y * 16 + dy, 8, 8), Color.Lerp(light, _slices[k], 0.5f) with { A = 255 });
            }
        }

        if (_shines[y * Wide + x])
            batch.Draw(_glow.Value, at, new Rectangle(x * 8, y * 8, 8, 8), Color.White with { A = 0 } * (0.55f + 0.45f * GymDepth.Fires), 0f, Vector2.Zero, 2f, SpriteEffects.None, 0f);
        return true;
    }

    private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 9;

    /// <summary>
    ///     The light a tile of it gives: the crystals', and a little on the bones. There's more of it once the fires of the
    ///     hall are lit.
    /// </summary>
    public static void Shine(int i, int j, ref float r, ref float g, ref float b)
    {
        if (_light is not { } all || !Find(i, j, out var x, out var y))
            return;
        var light = all[y * Wide + x] * (0.4f + 0.6f * GymDepth.Fires);
        (r, g, b) = (Math.Max(r, light.X), Math.Max(g, light.Y), Math.Max(b, light.Z));
    }

    public static ushort MapOption(int i, int j) => _kind is { } all && Find(i, j, out var x, out var y) ? all[y * Wide + x] : (ushort)0;
}

/// <summary>
///     A block of the rock around the hall (see <see cref="GymPicture" />).
/// </summary>
public class GymRock : ModTile
{
    // Only seen on one that isn't in its place
    public override string Texture => "Pokerraria/Assets/Gym/Rock";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileLighted[Type] = true;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        DustType = DustID.Stone;
        HitSound = SoundID.Tink;
        MineResist = 4f;
        MinPick = 100;
        foreach (var color in GymPicture.OnTheMap)
            AddMapEntry(color);
    }

    public override void Unload() => GymPicture.Forget();

    public override ushort GetMapOption(int i, int j) => GymPicture.MapOption(i, j);

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => GymPicture.Shine(i, j, ref r, ref g, ref b);

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => !GymPicture.Draw(spriteBatch, i, j);

    public override bool CanExplode(int i, int j) => false;
}

/// <summary>
///     The wall of the gallery and of the way out, part of the same picture.
/// </summary>
public class GymWall : ModWall
{
    public override string Texture => "Pokerraria/Assets/Gym/Rock";

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        DustType = DustID.Stone;
        foreach (var color in GymPicture.OnTheMap)
            AddMapEntry(color * 0.8f);
    }

    public override ushort GetMapOption(int i, int j) => GymPicture.MapOption(i, j);

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => GymPicture.Shine(i, j, ref r, ref g, ref b);

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        GymPicture.Draw(spriteBatch, i, j);
        return false;
    }

    public override bool CanExplode(int i, int j) => false;
}

/// <summary>
///     Where the wall of the challengers can be read: it's drawn on the wall behind, and this only takes the clicks. Each one
///     reads the next of its lines (<c>BrockGym.Mural.*</c>), which follow <c>docs/PLOT_TWIST.md</c>.
/// </summary>
public class GymMural : ModTile
{
    /// <summary>
    ///     Its size, and where it is in the picture, in tiles.
    /// </summary>
    public const int Wide = 4, Tall = 5, X = 7, Y = 44;

    private static int _line;

    public override string Texture => "Pokerraria/Assets/Gym/Rock";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        TileID.Sets.DisableSmartCursor[Type] = true;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        DustType = DustID.Stone;
        AddMapEntry(GymPicture.OnTheMap[1], this.GetLocalization("MapEntry"));
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => false;

    public override bool HasSmartInteract(int i, int j, Terraria.GameContent.ObjectInteractions.SmartInteractScanSettings settings) => true;

    public override void MouseOver(int i, int j)
    {
        var player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = -1;
        player.cursorItemIconText = Language.GetTextValue("Mods.Pokerraria.BrockGym.Mural.Name");
    }

    public override bool RightClick(int i, int j)
    {
        var gyms = Main.LocalPlayer.GetModPlayer<GymPlayer>();
        // Whoever reads it has a line of their own
        string[] lines = ["Title", gyms.HasWonHere(nameof(Brock)) ? "Won" : gyms.HasLostHere(nameof(Brock)) ? "Lost" : "Room", "Scratched", "Drawing"];
        var tile = Main.tile[i, j];
        var top = new Vector2(i - tile.TileFrameX / 18 + Wide / 2f, j - tile.TileFrameY / 18 + 0.6f) * 16f;
        Talk.Read(top, Language.GetTextValue("Mods.Pokerraria.BrockGym.Mural." + lines[_line], Main.LocalPlayer.name), new Color(206, 176, 160));
        _line = (_line + 1) % lines.Length;
        SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.5f, Pitch = -0.4f }, top);
        return true;
    }
}
