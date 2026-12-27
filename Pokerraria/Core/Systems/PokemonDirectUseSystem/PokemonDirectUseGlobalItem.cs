using Pokerraria.Content.Commands;
using Pokerraria.Content.Items;
using Terraria.Localization;

namespace Pokerraria.Core.Systems.PokemonDirectUseSystem;

public class PokemonDirectUseGlobalItem : GlobalItem
{
    public override bool AppliesToEntity(Item entity, bool lateInstantiation)
    {
        return entity.ModItem is IPokemonDirectUse;
    }

    public override void SetDefaults(Item item)
    {
        item.useTime = 30;
        item.useAnimation = 30;
        item.useStyle = ItemUseStyleID.HoldUp;
        item.consumable = true;
    }

    /// <summary>
    ///     The Pokémon an item used from the hand goes to: the active one, or for Revives (a fainted Pokémon can't be
    ///     out) the first fainted one in the party.
    /// </summary>
    private static PokemonData Target(Item item, Player player)
    {
        var modPlayer = player.Pokerraria();
        var active = modPlayer.GetActivePokemon();
        var directUseItem = (IPokemonDirectUse)item.ModItem;
        if (active != null && directUseItem.AffectedByPokemonDirectUse(active))
            return active;
        if (item.ModItem is BaseReviveItem)
            return modPlayer.Party.FirstOrDefault(p => p != null && directUseItem.AffectedByPokemonDirectUse(p));
        return null;
    }

    /// <summary>
    ///     Whether an item has to wait because of a battle, and says so. The battle knows nothing of what's used from the hand
    ///     or from the inventory: the HP a Potion gives like that is gone by the next hit. What can be used in one is in the Bag.
    /// </summary>
    internal static bool WaitsForBattle(Item item, Player player)
    {
        if (player.Pokerraria().BattleClient is not { BattleOngoing: true })
            return false;
        player.NewText(item.ModItem is RecoveryItem
            ? Language.GetTextValue("Mods.Pokerraria.Misc.UseBagInBattle", item.Name)
            : Language.GetTextValue("Mods.Pokerraria.Misc.NotInBattle"), TerramonCommand.ChatColorYellow);
        return true;
    }

    public override bool CanUseItem(Item item, Player player)
    {
        if (WaitsForBattle(item, player))
            return false;
        if (Target(item, player) != null)
            return true;

        var activePokemonData = player.Pokerraria().GetActivePokemon();
        if (item.ModItem is BaseReviveItem)
            player.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.NoFaintedPokemon"),
                TerramonCommand.ChatColorYellow);
        else if (activePokemonData == null)
            player.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.NoActivePokemon"),
                TerramonCommand.ChatColorYellow);
        else
            player.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.ItemNoEffect", activePokemonData.DisplayName),
                TerramonCommand.ChatColorYellow);
        return false;
    }

    public override bool? UseItem(Item item, Player player)
    {
        var directUseItem = (IPokemonDirectUse)item.ModItem;
        directUseItem.PokemonDirectUse(player, Target(item, player) ?? player.Pokerraria().GetActivePokemon());
        return true;
    }
}