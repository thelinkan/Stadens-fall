using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;

namespace StadensFall.Core.Information;

/// <summary>How a person obtained a piece of information (AI section 9.1): first-hand, or from someone or something else.</summary>
public enum InformationSourceKind
{
    DirectObservation,

    /// <summary>Told by another person.</summary>
    Communication,

    /// <summary>Public communication such as a newspaper report.</summary>
    PublicReport,

    /// <summary>Read in a preserved record.</summary>
    Record,

    Inference,
    PriorExperience,

    /// <summary>Assigned by the Mystery's authored data.</summary>
    AuthoredAssignment,
}

/// <summary>Where and when a person obtained information, and from whom where known.</summary>
public sealed record InformationSource
{
    public InformationSource(InformationSourceKind kind, Known<TimeKnown> obtainedAt, EntityId? from = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown information source kind.");
        }

        ArgumentNullException.ThrowIfNull(obtainedAt);
        Kind = kind;
        ObtainedAt = obtainedAt;
        From = from;
    }

    public InformationSourceKind Kind { get; }

    /// <summary>When the information was obtained. <c>Unknown</c> when not known, never an invented time.</summary>
    public Known<TimeKnown> ObtainedAt { get; }

    /// <summary>The person, record or other source it came from, where known.</summary>
    public EntityId? From { get; }
}

/// <summary>
/// What a person or recording source perceived (domain model 6.1). It may be limited, ambiguous or wrong, and it is
/// stored independently of <see cref="WorldFacts"/>. It is not a statement.
/// </summary>
public sealed record Observation
{
    public Observation(
        ObservationId id,
        EntityId observer,
        IEnumerable<Assertion> perceived,
        Known<TimeKnown> observedAt,
        Certainty certainty,
        string? limitations = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(observer);
        ArgumentNullException.ThrowIfNull(perceived);
        ArgumentNullException.ThrowIfNull(observedAt);
        if (!Enum.IsDefined(certainty))
        {
            throw new ArgumentOutOfRangeException(nameof(certainty), certainty, "Unknown certainty.");
        }

        Id = id;
        Observer = observer;
        Perceived = [.. perceived];
        if (Perceived.IsEmpty)
        {
            throw new ArgumentException("An observation perceives at least one proposition.", nameof(perceived));
        }

        ObservedAt = observedAt;
        Certainty = certainty;
        Limitations = limitations;
    }

    public ObservationId Id { get; }

    /// <summary>A person, or another recording source such as a camera.</summary>
    public EntityId Observer { get; }

    public ImmutableArray<Assertion> Perceived { get; }

    public Known<TimeKnown> ObservedAt { get; }

    public Certainty Certainty { get; }

    /// <summary>Developer-facing note on what limited the observation (distance, light, partial view).</summary>
    public string? Limitations { get; }
}

/// <summary>How an information entry reached a person's <see cref="KnowledgeState"/>. Never derived from <see cref="WorldFacts"/>.</summary>
public enum KnowledgeGrantKind
{
    AuthoredAssignment,
    PermittedEvent,
}

/// <summary>The explicit authorisation for a knowledge entry (R9.7): an authored assignment or a permitted event.</summary>
public sealed record KnowledgeGrant
{
    private KnowledgeGrant(KnowledgeGrantKind kind, AuthoredId? assignment, EventId? permittedEvent)
    {
        Kind = kind;
        Assignment = assignment;
        PermittedEvent = permittedEvent;
    }

    public KnowledgeGrantKind Kind { get; }

    public AuthoredId? Assignment { get; }

    public EventId? PermittedEvent { get; }

    public static KnowledgeGrant ByAuthoredAssignment(AuthoredId assignment)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        return new(KnowledgeGrantKind.AuthoredAssignment, assignment, null);
    }

    public static KnowledgeGrant ByPermittedEvent(EventId permittedEvent)
    {
        ArgumentNullException.ThrowIfNull(permittedEvent);
        return new(KnowledgeGrantKind.PermittedEvent, null, permittedEvent);
    }
}

/// <summary>One piece of information held by a person (knowledge or belief), with source, time and limitations (R9.8).</summary>
public sealed record InformationEntry
{
    public InformationEntry(Assertion content, InformationSource source, string? limitations = null, Known<TimeInterval>? appliesDuring = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        Content = content;
        Source = source;
        Limitations = limitations;
        AppliesDuring = appliesDuring;
    }

