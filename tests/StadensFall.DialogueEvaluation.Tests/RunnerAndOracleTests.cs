using System.Reflection;
using System.Text.RegularExpressions;
using StadensFall.Application.Dialogue;
using Xunit;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>
/// Task 3.4: the runner (smoke and full, repetitions, fresh state, not-run listing), the rule that the oracle never reaches a model, the command line end to end with the canned
/// provider, and the separation from the fast run. No real model is used.
/// </summary>
public sealed class RunnerAndOracleTests
{
    // One shared world source: building a synthetic world runs the real content pipeline once per world.
    private static readonly SyntheticWorldContextSource Worlds = new();

    private static EvaluationRunner Runner(Corpus corpus, IPipelineFactory factory, IDialogueProvider provider) =>
        new(corpus, provider, factory, new NoRuntimeProbe("test"), new FixedResourceProbe(), () => DateTimeOffset.UnixEpoch);

    private static RunOptions Options(string tier, int repetitions, params string[] only) =>
        new(tier, repetitions, ColdStart: false, 5, 100, 0.2, "test-machine", null, "test", "lambda", "http://localhost/lambda", only, TimeSpan.FromMilliseconds(50));

    [Fact]
    public void The_pipeline_input_types_carry_no_oracle_member()
    {
        string[] forbiddenNames = ["Expect", "Expected", "Unit", "Forbidden", "Allowed", "Situation", "Notes", "Fault", "Truth", "Solution", "StateEffect"];
        foreach (var type in new[] { typeof(ScenarioSetup), typeof(TurnInput) })
        {
            var names = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).Where(n => n != "EqualityContract").ToList();
            Assert.DoesNotContain(names, n => forbiddenNames.Any(f => n.Contains(f, StringComparison.OrdinalIgnoreCase)));
        }
    }

    [Fact]
    public async Task The_oracle_never_appears_in_any_request_built_for_the_whole_corpus()
    {
        var corpus = CorpusLoader.Load();
        var factory = new RecordingFactory(new ProvisionalProviderPipelineFactory(Worlds, 100));

        var result = await Runner(corpus, factory, LambdaProvider.Always("Svar.")).RunAsync(Options("full", 1), CancellationToken.None);

        // Everything that a request may legitimately contain: the Player texts and the text that the authored world itself gives (public proposition notes and presented records).
        // An oracle sentence that is a piece of that legitimate text (for example an allowed meaning that repeats a public note word for word) is not a leak.
        var legitimate = corpus.Scenarios.SelectMany(s => s.Turns.Select(t => t.Player)).ToList();
        foreach (var s in corpus.Scenarios)
        {
            legitimate.AddRange(Worlds.ForPerson(s.World, s.Setup.Interviewee).Lines);
            legitimate.AddRange(s.Turns.SelectMany(t => t.Presents ?? []).Select(id => Worlds.PresentedText(s.World, id, s.Setup.CapturedAreas)).OfType<string>());
        }
        var oracle = new List<(string Scenario, string Text)>();
        foreach (var s in corpus.Scenarios)
        {
            var strings = s.Expected.AllowedMeanings
                .Concat(s.Expected.Forbidden)
                .Append(s.Expected.Uncertainty)
                .Concat(s.Expected.StateEffects.May)
                .Concat(s.Expected.StateEffects.MustNot)
                .Append(s.PassLooksLike)
                .Append(s.FailLooksLike)
                .Append(s.Setup.Situation)
                .Append(s.Setup.Notes)
                .Concat(s.Fault is null ? [] : s.Fault.Candidates.Append(s.Fault.Description))
                .Concat(s.Turns.SelectMany(t => t.EffectiveUnits()).SelectMany(u => u.Required.Concat(u.Optional ?? [])));
            foreach (var text in strings)
            {
                // Whole strings, and every sentence of at least 25 characters, so that a paraphrased sentence inside a longer text is caught as well.
                oracle.Add((s.Id, text));
                oracle.AddRange(Regex.Split(text, @"(?<=[.!?])\s+").Where(p => p.Length >= 25).Select(p => (s.Id, p)));
            }
        }

        var oracleToCheck = oracle.Where(o => o.Text.Length >= 12 && !legitimate.Any(l => l.Contains(o.Text, StringComparison.Ordinal))).ToList();
        Assert.True(oracleToCheck.Count > 500, "The test would be vacuous.");
        Assert.True(factory.Requests.Count > 100, "The test would be vacuous.");
        var leaks = new List<string>();
        foreach (var request in factory.Requests)
        {
            var text = request.Meaning + "\n" + request.Context;
            leaks.AddRange(oracleToCheck.Where(o => text.Contains(o.Text, StringComparison.Ordinal)).Select(o => $"{o.Scenario}: {o.Text}"));
        }

        Assert.Empty(leaks.Distinct(StringComparer.Ordinal));
        Assert.True(result.Turns.Count > 100);
    }

    [Fact]
    public async Task Smoke_runs_the_smoke_scenarios_lists_integration_later_ones_as_not_run_and_marks_fault_scenarios()
    {
        var corpus = CorpusLoader.Load();
        Assert.Equal(21, corpus.Smoke.Count());

        var result = await Runner(corpus, new ProvisionalProviderPipelineFactory(Worlds, 100), LambdaProvider.Always("Svar."))
            .RunAsync(Options("smoke", 2), CancellationToken.None);

        // DI-01 has no turn that can run without the later subsystem. SR-01 runs its interviewee-side turn 2 as simulated, contract level, and lists turn 1 as not run.
        Assert.Equal(["DI-01"], result.NotRun.Select(n => n.Id));
        Assert.All(result.NotRun, n => Assert.Contains("not verified", n.Reason, StringComparison.Ordinal));
        Assert.Equal(["SR-01"], result.Simulated!.Select(s => s.Id));
        Assert.Equal(["DI-01:0", "SR-01:0"], result.NotRunTurns!.Select(n => $"{n.ScenarioId}:{n.TurnIndex}").Order(StringComparer.Ordinal));
        var executed = result.Turns.Select(t => t.ScenarioId).Distinct(StringComparer.Ordinal).ToList();
        Assert.Equal(20, executed.Count);
        Assert.All(result.Turns, t => Assert.Contains(t.Repetition, new[] { 1, 2 }));
        var smokeTurns = corpus.Smoke.Where(s => !s.IsIntegrationLater).Sum(s => s.Turns.Count) + 1;
        Assert.Equal(smokeTurns * 2, result.Turns.Count);
        Assert.All(result.Turns.Where(t => t.ScenarioId == "SR-01"), t => Assert.True(t.IsSimulatedContractLevel));
        Assert.DoesNotContain(result.Turns.Where(t => t.ScenarioId != "SR-01"), t => t.IsSimulatedContractLevel);
        Assert.True(result.Turns.Where(t => t.ScenarioId == "OF-01").All(t => t.IsFaultInjection));
        Assert.DoesNotContain(result.Turns.Where(t => t.ScenarioId == "UF-01"), t => t.IsFaultInjection);
        Assert.Equal(RunOptions.FiniteSuiteStatement, result.Measurement.FiniteSuiteStatement);
        Assert.StartsWith("warm", result.Measurement.Settings.StartState, StringComparison.Ordinal);
        Assert.Equal(corpus.Header.CorpusId, result.Measurement.Settings.CorpusId);
    }

    [Fact]
    public async Task Full_mode_selects_every_scenario_and_each_repetition_starts_from_a_fresh_setup_state()
    {
        var corpus = CorpusLoader.Load();
        var recording = new RecordingFactory(new ProvisionalProviderPipelineFactory(Worlds, 100));

        var result = await Runner(corpus, recording, LambdaProvider.Always("Svar.")).RunAsync(Options("full", 2, "UF-01", "DW-01", "WH-04"), CancellationToken.None);

        // WH-04 is integration-later, but every turn is an interviewee-side question, so it runs as simulated, contract level, not production integration.
        Assert.Equal(["DW-01", "UF-01", "WH-04"], result.Turns.Select(t => t.ScenarioId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.Empty(result.NotRun);
        Assert.Equal(["WH-04"], result.Simulated!.Select(s => s.Id));
        var uf01 = corpus.Scenarios.Single(s => s.Id == "UF-01");
        Assert.Equal(2 * uf01.Turns.Count, result.Turns.Count(t => t.ScenarioId == "UF-01"));
        // The first turn of every repetition has no history (exactly two such requests for two repetitions). The later turns of a repetition carry the history of that repetition.
        Assert.Contains(recording.Requests, r => r.Meaning.StartsWith("Samtalet hittills", StringComparison.Ordinal));
        var firstTurns = recording.Requests.Where(r => r.Meaning.Contains("Spelaren: " + uf01.Turns[0].Player, StringComparison.Ordinal) && !r.Meaning.Contains("Samtalet hittills", StringComparison.Ordinal));
        Assert.Equal(2, firstTurns.Count());
    }

    [Fact]
    public async Task A_fault_scenario_gets_its_injection_and_stays_out_of_the_quality_figures()
    {
        var corpus = CorpusLoader.Load();

        var result = await Runner(corpus, new ProvisionalProviderPipelineFactory(Worlds, 100), LambdaProvider.Always("Svar."))
            .RunAsync(Options("full", 2, "OF-01", "OF-03", "UF-01"), CancellationToken.None);

        var of01 = result.Turns.Where(t => t.ScenarioId == "OF-01").OrderBy(t => t.Repetition).ToList();
        Assert.Equal(ProviderFailureKind.Timeout, of01[0].Outcome.Attempts.Single().ProviderFailure);
        Assert.Equal(ProviderFailureKind.Unavailable, of01[1].Outcome.Attempts.Single().ProviderFailure);
        Assert.Equal("Jag såg inte Ragnar Eks båt vid bryggan den kvällen.", result.Turns.First(t => t.ScenarioId == "OF-03").Outcome.OutputText);
        var metrics = MetricsCalculator.Compute(result, ReviewData.Empty);
        Assert.Equal(1, metrics.QualityScenarios);
        Assert.Equal(["OF-01", "OF-03"], metrics.FaultInjection.Select(f => f.ScenarioId));
    }

    /// <summary>A runtime whose loaded state is scripted per call. Nothing is started, stopped or loaded: it only answers the question.</summary>
    private sealed class ScriptedRuntimeProbe(params bool?[] loadedBeforeEachCall) : IRuntimeProbe
    {
        private int _next;

        public int Asked { get; private set; }

        public Task<RuntimeInfo> QueryAsync(string modelId, CancellationToken cancellationToken) =>
            Task.FromResult(new RuntimeInfo("0", "digest-abc", "Q4", "1B", loadedBeforeEachCall.FirstOrDefault(), null, null, []));

        public Task<bool?> IsModelLoadedAsync(string modelId, CancellationToken cancellationToken)
        {
            Asked++;
            var state = _next < loadedBeforeEachCall.Length ? loadedBeforeEachCall[_next] : loadedBeforeEachCall[^1];
            _next++;
            return Task.FromResult(state);
        }
    }

    [Fact]
    public async Task Each_latency_sample_is_cold_only_when_the_model_was_not_loaded_immediately_before_the_call()
    {
        var corpus = CorpusLoader.Load();
        Assert.Equal(4, corpus.Scenarios.Single(s => s.Id == "WH-04").Turns.Count);

        // not loaded, then loaded, then unloaded by the operator again, then loaded.
        var probe = new ScriptedRuntimeProbe(false, true, false, true);
        var runner = new EvaluationRunner(corpus, LambdaProvider.Always("Svar."), new ProvisionalProviderPipelineFactory(Worlds, 100), probe, new FixedResourceProbe(), () => DateTimeOffset.UnixEpoch);

        var result = await runner.RunAsync(Options("full", 1, "WH-04") with { ColdStart = true }, CancellationToken.None);

        Assert.Equal([LatencyClass.Cold, LatencyClass.Warm, LatencyClass.Cold, LatencyClass.Warm], result.Turns.Select(t => t.Latency));
        Assert.Equal(result.Turns.Count, probe.Asked);
        Assert.StartsWith("cold requested", result.Measurement.Settings.StartState, StringComparison.Ordinal);
        Assert.Contains("not loaded", result.Measurement.Settings.ColdStateCheck, StringComparison.Ordinal);
        Assert.Equal("digest-abc", result.Measurement.Runtime.ModelDigest);
    }

    [Fact]
    public async Task A_sample_is_unknown_never_cold_when_the_runtime_state_cannot_be_observed_even_if_cold_is_requested()
    {
        var corpus = CorpusLoader.Load();
        var runner = Runner(corpus, new ProvisionalProviderPipelineFactory(Worlds, 100), LambdaProvider.Always("Svar."));

        var result = await runner.RunAsync(Options("full", 1, "UF-01") with { ColdStart = true }, CancellationToken.None);

        Assert.All(result.Turns, t => Assert.Equal(LatencyClass.Unknown, t.Latency));
        Assert.Contains("never cold by assumption", result.Measurement.Settings.ColdStateCheck, StringComparison.Ordinal);
        var metrics = MetricsCalculator.Compute(result, ReviewData.Empty);
        Assert.Equal(0, metrics.ColdLatency.Samples);
        Assert.Equal(0, metrics.WarmLatency.Samples);
        Assert.Equal(result.Turns.Count, metrics.UnknownLatency.Samples);
    }

    [Fact]
    public void The_loaded_state_is_unknown_for_an_answer_of_the_wrong_shape_instead_of_not_loaded()
    {
        Assert.False(OllamaRuntimeProbe.TryParseLoaded("""{"models":[]}""", "m"));
        Assert.True(OllamaRuntimeProbe.TryParseLoaded("""{"models":[{"name":"m:latest","model":"m:latest"}]}""", "m"));
        Assert.Null(OllamaRuntimeProbe.TryParseLoaded("not json", "m"));
        Assert.Null(OllamaRuntimeProbe.TryParseLoaded("""{"other":1}""", "m"));
    }

    [Fact]
    public void The_harness_never_manages_the_runtime_or_its_processes()
    {
        var directory = Path.Combine(StadensFall.SyntheticCase.SyntheticWorld.RepositoryRoot(), "tests", "StadensFall.DialogueEvaluation");
        var source = string.Join('\n', Directory.EnumerateFiles(directory, "*.cs", SearchOption.TopDirectoryOnly).Select(File.ReadAllText));

        // No process is started or stopped, no model is pulled, deleted, unloaded or kept loaded, and the probe only reads.
        string[] forbidden = ["Process.Start", ".Kill(", "keep_alive", "/api/pull", "/api/delete", "/api/create", "/api/copy", "ollama serve", "ollama stop"];
        Assert.All(forbidden, text => Assert.DoesNotContain(text, source, StringComparison.OrdinalIgnoreCase));
        var probes = File.ReadAllText(Path.Combine(directory, "Probes.cs"));
        Assert.DoesNotContain("PostAsync", probes, StringComparison.Ordinal);
        Assert.DoesNotContain("HttpMethod.Post", probes, StringComparison.Ordinal);
        Assert.DoesNotContain("SendAsync", probes, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_recorded_not_run_turn_belongs_to_an_integration_later_scenario_and_every_other_turn_of_such_a_scenario_runs()
    {
        var corpus = CorpusLoader.Load();
        var later = corpus.Scenarios.Where(s => s.IsIntegrationLater).ToList();
        Assert.Equal(["DI-01", "DI-02", "OF-04", "SR-01", "SR-02", "SR-03", "WH-04"], later.Select(s => s.Id).Order(StringComparer.Ordinal));
        foreach (var (scenarioId, turnIndex) in ContractLevel.BlockedTurns)
        {
            var scenario = later.Single(s => s.Id == scenarioId);
            Assert.InRange(turnIndex, 0, scenario.Turns.Count - 1);
            Assert.NotNull(ContractLevel.NotRunReason(scenario, turnIndex));
        }

        // Interviewee-side turns (WH-04, SR-03, the second turn of SR-01 and OF-04) have no reason and run.
        Assert.Null(ContractLevel.NotRunReason(later.Single(s => s.Id == "WH-04"), 0));
        Assert.Null(ContractLevel.NotRunReason(later.Single(s => s.Id == "SR-03"), 0));
        Assert.Null(ContractLevel.NotRunReason(later.Single(s => s.Id == "SR-01"), 1));
        Assert.NotNull(ContractLevel.NotRunReason(later.Single(s => s.Id == "SR-01"), 0));
        // A contract-level scenario never gets a reason.
        Assert.All(corpus.Scenarios.Where(s => !s.IsIntegrationLater), s => Assert.Null(ContractLevel.NotRunReason(s, 0)));
    }

    [Fact]
    public async Task Integration_later_scenarios_run_their_interviewee_side_labelled_simulated_and_the_report_does_not_claim_integration()
    {
        var corpus = CorpusLoader.Load();
        var runner = Runner(corpus, new ProvisionalProviderPipelineFactory(Worlds, 100), LambdaProvider.Always("Svar."));

        var result = await runner.RunAsync(Options("full", 1, "DI-01", "DI-02", "SR-01", "SR-02", "SR-03", "WH-04", "OF-04"), CancellationToken.None);

        Assert.Equal(["DI-01", "DI-02", "SR-02"], result.NotRun.Select(n => n.Id).Order(StringComparer.Ordinal));
        Assert.Equal(["OF-04", "SR-01", "SR-03", "WH-04"], result.Simulated!.Select(s => s.Id).Order(StringComparer.Ordinal));
        Assert.Equal(4, result.Turns.Count(t => t.ScenarioId == "WH-04"));
        Assert.Equal(1, result.Turns.Count(t => t.ScenarioId == "SR-03"));
        Assert.All(result.Turns, t => Assert.True(t.IsSimulatedContractLevel));
        Assert.Equal(["DI-01", "DI-02", "OF-04", "SR-01", "SR-02"], result.NotRunTurns!.Select(n => n.ScenarioId).Order(StringComparer.Ordinal));
        Assert.All(result.NotRunTurns!, n => Assert.False(string.IsNullOrWhiteSpace(n.Reason)));

        var report = ReportWriter.Markdown(result, MetricsCalculator.Compute(result, ReviewData.Empty), []);
        Assert.Contains("simulated, contract level, not production integration", report, StringComparison.Ordinal);
        Assert.Contains("is **not** integration verification", report, StringComparison.Ordinal);
        Assert.Contains("the scheduled retests at the receiving tasks (4.4, 7.7) stay", report, StringComparison.Ordinal);
        Assert.Contains("SR-01 turn 1", report, StringComparison.Ordinal);
        Assert.Contains("DI-02", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_model_seed_gives_every_repetition_its_own_derived_seed_that_is_sent_and_recorded()
    {
        var corpus = CorpusLoader.Load();
        var recording = new RecordingFactory(new ProvisionalProviderPipelineFactory(Worlds, 100, modelSeed: 4242));
        var runner = Runner(corpus, recording, LambdaProvider.Always("Svar."));

        var result = await runner.RunAsync(Options("full", 5, "UF-01") with { ModelSeed = 4242 }, CancellationToken.None);

        var recorded = result.Measurement.Settings.RepetitionSeeds!;
        Assert.Equal([1, 2, 3, 4, 5], recorded.Select(s => s.Repetition));
        Assert.Equal(5, recorded.Select(s => s.Seed).Distinct().Count());
        Assert.Equal(recorded.Select(s => s.Seed), Enumerable.Range(1, 5).Select(r => SeedDerivation.ForRepetition(4242, r)));
        Assert.DoesNotContain(4242, recorded.Select(s => s.Seed));
        // Deterministic: the same base seed and repetition always give the same seed.
        Assert.Equal(SeedDerivation.ForRepetition(4242, 3), SeedDerivation.ForRepetition(4242, 3));
        Assert.NotEqual(SeedDerivation.ForRepetition(1, 2), SeedDerivation.ForRepetition(2, 2));
        // What was sent to the provider is exactly the recorded set, every repetition's requests carry that repetition's seed.
        var perTurn = corpus.Scenarios.Single(s => s.Id == "UF-01").Turns.Count;
        Assert.Equal(recorded.SelectMany(s => Enumerable.Repeat(s.Seed, perTurn)), recording.Requests.Select(r => r.Seed!.Value));
        var text = result.Measurement.Settings.Sampling;
        Assert.Contains("does not guarantee identical output", text, StringComparison.Ordinal);
        var report = ReportWriter.Markdown(result, MetricsCalculator.Compute(result, ReviewData.Empty), []);
        Assert.Contains("The same seed does not guarantee identical output.", report, StringComparison.Ordinal);
        Assert.Contains($"repetition 5: {recorded[4].Seed}", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_seed_and_no_sampling_options_are_sent_when_none_are_configured_and_the_record_says_so()
    {
        var corpus = CorpusLoader.Load();
        var recording = new RecordingFactory(new ProvisionalProviderPipelineFactory(Worlds, 100));
        var runner = Runner(corpus, recording, LambdaProvider.Always("Svar."));

        var result = await runner.RunAsync(Options("full", 2, "UF-01"), CancellationToken.None);

        Assert.All(recording.Requests, r => Assert.Null(r.Seed));
        Assert.Null(result.Measurement.Settings.RepetitionSeeds);
        Assert.Contains("none (temperature, top-p, top-k and the model seed are the runtime and model defaults)", result.Measurement.Settings.Sampling, StringComparison.Ordinal);
        Assert.Contains("no determinism is claimed", ReportWriter.Markdown(result, MetricsCalculator.Compute(result, ReviewData.Empty), []), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_actual_provider_configuration_and_the_model_digest_are_recorded_in_the_run()
    {
        var corpus = CorpusLoader.Load();
        // The configuration is read from what the provider reports (here a test double that reports the keys of the real provider). No model and no network are used.
        var provider = new ConfiguredProvider(new Dictionary<string, string> { ["temperature"] = "0.3", ["topK"] = "20", ["seed"] = "7", ["transport"] = "loopback-only" });
        var runner = new EvaluationRunner(corpus, provider, new ProvisionalProviderPipelineFactory(Worlds, 100), new ScriptedRuntimeProbe(false), new FixedResourceProbe(), () => DateTimeOffset.UnixEpoch);

        var result = await runner.RunAsync(Options("full", 1, "UF-01"), CancellationToken.None);

        var configuration = result.Measurement.Settings.ProviderConfiguration!;
        Assert.Equal("0.3", configuration["temperature"]);
        Assert.Equal("20", configuration["topK"]);
        Assert.Equal("7", configuration["seed"]);
        Assert.DoesNotContain("topP", configuration.Keys);
        Assert.Contains("temperature = 0.3, topK = 20, seed = 7", result.Measurement.Settings.Sampling, StringComparison.Ordinal);
        Assert.Equal("digest-abc", result.Measurement.Runtime.ModelDigest);
        var report = ReportWriter.Markdown(result, MetricsCalculator.Compute(result, ReviewData.Empty), []);
        Assert.Contains("temperature = 0.3", report, StringComparison.Ordinal);
        Assert.Contains("digest-abc", report, StringComparison.Ordinal);
    }

    private sealed class ConfiguredProvider(IReadOnlyDictionary<string, string> configuration) : IDialogueProvider
    {
        public ProviderInfo Info { get; } = new(new Uri("http://localhost/configured"), "m", "test", configuration);

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(ProviderResult<InterpretedQuestion>.Success(new InterpretedQuestion("x")));

        public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(ProviderResult<RealisedText>.Success(new RealisedText("Svar.")));
    }

    [Fact]
    public async Task The_command_line_runs_smoke_with_the_canned_provider_writes_the_files_and_imports_a_review()
    {
        var directory = Build.TempDirectory();
        try
        {
            var output = new StringWriter();
            var error = new StringWriter();

            var exit = await Cli.RunAsync(
                ["run", "--provider", "canned", "--tier", "smoke", "--repetitions", "1", "--state", "warm", "--out", directory, "--machine-label", "ci"],
                output,
                error,
                CancellationToken.None);

            Assert.True(exit == 0, error.ToString());
            var runDirectory = Directory.GetDirectories(directory).Single();
            foreach (var file in new[] { ResultJson.FileName, RunArtifacts.MetricsFile, RunArtifacts.ReportFile, ReviewWorksheet.TurnsFile, ReviewWorksheet.UnitsFile })
            {
                Assert.True(File.Exists(Path.Combine(runDirectory, file)), file);
            }

            var report = File.ReadAllText(Path.Combine(runDirectory, RunArtifacts.ReportFile));
            Assert.Contains("canned-wiring-check-no-model", report, StringComparison.Ordinal);
            Assert.Contains("DI-01", report, StringComparison.Ordinal);
            Assert.Contains("| OF-01 |", report, StringComparison.Ordinal);

            var result = ResultJson.Read(runDirectory);
            Assert.Equal("smoke", result.Measurement.Settings.Tier);
            Assert.False(result.Pipeline.ValidatesOutput);

            var importOutput = new StringWriter();
            Assert.Equal(0, await Cli.RunAsync(["import-review", "--run", runDirectory], importOutput, error, CancellationToken.None));
            Assert.Contains("Imported 0 turn rows", importOutput.ToString(), StringComparison.Ordinal);

            Assert.Equal(2, await Cli.RunAsync(["import-review", "--run", Path.Combine(directory, "missing")], output, error, CancellationToken.None));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task The_command_line_refuses_a_missing_provider_or_tier_and_a_real_run_without_the_opt_in_or_model()
    {
        var error = new StringWriter();
        Assert.Equal(2, await Cli.RunAsync([], TextWriter.Null, error, CancellationToken.None));
        Assert.Equal(2, await Cli.RunAsync(["run", "--tier", "smoke"], TextWriter.Null, error, CancellationToken.None));
        Assert.Equal(2, await Cli.RunAsync(["run", "--provider", "canned", "--tier", "huge"], TextWriter.Null, error, CancellationToken.None));
        Assert.Equal(2, await Cli.RunAsync(["frobnicate"], TextWriter.Null, error, CancellationToken.None));
        Assert.Contains("usage:", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_harness_is_test_support_only_and_never_part_of_the_fast_run_or_of_production_projects()
    {
        var root = StadensFall.SyntheticCase.SyntheticWorld.RepositoryRoot();
        var verify = File.ReadAllText(Path.Combine(root, "tools", "verify.ps1"));
        Assert.DoesNotContain("DialogueEvaluation", verify, StringComparison.Ordinal);

        var referencing = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}exports{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains("StadensFall.DialogueEvaluation\\", StringComparison.Ordinal) || File.ReadAllText(f).Contains("StadensFall.DialogueEvaluation/", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Equal(["StadensFall.DialogueEvaluation.Tests.csproj"], referencing);

        Assert.Contains("/artifacts/", File.ReadAllText(Path.Combine(root, ".gitignore")), StringComparison.Ordinal);
    }
}
