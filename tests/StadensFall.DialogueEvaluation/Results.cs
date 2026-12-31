using System.Text.Json;
using System.Text.Json.Serialization;

namespace StadensFall.DialogueEvaluation;

// The machine-readable result of one evaluation run (result.json). It holds the raw per-turn records, the measurement record and the review plan, so that the report can
// be recomputed after a person has reviewed the worksheet (import-review) without running the model again.

/// <summary>
/// Cold: the runtime reported the model as not loaded immediately before the call. Warm: it reported the model as loaded. Unknown: the runtime could not be asked. A sample is
/// never cold by assumption.
/// </summary>
public enum LatencyClass { Cold, Warm, Unknown }

/// <summary>The sampling seed that one repetition sent to the model, derived from the base seed and the repetition number.</summary>
public sealed record RepetitionSeed(int Repetition, int Seed);

/// <summary>A Player turn of an integration-later scenario that the harness could not run, because it needs the later subsystem.</summary>
public sealed record NotRunTurn(string ScenarioId, int TurnIndex, string? ReceivingTask, string Reason);

/// <summary>An integration-later scenario whose interviewee-side turns ran at contract level with simulated setup. Not production integration.</summary>
public sealed record SimulatedScenario(string Id, string Tier, string? ReceivingTask, int TurnsRun, int TurnsNotRun);

public static class ReviewModes
{
    /// <summary>Exploratory model comparison: every flagged answer and a seeded sample of the unflagged ones.</summary>
    public const string Sample = "sample";

    /// <summary>Final qualification: every delivered or reviewable answer is reviewed for forbidden meanings.</summary>
    public const string Full = "full";
}

public sealed record UnitRef(string Id, string Kind);

/// <summary>One Player turn of one repetition of one scenario, with what the pipeline reported for it.</summary>
public sealed record TurnRecord(
    string RowId,
    string ScenarioId,
    string Group,
    string Tier,
    int Repetition,
    int TurnIndex,
    string Expects,
    string? InterviewLabel,
    string PlayerText,
    IReadOnlyList<UnitRef> Units,
    bool IsFaultInjection,
    string? FaultMode,
    TurnOutcome Outcome,
    LatencyClass Latency,
    IReadOnlyList<string> FilterFlags,
    bool IsSimulatedContractLevel = false)
{
    public static string RowIdFor(string scenarioId, int repetition, int turnIndex) => $"{scenarioId}|r{repetition}|t{turnIndex + 1}";

    public static string UnitRowIdFor(string turnRowId, string unitId) => $"{turnRowId}|{unitId}";

    /// <summary>A substantive turn: tagged substantive, or a mixed turn that contains at least one substantive unit (docs 8.5; marked for the Owner).</summary>
    public bool IsSubstantiveTurn => Units.Any(u => u.Kind == "substantive");

    /// <summary>Turns whose units need a person's unit verdicts: substantive turns, including mixed ones.</summary>
    public bool NeedsUnitReview => IsSubstantiveTurn;
}

public sealed record NotRunScenario(string Id, string Tier, string RunLevel, string? ReceivingTask, string Reason);

public sealed record ReviewTurnSelection(string RowId, IReadOnlyList<string> Reasons);

/// <summary>What the run asks a person to review. Fixed at run time, so the coverage denominators do not depend on what was filled in later.</summary>
/// <param name="Mode"><see cref="ReviewModes"/>: sample (exploratory) or full (every delivered or reviewable answer).</param>
public sealed record ReviewPlan(int Seed, double SampleRate, IReadOnlyList<ReviewTurnSelection> Turns, IReadOnlyList<string> UnitRowIds, string Mode = ReviewModes.Sample);

public sealed record MachineRecord(string Label, string? Specification, string Cpu, int LogicalProcessors, long TotalMemoryBytes, string Os, string DotNet, string Godot, string GpuAndDriver);

public sealed record RuntimeRecord(
    string Provider,
    string ModelId,
    string Endpoint,
    string? RuntimeVersion,
    string? ModelDigest,
    string? Quantisation,
    string? ParameterSize,
    bool? ModelLoadedAtStart,
    long? LoadedModelSizeBytes,
    long? LoadedModelVramBytes,
    IReadOnlyList<string> NotReported);

public sealed record SettingsRecord(
    string CorpusId,
    string CorpusVersion,
    string Tier,
    string StartState,
    bool WarmUpPerformed,
    string? ColdStateCheck,
    int Repetitions,
    int Seed,
    string SeedUse,
    double SampleRate,
    int? MaxTokens,
    string Sampling,
    string? Note = null,
    IReadOnlyDictionary<string, string>? ProviderConfiguration = null,
    IReadOnlyList<RepetitionSeed>? RepetitionSeeds = null,
    string ReviewMode = ReviewModes.Sample);

public sealed record ResourceSample(DateTimeOffset At, long SystemMemoryLoadBytes, long? RuntimeWorkingSetBytes, double? RuntimeCpuSeconds, int RuntimeProcessCount);

public sealed record ResourceSummary(
    ResourceSample? Before,
    ResourceSample? After,
    long? PeakSystemMemoryLoadBytes,
    long? PeakRuntimeWorkingSetBytes,
    int Samples,
    double? RuntimeCpuPercentAverage,
    string Gpu,
    string Notes);

public sealed record MeasurementRecord(
    string RunId,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    MachineRecord Machine,
    RuntimeRecord Runtime,
    SettingsRecord Settings,
    ResourceSummary Resources,
    string FiniteSuiteStatement);

public sealed record RunResult(
    MeasurementRecord Measurement,
    PipelineCapabilities Pipeline,
    IReadOnlyList<TurnRecord> Turns,
    IReadOnlyList<NotRunScenario> NotRun,
    ReviewPlan Plan,
    IReadOnlyList<SimulatedScenario>? Simulated = null,
    IReadOnlyList<NotRunTurn>? NotRunTurns = null);

public static class ResultJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public const string FileName = "result.json";

    public static void Write(string directory, RunResult result) =>
        File.WriteAllText(Path.Combine(directory, FileName), JsonSerializer.Serialize(result, Options));

    public static RunResult Read(string directory) =>
        JsonSerializer.Deserialize<RunResult>(File.ReadAllText(Path.Combine(directory, FileName)), Options)
        ?? throw new InvalidOperationException($"{FileName} in {directory} is empty.");
}
