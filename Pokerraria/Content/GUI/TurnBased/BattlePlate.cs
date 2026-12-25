using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     How a Pokémon's plate moves: it slides in, its HP goes down leaving a light behind, it flashes and shakes when hit
///     and loses its color when it's knocked out. Nothing here knows about the game.
/// </summary>
internal sealed class BattlePlate(bool foe)
{
    // Ticks the HP just lost stays lit before it goes away
    private const int GhostWait = 26;

    /// <summary>
    ///     What it should show right now.
    /// </summary>
    public struct Values
    {
        /// <summary>
        ///     Who it is about: another one makes the plate leave and come back.
        /// </summary>
        public object Who;

        public BattleScreenPaint.PlateInfo Info;
        public int Hp, MaxHp, Level;
        public float ExpPart; // Of the way to the next level
    }

    private readonly bool _foe = foe;
    private readonly float[] _balls = new float[6];
    private Values _shown, _wanted;
    private float _in;
    private float _hp, _ghost, _exp;
    private float _aim; // The HP it's going to
    private int _ghostWait, _level;
    private float _flash, _shake, _gray;
    private string _status;
    private Color _statusColor;

    /// <summary>
    ///     Went up a level in the last tick (once the EXP bar was seen filling up).
    /// </summary>
    public bool LeveledUp { get; private set; }

    /// <summary>
    ///     The fraction of HP being shown.
    /// </summary>
    public float HpPart => _shown.Who == null ? 1f : _hp;

    /// <summary>
    ///     The team's Poké Balls under it (see <see cref="BattleScreenPaint.Team" />), or null for none.
    /// </summary>
    public int[] Team;

    public int BallsOut { get; private set; }

    public void Reset()
    {
        _shown = _wanted = default;
        _in = _flash = _shake = _gray = 0f;
        BallsOut = 0;
        Array.Clear(_balls);
    }

    private void Take(Values values)
    {
        _shown = values;
        _hp = _ghost = _aim = Part(values);
        _exp = values.ExpPart;
        _level = values.Level;
        _ghostWait = 0;
        _flash = _shake = 0f;
        _gray = values.Hp == 0 ? 1f : 0f;
        (_status, _statusColor) = (values.Info.Status, values.Info.StatusColor);
    }

    private static float Part(Values values) => values.MaxHp <= 0 ? 0f : MathHelper.Clamp(values.Hp / (float)values.MaxHp, 0f, 1f);

    /// <summary>
    ///     One tick.
    /// </summary>
    /// <param name="open">Whether it's on the screen, or on its way out.</param>
    /// <param name="drain">How much of the HP bar goes down (or up) per tick.</param>
    public void Update(Values values, bool open, float drain)
    {
        LeveledUp = false;
        if (values.Who != null)
            _wanted = values;
        var same = ReferenceEquals(_shown.Who, _wanted.Who);
        if (!open || !same)
        {
            _in = Math.Max(0f, _in - 1f / 9f);
            if (open && _in <= 0f && _wanted.Who != null)
                Take(_wanted);
        }
        else if (_shown.Who != null)
        {
            _in = Math.Min(1f, _in + 1f / 20f);
            _shown = _wanted;
        }

        for (var i = 0; i < 6; i++)
        {
            var before = _balls[i];
            var wait = i == 0 ? _in > 0.7f : _balls[i - 1] > 0.4f;
            _balls[i] = open ? (wait ? Math.Min(1f, before + 1f / 9f) : before) : Math.Max(0f, before - 1f / 8f);
        }

        BallsOut = _balls.Count(b => b > 0f);
        if (_shown.Who == null)
            return;

        // The HP goes to its new value little by little, and what was lost follows a moment later
        var aim = Part(_shown);
        if (aim < _aim - 0.0001f)
        {
            _flash = _shake = 1f;
            _ghostWait = GhostWait;
        }

        _aim = aim;
        _hp = Step(_hp, aim, drain);
        if (_ghostWait > 0)
            _ghostWait--;
        else if (_hp <= aim)
            _ghost = Math.Max(_hp, _ghost - 0.014f);
        _ghost = Math.Max(_ghost, _hp);
        _flash = Math.Max(0f, _flash - 1f / 12f);
        _shake = Math.Max(0f, _shake - 1f / 16f);
        _gray = Step(_gray, _shown.Hp == 0 && _hp <= 0f ? 1f : 0f, 1f / 20f);
        // It's knocked out once the bar is empty, not while it still goes down
        if (_shown.Hp > 0 || _hp <= 0f)
            (_status, _statusColor) = (_shown.Info.Status, _shown.Info.StatusColor);

        // The EXP bar fills up, and starts over with each new level
        if (_shown.Level > _level)
        {
            _exp += 1f / 40f;
            if (_exp < 1f)
                return;
            _exp = 0f;
            _level++;
            LeveledUp = true;
        }
        else
        {
            _level = _shown.Level;
            _exp = Step(_exp, _shown.ExpPart, 1f / 90f);
        }
    }

    private static float Step(float value, float target, float step)
        => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    /// <summary>
    ///     How far down the screen it goes, with its row of Poké Balls (its own pixels).
    /// </summary>
    public int Height => (_foe ? BattleScreenPaint.FoePlateHeight : BattleScreenPaint.PlateHeight) + (Team == null ? 0 : 18);

    /// <summary>
    ///     Draws it by its side of a screen this wide, its top at <paramref name="y" />.
    /// </summary>
    public void Draw(SpriteBatch batch, int width, int y, int s, float time, Texture2D ball)
    {
        int w = _foe ? BattleScreenPaint.FoePlateWidth : BattleScreenPaint.PlateWidth, h = _foe ? BattleScreenPaint.FoePlateHeight : BattleScreenPaint.PlateHeight;
        if (Team != null)
        {
            var row = new Canvas(batch, _foe ? width - w * s : 0, y, s);
            var tags = _shown.Who != null && _shown.Info.Boosts is { } changed ? BattleScreenPaint.TagsHeight(changed.Count) : 0; // Under the stat changes
            BattleScreenPaint.Team(row, _foe, w, h + 4 + tags, ball, Team, _balls);
        }

        if (_shown.Who == null || _in <= 0f)
            return;
        var away = (1f - BattlePaint.OutBack(_in, 0.8f)) * (w + 8) + MathF.Sin(_shake * 16f) * _shake * 3f;
        var x = (_foe ? width - w * s : 0) + (int)(away * s) * (_foe ? 1 : -1);
        var info = _shown.Info;
        info.HpPart = _hp;
        info.HpGhost = _ghost;
        info.Exp = _exp;
        info.Level = _level.ToString();
        info.Hp = $"{(int)MathF.Round(_hp * _shown.MaxHp)} / {_shown.MaxHp}";
        info.Status = _status;
        info.StatusColor = _statusColor;
        info.Flash = _flash;
        info.Gray = _gray;
        BattleScreenPaint.PokemonPlate(new Canvas(batch, x, y, s), _foe, info, time);
    }
}
