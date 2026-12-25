using System.Collections;
using Pokerraria.Content.Depth;

namespace Pokerraria.Content.Cinema;

internal enum CueKind : byte { Sound, Cry, Wave, Heat, Negative }

/// <summary>
///     What is heard under a scene: what already was, nearly nothing, or the music of what it changes in the battle.
/// </summary>
internal enum Tune : byte { Same, Quiet, Awake, Last, Won }

/// <summary>
///     Something a scene asks for that isn't in its picture: a sound, a cry, the whole screen bending.
/// </summary>
/// <param name="What">The name of the sound, or who cries.</param>
/// <param name="At">Where in the scene it happens, for what bends the picture.</param>
internal readonly record struct Cue(CueKind Kind, string What = null, float Strength = 1f, float Pitch = 0f, Vector3 At = default);

/// <summary>
///     The scenes of Brock's gym, told like a film: each one is a script that moves the eye, the actors and the mountain
///     tick by tick, and asks for a key now and then. Nothing here knows about the game: it says what it needs in
///     <see cref="Cues" />, and what is written in the names of its texts.
/// </summary>
internal sealed partial class GymShow(BrockHall hall)
{
    public readonly BrockHall Hall = hall;
    public readonly List<Cue> Cues = [];
    public readonly List<Prompt> Prompts = [];

    /// <summary>
    ///     Who fights: the name of their pictures and the place of their type (see <see cref="Effects.Elements" />).
    /// </summary>
    public (string Who, int Type) Own = ("Bulbasaur", Effects.Elements.Grass), Foe = ("Onix", Effects.Elements.Rock);

    public Demand Demand;

    /// <summary>
    ///     How much bigger or smaller than in the world the player's Pokémon is seen, so all of them fit the scenes.
    /// </summary>
    public float OwnSize = 1f;

    /// <summary>
    ///     How tall it's seen then, for the shots where only its head is in the way.
    /// </summary>
    public float OwnTall = 62f;

    /// <summary>
    ///     Nothing shakes, flashes or bends.
    /// </summary>
    public bool Calm;

    /// <summary>
    ///     No flashes, for those whose eyes don't like them.
    /// </summary>
    public bool Mild;

    /// <summary>
    ///     Whether the picture of the scene covers the whole screen.
    /// </summary>
    public bool Shown { get; private set; }

    /// <summary>
    ///     How shut the two halves of stone that hide a change of place are, 0 to 1.
    /// </summary>
    public float Wipe { get; private set; }

    public float Bars { get; private set; }
    public float Black { get; private set; }
    public float White { get; private set; }
    public float Rush { get; private set; } // Lines of speed around the screen

    /// <summary>
    ///     What's being said, as the name of its text, and since when.
    /// </summary>
    public string Line { get; private set; }

    public float LineAge { get; private set; }

    /// <summary>
    ///     The big letters over the scene, as the name of their text.
    /// </summary>
    public string Title { get; private set; }

    public float TitleAge { get; private set; }

    /// <summary>
    ///     What the trainer shouts along with a key.
    /// </summary>
    public string Shout { get; private set; }

    public float ShoutAge { get; private set; }

    /// <summary>
    ///     What to do now, as the name of its text: it stays in the bar below for as long as it's asked.
    /// </summary>
    public string Guide { get; private set; }

    public float GuideAge { get; private set; }

    /// <summary>
    ///     The key its text talks about.
    /// </summary>
    public Key GuideKey { get; private set; }

    /// <summary>
    ///     How open the bar below is to fit it, 0 to 1.
    /// </summary>
    public float Room { get; private set; }

    /// <summary>
    ///     How the last moment with keys went.
    /// </summary>
    public Verdict Outcome { get; private set; }

    /// <summary>
    ///     What got through in it: how many of the small rocks, plus <see cref="HugeRock" /> for the big one.
    /// </summary>
    public byte Toll { get; private set; }

    public const byte HugeRock = 8;

    /// <summary>
    ///     The music it wants from here on.
    /// </summary>
    public Tune Tune { get; private set; }

    public bool Playing => _script.Count > 0;

    /// <summary>
    ///     Whether what's on now can be skipped.
    /// </summary>
    public bool CanSkip { get; private set; }

    public int Ticks { get; private set; }

