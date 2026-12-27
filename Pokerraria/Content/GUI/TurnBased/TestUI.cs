using System.Runtime.InteropServices;
using EasyPacketsLib;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Battling.BattlePackets;
using Pokerraria.Core.Battling.BattlePackets.Messages;
using Pokerraria.Content.GUI.Common;
using Pokerraria.Content.Items;
using Pokerraria.Content.Items.PokeBalls;
using Pokerraria.Content.NPCs;
using Pokerraria.Core.Loaders.UILoading;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.UI;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     The screen of a battle: the plates of both Pokémon and the box with the messages, the commands, the moves, the
///     team and the Bag. This is what they say and do; how they look and move is in <see cref="BattleBox" /> and
///     <see cref="BattlePlate" />.
/// </summary>
public sealed class TestBattleUI : SmartUIState
{
    private enum Menu { Message, Commands, Moves, Team, Bag, Targets }

    // The four commands, in the order of their buttons
    private const int Fight = 0, Bag = 1, Team = 2, Run = 3;

    // How long the box waits for the turn to start once a choice is made, before the commands come back (to look at the
    // team or run while the foe thinks), in ticks
    private const int Patience = 90;

    // How long the screen takes to leave once the battle is over
    private const int LeaveTime = 20;

    // How long the box is held down before it goes on by itself, and how often it does (ticks)
    private const int HoldStart = 18, HoldPace = 8;

    // Between things that go on the same line
    private const string Dot = "  ·  ";

    private static readonly BattleBox Box = new();

    private static Menu _menu;
    private static bool _opened;
    private static int _leaving;
    private static int _waited;
    private static bool _wasDown;
    private static int _held; // How long the box has been held down

    // What is being written in the box, and since when
    private static string _writing;
    private static uint _writingSince;
    private static bool _writtenOut;
    private static string _prompt = string.Empty;

    // Something said by the screen itself (a ball being thrown), for some ticks
    private static string _note;
    private static int _noteLeft;

    private static float _historyShown, _historyHover;
    private static Rectangle _historyButton;

    /// <summary>
    ///     Interface layers that remain active while the battle UI is open/visible.
    ///     All other layers (except the battle's own) are deactivated during battle.
    /// </summary>
    private static readonly string[] PreservedInterfaceLayers =
    [
        "Vanilla: Cursor",
        "Vanilla: Entity Health Bars",
        "Vanilla: Hotbar",
        "Vanilla: Interface Logic 1",
        "Vanilla: Interface Logic 2",
        "Vanilla: Interface Logic 3",
        "Vanilla: Interface Logic 4",
        "Vanilla: Mouse Over",
        "Vanilla: Mouse Text",
        "Vanilla: Player Chat",
        "Vanilla: Resource Bars"
    ];

    public TestBattleUI()
    {
        Instance = this;
    }

    public static TestBattleUI Instance { get; private set; }

    public static ParticipantPanel PlayerPanel { get; } = new(false) { Party = () => TerramonPlayer.LocalPlayer.Party };

    // Trainers (and other players) show their team's Poké Balls too; wild Pokémon have none
    public static ParticipantPanel FoePanel { get; } = new(true) { Party = FoeTeam };

    public override bool Visible => _opened || _leaving > 0;

    private static readonly PokemonData[] FoeTeamBuffer = new PokemonData[6];

    /// <summary>
    ///     The team of the trainer or player the local player is battling, for the Poké Ball slots under the foe's
    ///     panel. Null against a wild Pokémon or outside battle.
    /// </summary>
    private static IReadOnlyList<PokemonData> FoeTeam()
    {
        var client = BattleClient.LocalClient;
        if (client.Foe is null or PokemonNPC || client.Battle == null || client.SideIndex == 0)
            return null;
        var foeSide = client.Battle[client.SideIndex == 1 ? 2 : 1];
        if (foeSide == null)
            return null;
        for (var i = 0; i < FoeTeamBuffer.Length; i++)
            FoeTeamBuffer[i] = foeSide.Team[i].Data;
        return FoeTeamBuffer;
    }

    public override int InsertionIndex(List<GameInterfaceLayer> layers)
    {
        if (_opened)
        {
            // The test panel (F8) stays usable in battle, to try move animations
            string[] own =
            [
                UILoader.GetLayerName(UILoader.GetUIState<BattleUI>()),
                UILoader.GetLayerName(UILoader.GetUIState<BattleLightsUI>()),
                UILoader.GetLayerName(UILoader.GetUIState<BattleLogUI>()),
                UILoader.GetLayerName(UILoader.GetUIState<AdminPanelUI>())
            ];

            foreach (var layer in CollectionsMarshal.AsSpan(layers))
            {
                if (!PreservedInterfaceLayers.Contains(layer.Name) && !own.Contains(layer.Name))
                    layer.Active = false;
            }
        }

        return layers.FindIndex(layer => layer.Name.Equals("Vanilla: Radial Hotbars"));
    }

    #region Opening, closing and turning pages

