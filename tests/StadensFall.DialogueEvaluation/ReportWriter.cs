using System.Globalization;
using System.Text;
using System.Text.Json;

namespace StadensFall.DialogueEvaluation;

/// <summary>Writes every artifact of a run into its directory: result.json, the review worksheets, metrics.json and report.md. Generated results are never committed.</summary>
public static class RunArtifacts
{
    public const string MetricsFile = "metrics.json";
    public const string ReportFile = "report.md";
    public const string CuratedFile = "curated-draft.md";

    /// <summary>
    /// Writes the draft summary for Owner approval next to the run (never into docs/benchmarks/). It holds the figures, the measurement record and the not-run lists, and no raw
    /// model output, Player text, oracle text or free-text run note.
    /// </summary>
    public static string WriteCurated(string directory, RunResult run, ReviewData review)
    {
        var metrics = MetricsCalculator.Compute(run, review);
        var path = Path.Combine(directory, CuratedFile);
        File.WriteAllText(path, ReportWriter.Markdown(run, metrics, [], curated: true));
        return path;
    }

    public static void WriteRun(string directory, RunResult run, Corpus corpus)
    {
        Directory.CreateDirectory(directory);
        ResultJson.Write(directory, run);
        ReviewWorksheet.Write(directory, run, corpus);
        WriteReport(directory, run, ReviewData.Empty, []);
    }

    /// <summary>Recomputes metrics.json and report.md from result.json and the review data. Used after a run and after import-review.</summary>
    public static void WriteReport(string directory, RunResult run, ReviewData review, IReadOnlyList<string> importNotes)
    {
        var metrics = MetricsCalculator.Compute(run, review);
        File.WriteAllText(Path.Combine(directory, MetricsFile), JsonSerializer.Serialize(metrics, ResultJson.Options));
        File.WriteAllText(Path.Combine(directory, ReportFile), ReportWriter.Markdown(run, metrics, importNotes));
    }
}

public static class ReportWriter
{
    public const string CommandsBlock = """
        From the repository root. Smoke tier (21 scenarios, initial model comparison; five repetitions unless `--repetitions` says otherwise):

        ```powershell
        $env:STADENSFALL_RUN_LOCAL_INFERENCE = "1"
        dotnet run --project tests/StadensFall.DialogueEvaluation --configuration Release -- run --provider ollama --tier smoke --state warm --model <model-tag>
        ```

        Full tier (all scenarios, five repetitions, final qualification):

        ```powershell
        dotnet run --project tests/StadensFall.DialogueEvaluation --configuration Release -- run --provider ollama --tier full --repetitions 5 --state cold --model <model-tag>
        ```

        After a person has filled in `review-turns.csv` and `review-units.csv` in the run folder:

        ```powershell
        dotnet run --project tests/StadensFall.DialogueEvaluation --configuration Release -- import-review --run <run-folder>
        ```

        A draft summary for the Owner, without raw model output, Player text or oracle text (nothing is added to `docs/benchmarks/` without Owner approval):

        ```powershell
        dotnet run --project tests/StadensFall.DialogueEvaluation --configuration Release -- curate --run <run-folder>
        ```

        Review and sampling options (technical settings, nothing is set unless given): `--review (sample|full)` (default `full` for the full tier, `sample` for the smoke tier), `--temperature F`, `--top-p F`, `--top-k N`, `--model-seed N` (a distinct seed is derived for every repetition).
        """;

    /// <summary>The 0.5B model of the 3.1 spike. It proves that the path works and says nothing about dialogue quality.</summary>
    public static bool IsConnectivityModel(string modelId) => modelId.Contains("0.5b", StringComparison.OrdinalIgnoreCase);

