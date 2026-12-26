using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Core;

namespace Pokerraria.Content.Depth;

/// <summary>
///     The Pokémon who are in the hall of the Center: those the player keeps in the PC, if there are any. They sit on the rug,
///     play, take a walk or sleep in the ward, and all of them jump when the heart beats. Always drawn with the pictures the
///     mod has of them.
/// </summary>
internal sealed class CenterGuests
{
    internal sealed class Guest
    {
        public string Who;
        public PokemonData Data; // One of the player's, or nothing
        public Vector3 At, Goal;
        public bool Right, Walks, Lies;
        public PokemonAnimState Doing;
        public float Tick, Left, Hop;
    }

    /// <summary>
    ///     Finds a picture of one of them: what it's doing, for how long, and gives the point of it that goes on its feet and
    ///     how big its pixels are.
    /// </summary>
    public delegate bool Finder(Guest guest, PokemonAnimState doing, float tick, out Texture2D picture, out Rectangle from, out Vector2 foot, out float size);

    public Finder Find;

    public readonly List<Guest> All = [];

    /// <summary>
    ///     How many can be in it, those in bed included.
    /// </summary>
    public static int Room => Seats.Length + CenterHall.Beds.Length + 2;

    // On the rug, on the sofa and on the mat with the toys, and whether they look right
    private static readonly (Vector3 At, bool Right)[] Seats =
    [
        (CenterHall.RugAt + new Vector3(-62f, 0f, 14f), true), (CenterHall.RugAt + new Vector3(58f, 0f, 26f), false), (CenterHall.RugAt + new Vector3(-8f, 0f, -34f), true), (new Vector3(-262f, -24f, 452f), true),
        (new Vector3(184f, -3f, 312f), true), (new Vector3(236f, -3f, 300f), false), (CenterHall.RugAt + new Vector3(8f, 0f, 58f), false)
    ];

    // Where those who walk go around
    private static readonly (float X0, float X1, float Z0, float Z1) Free = (-92f, 78f, 262f, 420f);

    private int _seed;

    private float Roll() => GUI.TurnBased.BattlePaint.Hash(++_seed * 37 + 11);

    /// <summary>
    ///     Everyone goes to a place.
    /// </summary>
    public void Fill(IReadOnlyList<(string Who, PokemonData Data)> who, int seed)
    {
        All.Clear();
        _seed = seed;
        for (var i = 0; i < Math.Min(who.Count, Room); i++)
        {
            var guest = new Guest { Who = who[i].Who, Data = who[i].Data, Left = 60f + 200f * Roll() };
            // The ward and the walk first, so there's always someone in them
            if (i is 1 or 4)
                (guest.At, guest.Lies, guest.Doing, guest.Right) = (CenterHall.Beds[i / 4] - new Vector3(4f, 0f, 4f), true, PokemonAnimState.Sleep, true);
            else if (i is 2 or 6)
            {
                (guest.Walks, guest.At) = (true, new Vector3(MathHelper.Lerp(Free.X0, Free.X1, Roll()), 0f, MathHelper.Lerp(Free.Z0, Free.Z1, Roll())));
                guest.Goal = guest.At;
            }
            else
                (guest.At, guest.Right) = Seats[i - (i > 6 ? 4 : i > 4 ? 3 : i > 2 ? 2 : i > 1 ? 1 : 0)];
            All.Add(guest);
        }
    }

