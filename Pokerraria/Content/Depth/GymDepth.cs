using Pokerraria.Content.Cinema;
using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.Capture;

namespace Pokerraria.Content.Depth;

/// <summary>
///     Puts the mountain (see <see cref="BrockHall" />) behind Brock's Gym: where its walls would be there's an arena carved
///     in the rock, as deep as it looks. Only what this player sees changes, so it works in any world that has the Gym, new
///     or old, big hall or small. The option <see cref="ClientConfig.GymScenery" /> leaves the walls as they were built.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class GymDepth : ModSystem
{
    private static Diorama _diorama;
    private static BrockHall _hall;
    private static float _madeFor;
    private static bool _painted;
    private static Vector2 _middle; // Where the middle of the picture is in the world
    private static int _inside; // Ticks since someone came in
    private static int _alone; // Ticks since nobody is around

    internal static readonly GymCast Cast = new();

    /// <summary>
    ///     The 3D scenery itself, for the scenes. It's made the first time it's asked for.
    /// </summary>
    internal static BrockHall Hall
    {
        get
        {
            Make();
            return _hall;
        }
    }

    internal static Diorama Diorama
    {
        get
        {
            Make();
            return _diorama;
        }
    }

    /// <summary>
    ///     Where the middle of the arena's floor is in the world, in pixels.
    /// </summary>
    private static Vector2 Origin => new(BrockGymSystem.Arena.X * 16f + BrockGymSystem.Arena.Width * 8f, BrockGymSystem.Arena.Bottom * 16f);

    private static bool Seen => ClientConfig.Instance.GymScenery && BrockGymSystem.Exists;

    /// <summary>
    ///     How many of the fires are lit, 0 to 1: they are once someone is in the arena. Always, without the scenery.
    /// </summary>
    internal static float Fires { get; private set; } = 1f;

    public override void Load()
    {
        On_Main.CheckMonoliths += Prepare;
        On_Main.DoDraw_WallsAndBlacks += DrawBehind;
    }

    public override void Unload() => Main.QueueMainThreadAction(Forget);

    public override void OnWorldUnload() => Rest();

    public override void ClearWorld() => Rest();

    private static void Rest()
    {
        if (_hall != null)
        {
            _hall.Reset();
            _hall.Lit = 0f;
        }

        _inside = _alone = 0;
        _painted = false;
    }

    private static void Forget()
    {
        _hall?.Dispose();
        _diorama?.Dispose();
        (_hall, _diorama) = (null, null);
    }

    private static void Make()
    {
        var height = BrockGymSystem.Exists ? BrockGymSystem.Interior.Height * 16f : BrockHall.DrawnFor;
        if (_hall != null && _madeFor == height)
            return;

        static Texture2D Get(string path) => ModContent.Request<Texture2D>("Pokerraria/Assets/" + path, AssetRequestMode.ImmediateLoad).Value;

        BattleLook.Ready();
        var device = Main.instance.GraphicsDevice;
        CinemaPaint.Stones = Get("Gym/Stone");
        _diorama ??= new Diorama(device, CinemaPaint.Stones);
        _hall?.Dispose();
        _hall = new BrockHall(device, height, Get("Effects/Glow"), Get("Effects/Motes")) { Lit = 0f };
        _madeFor = height;
        // Those who watch, and the prize
        foreach (var fan in _hall.Watching)
            PokemonAnimations.Get(fan);
        PokemonAnimations.Get("Onix");
        var badge = Get("Items/Badges/BoulderBadge");
        var pixels = new Color[badge.Width * badge.Height];
        badge.GetData(pixels);
        _hall.PrizePicture = (pixels, badge.Width, badge.Height);
    }

    #region What happens in it

    /// <summary>
    ///     Those who watch the battle jump in their seats. Something behind the gate answers the strongest blows.
    /// </summary>
    internal static void Applaud(BattleFx.Power power, bool last)
    {
        if (_hall == null || !Fighting)
            return;
        var strength = last ? 1f : power switch { BattleFx.Power.Weak => 0.15f, BattleFx.Power.Normal => 0.35f, BattleFx.Power.Strong => 0.75f, _ => 0.9f };
        _hall.Cheer(strength, 0.6f + 0.6f * strength);
        if (_hall.GateGone || strength < 0.7f)
            return;
        _hall.GateShake = Math.Max(_hall.GateShake, 0.55f * strength);
        _hall.Puff(new Vector3(0f, BrockHall.GateFoot - 20f, BrockHall.GateZ - 60f), 7, 190f, 5f);
        SoundEngine.PlaySound(SoundID.DD2_OgreGroundPound with { Volume = 0.45f, Pitch = -0.6f, MaxInstances = 2 });
    }

    /// <summary>
    ///     The mountain fights along with Onix: when one of its moves lands, spikes come out of the arena behind.
    /// </summary>
    /// <param name="ticks">How long until it lands.</param>
    internal static void Answer(int ticks) => _answers = Math.Max(1, ticks);

    private static int _answers;

    private static void Shake()
    {
        for (var i = 0; i < 11; i++)
        {
            var at = new Vector3(Main.rand.NextFloat(-640f, 640f), 0f, Main.rand.NextFloat(130f, 760f));
            _hall.Rise(at, Main.rand.NextFloat(60f, 130f), 34f, i * 1.6f);
        }

        for (var i = 0; i < 4; i++)
        {
            var from = new Vector3(Main.rand.NextFloat(-600f, 600f), -820f, Main.rand.NextFloat(200f, 700f));
            _hall.Burst(from, 3, 13f, 2f, new Vector3(0f, 4f, 0f));
            _hall.Puff(from + new Vector3(0f, 260f, 0f), 2, 120f, 5f);
        }

        _hall.Shine(new Vector3(0f, -160f, 500f), new Vector3(0.7f, 0.5f, 0.35f), 420f, 14f);
    }

    /// <summary>
    ///     Whether this player is fighting in it: Brock, or whoever comes before him.
    /// </summary>
    internal static bool Fighting => BattleClient.LocalClient is { Foe: Brock or GymTrainer { Stage: not null } };

    /// <summary>
    ///     Everything stands again for a new fight.
    /// </summary>
    internal static void Restore()
    {
        if (_hall == null)
            return;
        var lit = _hall.Lit;
        _hall.Reset();
        _hall.Lit = lit;
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Seen)
        {
            Fires = 1f;
            return;
        }

        var player = Main.LocalPlayer;
        var area = BrockGymSystem.Interior;
        var tile = player.Center.ToTileCoordinates();
        var near = tile.X > area.Left - 90 && tile.X < area.Right + 90 && tile.Y > area.Top - 70 && tile.Y < area.Bottom + 70;
        if (!near)
        {
            _inside = 0;
            // Left alone for a while, the mountain mends itself
            if (++_alone == 900 && !Fighting)
                Rest();
            return;
        }

        _alone = 0;
        Make();
        if (BrockGymSystem.Arena.Contains(tile))
            _inside++;
        else if (!Fighting)
            _inside = Math.Max(0, _inside - 2);
        if (GymScenes.Playing)
        {
            _answers = 0;
            return;
        }

        if (_answers > 0 && --_answers == 0 && !ClientConfig.Instance.ReducedMotion)
            Shake();

        // The fires light up one after another when someone comes in, from the entrance on
        var lit = MathHelper.Clamp((_inside - 20) / 16f, 0f, 8f);
        var before = (int)_hall.Lit;
        _hall.Lit = _hall.Lit < lit ? Math.Min(lit, _hall.Lit + 0.07f) : Math.Max(lit, _hall.Lit - 0.07f);
        if ((int)_hall.Lit > before && _inside > 0)
            SoundEngine.PlaySound(SoundID.Item20 with { Volume = 0.3f, Pitch = -0.2f, MaxInstances = 0 });
        var hour = Main.dayTime ? (float)(Main.time / 54000.0) : 0f;
        _hall.Sky = Main.dayTime
            ? Vector3.Lerp(new Vector3(0.95f, 0.6f, 0.42f), new Vector3(0.68f, 0.7f, 0.82f), MathF.Pow(MathF.Sin(hour * MathF.PI), 0.6f))
            : new Vector3(0.3f, 0.38f, 0.66f);
        _hall.Update();

        // What's in front catches the light of the fires
        Fires = _hall.Lit / 8f;
        var glow = new Vector3(0.62f, 0.47f, 0.4f) * (0.35f + 0.65f * Fires);
        for (var x = area.Left + BrockGymSystem.Gallery + 3; x < area.Right; x += 7)
        {
            for (var y = area.Bottom - 3; y > area.Top; y -= 9)
                Lighting.AddLight(x, y, glow.X, glow.Y, glow.Z);
        }
    }

    #endregion

    #region Drawing

    private static void Prepare(On_Main.orig_CheckMonoliths orig)
    {
        orig();
        _painted = false;
        if (Main.gameMenu || Main.mapFullscreen)
            return;
        if (GymScenes.Covers)
        {
            GymScenes.Render();
            return;
        }

        if (!Seen || _hall == null || CaptureManager.Instance.IsCapturing)
            return;

        // The zoom of this frame isn't known yet: a little more than the last one saw is painted
        var seen = new Vector2(Main.screenWidth, Main.screenHeight) / Math.Max(0.1f, Main.GameViewMatrix.Zoom.X) * 1.08f;
        var middle = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        var area = Inside;
        if (middle.X + seen.X * 0.5f < area.Left || middle.X - seen.X * 0.5f > area.Right || middle.Y + seen.Y * 0.5f < area.Top || middle.Y - seen.Y * 0.5f > area.Bottom)
            return;

        // On the grid of the world's own pixels, so nothing trembles as the camera moves
        const int pixel = Diorama.Pixel;
        _middle = new Vector2(MathF.Round(middle.X / pixel), MathF.Round(middle.Y / pixel)) * pixel;
        int w = Fit(seen.X / pixel, _diorama.Picture?.Width ?? 0), h = Fit(seen.Y / pixel, _diorama.Picture?.Height ?? 0);
        _diorama.Begin(Eye.Straight((_middle - Origin) / _hall.Scale, new Vector2(w, h) * pixel / _hall.Scale), w, h);
        _hall.Draw(_diorama, Cast);
        Main.instance.GraphicsDevice.SetRenderTarget(null);
        _painted = true;
    }

    // How many pixels to paint of what's seen. In steps, and as many as the last time while they're enough: the camera gets
    // closer little by little, and each other size is a whole new picture
    private static int Fit(float seen, int had)
    {
        const int step = 64;
        var need = (int)MathF.Ceiling(seen / step) * step;
        return had >= seen && had <= need + step && had % 2 == 0 ? had : need;
    }

    private static Rectangle Inside
    {
        get
        {
            var tiles = BrockGymSystem.Arena;
            return new Rectangle(tiles.X * 16, tiles.Y * 16, tiles.Width * 16, tiles.Height * 16);
        }
    }

    private static void DrawBehind(On_Main.orig_DoDraw_WallsAndBlacks orig, Main self)
    {
        orig(self);
        if (!_painted || _diorama?.Picture is not { IsDisposed: false } picture)
            return;
        const int pixel = Diorama.Pixel;
        var corner = _middle - new Vector2(picture.Width, picture.Height) * pixel * 0.5f;
        var area = Inside;
        int left = Math.Max(0, (int)((area.Left - corner.X) / pixel)), top = Math.Max(0, (int)((area.Top - corner.Y) / pixel));
        int right = Math.Min(picture.Width, (int)((area.Right - corner.X) / pixel)), bottom = Math.Min(picture.Height, (int)((area.Bottom - corner.Y) / pixel));
        if (right <= left || bottom <= top)
            return;

        var batch = Main.spriteBatch;
        batch.End(out var before);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        batch.Draw(picture, corner + new Vector2(left, top) * pixel - Main.screenPosition, new Rectangle(left, top, right - left, bottom - top), Color.White, 0f, Vector2.Zero, pixel, SpriteEffects.None, 0f);
        batch.End();
        batch.Begin(before);
    }

    #endregion
}

