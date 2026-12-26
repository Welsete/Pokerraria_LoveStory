using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.Effects;

/// <summary>
///     Everything the moves light up in the world: the big lights of <see cref="PowerPaint" /> and the motes of
///     <see cref="Elements" />. It's told what happens and where, in the world's pixels; nothing here knows about the game.
/// </summary>
internal sealed class PowerFx
{
    private enum Kind { Blast, Tornado, Beam, Bolt, Quake, Focus }

    private sealed class Light
    {
        public Kind Kind;
        public Vector2 From, At;
        public int Type, Seed;
        public float Size, Age, Length, Opens, Tall, Wide;
        public bool Lands;
    }

    public readonly Motes Motes = new(1100);

    private readonly List<Light> _lights = [];
    private int _seeds;

    public bool Any => _lights.Count > 0 || Motes.Count > 0;

    public void Clear()
    {
        _lights.Clear();
        Motes.Clear();
    }

    private Light Add(Kind kind, Vector2 from, Vector2 at, int type, float size, float length, float wait)
    {
        if (_lights.Count >= 40)
            _lights.RemoveAt(0);
        var light = new Light { Kind = kind, From = from, At = at, Type = type, Size = size, Length = length, Age = -wait, Seed = ++_seeds };
        _lights.Add(light);
        return light;
    }

    /// <param name="size">1 for a strong blow.</param>
    public void Blast(Vector2 at, int type, float size, float wait = 0f) => Add(Kind.Blast, at, at, type, size, PowerPaint.BlastLength, wait);

    public void Tornado(Vector2 feet, int type, float size, float length, float wait = 0f) => Add(Kind.Tornado, feet, feet, type, size, length, wait);

    /// <param name="opens">How long its circle takes to open before it shoots (ticks).</param>
    /// <param name="length">How long it goes on, circle included.</param>
    /// <param name="lands">Whether it hits something at the end of its way.</param>
    public void Beam(Vector2 from, Vector2 to, int type, float size, float opens, float length, bool lands, float wait = 0f)
    {
        var beam = Add(Kind.Beam, from, to, type, size, length, wait);
        beam.Opens = opens;
        beam.Lands = lands;
    }

    /// <param name="size">1 for a spark between two places, 2 or more for one from the sky.</param>
    public void Bolt(Vector2 from, Vector2 to, int type, float size, float length = 14f, float wait = 0f) => Add(Kind.Bolt, from, to, type, size, length, wait);

    public void Quake(Vector2 feet, int type, float size, float wait = 0f) => Add(Kind.Quake, feet, feet, type, size, 44f, wait);

    /// <summary>
    ///     Someone gathers focus (see <see cref="PowerPaint.Focus" />).
    /// </summary>
    /// <param name="foe">The middle of the other one, and about how wide it is to each side.</param>
    public void Focus(Vector2 feet, float radius, float tall, Vector2 foe, float wide)
    {
        var focus = Add(Kind.Focus, feet, foe, 0, radius, PowerPaint.FocusLength, 0f);
        (focus.Tall, focus.Wide) = (tall, wide);
    }

    /// <summary>
    ///     One tick.
    /// </summary>
    public void Update()
    {
        for (var i = _lights.Count - 1; i >= 0; i--)
        {
            var light = _lights[i];
            if (++light.Age >= light.Length)
                _lights.RemoveAt(i);
        }

        Motes.Update();
    }

    // 0 to 1 as something opens in these many ticks, and back as it closes
    private static float Open(Light l, float opens, float closes)
        => MathHelper.Clamp(l.Age / opens, 0f, 1f) * MathHelper.Clamp((l.Length - l.Age) / closes, 0f, 1f);

    /// <summary>
    ///     What goes behind the Pokémon.
    /// </summary>
    public void DrawBehind(SpriteBatch batch, float time)
    {
        foreach (var l in _lights)
        {
            if (l.Kind == Kind.Tornado && l.Age >= 0f)
                DrawTornado(batch, l, time, false);
            else if (l.Kind == Kind.Focus)
                DrawFocus(batch, l, time, false);
        }
    }

    private static void DrawFocus(SpriteBatch batch, Light l, float time, bool front)
        => PowerPaint.Focus(batch, l.From, l.Size, l.Tall, l.At.X >= l.From.X ? 1 : -1, l.At, l.Wide, l.Age, l.Seed, time, front);

    private static void DrawTornado(SpriteBatch batch, Light l, float time, bool front)
        => PowerPaint.Tornado(batch, l.At, 96f + 84f * l.Size, 30f + 32f * l.Size, Open(l, 12f, 20f), Elements.Light(l.Type), Elements.Other(l.Type), time + l.Seed, front);

    /// <summary>
    ///     What goes in front of the Pokémon.
    /// </summary>
    public void DrawFront(SpriteBatch batch, float time)
    {
        foreach (var l in _lights)
        {
            if (l.Age < 0f)
                continue;
            Color color = Elements.Light(l.Type), other = Elements.Other(l.Type);
            switch (l.Kind)
            {
                case Kind.Tornado:
                    DrawTornado(batch, l, time, true);
                    break;
                case Kind.Beam:
                    var from = l.From + new Vector2(MathF.Sign(l.At.X - l.From.X) * 24f, -2f);
                    var reach = MathHelper.Clamp((l.Age - l.Opens) / 6f, 0f, 1f);
                    var open = MathHelper.Clamp((l.Length - 8f - l.Age) / 12f, 0f, 1f);
                    PowerPaint.Beam(batch, from, l.At, 15f * l.Size, reach, open, color, other, time, l.Lands);
                    PowerPaint.Circle(batch, from, 36f * MathF.Sqrt(l.Size), l.Type, Open(l, l.Opens * 0.75f, 12f), color, other, time);
                    if (l.Lands && reach >= 1f && open > 0.3f)
                        PowerPaint.Blast(batch, l.At, 38f * l.Size, 3f + l.Age % 4f, color, other, l.Seed + (int)(l.Age / 4f));
                    break;
                case Kind.Bolt:
                    // It strikes, flickers and fades; each flicker is another bolt
                    var left = 1f - l.Age / l.Length;
                    PowerPaint.Glow(batch, l.At, 46f * l.Size, color, left);
                    if ((int)l.Age % 5 != 3)
                        PowerPaint.Bolt(batch, l.From, l.At, l.Seed * 7 + (int)(l.Age / 3f), color, Math.Min(1f, left * 1.6f), l.Size >= 2f ? 2 : 1, l.Size >= 2f ? 4 : 1);
                    break;
                case Kind.Quake:
                    PowerPaint.Quake(batch, l.At, l.Age, l.Size, l.Seed);
                    break;
                case Kind.Focus:
                    DrawFocus(batch, l, time, true);
                    break;
            }
        }

        Motes.Draw(batch);
        // Blows over everything else
        foreach (var l in _lights)
        {
            if (l.Kind == Kind.Blast && l.Age >= 0f)
                PowerPaint.Blast(batch, l.At, 62f * l.Size, l.Age, Elements.Light(l.Type), Elements.Other(l.Type), l.Seed);
        }
    }
}
