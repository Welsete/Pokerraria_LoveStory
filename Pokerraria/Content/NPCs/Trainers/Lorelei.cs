using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     The first of the Elite Four, an Ice-type master.
/// </summary>
public class Lorelei : LeagueMember
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Dewgong, 54),
        (NationalDexID.Cloyster, 53),
        (NationalDexID.Slowbro, 54),
        (NationalDexID.Jynx, 56),
        (NationalDexID.Lapras, 56)
    ];

    // Of the last moves they learn, Dewgong had no Ice attack and Slowbro had one that heals the foe. Cloyster, who evolves
    // with a stone, came with moves drawn at random each time
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Dewgong] = [MoveID.AuroraBeam, MoveID.AquaTail, MoveID.Dive, MoveID.Brine],
        [NationalDexID.Cloyster] = [MoveID.ShellSmash, MoveID.IcicleCrash, MoveID.RazorShell, MoveID.Spikes],
        [NationalDexID.Slowbro] = [MoveID.Surf, MoveID.Psychic, MoveID.SlackOff, MoveID.RainDance]
    };

    protected override int LookAlike => NPCID.Steampunker;
}
