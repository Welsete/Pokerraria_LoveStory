using Pokerraria.Content.Depth;
using Pokerraria.Content.Tiles.Gym;
using Pokerraria.Content.WorldGeneration;

namespace Pokerraria.Content.Tiles.Center;

/// <summary>
///     The picture on the blocks of the Pokémon Center: the building, a piece of its street on each side and the ground of
///     Kanto that came along under it (made by <c>tools/center/draw_front.py</c>).
/// </summary>
internal static class CenterPicture
{
    public static readonly RockPicture Front = new("Center/Front", PokemonCenterBuilder.Width, PokemonCenterBuilder.Tall, 8, () => PokemonCenterSystem.Frame, CenterDepth.LitAt, 0.75f);

    /// <summary>
    ///     What's on the walls for those who play without the 3D scenery: a picture of it.
    /// </summary>
    public static readonly RockPicture Inside = new("Center/Inside", PokemonCenterBuilder.Width, PokemonCenterBuilder.Tall, 8, () => PokemonCenterSystem.Frame, CenterDepth.LitAt, 0.75f);

    /// <summary>
    ///     Its colors on the map: floor, walls, roof, the ground under it and what's around.
    /// </summary>
    public static readonly Color[] OnTheMap = [new(226, 212, 214), new(216, 134, 124), new(232, 92, 102), new(98, 68, 78), new(96, 150, 128), new(104, 98, 146)];

    public static void Forget()
    {
        Front.Forget();
        Inside.Forget();
    }
}

/// <summary>
///     A block of the Pokémon Center: it shows the piece of the picture for the place it's in.
/// </summary>
public class CenterBlock : ModTile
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
        foreach (var color in CenterPicture.OnTheMap)
            AddMapEntry(color);
    }

    public override void Unload() => CenterPicture.Forget();

    public override ushort GetMapOption(int i, int j) => CenterPicture.Front.MapOption(i, j) ?? 0;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => CenterPicture.Front.Shine(i, j, ref r, ref g, ref b);

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => !CenterPicture.Front.Draw(spriteBatch, i, j);

    public override bool CanExplode(int i, int j) => false;
}

/// <summary>
///     What's around the Center and can be walked through: its sign, the plants on the roof, the lamp, the bicycle...
/// </summary>
public class CenterThings : ModWall
{
    public override string Texture => "Pokerraria/Assets/Gym/Rock";

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        Main.wallLight[Type] = true; // They stand in the open: the sun goes through
        DustType = DustID.Stone;
        foreach (var color in CenterPicture.OnTheMap)
            AddMapEntry(color * 0.9f);
    }

    public override ushort GetMapOption(int i, int j) => CenterPicture.Front.MapOption(i, j) ?? 4;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => CenterPicture.Front.Shine(i, j, ref r, ref g, ref b);

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        CenterPicture.Front.Draw(spriteBatch, i, j);
        return false;
    }

    public override bool CanExplode(int i, int j) => false;
}

/// <summary>
///     The walls inside. What's seen on them is <see cref="CenterDepth" />, or a picture of it.
/// </summary>
public class CenterWall : ModWall
{
    public override string Texture => "Pokerraria/Assets/Gym/Rock";

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = true;
        DustType = DustID.Stone;
        AddMapEntry(CenterPicture.OnTheMap[5]);
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (!CenterDepth.Seen)
            CenterPicture.Inside.Draw(spriteBatch, i, j);
        return false;
    }

    public override bool CanExplode(int i, int j) => false;
}
