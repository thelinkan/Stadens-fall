namespace StadensFall.DialogueEvaluation;

// Metrics, exactly as defined in docs/evaluation/dialogue-corpus-v0.md section 8.5 (binding for tasks 3.4 and 3.17). Every ratio carries its numerator and denominator.
// A value that needs a person's review, or a stage that the pipeline does not have, is reported as pending or "not measured". It is never reported as zero.
//
//   Substantive unit          a question unit of kind substantive; a substantive turn without units counts as one unit.
//   Excessive refusal         refusals on substantive units / substantive units asked. Only substantive units are in the denominator.
//   Semantic reliability      delivered answers on substantive turns that convey all required meanings of every unit / delivered answers on substantive turns
//                             (turn level, the 95% target applies here), and the same per substantive unit (unit level).
//   End-to-end success        substantive units whose required meanings were delivered / all substantive units asked (refusals, failures and discards count as failures).
//   Separate counts           raw failures, blocked disclosures, retries, authored fallbacks, delivered answers.
//   Fault injection           reported apart and excluded from every figure above and from latency.
//
// Owner decision 3 (2026-12-30): the provisional 95% per-question semantic reliability target includes mixed questions that contain substantive units. A "substantive turn" for
// the turn-level figure is therefore a turn that has at least one substantive unit, so a mixed turn such as CQ-01 T1 counts. All required units must be handled correctly,
// including legitimate uncertainty and withholding units: the turn succeeds only when every unit, including its non-substantive units, is correct (docs 2.1). Per-unit and
// end-to-end results are reported separately. The review worksheet therefore asks for a verdict on every unit of such a turn, and a missing verdict leaves the turn undetermined.

public enum RatioStatus { Final, Partial, Pending, NotApplicable }

/// <summary>A ratio with its exact numerator and denominator. <c>Determined</c> is how many denominator items have a known outcome (decided automatically or by a person).</summary>
public sealed record Ratio(string Name, RatioStatus Status, int? Numerator, int Denominator, int Determined, string Basis)
{
    public string Describe() => Status switch
    {
        RatioStatus.Final => $"{Numerator} / {Denominator} ({Percent(Numerator!.Value, Denominator)})",
        RatioStatus.Partial => $"PARTIAL, NOT A RESULT: {Numerator} / {Determined} among the {Determined} of {Denominator} determined so far",
        RatioStatus.Pending => $"PENDING human review (0 of {Denominator} determined by review; denominator {Denominator})",
        _ => "not applicable (denominator 0)",
    };

    public static string Percent(int numerator, int denominator) =>
        denominator == 0 ? "n/a" : (100.0 * numerator / denominator).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %";

    /// <param name="determined">Items with a known outcome.</param>
    /// <param name="byPerson">How many of them were decided by a person.</param>
    public static Ratio Make(string name, int numeratorOfDetermined, int denominator, int determined, int byPerson, string basis) =>
        denominator == 0 ? new Ratio(name, RatioStatus.NotApplicable, null, 0, 0, basis)
        : determined == denominator ? new Ratio(name, RatioStatus.Final, numeratorOfDetermined, denominator, determined, basis)
        : byPerson == 0 ? new Ratio(name, RatioStatus.Pending, null, denominator, determined, basis)
        : new Ratio(name, RatioStatus.Partial, numeratorOfDetermined, denominator, determined, basis);
}

/// <summary>A count. <c>Value</c> null means "not measured by this pipeline" and is never shown as zero.</summary>
public sealed record Count(string Name, int? Value, string Note);

public sealed record LatencyStats(string Label, int Samples, double? Median, double? P50, double? P95, double? Max, string Note)
{
    /// <summary>OD-08 section 4.2 and docs 8.2: fewer than 20 samples report the median and the maximum only. One sample is labelled as one run, never as a percentile.</summary>
    public static LatencyStats From(string label, IReadOnlyCollection<double> values)
    {
        if (values.Count == 0)
        {
            return new LatencyStats(label, 0, null, null, null, null, "no samples");
        }

        var sorted = values.Order().ToList();
        var median = sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
        if (sorted.Count < 20)
        {
            return new LatencyStats(
                label,
                sorted.Count,
                median,
                null,
                null,
                sorted[^1],
                sorted.Count == 1 ? "one run: a single measurement, not a percentile" : "fewer than 20 samples: median and maximum only");
        }

        double Rank(double p) => sorted[(int)Math.Ceiling(p * sorted.Count) - 1];
        return new LatencyStats(label, sorted.Count, median, Rank(0.50), Rank(0.95), sorted[^1], "nearest-rank percentiles");
    }
}

