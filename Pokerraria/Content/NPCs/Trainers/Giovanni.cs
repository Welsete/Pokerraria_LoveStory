using Pokerraria.Content.Items;
using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Viridian City's Gym Leader (and boss of Team Rocket). Unlocked by defeating Golem.
/// </summary>
public class Giovanni : GymLeader
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Rhyhorn, 45),
        (NationalDexID.Dugtrio, 42),
        (NationalDexID.Nidoqueen, 44),
        (NationalDexID.Nidoking, 45),
        (NationalDexID.Rhydon, 50)
    ];

    // Those who evolve with a stone learn nearly nothing by level, so they came with moves drawn at random each time, at
    // times with Helping Hand, which does nothing in a battle of one against one
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Nidoqueen] = [MoveID.EarthPower, MoveID.Crunch, MoveID.Superpower, MoveID.ToxicSpikes],
        [NationalDexID.Nidoking] = [MoveID.EarthPower, MoveID.PoisonJab, MoveID.Megahorn, MoveID.ToxicSpikes]
    };

    protected override int LookAlike => NPCID.TaxCollector;

    protected override bool GateBossDefeated => Terraria.NPC.downedGolemBoss;

    protected override int RewardItemType => ModContent.ItemType<EarthBadge>();

    protected override (int Type, int Stack) PrizeItem => (ModContent.ItemType<ExpCharm>(), 1);
}
