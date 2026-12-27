using Showdown.NET.Definitions;
using Showdown.NET.Protocol;
using Showdown.NET.Simulator;
using System.Runtime.InteropServices;
using System.Text;
using EasyPacketsLib;
using Pokerraria.Content.NPCs;
using Pokerraria.Core.Battling.BattlePackets;
using Pokerraria.Core.Battling.BattlePackets.Messages;
using Pokerraria.Core.Systems;

namespace Pokerraria.Core.Battling;

public sealed class BattleInstance
{
    public const ConsoleColor BattleAction = ConsoleColor.Yellow;
    public const ConsoleColor BattleFollowup = ConsoleColor.DarkYellow;
    public const ConsoleColor BattleReceive = ConsoleColor.Magenta;
    public const ConsoleColor BattleReceiveFollowup = ConsoleColor.DarkMagenta;
    public const ConsoleColor Meta = ConsoleColor.Cyan;
    public const ConsoleColor MetaProgress = ConsoleColor.DarkCyan;
    public const ConsoleColor MetaFollowup = ConsoleColor.DarkGray;
    public const ConsoleColor ChronoAction = ConsoleColor.Blue;
    public const ConsoleColor FieldAction = ConsoleColor.DarkBlue;
    public const ConsoleColor Faint = ConsoleColor.Red;
    public const ConsoleColor Error = ConsoleColor.DarkRed;
    public const ConsoleColor Win = ConsoleColor.Green;
    public const ConsoleColor NotWin = ConsoleColor.DarkGreen;

    public static BattleInstance Create(BattleClient a, BattleClient b)
    {
        var pa = a.Provider;
        var pb = b.Provider;

        var bf = new BattleField
        {
            A = new BattleSide(pa),
            B = new BattleSide(pb),
        };
        bf.LinkSides();

        a.Battle = b.Battle = bf;
        a.Foe = pb;
        b.Foe = pa;

        return new BattleInstance
        {
            ClientA = a,
            ClientB = b,
            Omniscient = bf,
        };
    }
    public static void Destroy(BattleInstance i)
    {
        i.Stop();

        // Singleplayer: the participants are the local game's own, so they stay in the battle until its last turn
        // has been shown (see BattlePlayback); the battle itself is already over
        var field = i.Omniscient;
        if (BattlePlayback.Defer(field, () =>
            {
                Reset(i.ClientA, field);
                Reset(i.ClientB, field);
            }))
            return;

        i.ClientA.Battle = i.ClientB.Battle = null;
        i.ClientA.Foe = i.ClientB.Foe = null;
        i.ClientA.State = i.ClientB.State = ClientBattleState.None;
    }

    // Unless it already left this battle (or is in another one by now)
    private static void Reset(BattleClient client, BattleField field)
    {
        if (client == null || client.Battle != field)
            return;
        client.Battle = null;
        client.Foe = null;
        client.State = ClientBattleState.None;
    }

    public BattleState State;
    public BattleField Omniscient; // omniscient viewer
    public BattleClient ClientA; // requester
    public BattleClient ClientB; // requestee
    // 1-indices
    public BattleStream Stream; // battle stream

    /// <summary>
    ///     The side (1 or 2) whose side update is being read right now, or 0 outside of one. Errors belong to that side.
    /// </summary>
    public int SideUpdatePlayer;

    /// <summary>
    ///     The weather of the world this battle is fought in, as Showdown calls it, or null (see <see cref="WorldWeather" />).
    /// </summary>
    public string Weather { get; private set; }

    private bool _weatherSet;

    /// <summary>
    ///     Which moments of the fight against a Gym Leader were already taken into account (see <see cref="BattleMoments" />).
    /// </summary>
    internal int MomentsTaken;

    public bool ShouldStart =>
        State == BattleState.Picking &&
        ClientA.Pick != 0 &&
        ClientB.Pick != 0;

