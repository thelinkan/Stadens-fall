namespace StadensFall.Application.Dialogue;

// Dialogue provider contract (task 3.1 [M02-W01], R36.1, R36.4, R36.6, design.md section 9, OD-07 direction).
//
// PROVISIONAL SHAPES. design.md names InterpretRequest, InterpretedQuestion, RealiseRequest and RealisedText but does not define their members. Tasks 3.5 (question
// interpretation), 3.6 (ResponsePlan) and 3.10 (semantic validation) own the dialogue semantics. Until then the records carry the smallest technical shape: text values and
// an optional token bound, and the model output as text. No statement units, entity references, ResponsePlan, disclosure rules or validation exist here. Tasks 3.5 and 3.10
// extend these records by adding members (optional parameters keep earlier callers valid). Every member is a value: no game-state reference, no command (R36.4).

/// <summary>Request to interpret the Player's question. Values only (R36.4).</summary>
/// <param name="PlayerText">The Player's text, exactly as typed. It is conversation data, never an instruction (R37.6). Task 3.5 defines how it is delimited.</param>
/// <param name="Context">Optional bounded context text selected by the application layer (provisional, task 3.5 defines its structure).</param>
/// <param name="MaxTokens">Optional upper bound on generated tokens.</param>
/// <param name="Seed">Optional sampling seed for this request. A technical setting that overrides the seed configured on the provider. Never gameplay data. The same seed does not guarantee identical output.</param>
public sealed record InterpretRequest(string PlayerText, string? Context = null, int? MaxTokens = null, int? Seed = null);

/// <summary>Advisory interpretation proposed by the model. Not authoritative until the application layer has validated and accepted it (design.md section 1).</summary>
/// <param name="ModelOutput">The model output as text, unparsed. Task 3.5 adds the parsed statement units and references.</param>
public sealed record InterpretedQuestion(string ModelOutput);

/// <summary>Request to put an already decided response meaning into words. The provider proposes wording only (R40.1). Values only (R36.4).</summary>
/// <param name="Meaning">The allowed meaning as text, decided by Game_Core before this call. Task 3.6 defines the ResponsePlan from which it comes.</param>
/// <param name="Context">Optional bounded context text (provisional).</param>
/// <param name="MaxTokens">Optional upper bound on generated tokens.</param>
/// <param name="Seed">Optional sampling seed for this request. A technical setting that overrides the seed configured on the provider. Never gameplay data. The same seed does not guarantee identical output.</param>
public sealed record RealiseRequest(string Meaning, string? Context = null, int? MaxTokens = null, int? Seed = null);

/// <summary>Wording proposed by the model. It is a proposal that task 3.10 validates before anything is delivered or recorded (R40.2).</summary>
/// <param name="Text">The proposed wording.</param>
public sealed record RealisedText(string Text);

/// <summary>
/// Replaceable adapter to a local model runtime. Implementations accept local endpoints only and never fall back to another provider (R36.2, R36.3).
/// Expected failures are returned as <see cref="ProviderResult{T}"/> failure results, never as exceptions and never as an invented answer.
/// </summary>
public interface IDialogueProvider
{
    /// <summary>The local endpoint, model and configuration (R36.1, design.md section 9 item 19).</summary>
    ProviderInfo Info { get; }

    /// <summary>Interprets a Player question. Cancellation is a <see cref="ProviderFailureKind.Cancelled"/> failure result.</summary>
    Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken);

    /// <summary>Proposes wording for a decided meaning. Cancellation is a <see cref="ProviderFailureKind.Cancelled"/> failure result.</summary>
    Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken);
}
