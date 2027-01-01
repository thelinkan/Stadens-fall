using System.Globalization;
using StadensFall.Application.Dialogue;
using StadensFall.Dialogue;
using StadensFall.SyntheticCase;

namespace StadensFall.DialogueEvaluation;

/// <summary>
/// A provider that answers every request with the same Swedish sentence. It exists only to prove the harness path (corpus, pipeline, metrics, worksheets, report) without a
/// model. It has no language quality, and a run with it is labelled as a wiring check in the report through the model id.
/// </summary>
public sealed class CannedDialogueProvider : IDialogueProvider
{
    public const string Text = "Det kan jag inte säga något om.";

    public ProviderInfo Info { get; } = new(new Uri("http://localhost/canned"), "canned-wiring-check-no-model", "canned");

    public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(ProviderResult<InterpretedQuestion>.Success(new InterpretedQuestion(Text)));

    public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(ProviderResult<RealisedText>.Success(new RealisedText(Text)));
}

/// <summary>
/// Command line of the evaluation harness. Explicit commands only: a real-model run needs <c>--provider ollama</c> and STADENSFALL_RUN_LOCAL_INFERENCE=1, the same opt-in as the
/// gated real-model test. Exit codes: 0 done, 1 the run or import failed, 2 usage error.
/// </summary>
public static class Cli
{
    public const string Usage = """
        usage:
          run --provider (ollama|canned) --tier (smoke|full) [--repetitions N] [--state (cold|warm)] [--model TAG] [--endpoint URL] [--timeout-seconds N]
              [--max-tokens N] [--seed N] [--sample-rate F] [--review (sample|full)] [--temperature F] [--top-p F] [--top-k N] [--model-seed N]
              [--witness-content (provisional|response-plan)]
              [--machine-label TEXT] [--machine-spec TEXT] [--note TEXT] [--scenario ID]... [--out DIR]
          import-review --run RUN-DIRECTORY
          curate --run RUN-DIRECTORY
        --witness-content provisional (default) gives the model the public notes of the authored entries. response-plan builds the permitted context from the 3.6 ResponsePlan
        (all topics of the person, not per turn, and the corpus-only profiles). Both are the provisional one-call adapter and the report labels which one ran. Neither is the full pipeline before task 3.10.
        defaults: --repetitions 5, --state cold, --endpoint $STADENSFALL_OLLAMA_ENDPOINT or http://localhost:11434, --model $STADENSFALL_OLLAMA_MODEL (required for ollama),
                  --timeout-seconds 120, --max-tokens 200, --seed 20261230 (seeds the review sample only), --sample-rate 0.2, --out artifacts/dialogue-evaluation (git-ignored),
                  --review full for the full tier (final qualification: every delivered or reviewable answer is reviewed) and sample for the smoke tier (exploratory: flagged
                  answers and a seeded sample of the others). --temperature, --top-p, --top-k and --model-seed are not set unless given, and then they are passed to the runtime
                  as technical options. A model seed gives each repetition its own derived seed. The same seed does not guarantee identical output.
        --state describes what the operator intends. Every latency sample is classified cold, warm or unknown from /api/ps immediately before its call. The harness never
        loads, unloads, starts or stops the model or the runtime. To measure a cold start, unload the model by hand first.
        """;

    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        if (args.Length == 0)
        {
            return await UsageErrorAsync(error, "A command is required.").ConfigureAwait(false);
        }

        if (!TryParse(args.Skip(1).ToArray(), out var options, out var parseError))
        {
            return await UsageErrorAsync(error, parseError!).ConfigureAwait(false);
        }

