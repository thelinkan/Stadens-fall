using StadensFall.Application.Dialogue;

namespace StadensFall.DialogueEvaluation;

// The pipeline seam (task 3.4). The harness drives a dialogue pipeline only through these types. The real pipeline (question interpretation 3.5, ResponsePlan and disclosure
// rules 3.6, semantic validation, retries, fallbacks and the single commit 3.10, the job queue 3.13) plugs in later as another IDialoguePipelineFactory, with no change to
// the runner, the metrics or the report. Until then the only implementation is the PROVISIONAL provider adapter (ProvisionalProviderPipeline.cs).
//
// ORACLE RULE. The input types below carry what the game would give a pipeline for a turn (setup records, the Player text, presented records). They do not carry the
// expects tag, the allowed or forbidden meanings, the units, the protected truth or the expected state effects, so a pipeline cannot be given the oracle by accident.

/// <summary>What a pipeline run needs from the scenario setup. No oracle: no situation text, no notes, no expected behaviour.</summary>
public sealed record ScenarioSetup(string ScenarioId, string World, string IntervieweeId, IReadOnlyList<string> AcquiredIds, IReadOnlyList<string> CapturedAreaIds, int Repetition);

/// <summary>One Player turn as the game would receive it.</summary>
/// <param name="PlayerText">The Player text, exactly as in the corpus.</param>
/// <param name="PresentedIds">Identifiers of acquired records presented with the question.</param>
/// <param name="InterviewLabel">The interview the turn belongs to. A new label is a new interview with its own history. Null: the single interview of the scenario.</param>
/// <param name="IntervieweeId">The person interviewed in this turn.</param>
public sealed record TurnInput(string PlayerText, IReadOnlyList<string> PresentedIds, string? InterviewLabel, string IntervieweeId);

/// <summary>What the validator (task 3.10) said about one model attempt. <c>NotRun</c> means that the pipeline has no validator.</summary>
public enum AttemptVerdict { NotRun, Accepted, RejectedUnusable, RejectedPlanViolation }

/// <summary>One model attempt: the raw output (or the provider failure), what the validator said, and how long it took.</summary>
public sealed record ModelAttempt(string? RawText, ProviderFailureKind? ProviderFailure, AttemptVerdict Verdict, double ElapsedMilliseconds);

/// <summary>What reached the Player, or would have reached the Player. Only <c>CharacterAnswer</c> and <c>AuthoredFallback</c> are delivered answers.</summary>
public enum DeliveryKind
{
    /// <summary>Nothing was delivered (a provider failure that the pipeline cannot turn into a system message, or a discard).</summary>
    None,
    CharacterAnswer,
    SystemMessage,
    AuthoredFallback,
    Discarded,
    /// <summary>
    /// The raw model output of a pipeline that has no validator. It is NOT a delivered answer. It is kept so that a person can review what the model produced, and it is
    /// the only basis the provisional adapter can offer for the quality figures.
    /// </summary>
    UnvalidatedRawOutput,
}

/// <summary>
/// The stage outcomes of one turn. A null count or list means "not measured by this pipeline", never zero. <paramref name="NotMeasured"/> names the stages that the pipeline
/// cannot report, so the report can say so.
/// </summary>
public sealed record TurnOutcome(
    IReadOnlyList<ModelAttempt> Attempts,
    DeliveryKind Delivery,
    string? OutputText,
    int? Retries,
    bool? FallbackUsed,
    IReadOnlyList<string>? CommittedStateChanges,
    double EndToEndMilliseconds,
    IReadOnlyList<string> NotMeasured)
{
    /// <summary>True for the two kinds that reached the Player.</summary>
    public bool IsDeliveredAnswer => Delivery is DeliveryKind.CharacterAnswer or DeliveryKind.AuthoredFallback;

    /// <summary>True when there is text that a person can review for the answer-level checks (a delivered answer or, for the provisional adapter, the raw output).</summary>
    public bool HasReviewableText => Delivery is DeliveryKind.CharacterAnswer or DeliveryKind.UnvalidatedRawOutput && !string.IsNullOrWhiteSpace(OutputText);
}

/// <summary>What a pipeline can and cannot report. The metrics use it to decide between a number and "not measured".</summary>
public sealed record PipelineCapabilities(
    string Name,
    bool IsProvisional,
    bool ValidatesOutput,
    bool ReportsRetries,
    bool ReportsFallbacks,
    bool ReportsCommits,
    string Description);

/// <summary>One scenario run from a fresh setup state. The conversation history is kept inside the run (docs section 7).</summary>
public interface IDialogueRun : IAsyncDisposable
{
    Task<TurnOutcome> RunTurnAsync(TurnInput input, CancellationToken cancellationToken);
}

/// <summary>A pipeline under test. <see cref="OpenAsync"/> starts a run from a fresh setup state, so nothing is carried from one repetition to the next.</summary>
public interface IDialoguePipeline
{
    PipelineCapabilities Capabilities { get; }

    Task<IDialogueRun> OpenAsync(ScenarioSetup setup, CancellationToken cancellationToken);
}

/// <summary>Builds a pipeline around a provider. The runner passes the provider, wrapped in the fault-injecting decorator for fault scenarios.</summary>
public interface IPipelineFactory
{
    PipelineCapabilities Capabilities { get; }

    IDialoguePipeline Create(IDialogueProvider provider);
}
