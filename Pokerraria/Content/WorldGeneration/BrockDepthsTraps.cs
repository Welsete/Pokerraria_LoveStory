using Pokerraria.Content.Depth;
using Pokerraria.Content.Tiles.Gym;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     What moves in the caves before Brock's hall (see <see cref="BrockDepths" />): the ribs that give way, the floor that
///     falls behind whoever runs, the boulder on the stairs and the mountain's breath. The world's host decides what
///     happens to the tiles; the breath is each player's own.
/// </summary>
public sealed class BrockDepthsTraps : ModSystem
{
    #region Ribs

    private sealed class Rib
    {
        public Point From; // In the design
        public int Long, Held, Gone;
    }

    // Ticks from the first step until a rib falls, and until it's back
    private const int Holds = 44, Returns = 270;

    private static List<Rib> _ribs;

    private static List<Rib> Ribs => _ribs ??= BrockDepths.Runs('r').Select(run => new Rib { From = run.From, Long = run.Long }).ToList();

    private static bool Standing(Player player, float left, float right, float top)
        => player.active && !player.dead && player.velocity.Y >= 0f && MathF.Abs(player.position.Y + player.height - top) < 5f && player.position.X + player.width > left && player.position.X < right;

    private static void UpdateRibs(Rectangle area)
    {
        foreach (var rib in Ribs)
        {
            float left = (area.X + rib.From.X) * 16f, right = left + rib.Long * 16f, top = (area.Y + rib.From.Y) * 16f;
            if (rib.Gone > 0)
            {
                // Not over anyone
                if (++rib.Gone > Returns && !Main.player.Any(p => p.active && p.Hitbox.Intersects(new Rectangle((int)left - 8, (int)top - 20, rib.Long * 16 + 16, 56))))
                {
                    rib.Gone = 0;
                    Put(area, rib.From, rib.Long, (ushort)ModContent.TileType<LooseRib>());
                }

                continue;
            }

            if (rib.Held == 0 && !Main.player.Any(p => Standing(p, left, right, top)))
                continue;
            if (rib.Held++ == 0)
                SoundEngine.PlaySound(SoundID.DD2_SkeletonHurt with { Volume = 0.5f, Pitch = -0.5f }, new Vector2(left + 32f, top));
            if (rib.Held < Holds)
                continue;
            (rib.Held, rib.Gone) = (0, 1);
            Take(area, rib.From, rib.Long);
            SoundEngine.PlaySound(SoundID.DD2_SkeletonDeath with { Volume = 0.8f, Pitch = -0.3f }, new Vector2(left + 32f, top));
        }
    }

    #endregion

    #region The run

    private enum Run : byte { Still, Warns, Falls, Over }

    // Where the floor that falls starts and ends in the design, and where what goes under it comes from
    private const int FloorFrom = 197, FloorTo = 256, Den = 193;
    private const int WarnsFor = 32, StaysOpen = 260;
    private const float Speed = 3.4f; // A little more than someone runs without any help

    private static Run _run;
    private static int _runTime;
    private static float _front; // In the world

    /// <summary>
    ///     How far what runs under the floor has come, in the world, or null when nothing does...
    /// </summary>
    internal static float? Front => _run is Run.Warns or Run.Falls ? _front : null;

    /// <summary>
    ///     ...and whether the floor already falls behind it.
    /// </summary>
    internal static bool Falling => _run == Run.Falls;