    /// <param name="cheer">Whether the heart is beating for someone.</param>
    /// <param name="visitor">Where the player is across the hall, if they're in it.</param>
    public void Update(bool cheer, float? visitor)
    {
        foreach (var guest in All)
        {
            guest.Tick++;
            guest.Hop = Math.Max(0f, guest.Hop - 1f / 26f);
            if (guest.Lies)
                continue;
            if (cheer && guest.Hop <= 0f && Roll() < 0.09f)
                guest.Hop = 1f;
            if (guest.Walks && Walk(guest))
                continue;
            // Someone came in: they look
            if (visitor is { } x && guest.Doing != PokemonAnimState.Sleep && MathF.Abs(x - guest.At.X) is > 24f and < 260f && Roll() < 0.02f)
                guest.Right = x > guest.At.X;
            if (--guest.Left > 0f)
                continue;
            var next = Roll();
            if (guest.Walks && next < 0.6f)
            {
                guest.Goal = new Vector3(MathHelper.Lerp(Free.X0, Free.X1, Roll()), 0f, MathHelper.Lerp(Free.Z0, Free.Z1, Roll()));
                continue;
            }

            Do(guest, next switch { < 0.16f => PokemonAnimState.Sleep, < 0.34f => PokemonAnimState.Eat, < 0.46f => PokemonAnimState.Sit, < 0.6f => PokemonAnimState.Pose, _ => PokemonAnimState.Idle });
            guest.Left = guest.Doing == PokemonAnimState.Sleep ? 700f + 900f * Roll() : guest.Doing == PokemonAnimState.Idle ? 200f + 420f * Roll() : 90f + 80f * Roll();
        }
    }

    // One step to where it's going. False when it's there
    private static bool Walk(Guest guest)
    {
        var way = guest.Goal - guest.At;
        if (way.Length() < 3f)
        {
            if (guest.Doing == PokemonAnimState.Walk)
                (guest.Doing, guest.Tick, guest.Left) = (PokemonAnimState.Idle, 0f, 160f);
            return false;
        }

        if (guest.Doing != PokemonAnimState.Walk)
            (guest.Doing, guest.Tick) = (PokemonAnimState.Walk, 0f);
        guest.At += Vector3.Normalize(way) * 0.55f;
        if (MathF.Abs(way.X) > 4f)
            guest.Right = way.X > 0f;
        return true;
    }

    private static void Do(Guest guest, PokemonAnimState what)
    {
        if (guest.Doing != what)
            (guest.Doing, guest.Tick) = (what, 0f);
    }

    /// <param name="under">Whether it's what the floor shows of them.</param>
    public void Draw(Diorama d, Texture2D glow, Color room, float time, bool under)
    {
        if (Find == null)
            return;
        // The farthest first
        foreach (var guest in All.OrderByDescending(guest => guest.At.Z))
        {
            if (!Find(guest, guest.Hop > 0f && !guest.Lies ? PokemonAnimState.Hop : guest.Doing, guest.Tick, out var picture, out var from, out var foot, out var size))
                continue;
            var at = guest.At - new Vector3(0f, guest.Lies ? 1f : 13f * MathF.Sin(guest.Hop * MathF.PI), 0f);
            if (!under)
                d.Shadow(glow, guest.At - new Vector3(0f, 0.8f, 0f), MathHelper.Clamp(from.Width * size * 0.34f, 9f, 30f), 0.34f);
            d.Draw(new Standee
            {
                Picture = picture, From = from, At = under ? new Vector3(at.X, -at.Y, at.Z) : at, Origin = foot, Size = new Vector2(size, under ? -size : size), Tint = under ? room.MultiplyRGB(new Color(190, 186, 214)) : room,
                Mirrored = guest.Right
            });
            if (under || guest.Doing != PokemonAnimState.Sleep)
                continue;
            // A little breath of light over those who sleep
            for (var i = 0; i < 2; i++)
            {
                var life = (time * 0.28f + i * 0.5f + guest.At.X * 0.01f) % 1f;
                d.Draw(new Standee { Picture = glow, From = glow.Bounds, At = at + new Vector3(10f + 8f * MathF.Sin(life * 5f), -22f - 26f * life, -6f), Origin = glow.Size() / 2f, Size = new Vector2(0.07f + 0.05f * life), Tint = new Color(170, 200, 255) * (0.8f * MathF.Sin(life * MathF.PI)), Light = true });
            }
        }
    }
}
