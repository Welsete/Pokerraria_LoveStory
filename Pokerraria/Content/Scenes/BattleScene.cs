namespace Pokerraria.Content.Scenes;

/// <summary>
///     Puts the music of the battle over that of the place (see <see cref="BattleMusic" />).
/// </summary>
public class BattleScene : ModSceneEffect
{
    public override int Music => BattleMusic.SlotOf(BattleMusic.Track);

    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;

    public override bool IsSceneEffectActive(Player player)
        => player.whoAmI == Main.myPlayer && (BattleMusic.Playing || player.Pokerraria().BattleClient is { BattleOngoing: true });

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (isActive)
            Main.musicFade[Music] = BattleMusic.Level;
    }
}
