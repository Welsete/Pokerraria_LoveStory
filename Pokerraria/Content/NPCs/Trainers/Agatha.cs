using Pokerraria.ID;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     The third of the Elite Four, a Ghost-type master.
/// </summary>
public class Agatha : LeagueMember
{
    protected override (ushort ID, byte Level)[] TeamSpec { get; } =
    [
        (NationalDexID.Gengar, 56),
        (NationalDexID.Golbat, 56),
        (NationalDexID.Haunter, 55),
        (NationalDexID.Arbok, 58),
        (NationalDexID.Gengar, 60)
    ];

    // The only attack among its last moves is Belch, which needs a Berry to have been eaten first
    protected override Dictionary<ushort, MoveID[]> TeamMoves { get; } = new()
    {
        [NationalDexID.Arbok] = [MoveID.Crunch, MoveID.SludgeBomb, MoveID.Glare, MoveID.Coil]
    };

    // Her strongest one feeds on dreams, so it puts whoever is in front of it to sleep
    protected override MoveID[] MovesOf(ushort id, byte level)
        => id == NationalDexID.Gengar && level == TeamSpec[^1].Level
            ? [MoveID.ShadowBall, MoveID.DarkPulse, MoveID.Hypnosis, MoveID.DreamEater]
            : base.MovesOf(id, level);

    protected override int LookAlike => NPCID.WitchDoctor;
}
