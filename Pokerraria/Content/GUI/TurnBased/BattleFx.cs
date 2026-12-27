using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     Everything a battle lights up: the circles its Pokémon stand on, impacts, numbers, arrows, what happens over the
///     whole screen and how the camera leans. It's told what happens and where; nothing here knows about the game.
/// </summary>
internal sealed class BattleFx
{
    /// <summary>
    ///     Where one of the two Pokémon stands.
    /// </summary>
    public sealed class Spot(Color color)
    {
        public readonly Color Color = color;
        public Vector2 Feet; // In the world
        public float Radius = 34f;
        public bool On; // There's a Pokémon standing there

        internal float Shown, Flare;

        public Vector2 Middle => Feet - new Vector2(0f, Radius * 0.75f);
    }

    /// <summary>
    ///     How hard a hit was, as the battle says it.
    /// </summary>
    public enum Power { Weak, Normal, Strong, Critical }

    private enum Kind { Burst, Number, Leaving, Healing, Column }

    private sealed class Effect
    {
        public Kind Kind;
        public Spot Who;
        public Vector2 At;
        public float Size, Age, Length;
        public Color Color;
        public string Text;
        public int Style;
    }

    public readonly Spot Own = new(new Color(96, 214, 160)), Foe = new(new Color(255, 120, 150));

    /// <summary>
    ///     Fewer things moving: no leaning, streaks or flashes.
    /// </summary>
    public bool Calm;

    private readonly List<Effect> _effects = [];
    private float _push, _side, _kick;
    private int _pushFor;
    private (Color Color, int Direction, float Age, float Length) _streaks;
    private (Color Color, float Left) _flash;
    private (string Words, bool Won, float Age) _result;
    private float _borders, _danger;

    /// <summary>
    ///     How far the camera leans towards who is attacking, in the world's pixels.
    /// </summary>
    public Vector2 Lean => new(_side * _push * 30f, 0f);

    /// <summary>
    ///     How much closer the camera is.
    /// </summary>
    public float Zoom => 1f + _push * 0.07f + _kick * 0.05f;

    public void Clear()
    {
        _effects.Clear();
        _push = _kick = _borders = _danger = 0f;
        _pushFor = 0;
        _streaks = default;
        _flash = default;
        _result = default;
        Own.On = Foe.On = false;
        Own.Shown = Foe.Shown = Own.Flare = Foe.Flare = 0f;
    }

    private void Add(Kind kind, Vector2 at, float size, float length, Color color, string text = null, int style = 0, float wait = 0f)
        => _effects.Add(new Effect { Kind = kind, At = at, Size = size, Length = length, Color = color, Text = text, Style = style, Age = -wait });

    // A number over a Pokémon's head
    private void Say(Spot over, string number, Color color, int size = 1, float wait = 0f)
        => Add(Kind.Number, over.Middle - new Vector2(0f, over.Radius * 0.6f + size * 8f), size, 62f, color, number, wait: wait);

    /// <summary>
    ///     A move starts: the circle of who uses it lights up and the camera leans in until it hits, after
    ///     <paramref name="ticks" />.
    /// </summary>
    public void Attack(Spot by, Color color, int ticks, bool rush)
    {
        by.Flare = 1f;
        if (Calm)
            return;
        var other = by == Own ? Foe : Own;
        _side = MathF.Sign(by.Feet.X - other.Feet.X);
        _pushFor = ticks;
        if (rush)
            _streaks = (color, by.Feet.X < other.Feet.X ? 1 : -1, 0f, Math.Max(30f, ticks + 10f));
    }

