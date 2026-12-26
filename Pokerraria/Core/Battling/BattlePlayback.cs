using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.Projectiles;
using Pokerraria.ID;

namespace Pokerraria.Core.Battling;

/// <summary>
///     Plays the events of a battle turn one after another, like the main games: a move is used (its animation and the
///     "X used Y!" line), then its hit lands (the HP bar goes down, the Hurt animation and the damage lines), then a
///     short pause before the next move.
///     <para>
///         Showdown sends a whole turn at once and the battle applies it right away (HP, PP, faints), so the battle data is
///         never delayed. Only what players see is: while a turn plays, the HP, status, level and active Pokémon shown in
///         the battle UI and in the world are the ones of the event being played (see <see cref="ShownHP" />), and the
///         chat lines, animations, the end of the battle and the next choice wait for their moment.
///     </para>
///     Visual only: nothing is queued on a server. Every client mirroring a battle plays the same sequence.
/// </summary>
public sealed class BattlePlayback : ModSystem
{
    // How long each kind of moment lasts (ticks, 60 per second), at the normal battle speed. The ones that are only
    // there to be read or to breathe follow the player's battle speed (see Paced); the hits follow the animations
    // From a charging move ("still") to what comes after it
    private const int StillHitDelay = 25;

    // Ticks between a move being seen hitting and its target's HP bar starting to go down
    internal const int HitBeat = 6;

    // Messages are written out letter by letter (this many per tick, see TypedLine), then stay a moment to be read
    public const float LettersPerTick = 1.2f;
    private const int ReadHold = 52;
    private const int LineHold = 66;
    private const int LongestHold = 200;

    // "X used Y!" stays this long once it's written out, before another message takes its place. The move's hit and the
    // HP bar don't wait for it
    private const int IntroHold = 30;

    /// <summary>
    ///     How fast an HP bar goes down or up, in fractions of the bar per tick. The next message waits for it.
    /// </summary>
    public const float HPDrainPerTick = 0.006f;

    // The time a hit's HP bar gets to go down before the next message, and what's left of it for those in a hurry
    private const int HPHold = 20, HPSight = 34;

    // What's seen of a move after its hit, for those in a hurry
    private const int AfterHit = 16;
    private const int FaintHold = 70, FaintSight = 40;
    private const int SwitchHold = 14;

    // Whoever just came in is all the way out of the ball before a move is used
    private const int SwitchSight = PokemonPet.BallFlight + PokemonPet.GrowTime + 8;
    private const int MoveGap = 80;
    private const int EndPause = 50;
    private const int StartDelay = 18;

    // The last message of a turn stays a moment before the menu comes back
    private const int TurnHold = 45;

    /// <summary>
    ///     A pause at the battle speed picked in the player's settings.
    /// </summary>
    private static int Paced(int ticks) => (int)MathF.Ceiling(ticks * ClientConfig.Instance.BattleSpeed switch
    {
        BattleSpeed.Relaxed => 1.6f,
        BattleSpeed.Fast => 0.6f,
        _ => 1f
    });

    // A timeline that never empties (it shouldn't happen) is played out at once after this long, so nobody gets stuck
    private const int MaxBusyTicks = 60 * 30;

    private enum Kind : byte
    {
        Move,
        HP,
        Status,
        Look,
        Active,
        Line,
        Faint,
        Turn,
        Pause,
        End,
        Field,
        Boost,
        Result,
        Scene
    }

    private sealed class Step
    {
        public Kind Kind;
        public int Hold;

        /// <summary>
        ///     How much of a faint's <see cref="Hold" /> is for it to be seen.
        /// </summary>
        public int Sight;

        /// <summary>
        ///     Shown together with the start of a move ("X used Y!"), before its hit.
        /// </summary>
        public bool Intro;

        public BattleSide Side;
        public int SideIndex;
        public PokemonData Mon;

        /// <summary>
        ///     Whether this puts a new message on screen (so the one before it has to have been read).
        /// </summary>
        public bool Says => Kind switch
        {
            Kind.Line => !Intro && !HistoryOnly && Text != null,
            Kind.Faint or Kind.Turn or Kind.Pause => true,
            _ => false
        };

        // Move
        public ushort MoveId;
        public bool Still;
        public bool Miss;

        // HP
        public SimpleHPValue Value;
        public bool Refinable;
        public bool Refined;

        /// <summary>
        ///     Another hit of a multi-hit move (Double Kick, Icicle Spear...): the move's animation plays again before
        ///     this HP goes down. Set when the hit count comes in (see <see cref="QueueLine" />).
        /// </summary>
        public Step Rehit;
        public bool Replayed;

        // Status
        public NonVolatileStatus Status;

        // Look (Transform)
        public int Slot;
        public ushort Into;
        public bool IntoShiny;

        // Line and Faint
        /// <summary>
        ///     Which message it is: the end of its key, like "SuperEffective" or "From.Poison".
        /// </summary>
        public string Name;
        public string Text;
        public Color Color;
        public bool Print;
        public bool HistoryOnly;

        /// <summary>
        ///     Shown once its hit has landed (see <see cref="Append" />).
        /// </summary>
        public bool AfterHit;
        public List<(string Text, Color Color)> Extra;

        /// <summary>
        ///     The Pokémon whose new level and EXP can be seen from this message on (see <see cref="HoldExp" />).
        /// </summary>
        public PokemonData[] ReleaseExp;

        // End
        public Action Action;

        // Field (weather and terrain) and Boost (stat stages)
        public BattleWeather Weather;
        public FieldCondition Terrain;
        public uint SideA, SideB;
        public uint Boost;

        // Result
        public BattleStage.Outcome Outcome;

        // Scene: a place where one of the moments of the fight against Brock may come (see BattleMoments)
        public BattleMoments.Moment Moment;
        public bool Started;
    }

