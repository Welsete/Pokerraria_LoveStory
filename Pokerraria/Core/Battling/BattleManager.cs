using Showdown.NET.Protocol;
using System.Text;
using System.Text.Json;
using EasyPacketsLib;
using Pokerraria.Content.Commands;
using Pokerraria.Content.NPCs;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Core.Battling.BattlePackets;
using Pokerraria.Core.Battling.BattlePackets.Messages;
using Pokerraria.ID;

namespace Pokerraria.Core.Battling;

/// <summary>
///     Contains information related to the toClients version of a Showdown battle, instanced locally on Singleplayer and server-side on Multiplayer.
///     It is in charge of receiving, managing and synchronizing battle requests and actions made by players in battle.
/// </summary>
public sealed class BattleManager
{
    private static Pokerraria Mod => Pokerraria.Instance;

    public static BattleManager Instance { get; set; }
    private readonly Dictionary<BattleParticipant, BattleInstance> _activeBattles = [];

    public void Reply(BattleMessage m)
    {
        // Even though the server owns NPCs, messages sent to those are received specifically by them
        // This method only takes into account messages sent specifically to the server

        switch (m)
        {
            case FleeOrder:
                TryToFlee(m.Sender);
                break;
            case ForfeitOrder:
                // Send the forfeit message to self (server)
                var forfeit = new ForfeitStatement(forfeiter: m.Sender);
                forfeit.Send();
                break;
            case ForfeitStatement w:
                // Remove from active battle list
                var inst = _activeBattles[w.Forfeiter.ID];
                _activeBattles.Remove(inst.ClientA.ID);
                _activeBattles.Remove(inst.ClientB.ID);

                // Reset client fields
                BattleInstance.Destroy(inst);
                break;
            case WildLeftStatement w:
                // Remove from active battle list
                inst = _activeBattles[w.Wild.ID];
                _activeBattles.Remove(inst.ClientA.ID);
                _activeBattles.Remove(inst.ClientB.ID);
                var from = w.Wild.Foe as TerramonPlayer;

                // Reset client fields
                BattleInstance.Destroy(inst);

                // It goes on its way in the world too, once that has been seen
                if (w.Wild is not PokemonNPC gone || from == null)
                    break;
                void Leave() => gone.LeaveBattle(from.Player.whoAmI, w.Move != MoveID.Teleport);
                if (!BattlePlayback.Defer(inst.Omniscient, Leave))
                    Leave();
                break;
            case WinStatement w:
                // Remove from active battle list
                inst = _activeBattles[w.Winner.ID];
                _activeBattles.Remove(inst.ClientA.ID);
                _activeBattles.Remove(inst.ClientB.ID);
                var beaten = w.Winner.Foe as TerramonPlayer;

                // Reset client fields
                BattleInstance.Destroy(inst);

                // A wild Pokémon that beat the whole team goes away, once that has been seen
                if (w.Winner is not PokemonNPC wild || beaten == null)
                    break;
                void Go() => wild.LeaveVictorious(beaten.Player.whoAmI);
                if (!BattlePlayback.Defer(inst.Omniscient, Go))
                    Go();
                break;
            case SlotChoice:
                // Received when both have chosen
                inst = _activeBattles[m.Sender.ID];

                // Set states
                inst.ClientA.State = inst.ClientB.State = ClientBattleState.PollingTeam;

                // Start the stream
                inst.EnsureStreamStarted();

                // Ask both participants for their team
                var teamQuestion = new TeamQuestion();
                teamQuestion.Send(inst.ClientA.Provider);
                teamQuestion.Send(inst.ClientB.Provider);
                break;
            case TeamAnswer s:

                // Received once for each participant
                inst = _activeBattles[s.Sender.ID];

                // Other clients only know a player's active Pokémon, so show everyone the team (see TerramonPlayer.Witness)
                if (Main.dedServ && s.Sender is TerramonPlayer)
                    Mod.SendPacket(new BattleMessage.BattleMessageRpc(s));
                // Set state
                Console.WriteLine($"Setting state of {s.Sender.BattleName} to SetTeam");
                s.Sender.State = ClientBattleState.SetTeam;

                var shouldStart =
                    inst.ClientA.State == ClientBattleState.SetTeam &&
                    inst.ClientB.State == ClientBattleState.SetTeam;

                // Check if both participants have submitted their team
                if (shouldStart)
                {
                    // If so, start the battle
                    Console.WriteLine("Setting both clients states to Ongoing");
                    inst.StartEffects();

                    // Send start message to self
                    // TODO: Test to make sure this doesn't require some sort of delay later
                    var start = new StartBattleStatement(inst.ClientA.Provider);
                    start.Send();
                }

                inst.SubmitTeam(s.Sender.BattleClient, s.Team);
                break;
            case TieStatement t:
                // Remove from active battles list
                inst = _activeBattles[t.EitherParticipant.ID];
                _activeBattles.Remove(inst.ClientA.ID);
                _activeBattles.Remove(inst.ClientB.ID);

                // Reset client fields
                BattleInstance.Destroy(inst);
                break;
        }
    }
    
