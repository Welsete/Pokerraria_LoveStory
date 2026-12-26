using Pokerraria.Content.GUI.Common;
using Pokerraria.Content.Commands;
using Pokerraria.Content.Configs;
using Pokerraria.Core.Loaders.UILoading;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.UI;

namespace Pokerraria.Content.GUI;

/// <summary>
///     A panel of shortcuts for testing the mod (healing, levels, items, trainers, scenes...). Only opens with Debug Mode on.
///     What it can do is kept by subject, on the left; every page has its sections, the search looks through all of them at
///     once, and the line at the bottom tells what the button under the mouse does. This half is only how it looks: what
///     there is in it and what each thing does is in <c>AdminPanelTools.cs</c>.
/// </summary>
public sealed partial class AdminPanelUI : SmartUIState
{
    private const float PanelWidth = 884f, PanelHeight = 560f;
    private const float SideWidth = 174f, HeaderHeight = 42f, FooterHeight = 88f;
    private const float RowHeight = 34f, Gap = 6f, Scroll = 26f;
    private const int Columns = 3;

    // Inside its edges
    private const float InnerWidth = PanelWidth - 24f, InnerHeight = PanelHeight - 24f;
    private const float PageLeft = SideWidth + 12f, PageWidth = InnerWidth - PageLeft;

    private static readonly Color Quiet = new(46, 60, 118), Over = new(88, 110, 200), Lit = new(44, 112, 92), Gold = new(255, 214, 110);

    // How many of the last buttons used stay at hand
    private const int Remembered = 4;

    // Where the player dragged the panel to; null until it's moved (then it opens centered)
    private static Vector2? _position;
    private static int _page;
    private static readonly List<Tool> Recent = [];

    private Page[] _pages;
    private DragPanel _panel;
    private UIList _list;
    private UITextField _search;
    private SearchBox _searchBox;
    private UIElement _recentRow;
    private string _filter = "";
    private Tool _under; // What the mouse is over

    private static string Text(string key, params object[] args)
        => Language.GetTextValue("Mods.Pokerraria.GUI.AdminPanel." + key, args);

    /// <summary>
    ///     Something the panel does.
    /// </summary>
    /// <param name="key">The name of its texts.</param>
    private sealed class Tool(string key, Action run)
    {
        public readonly string Key = key;
        public readonly Action Run = run;

        /// <summary>
        ///     For those that turn something on and off: whether it's on.
        /// </summary>
        public Func<bool> On;

        /// <summary>
        ///     What a right click does, if anything.
        /// </summary>
        public Action Next;

        /// <summary>
        ///     Its name, when it isn't just its text.
        /// </summary>
        public Func<string> Named;

        public string Name => Named?.Invoke() ?? Text(Key);

        public string Help => Text("Help." + Key);
    }

    private readonly record struct Section(string Key, Tool[] Tools);

    /// <param name="Icon">The item drawn next to its name.</param>
    private readonly record struct Page(string Key, int Icon, Section[] Sections);

    /// <summary>
    ///     Whether it's on the screen.
    /// </summary>
    internal static bool IsOpen => UILoader.GetUIState<AdminPanelUI>() is { Visible: true };

    public static void Toggle()
    {
        var ui = UILoader.GetUIState<AdminPanelUI>();
        if (!ui.Visible && !GameplayConfig.Instance.DebugMode)
        {
            Main.NewText(Language.GetTextValue("Mods.Pokerraria.Commands.RequiresDebugMode"), TerramonCommand.ChatColorRed);
            return;
        }

        ui.StopTyping();
        ui.Visible = !ui.Visible;
        SoundEngine.PlaySound(ui.Visible ? SoundID.MenuOpen : SoundID.MenuClose);
    }

    private void StopTyping()
    {
        if (_search?.IsTyping == true)
            _search.SetNotTyping();
    }