    /// <summary>
    ///     An HP value as Showdown sent it: exact ("23/40") or, in the public half of the battle, a percentage ("57/100").
    /// </summary>
    private readonly record struct SimpleHPValue(ushort HP, ushort MaxHP)
    {
        /// <param name="max">The max HP being shown for that Pokémon.</param>
        public ushort For(ushort max)
        {
            // No max HP means it fainted
            if (HP == 0 || MaxHP == 0)
                return 0;
            if (MaxHP == max)
                return Math.Min(HP, max);
            var scaled = (int)Math.Round(HP * max / (double)MaxHP);
            return (ushort)Math.Clamp(scaled, 1, max);
        }
    }

    private sealed class Timeline(BattleField field)
    {
        public readonly BattleField Field = field;
        public readonly LinkedList<Step> Steps = [];
        public int Wait;

        /// <summary>
        ///     How much of <see cref="Wait" /> is for something being seen, not read: a click doesn't cut it (see
        ///     <see cref="HurryLocal" />).
        /// </summary>
        public int Showing;

        /// <summary>
        ///     When the last move's hit lands, in ticks after the move started (0 = it already did).
        /// </summary>
        public int PendingHit;

        /// <summary>
        ///     Ticks "X used Y!" still has to stay before another message replaces it.
        /// </summary>
        public int IntroLeft;

        public int SinceMove = MoveGap, SinceSwitch = SwitchSight;
        public int BusyTicks;
        public string LastText;
        public Color LastColor;

        /// <summary>
        ///     The move whose hits are being shown.
        /// </summary>
        public Step LastMove;

        /// <summary>
        ///     Ticks this timeline is kept after it empties, so what it holds isn't dropped between a value being held
        ///     and its step being queued (singleplayer battles are read on another thread).
        /// </summary>
        public int Grace;

        public readonly Dictionary<PokemonData, ushort> HP = new(ReferenceEqualityComparer.Instance);
        public readonly Dictionary<PokemonData, NonVolatileStatus> Status = new(ReferenceEqualityComparer.Instance);
        public readonly Dictionary<PokemonData, (byte Level, int Exp, ushort MaxHP)> Exp = new(ReferenceEqualityComparer.Instance);
        public readonly Dictionary<int, PokemonData> Active = [];
        public readonly Dictionary<(int Side, int Slot), (ushort Into, bool Shiny)> Looks = [];
        public readonly Dictionary<PokemonData, uint> Boosts = new(ReferenceEqualityComparer.Instance);
        public BattleWeather? Weather;
        public FieldCondition? Terrain;
        public uint? SideA, SideB;

        public bool Busy => Steps.Count > 0 || Wait > 0 || PendingHit > 0 || IntroLeft > 0;
    }

    private static readonly List<Timeline> Timelines = [];

    // Battles are read on a background thread in singleplayer, and drawn on the main thread
    private static readonly object Sync = new();

    private static bool Enabled => !Main.dedServ;

    private static Timeline Get(BattleField field, bool create)
    {
        if (field == null)
            return null;
        foreach (var timeline in Timelines)
        {
            if (timeline.Field == field)
                return timeline;
        }

        if (!create)
            return null;
        // A short breath after the moves are picked, before the turn starts being shown
        var made = new Timeline(field) { Wait = Paced(StartDelay) };
        Timelines.Add(made);
        return made;
    }

    private static Timeline Touch(BattleField field)
    {
        var timeline = Get(field, true);
        timeline.Grace = 2;
        return timeline;
    }

    private static void Add(BattleField field, Step step)
    {
        if (!Enabled || field == null)
            return;
        lock (Sync)
            Append(Touch(field), step);
    }

    // A Pokémon faints in the battle as soon as its HP hits 0, before the lines and hits that come with that blow
    // (the damage line, recoil, items...). Those go before its faint, so "X fainted!" and its EXP come last, like in
    // the main games. Call while holding Sync
    private static void Append(Timeline timeline, Step step)
    {
        // What a scene did to the battle is seen right after it, before the turn that was already waiting
        if (timeline.Steps.First is { Value: { Kind: Kind.Scene, Started: true } } scene && step.Kind is Kind.Line or Kind.HP or Kind.Boost or Kind.Status or Kind.Faint)
        {
            if (step.Kind != Kind.Line)
                BattleMoments.Answered();
            for (var node = scene.Next; node != null; node = node.Next)
            {
                if (node.Value.Kind is not (Kind.Turn or Kind.Scene))
                    continue;
                timeline.Steps.AddBefore(node, step);
                return;
            }
        }

        if (step.Kind is Kind.Line or Kind.HP or Kind.Status or Kind.Field or Kind.Boost)
        {
            LinkedListNode<Step> firstFaint = null;
            for (var node = timeline.Steps.Last; node != null && node.Value.Kind == Kind.Faint; node = node.Previous)
                firstFaint = node;
            if (firstFaint != null)
            {
                timeline.Steps.AddBefore(firstFaint, step);
                return;
            }
        }

        // Showdown says "super effective", "critical hit" or that it endured the hit before its damage, but the main
        // games show the HP going down first, then what happened: the hit goes before those lines
        if (step.Kind == Kind.HP)
        {
            LinkedListNode<Step> firstAfterHit = null;
            for (var node = timeline.Steps.Last; node is { Value: { Kind: Kind.Line, AfterHit: true } };
                 node = node.Previous)
                firstAfterHit = node;
            if (firstAfterHit != null)
            {
                for (var node = firstAfterHit; node != null; node = node.Next)
                    node.Value.AfterHit = false; // Only before this hit, not a later one (recoil, items...)
                timeline.Steps.AddBefore(firstAfterHit, step);
                return;
            }
        }

        timeline.Steps.AddLast(step);
    }

    #region Queueing (called while the battle is applied)

