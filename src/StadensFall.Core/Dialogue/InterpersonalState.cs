using System.Collections.Immutable;
using System.Text;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Core.Dialogue;

// Mood, trust and cooperation (task 3.6 [M02-W03], R39.1, R39.2, R39.7; ai-design 4.2, corpus WH-02, WH-04; Owner decision 2026-12-31).
//
// DECIDED (Owner, 2026-12-31).
//   * A provisional five-level bounded internal scale for each of mood, trust and cooperation (0 to 4), neutral by default (2), with an authored per-person initial override (contracts 3.13).
//   * A validated conversational approach may change each value by AT MOST ONE LEVEL PER ACCEPTED TURN, by Core-owned rules. The mechanism is here. The mapping from approach to change is
//     the PROVISIONAL table below (documented, replaceable, with open points for the Owner).
//   * A change is applied only at the accepted-turn commit (InterpersonalStates.CommitAcceptedTurn), which task 3.10 calls. A technical failure, a retry or a discarded response never calls it.
//     It is idempotent per turn.
//   * State persists across encounters. Time-based decay or recovery is deferred until the world clock exists.
//   * A lower cooperation level may affect tone, concision and optional elaboration only. It never removes required content and never overrides an authored disclosure rule: the planner takes
//     no state (a reflection test checks it), and CooperationShaping can only drop the OPTIONAL fragments of a plan.
//   * There is no universal confession threshold and no Player-visible meter (R39.7): no value is printed and no type exposes a score.

/// <summary>Inclusive limits of one bounded value.</summary>
public readonly record struct LevelBounds
{
    public LevelBounds(int min, int max)
    {
        if (min >= max)
        {
            throw new ArgumentOutOfRangeException(nameof(max), "A bounded value needs a minimum below its maximum.");
        }

        Min = min;
        Max = max;
    }

    public int Min { get; }

    public int Max { get; }

    public bool Contains(int value) => value >= Min && value <= Max;
}

/// <summary>A value that always lies inside its bounds. A step never leaves them: it stops at the edge.</summary>
[NotForPlayerProjection]
public sealed record BoundedLevel
{
    public BoundedLevel(LevelBounds bounds, int value)
    {
        if (!bounds.Contains(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "The value lies outside its bounds.");
        }

        Bounds = bounds;
        Value = value;
    }

    public LevelBounds Bounds { get; }

    public int Value { get; }

    /// <summary>The level after a step. The result is clamped to the bounds (long arithmetic, so no step can overflow).</summary>
    public BoundedLevel Stepped(int delta) => new(Bounds, (int)Math.Clamp((long)Value + delta, Bounds.Min, Bounds.Max));

    // A value is never printed (R39.7): it is not a score to show.
    private bool PrintMembers(StringBuilder builder) => false;
}

/// <summary>A step of mood, trust and cooperation.</summary>
public sealed record StateChange(int Mood, int Trust, int Cooperation)
{
    public static StateChange None { get; } = new(0, 0, 0);

    /// <summary>The same change limited to one level per value: the rule "at most one level per accepted turn" (Owner decision 2026-12-31). Core applies it to every change, whatever table produced it.</summary>
    public StateChange Limited() => new(Math.Clamp(Mood, -1, 1), Math.Clamp(Trust, -1, 1), Math.Clamp(Cooperation, -1, 1));

    public static StateChange operator +(StateChange a, StateChange b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return new((int)Math.Clamp((long)a.Mood + b.Mood, int.MinValue, int.MaxValue), (int)Math.Clamp((long)a.Trust + b.Trust, int.MinValue, int.MaxValue), (int)Math.Clamp((long)a.Cooperation + b.Cooperation, int.MinValue, int.MaxValue));
    }
}

/// <summary>An authored per-person starting level of one or more values (contracts 3.13). A value that is not authored stays at the neutral default.</summary>
public sealed record AuthoredInitialState(int? Mood = null, int? Trust = null, int? Cooperation = null);

/// <summary>
/// The provisional five-level internal scale (Owner decision 2026-12-31): levels 0 (lowest) to 4 (highest), neutral 2. The levels are internal values. They have no Player-visible name,
/// number or meter.
/// </summary>
public static class InterpersonalScale
{
    public static LevelBounds Bounds { get; } = new(0, 4);

    public const int Neutral = 2;

    /// <summary>The starting state of a person: neutral, except for what the authored override sets (an override outside the scale is refused).</summary>
    public static InterpersonalState Initial(Reference<PersonKind> person, AuthoredInitialState? authored = null)
    {
        ArgumentNullException.ThrowIfNull(person);
        BoundedLevel Level(int? value) => new(Bounds, value ?? Neutral);
        return new InterpersonalState(person, Level(authored?.Mood), Level(authored?.Trust), Level(authored?.Cooperation));
    }
}