    private readonly Stack<IEnumerator> _script = new();
    private bool _skipping;
    private int _freeze;
    private float _shake, _whiteFades = 0.08f;
    private Vector3 _at = new(0f, -250f, -600f), _to = new(0f, -200f, 400f);
    private float _wide = 1f, _tilt;
    private float _still; // How quiet the eye is kept, so the keys can be read

    #region Running it

    public void Start(IEnumerable script)
    {
        Stop();
        _script.Push(script.GetEnumerator());
    }

    /// <summary>
    ///     Cuts whatever is on.
    /// </summary>
    public void Stop()
    {
        _script.Clear();
        Prompts.Clear();
        Cues.Clear();
        Shown = CanSkip = _skipping = false;
        Wipe = Bars = Black = White = Rush = Room = _shake = _still = 0f;
        Line = Title = Shout = Guide = null;
        Tune = Tune.Same;
        _freeze = 0;
        Hall.Pace = 1f;
        Hall.Actors.Clear();
    }

    /// <summary>
    ///     Goes straight to where the scene stops being only for watching.
    /// </summary>
    public void Skip() => _skipping = CanSkip;

    public void Press(Key key)
    {
        foreach (var prompt in Prompts)
        {
            if (!prompt.Judged && prompt.Press(key))
                return;
        }
    }

    /// <summary>
    ///     One tick.
    /// </summary>
    public void Update()
    {
        Cues.Clear();
        Ticks++;
        LineAge++;
        TitleAge++;
        ShoutAge++;
        GuideAge++;
        Room += ((Guide == null ? 0f : 1f) - Room) * 0.2f;
        White = Math.Max(0f, White - _whiteFades);
        _shake = Math.Max(0f, _shake * 0.9f - 0.012f);
        var asking = false;
        for (var i = Prompts.Count - 1; i >= 0; i--)
        {
            var before = Prompts[i].Judged;
            Prompts[i].Update();
            asking |= !Prompts[i].Judged;
            if (!before && Prompts[i].Judged)
                Judged(Prompts[i]);
            if (Prompts[i].Since > 50f)
                Prompts.RemoveAt(i);
        }

        _still = MathHelper.Clamp(_still + (asking ? 0.12f : -0.05f), 0f, 1f);

        if (_freeze > 0)
        {
            _freeze--;
            return;
        }

        Step();
        Hall.Update();
        for (var i = 0; _skipping && Playing && i < 4000; i++)
        {
            Cues.Clear();
            Prompts.Clear();
            Step();
            Hall.Update();
            (White, _shake, _freeze) = (0f, 0f, 0);
        }
    }

    private void Step()
    {
        while (_script.Count > 0)
        {
            var top = _script.Peek();
            if (!top.MoveNext())
            {
                _script.Pop();
                if (_script.Count == 0)
                    Stop();
                continue;
            }

            if (top.Current is IEnumerable inner)
            {
                _script.Push(inner.GetEnumerator());
                continue;
            }

            return;
        }
    }

    // From just over 0 to 1 in this many ticks. Each turn of the loop has to wait for its own
    private static IEnumerable<float> Take(int ticks)
    {
        for (var i = 1; i <= ticks; i++)
            yield return i / (float)ticks;
    }

    private IEnumerable Wait(int ticks)
    {
        for (var i = 0; i < ticks; i++)
            yield return null;
    }

    // From here on it can't be skipped anymore
    private void Live() => CanSkip = _skipping = false;

    #endregion

    #region What the scripts are written with

    private static float Smooth(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Between(float t, float from, float to) => MathHelper.Clamp((t - from) / (to - from), 0f, 1f);

    // Whether this tick is the one when something happens, in a turn of so many
    private static bool On(float t, float when, int ticks) => t >= when && t - 1f / ticks < when;

    private static Vector3 Along(Vector3[] way, float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f) * (way.Length - 1);
        var i = Math.Min((int)t, way.Length - 2);
        return Vector3.CatmullRom(way[Math.Max(0, i - 1)], way[i], way[i + 1], way[Math.Min(way.Length - 1, i + 2)], t - i);
    }

    private float Now => Hall.Time * 60f;

    private void Sound(string what, float volume = 1f, float pitch = 0f) => Cues.Add(new Cue(CueKind.Sound, what, volume, pitch));