    /// <summary>
    ///     A hit lands, taking this much HP.
    /// </summary>
    public void Hit(Spot on, Color color, int lost, Power power)
    {
        var strong = power >= Power.Strong;
        on.Flare = strong ? 1f : 0.7f;
        _pushFor = 0;
        // The blast itself is among the lights of the moves; without them, a plainer one
        if (Calm)
            Add(Kind.Burst, on.Middle, power switch { Power.Weak => 0.75f, Power.Normal => 0.95f, _ => 1.15f }, BattleFxPaint.BurstLength + 1, color, style: power switch { Power.Critical => 2, Power.Strong => 1, _ => 0 });
        var tone = power switch
        {
            Power.Weak => new Color(206, 216, 240),
            Power.Normal => Color.White,
            Power.Strong => new Color(255, 196, 96),
            _ => new Color(255, 224, 110)
        };
        if (lost > 0)
            Say(on, "-" + lost, tone, power == Power.Critical ? 2 : 1, 2f);
        if (!strong || Calm)
            return;
        _kick = 1f;
        _flash = (color, 1f);
    }

    /// <summary>
    ///     HP lost to something else than a hit (poison, a burn, recoil...).
    /// </summary>
    public void Hurt(Spot who, Color color, int lost)
    {
        Add(Kind.Burst, who.Middle, 0.6f, BattleFxPaint.BurstLength + 1, color);
        if (lost > 0)
            Say(who, "-" + lost, BattlePaint.Mix(color, Color.White, 0.5f));
    }

    public void Heal(Spot who, int gained)
    {
        var green = new Color(120, 240, 140);
        Add(Kind.Healing, who.Middle, who.Radius, 60f, green);
        if (gained > 0)
            Say(who, "+" + gained, new Color(150, 255, 160));
    }

    /// <summary>
    ///     A move got PP back.
    /// </summary>
    public void Refill(Spot who, int gained)
    {
        var night = new Color(111, 214, 236);
        Add(Kind.Healing, who.Middle, who.Radius, 60f, night);
        Say(who, $"+{gained} PP", BattlePaint.Mix(night, Color.White, 0.3f));
    }

    /// <summary>
    ///     Something takes hold of it: a status, or a light of any color.
    /// </summary>
    public void Mark(Spot who, Color color)
    {
        who.Flare = 0.8f;
        Add(Kind.Healing, who.Middle, who.Radius, 54f, color);
    }

    public void Faint(Spot who, Color color)
        => Add(Kind.Leaving, who.Middle, who.Radius * 0.8f, 78f, BattlePaint.Mix(color, Color.White, 0.3f), wait: 14f);

    /// <summary>
    ///     A column of light, wherever it goes: a Pokémon coming in, or going up a level.
    /// </summary>
    /// <param name="wait">Ticks until it comes.</param>
    public void Rise(Spot who, Color color, float wait = 0f)
        => _effects.Add(new Effect { Kind = Kind.Column, Who = who, Length = 44f, Color = color, Age = -wait });

    /// <summary>
    ///     The banner with the battle's result.
    /// </summary>
    public void Result(string words, bool won) => _result = (words, won, 0f);

    public bool ShowsResult => _result.Words != null;

    /// <summary>
    ///     Whether there's anything to draw over the whole screen.
    /// </summary>
    public bool LightsScreen => _borders > 0f || _danger > 0f || _streaks.Length > 0f || _flash.Left > 0f;

    /// <summary>
    ///     Whether there's anything to draw in the world.
    /// </summary>
    public bool Any => _effects.Count > 0 || Own.Shown > 0f || Foe.Shown > 0f;

    /// <summary>
    ///     One tick.
    /// </summary>
    /// <param name="open">Whether the battle is on the screen, or over.</param>
    /// <param name="danger">The player's Pokémon is about to faint.</param>
    public void Update(bool open, bool danger)
    {
        for (var i = _effects.Count - 1; i >= 0; i--)
        {
            var effect = _effects[i];
            if (++effect.Age > effect.Length)
                _effects.RemoveAt(i);
            else if (effect.Kind == Kind.Column && effect.Age is >= 0f and < 1f)
                effect.Who.Flare = 1f;
        }

        foreach (var spot in (ReadOnlySpan<Spot>)[Own, Foe])
        {
            spot.Shown = Step(spot.Shown, open && spot.On ? 1f : 0f, 1f / 18f);
            spot.Flare = Math.Max(0f, spot.Flare - 1f / 40f);
        }

        if (_pushFor > 0)
            _pushFor--;
        _push += ((_pushFor > 0 && open ? 1f : 0f) - _push) * 0.13f;
        _kick = Math.Max(0f, _kick - 1f / 16f);
        _borders = Step(_borders, open ? 1f : 0f, 1f / 24f);
        _danger = Step(_danger, open && danger ? 1f : 0f, 1f / 30f);
        if (_streaks.Length > 0f && ++_streaks.Age >= _streaks.Length)
            _streaks = default;
        if (_flash.Left > 0f)
            _flash.Left -= 1f / 22f;
        if (_result.Words != null && ++_result.Age >= BattleFxPaint.ResultLength)
            _result = default;
    }

