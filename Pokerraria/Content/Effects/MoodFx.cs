using Microsoft.Xna.Framework.Graphics;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;

namespace Pokerraria.Content.Effects;

/// <summary>
///     What lasts in a battle: how each side is, the weather and the ground. It's told how things are, and makes them come
///     and go; the looks are in <see cref="MoodPaint" />. Nothing here knows about the game.
/// </summary>
internal sealed class MoodFx
{
    public enum Ailment : byte { None, Burn, Poison, BadPoison, Paralysis, Sleep, Freeze }

    public enum Climate : byte { None, Rain, Downpour, Sun, Sand, Snow, Hail }

    public enum Ground : byte { None, Electric, Grassy, Misty, Psychic }

    /// <summary>
    ///     What a side can have around it, all at once if need be.
    /// </summary>
    [Flags]
    public enum Cover : ushort { None = 0, Reflect = 1, LightScreen = 2, Safeguard = 4, Mist = 8, Tailwind = 16, Stones = 32, Spikes = 64, ToxicSpikes = 128, Web = 256, Vines = 512, Daze = 1024, Focus = 2048 }

    private const int Covers = 12, Stats = 7;

    /// <summary>
    ///     One of the two sides.
    /// </summary>
    public sealed class Body
    {
        public Vector2 Feet; // In the world
        public float Radius = 34f, Tall = 48f;
        public int Way = 1; // Where the other one is
        public bool On; // There's a Pokémon standing there

        /// <summary>
        ///     The stage of each stat, in the order of <see cref="MoodPaint.Stats" />.
        /// </summary>
        public readonly int[] Stages = new int[Stats];

        public Ailment Ill;
        public Cover Has;

        internal readonly float[] Belt = new float[Stats], Shown = new float[Covers];
        internal readonly int[] BeltStages = new int[Stats];
        internal Ailment Sick;
        internal float Sickness, Struck, Seen;
        internal int Drains;

        public Vector2 Head => Feet - new Vector2(0f, Tall + 4f);

        public Vector2 Middle => Feet - new Vector2(0f, Tall * 0.5f);

        internal float this[Cover cover] => Shown[System.Numerics.BitOperations.Log2((uint)cover)];
    }

    private sealed class Pop
    {
        public Body Who;
        public int Stat, By, Place, Of, Seed;
        public float Age;
    }

    private struct Spark
    {
        public Vector2 From, To;
        public int Seed;
        public float Age;
        public Color Color;
    }

    public readonly Body Own = new(), Foe = new();
    public readonly Motes Motes = new(460);
    public Climate Weather;
    public Ground Floor;

    /// <summary>
    ///     How strong the weather looks: less of it when the world already shows the same one.
    /// </summary>
    public float WeatherStrength = 1f;

    /// <summary>
    ///     What the screen shows, in the world.
    /// </summary>
    public Rectangle View;

    /// <summary>
    ///     The middle of the arena, on its floor, and how far it goes to each side.
    /// </summary>
    public Vector2 Middle;

    public float Half = 330f;

    /// <summary>
    ///     Where the ground starts, up from its middle, and where it ends, down from it: a court is seen a little from above.
    /// </summary>
    public float Far, Near = MoodPaint.Lip;

    /// <summary>
    ///     Fewer things flying around.
    /// </summary>
    public bool Calm;

    private readonly List<Pop> _pops = [];
    private readonly List<Spark> _sparks = [];
    private Climate _sky;
    private Ground _floor;
    private float _skyShown, _floorShown;
    private int _ticks, _seeds;

    private readonly Random _dice = new();

    private float Roll(float from, float to) => from + (to - from) * _dice.NextSingle();

    public bool Any => _pops.Count > 0 || Motes.Count > 0 || _sparks.Count > 0 || _skyShown > 0f || _floorShown > 0f || Lives(Own) || Lives(Foe);

    private static bool Lives(Body who)
    {
        if (who.Sickness > 0f)
            return true;
        foreach (var one in who.Belt)
            if (one > 0f)
                return true;
        foreach (var one in who.Shown)
            if (one > 0f)
                return true;
        return false;
    }

    public void Clear()
    {
        _pops.Clear();
        _sparks.Clear();
        Motes.Clear();
        (_skyShown, _floorShown, _sky, _floor, Weather, Floor) = (0f, 0f, Climate.None, Ground.None, Climate.None, Ground.None);
        foreach (var who in (ReadOnlySpan<Body>)[Own, Foe])
            Forget(who, true);
    }

