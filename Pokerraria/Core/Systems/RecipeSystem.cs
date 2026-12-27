namespace Pokerraria.Core.Systems;

public class RecipeSystem : ModSystem
{
    public override void AddRecipeGroups()
    {
        RecipeGroup.RegisterGroup($"{nameof(Pokerraria)}:SilverBar", new RecipeGroup(() => AnyOf(ItemID.SilverBar), [
            ItemID.SilverBar,
            ItemID.TungstenBar
        ]));

        RecipeGroup.RegisterGroup($"{nameof(Pokerraria)}:GoldBar", new RecipeGroup(() => AnyOf(ItemID.GoldBar), [
            ItemID.GoldBar,
            ItemID.PlatinumBar
        ]));
    }

    // "Any Gold Bar", said like the game does for its own groups
    private static string AnyOf(int item) => $"{Lang.misc[37].Value} {Lang.GetItemNameValue(item)}";
}