    private static void UpdateRun(Rectangle area)
    {
        float Edge(int x) => (area.X + x) * 16f;
        var floor = (area.Y + BrockDepths.Floor) * 16f;
        bool Above(Player p, int from, int to) => p.active && !p.dead && p.Center.X > Edge(from) && p.Center.X < Edge(to) && p.Bottom.Y < floor + 8f && p.Bottom.Y > floor - 220f;
        _runTime++;
        switch (_run)
        {
            case Run.Still:
                // Not to those on their way back
                if (Main.player.Any(p => Above(p, 198, 206) && p.velocity.X > 0.5f))
                {
                    (_run, _runTime, _front) = (Run.Warns, 0, Edge(Den));
                    SoundEngine.PlaySound(SoundID.WormDig with { Volume = 1f, Pitch = -0.6f }, new Vector2(_front, floor));
                    CaveDepth.Wake(FloorFrom);
                }

                break;

            case Run.Warns:
                if (_runTime >= WarnsFor)
                    (_run, _runTime) = (Run.Falls, 0);
                break;

            case Run.Falls:
                _front += Speed;
                for (var x = FloorFrom; x <= FloorTo; x++)
                {
                    if (BrockDepths.At(x, BrockDepths.Floor) == 'f' && Edge(x) + 8f < _front && Main.tile[area.X + x, area.Y + BrockDepths.Floor].HasTile)
                        Take(area, new Point(x, BrockDepths.Floor), 1);
                }

                if (_runTime % 16 == 0)
                    SoundEngine.PlaySound(SoundID.DeerclopsRubbleAttack with { Volume = 0.6f, Pitch = -0.3f, MaxInstances = 4 }, new Vector2(_front, floor));
                if (_front > Edge(FloorTo + 2))
                    (_run, _runTime) = (Run.Over, 0);
                break;

            case Run.Over:
                // Back once nobody is over it anymore. Whoever fell has a rope at the start
                if (_runTime < StaysOpen || Main.player.Any(p => Above(p, FloorFrom - 1, FloorTo + 2)))
                    break;
                PutFloor(area);
                (_run, _runTime) = (Run.Still, 0);
                break;
        }
    }

    private static void PutFloor(Rectangle area)
    {
        foreach (var (from, wide) in BrockDepths.Runs('f'))
            Put(area, from, wide, (ushort)ModContent.TileType<GymRock>());
    }

    #endregion

    #region The boulder

    private const int Rests = 480; // Ticks between a boulder and the next

    private static int _boulderWait, _boulderComes;

    private static void UpdateBoulder(Rectangle area)
    {
        var type = ModContent.ProjectileType<MountainBoulder>();
        if (_boulderWait > 0)
        {
            _boulderWait--;
            return;
        }

        if (_boulderComes == 0)
        {
            var zone = new Rectangle((area.X + 120) * 16, area.Y * 16, 7 * 16, 17 * 16);
            if (Main.projectile.Any(p => p.active && p.type == type) || !Main.player.Any(p => p.active && !p.dead && zone.Contains(p.Center.ToPoint())))
                return;
            SoundEngine.PlaySound(SoundID.DD2_OgreGroundPound with { Volume = 1f, Pitch = -0.6f }, zone.Center.ToVector2());
            CaveDepth.Wake(114);
        }

        if (++_boulderComes < 18)
            return;
        (_boulderComes, _boulderWait) = (0, Rests);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.NewProjectile(new EntitySource_WorldEvent(), MountainBoulder.Start(area), Vector2.Zero, type, 34, 11f, Main.myPlayer);
    }

    #endregion

    #region The breath

    /// <summary>
    ///     One of the mountain's three mouths.
    /// </summary>
    /// <param name="Left">Where it is in the design: its first tile...</param>
    /// <param name="Floor">...and its row.</param>
    /// <param name="Top">How high its breath carries someone's feet, in rows.</param>
    internal readonly record struct Mouth(int Left, int Floor, int Top);

    internal static readonly Mouth[] Mouths = [new(80, 39, 15), new(88, 30, 10), new(96, 22, 7)];

    // How long it takes from one breath to the next, how long before it it's felt, and how long it lasts
    internal const int BreathEvery = 176, BreathWarns = 40, BreathLasts = 74;

    /// <summary>
    ///     How far into its breath a mouth is: less than 0 while it's only felt, up to <see cref="BreathLasts" /> while it
    ///     blows, or null when it rests.
    /// </summary>
    internal static int? BreathOf(int mouth)
    {
        var t = (int)((Main.GameUpdateCount + (uint)(mouth * 58)) % BreathEvery) - BreathWarns;
        return t < BreathLasts ? t : null;
    }

