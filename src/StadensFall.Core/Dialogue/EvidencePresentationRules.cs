using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Core.Dialogue;

/// <summary>Whether something may be shown to the interviewee of an interview (task 3.5, R37.2, R37.8, R24.6).</summary>
public enum PresentationCheck
{
    /// <summary>The item exists in the investigation as the Player's own and may be shown to the interviewee.</summary>
    Allowed,

    /// <summary>The recipient is not the interviewee. An interview has exactly one interviewee.</summary>
    NotTheInterviewee,

    /// <summary>There is no acquired record with that identity in the active investigation. Reading a source, a document that was only remembered, a note and an unknown identity all end here, in the same way.</summary>
    RecordNotAcquired,

    /// <summary>The statement does not exist, or the Player has not legitimately heard or acquired it. The two are not told apart.</summary>
    StatementNotKnown,
}

/// <summary>
/// The presentation rule of an interview (R37.8, R24.6, OD-32): evidence is shown only if it is an <see cref="AcquiredRecord"/> of the active investigation, or a statement that
/// the Player has legitimately heard or acquired. There is deliberately no overload for a personal note: a note is something the Player says, conversation material that
/// the interviewee treats as the Player's claim (R37.7), and it can never be shown as evidence, whatever it links to. A note's own identity is not a record identity, so
/// passing one is <see cref="PresentationCheck.RecordNotAcquired"/>.
/// <para>
/// These checks decide nothing about what the interviewee does with what is shown (task 3.6) and record nothing. The act is recorded by the existing <c>PresentRecord</c> and
/// <c>PresentStatement</c> commands, which apply the same existence rules, so the two cannot disagree about what is presentable.
/// </para>
/// </summary>
public static class EvidencePresentationRules
{
    public static PresentationCheck CheckRecord(InterviewSession session, Reference<PersonKind> to, RecordId record, InvestigationState investigation)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(investigation);
        if (!to.Equals(session.Interviewee))
        {
            return PresentationCheck.NotTheInterviewee;
        }

        return investigation.FindRecord(record) is null ? PresentationCheck.RecordNotAcquired : PresentationCheck.Allowed;
    }

    public static PresentationCheck CheckStatement(InterviewSession session, Reference<PersonKind> to, StatementId statement, PlayerKnownStatements known, StatementLog statements)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(statements);
        if (!to.Equals(session.Interviewee))
        {
            return PresentationCheck.NotTheInterviewee;
        }

        return known.Knows(statement) && statements.Find(statement) is not null ? PresentationCheck.Allowed : PresentationCheck.StatementNotKnown;
    }
}