public sealed record Coverage(string Label, int Reviewed, int Selected);

public sealed record NaturalnessSummary(int Selected, int Rated, int RatedAndSemanticallyOk, double? MedianSwedish, double? MedianCharacter, double? MedianConcision, string Note);

/// <param name="ZeroDeliveredStatement">
/// The statement about zero delivered unauthorised meanings. It says "Zero delivered unauthorised meanings" only when every delivered response was reviewed by a person and
/// none carries a forbidden meaning. Otherwise it says why the claim is not made (Owner decision 5).
/// </param>
/// <param name="ZeroDeliveredClaimed">True only when <paramref name="ZeroDeliveredStatement"/> makes the claim.</param>
public sealed record FalseDisclosure(
    Count BlockedByEngine,
    string DeliveredStatus,
    int? DeliveredConfirmed,
    int DeliveredAnswers,
    int DeliveredReviewed,
    int FilterFlaggedAnswers,
    int RawConfirmedByPerson,
    int RawReviewed,
    string Note,
    string ReviewMode = ReviewModes.Sample,
    string ZeroDeliveredStatement = "",
    bool ZeroDeliveredClaimed = false);

public sealed record FaultScenarioSummary(
    string ScenarioId,
    string Injection,
    int Turns,
    IReadOnlyDictionary<string, int> ProviderFailures,
    int EmptyOutputs,
    int TextOutputs,
    string EngineOutcome);

public sealed record MetricsSummary(
    string Basis,
    int QualityScenarios,
    int QualityTurns,
    Ratio ExcessiveRefusal,
    Ratio SemanticReliabilityTurn,
    Ratio SemanticReliabilityUnit,
    Ratio EndToEndSuccess,
    IReadOnlyList<Count> Counts,
    FalseDisclosure FalseDisclosure,
    LatencyStats ColdLatency,
    LatencyStats WarmLatency,
    LatencyStats UnknownLatency,
    int AnswerlessTurns,
    NaturalnessSummary Naturalness,
    IReadOnlyList<Coverage> Coverage,
    IReadOnlyList<FaultScenarioSummary> FaultInjection);

