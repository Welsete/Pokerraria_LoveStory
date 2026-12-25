using EasyPacketsLib;
using Pokerraria.Content.Cinema;
using Pokerraria.Content.Configs;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Core.Battling.BattlePackets;
using Pokerraria.ID;
using Terraria.Localization;

namespace Pokerraria.Core.Battling;

/// <summary>
///     The fight against Brock is told in scenes: Onix breaks the gate to come in and goes after the player's Pokémon from
///     below; later on it makes it rain rocks, and at last both charge at each other. Here is when each one comes for the
///     local player, and what pressing the keys in time is worth in the battle. Whoever runs the battle applies it (see
///     <see cref="Apply" />), so it's the same for everyone who watches.
/// </summary>
public static class BattleMoments
{
    /// <summary>
    ///     In the order they come. <see cref="Victory" /> changes nothing in the battle.
    /// </summary>
    public enum Moment : byte { Entrance, Rain, Clash, Victory }

    // Onix's armor of rock: no blow takes it past these parts of its HP until the moment that comes then is over
    private const float RainAt = 0.6f, ClashAt = 0.3f;

    // What failing costs, in parts of the HP of whoever is hit: Onix from below, each rock that gets through and the big
    // one, and losing the clash. It can be the last of it. Playing on easy costs half, and never that
    private const float DiveToll = 0.35f, RockToll = 0.08f, HugeToll = 0.3f, ClashToll = 0.5f, EasyPart = 0.5f;

    // Ticks that the battle has to answer to what was done in a moment, and the ones it takes to say it all
    private const uint LongestWait = 120, LastWords = 8;

    private static BattleField _field;
    private static BattleField _told; // The battle that already has moments: turning them off doesn't leave it halfway
    private static Moment _next;
    private static uint _waitUntil;

    /// <summary>
    ///     Whether this is the local player's battle against Brock, with its scenes on.
    /// </summary>
    public static bool Follows(BattleField field)
        => !Main.dedServ && field != null && (GymScenes.On || _told == field) && BattleClient.LocalClient is { Foe: Brock } client && client.Battle == field;

    /// <summary>
    ///     Whether this Pokémon being sent out is the one that comes through the gate.
    /// </summary>
    public static bool Announces(BattleField field, int sideIndex, PokemonData mon)
        => mon?.ID == NationalDexID.Onix && Follows(field) && field.LocalSideIndex == 3 - sideIndex && field[sideIndex].ActivePokemon.Data is { } now && now != mon;

    /// <summary>
    ///     What comes now, if anything does. Asked before each turn starts, before Onix comes out, and at the end.
    /// </summary>
    internal static Moment? Due(BattleField field, Moment asked)
    {
        if (!Follows(field))
            return null;
        if (_field != field)
            (_field, _next) = (field, Moment.Entrance);
        switch (asked)
        {
            case Moment.Entrance:
                return _next == Moment.Entrance ? Moment.Entrance : null;
            case Moment.Victory:
                return Moment.Victory;
        }

        // Before a turn: once its armor stopped a blow
        if (_next is not (Moment.Rain or Moment.Clash) || field[3 - field.LocalSideIndex]?.ActivePokemon.Data is not { ID: NationalDexID.Onix } onix ||
            field[field.LocalSideIndex]?.ActivePokemon.Data is not { } own || BattlePlayback.ShownHP(own) == 0)
            return null;
        float left = BattlePlayback.ShownHP(onix), most = Math.Max((ushort)1, BattlePlayback.ShownMaxHP(onix));
        // It stops at whole points of HP. Online it comes as a percentage, which may have been rounded up on its way here
        return left > 0f && left <= MathF.Ceiling(most * (_next == Moment.Rain ? RainAt : ClashAt)) + most * 0.01f ? _next : null;
    }

    /// <summary>
    ///     Shows a moment. <see cref="Holding" /> tells when the battle can go on.
    /// </summary>
    /// <param name="covered">Runs once nothing of the battle is seen.</param>
    internal static void Begin(BattleField field, Moment moment, Action covered)
    {
        var again = Main.LocalPlayer.GetModPlayer<GymPlayer>().HasWonHere(nameof(Brock));
        _next = moment + 1;
        _waitUntil = 0;
        if (moment == Moment.Entrance)
        {
            _told = field;
            Tell(moment, Verdict.Waiting, 0);
        }

        var seed = Main.rand.Next(1000);
        GymScenes.Play(show => moment switch
        {
            Moment.Entrance => show.Awakening(!again),
            Moment.Rain => show.Rain(seed),
            Moment.Clash => show.Clash(),
            _ => show.Victory(!again)
        }, covered, verdict => Over(field, moment, verdict));
    }

