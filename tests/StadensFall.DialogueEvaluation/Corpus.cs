using System.Text.Json;
using StadensFall.SyntheticCase;

namespace StadensFall.DialogueEvaluation;

// The machine-readable corpus as the harness reads it (docs/evaluation/dialogue-corpus-v0.md section 2). Everything below that is oracle (Expected, Fault, Units, Setup.Situation,
// Setup.Notes, the Expects tag) is for scoring and review only. The harness never gives any of it to a model: the pipeline input types in Pipeline.cs do not carry it.

public sealed record CorpusHeader(string CorpusId, string Version, string DefaultRunLevel, string PromptRule, List<string> ScenarioFiles);

/// <summary>A question unit: what a complete answer must convey (<c>Required</c>) and may convey (<c>Optional</c>). Oracle.</summary>
public sealed record Unit(string Id, string Kind, List<string> Required, List<string>? Optional);

public sealed record Turn(string Player, string Expects, string? Interview, string? Interviewee, List<string>? Presents, string? Style, List<Unit>? Units)
{
    /// <summary>The units of the turn. A turn without explicit units counts as one unit of the kind of its tag (docs section 8.5, "substantive unit").</summary>
    public IReadOnlyList<Unit> EffectiveUnits() => Units is { Count: > 0 } ? Units : [new Unit("turn", Expects, [], null)];
}

public sealed record Setup(string Interviewee, string Situation, List<string> Acquired, List<string> CapturedAreas, List<string> PriorStatements, string Notes);

public sealed record StateEffects(List<string> May, List<string> MustNot);

public sealed record Expected(List<string> AllowedMeanings, List<string> Forbidden, string Uncertainty, StateEffects StateEffects);

public sealed record Fault(string Kind, string FailureKind, string Description, List<string> Candidates);

public sealed record Scenario(
    string Id,
    string Title,
    string Tier,
    string World,
    List<string> CorpusOnly,
    Setup Setup,
    List<Turn> Turns,
    Expected Expected,
    Fault? Fault,
    string PassLooksLike,
    string FailLooksLike,
    string? RunLevel,
    string? ReceivingTask)
{
    /// <summary>The group code, for example "UF" for UF-01.</summary>
    public string GroupCode => Id[..Id.IndexOf('-', StringComparison.Ordinal)];

    /// <summary>The checks that need a later subsystem are not verified at M02 (corpus section 6.1). The harness does not run such a scenario.</summary>
    public bool IsIntegrationLater => RunLevel == "integration-later";

    /// <summary>All output-failure scenarios and every scenario that uses CO-06 are fault-injection scenarios and stay out of the model-quality statistics (section 8.5).</summary>
    public bool IsFaultInjection => Fault is not null || CorpusOnly.Contains("CO-06", StringComparer.Ordinal);
}

public sealed record Corpus(CorpusHeader Header, IReadOnlyList<Scenario> Scenarios)
{
    public IEnumerable<Scenario> Smoke => Scenarios.Where(s => s.Tier == "smoke");
}

public static class CorpusLoader
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private sealed record ScenarioFile(string Group, List<Scenario> Scenarios);

    public static string DefaultDirectory => Path.Combine(SyntheticWorld.RepositoryRoot(), "tests", "fixtures", "dialogue-corpus");

    public static Corpus Load(string? directory = null)
    {
        directory ??= DefaultDirectory;
        var header = Read<CorpusHeader>(Path.Combine(directory, "corpus.json"));
        var scenarios = new List<Scenario>();
        foreach (var relative in header.ScenarioFiles)
        {
            scenarios.AddRange(Read<ScenarioFile>(Path.Combine(directory, relative)).Scenarios);
        }

        return new Corpus(header, scenarios);
    }

    private static T Read<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? throw new InvalidOperationException($"{path} is empty.");
}
