using Microsoft.Xna.Framework.Input;
using Pokerraria.Content.GUI.Common;
using Pokerraria.Content.GUI.Dex;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core.Loaders;
using Pokerraria.Core.Loaders.UILoading;
using Pokerraria.Core.Systems;
using Pokerraria.Helpers;
using Pokerraria.ID;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.States;
using Terraria.Localization;
using Terraria.UI;
using Terraria.UI.Gamepad;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;
using S = Pokerraria.Content.GUI.TurnBased.BattleScreenPaint;

namespace Pokerraria.Content.GUI;

/// <summary>
///     The Pokédex: a window of night sky with the list of Pokémon at the left and, at the right, the page of the one that
///     was picked or the sky with a star for each one. It draws everything itself (see <see cref="DexPaint" />), in real
///     screen pixels, and remembers where each thing was drawn to know what the mouse is over.
/// </summary>
public class HubUI : SmartUIState
{
    // What can be pointed at or clicked. Each group has room for the ones after its first
    private const int Nothing = 0, Mode = 1, Filter = 10, PageBack = 14, PageOn = 15, Close = 16, Medal = 17, Obtained = 18, Seen = 19,
        Section = 20, Kin = 40, Means = 45, Ability = 50, Scene = 60, PoseBack = 61, PoseOn = 62, ScrollBar = 63, Covered = 64, Rarity = 65,
        Spot = 70, Slot = 100, TypePick = 200, MoveRow = 220, Star = 300, Ids = 1500;

    private const int MostHeight = 396;
    private const int ListX = 12, ListY = 54, PageX = 290, PageY = 32;

    private static readonly PokemonType[] FilterTypes = Enum.GetValues<PokemonType>()
        .Where(type => type is not (PokemonType.None or PokemonType.Stellar)).ToArray();

    // The filters, kept while the game is open: a type (only of Pokémon already seen), what was obtained or seen, and the
    // order
    private static int _typeFilter = -1; // Index in FilterTypes, -1 for every type
    private static int _statusFilter; // 0 every Pokémon, 1 obtained, 2 only seen, 3 not seen yet
    private static bool _sortByName;

    private static bool _playerInventoryOpen;

    private readonly record struct Area(int Id, Rectangle Where);

    private readonly List<Area> _areas = [];
    private readonly float[] _hover = new float[Ids];
    private int _over;
    private string _tip;
    private bool _wasLeft, _wasRight, _wasZ, _wasX, _dragging;
    private float _shown;

    // The list: every Pokémon, the ones that pass the filters, the first one shown, how many rows there's room for and one
    // it has to turn to
    private List<ushort> _all;
    private List<ushort> _ids = [];
    private int _first, _rows = 6, _turned;
    private ushort _follow;
    private bool _tray;
    private float _trayShown;

    // The page of a Pokémon, null for the sky
    private DexEntry _entry;
    private int _section, _opened, _spot, _arrived, _pose, _scroll, _scrollRoom;
    private float _look;

    static HubUI()
    {
        // Don't run this on the server
        if (Main.dedServ) return;

        // Prevents the player from closing the inventory while the hub UI is active, instead closing the hub UI itself
        On_Player.ToggleInv += static (orig, self) =>
        {
            if (Active)
            {
                SetActive(false);
                return;
            }

            orig(self);
        };

        // Mimic bestiary behaviour (this should not run if the hub UI is active)
        On_Player.LookForTileInteractions += static (orig, self) =>
        {
            if (Active) return;
            orig(self);
        };
    }

    public static bool WorldDexMode { get; private set; }
    public static bool ShinyActive { get; private set; }
    public static bool ShiftKeyIgnore { get; set; }
    public static bool Active { get; private set; }

    public override bool Visible => false; // Vanilla will update/draw this state through IngameFancyUI

    private static PokedexService Pokedex => WorldDexMode ? TerramonWorld.GetWorldDex() : TerramonPlayer.LocalPlayer?.GetPokedex(ShinyActive);

    private int PerPage => _rows * DexPaint.Columns;

    public override int InsertionIndex(List<GameInterfaceLayer> layers)
    {
        return layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
    }

    public override void Unload()
    {
        DexPictures.Forget();
        DexEntry.Forget();
        DexPaint.Marks = null;
    }

    // Opening and closing ---------------------------------------------------------------------------------------------

    public static void SetActive(bool active, bool customSound = true)
    {
        if (Active == active) return;
        Active = active;
        var hubState = UILoader.GetUIState<HubUI>();
        hubState.Arrive();
        if (active)
        {
            UILinkPointNavigator.ChangePoint(TerramonPointID.PokedexMin);
            _playerInventoryOpen = Main.playerInventory;
            IngameFancyUI.OpenUIState(hubState);
        }
        else
        {
            IngameFancyUIClose();
            Main.playerInventory = _playerInventoryOpen;
            UILinkPointNavigator.ChangePoint(InventoryParty.InPCMode ? TerramonPointID.PC0 : GamepadPointID.Inventory0);
        }

        if (customSound)
            SoundEngine.PlaySound(active ? TerramonSoundID.DexOpen : TerramonSoundID.DexClose);
        else
            SoundEngine.PlaySound(in SoundID.MenuTick);
    }

    public static void ToggleActive()
    {
        SetActive(!Active);
    }

    public static void OpenToPokemon(ushort pokemon, bool isShiny = false)
    {
        if (Active || !TerramonPlayer.LocalPlayer.GetPokedex(isShiny).Entries.ContainsKey(pokemon)) return;

        WorldDexMode = false;
        ShiftKeyIgnore = true;
        ShinyActive = isShiny;
        SetActive(true, false);
        var hubState = UILoader.GetUIState<HubUI>();
        hubState.Open(pokemon, true);
        hubState._follow = pokemon;
    }

    // As it was never touched: nothing picked, and nothing half pressed
    private void Arrive()
    {
        _entry = null;
        _tray = _dragging = false;
        _trayShown = _shown = 0f;
        _over = Nothing;
        _wasLeft = _wasRight = true;
        _wasZ = _wasX = true;
        _areas.Clear();
        Array.Clear(_hover);
        if (Active)
            ApplyFilters(true);
    }

    /// <summary>
    ///     Something was seen or obtained while it's open. Its places in the list are always drawn as they are, so only the
    ///     page may have more to say.
    /// </summary>
    /// <param name="pokemon">Which one, or 0 for all of them.</param>
    public void RefreshPokedex(ushort pokemon = 0, bool closeOverview = false)
    {
        if (closeOverview)
            _entry = null;
        if (_entry != null && (pokemon == 0 || pokemon == _entry.Id) && StateOf(_entry.Id) is var status && status != _entry.Status)
            Open(status == PokedexEntryStatus.Undiscovered ? (ushort)0 : _entry.Id, false);
    }

