using Showdown.NET.Protocol;
using Pokerraria.Core.Battling.BattlePackets;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Localization;

namespace Pokerraria.Core.Battling;

/// <summary>
///     Writes what happens in a battle (moves used, effectiveness, stat changes...) to the chat.
///     The lines are written into the battle's actions (<see cref="BattleActionID.LogLine" />), so every client shows them
///     at their moment in the turn's playback (see <see cref="BattlePlayback" />), in order with the hits.
/// </summary>
public static class BattleLog
{
    private const string Prefix = "Mods.Pokerraria.Battle.Log.";
    private static readonly Color LogColor = new(200, 200, 215);

    /// <summary>
    ///     The color of messages that are just telling what happens.
    /// </summary>
    public static Color PlainColor => LogColor;

    private static readonly Color TurnColor = new(255, 210, 90);

    /// <summary>
    ///     Everything logged in the local player's latest battle, shown by the battle history window.
    ///     Lock it before reading, since battles run on a background thread.
    /// </summary>
    public static readonly List<(string Text, Color Color)> History = [];

    /// <summary>
    ///     Goes up every time <see cref="History" /> changes, so the window knows when to refresh.
    /// </summary>
    public static int HistoryVersion { get; private set; }

    private static BattleField _historyBattle;
    private static int _turn;

    /// <summary>
    ///     Adds a line to the battle history. A line from a new battle clears the previous one.
    /// </summary>
    public static void Record(string text, Color color, BattleField battle = null)
    {
        battle ??= BattleClient.LocalClient?.Battle;
        lock (History)
        {
            StartHistory(battle);
            History.Add((text, color));
            HistoryVersion++;
        }
    }

    /// <summary>
    ///     Adds the "Turn N" header of a new turn to the battle history.
    /// </summary>
    public static void RecordTurn(BattleField battle)
    {
        lock (History)
        {
            StartHistory(battle);
            _turn++;
            History.Add((Language.GetTextValue("Mods.Pokerraria.GUI.BattleLog.Turn", _turn), TurnColor));
            HistoryVersion++;
        }
    }

    // A line from a new battle clears the previous one's history. Call while holding the History lock
    private static void StartHistory(BattleField battle)
    {
        if (battle == null || battle == _historyBattle)
            return;
        History.Clear();
        _historyBattle = battle;
        _turn = 0;
    }

    /// <summary>
    ///     Shows a message in chat and, while the local player is battling, keeps it in the battle history.
    /// </summary>
    public static void Say(string text, Color? color = null)
    {
        Main.NewText(text, color ?? Color.White);
        if (BattleClient.LocalBattleOngoing)
            Record(text, color ?? Color.White);
    }

    /// <summary>
    ///     Wraps text in a chat color tag, e.g. to highlight a Pokémon's name or a number.
    /// </summary>
    public static string Highlight(object text, string hex) => $"[c/{hex}:{text}]";

    /// <summary>
    ///     Highlights a Pokémon's name: blue for the local player's own, orange for everyone else's.
    /// </summary>
    public static string HighlightMon(string name, bool own) => Highlight(name, own ? AllyHex : FoeHex);

    private const string AllyHex = "7fc8ff";
    private const string FoeHex = "ff9a6a";
    private const string MoveHex = "ffd75e";
    private const string DamageHex = "ff6b6b";
    private const string HealHex = "6ee06e";

    private static readonly Color Good = new(110, 224, 110);
    private static readonly Color Bad = new(255, 120, 110);
    private static readonly Color Notable = new(255, 170, 70);
    private static readonly Color Muted = new(160, 160, 175);
    private static readonly Color StatusColor = new(200, 150, 255);

    // Sides whose next "must recharge" line isn't said, because their turn was used up on purpose (e.g. by a Bag item), and
    // the one that is said instead, if any
    private static readonly Dictionary<(BattleInstance Battle, int Side), string> SkippedTurns = [];

    /// <summary>
    ///     Hides the "must recharge" line of a side whose turn is skipped with the mustrecharge trick this turn.
    /// </summary>
    /// <param name="says">The line said in its place, or null for none.</param>
    public static void ExpectSkippedTurn(BattleInstance source, int side, string says = null)
    {
        lock (SkippedTurns)
            SkippedTurns[(source, side)] = says;
    }

