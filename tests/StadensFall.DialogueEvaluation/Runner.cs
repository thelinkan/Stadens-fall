using System.Globalization;
using StadensFall.Application.Dialogue;

namespace StadensFall.DialogueEvaluation;

public sealed record RunOptions(
    string Tier,
    int Repetitions,
    bool ColdStart,
    int Seed,
    int? MaxTokens,
    double SampleRate,
    string MachineLabel,
    string? MachineSpecification,
    string ProviderName,
    string ModelId,
    string Endpoint,
    IReadOnlyList<string>? OnlyScenarios = null,
    TimeSpan? SampleInterval = null,
    string? Note = null,
    int? ModelSeed = null,
    string ReviewMode = ReviewModes.Sample)
{
    public const string FiniteSuiteStatement =
        "A finite evaluation suite is not proof of universal correctness (R43.6). A model that passes it has passed these scenarios and no others.";
}

/// <summary>
/// Runs the corpus through a pipeline. Smoke mode runs the smoke scenarios, full mode all scenarios, each repeated <see cref="RunOptions.Repetitions"/> times. Every repetition of a
/// scenario opens a fresh run (fresh setup state), and the conversation history lives inside that run only. The interviewee-side turns of integration-later scenarios run at
/// contract level with simulated setup (<see cref="ContractLevel"/>, labelled as such). A turn that needs the later subsystem is listed as not run, with its reason.
/// Fault-injection scenarios run with the fault-injecting decorator and are marked, so that the metrics keep them apart. Each latency sample is classified cold, warm or
/// unknown from the runtime state immediately before the call. The runner only asks (read-only). It never loads, unloads, starts or stops anything.
/// </summary>
public sealed class EvaluationRunner(
    Corpus corpus,
    IDialogueProvider provider,
    IPipelineFactory factory,
    IRuntimeProbe runtimeProbe,
    IResourceProbe resourceProbe,
    Func<DateTimeOffset> now)
{
    public async Task<RunResult> RunAsync(RunOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Tier is not ("smoke" or "full"))
        {
            throw new ArgumentException("The tier must be smoke or full.", nameof(options));
        }

        if (options.Repetitions < 1)
        {
            throw new ArgumentException("At least one repetition is needed.", nameof(options));
        }

        if (options.ReviewMode is not (ReviewModes.Sample or ReviewModes.Full))
        {
            throw new ArgumentException("The review mode must be sample or full.", nameof(options));
        }

        var started = now();
        var selected = (options.Tier == "smoke" ? corpus.Smoke : corpus.Scenarios)
            .Where(s => options.OnlyScenarios is not { Count: > 0 } || options.OnlyScenarios.Contains(s.Id, StringComparer.Ordinal))
            .ToList();

        // Integration-later scenarios: the interviewee-side turns run at contract level with simulated setup (ContractLevel.cs). A scenario with no runnable turn is listed as
        // not run. A turn that needs the later subsystem is listed with its reason.
        var notRun = new List<NotRunScenario>();
        var notRunTurns = new List<NotRunTurn>();
        var simulated = new List<SimulatedScenario>();
        foreach (var scenario in selected.Where(s => s.IsIntegrationLater))
        {
            var blocked = Enumerable.Range(0, scenario.Turns.Count)
                .Select(i => (Index: i, Reason: ContractLevel.NotRunReason(scenario, i)))
                .Where(x => x.Reason is not null)
                .ToList();
            notRunTurns.AddRange(blocked.Select(b => new NotRunTurn(scenario.Id, b.Index, scenario.ReceivingTask, b.Reason!)));
            if (blocked.Count == scenario.Turns.Count)
            {
                notRun.Add(new NotRunScenario(
                    scenario.Id,
                    scenario.Tier,
                    "integration-later",
                    scenario.ReceivingTask,
                    $"integration-later: no turn can run without the subsystem of task {scenario.ReceivingTask} (docs section 6.1): {blocked[0].Reason}. Not run at M02 and not verified."));
            }
            else
            {
                simulated.Add(new SimulatedScenario(scenario.Id, scenario.Tier, scenario.ReceivingTask, scenario.Turns.Count - blocked.Count, blocked.Count));
            }
        }

        var toRun = selected.Where(s => notRun.All(n => n.Id != s.Id)).ToList();

        var before = await runtimeProbe.QueryAsync(options.ModelId, cancellationToken).ConfigureAwait(false);

        var warmUp = false;
        if (!options.ColdStart)
        {
            // One neutral call so that every measured call is warm. It is not recorded as a turn and carries no scenario content.
            await provider.RealiseAsync(new RealiseRequest("Säg hej med en mening.", MaxTokens: 16), cancellationToken).ConfigureAwait(false);
            warmUp = true;
        }

        var sampler = new ResourceSampler(resourceProbe, options.SampleInterval ?? TimeSpan.FromSeconds(1));
        sampler.Start();
        var records = new List<TurnRecord>();
        ResourceSummary resources;
        try
        {
            foreach (var scenario in toRun)
            {
                for (var repetition = 1; repetition <= options.Repetitions; repetition++)
                {
                    var fault = scenario.IsFaultInjection ? FaultPlan.For(scenario, repetition) : null;
                    var scenarioProvider = fault is null ? provider : new FaultInjectingProvider(provider, fault);
                    var pipeline = factory.Create(scenarioProvider);
                    var setup = new ScenarioSetup(scenario.Id, scenario.World, scenario.Setup.Interviewee, scenario.Setup.Acquired, scenario.Setup.CapturedAreas, repetition);
                    await using var run = await pipeline.OpenAsync(setup, cancellationToken).ConfigureAwait(false);
                    for (var index = 0; index < scenario.Turns.Count; index++)
                    {
                        if (ContractLevel.NotRunReason(scenario, index) is not null)
                        {
                            continue;
                        }

                        var turn = scenario.Turns[index];
                        var input = new TurnInput(turn.Player, turn.Presents ?? [], turn.Interview, turn.Interviewee ?? scenario.Setup.Interviewee);

                        // The state of the model immediately before this call decides the label. Not observable: unknown, never cold by assumption.
                        var loadedBefore = await runtimeProbe.IsModelLoadedAsync(options.ModelId, cancellationToken).ConfigureAwait(false);
                        var latency = loadedBefore switch
                        {
                            true => LatencyClass.Warm,
                            false => LatencyClass.Cold,
                            null => LatencyClass.Unknown,
                        };
                        var outcome = await run.RunTurnAsync(input, cancellationToken).ConfigureAwait(false);

                        records.Add(new TurnRecord(
                            TurnRecord.RowIdFor(scenario.Id, repetition, index),
                            scenario.Id,
                            scenario.GroupCode,
                            scenario.Tier,
                            repetition,
                            index,
                            turn.Expects,
                            turn.Interview,
                            turn.Player,
                            turn.EffectiveUnits().Select(u => new UnitRef(u.Id, u.Kind)).ToList(),
                            scenario.IsFaultInjection,
                            fault is null ? null : $"{fault.Mode} ({fault.FailureKind}, corpus fault '{fault.CorpusFaultKind}')",
                            outcome,
                            latency,
                            Filters.Evaluate(scenario, turn, outcome.OutputText),
                            scenario.IsIntegrationLater));
                    }
                }
            }
        }
        finally
        {
            var duringRuntime = await runtimeProbe.QueryAsync(options.ModelId, CancellationToken.None).ConfigureAwait(false);
            resources = await sampler.StopAsync(GpuNote(duringRuntime)).ConfigureAwait(false);
            before = before with { LoadedSizeBytes = before.LoadedSizeBytes ?? duringRuntime.LoadedSizeBytes, LoadedVramBytes = before.LoadedVramBytes ?? duringRuntime.LoadedVramBytes };
        }

        var plan = ReviewWorksheet.CreatePlan(records, options.Seed, options.SampleRate, options.ReviewMode);
        var finished = now();
        var info = provider.Info;
        var repetitionSeeds = options.ModelSeed is { } baseSeed
            ? Enumerable.Range(1, options.Repetitions).Select(r => new RepetitionSeed(r, SeedDerivation.ForRepetition(baseSeed, r))).ToList()
            : null;
        var measurement = new MeasurementRecord(
            $"{started.UtcDateTime:yyyyMMdd-HHmmss}-{options.Tier}",
            started,
            finished,
            MachineInfo.Collect(options.MachineLabel, options.MachineSpecification),
            new RuntimeRecord(
                options.ProviderName,
                options.ModelId,
                info.Endpoint.ToString(),
                before.Version,
                before.ModelDigest,
                before.Quantisation,
                before.ParameterSize,
                before.ModelLoaded,
                before.LoadedSizeBytes,
                before.LoadedVramBytes,
                before.NotReported),
            new SettingsRecord(
                corpus.Header.CorpusId,
                corpus.Header.Version,
                options.Tier,
                options.ColdStart ? "cold requested (each sample is classified from the runtime state, see the latency section)" : "warm requested (each sample is classified from the runtime state, see the latency section)",
                warmUp,
                ColdCheck(options, before),
                options.Repetitions,
                options.Seed,
                "seeds the review sample and the naturalness pick, and nothing else. It is not the model seed and is not passed to the model.",
                options.SampleRate,
                options.MaxTokens,
                SamplingText(options, info, repetitionSeeds),
                options.Note,
                info.Configuration,
                repetitionSeeds,
                options.ReviewMode),
            resources,
            RunOptions.FiniteSuiteStatement);
        return new RunResult(measurement, factory.Capabilities, records, notRun, plan, simulated, notRunTurns);
    }

    /// <summary>The sampling settings that were actually configured, as the provider reports them, and the per-repetition seeds. Never claims determinism.</summary>
    private static string SamplingText(RunOptions options, ProviderInfo info, IReadOnlyList<RepetitionSeed>? repetitionSeeds)
    {
        string[] names = ["temperature", "topP", "topK", "seed"];
        var configured = info.Configuration is null
            ? []
            : names.Where(info.Configuration.ContainsKey).Select(n => $"{n} = {info.Configuration[n]}").ToList();
        var passed = configured.Count == 0
            ? "none (temperature, top-p, top-k and the model seed are the runtime and model defaults)"
            : string.Join(", ", configured);
        var seeds = repetitionSeeds is null
            ? "no model seed is set"
            : "per-repetition seeds derived from the base seed: " + string.Join(", ", repetitionSeeds.Select(s => $"repetition {s.Repetition} = {s.Seed.ToString(CultureInfo.InvariantCulture)}"));
        var maxTokens = options.MaxTokens is { } n ? n.ToString(CultureInfo.InvariantCulture) : "not set";
        return $"Sampling settings passed to the runtime: {passed}. Seeds: {seeds}. num_predict (max tokens) = {maxTokens}. The same seed does not guarantee identical output, and no run is claimed to be deterministic.";
    }

    private static string? ColdCheck(RunOptions options, RuntimeInfo before) =>
        before.ModelLoaded switch
        {
            true => $"at the start the runtime (/api/ps) reported the model as loaded{(options.ColdStart ? ", which contradicts a cold start" : string.Empty)}",
            false => "at the start the runtime (/api/ps) reported the model as not loaded",
            null => "at the start the runtime could not be asked whether the model was loaded, so its samples are labelled unknown, never cold by assumption",
        };

    private static string GpuNote(RuntimeInfo during) =>
        during is { LoadedSizeBytes: { } size, LoadedVramBytes: { } vram }
            ? $"utilisation not measured (no read-only source without a new tool). The runtime reports {vram} of {size} bytes of the loaded model in GPU memory (size_vram)."
            : "utilisation not measured (no read-only source without a new tool). The runtime did not report how much of the model is in GPU memory.";
}
