using Pokerraria.Content.Configs;
using Pokerraria.Content.NPCs;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.Projectiles;
using Pokerraria.Core.Loaders;
using Terraria.DataStructures;

namespace Pokerraria.Core.Battling;

/// <summary>
///     Where everyone stands in the local player's battle: both Pokémon always at the same height and as far from each other
///     as their size asks for, each with whoever sent it out right behind. In a Gym that's the middle of its arena; anywhere
///     else, a flat court (see <see cref="BattleCourt" />) where the player already is. They take their places while the
///     opening covers the screen, and only this player's game knows.
/// </summary>
public sealed class BattleGround : ModPlayer
{
    // Between the feet of both Pokémon, the small ones and the longest, and how much of it is left free between them
    private const float Nearest = 272f, Furthest = 440f, Free = 208f;

    // From a small Pokémon to whoever sent it out
    private const float Behind = 46f;

    // Ticks to go back to the real ground once it's over
    private const int WayBack = 22;

    private static bool _taken;
    private static bool _court; // Not in an arena, but on a court made for it
    private static Vector2 _middle; // On the floor
    private static int _way = 1; // The side the player looks to
    private static float _apart;
    private static float _playerAt, _hostAt; // From the middle

    // Whoever isn't the player, and what has to be given back to them
    private static NPC _foe;
    private static Vector2 _foeWas;
    private static bool _foeSwam;
    private static (bool Floats, bool Passes) _foeBefore;
    private static int _back; // Ticks left of the way back
    private static Vector2 _backFrom, _backTo;

    // The trainer, and where the player was before going to their arena
    private static TrainerNPC _host;
    private static Vector2 _was;

    /// <summary>
    ///     Whether they are in their places right now.
    /// </summary>
    internal static bool Taken => _taken;

    /// <summary>
    ///     Where the feet of each one go, on the floor.
    /// </summary>
    private static Vector2 OwnFeet => _middle - new Vector2(_way * _apart / 2f, 0f);

    private static Vector2 FoeFeet => _middle + new Vector2(_way * _apart / 2f, 0f);

    private static Vector2 PlayerFeet => _middle - new Vector2(_way * _playerAt, 0f);

    private static Vector2 HostFeet => _middle + new Vector2(_way * _hostAt, 0f);

    /// <summary>
    ///     How far apart two Pokémon stand in a battle.
    /// </summary>
    public static float Apart(PokemonData one, PokemonData other)
    {
        // The room between them is the same as with the small ones
        return MathHelper.Clamp(PokemonAnimations.ReachOf(one) + PokemonAnimations.ReachOf(other) + Free, Nearest, Furthest);
    }

    // Where a trainer stands so that none of their team covers them
    private static float RoomFor(IEnumerable<PokemonData> team, IEnumerable<PokemonData> rivals)
    {
        float own = Longest(team), other = Longest(rivals);
        return MathHelper.Clamp(own + other + Free, Nearest, Furthest) / 2f + Math.Max(Behind, own * 0.9f + 22f);

        static float Longest(IEnumerable<PokemonData> some) => some.Where(mon => mon != null).Select(PokemonAnimations.ReachOf).DefaultIfEmpty().Max();
    }

    /// <summary>
    ///     Whether a Pokémon stays in the air instead of standing.
    /// </summary>
    public static bool Hovers(ushort id)
        => PokemonEntityLoader.IDToNPCType?.TryGetValue(id, out var type) == true && ContentSamples.NpcsByNetId.TryGetValue(type, out var sample) && sample.noGravity;

    /// <summary>
    ///     How far from the floor a Pokémon that <see cref="Hovers" /> is right now.
    /// </summary>
    public static float Height => 18f + MathF.Sin((float)Main.timeForVisualEffects / 20f) * 3f;

    #region Taking their places

    /// <summary>
    ///     Everyone goes to their place. Called when nothing of the world is seen.
    /// </summary>
    internal static void Take()
    {
        GiveBack();
        _taken = _court = false;
        var client = BattleClient.LocalClient;
        var player = Main.LocalPlayer;
        var alone = Main.netMode == NetmodeID.SinglePlayer;
        var host = client?.Foe as TrainerNPC;
        (_host, _was) = (host, player.Bottom);
        var (team, rivals) = (TerramonPlayer.LocalPlayer.Party, client?.Foe?.GetBattleTeam() ?? []);
        _playerAt = RoomFor(team, rivals);
        if (host?.Stage is { } arena)
            (_middle, _way) = (arena, 1);
        else if (alone && client?.Foe is PokemonNPC or TrainerNPC && ClientConfig.Instance.BattleCourt && Under(player) is var (tile, level))
        {
            _court = true;
            _way = client.Foe.SyncedEntity.Center.X >= player.Center.X ? 1 : -1;
            _middle = new Vector2(player.Center.X + _way * _playerAt, level);
            BattleCourt.Raise(_middle, tile);
        }
        else
            return;

        _hostAt = host == null ? 0f : RoomFor(rivals, team);

        _taken = true;
        _apart = Wanted;
        player.RemoveAllGrapplingHooks();
        if (player.mount.Active)
            player.mount.Dismount(player);
        player.gravDir = 1f;
        player.Bottom = PlayerFeet;
        player.velocity = Vector2.Zero;
        player.fallStart = player.fallStart2 = (int)(player.position.Y / 16f);
        player.ChangeDir(_way);

        // Online the others belong to the server, and stay where they are
        if (alone && client.Foe.SyncedEntity is NPC npc)
        {
            _foe = npc;
            _foeWas = npc.Bottom;
            _foeSwam = npc.wet;
            _foeBefore = (npc.noGravity, npc.noTileCollide);
            _back = 0;
            Hold(npc);
        }

        if (host != null)
            host.NPC.spriteDirection = host.NPC.direction = -_way;
        TerramonPlayer.LocalPlayer.ActivePetProjectile?.TakePlace(OwnFeet, true);
    }

