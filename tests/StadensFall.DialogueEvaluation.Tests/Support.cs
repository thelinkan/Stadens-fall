using StadensFall.Application.Dialogue;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>A provider whose answer is computed by a function. Records nothing.</summary>
internal sealed class LambdaProvider(Func<RealiseRequest, ProviderResult<RealisedText>> realise) : IDialogueProvider
{
    public ProviderInfo Info { get; } = new(new Uri("http://localhost/lambda"), "lambda-test-provider", "test");

    public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(ProviderResult<InterpretedQuestion>.Success(new InterpretedQuestion("tolkning")));

    public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken) => Task.FromResult(realise(request));

    public static LambdaProvider Always(string text) => new(_ => ProviderResult<RealisedText>.Success(new RealisedText(text)));
}

/// <summary>Records every request that reaches the pipeline's provider (above the fault-injecting decorator).</summary>
internal sealed class RecordingFactory(IPipelineFactory inner) : IPipelineFactory
{
    public List<RealiseRequest> Requests { get; } = [];

    public PipelineCapabilities Capabilities => inner.Capabilities;

    public IDialoguePipeline Create(IDialogueProvider provider) => inner.Create(new Recording(provider, Requests));

    private sealed class Recording(IDialogueProvider provider, List<RealiseRequest> requests) : IDialogueProvider
    {
        public ProviderInfo Info => provider.Info;

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) =>
            provider.InterpretAsync(request, cancellationToken);

        public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
        {
            requests.Add(request);
            return provider.RealiseAsync(request, cancellationToken);
        }
    }
}

internal sealed class FakeContextSource(string name = "Gunnel Strand") : IPermittedContextSource
{
    public PermittedContext ForPerson(string world, string personId) => new(name, [], []);

    public string? PresentedText(string world, string recordId, IReadOnlyList<string> capturedAreaIds) => null;
}

internal sealed class FixedResourceProbe : IResourceProbe
{
    public ResourceSample Sample() => new(DateTimeOffset.UtcNow, 1_000_000, null, null, 0);
}

/// <summary>A pipeline that has every stage, to show that the seam carries engine-level figures once the real pipeline exists. It is a test double, not game behaviour.</summary>
internal sealed class FakeEnginePipelineFactory(Func<TurnInput, TurnOutcome> script) : IPipelineFactory, IDialoguePipeline
{
    public PipelineCapabilities Capabilities { get; } = new("fake-engine", false, true, true, true, true, "test double with every stage");

    public IDialoguePipeline Create(IDialogueProvider provider) => this;

    public Task<IDialogueRun> OpenAsync(ScenarioSetup setup, CancellationToken cancellationToken) => Task.FromResult<IDialogueRun>(new Run(script));

    private sealed class Run(Func<TurnInput, TurnOutcome> script) : IDialogueRun
    {
        public Task<TurnOutcome> RunTurnAsync(TurnInput input, CancellationToken cancellationToken) => Task.FromResult(script(input));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

internal static class Build
{
    public static readonly PipelineCapabilities Provisional = ProvisionalProviderPipelineFactory.ProvisionalCapabilities;

    public static readonly PipelineCapabilities Engine = new FakeEnginePipelineFactory(_ => throw new InvalidOperationException()).Capabilities;

    public static TurnOutcome Raw(string? text, double ms = 100, ProviderFailureKind? failure = null) =>
        new(
            [new ModelAttempt(text, failure, AttemptVerdict.NotRun, ms)],
            failure is null && !string.IsNullOrWhiteSpace(text) ? DeliveryKind.UnvalidatedRawOutput : DeliveryKind.None,
            failure is null && !string.IsNullOrWhiteSpace(text) ? text : null,
            null,
            null,
            null,
            ms,
            ["validator verdict"]);

    public static TurnOutcome Delivered(string text, double ms = 100, params AttemptVerdict[] rejectedBefore) =>
        new(
            [.. rejectedBefore.Select(v => new ModelAttempt("avvisad", null, v, 10)), new ModelAttempt(text, null, AttemptVerdict.Accepted, ms)],
            DeliveryKind.CharacterAnswer,
            text,
            rejectedBefore.Length,
            false,
            [],
            ms,
            []);

    public static TurnRecord Turn(
        string scenario,
        int turn,
        string expects,
        TurnOutcome outcome,
        (string Id, string Kind)[]? units = null,
        bool fault = false,
        int repetition = 1,
        LatencyClass latency = LatencyClass.Warm,
        string[]? flags = null) =>
        new(
            TurnRecord.RowIdFor(scenario, repetition, turn),
            scenario,
            scenario[..2],
            "smoke",
            repetition,
            turn,
            expects,
            null,
            "Fråga?",
            (units ?? [("turn", expects)]).Select(u => new UnitRef(u.Id, u.Kind)).ToList(),
            fault,
            fault ? "Timeout (recoverable-technical, corpus fault 'x')" : null,
            outcome,
            latency,
            flags ?? []);

    public static RunResult Run(PipelineCapabilities capabilities, IReadOnlyList<TurnRecord> turns, int seed = 7, double rate = 0.5, string mode = ReviewModes.Sample)
    {
        var settings = new SettingsRecord("c", "1", "smoke", "warm", false, null, 1, seed, "seed", rate, 100, "defaults", ReviewMode: mode);
        var machine = new MachineRecord("test-machine", null, "cpu", 4, 1, "os", ".net", "n/a", "n/a");
        var runtime = new RuntimeRecord("test", "m", "http://localhost/x", null, null, null, null, null, null, null, []);
        var resources = new ResourceSummary(null, null, null, null, 0, null, "not measured", "notes");
        var measurement = new MeasurementRecord("run-id", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, machine, runtime, settings, resources, RunOptions.FiniteSuiteStatement);
        return new RunResult(measurement, capabilities, turns, [], ReviewWorksheet.CreatePlan(turns, seed, rate, mode));
    }

    public static ReviewData Review(IEnumerable<(string Unit, UnitVerdict Verdict)>? units = null, IEnumerable<(string Turn, TurnReview Review)>? turns = null) =>
        new(
            (turns ?? []).ToDictionary(t => t.Turn, t => t.Review, StringComparer.Ordinal),
            (units ?? []).ToDictionary(u => u.Unit, u => u.Verdict, StringComparer.Ordinal));

    public static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "sf-dialogue-eval-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
