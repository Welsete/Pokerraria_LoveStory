using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.NPCs;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.Scenes;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Loaders;
using Pokerraria.Core.Loaders.UILoading;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.Localization;
using Terraria.UI;
using Opening = Pokerraria.Content.GUI.TurnBased.BattleOpeningPaint;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     How a battle starts and ends on the screen: the opening (see <see cref="BattleOpeningPaint" />), the camera, the
///     music and the banner with the result.
/// </summary>
public sealed class BattleUI : SmartUIState
{
    private static readonly SubjectModifier Camera = new(() => BattleClient.LocalBattleOngoing ? BattleStage.CameraTarget : null);

    // Ticks since the battle started, while the opening plays
    private static int _ticks = Opening.End;
    private static bool _effectsActive;
    private static bool _oldSidebarToggleState;
    private static Opening.Card _card;
    private static ushort _cry;
    private static Vector2? _focus;
    private static int _seed;

    public override bool Visible => _ticks < Opening.End || BattleStage.Fx.ShowsResult;

    public override int InsertionIndex(List<GameInterfaceLayer> layers)
    {
        return layers.Count;
    }

    public static void ApplyStartEffects()
    {
        // One that never got to its end
        if (_effectsActive)
            ApplyEndEffects();
        _effectsActive = true;

        _ticks = 0;
        _focus = null;
        _seed = Main.rand.Next(10000);
        _card = CardOf(BattleClient.LocalClient.Foe);
        var partySidebar = PartyDisplay.Sidebar;
        _oldSidebarToggleState = partySidebar.IsToggled;
        partySidebar.Close();

        BattleMusic.Start(BattleClient.LocalClient.Foe);
        BattleStage.Approach();
        Camera.Reset();
        Main.instance.CameraModifiers.Add(Camera);
    }

    public static void ApplyEndEffects()
    {
        if (!_effectsActive)
            return;
        _effectsActive = false;

        // Over before the opening was: it clears right away
        if (_ticks < Opening.PanelsAt)
            _ticks = _ticks < Opening.Covered ? Opening.End : Math.Max(_ticks, Opening.ClearFrom);
        TestBattleUI.Close();
        BattleStage.Clear();

        var partySidebar = PartyDisplay.Sidebar;
        if (!partySidebar.IsToggled && _oldSidebarToggleState)
            partySidebar.SetToggleState(true);
    }

    /// <summary>
    ///     The world is closing: nothing of a battle stays on the screen.
    /// </summary>
    internal static void Forget()
    {
        ApplyEndEffects();
        _ticks = Opening.End;
        TestBattleUI.Forget();
    }

    #region Opening

    /// <summary>
    ///     Who the card of the opening is about: a wild Pokémon, or a trainer against the player.
    /// </summary>
    private static Opening.Card CardOf(IBattleProvider foe)
    {
        const string text = "Mods.Pokerraria.Battle.Opening.";
        var card = new Opening.Card { Emblem = -1, Color = BattlePaint.Lilac, Name = foe?.BattleName ?? "???", Line = string.Empty };
        _cry = 0;

        if (foe is PokemonNPC { Data: { } wild })
        {
            card.Name = wild.DisplayName;
            card.Line = Language.GetTextValue(text + "Wild");
            card.Color = wild.Schema.Types[0].GetColor();
            card.Emblem = ParticipantPanel.EmblemOf(wild.Schema.Types[0]);
            _cry = wild.ID;
            (card.Sprite, card.Frame, card.Feet, card.Zoom) = PictureOf(wild, 4.6f);
            return card;
        }

        card.Versus = true;
        card.VersusMark = "VS";
        card.Line = Language.GetTextValue(text + "Trainer");
        switch (foe)
        {
            case TrainerNPC trainer:
            {
                // The trainer itself, standing
                Main.instance.LoadNPC(trainer.Type);
                var texture = TextureAssets.Npc[trainer.Type].Value;
                var height = texture.Height / Math.Max(1, Main.npcFrameCount[trainer.Type]);
                card.Sprite = texture;
                card.Frame = new Rectangle(0, 0, texture.Width, height);
                card.Feet = height;
                card.Zoom = Math.Max(1f, MathF.Round(92f / height));
                card.Flip = trainer.PictureFacesRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                card.Color = trainer.GetBattleTeam() is { Length: > 0 } team && team[^1] != null
                    ? team[^1].Schema.Types[0].GetColor()
                    : BattlePaint.Lilac;
                break;
            }
            case TerramonPlayer rival when rival.GetActivePokemon() is { } mon:
                card.Color = mon.Schema.Types[0].GetColor();
                (card.Sprite, card.Frame, card.Feet, card.Zoom) = PictureOf(mon, 4f);
                break;
        }

        // Everyone's pictures start loading now, so nobody comes in before being ready to be seen
        foreach (var data in (PokemonData[])[..foe?.GetBattleTeam() ?? [], ..TerramonPlayer.LocalPlayer.Party])
        {
            if (data != null)
                PokemonAnimations.Get(data.Schema.Identifier, data);
        }

        card.OwnName = Main.LocalPlayer.name;
        card.OwnLine = string.Empty;
        card.OwnColor = BattlePaint.Mint;
        if (TerramonPlayer.LocalPlayer.GetActivePokemon() is not { } own)
            return card;
        card.OwnLine = Language.GetTextValue(text + "With", own.DisplayName);
        card.OwnColor = own.Schema.Types[0].GetColor();
        (card.OwnSprite, card.OwnFrame, card.OwnFeet, card.OwnZoom) = PictureOf(own, 4f);
        card.OwnFlip = SpriteEffects.FlipHorizontally;
        return card;
    }