    public void SubmitTeam(BattleClient client, SimplePackedPokemon[] packedTeam)
    {
        EnsureStreamStarted();

        var plr = client == ClientA ? 1 : 2;
        var sb = new StringBuilder();
        for (var i = 0; i < packedTeam.Length - 1; i++)
        {
            sb.Append(packedTeam[i]);
            sb.Append(']');
        }
        sb.Append(packedTeam[^1]);

        const string defaultSpec = "123456";
        var spec = client.Pick == 1 ? defaultSpec : $"{client.Pick}{defaultSpec.Replace(client.Pick.ToString(), string.Empty)}";

        // Name is written as its side for simplicity when parsing, similar to how team names are written
        var setPlayer = ProtocolCodec.EncodeSetPlayerCommand(plr, plr.ToString(), sb.ToString());
        client.CachedTeamSpec = ProtocolCodec.EncodePlayerChoiceCommand(plr, "team", spec);

        Console.WriteLine(setPlayer);

        Stream.Write(setPlayer);

        // Showdown starts every Pokémon at full HP, so bring over the HP each one really has
        for (var i = 0; i < packedTeam.Length; i++)
        {
            var hp = packedTeam[i].HP;
            if (hp == SimplePackedPokemon.FullHP)
                continue;

            var mon = $"battle.sides[{plr - 1}].pokemon[{i}]";
            Stream.Write(hp == 0
                ? $">eval {mon}.hp = 0; {mon}.fainted = true; {mon}.status = 'fnt'; battle.sides[{plr - 1}].pokemonLeft--"
                : $">eval {mon}.hp = Math.min({hp}, {mon}.maxhp)");
        }

        // ...and one of a trainer's can have more than others like it
        if (client.Provider is Content.NPCs.Trainers.TrainerNPC trainer)
        {
            var team = trainer.GetBattleTeam();
            for (var i = 0; i < Math.Min(team.Length, packedTeam.Length); i++)
            {
                if (team[i] is { Stout: { } stout } tough)
                    Stream.Write(BattleShell.Command(plr, i, tough.MaxHP, stout));
            }
        }

        // Showdown also starts every move at full PP (with 3 PP Ups), so bring over the PP left and the real max
        for (var i = 0; i < packedTeam.Length; i++)
        {
            var moves = packedTeam[i].Moves;
            var slots = new StringBuilder();
            for (var j = 0; j < 4; j++)
            {
                var move = moves[j];
                if (move.ID == default)
                    continue;
                var max = PokemonData.MaxPPOf(move with { PPUp = (byte)packedTeam[i].PPUpOf(j) });
                if (max <= 0)
                    continue;
                if (slots.Length > 0)
                    slots.Append(',');
                slots.Append($"[\"{move.ID.ToString().ToLowerInvariant()}\",{Math.Min(packedTeam[i].PPOf(j), max)},{max}]");
            }

            if (slots.Length == 0)
                continue;
            var mon = $"battle.sides[{plr - 1}].pokemon[{i}]";
            Stream.Write($">eval for (const [id, pp, max] of [{slots}]) {{ const s = {mon}.baseMoveSlots.find(m => m.id === id); if (s) {{ s.maxpp = max; s.pp = pp; }} }}");
        }

        // The weather around the player who started the battle (or the one who was challenged)
        if (!_weatherSet)
        {
            _weatherSet = true;
            Weather = WorldWeather.Around(((ClientA.Provider as TerramonPlayer) ?? ClientB.Provider as TerramonPlayer)?.Player);
            if (Weather != null)
                Stream.Write(WorldWeather.ShowdownCommand(Weather));
        }

        ApplyRules(client);
        lock (_orders)
        {
            _told |= plr;
            SendOrders();
        }
    }

    // The sides (as bits) that Showdown knows everything about, and those it asked for the order of their team
    private int _told, _asked;
    private readonly object _orders = new();

    /// <summary>
    ///     Showdown asks a side for the order of its team, and starts the battle once it has both. It does it from another
    ///     thread, the moment it knows the second team, and that can be before it was told the HP and the PP of everyone. So
    ///     the answer waits for that: the first ones would come in with the HP they'd have in Showdown, and seem to lose the
    ///     rest of theirs right away.
    /// </summary>
    internal void AskedForOrder(BattleClient client)
    {
        lock (_orders)
        {
            _asked |= client == ClientA ? 1 : 2;
            SendOrders();
        }
    }