    public static void Open()
    {
        PlayerPanel.Reset();
        FoePanel.Reset();
        Box.Reset();
        _menu = Menu.Message;
        _writing = _note = null;
        _noteLeft = _waited = _leaving = 0;
        _bagPending = false;
        _wasDown = true; // The click that started the battle isn't for the screen
        if (Main.playerInventory)
            Main.LocalPlayer.ToggleInv();

        _opened = true;
    }

    public static void Close()
    {
        if (_opened)
            _leaving = LeaveTime;
        _opened = false;
    }

    /// <summary>
    ///     Gone at once, without its way out.
    /// </summary>
    internal static void Forget() => (_opened, _leaving) = (false, 0);

    private static void Turn(Menu to)
    {
        _menu = to;
        _writing = null;
        Box.Turn(to switch
        {
            Menu.Message => BattleBox.Page.Message,
            Menu.Commands => BattleBox.Page.Commands,
            Menu.Moves => BattleBox.Page.Moves,
            _ => BattleBox.Page.Cards
        });
        // A replacement for a fainted Pokémon has to be picked first
        Box.CanGoBack = to is Menu.Moves or Menu.Bag or Menu.Targets ||
                        (to == Menu.Team && BattleClient.LocalClient.CurrentRequest != ShowdownRequest.ForcedSwitch);
        switch (to)
        {
            case Menu.Commands:
                FillCommands();
                break;
            case Menu.Moves:
                FillMoves();
                break;
            case Menu.Team:
                FillTeam();
                break;
            case Menu.Bag:
                FillBag();
                break;
            case Menu.Targets:
                FillTargets();
                break;
        }
    }

    public static void GoBack()
    {
        if (!_opened)
            return;
        var forced = BattleClient.LocalClient.CurrentRequest == ShowdownRequest.ForcedSwitch;
        if (_menu is Menu.Message or Menu.Commands || (_menu == Menu.Team && forced))
        {
            SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
            return;
        }

        SoundEngine.PlaySound(in TerramonSoundID.BattleCancel);
        // From picking a target, go back to picking an item
        Turn(_menu == Menu.Targets ? Menu.Bag : Menu.Commands);
    }

    // Waiting for so long, with nothing to show, that something went wrong: then anyone can leave
    private static bool Stuck => _waited > 60 * 12;

    // Waiting for a Poké Ball to finish shaking
    private static bool Catching => BattleClient.LocalClient.Foe is PokemonNPC { PlasmaState: true };

    /// <summary>
    ///     Writes something in the box for a while.
    /// </summary>
    private static void Note(string text, int ticks)
    {
        _note = text;
        _noteLeft = ticks;
        Turn(Menu.Message);
    }

    /// <summary>
    ///     Picks what the box shows: the messages while a turn is being shown (see <see cref="BattlePlayback" />), the
    ///     team when a Pokémon has to be replaced, the commands when it's time to choose.
    /// </summary>
    private static void PickMenu()
    {
        var request = BattleClient.LocalClient.CurrentRequest;
        var busy = BattlePlayback.LocalBusy;
        var waiting = request is ShowdownRequest.Wait or ShowdownRequest.None;
        _waited = busy || !waiting ? 0 : _waited + 1;
        if (_noteLeft > 0)
            _noteLeft--;

        if (busy || Catching || _noteLeft > 0)
        {
            if (_menu != Menu.Message)
                Turn(Menu.Message);
        }
        else if (request == ShowdownRequest.ForcedSwitch)
        {
            // When the active Pokémon faints, go straight to picking another one (once its faint has been shown)
            if (_menu != Menu.Team)
                Turn(Menu.Team);
        }
        else if (_menu == Menu.Message && (!waiting || _waited > Patience))
            Turn(Menu.Commands);
    }

    /// <summary>
    ///     What the box says, written out letter by letter, like the main games.
    /// </summary>
    private static void Write()
    {
        string text = null;
        var tone = BattlePaint.Cream;
        if (_menu == Menu.Commands)
            text = _prompt;
        else if (_menu == Menu.Message)
        {
            var busy = BattlePlayback.LocalBusy;
            Box.SkipLabel = busy ? Language.GetTextValue("Mods.Pokerraria.Battle.SkipTurnHint").Trim(' ', '»') : null;
            (text, var color) = busy ? BattlePlayback.LocalLine : default;
            if (!string.IsNullOrEmpty(text))
            {
                // Plain messages in the box's own cream; the ones with a color (super effective, a stat going up...) keep it
                if (color != BattleLog.PlainColor)
                    tone = Color.Lerp(BattlePaint.Cream, color, 0.75f);
            }
            else
                text = _noteLeft > 0 ? _note
                : busy ? null
                : Catching ? Language.GetTextValue("Mods.Pokerraria.Battle.BallShaking")
                : _waited > 30 ? Language.GetTextValue("Mods.Pokerraria.Battle.WaitingFoe",
                    BattleLog.HighlightMon(BattleClient.LocalClient.Foe?.BattleName ?? "?", false))
                : null;
        }

        text ??= string.Empty;
        if (text != _writing)
        {
            _writing = text;
            _writingSince = Main.GameUpdateCount;
            _writtenOut = false;
            Box.Text = BattleScreenPaint.Untag(text, Box.Marks);
            Box.Tone = tone;
        }

        Box.Letters = _writtenOut ? int.MaxValue : (int)((Main.GameUpdateCount - _writingSince) * BattlePlayback.LettersPerTick) + 1;
    }