    /// <summary>
    ///     Called just before a Pokémon's HP changes in the battle: it keeps showing its current HP until the change's
    ///     moment comes.
    /// </summary>
    public static void QueueHP(BattleField field, BattleSide side, PokemonData mon, ushort hp, ushort maxHP)
    {
        if (!Enabled || field == null)
            return;
        lock (Sync)
        {
            var timeline = Touch(field);
            if (mon != null)
                timeline.HP.TryAdd(mon, mon.HP);
            Append(timeline, new Step
            {
                Kind = Kind.HP,
                Side = side,
                Mon = mon,
                Value = new SimpleHPValue(hp, maxHP),
                // The exact HP of a hit comes a moment later in the battle's secret half (see RefineHP). Faints
                // ("0 fnt") have no max HP in either half, so they never take another hit's exact HP
                Refinable = maxHP != 0,
                // A moment for the bar to go down before what comes next
                Hold = HPHold
            });
        }
    }

    /// <summary>
    ///     Called with the exact HP of a hit (the battle's secret half), right after its public percentage, so the
    ///     numbers shown are the real ones.
    /// </summary>
    public static void RefineHP(BattleField field, PokemonData mon, ushort hp, ushort maxHP)
    {
        // Faints carry no number to refine
        if (!Enabled || field == null || mon == null || maxHP == 0)
            return;
        lock (Sync)
        {
            var timeline = Get(field, false);
            if (timeline == null)
                return;

            var pending = false;
            foreach (var step in timeline.Steps)
            {
                if (step.Kind != Kind.HP || step.Mon != mon)
                    continue;
                pending = true;
                if (!step.Refinable || step.Refined)
                    continue;
                step.Value = new SimpleHPValue(hp, maxHP);
                step.Refined = true;
                return;
            }

            // Its moment already played (multiplayer: the exact HP came in a later packet)
            if (!pending && timeline.HP.ContainsKey(mon))
                timeline.HP[mon] = new SimpleHPValue(hp, maxHP).For(MaxHP(timeline, mon));
        }
    }

    /// <summary>
    ///     Called just before a Pokémon's status changes in the battle: it keeps showing its current status until then.
    /// </summary>
    /// <summary>
    ///     Called just before the weather or terrain changes in the battle: the arena keeps its current look until the
    ///     change is shown (see <see cref="QueueField" />).
    /// </summary>
    public static void HoldField(BattleField field)
    {
        if (!Enabled || field == null)
            return;
        lock (Sync)
        {
            var timeline = Touch(field);
            timeline.Weather ??= field.Weather;
            timeline.Terrain ??= field.Condition;
            timeline.SideA ??= field.A?.Conditions ?? 0;
            timeline.SideB ??= field.B?.Conditions ?? 0;
        }
    }

    /// <summary>
    ///     Shows the battle's current weather and terrain when their moment comes.
    /// </summary>
    public static void QueueField(BattleField field)
    {
        if (field == null)
            return;
        Add(field, new Step
        {
            Kind = Kind.Field, Weather = field.Weather, Terrain = field.Condition, SideA = field.A?.Conditions ?? 0,
            SideB = field.B?.Conditions ?? 0
        });
    }

    /// <summary>
    ///     Called just before a Pokémon's stat stages change: the arrows next to its name change when it's shown.
    /// </summary>
    public static void HoldBoosts(BattleField field, PokemonData mon)
    {
        if (!Enabled || field == null || mon == null)
            return;
        lock (Sync)
            Touch(field).Boosts.TryAdd(mon, mon.StatStages.Packed);
    }

    public static void QueueBoosts(BattleField field, PokemonData mon)
    {
        if (mon == null)
            return;
        Add(field, new Step { Kind = Kind.Boost, Mon = mon, Boost = mon.StatStages.Packed });
    }

    /// <summary>
    ///     The weather and terrain the arena shows for a battle (see <see cref="ShownHP" />).
    /// </summary>
    public static (BattleWeather Weather, FieldCondition Terrain) ShownField(BattleField field)
    {
        if (field == null)
            return (BattleWeather.None, FieldCondition.None);
        if (Enabled && Timelines.Count > 0)
        {
            lock (Sync)
            {
                foreach (var timeline in Timelines)
                {
                    if (timeline.Field == field)
                        return (timeline.Weather ?? field.Weather, timeline.Terrain ?? field.Condition);
                }
            }
        }

        return (field.Weather, field.Condition);
    }

    /// <summary>
    ///     The side conditions (Tailwind, Reflect...) the arena shows for side <paramref name="side" /> of a battle, as
    ///     <see cref="BattleSide.Conditions" /> bits (see <see cref="ShownHP" />).
    /// </summary>
    public static uint ShownSide(BattleField field, BattleSide side)
    {
        if (field == null || side == null)
            return 0;
        if (Enabled && Timelines.Count > 0)
        {
            lock (Sync)
            {
                foreach (var timeline in Timelines)
                {
                    if (timeline.Field == field)
                        return (side == field.A ? timeline.SideA : timeline.SideB) ?? side.Conditions;
                }
            }
        }

        return side.Conditions;
    }

    /// <summary>
    ///     The stat stages to show for a Pokémon (see <see cref="ShownHP" />).
    /// </summary>
    public static StatStages ShownBoosts(PokemonData mon)
    {
        if (mon == null)
            return default;
        if (Enabled && Timelines.Count > 0)
        {
            lock (Sync)
            {
                foreach (var timeline in Timelines)
                {
                    if (timeline.Boosts.TryGetValue(mon, out var packed))
                        return new StatStages { Packed = packed };
                }
            }
        }

        return mon.StatStages;
    }

    public static void HoldStatus(BattleField field, PokemonData mon)
    {
        if (!Enabled || field == null || mon == null)
            return;
        lock (Sync)
            Touch(field).Status.TryAdd(mon, mon.Status);
    }