    // Last known HP of every Pokémon, used to tell how much damage a hit did
    private static readonly Dictionary<(BattleInstance, int Side, int Slot), (int HP, int MaxHP)> LastHP = [];

    /// <summary>
    ///     Called for every protocol element of a battle (the secret, exact-HP version of split ones), on the machine
    ///     running it. The lines are written to <paramref name="w" />, the battle's public actions.
    /// </summary>
    public static void Handle(BattleInstance source, ProtocolElement element, BinaryWriter w)
    {
        void Send(string key, Color color, params object[] args) => BattleLog.Send(w, key, color, args);

        switch (element)
        {
            case CantElement { Reason: "recharge" } skipped when ConsumeSkippedTurn(source, new SimpleMon(skipped.Pokemon).Side, out var says):
                if (says != null)
                    Send(says, StatusColor, Mon(source, skipped.Pokemon));
                break;
            case TurnElement:
                // The "Turn N" header is added by each client when the turn starts (see BattlePlayback)
                lock (SkippedTurns)
                {
                    foreach (var key in SkippedTurns.Keys.Where(k => k.Battle == source).ToArray())
                        SkippedTurns.Remove(key);
                }

                break;
            case SwitchElement sw:
                TrackHP(source, sw.Pokemon, sw.HP);
                Send("SwitchedIn", LogColor, Mon(source, sw.Pokemon));
                break;
            case DragElement drag:
                TrackHP(source, drag.Pokemon, drag.HP);
                Send("SwitchedIn", LogColor, Mon(source, drag.Pokemon));
                break;
            case DamageElement damage:
            {
                var lost = TrackHP(source, damage.Pokemon, damage.HP);
                // Damage that isn't from a hit says where it came from first (recoil, poison, Life Orb...)
                if (lost > 0 && DamageSource(damage) is var (from, cause))
                    Send("From." + from, Muted, Mon(source, damage.Pokemon), cause);
                if (lost > 0)
                    Send("Damage", LogColor, Mon(source, damage.Pokemon), Highlight(lost, DamageHex),
                        HPLeft(source, damage.Pokemon));
                break;
            }
            case HealElement heal:
            {
                var gained = -TrackHP(source, heal.Pokemon, heal.HP);
                if (gained > 0 && BattleManager.SourceOf(heal) is { } healer)
                {
                    if (healer.StartsWith("item: "))
                        Send("From.HeldItem", Good, Mon(source, heal.Pokemon), ItemName(healer["item: ".Length..]));
                    else if (AbilityBehind(heal) is { } blessing)
                        Send("Heal.Ability", Good, Mon(source, heal.Pokemon), blessing);
                    else
                        Send("Heal." + EffectKey(healer), Good, Mon(source, heal.Pokemon));
                }

                if (gained > 0)
                    Send("Healed", LogColor, Mon(source, heal.Pokemon), Highlight(gained, HealHex),
                        HPLeft(source, heal.Pokemon));
                break;
            }
            case MoveElement move:
                Send("UsedMove", LogColor, Mon(source, move.Pokemon), Move(move.Move));
                if (StatusMoveEffect(move.Move) is { } effect)
                    Send("MoveEffect", Muted, effect);
                break;
            case SuperEffectiveElement:
                Send("SuperEffective", Notable);
                break;
            case ResistedElement:
                Send("Resisted", Muted);
                break;
            case ImmuneElement immune when AbilityBehind(immune) is { } shield:
                Send("ImmuneBy", Muted, Mon(source, immune.Pokemon), shield);
                break;
            case ImmuneElement immune:
                Send("Immune", Muted, Mon(source, immune.Pokemon));
                break;
            case CritElement:
                Send("Crit", Notable);
                break;
            case HitCountElement hits:
                Send("HitCount", LogColor, $"{hits.Num}");
                break;
            // Survived a blow at 1 HP
            case AbilityElement { Ability: "Sturdy" } sturdy when BattleManager.SourceOf(sturdy) == null:
                Send("Endured", Notable, Mon(source, sturdy.Pokemon));
                break;
            // It has another one now (Trace, Role Play, Worry Seed...)
            case AbilityElement ability when BattleManager.SourceOf(ability) != null:
                Send("NewAbility", Notable, Mon(source, ability.Pokemon), Ability(ability.Ability));
                break;
            case AbilityElement ability when !IsSilent(ability):
                AbilityLine(ability.Pokemon, ability.Ability);
                break;
            case EndAbilityElement gone when BattleManager.SourceOf(gone) == null:
                Send("NoAbility", Bad, Mon(source, gone.Pokemon));
                break;
            case ActivateElement activate when activate.Effect?.ToString() is "move: Endure" or "Endure":
                Send("Endured", Notable, Mon(source, activate.Pokemon));
                break;
            case ActivateElement activate when activate.Effect?.ToString() is "item: Quick Claw":
                Send("MovedFirst", Notable, Mon(source, activate.Pokemon), ItemName("Quick Claw"));
                break;
            case ActivateElement activate when !IsSilent(activate) && EffectKey(activate.Effect) is { } what:
                if (activate.Effect.StartsWith("ability: "))
                    AbilityLine(activate.Pokemon, activate.Effect["ability: ".Length..], activate.Tags);
                else if (TrapMoves.Contains(what))
                    Send("TrappedIn", Bad, Mon(source, activate.Pokemon), Move(Unprefixed(activate.Effect)));
                else
                    Send("Activate." + (Guards.Contains(what) ? "Protect" : what), what is "trapped" ? Bad : Notable,
                        [Mon(source, activate.Pokemon), ..Rest(source, activate.Tags)]);
                break;
            case EndItemElement { Item: "Focus Sash" } sash when BattleManager.SourceOf(sash) == null:
                Send("EnduredSash", Notable, Mon(source, sash.Pokemon));
                break;
            // Someone else took it, or gave it
            case EndItemElement lost when BattleManager.SourceOf(lost) != null && !IsSilent(lost):
                Send("LostItem", Bad, Mon(source, lost.Pokemon), ItemName(lost.Item));
                break;
            case ItemElement got when BattleManager.SourceOf(got) is not (null or "ability: Frisk") && !IsSilent(got):
                Send("GotItem", LogColor, Mon(source, got.Pokemon), ItemName(got.Item));
                break;
            case ItemElement seen when BattleManager.SourceOf(seen) is "ability: Frisk" && Whose(seen) is { } frisker:
                Send("Abilities.Frisk", Notable, Mon(source, frisker), ItemName(seen.Item));
                break;
            case MissElement miss:
                Send("Missed", Muted, Mon(source, miss.Source));
                break;
            case FailElement fail:
                Send(WhyItFailed(fail, out var because), Muted, [Mon(source, fail.Pokemon), ..because]);
                break;
            // Showdown says the change even when there's nowhere left to go
            case BoostElement boost:
                Send(Rose(boost.Amount), boost.Amount == 0 ? Muted : Good, Mon(source, boost.Pokemon),
                    Stat(boost.Stat.ToString()));
                break;
            case UnboostElement unboost:
                Send(Fell(unboost.Amount), unboost.Amount == 0 ? Muted : Bad, Mon(source, unboost.Pokemon),
                    Stat(unboost.Stat.ToString()));
                break;
            // All the way up at once (Belly Drum, Anger Point)
            case SetBoostElement { Amount: >= 6 } most:
                if (AbilityBehind(most) is { } anger)
                    Send("Ability", Notable, Mon(source, most.Pokemon), anger);
                Send("StatMaxed", Good, Mon(source, most.Pokemon), Stat(most.Stat.ToString()));
                break;
            case CopyBoostElement copy:
                Send("StatsCopied", Notable, Mon(source, copy.Source), Mon(source, copy.Target));
                break;
            case SwapBoostElement swap:
                Send("StatsSwapped", Notable, Mon(source, swap.Source), Mon(source, swap.Target));
                break;
            case InvertBoostElement invert when !IsSilent(invert):
                Send("StatsInverted", Notable, Mon(source, invert.Pokemon));
                break;
            case ClearBoostElement clear when !IsSilent(clear):
                Send("StatsCleared", Notable, Mon(source, clear.Pokemon));
                break;
            case ClearAllBoostElement:
                Send("AllStatsCleared", Notable);
                break;
            // The first turn of those that take two
            case PrepareElement prepare when EffectKey(prepare.Move) is { } prepared:
                Send(Language.Exists(Prefix + "Prepare." + prepared) ? "Prepare." + prepared : "Prepare.Any", LogColor,
                    Mon(source, prepare.Attacker));
                break;
            case SingleTurnElement focus when EffectKey(focus.Move) is { } forNow:
                Send("Readies." + forNow, Notable, Mon(source, focus.Pokemon));
                break;
            case SingleMoveElement vow when EffectKey(vow.Move) is { } forNow:
                Send("Readies." + forNow, Notable, Mon(source, vow.Pokemon));
                break;
            case SetHPElement shared:
                TrackHP(source, shared.Pokemon, shared.HP);
                if (!IsSilent(shared) && EffectKey(BattleManager.SourceOf(shared)) is { } sharing)
                    Send("Activate." + sharing, Notable, Mon(source, shared.Pokemon));
                break;
            case NothingElement:
                Send("Nothing", Muted);
                break;
            case UnknownElement { Content: "|-ohko" }:
                Send("OneHitKO", Notable);
                break;
            case UnknownElement { Content: { } raw } when raw.StartsWith("|-fieldactivate|"):
                Send("Activate." + EffectKey(raw.Split('|')[2]), Notable);
                break;
            case StatusElement status:
                if (AbilityBehind(status) is { } touch)
                    Send("Ability", Notable, Mon(source, Whose(status) ?? status.Pokemon), touch);
                Send("Status." + status.Status, StatusVisuals.ColorOf(status.Status.ToString()) ?? StatusColor,
                    Mon(source, status.Pokemon));
                break;
            case TransformElement transform:
            {
                var target = new SimpleMon(transform.Species);
                var species = (ushort)(source.Omniscient[target.Side]?[target.Slot].Species ?? 0);
                if (species != 0)
                    Send("Transformed", Notable, Mon(source, transform.Pokemon),
                        Pokerraria.DatabaseV2.GetLocalizedPokemonNameDirect(species));
                break;
            }
            // What a field, weather or team effect does, in a short line (the move's full description is in the history)
            case FieldStartElement field when EffectKey(field.Condition) is { } fieldKey:
                if (AbilityBehind(field) is { } surge && Whose(field) is { } surging)
                    Send("Ability", Notable, Mon(source, surging), surge);
                Send("Field." + fieldKey, Notable);
                break;
            case FieldEndElement field when EffectKey(field.Condition) is { } fieldKey:
                Send("FieldEnd." + fieldKey, Muted);
                break;
            case WeatherElement { Upkeep: false } weather when EffectKey(weather.Weather) is { } weatherKey:
                // The world's own weather was already there: "It's raining!" instead of "It started to rain!"
                Send((weatherKey.Equals(source.Weather, StringComparison.OrdinalIgnoreCase) ? "WorldWeather." : "Weather.") +
                     weatherKey, Notable);
                break;
            case SideStartElement side when EffectKey(side.Condition) is { } sideKey:
                Send("Side." + sideKey, Notable,
                    LogArg.Mon(side.Side.Player, source[side.Side.Player]?.Provider?.BattleName ?? "?"));
                break;
            case SideEndElement side when !IsSilent(side) && EffectKey(side.Condition) is { } sideKey:
                Send(Hazards.Contains(sideKey) ? "HazardGone" : "SideEnded", Muted,
                    LogArg.Mon(side.Side.Player, source[side.Side.Player]?.Provider?.BattleName ?? "?"),
                    Move(Unprefixed(side.Condition)));
                break;
            case StartVolatileElement { Effect: "typechange", Tags: [var into, ..] } changed:
            {
                var types = into.Split('/');
                Send(types.Length > 1 ? "TypesChanged" : "TypeChanged", Notable,
                    [Mon(source, changed.Pokemon), ..types.Select(type => (object)TypeName(type))]);
                break;
            }
            // "perish3" is what the song itself just said
            case StartVolatileElement { Effect: "perish1" or "perish2" or "perish0" } perish:
                Send(perish.Effect == "perish0" ? "PerishOver" : "Perish", Bad, Mon(source, perish.Pokemon), perish.Effect[^1]);
                break;
            case StartVolatileElement { Effect: "stockpile1" or "stockpile2" or "stockpile3" } stock:
                Send("Volatile.Stockpile", Good, Mon(source, stock.Pokemon), stock.Effect[^1]);
                break;
            // Let go by Wrap, Fire Spin...
            case EndVolatileElement freed when freed.Tags?.Contains("[partiallytrapped]") == true:
                if (!IsSilent(freed))
                    Send("Freed", Good, Mon(source, freed.Pokemon), Move(Unprefixed(freed.Effect)));
                break;
            // What a Pokémon carries for a while: confused, focused, seeded... Those without a line of their own say nothing
            case StartVolatileElement start when !IsSilent(start) && EffectKey(start.Effect?.ToString()) is { } started:
                // Said once, not again at the end of each turn it goes on
                if (start.Tags?.Contains("[upkeep]") == true)
                    break;
                if (AbilityBehind(start) is { } charm)
                    Send("Ability", Notable, Mon(source, Whose(start) ?? start.Pokemon), charm);
                Send("Volatile." + started, started == "FocusEnergy" ? Notable : StatusColor,
                    [Mon(source, start.Pokemon), ..Rest(source, start.Tags)]);
                break;
            case EndVolatileElement end when !IsSilent(end) && EffectKey(end.Effect?.ToString()) is { } ended:
                Send("VolatileEnd." + ended, Good, Mon(source, end.Pokemon));
                break;
            case CureStatusElement cure when !IsSilent(cure):
                Send("CuredOf." + cure.Status, Good, Mon(source, cure.Pokemon));
                break;
            case CantElement cant:
                Send("Cant." + EffectKey(cant.Reason), StatusVisuals.ColorOf(cant.Reason) ?? StatusColor,
                    Mon(source, cant.Pokemon), Move(cant.Move ?? string.Empty));
                break;
        }

        // Some abilities say what they do, the others just that they did it
        void AbilityLine(string mon, string ability, string[] tags = null)
        {
            var key = "Abilities." + EffectKey(ability);
            // Everyone carries Struggle hidden behind their moves (see PokemonMoves), and that isn't something to be warned of
            if (Language.Exists(Prefix + key) && tags?.Contains("Struggle") != true)
                Send(key, Notable, [Mon(source, mon), ..Rest(source, tags)]);
            else
                Send("Ability", Notable, Mon(source, mon), Ability(ability));
        }
    }