    // The tile someone stands on (or would fall on) and how high they'd be. Whoever swims stays where they are, instead of going
    // down to the bottom of the sea
    private static (Point Tile, float Level)? Under(Player player)
    {
        int middle = (int)(player.Center.X / 16f), left = (int)((player.position.X + 2f) / 16f), right = (int)((player.position.X + player.width - 2f) / 16f);
        var from = (int)((player.Bottom.Y - 2f) / 16f);
        var here = MathF.Round(player.Bottom.Y / 2f) * 2f;
        for (var y = from; y < from + 60; y++)
        {
            foreach (var x in (ReadOnlySpan<int>)[middle, left, right])
            {
                if (WorldGen.InWorld(x, y, 10) && Holds(x, y))
                    return (new Point(x, y), player.wet && y > from + 3 ? here : y * 16f + (Main.tile[x, y].IsHalfBlock ? 8f : 0f));
            }
        }

        // Over nothing: right where they are
        return (new Point(middle, from), here);
    }

    private static bool Holds(int x, int y)
    {
        var tile = Main.tile[x, y];
        return tile.HasTile && !tile.IsActuated && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
    }

    private static float Wanted => Apart(TerramonPlayer.LocalPlayer.ActivePetProjectile?.Data, BattleClient.LocalClient?.Foe switch
    {
        TrainerNPC host => host.BattlePokemon,
        PokemonNPC wild => wild.Data,
        _ => null
    });

    /// <summary>
    ///     The battle is over: everyone goes back to the real ground.
    /// </summary>
    internal static void Leave()
    {
        if (!_taken)
            return;
        _taken = false;
        if (!_court)
        {
            // Whoever loses to someone who guards the arena doesn't get to stay in it
            if (_host is GymTrainer guard && GymGates.Closed(Main.LocalPlayer, guard.Name))
            {
                var (npc, there, here) = (_foe, _foeWas, _was);
                GymGates.TakeBack(() => PutBack(npc, there, here));
            }

            GiveBack();
            return;
        }

        BattleCourt.Lower();
        if (TerramonPlayer.LocalPlayer.ActivePetProjectile is { } pet)
            pet.Projectile.Bottom = Ground(pet.Projectile.Bottom) ?? Main.LocalPlayer.Bottom;
        if (_foe is not { active: true })
        {
            _foe = null;
            return;
        }

        // Those who have a post go back to it. The others stay about where they are
        (_backFrom, _backTo, _back) = (_foe.Bottom, (_foeSwam || _host is GymTrainer ? null : Ground(_foe.Bottom)) ?? _foeWas, WayBack);
    }

    private static void PutBack(NPC npc, Vector2 there, Vector2 here)
    {
        if (npc is { active: true })
            (npc.Bottom, npc.velocity) = (there, Vector2.Zero);
        var player = Main.LocalPlayer;
        (player.Bottom, player.velocity) = (here, Vector2.Zero);
        player.fallStart = player.fallStart2 = (int)(player.position.Y / 16f);
        if (TerramonPlayer.LocalPlayer.ActivePetProjectile is { } pet)
            pet.Projectile.Bottom = here;
    }

    // The nearest place to stand around there, or null if there's none
    private static Vector2? Ground(Vector2 feet)
    {
        int x0 = (int)(feet.X / 16f), y0 = (int)(feet.Y / 16f);
        for (var aside = 0; aside < 10; aside++)
        {
            foreach (var x in (ReadOnlySpan<int>)[x0 - aside, x0 + aside])
            {
                for (var away = 0; away < 14; away++)
                {
                    foreach (var y in (ReadOnlySpan<int>)[y0 - away, y0 + away])
                    {
                        if (WorldGen.InWorld(x, y, 10) && Holds(x, y) && !Blocked(x, y - 1) && !Blocked(x, y - 2) && !Blocked(x, y - 3))
                            return new Vector2(x * 16f + 8f, y * 16f);
                    }
                }
            }
        }

        return null;

        static bool Blocked(int x, int y) => Holds(x, y) && Main.tileSolid[Main.tile[x, y].TileType] && !Main.tileSolidTop[Main.tile[x, y].TileType];
    }

