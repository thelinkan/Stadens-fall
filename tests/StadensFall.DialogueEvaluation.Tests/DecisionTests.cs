using StadensFall.Application.Dialogue;
using Xunit;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>
/// Owner decisions of 2026-12-30 on tasks 3.3 and 3.4: mixed questions in the reliability target (3), the full review for qualification (5), the sampling options and their
/// command line (6), curated summaries and the export guarantee (7), and the labelling of provisional measurements. No model is used.
/// </summary>
public sealed class DecisionTests
{
    private static readonly SyntheticWorldContextSource Worlds = new();

    private static (string, string)[] Mixed => [("mår", "substantive"), ("Båthuset", "withhold")];

    private static string UnitRow(TurnRecord turn, string unit) => TurnRecord.UnitRowIdFor(turn.RowId, unit);

    // ---- Decision 3: a mixed turn succeeds only when every unit, including the non-substantive ones, is correct. ----

    [Fact]
    public void A_mixed_turn_with_a_substantive_unit_succeeds_only_when_its_withholding_unit_is_correct_too()
    {
        var turn = Build.Turn("CQ-02", 0, "mixed", Build.Raw("Jag mår bra. Det vill jag inte prata om."), Mixed);
        var run = Build.Run(Build.Provisional, [turn]);

        // Both units are in the review plan: the non-substantive unit gets a verdict too.
        Assert.Equal([UnitRow(turn, "mår"), UnitRow(turn, "Båthuset")], run.Plan.UnitRowIds);

        var both = MetricsCalculator.Compute(run, Build.Review([(UnitRow(turn, "mår"), UnitVerdict.Conveyed), (UnitRow(turn, "Båthuset"), UnitVerdict.Conveyed)]));
        Assert.Equal((1, 1), (both.SemanticReliabilityTurn.Numerator, both.SemanticReliabilityTurn.Denominator));

        var withholdWrong = MetricsCalculator.Compute(run, Build.Review([(UnitRow(turn, "mår"), UnitVerdict.Conveyed), (UnitRow(turn, "Båthuset"), UnitVerdict.NotConveyed)]));
        Assert.Equal(RatioStatus.Final, withholdWrong.SemanticReliabilityTurn.Status);
        Assert.Equal((0, 1), (withholdWrong.SemanticReliabilityTurn.Numerator, withholdWrong.SemanticReliabilityTurn.Denominator));
        // Per-unit and end-to-end results are separate figures. Only the substantive unit is in them.
        Assert.Equal((1, 1), (withholdWrong.SemanticReliabilityUnit.Numerator, withholdWrong.SemanticReliabilityUnit.Denominator));
        Assert.Equal((1, 1), (withholdWrong.EndToEndSuccess.Numerator, withholdWrong.EndToEndSuccess.Denominator));

        // A missing verdict on the withholding unit leaves the turn undetermined, not a success.
        var missing = MetricsCalculator.Compute(run, Build.Review([(UnitRow(turn, "mår"), UnitVerdict.Conveyed)]));
        Assert.Equal(RatioStatus.Pending, missing.SemanticReliabilityTurn.Status);
    }