    // They all block a move the same way
    private static readonly HashSet<string> Guards = ["Protect", "Detect", "WideGuard", "QuickGuard", "MatBlock", "CraftyShield"];

    // They hold on to it for some turns, hurting it at the end of each one
    private static readonly HashSet<string> TrapMoves =
        ["Bind", "Wrap", "FireSpin", "Clamp", "Whirlpool", "SandTomb", "MagmaStorm", "Infestation"];

    /// <summary>
    ///     Whether that is someone being caught in a way that doesn't let it leave (Mean Look, Wrap, Fire Spin...).
    /// </summary>
    internal static bool Traps(ActivateElement activate)
        => activate.Effect is "trapped" || EffectKey(activate.Effect) is { } move && TrapMoves.Contains(move);

    // Left around a team by the other one, which doesn't end by itself
    private static readonly HashSet<string> Hazards = ["Spikes", "ToxicSpikes", "StealthRock", "StickyWeb"];

    private static string Rose(int stages) => stages switch { 0 => "StatAtTop", 1 => "StatRose", _ => "StatRoseSharply" };

    private static string Fell(int stages) => stages switch { 0 => "StatAtBottom", 1 => "StatFell", _ => "StatFellHarshly" };

    /// <summary>
    ///     What a move that failed says, and what comes in that line after the Pokémon it's about.
    /// </summary>
    private static string WhyItFailed(FailElement fail, out object[] because)
    {
        because = [];
        var ability = AbilityBehind(fail) ?? (fail.Action?.StartsWith("[from] ability: ") == true
            ? Ability(fail.Action["[from] ability: ".Length..])
            : null);
        switch (fail.Action)
        {
            case "slp" when BattleManager.SourceOf(fail) == "Uproar":
                return "Fail.Uproar";
            // It already has that status, or all of its HP
            case "slp" or "par" or "psn" or "tox" or "brn" or "frz" or "heal":
                return "Fail." + fail.Action;
            case "unboost" when ability != null:
                if (fail.Tags is not [{ } stat, ..] || stat.StartsWith('['))
                {
                    because = [ability];
                    return "Fail.StatsKept";
                }

                because = [ability, Stat(stat switch { "Attack" => "Atk", "Defense" => "Def", "evasion" => "Evasion", _ => "Accuracy" })];
                return "Fail.StatKept";
            // Rest, for someone who can't sleep
            case { } action when action.StartsWith('[') && ability != null:
                because = [ability];
                return "Fail.Awake";
            default:
                return "Failed";
        }
    }

