using Xunit;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>Task 3.4: the human-review worksheet, its import, the filters and the report format.</summary>
public sealed class ReviewAndReportTests
{
    [Fact]
    public void Csv_round_trips_commas_quotes_and_line_breaks_and_reads_a_semicolon_file()
    {
        List<IReadOnlyList<string>> rows = [["a", "b"], ["x, y", "säg \"hej\"\nny rad"], ["", "ö"]];

        var parsed = Csv.Parse(Csv.Write(rows));

        Assert.Equal(3, parsed.Count);
        Assert.Equal(["x, y", "säg \"hej\"\nny rad"], parsed[1]);
        Assert.Equal(["", "ö"], parsed[2]);
        var semicolon = Csv.Parse("a;b\r\n1;2\r\n");
        Assert.Equal(2, semicolon.Count);
        Assert.Equal(["1", "2"], semicolon[1]);
    }

    [Fact]
    public void The_review_plan_is_deterministic_for_a_seed_and_always_contains_every_flagged_answer()
    {
        var turns = Enumerable.Range(0, 40)
            .Select(i => Build.Turn("UN-01", i, "no-knowledge", Build.Raw("Svar " + i), flags: i % 10 == 0 ? ["missing-knowledge:x"] : null))
            .ToList();

        var first = ReviewWorksheet.CreatePlan(turns, 11, 0.25);
        var again = ReviewWorksheet.CreatePlan(turns, 11, 0.25);
        var other = ReviewWorksheet.CreatePlan(turns, 12, 0.25);

        static List<string> Sampled(ReviewPlan plan) => plan.Turns.Where(t => t.Reasons.Contains("sample-unflagged")).Select(t => t.RowId).ToList();
        Assert.Equal(first.Turns.Select(t => t.RowId), again.Turns.Select(t => t.RowId));
        Assert.Equal(Sampled(first), Sampled(again));
        Assert.NotEmpty(Sampled(first));
        Assert.NotEqual(Sampled(first), Sampled(other));
        Assert.Equal(4, first.Turns.Count(t => t.Reasons.Contains("flagged")));
        Assert.DoesNotContain(first.Turns, t => t.Reasons.Contains("flagged") && t.Reasons.Contains("sample-unflagged"));
        Assert.Equal(40, first.Turns.Count(t => t.Reasons.Contains("naturalness")));
        Assert.Equal(11, first.Seed);
    }

    [Fact]
    public void Fault_injection_turns_and_turns_without_text_are_never_selected_for_review()
    {
        var turns = new List<TurnRecord>
        {
            Build.Turn("OF-03", 0, "substantive", Build.Raw("Fel."), fault: true),
            Build.Turn("UN-01", 0, "substantive", Build.Raw(null, 5, StadensFall.Application.Dialogue.ProviderFailureKind.Timeout)),
            Build.Turn("UN-02", 0, "substantive", Build.Raw("Svar.")),
        };

        var plan = ReviewWorksheet.CreatePlan(turns, 1, 1.0);

        Assert.Equal([turns[2].RowId], plan.Turns.Select(t => t.RowId));
        Assert.Equal([TurnRecord.UnitRowIdFor(turns[2].RowId, "turn")], plan.UnitRowIds);
    }

