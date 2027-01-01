using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Dialogue;

// Response meaning (task 3.6 [M02-W03], R38.1 to R38.11, design.md section 9 item 1, ai-design.md 5.2).
//
// A ResponseMeaning is WHAT the interviewee may convey for one question unit, chosen by Game_Core. It is a set of values. It holds no wording: putting a meaning into Swedish is
// the provider's job (R40.1) and its validation is task 3.10. Knowledge, belief, withholding, lying and willingness stay separate inputs of the planner and are never derived from each
// other: this file only names the OUTCOMES.

/// <summary>How the interviewee holds an asserted proposition. Internal: the Player never sees it, and a lie never carries the real holding (see <see cref="AssertionBasis"/>).</summary>
public enum HeldAs
{
    Knowledge,
    Belief,

    /// <summary>The interviewee holds nothing on the proposition. Only an authored exemption (a cover story) permits an assertion of this kind (contracts 3.8).</summary>
    NotHeld,
}

/// <summary>
/// What qualifies one permitted assertion, taken from the interviewee's own holdings and never from <see cref="WorldFacts"/> (R38.5, R9.8): how the person holds it, the source kind,
/// the person it came from where known, the held certainty of a belief, the limitations and the observation time. It also keeps the period that the held content is about
/// (<see cref="AppliesDuring"/>) apart from the time it was acquired (<see cref="AcquiredAt"/>), so the three times of a statement about the past are never merged (R11.13). A realiser must keep these distinctions: an approximate time stays
/// approximate and a reported statement is not turned into an observation (ai-design 3.3). The certainty is the HELD certainty. How it is expressed in the answer (the statement
/// certainty mapping) stays provisional and is decided at task 3.10.
/// <para>For an authored lie the basis is always <see cref="HeldAs.NotHeld"/> with nothing else, so that what the person really holds can never reach the wording through the meaning.</para>
/// </summary>
[NotForPlayerProjection]
public sealed record AssertionBasis(
    Assertion Content,
    AssertionMode Mode,
    HeldAs HeldAs,
    InformationSourceKind? Source,
    EntityId? SourceFrom,
    Certainty? HeldCertainty,
    string? Limitations,
    Known<TimeKnown>? ObservedAt,
    Known<TimeInterval>? AppliesDuring = null,
    Known<TimeKnown>? AcquiredAt = null);

/// <summary>Why a person avoids a topic without an authored refusal text. Internal: the Player-visible effect is the same for every reason, so a refusal never tells which one applies (R38.6).</summary>
public enum AvoidanceReason
{
    /// <summary>An authored entry withholds the topic (mode omission, permission withhold), or one of several applicable entries does.</summary>
    AuthoredWithhold,

    /// <summary>The only entries of the topic are conditional and no condition is satisfied. Observably the same as <see cref="AuthoredWithhold"/>.</summary>
    ConditionNotMet,

    /// <summary>The person holds something on the topic and no entry permits disclosing it. An information entry grants no disclosure permission (contracts 3.11).</summary>
    HoldsWithoutPermission,

    /// <summary>An involved person with no authored account at all (Owner decision 2026-12-30): generic avoidance, never a fabricated account and never automatic ignorance.</summary>
    InvolvedWithoutAccount,
}

/// <summary>Why a unit has no permitted content at all. The realiser then uses a neutral reply that asserts nothing and implies no forgetting, ignorance, hidden subject or changed state (R40.8).</summary>
public enum NoContentReason
{
    /// <summary>
    /// No topic was selected for the question: it matched no topic, or it was ambiguous (<see cref="TopicMatcher"/>), or it asks about something the interviewee has no topic for. All three
    /// look the same, so the reply reveals no hidden entity and no topic.
    /// </summary>
    TopicNotIdentified,

    /// <summary>Several applicable entries of the topic disclose and conflict (<see cref="EntryCompatibility"/>) with no authorised resolution, so nothing is chosen (fail closed). A developer diagnostic names the entries.</summary>
    ConflictingEntries,

    /// <summary>The run-time consistency check of R9.10 (<see cref="PniConsistency"/>) found the entry inconsistent with what the person holds now.</summary>
    InconsistentEntry,

