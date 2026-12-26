using Pokerraria.Content.Depth;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.WorldGeneration;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.Tiles.Gym;

/// <summary>
///     A picture made of blocks: each block and wall shows the piece of it for the place it's in, under the light of the
///     world.
/// </summary>
/// <param name="name">Its files, in <c>Assets</c>.</param>
/// <param name="wide">How many tiles it has across...</param>
/// <param name="tall">...and down.</param>
/// <param name="cell">How many pixels of it each tile takes: 16, or 8 for one that's drawn twice as big.</param>
/// <param name="where">The place of the world it fills, or nothing.</param>
/// <param name="lit">How strong the light it gives by itself is, 0 to 1, at a tile.</param>
/// <param name="least">How much of that light is always there.</param>
internal sealed class RockPicture(string name, int wide, int tall, int cell, Func<Rectangle> where, Func<int, float> lit, float least = 0.4f)
{
    private Asset<Texture2D> _picture, _glow;

    // For each of its tiles: the light it gives, its color on the map and whether it shines by itself
    private Vector3[] _light;
    private byte[] _kind;
    private bool[] _shines;
    private static Color[] _slices = new Color[9];

    /// <summary>
    ///     Which of its tiles is in this place of the world, if any.
    /// </summary>
    public bool Find(int i, int j, out int x, out int y)
    {
        var frame = where();
        (x, y) = (i - frame.X, j - frame.Y);
        return x >= 0 && y >= 0 && x < frame.Width && y < frame.Height;
    }

    // Only when it's about to be seen, from the main thread
    private void Ready()
    {
        if (_light != null)
            return;
        _picture = ModContent.Request<Texture2D>("Pokerraria/Assets/" + name, AssetRequestMode.ImmediateLoad);
        _glow = ModContent.Request<Texture2D>($"Pokerraria/Assets/{name}Glow", AssetRequestMode.ImmediateLoad);
        var cells = ModContent.Request<Texture2D>($"Pokerraria/Assets/{name}Cells", AssetRequestMode.ImmediateLoad).Value;
        var pixels = new Color[wide * tall * 2];
        cells.GetData(pixels);
        var light = new Vector3[wide * tall];
        (_kind, _shines) = (new byte[wide * tall], new bool[wide * tall]);
        for (var i = 0; i < light.Length; i++)
        {
            light[i] = pixels[i].ToVector3();
            var more = pixels[i + light.Length];
            (_kind[i], _shines[i]) = (more.R, more.G > 0);
        }

        _light = light;
    }

    public void Forget() => (_picture, _glow, _light, _kind, _shines) = (null, null, null, null, null);

    /// <summary>
    ///     Draws the piece for this place of the world.
    /// </summary>
    /// <param name="off">How far from its place, in pixels, for one that shakes.</param>
    /// <param name="dim">How much of its color is seen: less for a gate that's open.</param>
    /// <returns>False when it isn't part of the picture.</returns>
    public bool Draw(SpriteBatch batch, int i, int j, Vector2 off = default, float dim = 1f)
    {
        if (!Find(i, j, out var x, out var y))
            return false;
        Ready();
        var at = new Vector2(i * 16 - (int)Main.screenPosition.X, j * 16 - (int)Main.screenPosition.Y) + (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange)) + off;
        var zoom = 16f / cell;
        var light = Lighting.GetColor(i, j);
        Lighting.GetColor4Slice(i, j, ref _slices);
        Color Tint(Color color) => dim >= 1f ? color : color * dim;
        if (Near(_slices[0], light) && Near(_slices[1], light) && Near(_slices[2], light) && Near(_slices[3], light))
            batch.Draw(_picture.Value, at, new Rectangle(x * cell, y * cell, cell, cell), Tint(light), 0f, Vector2.Zero, zoom, SpriteEffects.None, 0f);
        else
        {
            // Four quarters, each in its own light, like Terraria's blocks
            var half = cell / 2;
            for (var k = 0; k < 4; k++)
            {
                int dx = k % 2, dy = k / 2;
                batch.Draw(_picture.Value, at + new Vector2(dx * 8, dy * 8), new Rectangle(x * cell + dx * half, y * cell + dy * half, half, half), Tint(Color.Lerp(light, _slices[k], 0.5f) with { A = 255 }), 0f, Vector2.Zero, zoom, SpriteEffects.None, 0f);
            }
        }

        if (_shines[y * wide + x])
            batch.Draw(_glow.Value, at, new Rectangle(x * 8, y * 8, 8, 8), Color.White with { A = 0 } * (0.55f + 0.45f * lit(x)), 0f, Vector2.Zero, 2f, SpriteEffects.None, 0f);
        return true;
    }

    private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 9;

    /// <summary>
    ///     The light a tile of it gives: the crystals', and a little on the bones. There's more of it once the fires around
    ///     are lit.
    /// </summary>
    public bool Shine(int i, int j, ref float r, ref float g, ref float b)
    {
        if (_light is not { } all || !Find(i, j, out var x, out var y))
            return false;
        var light = all[y * wide + x] * MathHelper.Lerp(least, 1f, lit(x));
        (r, g, b) = (Math.Max(r, light.X), Math.Max(g, light.Y), Math.Max(b, light.Z));
        return true;
    }

    public ushort? MapOption(int i, int j) => _kind is { } all && Find(i, j, out var x, out var y) ? all[y * wide + x] : null;
}