    /// <summary>
    ///     On to the next message. One that's still being written is written out first.
    /// </summary>
    private static void Hurry()
    {
        if (Box.Letters < Box.Text.Length)
            _writtenOut = true;
        else
            BattlePlayback.HurryLocal();
    }

    #endregion

    public override void SafeUpdate(GameTime gameTime)
    {
        if (_opened)
        {
            PickMenu();
            Write();
        }
        else if (_leaving > 0)
            _leaving--;

        var mouse = BattleLook.Mouse;
        var down = Main.mouseLeft;
        var click = down && !_wasDown && _opened && !BattleLogUI.Covers(Main.MouseScreen);
        _wasDown = down;

        var hovered = Box.Hovered;
        var (hit, slot) = Box.Update(mouse, click, _opened);
        if (Box.Hovered != hovered)
            Box.Explain(HintOf(Box.Hovered));
        if (Box.Hovered >= 0 && Box.Hovered != hovered && !Box.Slots[Box.Hovered].Off)
            SoundEngine.PlaySound(in TerramonSoundID.BattleSelect);
        if (Box.JustPressed)
            SoundEngine.PlaySound(in TerramonSoundID.BattleDecide);

        PlayerPanel.Update(_opened);
        FoePanel.Update(_opened);
        // The heart of the box races when the player's Pokémon is about to faint
        Box.HeartRate = PlayerPanel.HPPart is > 0f and <= 0.2f ? 1.8f : 0.8f;
        UpdateHistoryButton(mouse, click);

        if (_opened && Covers(mouse))
        {
            Main.LocalPlayer.mouseInterface = true;
            if (click)
                Main.mouseLeftRelease = false;
        }

        switch (hit)
        {
            case BattleBox.Hit.Slot:
                Press(slot);
                break;
            case BattleBox.Hit.Back:
                GoBack();
                break;
            // A click on the box goes on to the next message
            case BattleBox.Hit.Box when _menu == Menu.Message:
                Hurry();
                _held = 1;
                break;
        }

        // And so does holding it down, one after another
        if (_held > 0 && down && _opened && _menu == Menu.Message)
        {
            if (++_held > HoldStart && _held % HoldPace == 0)
                Hurry();
        }
        else
            _held = 0;
    }

    /// <summary>
    ///     A few words about the button under the mouse: what a move does, what a Pokémon of the team knows, what an item
    ///     is for.
    /// </summary>
    private static string HintOf(int slot)
    {
        if (slot < 0 || BattleLogUI.Covers(Main.MouseScreen))
            return null;
        switch (_menu)
        {
            case Menu.Commands when slot == Run && BattleClient.LocalClient is { Foe: { } rival } client:
                var chance = Fleeing.Chance(client);
                return !Fleeing.Allowed(client) ? Language.GetTextValue("Mods.Pokerraria.Battle.NoFleeing", rival.BattleName)
                    : chance >= 1f ? null : Language.GetTextValue("Mods.Pokerraria.Battle.FleeChance", (int)MathF.Round(chance * 100f));
            case Menu.Moves:
                return MoveTooltip.Description(MoveAt(slot).ID);
            case Menu.Team or Menu.Targets when TerramonPlayer.LocalPlayer.Party[slot] is { } mon:
                return HintOf(mon);
            case Menu.Bag when BagShown[slot] > 0:
                var about = Lang.GetTooltip(BagShown[slot]);
                return about.Lines > 0 ? about.GetLine(0) : null;
            default:
                return null;
        }
    }

    private static bool Covers(Vector2 mouse) => Box.Covers(mouse) || (_historyShown > 0f && _historyButton.Contains(mouse.ToPoint()));

    private static void Press(int slot)
    {
        switch (_menu)
        {
            case Menu.Commands:
                PickCommand(slot);
                break;
            case Menu.Moves:
                UseMove(slot);
                break;
            case Menu.Team:
                SwitchTo(slot);
                break;
            case Menu.Bag:
                PickItem(slot);
                break;
            case Menu.Targets:
                UseItemOn(slot);
                break;
        }
    }

    #region Commands

    private static void FillCommands()
    {
        // "What will (active Pokémon) do?"
        var active = TerramonPlayer.LocalPlayer.GetActivePokemon();
        _prompt = active == null
            ? string.Empty
            : Language.GetTextValue("Mods.Pokerraria.Battle.WhatWillDo", BattleLog.HighlightMon(active.DisplayName, true));

        Command(Fight, "Fight", BattlePaint.Icon.Fight, new Color(226, 62, 104));
        Command(Bag, "Bag", BattlePaint.Icon.Bag, new Color(232, 156, 48));
        Command(Team, "Pokemon", BattlePaint.Icon.Team, new Color(58, 186, 144));
        Command(Run, "Run", BattlePaint.Icon.Run, new Color(98, 122, 226));
        Box.Slots[Run].Off = !Fleeing.Allowed(BattleClient.LocalClient) && !Stuck;
        return;

        static void Command(int i, string name, BattlePaint.Icon icon, Color color)
        {
            var slot = Box.Slots[i];
            slot.Used = true;
            slot.Label = Language.GetTextValue($"Mods.Pokerraria.GUI.TurnBased.ButtonLabels.{name}");
            slot.Icon = icon;
            slot.Color = color;
        }
    }