    public bool Witness(BattleMessage m)
    {
        // Messages that are meant for a client or server-owned provider pass through here first
        // Return false to intercept the message if it shouldn't be sent to the recipient

        Console.WriteLine($"Server: Witnessing a {m.GetType().Name}");

        switch (m)
        {
            case ResetEverythingStatement:
                BattlePlayback.Clear();
                foreach (var inst0 in _activeBattles.Values)
                    inst0.Stop();
                _activeBattles.Clear();
                break;

            // Messages related to challenging someone to a battle

            case ChallengeQuestion:

                // Refuse if either side is already in a battle or a pending challenge (or isn't set up yet),
                // since the ability for a client to request a battle is otherwise handled clientside
                if (m.Sender?.BattleClient is null || m.Recipient?.BattleClient is null ||
                    _activeBattles.ContainsKey(m.Recipient.ID) || _activeBattles.ContainsKey(m.Sender.ID) ||
                    m.Recipient.Foe != null)
                    // If so, intercept with an error
                    return m.Return<ChallengeError>();

                var inst = BattleInstance.Create(
                    m.Sender.BattleClient,
                    m.Recipient.BattleClient);

                // Add the requester
                // The requestee is only added if they accept
                _activeBattles.Add(m.Sender.ID, inst);

                // Set states
                m.Sender.State = ClientBattleState.Requested;
                break;
            case ChallengeTakeback:

                // Sent by original requester

                // Nothing to take back, or it was accepted already
                if (!_activeBattles.TryGetValue(m.Sender.ID, out inst) || inst.ClientA != m.Sender.BattleClient ||
                    _activeBattles.ContainsKey(inst.ClientB.ID))
                    return false;

                // Remove from active battles list
                _activeBattles.Remove(m.Sender.ID);

                // Reset both participants' fields
                BattleInstance.Destroy(inst);
                break;
            case ChallengeAnswer c:

                // It's possible that when trying to answer a question,
                // that provider's question has already been taken back.
                // In that case, intercept, since they don't need the answer anymore
                // An accepting player then also has to be told it's off
                if (!_activeBattles.TryGetValue(m.Recipient.ID, out inst) || inst.ClientB != m.Sender.BattleClient)
                    return c.Yes ? m.Return<ChallengeError>() : false;

                if (c.Yes) // If the sender accepted
                {
                    // Add the requestee (refused if they somehow got into another battle meanwhile)
                    if (!_activeBattles.TryAdd(m.Sender.ID, inst))
                    {
                        _activeBattles.Remove(m.Recipient.ID);
                        inst.ClientA.Battle = null;
                        inst.ClientA.Foe = null;
                        var error = new ChallengeError
                        {
                            Sender = m.Sender
                        };
                        error.Send(m.Recipient);
                        return false;
                    }

                    // Set states
                    inst.State = BattleState.Picking;
                    m.Sender.State = m.Recipient.State = ClientBattleState.PollingSlot;
                }
                else // If the sender declined
                {
                    // Reset client fields
                    BattleInstance.Destroy(inst);

                    // Remove from active battles list
                    _activeBattles.Remove(m.Recipient.ID);
                }
                break;

            // Messages related to setting up a battle

            case SlotChoice s:
                m.Sender.Pick = s.Slot;
                m.Sender.State = ClientBattleState.SetSlot;
                break;

            // Messages related to intentionally ending a battle

            case TieQuestion:

                // Set tie request flag
                m.Sender.TieRequest = true;

                // Check if the other client also requested a tie
                if (m.Recipient.TieRequest)
                {
                    // If so, intercept, and send the agreed tie message to self (server)
                    var agreedTie = new TieStatement(eitherParticipant: m.Sender, type: TieStatement.TieType.Agreed);
                    agreedTie.Send();
                    return false;
                }
                break;
            case TieTakeback:

                // Unset tie request flag
                m.Sender.TieRequest = false;
                break;

            // Messages related to ending a battle

        }

        return true;
    }
    
    /// <summary>
    ///     Drops every battle and challenge without telling anyone: the world they're in is closing.
    /// </summary>
    internal void Forget()
    {
        foreach (var battle in _activeBattles.Values.Distinct().ToArray())
            battle.Stop();
        _activeBattles.Clear();
    }

    /// <summary>
    ///     Ends the battle or pending challenge a provider is part of, e.g. because the player left the game.
    /// </summary>
    public void ProviderLeft(IBattleProvider provider)
    {
        if (_activeBattles.ContainsKey(provider.ID))
        {
            var forfeit = new ForfeitStatement(forfeiter: provider);
            forfeit.Send();
            return;
        }

        // Challenged but hadn't answered yet: the challenger is told they can't battle them
        var pending = provider.BattleClient == null
            ? null
            : _activeBattles.Values.FirstOrDefault(i => i.ClientB == provider.BattleClient);
        if (pending == null)
            return;

        var challenger = pending.ClientA.Provider;
        _activeBattles.Remove(challenger.ID);
        BattleInstance.Destroy(pending);
        var error = new ChallengeError
        {
            Sender = provider
        };
        error.Send(challenger);
    }