/// <summary>
/// The interpersonal state of one interviewee towards the Player: mood, trust and cooperation as three independent bounded values (R39.1). It is separate from personality and from every
/// disclosure permission. A step changes the three values and nothing else.
/// </summary>
[NotForPlayerProjection]
public sealed record InterpersonalState
{
    public InterpersonalState(Reference<PersonKind> person, BoundedLevel mood, BoundedLevel trust, BoundedLevel cooperation)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(mood);
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(cooperation);
        Person = person;
        Mood = mood;
        Trust = trust;
        Cooperation = cooperation;
    }

    public Reference<PersonKind> Person { get; }

    public BoundedLevel Mood { get; }

    public BoundedLevel Trust { get; }

    public BoundedLevel Cooperation { get; }

    /// <summary>The state after a change. A pure value operation: it changes nothing stored. Only <see cref="InterpersonalStates.CommitAcceptedTurn"/> stores a result.</summary>
    public InterpersonalState Apply(StateChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new InterpersonalState(Person, Mood.Stepped(change.Mood), Trust.Stepped(change.Trust), Cooperation.Stepped(change.Cooperation));
    }

    private bool PrintMembers(StringBuilder builder) => false;
}

/// <summary>An explicit Player action in an interview, other than a typed question. Provisional classification input (see <see cref="InterpersonalRules"/>).</summary>
public enum PlayerAction
{
    /// <summary>The Player presented an acquired record or statement (R37.8).</summary>
    PresentedEvidence,

    /// <summary>The Player accused the interviewee explicitly.</summary>
    Accused,
}

/// <summary>
/// The conversational approach of a turn, classified from validated unit intents and explicit Player actions only. PROVISIONAL: the contracts have no semantics for tone, courtesy,
/// pressure or repetition, so none is classified. The open points are listed in the tracker.
/// </summary>
public enum ConversationalApproach
{
    /// <summary>A question unit.</summary>
    Inquiry,

    /// <summary>A greeting or other remark.</summary>
    Remark,

    /// <summary>A claim unit (an assertion by the Player).</summary>
    Claim,

    /// <summary>An explicit presentation of evidence.</summary>
    Presentation,

    /// <summary>An explicit accusation.</summary>
    Accusation,
}

/// <summary>
/// The provisional table from an approach to a step (Owner decision 2026-12-31: a provisional, documented Core table). It is data, so the Owner can replace it without changing the
/// mechanism. Whatever it holds, <see cref="InterpersonalRules"/> limits the result to one level per value per accepted turn.
/// </summary>
public sealed class ApproachTable
{
    private readonly Dictionary<ConversationalApproach, StateChange> _steps;

    public ApproachTable(IReadOnlyDictionary<ConversationalApproach, StateChange> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        _steps = new Dictionary<ConversationalApproach, StateChange>(steps);
    }

    /// <summary>
    /// The provisional values. Only an explicit accusation changes anything (one level down in each value): a question, a remark, a claim and a presentation of evidence are ordinary
    /// police work and change nothing by themselves. How a perceived piece of evidence changes cooperation is task 3.12.
    /// </summary>
    public static ApproachTable Provisional { get; } = new(new Dictionary<ConversationalApproach, StateChange>
    {
        [ConversationalApproach.Accusation] = new(-1, -1, -1),
    });

    public StateChange For(ConversationalApproach approach) => _steps.GetValueOrDefault(approach) ?? StateChange.None;
}

/// <summary>Core-owned rules that turn what happened in an accepted turn into a bounded step. They are pure: nothing here stores anything.</summary>
public static class InterpersonalRules
{
    /// <summary>Classifies a validated turn. A unit that needs a clarification was not understood yet and is not classified.</summary>
    public static ImmutableArray<ConversationalApproach> Classify(ValidatedInterpretation interpretation, IEnumerable<PlayerAction>? actions = null)
    {
        ArgumentNullException.ThrowIfNull(interpretation);
        var result = new List<ConversationalApproach>();
        foreach (var unit in interpretation.Units.Where(u => u.Clarification is null))
        {
            result.Add(unit.Intent switch
            {
                UnitIntent.Question => ConversationalApproach.Inquiry,
                UnitIntent.Assertion => ConversationalApproach.Claim,
                _ => ConversationalApproach.Remark,
            });
        }

        foreach (var action in actions ?? [])
        {
            result.Add(action == PlayerAction.Accused ? ConversationalApproach.Accusation : ConversationalApproach.Presentation);
        }

        return [.. result];
    }

    /// <summary>The step of a whole turn: the table steps added up and then limited to one level per value (Owner decision 2026-12-31).</summary>
    public static StateChange Step(IEnumerable<ConversationalApproach> approaches, ApproachTable table)
    {
        ArgumentNullException.ThrowIfNull(approaches);
        ArgumentNullException.ThrowIfNull(table);
        return approaches.Aggregate(StateChange.None, (sum, approach) => sum + table.For(approach)).Limited();
    }
}

/// <summary>Identifies one accepted turn for the commit, so that committing it twice (a retried commit) changes nothing the second time. Task 3.10 supplies it from its turn identity.</summary>
public readonly record struct TurnCommitId
{
    public TurnCommitId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    public string Value { get; }
}

