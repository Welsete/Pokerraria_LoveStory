using Pokerraria.Content.NPCs;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     Inside the Gyms and the Pokémon Center nothing shows up by itself, monsters or wild Pokémon, and a monster that comes
///     in after someone goes away in a puff. The dungeon before Brock's hall isn't one of these places.
/// </summary>
public class PeacefulPlaces : GlobalNPC
{
    // How long a monster that got in lasts
    private const int Patience = 14;

    private int _inside;

    public override bool InstancePerEntity => true;

    /// <summary>
    ///     Whether a tile is inside one of them.
    /// </summary>
    public static bool Contains(int x, int y)
        => BrockGymSystem.Interior.Contains(x, y) || MistyGymSystem.Interior.Contains(x, y) || PokemonCenterSystem.Interior.Contains(x, y);

    // What has no place to spawn at is in WildSpawns, the last one to touch what can spawn
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        var feet = player.Center.ToTileCoordinates();
        if (!Contains(feet.X, feet.Y))
            return;
        spawnRate = int.MaxValue;
        maxSpawns = 0;
    }

    public override void PostAI(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || npc.friendly || npc.townNPC || npc.boss || npc.CountsAsACritter || npc.SpawnedFromStatue || npc.ModNPC is PokemonNPC)
            return;
        var place = npc.Center.ToTileCoordinates();
        if (!Contains(place.X, place.Y))
        {
            _inside = 0;
            return;
        }

        // A boss brings its own, and that's a fight someone started
        if (++_inside < Patience || Main.CurrentFrameFlags.AnyActiveBossNPC)
            return;
        for (var i = 0; i < 14; i++)
        {
            var dust = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Smoke, 0f, -1.4f, 120, default, Main.rand.NextFloat(1f, 1.6f));
            dust.velocity *= 0.7f;
            dust.noGravity = true;
        }

        npc.active = false;
        npc.netSkip = -1;
        npc.life = 0;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
    }
}
