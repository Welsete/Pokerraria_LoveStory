using System.Collections;
using Pokerraria.Content.Depth;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Cinema;

// The moments of the fight against Onix that are won with the keys
internal sealed partial class GymShow
{
    private static readonly Vector3 FoeSpot = new(150f, -18f, 430f), Middle = new(20f, -18f, 430f);

    private const float FoeSize = 1.5f;

    private Color OwnLight => Elements.Light(Own.Type);

    // The end of every moment: back to the fight
    private IEnumerable Leave()
    {
        yield return Shut();
        Shown = false;
        Bars = 0f;
        Shout = Line = Title = Guide = null;
        Prompts.Clear();
        Hall.Ball = default;
        Hall.Capsule = default;
        Hall.Eyes = default;
        Hall.Rocks.Clear();
        Hall.Actors.Clear();
        Hall.Pace = 1f;
        yield return Open();
    }

    private IEnumerable Arrive()
    {
        yield return Shut();
        Shown = true;
        Bars = 0.62f; // More room to see what comes
        Hall.Actors.Clear();
        Hall.Rocks.Clear();
        (Outcome, Toll) = (Verdict.Waiting, 0);
    }

    #region From below

    /// <summary>
    ///     Onix comes from below the ground: jump before it gets there.
    /// </summary>
    /// <param name="cut">Whether it comes right after another scene, with its picture still on.</param>
    public IEnumerable Dive(bool cut)
    {
        if (cut)
            (Outcome, Toll, Bars) = (Verdict.Waiting, 0, 0.62f);
        else
            yield return Arrive();
        var own = Cast(Own.Who, new Vector3(-190f, -1.5f, 140f), true);
        var onix = Cast(Foe.Who, FoeSpot, false, FoeSize);
        Cut(new Vector3(-430f, -210f, -340f), new Vector3(20f, -130f, 330f));
        if (!cut)
            yield return Open();

        // Down it goes
        Say("Dive");
        onix.Do("Attack", Now, true);
        foreach (var t in Take(30))
        {
            Glide(new Vector3(-410f, -200f, -310f), new Vector3(20f, -120f, 320f), 0.03f);
            yield return null;
        }

        Sound("Dig");
        var broke = false;
        foreach (var t in Take(24))
        {
            onix.At = FoeSpot + new Vector3(-50f * t, -230f * t * (1f - t) + 470f * t * t * t, 0f);
            if (!broke && t > 0.5f)
            {
                broke = true;
                Slam(FoeSpot, 0.8f);
            }

            yield return null;
        }

        // Quiet, for a moment: it's down there somewhere
        onix.Hidden = true;
        Tell("Dive");
        var from = new Vector3(100f, 0f, 430f);
        foreach (var t in Take(48))
        {
            if ((int)(t * 48f) % 12 == 0)
            {
                Hall.Rise(from, 40f, 24f);
                Sound("Crack", 0.5f, -0.5f);
            }

            Glide(new Vector3(-400f, -190f, -290f), new Vector3(-20f, -115f, 290f), 0.04f);
            yield return null;
        }

        // The ground breaks all the way to whoever has to jump. The nearer, the slower
        Call("Jump");
        var ask = Ask(Key.Jump, own.At, 64f, 1.3f);
        var whole = 64f + ask.GoodWithin + 1f;
        for (var tick = 0; !ask.Judged; tick++)
        {
            var p = Math.Min(1f, tick / whole);
            var run = 1f - MathF.Pow(1f - p, 1.7f);
            var at = Vector3.Lerp(from, own.At + new Vector3(0f, 1.5f, 20f), run) + new Vector3(0f, 0f, MathF.Sin(run * 11f) * 46f * (1f - run));
            if (tick % 3 == 0)
            {
                Hall.Rise(at, 46f + 50f * run, 30f);
                Hall.Puff(at, 2, 34f, 5f);
                if (tick % 9 == 0)
                    Sound("Crack", 0.7f, -0.3f + 0.3f * run);
            }

            Jolt(0.18f + 0.3f * run);
            ask.At = own.At - new Vector3(0f, 150f, 0f);
            Glide(new Vector3(-360f, -170f, -250f), new Vector3(-110f, -110f, 230f), 0.03f);
            yield return null;
        }

        Shout = Guide = null;
        Outcome = ask.Verdict;
        yield return ask.Won ? Dodged(own, onix, ask.Verdict == Verdict.Perfect) : Caught(own, onix);
        yield return Wait(18);
        yield return Leave();
    }