    /// <summary>
    ///     Another one takes its place: what was only the last one's goes with it.
    /// </summary>
    public void Forget(Body who, bool all = false)
    {
        Array.Clear(who.Belt);
        Array.Clear(who.Stages);
        (who.Ill, who.Sick, who.Sickness, who.Drains) = (Ailment.None, Ailment.None, 0f, 0);
        _pops.RemoveAll(pop => pop.Who == who);
        if (!all)
        {
            who.Shown[9] = who.Shown[10] = who.Shown[11] = 0f;
            return;
        }

        (who.Has, who.On, who.Struck, who.Seen) = (Cover.None, false, 0f, 0f);
        Array.Clear(who.Shown);
    }

    #region What happens

    /// <summary>
    ///     Its stats change by these many stages.
    /// </summary>
    public void Change(Body who, ReadOnlySpan<int> by)
    {
        var of = 0;
        foreach (var one in by)
            of += one != 0 ? 1 : 0;
        var place = 0;
        for (var stat = 0; stat < by.Length; stat++)
        {
            if (by[stat] != 0)
                _pops.Add(new Pop { Who = who, Stat = stat, By = by[stat], Place = place++, Of = of, Seed = ++_seeds });
        }

        if (Calm)
            return;
        for (var stat = 0; stat < by.Length; stat++)
        {
            for (var i = 0; i < 5 && by[stat] < 0; i++)
            {
                Motes.Add(new Mote
                {
                    Look = Look.Puff, At = who.Feet + new Vector2(Roll(-1f, 1f) * who.Radius, -Roll(0.2f, 1f) * who.Tall), Move = new Vector2(Roll(-0.4f, 0.4f), Roll(0.5f, 1.3f)), Length = Roll(26f, 44f), Size = 1.6f,
                    Color = P.Mix(MoodPaint.Low, new Color(40, 34, 90), 0.6f) * 0.8f, Age = -Roll(0f, 12f), Seed = (byte)_dice.Next(256)
                });
            }
        }
    }

    /// <summary>
    ///     A condition takes hold of it.
    /// </summary>
    public void Catch(Body who, Ailment what)
    {
        var (look, many, color, light) = what switch
        {
            Ailment.Burn => (Look.Flame, 26, new Color(255, 150, 54), true),
            Ailment.Poison => (Look.Bubble, 22, new Color(218, 140, 255), false),
            Ailment.BadPoison => (Look.Bubble, 30, new Color(176, 76, 255), false),
            Ailment.Paralysis => (Look.Star, 18, new Color(255, 236, 110), true),
            Ailment.Sleep => (Look.Puff, 12, new Color(176, 168, 255), false),
            Ailment.Freeze => (Look.Flake, 26, new Color(206, 240, 255), true),
            _ => (Look.Star, 0, Color.White, true)
        };
        for (var i = 0; i < (Calm ? many / 3 : many); i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / many);
            var out_ = what is Ailment.Freeze or Ailment.Sleep ? -0.7f : 1.5f;
            Motes.Add(new Mote
            {
                Look = look, At = who.Middle + new Vector2(cos * who.Radius * (out_ > 0f ? 0.7f : 1.5f), sin * who.Tall * (out_ > 0f ? 0.4f : 0.8f)), Move = new Vector2(cos * out_ * Roll(0.6f, 1.4f), sin * out_ - Roll(0.1f, 0.9f)), Drag = 0.96f,
                Length = Roll(26f, 52f), Size = look == Look.Bubble ? Roll(1f, 2f) : 2f, Color = P.Mix(color, Color.White, Roll(0f, 0.4f)), Light = light, Sway = look == Look.Bubble ? 0.5f : 0f, Spin = 0.1f, Age = -Roll(0f, 8f), Seed = (byte)_dice.Next(256)
            });
        }

