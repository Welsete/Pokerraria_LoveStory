using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;

namespace Pokerraria.Content.Effects;

/// <summary>
///     What a blow of each type leaves in the air: embers, drops, leaves, sparks... Types go by the place of their
///     drawing in the battle's emblems: 0 for Normal, 1 for Fighting and so on until 17 for Fairy.
/// </summary>
internal static class Elements
{
    public const int Normal = 0, Fighting = 1, Flying = 2, Poison = 3, Ground = 4, Rock = 5, Bug = 6, Ghost = 7, Steel = 8,
        Fire = 9, Water = 10, Grass = 11, Electric = 12, Psychic = 13, Ice = 14, Dragon = 15, Dark = 16, Fairy = 17;

    /// <summary>
    ///     The light of each type: its color, and the one it goes with.
    /// </summary>
    private static readonly (Color Light, Color Other)[] Lights =
    [
        (new(255, 246, 226), new(214, 198, 255)), // Normal
        (new(255, 132, 58), new(255, 214, 110)), // Fighting
        (new(168, 232, 255), new(240, 250, 255)), // Flying
        (new(186, 82, 255), new(118, 240, 120)), // Poison
        (new(226, 160, 84), new(255, 222, 150)), // Ground
        (new(214, 188, 140), new(255, 236, 190)), // Rock
        (new(190, 232, 70), new(255, 244, 130)), // Bug
        (new(142, 82, 255), new(255, 110, 220)), // Ghost
        (new(166, 214, 240), new(255, 255, 255)), // Steel
        (new(255, 104, 36), new(255, 214, 76)), // Fire
        (new(60, 142, 255), new(150, 240, 255)), // Water
        (new(86, 224, 92), new(222, 255, 120)), // Grass
        (new(255, 220, 48), new(150, 214, 255)), // Electric
        (new(255, 92, 176), new(178, 130, 255)), // Psychic
        (new(130, 226, 255), new(226, 246, 255)), // Ice
        (new(104, 108, 255), new(96, 255, 214)), // Dragon
        (new(116, 74, 150), new(255, 70, 110)), // Dark
        (new(255, 150, 224), new(255, 238, 160)) // Fairy
    ];

    public static Color Light(int type) => Lights[Math.Clamp(type, 0, 17)].Light;

    public static Color Other(int type) => Lights[Math.Clamp(type, 0, 17)].Other;

    private static readonly Random Dice = new();

    private static float Roll(float from, float to) => from + (to - from) * Dice.NextSingle();

    private static bool Chance(float of) => Dice.NextSingle() < of;

    private static Vector2 Around(float speed, float flat = 1f)
    {
        var (sin, cos) = MathF.SinCos(Roll(0f, MathHelper.TwoPi));
        return new Vector2(cos * speed, sin * speed * flat);
    }

    private static byte Any => (byte)Dice.Next(256);

    /// <summary>
    ///     Lines of light shooting out of a blow, and stars that stay twinkling after it.
    /// </summary>
    /// <param name="strength">0.5 for a light blow, 1 for a strong one.</param>
    public static void Flare(Motes into, int type, Vector2 at, float floor, float strength)
    {
        Color light = Light(type), other = Other(type);
        for (var i = 0; i < 7 + 11 * strength; i++)
        {
            var way = Around(Roll(5f, 9f + 7f * strength), 0.8f);
            into.Add(new Mote { Look = Look.Line, At = at + way * 1.4f, Move = way, Drag = 0.87f, Length = Roll(11f, 20f), Size = 2f, Color = P.Mix(Chance(0.5f) ? light : other, Color.White, 0.55f), Light = true });
        }

        for (var i = 0; i < 3 + 11 * strength; i++)
        {
            var place = at + Around(Roll(8f, 34f + 40f * strength));
            place.Y = Math.Min(place.Y, floor - Roll(2f, 20f));
            into.Add(new Mote
            {
                Look = Look.Star, At = place, Move = Around(Roll(0.2f, 1.6f)) - new Vector2(0f, 0.4f), Drag = 0.95f, Fall = 0.008f, Age = -Roll(0f, 12f),
                Length = Roll(30f, 74f), Color = P.Mix(Chance(0.6f) ? light : other, Color.White, Roll(0.3f, 0.8f)), Light = true, Seed = Any
            });
        }
    }

