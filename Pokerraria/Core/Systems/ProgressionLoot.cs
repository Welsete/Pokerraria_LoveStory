using Pokerraria.Content.Items;
using Pokerraria.Content.NPCs;
using Terraria.GameContent.ItemDropRules;
using Terraria.Localization;

namespace Pokerraria.Core.Systems;

/// <summary>
///     A drop condition checked when the loot is rolled (world progression, biome of the closest player...).
/// </summary>
/// <param name="shown">Whether the bestiary tells about it.</param>
public sealed class ProgressionDropCondition(Func<DropAttemptInfo, bool> predicate, string descriptionKey = null, bool shown = true)
    : IItemDropRuleCondition
{
    public bool CanDrop(DropAttemptInfo info) => predicate(info);

    public bool CanShowItemDropInUI() => shown;

    public string GetConditionDescription()
        => descriptionKey == null ? null : Language.GetTextValue("Mods.Pokerraria.Loot." + descriptionKey);
}

/// <summary>
///     Exp. Candies and Rare Candies from enemies by world progression and from bosses, plus a few evolution stones in their
///     biomes. With the chests, candies are about a quarter to a third of what a team of four needs from each badge to the
///     next: the rest comes from battling and from walking with a Pokémon. A Rare Candy is a whole level, so it's a treat.
/// </summary>
public sealed class ProgressionLootGlobalNPC : GlobalNPC
{
    // One in this many enemies has a Rare Candy
    private const int RareCandyChance = 400;

    private static bool IsRegularEnemy(DropAttemptInfo info)
    {
        var npc = info.npc;
        return npc != null && !npc.friendly && !npc.townNPC && npc.lifeMax > 5 && npc.value > 0f &&
               !npc.SpawnedFromStatue && !npc.boss && npc.ModNPC is not PokemonNPC;
    }

    private static IItemDropRuleCondition Enemy(Func<bool> progression, string key)
        => new ProgressionDropCondition(info => IsRegularEnemy(info) && progression(), key);

    public override void ModifyGlobalLoot(GlobalLoot globalLoot)
    {
        globalLoot.Add(ItemDropRule.ByCondition(Enemy(() => !Main.hardMode, "PreHardmode"),
            ModContent.ItemType<ExpCandyXS>(), 40));
        globalLoot.Add(ItemDropRule.ByCondition(Enemy(() => NPC.downedBoss2 && !NPC.downedPlantBoss, "AfterEvilBoss"),
            ModContent.ItemType<ExpCandyS>(), 70));
        globalLoot.Add(ItemDropRule.ByCondition(Enemy(() => Main.hardMode, "Hardmode"),
            ModContent.ItemType<ExpCandyM>(), 90));
        globalLoot.Add(ItemDropRule.ByCondition(Enemy(() => NPC.downedPlantBoss, "AfterPlantera"),
            ModContent.ItemType<ExpCandyL>(), 120));
        globalLoot.Add(ItemDropRule.ByCondition(Enemy(() => NPC.downedMoonlord, "AfterMoonLord"),
            ModContent.ItemType<ExpCandyXL>(), 200));

        globalLoot.Add(ItemDropRule.ByCondition(new ProgressionDropCondition(IsRegularEnemy, shown: false),
            ModContent.ItemType<RareCandy>(), RareCandyChance));

        // Evolution stones that have no other source in worlds created before this update
        globalLoot.Add(ItemDropRule.ByCondition(
            new ProgressionDropCondition(info => IsRegularEnemy(info) && info.player is { ZoneSnow: true }, "InSnow"),
            ModContent.ItemType<IceStone>(), 150));
        globalLoot.Add(ItemDropRule.ByCondition(
            new ProgressionDropCondition(info => IsRegularEnemy(info) && !Main.dayTime &&
                                                 info.player is { } p &&
                                                 (p.ZoneCorrupt || p.ZoneCrimson || p.ZoneGraveyard), "AtNightEvil"),
            ModContent.ItemType<DuskStone>(), 150));
    }

    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        if (!TryGetBossCandy(npc.type, out var candy, out var min, out var max, out var rare))
            return;