public enum CommitOutcome
{
    /// <summary>The step was applied.</summary>
    Applied,

    /// <summary>This turn was committed before. Nothing changed.</summary>
    AlreadyCommitted,

    /// <summary>No state is registered for the person. Nothing changed.</summary>
    NoState,
}

/// <summary>
/// The interpersonal state of every person met, so that permitted changes persist between encounters (R39.1, corpus WH-04). It is state that a save must capture and a restore must
/// replace. Serialising it is the persistence tasks' work, and the production check of WH-04 is the retest at 4.4.
/// <para>
/// The ONLY way to change a stored state is <see cref="CommitAcceptedTurn"/>. Classification, stepping, planning, shaping, a technical failure, a retry and a discarded response never reach it.
/// </para>
/// </summary>
[NotForPlayerProjection]
public sealed class InterpersonalStates
{
    private readonly Dictionary<Reference<PersonKind>, InterpersonalState> _states = [];
    private readonly HashSet<(Reference<PersonKind> Person, TurnCommitId Turn)> _committed = [];

    public int Count => _states.Count;

    /// <summary>The state of the person, or null when no state was registered (the person was not met, or no starting values are defined).</summary>
    public InterpersonalState? For(Reference<PersonKind> person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return _states.GetValueOrDefault(person);
    }

    /// <summary>Registers the starting state of a person. Returns false and changes nothing when one exists already.</summary>
    public bool Register(InterpersonalState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return _states.TryAdd(state.Person, state);
    }

    /// <summary>
    /// The accepted-turn commit (task 3.10 calls it once per accepted turn, with the step that <see cref="InterpersonalRules.Step"/> produced). The step is limited to one level per value
    /// again here, so no caller can exceed the rule. Idempotent per person and turn.
    /// </summary>
    public CommitOutcome CommitAcceptedTurn(Reference<PersonKind> person, TurnCommitId turn, StateChange change)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(change);
        if (!_states.TryGetValue(person, out var current))
        {
            return CommitOutcome.NoState;
        }

        if (!_committed.Add((person, turn)))
        {
            return CommitOutcome.AlreadyCommitted;
        }

        _states[person] = current.Apply(change.Limited());
        return CommitOutcome.Applied;
    }
}

/// <summary>A coarse internal band of one value, relative to the middle of its bounds. Used for tone hints only.</summary>
public enum LevelBand
{
    Low,
    Neutral,
    High,
}

/// <summary>Internal tone hints for the realiser (task 3.10). Bands, never numbers: no value and no meter reaches the Player or a prompt as a score.</summary>
[NotForPlayerProjection]
public sealed record ToneHints(LevelBand Mood, LevelBand Trust, LevelBand Cooperation)
{
    public static ToneHints Neutral { get; } = new(LevelBand.Neutral, LevelBand.Neutral, LevelBand.Neutral);
}

/// <summary>One unit of a plan after cooperation shaping. The meaning is the planned meaning, unchanged.</summary>
/// <param name="UnitIndex">The unit.</param>
/// <param name="Meaning">The planned meaning. Required content, assertions and the avoidance rules are exactly those of the plan.</param>
/// <param name="Optional">The optional elaboration that the delivery may include. Empty when cooperation is below neutral.</param>
/// <param name="Tone">Tone hints from mood, trust and cooperation.</param>
[NotForPlayerProjection]
public sealed record ShapedUnit(int UnitIndex, ResponseMeaning Meaning, ImmutableArray<SurfaceFragment> Optional, ToneHints Tone);

/// <summary>A plan shaped for delivery.</summary>
[NotForPlayerProjection]
public sealed record ShapedPlan(ImmutableArray<ShapedUnit> Units);

/// <summary>
/// The only effect that mood, trust and cooperation have on a plan (R39.2, Owner decision 2026-12-31): tone hints, and the dropping of OPTIONAL elaboration when cooperation is below the
/// middle of its scale. The planned meaning, every required fragment, every assertion and every avoidance stay exactly as planned, so a lower level can never silently remove required
/// content or override an authored disclosure rule, and a higher level can never add content that the plan does not carry.
/// </summary>
public static class CooperationShaping
{
    public static ShapedPlan Shape(ResponsePlan plan, InterpersonalState? state)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var tone = state is null ? ToneHints.Neutral : new ToneHints(Band(state.Mood), Band(state.Trust), Band(state.Cooperation));
        var includeOptional = tone.Cooperation != LevelBand.Low;
        return new ShapedPlan([.. plan.Units.Select(u => new ShapedUnit(
            u.UnitIndex,
            u.Meaning,
            includeOptional && u.Meaning is ResponseMeaning.Assert assertion ? assertion.Optional : [],
            tone))]);
    }

    private static LevelBand Band(BoundedLevel level)
    {
        var middle = level.Bounds.Min + ((level.Bounds.Max - level.Bounds.Min) / 2);
        return level.Value < middle ? LevelBand.Low : level.Value > middle ? LevelBand.High : LevelBand.Neutral;
    }
}