    /// <summary>
    ///     What's left of a blow of a type, over and around whoever took it.
    /// </summary>
    /// <param name="floor">Where the ground is under it.</param>
    /// <param name="way">Which way the blow went: 1 to the right, -1 to the left.</param>
    public static void Leave(Motes into, int type, Vector2 at, float floor, float strength, int way)
    {
        Color light = Light(type), other = Other(type);
        var many = 0.45f + 0.75f * strength;
        int Count(float of) => (int)(of * many);
        Color Either(float white = 0f) => P.Mix(Chance(0.6f) ? light : other, Color.White, white);

        switch (type)
        {
            case Fire:
                for (var i = 0; i < Count(26); i++)
                {
                    into.Add(new Mote
                    {
                        Look = Look.Flame, At = at + new Vector2(Roll(-24f, 24f), Roll(-6f, 26f)), Move = new Vector2(Roll(-1f, 1f) + way * 0.6f, Roll(-2.4f, -0.5f)), Fall = -0.035f, Drag = 0.97f, Sway = 0.5f,
                        Age = -Roll(0f, 20f), Length = Roll(26f, 52f), Color = P.Mix(light, other, Roll(0f, 0.8f)), Light = true, Seed = Any
                    });
                }

                for (var i = 0; i < Count(30); i++)
                    into.Add(new Mote { Look = Look.Dot, At = at + Around(Roll(2f, 26f)), Move = new Vector2(Roll(-2f, 2f) + way, Roll(-3.4f, -0.6f)), Fall = -0.012f, Drag = 0.97f, Sway = 0.8f, Age = -Roll(0f, 30f), Length = Roll(40f, 90f), Size = 1.4f, Color = P.Mix(light, other, Roll(0f, 1f)), Light = true, Seed = Any });
                for (var i = 0; i < Count(6); i++)
                    into.Add(new Mote { Look = Look.Puff, At = at + new Vector2(Roll(-20f, 20f), Roll(-20f, 4f)), Move = new Vector2(Roll(-0.4f, 0.4f), Roll(-1.2f, -0.6f)), Age = -Roll(14f, 34f), Length = Roll(40f, 60f), Color = new Color(58, 46, 60) * 0.7f, Seed = Any });
                break;

            case Water:
                for (var i = 0; i < Count(34); i++)
                    into.Add(new Mote { Look = Look.Drop, At = at + Around(Roll(0f, 14f)), Move = new Vector2(Roll(-3f, 3f) + way * 1.4f, Roll(-6f, -1.4f)), Fall = 0.22f, Drag = 0.985f, Floor = floor, Length = Roll(50f, 90f), Color = P.Mix(light, other, Roll(0.1f, 1f)), Seed = Any });
                for (var i = 0; i < Count(9); i++)
                    into.Add(new Mote { Look = Look.Bubble, At = at + Around(Roll(6f, 34f)), Move = new Vector2(Roll(-0.3f, 0.3f), Roll(-1f, -0.4f)), Sway = 0.5f, Age = -Roll(0f, 24f), Length = Roll(44f, 80f), Color = other, Seed = Any });
                break;

            case Grass:
                for (var i = 0; i < Count(26); i++)
                {
                    into.Add(new Mote
                    {
                        Look = Chance(0.75f) ? Look.Leaf : Look.Petal, At = at + Around(Roll(2f, 22f)), Move = Around(Roll(1f, 5f)) + new Vector2(way, -1.2f), Drag = 0.94f, Fall = 0.035f, Sway = 1.1f, Curl = Roll(-0.03f, 0.03f), Spin = Roll(0.08f, 0.2f),
                        Floor = floor, Length = Roll(70f, 130f), Color = Chance(0.8f) ? P.Mix(new Color(66, 176, 78), other, Roll(0f, 0.6f)) : new Color(255, 170, 206), Seed = Any
                    });
                }

                break;

            case Electric:
                for (var i = 0; i < Count(30); i++)
                    into.Add(new Mote { Look = Look.Line, At = at + Around(Roll(4f, 30f)), Move = Around(Roll(1f, 5f)), Curl = Roll(-0.4f, 0.4f), Drag = 0.93f, Age = -Roll(0f, 26f), Length = Roll(8f, 18f), Size = 2f, Color = P.Mix(Chance(0.7f) ? light : other, Color.White, 0.4f), Light = true });
                for (var i = 0; i < Count(12); i++)
                    into.Add(new Mote { Look = Look.Dot, At = at, Move = Around(Roll(2f, 5f)), Fall = 0.14f, Drag = 0.98f, Floor = floor, Length = Roll(30f, 56f), Size = 1.4f, Color = light, Light = true });
                break;

            case Ice:
                for (var i = 0; i < Count(16); i++)
                    into.Add(new Mote { Look = Look.Crystal, At = at + Around(Roll(0f, 12f)), Move = Around(Roll(2f, 6f)) + new Vector2(way * 0.6f, -1.6f), Fall = 0.2f, Drag = 0.985f, Spin = Roll(0.1f, 0.3f), Floor = floor, Length = Roll(44f, 80f), Color = P.Mix(light, Color.White, Roll(0f, 0.6f)), Seed = Any });
                for (var i = 0; i < Count(26); i++)
                    into.Add(new Mote { Look = Look.Flake, At = at + Around(Roll(4f, 44f)), Move = Around(Roll(0.3f, 1.4f)), Drag = 0.96f, Fall = 0.014f, Sway = 0.5f, Age = -Roll(0f, 20f), Length = Roll(60f, 110f), Color = other, Light = true, Seed = Any });
                break;

            case Fighting:
                for (var i = 0; i < Count(16); i++)
                    into.Add(new Mote { Look = Look.Line, At = at, Move = new Vector2(way * Roll(4f, 13f), Roll(-4f, 4f)), Drag = 0.86f, Length = Roll(14f, 24f), Size = 3f, Color = Either(0.4f), Light = true });
                for (var i = 0; i < Count(9); i++)
                    into.Add(new Mote { Look = Look.Rock, At = new Vector2(at.X + Roll(-18f, 18f), floor - 2f), Move = new Vector2(Roll(-2f, 2f) + way, Roll(-4.4f, -2f)), Fall = 0.24f, Floor = floor, Spin = 0.1f, Length = Roll(40f, 64f), Color = new Color(168, 142, 120), Seed = Any });
                break;

            case Poison:
                for (var i = 0; i < Count(22); i++)
                    into.Add(new Mote { Look = Look.Bubble, At = at + new Vector2(Roll(-26f, 26f), Roll(-10f, 26f)), Move = new Vector2(Roll(-0.4f, 0.4f), Roll(-1.3f, -0.4f)), Sway = 0.6f, Age = -Roll(0f, 34f), Length = Roll(36f, 74f), Color = Chance(0.75f) ? light : other, Seed = Any });
                for (var i = 0; i < Count(9); i++)
                    into.Add(new Mote { Look = Look.Puff, At = at + Around(Roll(4f, 24f)), Move = new Vector2(Roll(-0.5f, 0.5f), Roll(-0.7f, 0f)), Length = Roll(40f, 66f), Age = -Roll(0f, 16f), Color = P.Mix(light, Color.Black, 0.35f) * 0.8f, Seed = Any });
                break;

            case Ground:
            case Rock:
                for (var i = 0; i < Count(type == Rock ? 22 : 14); i++)
                    into.Add(new Mote { Look = Look.Rock, At = new Vector2(at.X + Roll(-20f, 20f), type == Rock ? at.Y + Roll(-12f, 12f) : floor - 2f), Move = new Vector2(Roll(-3f, 3f) + way * 0.8f, Roll(-6f, -2f)), Fall = 0.25f, Floor = floor, Spin = Roll(0.05f, 0.2f), Length = Roll(54f, 96f), Color = P.Mix(new Color(150, 118, 92), other, Roll(0f, 0.45f)), Seed = Any });
                for (var i = 0; i < Count(16); i++)
                    into.Add(new Mote { Look = Look.Puff, At = new Vector2(at.X + Roll(-24f, 24f), floor - Roll(2f, 12f)), Move = new Vector2(Roll(-2.6f, 2.6f), Roll(-0.7f, -0.1f)), Drag = 0.95f, Age = -Roll(0f, 10f), Length = Roll(36f, 66f), Color = P.Mix(new Color(176, 140, 106), other, 0.3f) * 0.85f, Seed = Any });
                break;

            case Flying:
                for (var i = 0; i < Count(13); i++)
                    into.Add(new Mote { Look = Look.Feather, At = at + Around(Roll(2f, 18f)), Move = Around(Roll(1f, 4f)) + new Vector2(way, -1.4f), Drag = 0.94f, Fall = 0.022f, Sway = 1.3f, Spin = 0.07f, Floor = floor, Length = Roll(90f, 150f), Color = P.Mix(light, Color.White, Roll(0.3f, 0.9f)), Seed = Any });
                for (var i = 0; i < Count(14); i++)
                    into.Add(new Mote { Look = Look.Line, At = at + new Vector2(-way * Roll(20f, 60f), Roll(-34f, 24f)), Move = new Vector2(way * Roll(6f, 12f), Roll(-0.6f, 0.6f)), Curl = -way * Roll(0f, 0.05f), Drag = 0.95f, Age = -Roll(0f, 12f), Length = Roll(16f, 28f), Size = 2f, Color = other * 0.8f, Light = true });
                break;

            case Psychic:
                for (var i = 0; i < Count(26); i++)
                {
                    // Turning around whoever took it
                    var from = Around(Roll(22f, 46f), 0.7f);
                    into.Add(new Mote { Look = Chance(0.6f) ? Look.Star : Look.Dot, At = at + from, Move = Motes.Turn(from, MathHelper.PiOver2) * 0.075f, Curl = 0.075f, Age = -Roll(0f, 16f), Length = Roll(40f, 76f), Size = 2f, Color = Either(0.3f), Light = true, Seed = Any });
                }

                break;

            case Bug:
                for (var i = 0; i < Count(30); i++)
                    into.Add(new Mote { Look = Look.Dot, At = at + Around(Roll(4f, 26f)), Move = Around(Roll(1f, 3f)), Curl = Roll(-0.16f, 0.16f), Age = -Roll(0f, 14f), Length = Roll(30f, 66f), Size = 1.4f, Color = Either(), Light = true });
                for (var i = 0; i < Count(8); i++)
                    into.Add(new Mote { Look = Look.Leaf, At = at + Around(6f), Move = Around(Roll(1f, 3f)), Drag = 0.94f, Fall = 0.03f, Sway = 0.9f, Spin = 0.15f, Floor = floor, Length = Roll(60f, 90f), Color = new Color(126, 172, 60), Seed = Any });
                break;

            case Ghost:
            case Dark:
                for (var i = 0; i < Count(20); i++)
                    into.Add(new Mote { Look = Look.Wisp, At = at + Around(Roll(6f, 34f)), Move = new Vector2(Roll(-0.7f, 0.7f), Roll(-1.8f, -0.5f)), Drag = 0.985f, Sway = 0.7f, Spin = 0.16f, Age = -Roll(0f, 22f), Length = Roll(40f, 76f), Color = type == Dark ? P.Mix(new Color(44, 24, 62), other, Roll(0f, 0.35f)) : Either(), Light = type == Ghost, Seed = Any });
                break;

            case Steel:
                for (var i = 0; i < Count(26); i++)
                    into.Add(new Mote { Look = Look.Line, At = at, Move = Around(Roll(3f, 8f)) + new Vector2(way * 1.5f, -2f), Fall = 0.22f, Drag = 0.98f, Floor = floor, Length = Roll(20f, 40f), Size = 2f, Color = P.Mix(new Color(255, 206, 110), Color.White, Roll(0f, 0.8f)), Light = true });
                break;

            case Dragon:
                for (var i = 0; i < Count(26); i++)
                {
                    var from = Around(Roll(10f, 30f), 0.8f);
                    into.Add(new Mote { Look = Chance(0.65f) ? Look.Flame : Look.Star, At = at + from, Move = Motes.Turn(from, 1.1f) * 0.1f + new Vector2(0f, -0.5f), Curl = 0.05f, Drag = 0.99f, Age = -Roll(0f, 18f), Length = Roll(34f, 66f), Color = P.Mix(light, other, Roll(0f, 1f)), Light = true, Seed = Any });
                }

                break;

            case Fairy:
                for (var i = 0; i < Count(12); i++)
                    into.Add(new Mote { Look = Look.Heart, At = at + new Vector2(Roll(-26f, 26f), Roll(-14f, 22f)), Move = new Vector2(Roll(-0.5f, 0.5f), Roll(-1.5f, -0.6f)), Sway = 0.6f, Age = -Roll(0f, 26f), Length = Roll(44f, 76f), Color = P.Mix(light, Color.White, Roll(0f, 0.5f)), Seed = Any });
                for (var i = 0; i < Count(20); i++)
                    into.Add(new Mote { Look = Look.Star, At = at + Around(Roll(8f, 44f)), Move = new Vector2(0f, Roll(-0.8f, 0.2f)), Sway = 0.4f, Age = -Roll(0f, 26f), Length = Roll(40f, 80f), Color = Either(0.3f), Light = true, Seed = Any });
                break;

            default:
                for (var i = 0; i < Count(12); i++)
                    into.Add(new Mote { Look = Look.Puff, At = at + Around(Roll(2f, 16f)), Move = Around(Roll(0.6f, 2.4f)), Drag = 0.93f, Length = Roll(26f, 44f), Color = new Color(226, 220, 236) * 0.75f, Seed = Any });
                for (var i = 0; i < Count(8); i++)
                    into.Add(new Mote { Look = Look.Dot, At = at, Move = Around(Roll(2f, 5f)), Fall = 0.16f, Floor = floor, Length = Roll(30f, 50f), Size = 1.6f, Color = light });
                break;
        }
    }

