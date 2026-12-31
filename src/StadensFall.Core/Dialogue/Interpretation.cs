using System.Collections.Immutable;

namespace StadensFall.Core.Dialogue;

// Question interpretation types (task 3.5 [M02-W02], R37.1 to R37.7, design.md section 9 items 2, 3 and 12, ai-design.md 5.1 and 7.2).
//
// Two layers, kept apart on purpose:
//   * Proposed*   what a model SAID. Untrusted text-level data. Nothing in it is state, knowledge or permission.
//   * Validated*  what the engine ACCEPTED after checking the proposal against the bounded permitted context. Only this is used further.
// The provider's InterpretedQuestion (Application layer) is the raw model text. The design name "InterpretedQuestion" for the validated structure is ValidatedInterpretation here.

/// <summary>What kind of utterance a unit is. The set is closed and carries no gameplay meaning except R37.7: nothing the Player asserts is ever knowledge of the interviewee.</summary>
public enum UnitIntent
{
    /// <summary>The Player asks for information.</summary>
    Question,

    /// <summary>The Player states a claim, an accusation, a quotation or the content of a note. It is conversation material and grants the interviewee nothing (R37.7, R24.6).</summary>
    Assertion,

    /// <summary>A greeting or any other remark that is neither a question nor a claim.</summary>
    Other,
}

/// <summary>How a mention in the Player's text refers to something. The engine treats the kinds differently: a name is matched by the engine, a pronoun needs the interview's own focus.</summary>
public enum ReferenceHow
{
    /// <summary>A proper name. The engine itself checks the name against the permitted entries.</summary>
    Named,

    /// <summary>A description such as "kvittot" or "hotellägaren". Only membership in the permitted context is checked.</summary>
    Descriptive,

    /// <summary>A pronoun or a place word such as "honom" or "där". It resolves only to something that the interview itself has recently referred to.</summary>
    Pronoun,

    /// <summary>"du" or "ni": the interviewee. Needs no mention.</summary>
    Addressee,

    /// <summary>The referent is left out ("Hur dags var det?"). Resolved like a pronoun.</summary>
    Elided,
}

/// <summary>One reference as the model proposed it. Untrusted.</summary>
/// <param name="Mention">The words of the Player's text that refer to it. Required except for an addressee or an elided referent.</param>
/// <param name="How">How the mention refers.</param>
/// <param name="Handle">The context handle the model chose, or null when it found none.</param>
/// <param name="Candidates">Further handles the model considered. Two or more distinct valid handles make the reference ambiguous.</param>
public sealed record ProposedReference(string? Mention, ReferenceHow How, string? Handle, IReadOnlyList<string> Candidates);

/// <summary>One unit as the model proposed it. Untrusted.</summary>
/// <param name="Span">The part of the Player's text that this unit is. It must be found in that text.</param>
/// <param name="Intent">What kind of utterance it is.</param>
/// <param name="Clear">False when the model could not tell what is asked. The model can only add caution this way and never remove any.</param>
/// <param name="ContinuesPending">True when the unit answers the clarification that the interviewee asked for the turn before.</param>
/// <param name="Time">The words of a time reference ("vid åttatiden"), or null. It is carried as the Player's words and is not parsed.</param>
/// <param name="References">The entity and evidence references of the unit.</param>
public sealed record ProposedUnit(string Span, UnitIntent Intent, bool Clear, bool ContinuesPending, string? Time, IReadOnlyList<ProposedReference> References);

/// <summary>The whole model proposal for one Player text. Untrusted.</summary>
public sealed record ProposedInterpretation(IReadOnlyList<ProposedUnit> Units);

/// <summary>How a validated reference came out. A model can never make a reference more resolved than the engine's own checks allow.</summary>
public enum ReferenceStatus
{
    /// <summary>It points at something in the permitted context.</summary>
    Resolved,

    /// <summary>Nothing in the permitted context matches. An unknown name, an unacquired document, a made-up or hidden person all end here, in the same way. It is never resolved from hidden truth (R37.3).</summary>
    Unknown,

    /// <summary>More than one permitted entry fits, so the Player must say which is meant.</summary>
    Ambiguous,

    /// <summary>A pronoun or an elided referent that the interview itself gives no referent for, so the Player must say what is meant.</summary>
    Unresolved,
}

/// <summary>One reference after validation.</summary>
/// <param name="Mention">The Player's words for it, or null.</param>
/// <param name="How">How it refers.</param>
/// <param name="Status">The validated outcome.</param>
/// <param name="Target">The permitted thing it points at when <see cref="ReferenceStatus.Resolved"/>, otherwise null.</param>
public sealed record ResolvedReference(string? Mention, ReferenceHow How, ReferenceStatus Status, Referent? Target);