    private static float Step(float value, float target, float step)
        => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    /// <summary>
    ///     What goes behind the Pokémon, in the world's pixels.
    /// </summary>
    public void DrawBehind(SpriteBatch batch, float time)
    {
        BattleFxPaint.Ring(batch, Own.Feet, Own.Radius, Own.Color, time, Own.Shown, Own.Flare, false);
        BattleFxPaint.Ring(batch, Foe.Feet, Foe.Radius, Foe.Color, time + 9f, Foe.Shown, Foe.Flare, false);
        foreach (var e in _effects)
        {
            if (e.Kind == Kind.Column && e.Age >= 0f)
                BattleFxPaint.Column(batch, e.Who.Feet, e.Who.Radius * 0.8f, e.Color, e.Age, e.Length);
        }
    }

    /// <summary>
    ///     What goes in front of the Pokémon, in the world's pixels.
    /// </summary>
    public void DrawFront(SpriteBatch batch, float time)
    {
        BattleFxPaint.Ring(batch, Own.Feet, Own.Radius, Own.Color, time, Own.Shown, Own.Flare, true);
        BattleFxPaint.Ring(batch, Foe.Feet, Foe.Radius, Foe.Color, time + 9f, Foe.Shown, Foe.Flare, true);
        // The numbers over everything else
        foreach (var numbers in (ReadOnlySpan<bool>)[false, true])
        {
            foreach (var e in _effects)
            {
                if (e.Age < 0f || e.Kind == Kind.Number != numbers)
                    continue;
                switch (e.Kind)
                {
                    case Kind.Burst:
                        BattleFxPaint.Burst(batch, e.At, e.Style, e.Age, e.Color, e.Size);
                        break;
                    case Kind.Leaving or Kind.Healing:
                        BattleFxPaint.Motes(batch, e.At, e.Size, e.Age, e.Length, e.Color, e.Kind == Kind.Leaving);
                        break;
                    case Kind.Number:
                        BattleFxPaint.Number(batch, e.At, e.Text, e.Age, e.Color, (int)e.Size);
                        break;
                }
            }
        }
    }

    /// <summary>
    ///     What goes over the whole screen, under the battle's panels.
    /// </summary>
    public void DrawScreen(SpriteBatch batch, int width, int height, int s, float time)
    {
        BattleFxPaint.Borders(batch, width, height, s, new Color(4, 4, 20), 0.75f * _borders);
        if (_danger > 0f)
        {
            // The borders beat along with the heart
            var beat = 0.55f + 0.45f * MathF.Sin(time * 6f);
            BattleFxPaint.Borders(batch, width, height, s, new Color(190, 16, 60, 40), _danger * (0.45f + 0.35f * beat), 9);
        }

        if (_streaks.Length > 0f)
            BattleFxPaint.Streaks(batch, width, height, s, _streaks.Direction, _streaks.Color, _streaks.Age, _streaks.Length);
        if (_flash.Left > 0f)
            BattleFxPaint.Borders(batch, width, height, s, _flash.Color with { A = 0 }, 1.5f * _flash.Left, 16);
    }

    public void DrawResult(SpriteBatch batch, int width, int height, int s, float time)
    {
        if (_result.Words != null)
            BattleFxPaint.Result(batch, width, height, s, _result.Words, _result.Won, _result.Age, time);
    }
}