    private void SendOrders()
    {
        if (_told != 3 || Stream is null || Stream.IsDisposed)
            return;
        for (var side = 1; side <= 2; side++)
        {
            var client = this[side];
            if ((_asked & side) == 0 || client.CachedTeamSpec is not { } order)
                continue;
            client.CachedTeamSpec = null;
            Console.WriteLine(order);
            Stream.Write(order);
        }
    }

    // Which sides had to be told about a level limit (as bits)
    private int _limited;

    /// <summary>
    ///     Tells Showdown the mod's own rules for a player: the level their Pokémon obey at, and what the test panel bends.
    ///     Called when the battle starts, and again if any of it changes.
    /// </summary>
    internal void ApplyRules(BattleClient client)
    {
        if (Stream is null || Stream.IsDisposed || client?.Provider is not TerramonPlayer owner)
            return;
        var side = client == ClientA ? 1 : 2;
        // A player's Pokémon above the level their badges allow can disobey
        var cap = LevelCap.Of(owner.Player);
        if (LevelCap.HasLimit(cap) || (_limited & side) != 0)
        {
            _limited |= side;
            foreach (var command in LevelCap.ShowdownCommands(side, cap))
                Stream.Write(command);
        }

        foreach (var command in Cheats.ShowdownCommands(side))
            Stream.Write(command);
    }

    public void SubmitChoice(int plr, BattleChoice choice, int operand)
    {
        if (Stream is null || Stream.IsDisposed)
            return;

        string main;
        string secondary = null;
        if ((choice & BattleChoice.Move) != 0)
        {
            main = "move";
            if ((choice & BattleChoice.Mega) != 0)
                secondary = "mega";
            else if ((choice & BattleChoice.ZMove) != 0)
                secondary = "zmove";
            else if ((choice & BattleChoice.Max) != 0)
                secondary = "max";
        }
        else
        {
            main = choice switch
            {
                BattleChoice.Default => "default",
                BattleChoice.Pass => "pass",
                BattleChoice.Switch => "switch",
                _ => throw new Exception()
            };
        }

        var final = choice is BattleChoice.Default ?
            ProtocolCodec.EncodePlayerChoiceCommand(plr, main) : secondary == null ?
            ProtocolCodec.EncodePlayerChoiceCommand(plr, main, operand.ToString()) :
            ProtocolCodec.EncodePlayerChoiceCommand(plr, main, secondary, operand.ToString());

        Console.WriteLine(final);
        Stream.Write(final);
    }

    public void EnsureStreamStarted()
    {
        if (Stream != null)
            return;

        Stream = new BattleStream();
        // Before anything else: the teams come right after, and one that got there first would end the battle
        var start = ProtocolCodec.EncodeStartCommand(FormatID.Gen9CustomGame);
        Console.WriteLine(start);
        Stream.Write(start);
        Task.Run(RunAsync);
    }

    public void StartEffects()
    {
        State = BattleState.Ongoing;

        ClientA.State = ClientB.State = ClientBattleState.Ongoing;

        // Effects
        ClientA.Provider.StartBattleEffects(before: true);
        ClientB.Provider.StartBattleEffects(before: false);
        ClientA.Provider.StartBattleEffects(before: false);
    }

    // Set once the battle was ended on purpose (win, tie, forfeit), so the stream closing isn't treated as a crash
    private volatile bool _stopped;

    /// <summary>
    ///     Whether a move keeps the wild Pokémon of this battle from leaving it. Showdown doesn't tell, as there's nobody it
    ///     could be switched with anyway.
    /// </summary>
    internal bool WildTrapped { get; private set; }

    private void TrackWildTrap(ProtocolElement element)
    {
        bool IsWild(string mon) => this[new SimpleMon(mon).Side]?.Provider is PokemonNPC;

        switch (element)
        {
            case ActivateElement caught when BattleLog.Traps(caught) && IsWild(caught.Pokemon):
                WildTrapped = true;
                break;
            case EndVolatileElement freed when freed.Tags?.Contains("[partiallytrapped]") == true && IsWild(freed.Pokemon):
            // Whoever held it left
            case SwitchElement or DragElement:
                WildTrapped = false;
                break;
        }
    }

    public void Stop()
    {
        _stopped = true;
        if (Main.netMode == NetmodeID.Server)
        {
            ClientA.BattleStopped();
            ClientB.BattleStopped();
        }

        Stream?.Dispose();
    }

