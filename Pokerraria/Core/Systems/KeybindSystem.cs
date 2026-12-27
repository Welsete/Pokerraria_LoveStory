using Terraria.GameInput;
using Terraria.Localization;

namespace Pokerraria.Core.Systems;

public class KeybindSystem : ModSystem
{
    public static ModKeybind HubKeybind { get; private set; }
    public static ModKeybind OpenPokedexEntryKeybind { get; private set; }
    public static ModKeybind TogglePartyKeybind { get; private set; }
    public static ModKeybind TogglePokemonKeybind { get; private set; }
    public static ModKeybind NextPokemonKeybind { get; private set; }
    public static ModKeybind PrevPokemonKeybind { get; private set; }
    public static ModKeybind AdminPanelKeybind { get; private set; }
    public static ModKeybind BattleLogKeybind { get; private set; }
    public static ModKeybind SkipEvolutionKeybind { get; private set; }
    public static ModKeybind JournalKeybind { get; private set; }

    /// <summary>
    ///     Opens the summary screen of the party or PC Pokémon under the mouse.
    /// </summary>
    public static ModKeybind OpenSummaryKeybind { get; private set; }

    /// <summary>
    ///     The name of the key or button of one of the game's own controls ("Jump", "Inventory"...), short enough to be drawn
    ///     as a key.
    /// </summary>
    /// <param name="menu">With a controller, whether it's for something done in a menu: its buttons are others there.</param>
    public static string NameOf(string control, bool menu = false)
    {
        var mode = !PlayerInput.UsingGamepad ? InputMode.Keyboard : menu ? InputMode.XBoxGamepadUI : InputMode.XBoxGamepad;
        var keys = PlayerInput.CurrentProfile?.InputModes[mode].KeyStatus;
        var name = keys != null && keys.TryGetValue(control, out var bound) && bound.Count > 0 ? bound[0] : control;
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
            return name[1..];
        if (name.StartsWith("LeftThumbstick") || name.StartsWith("DPad"))
            return "L";
        if (name.StartsWith("RightThumbstick"))
            return "R";
        var known = "Mods.Pokerraria.BrockGym.Scenes.Keys." + name;
        return Language.Exists(known) ? Language.GetTextValue(known) : name.Length > 9 ? name[..9].ToUpperInvariant() : name.ToUpperInvariant();
    }

    public override void Load()
    {
        TogglePartyKeybind = KeybindLoader.RegisterKeybind(Mod, "ToggleParty", "F");
        HubKeybind = KeybindLoader.RegisterKeybind(Mod, "OpenPokedex", "P");
        OpenPokedexEntryKeybind = KeybindLoader.RegisterKeybind(Mod, "OpenPokedexEntry", "O");
        TogglePokemonKeybind = KeybindLoader.RegisterKeybind(Mod, "TogglePokemon", "OemQuotes");
        NextPokemonKeybind = KeybindLoader.RegisterKeybind(Mod, "NextPokemon", "OemCloseBrackets");
        PrevPokemonKeybind = KeybindLoader.RegisterKeybind(Mod, "PrevPokemon", "OemOpenBrackets");
        AdminPanelKeybind = KeybindLoader.RegisterKeybind(Mod, "AdminPanel", "F8");
        BattleLogKeybind = KeybindLoader.RegisterKeybind(Mod, "BattleLog", "L");
        OpenSummaryKeybind = KeybindLoader.RegisterKeybind(Mod, "OpenSummary", "I");
        SkipEvolutionKeybind = KeybindLoader.RegisterKeybind(Mod, "SkipEvolution", "B");
        JournalKeybind = KeybindLoader.RegisterKeybind(Mod, "Journal", "J");
    }

    public override void Unload()
    {
        TogglePartyKeybind = null;
        HubKeybind = null;
        
        TogglePokemonKeybind = null;
        NextPokemonKeybind = null;
        PrevPokemonKeybind = null;
        AdminPanelKeybind = null;
        BattleLogKeybind = null;
        OpenSummaryKeybind = null;
        SkipEvolutionKeybind = null;
        JournalKeybind = null;
    }
}
