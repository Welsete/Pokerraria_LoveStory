using System.ComponentModel;
using System.Text.Json.Serialization;
using JetBrains.Annotations;
using Terraria.ModLoader.Config;

// ReSharper disable UnassignedField.Global

namespace Pokerraria.Content.Configs;

[UsedImplicitly]
public class ClientConfig : ModConfig
{
    public static ClientConfig Instance => ModContent.GetInstance<ClientConfig>();

    // TODO: Add this back once alternate mod icons are redesigned to fit the new style
    //[Header("Graphics")] public ModIconType ModIconType;

    [Header("Miscellaneous")] [DefaultValue(true)]
    public bool FastEvolution;

    [DefaultValue(true)]
    public bool ShowPokedexRegistrationMessages;

    [DefaultValue(BattleSpeed.Normal)] [Slider]
    public BattleSpeed BattleSpeed;

    [DefaultValue(BattleCamera.Normal)] [Slider]
    public BattleCamera BattleCamera;

    [DefaultValue(true)]
    public bool AuroraBattles;

    [DefaultValue(true)]
    public bool BattleCourt;

    [DefaultValue(true)]
    public bool StoryCutscenes;

    [DefaultValue(true)]
    public bool ScreenWarps;

    [DefaultValue(true)]
    public bool SpeechBalloons;

    [DefaultValue(LivingWorldAmount.Full)] [Slider]
    public LivingWorldAmount LivingWorld;

    [DefaultValue(true)]
    public bool GymScenery;

    [DefaultValue(true)]
    public bool GymScenes;

    [DefaultValue(GymKeyDemand.Normal)] [Slider]
    public GymKeyDemand GymKeys;

    [Header("GUI")] [DefaultValue(false)]
    public bool LegacyStarterSelectUI;

    [DefaultValue(false)]
    public bool ReducedAudio;

    [DefaultValue(true)]
    public bool HighlightSelectedPokemonName;

    [DefaultValue(false)] [ReloadRequired]
    public bool ReducedMotion;

    [DefaultValue(true)]
    public bool ShowPetNameOnHover;

    [Header("Accessibility")] [DefaultValue(true)]
    [ReloadRequired]
    public bool AnimatedModIcon;

    [DefaultValue(true)]
    public bool RainbowBuffText;

    [DefaultValue(false)]
    public bool ThickHighlights;

    [JsonIgnore]
    public static readonly Color DefaultHighlightColor = new(252, 252, 84, 255);

    [DefaultValue(typeof(Color), "252, 252, 84, 255")]
    public Color HighlightColor;

    public override ConfigScope Mode => ConfigScope.ClientSide;
}

/// <summary>
///     How long the messages and pauses of a battle last (see <see cref="Core.Battling.BattlePlayback" />).
/// </summary>
public enum BattleSpeed
{
    Relaxed,
    Normal,
    Fast
}

/// <summary>
///     How close the camera gets in a battle (see <see cref="Core.Battling.BattleStage" />).
/// </summary>
public enum BattleCamera
{
    Close,
    Normal,
    Far
}

/// <summary>
///     How much goes on around the player in the world (see <see cref="Effects.LivingWorld" />).
/// </summary>
public enum LivingWorldAmount
{
    Off,
    Light,
    Full
}

/// <summary>
///     How exact the keys of the Gyms' scenes have to be (see <see cref="Cinema.GymShow" />).
/// </summary>
public enum GymKeyDemand
{
    Normal,
    Easy,
    Automatic
}

public enum ModIconType
{
    // ReSharper disable once UnusedMember.Global
    Main,
    Alternate,
    Classic
}