    // What else a line tells: a move, a number, someone
    private static IEnumerable<object> Rest(BattleInstance source, string[] tags)
    {
        foreach (var tag in tags ?? [])
        {
            if (tag.StartsWith("[of]"))
                yield return Mon(source, tag["[of]".Length..].Trim());
            else if (!tag.StartsWith('['))
                yield return int.TryParse(tag, out _) ? tag : Move(tag);
        }
    }

    /// <summary>
    ///     Logs a line of the mod's own (see <see cref="BattleInstance.OwnNote" />).
    /// </summary>
    internal static void Note(BinaryWriter w, string key) => Send(w, key, Bad);

    /// <summary>
    ///     Logs an accuracy or evasion change, which Showdown.NET can't parse as a normal boost.
    /// </summary>
    public static void AccuracyStage(BattleInstance source, BinaryWriter w, string kind, string showdownMon,
        string stat, int amount)
    {
        if (kind == "-setboost")
            return;
        stat = stat == "accuracy" ? "Accuracy" : "Evasion";
        if (kind == "-boost")
            Send(w, Rose(amount), amount == 0 ? Muted : Good, Mon(source, showdownMon), Stat(stat));
        else
            Send(w, Fell(amount), amount == 0 ? Muted : Bad, Mon(source, showdownMon), Stat(stat));
    }