    /// <summary>
    ///     A Pokémon's sprite, how far down its frame its feet are, and how much to enlarge it for the card:
    ///     <paramref name="zoom" /> for the usual ones, less for those that wouldn't fit.
    /// </summary>
    private static (Texture2D, Rectangle, int, float) PictureOf(PokemonData mon, float zoom)
    {
        if (PokemonAnimations.TryGetPicture(mon, out var texture, out var source, out var feet))
            return (texture, source, feet, Math.Min(zoom, 200f / source.Height));
        return PokemonAnimations.TryGetSheetFrame(mon.ID, mon.IsShiny, out texture, out source)
            ? (texture, source, source.Height, Math.Min(zoom / 2f, 100f / source.Height))
            : (null, Rectangle.Empty, 0, 1f);
    }

    public override void SafeUpdate(GameTime gameTime)
    {
        if (_ticks >= Opening.End)
            return;
        var tick = _ticks++;
        if (_effectsActive && tick < Opening.Covered)
            BattleStage.Rush(tick / (float)Opening.Covered);

        // Each jump of the crack, the night pouring out, the card, and who it is
        var calm = ClientConfig.Instance.ReducedMotion;
        var jump = calm ? -1 : Array.IndexOf(Opening.Cracks, tick);
        if (jump >= 0)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.55f + jump * 0.2f, Volume = 0.7f, MaxInstances = 0 });
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(Main.LocalPlayer.Center, Vector2.UnitY, 3f + jump * 2f, 8f, 12, -1f, "PokerrariaBattleCrack"));
        }

        switch (tick)
        {
            case Opening.PourFrom:
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.5f, Volume = 0.45f });
                break;
            case Opening.CardFrom:
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -0.4f, Volume = 0.7f });
                break;
            case Opening.Covered when _effectsActive:
                BattleStage.Set();
                Camera.Snap();
                break;
            case Opening.Unveil when _effectsActive:
                SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.3f, Volume = 0.35f });
                if (_cry != 0)
                    SoundEngine.PlaySound(TerramonSoundID.GetCry(_cry, 0.25f));
                break;
            case Opening.PanelsAt when _effectsActive && BattleClient.LocalBattleOngoing:
                TestBattleUI.Open();
                BattleStage.Reveal();
                if (BattleClient.LocalClient?.Foe is TrainerNPC host)
                    Talk.Bark(host.NPC, "BattleStart", true, Main.LocalPlayer.name);
                SoundEngine.PlaySound(in TerramonSoundID.BattleStart);
                break;
        }
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        BattleLook.Paint(spriteBatch, DrawOver);
    }

    private static void DrawOver(SpriteBatch batch)
    {
        int width = BattleLook.Width, height = BattleLook.Height, s = BattleLook.Scale;
        BattleStage.Fx.DrawResult(batch, width, height, s, BattleLook.Time);
        if (_ticks >= Opening.End)
            return;
        // It cracks where the foe was standing when the battle started
        _focus ??= Vector2.Clamp(Vector2.Transform((BattleStage.FoeMiddle ?? Main.LocalPlayer.Center) - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix),
            Vector2.Zero, new Vector2(width, height));
        Opening.Draw(batch, width, height, s, _focus.Value, _ticks, BattleLook.Time, _card, _seed, () => BattleLook.Flush(batch), ClientConfig.Instance.ReducedMotion);
    }

    #endregion
}

/// <summary>
///     What a battle lights up over the whole screen (dark borders, streaks, flashes), under the rest of the interface.
/// </summary>
public sealed class BattleLightsUI : SmartUIState
{
    public override bool Visible => BattleStage.Fx.LightsScreen;

    public override int InsertionIndex(List<GameInterfaceLayer> layers) => 0;

    public override void Draw(SpriteBatch spriteBatch)
        => BattleLook.Paint(spriteBatch, batch => BattleStage.Fx.DrawScreen(batch, BattleLook.Width, BattleLook.Height, BattleLook.Scale, BattleLook.Time));
}

public sealed class SubjectModifier(Func<Vector2?> subject, float cameraSpeed = 0.1f) : ICameraModifier
{
    private Vector2 _latestTargetPosition;
    private Vector2? _smooth;
    private float _progress;
    private bool _returning;

    public string UniqueIdentity => nameof(Pokerraria) + nameof(SubjectModifier);

    public bool Finished => _progress <= 0.00005f && _returning;

    public void Update(ref CameraInfo cameraPosition)
    {
        if (!_returning)
        {
            var check = subject();
            if (check.HasValue)
            {
                _smooth = Vector2.Lerp(_smooth ?? check.Value, check.Value, 0.1f);
                _latestTargetPosition = _smooth.Value - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
            }
            else
                _returning = true;
        }

        cameraPosition.CameraPosition = Vector2.Lerp(cameraPosition.CameraPosition, _latestTargetPosition, _progress);

        if (Main.gameInactive || Main.gamePaused)
            return;

        _progress = float.Lerp(_progress, _returning ? 0f : 1f, cameraSpeed);
    }

    /// <summary>
    ///     Puts the camera right on its subject.
    /// </summary>
    public void Snap()
    {
        _smooth = null;
        _progress = 1f;
    }

    public void Reset()
    {
        _returning = false;
        _progress = 0f;
        _smooth = null;
    }
}
