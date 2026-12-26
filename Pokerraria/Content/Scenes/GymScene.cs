using Pokerraria.Content.WorldGeneration;

namespace Pokerraria.Content.Scenes;

/// <summary>
///     Plays the theme of Brock's Gym inside of it, from far away.
/// </summary>
public class GymScene : ModSceneEffect
{
    public override int Music => BattleMusic.SlotOf(BattleTrack.GymBrock);

    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override bool IsSceneEffectActive(Player player) => BrockGymSystem.Exists && BrockGymSystem.Interior.Contains(player.Center.ToTileCoordinates());
}

/// <summary>
///     Plays what's left of that theme in the caves before it.
/// </summary>
public class GymCavesScene : ModSceneEffect
{
    public override int Music => BattleMusic.SlotOf(BattleTrack.GymCaves);

    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override bool IsSceneEffectActive(Player player) => BrockGymSystem.Depths.Contains(player.Center.ToTileCoordinates());
}
