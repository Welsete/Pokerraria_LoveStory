using System.Collections;
using Pokerraria.Content.Depth;

namespace Pokerraria.Content.Cinema;

// Onix comes out of the mountain
internal sealed partial class GymShow
{
    private static readonly Vector3[] Leap =
    [
        new(0f, -100f, 1150f), new(-40f, -300f, 900f), new(-400f, -400f, 640f), new(-800f, -230f, 380f), new(-620f, -50f, 60f), new(-90f, -20f, -10f), new(480f, -40f, 60f),
        new(820f, -200f, 360f), new(560f, -430f, 600f), new(160f, -380f, 520f), new(0f, -18f, 430f)
    ];

    /// <summary>
    ///     Onix comes out of the mountain, and goes straight after whoever is there.
    /// </summary>
    /// <param name="whole">See <see cref="Entrance" />.</param>
    public IEnumerable Awakening(bool whole)
    {
        yield return Entrance(whole);
        yield return Dive(true);
    }

    /// <summary>
    ///     The gate blows up and Onix comes out of the mountain.
    /// </summary>
    /// <param name="whole">Everything, as the first time. If not, it starts when the gate gives in.</param>
    public IEnumerable Entrance(bool whole)
    {
        CanSkip = true;
        Tune = Tune.Quiet;
        yield return Shut();
        Shown = true;
        Bars = 1f;
        Hall.Actors.Clear();
        var own = Cast(Own.Who, new Vector3(-70f, -18f, 330f), true);
        if (whole)
        {
            // The fires go out one after another
            Cut(new Vector3(-90f, -330f, -560f), new Vector3(0f, -200f, 430f), 1.12f);
            yield return Open();
            Say("Onix1");
            var last = 9;
            foreach (var t in Take(120))
            {
                Glide(new Vector3(-30f, -250f, -470f), new Vector3(0f, -230f, 700f), 0.012f);
                Hall.Lit = 8f - 7f * Between(t, 0.12f, 0.9f);
                if ((int)Hall.Lit != last)
                    Sound("Snuff", 0.6f, -0.2f);
                last = (int)Hall.Lit;
                yield return null;
            }

            // Something hits the other side
            Cut(new Vector3(-150f, -44f, 90f), new Vector3(10f, -260f, 1080f));
            Say("Onix2");
            foreach (var t in Take(110))
            {
                Glide(new Vector3(-120f, -52f, 170f), new Vector3(10f, -270f, 1080f), 0.02f);
                if (On(t, 0.44f, 110) || On(t, 0.8f, 110))
                    Knock(0.8f);
                yield return null;
            }

            Cut(new Vector3(120f, -150f, 610f), new Vector3(0f, -300f, 1080f));
            foreach (var t in Take(84))
            {
                Glide(new Vector3(70f, -170f, 650f), new Vector3(0f, -310f, 1080f), 0.03f);
                if (On(t, 0.2f, 84))
                    Knock(1f);
                if (On(t, 0.62f, 84))
                    Knock(1.25f);
                Hall.Seam = t < 0.2f ? 0f : t < 0.62f ? 0.45f : 1f + 0.25f * MathF.Sin(Ticks * 0.6f);
                yield return null;
            }
        }
        else
        {
            Hall.Lit = 1f;
            Hall.Seam = 1f;
            yield return Open();
        }

        // It gives in
        Cut(new Vector3(-60f, -130f, 330f), new Vector3(0f, -270f, 1080f), 1.1f);
        // Its feet are out of the picture: whatever its size, its head is seen against the gate
        var stands = Math.Min(-18f, OwnTall - 146f);
        own.At = new Vector3(60f, stands, 560f);
        foreach (var t in Take(16))
        {
            Hall.Seam = 1f + t;
            yield return null;
        }

        Line = null;
        Hall.Seam = 0f;
        Hall.BreakGate();
        // From its first note to its theme it takes as long as Onix does until it roars
        Tune = Tune.Awake;
        Sound("Break");
        Flash(1f, 0.055f);
        Bend(CueKind.Wave, 1.2f);
        Jolt(1.3f);
        own.Do("Hurt", Now);
        Hall.Pace = 0.14f;
        foreach (var t in Take(78))
        {
            Hall.Pace = 0.14f + 0.86f * MathF.Pow(Between(t, 0.55f, 1f), 2f);
            Rush = 0.5f * (1f - t);
            own.At = new Vector3(60f - 30f * t, stands, 560f - 90f * Smooth(t));
            Glide(new Vector3(-50f, -150f, 270f), new Vector3(0f, -260f, 1080f), 0.02f);
            yield return null;
        }

        Rush = 0f;
        own.Do("Idle", Now);

        // Two lights in the dark
        Cut(new Vector3(0f, -200f, 700f), new Vector3(0f, -290f, 1500f));
        var dark = whole ? 74 : 34;
        foreach (var t in Take(dark))
        {
            Glide(new Vector3(0f, -210f, 660f), new Vector3(0f, -290f, 1500f), 0.03f);
            Hall.Eyes = (new Vector3(0f, -290f, 1750f - 60f * t), Between(t, 0.25f, 0.4f) * (t is > 0.62f and < 0.68f ? 0f : 1f));
            if (On(t, 0.27f, dark))
                Sound("Growl", 1f, -0.3f);
            yield return null;
        }

        // And they come
        var onix = Cast(Foe.Who, new Vector3(0f, -80f, 1700f), false, 1.5f);
        onix.Do("Walk", Now);
        onix.Dark = 1f;
        Sound("Rumble");
        foreach (var t in Take(26))
        {
            var z = MathHelper.Lerp(1690f, 1120f, t * t);
            Hall.Eyes = (new Vector3(-20f * t, -290f - 40f * t, z), (1f + 0.5f * t) * (1f - Between(t, 0.42f, 0.72f)));
            onix.At = new Vector3(0f, -86f, z + 12f);
            onix.Dark = 1f - 0.5f * t;
            Glide(new Vector3(0f, -160f, 300f), new Vector3(0f, -260f, 1300f), 0.09f);
            Jolt(0.25f + 0.3f * t);
            yield return null;
        }

        // Around the whole arena, column after column
        Hall.Eyes = default;
        Hall.Burst(new Vector3(0f, -200f, 1060f), 26, 24f, 10f, new Vector3(0f, -3f, -14f));
        Hall.Puff(new Vector3(0f, -160f, 1050f), 16, 200f, 9f);
        Sound("Burst");
        Bend(CueKind.Wave, 0.7f);
        onix.Trail = 1f;
        onix.Size = 1.65f;
        onix.Glow = new Vector3(0.2f, 0.2f, 0.24f);
        own.At = new Vector3(-150f, -18f, 330f);
        Cut(new Vector3(0f, -190f, -400f), new Vector3(0f, -260f, 900f), 1.15f);
        var before = onix.At;
        var steps = 0;
        foreach (var t in Take(158))
        {
            onix.At = Along(Leap, Smooth(t * 0.5f + 0.5f * t * t) * 0.999f);
            var move = onix.At - before;
            before = onix.At;
            onix.Dark = Math.Max(0f, onix.Dark - 0.08f);
            // Each fire wakes up as it goes by
            Hall.Lit = 1f + 5f * t;
            if (MathF.Abs(move.X) > 1.5f)
                onix.Right = move.X > 0f;
            onix.Lean = MathHelper.Lerp(onix.Lean, MathHelper.Clamp(move.Y * 0.045f, -0.6f, 0.6f) * (onix.Right ? 1f : -1f), 0.2f);
            Glide(new Vector3(onix.At.X * 0.22f, -180f, -400f), new Vector3(onix.At.X * 0.9f, MathHelper.Lerp(-170f, onix.At.Y - 150f, 0.6f), Math.Max(120f, onix.At.Z)), 0.14f);
            _tilt = MathHelper.Lerp(_tilt, MathHelper.Clamp(move.X * 0.0022f, -0.06f, 0.06f), 0.1f);
            if (onix.At.Y > -130f && ++steps % 3 == 0)
            {
                // The ground opens as it goes by
                Hall.Rise(new Vector3(onix.At.X + (steps % 2 == 0 ? 60f : -60f), 0f, onix.At.Z + 46f), 90f, 26f);
                Hall.Puff(new Vector3(onix.At.X, -10f, onix.At.Z), 2, 60f, 6f);
                Jolt(0.35f);
                if (steps % 9 == 0)
                    Sound("Crack", 0.8f, -0.2f);
            }

            yield return null;
        }

        // It lands in the middle
        onix.At = new Vector3(0f, -18f, BrockHall.ArenaZ);
        (onix.Lean, onix.Trail, onix.Size, onix.Glow) = (0f, 0f, 1.5f, new Vector3(0.06f));
        Slam(onix.At, 1f);
        Sound("Slam");
        Hold(5);
        for (var i = 0; i < 16; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / 16f);
            Hall.Rise(new Vector3(cos * 250f, -16f, BrockHall.ArenaZ + sin * 250f), 105f, 58f, i % 4 * 2f);
        }