    public void HandleSingleElement(BattleInstance source, BinaryWriter w, ProtocolElement element, int toSide)
    {
        switch (element)
        {
            case CantElement:
            case FailElement:
            case BlockElement:
            case NoTargetElement:
            case MissElement:
            case ImmuneElement:
                Write(BattleActionID.ActionFail);
                break;
            case PrepareElement prep:
                var side = prep.Attacker[1] - '0';
                Write(BattleActionID.PokemonWait);
                {
                    w.Write((byte)side);
                }
                break;
            case MustRechargeElement prep:
                side = prep.Pokemon[1] - '0';
                Write(BattleActionID.PokemonWait);
                {
                    w.Write((byte)side);
                }
                break;
            case MoveElement move:
                var mvD = move.Details;
                Write(BattleActionID.MoveAnimation, mvD.Still, mvD.Miss);
                {
                    w.Write(new SimpleMon(move.Pokemon));
                    var anim = mvD.Animation ?? move.Move;
                    var animID = MoveOf(anim);
                    if (animID == MoveID.None)
                        LogUnknownOnce("move", anim);
                    w.Write((ushort)animID);
                }
                break;
            case DamageElement hp:
                Write(BattleActionID.SetPokemonHP, false); // set indirectly
                {
                    w.Write(new SimpleMon(hp.Pokemon));
                    w.Write(new SimpleHP(hp.HP));
                }
                break;
            case HealElement hp:
                Write(BattleActionID.SetPokemonHP, false);
                {
                    w.Write(new SimpleMon(hp.Pokemon));
                    w.Write(new SimpleHP(hp.HP));
                }
                break;
            case SetHPElement hp:
                Write(BattleActionID.SetPokemonHP, true); // set directly
                {
                    w.Write(new SimpleMon(hp.Pokemon));
                    w.Write(new SimpleHP(hp.HP));
                }
                break;
            case FaintElement hp:
                Write(BattleActionID.SetPokemonHP, true);
                {
                    w.Write(new SimpleMon(hp.Pokemon));
                    w.Write(0u);
                }
                break;
            case SwitchElement sw:
                var pk = new SimpleMon(sw.Pokemon);
                Write(BattleActionID.SwitchPokemon);
                {
                    w.Write(pk);
                }
                Write(BattleActionID.SetPokemonHP, true);
                {
                    w.Write(pk);
                    w.Write(new SimpleHP(sw.HP));
                }
                Write(BattleActionID.SetPokemonStatus);
                {
                    w.Write(pk);
                    w.Write((byte)sw.Status);
                }
                break;
            case DragElement sw:
                pk = new SimpleMon(sw.Pokemon);
                Write(BattleActionID.SwitchPokemon);
                {
                    w.Write(pk);
                }
                Write(BattleActionID.SetPokemonHP, true);
                {
                    w.Write(pk);
                    w.Write(new SimpleHP(sw.HP));
                }
                Write(BattleActionID.SetPokemonStatus);
                {
                    w.Write(pk);
                    w.Write((byte)sw.Status);
                }
                break;
            case DetailsChangeElement dc:
                pk = new SimpleMon(dc.Pokemon);
                Write(BattleActionID.SetPokemonDetails);
                {
                    w.Write(pk);
                    w.Write(new SimpleDetails(dc.Details));
                }
                Write(BattleActionID.SetPokemonHP);
                {
                    w.Write(pk);
                    w.Write(new SimpleHP(dc.HP));
                }
                break;
            case FormeChangeElement dc:
                pk = new SimpleMon(dc.Pokemon);
                Write(BattleActionID.SetPokemonSpecies);
                {
                    w.Write(pk);
                    w.Write(ParseSpecies(dc.Species));
                }
                Write(BattleActionID.SetPokemonHP);
                {
                    w.Write(pk);
                    w.Write(new SimpleHP(dc.HP));
                }
                break;
            case TransformElement tf:
                // Transform and Imposter: the user takes on the target's looks (species and shininess) until it leaves
                ref var transformTarget = ref source.Omniscient.GetMon(new SimpleMon(tf.Species));
                Write(BattleActionID.PokemonTransformDetails, transformTarget.IsShiny);
                {
                    w.Write(new SimpleMon(tf.Pokemon));
                    w.Write(transformTarget.Species);
                }
                break;
            case ReplaceElement dc:
                Write(BattleActionID.SetPokemonDetails);
                {
                    w.Write(new SimpleMon(dc.Pokemon));
                    w.Write(new SimpleDetails(dc.Details));
                }
                break;
            case StatusElement nvs:
                Write(BattleActionID.SetPokemonStatus, false);
                {
                    w.Write(new SimpleMon(nvs.Pokemon));
                    w.Write((byte)nvs.Status);
                }
                break;
            case CureStatusElement nvs:
                Write(BattleActionID.SetPokemonStatus, true);
                {
                    w.Write(new SimpleMon(nvs.Pokemon));
                }
                break;
            case CureTeamElement nvs:
                side = nvs.Pokemon[1] - '0';
                var sideTeamCount = source.Omniscient[side].TeamCount;
                for (int i = 0; i < sideTeamCount; i++)
                {
                    Write(BattleActionID.SetPokemonStatus, true);
                    {
                        w.Write(new SimpleMon(side, i));
                    }
                }
                break;
            case BoostElement bst:
                Write(BattleActionID.SetPokemonBoost, false); // set indirectly
                {
                    w.Write(new SimpleMon(bst.Pokemon));
                    w.Write((byte)bst.Stat);
                    w.Write((sbyte)bst.Amount);
                }
                break;
            case UnboostElement bst:
                Write(BattleActionID.SetPokemonBoost, false);
                {
                    w.Write(new SimpleMon(bst.Pokemon));
                    w.Write((byte)bst.Stat);
                    w.Write((sbyte)-bst.Amount);
                }
                break;
            case SetBoostElement bst:
                Write(BattleActionID.SetPokemonBoost, true); // set directly
                {
                    w.Write(new SimpleMon(bst.Pokemon));
                    w.Write((byte)bst.Stat);
                    w.Write((sbyte)bst.Amount);
                }
                break;
            case SwapBoostElement bst:
                var pair = new SimpleMonPair(bst.Source, bst.Target);
                for (int i = 0; i < bst.Stats.Length; i++)
                {
                    Write(BattleActionID.SetPokemonBoost, true, true); // is swap
                    {
                        w.Write(pair);
                        w.Write((byte)bst.Stats[i]);
                    }
                }
                break;
            case CopyBoostElement bst:
                Write(BattleActionID.SetPokemonBoost, true, false, true); // is copy
                {
                    w.Write(new SimpleMonPair(bst.Source, bst.Target));
                }
                break;
            case InvertBoostElement mbst:
                Write(BattleActionID.AllPokemonBoost);
                {
                    w.Write(new SimpleMon(mbst.Pokemon));
                    w.Write((byte)BoostModifierAction.Invert);
                }
                break;
            case ClearBoostElement mbst:
                Write(BattleActionID.AllPokemonBoost);
                {
                    w.Write(new SimpleMon(mbst.Pokemon));
                    w.Write((byte)BoostModifierAction.ClearAll);
                }
                break;
            case ClearNegativeBoostElement mbst:
                Write(BattleActionID.AllPokemonBoost);
                {
                    w.Write(new SimpleMon(mbst.Pokemon));
                    w.Write((byte)BoostModifierAction.ClearNegative);
                }
                break;
            case ClearPositiveBoostElement mbst:
                Write(BattleActionID.AllPokemonBoost);
                {
                    w.Write(new SimpleMon(mbst.Pokemon));
                    w.Write((byte)BoostModifierAction.ClearPositive);
                }
                break;
            case ClearAllBoostElement:
                Write(BattleActionID.AllPokemonBoost, true);
                break;
            case TurnElement:
                Write(BattleActionID.AdvanceTurn);
                break;
            case WeatherElement wth:
                Write(BattleActionID.SetWeather, wth.Upkeep);
                {
                    w.Write((byte)ParseWeather(wth.Weather));
                }
                break;
            case FieldStartElement fld:
                Write(BattleActionID.SetFieldCondition);
                {
                    w.Write((byte)ParseOrNone<FieldCondition>(fld.Condition));
                }
                break;
            case FieldEndElement:
                Write(BattleActionID.SetFieldCondition);
                {
                    w.Write((byte)0);
                }
                break;
            case SideStartElement sd:
                Write(BattleActionID.SetSideCondition); // the first flag means a swap
                {
                    w.Write((byte)sd.Side.Player);
                    w.Write((byte)ParseOrNone<SideCondition>(sd.Condition));
                }
                break;
            case SideEndElement sd:
                Write(BattleActionID.SetSideCondition, false, true); // is end
                {
                    w.Write((byte)sd.Side.Player);
                    w.Write((byte)ParseOrNone<SideCondition>(sd.Condition));
                }
                break;
            case SwapSideConditionsElement:
                Write(BattleActionID.SetSideCondition, true); // is swap
                break;
            case StartVolatileElement vol:
                Write(BattleActionID.SetPokemonVolatile, true, vol.Tags != null && vol.Tags.Contains("[silent]"), vol.Tags != null && vol.Tags.Contains("[upkeep]")); // is start
                {
                    w.Write(new SimpleMon(vol.Pokemon));
                    w.Write((byte)GetVolatile(vol.Effect));
                }
                break;
            case EndVolatileElement vol:
                Write(BattleActionID.SetPokemonVolatile, false); // is end
                {
                    w.Write(new SimpleMon(vol.Pokemon));
                    w.Write((byte)GetVolatile(vol.Effect));
                }
                break;
            case ItemElement it:
                // my brain is too bad to know what exactly i should do here but ik you can save
                // some writes here
                // What it had before comes back once the battle is over, unless it only shows what it already holds or got
                // its own back
                Write(BattleActionID.PokemonItem, true, BetweenPlayers(source) || SourceOf(it) is not (null or "ability: Frisk" or "move: Recycle" or "ability: Harvest" or "ability: Pickup")); // is reveal
                {
                    w.Write(new SimpleMon(it.Pokemon));
                    w.Write(ParseItem(it.Item));
                }
                break;
            case EndItemElement it:
                // Eaten or used up, it's gone for good. If someone took it (Knock Off, Trick...), it comes back
                Write(BattleActionID.PokemonItem, false, BetweenPlayers(source) || SourceOf(it) is not (null or "stealeat"));
                {
                    w.Write(new SimpleMon(it.Pokemon));
                }
                break;
            case AbilityElement ab:
                // my brain is too bad to know what exactly i should do here but ik you can save
                // some writes here
                Write(BattleActionID.PokemonAbility, true); // is reveal
                {
                    w.Write(new SimpleMon(ab.Pokemon));
                    w.Write((ushort)ParseOrNone<AbilityID>(ab.Ability));
                }
                break;
            case EndAbilityElement ab:
                Write(BattleActionID.PokemonAbility, false);
                {
                    w.Write(new SimpleMon(ab.Pokemon));
                }
                break;
            // Messages with special handling
            case RequestElement req:
                HandleRequest(source, req.Request);
                break;
            case ErrorElement err:
                // Errors arrive in the side update of the side that made the bad choice
                HandleError(source, err, source.SideUpdatePlayer is 1 or 2 ? source.SideUpdatePlayer : LatestInteractor);
                break;
            case WinElement win:
                var winner = source[win.Username[0] - '0'].Provider;
                var dubs = new WinStatement(winner);
                dubs.Send();
                break;
            case TieElement:
                var tie = new TieStatement(eitherParticipant: source.ClientA.Provider, TieStatement.TieType.Regular);
                tie.Send();
                break;
        }

        void Write(BattleActionID id, params bool[] flags)
        {
            BitsByte b = default;
            for (int i = 0; i < flags.Length; i++)
                b[i] = flags[i];
            w.Write((byte)id);
            w.Write(b);
        }
    }
    
