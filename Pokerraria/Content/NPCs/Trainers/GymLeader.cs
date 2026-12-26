using Pokerraria.Content.Items;
using Pokerraria.Content.Scenes;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Battling;
using Terraria.Localization;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     One of the eight Gym Leaders. Each can only be challenged once its gate boss is defeated and the player
///     holds the previous Gym's badge, so the Gyms are always beaten in order.
/// </summary>
public abstract class GymLeader : TrainerNPC
{
    /// <summary>
    ///     Whether the Terraria boss that unlocks this Gym has been defeated in this world.
    /// </summary>
    protected abstract bool GateBossDefeated { get; }

    public override bool SharpAI => true;

    internal override BattleTrack Fanfare => BattleTrack.VictoryLeader;

    // It grows when the last one comes out, and again when that one is about to fall
    internal override BattleTrack ThemeFor(BattleField field)
    {
        var side = field?.A?.Provider == this ? field.A : field?.B;
        if (side?.ActivePokemon.Data is not { } last)
            return BattleTrack.LeaderRise;
        foreach (var mon in side.Team)
        {
            if (mon.Data != null && mon.Data != last && BattlePlayback.ShownHP(mon.Data) > 0)
                return BattleTrack.LeaderRise;
        }

        return BattlePlayback.ShownHP(last) * 2 > BattlePlayback.ShownMaxHP(last) ? BattleTrack.LeaderAwake : BattleTrack.LeaderLast;
    }

    /// <summary>
    ///     The item given (besides the badge) the first time this Gym Leader is beaten.
    /// </summary>
    protected virtual (int Type, int Stack) PrizeItem => (0, 0);

    /// <summary>
    ///     The position of this Gym in the League order, starting at 0 for Brock.
    /// </summary>
    public int GymIndex => Array.IndexOf(League.GymLeaders, Name);

    public override bool CanChallenge(Player player)
    {
        if (!GateBossDefeated)
            return false;

        var index = GymIndex;
        return index <= 0 || player.GetModPlayer<GymPlayer>().Badges.Contains(League.GymLeaders[index - 1]);
    }

    protected override IEnumerable<(int Type, int Stack)> FirstWinRewards(Player player)
    {
        yield return PrizeItem;
    }

    // Who comes next. Those with a Gym in this world are found there; the others are called with an item
    protected override void OnWin(Player player, bool firstWin)
    {
        if (!firstWin)
            return;
        var next = League.NextGymLeader(player);
        if ((next == nameof(Brock) && BrockGymSystem.Exists) || (next == nameof(Misty) && MistyGymSystem.Exists))
            return;
        var item = next == null ? ModContent.ItemType<LeagueInvitation>() : Mod.Find<ModItem>(next + "Challenge").Type;
        Main.NewText(Language.GetTextValue($"Mods.Pokerraria.NPCs.Trainers.{(next == null ? "NextLeague" : "NextLeader")}", next == null ? null : Lang.GetNPCNameValue(League.TrainerType(next)),
            $"[i:{item}] {Lang.GetItemNameValue(item)}"), Color.LightGoldenrodYellow);
    }
}