    /// <summary>
    ///     Shows a Pokémon's new status (see <see cref="HoldStatus" />) when its moment comes.
    /// </summary>
    public static void QueueStatus(BattleField field, PokemonData mon, NonVolatileStatus status)
    {
        if (mon == null)
            return;
        Add(field, new Step { Kind = Kind.Status, Mon = mon, Status = status });
    }

    /// <summary>
    ///     Called just before a Pokémon's Transform looks change in the battle (Transform, switching out, fainting):
    ///     it keeps its current looks until the change is shown.
    /// </summary>
    public static void HoldLook(BattleField field, int sideIndex, int slot, ushort into, bool shiny)
    {
        if (!Enabled || field == null)
            return;
        lock (Sync)
            Touch(field).Looks.TryAdd((sideIndex, slot), (into, shiny));
    }

    /// <summary>
    ///     Shows a Pokémon's new Transform looks (see <see cref="HoldLook" />) when their moment comes.
    /// </summary>
    public static void QueueLook(BattleField field, int sideIndex, int slot, ushort into, bool shiny)
        => Add(field, new Step { Kind = Kind.Look, SideIndex = sideIndex, Slot = slot, Into = into, IntoShiny = shiny });

    /// <summary>
    ///     A move being used: its animation and the user's attack animation. Its hit comes a moment later.
    /// </summary>
    public static void QueueMove(BattleField field, BattleSide userSide, ushort moveId, bool still, bool miss)
        => Add(field, new Step { Kind = Kind.Move, Side = userSide, MoveId = moveId, Still = still, Miss = miss });

    /// <summary>
    ///     Called just before a Pokémon is sent out: the side keeps showing its current Pokémon until then.
    /// </summary>
    public static void QueueSwitch(BattleField field, int sideIndex, PokemonData current, PokemonData switchedIn)
    {
        if (!Enabled || field == null)
            return;
        lock (Sync)
        {
            var timeline = Touch(field);
            timeline.Active.TryAdd(sideIndex, current);
            if (BattleMoments.Announces(field, sideIndex, switchedIn))
                timeline.Steps.AddLast(new Step { Kind = Kind.Scene, Moment = BattleMoments.Moment.Entrance, SideIndex = sideIndex, Mon = switchedIn });
            timeline.Steps.AddLast(new Step
            {
                Kind = Kind.Active,
                SideIndex = sideIndex,
                Mon = switchedIn,
                Hold = SwitchHold
            });
        }
    }

    /// <summary>
    ///     A battle message. Only the players in the battle see it in chat; everyone else watching just gets the pause.
    /// </summary>
    public static void QueueLine(BattleField field, string text, Color color, string key, bool print)
    {
        var name = key?[(key.LastIndexOf('.') + 1)..];
        var intro = name is "UsedMove" or "MoveEffect";
        // How much HP went down or up is already shown by the HP bar: it's only kept in the battle history (L), with
        // a short moment for the bar to move
        // A status move's full description is long: it's kept in the history, and a short line says what it did
        var historyOnly = name is "Damage" or "Healed" or "MoveEffect";
        if (name == "HitCount")
            MarkRehits(field);
        Add(field, new Step
        {
            Kind = Kind.Line,
            Name = key?.Contains(".From.") == true ? "From." + name : name,
            Text = text,
            Color = color,
            Print = print,
            Intro = intro,
            HistoryOnly = historyOnly,
            AfterHit = name is "Crit" or "SuperEffective" or "Resisted" or "Endured" or "EnduredSash",
            // "X used Y!" plays at the same time as its move: the hit and the HP bar follow the animation, and only the
            // next message waits for it to be read (see Advance)
            Hold = historyOnly ? 0 : intro ? TypingTicks(text) + Paced(IntroHold) : HoldFor(text)
        });
    }

    /// <summary>
    ///     A multi-hit move ended: its hits on the target after the first one each get the move's animation again.
    /// </summary>
    private static void MarkRehits(BattleField field)
    {
        if (!Enabled || field == null)
            return;
        lock (Sync)
        {
            var timeline = Get(field, false);
            if (timeline == null)
                return;
            var hits = new List<Step>();
            Step move = null;
            for (var node = timeline.Steps.Last; node != null; node = node.Previous)
            {
                if (node.Value.Kind == Kind.Move)
                {
                    move = node.Value;
                    break;
                }

                if (node.Value.Kind == Kind.HP)
                    hits.Add(node.Value);
            }

            // The move may already be on screen; then the rest of its hits just go down as before
            if (move == null || move.Miss)
                return;
            var target = move.Side?.Opposite;
            hits.Reverse();
            var first = true;
            foreach (var hit in hits)
            {
                if (hit.Side != target)
                    continue;
                if (!first)
                    hit.Rehit = move;
                first = false;
            }
        }
    }

    /// <summary>
    ///     Keeps showing the level and EXP of these Pokémon until the message about the EXP they got is shown.
    /// </summary>
    public static void HoldExp(BattleField field, PokemonData[] party)
    {
        if (!Enabled || field == null || party == null)
            return;
        lock (Sync)
        {
            var timeline = Touch(field);
            foreach (var mon in party)
            {
                if (mon == null)
                    continue;
                timeline.Exp.TryAdd(mon, (mon.Level, mon.TotalEXP, mon.MaxHP));
                // A level up changes its HP too
                timeline.HP.TryAdd(mon, mon.HP);
            }
        }
    }

    // Call while holding Sync
    private static void ReleaseExp(Timeline timeline, PokemonData[] party)
    {
        foreach (var mon in party ?? [])
        {
            if (mon == null || !timeline.Exp.Remove(mon, out var held))
                continue;
            // A level up gives it as much HP as its max HP went up
            if (mon.MaxHP > held.MaxHP && timeline.HP.TryGetValue(mon, out var hp) && hp > 0)
                timeline.HP[mon] = (ushort)(hp + mon.MaxHP - held.MaxHP);
        }
    }