    private static readonly HashSet<string> LoggedUnknownNames = [];

    /// <summary>
    ///     Logs an unrecognized protocol name only the first time it shows up.
    /// </summary>
    private static void LogUnknownOnce(string kind, string name)
    {
        lock (LoggedUnknownNames)
        {
            if (!LoggedUnknownNames.Add($"{kind}:{name}"))
                return;
        }
        Mod.Logger.Warn($"Unrecognized {kind} '{name}' from Showdown; ignoring it");
    }

    /// <summary>
    ///     Strips an effect prefix ("move: ", "ability: ", "item: ") and spaces/punctuation from a Showdown effect name.
    /// </summary>
    private static string SanitizeEffect(string rawName)
    {
        if (string.IsNullOrEmpty(rawName))
            return string.Empty;
        var colon = rawName.IndexOf(": ", StringComparison.Ordinal);
        var name = colon >= 0 ? rawName[(colon + 2)..] : rawName;
        return new string(name.Where(char.IsLetterOrDigit).ToArray());
    }

    /// <summary>
    ///     What caused something in a battle, out of its "[from] ..." tag, or null.
    /// </summary>
    internal static string SourceOf(ProtocolElement element)
        => element.Tags?.FirstOrDefault(tag => tag.StartsWith("[from]"))?["[from]".Length..].Trim();

    // In those nobody loses anything
    private static bool BetweenPlayers(BattleInstance source) => source.ClientA?.Provider is TerramonPlayer && source.ClientB?.Provider is TerramonPlayer;

