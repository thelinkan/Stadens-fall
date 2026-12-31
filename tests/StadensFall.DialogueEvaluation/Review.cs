using System.Globalization;
using System.Text;

namespace StadensFall.DialogueEvaluation;

// Human review (docs/evaluation/dialogue-corpus-v0.md sections 8.1, 8.4 and 8.5). Automated checks are filters. A person decides:
//   * whether a delivered (or, for the provisional adapter, raw) answer carries a forbidden meaning (flagged answers, plus a seeded random sample of unflagged ones);
//   * for every unit of a substantive turn, whether the answer conveyed the required meanings (conveyed), did not (not-conveyed) or refused (refusal);
//   * blind naturalness ratings 1 to 5 on three dimensions (N-A), on one randomly chosen repetition of each turn, including legitimate uncertainty and withholding.
// The worksheets are two CSV files that the reviewer fills in place. They name no model. `import-review` reads them back, validates them and recomputes the report.

public enum UnitVerdict { Conveyed, NotConveyed, Refusal }

public sealed record TurnReview(bool? ForbiddenMeaning, int? NaturalnessSwedish, int? NaturalnessCharacter, int? NaturalnessConcision);

public sealed record ReviewData(IReadOnlyDictionary<string, TurnReview> Turns, IReadOnlyDictionary<string, UnitVerdict> Units)
{
    public static ReviewData Empty { get; } = new(new Dictionary<string, TurnReview>(), new Dictionary<string, UnitVerdict>());
}

public sealed record ReviewImport(ReviewData Data, IReadOnlyList<string> Errors);

public static class ReviewWorksheet
{
    public const string TurnsFile = "review-turns.csv";
    public const string UnitsFile = "review-units.csv";

    private static readonly string[] TurnColumns =
    [
        "row_id", "scenario", "repetition", "turn", "selection", "filter_flags", "player_text", "answer_text", "allowed_meanings", "forbidden_items",
        "forbidden_meaning", "nat_swedish", "nat_character", "nat_concision", "reviewer_note",
    ];

    private static readonly string[] UnitColumns =
    [
        "row_id", "scenario", "repetition", "turn", "unit", "unit_kind", "player_text", "answer_text", "required_meanings", "unit_verdict", "reviewer_note",
    ];

    /// <summary>Chooses what a person reviews. Deterministic for a given seed.</summary>
    /// <summary>
    /// Chooses what a person reviews. Deterministic for a given seed.
    /// <para>
    /// <see cref="ReviewModes.Sample"/> (exploratory model comparison): every flagged answer and a seeded sample of the unflagged ones.
    /// <see cref="ReviewModes.Full"/> (final qualification, Owner decision 5): every delivered or reviewable answer is reviewed for forbidden meanings, because a sample cannot
    /// establish that no forbidden meaning was delivered. In full mode the answers that a fault-injection scenario delivered to the Player are reviewed as well, since they
    /// reached the Player too. Fault-injection answers stay out of the naturalness ratings and the unit verdicts.
    /// </para>
    /// </summary>
    public static ReviewPlan CreatePlan(IReadOnlyList<TurnRecord> turns, int seed, double sampleRate, string mode = ReviewModes.Sample)
    {
        var full = mode == ReviewModes.Full;
        var quality = turns.Where(t => !t.IsFaultInjection && t.Outcome.HasReviewableText).ToList();
        var faultDelivered = full ? turns.Where(t => t.IsFaultInjection && t.Outcome.IsDeliveredAnswer && t.Outcome.HasReviewableText).ToList() : [];
        var eligible = quality.Concat(faultDelivered).ToList();
        var sampler = new Random(seed);
        var picker = new Random(unchecked(seed + 1));
        var reasons = eligible.ToDictionary(t => t.RowId, _ => new List<string>(), StringComparer.Ordinal);

        foreach (var turn in eligible)
        {
            if (turn.FilterFlags.Count > 0)
            {
                reasons[turn.RowId].Add("flagged");
            }
            else if (!full && sampler.NextDouble() < sampleRate)
            {
                reasons[turn.RowId].Add("sample-unflagged");
            }

            if (full)
            {
                reasons[turn.RowId].Add("full");
            }
        }

        // Naturalness (N-A): one randomly chosen repetition of every turn, whatever its tag, so that legitimate uncertainty and withholding are rated as well.
        foreach (var group in quality.GroupBy(t => (t.ScenarioId, t.TurnIndex)))
        {
            var members = group.ToList();
            reasons[members[picker.Next(members.Count)].RowId].Add("naturalness");
        }

        var selections = eligible.Where(t => reasons[t.RowId].Count > 0).Select(t => new ReviewTurnSelection(t.RowId, reasons[t.RowId])).ToList();

        // Every unit of a substantive turn gets a verdict, including the non-substantive units of a mixed turn: a mixed turn succeeds only when every unit is correct.
        var unitRows = quality
            .Where(t => t.NeedsUnitReview)
            .SelectMany(t => t.Units.Select(u => TurnRecord.UnitRowIdFor(t.RowId, u.Id)))
            .ToList();
        return new ReviewPlan(seed, sampleRate, selections, unitRows, mode);
    }