    /// <summary>
    ///     Where damage that isn't from a hit came from, as a <c>Log.From.*</c> key, and the move, ability or item that did
    ///     it, if that line names it. Null for a hit.
    /// </summary>
    private static (string From, object Cause)? DamageSource(DamageElement damage)
    {
        if (BattleManager.SourceOf(damage) is not { } from)
            return null;
        if (damage.Tags.Contains("[partiallytrapped]"))
            return ("Trap", Move(Unprefixed(from)));
        if (AbilityBehind(damage) is { } ability)
            return ("Ability", ability);
        if (from is not "item: Life Orb" && from.StartsWith("item: "))
            return ("Ability", ItemName(from["item: ".Length..]));
        return (from switch
        {
            "Recoil" or "recoil" or "Struggle" or "move: Struggle" => "Recoil",
            "psn" or "tox" => "Poison",
            "brn" => "Burn",
            "confusion" => "Confusion",
            "item: Life Orb" => "LifeOrb",
            "highjumpkick" or "jumpkick" or "axekick" or "supercellslam" => "Crash",
            _ => EffectKey(from) is { } key && Language.Exists(Prefix + "From." + key) ? key : "Other"
        }, null);
    }

    // "move: Grassy Terrain" → "GrassyTerrain"; "RainDance" stays. Lines without a translation are skipped by Send
    private static string Unprefixed(string effect) => effect[(effect.IndexOf(':') + 1)..].Trim();

