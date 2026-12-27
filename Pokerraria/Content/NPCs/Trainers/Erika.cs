using Pokerraria.Content.Items;
using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Celadon City's Gym Leader. Unlocked by defeating the Wall of Flesh.
/// </summary>
public class Erika : GymLeader
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Victreebel, 29),
        (NationalDexID.Tangela, 24),
        (NationalDexID.Vileplume, 29)
    ];

    // Those who evolve with a stone learn nearly nothing by level, so it came with moves drawn at random each time, at
    // times without a single Grass attack
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Vileplume] = [MoveID.GigaDrain, MoveID.Moonblast, MoveID.SleepPowder, MoveID.GrassyTerrain]
    };

    protected override int LookAlike => NPCID.Dryad;

    protected override bool GateBossDefeated => Main.hardMode;

    protected override int RewardItemType => ModContent.ItemType<RainbowBadge>();

    protected override (int Type, int Stack) PrizeItem => (ModContent.ItemType<LeafStone>(), 1);
}