    // Onix bursts out of the ground at a place
    private void Burst(Actor onix, Vector3 at)
    {
        onix.Hidden = false;
        onix.Do("Attack", Now, true);
        onix.At = at + new Vector3(0f, 260f, 0f);
        Hall.Burst(at, 40, 20f, 9f, new Vector3(0f, -9f, 0f));
        Hall.Puff(at, 14, 120f, 9f);
        Hall.Shine(at - new Vector3(0f, 60f, 60f), new Vector3(1.3f, 0.9f, 0.6f), 260f, 16f);
        for (var i = 0; i < 9; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 9f);
            Hall.Rise(at + new Vector3(cos * 90f, 0f, sin * 80f), 90f, 40f);
        }

        Sound("Burst");
        Jolt(1.1f);
        Flash(0.4f, 0.06f);
        Bend(CueKind.Wave);
    }

    private IEnumerable Dodged(Actor own, Actor onix, bool perfect)
    {
        var spot = own.At;
        own.Do("Hop", Now, true);
        Sound("Hop");
        var t = 0f;
        var came = -1f;
        while (t < 1f)
        {
            // It hangs in the air for a moment
            Hall.Pace = t is > 0.3f and < 0.5f && !Calm ? 0.24f : 1f;
            t += Hall.Pace / 58f;
            own.At = spot + new Vector3(-70f * t, -270f * 4f * t * (1f - t), -20f * t);
            if (came < 0f && t > 0.12f)
            {
                came = 0f;
                Burst(onix, spot + new Vector3(20f, 1.5f, 40f));
            }

            if (came >= 0f)
            {
                came = Math.Min(1f, came + Hall.Pace / 12f);
                onix.At = new Vector3(spot.X + 20f, spot.Y + 260f * (1f - GUI.TurnBased.BattlePaint.OutBack(came, 1.2f)), spot.Z + 40f);
            }

            Glide(new Vector3(-420f, -190f, -350f), new Vector3(-130f, Math.Min(-96f, own.At.Y * 0.86f), 200f), 0.12f * Math.Max(0.4f, Hall.Pace));
            if (perfect && t >= 0.55f)
                break;
            yield return null;
        }

        Hall.Pace = 1f;
        if (!perfect)
        {
            own.Do("Idle", Now);
            Hall.Puff(own.At, 5, 40f, 5f);
            Sound("Land", 0.8f);
            // It missed, and goes back down
            foreach (var u in Take(26))
            {
                onix.At.Y = spot.Y + 420f * u * u;
                yield return null;
            }

            onix.Hidden = true;
            yield break;
        }

        // From up there, straight down on its head
        own.Do("Attack", Now, true);
        own.Trail = 1f;
        Vector3 start = own.At, head = onix.At + new Vector3(-10f, -260f, -20f);
        foreach (var u in Take(9))
        {
            own.At = Vector3.Lerp(start, head, u * u);
            yield return null;
        }

        yield return Strike(onix, head, 1.1f);
        own.Trail = 0f;
        own.Do("Hop", Now, true);
        onix.Do("Hurt", Now);
        var fell = onix.At;
        foreach (var u in Take(34))
        {
            onix.At = Vector3.Lerp(fell, new Vector3(250f, -18f, 460f), u) - new Vector3(0f, 200f * 4f * u * (1f - u) * 0.6f, 0f);
            onix.Lean = 0.9f * MathF.Sin(u * MathF.PI);
            own.At = Vector3.Lerp(head, new Vector3(-210f, -1.5f, 130f), Smooth(u)) - new Vector3(0f, 90f * MathF.Sin(u * MathF.PI), 0f);
            Glide(new Vector3(-420f, -200f, -370f), new Vector3(10f, -90f, 300f), 0.09f);
            yield return null;
        }

        Slam(onix.At, 0.9f);
        Sound("Slam");
        own.Do("Idle", Now);
        yield return Dizzy(onix, 40);
    }

    // A blow of whoever plays, in the color of their type
    private IEnumerable Strike(Actor onix, Vector3 at, float size)
    {
        Hall.Hit(at, 2, OwnLight, size);
        Hall.Spray(at, Own.Type, 34, 9f);
        Hall.Burst(at, 10, 13f, 7f, new Vector3(3f, -2f, 0f));
        Sound("Hit");
        Jolt(1.2f);
        Flash(0.55f, 0.07f);
        Bend(CueKind.Wave, 1.1f);
        Hall.Cheer();
        onix.Glow = new Vector3(0.7f);
        Hold(7);
        yield return null;
        onix.Glow = default;
    }

    // Stars going around its head
    private IEnumerable Dizzy(Actor who, int ticks, float head = 290f)
    {
        who.Do("Hurt", Now);
        var around = MathHelper.Clamp(head * 0.24f, 26f, 70f);
        foreach (var t in Take(ticks))
        {
            who.Lean = 0.09f * MathF.Sin(t * 12f);
            if ((int)(t * ticks) % 5 == 0)
            {
                var a = t * 14f;
                Hall.Spray(who.At + new Vector3(MathF.Cos(a) * around, -head, MathF.Sin(a) * around * 0.6f), Elements.Electric, 1, 0.4f, default, 30f);
            }

            yield return null;
        }
    }

    private IEnumerable Caught(Actor own, Actor onix)
    {
        var spot = own.At;
        Burst(onix, spot + new Vector3(10f, 1.5f, 30f));
        own.Do("Hurt", Now);
        Hall.Hit(spot - new Vector3(0f, 60f, 0f), 1, Elements.Light(Elements.Ground), 1.1f);
        Sound("Hurt");
        Hold(5);
        yield return null;
        var came = 0f;
        foreach (var t in Take(54))
        {
            came = Math.Min(1f, came + 1f / 12f);
            onix.At = new Vector3(spot.X + 10f, spot.Y + 260f * (1f - GUI.TurnBased.BattlePaint.OutBack(came, 1.2f)), spot.Z + 30f);
            own.At = spot + new Vector3(-150f * t, -280f * 4f * t * (1f - t), -30f * t);
            own.Lean = -MathHelper.TwoPi * 1.5f * t;
            Glide(new Vector3(-440f, -190f, -350f), new Vector3(-190f, Math.Min(-96f, own.At.Y * 0.8f), 180f), 0.11f);
            yield return null;
        }

        own.Lean = 0f;
        Hall.Puff(own.At, 9, 70f, 7f);
        Hall.Burst(own.At, 6, 9f, 4f, new Vector3(0f, -2f, 0f));
        Sound("Land");
        Jolt(0.6f);
        foreach (var t in Take(18))
        {
            own.At.Y = -1.5f - 40f * 4f * t * (1f - t);
            onix.At.Y = spot.Y + 420f * t * t;
            yield return null;
        }

        onix.Hidden = true;
        own.Do("Idle", Now);
    }

    #endregion

    #region From above

    private static readonly Vector3 GuardSpot = new(-150f, -1.5f, 90f);

    // Where a rock comes to for each key: from above, low, from the left, from the right
    private static readonly Vector3[] Lanes = [new(0f, -230f, -10f), new(40f, -26f, -50f), new(-150f, -90f, -10f), new(150f, -90f, -20f)];

    /// <summary>
    ///     Onix throws rocks one after another: each has its key. The last one, huge, can be sent back.
    /// </summary>
    /// <param name="seed">Which keys come.</param>
    public IEnumerable Rain(int seed)
    {
        const int many = 5;
        yield return Arrive();
        var own = Cast(Own.Who, GuardSpot, true);
        Vector3 spot = new(230f, -18f, 480f);
        var onix = Cast(Foe.Who, spot, false, FoeSize);
        Cut(new Vector3(-380f, -250f, -500f), new Vector3(60f, -130f, 330f));
        yield return Open();

        // The rocks leave the ground
        Tune = Tune.Last;
        Say("Rain");
        onix.Do("SpAttack", Now);
        Cues.Add(new Cue(CueKind.Cry, Foe.Who, 0.9f, -0.2f));
        Sound("Rumble");
        var rocks = new List<BrockHall.Thrown>();
        for (var i = 0; i < many; i++)
        {
            var a = MathHelper.Lerp(-2.7f, -0.44f, i / (many - 1f));
            var over = spot + new Vector3(MathF.Cos(a) * 300f, -170f + MathF.Sin(a) * 190f, -10f - 20f * (i % 2));
            var rock = Hall.Throw(new Vector3(over.X, 40f, over.Z), over, 46f, 44f + 10f * GUI.TurnBased.BattlePaint.Hash(seed + i), 0f);
            Hall.Burst(new Vector3(over.X, -4f, over.Z), 7, 10f, 5f, new Vector3(0f, -4f, 0f));
            Hall.Puff(new Vector3(over.X, -4f, over.Z), 4, 50f, 6f);
            rocks.Add(rock);
        }

        foreach (var t in Take(46))
        {
            Jolt(0.4f * (1f - t));
            Glide(new Vector3(-360f, -240f, -470f), new Vector3(50f, -126f, 330f), 0.03f);
            yield return null;
        }

        foreach (var rock in rocks)
        {
            rock.Waits = true;
            rock.From = rock.To;
            rock.Age = 0f;
        }

        Tell("Rain");
        Call("Break");
        yield return Wait(50);

        // One after another, always sooner
        var flying = new List<(BrockHall.Thrown Rock, Prompt Ask, Key Key)>();
        var next = 0;
        var wait = 0f;
        var last = -1;
        var won = 0;
        var home = own.At;
        Vector3 to = home;
        var away = 0;
        while (next < many || flying.Count > 0)
        {
            if (next < many && --wait <= 0f)
            {
                var way = (int)(GUI.TurnBased.BattlePaint.Hash(seed * 31 + next * 7) * 4f) % 4;
                if (way == last)
                    way = (way + 1) % 4;
                last = way;
                var flies = 62f - 4f * next;
                var rock = rocks[next];
                (rock.Waits, rock.Age, rock.Flies, rock.Arc, rock.To) = (false, 0f, flies, 70f, GuardSpot + Lanes[way] + new Vector3(0f, 0f, -30f));
                onix.Do("Attack", Now, true);
                Sound("Throw", 0.8f, 0.08f * next);
                flying.Add((rock, Ask((Key)way, rock.At, flies, 0.85f), (Key)way));
                wait = 46f - 5f * next;
                next++;
            }

            for (var i = flying.Count - 1; i >= 0; i--)
            {
                var (rock, ask, key) = flying[i];
                ask.At = rock.At - new Vector3(0f, 0f, rock.Size);
                ask.Size = 0.8f + 0.35f * Math.Min(1f, ask.Age / ask.Length);
                if (!ask.Judged)
                    continue;
                flying.RemoveAt(i);
                if (ask.Won)
                {
                    won++;
                    // There in a blink, and it breaks
                    own.At = to = rock.At + new Vector3(0f, 40f, 30f);
                    away = 14;
                    own.Trail = 1f;
                    own.Do("Attack", Now, true);
                    Hall.Hit(rock.At, ask.Verdict == Verdict.Perfect ? 2 : 1, OwnLight, 0.8f);
                    Hall.Spray(rock.At, Own.Type, 16, 7f);
                    Hall.Shatter(rock, new Vector3(4f, -3f, 7f));
                    Sound("Shatter", 1f, 0.06f * won);
                    Jolt(0.7f);
                    Hall.Cheer(0.5f, 0.8f);
                    Hold(ask.Verdict == Verdict.Perfect ? 5 : 3);
                }
                else
                {
                    own.Do("Hurt", Now);
                    own.At = home + new Vector3(-50f, 0f, -20f);
                    away = 20;
                    Hall.Hit(own.At - new Vector3(0f, 50f, 0f), 1, Elements.Light(Elements.Rock), 0.9f);
                    Hall.Shatter(rock, new Vector3(-4f, -3f, -3f));
                    Sound("Hurt");
                    Jolt(0.9f);
                    Hold(4);
                }

                ask.At = rock.At;
            }

            if (away > 0 && --away == 0)
            {
                own.Do("Idle", Now);
                own.Trail = 0f;
            }

            own.At = Vector3.Lerp(own.At, home, away > 8 ? 0.02f : 0.16f);
            Glide(new Vector3(-350f, -236f, -460f), new Vector3(20f + (own.At.X - home.X) * 0.25f, -122f + (own.At.Y - home.Y) * 0.2f, 320f), 0.05f);
            yield return null;
        }

        // The big one
        Tell("Return");
        own.Trail = 0f;
        own.Do("Idle", Now);
        Sound("Rumble");
        onix.Do("SpAttack", Now);
        var huge = Hall.Throw(new Vector3(230f, 140f, 460f), new Vector3(230f, -520f, 460f), 44f, 105f, 0f);
        Hall.Burst(new Vector3(230f, -4f, 420f), 26, 18f, 8f, new Vector3(0f, -7f, 0f));
        foreach (var t in Take(44))
        {
            Jolt(0.5f);
            Glide(new Vector3(-370f, -190f, -480f), new Vector3(80f, -210f, 330f), 0.06f);
            yield return null;
        }

        Call("Return");
        (huge.From, huge.To, huge.Age, huge.Flies, huge.Arc) = (huge.To, home + new Vector3(60f, -190f, 40f), 0f, 72f, 60f);
        onix.Do("Attack", Now, true);
        Sound("Throw", 1f, -0.4f);
        var final = Ask(Key.Jump, huge.At, 72f, 1.35f);
        while (!final.Judged)
        {
            final.At = huge.At - new Vector3(0f, 0f, 100f);
            Glide(new Vector3(-390f, -210f, -500f), new Vector3(20f, -160f, 330f), 0.05f);
            yield return null;
        }

        Shout = Guide = null;
        if (final.Won)
        {
            own.Do("Attack", Now, true);
            own.Trail = 1f;
            own.At = huge.At + new Vector3(-70f, 50f, 0f);
            Hall.Hit(huge.At - new Vector3(60f, 0f, 60f), 2, OwnLight, 1.3f);
            Hall.Spray(huge.At, Own.Type, 30, 10f);
            Sound("Hit");
            Jolt(1.2f);
            Flash(0.6f, 0.07f);
            Hall.Cheer();
            Hold(9);
            yield return null;
            (huge.From, huge.To, huge.Age, huge.Flies, huge.Arc) = (huge.At, onix.At - new Vector3(0f, 190f, 20f), 0f, 20f, 20f);
            foreach (var t in Take(20))
            {
                Rush = 0.6f;
                Glide(new Vector3(-280f, -200f, -300f), new Vector3(130f, -190f, 420f), 0.12f);
                yield return null;
            }

            Rush = 0f;
            own.Trail = 0f;
            Hall.Hit(huge.At, 2, Elements.Light(Elements.Rock), 1.5f);
            Hall.Shatter(huge, new Vector3(2f, -4f, 4f));
            Slam(onix.At, 0.9f);
            Sound("Slam");
            Hold(5);
            foreach (var t in Take(16))
            {
                own.At = Vector3.Lerp(own.At, home, 0.25f);
                onix.Lean = 0.3f * MathF.Sin(t * MathF.PI);
                yield return null;
            }

            own.Do("Idle", Now);
            yield return Dizzy(onix, 40);
        }
        else
        {
            own.Do("Hurt", Now);
            Hall.Hit(own.At - new Vector3(0f, 60f, 20f), 2, Elements.Light(Elements.Rock), 1.3f);
            Hall.Shatter(huge, new Vector3(-3f, -3f, -4f));
            Slam(own.At, 0.9f);
            Sound("Hurt");
            Hold(7);
            foreach (var t in Take(40))
            {
                own.At = home + new Vector3(-170f * Smooth(t), -120f * 4f * t * (1f - t), -30f * t);
                own.Lean = -MathHelper.TwoPi * t;
                yield return null;
            }

            own.Lean = 0f;
            Sound("Land");
            Hall.Puff(own.At, 8, 60f, 6f);
            yield return Wait(14);
        }

        Toll = (byte)(many - won + (final.Won ? 0 : HugeRock));
        Outcome = !final.Won ? Verdict.Miss : won == many && Demand != Demand.Automatic ? Verdict.Perfect : Verdict.Good;
        yield return Wait(14);
        yield return Leave();
    }

    #endregion

    #region Face to face

    /// <summary>
    ///     Both charge and meet in the middle: whoever pushes harder stays. From when they meet until one gives in nothing
    ///     moves but them: there's only one thing to do, and it has to be clear.
    /// </summary>
    public IEnumerable Clash()
    {
        yield return Arrive();
        const float z = 430f;
        var own = Cast(Own.Who, new Vector3(-430f, -1.5f, z), true);
        var onix = Cast(Foe.Who, new Vector3(520f, -1.5f, z), false, FoeSize);
        Cut(new Vector3(30f, -150f, -260f), new Vector3(30f, -120f, z), 1.1f);
        yield return Open();
        Say("Clash");
        Cues.Add(new Cue(CueKind.Cry, Foe.Who, 1f, -0.3f));
        onix.Do("Attack", Now, true);
        foreach (var t in Take(44))
        {
            Jolt(0.25f);
            Glide(new Vector3(30f, -130f, -200f), new Vector3(30f, -120f, z), 0.04f);
            yield return null;
        }

        // They run at each other
        Line = null;
        own.Do("Walk", Now);
        onix.Do("Walk", Now);
        own.Trail = onix.Trail = 1f;
        Sound("Dash");
        foreach (var t in Take(20))
        {
            var u = t * t;
            own.At = new Vector3(MathHelper.Lerp(-430f, -96f, u), -18f * u - 1.5f, z);
            onix.At = new Vector3(MathHelper.Lerp(520f, 226f, u), -18f * u - 1.5f, z);
            Rush = 0.7f * t;
            if ((int)(t * 20f) % 3 == 0)
            {
                Hall.Puff(own.At, 1, 20f, 5f);
                Hall.Rise(onix.At + new Vector3(60f, 0f, 20f), 60f, 22f);
            }

            Glide(new Vector3(10f, -120f, -80f), new Vector3(10f, -120f, z), 0.07f);
            yield return null;
        }

        Color light = OwnLight, other = Elements.Light(Elements.Rock);
        Vector3 Meet(float push) => new(MathHelper.Lerp(-150f, 170f, push), -105f, z - 10f);
        Hall.Hit(Meet(0.5f), 2, Color.Lerp(light, Color.White, 0.4f), 1.4f);
        Slam(new Vector3(10f, -18f, z), 1.1f);
        Sound("Clash");
        Flash(1f, 0.08f);
        Hold(8);
        own.Do("Attack", Now, true);
        onix.Do("Attack", Now, true);
        own.Trail = onix.Trail = 0f;
        yield return null;

        // Both are held there. First it's said what to do, then Onix starts to push
        Tell("Clash");
        Call("Push");
        var ask = Ask(Key.Jump, Meet(0.5f), 66f, 2f, Demand == Demand.Normal ? 18 : 12);
        ask.Tug = true;
        var push = 0.5f;
        Rush = 0f;
        _wide = 1.1f;
        while (!ask.Judged)
        {
            push = MathHelper.Lerp(push, ask.Filled, 0.16f);
            var heat = 0.35f + 0.65f * MathHelper.Clamp((ask.Age - ask.Length) / 240f, 0f, 1f);
            var at = Meet(push);
            Hall.Ball = (at, 32f + 22f * heat, light, other);
            // Each press is a shove
            var shove = 10f * Math.Max(0f, 1f - ask.SincePress / 6f);
            var tremble = Calm ? 0f : MathF.Sin(Ticks * 2.1f) * 1.6f * heat;
            own.At = new Vector3(at.X - 92f + tremble + shove, -18f, z);
            onix.At = new Vector3(at.X + 226f - tremble, -18f, z);
            // The strips stop at the blow
            own.Since = Now - 12f;
            onix.Since = Now - 14f;
            Hall.Lift(new Vector3(at.X, -18f, z), 200f, Color.Lerp(light, Color.White, 0.3f));
            if (ask.SincePress is 0f or 1f)
                Hall.Spray(at, Own.Type, 5, 7f);
            if (Ticks % 9 == 0)
                Hall.Spray(at, Elements.Rock, 2, 5f * heat);
            if (Ticks % 14 == 0)
                Sound("Grind", 0.4f + 0.4f * heat, -0.2f + 0.5f * push);
            Glide(new Vector3(10f, -150f, -190f), new Vector3(10f, -96f, z), 0.12f);
            ask.At = at;
            yield return null;
        }

        Shout = Guide = null;
        Outcome = ask.Verdict;
        var end = Meet(push);
        Hall.Ball = default;
        Hall.Hit(end, 2, Color.White, 1.8f);
        Hall.Spray(end, Own.Type, 44, 12f);
        Sound("Hit");
        Flash(1f, 0.05f);
        Bend(CueKind.Negative);
        Bend(CueKind.Wave, 1.6f);
        Jolt(1.4f);
        Hold(10);
        yield return null;
        if (ask.Won)
        {
            // Onix flies into the column, and down comes the column
            Hall.Cheer();
            onix.Do("Hurt", Now);
            own.Trail = onix.Trail = 1f;
            Vector3 from = onix.At, mine = own.At;
            Cut(new Vector3(end.X - 130f, -130f, -230f), new Vector3(end.X + 130f, -150f, z), 1.12f);
            foreach (var t in Take(26))
            {
                onix.At = Vector3.Lerp(from, new Vector3(BrockHall.PillarAt(1).X - 90f, -60f, 290f), t) - new Vector3(0f, 170f * 4f * t * (1f - t) * 0.6f, 0f);
                onix.Lean = 1.3f * t;
                own.At = mine + new Vector3(90f * Smooth(t), 0f, 0f);
                Glide(new Vector3(300f, -150f, -330f), new Vector3(520f, -190f, 300f), 0.1f);
                yield return null;
            }

            own.Trail = onix.Trail = 0f;
            var crash = onix.At;
            Hall.BreakPillar(1);
            Sound("Break");
            Slam(new Vector3(BrockHall.PillarAt(1).X, -2f, 230f), 1.2f);
            Flash(0.5f, 0.06f);
            Hold(6);
            foreach (var t in Take(20))
            {
                onix.At = Vector3.Lerp(crash, new Vector3(470f, -1.5f, 200f), Smooth(t));
                onix.At.Y = MathHelper.Lerp(crash.Y, -1.5f, t * t);
                onix.Lean = MathHelper.Lerp(1.3f, 0f, Smooth(t));
                yield return null;
            }

            Hall.Cheer();
            yield return Dizzy(onix, 60);
        }
        else
        {
            // The same the other way around: into the column on its side, and down comes that one
            own.Do("Hurt", Now);
            own.Trail = 1f;
            var from = own.At;
            Cut(new Vector3(end.X + 130f, -130f, -230f), new Vector3(end.X - 130f, -150f, z), 1.12f);
            foreach (var t in Take(24))
            {
                own.At = Vector3.Lerp(from, new Vector3(BrockHall.PillarAt(-1).X + 74f, -150f, 270f), t) - new Vector3(0f, 90f * 4f * t * (1f - t), 0f);
                own.Lean = -MathHelper.TwoPi * 1.5f * t;
                Glide(new Vector3(-300f, -150f, -330f), new Vector3(-520f, -190f, 300f), 0.1f);
                yield return null;
            }

            own.Trail = 0f;
            var crash = own.At;
            Hall.BreakPillar(-1);
            Sound("Break");
            Sound("Hurt");
            Slam(new Vector3(BrockHall.PillarAt(-1).X, -2f, 230f), 1.2f);
            Flash(0.5f, 0.06f);
            Hold(6);
            foreach (var t in Take(22))
            {
                own.At = Vector3.Lerp(crash, new Vector3(-486f, -1.5f, 170f), Smooth(t));
                own.At.Y = MathHelper.Lerp(crash.Y, -1.5f, t * t);
                own.Lean = MathHelper.Lerp(-MathHelper.Pi, 0f, Smooth(t));
                yield return null;
            }

            Hall.Puff(own.At, 8, 60f, 6f);
            Sound("Land");
            Cues.Add(new Cue(CueKind.Cry, Foe.Who, 0.8f, -0.3f));
            yield return Dizzy(own, 60, OwnTall + 16f);
        }

        yield return Leave();
    }

    #endregion
}