    /// <summary>
    ///     Where a mouth's breath goes through, in the world.
    /// </summary>
    internal static Rectangle Column(Rectangle area, Mouth mouth)
        => new((area.X + mouth.Left) * 16, (area.Y + mouth.Top) * 16, 48, (mouth.Floor - mouth.Top) * 16);

    #endregion

    /// <summary>
    ///     How far a loose tile is from its place while it shakes.
    /// </summary>
    internal static Vector2 ShakeAt(int i, int j)
    {
        if (!_shakes)
            return Vector2.Zero;
        var area = BrockGymSystem.Depths;
        int x = i - area.X, y = j - area.Y;
        if (x < 30 || x > FloorTo || y > BrockDepths.Floor)
            return Vector2.Zero;
        switch (BrockDepths.At(x, y))
        {
            case 'r':
                foreach (var rib in Ribs)
                {
                    if (rib.Held > 0 && y == rib.From.Y && x >= rib.From.X && x < rib.From.X + rib.Long)
                        return new Vector2(MathF.Sin(rib.Held * 1.9f) * (0.6f + rib.Held * 0.04f), MathF.Sin(rib.Held * 2.7f) * 1f + rib.Held * 0.04f);
                }

                break;
            case 'f' when _run is Run.Warns or Run.Falls:
                var near = 1f - (i * 16f - _front) / 260f;
                if (near is > 0f and < 1.4f)
                    return new Vector2(0f, MathF.Sin(Main.GameUpdateCount * 1.3f + x * 1.7f) * 2.2f * near);
                break;
        }

        return Vector2.Zero;
    }

    private static bool _shakes;

    public override void ClearWorld() => Rest();

    private static void Rest()
    {
        (_run, _runTime, _boulderWait, _boulderComes, _shakes) = (Run.Still, 0, 0, 0, false);
        foreach (var rib in Ribs)
            (rib.Held, rib.Gone) = (0, 0);
    }

    /// <summary>
    ///     Everything where it was.
    /// </summary>
    internal static void Restore(Rectangle area)
    {
        Rest();
        foreach (var rib in Ribs)
            Put(area, rib.From, rib.Long, (ushort)ModContent.TileType<LooseRib>());
        PutFloor(area);
    }

    // Everyone follows what happens on their own, and only the world's host changes the tiles
    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !BrockGymSystem.HasDepths)
            return;
        var area = BrockGymSystem.Depths;
        if (!Main.player.Any(p => p.active && area.Contains(p.Center.ToTileCoordinates())))
            return;
        UpdateRibs(area);
        UpdateRun(area);
        UpdateBoulder(area);
        _shakes = _run is Run.Warns or Run.Falls || Ribs.Any(rib => rib.Held > 0);
    }

    // The protection is for everyone else
    private static void Take(Rectangle area, Point from, int wide)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        for (var x = 0; x < wide; x++)
        {
            var tile = Main.tile[area.X + from.X + x, area.Y + from.Y];
            tile.ClearTile();
        }

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, area.X + from.X, area.Y + from.Y, wide, 1);
    }

    private static void Put(Rectangle area, Point from, int wide, ushort type)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        for (var x = 0; x < wide; x++)
            BrockDungeon.Block(area.X + from.X + x, area.Y + from.Y, type);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, area.X + from.X, area.Y + from.Y, wide, 1);
    }
}

/// <summary>
///     The mountain's breath carries whoever is in it (see <see cref="BrockDepthsTraps.Mouths" />).
/// </summary>
public sealed class BrockDepthsPlayer : ModPlayer
{
    private const float Lift = 6.8f;