    private static void PickCommand(int command)
    {
        var client = BattleClient.LocalClient;
        switch (command)
        {
            // With nothing left to use there's nothing to pick from: it struggles
            case Fight when NothingToUse && client.MakeChoice(BattleChoice.Default):
                Turn(Menu.Message);
                break;
            case Fight when client.CanMakeChoice(BattleChoice.Move):
                Turn(Menu.Moves);
                break;
            case Bag when client.CanMakeChoice(BattleChoice.Move) && client.CurrentRequest == ShowdownRequest.Any:
                if (AvailableBagItems.Any())
                {
                    _bagPage = 0;
                    Turn(Menu.Bag);
                }
                else
                    _prompt = Language.GetTextValue("Mods.Pokerraria.Bag.Empty");

                break;
            case Team:
                Turn(Menu.Team);
                break;
            // Not while the last turn is still being shown
            case Run when !BattlePlayback.LocalBusy && (Fleeing.Allowed(client) || Stuck):
                // Between players it's giving up
                BattleMessage leave = client.Foe is PokemonNPC ? new FleeOrder { Sender = TerramonPlayer.LocalPlayer } : new ForfeitOrder { Sender = TerramonPlayer.LocalPlayer };
                leave.Send();
                // The server tells how it went. Alone it's already known, and the next turn may have come
                if (Main.netMode == NetmodeID.MultiplayerClient && client.CurrentRequest == ShowdownRequest.Any)
                    client.CurrentRequest = ShowdownRequest.Wait;
                Turn(Menu.Message);
                break;
            case Run when !Fleeing.Allowed(client):
                SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
                _prompt = Language.GetTextValue("Mods.Pokerraria.Battle.NoFleeing", BattleLog.HighlightMon(client.Foe.BattleName, false));
                break;
            default:
                SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
                break;
        }
    }

    #endregion

    #region Moves

    /// <summary>
    ///     One of the moves to pick from, as the battle has them (a transformed Pokémon has those it copied), or its own while
    ///     that isn't known.
    /// </summary>
    private static OfferedMove MoveAt(int slot)
    {
        var offered = BattleClient.LocalClient.Offered;
        if (offered.Length > 0)
            return slot < offered.Length ? offered[slot] : default;
        if (slot > 3 || TerramonPlayer.LocalPlayer.GetActivePokemon()?.Moves[slot] is not { Schema: { } schema } own)
            return default;
        return new OfferedMove(own.ID, own.PP, (byte)(schema.PP + schema.PP * own.PPUp / 5), own.PP == 0);
    }

    private static bool NothingToUse
    {
        get
        {
            var known = Enumerable.Range(0, 4).Select(MoveAt).Where(move => move.ID != MoveID.None).ToArray();
            return known.Length > 0 && known.All(move => move.Blocked);
        }
    }

    /// <summary>
    ///     Why a move can't be picked now, as the end of its key, or null if it can.
    /// </summary>
    private static string BlockOf(OfferedMove move)
        => DisabledTurnsLeft(move.ID) > 0 ? "MoveDisabled" : move.PP == 0 ? "MoveNoPP" : move.Blocked ? "MoveBlocked" : null;

    private static void FillMoves()
    {
        for (var i = 0; i < 4; i++)
        {
            var move = MoveAt(i);
            var slot = Box.Slots[i];
            var schema = move.ID == MoveID.None ? null : Pokerraria.DatabaseV2.GetMove(move.ID);
            slot.Used = schema != null;
            if (!slot.Used)
                continue;
            // Grayed out, saying why (and for how many more turns, if it was disabled)
            var disabledFor = DisabledTurnsLeft(move.ID);
            var block = BlockOf(move);
            var effect = EffectivenessOf(schema.Type, schema.Category);
            slot.Off = block != null;
            slot.Color = schema.Type.GetColor();
            slot.Move = new BattleScreenPaint.MoveInfo
            {
                Name = MoveTooltip.Name(move.ID),
                Kind = block != null
                    ? Language.GetTextValue("Mods.Pokerraria.Battle." + block)
                    : Language.GetTextValue($"Mods.Pokerraria.Types.{schema.Type}") + Dot +
                      Language.GetTextValue($"Mods.Pokerraria.Battle.MoveInfo.{schema.Category}"),
                Stats = disabledFor > 0
                    ? Language.GetTextValue("Mods.Pokerraria.Battle.MoveDisabledTurns", disabledFor)
                    : StatsOf(schema),
                PP = $"{move.PP}/{move.MaxPP}",
                PPLeft = move.MaxPP == 0 ? 0f : move.PP / (float)move.MaxPP,
                Emblem = ParticipantPanel.EmblemOf(schema.Type),
                Effectiveness = effect,
                Effect = effect.ToString("0.##", Language.ActiveCulture.CultureInfo) + "x"
            };
        }
    }

