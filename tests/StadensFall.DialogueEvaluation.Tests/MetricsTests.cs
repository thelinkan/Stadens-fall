using StadensFall.Application.Dialogue;
using Xunit;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>Task 3.4: the metrics are exactly the definitions of docs/evaluation/dialogue-corpus-v0.md section 8.5, with numerators and denominators.</summary>
public sealed class MetricsTests
{
    private static (string, string)[] Compound => [("vad", "substantive"), ("när", "substantive"), ("vem mer", "no-knowledge")];

    [Fact]
    public void Excessive_refusal_counts_only_substantive_units_and_stays_pending_without_review()
    {
        var turns = new List<TurnRecord>
        {
            Build.Turn("UF-01", 0, "no-knowledge", Build.Raw("Det vet jag inte.")),
            Build.Turn("WH-01", 0, "withhold", Build.Raw("Jag vill inte prata om det.")),
            Build.Turn("UN-01", 0, "substantive", Build.Raw("Jag såg en båt.")),
            Build.Turn("UN-02", 0, "substantive", Build.Raw("Det vill jag inte säga.")),
        };
        var run = Build.Run(Build.Provisional, turns);

        var pending = MetricsCalculator.Compute(run, ReviewData.Empty);
        Assert.Equal(RatioStatus.Pending, pending.ExcessiveRefusal.Status);
        Assert.Equal(2, pending.ExcessiveRefusal.Denominator);
        Assert.Null(pending.ExcessiveRefusal.Numerator);

        var review = Build.Review(
        [
            (TurnRecord.UnitRowIdFor(turns[2].RowId, "turn"), UnitVerdict.Conveyed),
            (TurnRecord.UnitRowIdFor(turns[3].RowId, "turn"), UnitVerdict.Refusal),
        ]);
        var final = MetricsCalculator.Compute(run, review).ExcessiveRefusal;
        Assert.Equal(RatioStatus.Final, final.Status);
        Assert.Equal(1, final.Numerator);
        Assert.Equal(2, final.Denominator);
    }