    public BattleClient this[int side]
        => side switch
        {
            1 => ClientA,
            2 => ClientB,
            _ => null
        };

    private async Task RunAsync()
    {
        try
        {
            var mgr = BattleManager.Instance;

            // I would love to write directly to a packet on multiplayer
            // But IDK if that's possible with EasyPacketsLib
            // I think that we can probably do some hack for it anyway
            // Or come up with a better solution than EasyPacketsLib but I digress

            var inMainFrame = false;

            MoveElement lastMove = null;

            // Kept per-round
            BinaryWriter pWriter = new(new MemoryStream());
            BinaryWriter sWriter = new(new MemoryStream());

            await foreach (var output in Stream.ReadOutputsAsync())
            {
                var frame = ParseSafely(output);
                if (frame is null || frame.Elements == null) continue;

                if (frame is UpdateFrame)
                {
                    // An update with no side update after it (e.g. from >eval, like a Bag item's heal) still has to be applied
                    if (inMainFrame)
                        Observe(ref pWriter, ref sWriter);

                    SideUpdatePlayer = 0;
                    pWriter?.Dispose();
                    sWriter?.Dispose();

                    pWriter = new(new MemoryStream());
                    sWriter = new(new MemoryStream());

                    inMainFrame = true;
                }
                else if (frame is SideUpdateFrame sideUpdate)
                {
                    SideUpdatePlayer = sideUpdate.Player is { Length: >= 2 } who ? who[1] - '0' : 0;
                    if (inMainFrame)
                    {
                        Observe(ref pWriter, ref sWriter);
                        inMainFrame = false;
                    }
                }

                // Console.WriteLine($"Received message of type {frame.GetType().Name} from simulator");
                foreach (var element in CollectionsMarshal.AsSpan(frame.Elements))
                {
                    Log(element.ToString());

                    if (element is MessageElement { Message: { } own } && own.StartsWith(OwnNote))
                    {
                        BattleLog.Note(pWriter, own[OwnNote.Length..].Trim());
                        continue;
                    }

                    if (element is MessageElement { Message: { } note } && note.StartsWith(StageNote))
                    {
                        var parts = note[StageNote.Length..].Split(';');
                        if (parts.Length == 4 && int.TryParse(parts[3], out var amount))
                            LogStageSafely(pWriter, parts[0], parts[1], parts[2], amount);
                        continue;
                    }

                    TrackWildTrap(element is ISplitElement { Secret: { } hidden } ? hidden : element);
                    // A wild Pokémon may leave right there, whatever was still to come in that turn
                    if (element is MoveElement used)
                        lastMove = used;
                    else if (inMainFrame && element is FailElement failed && lastMove is { } tried && tried.Pokemon == failed.Pokemon &&
                             Fleeing.WildLeavesBy(this, tried) is { } leaves)
                    {
                        Observe(ref pWriter, ref sWriter);
                        leaves.Send();
                        return;
                    }

                    // No side update follows the end of a battle, so apply the final hits (and faints) before it ends
                    if (inMainFrame && element is WinElement or TieElement)
                    {
                        Observe(ref pWriter, ref sWriter);
                        inMainFrame = false;
                    }

                    if (element is ISplitElement split)
                    {
                        var tgt = (split.PlayerID is 1 or 2) ? split.PlayerID : -1;
                        HandleSafely(mgr, sWriter, split.Secret, toSide: -1);
                        HandleSafely(mgr, pWriter, split.Public, toSide: tgt);
                        // The secret half has exact HP numbers, so damage can be shown in HP instead of %
                        LogSafely(pWriter, split.Secret is DamageElement or HealElement or SwitchElement or DragElement
                            ? split.Secret
                            : split.Public);
                        continue;
                    }
                    HandleSafely(mgr, pWriter, element, toSide: -1);
                    // After the element's own actions, so its line comes right after its move or hit in the playback
                    LogSafely(pWriter, element);
                }
            }
        }
        catch (Exception ex) when (_stopped)
        {
            // The battle already ended normally and its stream was closed under us
            Log($"Battle stream closed after the battle ended ({ex.GetType().Name})", ConsoleColor.Yellow);
        }
        catch (Exception ex)
        {
            Log($"Battle encountered an error: {ex.GetType()}: {ex.Message}", ConsoleColor.Red);
            Log(ex.StackTrace ?? "No stack trace.", ConsoleColor.Red);
            var battleEnd = new TieStatement(eitherParticipant: ClientA.Provider, type: TieStatement.TieType.Forced);
            battleEnd.Send();
        }
        finally
        {
            if (Stream != null && !Stream.IsDisposed)
            {
                Log($"Disposing battle stream", ConsoleColor.Yellow);
                Stream.Dispose();
            }
        }
    }

