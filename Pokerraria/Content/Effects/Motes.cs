using Microsoft.Xna.Framework.Graphics;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;

namespace Pokerraria.Content.Effects;

/// <summary>
///     What a <see cref="Mote" /> looks like, in the order of its sheet (<c>tools/effects/draw_motes.py</c>). The last
///     three are drawn without it.
/// </summary>
internal enum Look : byte { Star, Leaf, Petal, Feather, Flake, Crystal, Rock, Bubble, Heart, Puff, Flame, Drop, Note, Wisp, Dot, Line, Glow }

/// <summary>
///     One of the small things that fly around: a leaf, a spark, a drop...
/// </summary>
internal struct Mote
{
    public Look Look;
    public Vector2 At, Move; // In the world's pixels, and per tick
    public float Age, Length; // Ticks. A negative age waits
    public float Size; // How many of the world's pixels each of its own takes (2 is like everything else)
    public Color Color;
    public float Fall; // Added to its downward speed every tick
    public float Drag; // What's left of its speed after each tick
    public float Sway; // How much it swings from side to side
    public float Curl; // How much its way turns every tick, in radians
    public float Spin; // Frames per tick
    public float Floor; // Where it lands, 0 for nowhere
    public bool Light; // Made of light instead of matter
    public byte Seed;
}

/// <summary>
///     A cloud of motes. Only math and a sprite batch: nothing here knows about the game.
/// </summary>
internal sealed class Motes(int most)
{
    public static Texture2D Sheet;

    private const int Cell = 16;
    private static readonly int[] Frames = [7, 6, 6, 6, 4, 4, 4, 4, 2, 6, 6, 4, 2, 6];

    private readonly Mote[] _all = new Mote[most];
    private int _count, _turn;

    public int Count => _count;

    public void Clear() => _count = 0;

    public static Vector2 Turn(Vector2 way, float angle)
    {
        var (sin, cos) = MathF.SinCos(angle);
        return new Vector2(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos);
    }

    public void Add(Mote mote)
    {
        if (mote.Size <= 0f)
            mote.Size = 2f;
        if (mote.Drag <= 0f)
            mote.Drag = 1f;
        // Full: the oldest one makes room
        if (_count == _all.Length)
        {
            var oldest = 0;
            for (var i = 1; i < _count; i++)
            {
                if (_all[i].Age / _all[i].Length > _all[oldest].Age / _all[oldest].Length)
                    oldest = i;
            }

            _all[oldest] = mote;
            return;
        }

        _all[_count++] = mote;
    }

    /// <summary>
    ///     One tick.
    /// </summary>
    /// <param name="wind">Added to how much everything that sways moves sideways.</param>
    public void Update(float wind = 0f)
    {
        for (var i = _count - 1; i >= 0; i--)
        {
            ref var m = ref _all[i];
            if (++m.Age >= m.Length)
            {
                m = _all[--_count];
                continue;
            }

            if (m.Age < 0f)
                continue;
            if (m.Curl != 0f)
                m.Move = Turn(m.Move, m.Curl);
            m.Move *= m.Drag;
            m.Move.Y += m.Fall;
            m.At += m.Move;
            if (m.Sway != 0f)
                m.At.X += MathF.Sin(m.Age * 0.07f + m.Seed) * m.Sway + wind;
            if (m.Floor == 0f || m.At.Y < m.Floor || m.Move.Y <= 0f)
                continue;
            // On the ground: heavy things bounce once or twice, drops burst, the rest lies there
            m.At.Y = m.Floor;
            if (m.Look == Look.Rock && m.Move.Y > 1.2f)
                m.Move = new Vector2(m.Move.X * 0.55f, -m.Move.Y * 0.36f);
            else
            {
                if (m.Look == Look.Drop && m.Length - m.Age > 7f)
                    m.Age = m.Length - 7f;
                m.Move = Vector2.Zero;
                m.Fall = m.Sway = m.Spin = 0f;
            }
        }
    }

