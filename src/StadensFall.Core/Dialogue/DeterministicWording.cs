using System.Collections.Immutable;
using StadensFall.Core.Information;

namespace StadensFall.Core.Dialogue;

// Deterministic Swedish wording that needs no model (task 3.10 [M02-W04], R40.3, R40.8, R38.13, R40.13).
//
// It has two uses. (1) The fixed neutral phrases are the AUTHORISED RUNS of every meaning that asserts nothing: a candidate for such a meaning passes the validator only if it is made of these
// phrases, function words and the Player's own words. (2) They are the fallback text when no valid provider wording exists.
//
// PROVISIONAL (Owner questions in the tracker, "Task 3.10"). The contracts say that a neutral permitted response exists and what it must not do (no confirmation, no denial, no hint of hidden
// information, no ignorance, no forgetting, no changed character state), not how it sounds. The phrases below are the most conservative wording that meets those constraints. The wording is
// engine text, not authored content, and the Owner decides whether it stays engine text or becomes authored per character.

/// <summary>An honest technical or content limitation that is shown as a system state and never in the character's voice (R38.13, R41.3). Nothing is delivered and nothing is committed for it.</summary>
public enum TechnicalState
{
    /// <summary>The local provider is unavailable, timed out, was cancelled or was refused. Nothing was fabricated.</summary>
    ProviderUnavailable,

    /// <summary>The provider answered but no answer passed validation and no authored wording exists for the permitted meaning (or the reply was unusable and no fallback exists).</summary>
    NoValidAnswer,

    /// <summary>The permitted meaning has no authored wording (content limitation). The answer is never invented and never presented as the character's ignorance.</summary>
    ContentLimitation,

    /// <summary>
    /// The content allows no valid response to this question now (task 3.12, Owner decision 2027-01-01): applicable entries conflict, an entry is inconsistent with what the person holds, a generated
    /// resident may not answer it, or the asked period cannot be shown to be covered and no authored wording expresses the limitation. It is a neutral, recoverable failure of the engine: it does not ask
    /// the Player to rephrase (the question was not unclear), it does not imply forgetting or ignorance, and it is never in the character's voice. Nothing is delivered and nothing is committed for it.
    /// </summary>
    NoValidResponse,
}

public static class DeterministicWording
{
    public const string Decline = "Det vill jag helst inte prata om just nu.";

    public const string NothingToTell = "Jag har inget särskilt att berätta om det.";

    public const string Acknowledge = "Jag hör vad du säger.";

    public const string NotUnderstood = "Jag förstår inte riktigt vad du undrar över. Kan du ställa frågan på ett annat sätt?";

    public const string Listening = "Jag lyssnar.";

    public const string Greeting = "Hej.";

    public const string ClarifyUnclear = "Jag förstår inte riktigt vad du menar. Kan du förklara lite tydligare?";

    /// <summary>The Swedish system text of a technical state. Engine text, never the character's voice.</summary>
    public static string SystemText(TechnicalState state) => state switch
    {
        TechnicalState.ProviderUnavailable => "Svaret kan inte hämtas just nu. Försök igen om en stund.",
        TechnicalState.NoValidAnswer => "Något gick fel med svaret. Det sparades inte. Försök igen.",
        TechnicalState.ContentLimitation => "Det finns inget formulerat svar på den här frågan ännu. Inget har sparats.",
        TechnicalState.NoValidResponse => "Inget svar kan ges på den här frågan just nu. Inget har sparats. Du kan fortsätta samtalet.",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown technical state."),
    };

    /// <summary>The clarification request for a meaning. It uses only the Player's own words (never candidates) and no other content.</summary>
    public static string ClarificationText(ClarificationMeaning clarification)
    {
        ArgumentNullException.ThrowIfNull(clarification);
        return clarification.Mention is { Length: > 0 } mention && clarification.Reason != ClarificationReason.UnclearRequest
            ? $"Vad menar du med {mention}?"
            : ClarifyUnclear;
    }

    /// <summary>
    /// The phrases that a candidate for a meaning that asserts nothing may be made of. The fixed neutral phrase first (it is the fallback). An assertion meaning has none: its authorised runs
    /// are its authored fragments.
    /// </summary>
    public static ImmutableArray<string> AuthorisedPhrases(ResponseMeaning meaning)
    {
        ArgumentNullException.ThrowIfNull(meaning);
        return meaning switch
        {
            ResponseMeaning.Assert => [],
            ResponseMeaning.Avoid => [Decline],
            ResponseMeaning.HasNothingToTell => [NothingToTell],
            ResponseMeaning.ClaimReceived => [Acknowledge],
            ResponseMeaning.Clarify c => [ClarificationText(c.Clarification), ClarifyUnclear],
            ResponseMeaning.NoContent { Reason: NoContentReason.NotAQuestion } => [Listening, Greeting],
            ResponseMeaning.NoContent { Reason: NoContentReason.TopicNotIdentified } => [NotUnderstood],

            // Every other NoContent is a failure of the content, not an unclear question: no character phrase exists for it (see IsNeutralFailure), so nothing can pass the validator.
            _ => [],
        };
    }

    /// <summary>
    /// True for a meaning that is a neutral recoverable failure (task 3.12, Owner decision 2027-01-01): no valid response exists (applicable entries conflict, an inconsistent entry, a restricted generated
    /// resident, a period that cannot be resolved). It is delivered as <see cref="TechnicalState.NoValidResponse"/>, never as the character's words, and it never asks the Player to rephrase, because the
    /// question was not unclear. A question that the engine could not place on a topic (<see cref="NoContentReason.TopicNotIdentified"/>) is unclear or ambiguous to the engine and keeps the request to rephrase;
    /// a genuinely ambiguous question is a clarification request (<see cref="ResponseMeaning.Clarify"/>), and limited historical knowledge is an authored answer, never this.
    /// </summary>
    public static bool IsNeutralFailure(ResponseMeaning meaning)
    {
        ArgumentNullException.ThrowIfNull(meaning);
        return meaning is ResponseMeaning.NoContent { Reason: not (NoContentReason.NotAQuestion or NoContentReason.TopicNotIdentified) };
    }

    /// <summary>
    /// The deterministic text for a meaning when no valid provider wording exists. For an assertion it is the authored required fragments (and the shaped optional elaboration) in the order of
    /// the plan, or null when no required wording is authored (the delivery then reports <see cref="TechnicalState.ContentLimitation"/>, never an invented answer). For every other meaning it is
    /// the fixed neutral phrase of the meaning. Every one of them passes <see cref="SemanticValidator"/> for its own meaning (a test checks it).
    /// </summary>
    public static string? FallbackText(ShapedUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (unit.Meaning is ResponseMeaning.Assert assertion)
        {
            return assertion.Required.IsEmpty ? null : string.Join(' ', assertion.Required.Concat(unit.Optional).Select(f => f.Text));
        }

        return AuthorisedPhrases(unit.Meaning).FirstOrDefault();
    }
}
