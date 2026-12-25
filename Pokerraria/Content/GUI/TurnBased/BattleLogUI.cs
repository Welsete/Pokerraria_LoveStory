using Showdown.NET.Definitions;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Loaders.UILoading;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     A window with the history of the latest battle and details of both Pokémon in it.
///     Opens with its keybind (L by default) or with the button shown during battles.
/// </summary>
public sealed class BattleLogUI : SmartUIState
{
    private const float WindowWidth = 430f;
    private const float WindowHeight = 420f;
    private const float CardHeight = 136f;

    private static bool _open;

    private NightPanel _window;
    private UIList _list;
    private UIText _title;
    private int _shownVersion = -1;
    private bool _dragging;
    private Vector2 _dragOffset;

    private static LocalizedText Label(string key) => Language.GetText("Mods.Pokerraria.GUI.BattleLog." + key);

    public override bool Visible => _open;

    public static bool IsOpen => _open;

    /// <summary>
    ///     Whether the window is open under the mouse (interface coordinates), so clicks there are only for it.
    /// </summary>
    public static bool Covers(Vector2 mouse) => _open && UILoader.GetUIState<BattleLogUI>()?._window.ContainsPoint(mouse) == true;

    public static void Toggle()
    {
        _open = !_open;
        SoundEngine.PlaySound(_open ? SoundID.MenuOpen : SoundID.MenuClose);
    }

    public override int InsertionIndex(List<GameInterfaceLayer> layers)
        => layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));

    public override void OnInitialize()
    {
        // The button that opens it during battles is drawn along with the battle's box (see TestBattleUI)
        _window = new NightPanel();
        _window.Width.Pixels = WindowWidth;
        _window.Height.Pixels = WindowHeight;
        _window.HAlign = 1f;
        _window.Left.Pixels = -24f;
        _window.Top.Pixels = 250f;
        _window.OnLeftMouseDown += StartDrag;
        _window.OnLeftMouseUp += (_, _) => _dragging = false;

        _title = new UIText(Label("Title"), 0.95f)
        {
            TextColor = BattlePaint.GoldLight
        };
        _window.Append(_title);

        var close = new UITextPanel<string>("X", 0.8f)
        {
            HAlign = 1f,
            BackgroundColor = ButtonColor,
            BorderColor = BattlePaint.BrassDark
        };
        close.Width.Pixels = 28f;
        close.Height.Pixels = 26f;
        close.Top.Pixels = -6f;
        close.OnLeftClick += (_, _) => Toggle();
        AddHover(close);
        _window.Append(close);

        var cardWidth = (WindowWidth - _window.PaddingLeft - _window.PaddingRight - 8f) / 2f;
        _window.Append(new PokemonCard(Label("YourPokemon"), () => TestBattleUI.PlayerPanel?.DisplayedMon)
        {
            Top = { Pixels = 28f },
            Width = { Pixels = cardWidth },
            Height = { Pixels = CardHeight }
        });
        _window.Append(new PokemonCard(Label("Opponent"), () => TestBattleUI.FoePanel?.DisplayedMon)
        {
            Top = { Pixels = 28f },
            Left = { Pixels = cardWidth + 8f },
            Width = { Pixels = cardWidth },
            Height = { Pixels = CardHeight }
        });

        var listTop = 28f + CardHeight + 8f;
        _list = new UIList
        {
            ListPadding = 2f
        };
        _list.Top.Pixels = listTop;
        _list.Width.Set(-26f, 1f);
        _list.Height.Set(-listTop, 1f);
        _window.Append(_list);

        var scrollbar = new UIScrollbar
        {
            HAlign = 1f
        };
        scrollbar.Top.Pixels = listTop + 6f;
        scrollbar.Height.Set(-listTop - 12f, 1f);
        _list.SetScrollbar(scrollbar);
        _window.Append(scrollbar);
    }

    private static readonly Color ButtonColor = new(40, 44, 100);

    private static void AddHover(UIPanel panel)
    {
        panel.OnMouseOver += (_, el) => ((UIPanel)el).BorderColor = BattlePaint.Gold;
        panel.OnMouseOut += (_, el) => ((UIPanel)el).BorderColor = BattlePaint.BrassDark;
        panel.OnLeftClick += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
    }

    private void StartDrag(UIMouseEvent evt, UIElement listeningElement)
    {
        // Only drag from the window itself (title area), not from the list or buttons
        if (evt.Target != _window && evt.Target != _title)
            return;

        _dragging = true;
        _dragOffset = evt.MousePosition - _window.GetDimensions().Position();
    }

    public override void SafeUpdate(GameTime gameTime)
    {
        Show(_window, _open);

        if (_open)
        {
            RefreshList();

            if (_dragging)
            {
                var pos = Main.MouseScreen - _dragOffset;
                _window.HAlign = 0f;
                _window.Left.Pixels = MathHelper.Clamp(pos.X, 0f, Main.screenWidth / Main.UIScale - WindowWidth);
                _window.Top.Pixels = MathHelper.Clamp(pos.Y, 0f, Main.screenHeight / Main.UIScale - WindowHeight);
                _window.Recalculate();
            }

            if (_window.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;
        }
    }

    private void Show(UIElement element, bool show)
    {
        if (show && element.Parent == null)
        {
            Append(element);
            element.Recalculate();
        }
        else if (!show && element.Parent != null)
        {
            element.Remove();
        }
    }

    private void RefreshList()
    {
        if (_shownVersion == BattleLog.HistoryVersion)
            return;

        (string Text, Color Color)[] lines;
        lock (BattleLog.History)
        {
            lines = BattleLog.History.ToArray();
            _shownVersion = BattleLog.HistoryVersion;
        }

        _list.Clear();
        if (lines.Length == 0)
            _list.Add(new UIText(Label("Empty"), 0.8f) { TextColor = Color.Gray });

        foreach (var (text, color) in lines)
            _list.Add(new LogLine(text, color));

        // Keep the newest line in view
        _list.Recalculate();
        _list.ViewPosition = _list.GetTotalHeight();
    }
}