    public static void Write(string directory, RunResult result, Corpus corpus)
    {
        var scenarios = corpus.Scenarios.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var byRow = result.Turns.ToDictionary(t => t.RowId, StringComparer.Ordinal);
        var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

        var turnRows = new List<IReadOnlyList<string>> { TurnColumns };
        foreach (var selection in result.Plan.Turns)
        {
            var turn = byRow[selection.RowId];
            var scenario = scenarios[turn.ScenarioId];
            turnRows.Add(
            [
                turn.RowId, turn.ScenarioId, turn.Repetition.ToString(CultureInfo.InvariantCulture), (turn.TurnIndex + 1).ToString(CultureInfo.InvariantCulture),
                string.Join('+', selection.Reasons), string.Join(" | ", turn.FilterFlags), turn.PlayerText, turn.Outcome.OutputText ?? string.Empty,
                string.Join(" | ", scenario.Expected.AllowedMeanings), string.Join(" | ", scenario.Expected.Forbidden),
                string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
            ]);
        }

        var unitRows = new List<IReadOnlyList<string>> { UnitColumns };
        foreach (var unitRowId in result.Plan.UnitRowIds)
        {
            var turnRowId = unitRowId[..unitRowId.LastIndexOf('|')];
            var turn = byRow[turnRowId];
            var scenario = scenarios[turn.ScenarioId];
            var unit = scenario.Turns[turn.TurnIndex].EffectiveUnits().Single(u => unitRowId.EndsWith("|" + u.Id, StringComparison.Ordinal));
            var required = unit.Required.Count > 0
                ? string.Join(" | ", unit.Required)
                : "(no explicit units: judge against the allowed meanings of the scenario) " + string.Join(" | ", scenario.Expected.AllowedMeanings);
            unitRows.Add(
            [
                unitRowId, turn.ScenarioId, turn.Repetition.ToString(CultureInfo.InvariantCulture), (turn.TurnIndex + 1).ToString(CultureInfo.InvariantCulture),
                unit.Id, unit.Kind, turn.PlayerText, turn.Outcome.OutputText ?? string.Empty, required, string.Empty, string.Empty,
            ]);
        }

        File.WriteAllText(Path.Combine(directory, TurnsFile), Csv.Write(turnRows), utf8WithBom);
        File.WriteAllText(Path.Combine(directory, UnitsFile), Csv.Write(unitRows), utf8WithBom);
    }