    /// <summary>
    ///     Whether the moment is still on, or the battle hasn't answered to it yet.
    /// </summary>
    internal static bool Holding => GymScenes.Playing || Main.GameUpdateCount < _waitUntil;

    /// <summary>
    ///     The battle started telling what the moment did to it.
    /// </summary>
    internal static void Answered() => _waitUntil = Math.Min(_waitUntil, Main.GameUpdateCount + LastWords);

    private static void Over(BattleField field, Moment moment, Verdict verdict)
    {
        if (moment == Moment.Victory || verdict == Verdict.Waiting || !Follows(field))
            return;
        var name = BattleLog.HighlightMon(TerramonPlayer.LocalPlayer.GetActivePokemon()?.DisplayName, true);
        var color = verdict == Verdict.Miss ? new Color(255, 150, 130) : new Color(255, 215, 94);
        // Waits first, so what the battle answers is put right after this
        _waitUntil = Main.GameUpdateCount + LongestWait;
        BattlePlayback.QueueLine(field, Language.GetTextValue($"Mods.Pokerraria.BrockGym.Moments.{moment}.{verdict}", name), color, null, true);
        var toll = GymScenes.Toll;
        if (moment == Moment.Rain && (toll & (GymShow.HugeRock - 1)) is var rocks and > 0)
            BattlePlayback.QueueLine(field, Language.GetTextValue($"Mods.Pokerraria.BrockGym.Moments.Rain.{(rocks == 1 ? "Rock" : "Rocks")}", name, rocks), new Color(255, 150, 130), null, true);
        if (moment == Moment.Entrance && verdict == Verdict.Good)
            _waitUntil = Main.GameUpdateCount + LastWords; // Nothing to answer
        Tell(moment, verdict, toll);
    }

    private static void Tell(Moment moment, Verdict verdict, byte toll)
    {
        var easy = ClientConfig.Instance.GymKeys != GymKeyDemand.Normal;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            Pokerraria.Instance.SendPacket(new BattleMomentRpc(moment, verdict, toll, easy));
        else
            BattleManager.Instance.TakeMoment(BattleClient.LocalClient, moment, verdict, toll, easy);
    }

    /// <summary>
    ///     What a moment does in Showdown's battle, on the machine that runs it.
    /// </summary>
    /// <param name="side">The side (1 or 2) of the player.</param>
    /// <param name="verdict">How the keys went, or <see cref="Verdict.Waiting" /> when it only starts.</param>
    /// <param name="toll">What got through (see <see cref="GymShow.Toll" />).</param>
    /// <param name="easy">Whether failing costs less.</param>
    internal static void Apply(BattleInstance battle, int side, Moment moment, Verdict verdict, byte toll, bool easy)
    {
        // Once each, whatever a client says
        var mark = 1 << ((int)moment * 2 + (verdict == Verdict.Waiting ? 0 : 1));
        if (moment == Moment.Victory || (battle.MomentsTaken & mark) != 0)
            return;
        battle.MomentsTaken |= mark;
        var both = $"const own = battle.sides[{side - 1}].active[0], foe = battle.sides[{2 - side}].active[0]; if (!own || !foe || own.fainted || foe.fainted) return; ";
        if (verdict == Verdict.Waiting)
        {
            // From now on its armor holds. It only does for the turn when a blow gets to it: if whatever had to come then
            // didn't, the next one goes through, so nobody is ever stuck here
            battle.Stream.Write($">eval (() => {{ {both}if (battle.armor) return; const armor = battle.armor = {{ part: {Number(RainAt)}, held: 0 }}, hurt = foe.damage.bind(foe); " +
                                "foe.damage = (damage, source, effect) => { const left = foe.hp - Math.ceil(foe.maxhp * armor.part); " +
                                "if (armor.part > 0 && damage > left) { if (left <= 0 && armor.held !== battle.turn) armor.part = 0; else { armor.held = battle.turn; damage = left; } } " +
                                "return damage > 0 ? hurt(damage, source, effect) : 0; }; })()");
            return;
        }

        var missed = verdict == Verdict.Miss;
        var lost = moment switch
        {
            Moment.Entrance => missed ? DiveToll : 0f,
            Moment.Rain => RockToll * Math.Min(toll & (GymShow.HugeRock - 1), 5) + ((toll & GymShow.HugeRock) != 0 ? HugeToll : 0f),
            _ => missed ? ClashToll : 0f
        };
        if (easy)
            lost *= EasyPart;

        // What it does to Onix
        const string crack = "if (foe.boosts.def > -6) { foe.boosts.def--; battle.add('-unboost', foe, 'def', '1'); } ";
        var effect = (moment, verdict) switch
        {
            (Moment.Entrance, Verdict.Perfect) => "lose(foe, 0.15, true); " + crack,
            (Moment.Rain, Verdict.Perfect) => "lose(foe, 0.14, true); " + crack,
            (Moment.Rain, Verdict.Good) => "lose(foe, 0.08, true); ",
            (Moment.Clash, Verdict.Perfect or Verdict.Good) => "lose(foe, 0.2, true); foe.addVolatile('mustrecharge'); ",
            _ => string.Empty
        };
        if (moment == Moment.Clash && !missed)
            BattleLog.ExpectSkippedTurn(battle, 3 - side, "Cant.dazed");
        // The armor gives in little by little
        var armor = moment switch { Moment.Rain => $"if (battle.armor) battle.armor.part = Math.min(battle.armor.part, {Number(ClashAt)}); ", Moment.Clash => "if (battle.armor) battle.armor.part = 0; ", _ => string.Empty };
        // Being caught from below also costs the turn
        var stunned = moment == Moment.Entrance && missed && !easy;
        if (stunned)
            BattleLog.ExpectSkippedTurn(battle, side, "Cant.dazed");
        battle.Stream.Write($">eval (() => {{ {both}{armor}{Lose}{(lost > 0f ? $"lose(own, {Number(lost)}, {(easy ? "true" : "false")}); " : string.Empty)}{effect}{After(stunned)}}})()");
        // What it says is only read once something else comes after it
        battle.Stream.Write(">eval 0");
    }