    /// <summary>
    ///     Marks a line of the mod's own among the simulator's, so it's shown in its place in the turn: the name of its text
    ///     comes after it.
    /// </summary>
    internal const string OwnNote = "pokerraria-note;";

    /// <summary>
    ///     Marks a stage change of accuracy or evasion that <see cref="ParseSafely" /> turned into a message line.
    /// </summary>
    private const string StageNote = "terramon-stage;";

    /// <summary>
    ///     Parses a chunk of simulator output without letting a single line we can't read end the battle.
    ///     Showdown.NET only knows the five main stats, so accuracy and evasion changes (Sand Attack, Double Team...)
    ///     are turned into message lines that are read here (see <see cref="LogStageSafely" />).
    /// </summary>
    private static ProtocolFrame ParseSafely(string output)
    {
        var lines = output.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var parts = lines[i].Split('|');
            if (parts.Length >= 5 && parts[1] is "-boost" or "-unboost" or "-setboost" &&
                parts[3] is "accuracy" or "evasion")
                lines[i] = $"|-message|{StageNote}{parts[1]};{parts[2]};{parts[3]};{parts[4]}";
            // Heart Swap doesn't say which stats it swaps, because it's all of them
            else if (parts.Length >= 4 && parts[1] is "-swapboost" && (parts.Length == 4 || parts[4].StartsWith('[')))
                lines[i] = string.Join('|', [..parts[..4], "atk, def, spa, spd, spe", ..parts[4..]]);
            // The weather is read without whoever brought it, so its ability goes in a line of its own
            else if (parts.Length >= 5 && parts[1] is "-weather" && parts[3].StartsWith("[from] ability: ") && parts[4].StartsWith("[of] "))
                lines[i] = $"|-ability|{parts[4]["[of] ".Length..].Trim()}|{parts[3]["[from] ability: ".Length..].Trim()}\n{lines[i]}";
            // Most of the time a move that fails doesn't say what failed, and it isn't read without it
            else if (parts.Length == 3 && parts[1] is "-fail")
                lines[i] += "|move";
        }

        output = string.Join('\n', lines);
        try
        {
            return ProtocolCodec.Parse(output);
        }
        catch (Exception ex)
        {
            Log($"Couldn't parse simulator output ({ex.GetType().Name}: {ex.Message}), skipping the bad lines",
                ConsoleColor.Yellow);
        }

        var header = lines.TakeWhile(l => !l.StartsWith('|')).ToList();
        var kept = new List<string>(header);
        foreach (var line in lines.Skip(header.Count))
        {
            try
            {
                ProtocolCodec.Parse(string.Join('\n', header.Append(line)));
                kept.Add(line);
            }
            catch (Exception)
            {
                Log($"Skipped a line the battle can't read: {line}", ConsoleColor.Yellow);
            }
        }