    public override int InsertionIndex(List<GameInterfaceLayer> layers)
        => layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));

    public override void OnInitialize()
    {
        _pages = MakePages();
        _panel = new DragPanel { BackgroundColor = new Color(27, 34, 72) * 0.96f, BorderColor = new Color(12, 14, 34) };
        _panel.SetPadding(12f);
        _panel.Width.Pixels = PanelWidth;
        _panel.Height.Pixels = PanelHeight;
        Append(_panel);

        _panel.Append(new Words(() => Text("Title"), 1.05f, Gold) { IgnoresMouseInteraction = true }.At(4f, 0f, 380f, 30f));

        _search = new UITextField(30);
        _search.Width.Pixels = _search.Height.Pixels = 0f;
        _panel.Append(_search);
        _searchBox = new SearchBox(this);
        _panel.Append(_searchBox.At(InnerWidth - 322f, 0f, 282f, 30f));
        _panel.Append(new CloseButton().At(InnerWidth - 30f, 0f, 30f, 30f));

        for (var i = 0; i < _pages.Length; i++)
            _panel.Append(new PageButton(this, i).At(0f, HeaderHeight + i * 42f, SideWidth, 38f));

        _list = new UIList { ListPadding = Gap, ManualSortMethod = _ => { } };
        _panel.Append(_list.At(PageLeft, HeaderHeight, PageWidth - Scroll, InnerHeight - HeaderHeight - FooterHeight));
        var scrollbar = new UIScrollbar();
        _panel.Append(scrollbar.At(InnerWidth - 20f, HeaderHeight + 6f, 20f, InnerHeight - HeaderHeight - FooterHeight - 12f));
        _list.SetScrollbar(scrollbar);

        _recentRow = new UIElement();
        _panel.Append(_recentRow.At(PageLeft, InnerHeight - RowHeight, PageWidth, RowHeight));
        _panel.Append(new Foot(this).At(0f, InnerHeight - FooterHeight + 8f, InnerWidth, FooterHeight - 8f));

        Fill();
        FillRecent();
    }

    #region What's on it

    private void Turn(int page)
    {
        _page = page;
        _search.SetCurrentText(_filter = "");
        StopTyping();
        Fill();
        _list.ViewPosition = 0f;
    }

    // The page that's open, or what the search finds in all of them
    private void Fill()
    {
        _list.Clear();
        if (PanelSearch.Words(_filter).Length > 0)
        {
            Find(_filter);
            _list.Recalculate();
            return;
        }

        var page = _pages[_page];
        foreach (var section in page.Sections)
            Add(section);
        switch (page.Key)
        {
            case "TabMoves":
                _list.Add(new Title(Text("SectionMoves")));
                AddRows(SpriteMoves.Select(MoveTool).ToArray());
                break;
            case "TabItems":
                _list.Add(new Title(Text("SectionItems")));
                AddItems(Items);
                break;
        }

        _list.Recalculate();
    }

    // Below this it's only a guess, and those are left for when there's nothing better
    private const float Sure = 0.34f, Guess = 0.16f;

    // What a search finds: by section, the likeliest first
    private void Find(string filter)
    {
        var asked = PanelSearch.Asked(filter);
        var search = new PanelSearch(Text("SearchWords"));
        var found = new List<(string Title, float Best, Action Add)>();
        foreach (var page in _pages)
        {
            foreach (var section in page.Sections)
            {
                var place = (PanelSearch.Words(Text(section.Key)), 0.8f);
                var tools = section.Tools.Select(tool => (Tool: tool, Score: search.Match(asked, (PanelSearch.Words(tool.Name), 1f), (PanelSearch.Words(tool.Key), 0.6f), place, (PanelSearch.Words(tool.Help), 0.62f), (PanelSearch.Words(Text(page.Key)), 0.4f))))
                    .Where(one => one.Score >= Guess).OrderByDescending(one => one.Score).ToArray();
                if (tools.Length == 0)
                    continue;
                // With something close, what's far from it only gets in the way
                var near = tools.Where(one => one.Score >= tools[0].Score * 0.6f).Select(one => one.Tool).ToArray();
                found.Add(($"{Text(page.Key)}  \u00b7  {Text(section.Key)}", tools[0].Score, () => AddRows(near)));
            }
        }

        var moves = Ranked(SpriteMoves, move => search.Match(asked, (PanelSearch.Words(MoveLearnUI.MoveName(move) + " " + move), 0.78f)));
        if (moves.Best > 0f)
            found.Add((Text("TabMoves"), moves.Best, () => AddRows(moves.Found.Select(MoveTool).ToArray())));
        var items = Ranked(Items, type => search.Match(asked, (PanelSearch.Words(Lang.GetItemNameValue(type) + " " + ItemID.Search.GetName(type)), 0.76f)));
        if (items.Best > 0f)
            found.Add((Text("TabItems"), items.Best, () => AddItems(items.Found)));

        var best = found.Count == 0 ? 0f : found.Max(one => one.Best);
        if (best <= 0f)
        {
            _list.Add(new Title(Text("NothingFound")));
            return;
        }

        if (best < Sure)
            _list.Add(new Title(Text("DidYouMean")));
        foreach (var (title, _, add) in found.Where(one => one.Best >= Math.Min(Sure, best) && one.Best >= best * 0.55f).OrderByDescending(one => one.Best))
        {
            _list.Add(new Title(title));
            add();
        }

        return;

        static (float Best, T[] Found) Ranked<T>(IEnumerable<T> all, Func<T, float> score)
        {
            var some = all.Select(one => (One: one, Score: score(one))).Where(one => one.Score >= Sure).OrderByDescending(one => one.Score).ToArray();
            return some.Length == 0 ? (0f, []) : (some[0].Score, some.Where(one => one.Score >= some[0].Score * 0.7f).Select(one => one.One).ToArray());
        }
    }

    private void Add(Section section)
    {
        _list.Add(new Title(Text(section.Key)));
        AddRows(section.Tools);
    }

    private void AddRows(IReadOnlyList<Tool> tools)
    {
        const float wide = (PageWidth - Scroll - (Columns - 1) * Gap) / Columns;
        for (var i = 0; i < tools.Count; i += Columns)
        {
            var row = new UIElement();
            row.Width.Set(0f, 1f);
            row.Height.Pixels = RowHeight;
            for (var j = 0; j < Columns && i + j < tools.Count; j++)
                row.Append(new ToolButton(this, tools[i + j]).At(j * (wide + Gap), 0f, wide, RowHeight));
            _list.Add(row);
        }
    }

    private void AddItems(IReadOnlyList<int> types)
    {
        const float size = 52f * ItemCell.Scale;
        const int across = (int)((PageWidth - Scroll + 4f) / (size + 4f));
        for (var i = 0; i < types.Count; i += across)
        {
            var row = new UIElement();
            row.Width.Set(0f, 1f);
            row.Height.Pixels = size;
            for (var j = 0; j < across && i + j < types.Count; j++)
                row.Append(new ItemCell(types[i + j]).At(j * (size + 4f), 0f, size, size));
            _list.Add(row);
        }
    }

    private void Use(Tool tool)
    {
        SoundEngine.PlaySound(SoundID.MenuTick);
        // Those that stay at hand don't change places, or they'd run away from the mouse
        if (tool.Named == null && !Recent.Contains(tool))
        {
            Recent.Insert(0, tool);
            if (Recent.Count > Remembered)
                Recent.RemoveAt(Remembered);
            FillRecent();
        }

        tool.Run();
    }

    private void FillRecent()
    {
        _recentRow.RemoveAllChildren();
        const float label = 92f, wide = (PageWidth - label - (Remembered - 1) * Gap) / Remembered;
        for (var i = 0; i < Recent.Count; i++)
            _recentRow.Append(new ToolButton(this, Recent[i]).At(label + i * (wide + Gap), 3f, wide, RowHeight - 4f));
        _recentRow.Recalculate();
    }

    #endregion

    public override void SafeUpdate(GameTime gameTime)
    {
        if (!Visible || _panel == null)
            return;

        // Open centered the first time, then wherever it was dragged to
        var screen = GetDimensions();
        var position = _position ?? new Vector2((screen.Width - _panel.Width.Pixels) / 2f,
            (screen.Height - _panel.Height.Pixels) / 2f);
        if (_panel.Dragging)
            position = _panel.DragPosition();
        position.X = Math.Clamp(position.X, 0f, Math.Max(0f, screen.Width - _panel.Width.Pixels));
        position.Y = Math.Clamp(position.Y, 0f, Math.Max(0f, screen.Height - _panel.Height.Pixels));
        if (_panel.Dragging || _position.HasValue)
            _position = position;
        if (_panel.Left.Pixels != position.X || _panel.Top.Pixels != position.Y)
        {
            _panel.Left.Pixels = position.X;
            _panel.Top.Pixels = position.Y;
            _panel.Recalculate();
        }

        // Follow what's typed. A click anywhere else is the end of it
        if (_search.IsTyping && Main.mouseLeft && Main.mouseLeftRelease && !_searchBox.ContainsPoint(Main.MouseScreen))
            StopTyping();
        if (_search.CurrentValue != _filter)
        {
            _filter = _search.CurrentValue;
            Fill();
            _list.ViewPosition = 0f;
        }

        // Don't use items, click the world or change the item in hand through the panel
        if (_panel.ContainsPoint(Main.MouseScreen))
        {
            Main.LocalPlayer.mouseInterface = true;
            PlayerInput.LockVanillaMouseScroll("Pokerraria/AdminPanel");
        }

        // Close if Debug Mode gets turned off
        if (!GameplayConfig.Instance.DebugMode)
        {
            StopTyping();
            Visible = false;
        }
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        _under = null;
        base.Draw(spriteBatch);
    }

    #region Its parts

    private static void Box(SpriteBatch batch, Rectangle area, Color color) => Utils.DrawInvBG(batch, area, color);

    private static void Fill(SpriteBatch batch, int x, int y, int width, int height, Color color)
        => batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, width, height), new Rectangle(0, 0, 1, 1), color);

    // Centered on a line at this height. It shrinks to fit
    private static float Write(SpriteBatch batch, string text, float x, float y, float scale, Color color, float room, float align = 0f)
    {
        var width = FontAssets.MouseText.Value.MeasureString(text).X * scale;
        if (width > room)
        {
            scale *= room / width;
            width = room;
        }

        Utils.DrawBorderString(batch, text, new Vector2(x, y), color, scale, align, 0.4f);
        return width;
    }

    private static void Switch(SpriteBatch batch, int right, int middle, bool on)
    {
        const int wide = 30, tall = 14;
        int x = right - wide, y = middle - tall / 2;
        Fill(batch, x + 2, y - 2, wide - 4, tall + 4, Color.Black * 0.75f);
        Fill(batch, x, y, wide, tall, Color.Black * 0.75f);
        Fill(batch, x + 2, y, wide - 4, tall, on ? new Color(84, 206, 122) : new Color(86, 84, 108));
        Fill(batch, x + (on ? wide - 14 : 2), y, 12, tall, on ? Color.White : new Color(188, 188, 204));
    }

    private sealed class Words(Func<string> text, float scale, Color color) : UIElement
    {
        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var area = GetDimensions();
            Write(spriteBatch, text(), area.X, area.Y + area.Height / 2f, scale, color, area.Width);
        }
    }

    /// <summary>
    ///     The name of a section, with a line up to the end of the page.
    /// </summary>
    private sealed class Title : UIElement
    {
        private readonly string _text;

        public Title(string text)
        {
            _text = text;
            Width.Set(0f, 1f);
            Height.Pixels = 26f;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var area = GetDimensions().ToRectangle();
            var width = Write(spriteBatch, _text, area.X + 2, area.Center.Y + 2, 0.92f, Gold, area.Width);
            var from = area.X + (int)width + 14;
            Fill(spriteBatch, from, area.Center.Y + 1, area.Right - from, 2, new Color(96, 112, 190) * 0.55f);
        }
    }

    private sealed class PageButton : UIElement
    {
        private readonly AdminPanelUI _ui;
        private readonly int _index;

        public PageButton(AdminPanelUI ui, int index)
        {
            (_ui, _index) = (ui, index);
            OnLeftClick += (_, _) =>
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                ui.Turn(index);
            };
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var area = GetDimensions().ToRectangle();
            var page = _ui._pages[_index];
            var open = _index == _page && _ui._filter.Length == 0;
            Box(spriteBatch, area, open ? new Color(92, 116, 214) : IsMouseHovering ? Over * 0.9f : Quiet * 0.8f);
            if (open)
                Fill(spriteBatch, area.X + 5, area.Y + 8, 3, area.Height - 16, Gold);
            Main.instance.LoadItem(page.Icon);
            var picture = TextureAssets.Item[page.Icon].Value;
            var frame = Main.itemAnimations[page.Icon]?.GetFrame(picture) ?? picture.Frame();
            var scale = Math.Min(1f, 24f / Math.Max(frame.Width, frame.Height));
            spriteBatch.Draw(picture, new Vector2(area.X + 26, area.Center.Y), frame, Color.White, 0f, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
            Write(spriteBatch, Text(page.Key), area.X + 46, area.Center.Y, 0.95f, open ? Color.White : new Color(214, 220, 244), area.Width - 56);
        }
    }

    private sealed class ToolButton : UIElement
    {
        private readonly AdminPanelUI _ui;
        private readonly Tool _tool;

        public ToolButton(AdminPanelUI ui, Tool tool)
        {
            (_ui, _tool) = (ui, tool);
            OnLeftClick += (_, _) => ui.Use(tool);
            OnRightClick += (_, _) =>
            {
                if (tool.Next == null)
                    return;
                SoundEngine.PlaySound(SoundID.MenuTick);
                tool.Next();
            };
        }

        public override void MouseOver(UIMouseEvent evt)
        {
            base.MouseOver(evt);
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.35f });
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var area = GetDimensions().ToRectangle();
            var on = _tool.On?.Invoke();
            if (IsMouseHovering)
                _ui._under = _tool;
            Box(spriteBatch, area, IsMouseHovering ? Over : on == true ? Lit : Quiet);
            var room = area.Width - 16 - (on == null ? 0 : 36);
            if (on is { } state)
            {
                Write(spriteBatch, _tool.Name, area.X + 8, area.Center.Y, 0.82f, Color.White, room);
                Switch(spriteBatch, area.Right - 8, area.Center.Y, state);
            }
            else
                Write(spriteBatch, _tool.Name, area.Center.X, area.Center.Y, 0.82f, Color.White, room, 0.5f);
        }
    }

    private sealed class SearchBox : UIElement
    {
        private readonly AdminPanelUI _ui;

        public SearchBox(AdminPanelUI ui)
        {
            _ui = ui;
            OnLeftClick += (_, _) =>
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                if (ui._search.IsTyping)
                    ui._search.SetNotTyping();
                else
                    ui._search.SetTyping();
            };
            OnRightClick += (_, _) => ui._search.SetCurrentText("");
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var area = GetDimensions().ToRectangle();
            var typing = _ui._search.IsTyping;
            Box(spriteBatch, area, typing ? new Color(58, 74, 146) : new Color(18, 22, 50));
            var text = _ui._search.CurrentValue;
            if (text.Length == 0 && !typing)
                Write(spriteBatch, Text("Search"), area.X + 10, area.Center.Y, 0.82f, new Color(150, 158, 196), area.Width - 20);
            else
                Write(spriteBatch, text + (typing && Main.GameUpdateCount % 40 < 20 ? "|" : ""), area.X + 10, area.Center.Y, 0.86f, Color.White, area.Width - 20);
        }
    }

    private sealed class CloseButton : UIElement
    {
        public CloseButton() => OnLeftClick += (_, _) => Toggle();

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var area = GetDimensions().ToRectangle();
            Box(spriteBatch, area, IsMouseHovering ? new Color(206, 78, 92) : new Color(122, 48, 70));
            Write(spriteBatch, "X", area.Center.X, area.Center.Y, 0.9f, Color.White, area.Width, 0.5f);
        }
    }

    /// <summary>
    ///     What the button under the mouse does, and the last ones used.
    /// </summary>
    private sealed class Foot : UIElement
    {
        private readonly AdminPanelUI _ui;

        public Foot(AdminPanelUI ui) => (_ui, IgnoresMouseInteraction) = (ui, true);

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var area = GetDimensions().ToRectangle();
            Fill(spriteBatch, area.X, area.Y - 2, area.Width, 2, new Color(96, 112, 190) * 0.55f);
            var tool = _ui._under;
            string name = tool?.Name ?? Text(_ui._filter.Length > 0 ? "SearchHelp" : _ui._pages[_page].Key), help = tool?.Help ?? Text(_ui._filter.Length > 0 ? "SearchTip" : "Help." + _ui._pages[_page].Key);
            Write(spriteBatch, name, area.X + 6, area.Y + 20, 0.95f, Gold, SideWidth - 6f);
            Write(spriteBatch, help, area.X + PageLeft, area.Y + 20, 0.85f, Color.White, PageWidth);
            if (Recent.Count > 0)
                Write(spriteBatch, Text("Recent"), area.X + PageLeft, area.Bottom - RowHeight / 2f + 1f, 0.78f, new Color(170, 178, 214), 86f);
        }
    }

    /// <summary>
    ///     One item of the item page, drawn like an inventory slot, with the item's tooltip on hover.
    /// </summary>
    private sealed class ItemCell : UIElement
    {
        public const float Scale = 0.8f;
        private Item _item;

        public ItemCell(int type)
        {
            _item = new Item(type);
            OnLeftClick += (_, _) => Give(1);
            OnRightClick += (_, _) => Give(_item.maxStack);
        }

        private void Give(int amount)
        {
            SoundEngine.PlaySound(SoundID.Grab);
            var player = Main.LocalPlayer;
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), _item.type, Math.Max(1, amount));
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            var oldScale = Main.inventoryScale;
            Main.inventoryScale = Scale;
            ItemSlot.Draw(spriteBatch, ref _item, ItemSlot.Context.ChestItem, GetDimensions().Position());
            Main.inventoryScale = oldScale;

            if (!IsMouseHovering)
                return;
            Main.HoverItem = _item.Clone();
            Main.hoverItemName = _item.Name;
        }
    }

    /// <summary>
    ///     A panel that can be dragged around by clicking anywhere that isn't a button.
    /// </summary>
    private sealed class DragPanel : UIPanel
    {
        private Vector2 _grabOffset;
        public bool Dragging { get; private set; }

        public Vector2 DragPosition() => Main.MouseScreen - _grabOffset;

        public override void LeftMouseDown(UIMouseEvent evt)
        {
            base.LeftMouseDown(evt);
            if (evt.Target != this)
                return;
            _grabOffset = evt.MousePosition - new Vector2(Left.Pixels, Top.Pixels);
            Dragging = true;
        }

        public override void LeftMouseUp(UIMouseEvent evt)
        {
            base.LeftMouseUp(evt);
            Dragging = false;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (Dragging && !Main.mouseLeft)
                Dragging = false;
        }
    }

    #endregion
}

internal static class AdminPanelLayout
{
    /// <summary>
    ///     Puts an element somewhere in the one it's going into, in pixels.
    /// </summary>
    public static T At<T>(this T element, float x, float y, float width, float height) where T : UIElement
    {
        element.Left.Pixels = x;
        element.Top.Pixels = y;
        element.Width.Set(width, 0f);
        element.Height.Set(height, 0f);
        return element;
    }
}