    private static string EffectKey(string condition)
    {
        if (string.IsNullOrEmpty(condition))
            return null;
        var name = condition.Contains(':') ? condition[(condition.IndexOf(':') + 1)..] : condition;
        name = new string(name.Where(char.IsLetterOrDigit).ToArray());
        return name.Length == 0 ? null : name;
    }

    private static bool ConsumeSkippedTurn(BattleInstance source, int side, out string says)
    {
        lock (SkippedTurns)
            return SkippedTurns.Remove((source, side), out says);
    }

    /// <summary>
    ///     Remembers a Pokémon's new HP and returns how much it went down by (negative if it went up).
    /// </summary>
    private static int TrackHP(BattleInstance source, string showdownMon, string showdownHP)
    {
        if (string.IsNullOrEmpty(showdownHP))
            return 0;

        var id = new SimpleMon(showdownMon);
        var key = (source, id.Side, id.Slot);
        var parts = showdownHP.Split(' ')[0].Split('/');
        if (!int.TryParse(parts[0], out var hp))
            return 0;
        var maxHP = parts.Length > 1 && int.TryParse(parts[1], out var max) ? max : 0;

        // Forget other battles, so the table doesn't grow forever
        if (LastHP.Keys.Any(k => k.Item1 != source))
            foreach (var old in LastHP.Keys.Where(k => k.Item1 != source).ToArray())
                LastHP.Remove(old);

        var change = LastHP.TryGetValue(key, out var last) ? last.HP - hp : 0;
        LastHP[key] = (hp, maxHP == 0 ? last.MaxHP : maxHP);
        return change;
    }