    // How each type looks on its way: what it's made of, and whether that's light
    private static (Look Look, bool Light, float Fall, float Spin) Matter(int type) => type switch
    {
        Fire => (Look.Flame, true, -0.02f, 0f),
        Water => (Look.Drop, false, 0.05f, 0f),
        Grass => (Look.Leaf, false, 0.01f, 0.25f),
        Electric => (Look.Line, true, 0f, 0f),
        Ice => (Look.Flake, true, 0.01f, 0f),
        Poison => (Look.Bubble, false, -0.01f, 0f),
        Ground or Rock => (Look.Rock, false, 0.06f, 0.2f),
        Flying => (Look.Line, true, 0f, 0f),
        Ghost => (Look.Wisp, true, -0.02f, 0.2f),
        Dark => (Look.Wisp, false, -0.02f, 0.2f),
        Dragon => (Look.Flame, true, -0.01f, 0f),
        Fairy => (Look.Heart, false, -0.01f, 0f),
        _ => (Look.Star, true, 0f, 0f)
    };

    private static Color Tone(int type) => type switch
    {
        Ground or Rock => P.Mix(new Color(150, 118, 92), Other(type), Roll(0f, 0.5f)),
        Dark => P.Mix(new Color(44, 24, 62), Other(type), Roll(0f, 0.4f)),
        Grass => P.Mix(new Color(66, 176, 78), Other(type), Roll(0f, 0.6f)),
        _ => P.Mix(Light(type), Other(type), Roll(0f, 0.8f))
    };