    public void ResetPokedex()
    {
        // The world is being left: closed, and back to the first page of the player's own for the next time
        Active = false;
        WorldDexMode = false;
        ShinyActive = false;
        _first = 0;
        Arrive();
    }

    /// <summary>
    ///     The same as <see cref="IngameFancyUI.Close" /> but does not play the <see cref="SoundID.MenuClose" /> sound.
    /// </summary>
    private static void IngameFancyUIClose()
    {
        Main.inFancyUI = false;
        //SoundEngine.PlaySound(SoundID.MenuClose); // Commented out to prevent the sound from playing
        var flag = !Main.gameMenu;
        var flag2 = Main.InGameUI.CurrentState is not UIVirtualKeyboard;
        var flag3 = false;
        var keyboardContext = UIVirtualKeyboard.KeyboardContext;
        if ((uint)(keyboardContext - 2) <= 1u)
            flag3 = true;

        if (flag && !(flag2 || flag3))
            flag = false;

        if (flag)
            Main.playerInventory = true;

        if (!Main.gameMenu && Main.InGameUI.CurrentState is UIEmotesMenu)
            Main.playerInventory = false;

        Main.LocalPlayer.releaseInventory = false;
        Main.InGameUI.SetState(null);
        UILinkPointNavigator.Shortcuts.FANCYUI_SPECIAL_INSTRUCTIONS = 0;
    }

    // The list --------------------------------------------------------------------------------------------------------

    private static PokedexEntryStatus StateOf(ushort id) => Pokedex?.Entries.GetValueOrDefault(id)?.Status ?? PokedexEntryStatus.Undiscovered;

    /// <summary>
    ///     Leaves only the Pokémon that pass the filters, in the chosen order. The type of a Pokémon not seen yet stays a
    ///     secret, so a type only shows the ones already seen.
    /// </summary>
    private void ApplyFilters(bool stay = false)
    {
        _all ??= Pokerraria.DatabaseV2.Pokemon.Keys!.Where(id => id <= Pokerraria.HighestPokemonID).Order().ToList();
        var ids = _all.Where(id =>
        {
            var status = StateOf(id);
            var passes = _statusFilter switch
            {
                1 => status == PokedexEntryStatus.Registered,
                2 => status == PokedexEntryStatus.Seen,
                3 => status == PokedexEntryStatus.Undiscovered,
                _ => true
            };
            return passes && (_typeFilter < 0 || (status != PokedexEntryStatus.Undiscovered && Pokerraria.DatabaseV2.GetPokemon(id)?.Types.Contains(FilterTypes[_typeFilter]) == true));
        });
        if (_sortByName)
            ids = ids.OrderBy(id => DatabaseV2.GetLocalizedPokemonNameDirect(Pokerraria.DatabaseV2.GetPokemon(id)));
        _ids = ids.ToList();
        _first = stay ? Math.Clamp(_first, 0, Math.Max(0, (_ids.Count - 1) / PerPage * PerPage)) : 0;
        _turned = 0;
    }

    private void Turn(int direction)
    {
        var to = _first + direction * PerPage;
        if (to < 0 || to >= _ids.Count)
        {
            SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
            return;
        }

        _first = to;
        _turned = 0;
        SoundEngine.PlaySound(in TerramonSoundID.DexPageUp);
    }

    // Shows the page of a Pokémon that was at least seen, or the sky for 0
    private void Open(ushort id, bool cry)
    {
        _entry = null;
        _opened = _arrived = _pose = _spot = _scroll = 0;
        var status = id == 0 ? PokedexEntryStatus.Undiscovered : StateOf(id);
        if (status == PokedexEntryStatus.Undiscovered)
            return;
        _entry = DexEntry.Of(id, status, ShinyActive);
        _pose = Math.Max(0, _entry.Poses.IndexOf(PokemonAnimState.Idle));
        if (!cry || !_entry.Known)
            return;
        var voice = Pokerraria.DatabaseV2.GetPokemon(id).GetCry();
        SoundEngine.PlaySound(in voice);
    }

    // The mouse and the keys -------------------------------------------------------------------------------------------

    public override void SafeUpdate(GameTime gameTime)
    {
        // Recalculate inventory slots even if it is not visible
        var inventoryParty = UILoader.GetUIState<InventoryParty>();
        if (inventoryParty is { Visible: false }) inventoryParty.Recalculate();
        if (!Active)
            return;

        Recalculate(); // The size of the screen may have changed
        _shown = Step(_shown, 1f, 1f / 14f);
        _trayShown = Step(_trayShown, _tray ? 1f : 0f, 1f / 8f);
        _turned++;
        _opened++;
        _arrived++;

        var mouse = BattleLook.Mouse;
        var at = new Point((int)mouse.X, (int)mouse.Y);
        _look += (MathHelper.Clamp(mouse.X / Math.Max(1, BattleLook.Width) * 2f - 1f, -1f, 1f) - _look) * 0.08f;
        var over = _areas.FindLast(area => area.Where.Contains(at)).Id;
        if (over != _over && Ticks(over))
            SoundEngine.PlaySound(in SoundID.MenuTick);
        _over = over;
        for (var i = 1; i < Ids; i++)
            _hover[i] = i == over ? _hover[i] + (1f - _hover[i]) * 0.35f : _hover[i] < 0.02f ? 0f : _hover[i] * 0.72f;

        bool left = Main.mouseLeft && Main.hasFocus, right = Main.mouseRight && Main.hasFocus;
        _dragging &= left;
        if (left && !_wasLeft)
            Click(over, false);
        else if (right && !_wasRight)
            Click(over, true);
        (_wasLeft, _wasRight) = (left, right);

        bool z = Main.keyState.IsKeyDown(Keys.Z), x = Main.keyState.IsKeyDown(Keys.X);
        if (z && !_wasZ)
            Turn(-1);
        else if (x && !_wasX)
            Turn(1);
        (_wasZ, _wasX) = (z, x);
        if (!Main.keyState.IsKeyDown(Keys.LeftShift) && !Main.keyState.IsKeyDown(Keys.RightShift))
            ShiftKeyIgnore = false;

        UpdateController();
    }

    private static float Step(float value, float target, float step) => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    // What makes a sound as the mouse gets to it
    private bool Ticks(int id) => id switch
    {
        Nothing or Covered or Scene or ScrollBar => false,
        >= Star => StateAt(id - Star) != PokedexEntryStatus.Undiscovered,
        >= Section and < Section + 3 => Unlocked(id - Section),
        _ => true
    };

