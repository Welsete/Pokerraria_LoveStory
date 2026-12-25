using System.Collections;
using Pokerraria.Content.Depth;
using Pokerraria.Content.Effects;

namespace Pokerraria.Content.Cinema;

// How the challenge starts and how it ends
internal sealed partial class GymShow
{
    /// <summary>
    ///     Brock shows his arena, and something answers from behind the gate.
    /// </summary>
    public IEnumerable Challenge()
    {
        CanSkip = true;
        yield return Arrive();
        Hall.Lit = 0.4f;
        Cut(new Vector3(-660f, -120f, -470f), new Vector3(-120f, -190f, 600f), 1.2f);
        yield return Open();
        Say("Hall1");
        var last = 0;
        foreach (var t in Take(140))
        {
            // One fire after another, as the eye goes in
            Hall.Lit = 0.4f + 7.6f * Between(t, 0.05f, 0.8f);
            if ((int)Hall.Lit != last)
                Sound("Fire", 0.7f, -0.2f + 0.05f * Hall.Lit);
            last = (int)Hall.Lit;
            var u = Smooth(t);
            _at = Vector3.Lerp(new Vector3(-660f, -120f, -470f), new Vector3(-170f, -260f, -230f), u);
            _to = Vector3.Lerp(new Vector3(-120f, -190f, 600f), new Vector3(10f, -230f, 900f), u);
            yield return null;
        }

        // Those who came to watch
        Cut(new Vector3(120f, -170f, 600f), BrockHall.Seat(-1, 1, 0.5f) + new Vector3(0f, -20f, 0f), 0.9f);
        Sound("Cheer");
        foreach (var t in Take(64))
        {
            if (On(t, 0.01f, 64) || On(t, 0.5f, 64))
                Hall.Cheer(0.9f, 1.2f);
            Glide(new Vector3(60f, -170f, 590f), BrockHall.Seat(-1, 1, 0.4f) + new Vector3(0f, -20f, 0f), 0.02f);
            yield return null;
        }

        // Something knocks
        Cut(new Vector3(-70f, -80f, 420f), new Vector3(0f, -280f, 1080f));
        Line = null;
        foreach (var t in Take(150))
        {
            Glide(new Vector3(0f, -100f, 520f), new Vector3(0f, -290f, 1080f), 0.012f);
            if (On(t, 0.1f, 150))
                Knock(0.9f);
            if (On(t, 0.24f, 150))
                Say("Hall2");
            if (On(t, 0.72f, 150))
                Knock(0.6f);
            yield return null;
        }

        // Face to face
        Cast("Brock", new Vector3(140f, -18f, 430f), false, 1.8f);
        Cast(Own.Who, new Vector3(-130f, -18f, 330f), true);
        Cut(new Vector3(-270f, -80f, 30f), new Vector3(40f, -84f, 430f));
        Say("Hall3");
        foreach (var t in Take(110))
        {
            Glide(new Vector3(-240f, -76f, 60f), new Vector3(50f, -84f, 430f), 0.015f);
            yield return null;
        }

        Live();
        yield return Leave();
    }

