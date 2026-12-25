using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     The box at the bottom of the battle screen: a message being written out, or a page of buttons (the commands, the
///     moves, or cards with Pokémon or items). It handles how they come in, light up and get pressed. What they say is
///     given to it and what a click does is up to who asks: nothing here knows about the game.
/// </summary>
internal sealed class BattleBox
{
    public enum Page { Message, Commands, Moves, Cards }

    public enum Hit { None, Slot, Back, Box }

    /// <summary>
    ///     A button of the page.
    /// </summary>
    public sealed class Slot
    {
        public bool Used;
        public bool Off; // Gray. It can still be clicked, to hear that it's locked
        public Color Color;
        public string Label;
        public BattlePaint.Icon Icon;
        public BattleScreenPaint.MoveInfo Move;
        public BattleScreenPaint.CardInfo Card;

        internal float Hover, Press, Shown;
    }

    // Ticks a button stays pressed before what it does happens, so the press is seen
    private const int PressTicks = 5;

    public readonly Slot[] Slots = [new(), new(), new(), new(), new(), new()];
    public string Text = string.Empty;
    public Color Tone = BattlePaint.Cream;
    public readonly List<(string Word, Color Color)> Marks = [];
    public int Letters = int.MaxValue;
    public string SkipLabel, BackLabel;
    public bool CanGoBack;

    /// <summary>
    ///     How many times per second the heart of the crest beats: faster when the player's Pokémon is in danger.
    /// </summary>
    public float HeartRate = 0.8f;

    // The words about the button under the mouse. The last ones stay while their strip leaves
    private readonly List<(string Word, Color Color)> _hintMarks = [];
    private string _hint = string.Empty;
    private bool _hinting;
    private float _hintShown;

    private float _height = BattleScreenPaint.MessageHeight;
    private float _shown;
    private int _age;
    private int _pressed = -1, _pressedFor;
    private float _backHover, _backShown;
    private Rectangle _area, _back;
    private int _s = 2;

    public Page Showing { get; private set; }

    /// <summary>
    ///     The button under the mouse, or -1.
    /// </summary>
    public int Hovered { get; private set; } = -1;

    /// <summary>
    ///     Whether a button went down in the last tick (to hear it right away).
    /// </summary>
    public bool JustPressed { get; private set; }

    /// <summary>
    ///     Where it is on the screen (pixels), once it's been drawn.
    /// </summary>
    public Rectangle Area => _area;

    public bool Covers(Vector2 mouse) => _area.Contains((int)mouse.X, (int)mouse.Y) || (CanGoBack && _back.Contains((int)mouse.X, (int)mouse.Y));

    /// <summary>
    ///     Turns to a page: its buttons come in one after the other.
    /// </summary>
    public void Turn(Page page)
    {
        Showing = page;
        _age = 0;
        Hovered = _pressed = -1;
        foreach (var slot in Slots)
        {
            slot.Hover = slot.Press = slot.Shown = 0f;
            slot.Used = slot.Off = false;
        }
    }

    /// <summary>
    ///     Says something about the button under the mouse (chat color tags allowed), on a strip over the box. Null for
    ///     nothing.
    /// </summary>
    public void Explain(string text)
    {
        _hinting = !string.IsNullOrEmpty(text);
        if (_hinting)
            _hint = BattleScreenPaint.Untag(text, _hintMarks);
    }

    /// <summary>
    ///     Back to how it is before a battle, out of the screen.
    /// </summary>
    public void Reset()
    {
        Turn(Page.Message);
        _hinting = false;
        _hintShown = 0f;
        Text = string.Empty;
        Marks.Clear();
        CanGoBack = false;
        _shown = 0f;
        _height = BattleScreenPaint.MessageHeight;
    }

    private static Rectangle Place(Page page, int i) => page switch
    {
        Page.Commands => new Rectangle(186 + i % 2 * 138, 13 + i / 2 * 46, 132, 40),
        Page.Moves => new Rectangle(13 + i % 2 * 225, 13 + i / 2 * 46, 219, 40),
        _ => new Rectangle(13 + i % 3 * 150, 13 + i / 3 * 46, 144, 40)
    };

    /// <summary>
    ///     One tick. Tells what was clicked (<paramref name="click" />: the button of the mouse just went down).
    /// </summary>
    /// <param name="open">Whether it's on the screen, or on its way out.</param>
    public (Hit Hit, int Slot) Update(Vector2 mouse, bool click, bool open)
    {
        _age++;
        JustPressed = false;
        _shown = Step(_shown, open ? 1f : 0f, 1f / 18f);
        var height = Showing == Page.Message ? BattleScreenPaint.MessageHeight : BattleScreenPaint.MenuHeight;
        _height += (height - _height) * 0.28f;
        if (MathF.Abs(height - _height) < 0.4f)
            _height = height;

        var free = open && _pressed < 0;
        Hovered = -1;
        for (var i = 0; i < Slots.Length; i++)
        {
            var slot = Slots[i];
            if (!slot.Used)
                continue;
            slot.Shown = MathHelper.Clamp((_age - 2 - i * 3) / 11f, 0f, 1f);
            var place = Place(Showing, i);
            var on = new Rectangle(_area.X + place.X * _s, _area.Y + place.Y * _s, place.Width * _s, place.Height * _s);
            if (free && slot.Shown > 0.3f && on.Contains((int)mouse.X, (int)mouse.Y))
                Hovered = i;
            slot.Hover += ((Hovered == i || _pressed == i ? 1f : 0f) - slot.Hover) * 0.3f;
            slot.Press = Math.Max(0f, slot.Press - 0.14f);
        }

        var overBack = free && CanGoBack && _back.Contains((int)mouse.X, (int)mouse.Y);
        _backHover += ((overBack ? 1f : 0f) - _backHover) * 0.3f;
        _backShown = Step(_backShown, CanGoBack && open ? 1f : 0f, 1f / 8f);
        _hintShown = Step(_hintShown, _hinting && Hovered >= 0 ? 1f : 0f, 1f / 7f);

        if (_pressed >= 0)
        {
            if (++_pressedFor < PressTicks)
                return (Hit.None, -1);
            var done = _pressed;
            _pressed = -1;
            return open ? (Hit.Slot, done) : (Hit.None, -1);
        }

        if (!click || !open)
            return (Hit.None, -1);
        if (overBack)
            return (Hit.Back, -1);
        if (Hovered >= 0)
        {
            // Locked ones answer right away
            if (Slots[Hovered].Off)
                return (Hit.Slot, Hovered);
            JustPressed = true;
            Slots[Hovered].Press = 1f;
            (_pressed, _pressedFor) = (Hovered, 0);
            return (Hit.None, -1);
        }

        return _area.Contains((int)mouse.X, (int)mouse.Y) ? (Hit.Box, -1) : (Hit.None, -1);
    }

    private static float Step(float value, float target, float step)
        => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    /// <summary>
    ///     Draws it at the bottom of a screen of this size, with <paramref name="s" /> screen pixels for each of its own.
    /// </summary>
    public void Draw(SpriteBatch batch, int width, int height, int s, float time)
    {
        _s = s;
        const int w = BattleScreenPaint.BoxWidth;
        var h = (int)MathF.Round(_height);
        var up = BattlePaint.OutBack(_shown, 1.1f);
        var c = new Canvas(batch, (width - w * s) / 2, height - (int)((h + 15) * s * up), s);
        _area = new Rectangle(c.X, c.Y, w * s, h * s);
        if (_shown <= 0f)
            return;
        BattlePaint.Panel(c, w, h, time, 0.8f, 1, true, HeartRate);

        // Only once the box is as tall as they need
        var ready = _height > BattleScreenPaint.MenuHeight - 30;
        switch (Showing)
        {
            case Page.Message:
                BattleScreenPaint.Message(c, 20, 4, w - 40, BattleScreenPaint.MessageHeight - 8, Text, Letters, 9.4f, Tone, Marks);
                if (SkipLabel != null && Text.Length > 0)
                    BattleScreenPaint.SkipHint(c, w, h, SkipLabel, time);
                break;
            case Page.Commands:
                BattleScreenPaint.Message(c, 20, 4, 150, BattleScreenPaint.MenuHeight - 6, Text, Letters, 9.4f, Tone, Marks);
                break;
        }

        // The one under the mouse last, so its glow isn't covered
        for (var pass = 0; pass < 2 && ready; pass++)
        {
            for (var i = 0; i < Slots.Length; i++)
            {
                var slot = Slots[i];
                if (!slot.Used || slot.Shown <= 0f || slot.Hover > 0.5f != (pass == 1))
                    continue;
                var place = Place(Showing, i);
                var look = new BattlePaint.ButtonLook { Color = slot.Color, Hover = slot.Hover, Press = slot.Press, Shown = slot.Shown, Off = slot.Off, Seed = i * 50 };
                var at = c.At(place.X, place.Y);
                if (Showing == Page.Commands)
                    BattleScreenPaint.Command(at, place.Width, place.Height, slot.Label, slot.Icon, look, time);
                else if (Showing == Page.Moves)
                    BattleScreenPaint.Move(at, place.Width, place.Height, slot.Move, look, time);
                else
                    BattleScreenPaint.Card(at, place.Width, place.Height, slot.Card, look, time);
            }
        }

        var back = BackLabel == null ? 0 : BattleScreenPaint.SmallButtonWidth(BackLabel, s);
        _back = new Rectangle(c.X + 8 * s, c.Y - 26 * s, back * s, 20 * s);
        if (back > 0 && _backShown > 0f)
            BattleScreenPaint.SmallButton(c.At(8, -26 + (int)((1f - _backShown) * 8f)).Faded(_backShown), back, 20, BackLabel, BattlePaint.Icon.Back, _backHover);
        // Next to it, so the Pokémon stay in sight
        if (_hintShown > 0f)
            BattleScreenPaint.Hint(c.At(back + 14, -6 + (int)((1f - _hintShown) * 6f)).Faded(_hintShown), w - back - 22, _hint, _hintMarks, time);
    }
}