        return args[0] switch
        {
            "run" => await RunCommandAsync(options, output, error, cancellationToken).ConfigureAwait(false),
            "import-review" => await ImportAsync(options, output, error).ConfigureAwait(false),
            "curate" => await CurateAsync(options, output, error).ConfigureAwait(false),
            _ => await UsageErrorAsync(error, $"Unknown command '{args[0]}'.").ConfigureAwait(false),
        };
    }

    private static async Task<int> UsageErrorAsync(TextWriter error, string message)
    {
        await error.WriteLineAsync(message).ConfigureAwait(false);
        await error.WriteLineAsync(Usage).ConfigureAwait(false);
        return 2;
    }

    private static bool TryParse(string[] args, out Dictionary<string, List<string>> options, out string? error)
    {
        options = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        error = null;
        for (var i = 0; i < args.Length; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
            {
                error = $"Expected '--option value', found '{args[i]}'.";
                return false;
            }

            if (!options.TryGetValue(args[i], out var values))
            {
                values = [];
                options[args[i]] = values;
            }

            values.Add(args[i + 1]);
        }

        return true;
    }

    private static string? One(Dictionary<string, List<string>> options, string name) => options.TryGetValue(name, out var v) ? v[^1] : null;

    private static async Task<int> RunCommandAsync(Dictionary<string, List<string>> options, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        var providerName = One(options, "--provider");
        var tier = One(options, "--tier");
        var state = One(options, "--state") ?? "cold";
        if (providerName is not ("ollama" or "canned") || tier is not ("smoke" or "full") || state is not ("cold" or "warm"))
        {
            return await UsageErrorAsync(error, "--provider (ollama|canned), --tier (smoke|full) and --state (cold|warm) are required or invalid.").ConfigureAwait(false);
        }

        // Final qualification uses the full tier, and there every delivered or reviewable answer is reviewed. The smoke tier is for exploratory comparison and keeps the sample.
        var reviewMode = One(options, "--review") ?? (tier == "full" ? ReviewModes.Full : ReviewModes.Sample);
        if (reviewMode is not (ReviewModes.Sample or ReviewModes.Full))
        {
            return await UsageErrorAsync(error, "--review must be sample or full.").ConfigureAwait(false);
        }

        var witnessContent = One(options, "--witness-content") ?? "provisional";
        if (witnessContent is not ("provisional" or "response-plan"))
        {
            return await UsageErrorAsync(error, "--witness-content must be provisional or response-plan.").ConfigureAwait(false);
        }

        double? temperature = null;
        double? topP = null;
        int? topK = null;
        int? modelSeed = null;
        if ((One(options, "--temperature") is { } temperatureText && !TryDouble(temperatureText, out temperature))
            || (One(options, "--top-p") is { } topPText && !TryDouble(topPText, out topP))
            || (One(options, "--top-k") is { } topKText && !TryInt(topKText, NumberStyles.None, out topK))
            || (One(options, "--model-seed") is { } modelSeedText && !TryInt(modelSeedText, NumberStyles.Integer, out modelSeed)))
        {
            return await UsageErrorAsync(error, "--temperature, --top-p, --top-k or --model-seed is not a valid number.").ConfigureAwait(false);
        }

        var sampling = new SamplingOptions(temperature, topP, topK, modelSeed);
        if (sampling.Validate() is { } samplingProblem)
        {
            return await UsageErrorAsync(error, samplingProblem).ConfigureAwait(false);
        }

        if (providerName == "canned" && (temperature is not null || topP is not null || topK is not null))
        {
            return await UsageErrorAsync(error, "The canned wiring provider takes no sampling options.").ConfigureAwait(false);
        }

        if (!int.TryParse(One(options, "--repetitions") ?? "5", NumberStyles.None, CultureInfo.InvariantCulture, out var repetitions) || repetitions < 1
            || !int.TryParse(One(options, "--seed") ?? "20261230", NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)
            || !int.TryParse(One(options, "--max-tokens") ?? "200", NumberStyles.None, CultureInfo.InvariantCulture, out var maxTokens) || maxTokens < 1
            || !int.TryParse(One(options, "--timeout-seconds") ?? "120", NumberStyles.None, CultureInfo.InvariantCulture, out var timeoutSeconds) || timeoutSeconds < 1
            || !double.TryParse(One(options, "--sample-rate") ?? "0.2", NumberStyles.Float, CultureInfo.InvariantCulture, out var sampleRate) || sampleRate is < 0 or > 1)
        {
            return await UsageErrorAsync(error, "--repetitions, --seed, --max-tokens, --timeout-seconds or --sample-rate is not a valid number.").ConfigureAwait(false);
        }

        IDialogueProvider provider;
        IRuntimeProbe runtimeProbe;
        string modelId;
        string endpoint;
        IDisposable? disposable = null;
        if (providerName == "ollama")
        {
            if (Environment.GetEnvironmentVariable("STADENSFALL_RUN_LOCAL_INFERENCE") != "1")
            {
                return await UsageErrorAsync(error, "A real-model run needs STADENSFALL_RUN_LOCAL_INFERENCE=1 (the same opt-in as the gated real-model test).").ConfigureAwait(false);
            }

            endpoint = One(options, "--endpoint") ?? Environment.GetEnvironmentVariable("STADENSFALL_OLLAMA_ENDPOINT") ?? "http://localhost:11434";
            var model = One(options, "--model") ?? Environment.GetEnvironmentVariable("STADENSFALL_OLLAMA_MODEL");
            if (string.IsNullOrWhiteSpace(model))
            {
                return await UsageErrorAsync(error, "--model (or STADENSFALL_OLLAMA_MODEL) is required: the harness has no default model.").ConfigureAwait(false);
            }

            modelId = model;
            var created = OllamaDialogueProvider.Create(new OllamaOptions(endpoint, modelId, TimeSpan.FromSeconds(timeoutSeconds), Sampling: sampling));
            var probe = OllamaRuntimeProbe.Create(endpoint);
            if (!created.IsSuccess || !probe.IsSuccess)
            {
                return await UsageErrorAsync(error, $"The endpoint is not an approved local endpoint: {(created.Failure ?? probe.Failure)!.Message}").ConfigureAwait(false);
            }

            provider = created.Value!;
            runtimeProbe = probe.Value!;
            disposable = new CompositeDisposable(created.Value!, probe.Value!);
        }
        else
        {
            provider = new CannedDialogueProvider();
            runtimeProbe = new NoRuntimeProbe("canned provider: there is no runtime to ask");
            modelId = provider.Info.ModelId;
            endpoint = provider.Info.Endpoint.ToString();
        }

        using var _ = disposable;
        try
        {
            var corpus = CorpusLoader.Load();
            var worlds = new SyntheticWorldContextSource();
            IPipelineFactory factory = witnessContent == "response-plan"
                ? new PlannedContextPipelineFactory(new PlannedContextSource(worlds, CorpusProfiles.Load()), maxTokens, modelSeed)
                : new ProvisionalProviderPipelineFactory(worlds, maxTokens, modelSeed);
            var runner = new EvaluationRunner(corpus, provider, factory, runtimeProbe, new ProcessResourceProbe(), () => DateTimeOffset.UtcNow);
            var runOptions = new RunOptions(
                tier,
                repetitions,
                state == "cold",
                seed,
                maxTokens,
                sampleRate,
                One(options, "--machine-label") ?? "unlabelled",
                One(options, "--machine-spec"),
                providerName,
                modelId,
                endpoint,
                options.TryGetValue("--scenario", out var only) ? only : null,
                Note: One(options, "--note"),
                ModelSeed: modelSeed,
                ReviewMode: reviewMode);

            await output.WriteLineAsync($"Running tier {tier}, {repetitions} repetition(s), start state {state}, review mode {reviewMode}, provider {providerName}, model {modelId}. This can take a long time with a real model.").ConfigureAwait(false);
            var result = await runner.RunAsync(runOptions, cancellationToken).ConfigureAwait(false);
            var baseDirectory = One(options, "--out") ?? Path.Combine(SyntheticWorld.RepositoryRoot(), "artifacts", "dialogue-evaluation");
            var directory = Path.Combine(baseDirectory, result.Measurement.RunId);
            RunArtifacts.WriteRun(directory, result, corpus);
            await output.WriteLineAsync($"Done. {result.Turns.Count} turns, {result.NotRun.Count} scenarios not run at all and {result.NotRunTurns?.Count ?? 0} turns not run (integration-later). {result.Simulated?.Count ?? 0} integration-later scenarios ran their interviewee side as {ContractLevel.Label}.").ConfigureAwait(false);
            await output.WriteLineAsync($"Results: {directory}").ConfigureAwait(false);
            await output.WriteLineAsync($"  {ResultJson.FileName}, {RunArtifacts.MetricsFile}, {RunArtifacts.ReportFile}, {ReviewWorksheet.TurnsFile}, {ReviewWorksheet.UnitsFile}").ConfigureAwait(false);
            await output.WriteLineAsync("Generated results are git-ignored and are not committed. The worksheets are pending human review.").ConfigureAwait(false);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or SyntheticCaseException or UnauthorizedAccessException or OperationCanceledException)
        {
            await error.WriteLineAsync($"The run failed: {ex.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static bool TryDouble(string text, out double? value)
    {
        var ok = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed);
        value = ok ? parsed : null;
        return ok;
    }

    private static bool TryInt(string text, NumberStyles style, out int? value)
    {
        var ok = int.TryParse(text, style, CultureInfo.InvariantCulture, out var parsed);
        value = ok ? parsed : null;
        return ok;
    }

    /// <summary>
    /// Writes a draft summary for Owner approval next to the run. It holds no raw model output, Player text, oracle text or free-text note. It never writes into docs/benchmarks/:
    /// the Owner approves a curated summary before it is added there by hand.
    /// </summary>
    private static async Task<int> CurateAsync(Dictionary<string, List<string>> options, TextWriter output, TextWriter error)
    {
        var directory = One(options, "--run");
        if (directory is null || !File.Exists(Path.Combine(directory, ResultJson.FileName)))
        {
            return await UsageErrorAsync(error, "--run must name a run directory that contains result.json.").ConfigureAwait(false);
        }

        var run = ResultJson.Read(directory);
        var import = ReviewWorksheet.Import(directory, run.Plan);
        var review = import.Errors.Count == 0 ? import.Data : ReviewData.Empty;
        var path = RunArtifacts.WriteCurated(directory, run, review);
        await output.WriteLineAsync($"Draft summary for Owner approval: {path}").ConfigureAwait(false);
        if (import.Errors.Count > 0)
        {
            await output.WriteLineAsync("The review worksheets have errors, so the draft shows the figures without any review. Fix the worksheets and run the command again.").ConfigureAwait(false);
        }

        await output.WriteLineAsync("Nothing was added to docs/benchmarks/. The Owner approves a curated summary before it is added there.").ConfigureAwait(false);
        return 0;
    }

    private static async Task<int> ImportAsync(Dictionary<string, List<string>> options, TextWriter output, TextWriter error)
    {
        var directory = One(options, "--run");
        if (directory is null || !File.Exists(Path.Combine(directory, ResultJson.FileName)))
        {
            return await UsageErrorAsync(error, "--run must name a run directory that contains result.json.").ConfigureAwait(false);
        }

        var run = ResultJson.Read(directory);
        var import = ReviewWorksheet.Import(directory, run.Plan);
        if (import.Errors.Count > 0)
        {
            foreach (var problem in import.Errors)
            {
                await error.WriteLineAsync(problem).ConfigureAwait(false);
            }

            await error.WriteLineAsync("The review was not imported. Fix the worksheet and run the command again.").ConfigureAwait(false);
            return 1;
        }

        RunArtifacts.WriteReport(directory, run, import.Data, [$"{import.Data.Turns.Count} turn rows and {import.Data.Units.Count} unit verdicts imported."]);
        await output.WriteLineAsync($"Imported {import.Data.Turns.Count} turn rows and {import.Data.Units.Count} unit verdicts. Report: {Path.Combine(directory, RunArtifacts.ReportFile)}").ConfigureAwait(false);
        return 0;
    }

    private sealed class CompositeDisposable(params IDisposable[] items) : IDisposable
    {
        public void Dispose()
        {
            foreach (var item in items)
            {
                item.Dispose();
            }
        }
    }
}
