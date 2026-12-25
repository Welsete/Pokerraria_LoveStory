using ReLogic.Content;
using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Loaders.UILoading;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.Graphics.Capture;
using Terraria.Graphics.Effects;

namespace Pokerraria.Content.LoveStory;

/// <summary>
///     The night the sky cracks (LoveStory chapter 1). Once a player has read the page "Crack in the sky", the next
///     clear night that falls over that world lights up in green and lilac and a crack opens in it, for the whole night.
///     Later nights bring it back now and then. Only that player sees it, only in the world where they read the page, and
///     nothing in the world changes.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class SkyRift : ModSystem
{
    private const string SkyKey = "Pokerraria:SkyRift";
    private const string Art = "Pokerraria/Assets/LoveStory/";

    /// <summary>
    ///     The page that brings it (see <see cref="Journal.Pages" />).
    /// </summary>
    private const string PageId = "Misty";

    // One night in this many, after the first one
    private const int ComesBackIn = 5;

    private const double NightLength = 32400;

    // The aurora takes this long to come and go; dusk and dawn are left alone (ticks)
    private const int FadeTime = 60 * 5;
    private const double Twilight = 60 * 20;

    // The first time, the crack opens in jumps, one for each of its drawings, with a sound: when (ticks)
    private static readonly int[] Jumps = [0, 34, 58, 84];

    private static Asset<Texture2D> _aurora, _rift;

    private static bool _tonight;
    private static bool _due; // The night that fell is one of its nights, as soon as the sky is clear
    private static bool _wasDay;
    private static float _strength;
    private static float _opened;
    private static float _flash;
    private static int _openingClock = -1; // Ticks since it started to open, or -1
    private static int _calm; // Ticks the player has been free to look up
    private static float _anchorX;

    /// <summary>
    ///     Called on for this night from the test panel, whatever the page and the weather say.
    /// </summary>
    private static bool _forced;

    public static bool Forced => _forced;

    /// <summary>
    ///     How strong its lights are right now, 0 to 1.
    /// </summary>
    public static float Strength => _strength;

    private static JournalPlayer Diary => Main.LocalPlayer.GetModPlayer<JournalPlayer>();

    public override void Load()
    {
        _aurora = ModContent.Request<Texture2D>(Art + "Aurora");
        _rift = ModContent.Request<Texture2D>(Art + "Rift");
        SkyManager.Instance[SkyKey] = new Sky();
    }

    public override void Unload()
    {
        _aurora = _rift = null;
        // The game keeps every sky it's given: take ours back, so nothing of the mod stays behind
        if (SkyManager.Instance[SkyKey] is not { } sky)
            return;
        SkyManager.Instance._activeSkies.Remove(sky);
        SkyManager.Instance._effects.Remove(SkyKey);
    }

    // Leaving the world too, or the lights would stay up in the main menu
    public override void OnWorldUnload() => ClearWorld();

    public override void ClearWorld()
    {
        _tonight = _forced = _due = false;
        // A night that was already there when the player came in is left alone: it only comes with one that falls
        _wasDay = false;
        _strength = _opened = _flash = 0f;
        _openingClock = -1;
        _calm = 0;
    }

    /// <summary>
    ///     Turns it on for the rest of the night, or off (test panel). Returns whether it's on now.
    /// </summary>
    public static bool Toggle()
    {
        _forced = !_forced;
        _tonight = _forced;
        _opened = 0f;
        _openingClock = -1;
        _calm = 0;
        return _forced;
    }

    // Nights with something else going on in the sky are left alone
    private static bool Busy =>
        Main.bloodMoon || Main.pumpkinMoon || Main.snowMoon || Main.invasionType > 0 || Main.cloudAlpha > 0.25f ||
        NPC.LunarApocalypseIsUp || Main.CurrentFrameFlags.AnyActiveBossNPC;

    private static bool OnSurface => Main.LocalPlayer.Center.Y / 16f < Main.worldSurface;

    // Nothing in front of the player's eyes
    private static bool Watching =>
        OnSurface && !Main.LocalPlayer.dead && !Main.playerInventory && !Main.mapFullscreen && !Cutscenes.Playing &&
        !BattleClient.LocalBattleOngoing && !UILoader.GetUIState<JournalUI>().Visible;

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || Main.LocalPlayer is not { active: true })
            return;

        if (Main.dayTime)
            _tonight = _forced = _due = false;
        else
        {
            // Picked as the night falls: the first one it always comes; after that, only some nights
            if (_wasDay)
                _due = Diary.ReadHere(PageId) && (!Diary.RiftSeen || Main.rand.NextBool(ComesBackIn));
            if (_due && !_tonight && !Busy)
            {
                _due = false;
                _tonight = true;
                _opened = 0f;
                _openingClock = -1;
                _calm = 0;
            }
        }

        _wasDay = Main.dayTime;

        var night = _tonight && (_forced || !Busy)
            ? (float)Math.Clamp(Math.Min(_forced ? Twilight : Main.time, NightLength - Main.time) / Twilight, 0, 1)
            : 0f;
        _strength = MoveTowards(_strength, night, 1f / FadeTime);
        _flash = Math.Max(0f, _flash - 1f / 45f);
        if (_strength <= 0f)
            return;

        if (!SkyManager.Instance[SkyKey].IsActive())
            SkyManager.Instance.Activate(SkyKey);
        UpdateOpening();
    }

    private static void UpdateOpening()
    {
        if (_opened >= 1f || !_tonight)
            return;

        if (_openingClock < 0)
        {
            // It waits for the lights to be up and for the player to be able to see it
            _calm = Watching && _strength > 0.8f ? _calm + 1 : 0;
            if (_calm < 90)
                return;
            _anchorX = Main.screenPosition.X;
            // Nights after the first one just have it there
            if (Diary.RiftSeen && !_forced)
            {
                _opened = 1f;
                return;
            }

            Main.NewText(Journal.Text("RiftOpens"), new Color(150, 240, 200));
        }

        _openingClock++;
        for (var i = 0; i < Jumps.Length; i++)
        {
            if (_openingClock != Jumps[i])
                continue;
            _opened = SkyRiftPainter.Stages[i];
            _flash = 1f;
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.75f + i * 0.12f, Volume = 0.75f });
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(Main.LocalPlayer.Center, Vector2.UnitY,
                2f + i, 7f, 16, 1000f, "PokerrariaSkyRift"));
            ScreenWarp.Wave(ScreenWarp.FromScreen(new Vector2(Main.screenWidth * 0.62f, Main.screenHeight * 0.2f)), 0.7f + i * 0.35f);
            if (i == Jumps.Length - 1)
                SoundEngine.PlaySound(SoundID.DD2_EtherianPortalOpen with { Pitch = -0.4f, Volume = 0.8f });
        }

        if (_opened >= 1f)
            Diary.RiftSeen = true;
    }

    private static float MoveTowards(float value, float target, float step)
        => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    /// <summary>
    ///     The ground catches a little of the lights.
    /// </summary>
    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_strength <= 0f || Main.gameMenu)
            return;
        var glow = _strength * (0.32f + 0.12f * _opened + 0.3f * _flash);
        tileColor = Brighter(tileColor, new Color(52, 88, 98), glow);
        backgroundColor = Brighter(backgroundColor, new Color(40, 62, 92), glow);
    }

    // Never darker than it was
    private static Color Brighter(Color from, Color to, float amount)
    {
        var mixed = Color.Lerp(from, to, amount);
        return new Color(Math.Max(from.R, mixed.R), Math.Max(from.G, mixed.G), Math.Max(from.B, mixed.B), from.A);
    }

    private sealed class Sky : CustomSky
    {
        // The game draws its background from far to near: both rows of mountains are done by this depth, and the
        // trees come after it
        private const float PastTheMountains = 4.9f;

        private bool _active;

        public override void Update(GameTime gameTime)
        {
            if (_strength <= 0f)
                _active = false;
        }

        public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
        {
            // In two goes: the lights over the stars, then the crack in front of the mountains
            var far = maxDepth >= float.MaxValue && minDepth < float.MaxValue;
            var near = maxDepth >= PastTheMountains && minDepth < PastTheMountains;
            if ((!far && !near) || _strength <= 0f || Main.screenPosition.Y > Main.worldSurface * 16.0 + 16.0 ||
                CaptureManager.Instance.IsCapturing || _aurora is not { IsLoaded: true } || _rift is not { IsLoaded: true })
                return;

            int width = Main.screenWidth, height = Main.screenHeight;
            var time = Main.GlobalTimeWrappedHourly;
            var drift = Main.screenPosition.X * 0.004f;
            var white = TextureAssets.MagicPixel.Value;
            var matrix = Main.CurrentFrameFlags.Hacks.CurrentBackgroundMatrixForCreditsRoll;

            // Sharp pixels, not the smooth ones the background is drawn with
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, Main.Rasterizer, null, matrix);

            if (far)
            {
                SkyRiftPainter.DrawSheen(spriteBatch, white, width, height, _strength);
                SkyRiftPainter.DrawAurora(spriteBatch, _aurora.Value, width, height, drift, time, _strength * 0.85f);
            }

            if (near)
            {
                // The mountains catch the lights
                SkyRiftPainter.DrawAurora(spriteBatch, _aurora.Value, width, height, drift, time, _strength * 0.46f, 0.06f, 0f);
                // Far away: it hardly moves as you walk, and sinks a little as you climb
                var x = MathHelper.Clamp(width * 0.62f - (Main.screenPosition.X - _anchorX) * 0.01f, width * 0.14f, width * 0.86f);
                var climbed = (float)Main.worldSurface * 16f * 0.7f - Main.screenPosition.Y;
                var y = height * 0.03f + MathHelper.Clamp(climbed * 0.015f, 0f, height * 0.12f);
                SkyRiftPainter.DrawRift(spriteBatch, _rift.Value, white, new Vector2(x, y), height, time, _strength, _opened,
                    _flash);
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, matrix);
        }

        public override bool IsActive() => _active;

        public override void Activate(Vector2 position, params object[] args) => _active = true;

        public override void Deactivate(params object[] args) => _active = false;

        public override void Reset() => _active = false;
    }
}
