using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;

namespace StadensFall.Core.Dialogue;

// The interview state that the single commit of task 3.10 changes (R40.6, R40.7, R42.1 to R42.3, R39.1). It holds no rule: the rules are the planner, the validator and the commit handler.

/// <summary>How a delivered answer of one unit came about. Internal: the Player sees the text and never this.</summary>
public enum DeliveryKind
{
    /// <summary>Wording proposed by the provider that passed the semantic validator.</summary>
    ProviderWording,

    /// <summary>The authored required fragments of an assertion meaning (and the shaped optional elaboration). Deterministic, no model.</summary>
    AuthoredFragments,

    /// <summary>The deterministic clarification request of a clarification meaning.</summary>
    Clarification,

    /// <summary>The fixed neutral phrase of a meaning that asserts nothing.</summary>
    NeutralResponse,
}

/// <summary>The answer of one unit exactly as it was delivered to the Player.</summary>
/// <param name="UnitIndex">The unit of the plan.</param>
/// <param name="Kind">How the text came about.</param>
/// <param name="Text">The text exactly as delivered. It is stored as it is (R42.2).</param>
[NotForPlayerProjection]
public sealed record DeliveredUnit(int UnitIndex, DeliveryKind Kind, string Text);

/// <summary>
/// The stated certainty of a statement: the certainty EXPRESSED BY THE SPEAKER (R9.13), never the objective truth of what is asserted. Owner decision 2027-01-01 (option B): an entry may author
/// it (<see cref="PniEntry.StatedCertainty"/>). The default source reads it, and the provisional default <see cref="MeaningIndependentCertainty.Default"/> applies only where nothing is authored. It is
/// never derived from the assertion mode or from whether the assertion is true or false, so a lie carries no indicator of being one.
/// </summary>
public interface IStatedCertaintySource
{
    Certainty For(PniEntry entry);
}

/// <summary>The recorded provisional default (<see cref="Default"/>) for every entry that authors no certainty, and the no-authored-value baseline: this source ignores what an entry authors.</summary>
public sealed class MeaningIndependentCertainty : IStatedCertaintySource
{
    public const Certainty Default = Certainty.Medium;

    public static MeaningIndependentCertainty Instance { get; } = new();

    private MeaningIndependentCertainty()
    {
    }

    public Certainty For(PniEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Default;
    }
}

/// <summary>
/// The session's source (Owner decision 2027-01-01, option B): the certainty that the entry authors as expressed by the speaker, or the provisional default (<see cref="MeaningIndependentCertainty.Default"/>)
/// where nothing is authored. It reads the authored member only: not the assertion mode, not the polarity, not whether the entry is a lie, and nothing about the truth of the assertion. It adds or removes
/// no qualifier of the authored wording: the certainty is only what is recorded in the statement.
/// </summary>
public sealed class AuthoredStatedCertainty : IStatedCertaintySource
{
    public static AuthoredStatedCertainty Instance { get; } = new();

    private AuthoredStatedCertainty()
    {
    }

    public Certainty For(PniEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.StatedCertainty ?? MeaningIndependentCertainty.Default;
    }
}

/// <summary>
/// One unit of a committed turn in the transcript. The statement identifiers and the permitted entries are INTERNAL references that keep the record complete (R42.1 "permitted semantic
/// references"). No Player projection carries them (R42.4).
/// </summary>
[NotForPlayerProjection]
public sealed record TranscriptUnit(int UnitIndex, string PlayerWords, string DeliveredText, DeliveryKind Kind, ImmutableArray<PniEntryId> PermittedBy, PropositionId? Topic, ImmutableArray<StatementId> Statements);

/// <summary>One committed turn of an interview: what the Player said and what was delivered, exactly (R42.1, R42.2).</summary>
[NotForPlayerProjection]
public sealed record TranscriptTurn(
    TurnCommitId Turn,
    Reference<PersonKind> Interviewee,
    WorldInstant At,
    string PlayerText,
    ImmutableArray<TranscriptUnit> Units,
    ImmutableArray<RecordId> PresentedRecords,
    ImmutableArray<StatementId> PresentedStatements,
    EntityIdentity? Occasion);