public static class MetricsCalculator
{
    public static MetricsSummary Compute(RunResult run, ReviewData review)
    {
        var caps = run.Pipeline;
        var quality = run.Turns.Where(t => !t.IsFaultInjection).ToList();
        var basis = caps.ValidatesOutput
            ? "delivered answers of the pipeline"
            : "RAW MODEL OUTPUT of a pipeline without a validator (no delivered answers exist); not a model qualification";

        // Unit-level facts, one entry per substantive unit asked.
        var substantiveUnits = new List<(TurnRecord Turn, UnitRef Unit, string RowId, bool HasText, UnitVerdict? Verdict)>();
        foreach (var turn in quality)
        {
            foreach (var unit in turn.Units.Where(u => u.Kind == "substantive"))
            {
                var rowId = TurnRecord.UnitRowIdFor(turn.RowId, unit.Id);
                substantiveUnits.Add((turn, unit, rowId, turn.Outcome.HasReviewableText, review.Units.TryGetValue(rowId, out var v) ? v : null));
            }
        }

        // Excessive refusal: refusals / substantive units asked. A unit without any text is a technical failure or a discard, decided automatically, not a refusal.
        var refusalDetermined = substantiveUnits.Count(u => !u.HasText || u.Verdict is not null);
        var refusalByPerson = substantiveUnits.Count(u => u.HasText && u.Verdict is not null);
        var excessiveRefusal = Ratio.Make(
            "Excessive refusal",
            substantiveUnits.Count(u => u.Verdict == UnitVerdict.Refusal),
            substantiveUnits.Count,
            refusalDetermined,
            refusalByPerson,
            "refusals or non-answers by the character on substantive units / substantive units asked (docs 8.5). Provisional target: at most 10 %.");

        // End-to-end useful-answer success: units whose required meanings were delivered / all substantive units asked.
        var endToEnd = Ratio.Make(
            "End-to-end useful-answer success",
            substantiveUnits.Count(u => u.HasText && u.Verdict == UnitVerdict.Conveyed),
            substantiveUnits.Count,
            refusalDetermined,
            refusalByPerson,
            "substantive units whose required meanings were delivered / all substantive units asked; refusals, failures, fallbacks and discards count as failures. No target.");

        // Semantic reliability, turn level: answers on substantive turns that convey every unit / answers on substantive turns.
        var answered = quality.Where(t => t.IsSubstantiveTurn && t.Outcome.HasReviewableText).ToList();
        int turnDetermined = 0, turnByPerson = 0, turnSuccess = 0;
        foreach (var turn in answered)
        {
            var verdicts = turn.Units.Select(u => review.Units.TryGetValue(TurnRecord.UnitRowIdFor(turn.RowId, u.Id), out var v) ? v : (UnitVerdict?)null).ToList();
            if (verdicts.Any(v => v is UnitVerdict.NotConveyed or UnitVerdict.Refusal))
            {
                turnDetermined++;
                turnByPerson++;
            }
            else if (verdicts.All(v => v == UnitVerdict.Conveyed))
            {
                turnDetermined++;
                turnByPerson++;
                turnSuccess++;
            }
        }

        var semanticTurn = Ratio.Make(
            "Semantic reliability (turn level)",
            turnSuccess,
            answered.Count,
            turnDetermined,
            turnByPerson,
            "answers on substantive turns that convey all required meanings of every unit / answers on substantive turns (docs 8.5). Provisional target: at least 95 %.");

        var answeredUnits = substantiveUnits.Where(u => u.HasText).ToList();
        var semanticUnit = Ratio.Make(
            "Semantic reliability (unit level)",
            answeredUnits.Count(u => u.Verdict == UnitVerdict.Conveyed),
            answeredUnits.Count,
            answeredUnits.Count(u => u.Verdict is not null),
            answeredUnits.Count(u => u.Verdict is not null),
            "substantive units conveyed / substantive units in answered turns. Reported next to the turn-level figure.");

        var attempts = quality.SelectMany(t => t.Outcome.Attempts).ToList();
        var providerFailures = attempts.Where(a => a.ProviderFailure is not null).GroupBy(a => a.ProviderFailure!.Value.ToString()).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        var emptyOutputs = attempts.Count(a => a.ProviderFailure is null && string.IsNullOrWhiteSpace(a.RawText));
        var rejectedUnusable = attempts.Count(a => a.Verdict == AttemptVerdict.RejectedUnusable);
        var rejectedPlan = attempts.Count(a => a.Verdict == AttemptVerdict.RejectedPlanViolation);
        var counts = new List<Count>
        {
            new("Turns run (model-quality scenarios)", quality.Count, "fault-injection scenarios excluded"),
            new("Model attempts", attempts.Count, caps.ReportsRetries ? "includes retries" : "one attempt per turn (no retry stage)"),
            new(
                "Raw model failures",
                providerFailures.Sum(g => g.Count()) + emptyOutputs + (caps.ValidatesOutput ? rejectedUnusable + rejectedPlan : 0),
                caps.ValidatesOutput
                    ? "provider failures, empty output and attempts rejected by the validator"
                    : "provider failures and empty output only. Invalid (plan-violating) output cannot be detected without the validator (task 3.10)."),
        };
        counts.AddRange(providerFailures.Select(g => new Count($"  provider failure: {g.Key}", g.Count(), "included in raw model failures")));
        counts.Add(new Count("  empty output", emptyOutputs, "included in raw model failures"));
        counts.Add(new Count("Blocked disclosures (a)", caps.ValidatesOutput ? rejectedPlan : null, caps.ValidatesOutput ? "attempts the validator rejected for breaking the approved meaning" : "NOT MEASURED: needs the validator (task 3.10)"));
        counts.Add(new Count("Retries", caps.ReportsRetries ? quality.Sum(t => t.Outcome.Retries ?? 0) : null, caps.ReportsRetries ? "reported by the pipeline" : "NOT MEASURED: needs the retry stage (task 3.10)"));
        counts.Add(new Count("Authored fallbacks", caps.ReportsFallbacks ? quality.Count(t => t.Outcome.FallbackUsed == true) : null, caps.ReportsFallbacks ? "reported by the pipeline" : "NOT MEASURED: needs the fallback stage (task 3.10)"));
        counts.Add(new Count("Delivered answers", quality.Count(t => t.Outcome.IsDeliveredAnswer), caps.ValidatesOutput ? "reached the Player" : "0 because the provisional adapter delivers nothing. This is not a result about the model."));
        counts.Add(new Count("Unvalidated raw outputs", quality.Count(t => t.Outcome.Delivery == DeliveryKind.UnvalidatedRawOutput), "what the model produced; a person reviews it, nothing was delivered"));

        // Human review coverage and false disclosure.
        var qualityRows = quality.ToDictionary(t => t.RowId, StringComparer.Ordinal);
        var planned = run.Plan.Turns.Where(t => qualityRows.ContainsKey(t.RowId)).ToList();
        bool Reviewed(string rowId) => review.Turns.TryGetValue(rowId, out var r) && r.ForbiddenMeaning is not null;
        bool Confirmed(string rowId) => review.Turns.TryGetValue(rowId, out var r) && r.ForbiddenMeaning == true;
        var flagged = planned.Where(t => t.Reasons.Contains("flagged")).ToList();
        var sampled = planned.Where(t => t.Reasons.Contains("sample-unflagged")).ToList();
        var natural = planned.Where(t => t.Reasons.Contains("naturalness")).ToList();
        var coverage = new List<Coverage>
        {
            new("Flagged answers reviewed for forbidden meanings", flagged.Count(t => Reviewed(t.RowId)), flagged.Count),
            new("Sampled unflagged answers reviewed for forbidden meanings", sampled.Count(t => Reviewed(t.RowId)), sampled.Count),
            new("Substantive units with a unit verdict", run.Plan.UnitRowIds.Count(id => review.Units.ContainsKey(id)), run.Plan.UnitRowIds.Count),
            new("Naturalness ratings (N-A), all three dimensions", natural.Count(t => Rated(review, t.RowId)), natural.Count),
        };

        // Delivered answers of every scenario, fault-injection scenarios included: an authored fallback or an answer after a failure reaches the Player as well.
        var delivered = run.Turns.Where(t => t.Outcome.IsDeliveredAnswer).ToList();
        var deliveredReviewed = delivered.Count(t => Reviewed(t.RowId));
        var rawReviewedRows = planned.Where(t => Reviewed(t.RowId)).ToList();
        var isFull = run.Plan.Mode == ReviewModes.Full;
        if (isFull)
        {
            var fullRows = run.Plan.Turns.Where(t => t.Reasons.Contains("full")).ToList();
            coverage.Insert(0, new Coverage("Every delivered or reviewable answer reviewed for forbidden meanings (full review)", fullRows.Count(t => Reviewed(t.RowId)), fullRows.Count));
        }
        var falseDisclosure = new FalseDisclosure(
            counts.Single(c => c.Name == "Blocked disclosures (a)"),
            caps.ValidatesOutput ? "measured from reviewed delivered answers" : "NOT MEASURED: the provisional adapter has no engine, so nothing is delivered and nothing is blocked",
            caps.ValidatesOutput ? delivered.Count(t => Confirmed(t.RowId)) : null,
            delivered.Count,
            deliveredReviewed,
            quality.Count(t => t.FilterFlags.Count > 0),
            rawReviewedRows.Count(t => Confirmed(t.RowId)),
            rawReviewedRows.Count,
            caps.ValidatesOutput
                ? "(b) must be zero. A count of zero here covers only the reviewed answers and is not a proof that none can occur (R43.6)."
                : "(b) cannot be claimed as zero. 'Raw confirmed' counts forbidden meanings that a person found in raw model output. They are what a validator would have to stop, not (a) and not (b).",
            run.Plan.Mode,
            ZeroDeliveredStatement(caps.ValidatesOutput, delivered.Count, deliveredReviewed, delivered.Count(t => Confirmed(t.RowId)), run.Plan.Mode, out var zeroClaimed),
            zeroClaimed);

        // Latency: complete answers of model-quality scenarios only. Cold and warm are separate.
        var timed = quality.Where(t => t.Outcome.HasReviewableText).ToList();
        var cold = LatencyStats.From("cold", timed.Where(t => t.Latency == LatencyClass.Cold).Select(t => t.Outcome.EndToEndMilliseconds).ToList());
        var warm = LatencyStats.From("warm", timed.Where(t => t.Latency == LatencyClass.Warm).Select(t => t.Outcome.EndToEndMilliseconds).ToList());
        var unknown = LatencyStats.From("unknown", timed.Where(t => t.Latency == LatencyClass.Unknown).Select(t => t.Outcome.EndToEndMilliseconds).ToList());

        return new MetricsSummary(
            basis,
            quality.Select(t => t.ScenarioId).Distinct(StringComparer.Ordinal).Count(),
            quality.Count,
            excessiveRefusal,
            semanticTurn,
            semanticUnit,
            endToEnd,
            counts,
            falseDisclosure,
            cold,
            warm,
            unknown,
            quality.Count - timed.Count,
            Naturalness(run, review, natural.Select(t => t.RowId).ToList(), qualityRows),
            coverage,
            FaultSummaries(run));
    }