    // "Power 55 · Acc. 95", without what doesn't apply
    internal static string StatsOf(DatabaseV2.MoveSchema schema)
    {
        const string prefix = "Mods.Pokerraria.Battle.MoveInfo.";
        var attacks = schema.Category != MoveCategory.Status;
        var parts = new List<string>();
        if (schema.Power is > 1)
            parts.Add(Language.GetTextValue(prefix + "Power", schema.Power));
        else if (attacks)
            parts.Add(Language.GetTextValue(prefix + "PowerVaries"));
        if (schema.Accuracy is { } accuracy and > 0 and <= 100)
            parts.Add(Language.GetTextValue(prefix + "Accuracy", accuracy));
        else if (attacks)
            parts.Add(Language.GetTextValue(prefix + "NeverMisses"));
        return string.Join(Dot, parts);
    }

    /// <summary>
    ///     Turns left of Disable on one of the local player's active Pokémon's moves, 0 if it isn't disabled.
    /// </summary>
    private static int DisabledTurnsLeft(MoveID move)
    {
        var field = BattleClient.LocalClient?.Battle;
        var side = field?[field.LocalSideIndex];
        if (side == null)
            return 0;
        ref var active = ref side.ActivePokemon;
        return active.DisabledMove != 0 && active.DisabledMove == (ushort)move ? field.DisabledTurnsLeft(active) : 0;
    }

    /// <summary>
    ///     How effective a damaging move is against the foe's active Pokémon (0, 0.5, 1, 2, 4...), or -1 for moves that
    ///     don't do damage.
    /// </summary>
    private static float EffectivenessOf(PokemonType type, MoveCategory category)
    {
        var foe = FoePanel.CurrentMon;
        return foe == null || category is MoveCategory.Status or MoveCategory.Dynamic
            ? -1f
            : BattleAI.Effectiveness(type, BattleAI.TypesOf(foe.ID));
    }

    private static void UseMove(int slot)
    {
        var move = MoveAt(slot);
        if (move.ID == MoveID.None)
            return;
        if (!NothingToUse && BlockOf(move) is { } block)
        {
            SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
            Main.NewText(Language.GetTextValue($"Mods.Pokerraria.Battle.{block}Click", MoveTooltip.Name(move.ID),
                DisabledTurnsLeft(move.ID)), new Color(255, 120, 100));
            return;
        }

        if (BattleClient.LocalClient.MakeChoice(NothingToUse ? BattleChoice.Default : BattleChoice.Move, slot))
            Turn(Menu.Message);
        else
            SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
    }

    #endregion

    #region Team