    /// <summary>
    ///     What something of a type leaves behind as it flies. Call it every tick.
    /// </summary>
    public static void Trail(Motes into, int type, Vector2 at, Vector2 move, float size)
    {
        var (look, light, fall, spin) = Matter(type);
        for (var i = 0; i < 2; i++)
            into.Add(new Mote { Look = look, At = at - move * Dice.NextSingle() + Around(Roll(0f, 9f * size)), Move = move * Roll(0.05f, 0.3f) + Around(0.5f), Drag = 0.94f, Fall = fall, Spin = spin, Length = Roll(16f, 34f), Color = Tone(type), Light = light, Seed = Any });
        into.Add(new Mote { Look = Look.Dot, At = at - move * Dice.NextSingle() + Around(Roll(0f, 7f * size)), Move = Around(0.4f), Length = Roll(14f, 30f), Size = 1.5f, Color = P.Mix(Light(type), Color.White, 0.4f), Light = true });
        if (Chance(0.3f))
            into.Add(new Mote { Look = Look.Star, At = at + Around(Roll(4f, 14f * size)), Move = Around(0.3f), Length = Roll(24f, 44f), Color = P.Mix(Other(type), Color.White, 0.5f), Light = true, Seed = Any });
    }

    /// <summary>
    ///     A jet of a type from one place to another: fire, water, leaves... Call it every tick while it goes on.
    /// </summary>
    public static void Jet(Motes into, int type, Vector2 from, Vector2 to, float size)
    {
        var (look, light, _, spin) = Matter(type);
        var way = to - from;
        var reach = Math.Max(1f, way.Length());
        way /= reach;
        from += way * 20f;
        for (var i = 0; i < 2f + 4f * size; i++)
        {
            var ticks = Roll(11f, 17f);
            // It opens as it goes
            var open = Roll(-1f, 1f) * (6f + 20f * size);
            into.Add(new Mote
            {
                Look = look, At = from + Around(4f * size), Move = way * (reach / ticks) + new Vector2(-way.Y, way.X) * open / ticks, Age = -Dice.NextSingle(), Length = ticks + Roll(2f, 8f), Spin = spin, Sway = 0.4f,
                Color = Tone(type), Light = light, Seed = Any, Size = look is Look.Line ? 3f : 2f
            });
        }

        if (type is Fire or Dragon or Ice or Water)
            into.Add(new Mote { Look = Look.Puff, At = from, Move = way * (reach / 16f), Length = 20f, Color = P.Mix(Light(type), Color.White, 0.3f) * 0.5f, Light = true, Seed = Any });
    }