    // The max HP being shown for a Pokémon. Call while holding Sync
    private static ushort MaxHP(Timeline timeline, PokemonData mon)
        => timeline.Exp.TryGetValue(mon, out var held) ? held.MaxHP : mon.MaxHP;

    /// <summary>
    ///     A Pokémon fainting: its message, then the EXP the local player's Pokémon got for it.
    /// </summary>
    public static void QueueFaint(BattleField field, PokemonData mon, string text, bool print,
        List<(string Text, Color Color)> yields, PokemonData[] expHolders)
    {
        // A trainer takes it back to its ball
        var recall = field?.A?.Provider is TrainerNPC || field?.B?.Provider is TrainerNPC ? TrainerNPC.RecallTicks + 14 : 0;
        Add(field, new Step
        {
            Kind = Kind.Faint,
            Mon = mon,
            Text = text,
            Color = new Color(255, 120, 110),
            Print = print,
            Extra = yields,
            ReleaseExp = expHolders,
            Hold = Math.Max(Paced(FaintHold), recall),
            Sight = Math.Max(FaintSight, recall)
        });
    }

    /// <summary>
    ///     The battle is decided. Its banner comes along with the messages that tell it.
    /// </summary>
    public static void QueueResult(BattleField field, BattleStage.Outcome outcome)
    {
        if (outcome == BattleStage.Outcome.Won && BattleMoments.Follows(field))
            Add(field, new Step { Kind = Kind.Scene, Moment = BattleMoments.Moment.Victory });
        Add(field, new Step { Kind = Kind.Result, Outcome = outcome });
    }

    /// <summary>
    ///     A new turn starts (written in the battle history).
    /// </summary>
    public static void QueueTurn(BattleField field, bool print)
    {
        if (BattleMoments.Follows(field))
            Add(field, new Step { Kind = Kind.Scene, Moment = BattleMoments.Moment.Rain });
        Add(field, new Step { Kind = Kind.Turn, Print = print, Hold = Paced(TurnHold) });
    }

    /// <summary>
    ///     Runs <paramref name="action" /> once everything already queued for this battle has been shown (e.g. the end
    ///     of the battle after its final hit). Returns false if nothing is playing, so the caller runs it right away.
    /// </summary>
    public static bool Defer(BattleField field, Action action)
    {
        if (!Enabled || field == null || action == null)
            return false;
        lock (Sync)
        {
            var timeline = Get(field, false);
            if (timeline is not { Busy: true })
                return false;
            // A last moment to read the final message before the battle closes (only once)
            if (timeline.Steps.Last?.Value.Kind != Kind.End)
                timeline.Steps.AddLast(new Step { Kind = Kind.Pause, Hold = Paced(EndPause) });
            timeline.Steps.AddLast(new Step { Kind = Kind.End, Action = action });
            return true;
        }
    }

    #endregion

    #region What is shown

    /// <summary>
    ///     Whether a battle still has events to show. The local player can't choose anything until it's done.
    /// </summary>
    public static bool IsBusy(BattleField field)
    {
        if (!Enabled || field == null)
            return false;
        lock (Sync)
            return Get(field, false) is { Busy: true };
    }

    /// <summary>
    ///     Whether the local player's battle still has events to show.
    /// </summary>
    public static bool LocalBusy => IsBusy(BattleClient.LocalClient?.Battle);

    /// <summary>
    ///     The latest message shown in the local player's battle while it plays, with its color and the color tags in it.
    /// </summary>
    public static (string Text, Color Color) LocalLine
    {
        get
        {
            var battle = BattleClient.LocalClient?.Battle;
            lock (Sync)
                return Get(battle, false) is { } timeline ? (timeline.LastText, timeline.LastColor) : (null, Color.White);
        }
    }

    /// <summary>
    ///     The HP to show for a Pokémon: the HP of the event being played if its battle is playing one, else its HP.
    /// </summary>
    public static ushort ShownHP(PokemonData mon)
    {
        if (mon == null)
            return 0;
        if (Enabled && Timelines.Count > 0)
        {
            lock (Sync)
            {
                foreach (var timeline in Timelines)
                {
                    if (timeline.HP.TryGetValue(mon, out var hp))
                        return Math.Min(hp, mon.MaxHP);
                }
            }
        }

        return mon.HP;
    }

    /// <summary>
    ///     The status condition to show for a Pokémon (see <see cref="ShownHP" />).
    /// </summary>
    public static NonVolatileStatus ShownStatus(PokemonData mon)
    {
        if (mon == null)
            return NonVolatileStatus.None;
        if (Enabled && Timelines.Count > 0)
        {
            lock (Sync)
            {
                foreach (var timeline in Timelines)
                {
                    if (timeline.Status.TryGetValue(mon, out var status))
                        return status;
                }
            }
        }

        return mon.Status;
    }

    /// <summary>
    ///     The level and total EXP to show for a Pokémon (see <see cref="ShownHP" />).
    /// </summary>
    public static (byte Level, int Exp) ShownExp(PokemonData mon)
    {
        if (mon == null)
            return (0, 0);
        if (Enabled && Timelines.Count > 0)
        {
            lock (Sync)
            {
                foreach (var timeline in Timelines)
                {
                    if (timeline.Exp.TryGetValue(mon, out var held))
                        return (held.Level, held.Exp);
                }
            }
        }

        return (mon.Level, mon.TotalEXP);
    }

    /// <summary>
    ///     The max HP to show for a Pokémon (see <see cref="ShownHP" />): a level up changes it.
    /// </summary>
    public static ushort ShownMaxHP(PokemonData mon)
    {
        if (mon == null)
            return 0;
        if (Enabled && Timelines.Count > 0)
        {
            lock (Sync)
            {
                foreach (var timeline in Timelines)
                {
                    if (timeline.Exp.TryGetValue(mon, out var held))
                        return held.MaxHP;
                }
            }
        }

        return mon.MaxHP;
    }

