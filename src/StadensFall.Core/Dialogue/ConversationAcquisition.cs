using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;

namespace StadensFall.Core.Dialogue;

// Authorised acquisition through conversation (task 3.6, Owner clarification 2026-12-22 for Property 2; content contracts 3.8 last bullet).
//
// The clarification says: a resident who is told something in a permitted conversation may acquire knowledge or belief THAT THE STATEMENT WAS MADE, per the resident's belief rules, recorded
// with its source. The statement's meaning never becomes an objective fact, and the resident cannot repeat it as known unless the acquisition rules permit it.
//
// WHAT IS IMPLEMENTED (Option B of the corpus, section 6: "at most the belief that the statement was made"):
//   * The only way in is a statement that exists in the statement log, that the Player has legitimately heard or acquired, and that is told to the one interviewee of the interview.
//     That is exactly the presentation rule of R37.8 (EvidencePresentationRules.CheckStatement), so the two cannot disagree.
//   * What is stored is a HeardStatement: that statement S, made by person X, reached this person by communication at time T on occasion O. It is a record about a speech act. It holds no
//     proposition and no polarity, so it is not a KnowledgeEntry or a BeliefEntry, it cannot support or contradict a proposition and it never touches WorldFacts.
//   * Nothing in this API takes a note, a record or a proposition, and a Player assertion never becomes a statement, a holding or a fact (R37.7, R24.6). Hearing a Player CLAIM is recorded
//     separately (HeardClaim, Owner decision 2026-12-31): only that the Player made it, with its provenance. It does not establish that an alleged third-party statement was made and
//     grants no knowledge, belief or objective truth. A presented record is perceived in the session only and is never acquired (corpus PE, UE; R39.3).
//   * Both records are made only at the single commit of an accepted turn (task 3.10), never by planning, retries or discarded responses.
//
// WHAT IS NOT DEFINED (open Owner question, the 3.6 report): the resident's "belief rules", that is, whether and when being told that X said Y makes the resident believe Y. No such rule
// exists in the approved documents, so none is implemented: hearing a statement never creates a belief in its content. The planner does not read HeardStatements, so an acquisition never
// widens what the person may say (R38.9). A rule that lets it do so needs the Owner's decision first.

/// <summary>That a statement was made, and how this person came to learn it. Not a belief in what the statement says.</summary>
[NotForPlayerProjection]
public sealed record HeardStatement(StatementId Statement, Reference<PersonKind> Speaker, InformationSource Source, EntityIdentity? Occasion);

public enum AcquisitionOutcome
{
    /// <summary>Recorded.</summary>
    Acquired,

    /// <summary>The recipient is not the interviewee of the interview. An interview has exactly one interviewee.</summary>
    NotTheInterviewee,

    /// <summary>The statement does not exist or the Player has not legitimately heard or acquired it. The two are not told apart.</summary>
    StatementNotKnown,

    /// <summary>The recipient made the statement. The person already knows what was said, and being told adds nothing.</summary>
    OwnStatement,

    /// <summary>The person has already learned that this statement was made. Nothing is added.</summary>
    AlreadyHeard,
}

/// <summary>What each person has learned about statements through permitted conversations, with the source of each. Append-only, like the statement log it refers to.</summary>
[NotForPlayerProjection]
public sealed class HeardStatements
{
    private readonly List<(Reference<PersonKind> Person, HeardStatement Heard)> _entries = [];

    public int Count => _entries.Count;

    public ImmutableArray<HeardStatement> For(Reference<PersonKind> person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return [.. _entries.Where(e => e.Person.Equals(person)).Select(e => e.Heard)];
    }

    public bool Has(Reference<PersonKind> person, StatementId statement)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(statement);
        return _entries.Any(e => e.Person.Equals(person) && e.Heard.Statement.Equals(statement));
    }

    internal void Add(Reference<PersonKind> person, HeardStatement heard) => _entries.Add((person, heard));
}

/// <summary>Where a heard claim came from. Only the Player can make one in an interview.</summary>
public enum ClaimOrigin
{
    /// <summary>The Player said it in an interview. This is the only provenance: it says who made the claim, never that the claim is true.</summary>
    PlayerInInterview,
}

/// <summary>
/// That the Player made a claim to this person, with its provenance (Owner decision 2026-12-31). It records a speech act of the Player. It does NOT establish that an alleged third-party
/// statement was actually made, grants no knowledge, no belief and no objective truth, holds no proposition and no polarity, and cannot support or contradict anything. The things that the
/// claim mentions are what the Player's words referred to, kept so that the record is complete. They are not facts.
/// </summary>
/// <param name="Recipient">The interviewee who heard it.</param>
/// <param name="Words">The Player's words of the unit, as validated.</param>
/// <param name="Mentioned">What the Player's words referred to, as resolved by the interpretation validator.</param>
/// <param name="Origin">Who made the claim.</param>
/// <param name="HeardAt">When it was heard.</param>
/// <param name="Occasion">The interview or event it was made in, when known.</param>
[NotForPlayerProjection]
public sealed record HeardClaim(Reference<PersonKind> Recipient, string Words, ImmutableArray<Referent> Mentioned, ClaimOrigin Origin, WorldInstant HeardAt, EntityIdentity? Occasion);

