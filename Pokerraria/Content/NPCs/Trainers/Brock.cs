using Pokerraria.Content.Cinema;
using Pokerraria.Content.Depth;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.Items;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Battling;
using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Pewter City's Gym Leader. Accepts challenges once the Eye of Cthulhu has been defeated.
/// </summary>
public class Brock : GymLeader
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Geodude, 12),
        (NationalDexID.Onix, 14)
    ];

    // Close to his team in the games: Geodude rolls up with Defense Curl into Rollout, Onix slows foes with Rock Tomb
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Geodude] = [MoveID.RockThrow, MoveID.Bulldoze, MoveID.DefenseCurl, MoveID.Rollout],
        [NationalDexID.Onix] = [MoveID.RockTomb, MoveID.SmackDown, MoveID.Bind, MoveID.RockPolish]
    };

    // The guardian of the mountain takes a good fight to bring down
    protected override Stoutness StoutOf(ushort id) => id == NationalDexID.Onix ? Stoutness.Guardian : null;

    protected override int LookAlike => NPCID.Guide;

    // Custom walk cycle: 8 frames of 20x32 pixel art (facing left), stored at 1.5x (30x48 per frame) so he is
    // about 45 pixels tall, a little taller than the player (42). Frame 0 doubles as the standing pose.
    protected override string CustomTexture => "Pokerraria/Assets/NPCs/Trainers/Brock";

    protected override int CustomFrameCount => 8;

    // Strolls along his stage in the Gym
    protected override int WanderRange => 4;

    // The middle of his arena, whoever comes and wherever he is then
    internal override Vector2? Stage
    {
        get
        {
            var arena = BrockGymSystem.Arena;
            return BrockGymSystem.Exists && arena.Width >= 24 && arena.Contains(NPC.Center.ToTileCoordinates())
                ? new Vector2(arena.X * 16f + arena.Width * 8f, arena.Bottom * 16f)
                : null;
        }
    }

    protected override bool GateBossDefeated => Terraria.NPC.downedBoss1;

    protected override int RewardItemType => ModContent.ItemType<BoulderBadge>();

    // The whole team grows from here on
    protected override (int Type, int Stack) PrizeItem => (ModContent.ItemType<ExpShare>(), 1);

    // The bones and the wall of names are in the halls of today. The chest is behind him in worlds with the caves, down in
    // the dungeon in those before them, and nowhere in the first ones
    protected override bool CanTell(string topic) => topic switch
    {
        "Before3" or "Before11" => BrockGymSystem.HasDepths,
        "Before5" or "Before7" => BrockGymSystem.HasFrame,
        "Before10" => BrockGymSystem.HasDungeon && !BrockGymSystem.HasDepths,
        "Locked2" or "After1" => BrockGymSystem.HasDungeon,
        "Before12" => GateBossDefeated,
        _ => true
    };

    protected override string DefeatedLine => BrockGymSystem.HasDepths ? "DefeatedChest" : base.DefeatedLine;

    // The first time in each world, he shows his arena before the battle
    protected override void Introduce(Player player, Action fight)
    {
        GymDepth.Restore();
        if (GymScenes.On && !player.GetModPlayer<GymPlayer>().HasWonHere(Name))
            GymScenes.Play(show => show.Challenge(), after: _ => fight());
        else
            fight();
    }

    // Whoever beat him when he gave something else gets it in a rematch
    protected override void OnWin(Player player, bool firstWin)
    {
        base.OnWin(player, firstWin);
        var share = ModContent.ItemType<ExpShare>();
        if (firstWin || player.HasItem(share) || new[] { player.bank, player.bank2, player.bank3, player.bank4 }.Any(bank => bank.item.Any(item => item.type == share)))
            return;
        player.QuickSpawnItem(player.GetSource_GiftOrReward(), share);
        var line = Dialogue("ExpShareLater");
        Main.NewText($"{DisplayName.Value}: {line}", Color.Gold);
        Talk.Say(NPC, line, true, 60 * 6);
    }
}
