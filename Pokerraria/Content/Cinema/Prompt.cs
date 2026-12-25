namespace Pokerraria.Content.Cinema;

/// <summary>
///     The keys a scene can ask for. They're the ones each player moves with, whatever they are.
/// </summary>
internal enum Key : byte { Up, Down, Left, Right, Jump }

internal enum Verdict : byte { Waiting, Perfect, Good, Miss }

/// <summary>
///     How much the scenes ask of whoever plays: the right moment, a wide one, or nothing at all.
/// </summary>
internal enum Demand : byte { Normal, Easy, Automatic }

/// <summary>
///     A key to press at the right moment, or to hammer until something gives in. Only the rules: how it looks is in
///     <see cref="CinemaPaint" />.
/// </summary>
internal sealed class Prompt
{
    public Key Key;
    public Vector3 At; // Where it is in the scene
    public float Size = 1f;

    /// <summary>
    ///     Ticks until the right moment. For those to be hammered, how long there is.
    /// </summary>
    public float Length;

    /// <summary>
    ///     How many presses fill it. 0 for those with a right moment.
    /// </summary>
    public int Needed;

    /// <summary>
    ///     Someone pushes the other way: it starts half full, and it's lost if it empties. <see cref="Length" /> is then how
    ///     long there is to get ready before they start.
    /// </summary>
    public bool Tug
    {
        get => _tug;
        set => (_tug, Filled) = (value, value ? 0.5f : 0f);
    }

    private bool _tug;

    // Pressing while getting ready counts, but only up to here
    private const float HeadStart = 0.62f;

    public Demand Demand;

    public float Age { get; private set; }
    public float Filled { get; private set; }
    public float SincePress { get; private set; } = 99f;
    public Verdict Verdict { get; private set; }

    /// <summary>
    ///     How long ago it was judged.
    /// </summary>
    public float Since { get; private set; }

    /// <summary>
    ///     It was missed for being too soon.
    /// </summary>
    public bool Early { get; private set; }

    // Ticks around the right moment
    public float PerfectWithin => Demand == Demand.Normal ? 4f : 8f;

    public float GoodWithin => Demand == Demand.Normal ? 11f : 19f;

    public bool Judged => Verdict != Verdict.Waiting;

    public bool Won => Verdict is Verdict.Perfect or Verdict.Good;

    private void Judge(Verdict verdict, bool early = false) => (Verdict, Early, Since) = (verdict, early, 0f);

    /// <summary>
    ///     Someone pressed a key.
    /// </summary>
    /// <returns>Whether it was for this one.</returns>
    public bool Press(Key key)
    {
        if (Judged || Demand == Demand.Automatic)
            return false;
        if (Needed > 0)
        {
            if (key != Key)
                return false;
            SincePress = 0f;
            Filled += 1f / Needed;
            if (Tug)
            {
                if (Age < Length)
                    Filled = Math.Min(Filled, HeadStart);
                else if (Filled >= 1f)
                    Judge(Age - Length < 200f ? Verdict.Perfect : Verdict.Good);
            }
            else if (Filled >= 1f)
                Judge(Age < Length * 0.72f ? Verdict.Perfect : Verdict.Good);
            return true;
        }

        var off = Age - Length;
        // Long before it's time nothing counts, not even a mistake
        if (off < -GoodWithin - 16f)
            return false;
        if (key != Key)
        {
            if (Demand == Demand.Normal && off > -GoodWithin)
                Judge(Verdict.Miss);
            return true;
        }

        SincePress = 0f;
        off = MathF.Abs(off);
        if (off <= PerfectWithin)
            Judge(Verdict.Perfect);
        else if (off <= GoodWithin)
            Judge(Verdict.Good);
        else if (Demand == Demand.Normal)
            Judge(Verdict.Miss, true);
        return true;
    }

    /// <summary>
    ///     One tick.
    /// </summary>
    public void Update()
    {
        SincePress++;
        if (Judged)
        {
            Since++;
            return;
        }

        Age++;
        if (Tug)
            PushBack();
        else if (Needed > 0)
        {
            // It slips back while nobody pushes
            Filled = Math.Max(0f, Filled - (Demand == Demand.Normal ? 0.0012f : 0.0005f));
            if (Demand == Demand.Automatic)
            {
                Filled = Math.Min(1f, Age / (Length * 0.8f));
                if (Age % 7f == 0f)
                    SincePress = 0f;
                if (Filled >= 1f)
                    Judge(Verdict.Good);
            }
            else if (Age >= Length)
                Judge(Verdict.Miss);
        }
        else if (Demand == Demand.Automatic)
        {
            if (Age >= Length)
            {
                SincePress = 0f;
                Judge(Verdict.Good);
            }
        }
        else if (Age - Length > GoodWithin)
            Judge(Verdict.Miss);
    }

    // Whoever is on the other side pushes a little harder all the time, so it always ends
    private void PushBack()
    {
        var seconds = (Age - Length) / 60f;
        if (Demand == Demand.Automatic)
        {
            if (Age % 8f == 0f)
                SincePress = 0f;
            if (seconds <= 0f)
                return;
            Filled += 0.0032f;
            if (Filled >= 1f)
                Judge(Verdict.Good);
            return;
        }

        if (seconds <= 0f)
            return;
        Filled -= (0.15f + 0.012f * seconds + 0.12f * Math.Max(0f, seconds - 6f)) / 60f * (Demand == Demand.Normal ? 1f : 0.45f);
        if (Filled <= 0f)
            Judge(Verdict.Miss);
    }
}