public enum ClaimRecordOutcome
{
    /// <summary>Recorded.</summary>
    Recorded,

    /// <summary>The recipient is not the interviewee of the interview.</summary>
    NotTheInterviewee,

    /// <summary>The unit is not a Player assertion, or it still needs a clarification and was therefore not heard as a claim.</summary>
    NotAClaim,

    /// <summary>The same claim was already recorded for the same occasion (a repeated commit adds nothing).</summary>
    AlreadyRecorded,
}

/// <summary>What each person has heard the Player claim. Append-only. Never read by the planner and never a holding.</summary>
[NotForPlayerProjection]
public sealed class HeardClaims
{
    private readonly List<HeardClaim> _claims = [];

    public int Count => _claims.Count;

    public ImmutableArray<HeardClaim> For(Reference<PersonKind> person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return [.. _claims.Where(c => c.Recipient.Equals(person))];
    }

    internal bool Has(HeardClaim claim) => _claims.Any(c => c.Recipient.Equals(claim.Recipient) && c.Words == claim.Words && Equals(c.Occasion, claim.Occasion) && c.HeardAt.Equals(claim.HeardAt));

    internal void Add(HeardClaim claim) => _claims.Add(claim);
}

public static class ConversationAcquisition
{
    /// <summary>
    /// Records that the interviewee heard the Player make a claim (a unit of intent <see cref="UnitIntent.Assertion"/>). Task 3.10 calls this at the single commit of an accepted turn
    /// and nowhere else: planning, interpretation, retries and discarded responses never record a claim. Changes <paramref name="claims"/> and nothing else: no knowledge, no belief, no
    /// world fact, no statement, no record, and no <see cref="HeardStatements"/> entry (a claim that mentions a statement never proves that it was made).
    /// </summary>
    public static ClaimRecordOutcome RecordPlayerClaim(
        InterviewSession session,
        Reference<PersonKind> recipient,
        QuestionUnit unit,
        HeardClaims claims,
        WorldInstant when,
        EntityIdentity? occasion = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(claims);
        if (!session.Interviewee.Equals(recipient))
        {
            return ClaimRecordOutcome.NotTheInterviewee;
        }

        if (unit.Intent != UnitIntent.Assertion || unit.Clarification is not null)
        {
            return ClaimRecordOutcome.NotAClaim;
        }

        var claim = new HeardClaim(recipient, unit.Span, [.. unit.ResolvedReferents], ClaimOrigin.PlayerInInterview, when, occasion);
        if (claims.Has(claim))
        {
            return ClaimRecordOutcome.AlreadyRecorded;
        }

        claims.Add(claim);
        return ClaimRecordOutcome.Recorded;
    }

    /// <summary>
    /// Records that the interviewee has been told that a statement was made, when the telling is permitted. The act of telling is the Player presenting a statement in the interview.
    /// Changes <paramref name="heard"/> and nothing else: no knowledge, no belief, no world fact, no statement, no record.
    /// </summary>
    public static AcquisitionOutcome Acquire(
        InterviewSession session,
        Reference<PersonKind> recipient,
        StatementId statement,
        PlayerKnownStatements known,
        StatementLog statements,
        HeardStatements heard,
        WorldInstant when,
        EntityIdentity? occasion = null)
    {
        ArgumentNullException.ThrowIfNull(heard);
        switch (EvidencePresentationRules.CheckStatement(session, recipient, statement, known, statements))
        {
            case PresentationCheck.NotTheInterviewee:
                return AcquisitionOutcome.NotTheInterviewee;
            case PresentationCheck.Allowed:
                break;
            default:
                return AcquisitionOutcome.StatementNotKnown;
        }

        var made = statements.Find(statement)!;
        if (made.Speaker.Equals(recipient))
        {
            return AcquisitionOutcome.OwnStatement;
        }

        if (heard.Has(recipient, statement))
        {
            return AcquisitionOutcome.AlreadyHeard;
        }

        var source = new InformationSource(InformationSourceKind.Communication, Known.Of(new TimeKnown(when, when)));
        heard.Add(recipient, new HeardStatement(statement, made.Speaker, source, occasion));
        return AcquisitionOutcome.Acquired;
    }
}