    /// <summary>
    ///     Onix falls, and the badge comes down with the light.
    /// </summary>
    /// <param name="first">Whether it's the first time: only then there's a badge.</param>
    public IEnumerable Victory(bool first)
    {
        Tune = Tune.Quiet;
        yield return Arrive();
        CanSkip = true;
        var own = Cast(Own.Who, new Vector3(-170f, -18f, 430f), true);
        var onix = Cast(Foe.Who, FoeSpot, false, FoeSize);
        onix.Do("Hurt", Now);
        own.Hidden = true;
        Cut(new Vector3(-60f, -80f, -60f), new Vector3(110f, -190f, 430f), 0.95f);
        yield return Open();
        Cues.Add(new Cue(CueKind.Cry, Foe.Who, 0.8f, -0.5f));

        // It sways, with light coming out of its cracks
        foreach (var t in Take(80))
        {
            onix.Lean = 0.1f * MathF.Sin(t * 9f) * (1f + t);
            onix.Glow = new Vector3(0.5f, 0.42f, 0.3f) * MathF.Pow(t, 3f);
            if (Ticks % 5 == 0)
                Hall.Spray(onix.At + new Vector3(Roll(-60f, 60f), Roll(-300f, -60f), -20f), Elements.Rock, 3, 3f);
            Glide(new Vector3(-20f, -90f, 0f), new Vector3(130f, -190f, 430f), 0.012f);
            yield return null;
        }

        own.Hidden = false;
        Cut(new Vector3(-190f, -40f, -90f), new Vector3(80f, -130f, 430f), 1.1f);
        foreach (var t in Take(30))
        {
            // Back for a moment, and then all of it forward
            onix.Lean = 0.16f * MathF.Sin(Math.Min(1f, t * 2f) * MathF.PI) - 0.7f * t * t * t;
            onix.At = FoeSpot + new Vector3(-30f * t * t, -26f * t * t, 0f);
            yield return null;
        }

        onix.Do("Sleep", Now);
        (onix.Lean, onix.At, onix.Glow) = (0f, FoeSpot, default);
        for (var i = 0; i < 4; i++)
            Hall.Burst(FoeSpot + new Vector3(-150f + i * 90f, -10f, 0f), 9, 15f, 6f, new Vector3(0f, -5f, 0f));
        Slam(FoeSpot, 1.3f);
        Sound("Slam");
        Hold(6);
        yield return Wait(26);
        Say("Fell");
        yield return Wait(34);
        Tune = Tune.Won;
        Sound("Cheer");
        for (var i = 0; i < 3; i++)
        {
            Hall.Cheer(1f, 1.3f);
            foreach (var t in Take(30))
            {
                Glide(new Vector3(-210f, -120f, -200f), new Vector3(40f, -140f, 430f), 0.03f);
                yield return null;
            }
        }

        // Brock takes it back
        var brock = Cast("Brock", new Vector3(560f, -1.5f, 330f), false, 1.8f);
        brock.Do("Walk", Now);
        Cut(new Vector3(120f, -110f, -60f), new Vector3(300f, -100f, 400f));
        foreach (var t in Take(70))
        {
            brock.At = new Vector3(MathHelper.Lerp(560f, 420f, t), -1.5f, 330f);
            Glide(new Vector3(150f, -110f, -30f), new Vector3(300f, -100f, 400f), 0.02f);
            yield return null;
        }

        brock.Do("Idle", Now);
        Sound("Recall");
        foreach (var t in Take(30))
        {
            onix.Glow = Vector3.Lerp(new Vector3(0.5f), new Vector3(2f, 0.8f, 0.8f), t);
            onix.Size = FoeSize * (1f - Smooth(t));
            onix.At = Vector3.Lerp(FoeSpot, brock.At - new Vector3(20f, 40f, 0f), t * t);
            if (Ticks % 3 == 0)
                Hall.Spray(onix.At - new Vector3(0f, 60f * (1f - t), 0f), Elements.Fighting, 2, 2f);
            yield return null;
        }

        onix.Hidden = true;
        Say("Win");
        yield return Wait(first ? 150 : 90);
        if (first)
            yield return Badge();
        Live();
        yield return Leave();
    }

    // The badge, in blocks, turning in the light that comes in from above
    private IEnumerable Badge()
    {
        Line = null;
        Hall.Actors.Clear();
        Cut(new Vector3(0f, -150f, -100f), new Vector3(0f, -420f, 430f));
        Sound("Badge");
        (Title, TitleAge) = (null, 0f);
        var said = false;
        foreach (var t in Take(300))
        {
            var down = Smooth(Between(t, 0f, 0.34f));
            var at = new Vector3(0f, MathHelper.Lerp(-900f, -230f, down) + 7f * MathF.Sin(Ticks * 0.05f), 210f);
            Hall.Prize = (at, 6.2f, t * 300f * 0.052f * (1f + 2.2f * (1f - down)), Smooth(Between(t, 0.2f, 0.4f)));
            if (Ticks % 4 == 0)
                Hall.Spray(at + new Vector3(Roll(-120f, 120f), Roll(-110f, 110f), 20f), Elements.Electric, 1, 0.6f, new Vector3(0f, 0.6f, 0f), 60f);
            Glide(new Vector3(-20f, -200f, -190f), new Vector3(216f, MathHelper.Lerp(-420f, -220f, down), 430f), 0.03f);
            if (!said && t > 0.36f)
            {
                said = true;
                (Title, TitleAge) = ("Badge", 0f);
                Hall.Cheer(1f, 1.4f);
                Flash(0.5f, 0.04f);
            }

            yield return null;
        }

        Title = null;
    }

    private int _rolls;

    private float Roll(float from, float to) => from + (to - from) * GUI.TurnBased.BattlePaint.Hash(++_rolls * 5 + 1);
}