        if (what == Ailment.Paralysis)
        {
            for (var i = 0; i < 7; i++)
                Bolt(who, 0.9f, i * 3f);
        }
    }

    /// <summary>
    ///     The ice around it breaks.
    /// </summary>
    private void Shatter(Body who)
    {
        for (var i = 0; i < (Calm ? 8 : 26); i++)
        {
            var way = Effects.Motes.Turn(new Vector2(Roll(1.4f, 4.6f), 0f), Roll(-MathHelper.Pi, 0f));
            Motes.Add(new Mote
            {
                Look = Look.Crystal, At = who.Middle + new Vector2(Roll(-0.8f, 0.8f) * who.Radius, Roll(-0.5f, 0.5f) * who.Tall), Move = way, Fall = 0.16f, Floor = who.Feet.Y + Roll(0f, 8f), Length = Roll(40f, 74f), Size = Roll(1f, 2f), Spin = 0.2f,
                Color = P.Mix(new Color(150, 214, 255), Color.White, Roll(0f, 0.6f)), Seed = (byte)_dice.Next(256)
            });
        }
    }

    /// <summary>
    ///     A blow gets to it: the walls in front light up.
    /// </summary>
    public void Strike(Body who) => who.Struck = 1f;

    /// <summary>
    ///     The seeds around it send what they took to the other one.
    /// </summary>
    public void Drain(Body from) => from.Drains = 30;

    private void Bolt(Body who, float wide, float wait)
    {
        var a = who.Middle + new Vector2(Roll(-wide, wide) * who.Radius, Roll(-0.55f, 0.5f) * who.Tall);
        var b = who.Middle + new Vector2(Roll(-wide, wide) * who.Radius, Roll(-0.55f, 0.5f) * who.Tall);
        if (Vector2.DistanceSquared(a, b) < 300f)
            b += new Vector2(20f, -14f);
        _sparks.Add(new Spark { From = a, To = b, Seed = ++_seeds, Age = -wait, Color = _dice.Next(3) == 0 ? new Color(190, 226, 255) : new Color(255, 230, 80) });
    }

    #endregion

    private static float Step(float value, float target, float step) => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    /// <summary>
    ///     One tick.
    /// </summary>
    /// <param name="open">Whether the battle is on.</param>
    public void Update(bool open)
    {
        _ticks++;
        for (var i = _pops.Count - 1; i >= 0; i--)
        {
            if (++_pops[i].Age > MoodPaint.ChangeLength + _pops[i].Place * 3f)
                _pops.RemoveAt(i);
        }

        for (var i = _sparks.Count - 1; i >= 0; i--)
        {
            var spark = _sparks[i];
            spark.Age++;
            _sparks[i] = spark;
            if (spark.Age > 10f)
                _sparks.RemoveAt(i);
        }

        // One weather gives way to the next
        var sky = open ? Weather : Climate.None;
        _skyShown = Step(_skyShown, sky == _sky && sky != Climate.None ? 1f : 0f, sky == _sky ? 1f / 50f : 1f / 22f);
        if (_skyShown <= 0f)
            _sky = sky;
        var floor = open ? Floor : Ground.None;
        _floorShown = Step(_floorShown, floor == _floor && floor != Ground.None ? 1f : 0f, floor == _floor ? 1f / 46f : 1f / 20f);
        if (_floorShown <= 0f)
            _floor = floor;

        foreach (var who in (ReadOnlySpan<Body>)[Own, Foe])
        {
            var on = open && who.On;
            who.Seen = Step(who.Seen, on ? 1f : 0f, 1f / 12f);
            who.Struck = Math.Max(0f, who.Struck - 1f / 18f);
            for (var stat = 0; stat < Stats; stat++)
            {
                if (who.Stages[stat] != 0)
                    who.BeltStages[stat] = who.Stages[stat];
                who.Belt[stat] = Step(who.Belt[stat], on && who.Stages[stat] != 0 ? 1f : 0f, 1f / 20f);
            }

            for (var i = 0; i < Covers; i++)
            {
                // Vines, dizziness and focus are the Pokémon's own; the rest is its side's
                var there = open && ((int)who.Has & 1 << i) != 0 && (i < 9 || who.On);
                who.Shown[i] = Step(who.Shown[i], there ? 1f : 0f, there ? 1f / 40f : 1f / 24f);
            }

            var ill = on ? who.Ill : Ailment.None;
            if (ill != who.Sick)
            {
                if (who.Sick == Ailment.Freeze && who.Sickness > 0.5f)
                {
                    Shatter(who);
                    who.Sickness = 0f;
                }

                who.Sickness = Step(who.Sickness, 0f, 1f / 14f);
                if (who.Sickness <= 0f)
                    who.Sick = ill;
            }
            else if (ill != Ailment.None)
                who.Sickness = Step(who.Sickness, 1f, 1f / 26f);

            if (open)
                Breathe(who);
        }

        Motes.Update();
    }

    // The small things that keep coming out of it
    private void Breathe(Body who)
    {
        var every = Calm ? 3 : 1;
        if (who.Sickness > 0.3f)
        {
            switch (who.Sick)
            {
                case Ailment.Burn when _ticks % (3 * every) == 0:
                    Motes.Add(new Mote
                    {
                        Look = Look.Flame, At = Inside(who, 0.8f, 0f, 0.8f), Move = new Vector2(Roll(-0.2f, 0.2f), -Roll(0.6f, 1.3f)), Length = Roll(18f, 32f), Size = _dice.Next(3) == 0 ? 2f : 1.3f, Color = P.Mix(new Color(255, 116, 36), new Color(255, 222, 110), Roll(0f, 1f)), Light = true,
                        Seed = (byte)_dice.Next(256)
                    });
                    if (_ticks % 9 == 0)
                        Motes.Add(new Mote { Look = Look.Dot, At = Inside(who, 1f, 0.2f, 0.9f), Move = new Vector2(Roll(-0.5f, 0.5f), -Roll(1f, 2.2f)), Length = Roll(24f, 40f), Size = 2f, Sway = 0.4f, Color = new Color(255, 176, 70), Light = true, Seed = (byte)_dice.Next(256) });
                    break;
                case Ailment.Poison or Ailment.BadPoison when _ticks % ((who.Sick == Ailment.Poison ? 9 : 5) * every) == 0:
                    var bad = who.Sick == Ailment.BadPoison;
                    Motes.Add(new Mote
                    {
                        Look = Look.Bubble, At = Inside(who, 0.85f, 0.25f, 0.95f), Move = new Vector2(0f, -Roll(0.3f, 0.9f)), Sway = 0.35f, Length = Roll(30f, 52f), Size = Roll(0.9f, bad ? 2f : 1.5f), Color = P.Mix(bad ? new Color(176, 76, 255) : new Color(218, 140, 255), Color.White, Roll(0f, 0.4f)),
                        Seed = (byte)_dice.Next(256)
                    });
                    if (bad && _ticks % 15 == 0)
                        Motes.Add(new Mote { Look = Look.Drop, At = Inside(who, 0.7f, 0.3f, 0.7f), Fall = 0.12f, Floor = who.Feet.Y + 4f, Length = 50f, Size = 1.5f, Color = new Color(168, 74, 236), Seed = (byte)_dice.Next(256) });
                    break;
                case Ailment.Paralysis when _ticks % (30 * every) is var beat && beat % 4 == 0 && beat < 18:
                    Bolt(who, 0.8f, 0f);
                    if (beat == 0)
                        Motes.Add(new Mote { Look = Look.Star, At = Inside(who, 0.8f, 0.2f, 0.9f), Length = 18f, Size = 2f, Color = new Color(255, 240, 150), Light = true, Seed = (byte)_dice.Next(256) });
                    break;
                case Ailment.Freeze when _ticks % (13 * every) == 0:
                    Motes.Add(new Mote { Look = Look.Star, At = Inside(who, 1f, 0f, 1f), Length = Roll(20f, 34f), Size = 2f, Color = Color.White, Light = true, Seed = (byte)_dice.Next(256) });
                    Motes.Add(new Mote { Look = Look.Puff, At = who.Feet + new Vector2(Roll(-1.1f, 1.1f) * who.Radius, 2f), Move = new Vector2(Roll(-0.5f, 0.5f), -0.1f), Length = 46f, Size = 1.6f, Color = new Color(206, 232, 255) * 0.5f, Seed = (byte)_dice.Next(256) });
                    break;
            }
        }

        if (who[Cover.Mist] > 0.2f && _ticks % (5 * every) == 0)
            Motes.Add(new Mote { Look = Look.Puff, At = who.Feet + new Vector2(Roll(-1.5f, 1.5f) * who.Radius, Roll(-14f, 6f)), Move = new Vector2(Roll(-0.4f, 0.4f), -Roll(0f, 0.25f)), Length = Roll(44f, 70f), Size = 2f, Color = new Color(222, 238, 255) * 0.55f, Seed = (byte)_dice.Next(256) });
        if (who[Cover.ToxicSpikes] > 0.9f && _ticks % (26 * every) == 0)
            Motes.Add(new Mote { Look = Look.Bubble, At = who.Feet + new Vector2(Roll(-1f, 1f) * who.Radius, 2f), Move = new Vector2(0f, -0.5f), Sway = 0.3f, Length = 34f, Size = 1f, Color = new Color(190, 90, 250), Seed = (byte)_dice.Next(256) });
        if (who[Cover.Tailwind] > 0.5f && _ticks % (16 * every) == 0)
            Motes.Add(new Mote { Look = Look.Leaf, At = who.Feet + new Vector2(-who.Way * Roll(110f, 170f), -Roll(0.1f, 1.2f) * who.Tall), Move = new Vector2(who.Way * Roll(4f, 6.5f), Roll(-0.4f, 0.2f)), Sway = 0.3f, Spin = 0.25f, Length = 60f, Size = 1.6f, Color = new Color(150, 216, 120), Seed = (byte)_dice.Next(256) });
        if (who[Cover.Focus] > 0.8f && _ticks % (13 * every) == 0)
            Motes.Add(new Mote { Look = Look.Line, At = who.Feet + new Vector2(Roll(-1.05f, 1.05f) * who.Radius, Roll(-6f, 4f)), Move = new Vector2(0f, -Roll(0.9f, 1.9f)), Drag = 0.985f, Length = Roll(22f, 38f), Size = 2f, Color = new Color(255, 214, 120) * 0.8f, Light = true });
        if (who.Drains > 0 && who.Drains-- % 2 == 0)
            Elements.Drain(Motes, Elements.Grass, who.Middle, (who == Own ? Foe : Own).Middle);

        // Whoever got a lot stronger can't hide it
        int best = 0, all = 0;
        for (var stat = 0; stat < Stats; stat++)
        {
            all += Math.Max(0, who.Stages[stat]);
            if (who.Stages[stat] > who.Stages[best])
                best = stat;
        }

        if (who.Seen > 0.5f && all >= 2 && _ticks % (Math.Max(2, 9 - all) * every) == 0)
            Motes.Add(new Mote { Look = Look.Line, At = who.Feet + new Vector2(Roll(-1.05f, 1.05f) * who.Radius, Roll(-6f, 4f)), Move = new Vector2(0f, -Roll(1.2f, 2.6f)), Drag = 0.985f, Length = Roll(20f, 34f), Size = 2f, Color = P.Mix(MoodPaint.Stats[best], Color.White, 0.25f), Light = true });
    }

    private Vector2 Inside(Body who, float wide, float low, float high) => who.Feet + new Vector2(Roll(-wide, wide) * who.Radius, -Roll(low, high) * who.Tall);

    private static readonly Color Gold = new(255, 186, 96), Violet = new(150, 150, 255), Mint = new(96, 236, 190), Venom = new(196, 96, 255), Iron = new(206, 214, 236);

    /// <summary>
    ///     What goes behind the Pokémon, in the world's pixels.
    /// </summary>
    public void DrawBehind(SpriteBatch batch, float time)
    {
        MoodPaint.Near = Near;
        Sky(batch, time, false);
        if (_floorShown > 0f)
            MoodPaint.Ground(batch, Middle, Far, Half, _floor, _floorShown, time, false);
        foreach (var who in (ReadOnlySpan<Body>)[Own, Foe])
        {
            var from = who.Feet + new Vector2(who.Way * 170f, -70f);
            MoodPaint.Web(batch, who.Feet, who.Radius, who[Cover.Web], time);
            MoodPaint.Dome(batch, who.Feet, who.Radius + 26f, who.Tall + 34f, Mint, who[Cover.Safeguard], time, false);
            MoodPaint.Wind(batch, who.Feet, who.Way, who.Tall, who[Cover.Tailwind], time, false);
            MoodPaint.Stones(batch, who.Feet, from, who.Radius, who.Tall, who[Cover.Stones], time, false);
            MoodPaint.Vines(batch, who.Feet, who.Radius, who.Tall, who[Cover.Vines], time, false);
            MoodPaint.Daze(batch, who.Head, who.Radius, who[Cover.Daze], time, false);
            MoodPaint.Focus(batch, who.Feet, who.Radius, who.Tall, who.Way, who[Cover.Focus], time, false);
            MoodPaint.Belt(batch, who.Feet, who.Radius, who.BeltStages, who.Belt, time, false);
            if (who.Sick == Ailment.Burn)
                PowerPaint.Glow(batch, who.Middle, who.Radius * 2f, new Color(255, 120, 40), who.Sickness * (0.3f + 0.08f * MathF.Sin(time * 11f)));
        }

        foreach (var pop in _pops)
            if (pop.Place == 0)
                MoodPaint.Surge(batch, pop.Who.Feet, pop.Who.Radius, pop.Who.Tall, pop.By > 0 ? MoodPaint.Stats[pop.Stat] : MoodPaint.Low, pop.By > 0, pop.Age, pop.Seed, false);
    }

    /// <summary>
    ///     What goes in front of the Pokémon, in the world's pixels.
    /// </summary>
    public void DrawFront(SpriteBatch batch, float time)
    {
        MoodPaint.Near = Near;
        foreach (var who in (ReadOnlySpan<Body>)[Own, Foe])
        {
            var from = who.Feet + new Vector2(who.Way * 170f, -70f);
            MoodPaint.Vines(batch, who.Feet, who.Radius, who.Tall, who[Cover.Vines], time, true);
            MoodPaint.Barbs(batch, who.Feet, from, who.Way, who.Radius, Iron, 0, who[Cover.Spikes], time);
            MoodPaint.Barbs(batch, who.Feet, from, who.Way, who.Radius, Venom, 1, who[Cover.ToxicSpikes], time + 3f);
            MoodPaint.Stones(batch, who.Feet, from, who.Radius, who.Tall, who[Cover.Stones], time, true);
            if (who.Sick == Ailment.Freeze)
                MoodPaint.Block(batch, who.Feet + new Vector2(0f, 3f), who.Radius, who.Tall, who.Sickness, time);
            MoodPaint.Belt(batch, who.Feet, who.Radius, who.BeltStages, who.Belt, time, true);
            MoodPaint.Dome(batch, who.Feet, who.Radius + 26f, who.Tall + 34f, Mint, who[Cover.Safeguard], time, true);
            MoodPaint.Wind(batch, who.Feet, who.Way, who.Tall, who[Cover.Tailwind], time, true);
            var wall = who.Feet + new Vector2(who.Way * (who.Radius + 26f), 6f);
            MoodPaint.Wall(batch, wall, who.Way, who.Tall + 30f, Gold, true, who[Cover.Reflect], who.Struck, time);
            MoodPaint.Wall(batch, wall + new Vector2(who.Way * 24f, 3f), who.Way, who.Tall + 30f, Violet, false, who[Cover.LightScreen], who.Struck, time + 0.8f);
        }

        foreach (var spark in _sparks)
            if (spark.Age >= 0f)
                MoodPaint.Spark(batch, spark.From, spark.To, spark.Seed * 5 + (int)(spark.Age / 3f), spark.Color, 1f - spark.Age / 11f);
        Motes.Draw(batch);

        foreach (var who in (ReadOnlySpan<Body>)[Own, Foe])
        {
            MoodPaint.Daze(batch, who.Head, who.Radius, who[Cover.Daze], time, true);
            MoodPaint.Focus(batch, who.Feet, who.Radius, who.Tall, who.Way, who[Cover.Focus], time, true);
            if (who.Sick == Ailment.Sleep)
                MoodPaint.Dreams(batch, who.Head, who.Feet + new Vector2(who.Way * who.Radius * 0.5f, -who.Tall * 0.55f), who.Way, who.Sickness, time);
            else if (who.Sick is Ailment.Poison or Ailment.BadPoison)
                MoodPaint.Venom(batch, who.Head, who.Sick == Ailment.BadPoison, who.Sickness, time);
        }

        if (_floorShown > 0f)
            MoodPaint.Ground(batch, Middle, Far, Half, _floor, _floorShown, time, true);
        Sky(batch, time, true);
        foreach (var pop in _pops)
        {
            if (pop.Place == 0)
                MoodPaint.Surge(batch, pop.Who.Feet, pop.Who.Radius, pop.Who.Tall, pop.By > 0 ? MoodPaint.Stats[pop.Stat] : MoodPaint.Low, pop.By > 0, pop.Age, pop.Seed, true);
            MoodPaint.Change(batch, pop.Who.Head, pop.Who.Middle, pop.Stat, pop.By, pop.Age, pop.Place, pop.Of);
        }
    }

    private void Sky(SpriteBatch batch, float time, bool front)
    {
        var shown = _skyShown * WeatherStrength;
        if (shown <= 0f)
            return;
        switch (_sky)
        {
            case Climate.Rain or Climate.Downpour:
                MoodPaint.Rain(batch, View, Middle.Y, shown, _sky == Climate.Rain ? 1f : 1.9f, time, front);
                break;
            case Climate.Sun:
                MoodPaint.Sun(batch, View, Middle.Y, shown, time, front);
                break;
            case Climate.Sand:
                MoodPaint.Sand(batch, View, Middle.Y, shown, time, front);
                break;
            case Climate.Snow or Climate.Hail:
                MoodPaint.Snow(batch, View, Middle.Y, Far, shown, _sky == Climate.Hail, time, front);
                break;
        }
    }
}