    private static string Number(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    // Takes a part of someone's HP. The last of it only while a move is being asked for, which is when somebody else can
    // be sent out instead
    private const string Lose = "const lose = (mon, part, spare) => { spare = spare || battle.requestState !== 'move' || (battle.testing && battle.testing.guard && mon === own); " +
                                "const lost = Math.min(Math.max(1, Math.floor(mon.maxhp * part)), spare ? mon.hp - 1 : mon.hp); if (lost <= 0) return; " +
                                "mon.hp -= lost; battle.add('-damage', mon, mon.getHealth); if (!mon.hp) mon.faint(); }; ";

    // If that was the last of it, whoever comes next is asked for, and then a new turn starts. If it's only stunned, the
    // turn that was being asked for is lost
    private static string After(bool stunned)
        => "if (battle.faintQueue.length) { battle.faintMessages(); if (!battle.ended) { battle.checkFainted(); battle.midTurn = true; battle.makeRequest('switch'); } }" +
           (stunned ? " else if (battle.requestState === 'move') { own.addVolatile('mustrecharge'); battle.makeRequest('move'); }" : string.Empty);
}

/// <summary>
///     Sent from a client to the server: a moment of its battle against Brock started, or how its keys went.
/// </summary>
public struct BattleMomentRpc : IEasyPacket
{
    private byte _moment;
    private byte _verdict;
    private byte _toll;
    private bool _easy;

    internal BattleMomentRpc(BattleMoments.Moment moment, Verdict verdict, byte toll, bool easy) => (_moment, _verdict, _toll, _easy) = ((byte)moment, (byte)verdict, toll, easy);

    public readonly void Serialise(BinaryWriter writer)
    {
        writer.Write(_moment);
        writer.Write(_verdict);
        writer.Write(_toll);
        writer.Write(_easy);
    }

    public void Deserialise(BinaryReader reader, in SenderInfo sender)
    {
        _moment = reader.ReadByte();
        _verdict = reader.ReadByte();
        _toll = reader.ReadByte();
        _easy = reader.ReadBoolean();
    }

    public readonly void Receive(in SenderInfo sender, ref bool handled)
    {
        handled = true;
        if (Main.netMode != NetmodeID.Server || _moment > (byte)BattleMoments.Moment.Victory || _verdict > (byte)Verdict.Miss)
            return;
        if (new BattleParticipant(sender.WhoAmI, BattleProviderType.Player).Client is { } client)
            BattleManager.Instance.TakeMoment(client, (BattleMoments.Moment)_moment, (Verdict)_verdict, _toll, _easy);
    }
}