    public override void PreUpdateMovement()
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead || !BrockGymSystem.HasDepths)
            return;
        var area = BrockGymSystem.Depths;
        for (var i = 0; i < BrockDepthsTraps.Mouths.Length; i++)
        {
            if (BrockDepthsTraps.BreathOf(i) is not >= 0)
                continue;
            var column = BrockDepthsTraps.Column(area, BrockDepthsTraps.Mouths[i]);
            if (Player.Center.X < column.Left - 4 || Player.Center.X > column.Right + 4 || Player.Bottom.Y < column.Top || Player.Bottom.Y > column.Bottom + 6)
                continue;
            Player.velocity.Y = Math.Max(Player.velocity.Y - 1.3f, -Lift);
            Player.fallStart = Player.fallStart2 = (int)(Player.position.Y / 16f);
            return;
        }
    }
}

/// <summary>
///     The boulder that comes down the old stairs after whoever takes them, until it falls in the pit at their end. It
///     follows the stairs by itself, over the hollow where someone fits. With the 3D scenery on it's part of it.
/// </summary>
public sealed class MountainBoulder : ModProjectile
{
    public const float Radius = 35f;

    private const float Drops = 20f; // Ticks of falling from the ceiling before it rolls
    private const int From = 116, Bends = 121, Ends = 147, Pit = 149; // Columns of the design
    private const int High = 14, Low = BrockDepths.Floor, Bottom = 41; // Rows

    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.Boulder;

    private ref float Time => ref Projectile.ai[0];

    /// <summary>
    ///     How much it has turned, in radians.
    /// </summary>
    public ref float Turned => ref Projectile.localAI[0];

    public static Vector2 Start(Rectangle area) => new((area.X + From) * 16f, (area.Y + 3) * 16f);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 54;
        Projectile.hostile = true;
        Projectile.trap = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 900;
        Projectile.netImportant = true;
    }

    // Where its middle is over the stairs
    private static float Over(Rectangle area, float x)
    {
        var column = x / 16f - area.X;
        var t = MathHelper.Clamp((column - Bends) / (Ends - Bends), 0f, 1f);
        return (area.Y + MathHelper.Lerp(High, Low, t)) * 16f - Radius * (t is > 0f and < 1f ? 1.13f : 1f);
    }

    public override void AI()
    {
        var area = BrockGymSystem.Depths;
        if (area.IsEmpty)
        {
            Projectile.Kill();
            return;
        }

        Time++;
        var at = Projectile.Center;
        if (Time <= Drops)
        {
            var t = Time / Drops;
            at.Y = MathHelper.Lerp(Start(area).Y, Over(area, at.X), t * t);
            if (Time == Drops)
                Thud(at);
        }
        else if (at.X < (area.X + Pit) * 16f)
        {
            var rolls = Time - Drops;
            var speed = Math.Min(5.2f, 2f + rolls * 0.04f); // Whoever runs all the way down gets there first, by little
            at.X += speed;
            at.Y = MathHelper.Lerp(at.Y, Over(area, at.X), 0.6f);
            Turned += speed / Radius;
            if (rolls % 13f == 0f)
                SoundEngine.PlaySound(SoundID.DD2_OgreGroundPound with { Volume = 0.45f, Pitch = -0.35f, MaxInstances = 3 }, at);
            CaveDepth.Roll(at + new Vector2(0f, Radius));
        }
        else
        {
            Projectile.localAI[1] = Math.Min(11f, Projectile.localAI[1] + 0.42f);
            at.Y += Projectile.localAI[1];
            Turned += 0.05f;
            if (at.Y > (area.Y + Bottom) * 16f - Radius * 0.4f)
            {
                Thud(at);
                CaveDepth.Shatter(at);
                Projectile.Kill();
                return;
            }
        }

        Projectile.velocity = Vector2.Zero;
        Projectile.Center = at;
        Projectile.rotation = Turned;
    }

    private static void Thud(Vector2 at)
    {
        SoundEngine.PlaySound(SoundID.Item62 with { Volume = 0.8f, Pitch = -0.4f }, at);
        CaveDepth.Quake(at, 1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (CaveDepth.Shown)
            return false;
        // Without the scenery it's Terraria's own, a lot bigger
        var picture = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(picture, Projectile.Center - Main.screenPosition, null, lightColor, Projectile.rotation, picture.Size() / 2f, Radius * 2f / picture.Width, SpriteEffects.None);
        return false;
    }
}