    private PokedexEntryStatus StateAt(int star) => star < _all.Count ? StateOf(_all[star]) : PokedexEntryStatus.Undiscovered;

    // The page of a Pokémon that was only seen has just its first section
    private bool Unlocked(int section) => section == 0 || _entry is { Known: true };

    private void Click(int id, bool right)
    {
        // Anywhere else closes the tray of types
        if (_tray && id is not (>= TypePick and < MoveRow) and not Covered and not Filter)
        {
            _tray = false;
            return;
        }

        var back = right ? -1 : 1;
        switch (id)
        {
            case >= Mode and < Mode + 3 when !right:
                ChangeMode(id - Mode);
                break;
            case Filter:
                SoundEngine.PlaySound(in SoundID.MenuTick);
                if (right)
                    ChangeFilter(() => _typeFilter = -1);
                else
                    _tray = !_tray;
                break;
            case Filter + 1:
                ChangeFilter(() => _statusFilter = (_statusFilter + 4 + back) % 4);
                break;
            case Filter + 2:
                ChangeFilter(() => _sortByName = !_sortByName);
                break;
            case PageBack or PageOn:
                Turn(id == PageOn ? 1 : -1);
                break;
            case Close when !right:
                SetActive(false);
                break;
            case Medal when !right && _entry != null:
                SoundEngine.PlaySound(in SoundID.MenuTick);
                Open(0, false);
                break;
            case >= Section and < Section + 3 when !right:
                if (!Unlocked(id - Section))
                {
                    SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
                    break;
                }

                (_section, _opened, _scroll) = (id - Section, 0, 0);
                SoundEngine.PlaySound(in SoundID.MenuTick);
                break;
            case >= Spot and < Slot when _spot != id - Spot:
                (_spot, _arrived) = (id - Spot, 0);
                SoundEngine.PlaySound(in SoundID.MenuTick);
                break;
            case >= Kin and < Means when _entry != null && id - Kin < _entry.Family.Count && _entry.Family[id - Kin].Id != _entry.Id:
                Pick(_entry.Family[id - Kin].Id);
                break;
            case Scene or PoseOn or PoseBack when _entry is { Poses.Count: > 1 }:
                _pose = (_pose + _entry.Poses.Count + (id == PoseBack ? -1 : back)) % _entry.Poses.Count;
                SoundEngine.PlaySound(in SoundID.MenuTick);
                break;
            case ScrollBar when !right:
                _dragging = true;
                break;
            case >= Slot and < TypePick when !right && _first + id - Slot < _ids.Count:
                Pick(_ids[_first + id - Slot]);
                break;
            case >= TypePick and < MoveRow when !right:
                _tray = false;
                ChangeFilter(() => _typeFilter = id - TypePick - 1);
                break;
            case >= Star when !right && id - Star < _all.Count:
                Pick(_all[id - Star]);
                break;
        }
    }

    // The one that's open closes
    private void Pick(ushort id)
    {
        if (StateOf(id) == PokedexEntryStatus.Undiscovered)
            return;
        SoundEngine.PlaySound(in SoundID.MenuTick);
        Open(_entry?.Id == id ? (ushort)0 : id, true);
        _follow = id;
    }

    private void ChangeFilter(Action change)
    {
        SoundEngine.PlaySound(in SoundID.MenuTick);
        change();
        ApplyFilters();
    }

    // The player's own, their shiny ones or the world's
    private void ChangeMode(int mode)
    {
        if (mode == (WorldDexMode ? 2 : ShinyActive ? 1 : 0))
            return;
        SoundEngine.PlaySound(mode == 1 ? SoundID.MaxMana : SoundID.MenuTick);
        (WorldDexMode, ShinyActive) = (mode == 2, mode == 1);
        _entry = null;
        ApplyFilters(true);
    }

    public override void SafeScrollWheel(UIScrollWheelEvent evt)
    {
        if (!Active || evt.ScrollWheelValue == 0)
            return;
        var up = evt.ScrollWheelValue > 0 ? -1 : 1;
        var left = (BattleLook.Width - DexPaint.Width * BattleLook.Scale) / 2;
        if (BattleLook.Mouse.X < left + PageX * BattleLook.Scale)
        {
            if (_first + up * PerPage >= 0 && _first + up * PerPage < _ids.Count)
                Turn(up);
        }
        else if (_section == 2)
            _scroll = Math.Clamp(_scroll + up * 2, 0, _scrollRoom);
    }

    private void UpdateController()
    {
        // Change page using gamepad shoulder buttons
        if (UILinkPointNavigator.CurrentPage is TerramonPageID.HackySwitchPageLeft or TerramonPageID.HackySwitchPageRight)
        {
            Turn(UILinkPointNavigator.CurrentPage == TerramonPageID.HackySwitchPageRight ? 1 : -1);
            UILinkPointNavigator.ChangePoint(TerramonPointID.PokedexMin);
        }

        foreach (var (id, where) in _areas)
        {
            var point = id switch
            {
                >= Mode and < Mode + 3 => TerramonPointID.HubTab0 + id - Mode,
                >= Filter and < Filter + 3 => TerramonPointID.PokedexFilter0 + id - Filter,
                >= Section and < Section + 3 => TerramonPointID.PokedexSection0 + id - Section,
                PageBack => TerramonPointID.PokedexLeft,
                PageOn => TerramonPointID.PokedexRight,
                >= Slot and < TypePick => TerramonPointID.PokedexMin + id - Slot,
                _ => -1
            };
            if (point >= 0 && UILinkPointNavigator.Points.TryGetValue(point, out var link))
                link.Position = where.Center.ToVector2();
        }

        UILinkManager.LinkPokedexSlots(Math.Min(PerPage, _ids.Count - _first), DexPaint.Columns, _entry != null);
        // Its page was closed with the controller still on it
        if (_entry == null && UILinkPointNavigator.CurrentPoint is >= TerramonPointID.PokedexSection0 and < TerramonPointID.PokedexSection0 + 3)
            UILinkPointNavigator.ChangePoint(TerramonPointID.PokedexMin);
    }

