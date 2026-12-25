using Pokerraria.Content.Configs;
using Pokerraria.Core.Battling;
using Pokerraria.ID;

namespace Pokerraria.Core.Systems;

/// <summary>
///     What the test panel bends for whoever is testing the mod. It only counts with Debug Mode on, and everything goes back
///     to how it starts when the game closes.
/// </summary>
public static class Cheats
{
    private static bool _alwaysObey = true, _neverFaints, _oneBlow;

    private static bool Testing => !Main.dedServ && GameplayConfig.Instance.DebugMode;

    /// <summary>
    ///     The player's Pokémon obey whatever their level is (see <see cref="LevelCap" />). On from the start: nothing can be
    ///     tested with a Pokémon that naps.
    /// </summary>
    public static bool AlwaysObey
    {
        get => Testing && _alwaysObey;
        set => Set(ref _alwaysObey, value);
    }

    /// <summary>
    ///     In battle, the player's Pokémon always keep 1 HP (singleplayer).
    /// </summary>
    public static bool NeverFaints
    {
        get => Testing && _neverFaints;
        set => Set(ref _neverFaints, value);
    }

    /// <summary>
    ///     In battle, any blow of the player's Pokémon takes everything the foe has left (singleplayer).
    /// </summary>
    public static bool OneBlow
    {
        get => Testing && _oneBlow;
        set => Set(ref _oneBlow, value);
    }

    private static void Set(ref bool cheat, bool on)
    {
        cheat = on;
        // A battle that's already going follows too
        if (Main.netMode == NetmodeID.SinglePlayer)
            BattleManager.Instance?.ApplyRules(BattleClient.LocalClient);
    }

    /// <summary>
    ///     The >eval that bends the damage of a Showdown battle for the player on <paramref name="side" /> (1 or 2).
    /// </summary>
    public static IEnumerable<string> ShowdownCommands(int side)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || !Testing)
            yield break;
        yield return $">eval battle.testing = {{ side: {side - 1}, guard: {(NeverFaints ? "true" : "false")}, blow: {(OneBlow ? "true" : "false")} }}";
        yield return ">eval if (!battle.testingOn) { battle.testingOn = true; " +
                     "battle.onEvent('Damage', battle.format, -300, function (damage, target, source, effect) { " +
                     "const t = this.testing; if (typeof damage !== 'number') return; const mine = target.side.n === t.side; " +
                     "if (t.blow && !mine && damage > 0 && source && source.side.n === t.side && effect && effect.effectType === 'Move') return target.hp; " +
                     "if (t.guard && mine && damage >= target.hp) return target.hp - 1; }); }";
    }
}