    /// <summary>
    ///     Those that ran into something stay where they are and fade. Looks at some of them each time.
    /// </summary>
    public void Settle(Func<Look, Vector2, bool> stopped)
    {
        for (var i = _turn++ % 6; i < _count; i += 6)
        {
            ref var m = ref _all[i];
            if (m.Age < m.Length * 0.7f && m.Age >= 0f && stopped(m.Look, m.At))
            {
                m.Age = m.Length * 0.7f;
                m.Move = Vector2.Zero;
                m.Fall = m.Sway = m.Spin = m.Curl = 0f;
            }
        }
    }

    /// <param name="fade">How much of them is seen, 0 to 1.</param>
    /// <param name="light">The light at a place. Those made of light don't need any.</param>
    public void Draw(SpriteBatch batch, float fade = 1f, Func<Vector2, Color> light = null)
    {
        for (var i = 0; i < _count; i++)
        {
            ref var m = ref _all[i];
            if (m.Age < 0f)
                continue;
            var t = m.Age / m.Length;
            var shown = Math.Min(1f, (m.Age + 1f) / 5f) * Math.Min(1f, (1f - t) / 0.3f) * fade;
            var color = m.Color;
            if (m.Light)
                color.A = 0;
            else if (light?.Invoke(m.At) is { } lit)
                color = new Color(color.R * lit.R / 255, color.G * lit.G / 255, color.B * lit.B / 255, color.A);
            color *= shown;
            if (m.Look >= Look.Dot)
            {
                if (m.Look == Look.Glow)
                {
                    // A dot with light around it, that breathes
                    var breath = 0.6f + 0.4f * MathF.Sin(m.Age * 0.09f + m.Seed);
                    PowerPaint.Glow(batch, m.At, m.Size * 8f, color, 0.55f * breath);
                    batch.Draw(P.Sheets.Pixel, m.At, new Rectangle(0, 0, 1, 1), P.Mix(color, Color.White * shown, 0.5f) * breath, 0f, new Vector2(0.5f), m.Size, SpriteEffects.None, 0f);
                }
                else if (m.Look == Look.Dot)
                    batch.Draw(P.Sheets.Pixel, m.At, new Rectangle(0, 0, 1, 1), color, 0f, new Vector2(0.5f), m.Size * (t < 0.65f ? 2f : 1f), SpriteEffects.None, 0f);
                else
                {
                    // As long as it's fast
                    var speed = m.Move.Length();
                    batch.Draw(P.Sheets.Pixel, m.At, new Rectangle(0, 0, 1, 1), color, MathF.Atan2(m.Move.Y, m.Move.X), new Vector2(0.5f), new Vector2(6f + speed * 4.4f, m.Size * (1f - t * 0.5f)), SpriteEffects.None, 0f);
                }

                continue;
            }

            var frames = Frames[(int)m.Look];
            var frame = m.Look switch
            {
                // Twinkles: opens, trembles and closes
                Look.Star => (int)MathHelper.Clamp(MathF.Sin(t * MathF.PI) * (2.4f + m.Seed % 5) + MathF.Sin(m.Age * 0.6f + m.Seed) * 0.9f, 0f, frames - 1),
                Look.Puff or Look.Flame => Math.Min(frames - 1, (int)(t * frames)),
                Look.Bubble => m.Length - m.Age < 6f ? 3 : m.Seed % 3,
                Look.Drop => m.Length - m.Age < 7f && m.Floor != 0f && m.At.Y >= m.Floor ? 3 : m.Move.Y > 1.4f ? 1 : m.Seed % 2 * 2,
                Look.Heart or Look.Note or Look.Flake => m.Seed % frames,
                _ => (int)(m.Seed + m.Age * m.Spin) % frames
            };
            batch.Draw(Sheet, new Vector2(MathF.Round(m.At.X), MathF.Round(m.At.Y)), new Rectangle(frame * Cell, (int)m.Look * Cell, Cell, Cell), color, 0f, new Vector2(Cell / 2f), m.Size,
                (m.Seed & 8) != 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }
}