    private void Bend(CueKind kind, float strength = 1f)
    {
        if (!Calm && !(Mild && kind == CueKind.Negative))
            Cues.Add(new Cue(kind, null, strength, 0f, _to));
    }

    private void Jolt(float strength)
    {
        if (!Calm)
            _shake = Math.Max(_shake, strength);
    }

    private void Flash(float strength = 1f, float fades = 0.08f)
    {
        if (!Calm && !Mild)
            (White, _whiteFades) = (strength, fades);
    }

    // Everything stops for an instant when something hits hard
    private void Hold(int ticks) => _freeze = Math.Max(_freeze, ticks);

    private void Say(string line) => (Line, LineAge) = (line, 0f);

    private void Call(string shout) => (Shout, ShoutAge) = (shout, 0f);

    // What's being asked, where it can always be read. Nothing is asked of those who only watch
    private void Tell(string guide, Key key = Key.Jump)
    {
        if (Demand == Demand.Automatic)
            return;
        (Guide, GuideKey, GuideAge) = (guide, key, 0f);
        Line = null;
    }

    private void Cut(Vector3 at, Vector3 to, float wide = 1f) => (_at, _to, _wide, _tilt) = (at, to, wide, 0f);

    private void Glide(Vector3 at, Vector3 to, float by)
    {
        _at = Vector3.Lerp(_at, at, by);
        _to = Vector3.Lerp(_to, to, by);
    }

    /// <summary>
    ///     The eye of the scene right now.
    /// </summary>
    /// <param name="aspect">How many times wider than tall the screen is.</param>
    public Eye Eye(float aspect)
    {
        const float tall = 720f;
        var (at, to) = (_at, _to);
        var tilt = _tilt;
        if (!Calm)
        {
            // Held by hand, never quite still
            var t = Ticks / 60f;
            var hand = new Vector3(MathF.Sin(t * 1.3f) + 0.5f * MathF.Sin(t * 2.9f + 1f), MathF.Sin(t * 1.7f + 2f) + 0.5f * MathF.Sin(t * 3.7f), 0f) * (2.6f * (1f - _still));
            at += hand;
            to += hand * 0.4f;
            var shake = _shake * (1f - 0.88f * _still);
            if (shake > 0f)
            {
                float a = GUI.TurnBased.BattlePaint.Hash(Ticks * 3) - 0.5f, b = GUI.TurnBased.BattlePaint.Hash(Ticks * 5 + 1) - 0.5f, c = GUI.TurnBased.BattlePaint.Hash(Ticks * 7 + 2) - 0.5f;
                at += new Vector3(a, b, 0f) * 46f * shake;
                to += new Vector3(b, a, 0f) * 60f * shake;
                tilt += c * 0.05f * shake;
            }
        }

        return new Eye { At = at, To = to, Free = true, Tilt = tilt, View = new Vector2(tall * aspect, tall) * _wide, Away = Depth.Eye.Usual };
    }

    private Actor Cast(string who, Vector3 at, bool right, float size = 1f)
    {
        var actor = new Actor { Who = who, At = at, Right = right, Size = who == Own.Who ? size * OwnSize : size, Since = Now };
        Hall.Actors.Add(actor);
        return actor;
    }

    private Prompt Ask(Key key, Vector3 at, float ticks, float size = 1f, int needed = 0)
    {
        var prompt = new Prompt { Key = key, At = at, Length = ticks, Size = size, Needed = needed, Demand = Demand };
        Prompts.Add(prompt);
        Sound("Ask", 0.6f);
        return prompt;
    }

    private void Judged(Prompt prompt)
    {
        Sound(prompt.Verdict switch { Verdict.Perfect => "Perfect", Verdict.Good => "Good", _ => "Miss" });
        if (prompt.Verdict == Verdict.Perfect)
            Flash(0.35f, 0.05f);
    }

    // Two halves of stone shut over the screen, and the place changes behind them
    private IEnumerable Shut()
    {
        Sound("Shut");
        foreach (var t in Take(11))
        {
            Wipe = t * t;
            yield return null;
        }

        Jolt(0.5f);
        yield return Wait(6);
    }

    private IEnumerable Open()
    {
        foreach (var t in Take(16))
        {
            Wipe = 1f - Smooth(t);
            yield return null;
        }
    }

    #endregion
}
