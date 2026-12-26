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

        yield return Home(onix, first);
        // Whoever won is there to hear it
        own.At = new Vector3(196f, -18f, 400f);
        Say("Win");
        yield return Wait(first ? 150 : 90);
        if (first)
            yield return Badge();
        Live();
        yield return Leave();
    }

    // What Brock's hand is at, next to his feet
    private static readonly Vector3 Palm = new(-53f, -47f, -8f);

    /// <summary>
    ///     Brock calls Onix back: a word, the light of the ball that brings it in, and a few more once it's there.
    /// </summary>
    /// <param name="whole">Everything, as the first time. If not, only the light.</param>
    private IEnumerable Home(Actor onix, bool whole)
    {
        var brock = Cast("Brock", new Vector3(610f, -1.5f, 330f), false, 1.8f);
        brock.Do("Walk", Now);
        Cut(new Vector3(120f, -110f, -60f), new Vector3(330f, -100f, 400f));
        foreach (var t in Take(whole ? 70 : 50))
        {
            brock.At = new Vector3(MathHelper.Lerp(610f, 470f, t), -1.5f, 330f);
            Glide(new Vector3(160f, -110f, -20f), new Vector3(320f, -100f, 400f), 0.02f);
            yield return null;
        }

        // The ball grows in his hand
        brock.Do("Hold", Now);
        brock.Glow = new Vector3(0.2f, 0.17f, 0.19f);
        var hand = brock.At + Palm;
        if (whole)
            Cut(hand + new Vector3(-64f, -16f, -176f), hand + new Vector3(16f, -16f, 10f), 0.86f);
        Say("Back");
        var ticks = whole ? 66 : 30;
        foreach (var t in Take(ticks))
        {
            var grown = GUI.TurnBased.BattlePaint.OutBack(Between(t, 0.36f, 0.52f), 2.6f);
            Hall.Capsule = new Capsule { At = hand - new Vector3(0f, 9f * grown, 0f), Size = 4.4f + 6.8f * grown, Turn = MathHelper.Lerp(0.2f, 1.1f, Smooth(t)), Shine = On(t, 0.38f, ticks) ? 1f : Hall.Capsule.Shine * 0.86f };
            if (On(t, 0.38f, ticks))
            {
                Sound("Button");
                Hall.Shine(hand - new Vector3(0f, 0f, 20f), new Vector3(0.9f, 0.4f, 0.4f), 60f, 12f);
            }

            if (whole)
                Glide(hand + new Vector3(-54f, -20f, -150f), hand + new Vector3(14f, -20f, 10f), 0.03f);
            yield return null;
        }

        // Its light gets to Onix, that turns into light too, and runs back along it
        hand -= new Vector3(0f, 9f, 0f);
        Cut(new Vector3(190f, -118f, -150f), new Vector3(290f, -96f, 400f));
        var middle = new Vector3(0f, -62f, -14f);
        foreach (var t in Take(88))
        {
            var tick = t * 88f;
            float open = Between(tick, 4f, 12f), shut = Between(tick, 66f, 71f), taken = Between(tick, 32f, 66f);
            Hall.Capsule.Turn = MathHelper.PiOver2;
            Hall.Capsule.Open = GUI.TurnBased.BattlePaint.OutBack(open, 2f) * (1f - shut);
            Hall.Capsule.Shine = open * (1f - Between(tick, 71f, 84f));
            Hall.Capsule.Reach = tick < 66f ? Smooth(Between(tick, 10f, 18f)) : 0f;
            Hall.Capsule.Tip = 0.1f * MathF.Sin(tick * 1.9f) * taken * (1f - shut);
            if (On(t, 5f / 88f, 88))
                Sound("Button", 0.8f, 0.3f);
            if (On(t, 11f / 88f, 88))
                Sound("Recall", 1.3f);
            onix.Red = Smooth(Between(tick, 17f, 34f));
            onix.Trail = 0.9f * MathF.Sin(taken * MathF.PI);
            onix.Size = FoeSize * MathF.Pow(1f - taken, 1.3f);
            onix.At = Vector3.Lerp(FoeSpot, hand - middle * onix.Size / FoeSize, taken * taken * (3f - 2f * taken));
            onix.Hidden = taken >= 1f;
            Hall.Capsule.To = onix.At + middle * onix.Size / FoeSize;
            if (onix.Red > 0.2f && taken < 0.92f)
            {
                for (var i = 0; i < 3; i++)
                    Hall.Stream(Hall.Capsule.To, 86f * (1f - taken) + 4f);
                if (Ticks % 4 == 0)
                    Hall.Shine(Hall.Capsule.To, new Vector3(1.1f, 0.3f, 0.32f) * (0.4f + 0.6f * onix.Red), 190f, 8f);
            }

            if (On(t, 68f / 88f, 88))
            {
                // In, and it shuts
                Sound("Click");
                Hall.Hit(hand, 0, new Color(255, 150, 146), 0.42f);
                Hall.Shine(hand, new Vector3(1.3f, 0.6f, 0.6f), 150f, 16f);
                Jolt(0.3f);
                Flash(0.22f, 0.04f);
            }

            Glide(new Vector3(250f, -112f, -60f), new Vector3(350f, -90f, 380f), 0.012f + 0.02f * taken);
            yield return null;
        }

        onix.Hidden = true;
        onix.Red = onix.Trail = 0f;
        if (whole)
        {
            // Face to face with it
            Cut(hand + new Vector3(-58f, -14f, -120f), hand + new Vector3(24f, -8f, 20f), 0.8f);
            foreach (var t in Take(136))
            {
                // It moves once more in there
                var stir = Between(t, 0.08f, 0.3f);
                Hall.Capsule.Turn = MathHelper.Lerp(1.1f, 0.75f, Smooth(t));
                Hall.Capsule.Tip = 0.34f * MathF.Sin(stir * MathF.PI * 3f) * (1f - stir);
                Hall.Capsule.Shine = 0.5f * MathF.Sin(MathF.Min(1f, stir * 1.2f) * MathF.PI);
                if (On(t, 0.09f, 136))
                    Sound("Stir");
                if (On(t, 0.32f, 136))
                    Say("Rest");
                Glide(hand + new Vector3(-50f, -16f, -104f), hand + new Vector3(22f, -14f, 20f), 0.016f);
                yield return null;
            }
        }

        // Small again, and gone
        Cut(new Vector3(150f, -110f, -30f), new Vector3(340f, -100f, 400f));
        brock.Do("Idle", Now);
        brock.Glow = default;
        Hall.Capsule = default;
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