    /// <summary>
    ///     Whether a side of a playing battle still shows another Pokémon than its active one (it was switched out in
    ///     the battle, but the switch hasn't been shown yet). <paramref name="shown" /> is that Pokémon.
    /// </summary>
    public static bool TryGetShownActive(BattleField field, int sideIndex, out PokemonData shown)
    {
        shown = null;
        if (!Enabled || field == null)
            return false;
        lock (Sync)
            return Get(field, false)?.Active.TryGetValue(sideIndex, out shown) == true && shown != null;
    }

    /// <summary>
    ///     The Transform looks a Pokémon of a playing battle still shows (see <see cref="HoldLook" />). False when
    ///     nothing different is shown, so its own values apply.
    /// </summary>
    public static bool TryGetShownLook(BattleField field, int sideIndex, int slot, out ushort into, out bool shiny)
    {
        into = 0;
        shiny = false;
        if (!Enabled || field == null)
            return false;
        lock (Sync)
        {
            var timeline = Get(field, false);
            if (timeline == null || !timeline.Looks.TryGetValue((sideIndex, slot), out var look))
                return false;
            (into, shiny) = look;
            return true;
        }
    }

    #endregion

    #region Playing

    public override void PostUpdateEverything()
    {
        if (!Enabled)
            return;
        Timeline[] timelines;
        lock (Sync)
        {
            if (Timelines.Count == 0)
                return;
            timelines = Timelines.ToArray();
        }

        foreach (var timeline in timelines)
        {
            bool stuck;
            lock (Sync)
            {
                timeline.SinceMove++;
                timeline.SinceSwitch++;
                if (timeline.IntroLeft > 0)
                    timeline.IntroLeft--;
                stuck = ++timeline.BusyTicks > MaxBusyTicks;
            }

            if (stuck)
                Pokerraria.Instance.Logger.Warn("A battle turn took too long to show, so it was shown at once");
            Advance(timeline, fast: stuck);
        }
    }

    /// <summary>
    ///     Goes on to what comes next in the local player's battle, without waiting for the message on the screen to be read.
    ///     Moves, hits, faints and those who come in are always seen.
    /// </summary>
    public static void HurryLocal()
    {
        lock (Sync)
        {
            if (Get(BattleClient.LocalClient?.Battle, false) is not { } timeline)
                return;
            timeline.IntroLeft = 0;
            timeline.Wait = Math.Min(timeline.Wait, Math.Max(0, timeline.Showing));
        }
    }

    /// <summary>
    ///     Shows everything still queued at once, e.g. when leaving the world, so battles still end properly.
    /// </summary>
    public static void FlushAll()
    {
        Timeline[] timelines;
        lock (Sync)
            timelines = Timelines.ToArray();
        foreach (var timeline in timelines)
            Advance(timeline, fast: true);
        lock (Sync)
            Timelines.Clear();
    }

    /// <summary>
    ///     Forgets everything queued without showing it (battles reset by a command).
    /// </summary>
    public static void Clear()
    {
        lock (Sync)
            Timelines.Clear();
    }

    public override void PreSaveAndQuit() => FlushAll();

    public override void ClearWorld() => FlushAll();

    private static void Advance(Timeline timeline, bool fast)
    {
        while (true)
        {
            Step step;
            lock (Sync)
            {
                if (fast)
                {
                    timeline.Wait = 0;
                    timeline.PendingHit = 0;
                    timeline.IntroLeft = 0;
                }
                else if (timeline.Wait > 0)
                {
                    timeline.Wait--;
                    timeline.Showing--;
                    return;
                }

                if (timeline.Steps.Count == 0)
                {
                    if (WaitForHit(timeline) || WaitForIntro(timeline))
                        return;

                    if (timeline.Grace > 0)
                    {
                        timeline.Grace--;
                        return;
                    }

                    Finish(timeline);
                    return;
                }

                step = timeline.Steps.First!.Value;
                if (step.Kind == Kind.Scene)
                {
                    // It stays here until it's over and the battle has answered to it
                    if (step.Started && BattleMoments.Holding && !fast)
                    {
                        timeline.BusyTicks = 0;
                        return;
                    }

                    if (!step.Started && !fast && BattleMoments.Due(timeline.Field, step.Moment) is { } moment)
                    {
                        if (WaitForHit(timeline) || WaitForIntro(timeline))
                            return;
                        step.Started = true;
                        timeline.LastMove = null;
                        var (side, mon) = (step.SideIndex, step.Mon);
                        BattleMoments.Begin(timeline.Field, moment, () =>
                        {
                            // Whoever comes in or leaves does it while the scene covers everything
                            if (moment == BattleMoments.Moment.Victory && BattleClient.LocalClient.Foe is TrainerNPC loser)
                                loser.TookBack = true;
                            if (mon == null)
                                return;
                            lock (Sync)
                                timeline.Active[side] = mon;
                        });
                        return;
                    }

                    timeline.Steps.RemoveFirst();
                    continue;
                }

                if (!fast)
                {
                    if (step.Kind == Kind.Move)
                    {
                        timeline.PendingHit = 0;
                        if (SwitchSight - timeline.SinceSwitch is > 0 and var coming)
                        {
                            timeline.Showing = timeline.Wait = coming - 1;
                            timeline.SinceSwitch = SwitchSight; // Counted by the wait from here
                            return;
                        }

                        // A short pause between two moves
                        var gap = Paced(MoveGap);
                        if (timeline.SinceMove < gap)
                        {
                            timeline.Wait = gap - timeline.SinceMove - 1;
                            timeline.Showing = Math.Min(timeline.Wait, AfterHit);
                            timeline.SinceMove = gap; // Counted by the wait from here
                            return;
                        }
                    }
                    else if (!step.Intro && WaitForHit(timeline))
                        // What comes after "X used Y!" waits for the move to be seen hitting
                        return;
                    else if (step.Says && WaitForIntro(timeline))
                        // ...and what is said next, for "X used Y!" to be read
                        return;
                    else if (step.Rehit is { } move && !step.Replayed)
                    {
                        // The next hit of a multi-hit move: its animation again, then this HP goes down
                        step.Replayed = true;
                        MoveVisuals.Play(move.Side, move.MoveId, false, false);
                        timeline.Showing = timeline.Wait = HitDelay(move) - 1;
                        return;
                    }
                }

                timeline.Steps.RemoveFirst();
                // "X used Y!" doesn't hold up the move's hit, only the next message
                var intro = step is { Kind: Kind.Line, Intro: true };
                if (intro && !fast)
                    timeline.IntroLeft = Math.Max(timeline.IntroLeft, step.Hold);
                timeline.Wait = fast || intro ? 0 : step.Hold;
                timeline.Showing = Math.Min(timeline.Wait, step.Kind switch
                {
                    Kind.Active => step.Hold,
                    Kind.Faint => step.Sight,
                    _ => 0
                });
                if (step.Kind == Kind.Move)
                {
                    timeline.SinceMove = 0;
                    timeline.PendingHit = fast ? 0 : HitDelay(step);
                }
            }

            // Still moving along, so it isn't stuck
            lock (Sync)
                timeline.BusyTicks = 0;

            // With Debug Mode on, client.log gets when each step of the turn is shown, to tune these pauses
            if (!fast && GameplayConfig.Instance.DebugMode)
                Pokerraria.Instance.Logger.Info(
                    $"[Playback] {Main.GameUpdateCount} {step.Kind} {(step.Kind == Kind.Move ? (MoveID)step.MoveId : StripTags(step.Text))}");

            try
            {
                Run(timeline, step, fast);
            }
            catch (Exception ex)
            {
                Pokerraria.Instance.Logger.Error($"Couldn't show a battle event ({step.Kind}): {ex}");
            }
        }
    }

