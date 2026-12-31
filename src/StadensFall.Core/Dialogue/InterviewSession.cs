using StadensFall.Core.Identity;

namespace StadensFall.Core.Dialogue;

/// <summary>A clarification that the interviewee asked for and that the next Player turn may answer.</summary>
/// <param name="PlayerText">The Player's text that needed the clarification.</param>
/// <param name="UnitIndex">The unit of that text.</param>
/// <param name="UnitSpan">The words of that unit.</param>
/// <param name="Reason">Why it was needed.</param>
public sealed record PendingClarification(string PlayerText, int UnitIndex, string UnitSpan, ClarificationReason Reason);

/// <summary>
/// One interview, with exactly one interviewee (task 3.5, R37.2, design.md section 9 item 2). The interviewee is fixed when the session is created and no member changes it.
/// Other people named in questions are references, resolved against the permitted context. They never join the interview, and nothing that is remembered here is shared with
/// another interview, so each interviewee's turns and focus stay separate even when questions refer to other people.
/// <para>
/// What the session remembers is only what a follow-up needs to be understood: the last few Player texts, what the interview recently referred to (the focus) and a pending
/// clarification. It is not the transcript: transcripts, delivered answers and the single commit are task 3.10, and the stale-result stamp is task 3.13. Nothing is
/// remembered until the caller says that a turn was accepted (<see cref="RememberTurn"/>), so a discarded interpretation leaves no trace. Not thread-safe: the interview
/// orchestrator serialises its use.
/// </para>
/// </summary>
public sealed class InterviewSession
{
    private readonly List<string> _recentTexts = [];
    private readonly List<Referent> _focus = [];

    public InterviewSession(Reference<PersonKind> interviewee)
    {
        ArgumentNullException.ThrowIfNull(interviewee);
        Interviewee = interviewee;
    }

    /// <summary>The one person this interview is with. It never changes.</summary>
    public Reference<PersonKind> Interviewee { get; }

    /// <summary>The last few Player texts of this interview that were accepted, oldest first. At most <see cref="InterpretationLimits.MaxRememberedTexts"/>.</summary>
    public IReadOnlyList<string> RecentPlayerTexts => _recentTexts.AsReadOnly();

    /// <summary>What this interview recently referred to, most recent first. Pronouns and ellipsis resolve only to something in this list.</summary>
    public IReadOnlyList<Referent> Focus => _focus.AsReadOnly();

    /// <summary>The clarification that the next turn may answer, or null.</summary>
    public PendingClarification? Pending { get; private set; }

    /// <summary>
    /// Remembers an accepted Player turn: its text, the permitted things it resolved to (they become the focus) and, if it needed a clarification, that clarification. A
    /// pending clarification that this turn did not need is dropped, so a clarification is answered by the very next turn or not at all. Only <see cref="ReferenceStatus.Resolved"/>
    /// references enter the focus, and the interviewee never does (it is addressed as "du").
    /// </summary>
    public void RememberTurn(ValidatedInterpretation turn)
    {
        ArgumentNullException.ThrowIfNull(turn);
        _recentTexts.Add(turn.PlayerText);
        while (_recentTexts.Count > InterpretationLimits.MaxRememberedTexts)
        {
            _recentTexts.RemoveAt(0);
        }

        foreach (var unit in turn.Units)
        {
            foreach (var referent in unit.ResolvedReferents)
            {
                Touch(referent);
            }
        }

        Pending = turn.Clarification is { } c
            ? new PendingClarification(turn.PlayerText, c.UnitIndex, turn.Units[c.UnitIndex].Span, c.Reason)
            : null;
    }

    /// <summary>
    /// Remembers what a delivered answer referred to, so that a follow-up like "Såg du honom också?" can mean a person that the answer named. The caller (task 3.10) passes the
    /// referents of the committed answer meaning. Nothing here decides what an answer may say.
    /// </summary>
    public void RememberAnswerReferents(IEnumerable<Referent> referents)
    {
        ArgumentNullException.ThrowIfNull(referents);
        foreach (var referent in referents.Reverse())
        {
            Touch(referent);
        }
    }

    private void Touch(Referent referent)
    {
        if (referent is Referent.OfPerson person && person.Person.Equals(Interviewee))
        {
            return;
        }

        _focus.Remove(referent);
        _focus.Insert(0, referent);
        if (_focus.Count > InterpretationLimits.MaxFocus)
        {
            _focus.RemoveAt(_focus.Count - 1);
        }
    }
}
