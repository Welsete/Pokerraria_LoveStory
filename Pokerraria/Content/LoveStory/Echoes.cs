using ReLogic.Content;
using Pokerraria.Content.Effects;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Battling;
using Terraria.Audio;
using Terraria.GameContent;

namespace Pokerraria.Content.LoveStory;

/// <summary>
///     Echoes of someone in a hood, made of aurora light, near the places of the diary's pages (LoveStory chapter 1). Each
///     one is seen once by each character: a few seconds, no words, no face, and it comes apart. What they do has to be
///     true for whoever the player thinks wrote the pages (see docs/PLOT_TWIST.md).
///     Only the local player sees them, and nothing in the world changes.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class Echoes : ModSystem
{
    /// <summary>
    ///     What an echo does: puts a page away in a chest, or stands looking at the sky until someone comes close.
    /// </summary>
    private enum Act { HidePage, Watch }

    // Ticks
    private const int FadeIn = 40;
    private const int Leaving = 70;
    private const int LongestWatch = 60 * 9;

    private static Asset<Texture2D> _figure;

    private static bool _playing;

    /// <summary>
    ///     Whether one is being seen right now: nobody talks over it.
    /// </summary>
    internal static bool Playing => _playing;

    private static Act _act;
    private static Vector2 _feet;
    private static bool _facingRight;
    private static int _time;
    private static int _leavingAt; // When it starts to come apart
    private static int _checkTimer;

    public override void Load() => _figure = ModContent.Request<Texture2D>("Pokerraria/Assets/LoveStory/Echo");

    public override void Unload() => _figure = null;

    public override void OnWorldUnload() => _playing = false;

    private static JournalPlayer Diary => Main.LocalPlayer.GetModPlayer<JournalPlayer>();

    /// <summary>
    ///     Shows one near the player right away (test panel).
    /// </summary>
    public static void ShowNow(bool hidePage)
    {
        var player = Main.LocalPlayer;
        var feet = player.Bottom.ToTileCoordinates();
        var side = player.direction;
        if (hidePage)
            Start(Act.HidePage, new Point(feet.X + 6 * side, feet.Y), side < 0);
        else if (Ground(feet.X + 18 * side, feet.Y) is { } spot)
            Start(Act.Watch, spot, side > 0);
    }

    private static void Start(Act act, Point feetTile, bool facingRight)
    {
        _act = act;
        _feet = feetTile.ToWorldCoordinates(8f, 0f);
        _facingRight = facingRight;
        _time = 0;
        _leavingAt = act == Act.HidePage ? 215 : LongestWatch;
        _playing = true;
        // Someone who doesn't belong to this time: the air around them isn't still
        ScreenWarp.Heat(_feet - new Vector2(0f, 28f), 92f, LongestWatch + Leaving, 1.1f);
        SoundEngine.PlaySound(SoundID.Item25 with { Pitch = -0.7f, Volume = 0.35f }, _feet);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || Main.LocalPlayer is not { active: true } player)
            return;
        if (_playing)
        {
            Play(player);
            return;
        }

        if (++_checkTimer < 20)
            return;
        _checkTimer = 0;
        if (!player.dead && !BattleClient.LocalBattleOngoing && !Cutscenes.Playing && Diary.Pages.Contains("Prologue"))
            Look(player);
    }

    /// <summary>
    ///     Whether the player is where one of the echoes they haven't seen yet happens.
    /// </summary>
    private static void Look(Player player)
    {
        var at = player.Center.ToTileCoordinates();

        // Brock's chest: someone puts a page in it. When it's behind him it's seen from across the hall, as soon as it's on the
        // screen, and he notices nothing
        if (Unseen("BrockChest", "Brock") && BrockGymSystem.HasDungeon)
        {
            var (inside, room) = (BrockGymSystem.Interior, BrockGymSystem.ChestRoom);
            var behind = BrockGymSystem.HasDepths;
            var reach = Main.screenWidth / Main.GameViewMatrix.Zoom.X / 32f - 7f; // In tiles, to the side
            if (behind ? inside.Contains(at) && at.X < BrockGymSystem.LeaderSpot.X - 8 && room.Center.X - at.X < reach : room.Contains(at) && at.X < room.Left + 3)
            {
                Seen("BrockChest");
                Start(Act.HidePage, new Point(room.Left + (behind ? 5 : 7), room.Bottom), false); // Right of the chest, turned to it
                return;
            }
        }

        // The beach by Misty's Gym: someone watches the sky over the sea
        if (Unseen("MistyBeach", "Misty") && MistyGymSystem.Exists && !MistyGymSystem.Interior.Contains(at))
        {
            var hall = MistyGymSystem.Interior;
            var left = at.X < hall.Center.X;
            // The Gym stands on its own bit of sand, with a few tiles left outside its walls
            var x = left ? hall.Left - 4 : hall.Right + 3;
            if (Math.Abs(at.X - x) is > 12 and < 34 && Math.Abs(at.Y - hall.Bottom) < 25 &&
                Ground(x, hall.Bottom) is { } spot)
            {
                Seen("MistyBeach");
                Start(Act.Watch, spot, left);
                return;
            }
        }

        // The first nights after the first page: someone out there on a hill, looking up
        if (!Unseen("FirstNight", null) || Main.dayTime || Main.time < 60 * 60 || at.Y >= Main.worldSurface ||
            player.velocity.Length() > 4f)
            return;
        var side = player.direction;
        if (Ground(at.X + 26 * side, at.Y) is not { } hill)
            return;
        Seen("FirstNight");
        Start(Act.Watch, hill, side > 0);
    }

    // Not seen yet by this character, and its page (if it has one) not read yet
    private static bool Unseen(string id, string page)
        => !Diary.EchoesSeen.Contains(id) && (page == null || !Diary.Pages.Contains(page));

    private static void Seen(string id) => Diary.EchoesSeen.Add(id);

    /// <summary>
    ///     The ground at this column, near this height, with room for someone to stand on it. Null if there is none.
    /// </summary>
    private static Point? Ground(int x, int nearY)
    {
        if (x < 45 || x > Main.maxTilesX - 45)
            return null;
        for (var y = Math.Max(45, nearY - 14); y < Math.Min(Main.maxTilesY - 45, nearY + 14); y++)
        {
            if (!WorldGen.SolidTile2(x, y))
                continue;
            for (var up = 1; up <= 4; up++)
            {
                if (WorldGen.SolidTile(x, y - up) || Main.tile[x, y - up].LiquidAmount > 0)
                    return null;
            }

            return new Point(x, y);
        }

        return null;
    }

    private static void Play(Player player)
    {
        _time++;
        if (_act == Act.Watch && _time < _leavingAt)
        {
            // Someone came close: it turns to them, and goes
            var distance = Vector2.Distance(player.Center, _feet);
            if (_time > FadeIn && distance < 16f * 9f)
                _leavingAt = _time + 30;
            else if (distance > 16f * 90f)
                _leavingAt = _time;
        }

        if (_time == _leavingAt)
        {
            ScreenWarp.Swirl(_feet - new Vector2(0f, 28f), 120f, Leaving, 0.9f);
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.5f, Volume = 0.3f }, _feet);
        }

        if (_time >= _leavingAt + Leaving)
        {
            _playing = false;
            return;
        }

        var glow = Math.Min(1f, _time / (float)FadeIn) * (_time > _leavingAt ? 1f - (_time - _leavingAt) / (float)Leaving : 1f);
        Lighting.AddLight(_feet - new Vector2(0f, 28f), new Vector3(0.24f, 0.46f, 0.44f) * glow);
    }

    /// <summary>
    ///     The pose of the figure at this moment, and where the page it carries is (null once it's put away).
    /// </summary>
    private static (int Frame, bool FacingRight, Vector2? Page) Pose()
    {
        if (_act == Act.Watch)
        {
            var noticed = _time >= _leavingAt - 30 && _leavingAt < LongestWatch;
            return (noticed ? 6 : 2, _facingRight, null);
        }

        var side = _facingRight ? 1 : -1;
        Vector2 Hand(int x, int y) => _feet + new Vector2(side * (x - EchoPainter.FrameWidth / 2f) * 2f, (y - EchoPainter.FrameHeight) * 2f);
        return _time switch
        {
            < 50 => (_time / 24 % 2, _facingRight, Hand(17, 18)),
            < 66 => (3, _facingRight, Hand(22, 18)),
            < 110 => (4, _facingRight, Hand(23, 20)),
            < 150 => (5, _facingRight, Hand(23, 24)),
            < 172 => (3, _facingRight, null),
            _ => (2, _facingRight, null)
        };
    }

    public override void PostDrawTiles()
    {
        if (!_playing || Main.gameMenu || _figure is not { IsLoaded: true })
            return;
        var white = TextureAssets.MagicPixel.Value;
        var time = Main.GlobalTimeWrappedHourly;
        var shown = Math.Min(1f, _time / (float)FadeIn);
        var gone = MathHelper.Clamp((_time - _leavingAt) / (float)Leaving, 0f, 1f);
        var (frame, facingRight, page) = Pose();
        var offset = (Main.screenPosition).Floor();

        var spriteBatch = Main.spriteBatch;
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
            Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        EchoPainter.Draw(spriteBatch, _figure.Value, white, _feet - offset, frame, facingRight, shown, gone, time);
        if (page is { } at)
            EchoPainter.DrawPage(spriteBatch, white, at - offset, shown * (_time > 135 ? (150 - _time) / 15f : 1f));
        spriteBatch.End();
    }
}