    /// <summary>
    ///     Waits for what is left until the last move's hit is seen. Returns false if it already was. Call while holding
    ///     Sync.
    /// </summary>
    private static bool WaitForHit(Timeline timeline)
    {
        // The time since the move started counts, so this runs along with its message instead of after it
        var left = timeline.PendingHit - timeline.SinceMove;
        timeline.PendingHit = 0;
        if (left <= 0)
            return false;
        timeline.Showing = timeline.Wait = left - 1;
        return true;
    }

    /// <summary>
    ///     Waits for what is left of the time "X used Y!" stays to be read. Returns false if it was read already. Call
    ///     while holding Sync.
    /// </summary>
    private static bool WaitForIntro(Timeline timeline)
    {
        if (timeline.IntroLeft <= 0)
            return false;
        timeline.Wait = timeline.IntroLeft - 1;
        timeline.Showing = 0;
        timeline.IntroLeft = 0;
        return true;
    }

    private static int HitDelay(Step move)
    {
        if (move.Still)
            return Math.Max(StillHitDelay, MoveVisuals.ChargeAnimationTicks(move.MoveId));
        // The HP goes down a beat after the hit is seen, while the rest of the animation plays out
        var category = Pokerraria.DatabaseV2.GetMove(move.MoveId)?.Category ?? MoveCategory.Physical;
        return MoveVisuals.ImpactTicks(move.MoveId, category, move.Side?.Provider) + HitBeat;
    }

    // Whether the move being shown still has blows to land
    private static bool MoreBlows(Timeline timeline)
    {
        lock (Sync)
        {
            foreach (var step in timeline.Steps)
            {
                if (step.Rehit != null)
                    return true;
                if (step.Kind is Kind.Move or Kind.Turn)
                    return false;
            }
        }

        return false;
    }

    private static void Finish(Timeline timeline)
    {
        // Everything has been shown, so the battle's own values are shown again
        Timelines.Remove(timeline);
    }