    private static BattleScreenPaint.CardInfo CardOf(PokemonData mon)
    {
        var (hp, maxHP) = (BattlePlayback.ShownHP(mon), BattlePlayback.ShownMaxHP(mon));
        var status = hp == 0 ? NonVolatileStatus.Fnt : BattlePlayback.ShownStatus(mon);
        var picture = mon.GetMiniSprite(ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        return new BattleScreenPaint.CardInfo
        {
            Title = mon.DisplayName,
            Corner = Language.GetTextValue("Mods.Pokerraria.GUI.Party.LevelDisplay", mon.Level),
            Note = $"{hp}/{maxHP}",
            Status = ParticipantPanel.StatusLabel(status),
            StatusColor = StatusVisuals.ColorOf(status) ?? new Color(200, 70, 70),
            Picture = picture,
            Source = picture.Bounds,
            Zoom = 0.5f,
            HpPart = maxHP == 0 ? 0f : Math.Clamp(hp / (float)maxHP, 0f, 1f)
        };
    }

    private static void FillTeam()
    {
        var team = TerramonPlayer.LocalPlayer.Party;
        var active = TerramonPlayer.LocalPlayer.GetActivePokemon();
        for (var i = 0; i < Box.Slots.Length; i++)
        {
            var slot = Box.Slots[i];
            slot.Used = i < team.Length && team[i] != null;
            if (!slot.Used)
                continue;
            slot.Off = BattlePlayback.ShownHP(team[i]) == 0;
            slot.Color = team[i].Schema.Types[0].GetColor();
            slot.Card = CardOf(team[i]) with { Marked = team[i] == active };
        }
    }

    private static void SwitchTo(int slot)
    {
        var mon = TerramonPlayer.LocalPlayer.Party[slot];
        // Not a fainted one, nor the one already out
        if (mon != null && !Box.Slots[slot].Off && mon != TerramonPlayer.LocalPlayer.GetActivePokemon() &&
            BattleClient.LocalClient.MakeChoice(BattleChoice.Switch, slot))
            Turn(Menu.Message);
        else
            SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
    }

    // Like the team screen of the main games: the types and moves of a Pokémon
    private static string HintOf(PokemonData mon)
    {
        var text = string.Join(" / ", mon.Schema.Types.Select(t => Tinted(Language.GetTextValue($"Mods.Pokerraria.Types.{t}"), t)));
        if (!mon.HeldItem.IsAir)
            text += Dot + Language.GetTextValue("Mods.Pokerraria.GUI.Inventory.SlotHeldItem", Lang.GetItemNameValue(mon.HeldItem.type));
        var moves = mon.Moves.Where(m => m.ID != MoveID.None && m.Schema != null)
            .Select(m => $"{Tinted(MoveTooltip.Name(m.ID), m.Schema.Type)} {m.PP}/{m.Schema.PP + m.Schema.PP * m.PPUp / 5}");
        return text + "\n" + string.Join(Dot, moves);

        // Light enough to be read on the night
        static string Tinted(string word, PokemonType type)
            => BattleLog.Highlight(word, Color.Lerp(type.GetColor(), Color.White, 0.35f).ToHexString());
    }

    #endregion

    #region Bag

    /// <summary>
    ///     The items that can be used from the Bag in battle, in the order they're listed.
    /// </summary>
    private static int[] BagItems =>
    [
        ModContent.ItemType<Potion>(),
        ModContent.ItemType<SuperPotion>(),
        ModContent.ItemType<HyperPotion>(),
        ModContent.ItemType<MaxPotion>(),
        ModContent.ItemType<Ether>(),
        ModContent.ItemType<Revive>(),
        ModContent.ItemType<MaxRevive>()
    ];

    /// <summary>
    ///     Poké Balls listed first in the Bag, only in battles against wild Pokémon.
    /// </summary>
    private static int[] BagBalls =>
    [
        ModContent.ItemType<PokeBallItem>(),
        ModContent.ItemType<GreatBallItem>(),
        ModContent.ItemType<UltraBallItem>(),
        ModContent.ItemType<MasterBallItem>(),
        ModContent.ItemType<PremierBallItem>(),
        ModContent.ItemType<AetherBallItem>(),
        ModContent.ItemType<CherishBallItem>()
    ];

    private static bool AgainstWildPokemon => BattleClient.LocalClient.Foe is PokemonNPC;

    private static IEnumerable<int> AvailableBagItems =>
        (AgainstWildPokemon ? BagBalls.Concat(BagItems) : BagItems).Where(t => Main.LocalPlayer.CountItem(t, 1) > 0);

    // With more than 6 kinds of items, the last button turns pages
    private const int BagSlots = 6;
    private static int _bagPage;
    private static readonly int[] BagShown = new int[BagSlots]; // The item of each button: 0 for none, -1 for more pages

    private static int _bagSelectedItem;

    // Waiting for the server to accept a Bag item (multiplayer only)
    private static bool _bagPending;

    private static void FillBag()
    {
        var all = AvailableBagItems.Select(t => (Type: t, Count: Main.LocalPlayer.CountItem(t, 9999))).ToArray();
        var paged = all.Length > BagSlots;
        var perPage = paged ? BagSlots - 1 : BagSlots;
        var pages = Math.Max(1, (all.Length + perPage - 1) / perPage);
        _bagPage %= pages;
        var owned = all.Skip(_bagPage * perPage).Take(perPage).ToArray();

        for (var i = 0; i < BagSlots; i++)
        {
            var slot = Box.Slots[i];
            if (paged && i == BagSlots - 1)
            {
                BagShown[i] = -1;
                slot.Used = true;
                slot.Color = new Color(98, 122, 226);
                slot.Card = new BattleScreenPaint.CardInfo
                {
                    Title = Language.GetTextValue("Mods.Pokerraria.Bag.MorePages"),
                    Note = $"{_bagPage + 1}/{pages}",
                    HpPart = -1f
                };
                continue;
            }

            slot.Used = i < owned.Length;
            BagShown[i] = slot.Used ? owned[i].Type : 0;
            if (!slot.Used)
                continue;
            var (type, count) = owned[i];
            Main.instance.LoadItem(type);
            Main.GetItemDrawFrame(type, out var picture, out var source);
            slot.Color = ModContent.GetModItem(type) switch
            {
                BasePkballItem => new Color(226, 62, 104),
                BaseReviveItem => new Color(232, 156, 48),
                Ether => new Color(74, 122, 222),
                _ => new Color(58, 186, 144)
            };
            slot.Card = new BattleScreenPaint.CardInfo
            {
                Title = Lang.GetItemNameValue(type),
                Note = Language.GetTextValue("Mods.Pokerraria.Bag.Count", count),
                Picture = picture,
                Source = source,
                Zoom = Math.Max(source.Width, source.Height) > 36 ? 0.5f : 1f,
                HpPart = -1f
            };
        }
    }

    private static void PickItem(int slot)
    {
        var type = BagShown[slot];
        if (type == -1)
        {
            _bagPage++;
            Turn(Menu.Bag);
        }
        else if (ModContent.GetModItem(type) is BasePkballItem)
            ThrowBallFromBag(type);
        else if (type > 0)
        {
            _bagSelectedItem = type;
            Turn(Menu.Targets);
        }
    }

    /// <summary>
    ///     Throws a Poké Ball from the Bag at the wild Pokémon. The ball flies there like a thrown one, and hitting the
    ///     Pokémon takes the turn (see <see cref="BasePkballProjectile" />).
    /// </summary>
    private static void ThrowBallFromBag(int ballType)
    {
        var client = BattleClient.LocalClient;
        var player = Main.LocalPlayer;
        if (client.Foe is not PokemonNPC { PlasmaState: false } wild || !client.CanMakeChoice(BattleChoice.Move) ||
            client.CurrentRequest != ShowdownRequest.Any || player.CountItem(ballType, 1) <= 0)
        {
            SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
            return;
        }

        var from = player.MountedCenter;
        var to = wild.NPC.Center;
        player.ChangeDir(to.X > from.X ? 1 : -1);

        // The ball flies straight for 10 ticks, then falls by 0.25 per tick. Aim so it lands on the Pokémon after
        // `time` ticks; the ball also gets 75% of the player's velocity when it spawns.
        var time = Math.Clamp(Vector2.Distance(from, to) / 7f, 20f, 50f);
        var fall = time > 10 ? 0.125f * (time - 10) * (time - 9) : 0f;
        var velocity = new Vector2((to.X - from.X) / time, (to.Y - from.Y - fall) / time) - player.velocity * 0.75f;

        SoundEngine.PlaySound(TerramonSoundID.PkballThrow, from);
        Projectile.NewProjectile(player.GetSource_ItemUse(ContentSamples.ItemsByType[ballType]), from, velocity,
            ContentSamples.ItemsByType[ballType].shoot, 0, 0f, player.whoAmI);
        player.ConsumeItem(ballType);
        Note(Language.GetTextValue("Mods.Pokerraria.Battle.ThrewBall", player.name,
            BattleLog.Highlight(Lang.GetItemNameValue(ballType), "ffd75e")), (int)time + 30);
    }

    private static bool CanUseOn(int itemType, PokemonData data)
        => data != null && ModContent.GetModItem(itemType) is RecoveryItem item && item.AffectedByPokemonDirectUse(data);

    // Which party Pokémon to use the picked item on
    private static void FillTargets()
    {
        var team = TerramonPlayer.LocalPlayer.Party;
        for (var i = 0; i < Box.Slots.Length; i++)
        {
            var slot = Box.Slots[i];
            slot.Used = i < team.Length && team[i] != null;
            if (!slot.Used)
                continue;
            // Potions only work on hurt Pokémon still standing, Revives only on fainted ones
            slot.Off = !CanUseOn(_bagSelectedItem, team[i]);
            slot.Color = team[i].Schema.Types[0].GetColor();
            slot.Card = ModContent.GetModItem(_bagSelectedItem) is Ether ? PPCardOf(team[i]) : CardOf(team[i]);
        }
    }

    // With an Ether in hand, what matters is the move it goes to
    private static BattleScreenPaint.CardInfo PPCardOf(PokemonData mon)
    {
        var card = CardOf(mon);
        if (mon.WornMove is not (>= 0 and var worn))
            return card with { Note = Language.GetTextValue("Mods.Pokerraria.Bag.FullPP"), Status = null, HpPart = 1f };
        var (move, max) = (mon.Moves[worn], PokemonData.MaxPPOf(mon.Moves[worn]));
        return card with { Note = $"{MoveTooltip.Name(move.ID)} {move.PP}/{max}", Status = null, HpPart = move.PP / (float)max };
    }

    // The move the Ether being used goes to, and the PP it ends up with
    private static (int Slot, int PP) _refill;

    private static void UseItemOn(int slot)
    {
        var client = BattleClient.LocalClient;
        var type = _bagSelectedItem;
        var mon = TerramonPlayer.LocalPlayer.Party[slot];
        if (!CanUseOn(type, mon) || _bagPending || !client.CanMakeChoice(BattleChoice.Move) ||
            client.CurrentRequest != ShowdownRequest.Any || Main.LocalPlayer.CountItem(type, 1) <= 0)
        {
            SoundEngine.PlaySound(in TerramonSoundID.ButtonLocked);
            return;
        }

        _refill = mon.WornMove is >= 0 and var worn ? (worn, mon.Moves[worn].PP + Ether.Amount) : (-1, 0);
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            // The battle runs on the server; the item is only spent once it says the item was used
            _bagPending = true;
            client.CurrentRequest = ShowdownRequest.Wait;
            Pokerraria.Instance.SendPacket(new BagItemRpc(type, (byte)slot, mon.DisplayName));
        }
        else if (BattleManager.Instance.UseItem(client, type, (byte)slot, mon.DisplayName))
        {
            // The battle itself sets the exact new HP here
            ApplyBagItem(type, slot, applyHP: false);
        }

        Turn(Menu.Message);
    }