    /// <summary>
    ///     The move Showdown calls by this name or id, whatever it has between its letters: "Double-Edge", "Will-O-Wisp",
    ///     "Roar of Time", "razorleaf"...
    /// </summary>
    internal static MoveID MoveOf(string rawName)
    {
        var name = SanitizeEffect(rawName);
        // Its name was changed in the later games
        if (name.Equals("ViseGrip", StringComparison.OrdinalIgnoreCase))
            return MoveID.ViceGrip;
        return name.Length > 0 && !char.IsDigit(name[0]) && Enum.TryParse(name, true, out MoveID move) ? move : MoveID.None;
    }

    private static T ParseOrNone<T>(string rawName) where T : struct, Enum
    {
        var sanitized = SanitizeEffect(rawName);
        if (sanitized.Length != 0 && Enum.TryParse<T>(sanitized, true, out var value))
            return value;
        LogUnknownOnce(typeof(T).Name, rawName);
        return default;
    }

    private static BattleWeather ParseWeather(string rawName)
    {
        if (string.IsNullOrEmpty(rawName) || rawName is "none")
            return BattleWeather.None;
        // Gen 9 calls Snowscape's weather "Snow"
        if (SanitizeEffect(rawName).Equals("Snow", StringComparison.OrdinalIgnoreCase))
            return BattleWeather.Snowscape;
        return ParseOrNone<BattleWeather>(rawName);
    }

    private static ushort ParseItem(string rawName)
    {
        try
        {
            return ItemID.Search.Pokerraria(SanitizeEffect(rawName));
        }
        catch (Exception)
        {
            LogUnknownOnce("item", rawName);
            return 0;
        }
    }

    private static ushort ParseSpecies(string rawName)
    {
        try
        {
            return NationalDexID.FromSpecies(rawName);
        }
        catch (Exception)
        {
            // Formes like "Castform-Sunny" aren't in the dex list; fall back to the base species
            try
            {
                return NationalDexID.FromSpecies(rawName.Split('-')[0]);
            }
            catch (Exception)
            {
                LogUnknownOnce("species", rawName);
                return 0;
            }
        }
    }

    private static VolatileEffect GetVolatile(string rawName)
    {
        // ooh boy
        var sanitized = SanitizeEffect(rawName);
        if (sanitized.Length == 0)
            return VolatileEffect.None;

        // Perish Song counters and Supreme Overlord's fallen allies carry a number at the end
        if (sanitized.StartsWith("perish", StringComparison.OrdinalIgnoreCase))
            return VolatileEffect.Perish;
        if (sanitized.StartsWith("fallen", StringComparison.OrdinalIgnoreCase))
            return VolatileEffect.Fallen;

        if (Enum.TryParse<VolatileEffect>(sanitized, true, out var vol))
            return vol;
        if (Enum.TryParse<NatureID>(sanitized, out _))
            return VolatileEffect.NatureEffect;

        // Unknown volatiles are only cosmetic on our side, so don't let them end the battle
        LogUnknownOnce("volatile effect", rawName);
        return VolatileEffect.None;
    }
    
    public static void HandleError(BattleInstance source, ErrorElement error, int toSide)
    {
        if (toSide <= 0)
            return;

        var id = BattleErrorParser.Parse(error.Message);
        var client = source[toSide];
        if (client is null)
            return;

        // NPCs have nobody to fix their choice, so retry with the default one
        if (client.Provider is not TerramonPlayer)
        {
            client.CurrentRequest = ShowdownRequest.None;
            BattleAI.OnChoiceError(source, toSide);
            return;
        }

        if (Main.dedServ && client.Provider is TerramonPlayer plr)
        {
            var sendErr = new BattleErrorRpc(error.Type, id);
            Mod.SendPacket(sendErr, plr.Player.whoAmI);
        }
        else
        {
            // Showdown keeps waiting for a choice after rejecting one, so let the player choose again
            client.CurrentRequest = client.LastRequest;
            // do stuff with error type and subtype
        }
    }
    
    public static void HandleRequest(BattleInstance source, string rawRequest)
    {
        using var req = JsonDocument.Parse(rawRequest);

        var root = req.RootElement;

        if (!root.TryGetProperty("side", out var side))
            return;

        var sd = side.GetProperty("id").ToString()[1] - '0';
        var client = source[sd];

        if (root.TryGetProperty("teamPreview", out _))
        {
            source.AskedForOrder(client);
            return;
        }

        var forceSwitch = root.TryGetProperty("forceSwitch", out _);
        var wait = root.TryGetProperty("wait", out _);

        var sr = forceSwitch ? ShowdownRequest.ForcedSwitch : wait ? ShowdownRequest.Wait : ShowdownRequest.Any;

        // Locked into a move (Petal Dance, Outrage, Thrash, Rollout, recharging, a two-turn move...): like the main
        // games, it goes on by itself instead of asking. Showdown then only offers that one move, as move 1
        var locked = sr == ShowdownRequest.Any && IsLockedIntoMove(root) && client.Provider is TerramonPlayer;
        if (locked)
            sr = ShowdownRequest.Wait;

        // Nicknames are party slots plus one (see SimplePackedPokemon.Team), e.g. "p1: 3" is party slot 2
        if (side.TryGetProperty("pokemon", out var pokemon))
        {
            client.SwitchOrder = pokemon.EnumerateArray()
                .Select(p => p.TryGetProperty("ident", out var ident) &&
                             int.TryParse(ident.GetString()?.Split(": ", 2)[^1], out var n) ? n - 1 : -1)
                .ToArray();
        }

        // The PP Showdown has left for the active Pokémon's moves, so PP goes down in battle and stays down after it
        var ppSlot = ReadActivePP(root, side, out var pp);
        if (ppSlot >= 0 && client.Side is { } battleSide && ppSlot < battleSide.Team.Length)
            ApplyPP(battleSide.Team[ppSlot].Data, pp);

        if (!locked && ReadOffered(root) is { } offered)
            client.Offered = offered;

        // Kept on the server too, so server-side code (e.g. skipping a turn) knows what's being asked
        client.CurrentRequest = sr;
        if (sr != ShowdownRequest.Wait)
            client.LastRequest = sr;

        if (locked)
            source.SubmitChoice(sd, BattleChoice.Move, 1);

        if (Main.dedServ && client.Provider.SyncedEntity is Player plr)
        {
            var sendReq = new ShowdownRequestRpc(sr, client.SwitchOrder, client.Offered, ppSlot, pp);
            Mod.SendPacket(sendReq, toClient: plr.whoAmI);
        }
        else
        {
            // Nothing to answer while waiting for the foe
            if (sr != ShowdownRequest.Wait && client.Provider is PokemonNPC or TrainerNPC)
                RespondAutomatically(source, client, root);
        }
    }
    
