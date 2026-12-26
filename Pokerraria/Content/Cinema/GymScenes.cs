using System.Collections;
using Microsoft.Xna.Framework.Input;
using Pokerraria.Content.Configs;
using Pokerraria.Content.Depth;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.Scenes;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.Localization;

namespace Pokerraria.Content.Cinema;

/// <summary>
///     Shows the scenes of Brock's Gym (see <see cref="GymShow" />) to the local player: runs them, gives them the keys they
///     ask for, plays their sounds and puts them over the whole screen. The game goes on meanwhile, but the player can't
///     move or be hurt. Holding the key to jump skips what is only for watching.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class GymScenes : ModSystem
{
    private const string Texts = "Mods.Pokerraria.BrockGym.Scenes.";

    // Ticks the key has to be held to skip
    private const float HoldToSkip = 36f;

    private static GymShow _show;
    private static SceneScreen _screen;
    private static Texture2D _picture;
    private static Action _covered;
    private static Action<Verdict> _after;
    private static float _held;
    private static bool _letGo;
    private static KeyboardState _keys;
    private static readonly Words Wording = new();
    private static Tune _tune;

    /// <summary>
    ///     Whether a scene is on.
    /// </summary>
    public static bool Playing => _show is { Playing: true };

    /// <summary>
    ///     Whether its picture covers the whole screen right now.
    /// </summary>
    public static bool Covers => Playing && _show.Shown;

    /// <summary>
    ///     What got through in the last one (see <see cref="GymShow.Toll" />).
    /// </summary>
    internal static byte Toll => _show?.Toll ?? 0;

    /// <summary>
    ///     Whether the player wants them.
    /// </summary>
    public static bool On => !Main.dedServ && ClientConfig.Instance.GymScenes;

    public override void Load()
    {
        On_Main.DrawInterface += DrawOver;
        On_Main.CanPauseGame += KeepGoing;
    }

    public override void Unload()
    {
        Main.QueueMainThreadAction(() =>
        {
            _screen?.Dispose();
            _screen = null;
            _show = null;
        });
    }

    public override void OnWorldUnload() => Close();

    public override void ClearWorld() => Close();

    // A menu left open behind the scene doesn't stop it. Leaving the window does
    private static bool KeepGoing(On_Main.orig_CanPauseGame orig) => !(Playing && Main.hasFocus) && orig();

    /// <summary>
    ///     Plays a scene.
    /// </summary>
    /// <param name="script">Which one.</param>
    /// <param name="covered">Runs once its picture covers the screen.</param>
    /// <param name="after">Runs when it's over, with how its keys went.</param>
    internal static void Play(Func<GymShow, IEnumerable> script, Action covered = null, Action<Verdict> after = null)
    {
        Close();
        _screen ??= new SceneScreen(Main.instance.GraphicsDevice);
        _screen.Clear();
        if (_show?.Hall != GymDepth.Hall)
            _show = new GymShow(GymDepth.Hall);
        var mon = TerramonPlayer.LocalPlayer.GetActivePokemon();
        GymDepth.Cast.Own = mon;
        if (mon != null)
            PokemonAnimations.Get(mon.Schema.Identifier, mon);
        _show.Own = (GymCast.Mine, mon == null ? 0 : ParticipantPanel.EmblemOf(mon.Schema.Types[0]));
        _show.Demand = ClientConfig.Instance.GymKeys switch { GymKeyDemand.Easy => Demand.Easy, GymKeyDemand.Automatic => Demand.Automatic, _ => Demand.Normal };
        _show.Calm = ClientConfig.Instance.ReducedMotion;
        _show.Mild = Main.DisableIntenseVisualEffects;
        _show.OwnSize = GymDepth.Cast.Fit(out _show.OwnTall);
        (_covered, _after) = (covered, after);
        (_held, _letGo) = (0f, false);
        _keys = Main.keyState;
        _tune = Tune.Same;
        _show.Start(script(_show));
    }

    /// <summary>
    ///     Plays one of the scenes, to look at it without a battle (from the test panel).
    /// </summary>
    /// <param name="one">Which, in the order they come: the challenge, Onix, the rocks, the clash and the end.</param>
    internal static void Preview(int one)
    {
        GymDepth.Restore();
        (GymDepth.Hall.GateGone, GymDepth.Hall.PillarGone[1]) = (one > 1, one > 3);
        var seed = Main.rand.Next(1000);
        Play(show => one switch
        {
            0 => show.Challenge(),
            1 => show.Awakening(true),
            2 => show.Rain(seed),
            3 => show.Clash(),
            _ => show.Victory(true)
        }, after: verdict =>
        {
            GymDepth.Restore();
            if (one is > 0 and < 4 && verdict != Verdict.Waiting)
                Main.NewText(Wording.Of(verdict.ToString()), verdict == Verdict.Miss ? Color.IndianRed : Color.Gold);
        });
    }

    private static void Close()
    {
        if (!Playing)
            return;
        _show.Stop();
        (_covered, _after) = (null, null);
        Release();
    }

    private static void Release()
    {
        Main.blockInput = false;
        // A key still held from it doesn't open anything
        if (!Main.gameMenu)
            Main.LocalPlayer.releaseInventory = false;
    }

    #region Each tick

    public override void PostUpdateEverything()
    {
        if (!Playing || Main.gameMenu)
            return;
        ReadKeys();
        _show.Update();
        _screen.Update(_show);
        foreach (var cue in _show.Cues)
            Hear(cue);
        if (_show.Playing && _show.Tune != _tune)
            BattleMusic.Follow(_tune = _show.Tune);
        if (_show.Shown && _covered is { } covered)
        {
            _covered = null;
            covered();
        }

        if (_show.Playing)
            return;
        // Skipped so fast that it never got to cover anything
        _covered?.Invoke();
        _covered = null;
        var after = _after;
        _after = null;
        Release();
        after?.Invoke(_show.Outcome);
    }

    private static void ReadKeys()
    {
        var now = Main.hasFocus ? Main.keyState : default;
        var pressed = PlayerInput.Triggers.JustPressed;
        // The keys each player moves with, and the arrows for everyone
        if (pressed.Up || Just(Keys.Up))
            _show.Press(Key.Up);
        if (pressed.Down || Just(Keys.Down))
            _show.Press(Key.Down);
        if (pressed.Left || Just(Keys.Left))
            _show.Press(Key.Left);
        if (pressed.Right || Just(Keys.Right))
            _show.Press(Key.Right);
        if (pressed.Jump)
            _show.Press(Key.Jump);
        _keys = now;

        var holding = Main.hasFocus && PlayerInput.Triggers.Current.Jump;
        _letGo |= !holding;
        _held = _show.CanSkip && holding && _letGo ? _held + 1f : 0f;
        if (_held >= HoldToSkip)
        {
            _show.Skip();
            (_held, _letGo) = (0f, false);
        }

        bool Just(Keys key) => now.IsKeyDown(key) && !_keys.IsKeyDown(key);
    }

    // Runs every frame: keys and clicks don't reach the game
    public override void UpdateUI(GameTime gameTime)
    {
        if (!Playing || Main.gameMenu)
            return;
        Main.LocalPlayer.mouseInterface = true;
        Main.blockInput = true;
        Main.chatRelease = false;
    }

    #endregion

    #region Drawing

    /// <summary>
    ///     Paints the scene on its small picture, before the game starts drawing.
    /// </summary>
    internal static void Render()
    {
        if (!Covers)
            return;
        _picture = _screen.Render(GymDepth.Diorama, Main.spriteBatch, _show, GymDepth.Cast, BattleLook.Width, BattleLook.Height, BattleLook.Time);
        Main.instance.GraphicsDevice.SetRenderTarget(null);
    }

    // Over everything else. While it covers the screen the rest of the interface isn't there
    private static void DrawOver(On_Main.orig_DrawInterface orig, Main self, GameTime gameTime)
    {
        if (!Covers || _picture is not { IsDisposed: false })
            orig(self, gameTime);
        if (!Playing || Main.gameMenu)
            return;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullCounterClockwise);
        BattleLook.Paint(batch, Paint);
        batch.End();
    }

    private static void Paint(SpriteBatch batch)
    {
        int width = BattleLook.Width, height = BattleLook.Height;
        if (Covers && _picture is { IsDisposed: false })
        {
            var zoom = SceneScreen.Zoom(height);
            batch.Draw(_picture, new Rectangle(0, 0, _picture.Width * zoom, _picture.Height * zoom), Color.White);
        }

        var skip = _show.CanSkip ? _held / HoldToSkip : -1f;
        CinemaPaint.Draw(batch, width, height, _show, _show.Eye(width / (float)height), Wording, BattleLook.Time, skip, () => BattleLook.Flush(batch));
    }

    private sealed class Words : CinemaPaint.IWords
    {
        public string Of(string text) => text switch
        {
            "Speaker" => Lang.GetNPCNameValue(ModContent.NPCType<Brock>()),
            "Skip" => Language.GetTextValue(Texts + "Skip", Of(Key.Jump)),
            "Onix.Name" => Pokerraria.DatabaseV2.GetLocalizedPokemonNameDirect(NationalDexID.Onix),
            "Badge.Name" => Lang.GetItemNameValue(ModContent.ItemType<Items.BoulderBadge>()),
            _ => Language.GetTextValue(Texts + text)
        };

        public string Of(Key key)
        {
            var pad = PlayerInput.UsingGamepad;
            var keys = PlayerInput.CurrentProfile?.InputModes[pad ? InputMode.XBoxGamepad : InputMode.Keyboard].KeyStatus;
            var name = keys != null && keys.TryGetValue(key.ToString(), out var bound) && bound.Count > 0 ? bound[0] : key.ToString();
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
                return name[1..];
            if (name.StartsWith("LeftThumbstick") || name.StartsWith("DPad"))
                return "L";
            if (name.StartsWith("RightThumbstick"))
                return "R";
            var known = Texts + "Keys." + name;
            return Language.Exists(known) ? Language.GetTextValue(known) : name.Length > 9 ? name[..9].ToUpperInvariant() : name.ToUpperInvariant();
        }
    }

    #endregion

    #region Sounds

    private static readonly ushort[] Crowd = [NationalDexID.Geodude, NationalDexID.Sandshrew, NationalDexID.Cubone, NationalDexID.Rhyhorn, NationalDexID.Machop, NationalDexID.Diglett];

    private static void Hear(Cue cue)
    {
        void Play(SoundStyle style, float volume, float pitch = 0f)
            => SoundEngine.PlaySound(style with { Volume = Math.Min(1f, volume * cue.Strength), Pitch = MathHelper.Clamp(pitch + cue.Pitch, -1f, 1f), PitchVariance = 0f, MaxInstances = 0 });

        if (cue.Kind == CueKind.Cry)
        {
            Play(TerramonSoundID.GetCry(NationalDexID.Onix), 0.42f);
            return;
        }

        if (cue.Kind != CueKind.Sound)
            return;
        switch (cue.What)
        {
            case "Shut":
                Play(SoundID.DD2_OgreGroundPound, 0.7f, -0.2f);
                break;
            case "Knock":
                Play(SoundID.DD2_OgreGroundPound, 1f, -0.5f);
                Play(SoundID.DeerclopsRubbleAttack, 0.35f, -0.4f);
                break;
            case "Break":
                Play(SoundID.Item62, 0.9f, -0.45f);
                Play(SoundID.DeerclopsRubbleAttack, 0.9f, -0.2f);
                Play(SoundID.DD2_OgreGroundPound, 1f, -0.7f);
                break;
            case "Burst":
                Play(SoundID.Item62, 0.7f, -0.2f);
                Play(SoundID.DeerclopsRubbleAttack, 0.7f);
                break;
            case "Slam":
                Play(SoundID.DD2_OgreGroundPound, 1f, -0.3f);
                Play(SoundID.Item14, 0.5f, -0.5f);
                break;
            case "Snuff":
                Play(SoundID.LiquidsWaterLava, 0.35f, 0.3f);
                break;
            case "Fire":
                Play(SoundID.Item20, 0.45f);
                break;
            case "Growl":
                Play(TerramonSoundID.GetCry(NationalDexID.Onix), 0.2f, -0.45f);
                break;
            case "Rumble":
                Play(SoundID.DeerclopsRubbleAttack, 0.55f, -0.6f);
                Play(SoundID.WormDig, 0.9f, -0.5f);
                break;
            case "Crack":
                Play(SoundID.Item69, 0.45f, -0.2f);
                break;
            case "Dig":
                Play(SoundID.WormDig, 1f, -0.3f);
                break;
            case "Roar":
                Play(SoundID.Roar, 0.55f, -0.5f);
                break;
            case "Cheer":
                foreach (var fan in Crowd)
                    SoundEngine.PlaySound(TerramonSoundID.GetCry(fan, Main.rand.NextFloat(0.04f, 0.08f)) with { PitchVariance = 0.4f, MaxInstances = 0 });
                break;
            case "Ask":
                Play(SoundID.MenuTick, 0.9f, 0.4f);
                break;
            case "Perfect":
                Play(TerramonSoundID.ShinySparkle, 0.55f);
                Play(SoundID.Item4, 0.3f, 0.5f);
                break;
            case "Good":
                Play(SoundID.MaxMana, 0.7f);
                break;
            case "Miss":
                Play(TerramonSoundID.ButtonLocked, 0.6f);
                break;
            case "Hop":
                Play(SoundID.DoubleJump, 0.7f);
                break;
            case "Land":
                Play(SoundID.Dig, 0.8f, -0.4f);
                break;
            case "Throw":
                Play(SoundID.DD2_MonkStaffSwing, 0.8f, -0.3f);
                break;
            case "Dash":
                Play(SoundID.DD2_MonkStaffSwing, 1f, -0.5f);
                break;
            case "Shatter":
                Play(SoundID.DeerclopsRubbleAttack, 0.6f, 0.4f);
                Play(TerramonSoundID.BattleHit, 0.4f);
                break;
            case "Hit":
                Play(TerramonSoundID.BattleHitStrong, 0.55f);
                Play(SoundID.Item14, 0.4f);
                break;
            case "Hurt":
                Play(TerramonSoundID.BattleHitStrong, 0.45f, -0.2f);
                Play(SoundID.DeerclopsRubbleAttack, 0.5f);
                break;
            case "Clash":
                Play(SoundID.Item62, 0.8f, 0.1f);
                Play(SoundID.Item37, 0.6f, -0.5f);
                break;
            case "Grind":
                Play(SoundID.Item15, 0.6f);
                break;
            case "Recall":
                Play(TerramonSoundID.PkmnRecall, 0.45f);
                break;
            case "Button":
                Play(TerramonSoundID.CatchClick, 0.4f, 0.35f);
                break;
            case "Click":
                Play(TerramonSoundID.CatchClick, 0.8f);
                break;
            case "Stir":
                Play(TerramonSoundID.PkballBounce, 0.5f, 0.2f);
                break;
            case "Badge":
                Play(SoundID.Item29, 0.6f, -0.2f);
                break;
        }
    }

    #endregion
}