    /// <summary>
    ///     Lights of a type rising around someone who gathers strength. Call it every tick while it goes on.
    /// </summary>
    public static void Aura(Motes into, int type, Vector2 feet, float radius)
    {
        var (look, light, _, spin) = Matter(type);
        into.Add(new Mote { Look = Look.Line, At = feet + new Vector2(Roll(-radius, radius), Roll(-6f, 2f)), Move = new Vector2(0f, -Roll(2f, 4.4f)), Drag = 0.96f, Length = Roll(14f, 26f), Size = 2f, Color = Tone(type), Light = true });
        if (Chance(0.55f))
            into.Add(new Mote { Look = look == Look.Line ? Look.Star : look, At = feet + new Vector2(Roll(-radius, radius), Roll(-30f, 0f)), Move = new Vector2(0f, -Roll(0.6f, 1.6f)), Sway = 0.7f, Spin = spin, Length = Roll(30f, 52f), Color = Tone(type), Light = light, Seed = Any });
    }

    /// <summary>
    ///     What someone of a type lets out now and then, only by being there: an ember, a drop, a leaf...
    /// </summary>
    /// <param name="half">Half of how big it is.</param>
    /// <param name="floor">Where the ground is under it.</param>
    public static void Breath(Motes into, int type, Vector2 middle, Vector2 half, float floor)
    {
        var at = middle + new Vector2(Roll(-half.X, half.X), Roll(-half.Y, half.Y * 0.5f));
        switch (type)
        {
            case Fire:
                for (var i = 0; i < 2; i++)
                    into.Add(new Mote { Look = Look.Dot, At = at + Around(4f), Move = new Vector2(Roll(-0.3f, 0.3f), Roll(-1.2f, -0.6f)), Sway = 0.5f, Age = -i * 5f, Length = Roll(36f, 64f), Size = 1.4f, Color = P.Mix(Light(type), Other(type), Roll(0f, 1f)), Light = true, Seed = Any });
                break;
            case Water:
                into.Add(new Mote { Look = Look.Drop, At = at, Move = new Vector2(Roll(-0.3f, 0.3f), 0f), Fall = 0.12f, Floor = floor, Length = 60f, Color = P.Mix(Light(type), Other(type), Roll(0.2f, 0.8f)), Seed = Any });
                break;
            case Grass:
                into.Add(new Mote { Look = Look.Leaf, At = at, Move = new Vector2(Roll(-0.4f, 0.4f), -0.4f), Fall = 0.012f, Sway = 0.7f, Spin = 0.1f, Floor = floor, Length = Roll(70f, 120f), Color = P.Mix(new Color(66, 176, 78), Other(type), Roll(0f, 0.6f)), Seed = Any });
                break;
            case Electric:
                for (var i = 0; i < 3; i++)
                    into.Add(new Mote { Look = Look.Line, At = at + Around(5f), Move = Around(Roll(1f, 2.4f)), Curl = Roll(-0.4f, 0.4f), Drag = 0.93f, Age = -i * 3f, Length = Roll(7f, 12f), Size = 2f, Color = P.Mix(Light(type), Color.White, 0.4f), Light = true });
                break;
            case Ice:
                into.Add(new Mote { Look = Look.Flake, At = at, Move = new Vector2(Roll(-0.3f, 0.3f), 0.2f), Fall = 0.005f, Sway = 0.4f, Length = Roll(60f, 100f), Color = Other(type), Light = true, Seed = Any });
                break;
            case Poison:
                into.Add(new Mote { Look = Look.Bubble, At = at, Move = new Vector2(Roll(-0.2f, 0.2f), Roll(-0.8f, -0.4f)), Sway = 0.4f, Length = Roll(36f, 60f), Color = Light(type) * 0.9f, Seed = Any });
                break;
            case Ground or Rock:
                into.Add(new Mote { Look = Look.Dot, At = at, Move = new Vector2(Roll(-0.4f, 0.4f), 0f), Fall = 0.12f, Floor = floor, Length = Roll(40f, 60f), Size = 1.4f, Color = P.Mix(new Color(150, 118, 92), Other(type), Roll(0f, 0.4f)) });
                break;
            case Flying:
                if (Chance(0.35f))
                    into.Add(new Mote { Look = Look.Feather, At = at, Move = new Vector2(Roll(-0.5f, 0.5f), -0.5f), Drag = 0.97f, Fall = 0.014f, Sway = 1.1f, Spin = 0.06f, Floor = floor, Length = Roll(90f, 140f), Color = P.Mix(Light(type), Color.White, 0.6f), Seed = Any });
                break;
            case Ghost or Dark:
                into.Add(new Mote { Look = Look.Wisp, At = at, Move = new Vector2(Roll(-0.3f, 0.3f), Roll(-0.9f, -0.4f)), Sway = 0.5f, Spin = 0.14f, Length = Roll(44f, 76f), Color = type == Dark ? new Color(60, 34, 84) * 0.8f : Light(type) * 0.8f, Light = type == Ghost, Seed = Any });
                break;
            case Dragon:
                into.Add(new Mote { Look = Look.Flame, At = at, Move = new Vector2(Roll(-0.3f, 0.3f), Roll(-0.9f, -0.4f)), Length = Roll(30f, 50f), Color = P.Mix(Light(type), Other(type), Roll(0f, 1f)) * 0.8f, Light = true, Seed = Any });
                break;
            case Fairy when Chance(0.4f):
                into.Add(new Mote { Look = Look.Heart, At = at, Move = new Vector2(Roll(-0.2f, 0.2f), Roll(-0.8f, -0.4f)), Sway = 0.4f, Length = Roll(44f, 66f), Color = Light(type), Seed = Any });
                break;
            case Bug:
                into.Add(new Mote { Look = Look.Dot, At = at, Move = Around(Roll(0.5f, 1.2f)), Curl = Roll(-0.12f, 0.12f), Length = Roll(40f, 70f), Size = 1.3f, Color = Light(type), Light = true });
                break;
            default:
                // The plain ones only once in a while
                if (type is not (Normal or Fighting) || Chance(0.3f))
                    into.Add(new Mote { Look = Look.Star, At = at, Move = new Vector2(0f, Roll(-0.3f, 0f)), Length = Roll(30f, 56f), Color = P.Mix(Light(type), Color.White, 0.4f) * 0.9f, Light = true, Seed = Any });
                break;
        }
    }

    /// <summary>
    ///     Strength going from one to the other. Call it every tick while it goes on.
    /// </summary>
    public static void Drain(Motes into, int type, Vector2 from, Vector2 to)
    {
        for (var i = 0; i < 2; i++)
        {
            var ticks = Roll(24f, 40f);
            const float fall = 0.09f;
            var at = from + Around(Roll(4f, 18f));
            var goal = to + Around(Roll(0f, 8f));
            into.Add(new Mote { Look = Chance(0.4f) ? Look.Star : Look.Dot, At = at, Move = new Vector2((goal.X - at.X) / ticks, (goal.Y - at.Y) / ticks - fall * ticks * 0.5f), Fall = fall, Length = ticks, Color = P.Mix(Tone(type), Color.White, 0.3f), Light = true, Seed = Any });
        }
    }
}
