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