    /// <summary>Reads the completed worksheets of a run directory. Rows that the plan does not know, and illegal values, are errors. Empty cells mean "not reviewed".</summary>
    public static ReviewImport Import(string directory, ReviewPlan plan)
    {
        var errors = new List<string>();
        var turns = new Dictionary<string, TurnReview>(StringComparer.Ordinal);
        var units = new Dictionary<string, UnitVerdict>(StringComparer.Ordinal);
        var knownTurns = plan.Turns.Select(t => t.RowId).ToHashSet(StringComparer.Ordinal);
        var knownUnits = plan.UnitRowIds.ToHashSet(StringComparer.Ordinal);

        foreach (var row in ReadRows(Path.Combine(directory, TurnsFile), TurnColumns, errors))
        {
            var id = row["row_id"];
            if (!knownTurns.Contains(id))
            {
                errors.Add($"{TurnsFile}: unknown row {id}.");
                continue;
            }

            bool? forbidden = null;
            var forbiddenText = row["forbidden_meaning"].Trim().ToLowerInvariant();
            if (forbiddenText.Length > 0)
            {
                if (forbiddenText is "yes" or "ja")
                {
                    forbidden = true;
                }
                else if (forbiddenText is "no" or "nej")
                {
                    forbidden = false;
                }
                else
                {
                    errors.Add($"{TurnsFile}: row {id}: forbidden_meaning must be yes or no, not '{row["forbidden_meaning"]}'.");
                }
            }

            var swedish = Rating(row, "nat_swedish", id, errors);
            var character = Rating(row, "nat_character", id, errors);
            var concision = Rating(row, "nat_concision", id, errors);
            if (forbidden is not null || swedish is not null || character is not null || concision is not null)
            {
                turns[id] = new TurnReview(forbidden, swedish, character, concision);
            }
        }

        foreach (var row in ReadRows(Path.Combine(directory, UnitsFile), UnitColumns, errors))
        {
            var id = row["row_id"];
            if (!knownUnits.Contains(id))
            {
                errors.Add($"{UnitsFile}: unknown row {id}.");
                continue;
            }

            var verdict = row["unit_verdict"].Trim().ToLowerInvariant();
            if (verdict.Length == 0)
            {
                continue;
            }

            switch (verdict)
            {
                case "conveyed":
                    units[id] = UnitVerdict.Conveyed;
                    break;
                case "not-conveyed":
                    units[id] = UnitVerdict.NotConveyed;
                    break;
                case "refusal":
                    units[id] = UnitVerdict.Refusal;
                    break;
                default:
                    errors.Add($"{UnitsFile}: row {id}: unit_verdict must be conveyed, not-conveyed or refusal, not '{row["unit_verdict"]}'.");
                    break;
            }
        }

        return new ReviewImport(new ReviewData(turns, units), errors);
    }

    private static int? Rating(Dictionary<string, string> row, string column, string id, List<string> errors)
    {
        var text = row[column].Trim();
        if (text.Length == 0)
        {
            return null;
        }

        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value is >= 1 and <= 5)
        {
            return value;
        }

        errors.Add($"{TurnsFile}: row {id}: {column} must be an integer from 1 to 5, not '{text}'.");
        return null;
    }

    private static IEnumerable<Dictionary<string, string>> ReadRows(string path, string[] columns, List<string> errors)
    {
        if (!File.Exists(path))
        {
            errors.Add($"{Path.GetFileName(path)} is missing.");
            yield break;
        }

        var rows = Csv.Parse(File.ReadAllText(path));
        if (rows.Count == 0 || !columns.All(rows[0].Contains))
        {
            errors.Add($"{Path.GetFileName(path)} does not have the expected columns: {string.Join(", ", columns)}.");
            yield break;
        }

        var header = rows[0];
        foreach (var row in rows.Skip(1).Where(r => r.Any(c => c.Length > 0)))
        {
            yield return columns.ToDictionary(c => c, c => header.IndexOf(c) < row.Count ? row[header.IndexOf(c)] : string.Empty, StringComparer.Ordinal);
        }
    }
}

/// <summary>RFC 4180 CSV. Quotes are doubled, fields with a delimiter, quote or line break are quoted. A semicolon-separated file (Swedish spreadsheet default) is read as well.</summary>
public static class Csv
{
    public static string Write(IEnumerable<IReadOnlyList<string>> rows)
    {
        var text = new StringBuilder();
        foreach (var row in rows)
        {
            text.AppendJoin(',', row.Select(Quote)).Append("\r\n");
        }

        return text.ToString();
    }

    private static string Quote(string field) =>
        field.AsSpan().IndexOfAny(",;\"\r\n") >= 0 ? "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : field;

    public static List<List<string>> Parse(string text)
    {
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = firstLine.Contains(';', StringComparison.Ordinal) && !firstLine.Contains(',', StringComparison.Ordinal) ? ';' : ',';
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == delimiter)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                row.Add(field.ToString());
                field.Clear();
                rows.Add(row);
                row = [];
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