/// <summary>
///     Those who are seen in the mountain, drawn with the pictures the mod already has of them.
/// </summary>
internal sealed class GymCast : IActors
{
    /// <summary>
    ///     The name the player's Pokémon goes by in the scenes.
    /// </summary>
    public const string Mine = "Own";

    public PokemonData Own;

    /// <summary>
    ///     How much to enlarge or shrink the player's Pokémon for the scenes: those as tall as Onix wouldn't leave room for
    ///     it, and the tiniest ones would be lost.
    /// </summary>
    /// <param name="tall">How tall it's seen then.</param>
    public float Fit(out float tall)
    {
        const float smallest = 62f, tallest = 135f;
        tall = smallest;
        if (Own == null || !PokemonAnimations.TryGetPicture(Own, out var picture, out var from, out var feet))
            return 1f;
        // From its feet to the first thing drawn over them
        var pixels = new Color[from.Width * from.Height];
        picture.GetData(0, from, pixels, 0, pixels.Length);
        var top = 0;
        while (top < feet - 1 && !pixels.AsSpan(top * from.Width, from.Width).ContainsAnyExcept(Color.Transparent))
            top++;
        var real = (feet - top) * (PokemonAnimations.Get(Own.Schema.Identifier, Own)?.WorldScale ?? 1f);
        if (real <= 0f)
            return 1f;
        tall = MathHelper.Clamp(real, smallest, tallest);
        return tall / real;
    }