/// <summary>Why a material ambiguity needs a clarification.</summary>
public enum ClarificationReason
{
    /// <summary>A name or description that fits more than one permitted entry.</summary>
    AmbiguousReference,

    /// <summary>A pronoun or elided referent with no referent in the interview.</summary>
    UnresolvedReference,

    /// <summary>The model could not tell what is asked.</summary>
    UnclearRequest,
}

/// <summary>
/// The meaning of a clarification request (task 3.5). It is a meaning and not wording: realising it in the interviewee's own voice is task 3.10, and the wording of the
/// reply is never decided here. It holds the unit and the Player's own words only. It never lists candidates, so it cannot hint at hidden or case-relevant persons.
/// </summary>
/// <param name="UnitIndex">The unit that needs the clarification.</param>
/// <param name="Reason">Why.</param>
/// <param name="Mention">The Player's words that are unclear, or null.</param>
public sealed record ClarificationMeaning(int UnitIndex, ClarificationReason Reason, string? Mention);

/// <summary>One statement or question unit after validation (R37.5). Each unit is later subject to its own knowledge and disclosure rules (task 3.6).</summary>
public sealed record QuestionUnit
{
    public QuestionUnit(
        int index,
        string span,
        UnitIntent intent,
        IEnumerable<ResolvedReference> references,
        string? time,
        string? continuesSpan,
        ClarificationMeaning? clarification)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(span);
        ArgumentNullException.ThrowIfNull(references);
        Index = index;
        Span = span;
        Intent = intent;
        References = [.. references];
        Time = time;
        ContinuesSpan = continuesSpan;
        Clarification = clarification;
    }

    public int Index { get; }

    /// <summary>The unit's words as the model quoted them. They were checked against the Player's text.</summary>
    public string Span { get; }

    public UnitIntent Intent { get; }

    public ImmutableArray<ResolvedReference> References { get; }

    /// <summary>The Player's words for a time reference, unparsed so that the precision the Player used is kept. Null when there is none.</summary>
    public string? Time { get; }

    /// <summary>When this unit answered a clarification: the words of the unit that was clarified. Taken from the interview's own record and never from the model.</summary>
    public string? ContinuesSpan { get; }

    /// <summary>Set when this unit must be clarified before it is answered. Null otherwise.</summary>
    public ClarificationMeaning? Clarification { get; }

    /// <summary>The permitted things that this unit refers to.</summary>
    public IEnumerable<Referent> ResolvedReferents => References.Where(r => r.Status == ReferenceStatus.Resolved).Select(r => r.Target!);
}

/// <summary>
/// The engine's validated reading of one Player text: statement or question units, their resolved references and, where a material ambiguity remains, a clarification
/// need. It is built only by <see cref="InterpretationValidator"/> from a model proposal and the bounded permitted context. It is a set of values. It changes no knowledge, no
/// statement and no investigation state (R37.7), and it is not a transcript entry (task 3.10).
/// </summary>
public sealed record ValidatedInterpretation
{
    public ValidatedInterpretation(string playerText, IEnumerable<QuestionUnit> units)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playerText);
        ArgumentNullException.ThrowIfNull(units);
        PlayerText = playerText;
        Units = [.. units];
        if (Units.IsEmpty)
        {
            throw new ArgumentException("An interpretation has at least one unit.", nameof(units));
        }
    }

    /// <summary>The Player's text exactly as typed.</summary>
    public string PlayerText { get; }

    public ImmutableArray<QuestionUnit> Units { get; }

    /// <summary>The first clarification that is needed, or null when every unit can be answered as it stands. Whether the units without a need are answered meanwhile is task 3.10.</summary>
    public ClarificationMeaning? Clarification => Units.Select(u => u.Clarification).FirstOrDefault(c => c is not null);

    public bool NeedsClarification => Clarification is not null;
}

/// <summary>Why a model proposal could not be used at all. Nothing is guessed in its place (R36.3).</summary>
public enum UnusableReason
{
    /// <summary>The model output was not the agreed structure.</summary>
    MalformedProposal,
    NoUnits,
    TooManyUnits,
    TooManyReferences,
    EmptyUnit,
    MentionMissing,
    UndefinedValue,

    /// <summary>A unit quoted words that the Player did not write.</summary>
    UnitNotFromPlayerText,

    /// <summary>A mention or time reference quoted words that the Player did not write.</summary>
    CitedTextNotFromPlayerText,

    /// <summary>A unit claimed to continue a clarification, and none is pending.</summary>
    ContinuationWithoutPendingClarification,

    MoreThanOneContinuation,
}

/// <summary>The outcome of validating a proposal.</summary>
public abstract record InterpretationValidation
{
    private protected InterpretationValidation()
    {
    }

    public sealed record Valid(ValidatedInterpretation Interpretation) : InterpretationValidation;

    public sealed record Unusable(UnusableReason Reason) : InterpretationValidation;
}
