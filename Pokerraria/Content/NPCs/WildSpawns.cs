using System.Reflection;
using Pokerraria.Content.Buffs;
using Pokerraria.Content.Configs;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Loaders;
using Pokerraria.Core.Systems;

namespace Pokerraria.Content.NPCs;

/// <summary>
///     Puts wild Pokémon among what spawns around a player. Who lives where is in <see cref="WildPlaces" />.
/// </summary>
public class WildSpawns : GlobalNPC
{
    /// <summary>
    ///     All the Pokémon of a place together, next to 1 for everything that Terraria has there: 18 in every 100 creatures.
    /// </summary>
    private const float Share = 7f / 32f;

    static WildSpawns()
    {
        MonoModHooks.Add(typeof(NPCLoader).GetMethod("FinishSetup", BindingFlags.Static | BindingFlags.NonPublic),
            HookFinishSetup);
    }

    // Moves this one to the end, so it runs after what every other mod puts in the pool
    private static void HookFinishSetup(Action orig)
    {
        orig();

        var globals = NPCLoader.HookEditSpawnPool.hookGlobals;
        var index = Array.FindIndex(globals, global => global is WildSpawns);
        if (index < 0)
            return;
        var last = globals[index];
        for (var i = index; i < globals.Length - 1; i++)
            globals[i] = globals[i + 1];
        globals[^1] = last;
    }

    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        // Nothing at all, whoever put it there: this is the last one to touch it. The tile is the ground it would stand on
        if (PeacefulPlaces.Contains(spawnInfo.SpawnTileX, spawnInfo.SpawnTileY - 1))
        {
            pool.Clear();
            return;
        }

        var config = GameplayConfig.Instance;
        if (config.NonPokemonSpawnRateMultiplier != 1f)
            foreach (var type in pool.Keys.ToList())
                pool[type] *= config.NonPokemonSpawnRateMultiplier;

        // A Repel keeps wild Pokémon away
        var player = spawnInfo.Player;
        if (config.PokemonSpawnRateMultiplier == 0f || player.HasBuff<RepelBuff>())
            return;

        // These two bring everything more often, so Pokémon get a smaller part of it
        var share = Share * config.PokemonSpawnRateMultiplier;
        if (player.HasBuff(BuffID.WaterCandle))
            share *= 0.66f;
        else if (player.HasBuff(BuffID.Battle))
            share *= 0.5f;

        // The level comes first, as it decides who's strong enough to be around and which one of its family it is
        var level = WildPokemonLevels.RollLevel(spawnInfo.SpawnTileX, spawnInfo.SpawnTileY);
        WildPokemonLevels.SetPendingSpawnLevel(level);
        foreach (var (id, part) in WildPlaces.Around(player, level))
        {
            if (PokemonEntityLoader.IDToNPCType.TryGetValue(WildPokemonLevels.GetStageForLevel(id, level), out var type))
                pool[type] = (pool.TryGetValue(type, out var before) ? before : 0f) + part * share;
        }
    }
}