    public bool Picture(string who, string doing, float tick, bool once, out Texture2D picture, out Rectangle from, out Vector2 foot, out float size)
    {
        if (who == nameof(Brock))
            return Leader(doing, tick, out picture, out from, out foot, out size);
        var mon = who == Mine ? Own : null;
        var set = mon != null ? PokemonAnimations.Get(mon.Schema.Identifier, mon) : PokemonAnimations.Get(who);
        size = set?.WorldScale ?? 1f;
        if (set != null)
            return PokemonAnimations.TryGetMoment(set, Enum.TryParse(doing, out PokemonAnimState state) ? state : PokemonAnimState.Idle, tick, once, mon?.IsShiny ?? false, out picture, out from, out foot);

        // Those without animations only have the sheet they walk around with
        foot = Vector2.Zero;
        if (mon == null || !PokemonAnimations.TryGetSheetFrame(mon.ID, mon.IsShiny, out picture, out from))
        {
            (picture, from) = (null, Rectangle.Empty);
            return false;
        }

        foot = new Vector2(from.Width / 2f, from.Height);
        return true;
    }

    private static bool Leader(string doing, float tick, out Texture2D picture, out Rectangle from, out Vector2 foot, out float size)
    {
        size = 1f;
        if (doing == "Hold")
        {
            // His arm stretched out needs more room on that side
            picture = ModContent.Request<Texture2D>("Pokerraria/Assets/NPCs/Trainers/BrockHold", AssetRequestMode.ImmediateLoad).Value;
            from = picture.Bounds;
            foot = new Vector2(picture.Width - 15f, picture.Height);
            return true;
        }

        var type = ModContent.NPCType<Brock>();
        Main.instance.LoadNPC(type);
        picture = TextureAssets.Npc[type].Value;
        var frames = Math.Max(1, Main.npcFrameCount[type]);
        var tall = picture.Height / frames;
        from = new Rectangle(0, doing == "Walk" ? (int)(tick / 7f) % frames * tall : 0, picture.Width, tall);
        foot = new Vector2(picture.Width / 2f, tall);
        return true;
    }
}