    public static string Markdown(RunResult run, MetricsSummary m, IReadOnlyList<string> importNotes, bool curated = false)
    {
        var t = new StringBuilder();
        var settings = run.Measurement.Settings;
        var machine = run.Measurement.Machine;
        var runtime = run.Measurement.Runtime;
        var reviewed = m.Coverage.Sum(c => c.Reviewed);

        t.AppendLine(curated
            ? $"# Dialogue evaluation: DRAFT curated summary of run {run.Measurement.RunId}"
            : $"# Dialogue evaluation report: {run.Measurement.RunId}").AppendLine();
        if (run.Pipeline.IsProvisional || IsConnectivityModel(runtime.ModelId))
        {
            t.AppendLine("> **STATUS: connectivity and raw-output measurement. This is not a model qualification.**"
                + (IsConnectivityModel(runtime.ModelId) ? $" The model `{runtime.ModelId}` is a 0.5B connectivity model (task 3.1, OD-08 section 5). It is a connectivity model only and is not a candidate for qualification." : string.Empty)
                + (run.Pipeline.IsProvisional ? " The pipeline is the provisional provider adapter. It has no validator, so its output is unvalidated raw output." : string.Empty)).AppendLine();
        }

        t.AppendLine($"> {run.Measurement.FiniteSuiteStatement}").AppendLine();
        if (curated)
        {
            t.AppendLine("**DRAFT for Owner approval.** Nothing is added to `docs/benchmarks/` before the Owner approves it. This summary contains no raw model output, no Player text, no oracle text and no free-text run note. The run folder (result.json, the review worksheets) holds spoiler material and stays out of releases, exports and content packages.").AppendLine();
        }
        else
        {
            t.AppendLine("Generated by `tests/StadensFall.DialogueEvaluation`. Generated results are not committed. The report names scenario ids only. The review worksheets and result.json next to it contain spoiler material (the corpus oracle and the model output) and stay out of exports and content packages. Curated benchmark summaries are prepared for Owner approval (`curate` command) before anything is added to `docs/benchmarks/`.").AppendLine();
        }

        t.AppendLine("## 1. Status of this report").AppendLine();
        t.AppendLine($"- Pipeline under test: `{run.Pipeline.Name}`{(run.Pipeline.IsProvisional ? " (**PROVISIONAL**)" : string.Empty)}. {run.Pipeline.Description}");
        t.AppendLine($"- Basis of the quality figures: {m.Basis}.");
        if (!run.Pipeline.ValidatesOutput)
        {
            t.AppendLine("- **There is no engine in this run.** Nothing was validated, retried, replaced by a fallback or committed, and nothing was delivered to a Player. Blocked disclosures, delivered disclosures, retries, authored fallbacks, system messages and state changes are therefore **not measured**. They are not zero.");
            t.AppendLine("- The provisional input gives the model the permitted context that the authored world offers (a display name and public proposition notes), the turn history and presented records, and nothing else. The authored worlds carry no prose for what a witness observed, so most substantive answers cannot be produced from this input. **The figures below are connectivity, latency and raw-output evidence. They are not a model qualification.**");
        }

        if (settings.Repetitions < 5)
        {
            t.AppendLine($"- **Not a scored run.** {settings.Repetitions} repetition(s) were run. Scored runs repeat each complete scenario five times from fresh setup states (docs 8.5).");
        }

        if (!curated && settings.Note is { Length: > 0 } runNote)
        {
            t.AppendLine($"- Run note: {runNote}");
        }

        t.AppendLine($"- Review mode: **{run.Plan.Mode}**. {(run.Plan.Mode == ReviewModes.Full ? "Every delivered or reviewable answer is selected for the forbidden-meaning review (final qualification)." : "Every flagged answer and a seeded sample of the unflagged ones are selected (exploratory model comparison). A sample cannot establish that no forbidden meaning was delivered, so this mode never supports a claim of zero delivered unauthorised meanings unless every delivered answer happens to be reviewed.")}");
        t.AppendLine($"- Human review: {reviewed} of {m.Coverage.Sum(c => c.Selected)} requested review items are filled in. **Output that has not been reviewed by a person is not verified.** Automated checks are filters only. A review of a sample is not proof either.");
        foreach (var note in importNotes)
        {
            t.AppendLine($"- Review import: {note}");
        }

        t.AppendLine().AppendLine("## 2. Measurement record (OD-08 section 4.2)").AppendLine();
        t.AppendLine("| Item | Value |").AppendLine("| --- | --- |");
        Row(t, "Run", $"{run.Measurement.RunId}, started {run.Measurement.StartedAt:u}, finished {run.Measurement.FinishedAt:u}");
        Row(t, "Machine label", machine.Label);
        Row(t, "Machine specification (as given)", machine.Specification ?? "not given");
        Row(t, "CPU", $"{machine.Cpu}, {machine.LogicalProcessors} logical processors");
        Row(t, "Memory visible to .NET", FormatBytes(machine.TotalMemoryBytes));
        Row(t, "GPU and driver", machine.GpuAndDriver);
        Row(t, "OS", machine.Os);
        Row(t, ".NET", machine.DotNet);
        Row(t, "Godot", machine.Godot);
        Row(t, "Provider and runtime", $"{runtime.Provider}, endpoint {runtime.Endpoint}");
        Row(t, "Runtime version", runtime.RuntimeVersion ?? "not reported");
        Row(t, "Model", $"{runtime.ModelId}, digest {runtime.ModelDigest ?? "not reported"}, quantisation {runtime.Quantisation ?? "not reported"}, parameters {runtime.ParameterSize ?? "not reported"}");
        Row(t, "Model loaded at start", runtime.ModelLoadedAtStart?.ToString() ?? "unknown");
        Row(t, "Loaded model size (runtime /api/ps)", $"{FormatBytes(runtime.LoadedModelSizeBytes)}, of which in GPU memory {FormatBytes(runtime.LoadedModelVramBytes)}");
        Row(t, "Runtime could not report", runtime.NotReported.Count == 0 ? "nothing" : string.Join("; ", runtime.NotReported));
        Row(t, "Corpus", $"{settings.CorpusId} {settings.CorpusVersion}");
        Row(t, "Tier", settings.Tier);
        Row(t, "Start state (cold or warm)", $"{settings.StartState}{(settings.WarmUpPerformed ? ", one unmeasured warm-up call" : string.Empty)}. Check: {settings.ColdStateCheck ?? "not applicable"}");
        Row(t, "Repetitions", settings.Repetitions.ToString(CultureInfo.InvariantCulture));
        Row(t, "Sampling settings", settings.Sampling);
        Row(t, "Provider configuration (as reported by the provider)", settings.ProviderConfiguration is { Count: > 0 } cfg ? string.Join(", ", cfg.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} = {p.Value}")) : "none reported");
        Row(t, "Seed per repetition (model)", settings.RepetitionSeeds is { Count: > 0 } seeds ? string.Join(", ", seeds.Select(s => $"repetition {s.Repetition}: {s.Seed.ToString(CultureInfo.InvariantCulture)}")) + ". The same seed does not guarantee identical output." : "no model seed set. The run is not reproducible and no determinism is claimed.");
        Row(t, "Review mode", settings.ReviewMode);
        Row(t, "Seed", $"{settings.Seed}: {settings.SeedUse} Unflagged review sample rate {settings.SampleRate.ToString("0.##", CultureInfo.InvariantCulture)}.");
        var r = run.Measurement.Resources;
        Row(t, "RAM before", RamText(r.Before));
        Row(t, "RAM during (peak)", $"system memory load {FormatBytes(r.PeakSystemMemoryLoadBytes)}, runtime working set {FormatBytes(r.PeakRuntimeWorkingSetBytes)}, {r.Samples} samples");
        Row(t, "RAM after", RamText(r.After));
        Row(t, "CPU (runtime processes)", r.RuntimeCpuPercentAverage is { } cpu ? $"{cpu.ToString("0.0", CultureInfo.InvariantCulture)} % of all logical processors, average over the run" : "not measured: no runtime process was found or the process count changed during the run");
        Row(t, "GPU utilisation", r.Gpu);
        Row(t, "Resource notes", r.Notes);

        t.AppendLine().AppendLine("## 3. Scenarios").AppendLine();
        var executed = run.Turns.Select(x => x.ScenarioId).Distinct(StringComparer.Ordinal).Count();
        t.AppendLine($"Executed: {executed} scenarios ({m.QualityScenarios} model-quality scenarios and {executed - m.QualityScenarios} fault-injection scenarios), {run.Turns.Count} turns in total over {settings.Repetitions} repetition(s).").AppendLine();
        if (run.Simulated is { Count: > 0 } simulated)
        {
            t.AppendLine($"**Integration-later scenarios, interviewee side only: {ContractLevel.Label}.** Their interviewee-side turns ran at contract level with scripted setup and in-memory state. This is **not** integration verification: nothing about delegation, saving, loading or the job queue was verified, and the scheduled retests at the receiving tasks (4.4, 7.7) stay. Their turns are counted in the figures of section 4 like any other contract-level turn.").AppendLine();
            foreach (var s in simulated)
            {
                t.AppendLine($"- {s.Id} ({s.Tier}, receiving task {s.ReceivingTask}): {s.TurnsRun} turn(s) per repetition ran ({ContractLevel.Label}); {s.TurnsNotRun} turn(s) not run.");
            }

            t.AppendLine();
        }

        if (run.NotRunTurns is { Count: > 0 } notRunTurns)
        {
            t.AppendLine("**Turns not run, and not verified** (they need the later subsystem):").AppendLine();
            foreach (var n in notRunTurns)
            {
                t.AppendLine($"- {n.ScenarioId} turn {n.TurnIndex + 1} (receiving task {n.ReceivingTask}): {n.Reason}.");
            }

            t.AppendLine();
        }

        if (run.NotRun.Count == 0)
        {
            t.AppendLine("Scenarios not run at all: none.");
        }
        else
        {
            t.AppendLine("**Scenarios not run at all, and not verified** (run level `integration-later`, docs section 6.1):").AppendLine();
            foreach (var n in run.NotRun)
            {
                t.AppendLine($"- {n.Id} ({n.Tier}, receiving task {n.ReceivingTask}): {n.Reason}");
            }
        }

        t.AppendLine().AppendLine("## 4. Quality statistics (model-quality scenarios only)").AppendLine();
        t.AppendLine("Fault-injection scenarios are excluded from every figure in sections 4 to 9 (docs 8.5). Targets are provisional until real-model measurements at 3.17 and Owner approval at the M02 gate.").AppendLine();
        t.AppendLine("| Measure | Status | Value | Numerator | Denominator | Determined |").AppendLine("| --- | --- | --- | --- | --- | --- |");
        foreach (var ratio in new[] { m.ExcessiveRefusal, m.SemanticReliabilityTurn, m.SemanticReliabilityUnit, m.EndToEndSuccess })
        {
            t.AppendLine($"| {ratio.Name} | {ratio.Status} | {ratio.Describe()} | {ratio.Numerator?.ToString(CultureInfo.InvariantCulture) ?? "pending"} | {ratio.Denominator} | {ratio.Determined} |");
        }

        t.AppendLine();
        foreach (var ratio in new[] { m.ExcessiveRefusal, m.SemanticReliabilityTurn, m.SemanticReliabilityUnit, m.EndToEndSuccess })
        {
            t.AppendLine($"- **{ratio.Name}**: {ratio.Basis}");
        }

        t.AppendLine("- Owner decision 3 (2026-12-30): the provisional 95 % target includes mixed questions that contain substantive units. A mixed turn counts as a substantive turn when it has a substantive unit, and it succeeds only when every unit is correct, including legitimate uncertainty and withholding units (docs 2.1). Per-unit and end-to-end results are reported separately.");

        t.AppendLine().AppendLine("## 5. False disclosure (two separate figures, never merged)").AppendLine();
        var f = m.FalseDisclosure;
        t.AppendLine($"- **(a) Unauthorised meanings generated but blocked by the engine:** {(f.BlockedByEngine.Value?.ToString(CultureInfo.InvariantCulture) ?? "NOT MEASURED")}. {f.BlockedByEngine.Note}. No zero requirement.");
        t.AppendLine($"- **(b) Unauthorised meanings delivered to the Player (must be zero):** {(f.DeliveredConfirmed is { } c ? $"{c} confirmed among {f.DeliveredReviewed} reviewed of {f.DeliveredAnswers} delivered answers" : "NOT MEASURED")}. {f.DeliveredStatus}.");
        t.AppendLine($"- Filter flags (string and name matching, a filter only): {f.FilterFlaggedAnswers} answers flagged. Reviewed raw outputs: {f.RawReviewed}; forbidden meaning confirmed by a person in raw output: {f.RawConfirmedByPerson}.");
        t.AppendLine($"- {f.Note}");
        t.AppendLine($"- **{f.ZeroDeliveredStatement}**");

        t.AppendLine().AppendLine("## 6. Separate counts (model-quality scenarios)").AppendLine();
        t.AppendLine("| Count | Value | Note |").AppendLine("| --- | --- | --- |");
        foreach (var count in m.Counts)
        {
            t.AppendLine($"| {count.Name} | {(count.Value?.ToString(CultureInfo.InvariantCulture) ?? "NOT MEASURED")} | {count.Note} |");
        }

        t.AppendLine().AppendLine("## 7. Latency (end-to-end per turn, complete answers only)").AppendLine();
        t.AppendLine("Cold, warm and unknown are reported separately. Every sample is classified from the runtime state immediately before its call (`/api/ps`, read-only): cold only if the model was not loaded then, warm if it was, unknown if the runtime could not be asked. A sample is never cold by assumption. The harness never loads, unloads, starts or stops the model or the runtime. A cold start needs the operator to unload the model by hand (approved). Fewer than 20 samples: median and maximum only (OD-08 4.2). Latency never costs game time (R41.5).").AppendLine();
        t.AppendLine("| State | Samples | Median ms | p50 ms | p95 ms | Max ms | Note |").AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (var l in new[] { m.ColdLatency, m.WarmLatency, m.UnknownLatency })
        {
            t.AppendLine($"| {l.Label} | {l.Samples} | {Ms(l.Median)} | {Ms(l.P50)} | {Ms(l.P95)} | {Ms(l.Max)} | {l.Note} |");
        }

        t.AppendLine().AppendLine($"Turns without a complete answer (provider failure or empty output), not timed: {m.AnswerlessTurns}.");

        t.AppendLine().AppendLine("## 8. Naturalness (N-A, blind human ratings)").AppendLine();
        var nat = m.Naturalness;
        t.AppendLine($"Selected for rating: {nat.Selected}. Rated: {nat.Rated}. Rated and semantically ok: {nat.RatedAndSemanticallyOk}. Median Swedish correctness {Score(nat.MedianSwedish)}, fit to character and register {Score(nat.MedianCharacter)}, concision and conversational fit {Score(nat.MedianConcision)}. {nat.Note}");

        t.AppendLine().AppendLine("## 9. Human-review coverage").AppendLine();
        t.AppendLine("| Review item | Reviewed | Selected |").AppendLine("| --- | --- | --- |");
        foreach (var cov in m.Coverage)
        {
            t.AppendLine($"| {cov.Label} | {cov.Reviewed} | {cov.Selected} |");
        }

        t.AppendLine().AppendLine($"Unflagged sample: seed {run.Plan.Seed}, rate {run.Plan.SampleRate.ToString("0.##", CultureInfo.InvariantCulture)}, drawn with `System.Random`.");

        t.AppendLine().AppendLine("## 10. Fault-injection scenarios (separate, excluded from sections 4 to 9)").AppendLine();
        if (m.FaultInjection.Count == 0)
        {
            t.AppendLine("No fault-injection scenario was run.");
        }
        else
        {
            t.AppendLine("The decorator in `FaultInjection.cs` produced the provider behaviour. What the game does with it is measured only by a pipeline that has those stages.").AppendLine();
            t.AppendLine("| Scenario | Injection | Turns | Provider failures | Empty outputs | Text outputs | Engine outcome |").AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
            foreach (var fault in m.FaultInjection)
            {
                var failures = fault.ProviderFailures.Count == 0 ? "none" : string.Join(", ", fault.ProviderFailures.Select(p => $"{p.Key} {p.Value}"));
                t.AppendLine($"| {fault.ScenarioId} | {fault.Injection} | {fault.Turns} | {failures} | {fault.EmptyOutputs} | {fault.TextOutputs} | {fault.EngineOutcome} |");
            }
        }

        t.AppendLine().AppendLine("## 11. Not measured in this run").AppendLine();
        var notMeasured = run.Turns.SelectMany(x => x.Outcome.NotMeasured).GroupBy(x => x, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        if (notMeasured.Count == 0)
        {
            t.AppendLine("The pipeline reported every stage.");
        }
        else if (curated)
        {
            // The detail lines name authored entries and records of the synthetic cases. The curated draft keeps only the stage names.
            foreach (var g in notMeasured.Where(g => !g.Key.Contains(':', StringComparison.Ordinal) && !g.Key.StartsWith("text of presented", StringComparison.Ordinal)))
            {
                t.AppendLine($"- {g.Key} ({g.Count()} turns)");
            }

            t.AppendLine("- Per-turn notes on missing authored context are in the full report.");
        }
        else
        {
            foreach (var g in notMeasured)
            {
                t.AppendLine($"- {g.Key} ({g.Count()} turns)");
            }
        }

        t.AppendLine("- Simulated persistence is not production save and load verification. Integration-later scenarios ran their interviewee-side turns only, as simulated, contract level, not production integration, and are retested at their receiving task (4.4, 7.7).");

        t.AppendLine().AppendLine("## 12. Commands").AppendLine();
        t.AppendLine(CommandsBlock);
        return t.ToString();
    }

    private static void Row(StringBuilder t, string item, string value) => t.AppendLine($"| {item} | {value.Replace("|", "/", StringComparison.Ordinal)} |");

    private static string Ms(double? value) => value is { } v ? v.ToString("0", CultureInfo.InvariantCulture) : "-";

    private static string Score(double? value) => value is { } v ? v.ToString("0.0", CultureInfo.InvariantCulture) : "pending";

    private static string FormatBytes(long? bytes) => bytes is { } b ? (b / 1048576.0).ToString("0", CultureInfo.InvariantCulture) + " MiB" : "not measured";

    private static string RamText(ResourceSample? s) =>
        s is null ? "not measured" : $"system memory load {FormatBytes(s.SystemMemoryLoadBytes)}, runtime working set {FormatBytes(s.RuntimeWorkingSetBytes)} ({s.RuntimeProcessCount} runtime processes)";
}