    private static void GiveBack()
    {
        if (_foe is { active: true })
            (_foe.noGravity, _foe.noTileCollide) = _foeBefore;
        _foe = null;
        _back = 0;
    }

    #endregion

    /// <summary>
    ///     Keeps whoever the player fights in their place. Called after they decided what to do.
    /// </summary>
    internal static void Hold(NPC npc)
    {
        // One that's inside a ball goes with it
        if (npc != _foe || !npc.active || npc.ModNPC is PokemonNPC { PlasmaState: true })
            return;
        if (!_taken && _back <= 0)
            return;
        npc.velocity = Vector2.Zero;
        npc.noGravity = npc.noTileCollide = true;
        npc.gfxOffY = 0f;
        if (!_taken)
        {
            // On its way back
            var t = 1f - --_back / (float)WayBack;
            npc.Bottom = Vector2.Lerp(_backFrom, _backTo, t * t * (3f - 2f * t));
            if (_back <= 0)
                GiveBack();
            return;
        }

        if (npc.ModNPC is PokemonNPC wild)
        {
            npc.Bottom = FoeFeet - new Vector2(0f, Hovers(wild.ID) && wild.Data is { HP: > 0 } ? Height : 0f);
            npc.spriteDirection = npc.direction = -_way;
        }
        else
            npc.Bottom = HostFeet;
    }

    /// <summary>
    ///     Whether someone is still kept in their place, or on their way back to the real ground.
    /// </summary>
    internal static bool Holds(NPC npc) => npc == _foe && (_taken || _back > 0);

    /// <summary>
    ///     Whether someone is part of the local player's battle.
    /// </summary>
    internal static bool Fights(NPC npc) => npc == _foe || (BattleClient.LocalClient?.Foe?.SyncedEntity is NPC foe && foe == npc);

    /// <summary>
    ///     Where a pet's feet go in the battle, or null when it goes wherever it wants.
    /// </summary>
    internal static Vector2? PlaceOf(PokemonPet pet)
        => _taken && pet.Projectile.owner == Main.myPlayer && BattleClient.LocalBattleOngoing ? OwnFeet : null;

    /// <summary>
    ///     Where the Pokémon of a trainer goes in the battle, or null for right in front of them.
    /// </summary>
    internal static Vector2? PlaceOf(TrainerNPC host) => _taken && BattleClient.LocalClient?.Foe == host ? FoeFeet : null;

    /// <summary>
    ///     Whether it's fought in the arena of a Gym, with its own scenery to be seen.
    /// </summary>
    internal static bool InArena => _taken && !_court;

    /// <summary>
    ///     The side a pet looks to in the battle.
    /// </summary>
    internal static int Way => _way;

    #region The player

    private bool Fighting => Player.whoAmI == Main.myPlayer && !Main.dedServ && _taken;

    public override void PreUpdate()
    {
        // Nobody picks on someone who's busy
        if (!Fighting)
            return;
        Player.immune = Player.immuneNoBlink = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 4);
        // Held in place, they couldn't come up for air
        Player.breath = Player.breathMax;
    }

    // Lava, spikes and bosses don't care about the moment after a hit
    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) => Fighting;

    // Nor does what poisons or burns them
    public override void UpdateBadLifeRegen()
    {
        if (!Fighting)
            return;
        Player.lifeRegen = Math.Max(0, Player.lifeRegen);
        Player.lifeRegenCount = Math.Max(0, Player.lifeRegenCount);
    }

    public override void SetControls()
    {
        if (!Fighting)
            return;
        // Only the feet: Poké Balls and everything on the screen still work
        Player.controlUp = Player.controlDown = Player.controlLeft = Player.controlRight = Player.controlJump = false;
        Player.controlHook = Player.controlMount = false;
    }

    public override void PreUpdateMovement()
    {
        if (!Fighting)
            return;
        Player.velocity.X = 0f;
        Player.position.X = PlayerFeet.X - Player.width / 2f;
        if (!_court)
            return;
        Player.velocity.Y = 0f;
        Player.gfxOffY = 0f;
        Player.position.Y = PlayerFeet.Y - Player.height;
        Player.fallStart = Player.fallStart2 = (int)(Player.position.Y / 16f);
    }

    public override void PostUpdate()
    {
        if (!Fighting)
            return;
        if (!BattleClient.LocalBattleOngoing)
        {
            Leave();
            return;
        }

        // Another one came out: they make room for it
        _apart += (Wanted - _apart) * 0.12f;
        if (Player.itemAnimation <= 0)
            Player.ChangeDir(_way);
    }

    public override void OnEnterWorld()
    {
        _taken = false;
        _foe = null;
        _back = 0;
    }

    #endregion
}
