using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;

namespace StadensFall.Core.Information;

/// <summary>
/// Marks a member or type that is for internal evaluation and validation only. A Player-visible projection (task 2.20:
/// <c>JournalView</c> and every other projection) must not expose it (R9.11, R10.7).
/// </summary>
[AttributeUsage(AttributeTargets.All, AllowMultiple = false)]
public sealed class NotForPlayerProjectionAttribute : Attribute
{
}

/// <summary>
/// How a character asserts something (design section 2, five dialogue layers). Used by Permitted_Narrative_Information and
/// stored internally on a <see cref="Statement"/> for validation and evaluation. The Journal never marks a statement as a
/// lie or as true (R9.11), so no Player projection may carry this value.
/// </summary>
public enum AssertionMode
{
    Observation,
    Belief,
    Report,
    IntentionallyContraryToBelief,
    Omission,
}

public enum StatementKind
{
    /// <summary>The speaker asserts content (or, with mode <see cref="AssertionMode.Omission"/>, deliberately says nothing about the topic).</summary>
    Assertion,

    /// <summary>The speaker withdraws an earlier statement. It must supersede that statement and carries no new content.</summary>
    Retraction,
}

/// <summary>
/// What a person communicated on one occasion (R9.2, R9.4). It is a record of something said, not a fact: it never changes
/// <see cref="WorldFacts"/>. A correction or retraction is a new statement that points to the earlier one with
/// <see cref="Supersedes"/>. The earlier statement stays.
/// </summary>
public sealed record Statement
{
    public Statement(
        StatementId id,
        Reference<PersonKind> speaker,
        StatementKind kind,
        IEnumerable<Assertion> content,
        Known<TimeKnown> timeClaimed,
        WorldInstant timeMade,
        Certainty statedCertainty,
        AssertionMode assertionMode,
        StatementId? supersedes = null,
        PniEntryId? permittedBy = null,
        EntityIdentity? occasion = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(speaker);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(timeClaimed);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown statement kind.");
        }

        if (!Enum.IsDefined(statedCertainty))
        {
            throw new ArgumentOutOfRangeException(nameof(statedCertainty), statedCertainty, "Unknown certainty.");
        }

        if (!Enum.IsDefined(assertionMode))
        {
            throw new ArgumentOutOfRangeException(nameof(assertionMode), assertionMode, "Unknown assertion mode.");
        }

        var items = content.ToImmutableArray();
        if (kind == StatementKind.Retraction)
        {
            if (supersedes is null)
            {
                throw new ArgumentException("A retraction must supersede an earlier statement.", nameof(supersedes));
            }

            if (!items.IsEmpty)
            {
                throw new ArgumentException("A retraction carries no new content.", nameof(content));
            }
        }
        else if (items.IsEmpty && assertionMode != AssertionMode.Omission)
        {
            throw new ArgumentException("An assertion needs content unless its mode is Omission.", nameof(content));
        }
        else if (!items.IsEmpty && assertionMode == AssertionMode.Omission)
        {
            throw new ArgumentException("An omission asserts nothing.", nameof(content));
        }

        if (supersedes is not null && supersedes.Equals(id))
        {
            throw new ArgumentException("A statement cannot supersede itself.", nameof(supersedes));
        }

        Id = id;
        Speaker = speaker;
        Kind = kind;
        Content = items;
        TimeClaimed = timeClaimed;
        TimeMade = timeMade;
        StatedCertainty = statedCertainty;
        AssertionMode = assertionMode;
        Supersedes = supersedes;
        PermittedBy = permittedBy;
        Occasion = occasion;
    }

    public StatementId Id { get; }

    public Reference<PersonKind> Speaker { get; }

    public StatementKind Kind { get; }

    public ImmutableArray<Assertion> Content { get; }

    /// <summary>The time the statement claims something happened. A claimed time, not an objective one (R11.1).</summary>
    public Known<TimeKnown> TimeClaimed { get; }

    /// <summary>When the statement was made.</summary>
    public WorldInstant TimeMade { get; }

    public Certainty StatedCertainty { get; }

    /// <summary>Internal evaluation only. Player projections must omit it (R9.11).</summary>
    [NotForPlayerProjection]
    public AssertionMode AssertionMode { get; }

    /// <summary>The earlier statement this one corrects or retracts.</summary>
    public StatementId? Supersedes { get; }

    /// <summary>The Permitted_Narrative_Information entry that allowed this statement (R9.9). Internal.</summary>
    [NotForPlayerProjection]
    public PniEntryId? PermittedBy { get; }

    /// <summary>The interview or communication this statement was made in, where known (provenance, R9.4).</summary>
    public EntityIdentity? Occasion { get; }
}