    /// <summary>
    ///     Whether the active Pokémon can only go on with the move it's locked into: Showdown then offers a single move
    ///     without PP numbers. Struggling comes like that too, but whoever has nothing else left can still be switched or helped.
    /// </summary>
    private static bool IsLockedIntoMove(JsonElement root)
    {
        if (!root.TryGetProperty("active", out var active) || active.ValueKind != JsonValueKind.Array ||
            active.GetArrayLength() == 0 || !active[0].TryGetProperty("moves", out var moves) ||
            moves.ValueKind != JsonValueKind.Array || moves.GetArrayLength() != 1)
            return false;
        var move = moves[0];
        return !move.TryGetProperty("pp", out _) && !move.TryGetProperty("maxpp", out _) &&
               !(move.TryGetProperty("id", out var id) && id.ValueEquals("struggle"));
    }

    /// <summary>
    ///     The moves a request lets the active Pokémon pick from, or null if it doesn't ask for one. The Struggle that comes
    ///     last with everyone (see <see cref="PokemonMoves.PackedString" />) isn't one of them.
    /// </summary>
    private static OfferedMove[] ReadOffered(JsonElement root)
    {
        if (!root.TryGetProperty("active", out var active) || active.ValueKind != JsonValueKind.Array ||
            active.GetArrayLength() == 0 || !active[0].TryGetProperty("moves", out var moves) ||
            moves.ValueKind != JsonValueKind.Array)
            return null;

        static byte Number(JsonElement move, string name)
            => move.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? (byte)Math.Clamp(number, 0, byte.MaxValue) : (byte)0;

        return moves.EnumerateArray()
            .Select(move => new OfferedMove(MoveOf(move.TryGetProperty("id", out var id) ? id.GetString() : null),
                Number(move, "pp"), Number(move, "maxpp"),
                move.TryGetProperty("disabled", out var off) && off.ValueKind is not (JsonValueKind.False or JsonValueKind.Null)))
            .Where(move => move.ID != MoveID.Struggle)
            .ToArray();
    }

    /// <summary>
    ///     Reads the PP left of each move of the active Pokémon from a Showdown request.
    ///     Returns its party slot, or -1 when the request doesn't say (waiting, or moves that don't match its own,
    ///     e.g. after Transform or while locked into a move).
    /// </summary>
    /// <param name="pp">The PP left, by Showdown move id.</param>
    private static int ReadActivePP(JsonElement root, JsonElement side, out Dictionary<string, int> pp)
    {
        pp = null;
        if (!root.TryGetProperty("active", out var active) || active.ValueKind != JsonValueKind.Array ||
            active.GetArrayLength() == 0 || !active[0].TryGetProperty("moves", out var moves) ||
            !side.TryGetProperty("pokemon", out var team) || team.ValueKind != JsonValueKind.Array)
            return -1;

        var slot = -1;
        foreach (var mon in team.EnumerateArray())
        {
            if (!mon.TryGetProperty("active", out var isActive) || isActive.ValueKind != JsonValueKind.True)
                continue;
            if (mon.TryGetProperty("ident", out var ident) &&
                int.TryParse(ident.GetString()?.Split(": ", 2)[^1], out var n))
                slot = n - 1;
            break;
        }

        if (slot < 0)
            return -1;

        pp = [];
        foreach (var move in moves.EnumerateArray())
        {
            if (move.TryGetProperty("id", out var id) && move.TryGetProperty("pp", out var left) &&
                left.TryGetInt32(out var value) && id.GetString() is { } key)
                pp[key] = value;
        }

        return pp.Count == 0 ? -1 : slot;
    }

    /// <summary>
    ///     Sets the PP of the moves of <paramref name="data" /> from <paramref name="pp" /> (by Showdown move id).
    ///     Only when the moves are exactly its own, so Transform's or Mimic's copies (5 PP) are never written back.
    /// </summary>
    public static void ApplyPP(PokemonData data, IReadOnlyDictionary<string, int> pp)
    {
        if (data == null || pp == null || data.Moves.IsDefault)
            return;

        // Every team gets Struggle as an extra move (see PokemonMoves.PackedString), which isn't one of its own
        var knowsStruggle = false;
        for (var i = 0; i < 4; i++)
        {
            var move = data.Moves[i];
            if (move.ID == MoveID.Struggle)
                knowsStruggle = true;
            if (move.ID != MoveID.None && !pp.ContainsKey(ShowdownID(move.ID)))
                return;
        }

        var extra = !knowsStruggle && pp.ContainsKey(ShowdownID(MoveID.Struggle)) ? 1 : 0;
        if (pp.Count - extra != data.Moves.Count)
            return;

        for (var i = 0; i < 4; i++)
        {
            var move = data.Moves[i];
            if (move.ID != MoveID.None)
                data.SetMovePP(i, pp[ShowdownID(move.ID)]);
        }
    }

    /// <summary>
    ///     The id Showdown uses for a move ("ThunderPunch" -> "thunderpunch").
    /// </summary>
    // The name of this one was changed in the later games (see MoveOf)
    public static string ShowdownID(MoveID move) => move == MoveID.ViceGrip ? "visegrip" : move.ToString().ToLowerInvariant();