/// <summary>An immutable copy of the committed turns. It is the domain form of "the transcript as saved": restoring it gives the same turns and generates nothing (R42.3).</summary>
[NotForPlayerProjection]
public sealed record TranscriptSnapshot(ImmutableArray<TranscriptTurn> Turns);

/// <summary>
/// The transcripts of the interviews (R42.1 to R42.3). Append-only: there is no replace, summarise or regenerate operation, so an accepted answer stays exactly as delivered. The only writer is
/// the commit of an accepted turn.
/// </summary>
[NotForPlayerProjection]
public sealed class InterviewTranscripts
{
    private readonly List<TranscriptTurn> _turns = [];

    public IReadOnlyList<TranscriptTurn> Turns => _turns.AsReadOnly();

    public IReadOnlyList<TranscriptTurn> For(Reference<PersonKind> interviewee)
    {
        ArgumentNullException.ThrowIfNull(interviewee);
        return [.. _turns.Where(t => t.Interviewee.Equals(interviewee))];
    }

    public void Append(TranscriptTurn turn) => _turns.Add(turn);

    public TranscriptSnapshot Snapshot() => new([.. _turns]);

    /// <summary>The transcripts of a snapshot. Nothing is generated, summarised or corrected.</summary>
    public static InterviewTranscripts Restore(TranscriptSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var restored = new InterviewTranscripts();
        restored._turns.AddRange(snapshot.Turns);
        return restored;
    }
}

/// <summary>What a committed turn changed. Kept so that committing the same turn again returns the same result and changes nothing (R40.6).</summary>
[NotForPlayerProjection]
public sealed record CommittedTurn(ImmutableArray<StatementId> NewStatements);

/// <summary>
/// Everything that an accepted interview turn can change besides the statement log, the known statements and the investigation: the interpersonal state of each interviewee, the claims heard,
/// what the interviewees were told, the interview sessions and the transcripts. The ONLY writer is the handler of <c>CommitInterviewTurn</c> inside the serialised session call. A save must capture
/// it and a restore must replace it (persistence is task 4.4).
/// </summary>
[NotForPlayerProjection]
public sealed class InterviewState
{
    private readonly Dictionary<Reference<PersonKind>, InterviewSession> _sessions = [];
    private readonly Dictionary<TurnCommitId, CommittedTurn> _committed = [];

    public InterviewState(InterpersonalStates? interpersonal = null, ApproachTable? approaches = null, InterviewTranscripts? transcripts = null)
    {
        Interpersonal = interpersonal ?? new InterpersonalStates();
        Approaches = approaches ?? ApproachTable.Provisional;
        Transcripts = transcripts ?? new InterviewTranscripts();
    }

    public InterpersonalStates Interpersonal { get; }

    /// <summary>The provisional approach table (Owner decision 2026-12-31). Replaceable data.</summary>
    public ApproachTable Approaches { get; }

    public HeardClaims Claims { get; } = new();

    public HeardStatements Heard { get; } = new();

    public InterviewTranscripts Transcripts { get; }

    /// <summary>The interview with a person. One interviewee per interview: a session is never shared.</summary>
    public InterviewSession SessionFor(Reference<PersonKind> interviewee)
    {
        ArgumentNullException.ThrowIfNull(interviewee);
        if (!_sessions.TryGetValue(interviewee, out var session))
        {
            session = new InterviewSession(interviewee);
            _sessions[interviewee] = session;
        }

        return session;
    }

    public CommittedTurn? Committed(TurnCommitId turn) => _committed.GetValueOrDefault(turn);

    public void MarkCommitted(TurnCommitId turn, CommittedTurn result) => _committed[turn] = result;
}