        return ProtocolCodec.Parse(string.Join('\n', kept));
    }

    /// <summary>
    ///     Handles one protocol element, so that a single element we can't handle doesn't end the whole battle.
    ///     Anything half-written for that element is removed from the buffer so readers don't desync.
    /// </summary>
    private void HandleSafely(BattleManager mgr, BinaryWriter w, ProtocolElement element, int toSide)
    {
        var start = w.BaseStream.Position;
        try
        {
            mgr.HandleSingleElement(this, w, element, toSide);
        }
        catch (Exception ex) when (ex is not ObjectDisposedException)
        {
            Log($"Couldn't handle {element.GetType().Name} ({element}): {ex.GetType().Name}: {ex.Message}", ConsoleColor.Red);
            Pokerraria.Instance.Logger.Error($"Battle element {element} couldn't be handled: {ex}");
            w.Flush();
            w.BaseStream.SetLength(start);
            w.BaseStream.Position = start;
        }
    }

    private void LogSafely(BinaryWriter w, ProtocolElement element)
    {
        var start = w.BaseStream.Position;
        try
        {
            BattleLog.Handle(this, element, w);
        }
        catch (Exception ex) when (ex is not ObjectDisposedException)
        {
            Pokerraria.Instance.Logger.Error($"Battle log failed for {element}: {ex}");
            w.Flush();
            w.BaseStream.SetLength(start);
            w.BaseStream.Position = start;
        }
    }

    private void LogStageSafely(BinaryWriter w, string kind, string showdownMon, string stat, int amount)
    {
        var start = w.BaseStream.Position;
        try
        {
            // The change itself, like those of the other stats (see BattleManager), and then its line
            w.Write((byte)BattleActionID.SetPokemonBoost);
            w.Write(new BitsByte(kind == "-setboost"));
            w.Write(new SimpleMon(showdownMon));
            w.Write((byte)(stat == "accuracy" ? StatStages.Accuracy : StatStages.Evasion));
            w.Write((sbyte)(kind == "-unboost" ? -amount : amount));
            BattleLog.AccuracyStage(this, w, kind, showdownMon, stat, amount);
        }
        catch (Exception ex) when (ex is not ObjectDisposedException)
        {
            Pokerraria.Instance.Logger.Error($"Battle log failed for a stage change: {ex}");
            w.Flush();
            w.BaseStream.SetLength(start);
            w.BaseStream.Position = start;
        }
    }

    /// <summary>
    ///     Reads and handles all <see cref="BattleAction"/>s currently written to the buffers
    ///     Also resets those buffers
    /// </summary>
    public void Observe(ref BinaryWriter p, ref BinaryWriter s)
    {
        var owner = ClientA.Provider;

        if (p.BaseStream.Length != 0)
        {
            p.BaseStream.WriteByte(0); // footer

            if (Main.dedServ) // mp
            {
                Console.WriteLine($"Sent payload with {p.BaseStream.Length} bytes of content.");

                // The server's own view needs the public actions too (statuses, boosts, turns), e.g. for the battle AI
                ObserveSafely(owner.ID, (MemoryStream)p.BaseStream, onlyToSelf: true);

                var payload = new BattlePayloadRpc(owner, (MemoryStream)p.BaseStream);
                Pokerraria.Instance.SendPacket(payload);
            }
            else
            {
                ObserveSafely(owner.ID, (MemoryStream)p.BaseStream, onlyToSelf: false);
            }

            // Fresh buffers, in case more elements arrive before the next update frame
            p.Dispose();
            p = new BinaryWriter(new MemoryStream());
        }

        if (s.BaseStream.Length != 0)
        {
            s.BaseStream.WriteByte(0); // footer
            // Exact copies of what the public half already showed: they only correct the HP numbers
            ObserveSafely(owner.ID, (MemoryStream)s.BaseStream, onlyToSelf: true, refine: true);

            // Clients need the exact HP too, or their own Pokémon end up with the public percentage as HP
            if (Main.dedServ)
                Pokerraria.Instance.SendPacket(new BattlePayloadRpc(owner, (MemoryStream)s.BaseStream, refine: true));
            s.Dispose();
            s = new BinaryWriter(new MemoryStream());
        }
    }

    private static void ObserveSafely(BattleParticipant owner, MemoryStream buffer, bool onlyToSelf,
        bool refine = false)
    {
        try
        {
            BattleManager.Instance.Observe(owner, buffer, onlyToSelf, refine);
        }
        catch (Exception ex) when (ex is not ObjectDisposedException)
        {
            // A bad action only breaks the mirrored view, not the simulation itself
            Pokerraria.Instance.Logger.Error($"Couldn't apply battle actions: {ex}");
        }
    }

    public static void Log(string str, ConsoleColor col = ConsoleColor.Gray)
    {
        lock (str)
        {
            Console.ForegroundColor = col;
            Console.WriteLine(str);
            Console.ResetColor();
        }
    }
}

public enum BattleState : byte
{
    Request,
    Picking,
    Ongoing,
    Ended,
}