public enum StatementAppendOutcome
{
    Appended,
    DuplicateId,
    SupersededStatementMissing,
    SupersededStatementHasOtherSpeaker,
    SupersededStatementAlreadySuperseded,

    /// <summary>The superseding statement was made before the statement it supersedes.</summary>
    SupersedesLaterStatement,
}

/// <summary>
/// The append-only record of statements made (R9.4). There is no remove, replace, update or clear operation. A correction
/// is a new statement with a <see cref="Statement.Supersedes"/> link, and both stay with their provenance. Supersede links
/// form linear chains: a statement can be superseded at most once, by the same speaker, and not by an earlier statement.
/// </summary>
public sealed class StatementLog
{
    private readonly List<Statement> _entries = [];
    private readonly Dictionary<StatementId, Statement> _byId = [];
    private readonly Dictionary<StatementId, StatementId> _supersededBy = [];

    public IReadOnlyList<Statement> Entries => _entries.AsReadOnly();

    public int Count => _entries.Count;

    public StatementAppendOutcome Append(Statement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        if (_byId.ContainsKey(statement.Id))
        {
            return StatementAppendOutcome.DuplicateId;
        }

        if (statement.Supersedes is { } target)
        {
            if (!_byId.TryGetValue(target, out var earlier))
            {
                return StatementAppendOutcome.SupersededStatementMissing;
            }

            if (!earlier.Speaker.Equals(statement.Speaker))
            {
                return StatementAppendOutcome.SupersededStatementHasOtherSpeaker;
            }

            if (_supersededBy.ContainsKey(target))
            {
                return StatementAppendOutcome.SupersededStatementAlreadySuperseded;
            }

            if (statement.TimeMade < earlier.TimeMade)
            {
                return StatementAppendOutcome.SupersedesLaterStatement;
            }

            _supersededBy[target] = statement.Id;
        }

        _entries.Add(statement);
        _byId[statement.Id] = statement;
        return StatementAppendOutcome.Appended;
    }

    public Statement? Find(StatementId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _byId.GetValueOrDefault(id);
    }

    /// <summary>The statement that supersedes the given one, or null.</summary>
    public Statement? SupersededBy(StatementId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _supersededBy.TryGetValue(id, out var next) ? _byId[next] : null;
    }

    /// <summary>The whole chain containing the statement, oldest first. Empty when the statement is unknown.</summary>
    public IReadOnlyList<Statement> Chain(StatementId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!_byId.TryGetValue(id, out var start))
        {
            return [];
        }

        var root = start;
        while (root.Supersedes is { } previous)
        {
            root = _byId[previous];
        }

        var chain = new List<Statement> { root };
        while (_supersededBy.TryGetValue(chain[^1].Id, out var next))
        {
            chain.Add(_byId[next]);
        }

        return chain;
    }

    /// <summary>
    /// The statements by a speaker that are not superseded and not retractions, that is, the speaker's standing account.
    /// Superseded statements stay in the log but are not standing.
    /// </summary>
    public IReadOnlyList<Statement> StandingStatementsBy(Reference<PersonKind> speaker)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        return _entries
            .Where(s => s.Speaker.Equals(speaker) && s.Kind == StatementKind.Assertion && !_supersededBy.ContainsKey(s.Id))
            .ToArray();
    }
}
