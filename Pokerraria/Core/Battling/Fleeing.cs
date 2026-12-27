using Pokerraria.Content.NPCs;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Core.Battling.BattlePackets;
using Pokerraria.Core.Battling.BattlePackets.Messages;
using Pokerraria.ID;
using Showdown.NET.Protocol;

namespace Pokerraria.Core.Battling;

/// <summary>
///     Running from a battle. From a trainer nobody runs. From a wild Pokémon it takes luck, as in the main games: more of it
///     the slower the player's Pokémon is next to it, and less with each try. One that fails takes the turn.
/// </summary>
internal static class Fleeing
{
    // The chance between two just as fast, what it gains or loses with their speeds, and what each try adds
    private const float Even = 0.62f, BySpeed = 0.3f, ByTry = 0.14f;

    private const float Least = 0.3f, Most = 0.95f;

    /// <summary>
    ///     Whether this battle can be left at all. Between players it's giving up, and that's always allowed.
    /// </summary>
    public static bool Allowed(BattleClient runner) => runner?.Foe is not TrainerNPC;

    /// <summary>
    ///     The chance of getting away now, 0 to 1.
    /// </summary>
    public static float Chance(BattleClient runner)
    {
        if (!Allowed(runner))
            return 0f;
        if (runner.Foe is not PokemonNPC wild || runner.Side is not { } side || side.ActivePokemon.Data is not { } own || wild.Data is not { } foe)
            return 1f;
        // Ghosts and those born to run always get away
        if (own.Ability == AbilityID.RunAway || own.Schema.Types.Contains(PokemonType.Ghost))
            return 1f;
        // As many times faster counts as much as as many times slower
        var ratio = MathF.Log2(SpeedOf(own) / SpeedOf(foe));
        return Math.Min(Most, MathHelper.Clamp(Even + BySpeed * ratio, Least, Most) + ByTry * runner.FleeAttempts);
    }

    /// <summary>
    ///     A wild Pokémon leaving the battle with the move that just failed, which only did because there was nobody to take
    ///     its place: its own Teleport, or a Roar or a Whirlwind from someone at least as strong. Null if it stays. A shiny one
    ///     always does.
    /// </summary>
    internal static WildLeftStatement WildLeavesBy(BattleInstance battle, MoveElement tried)
    {
        var user = new SimpleMon(tried.Pokemon);
        var move = BattleManager.MoveOf(tried.Move);
        if (move is not (MoveID.Teleport or MoveID.Roar or MoveID.Whirlwind))
            return null;
        var goes = move == MoveID.Teleport ? user.Side : 3 - user.Side;
        if (battle[goes]?.Provider is not PokemonNPC { Data: { IsShiny: false } mon } wild)
            return null;
        var stays = move == MoveID.Teleport
            ? battle.WildTrapped || IsHeldBy(battle.Omniscient[3 - goes].ActivePokemon.Ability, mon)
            : battle.Omniscient[user.Side][user.Slot].Level < mon.Level;
        return stays ? null : new WildLeftStatement(wild, move);
    }

    private static bool IsHeldBy(AbilityID ability, PokemonData mon) => ability switch
    {
        AbilityID.ArenaTrap => !mon.Schema.Types.Contains(PokemonType.Flying) && mon.Ability != AbilityID.Levitate,
        AbilityID.MagnetPull => mon.Schema.Types.Contains(PokemonType.Steel),
        AbilityID.ShadowTag => mon.Ability != AbilityID.ShadowTag,
        _ => false
    };

    // How fast it is right now, with what happened to it in the battle
    private static float SpeedOf(PokemonData mon)
    {
        var speed = (2f * mon.Schema.BaseStats.Speed + mon.IVs.Speed + mon.EVs.Speed / 4) * mon.Level / 100f + 5f;
        var stages = mon.StatStages.Speed;
        speed *= stages >= 0 ? (2f + stages) / 2f : 2f / (2f - stages);
        return Math.Max(1f, mon.Status == NonVolatileStatus.Par ? speed * 0.5f : speed);
    }
}
