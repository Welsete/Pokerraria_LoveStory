using Pokerraria.Content.Items;
using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Cinnabar Island's Gym Leader. Unlocked by defeating Plantera.
/// </summary>
public class Blaine : GymLeader
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Growlithe, 42),
        (NationalDexID.Ponyta, 40),
        (NationalDexID.Rapidash, 42),
        (NationalDexID.Arcanine, 47)
    ];

    // Those who evolve with a stone learn nearly nothing by level, so they came with moves drawn at random each time
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Arcanine] = [MoveID.FlareBlitz, MoveID.Crunch, MoveID.PlayRough, MoveID.ExtremeSpeed]
    };

    protected override int LookAlike => NPCID.Clothier;

    protected override bool GateBossDefeated => Terraria.NPC.downedPlantBoss;

    protected override int RewardItemType => ModContent.ItemType<VolcanoBadge>();

    protected override (int Type, int Stack) PrizeItem => (ModContent.ItemType<FireStone>(), 1);
}
