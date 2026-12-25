using System.Globalization;
using System.Text;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Pokerraria.Content.Buffs;
using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.UI;

namespace Pokerraria.Content.LoveStory;

/// <summary>
///     Short films that tell the LoveStory. Each one is <c>Assets/Cutscenes/&lt;id&gt;.ogv</c> (Ogg Theora, the format the
///     game's own library reads) with its subtitles in <c>&lt;id&gt;.txt</c>: lines of "start end key", in seconds, whose
///     texts are <c>LoveStory.Cutscenes.&lt;id&gt;.&lt;key&gt;</c>. The id is the diary page that brings it.
///     <para>
///         Drawn films (made in Blender) are smooth and wider than the screen, so their subtitles go in the black bar under
///         them. Small ones (like 320x180) are pixel art, drawn bigger here in sharp pixels. See docs/CINEMATICAS.md for how
///         to make one.
///     </para>
///     A film plays for the local player only. In singleplayer the game waits for it; in multiplayer the player can't
///     move or be hurt meanwhile. Holding Space, Enter, Esc or the mouse button skips it.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class Cutscenes : ModSystem
{
    private const string Folder = "Assets/Cutscenes/";

    // Seconds
    private const float HoldToSkip = 0.6f;
    private const float HintTime = 2.5f;
    private const float FadeOut = 0.5f;

    // Films with less lines than this are pixel art
    private const int SmoothFrom = 360;

    // A film that never says it's over (it shouldn't happen) is closed after this long, so nobody gets stuck
    private const float Longest = 90f;

    private readonly record struct Subtitle(float From, float To, string Text);

    private static readonly List<Subtitle> Subtitles = [];
    private static string _id;
    private static Video _video;
    private static VideoPlayer _player;
    private static Action _after;
    private static float _elapsed;
    private static float _held;
    private static bool _letGo; // The click that read the page doesn't count for skipping
    private static float _hint;
    private static float _black; // The black screen left when it ends, clearing up

    /// <summary>
    ///     Whether a film is on the screen.
    /// </summary>
    public static bool Playing => _id != null;

    public static bool Has(string id) => !Main.dedServ && Pokerraria.Instance.FileExists(Folder + id + ".ogv");

    public override void Load()
    {
        On_Main.CanPauseGame += PauseForFilm;
    }

    // The world waits while a film plays (singleplayer only: other players can't be stopped)
    private static bool PauseForFilm(On_Main.orig_CanPauseGame orig)
        => orig() || (Playing && Main.netMode == NetmodeID.SinglePlayer);

    public override void Unload() => Close();

    public override void PreSaveAndQuit() => Close();

    public override void OnWorldUnload() => Close();

    /// <summary>
    ///     Plays a film, then runs <paramref name="after" />. If there is no such film, it can't be played or the player
    ///     turned them off, <paramref name="after" /> runs right away.
    /// </summary>
    /// <param name="always">Plays it even with the films turned off (when the player asks to see it).</param>
    public static void Play(string id, Action after = null, bool always = false)
    {
        if (Playing || !Has(id) || (!always && !ClientConfig.Instance.StoryCutscenes))
        {
            after?.Invoke();
            return;
        }

        try
        {
            ReadSubtitles(id);
            _video = Video.FromUriEXT(new Uri(Extract(id)), Main.graphics.GraphicsDevice);
            _player = new VideoPlayer { Volume = Volume };
            _player.Play(_video);
            _id = id;
            _after = after;
            _elapsed = _held = _black = 0f;
            _letGo = false;
            _hint = HintTime;
        }
        catch (Exception ex)
        {
            // A story that can't be shown shouldn't get in the way of playing
            Pokerraria.Instance.Logger.Error($"Couldn't play the film {id}: {ex}");
            Close();
            after?.Invoke();
        }
    }

    private static float Volume => Math.Max(Main.musicVolume, Main.soundVolume);

    private static void ReadSubtitles(string id)
    {
        Subtitles.Clear();
        var path = Folder + id + ".txt";
        if (!Pokerraria.Instance.FileExists(path))
            return;
        foreach (var line in Encoding.UTF8.GetString(Pokerraria.Instance.GetFileBytes(path)).Split('\n'))
        {
            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 3 &&
                float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var from) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var to))
                Subtitles.Add(new Subtitle(from, to, Journal.Text($"Cutscenes.{id}.{parts[2]}")));
        }
    }

    /// <summary>
    ///     The game's video library only opens files on the disk, so a film is copied out of the mod the first time (and
    ///     again when it changes).
    /// </summary>
    private static string Extract(string id)
    {
        using var film = Pokerraria.Instance.GetFileStream(Folder + id + ".ogv");
        var folder = Path.Combine(Pokerraria.SavePath, "Cutscenes");
        // On Windows the library can't open paths with letters outside the system's own alphabet: this one is plain
        if (OperatingSystem.IsWindows() && !Ascii.IsValid(folder))
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Pokerraria", "Cutscenes");
        Directory.CreateDirectory(folder);

        var bytes = new byte[film.Length];
        film.ReadExactly(bytes);
        var mark = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..12];
        var path = Path.Combine(folder, $"{id}-{mark}.ogv");
        if (File.Exists(path) && new FileInfo(path).Length == bytes.Length)
            return path;

        foreach (var old in Directory.GetFiles(folder, id + "-*.ogv"))
        {
            try
            {
                File.Delete(old);
            }
            catch (IOException)
            {
                // Still open from earlier: it goes next time
            }
        }

        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static void Close()
    {
        // The player owns the picture and the sound; the video closes its file by itself once nothing uses it
        _player?.Dispose();
        _player = null;
        _video = null;
        if (_id != null)
        {
            Main.blockInput = false;
            // An Esc still held from skipping it doesn't open the inventory
            Main.LocalPlayer.releaseInventory = false;
        }

        _id = null;
        _after = null;
        Subtitles.Clear();
    }

    private static void End()
    {
        var after = _after;
        Close();
        _black = FadeOut;
        after?.Invoke();
    }

    // Runs every frame, also while the game is paused
    public override void UpdateUI(GameTime gameTime)
    {
        var seconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (!Playing)
        {
            _black = Math.Max(0f, _black - seconds);
            return;
        }

        // Out of the world while it played (like when the connection drops)
        if (Main.gameMenu)
        {
            Close();
            return;
        }

        // Keys and clicks don't reach the game: Esc would open the inventory behind the film, and Enter the chat
        Main.LocalPlayer.mouseInterface = true;
        Main.blockInput = true;
        Main.chatRelease = false;

        // It stops with the rest of the game when the window loses focus
        if (!Main.hasFocus && Main.netMode == NetmodeID.SinglePlayer)
        {
            _player.Pause();
            return;
        }

        _player.Resume();
        _elapsed += seconds;
        _hint = Math.Max(0f, _hint - seconds);
        _player.Volume = Volume;

        // The game's music makes room for the film's own, and comes back by itself afterwards
        if (Main.curMusic > 0 && Main.curMusic < Main.musicFade.Length)
            Main.musicFade[Main.curMusic] = Math.Max(0f, Main.musicFade[Main.curMusic] - 0.04f);

        var keys = Main.keyState;
        var holding = Main.hasFocus && (keys.IsKeyDown(Keys.Space) || keys.IsKeyDown(Keys.Enter) ||
                                        keys.IsKeyDown(Keys.Escape) || Main.mouseLeft ||
                                        PlayerInput.Triggers.Current.Jump);
        _letGo |= !holding;
        if (_letGo && (holding || (Main.hasFocus && keys.GetPressedKeys().Length > 0)))
            _hint = HintTime;
        _held = holding && _letGo ? _held + seconds : 0f;

        if (_held >= HoldToSkip || _elapsed >= Longest || (_elapsed > 0.5f && _player.State == MediaState.Stopped))
            End();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!Playing && _black <= 0f)
            return;
        // Nothing else on the screen while it plays
        if (Playing)
        {
            foreach (var layer in layers)
                layer.Active = false;
        }

        layers.Add(new LegacyGameInterfaceLayer("Pokerraria: Cutscene", () =>
        {
            Draw(Main.spriteBatch);
            return true;
        }, InterfaceScaleType.None));
    }

    private static void Draw(SpriteBatch spriteBatch)
    {
        var white = TextureAssets.MagicPixel.Value;
        var screen = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);
        if (!Playing)
        {
            spriteBatch.Draw(white, screen, Color.Black * (_black / FadeOut));
            return;
        }

        // Getting the next picture changes what the graphics card is drawing on, so it can't be inside a batch
        spriteBatch.End();
        Texture2D picture = null;
        try
        {
            picture = _player.GetTexture();
        }
        catch (Exception ex)
        {
            Pokerraria.Instance.Logger.Error($"The film {_id} broke halfway: {ex}");
            _elapsed = Longest; // Over at the next update
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
            picture is { Height: >= SmoothFrom } ? SamplerState.LinearClamp : SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Matrix.Identity);

        spriteBatch.Draw(white, screen, Color.Black);
        var place = screen;
        if (picture != null)
        {
            place = Fit(picture.Width, picture.Height);
            spriteBatch.Draw(picture, place, Color.White);
        }

        DrawSubtitles(spriteBatch, Main.screenHeight - place.Bottom);
        DrawSkip(spriteBatch, white);
    }

    /// <summary>
    ///     The biggest size that fits the screen. Small films grow by whole numbers, so every pixel has the same size,
    ///     unless that would leave wide black borders.
    /// </summary>
    private static Rectangle Fit(int width, int height)
    {
        var scale = Math.Min(Main.screenWidth / (float)width, Main.screenHeight / (float)height);
        var whole = MathF.Floor(scale);
        if (whole >= 3f && whole / scale > 0.9f)
            scale = whole;
        var w = (int)(width * scale);
        var h = (int)(height * scale);
        return new Rectangle((Main.screenWidth - w) / 2, (Main.screenHeight - h) / 2, w, h);
    }

    /// <param name="bar">How tall the black bar under the film is.</param>
    private static void DrawSubtitles(SpriteBatch spriteBatch, int bar)
    {
        // The film's own clock, so they stay together even when the game runs slow
        var now = (float)_player.PlayPosition.TotalSeconds;
        foreach (var line in Subtitles)
        {
            if (now < line.From || now > line.To)
                continue;
            var shown = MathHelper.Clamp(Math.Min(now - line.From, line.To - now) / 0.35f, 0f, 1f);
            var font = FontAssets.DeathText.Value;
            var scale = 0.7f * Math.Max(1f, Main.screenHeight / 1080f); // The big font is twice the size of the normal one
            var rows = font.CreateWrappedText(line.Text, Main.screenWidth * 0.7f / scale).Split('\n');
            // In the middle of the bar when they fit in it, and over the film otherwise
            var tall = rows.Sum(row => font.MeasureString(row).Y * scale * 0.8f);
            var y = tall < bar ? Main.screenHeight - (bar + tall) / 2f : Main.screenHeight * 0.86f;
            foreach (var row in rows)
            {
                var size = font.MeasureString(row) * scale;
                Utils.DrawBorderStringFourWay(spriteBatch, font, row, (Main.screenWidth - size.X) / 2f, y,
                    new Color(250, 242, 218) * shown, new Color(20, 14, 30) * shown, Vector2.Zero, scale);
                y += size.Y * 0.8f;
            }
        }
    }

    private static void DrawSkip(SpriteBatch spriteBatch, Texture2D white)
    {
        var shown = Math.Min(1f, _hint / 0.4f);
        if (shown <= 0f)
            return;
        var text = Journal.Text("SkipCutscene");
        var font = FontAssets.MouseText.Value;
        var size = font.MeasureString(text);
        var x = Main.screenWidth - size.X - 28f;
        const float y = 22f;
        Utils.DrawBorderStringFourWay(spriteBatch, font, text, x, y, new Color(230, 222, 204) * shown,
            Color.Black * shown, Vector2.Zero);
        var bar = new Rectangle((int)x, (int)(y + 28f), (int)size.X, 3);
        spriteBatch.Draw(white, bar, new Color(255, 255, 255) * (0.18f * shown));
        spriteBatch.Draw(white, bar with { Width = (int)(bar.Width * Math.Min(1f, _held / HoldToSkip)) },
            new Color(255, 205, 80) * shown);
    }
}

/// <summary>
///     Keeps the player safe and still while they watch a film in multiplayer, where the world goes on, or a scene of a
///     Gym anywhere.
/// </summary>
public sealed class CutscenePlayer : ModPlayer
{
    private bool Watching => Player.whoAmI == Main.myPlayer && !Main.dedServ && (Cutscenes.Playing || Cinema.GymScenes.Playing);

    public override void SetControls()
    {
        if (!Watching)
            return;
        Player.controlUp = Player.controlDown = Player.controlLeft = Player.controlRight = Player.controlJump = false;
        Player.controlUseItem = Player.controlUseTile = Player.controlThrow = Player.controlHook = false;
        Player.controlMount = Player.controlInv = Player.controlMap = false;
        Player.controlQuickHeal = Player.controlQuickMana = false;
    }

    public override void PreUpdate()
    {
        if (!Watching)
            return;
        Player.immune = true;
        Player.immuneNoBlink = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 30);
        Player.AddBuff(ModContent.BuffType<StoryTime>(), 120);
    }
}
