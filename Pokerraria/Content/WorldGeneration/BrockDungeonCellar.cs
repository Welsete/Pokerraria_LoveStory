using Pokerraria.Core;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.WorldGeneration;

/// <summary>
///     The cracked floor in Brock's dungeon: a partner Pokémon out of its ball that can dig, or is strong enough (see
///     <see cref="FieldAbilities" />), breaks it when its trainer stops by it, opening the cellar below for good. For
///     anyone else, a hint of what it takes.
/// </summary>
public class BrockDungeonCellar : ModPlayer
{
    private const int Reach = 4; // Tiles, to each side
    private const int CheckEvery = 15;
    private const int ChecksToBreak = 3;

    private int _timer;
    private int _checks;
    private bool _hinted;

    /// <summary>
    ///     The middle of the cracked floor, or null when this world's dungeon has none or it's already open.
    /// </summary>
    public static Point? Closed()
    {
        if (!BrockGymSystem.HasDungeon || BrockGymSystem.SurfaceEntrance == Point.Zero)
            return null;
        var spot = BrockGymSystem.HasDepths ? BrockDepths.CrackedFloor(BrockGymSystem.Depths) : BrockDungeon.CrackedFloor(BrockGymSystem.SurfaceEntrance.X, BrockGymSystem.Interior.Bottom);
        // Dungeons from before the cellar have brick here
        return WorldGen.InWorld(spot.X, spot.Y, 5) && Main.tile[spot.X, spot.Y] is { HasTile: true, TileType: TileID.Stone }
            ? spot
            : null;
    }

    private static bool CanBreak(PokemonData partner)
        => partner is { HP: > 0 } && (FieldAbilities.CanDig(partner) || FieldAbilities.CanStrength(partner));

    public override void PostUpdate()
    {
        if (Player.dead || ++_timer < CheckEvery)
            return;
        _timer = 0;
        // The hint is for the player's own screen; the floor belongs to the server (or the singleplayer game)
        var mine = Player.whoAmI == Main.myPlayer && !Main.dedServ;
        var host = Main.netMode != NetmodeID.MultiplayerClient;
        if ((!mine && !host) || Closed() is not { } spot)
            return;

        var feet = Player.Bottom.ToTileCoordinates();
        if (Math.Abs(feet.X - spot.X) > Reach || Math.Abs(feet.Y - spot.Y) > 1)
        {
            _checks = 0;
            if (Math.Abs(feet.X - spot.X) > 40)
                _hinted = false;
            return;
        }

        var trainer = Player.GetModPlayer<TerramonPlayer>();
        var partner = trainer.ActivePetProjectile?.Projectile is { active: true } ? trainer.GetActivePokemon() : null;
        if (!CanBreak(partner))
        {
            if (mine && !_hinted)
            {
                _hinted = true;
                Main.NewText(Language.GetTextValue("Mods.Pokerraria.BrockGym.CrackedFloor"), new Color(200, 170, 120));
            }

            return;
        }

        if (!host || ++_checks < ChecksToBreak)
            return;
        _checks = 0;
        BrockDungeon.BreakFloor(spot);
        if (Main.dedServ)
            return;
        PokemonAnimations.Play(trainer, PokemonAnimState.Strike);
        SoundEngine.PlaySound(SoundID.Item14, spot.ToWorldCoordinates());
        Main.NewText(Language.GetTextValue("Mods.Pokerraria.BrockGym.FloorBroken", partner.DisplayName),
            new Color(200, 170, 120));
    }
}
