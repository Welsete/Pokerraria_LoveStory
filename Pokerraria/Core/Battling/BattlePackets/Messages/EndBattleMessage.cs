using Pokerraria.ID;

namespace Pokerraria.Core.Battling.BattlePackets.Messages;

public sealed class WinStatement : BattleMessage
{
    public IBattleProvider Winner;
    public WinStatement() { }
    public WinStatement(IBattleProvider winner) => Winner = winner;
    public override void Write(BinaryWriter w) => w.Write(Winner);
    public override void Read(BinaryReader r) => Winner = r.ReadParticipant();
}
public sealed class ForfeitOrder : BattleMessage;

/// <summary>
///     A player tries to run from a wild Pokémon (see <see cref="Fleeing" />).
/// </summary>
public sealed class FleeOrder : BattleMessage;

public sealed class ForfeitStatement : BattleMessage
{
    public IBattleProvider Forfeiter;
    public ForfeitStatement() { }
    public ForfeitStatement(IBattleProvider forfeiter) => Forfeiter = forfeiter;
    public override void Write(BinaryWriter w) => w.Write(Forfeiter);
    public override void Read(BinaryReader r) => Forfeiter = r.ReadParticipant();
}

/// <summary>
///     A wild Pokémon left its battle with a move: it teleported away, or was driven off (see <see cref="Fleeing.WildLeavesBy" />).
/// </summary>
public sealed class WildLeftStatement : BattleMessage
{
    public IBattleProvider Wild;
    public MoveID Move;
    public WildLeftStatement() { }
    public WildLeftStatement(IBattleProvider wild, MoveID move) => (Wild, Move) = (wild, move);

    public override void Write(BinaryWriter w)
    {
        w.Write(Wild);
        w.Write((ushort)Move);
    }

    public override void Read(BinaryReader r)
    {
        Wild = r.ReadParticipant();
        Move = (MoveID)r.ReadUInt16();
    }
}

public sealed class TieQuestion : BattleMessage;
public sealed class TieTakeback : BattleMessage;
public sealed class TieStatement : BattleMessage
{
    public enum TieType : byte
    {
        Regular,
        Agreed,
        Forced,
    }
    public IBattleProvider EitherParticipant;
    public TieType Type;
    public TieStatement() { }
    public TieStatement(IBattleProvider eitherParticipant, TieType type)
    {
        EitherParticipant = eitherParticipant;
        Type = type;
    }
    public override void Write(BinaryWriter w)
    {
        w.Write(EitherParticipant);
        w.Write((byte)Type);
    }
    public override void Read(BinaryReader r)
    {
        EitherParticipant = r.ReadParticipant();
        Type = (TieType)r.ReadByte();
    }
}
