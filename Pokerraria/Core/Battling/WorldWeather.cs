using Pokerraria.Content.Configs;

namespace Pokerraria.Core.Battling;

/// <summary>
///     Brings the weather of the Terraria world into a battle: one that starts in the rain, a sandstorm or a blizzard is
///     fought in it, like battles in the wild of the main games. It lasts the whole battle; a move or ability that
///     changes the weather only covers it for its own turns, and then it's back.
/// </summary>
public static class WorldWeather
{
    /// <summary>
    ///     The weather around a player as Showdown calls it, or null when it's nothing special (or underground).
    /// </summary>
    public static string Around(Player player)
    {
        if (player == null || !GameplayConfig.Instance.WorldWeatherInBattles)
            return null;
        // A sandstorm hides the rain, and rain is snow in the snow biome
        if (player.ZoneSandstorm)
            return "sandstorm";
        return !player.ZoneRain ? null : player.ZoneSnow ? "snowscape" : "raindance";
    }

    /// <summary>
    ///     The >eval that puts a Showdown battle under this weather as soon as both sides are on the field, before any
    ///     ability can change it. A duration of 0 never runs out.
    /// </summary>
    public static string ShowdownCommand(string weather) =>
        ">eval if (!battle.worldWeather) { battle.worldWeather = true; const field = battle.field; " +
        $"const blow = () => {{ if (field.setWeather('{weather}', 'debug')) field.weatherState.duration = 0; }}; " +
        "const run = battle.runAction.bind(battle), clear = field.clearWeather.bind(field); " +
        "battle.runAction = action => { const result = run(action); if (action.choice === 'start') blow(); return result; }; " +
        "field.clearWeather = () => { const result = clear(); if (result && !battle.ended) blow(); return result; }; }";
}