    private static void Run(Timeline timeline, Step step, bool fast)
    {
        switch (step.Kind)
        {
            case Kind.Move:
                timeline.LastMove = step;
                if (fast)
                    break;
                MoveVisuals.Play(step.Side, step.MoveId, step.Still, step.Miss);
                BattleStage.MoveUsed(step.Side, step.MoveId, step.Still, HitDelay(step));
                break;

            case Kind.HP:
            {
                var mon = step.Mon;
                if (mon == null)
                    break;
                ushort before, after;
                lock (Sync)
                {
                    after = step.Value.For(MaxHP(timeline, mon));
                    before = timeline.HP.TryGetValue(mon, out var shown) ? shown : mon.HP;
                    timeline.HP[mon] = after;
                }

                if (fast)
                    break;

                // The lights of it: a hit of the last move, or something else that takes HP or gives it back
                if (after < before)
                {
                    var (power, from) = Explain(timeline);
                    var hit = from == null && timeline.LastMove is { } move && move.Side != step.Side ? move.MoveId : (ushort)0;
                    BattleStage.HPLost(step.Side, before - after, hit, from, power, after == 0);
                    if (hit != 0 && (after == 0 || !MoreBlows(timeline)))
                        BattleLunge.Landed();
                }
                else if (after > before)
                    BattleStage.HPGained(step.Side, after - before);

                // The next message waits for the HP bar to finish going down (or up)
                if (mon.MaxHP > 0 && after != before)
                {
                    var drain = (int)MathF.Ceiling(Math.Abs(after - before) / (float)mon.MaxHP / HPDrainPerTick) + 12;
                    lock (Sync)
                    {
                        timeline.Wait = Math.Max(timeline.Wait, drain);
                        timeline.Showing = Math.Min(drain, HPSight);
                    }
                }

                if (after < before && after > 0)
                    PokemonAnimations.Play(step.Side?.Provider, PokemonAnimState.Hurt);
                else if (after > before && before > 0)
                    // Healing that isn't from a move (items, berries, Leftovers): eats
                    PokemonAnimations.PlayIfQuiet(step.Side?.Provider, PokemonAnimState.Eat);
                else if (after == 0 && before > 0)
                    // The other side celebrates the knockout
                    PokemonAnimations.Play(step.Side?.Opposite?.Provider, PokemonAnimState.Pose);
                break;
            }

            case Kind.Status:
                lock (Sync)
                    timeline.Status[step.Mon] = step.Status;
                if (!fast)
                    BattleStage.StatusChanged(timeline.Field, step.Mon, step.Status);
                break;

            case Kind.Field:
                lock (Sync)
                {
                    timeline.Weather = step.Weather;
                    timeline.Terrain = step.Terrain;
                    timeline.SideA = step.SideA;
                    timeline.SideB = step.SideB;
                }
                break;

            case Kind.Boost:
                uint stages;
                lock (Sync)
                {
                    stages = timeline.Boosts.TryGetValue(step.Mon, out var old) ? old : step.Boost;
                    timeline.Boosts[step.Mon] = step.Boost;
                }

                if (!fast)
                    BattleStage.StatsChanged(timeline.Field, step.Mon, new StatStages { Packed = stages },
                        new StatStages { Packed = step.Boost });
                break;

            case Kind.Active:
                lock (Sync)
                {
                    timeline.Active[step.SideIndex] = step.Mon;
                    timeline.SinceSwitch = fast ? SwitchSight : 0;
                }

                timeline.LastMove = null;
                if (!fast)
                    BattleStage.SentOut(timeline.Field, step.SideIndex);
                break;

            case Kind.Look:
                lock (Sync)
                    timeline.Looks[(step.SideIndex, step.Slot)] = (step.Into, step.IntoShiny);
                break;

            case Kind.Line:
                lock (Sync)
                    ReleaseExp(timeline, step.ReleaseExp);
                Say(timeline, step.Text, step.Color, step.Print, step.HistoryOnly);
                break;

            case Kind.Result:
                if (!fast)
                    BattleStage.Decided(step.Outcome);
                break;

            case Kind.Faint:
                lock (Sync)
                {
                    if (step.Mon != null)
                    {
                        timeline.HP[step.Mon] = 0;
                        timeline.Status[step.Mon] = NonVolatileStatus.Fnt;
                    }

                    if (step.Extra is not { Count: > 0 })
                        ReleaseExp(timeline, step.ReleaseExp);
                }

                if (!fast)
                    BattleStage.Fainted(timeline.Field, step.Mon);
                Say(timeline, step.Text, step.Color, step.Print);
                // The EXP and level up lines come next, each with its own moment
                if (step.Extra != null)
                {
                    lock (Sync)
                    {
                        for (var i = step.Extra.Count - 1; i >= 0; i--)
                        {
                            var (text, color) = step.Extra[i];
                            timeline.Steps.AddFirst(new Step
                            {
                                Kind = Kind.Line, Text = text, Color = color, Print = step.Print, Hold = HoldFor(text),
                                ReleaseExp = i == 0 ? step.ReleaseExp : null
                            });
                        }
                    }
                }

                break;

            case Kind.Turn:
                timeline.LastMove = null;
                BattleLunge.Return();
                if (step.Print)
                    BattleLog.RecordTurn(timeline.Field);
                break;

            case Kind.End:
                step.Action?.Invoke();
                break;
        }
    }

    /// <summary>
    ///     How hard the hit being shown was, or what took the HP instead ("Poison", "Recoil"...), from the messages that
    ///     come right after it.
    /// </summary>
    private static (BattleFx.Power Power, string From) Explain(Timeline timeline)
    {
        var power = BattleFx.Power.Normal;
        lock (Sync)
        {
            foreach (var next in timeline.Steps)
            {
                if (next.Kind is Kind.Move or Kind.HP or Kind.Turn or Kind.Active)
                    break;
                switch (next.Name)
                {
                    case { } name when name.StartsWith("From."):
                        return (power, name["From.".Length..]);
                    case "Crit":
                        power = BattleFx.Power.Critical;
                        break;
                    case "SuperEffective" when power != BattleFx.Power.Critical:
                        power = BattleFx.Power.Strong;
                        break;
                    case "Resisted" when power != BattleFx.Power.Critical:
                        power = BattleFx.Power.Weak;
                        break;
                }
            }
        }

        return (power, null);
    }

    /// <summary>
    ///     How long a message stays on screen: long enough to read it, more for longer ones.
    /// </summary>
    private static int HoldFor(string text)
        => Math.Clamp(TypingTicks(text) + Paced(ReadHold), Paced(LineHold), Paced(LongestHold));

    private static int TypingTicks(string text)
        => (int)MathF.Ceiling((StripTags(text)?.Length ?? 0) / LettersPerTick);

    private static void Say(Timeline timeline, string text, Color color, bool print, bool historyOnly = false)
    {
        if (!print || string.IsNullOrEmpty(text))
            return;
        // Shown in the battle box and kept in the battle history (L), not in chat, so it isn't said twice
        BattleLog.Record(text, color, timeline.Field);
        if (historyOnly)
            return;
        lock (Sync)
        {
            timeline.LastText = text.Trim(' ', '»');
            timeline.LastColor = color;
        }
    }

    /// <summary>
    ///     Removes chat color tags ("[c/ff9a6a:Pikachu]" becomes "Pikachu") for places that don't draw them.
    /// </summary>
    public static string StripTags(string text)
        => string.IsNullOrEmpty(text)
            ? text
            : System.Text.RegularExpressions.Regex.Replace(text, @"\[c/[0-9a-fA-F]+:([^\]]*)\]", "$1");

    #endregion
}