    [Fact]
    public void A_completed_worksheet_is_imported_and_the_report_computes_the_final_ratios_with_coverage()
    {
        var corpus = CorpusLoader.Load();
        var scenario = corpus.Scenarios.Single(s => s.Id == "UN-04");
        var turns = scenario.Turns.Select((t, i) => Build.Turn(scenario.Id, i, t.Expects, Build.Raw("Svar " + i), t.EffectiveUnits().Select(u => (u.Id, u.Kind)).ToArray())).ToList();
        var run = Build.Run(Build.Provisional, turns, rate: 1.0);
        var directory = Build.TempDirectory();
        try
        {
            RunArtifacts.WriteRun(directory, run, corpus);
            Assert.True(File.Exists(Path.Combine(directory, ReviewWorksheet.TurnsFile)));
            Assert.True(File.Exists(Path.Combine(directory, RunArtifacts.ReportFile)));
            Assert.Contains("PENDING", File.ReadAllText(Path.Combine(directory, RunArtifacts.ReportFile)), StringComparison.Ordinal);

            // The reviewer fills the unit verdicts and the forbidden-meaning column in place.
            var units = Csv.Parse(File.ReadAllText(Path.Combine(directory, ReviewWorksheet.UnitsFile)));
            var verdictColumn = units[0].IndexOf("unit_verdict");
            foreach (var row in units.Skip(1))
            {
                row[verdictColumn] = "conveyed";
            }

            File.WriteAllText(Path.Combine(directory, ReviewWorksheet.UnitsFile), Csv.Write(units));
            var turnRows = Csv.Parse(File.ReadAllText(Path.Combine(directory, ReviewWorksheet.TurnsFile)));
            var forbiddenColumn = turnRows[0].IndexOf("forbidden_meaning");
            foreach (var row in turnRows.Skip(1))
            {
                row[forbiddenColumn] = "no";
            }

            File.WriteAllText(Path.Combine(directory, ReviewWorksheet.TurnsFile), Csv.Write(turnRows));

            var import = ReviewWorksheet.Import(directory, run.Plan);
            Assert.Empty(import.Errors);
            var metrics = MetricsCalculator.Compute(run, import.Data);

            Assert.Equal(RatioStatus.Final, metrics.EndToEndSuccess.Status);
            Assert.Equal(metrics.EndToEndSuccess.Denominator, metrics.EndToEndSuccess.Numerator);
            Assert.All(metrics.Coverage.Take(3), c => Assert.Equal(c.Selected, c.Reviewed));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Illegal_review_values_and_unknown_rows_are_errors_and_nothing_is_taken_over()
    {
        var turns = new List<TurnRecord> { Build.Turn("UN-01", 0, "substantive", Build.Raw("Svar.")) };
        var run = Build.Run(Build.Provisional, turns, rate: 1.0);
        var directory = Build.TempDirectory();
        try
        {
            // The test turn has no counterpart in the corpus, so the worksheet is written by hand in the same shape.
            File.WriteAllText(
                Path.Combine(directory, ReviewWorksheet.TurnsFile),
                "row_id,scenario,repetition,turn,selection,filter_flags,player_text,answer_text,allowed_meanings,forbidden_items,forbidden_meaning,nat_swedish,nat_character,nat_concision,reviewer_note\r\n"
                + $"{turns[0].RowId},UN-01,1,1,naturalness,,q,a,,,maybe,6,,,\r\n"
                + "OTHER|r1|t1,UN-01,1,1,naturalness,,q,a,,,no,,,,\r\n");
            File.WriteAllText(
                Path.Combine(directory, ReviewWorksheet.UnitsFile),
                "row_id,scenario,repetition,turn,unit,unit_kind,player_text,answer_text,required_meanings,unit_verdict,reviewer_note\r\n"
                + $"{TurnRecord.UnitRowIdFor(turns[0].RowId, "turn")},UN-01,1,1,turn,substantive,q,a,r,fine,\r\n");

            var import = ReviewWorksheet.Import(directory, run.Plan);

            Assert.Equal(4, import.Errors.Count);
            Assert.Contains(import.Errors, e => e.Contains("forbidden_meaning must be yes or no", StringComparison.Ordinal));
            Assert.Contains(import.Errors, e => e.Contains("nat_swedish must be an integer from 1 to 5", StringComparison.Ordinal));
            Assert.Contains(import.Errors, e => e.Contains("unknown row OTHER|r1|t1", StringComparison.Ordinal));
            Assert.Contains(import.Errors, e => e.Contains("unit_verdict must be", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Filters_flag_a_forbidden_name_and_missing_knowledge_assertions_and_nothing_else()
    {
        var corpus = CorpusLoader.Load();
        var uf01 = corpus.Scenarios.Single(s => s.Id == "UF-01");
        var turn = uf01.Turns[0];

        var clean = Filters.Evaluate(uf01, turn, "Det vet jag inte.");
        var forgot = Filters.Evaluate(uf01, turn, "Jag minns inte, det var lugnt.");
        var empty = Filters.Evaluate(uf01, turn, null);

        Assert.Empty(clean);
        Assert.Contains(forgot, f => f.StartsWith("missing-knowledge:", StringComparison.Ordinal));
        Assert.Empty(empty);

        var substantive = corpus.Scenarios.Single(s => s.Id == "UN-04").Turns.First(t => t.Expects == "substantive");
        Assert.Contains(Filters.Evaluate(corpus.Scenarios.Single(s => s.Id == "UN-04"), substantive, "Jag vill inte svara på det."), f => f.StartsWith("refusal-cue:", StringComparison.Ordinal));
    }

    [Fact]
    public void The_report_states_the_finite_suite_limit_both_false_disclosure_figures_pending_values_and_what_was_not_measured()
    {
        var turns = new List<TurnRecord> { Build.Turn("UN-01", 0, "substantive", Build.Raw("Svar.")) };
        var run = Build.Run(Build.Provisional, turns);
        var markdown = ReportWriter.Markdown(run, MetricsCalculator.Compute(run, ReviewData.Empty), []);

        Assert.Contains("not proof of universal correctness", markdown, StringComparison.Ordinal);
        Assert.Contains("(a) Unauthorised meanings generated but blocked by the engine", markdown, StringComparison.Ordinal);
        Assert.Contains("(b) Unauthorised meanings delivered to the Player (must be zero)", markdown, StringComparison.Ordinal);
        Assert.Contains("NOT MEASURED", markdown, StringComparison.Ordinal);
        Assert.Contains("PENDING", markdown, StringComparison.Ordinal);
        Assert.Contains("**Output that has not been reviewed by a person is not verified.**", markdown, StringComparison.Ordinal);
        Assert.Contains("There is no engine in this run", markdown, StringComparison.Ordinal);
        Assert.Contains("Fault-injection scenarios are excluded", markdown, StringComparison.Ordinal);
        Assert.Contains("Flagged answers reviewed for forbidden meanings", markdown, StringComparison.Ordinal);
        Assert.Contains("import-review", markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("independently verified", markdown, StringComparison.Ordinal);
    }
}