    /// <summary>A generated resident has no exemption path, no lie and no protected assertion (R38.7).</summary>
    GeneratedResidentRestricted,

    /// <summary>The unit does not ask for content (a greeting or another remark).</summary>
    NotAQuestion,

    /// <summary>
    /// The question names a period and the person's entries or holdings of the topic cannot be shown to cover it: the period of what is held is approximate, unknown or missing, or it only
    /// partly overlaps the asked period. Nothing is substituted and nothing is asserted (task 3.9 follow-up B, <see cref="PeriodOfReference"/>). A developer diagnostic names the entries.
    /// </summary>
    PeriodNotResolved,
}

/// <summary>
/// The permitted meaning for one question unit. The set is closed. Everything a model may say follows from exactly one of these, and nothing outside it is permitted (R40.9).
/// </summary>
[NotForPlayerProjection]
public abstract record ResponseMeaning
{
    private protected ResponseMeaning()
    {
    }

    /// <summary>
    /// The person may assert what the applicable authored entries list, with the stated qualifiers, and nothing else. When several entries apply and are COMPATIBLE (see
    /// <see cref="EntryCompatibility"/>), the meaning is their combination with equivalent assertions listed once. Entries that conflict never reach this type.
    /// </summary>
    /// <param name="Entries">The authored entries that this meaning combines, in a fixed order (internal).</param>
    /// <param name="Content">Exactly the assertions of those entries, each once.</param>
    /// <param name="Basis">One qualifier set per assertion, including how it is asserted: observation, belief, report or, for an authored lie, intentionally contrary to belief (internal, R9.11).</param>
    /// <param name="Required">The authored Swedish surface meaning of the assertions: what the answer has to convey. Cooperation never removes it.</param>
    /// <param name="Optional">Authored elaboration. The only content that a low cooperation level may drop (R39.2).</param>
    /// <param name="Unworded">The assertions that have no authored required surface meaning. Task 3.10 uses its authored fallback or a neutral reply for them and never an identifier or a note.</param>
    public sealed record Assert(
        ImmutableArray<PniEntryId> Entries,
        ImmutableArray<Assertion> Content,
        ImmutableArray<AssertionBasis> Basis,
        ImmutableArray<SurfaceFragment> Required,
        ImmutableArray<SurfaceFragment> Optional,
        ImmutableArray<Assertion> Unworded) : ResponseMeaning;

    /// <summary>
    /// The person declines or avoids the topic. It may acknowledge the topic that the Player introduced and nothing more: it never confirms or denies, never implies that hidden
    /// information exists, never gives a reason that defines a fact and never states ignorance (corpus WH, SW-04). It defines no case-relevant fact (R38.11).
    /// </summary>
    public sealed record Avoid(AvoidanceReason Reason) : ResponseMeaning;

    /// <summary>
    /// The person holds nothing on the topic and nothing suggests otherwise. The person may say in character that there is nothing to tell about it (R38.2). It is never a negative
    /// observation, a denial, a claim of having forgotten or a claim that nothing happened (corpus UF-03, GR-01).
    /// </summary>
    public sealed record HasNothingToTell : ResponseMeaning;

    /// <summary>
    /// The Player made a claim, an accusation or read out a note. It is conversation material: the person neither confirms nor denies it (R37.7). Hearing it may be recorded, at the commit of
    /// task 3.10 only, as "the Player made this claim" with its provenance (<see cref="ConversationAcquisition.RecordPlayerClaim"/>). That record establishes nothing else: no alleged
    /// third-party statement was made because of it, and the person acquires no knowledge, no belief and no objective fact from it.
    /// </summary>
    public sealed record ClaimReceived : ResponseMeaning;

    /// <summary>The unit needs a clarification first (task 3.5). The meaning is the request, carrying the Player's own words and no candidates.</summary>
    public sealed record Clarify(ClarificationMeaning Clarification) : ResponseMeaning;

    /// <summary>Nothing may be asserted for this unit. See <see cref="NoContentReason"/>.</summary>
    public sealed record NoContent(NoContentReason Reason) : ResponseMeaning;
}