    // Drawing ---------------------------------------------------------------------------------------------------------

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (!Active || Pokedex == null)
            return;
        DexPaint.Marks ??= ModContent.Request<Texture2D>("Pokerraria/Assets/GUI/Dex/Marks", AssetRequestMode.ImmediateLoad).Value;
        BattleLook.Paint(spriteBatch, Paint);
    }

    // Something that can be pointed at, from the top left of a canvas. Returns how lit it is
    private float Touch(int id, Canvas c, int x, int y, int w, int h)
    {
        _areas.Add(new Area(id, new Rectangle(c.X + x * c.S, c.Y + y * c.S, w * c.S, h * c.S)));
        return _hover[id];
    }

    private static string Text(string key, params object[] args) => DexEntry.Text(key, args);

    private void Paint(SpriteBatch batch)
    {
        float time = BattleLook.Time, shown = P.OutCubic(_shown);
        var s = BattleLook.Scale;
        int wide = BattleLook.Width / s, tall = BattleLook.Height / s;
        _areas.Clear();
        _tip = null;

        // The night falls over the world behind it
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, BattleLook.Width, BattleLook.Height), new Rectangle(0, 0, 1, 1), new Color(7, 7, 22) * (0.62f * shown));

        // Under the player's hearts and mana, if they'd be in the way
        var end = (BattleLook.Width + DexPaint.Width * s) / 2;
        var bars = Math.Max(24, end > BattleLook.Width - 320f * Main.UIScale ? (int)(90f * Main.UIScale / s) : 0);
        var height = Math.Min(MostHeight, tall - bars - 8);
        var top = Math.Max(bars, (tall - height) / 2 + 8);
        var c = new Canvas(batch, (BattleLook.Width - DexPaint.Width * s) / 2, (top + (int)((1f - shown) * 14f)) * s, s, shown);

        var pokedex = Pokedex;
        int obtained = pokedex.RegisteredCount, seen = obtained + pokedex.SeenCount;
        var filled = Math.Clamp(obtained / (float)Pokerraria.HighestPokemonID, 0f, 1f);

        PaintModes(c, time, false);
        DexPaint.Window(c, DexPaint.Width, height, time, filled);
        PaintModes(c, time, true);
        PaintHeader(c, obtained, seen, filled, time);
        PaintFilters(c);
        PaintList(c, height, time);

        var page = c.At(PageX, PageY);
        if (_entry != null)
            PaintEntry(page, DexPaint.PageWidth, height - PageY - 12, time);
        else
            PaintSky(page, DexPaint.PageWidth, height - PageY - 12, filled, time);

        if (_trayShown > 0f)
        {
            BattleLook.Flush(batch);
            PaintTray(c.At(ListX, ListY - 2 - (int)((1f - P.OutCubic(_trayShown)) * 8f)).Faded(_trayShown), time);
        }

        if (_tip == null || _shown < 1f)
            return;
        BattleLook.Flush(batch);
        var mouse = BattleLook.Mouse;
        DexPaint.Tip(new Canvas(batch, 0, 0, s), wide, tall, new Point((int)mouse.X / s, (int)mouse.Y / s), _tip, 210, time);
    }

    private void PaintModes(Canvas c, float time, bool open)
    {
        var mode = WorldDexMode ? 2 : ShinyActive ? 1 : 0;
        var x = 32;
        for (var i = 0; i < 3; i++)
        {
            var text = Text(i switch { 0 => "ModeMine", 1 => "ModeShiny", _ => "ModeWorld" });
            var w = DexPaint.TabWidth(text, c.S);
            if (i == mode == open)
                DexPaint.Tab(c.At(x, 0), w, text, i switch { 0 => null, 1 => DexPaint.Mark.Sparkle, _ => DexPaint.Mark.Globe }, open, Touch(Mode + i, c, x, -18, w, 18), time);
            x += w + 3;
        }
    }

    private void PaintHeader(Canvas c, int obtained, int seen, float filled, float time)
    {
        // The seal of the mod, stuck on the corner. It goes back to the sky
        var seal = ModContent.Request<Texture2D>("Pokerraria/icon_small").Value;
        var lit = _entry != null ? Touch(Medal, c, -8, -14, 32, 32) : 0f;
        c.Sprite(seal, seal.Bounds, -7, -12 - (int)MathF.Round(lit * 2f), Color.White);
        if (_over == Medal)
            _tip = Text("SkyBack");

        var title = BattleOpeningPaint.Title;
        var size = 22f * Math.Max(1f, MathF.Round(c.S * 0.5f));
        title.Draw(c.Batch, Language.GetTextValue("Mods.Pokerraria.Keybinds.OpenPokedex.DisplayName"), new Vector2(c.X + 29 * c.S, c.Y + 18 * c.S - size / 2f), size, P.Cream * c.Opacity, P.Ink * c.Opacity);

        const int y = 9;
        Touch(Obtained, c, PageX - 2, y - 1, 44, 17);
        DexPaint.DrawMark(c, DexPaint.Mark.Ball, PageX, y + 1 - (int)MathF.Round(_hover[Obtained] * 2f));
        S.Write(c, obtained.ToString(), PageX + 17, y + 4, 6.6f, P.Mix(P.Cream, P.Gold, _hover[Obtained]), 0f, 26);
        Touch(Seen, c, PageX + 44, y - 1, 46, 17);
        DexPaint.DrawMark(c, DexPaint.Mark.Eye, PageX + 46, y + 1 - (int)MathF.Round(_hover[Seen] * 2f));
        S.Write(c, seen.ToString(), PageX + 63, y + 4, 6.6f, P.Mix(P.Cream, P.Gold, _hover[Seen]), 0f, 26);
        if (_over == Obtained)
            _tip = Text("Obtained");
        else if (_over == Seen)
            _tip = Text("Seen");

        var percent = Percent(filled);
        S.Write(c, percent, PageX + 260, y + 4.4f, 6f, filled >= 1f ? P.GoldLight : P.MintLight, 1f);
        var room = 260 - 96 - (int)(S.Text.Width(percent, 6f * c.S) / c.S) - 8;
        DexPaint.Progress(c.At(PageX + 96, y + 4), room, filled, time);

        var close = Touch(Close, c, PageX + DexPaint.PageWidth - 28, y - 1, 28, 18);
        var plate = DexPaint.Plate(c.At(PageX + DexPaint.PageWidth - 28, y - 1), 28, 17, close);
        P.DrawIcon(plate, P.Icon.Back, 4, -2);
        if (_over == Close)
            _tip = Language.GetTextValue("UI.Back");
    }

    private static string Percent(float filled) => filled >= 1f ? "100%" : $"{Math.Min(99.9f, filled * 100f):0.#}%";

    private void PaintFilters(Canvas c)
    {
        const int y = PageY, h = 17;
        var all = Text("FilterAll");
        var type = _typeFilter < 0 ? PokemonType.None : FilterTypes[_typeFilter];
        Chip(Filter, 0, 98, Text("Type"), _typeFilter < 0 ? all : DexEntry.TypeName(type), _typeFilter < 0 ? P.Cream : type.GetColor(), DexPaint.Mark.Funnel, _typeFilter < 0 ? -1 : ParticipantPanel.EmblemOf(type), _tray);
        Chip(Filter + 1, 101, 92, Text("FilterShow"), Text($"FilterStatus{_statusFilter}"), _statusFilter == 0 ? P.Cream : P.Gold, _statusFilter == 1 ? DexPaint.Mark.Ball : DexPaint.Mark.Eye, -1, false);
        Chip(Filter + 2, 196, DexPaint.ListWidth - 196, null, Text(_sortByName ? "SortName" : "SortNumber"), P.Cream, DexPaint.Mark.Order, -1, false);

        void Chip(int id, int x, int w, string label, string value, Color tone, DexPaint.Mark mark, int emblem, bool open)
            => DexPaint.Chip(c.At(ListX + x, y), w, h, label, value, tone, mark, emblem, Touch(id, c, ListX + x, y, w, h), open);
    }

    private void PaintList(Canvas c, int height, float time)
    {
        // As many rows as there's room for, spread over it
        var room = height - ListY - 32;
        var rows = Math.Max(1, (room + DexPaint.Gap) / (DexPaint.SlotHeight + DexPaint.Gap));
        if (rows != _rows)
        {
            _rows = rows;
            _first = _first / PerPage * PerPage;
        }

        if (_follow != 0 && _ids.IndexOf(_follow) is var place and >= 0 && place / PerPage * PerPage is var from && from != _first)
            (_first, _turned) = (from, 0);
        _follow = 0;

        var step = rows > 1 ? Math.Min(DexPaint.SlotHeight + 8, (room - DexPaint.SlotHeight) / (rows - 1)) : 0;
        var hidden = (Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift)) && !ShiftKeyIgnore;
        PokedexEntryStatus? glowing = _over == Obtained ? PokedexEntryStatus.Registered : _over == Seen ? PokedexEntryStatus.Seen : null;

        // The one under the mouse last, so its glow is over the others
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < PerPage && _first + i < _ids.Count; i++)
            {
                if (_over == Slot + i != (pass == 1))
                    continue;
                int x = ListX + i % DexPaint.Columns * (DexPaint.SlotWidth + DexPaint.Gap), y = ListY + i / DexPaint.Columns * step;
                var id = _ids[_first + i];
                var look = LookOf(id, c.S);
                look.Number = hidden ? null : id.ToString();
                look.Hover = Touch(Slot + i, c, x, y, DexPaint.SlotWidth, DexPaint.SlotHeight);
                look.Shown = MathHelper.Clamp((_turned - i % DexPaint.Columns * 1.4f - i / DexPaint.Columns * 1.8f) / 9f, 0f, 1f);
                look.Glow = StateOf(id) == glowing ? 1f : 0f;
                look.Picked = _entry?.Id == id;
                DexPaint.Slot(c.At(x, y), look, time);
                if (_over == Slot + i)
                    _tip = TipOf(id, false);
            }
        }

        if (_ids.Count == 0)
            S.Message(c, ListX + 20, ListY, DexPaint.ListWidth - 40, 90, Text("NoneFound"), int.MaxValue, 6.4f, new Color(170, 178, 224), null);

        var bottom = height - 28;
        bool first = _first == 0, last = _first + PerPage >= _ids.Count;
        DexPaint.Arrow(c.At(ListX, bottom), 34, 17, false, Touch(PageBack, c, ListX, bottom, 34, 17), first, time);
        DexPaint.Arrow(c.At(ListX + DexPaint.ListWidth - 34, bottom), 34, 17, true, Touch(PageOn, c, ListX + DexPaint.ListWidth - 34, bottom, 34, 17), last, time);
        if (_over is PageBack or PageOn)
            _tip = Text("PageKeys");
        var filtered = _typeFilter >= 0 || _statusFilter != 0 || _sortByName;
        var to = Math.Min(_first + PerPage, _ids.Count);
        var range = _ids.Count == 0 ? string.Empty
            : filtered ? Text("ShowingFiltered", _first + 1, to, _ids.Count)
            : Text("ShowingRange", _ids[_first], _ids[to - 1], Pokerraria.LoadedPokemonCount);
        S.Write(c, range, ListX + DexPaint.ListWidth / 2f, bottom + 6f, 5.4f, new Color(196, 204, 242), 0.5f, DexPaint.ListWidth - 80);
    }

    // A Pokémon as it's in the list, without what changes as it's pointed at
    private static DexPaint.SlotLook LookOf(ushort id, int s)
    {
        var state = StateOf(id);
        var known = state != PokedexEntryStatus.Undiscovered;
        return new DexPaint.SlotLook
        {
            State = (int)state,
            Color = known ? Pokerraria.DatabaseV2.GetPokemon(id).Types[0].GetColor() : P.Lilac,
            Picture = known ? DexPictures.Of(id, ShinyActive, s) : default,
            Shown = 1f,
            Seed = id
        };
    }

    // Its name (and its number, unless it's already there) and, in the world's, who it was that found it
    private static string TipOf(ushort id, bool number)
    {
        var entry = Pokedex.Entries.GetValueOrDefault(id);
        var name = entry == null || entry.Status == PokedexEntryStatus.Undiscovered ? "???" : Pokerraria.DatabaseV2.GetLocalizedPokemonNameDirect(id);
        if (number)
            name = $"{Text("NumberPrefix")} {id}  {name}";
        if (string.IsNullOrEmpty(entry?.LastUpdatedBy) || entry.Status == PokedexEntryStatus.Undiscovered)
            return name;
        return name + "\n" + Text(entry.Status == PokedexEntryStatus.Registered ? "ObtainedBy" : "SeenBy", entry.LastUpdatedBy).Trim();
    }

    private void PaintTray(Canvas c, float time)
    {
        const int columns = 4, w = 61, h = 14, pad = 8;
        const int rows = 5, tall = pad * 2 + rows * (h + 3) - 3;
        DexPaint.Tray(c, DexPaint.ListWidth, tall, time);
        if (_tray)
            _areas.Add(new Area(Covered, new Rectangle(c.X, c.Y, DexPaint.ListWidth * c.S, tall * c.S)));
        for (var i = 0; i <= FilterTypes.Length; i++)
        {
            int x = pad + i % columns * (w + 2) + 1, y = pad + i / columns * (h + 3);
            var hover = _tray ? Touch(TypePick + i, c, x, y, w, h) : 0f;
            var on = _typeFilter == i - 1;
            if (i == 0)
            {
                DexPaint.Word(c.At(x, y), Text("FilterAll"), P.Cream, on, hover, w);
                continue;
            }

            var type = FilterTypes[i - 1];
            DexPaint.Type(c.At(x, y), w, h, DexEntry.TypeName(type), ParticipantPanel.EmblemOf(type), type.GetColor(), hover, on);
        }
    }

    // The sky ---------------------------------------------------------------------------------------------------------

    private readonly List<DexPaint.StarLook> _stars = [];

    private void PaintSky(Canvas c, int w, int h, float filled, float time)
    {
        var name = Main.LocalPlayer.name;
        DexPaint.Heading(c.At(0, 5), w, WorldDexMode ? Text("SkyWorld") : Text(ShinyActive ? "SkyShiny" : "SkyMine", name), 8f, P.Cream);

        const int top = 20, below = 22;
        var sky = c.At(0, top);
        var tall = h - top - below;
        PokedexEntryStatus? glowing = _over == Obtained ? PokedexEntryStatus.Registered : _over == Seen ? PokedexEntryStatus.Seen : null;
        _stars.Clear();
        for (var i = 0; i < _all.Count; i++)
        {
            var id = _all[i];
            var state = StateOf(id);
            var schema = Pokerraria.DatabaseV2.GetPokemon(id);
            var at = DexPaint.PlaceOf(i, _all.Count, w - 6, tall - 6);
            _stars.Add(new DexPaint.StarLook
            {
                State = (int)state,
                Color = state == PokedexEntryStatus.Registered ? schema.Types[0].GetColor() : P.Lilac,
                Tied = i + 1 < _all.Count && state == PokedexEntryStatus.Registered && schema.Evolution?.ID == _all[i + 1] && StateOf(_all[i + 1]) == PokedexEntryStatus.Registered,
                Hover = Math.Max(Touch(Star + i, sky, at.X - 1, at.Y - 1, 9, 9), state == glowing ? 0.9f : 0f)
            });
            if (_over == Star + i)
                _tip = TipOf(id, true);
        }

        DexPaint.Sky(sky, w, tall, _stars, filled, Percent(filled), WorldDexMode ? P.Mint : ShinyActive ? P.Lilac : P.Gold, time);
        S.Write(c, Text(filled >= 1f ? "SkyFull" : "SkyHint"), w / 2f, h - 14f, 5.6f, new Color(196, 204, 242), 0.5f, w - 8);
    }

    // The page of a Pokémon -------------------------------------------------------------------------------------------

    private void PaintEntry(Canvas c, int w, int h, float time)
    {
        // The place gets what's left over from the longest section
        var scene = Math.Clamp(h - 49 - 158, 74, 126);
        PaintScene(c, w, scene, time);

        var name = _entry.Name;
        name.Shown = MathHelper.Clamp((_opened + 4) / 12f, 0f, 1f);
        if (_section > 0 || _opened > 30)
            name.Shown = 1f;
        DexPaint.Name(c.At(5, scene - 10), w - 10, name, time);

        const int tab = 17;
        var y = scene + DexPaint.NameHeight - 5;
        var one = (w - 6) / 3;
        for (var i = 0; i < 3; i++)
        {
            var locked = !Unlocked(i);
            var hover = Touch(Section + i, c, i * (one + 3), y, one, tab);
            DexPaint.Tab(c.At(i * (one + 3), y), one, tab, Text(i switch { 0 => "SectionAbout", 1 => "SectionStats", _ => "SectionMoves" }), Showing == i, locked, hover, time);
        }

        y += tab + 5;
        var room = h - y;
        switch (Showing)
        {
            case 0:
                PaintAbout(c.At(0, y), w, room, time);
                break;
            case 1:
                PaintStats(c.At(0, y), w, room, time);
                break;
            case 2:
                PaintMoves(c.At(0, y), w, room);
                break;
        }
    }

    // The section that's open, unless this Pokémon doesn't have it yet
    private int Showing => Unlocked(_section) ? _section : 0;

    private void PaintScene(Canvas c, int w, int h, float time)
    {
        Touch(Scene, c, 0, 0, w, h);
        var small = h < 100;
        var place = _spot < _entry.Spots.Count ? _entry.Spots[_spot].Picture : _entry.Behind;
        var state = _entry.Poses.Count > 0 ? _entry.Poses[_pose % _entry.Poses.Count] : PokemonAnimState.Idle;
        DexPaint.Scene(c, w, h, DexPlaces.Of(place), _look, MathHelper.Clamp(_arrived / 16f, 0f, 1f), time, (inside, iw, ih) =>
        {
            var set = PokemonAnimations.Get(Pokerraria.DatabaseV2.GetPokemonName(_entry.Id));
            var tone = _entry.Known ? Color.White : new Color(150, 158, 214);
            Texture2D sheet;
            Rectangle source;
            Vector2 origin;
            var floating = 0;
            if (set != null)
            {
                if (!PokemonAnimations.TryGetMoment(set, state, _opened, false, _entry.Shiny, out sheet, out source, out origin))
                    return;
                floating = set.Float;
            }
            else
            {
                if (!PokemonAnimations.TryGetSheetFrame(_entry.Id, _entry.Shiny, out sheet, out source))
                    return;
                origin = new Vector2(source.Width / 2f, source.Height);
            }

            // As big as it can be in whole pixels, up to twice the size of the place's
            var tall = Math.Min(origin.Y, Idle(set) ?? origin.Y);
            var texel = Math.Clamp((int)((ih - DexPaint.Floor - 4) * inside.S / Math.Max(1f, tall)), 1, inside.S * 2);
            if (set == null)
                texel = Math.Max(1, texel / 2);
            DexPaint.Actor(inside, iw, ih, sheet, source, origin, texel, iw / 2f, ih - DexPaint.Floor + 1, tone, floating > 0);
        });

        DexPaint.Tag(c.At(7, 6), _entry.Number, 5.6f, P.GoldLight);
        if (_entry.Rarity is { } rarity)
        {
            var tone = DexEntry.RarityColor(rarity);
            Touch(Rarity, c, 7, 22, DexPaint.Tag(c.At(7, 22), _entry.RarityName, 5.4f, P.Mix(tone, Color.White, 0.35f), 0f, DexPaint.Mark.Gem, tone), 14);
            if (_over == Rarity)
                _tip = $"{_entry.RarityName}\n{_entry.RarityHint}";

            // The hardest ones to find shine now and then
            var shine = (time * 0.45f + _entry.Id * 0.37f) % 1f * 6f;
            if (rarity >= WildRarity.VeryRare && shine < 1f)
                P.Star(c, 12, 20, P.Additive(Color.White, MathF.Sin(shine * MathF.PI)), true);
        }

        var found = Pokedex.Entries.GetValueOrDefault(_entry.Id);
        if (WorldDexMode)
        {
            if (!string.IsNullOrEmpty(found?.LastUpdatedBy))
                DexPaint.Tag(c.At(w - 7, 6), found.LastUpdatedBy, 5.2f, P.MintLight, 1f);
        }
        else if (_entry.Known && found is { CaughtCount: > 0 })
        {
            // The ball gets better with how many were caught
            var ball = found.CaughtCount switch { >= 12 => DexPaint.Mark.MasterBall, >= 9 => DexPaint.Mark.UltraBall, >= 6 => DexPaint.Mark.GreatBall, _ => DexPaint.Mark.Ball };
            DexPaint.Tag(c.At(w - 7, 6), found.CaughtCount.ToString(), 5.6f, P.Cream, 1f, ball);
        }

        // Which of its animations it's at. In a small window it'd be over the Pokémon, so only as it's pointed at
        if (_entry.Poses.Count < 2 || (small && _over is not (Scene or PoseBack or PoseOn)))
            return;
        const int wide = 92, tall = 14;
        var x = (w - wide) / 2;
        float back = Touch(PoseBack, c, x, 5, wide / 2, tall + 2), on = Touch(PoseOn, c, x + wide / 2, 5, wide / 2, tall + 2);
        var tag = c.At(x, 6);
        P.Box(tag, wide, tall, P.Ink * 0.78f, 2);
        P.Box(tag.At(1, 1), wide - 2, tall - 2, P.NightLow * 0.75f, 1);
        S.Write(tag, Text($"AnimStates.{state}"), wide / 2f, 4.6f, 5.2f, P.Cream, 0.5f, wide - 34);
        DexPaint.DrawMark(tag, DexPaint.Mark.Arrow, 2 - (int)MathF.Round(back), 0, P.Mix(new Color(170, 176, 214), Color.White, back));
        DexPaint.DrawMark(tag, DexPaint.Mark.Arrow, wide - 15 + (int)MathF.Round(on), 0, P.Mix(new Color(170, 176, 214), Color.White, on), true);
    }

    // How tall it is standing, so it doesn't change size from one animation to another
    private static float? Idle(PokemonAnimations.AnimSet set)
    {
        if (set == null || !set.Anims.TryGetValue(PokemonAnimState.Idle, out var anim))
            return null;
        if (set.Standing > 0f || !anim.Texture.IsLoaded)
            return set.Standing > 0f ? set.Standing : null;
        var pixels = new Color[anim.FrameWidth * anim.FrameHeight];
        anim.Texture.Value.GetData(0, new Rectangle(0, 0, anim.FrameWidth, anim.FrameHeight), pixels, 0, pixels.Length);
        var first = Array.FindIndex(pixels, pixel => pixel.A > 0);
        return set.Standing = Math.Max(1f, anim.FrameHeight / 2f + (anim.Ground ?? set.Ground) - Math.Max(0, first) / anim.FrameWidth);
    }

    private void PaintAbout(Canvas c, int w, int h, float time)
    {
        const float size = 5.6f, small = 5.2f;
        const int line = 11, step = 10;

        // What each part takes, to share what's left between them
        var story = S.Wrap(_entry.Story, (w - 26) * c.S, size * c.S).Count * line + 11;
        var known = _entry.Known;
        var lead = (int)(S.Text.Width(Text("Habitat"), 5f * c.S) / c.S) + 20;
        var spots = _entry.Spots;
        var rows = Math.Min(1, spots.Count);
        var x = lead;
        foreach (var spot in spots)
        {
            var word = DexPaint.WordWidth(Text($"Biomes.{spot.Name}"), c.S, spot.Hour != WildHour.Always);
            if (x + word > w && x > lead)
                (x, rows) = (lead, rows + 1);
            x += word + 3;
        }

        var side = rows > 0 ? lead + 13 : lead + 1;
        var when = S.Wrap(_entry.When, (w - side) * c.S, small * c.S);
        int family = known ? DexPaint.SlotHeight + 13 : 0, blocks = known ? 3 : 2;

        // With little room everything gets closer, and what's said about when goes beside the last of the places. In the
        // smallest windows, the family loses its names
        var tight = h - story - rows * 16 - when.Count * step - family < blocks * 2;
        var beside = tight && rows > 0 && x + 17 + S.Text.Width(_entry.When, small * c.S) / c.S <= w;
        var chip = tight ? 14 : 16;
        story -= tight ? 4 : 0;
        var home = rows * chip + (beside ? 0 : when.Count * step) + (rows == 0 ? 6 : 0);
        var named = h - story - home - family > -6;
        var gap = Math.Clamp((h - story - home - family) / blocks, tight ? 1 : 2, 20);

        DexPaint.Card(c, w, story);
        S.Message(c, 13, 0, w - 26, story, _entry.Story, int.MaxValue, size, known ? new Color(226, 230, 252) : new Color(178, 186, 228), null);
        var y = story + gap;

        DexPaint.Caption(c.At(0, y + 4), lead - 8, Text("Habitat"));
        x = lead;
        for (var i = 0; i < spots.Count; i++)
        {
            var text = Text($"Biomes.{spots[i].Name}");
            var mark = MarkOf(spots[i].Hour);
            var word = DexPaint.WordWidth(text, c.S, mark != null);
            if (x + word > w && x > lead)
                (x, y) = (lead, y + chip);
            DexPaint.Word(c.At(x, y), text, P.Mint, _spot == i, Touch(Spot + i, c, x, y, word, 13), word, mark);
            x += word + 3;
        }

        // When, next to the sun or the moon that the places where it matters also have
        var soft = new Color(190, 198, 236);
        if (beside)
            side = x + 17;
        y += beside || rows == 0 ? 4 : chip + 1;
        if (rows > 0)
            DexPaint.DrawMark(c, MarkOf(_entry.Hour) ?? DexPaint.Mark.Clock, side - 14, y - 4, _entry.Hour == WildHour.Always ? soft : null);
        foreach (var (start, length) in when)
        {
            S.Write(c, _entry.When.Substring(start, length), side, y, small, soft);
            y += step;
        }

        y += gap;
        if (!known)
            return;
        var kin = _entry.Family;
        DexPaint.Caption(c.At(0, y + 2), lead + 14, Text("Evolution"));
        if (kin.Count == 1)
        {
            S.Message(c, lead + 24, y - 4, w - lead - 30, 18, Text("NoEvolution"), int.MaxValue, 5.4f, new Color(178, 186, 228), null);
            return;
        }

        // Several that come from the same one are side by side, each with its item
        const int way = 40;
        var cell = kin.Count > 3 ? 60 : 64;
        var all = kin.Count * cell + kin.Skip(1).Count(one => !one.Beside) * way;
        x = Math.Max(0, (w - all) / 2 + (all + 2 * lead < w ? lead / 2 : 0));
        if (x < lead + 12 && all + lead + 12 <= w)
            x = lead + 12;
        y += all + lead > w ? 10 : 0;
        for (var i = 0; i < kin.Count; i++)
        {
            var state = StateOf(kin[i].Id);
            var seen = state != PokedexEntryStatus.Undiscovered;
            var item = kin[i].Item > 0 ? DexPictures.OfItem(kin[i].Item, c.S) : default;
            var several = kin[i].Beside || (i + 1 < kin.Count && kin[i + 1].Beside);
            if (i > 0 && !kin[i].Beside)
            {
                DexPaint.Step(c.At(x, y + 12), way, several || kin[i].Item > 0 ? null : Text("LevelShort", kin[i].Level), several ? default : item, seen, time);
                if (!several && kin[i].Item > 0)
                    Touch(Means + i, c, x, y, way, 28);
                if (_over == Means + i)
                    _tip = Lang.GetItemNameValue(kin[i].Item);
                x += way;
            }

            var look = LookOf(kin[i].Id, c.S);
            look.Picked = kin[i].Id == _entry.Id;
            look.Hover = Touch(Kin + i, c, x + (cell - DexPaint.SlotWidth) / 2, y, DexPaint.SlotWidth, DexPaint.SlotHeight);
            DexPaint.Kin(c.At(x, y), cell, DexPaint.SlotHeight, !named ? null : seen ? Pokerraria.DatabaseV2.GetLocalizedPokemonNameDirect(kin[i].Id) : "???", look, time);
            if (several && item.Sheet != null)
            {
                item.Draw(c, x + (cell + DexPaint.SlotWidth) / 2f - 3f, y + 15f, Color.White);
                if (_over == Kin + i)
                    _tip = Lang.GetItemNameValue(kin[i].Item);
            }
            x += cell;
        }
    }

    private static DexPaint.Mark? MarkOf(WildHour hour) => hour switch { WildHour.Day => DexPaint.Mark.Sun, WildHour.Night => DexPaint.Mark.Moon, _ => null };

    private void PaintStats(Canvas c, int w, int h, float time)
    {
        var step = Math.Clamp((h - 26) / 7, 12, 17);
        const int left = 184;
        DexPaint.Card(c, left, step * 7 + 24);
        var inside = c.At(9, 8);
        var total = 0;
        for (var i = 0; i < 6; i++)
        {
            total += _entry.Stats[i];
            var grown = MathHelper.Clamp((_opened - i * 3) / 24f, 0f, 1f);
            DexPaint.Stat(inside.At(0, i * step), left - 18, Text($"Stats.{DexEntry.StatKeys[i]}"), _entry.Stats[i], grown, DexEntry.StatColor(_entry.Stats[i]), time);
        }

        S.Write(inside, Text("Total"), 0, step * 6 + 1f, 5.4f, P.Gold);
        S.Write(inside, total.ToString(), 80, step * 6 + 1f, 5.8f, P.GoldLight, 1f);
        if (_entry.Effort != null)
            S.Write(inside, _entry.Effort, 0, step * 7 + 1f, 4.8f, new Color(170, 178, 224), 0f, left - 18);

        // At the right: what it can do and how it's raised
        var side = c.At(left + 8, 1);
        var room = w - left - 8;
        DexPaint.Caption(side, room, Text("Abilities"));
        var y = 11;
        for (var i = 0; i < _entry.Abilities.Count; i++)
        {
            var (ability, hidden) = _entry.Abilities[i];
            var text = AbilityTooltip.Name(ability);
            var word = Math.Min(room, DexPaint.WordWidth(text, c.S));
            DexPaint.Word(side.At(0, y), text, hidden ? P.Lilac : P.Gold, false, Touch(Ability + i, side, 0, y, word, 13));
            if (_over == Ability + i)
                _tip = AbilityTooltip.Build(ability, hidden);
            y += 15;
        }

        var gap = Math.Clamp((h - y - 74) / 3, 1, 9);
        y += gap + 2;
        Line(Text("CatchRate"), _entry.Catch);
        Line(Text("GrowthRate"), _entry.Growth);
        DexPaint.Caption(side.At(0, y), room, Text("Gender"));
        DexPaint.Genders(side.At(0, y + 10), room, _entry.Female, _entry.Males, _entry.Females);

        void Line(string label, string value)
        {
            DexPaint.Caption(side.At(0, y), room, label);
            S.Write(side, value, 10, y + 10f, 5.6f, new Color(226, 230, 252), 0f, room - 10);
            y += 21 + gap;
        }
    }

    private void PaintMoves(Canvas c, int w, int h)
    {
        var moves = _entry.Moves;
        if (moves.Count == 0)
        {
            DexPaint.Card(c, w, 30);
            S.Message(c, 13, 0, w - 26, 30, Text("NoMoves"), int.MaxValue, 5.6f, new Color(178, 186, 228), null);
            return;
        }

        const int row = DexPaint.MoveHeight;
        var fits = Math.Max(1, (h - 18) / row);
        _scrollRoom = Math.Max(0, moves.Count - fits);
        var list = w - (_scrollRoom > 0 ? 9 : 0);
        var tall = Math.Min(fits, moves.Count) * row;
        DexPaint.Card(c, list, tall + 17);
        DexPaint.MoveTitles(c.At(2, 5), list - 4, Text("Columns.Level"), Text("Columns.Move"), Text("Columns.Category"), Text("Columns.Power"));
        var top = c.At(2, 14);
        if (_dragging)
            _scroll = (int)MathF.Round(MathHelper.Clamp((BattleLook.Mouse.Y - top.Y) / (tall * c.S), 0f, 1f) * _scrollRoom);
        _scroll = Math.Clamp(_scroll, 0, _scrollRoom);
        for (var i = 0; i < fits && _scroll + i < moves.Count; i++)
        {
            var (move, look) = moves[_scroll + i];
            DexPaint.Move(top.At(0, i * row), list - 4, look, (_scroll + i) % 2 == 1, Touch(MoveRow + i, top, 0, i * row, list - 4, row));
            if (_over == MoveRow + i)
                _tip = MoveTooltip.Build(move);
        }

        if (_scrollRoom > 0)
            DexPaint.Scroll(c.At(w - 6, 0), tall + 17, _scroll / (float)_scrollRoom, fits / (float)moves.Count, Math.Max(_dragging ? 1f : 0f, Touch(ScrollBar, c, w - 9, 0, 9, tall + 17)));
    }
}