/// <summary>
///     A window in the look of the battle's box: night sky in a brass trim.
/// </summary>
public sealed class NightPanel : UIPanel
{
    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        // In real screen pixels, wherever the interface scale puts it
        var box = GetDimensions();
        var (scale, s) = (Main.UIScale, Math.Max(1, BattleLook.Scale - 1));
        var from = (box.Position() * scale).ToPoint();
        BattleLook.Paint(spriteBatch, batch => BattlePaint.Panel(new Canvas(batch, from.X, from.Y, s), (int)(box.Width * scale / s),
            (int)(box.Height * scale / s), BattleLook.Time, 0.45f, 21, true));
    }
}

/// <summary>
///     One line of the battle history. Supports chat color tags and wraps to the list's width.
/// </summary>
public sealed class LogLine : UIElement
{
    private const float TextScale = 0.8f;
    private readonly string _text;
    private readonly Color _color;

    public LogLine(string text, Color color)
    {
        _text = text;
        _color = color;
        Width.Percent = 1f;
        Height.Pixels = 20f;
    }

    public override void Recalculate()
    {
        base.Recalculate();
        var width = GetInnerDimensions().Width;
        if (width <= 0f)
            return;

        var size = ChatManager.GetStringSize(FontAssets.MouseText.Value, _text, new Vector2(TextScale), width);
        var height = MathF.Max(20f, size.Y + 2f);
        if (Math.Abs(height - Height.Pixels) > 0.5f)
        {
            Height.Pixels = height;
            base.Recalculate();
        }
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        var dims = GetInnerDimensions();
        ChatManager.DrawColorCodedStringWithShadow(spriteBatch, FontAssets.MouseText.Value, _text, dims.Position(),
            _color, 0f, Vector2.Zero, new Vector2(TextScale), dims.Width);
    }
}

