using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Core.Dialogue;

/// <summary>
/// Evaluates the authored condition of a narrative entry (contracts 3.10: a typed condition <c>{type, parameters}</c> parsed by the engine registry, capability checked). It is the one
/// seam through which a condition can open an entry. The engine registers no condition type yet, so <see cref="UnevaluableConditions"/> is the only implementation and it always
/// answers <see cref="ConditionOutcome.Unevaluable"/>. The condition language, its types and the data they read (presented records, time, events, earlier statements) are an open Owner
/// decision (the 3.6 report, blocked item 2) and belong to the scenario tasks (3.12 and 6.x). Cooperation and mood are never an input of this interface (R39.2).
/// </summary>
public interface IDisclosureConditionEvaluator
{
    /// <summary>The state of the authored condition of <paramref name="entry"/> now. Only called for an entry that has a condition.</summary>
    ConditionOutcome Evaluate(PniEntry entry);
}

/// <summary>
/// The result of evaluating the condition of an entry. Fail closed means the most restrictive outcome: <see cref="Unevaluable"/> never opens a disclosing entry, and it never lifts a
/// withholding entry (the planner applies a withholding entry whose condition is unevaluable). Only a positively evaluated <see cref="NotSatisfied"/> lets a withholding entry not apply.
/// </summary>
public enum ConditionOutcome
{
    /// <summary>The condition was evaluated and holds. The entry applies.</summary>
    Satisfied,

    /// <summary>The condition was evaluated and does not hold. The entry does not apply, withholding or disclosing.</summary>
    NotSatisfied,

    /// <summary>The condition cannot be evaluated (unsupported type, missing data). A disclosing entry does not apply and a withholding entry applies within its topic.</summary>
    Unevaluable,
}

/// <summary>The default: no condition type exists, so every condition is <see cref="ConditionOutcome.Unevaluable"/>. This fails closed in both directions (see <see cref="ConditionOutcome"/>).</summary>
public sealed class UnevaluableConditions : IDisclosureConditionEvaluator
{
    public static UnevaluableConditions Instance { get; } = new();

    private UnevaluableConditions()
    {
    }

    public ConditionOutcome Evaluate(PniEntry entry) => ConditionOutcome.Unevaluable;
}

/// <summary>
/// Everything about the interviewee that the <see cref="ResponsePlanner"/> reads, as separate parts that no rule derives from each other: the person (provenance included), what the
/// person knows, what the person believes, what the person observed, what the person has said, what the person is permitted to say, and whether the person is involved in the active case.
/// It has no member that takes <see cref="WorldFacts"/>, the solution or the Case_Evaluator rules, so objective truth cannot select a response (R38.9). It is built by the caller from the
/// real state. It changes nothing.
/// </summary>
[NotForPlayerProjection]
public sealed class IntervieweeHoldings
{
    private readonly Func<PropositionId, bool> _isProtected;

    public IntervieweeHoldings(
        PersonProfile profile,
        KnowledgeState knowledge,
        BeliefState beliefs,
        IEnumerable<Observation> observations,
        StatementLog statements,
        PermittedNarrativeInformation narratives,
        IEnumerable<CaseInvolvement>? involvement = null,
        Func<PropositionId, bool>? isProtected = null,
        IEnumerable<EventId>? occurredEvents = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(knowledge);
        ArgumentNullException.ThrowIfNull(beliefs);
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(statements);
        ArgumentNullException.ThrowIfNull(narratives);
        Person = new Reference<PersonKind>(profile.Id);
        if (!knowledge.Person.Equals(Person) || !beliefs.Person.Equals(Person))
        {
            throw new ArgumentException("Knowledge and beliefs must belong to the person of the profile.");
        }

        Profile = profile;
        Knowledge = knowledge;
        Beliefs = beliefs;
        Observations = [.. observations];
        Statements = statements;
        Narratives = narratives;
        Involvement = [.. (involvement ?? []).Where(i => i.PersonId.Equals(profile.Id))];
        _isProtected = isProtected ?? (_ => false);
        OccurredEvents = occurredEvents is null ? [] : [.. occurredEvents];
    }

    public Reference<PersonKind> Person { get; }

    public PersonProfile Profile { get; }

    public KnowledgeState Knowledge { get; }

    public BeliefState Beliefs { get; }

    public ImmutableArray<Observation> Observations { get; }

    public StatementLog Statements { get; }

    public PermittedNarrativeInformation Narratives { get; }

    /// <summary>The person's involvement in the active case (true involvement, never the Player's suspicion). Empty for an uninvolved person.</summary>
    public ImmutableArray<CaseInvolvement> Involvement { get; }

    public ImmutableArray<EventId> OccurredEvents { get; }

    /// <summary>True for a person that was generated during play. Such a person answers only from the stored profile and has no exemption path (R38.7).</summary>
    public bool IsRuntimeGenerated => Profile.Provenance == PersonProvenance.RuntimeGenerated;

    public bool IsInvolved => !Involvement.IsEmpty;

    /// <summary>
    /// True when the person has an authored account OF THIS TOPIC: a narrative entry on it (Owner decision 2026-12-31). An authored account is a narrative entry. Knowledge and belief are
    /// holdings and are not an account, and an entry, a holding or an account of another topic never counts for this one.
    /// </summary>
    public bool HasAuthoredAccountOn(PropositionId topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        return Narratives.For(Person, topic).Count > 0;
    }

    public bool Holds(PropositionId proposition) => Knowledge.Holds(proposition) || Beliefs.Holds(proposition);

    public bool IsProtected(PropositionId proposition) => _isProtected(proposition);

    /// <summary>The input of the consistency check of R9.10 for the person's present holdings.</summary>
    public PniCheckContext ConsistencyContext() => new(Knowledge, Beliefs, Observations, Statements, OccurredEvents);
}