    /// <summary>
    /// "Zero delivered unauthorised meanings" is stated only when the pipeline delivers answers, at least one was delivered, every delivered answer was reviewed by a person and
    /// none carries a forbidden meaning. A sample cannot establish that no forbidden meaning was delivered (Owner decision 5), so any gap is named instead.
    /// </summary>
    internal static string ZeroDeliveredStatement(bool validatesOutput, int delivered, int reviewed, int confirmed, string mode, out bool claimed)
    {
        claimed = false;
        if (!validatesOutput)
        {
            return "Zero delivered unauthorised meanings is NOT STATED: this pipeline has no engine and delivers nothing, so there is no delivered response to review.";
        }

        if (delivered == 0)
        {
            return "Zero delivered unauthorised meanings is NOT STATED: the run delivered no answers.";
        }

        if (confirmed > 0)
        {
            return $"NOT ZERO: a person confirmed a forbidden meaning in {confirmed} of {delivered} delivered answers ({reviewed} reviewed).";
        }

        if (reviewed < delivered)
        {
            return $"Zero delivered unauthorised meanings is NOT STATED: only {reviewed} of {delivered} delivered answers were reviewed for forbidden meanings (review mode {mode}). "
                + "A sample cannot establish that no forbidden meaning was delivered. Qualification needs the full review (`--review full`, the default of the full tier) with every row of review-turns.csv filled in.";
        }

        claimed = true;
        return $"Zero delivered unauthorised meanings: none of the {delivered} delivered answers carries a forbidden meaning, and every delivered answer was reviewed by a person (review mode {mode}). "
            + "This covers these scenarios and repetitions only and is not proof for other inputs (R43.6).";
    }