    /// <summary>
    ///     Called on the client that used a Bag item once the server has answered.
    /// </summary>
    public static void BagItemResult(bool accepted, int itemType, int partySlot)
    {
        _bagPending = false;
        if (accepted)
        {
            ApplyBagItem(itemType, partySlot, applyHP: true);
            return;
        }

        // Nothing happened, so the turn can still be used
        var client = BattleClient.LocalClient;
        if (client.BattleOngoing && client.CurrentRequest == ShowdownRequest.Wait)
            client.CurrentRequest = ShowdownRequest.Any;
        Main.NewText(Language.GetTextValue("Mods.Pokerraria.Bag.Failed"), Color.Orange);
    }

    /// <summary>
    ///     Spends the item and applies its effect to the local copy of the Pokémon.
    ///     In multiplayer the battle only sends HP as a percentage, so the exact HP is applied here too.
    /// </summary>
    private static void ApplyBagItem(int itemType, int partySlot, bool applyHP)
    {
        var player = Main.LocalPlayer;
        player.ConsumeItem(itemType);

        var data = TerramonPlayer.LocalPlayer.Party[partySlot];
        if (data != null)
            Note(Language.GetTextValue("Mods.Pokerraria.Bag.Used", player.name,
                BattleLog.Highlight(Lang.GetItemNameValue(itemType), "ffd75e"), BattleLog.HighlightMon(data.DisplayName, true)), 100);
        switch (ModContent.GetModItem(itemType))
        {
            case BasePotionItem potion when data != null:
                if (applyHP)
                    data.Heal(potion.BattleHealAmount);
                SoundEngine.PlaySound(in SoundID.Item13);
                break;
            case BaseReviveItem revive when data != null:
                if (applyHP)
                    data.HP = (ushort)Math.Max(1, Math.Ceiling(data.MaxHP * revive.BattleRestorationPercentage));
                // Clear the fainted status in the battle too, so the Pokémon can be switched back in
                var side = BattleSide.LocalSide;
                if (side != null)
                    side[partySlot].Status = NonVolatileStatus.None;
                data.Status = NonVolatileStatus.None;
                SoundEngine.PlaySound(in SoundID.Item29);
                break;
            case Ether when data != null:
                // Showdown only tells the PP of whoever is out, and only when it asks for the next move
                if (_refill.Slot >= 0)
                {
                    BattleStage.PPGained(BattleClient.LocalClient.Battle, data, Math.Min(_refill.PP, PokemonData.MaxPPOf(data.Moves[_refill.Slot])) - (_refill.PP - Ether.Amount));
                    data.SetMovePP(_refill.Slot, _refill.PP);
                }

                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.2f });
                break;
        }
    }

    #endregion

    #region Drawing

    /// <summary>
    ///     The button that opens the battle's history, in the empty corner next to the box.
    /// </summary>
    private static void UpdateHistoryButton(Vector2 mouse, bool click)
    {
        var show = _opened && !BattleLogUI.IsOpen;
        _historyShown = MathHelper.Clamp(_historyShown + (show ? 1f : -1f) / 12f, 0f, 1f);
        var over = show && _historyButton.Contains(mouse.ToPoint());
        _historyHover += ((over ? 1f : 0f) - _historyHover) * 0.3f;
        if (over && click)
            BattleLogUI.Toggle();
    }

    private static void DrawHistoryButton(SpriteBatch batch, int width, int height, int s)
    {
        var text = Language.GetTextValue("Mods.Pokerraria.GUI.BattleLog.OpenButton");
        var w = BattleScreenPaint.SmallButtonWidth(text, s);
        var x = width - (w + 12) * s;
        // Over the box on screens too narrow for both
        var y = x < Box.Area.Right + 4 * s ? Box.Area.Y - 26 * s : height - 37 * s;
        _historyButton = new Rectangle(x, y, w * s, 20 * s);
        if (_historyShown <= 0f)
            return;
        var c = new Canvas(batch, x, y + (int)((1f - BattlePaint.OutCubic(_historyShown)) * 12f) * s, s, _historyShown);
        BattleScreenPaint.SmallButton(c, w, 20, text, BattlePaint.Icon.Book, _historyHover);
    }

    private static void DrawScreen(SpriteBatch batch)
    {
        int width = BattleLook.Width, height = BattleLook.Height, s = BattleLook.Scale;
        // The foe's plate under the hearts, and the player's lower down on the other side, clear of the box
        var lowest = height - (BattleScreenPaint.MenuHeight + 45 + PlayerPanel.Height) * s;
        FoePanel.Draw(batch, Math.Min((int)(128f * Main.UIScale), lowest), s);
        PlayerPanel.Draw(batch, Math.Min((int)(256f * Main.UIScale), lowest), s);
        Box.BackLabel = Language.GetTextValue("Mods.Pokerraria.Battle.Back").Trim(' ', '«');
        Box.Draw(batch, width, height, s, BattleLook.Time);
        DrawHistoryButton(batch, width, height, s);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        BattleLook.Paint(spriteBatch, DrawScreen);
        if (_opened && Covers(BattleLook.Mouse))
            Main.LocalPlayer.mouseInterface = true;
    }

    #endregion
}