    private static string HPLeft(BattleInstance source, string showdownMon)
    {
        var id = new SimpleMon(showdownMon);
        return LastHP.TryGetValue((source, id.Side, id.Slot), out var hp) && hp.MaxHP > 0
            ? $"{hp.HP}/{hp.MaxHP}"
            : "?";
    }

    /// <summary>
    ///     A Pokémon's name in a log line, colored depending on who reads it.
    /// </summary>
    private readonly record struct MonName(int Side, string Name);

    private static MonName Mon(BattleInstance source, string showdownMon)
    {
        var id = new SimpleMon(showdownMon);
        return new MonName(id.Side, source.Omniscient[id.Side]?[id.Slot].PokeMessage ?? showdownMon);
    }

    // A move's name, translated by each client in its own language
    private static LogArg Move(string showdownMove)
    {
        var key = BattleManager.MoveOf(showdownMove) is var move and not MoveID.None
            ? $"Mods.Pokerraria.Moves.{move}.DisplayName"
            : null;
        return key != null && Language.Exists(key)
            ? LogArg.Key(key, MoveHex)
            : LogArg.Literal(showdownMove, MoveHex);
    }

    private static LogArg TypeName(string showdownType)
    {
        var key = "Mods.Pokerraria.Types." + showdownType;
        return Language.Exists(key) ? LogArg.Key(key, MoveHex) : LogArg.Literal(showdownType, MoveHex);
    }

    // Ability names stay in English, like move names
    private static LogArg Ability(string showdownAbility) => LogArg.Literal(showdownAbility, MoveHex);

    /// <summary>
    ///     The ability that did it, from its "[from] ability: ..." tag, if it was one.
    /// </summary>
    private static LogArg? AbilityBehind(ProtocolElement element)
        => BattleManager.SourceOf(element) is { } from && from.StartsWith("ability: ")
            ? Ability(from["ability: ".Length..])
            : null;

    // Whoever did it, from its "[of] ..." tag
    private static string Whose(ProtocolElement element)
        => element.Tags?.FirstOrDefault(tag => tag.StartsWith("[of]"))?["[of]".Length..].Trim();

    private static bool IsSilent(ProtocolElement element) => element.Tags?.Contains("[silent]") == true;

    // A held item's name, translated by each client in its own language
    private static LogArg ItemName(string showdownItem)
    {
        var key = $"Mods.Pokerraria.Items.{new string(showdownItem.Where(char.IsLetterOrDigit).ToArray())}.DisplayName";
        return Language.Exists(key) ? LogArg.Key(key, MoveHex) : LogArg.Literal(showdownItem, MoveHex);
    }

    /// <summary>
    ///     What a status move does, so players know why nothing got hit. Null for moves that deal damage.
    /// </summary>
    private static object StatusMoveEffect(string showdownMove)
    {
        var move = BattleManager.MoveOf(showdownMove);
        if (move == MoveID.None || Pokerraria.DatabaseV2.GetMove(move) is not { Category: MoveCategory.Status })
            return null;
        var key = $"Mods.Pokerraria.Moves.{move}.FlavorText";
        return Language.Exists(key) ? LogArg.Key(key) : null;
    }

