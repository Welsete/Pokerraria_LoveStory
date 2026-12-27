using Pokerraria.Content.Items;
using Pokerraria.Content.Items.PokeBalls;
using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Saffron City's Gym Leader. Unlocked by defeating all three mechanical bosses.
/// </summary>
public class Sabrina : GymLeader
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Kadabra, 38),
        (NationalDexID.MrMime, 37),
        (NationalDexID.Venomoth, 38),
        (NationalDexID.Alakazam, 43)
    ];

    // The last moves it learns are all for protecting others: it had nothing to attack with
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.MrMime] = [MoveID.Psybeam, MoveID.Encore, MoveID.LightScreen, MoveID.Reflect]
    };

    protected override int LookAlike => NPCID.Nurse;

    protected override bool GateBossDefeated => Terraria.NPC.downedMechBoss1 && Terraria.NPC.downedMechBoss2 && Terraria.NPC.downedMechBoss3;

    protected override int RewardItemType => ModContent.ItemType<MarshBadge>();

    protected override (int Type, int Stack) PrizeItem => (ModContent.ItemType<UltraBallItem>(), 5);
}