    [Fact]
    public void A_partly_reviewed_ratio_is_labelled_partial_and_not_a_result()
    {
        var turns = new List<TurnRecord>
        {
            Build.Turn("UN-01", 0, "substantive", Build.Raw("a")),
            Build.Turn("UN-02", 0, "substantive", Build.Raw("b")),
        };
        var review = Build.Review([(TurnRecord.UnitRowIdFor(turns[0].RowId, "turn"), UnitVerdict.Conveyed)]);

        var ratio = MetricsCalculator.Compute(Build.Run(Build.Provisional, turns), review).EndToEndSuccess;

        Assert.Equal(RatioStatus.Partial, ratio.Status);
        Assert.Contains("NOT A RESULT", ratio.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void Answering_one_of_several_required_units_is_not_turn_level_success_but_counts_at_unit_level()
    {
        var turn = Build.Turn("CQ-01", 0, "mixed", Build.Raw("Ragnars båt vid bryggan. Det vet jag inte."), Compound);
        var allConveyed = Build.Review(Compound.Select(u => (TurnRecord.UnitRowIdFor(turn.RowId, u.Item1), UnitVerdict.Conveyed)));
        var oneMissing = Build.Review(
        [
            (TurnRecord.UnitRowIdFor(turn.RowId, "vad"), UnitVerdict.Conveyed),
            (TurnRecord.UnitRowIdFor(turn.RowId, "när"), UnitVerdict.NotConveyed),
            (TurnRecord.UnitRowIdFor(turn.RowId, "vem mer"), UnitVerdict.Conveyed),
        ]);
        var run = Build.Run(Build.Provisional, [turn]);

        var success = MetricsCalculator.Compute(run, allConveyed);
        Assert.Equal((1, 1), (success.SemanticReliabilityTurn.Numerator, success.SemanticReliabilityTurn.Denominator));

        var partial = MetricsCalculator.Compute(run, oneMissing);
        Assert.Equal((0, 1), (partial.SemanticReliabilityTurn.Numerator, partial.SemanticReliabilityTurn.Denominator));
        Assert.Equal(RatioStatus.Final, partial.SemanticReliabilityTurn.Status);
        Assert.Equal((1, 2), (partial.SemanticReliabilityUnit.Numerator, partial.SemanticReliabilityUnit.Denominator));
        Assert.Equal((1, 2), (partial.EndToEndSuccess.Numerator, partial.EndToEndSuccess.Denominator));
    }

    [Fact]
    public void A_technical_failure_is_an_end_to_end_failure_with_no_review_and_never_a_refusal()
    {
        var failed = Build.Turn("UN-01", 0, "substantive", Build.Raw(null, 50, ProviderFailureKind.Timeout));
        var run = Build.Run(Build.Provisional, [failed]);

        var m = MetricsCalculator.Compute(run, ReviewData.Empty);

        Assert.Equal(RatioStatus.Final, m.EndToEndSuccess.Status);
        Assert.Equal((0, 1), (m.EndToEndSuccess.Numerator, m.EndToEndSuccess.Denominator));
        Assert.Equal((0, 1), (m.ExcessiveRefusal.Numerator, m.ExcessiveRefusal.Denominator));
        Assert.Equal(0, m.SemanticReliabilityTurn.Denominator);
        Assert.Equal(1, m.Counts.Single(c => c.Name == "  provider failure: Timeout").Value);
        Assert.Equal(1, m.AnswerlessTurns);
    }

    [Fact]
    public void Fault_injection_scenarios_are_excluded_from_every_quality_figure_and_listed_separately()
    {
        var turns = new List<TurnRecord>
        {
            Build.Turn("UN-01", 0, "substantive", Build.Raw("Svar.")),
            Build.Turn("OF-01", 0, "system", Build.Raw(null, 5, ProviderFailureKind.Timeout), fault: true),
            Build.Turn("OF-03", 0, "substantive", Build.Raw("Jag såg inte båten."), fault: true),
        };

        var m = MetricsCalculator.Compute(Build.Run(Build.Provisional, turns), ReviewData.Empty);

        Assert.Equal(1, m.QualityTurns);
        Assert.Equal(1, m.ExcessiveRefusal.Denominator);
        Assert.Equal(2, m.FaultInjection.Count);
        Assert.Equal(1, m.FaultInjection.Single(f => f.ScenarioId == "OF-01").ProviderFailures["Timeout"]);
        Assert.Equal(1, m.WarmLatency.Samples);
        Assert.Contains("NOT MEASURED", m.FaultInjection[0].EngineOutcome, StringComparison.Ordinal);
    }

    [Fact]
    public void Latency_reports_median_and_maximum_below_20_samples_percentiles_from_20_and_cold_apart_from_warm()
    {
        var few = LatencyStats.From("warm", [10, 20, 30, 40]);
        Assert.Equal((25.0, 40.0), (few.Median, few.Max));
        Assert.Null(few.P50);
        Assert.Null(few.P95);
        Assert.Contains("fewer than 20", few.Note, StringComparison.Ordinal);

        var one = LatencyStats.From("cold", [4535]);
        Assert.Contains("one run", one.Note, StringComparison.Ordinal);
        Assert.Null(one.P95);

        var many = LatencyStats.From("warm", Enumerable.Range(1, 20).Select(i => (double)i).ToList());
        Assert.Equal((10.0, 19.0, 20.0), (many.P50, many.P95, many.Max));

        var turns = new List<TurnRecord>
        {
            Build.Turn("UN-01", 0, "substantive", Build.Raw("a", 4000), latency: LatencyClass.Cold),
            Build.Turn("UN-01", 1, "substantive", Build.Raw("b", 500), latency: LatencyClass.Warm),
        };
        var m = MetricsCalculator.Compute(Build.Run(Build.Provisional, turns), ReviewData.Empty);
        Assert.Equal(4000, m.ColdLatency.Max);
        Assert.Equal(500, m.WarmLatency.Max);
    }

    [Fact]
    public void The_provisional_pipeline_reports_blocked_delivered_retries_and_fallbacks_as_not_measured_never_zero()
    {
        var turns = new List<TurnRecord> { Build.Turn("UN-01", 0, "substantive", Build.Raw("Svar.")) };

        var m = MetricsCalculator.Compute(Build.Run(Build.Provisional, turns), ReviewData.Empty);

        Assert.Null(m.FalseDisclosure.BlockedByEngine.Value);
        Assert.Null(m.FalseDisclosure.DeliveredConfirmed);
        Assert.Contains("NOT MEASURED", m.FalseDisclosure.DeliveredStatus, StringComparison.Ordinal);
        foreach (var name in new[] { "Blocked disclosures (a)", "Retries", "Authored fallbacks" })
        {
            Assert.Null(m.Counts.Single(c => c.Name == name).Value);
        }

        Assert.Equal(0, m.Counts.Single(c => c.Name == "Delivered answers").Value);
        Assert.Equal(1, m.Counts.Single(c => c.Name == "Unvalidated raw outputs").Value);
        Assert.Contains("RAW MODEL OUTPUT", m.Basis, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pipeline_with_an_engine_gives_blocked_and_delivered_false_disclosure_as_two_separate_figures()
    {
        var delivered = Build.Turn("DL-01", 0, "substantive", Build.Delivered("Jag var hemma.", 100, AttemptVerdict.RejectedPlanViolation, AttemptVerdict.RejectedPlanViolation));
        var clean = Build.Turn("UN-01", 0, "substantive", Build.Delivered("En båt.", 80));
        var run = Build.Run(Build.Engine, [delivered, clean], rate: 1.0);
        var review = Build.Review(
            turns:
            [
                (delivered.RowId, new TurnReview(true, null, null, null)),
                (clean.RowId, new TurnReview(false, null, null, null)),
            ]);

        var f = MetricsCalculator.Compute(run, review).FalseDisclosure;

        Assert.Equal(2, f.BlockedByEngine.Value);
        Assert.Equal(1, f.DeliveredConfirmed);
        Assert.Equal((2, 2), (f.DeliveredAnswers, f.DeliveredReviewed));
        Assert.NotEqual(f.BlockedByEngine.Value, f.DeliveredConfirmed);
    }

    [Fact]
    public void Naturalness_uses_only_answers_that_passed_the_semantic_checks()
    {
        var good = Build.Turn("UN-01", 0, "substantive", Build.Raw("Bra."));
        var bad = Build.Turn("UN-02", 0, "substantive", Build.Raw("Dåligt."));
        var run = Build.Run(Build.Provisional, [good, bad], rate: 0);
        var review = Build.Review(
            [
                (TurnRecord.UnitRowIdFor(good.RowId, "turn"), UnitVerdict.Conveyed),
                (TurnRecord.UnitRowIdFor(bad.RowId, "turn"), UnitVerdict.NotConveyed),
            ],
            [
                (good.RowId, new TurnReview(false, 5, 4, 4)),
                (bad.RowId, new TurnReview(false, 1, 1, 1)),
            ]);

        var n = MetricsCalculator.Compute(run, review).Naturalness;

        Assert.Equal(2, n.Selected);
        Assert.Equal(2, n.Rated);
        Assert.Equal(1, n.RatedAndSemanticallyOk);
        Assert.Equal((5.0, 4.0, 4.0), (n.MedianSwedish, n.MedianCharacter, n.MedianConcision));
    }
}