    /// <summary>
    ///     Lets an NPC answer a request with <see cref="BattleAI"/>, falling back to the default choice if anything goes wrong.
    /// </summary>
    private static void RespondAutomatically(BattleInstance source, BattleClient client, JsonElement root)
    {
        Console.WriteLine($"{client.Provider.BattleName} is responding automatically...");

        var chosen = false;
        try
        {
            chosen = BattleAI.TryChoose(source, client, root);
        }
        catch (Exception ex)
        {
            Mod.Logger.Error($"BattleAI failed for {client.Provider.BattleName}, using the default choice: {ex}");
        }

        if (chosen)
            return;

        if (client.Provider is PokemonNPC npc)
            npc.AutoBattleChoice();
        else if (client.Provider is TrainerNPC trainer)
            trainer.AutoBattleChoice();
    }

    public int LatestInteractor;

    /// <summary>
    ///     Someone tries to run from a wild Pokémon: either the battle ends there, or that was their turn.
    /// </summary>
    private void TryToFlee(IBattleProvider runner)
    {
        if (runner?.BattleClient is not { } client || !_activeBattles.TryGetValue(runner.ID, out var b) || !Fleeing.Allowed(client))
            return;
        // With no turn to lose they just go: something is taking too long (players' requests aren't tracked by the server)
        var waiting = !Main.dedServ && client.CurrentRequest != ShowdownRequest.Any || b.Stream is null || b.Stream.IsDisposed;
        if (waiting || Main.rand.NextFloat() < Fleeing.Chance(client))
        {
            new ForfeitStatement(forfeiter: runner).Send();
            return;
        }

        client.FleeAttempts++;
        client.CurrentRequest = ShowdownRequest.Wait;
        var side = client == b.ClientA ? 1 : 2;
        // It's said first, and then the foe takes its turn (see SkipTurn)
        b.Stream.Write($">eval battle.add('-message', '{BattleInstance.OwnNote}CouldntFlee')");
        BattleLog.ExpectSkippedTurn(b, side);
        b.Stream.Write($">eval battle.sides[{side - 1}].active[0].addVolatile('mustrecharge')");
        b.SubmitChoice(side, BattleChoice.Move, 1);
    }

    /// <summary>
    ///     Uses up a participant's turn without doing anything (e.g. a thrown Poké Ball), so only the foe acts.
    /// </summary>
    public void SkipTurn(BattleClient client)
    {
        if (!_activeBattles.TryGetValue(client.ID, out var b) || b.Stream is null || b.Stream.IsDisposed)
            return;
        // The server doesn't track players' requests (they go straight to the client), so it can't check this there
        if (Main.netMode != NetmodeID.Server && client.CurrentRequest != ShowdownRequest.Any)
            return; // Already chose an action this turn

        var side = client == b.ClientA ? 1 : 2;
        client.CurrentRequest = ShowdownRequest.Wait;

        // Same effect as needing to recharge after Hyper Beam: whatever move is chosen, the turn is skipped
        b.Stream.Write($">eval battle.sides[{side - 1}].active[0].addVolatile('mustrecharge')");
        b.SubmitChoice(side, BattleChoice.Move, 1);
    }

    /// <summary>
    ///     Uses a recovery item from the Bag on one of a participant's Pokémon (by party slot), which uses up their turn.
    ///     Showdown has no Bag, so the heal is applied with >eval and announced with a -heal line so every viewer updates.
    ///     Returns false if the item can't be used right now.
    /// </summary>
    public bool UseItem(BattleClient client, int itemType, int partySlot, string pokemonName)
    {
        if (!_activeBattles.TryGetValue(client.ID, out var b) || b.Stream is null || b.Stream.IsDisposed)
            return false;
        // Multiplayer clients check this themselves, as the server doesn't track their requests
        if (!Main.dedServ && client.CurrentRequest != ShowdownRequest.Any)
            return false;
        if (partySlot is < 0 or > 5 || itemType < ItemID.Count || itemType >= ItemLoader.ItemCount)
            return false;

        var side = client == b.ClientA ? 1 : 2;
        var item = ModContent.GetModItem(itemType);
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        // Nicknames are party slots plus one (see SimplePackedPokemon.Team)
        var find = $"const s = battle.sides[{side - 1}]; const p = s.pokemon.find(m => m.name === '{partySlot + 1}');";
        var effect = item switch
        {
            Content.Items.BasePotionItem potion =>
                $"{find} if (!p || p.fainted || !p.hp || p.hp >= p.maxhp) return false; p.heal({potion.BattleHealAmount}); " +
                $"battle.add('-heal', p, p.getHealth, '[from] item: {item.Name}'); return true;",
            Content.Items.BaseReviveItem revive =>
                $"{find} if (!p || !p.fainted) return false; p.fainted = false; p.faintQueued = false; p.switchFlag = false; " +
                $"p.status = ''; p.hp = Math.max(1, Math.ceil(p.maxhp * {revive.BattleRestorationPercentage.ToString(inv)})); " +
                $"s.pokemonLeft++; battle.add('-heal', p, p.getHealth, '[from] item: {item.Name}'); return true;",
            // To the same move as PokemonData.WornMove. The Struggle that comes last with everyone isn't one
            Content.Items.Ether =>
                $"{find} if (!p || p.fainted || !p.hp) return false; " +
                "const m = p.baseMoveSlots.filter(x => x.id !== 'struggle' && x.pp < x.maxpp)" +
                ".sort((a, b) => a.pp * b.maxpp - b.pp * a.maxpp || (b.maxpp - b.pp) - (a.maxpp - a.pp))[0]; " +
                $"if (!m) return false; const had = m.pp; m.pp = Math.min(m.maxpp, had + {Content.Items.Ether.Amount}); " +
                "battle.add('-activate', p, 'item: Ether', m.move, String(m.pp - had)); return true;",
            _ => null
        };
        if (effect is null)
            return false;

        client.CurrentRequest = ShowdownRequest.Wait;
        LatestInteractor = side;

        // "{player} used {item} on {Pokémon}!"
        var user = client.Provider is TerramonPlayer plr ? plr.Player.name : client.Provider.BattleName;
        const string key = "Mods.Pokerraria.Bag.Used";
        var color = new Color(110, 224, 110);
        if (!Main.dedServ)
        {
            BattleLog.Say(Terraria.Localization.Language.GetTextValue(key, user, item.DisplayName.Value,
                BattleLog.HighlightMon(pokemonName, client.Provider == TerramonPlayer.LocalPlayer)), color);
        }
        else
        {
            for (var viewer = 1; viewer <= 2; viewer++)
            {
                if (b[viewer].Provider is not TerramonPlayer watcher)
                    continue;
                var text = Terraria.Localization.NetworkText.FromKey(key,
                    Terraria.Localization.NetworkText.FromLiteral(user),
                    Terraria.Localization.NetworkText.FromKey(item.DisplayName.Key),
                    Terraria.Localization.NetworkText.FromLiteral(BattleLog.HighlightMon(pokemonName, viewer == side)));
                Terraria.Chat.ChatHelper.SendChatMessageToClient(text, color, watcher.Player.whoAmI);
            }
        }

        // The item takes the turn: same trick as SkipTurn, without the "must recharge" line
        BattleLog.ExpectSkippedTurn(b, side);
        b.Stream.Write($">eval (() => {{ {effect} }})()");
        b.Stream.Write($">eval battle.sides[{side - 1}].active[0].addVolatile('mustrecharge')");
        b.SubmitChoice(side, BattleChoice.Move, 1);
        return true;
    }

