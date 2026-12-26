using Pokerraria.Content.Configs;
using Pokerraria.Content.WorldGeneration;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;

namespace Pokerraria.Content.Depth;

/// <summary>
///     Puts the mountain (see <see cref="BrockCaves" />) behind the caves before Brock's hall, and whoever lives in it: it's
///     never seen, but it breathes, it looks, and it runs along on the other side of the rock. Only what this player sees
///     and hears; what hurts is in <see cref="BrockDepthsTraps" />. The option <see cref="ClientConfig.GymScenery" /> leaves
///     the walls as they were built.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class CaveDepth : ModSystem
{
    private static Backdrop _backdrop;
    private static BrockCaves _caves;
    private static int _alone; // Ticks since nobody is around

    private static readonly float[] Lit = new float[BrockCaves.Rooms];
    private static readonly bool[] Seen = new bool[BrockCaves.Rooms];

    /// <summary>
    ///     Whether the scenery is being seen, and what's in it needs no picture of Terraria's.
    /// </summary>
    internal static bool Shown => _backdrop is { Painted: true };

    /// <summary>
    ///     Where the floor of the hall meets the left of the caves in the world, in pixels: the 0, 0, 0 of the scenery.
    /// </summary>
    private static Vector2 Origin => new(BrockGymSystem.Depths.X * 16f, (BrockGymSystem.Depths.Y + BrockDepths.Floor) * 16f);

    private static Vector3 In(Vector2 world, float z) => new(world - Origin, z);

    /// <summary>
    ///     How lit the caves are at one of their columns, 0 to 1.
    /// </summary>
    internal static float LitAt(int x) => Lit[BrockCaves.RoomAt(x * 16f)];

    public override void Load()
    {
        On_Main.CheckMonoliths += Prepare;
        On_Main.DoDraw_WallsAndBlacks += DrawBehind;
    }

    public override void Unload() => Main.QueueMainThreadAction(Forget);

    public override void ClearWorld() => Rest();

    private static void Rest()
    {
        _caves?.Reset();
        Array.Clear(Lit);
        Array.Clear(Seen);
        (_alone, _lids, _anger, _wanders, _next) = (0, 0f, 0f, 0, 420);
    }

    private static void Forget()
    {
        _caves?.Dispose();
        _backdrop?.Dispose();
        (_caves, _backdrop) = (null, null);
    }

    private static void Make()
    {
        if (_caves != null || !ClientConfig.Instance.GymScenery)
            return;

        _gate = BrockDepths.Runs('g') is [var (gate, _), ..] ? gate : null;
        _backdrop ??= new Backdrop();
        _caves = new BrockCaves(Main.instance.GraphicsDevice, BrockDepths.Hollow, BrockDepths.Wide, BrockDepths.Tall, BrockDepths.Floor, BrockDepths.Runs('*').Select(run => run.From), Backdrop.Picture("Effects/Glow"), Backdrop.Picture("Effects/Motes")) { Lit = Lit };
    }

    #region What happens in it

    /// <summary>
    ///     The whole mountain trembles.
    /// </summary>
    internal static void Quake(Vector2 at, float strength)
    {
        if (Main.dedServ)
            return;
        if (!ClientConfig.Instance.ReducedMotion)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, Vector2.UnitY, 5f * strength, 9f, (int)(16f + 14f * strength), 900f, "PokerrariaCaves"));
        if (Vector2.DistanceSquared(at, Main.LocalPlayer.Center) < 1000f * 1000f)
            Crumble((int)(9f * strength));
    }

    /// <summary>
    ///     Something wakes up behind the rock, at a column of the caves.
    /// </summary>
    internal static void Wake(int column)
    {
        if (Main.dedServ)
            return;
        var at = Origin + new Vector2(column * 16f, -60f);
        Quake(at, 1.5f);
        SoundEngine.PlaySound(Growl with { Volume = 0.9f }, at);
        if (_caves == null)
            return;
        _caves.Loose.Puff(In(at, 130f), 8, 120f, 6f);
        _caves.Loose.Burst(In(at, 150f), 10, 15f, 5f, new Vector3(3f, -3f, 0f));
    }

    private static readonly SoundStyle Growl = new("Pokerraria/Sounds/cave_growl"), Breath = new("Pokerraria/Sounds/cave_breath") { MaxInstances = 3 }, Steps = new("Pokerraria/Sounds/cave_steps") { MaxInstances = 2 };

    /// <summary>
    ///     A boulder rolls over a place.
    /// </summary>
    internal static void Roll(Vector2 at)
    {
        if (Main.dedServ)
            return;
        if (Main.rand.NextBool(2))
            Dust.NewDustDirect(at - new Vector2(20f, 6f), 30, 6, DustID.Stone, -1.5f, -1.5f, 90, default, 1.2f).velocity.Y -= 0.6f;
        if (_caves != null && Main.rand.NextBool(3))
            _caves.Loose.Puff(In(at, 20f), 1, 22f, 3.4f);
    }

    /// <summary>
    ///     It breaks to pieces.
    /// </summary>
    internal static void Shatter(Vector2 at)
    {
        if (Main.dedServ)
            return;
        for (var i = 0; i < 26; i++)
            Dust.NewDust(at - new Vector2(30f), 60, 60, DustID.Stone, Main.rand.NextFloat(-3f, 3f), Main.rand.NextFloat(-5f, 0f), 60, default, 1.4f);
        if (_caves == null)
            return;
        _caves.Loose.Burst(In(at, 0f), 26, 17f, 6f, new Vector3(0f, -5f, 0f));
        _caves.Loose.Puff(In(at, -6f), 10, 60f, 5f);
    }

    // Dust and little stones fall from the ceiling around the player
    private static void Crumble(int many)
    {
        var player = Main.LocalPlayer.Center.ToTileCoordinates();
        for (var i = 0; i < many; i++)
        {
            var x = player.X + Main.rand.Next(-34, 35);
            for (var y = player.Y - 1; y > player.Y - 30; y--)
            {
                if (!WorldGen.InWorld(x, y, 10) || !WorldGen.SolidTile(x, y))
                    continue;
                for (var k = 0; k < 3; k++)
                    Dust.NewDust(new Vector2(x, y + 1) * 16f, 16, 4, DustID.Stone, 0f, Main.rand.NextFloat(1f, 3f), 110, default, Main.rand.NextFloat(0.7f, 1.2f));
                if (_caves != null && Main.rand.NextBool(3))
                    _caves.Loose.Burst(In(new Vector2(x * 16f + 8f, y * 16f + 20f), Main.rand.NextFloat(24f, 80f)), 1, 8f, 1f);
                break;
            }
        }
    }

    private static float _lids, _anger; // How open the carved eye is, and how angry
    private static Point? _gate; // The gate of its room, in the design
    private static int _wanders, _next = 420; // How long whoever lives here has been going by, and until it does it again
    private static (Vector3 From, Vector3 To) _path;
    private static int _blink;

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !BrockGymSystem.HasDepths)
            return;
        var player = Main.LocalPlayer;
        var area = BrockGymSystem.Depths;
        var tile = player.Center.ToTileCoordinates();
        if (tile.X < area.Left - 100 || tile.X > area.Right + 100 || tile.Y < area.Top - 80 || tile.Y > area.Bottom + 80)
        {
            // Left alone for a while, the mountain sleeps again
            if (++_alone == 900)
                Rest();
            return;
        }

        _alone = 0;
        Make();
        var inside = area.Contains(tile);
        var room = BrockCaves.RoomAt(player.Center.X - Origin.X);
        if (inside && !Seen[room])
        {
            Seen[room] = true;
            if (Main.GameUpdateCount > 0)
                SoundEngine.PlaySound(SoundID.Item20 with { Volume = 0.35f, Pitch = -0.3f, MaxInstances = 0 }, player.Center);
        }

        for (var i = 0; i < Lit.Length; i++)
            Lit[i] = Seen[i] ? Math.Min(1f, Lit[i] + 0.022f) : Lit[i];

        Blow(area, inside);
        Glow(area);
        if (_caves == null)
            return;
        if (inside && !player.dead)
            Live(player, (BrockCaves.Room)room);
        else
            _caves.Eyes.Shine = Math.Max(0f, _caves.Eyes.Shine - 0.05f);
        _caves.Boulder = default;
        foreach (var projectile in Main.ActiveProjectiles)
        {
            if (projectile.ModProjectile is MountainBoulder boulder)
                _caves.Boulder = (In(projectile.Center, 0f), MountainBoulder.Radius, boulder.Turned);
        }

        _caves.Update();
    }

    // The mountain's breath, for whoever stands near it
    private static void Blow(Rectangle area, bool inside)
    {
        if (!inside)
            return;
        for (var i = 0; i < BrockDepthsTraps.Mouths.Length; i++)
        {
            if (BrockDepthsTraps.BreathOf(i) is not { } t)
                continue;
            var column = BrockDepthsTraps.Column(area, BrockDepthsTraps.Mouths[i]);
            if (Math.Abs(column.Center.X - Main.LocalPlayer.Center.X) > 1100f)
                continue;
            if (t == 0)
                SoundEngine.PlaySound(Breath with { Volume = 0.7f }, column.Bottom());
            var blows = t >= 0;
            if (blows || t % 3 == 0)
            {
                var dust = Dust.NewDustDirect(new Vector2(column.X + 4, column.Bottom - 6), 40, 4, DustID.Smoke, 0f, blows ? -9f : -1.6f, 150, new Color(238, 222, 226), blows ? 1.6f : 1f);
                dust.noGravity = true;
                dust.velocity = new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), blows ? -Main.rand.NextFloat(6f, 11f) : -1.4f);
            }

            _caves?.Blow(column.Bottom() - Origin, column.Height, blows ? 1f : 0.3f);
        }
    }

    // What's in front catches the light of what's behind
    private static readonly Vector3[] Ambient = [new(0.52f, 0.64f, 0.80f), new(0.50f, 0.64f, 0.82f), new(0.82f, 0.58f, 0.50f), new(0.76f, 0.65f, 0.62f), new(0.80f, 0.65f, 0.54f), new(0.68f, 0.56f, 0.80f), new(0.82f, 0.65f, 0.56f)];

    private static void Glow(Rectangle area)
    {
        var from = (Main.screenPosition / 16f).ToPoint();
        int left = Math.Max(area.Left, from.X - 8), right = Math.Min(area.Right, from.X + Main.screenWidth / 16 + 8), top = Math.Max(area.Top, from.Y - 8), bottom = Math.Min(area.Bottom, from.Y + Main.screenHeight / 16 + 8);
        for (var x = left - left % 5; x < right; x += 5)
        {
            for (var y = top - top % 5; y < bottom; y += 5)
            {
                if (!BrockDepths.Hollow(x - area.X, y - area.Y))
                    continue;
                var room = BrockCaves.RoomAt((x - area.X) * 16f);
                var light = Ambient[room] * (0.22f + 0.78f * Lit[room]);
                Lighting.AddLight(x, y, light.X, light.Y, light.Z);
            }
        }
    }

    // Whoever lives here
    private static void Live(Player player, BrockCaves.Room room)
    {
        ref var eyes = ref _caves.Eyes;
        var at = player.Center - Origin;
        // It blinks now and then
        if (--_blink < -Main.rand.Next(110, 260))
            _blink = 12;
        eyes.Open = _blink > 0 ? MathF.Abs(_blink - 6f) / 6f : Math.Min(1f, eyes.Open + 0.2f);

        // The eye over the levers wakes up with whoever comes near, and never lets go of them. It closes once the gate opens
        var close = room == BrockCaves.Room.Levers || (room == BrockCaves.Room.Stairs && at.X > 2380f);
        if (_gate is { } gate && Main.tile[BrockGymSystem.Depths.X + gate.X, BrockGymSystem.Depths.Y + gate.Y].IsActuated)
            close = false;
        _lids += ((close ? 1f : 0f) - _lids) * 0.045f;
        // The wrong lever wakes up more than a boulder
        _anger = Math.Max(0f, _anger - 0.008f);
        foreach (var projectile in Main.ActiveProjectiles)
        {
            if (projectile.type != ProjectileID.Boulder || BrockCaves.RoomAt(projectile.Center.X - Origin.X) != (int)BrockCaves.Room.Levers || !BrockGymSystem.Depths.Contains(projectile.Center.ToTileCoordinates()))
                continue;
            if (_anger < 0.3f && close)
                SoundEngine.PlaySound(Growl with { Volume = 0.8f, Pitch = 0.15f }, projectile.Center);
            _anger = 1f;
        }

        var way = at - new Vector2(BrockCaves.WatcherAt.X, BrockCaves.WatcherAt.Y);
        var look = Vector2.Clamp(new Vector2(way.X / 260f, way.Y / 260f), -Vector2.One, Vector2.One);
        _caves.Eye = (MathHelper.Clamp(_lids * 1.06f - 0.03f, 0f, 1f) * (_blink > 0 && _anger <= 0f ? eyes.Open : 1f), Vector2.Lerp(_caves.Eye.Look, look, 0.12f), _anger);

        // It runs along with whoever runs
        if (BrockDepthsTraps.Front is { } front)
        {
            Chase(front - Origin.X);
            return;
        }

        switch (room)
        {
            case BrockCaves.Room.Fall when at.X < 300f && at.Y > -210f:
                // From its hole, it saw who came down
                var place = BrockCaves.DenAt + new Vector3(at.X * 0.12f, 8f * MathF.Sin(Main.GameUpdateCount * 0.03f), 150f);
                eyes.At = eyes.Shine < 0.05f ? place : Vector3.Lerp(eyes.At, place, 0.06f);
                if (eyes.Shine <= 0f)
                    SoundEngine.PlaySound(Growl with { Volume = 0.4f, Pitch = -0.3f }, player.Center);
                eyes.Shine = Math.Min(1f, eyes.Shine + 0.012f);
                return;
            case BrockCaves.Room.Ribs or BrockCaves.Room.Breath or BrockCaves.Room.Run or BrockCaves.Room.Fall:
                Wander(room, at);
                return;
        }

        eyes.Shine = Math.Max(0f, eyes.Shine - 0.05f);
    }

    // Now and then it goes by at the end of the cavern
    private static void Wander(BrockCaves.Room room, Vector2 at)
    {
        const int takes = 250;
        ref var eyes = ref _caves.Eyes;
        if (_wanders == 0)
        {
            eyes.Shine = Math.Max(0f, eyes.Shine - 0.05f);
            if (--_next > 0 || eyes.Shine > 0f)
                return;
            _next = Main.rand.Next(560, 1100);
            var right = Main.rand.NextBool();
            float a = BrockCaves.Cuts[(int)room] + 90f, b = BrockCaves.Cuts[(int)room + 1] - 90f, y = Math.Min(-60f, at.Y - 40f);
            _path = (new Vector3(right ? a : b, y, 900f), new Vector3(right ? b : a, y - 60f, 820f));
            SoundEngine.PlaySound(Steps with { Volume = 0.55f }, Main.LocalPlayer.Center);
        }

        var t = ++_wanders / (float)takes;
        eyes.At = Vector3.Lerp(_path.From, _path.To, t) + new Vector3(0f, 16f * MathF.Sin(_wanders * 0.11f), 0f);
        eyes.Shine = MathHelper.Clamp(MathF.Sin(MathF.Min(1f, t) * MathF.PI) * 2f, 0f, 1f);
        if (_wanders % 32 == 1)
        {
            Quake(Main.LocalPlayer.Center, 0.35f);
            _caves.Loose.Puff(eyes.At + new Vector3(0f, 60f, -40f), 3, 90f, 7f);
        }

        if (_wanders < takes)
            return;
        (_wanders, eyes.Shine) = (0, 0f);
    }

    private static int _runs;

    // The floor falls because of it: it goes under it, right behind the player, and spikes come out where it was
    private static void Chase(float x)
    {
        ref var eyes = ref _caves.Eyes;
        _wanders = 0;
        _next = 600;
        var falls = BrockDepthsTraps.Falling;
        var place = new Vector3(x + 40f, -62f + 14f * MathF.Sin(++_runs * 0.35f), 250f);
        eyes.At = eyes.Shine <= 0f ? place : Vector3.Lerp(eyes.At, place, 0.3f);
        (eyes.Shine, eyes.Open) = (Math.Min(1f, eyes.Shine + 0.08f), 1f);
        if (!falls)
        {
            if (_runs % 4 == 0)
                _caves.Loose.Burst(new Vector3(x + Main.rand.NextFloat(0f, 160f), 40f, 150f), 2, 9f, 3f, new Vector3(1f, -5f, 0f));
            return;
        }

        if (_runs % 5 == 0)
        {
            _caves.Loose.Rise(new Vector3(x + Main.rand.NextFloat(-50f, 40f), 190f, Main.rand.NextFloat(130f, 230f)), Main.rand.NextFloat(190f, 300f), 26f);
            _caves.Loose.Puff(new Vector3(x, 10f, 170f), 2, 70f, 6f);
        }

        if (_runs % 9 == 0)
        {
            _caves.Loose.Burst(new Vector3(x + 60f, -190f, Main.rand.NextFloat(40f, 200f)), 3, 13f, 3f);
            _caves.Loose.Shine(new Vector3(x, -20f, 190f), new Vector3(0.9f, 0.5f, 0.25f), 150f, 14f);
        }

        if (_runs % 20 == 0)
            Quake(new Vector2(x, 0f) + Origin, 0.7f);
        if (_runs % 90 == 1)
            SoundEngine.PlaySound(Steps with { Volume = 0.9f, Pitch = 0.2f }, new Vector2(x, 0f) + Origin);
    }

    #endregion

    #region Drawing

    private static Rectangle Inside
    {
        get
        {
            var tiles = BrockGymSystem.Depths;
            return new Rectangle(tiles.X * 16, tiles.Y * 16, tiles.Width * 16, tiles.Height * 16);
        }
    }

    private static void Prepare(On_Main.orig_CheckMonoliths orig)
    {
        orig();
        if (_caves != null)
            _backdrop.Paint(Inside, Origin, _caves.Draw);
    }

    private static void DrawBehind(On_Main.orig_DoDraw_WallsAndBlacks orig, Main self)
    {
        orig(self);
        _backdrop?.Show([Inside]);
    }

    #endregion
}