        onix.Do("Idle", Now);
        yield return Wait(14);

        // And roars
        onix.Right = false;
        own.At = new Vector3(-150f, -18f, 330f);
        Cut(new Vector3(-280f, -40f, -110f), new Vector3(-10f, -136f, 430f), 1.16f);
        foreach (var t in Take(26))
        {
            Glide(new Vector3(-250f, -42f, -80f), new Vector3(0f, -140f, 430f), 0.05f);
            yield return null;
        }

        onix.Do("Attack", Now, true);
        Cues.Add(new Cue(CueKind.Cry, Foe.Who, 1f, -0.25f));
        Sound("Roar");
        Bend(CueKind.Negative);
        Bend(CueKind.Wave, 1.6f);
        Flash(0.8f, 0.07f);
        Hall.Cheer();
        (Title, TitleAge) = ("Onix", 0f);
        var roar = whole ? 132 : 78;
        foreach (var t in Take(roar))
        {
            // All the fires at once
            Hall.Lit = Math.Max(Hall.Lit, 8f * Between(t, 0f, 0.16f));
            Jolt(0.9f * (1f - Between(t, 0f, 0.4f)));
            Rush = 0.8f * (1f - Between(t, 0f, 0.35f));
            Glide(new Vector3(-190f, -52f, -60f), new Vector3(20f, -146f, 430f), 0.02f);
            if (On(t, 0.6f, roar))
            {
                onix.Do("Idle", Now);
                Hall.Cheer(0.7f);
            }

            yield return null;
        }