    /// <summary>
    /// The period that the held content is about (when the described fact or activity applied), which is neither when it was obtained (<see cref="InformationSource.ObtainedAt"/>) nor when it was
    /// said. Null means the content is not period-qualified (the form used until now). Exact, approximate and unknown stay distinct (task 3.9 follow-up B, <see cref="PeriodOfReference"/>).
    /// </summary>
    public Known<TimeInterval>? AppliesDuring { get; }

    public Assertion Content { get; }

    /// <summary>Source and time obtained. A newspaper reader differs from a direct witness by <see cref="InformationSource.Kind"/>.</summary>
    public InformationSource Source { get; }

    public string? Limitations { get; }
}

/// <summary>A knowledge entry together with the grant that justifies it.</summary>
public sealed record KnowledgeEntry(InformationEntry Information, KnowledgeGrant Grant);

/// <summary>
/// What one person knows (a correct, source-backed item). It is built only from an explicit authored assignment or a
/// permitted event. It has no member that takes <see cref="WorldFacts"/>, so a fact existing in the world never grants
/// knowledge (R9.7). That a knowledge entry is correct is checked by the content validator against authored truth, not here.
/// </summary>
public sealed class KnowledgeState
{
    private readonly List<KnowledgeEntry> _entries = [];

    public KnowledgeState(Reference<PersonKind> person)
    {
        ArgumentNullException.ThrowIfNull(person);
        Person = person;
    }

    public Reference<PersonKind> Person { get; }

    public IReadOnlyList<KnowledgeEntry> Entries => _entries.AsReadOnly();

    public void Grant(InformationEntry information, KnowledgeGrant grant)
    {
        ArgumentNullException.ThrowIfNull(information);
        ArgumentNullException.ThrowIfNull(grant);
        _entries.Add(new KnowledgeEntry(information, grant));
    }

    public IReadOnlyList<KnowledgeEntry> For(PropositionId proposition) =>
        _entries.Where(e => e.Information.Content.Proposition.Equals(proposition)).ToArray();

    /// <summary>True when an entry for the proposition exists, whatever its polarity.</summary>
    public bool Holds(PropositionId proposition) => _entries.Any(e => e.Information.Content.Proposition.Equals(proposition));
}

/// <summary>A belief entry: what the person believes, how sure, and where and when it came from.</summary>
public sealed record BeliefEntry
{
    public BeliefEntry(InformationEntry information, Certainty certainty)
    {
        ArgumentNullException.ThrowIfNull(information);
        if (!Enum.IsDefined(certainty))
        {
            throw new ArgumentOutOfRangeException(nameof(certainty), certainty, "Unknown certainty.");
        }

        Information = information;
        Certainty = certainty;
    }

    public InformationEntry Information { get; }

    public Certainty Certainty { get; }
}

/// <summary>
/// What one person believes, including mistaken or uncertain items (R9.1, R9.8). A belief may contradict
/// <see cref="WorldFacts"/>. Separate type, separate owner, no conversion to or from <see cref="KnowledgeState"/>.
/// A later entry for the same proposition does not delete the earlier one. <see cref="Current"/> returns the latest.
/// </summary>
public sealed class BeliefState
{
    private readonly List<BeliefEntry> _entries = [];

    public BeliefState(Reference<PersonKind> person)
    {
        ArgumentNullException.ThrowIfNull(person);
        Person = person;
    }

    public Reference<PersonKind> Person { get; }

    public IReadOnlyList<BeliefEntry> Entries => _entries.AsReadOnly();

    public void Add(BeliefEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entries.Add(entry);
    }

    public IReadOnlyList<BeliefEntry> For(PropositionId proposition) =>
        _entries.Where(e => e.Information.Content.Proposition.Equals(proposition)).ToArray();

    /// <summary>The most recently added belief about the proposition, or null when the person holds none.</summary>
    public BeliefEntry? Current(PropositionId proposition) =>
        _entries.LastOrDefault(e => e.Information.Content.Proposition.Equals(proposition));

    public bool Holds(PropositionId proposition) => Current(proposition) is not null;
}