/// <summary>
///     The rock of Brock's Gym: around the hall, with the skeleton of a giant that goes all the way around it (made by
///     <c>tools/gym/draw_frame.py</c>), of the caves before it, a graveyard of others like it
///     (<c>tools/gym/draw_depths.py</c>), and of the skull at the surface (<c>tools/gym/draw_jaw.py</c>).
/// </summary>
internal static class GymPicture
{
    /// <summary>
    ///     How big the hall's is, in tiles, and where the inside of the gym starts in it.
    /// </summary>
    public const int Wide = 109, Tall = 62, InsideX = 2, InsideY = 10;

    private static readonly RockPicture Hall = new("Gym/Frame", Wide, Tall, 16, () => BrockGymSystem.Frame, _ => GymDepth.Fires);
    private static readonly RockPicture Dais = new("Gym/Dais", BrockGymSystem.DaisWide, BrockGymSystem.DaisTall, 8, () => BrockGymSystem.Dais, _ => GymDepth.Fires);
    private static readonly RockPicture Caves = new("Gym/Depths", BrockDepths.Wide, BrockDepths.Tall, 8, () => BrockGymSystem.Depths, CaveDepth.LitAt);

    private static readonly RockPicture Jaw = new("Gym/Jaw", BrockDigSite.Wide, BrockDigSite.Tall, 8, () => BrockGymSystem.Jaw, _ => JawDepth.Day, 0.16f);

    /// <summary>
    ///     The colors its tiles have on the map: rock, cut stone, bone, trimmings, crystals and what's behind.
    /// </summary>
    public static readonly Color[] OnTheMap = [new(74, 66, 84), new(104, 94, 112), new(214, 194, 158), new(150, 106, 92), new(150, 124, 226), new(52, 45, 60)];

    public static void Forget()
    {
        Dais.Forget();
        Hall.Forget();
        Caves.Forget();
        Jaw.Forget();
    }

    public static bool Draw(SpriteBatch batch, int i, int j, Vector2 off = default, float dim = 1f) => Dais.Draw(batch, i, j, off, dim) || Hall.Draw(batch, i, j, off, dim) || Caves.Draw(batch, i, j, off, dim) || Jaw.Draw(batch, i, j, off, dim);

    public static void Shine(int i, int j, ref float r, ref float g, ref float b)
    {
        if (!Dais.Shine(i, j, ref r, ref g, ref b) && !Hall.Shine(i, j, ref r, ref g, ref b) && !Caves.Shine(i, j, ref r, ref g, ref b))
            Jaw.Shine(i, j, ref r, ref g, ref b);
    }

    public static ushort MapOption(int i, int j) => Dais.MapOption(i, j) ?? Hall.MapOption(i, j) ?? Caves.MapOption(i, j) ?? Jaw.MapOption(i, j) ?? 0;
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

    // The gate of the levers is made of it too, and lets whoever comes through once it's open
    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => !GymPicture.Draw(spriteBatch, i, j, BrockDepthsTraps.ShakeAt(i, j), Main.tile[i, j].IsActuated ? 0.34f : 1f);

    public override bool CanExplode(int i, int j) => false;
}

/// <summary>
///     Teeth of stone in the caves before the hall: they hurt like Terraria's spikes.
/// </summary>
public class GymTeeth : ModTile
{
    public override string Texture => "Pokerraria/Assets/Gym/Rock";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileLighted[Type] = true;
        TileID.Sets.TouchDamageImmediate[Type] = 44;
        TileID.Sets.TouchDamageBleeding[Type] = true;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        DustType = DustID.Bone;
        HitSound = SoundID.Tink;
        MinPick = 100;
        AddMapEntry(GymPicture.OnTheMap[2]);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => GymPicture.Shine(i, j, ref r, ref g, ref b);

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => !GymPicture.Draw(spriteBatch, i, j);

    public override bool IsTileDangerous(int i, int j, Player player) => true;

    public override bool CanExplode(int i, int j) => false;
}

/// <summary>
///     A rib lying across the abyss of those caves. It gives way soon after someone steps on it (see
///     <see cref="BrockDepthsTraps" />).
/// </summary>
public class LooseRib : ModTile
{
    public override string Texture => "Pokerraria/Assets/Gym/Rock";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileSolidTop[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileNoAttach[Type] = true;
        TileID.Sets.Platforms[Type] = true;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        DustType = DustID.Bone;
        HitSound = SoundID.DD2_SkeletonHurt;
        MinPick = 100;
        AddMapEntry(GymPicture.OnTheMap[2]);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => GymPicture.Shine(i, j, ref r, ref g, ref b);

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => !GymPicture.Draw(spriteBatch, i, j, BrockDepthsTraps.ShakeAt(i, j));

    // It hangs from nothing
    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak) => false;

    public override bool CanExplode(int i, int j) => false;
}

/// <summary>
///     The dart traps of those caves look like holes in the rock.
/// </summary>
public class HiddenDarts : GlobalTile
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch)
        => type != TileID.Traps || !BrockGymSystem.Depths.Contains(i, j) || !GymPicture.Draw(spriteBatch, i, j);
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
        Talk.Read(top, Language.GetTextValue("Mods.Pokerraria.BrockGym.Mural." + lines[_line], Main.LocalPlayer.name), new Color(206, 176, 160), _line + 1, lines.Length);
        _line = (_line + 1) % lines.Length;
        SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.5f, Pitch = -0.4f }, top);
        return true;
    }
}