        Title = null;
        Rush = 0f;
        Hall.Actors.Clear();
        Live();
    }

    // Something hits the gate from the other side
    private void Knock(float strength)
    {
        Hall.GateShake = strength;
        Hall.Burst(new Vector3(0f, BrockHall.GateTop + 20f, BrockHall.GateZ - 60f), (int)(7f * strength), 11f, 3f, new Vector3(0f, 2f, -4f));
        Hall.Puff(new Vector3(0f, BrockHall.GateFoot - 20f, BrockHall.GateZ - 60f), (int)(8f * strength), 190f, 6f);
        Hall.Puff(new Vector3(0f, -640f, 430f), 5, 300f, 4f);
        Jolt(0.75f * strength);
        Sound("Knock", 1f, -0.1f * strength);
    }

    // Something heavy falls on the arena
    private void Slam(Vector3 at, float strength)
    {
        Hall.Burst(at - new Vector3(0f, 14f, 0f), (int)(22f * strength), 15f, 7f * strength, new Vector3(0f, -5f * strength, 0f));
        for (var i = 0; i < 18 * strength; i++)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.TwoPi * i / (18f * strength));
            Hall.Puff(at + new Vector3(cos * 130f, -8f, sin * 100f), 1, 46f, 8f);
        }

        Hall.Shine(at - new Vector3(0f, 40f, 40f), new Vector3(1.2f, 0.9f, 0.6f), 260f, 14f);
        Jolt(1.1f * strength);
        Bend(CueKind.Wave, 0.8f * strength);
        Hall.Cheer(0.8f * strength);
    }
}
