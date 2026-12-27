using Pokerraria.Content.GUI.Common;
using Pokerraria.Helpers;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.Items;

/// <summary>
///     Gives PP back away from the Pokémon Center, a bed or the Nurse: something to take down into a dungeon. It goes to the
///     move that has been used the most (see <see cref="PokemonData.WornMove" />), so there's nothing else to choose.
/// </summary>
public sealed class Ether : RecoveryItem
{
    /// <summary>
    ///     How much PP it gives.
    /// </summary>
    public const int Amount = 10;

    protected override int BuyPrice => Item.buyPrice(silver: 50);

    protected override int UseRarity => ModContent.RarityType<EtherRarity>();

    // Drawn by tools/art/draw_ether.py
    public override string Texture => "Pokerraria/Assets/Items/Recovery/Ethers/Ether";

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Item.ResearchUnlockCount = 15;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 24;
        Item.height = 32;
    }

    public override bool AffectedByPokemonDirectUse(PokemonData data) => data.HP > 0 && data.MissingPP;

    public override int PokemonDirectUse(Player player, PokemonData data, int amount = 1)
    {
        if (player.whoAmI != Main.myPlayer)
        {
            SoundEngine.PlaySound(in SoundID.Item29, player.position);
            return 0;
        }

        // Each one goes to whatever move needs it the most by then
        var given = new int[4];
        var used = 0;
        for (; used < amount && data.WornMove is >= 0 and var slot; used++)
        {
            var before = data.Moves[slot].PP;
            data.SetMovePP(slot, before + Amount);
            given[slot] += data.Moves[slot].PP - before;
        }

        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.2f });
        for (var i = 0; i < given.Length; i++)
        {
            if (given[i] > 0)
                Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.EtherUse", data.DisplayName, given[i], MoveTooltip.Name(data.Moves[i].ID)));
        }

        if (player.Pokerraria().ActivePetProjectile is { } pet && pet.Data == data)
        {
            CombatText.NewText(pet.Projectile.getRect(), EtherRarity.Glow, $"+{given.Sum()} PP");
            for (var i = 0; i < 18; i++)
            {
                var way = Main.rand.NextVector2CircularEdge(1f, 1f);
                Dust.NewDustPerfect(pet.Projectile.Center + way * 14f, DustID.BlueFairy, way * 0.6f - Vector2.UnitY * 0.8f).noGravity = true;
            }
        }

        return used;
    }

    public override void AddRecipes()
    {
        // A fallen star is what gives the player's own mana back
        CreateRecipe(2)
            .AddIngredient(ItemID.FallenStar)
            .AddIngredient(ItemID.Blinkroot)
            .AddIngredient(ItemID.BottledWater, 2)
            .AddTile(TileID.Bottles)
            .Register();
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Insert(tooltips.FindIndex(t => t.Name == "Tooltip0"),
            new TooltipLine(Mod, "Ether", Language.GetTextValue("Mods.Pokerraria.CommonTooltips.Ether")));
    }
}

public class EtherRarity : ModRarity
{
    internal static readonly Color Glow = ColorUtils.FromHexRGB(0x6FD6EC);

    public override Color RarityColor => Glow;
}
