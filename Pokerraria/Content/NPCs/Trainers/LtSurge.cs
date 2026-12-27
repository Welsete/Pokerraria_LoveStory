using Pokerraria.Content.Items;
using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Vermilion City's Gym Leader. Unlocked by defeating Skeletron.
/// </summary>
public class LtSurge : GymLeader
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Voltorb, 21),
        (NationalDexID.Pikachu, 18),
        (NationalDexID.Raichu, 24)
    ];

    // Those who evolve with a stone learn nearly nothing by level, so they came with moves drawn at random each time
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Raichu] = [MoveID.Thunderbolt, MoveID.QuickAttack, MoveID.IronTail, MoveID.ThunderWave]
    };

    protected override int LookAlike => NPCID.Cyborg;

    protected override bool GateBossDefeated => Terraria.NPC.downedBoss3;

    protected override int RewardItemType => ModContent.ItemType<ThunderBadge>();

    protected override (int Type, int Stack) PrizeItem => (ModContent.ItemType<ThunderStone>(), 1);
}