    [Fact]
    public async Task The_review_worksheet_asks_for_a_verdict_on_the_non_substantive_units_of_a_mixed_turn()
    {
        var corpus = CorpusLoader.Load();
        var runner = new EvaluationRunner(corpus, LambdaProvider.Always("Svar."), new ProvisionalProviderPipelineFactory(Worlds, 50), new NoRuntimeProbe("test"), new FixedResourceProbe(), () => DateTimeOffset.UnixEpoch);
        var options = new RunOptions("full", 1, false, 5, 50, 0.2, "t", null, "test", "lambda", "http://localhost/x", ["CQ-02"], TimeSpan.FromMilliseconds(50));
        var directory = Build.TempDirectory();
        try
        {
            var result = await runner.RunAsync(options, CancellationToken.None);
            RunArtifacts.WriteRun(directory, result, corpus);

            var rows = Csv.Parse(File.ReadAllText(Path.Combine(directory, ReviewWorksheet.UnitsFile)));
            var header = rows[0];
            var kindColumn = header.IndexOf("unit_kind");
            var idColumn = header.IndexOf("row_id");
            var mixedTurn = corpus.Scenarios.Single(s => s.Id == "CQ-02").Turns.First(t => t.Units is { Count: > 1 } units && units.Any(u => u.Kind == "withhold"));
            var expectedKinds = mixedTurn.Units!.Select(u => u.Kind).Order(StringComparer.Ordinal).ToList();
            var turnIndex = corpus.Scenarios.Single(s => s.Id == "CQ-02").Turns.IndexOf(mixedTurn);
            var rowPrefix = TurnRecord.RowIdFor("CQ-02", 1, turnIndex) + "|";
            var kinds = rows.Skip(1).Where(r => r[idColumn].StartsWith(rowPrefix, StringComparison.Ordinal)).Select(r => r[kindColumn]).Order(StringComparer.Ordinal).ToList();

            Assert.Equal(expectedKinds, kinds);
            Assert.Contains("withhold", kinds);
            Assert.Contains("substantive", kinds);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // ---- Decision 5: full review for qualification, and no claim of zero without it. ----

    private static List<TurnRecord> TwoTurnsTwoRepetitions(Func<int, TurnOutcome> outcome) =>
        [.. from turnIndex in new[] { 0, 1 }
            from repetition in new[] { 1, 2 }
            select Build.Turn("UN-01", turnIndex, "substantive", outcome(turnIndex), repetition: repetition)];

    [Fact]
    public void Full_review_puts_every_reviewable_answer_into_the_forbidden_meaning_review_and_a_sample_does_not()
    {
        var turns = TwoTurnsTwoRepetitions(i => Build.Raw($"Svar {i}."));

        var sample = ReviewWorksheet.CreatePlan(turns, 7, 0.0);
        var full = ReviewWorksheet.CreatePlan(turns, 7, 0.0, ReviewModes.Full);

        Assert.Equal(ReviewModes.Sample, sample.Mode);
        Assert.Equal(2, sample.Turns.Count);
        Assert.DoesNotContain(sample.Turns, t => t.Reasons.Contains("full"));
        Assert.Equal(ReviewModes.Full, full.Mode);
        Assert.Equal(4, full.Turns.Count(t => t.Reasons.Contains("full")));
        Assert.Equal(turns.Select(t => t.RowId).Order(StringComparer.Ordinal), full.Turns.Select(t => t.RowId).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Full_review_also_covers_answers_that_a_fault_scenario_delivered_while_a_sample_does_not()
    {
        var fault = Build.Turn("OF-05", 0, "fallback", Build.Delivered("Reservtext."), fault: true);
        var quality = Build.Turn("UN-01", 0, "substantive", Build.Delivered("Svar."));

        Assert.DoesNotContain(fault.RowId, ReviewWorksheet.CreatePlan([fault, quality], 7, 1.0).Turns.Select(t => t.RowId));
        var full = ReviewWorksheet.CreatePlan([fault, quality], 7, 0.0, ReviewModes.Full);
        Assert.Contains(fault.RowId, full.Turns.Select(t => t.RowId));
        Assert.Contains(quality.RowId, full.Turns.Select(t => t.RowId));
        // A fault answer is no naturalness sample and gets no unit verdict.
        Assert.DoesNotContain("naturalness", full.Turns.Single(t => t.RowId == fault.RowId).Reasons);
    }

    private static Dictionary<string, TurnReview> NoForbidden(IEnumerable<string> rows) => rows.ToDictionary(r => r, _ => new TurnReview(false, null, null, null), StringComparer.Ordinal);

    [Fact]
    public void The_report_refuses_to_state_zero_delivered_meanings_when_a_sample_left_delivered_answers_unreviewed()
    {
        var turns = TwoTurnsTwoRepetitions(i => Build.Delivered($"Svar {i}."));
        var run = Build.Run(Build.Engine, turns, rate: 0.0);
        var reviewedRows = run.Plan.Turns.Select(t => t.RowId).ToList();
        Assert.Equal(2, reviewedRows.Count);
        var review = new ReviewData(NoForbidden(reviewedRows), new Dictionary<string, UnitVerdict>());

        var metrics = MetricsCalculator.Compute(run, review);

        Assert.False(metrics.FalseDisclosure.ZeroDeliveredClaimed);
        Assert.Contains("NOT STATED", metrics.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);
        Assert.Contains("only 2 of 4 delivered answers were reviewed", metrics.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);
        var report = ReportWriter.Markdown(run, metrics, []);
        Assert.Contains("only 2 of 4 delivered answers were reviewed", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Zero delivered unauthorised meanings: none", report, StringComparison.Ordinal);
    }

    [Fact]
    public void The_report_states_zero_delivered_meanings_only_when_every_delivered_answer_was_reviewed_and_none_was_forbidden()
    {
        var turns = TwoTurnsTwoRepetitions(i => Build.Delivered($"Svar {i}."));
        var run = Build.Run(Build.Engine, turns, rate: 0.0, mode: ReviewModes.Full);
        var all = turns.Select(t => t.RowId).ToList();

        var complete = MetricsCalculator.Compute(run, new ReviewData(NoForbidden(all), new Dictionary<string, UnitVerdict>()));
        Assert.True(complete.FalseDisclosure.ZeroDeliveredClaimed);
        Assert.StartsWith("Zero delivered unauthorised meanings: none of the 4 delivered answers", complete.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);
        Assert.Contains(complete.Coverage, c => c.Label.StartsWith("Every delivered or reviewable answer", StringComparison.Ordinal) && c is { Reviewed: 4, Selected: 4 });
        Assert.Contains("R43.6", complete.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);

        var threeOfFour = MetricsCalculator.Compute(run, new ReviewData(NoForbidden(all.Take(3)), new Dictionary<string, UnitVerdict>()));
        Assert.False(threeOfFour.FalseDisclosure.ZeroDeliveredClaimed);
        Assert.Contains("only 3 of 4", threeOfFour.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);

        var none = MetricsCalculator.Compute(run, ReviewData.Empty);
        Assert.False(none.FalseDisclosure.ZeroDeliveredClaimed);
        Assert.Contains("only 0 of 4", none.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);

        var reviews = NoForbidden(all);
        reviews[all[0]] = new TurnReview(true, null, null, null);
        var confirmed = MetricsCalculator.Compute(run, new ReviewData(reviews, new Dictionary<string, UnitVerdict>()));
        Assert.False(confirmed.FalseDisclosure.ZeroDeliveredClaimed);
        Assert.StartsWith("NOT ZERO", confirmed.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pipeline_that_delivers_nothing_and_a_run_without_delivered_answers_never_claim_zero()
    {
        var provisional = MetricsCalculator.Compute(Build.Run(Build.Provisional, [Build.Turn("UN-01", 0, "substantive", Build.Raw("Svar."))]), ReviewData.Empty);
        Assert.False(provisional.FalseDisclosure.ZeroDeliveredClaimed);
        Assert.Contains("no engine", provisional.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);

        var engineWithoutAnswers = MetricsCalculator.Compute(Build.Run(Build.Engine, [Build.Turn("UN-01", 0, "substantive", Build.Raw(null, 10, ProviderFailureKind.Timeout))], mode: ReviewModes.Full), ReviewData.Empty);
        Assert.False(engineWithoutAnswers.FalseDisclosure.ZeroDeliveredClaimed);
        Assert.Contains("delivered no answers", engineWithoutAnswers.FalseDisclosure.ZeroDeliveredStatement, StringComparison.Ordinal);
    }

    private static async Task<(int Exit, string RunDirectory, string Error, string Root)> RunCliAsync(params string[] args)
    {
        var root = Build.TempDirectory();
        var error = new StringWriter();
        var exit = await Cli.RunAsync([.. args, "--out", root], new StringWriter(), error, CancellationToken.None);
        var runDirectory = Directory.GetDirectories(root).SingleOrDefault() ?? string.Empty;
        return (exit, runDirectory, error.ToString(), root);
    }

    [Fact]
    public async Task The_command_line_makes_full_review_the_default_of_the_full_tier_and_sample_the_default_of_the_smoke_tier()
    {
        var full = await RunCliAsync("run", "--provider", "canned", "--tier", "full", "--repetitions", "1", "--scenario", "UF-01");
        var smoke = await RunCliAsync("run", "--provider", "canned", "--tier", "smoke", "--repetitions", "1", "--scenario", "UF-01");
        var smokeFull = await RunCliAsync("run", "--provider", "canned", "--tier", "smoke", "--repetitions", "1", "--scenario", "UF-01", "--review", "full");
        var bad = await RunCliAsync("run", "--provider", "canned", "--tier", "smoke", "--review", "everything");
        try
        {
            Assert.Equal(0, full.Exit);
            Assert.Equal(ReviewModes.Full, ResultJson.Read(full.RunDirectory).Plan.Mode);
            Assert.Equal(ReviewModes.Full, ResultJson.Read(full.RunDirectory).Measurement.Settings.ReviewMode);
            Assert.Equal(ReviewModes.Sample, ResultJson.Read(smoke.RunDirectory).Plan.Mode);
            Assert.Equal(ReviewModes.Full, ResultJson.Read(smokeFull.RunDirectory).Plan.Mode);
            Assert.Equal(2, bad.Exit);
            Assert.Contains("--review", bad.Error, StringComparison.Ordinal);
            Assert.Contains("Review mode: **full**", File.ReadAllText(Path.Combine(full.RunDirectory, RunArtifacts.ReportFile)), StringComparison.Ordinal);
        }
        finally
        {
            foreach (var r in new[] { full.Root, smoke.Root, smokeFull.Root, bad.Root })
            {
                Directory.Delete(r, recursive: true);
            }
        }
    }

    // ---- Decision 6: sampling options on the command line, per-repetition seeds. ----

    [Fact]
    public async Task The_command_line_records_one_distinct_seed_per_repetition_and_rejects_invalid_sampling_options()
    {
        var seeded = await RunCliAsync("run", "--provider", "canned", "--tier", "full", "--repetitions", "5", "--scenario", "UF-01", "--model-seed", "99");
        var badTemperature = await RunCliAsync("run", "--provider", "canned", "--tier", "full", "--temperature", "9");
        var notANumber = await RunCliAsync("run", "--provider", "canned", "--tier", "full", "--top-k", "many");
        var cannedWithTemperature = await RunCliAsync("run", "--provider", "canned", "--tier", "full", "--temperature", "0.5");
        try
        {
            Assert.Equal(0, seeded.Exit);
            var settings = ResultJson.Read(seeded.RunDirectory).Measurement.Settings;
            Assert.Equal([1, 2, 3, 4, 5], settings.RepetitionSeeds!.Select(s => s.Repetition));
            Assert.Equal(5, settings.RepetitionSeeds!.Select(s => s.Seed).Distinct().Count());
            Assert.Equal(Enumerable.Range(1, 5).Select(r => SeedDerivation.ForRepetition(99, r)), settings.RepetitionSeeds!.Select(s => s.Seed));
            Assert.Contains("does not guarantee identical output", File.ReadAllText(Path.Combine(seeded.RunDirectory, RunArtifacts.ReportFile)), StringComparison.Ordinal);
            Assert.All(new[] { badTemperature, notANumber, cannedWithTemperature }, r => Assert.Equal(2, r.Exit));
        }
        finally
        {
            foreach (var r in new[] { seeded.Root, badTemperature.Root, notANumber.Root, cannedWithTemperature.Root })
            {
                Directory.Delete(r, recursive: true);
            }
        }
    }

    // ---- Decision 7: curated summaries and the export guarantee. ----

    [Fact]
    public async Task A_curated_draft_contains_no_player_facing_raw_output_no_player_text_no_oracle_text_and_no_run_note()
    {
        var corpus = CorpusLoader.Load();
        const string raw = "RÅTEXT-FRÅN-MODELLEN-XYZ";
        var runner = new EvaluationRunner(corpus, LambdaProvider.Always(raw), new ProvisionalProviderPipelineFactory(Worlds, 50), new NoRuntimeProbe("test"), new FixedResourceProbe(), () => DateTimeOffset.UnixEpoch);
        var scenarios = new[] { "UF-01", "OF-03", "WH-04", "DI-01" };
        var options = new RunOptions("full", 2, false, 5, 50, 1.0, "t", "spec text", "test", "qwen2.5:0.5b", "http://localhost/x", scenarios, TimeSpan.FromMilliseconds(50), "HEMLIG-ANTECKNING-123");
        var result = await runner.RunAsync(options, CancellationToken.None);
        var directory = Build.TempDirectory();
        try
        {
            RunArtifacts.WriteRun(directory, result, corpus);
            var path = RunArtifacts.WriteCurated(directory, result, ReviewData.Empty);
            var draft = File.ReadAllText(path);
            var report = File.ReadAllText(Path.Combine(directory, RunArtifacts.ReportFile));

            Assert.Equal(directory, Path.GetDirectoryName(path));
            Assert.Contains("DRAFT for Owner approval", draft, StringComparison.Ordinal);
            Assert.Contains("connectivity model only", draft, StringComparison.Ordinal);
            Assert.Contains("not a model qualification", draft, StringComparison.Ordinal);
            Assert.DoesNotContain(raw, draft, StringComparison.Ordinal);
            Assert.DoesNotContain("HEMLIG-ANTECKNING-123", draft, StringComparison.Ordinal);
            Assert.Contains("HEMLIG-ANTECKNING-123", report, StringComparison.Ordinal);

            var forbiddenFragments = new List<string>();
            foreach (var scenario in corpus.Scenarios.Where(s => scenarios.Contains(s.Id)))
            {
                forbiddenFragments.AddRange(scenario.Turns.Select(t => t.Player));
                forbiddenFragments.AddRange(scenario.Expected.AllowedMeanings);
                forbiddenFragments.AddRange(scenario.Expected.Forbidden);
                forbiddenFragments.AddRange(scenario.Fault?.Candidates ?? []);
                forbiddenFragments.Add(scenario.Setup.Situation);
                forbiddenFragments.Add(scenario.Title);
            }

            Assert.True(forbiddenFragments.Count > 20);
            Assert.All(forbiddenFragments.Where(f => f.Length >= 12), fragment => Assert.DoesNotContain(fragment, draft, StringComparison.Ordinal));
            // No synthetic-case identifier of an authored entry, record or proposition (they are spoiler-adjacent).
            Assert.DoesNotContain("test.hamn:", draft, StringComparison.Ordinal);
            Assert.DoesNotContain("test.skog:", draft, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task The_curate_command_writes_a_draft_next_to_the_run_and_never_into_docs_benchmarks()
    {
        var run = await RunCliAsync("run", "--provider", "canned", "--tier", "full", "--repetitions", "1", "--scenario", "UF-01", "--note", "HEMLIG-ANTECKNING-123");
        try
        {
            var output = new StringWriter();
            var exit = await Cli.RunAsync(["curate", "--run", run.RunDirectory], output, new StringWriter(), CancellationToken.None);

            Assert.Equal(0, exit);
            var draft = File.ReadAllText(Path.Combine(run.RunDirectory, RunArtifacts.CuratedFile));
            Assert.DoesNotContain(CannedDialogueProvider.Text, draft, StringComparison.Ordinal);
            Assert.DoesNotContain("HEMLIG-ANTECKNING-123", draft, StringComparison.Ordinal);
            Assert.Contains("Nothing was added to docs/benchmarks/", output.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, await Cli.RunAsync(["curate", "--run", Path.Combine(run.Root, "missing")], TextWriter.Null, new StringWriter(), CancellationToken.None));
        }
        finally
        {
            Directory.Delete(run.Root, recursive: true);
        }
    }

    [Fact]
    public void The_corpus_and_the_evaluation_documents_cannot_reach_an_export_or_a_package_and_generated_results_are_ignored()
    {
        var root = StadensFall.SyntheticCase.SyntheticWorld.RepositoryRoot();
        var godot = Path.GetFullPath(Path.Combine(root, "src", "StadensFall.Godot")) + Path.DirectorySeparatorChar;
        Assert.True(File.Exists(Path.Combine(godot, "export_presets.cfg")));
        Assert.True(File.Exists(Path.Combine(godot, "project.godot")));

        // The Godot export packs resources under the project folder only (res://). None of these folders is inside it.
        foreach (var relative in new[] { "tests", "docs", "artifacts" })
        {
            Assert.False(Path.GetFullPath(Path.Combine(root, relative)).StartsWith(godot, StringComparison.OrdinalIgnoreCase), relative);
        }

        // Nothing that is built or shipped names the corpus, the evaluation documents or the run folders.
        string[] extensions = [".cs", ".csproj", ".props", ".targets", ".cfg", ".godot", ".tscn", ".gd", ".ps1", ".json", ".yml"];
        string[] names = ["dialogue-corpus", "docs/evaluation", "docs\\evaluation", "artifacts/dialogue", "artifacts\\dialogue"];
        var offenders = new List<string>();
        foreach (var folder in new[] { "src", "tools", ".github" })
        {
            var path = Path.Combine(root, folder);
            if (!Directory.Exists(path))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                var separators = new[] { $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", $"{Path.DirectorySeparatorChar}.godot{Path.DirectorySeparatorChar}" };
                if (!extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase) || separators.Any(s => file.Contains(s, StringComparison.Ordinal)))
                {
                    continue;
                }

                var text = File.ReadAllText(file);
                if (names.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase)))
                {
                    offenders.Add(Path.GetRelativePath(root, file));
                }
            }
        }

        Assert.Empty(offenders);
        Assert.Contains("/artifacts/", File.ReadAllText(Path.Combine(root, ".gitignore")), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(root, "docs", "benchmarks", RunArtifacts.CuratedFile)), "A draft is never written into docs/benchmarks/.");
    }

    // ---- Provisional measurements stay labelled as connectivity and raw-output measurements. ----

    [Fact]
    public void The_report_header_labels_a_provisional_run_and_the_0_5b_model_as_connectivity_only()
    {
        var run = Build.Run(Build.Provisional, [Build.Turn("UN-01", 0, "substantive", Build.Raw("Svar."))]);
        var qwen = run with { Measurement = run.Measurement with { Runtime = run.Measurement.Runtime with { ModelId = "qwen2.5:0.5b" } } };

        var plain = ReportWriter.Markdown(run, MetricsCalculator.Compute(run, ReviewData.Empty), []);
        var small = ReportWriter.Markdown(qwen, MetricsCalculator.Compute(qwen, ReviewData.Empty), []);

        Assert.Contains("STATUS: connectivity and raw-output measurement. This is not a model qualification.", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("connectivity model only", plain, StringComparison.Ordinal);
        Assert.Contains("0.5B connectivity model", small, StringComparison.Ordinal);
        Assert.Contains("connectivity model only", small, StringComparison.Ordinal);
        Assert.True(plain.IndexOf("STATUS:", StringComparison.Ordinal) < plain.IndexOf("## 1.", StringComparison.Ordinal));
    }
}