        // Those that are more than one, or come in pieces, only drop with the last of them
        IItemDropRuleCondition last = npc.type switch
        {
            NPCID.Retinazer or NPCID.Spazmatism => new Conditions.MissingTwin(),
            NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail => new Conditions.LegacyHack_IsABoss(),
            _ => null
        };

        // The Lunatic Cultist has no treasure bag, so it drops candies in every mode
        var notExpert = npc.type == NPCID.CultistBoss ? null : new LeadingConditionRule(new Conditions.NotExpert());
        Add(candy, min, max);
        Add(ModContent.ItemType<RareCandy>(), rare, rare);
        if (notExpert != null)
            npcLoot.Add(notExpert);

        void Add(int item, int least, int most)
        {
            var rule = last == null ? ItemDropRule.Common(item, 1, least, most) : ItemDropRule.ByCondition(last, item, 1, least, most);
            if (notExpert != null)
                notExpert.OnSuccess(rule);
            else
                npcLoot.Add(rule);
        }
    }

    private static bool TryGetBossCandy(int npcType, out int candy, out int min, out int max, out int rare)
    {
        (candy, min, max, rare) = npcType switch
        {
            NPCID.KingSlime or NPCID.EyeofCthulhu or NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody
                or NPCID.EaterofWorldsTail or NPCID.BrainofCthulhu or NPCID.QueenBee or NPCID.Deerclops
                or NPCID.SkeletronHead => (ModContent.ItemType<ExpCandyS>(), 1, 3, 1),
            NPCID.WallofFlesh or NPCID.QueenSlimeBoss or NPCID.TheDestroyer or NPCID.Retinazer or NPCID.Spazmatism
                or NPCID.SkeletronPrime => (ModContent.ItemType<ExpCandyM>(), 1, 3, 1),
            NPCID.Plantera or NPCID.Golem or NPCID.DukeFishron or NPCID.HallowBoss or NPCID.CultistBoss
                => (ModContent.ItemType<ExpCandyL>(), 1, 3, 2),
            NPCID.MoonLordCore => (ModContent.ItemType<ExpCandyXL>(), 2, 3, 2),
            _ => (0, 0, 0, 0)
        };
        return candy != 0;
    }
}

/// <summary>
///     The candies inside boss treasure bags.
/// </summary>
public sealed class ProgressionLootGlobalItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        var (candy, min, max, rare) = item.type switch
        {
            ItemID.KingSlimeBossBag or ItemID.EyeOfCthulhuBossBag or ItemID.EaterOfWorldsBossBag
                or ItemID.BrainOfCthulhuBossBag or ItemID.QueenBeeBossBag or ItemID.DeerclopsBossBag
                or ItemID.SkeletronBossBag => (ModContent.ItemType<ExpCandyS>(), 2, 3, 1),
            ItemID.WallOfFleshBossBag or ItemID.QueenSlimeBossBag or ItemID.DestroyerBossBag or ItemID.TwinsBossBag
                or ItemID.SkeletronPrimeBossBag => (ModContent.ItemType<ExpCandyM>(), 2, 3, 1),
            ItemID.PlanteraBossBag or ItemID.GolemBossBag or ItemID.FishronBossBag or ItemID.FairyQueenBossBag
                => (ModContent.ItemType<ExpCandyL>(), 2, 3, 2),
            ItemID.MoonLordBossBag => (ModContent.ItemType<ExpCandyXL>(), 2, 4, 2),
            _ => (0, 0, 0, 0)
        };
        if (candy == 0)
            return;
        itemLoot.Add(ItemDropRule.Common(candy, 1, min, max));
        itemLoot.Add(ItemDropRule.Common(ModContent.ItemType<RareCandy>(), 1, rare, rare));
    }
}