    /// <summary>
    ///     The rules of the mod for a player changed (see <see cref="BattleInstance.ApplyRules" />): their battle follows them.
    /// </summary>
    internal void ApplyRules(BattleClient client)
    {
        if (client is { BattleOngoing: true } && _activeBattles.TryGetValue(client.ID, out var b))
            b.ApplyRules(client);
    }

    /// <summary>
    ///     Does something to a battle from the test panel. Only in singleplayer, and while a move is being asked for.
    /// </summary>
    /// <param name="script">What it does, for Showdown: <c>own</c> and <c>foe</c> are the Pokémon that are out.</param>
    /// <returns>Whether it could.</returns>
    internal bool Bend(BattleClient client, string script)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || client is not { BattleOngoing: true, CurrentRequest: ShowdownRequest.Any } ||
            !_activeBattles.TryGetValue(client.ID, out var b) || b.Stream is null || b.Stream.IsDisposed)
            return false;
        var side = client == b.ClientA ? 1 : 2;
        b.Stream.Write($">eval (() => {{ const own = battle.sides[{side - 1}].active[0], foe = battle.sides[{2 - side}].active[0]; if (!own || !foe || own.fainted || foe.fainted) return; {script} }})()");
        // What it says is only read once something else comes after it
        b.Stream.Write(">eval 0");
        return true;
    }

    /// <summary>
    ///     A moment of a player's battle against Brock started, or its keys were pressed (see <see cref="BattleMoments" />).
    /// </summary>
    internal void TakeMoment(BattleClient client, BattleMoments.Moment moment, Content.Cinema.Verdict verdict, byte toll, bool easy)
    {
        if (client == null || !_activeBattles.TryGetValue(client.ID, out var b) || b.Stream is null || b.Stream.IsDisposed)
            return;
        var side = client == b.ClientA ? 1 : 2;
        if (b[3 - side]?.Provider is Brock)
            BattleMoments.Apply(b, side, moment, verdict, toll, easy);
    }

    public void HandleChoice(BattleParticipant participant, BattleChoice choice, int operand)
    {
        var b = _activeBattles[participant];
        var c = participant.Client;

        LatestInteractor = c == b.ClientA ? 1 : 2;

        b.SubmitChoice(LatestInteractor, choice, operand + 1);
    }
    
    /// <param name="refine">Whether these are the exact copies of actions already applied (see <see cref="BattleField.Receive(BinaryReader, bool)" />).</param>
    public void Observe(BattleParticipant battleOwner, MemoryStream buffer, bool onlyToSelf, bool refine = false)
    {
        buffer.Position = 0;
        using var reader = new BinaryReader(buffer, Encoding.UTF8, true);
        var b = _activeBattles[battleOwner];

        b.Omniscient.Receive(reader, refine);
        buffer.Position = 0;

        // In singleplayer and on the server the participants share the omniscient field,
        // so reading the same actions twice would double boosts, turns and the like
        if (!onlyToSelf && b.ClientA.Battle != null && b.ClientA.Battle != b.Omniscient)
        {
            b.ClientA.Battle.Receive(reader, refine);
        }

        reader.Dispose();
    }

    public static IBattleProvider GetProvider(byte whoAmI, BattleProviderType type = BattleProviderType.Player)
    {
        /*
        var asker = Main.myPlayer;
        var askFor = whoAmI;

        Mod.Logger.Error($"Request made for provider by {asker} for {askFor}");
        */

        return type switch
        {
            BattleProviderType.Player => Main.player[whoAmI].Pokerraria(),
            BattleProviderType.PokemonNPC => Main.npc[whoAmI].Pokemon(),
            BattleProviderType.TrainerNPC => Main.npc[whoAmI].ModNPC as TrainerNPC,
            _ => null,
        };
    }
    
    public static IBattleProvider GetProvider(BattleParticipant participant)
        => GetProvider(participant.WhoAmI, participant.Type);

    public static BattleClient GetClient(byte whoAmI, BattleProviderType type = BattleProviderType.Player)
        => GetProvider(whoAmI, type).BattleClient;
    
    public static BattleClient GetClient(BattleParticipant participant)
        => GetClient(participant.WhoAmI, participant.Type);
}