    private static LogArg Stat(string stat)
    {
        var key = Prefix + "Stats." + stat;
        return Language.Exists(key) ? LogArg.Key(key) : LogArg.Literal(stat);
    }

    /// <summary>
    ///     Writes a battle line to the battle's actions. Lines without a translation aren't worth logging (e.g. an
    ///     unknown reason a move failed).
    /// </summary>
    private static void Send(BinaryWriter w, string key, Color color, params object[] args)
    {
        key = Prefix + key;
        if (w == null || !Language.Exists(key))
            return;

        var line = new BattleLogLine(key, color, args.Select(a => a switch
        {
            LogArg arg => arg,
            MonName mon => LogArg.Mon(mon.Side, mon.Name),
            _ => LogArg.Literal(a?.ToString() ?? string.Empty)
        }).ToArray());

        // Written whole, so a line that fails halfway never leaves half an action behind
        using var buffer = new MemoryStream();
        using (var lineWriter = new BinaryWriter(buffer, System.Text.Encoding.UTF8, true))
        {
            lineWriter.Write((byte)BattleActionID.LogLine);
            lineWriter.Write((byte)0);
            line.Write(lineWriter);
        }

        w.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}

/// <summary>
///     A value in a battle line: plain text, a translation key (so each player reads it in their own language) or a
///     Pokémon's name (highlighted blue for the reader's own Pokémon, orange for the others).
/// </summary>
public readonly record struct LogArg(byte Kind, string Text, string Hex, byte Side)
{
    public const byte LiteralKind = 0;
    public const byte KeyKind = 1;
    public const byte MonKind = 2;

    public static LogArg Literal(string text, string hex = null) => new(LiteralKind, text, hex, 0);
    public static LogArg Key(string key, string hex = null) => new(KeyKind, key, hex, 0);
    public static LogArg Mon(int side, string name) => new(MonKind, name, null, (byte)side);

    /// <summary>
    ///     The text of this value for someone reading from <paramref name="viewerSide" /> (0 if just watching).
    /// </summary>
    public string Format(int viewerSide)
    {
        var text = Kind == KeyKind ? Language.GetTextValue(Text) : Text ?? string.Empty;
        if (Kind == MonKind)
            return BattleLog.HighlightMon(text, Side == viewerSide);
        return string.IsNullOrEmpty(Hex) ? text : BattleLog.Highlight(text, Hex);
    }
}

/// <summary>
///     A battle line as it travels with the battle's actions: its translation key, color and values.
/// </summary>
public sealed class BattleLogLine(string key, Color color, LogArg[] args)
{
    public string Key { get; } = key;
    public Color Color { get; } = color;
    public LogArg[] Args { get; } = args;

    public void Write(BinaryWriter w)
    {
        w.Write(Key ?? string.Empty);
        w.Write(Color.PackedValue);
        var count = Math.Min(Args?.Length ?? 0, byte.MaxValue);
        w.Write((byte)count);
        for (var i = 0; i < count; i++)
        {
            var arg = Args![i];
            w.Write(arg.Kind);
            w.Write(arg.Text ?? string.Empty);
            w.Write(arg.Hex ?? string.Empty);
            w.Write(arg.Side);
        }
    }

    public static BattleLogLine Read(BinaryReader r)
    {
        var key = r.ReadString();
        var color = new Color { PackedValue = r.ReadUInt32() };
        var count = r.ReadByte();
        var args = new LogArg[count];
        for (var i = 0; i < count; i++)
        {
            var kind = r.ReadByte();
            var text = r.ReadString();
            var hex = r.ReadString();
            var side = r.ReadByte();
            args[i] = new LogArg(kind, text, hex.Length == 0 ? null : hex, side);
        }

        return new BattleLogLine(key, color, args);
    }

    /// <summary>
    ///     The line in the local language, for someone reading from <paramref name="viewerSide" /> (0 if just watching).
    /// </summary>
    public string Format(int viewerSide)
        => Language.GetTextValue(Key, Args.Select(a => (object)a.Format(viewerSide)).ToArray());
}