/// <summary>
///     Shows a Pokémon's name, level, types, HP, status and stat changes.
/// </summary>
public sealed class PokemonCard(LocalizedText title, Func<PokemonData> source) : UIPanel
{
    private const float TextScale = 0.78f;
    private const float LineHeight = 16f;

    private static string Text(string key, params object[] args)
        => Language.GetTextValue("Mods.Pokerraria.GUI.BattleLog." + key, args);

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        BackgroundColor = BattlePaint.NightLow * 0.75f;
        BorderColor = BattlePaint.BrassDark;
        base.DrawSelf(spriteBatch);

        var dims = GetInnerDimensions();
        var pos = new Vector2(dims.X, dims.Y - 2f);
        foreach (var line in Lines(source(), dims.Width))
        {
            ChatManager.DrawColorCodedStringWithShadow(spriteBatch, FontAssets.MouseText.Value, line, pos,
                Color.White, 0f, Vector2.Zero, new Vector2(TextScale));
            pos.Y += LineHeight;
        }
    }

    private static string Colored(string hex, string text) => $"[c/{hex}:{text}]";

    private IEnumerable<string> Lines(PokemonData mon, float maxWidth)
    {
        yield return Colored("a0a8c8", title.Value);
        if (mon == null)
        {
            yield return Colored("808080", "---");
            yield break;
        }

        // What the battle turn being shown says (see BattlePlayback)
        var hp = BattlePlayback.ShownHP(mon);
        var shownStatus = BattlePlayback.ShownStatus(mon);
        yield return $"{mon.DisplayName}  {Text("Level", BattlePlayback.ShownExp(mon).Level)}";

        var types = mon.Schema.Types.Select(t => Colored(t.GetHexColor(), Language.GetTextValue($"Mods.Pokerraria.Types.{t}")));
        yield return string.Join(" / ", types);

        var maxHP = BattlePlayback.ShownMaxHP(mon);
        var ratio = maxHP == 0 ? 0f : hp / (float)maxHP;
        var hpColor = ratio > 0.5f ? "6ee06e" : ratio > 0.2f ? "f0d050" : "f05050";
        yield return Colored(hpColor, Text("HP", hp, maxHP));

        var statusKey = "Mods.Pokerraria.GUI.BattleLog.Status." + shownStatus;
        var status = hp == 0 ? Text("Status.Fnt") :
            Language.Exists(statusKey) ? Language.GetTextValue(statusKey) : Text("Status.None");
        var statusHex = hp == 0 ? "f05050" : StatusVisuals.ColorOf(shownStatus)?.Hex3();
        yield return Text("StatusLabel", statusHex == null ? status : Colored(statusHex, status));

        var changes = new List<string>();
        foreach (var stat in new[] { StatID.Atk, StatID.Def, StatID.SpA, StatID.SpD, StatID.Spe, StatStages.Accuracy, StatStages.Evasion })
        {
            var stage = BattlePlayback.ShownBoosts(mon)[stat];
            if (stage == 0)
                continue;
            var name = Text("ShortStats." + StatStages.NameOf(stat));
            changes.Add(Colored(stage > 0 ? "6ee06e" : "f05050", $"{name} {stage:+0;-0}"));
        }

        if (changes.Count == 0)
        {
            yield return Colored("a0a0a0", Text("NoStatChanges"));
            yield break;
        }

        // Fill a line with as many changes as fit, then continue on the next one
        var current = string.Empty;
        foreach (var change in changes)
        {
            var attempt = current.Length == 0 ? change : current + "  " + change;
            if (current.Length != 0 && Measure(attempt) > maxWidth)
            {
                yield return current;
                attempt = change;
            }

            current = attempt;
        }

        yield return current;
    }

    private static float Measure(string text)
        => ChatManager.GetStringSize(FontAssets.MouseText.Value, text, new Vector2(TextScale)).X;
}