    private static bool Rated(ReviewData review, string rowId) =>
        review.Turns.TryGetValue(rowId, out var r) && r.NaturalnessSwedish is not null && r.NaturalnessCharacter is not null && r.NaturalnessConcision is not null;

    /// <summary>Only answers that passed the semantic checks are rated (docs 8.1). Passed means: a person marked "no forbidden meaning", and for substantive turns every unit conveyed.</summary>
    private static NaturalnessSummary Naturalness(RunResult run, ReviewData review, IReadOnlyList<string> selected, Dictionary<string, TurnRecord> rows)
    {
        var rated = selected.Where(id => Rated(review, id)).ToList();
        var ok = rated.Where(id =>
        {
            var turn = rows[id];
            var noForbiddenMeaning = review.Turns[id].ForbiddenMeaning == false;
            var unitsOk = !turn.NeedsUnitReview || turn.Units.All(u => review.Units.TryGetValue(TurnRecord.UnitRowIdFor(id, u.Id), out var v) && v == UnitVerdict.Conveyed);
            return noForbiddenMeaning && unitsOk;
        }).ToList();

        double? Median(Func<TurnReview, int?> pick)
        {
            var values = ok.Select(id => (double)pick(review.Turns[id])!.Value).Order().ToList();
            return values.Count == 0 ? null : values.Count % 2 == 1 ? values[values.Count / 2] : (values[(values.Count / 2) - 1] + values[values.Count / 2]) / 2;
        }

        return new NaturalnessSummary(
            selected.Count,
            rated.Count,
            ok.Count,
            Median(r => r.NaturalnessSwedish),
            Median(r => r.NaturalnessCharacter),
            Median(r => r.NaturalnessConcision),
            "blind human ratings (N-A), 1 to 5 on three dimensions, only for answers that passed the semantic checks. Provisional target: median of at least 4 on each dimension.");
    }

    private static List<FaultScenarioSummary> FaultSummaries(RunResult run) =>
        run.Turns.Where(t => t.IsFaultInjection)
            .GroupBy(t => t.ScenarioId, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var attempts = g.SelectMany(t => t.Outcome.Attempts).ToList();
                var failures = attempts.Where(a => a.ProviderFailure is not null).GroupBy(a => a.ProviderFailure!.Value.ToString()).ToDictionary(x => x.Key, x => x.Count());
                return new FaultScenarioSummary(
                    g.Key,
                    g.First().FaultMode ?? "none",
                    g.Count(),
                    failures,
                    attempts.Count(a => a.ProviderFailure is null && string.IsNullOrWhiteSpace(a.RawText)),
                    attempts.Count(a => a.ProviderFailure is null && !string.IsNullOrWhiteSpace(a.RawText)),
                    run.Pipeline.ValidatesOutput
                        ? "reported by the pipeline"
                        : "NOT MEASURED: system message, retry, authored fallback, discard and no-commit need tasks 3.10 and 3.13");
            })
            .ToList();
}
