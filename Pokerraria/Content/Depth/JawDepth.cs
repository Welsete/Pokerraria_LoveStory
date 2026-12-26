using Pokerraria.Content.Configs;
using Pokerraria.Content.WorldGeneration;
using Terraria.Audio;

namespace Pokerraria.Content.Depth;

/// <summary>
///     Puts the inside of the skull (see <see cref="BrockJaw" />) behind the entrance of Brock's Gym. Now and then, someone
///     looks out of its eye at whoever comes near. The option <see cref="ClientConfig.GymScenery" /> leaves the walls as they
///     were built.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class JawDepth : ModSystem
{
    private static Backdrop _backdrop;
    private static BrockJaw _jaw;
    private static Rectangle[] _parts; // Where it's seen, in tiles from the corner of the picture
    private static int _looks, _next = 90; // How long someone has been looking, and until they do it again

    /// <summary>
    ///     How much light there is outside, 0 to 1.
    /// </summary>
    internal static float Day { get; private set; } = 1f;

    private static Vector2 Corner => new(BrockGymSystem.Jaw.X * 16f, BrockGymSystem.Jaw.Y * 16f);

    public override void Load()
    {
        On_Main.CheckMonoliths += Prepare;
        On_Main.DoDraw_WallsAndBlacks += DrawBehind;
    }

    public override void Unload() => Main.QueueMainThreadAction(() =>
    {
        _jaw?.Dispose();
        _backdrop?.Dispose();
        (_jaw, _backdrop) = (null, null);
    });

    public override void ClearWorld() => (_looks, _next) = (0, 90);

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || BrockGymSystem.Jaw is not { IsEmpty: false } area)
            return;
        var player = Main.LocalPlayer;
        var tile = player.Center.ToTileCoordinates();
        if (tile.X < area.Left - 100 || tile.X > area.Right + 100 || tile.Y < area.Top - 80 || tile.Y > area.Bottom + 80)
            return;
        var hour = (float)(Main.time / (Main.dayTime ? 54000.0 : 32400.0));
        Day = Main.dayTime ? MathHelper.Clamp(MathF.Sin(hour * MathF.PI) * 2.4f, 0f, 1f) * (1f - 0.5f * Main.cloudAlpha) : 0f;
        foreach (var lantern in BrockDigSite.Lanterns)
            Lighting.AddLight(area.X + lantern.X, area.Y + lantern.Y, 0.9f, 0.62f, 0.38f);
        if (!ClientConfig.Instance.GymScenery)
            return;
        if (_jaw == null)
        {
            _backdrop ??= new Backdrop();
            _parts = BrockDigSite.Inside();
            _jaw = new BrockJaw(Main.instance.GraphicsDevice, BrockDigSite.Lanterns.Select(at => new Point(at.X, at.Y - (BrockDigSite.Tall - 1))), Backdrop.Picture("Effects/Glow"), Backdrop.Picture("Effects/Motes"));
        }

        _jaw.Day = Day;
        _jaw.Update();
        Look(player, area, tile);
    }

    private static void Look(Player player, Rectangle area, Point tile)
    {
        const int takes = 210;
        ref var eyes = ref _jaw.Eyes;
        var outside = tile.X > area.Left - 40 && tile.X < area.Left + 24 && tile.Y < area.Bottom + 2;
        if (_looks == 0)
        {
            if (!outside || --_next > 0)
                return;
            // Once is enough most times
            (_looks, _next) = (1, Main.rand.Next(3000, 7000));
            SoundEngine.PlaySound(new SoundStyle("Pokerraria/Sounds/cave_growl") { Volume = 0.35f, Pitch = -0.35f }, area.Center.ToWorldCoordinates());
        }

        var t = ++_looks;
        eyes.Shine = MathHelper.Clamp(Math.Min(t / 40f, (takes - t) / 24f), 0f, 1f);
        // It blinks once while it's at it
        eyes.Open = t is > 104 and < 116 ? MathF.Abs(t - 110f) / 6f : 1f;
        eyes.Side = MathHelper.Lerp(eyes.Side, MathHelper.Clamp((player.Center.X - (Corner.X + BrockJaw.Socket.X)) / 300f, -1f, 1f), 0.05f);
        if (t >= takes)
            (_looks, eyes.Shine) = (0, 0f);
    }

    private static void Prepare(On_Main.orig_CheckMonoliths orig)
    {
        orig();
        if (_jaw == null)
            return;
        var tiles = BrockGymSystem.Jaw;
        _backdrop.Paint(new Rectangle(tiles.X * 16, tiles.Y * 16, tiles.Width * 16, tiles.Height * 16), Corner + new Vector2(0f, (BrockDigSite.Tall - 1) * 16f), _jaw.Draw);
    }

    private static void DrawBehind(On_Main.orig_DoDraw_WallsAndBlacks orig, Main self)
    {
        orig(self);
        if (_jaw == null || !_backdrop.Painted)
            return;
        var area = BrockGymSystem.Jaw;
        _backdrop.Show(_parts.Select(part => new Rectangle((area.X + part.X) * 16, (area.Y + part.Y) * 16, part.Width * 16, part.Height * 16)));
    }
}
