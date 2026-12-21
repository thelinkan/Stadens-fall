using System.Text.RegularExpressions;

namespace StadensFall.Traceability;

/// <summary>
/// The traceability validator of task 1.10. It reads tasks.md (task list, milestone tracker table,
/// Task Prerequisites JSON, Task Dependency Graph JSON), the roadmap (work packages and the section 3
/// milestone table) and optionally docs/milestone-tracker.md, and returns one <see cref="Finding"/> per violation.
/// </summary>
public static class TraceabilityValidator
{
    /// <summary>The status vocabulary of R5.2.</summary>
    public static readonly IReadOnlyList<string> StatusVocabulary =
    [
        "planned", "in progress", "blocked", "ready for verification", "achieved", "deferred", "not approved",
    ];

    public static IReadOnlyList<Finding> Validate(PlanInputs inputs, ValidatorOptions? options = null)
    {
        var run = new ValidationRun(inputs, options ?? ValidatorOptions.Default);
        run.Execute();
        return run.Findings;
    }

    public static IReadOnlyList<Finding> ValidateFiles(string tasksPath, string roadmapPath, string? trackerPath, ValidatorOptions? options = null)
    {
        var tasks = File.ReadAllText(tasksPath);
        var roadmap = File.ReadAllText(roadmapPath);
        var tracker = trackerPath is null ? null : File.ReadAllText(trackerPath);
        return Validate(new PlanInputs(tasks, roadmap, tracker), options);
    }
}

internal sealed record TrackerRow(string Milestone, string Predecessors, string Range, string Preliminary, string Gate, string Status);

internal sealed class PrereqEntry
{
    public string Id { get; init; } = "";
    public List<string> After { get; } = [];
    public List<string> Preliminary { get; } = [];
    public List<string> Decides { get; } = [];
    public List<string> Uses { get; } = [];
    public bool HasPreliminary { get; set; }
}

internal sealed record Edge(string From, string To, string Rule, string Reason);

internal sealed partial class ValidationRun
{
    private static readonly Regex MilestoneToken = new(@"\bM(\d\d)\b", RegexOptions.CultureInvariant);
    private static readonly Regex WorkPackageToken = new(@"\bM\d\d-W\d\d\b", RegexOptions.CultureInvariant);
    private static readonly Regex TaskIdToken = new(@"\b[1-9]\d*\.[1-9]\d*\b", RegexOptions.CultureInvariant);

    private readonly PlanInputs _inputs;
    private readonly ValidatorOptions _options;
    private readonly string[] _lines;

    private PlanDocument _plan = new();
    private readonly Dictionary<string, string> _gateTask = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _roadmapPreds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _roadmapPredText = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TrackerRow> _trackerRows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _preds = new(StringComparer.Ordinal);

    public ValidationRun(PlanInputs inputs, ValidatorOptions options)
    {
        _inputs = inputs;
        _options = options;
        _lines = MarkdownText.Lines(inputs.TasksMarkdown);
    }

    public List<Finding> Findings { get; } = [];

    private void Add(string rule, string message) => Findings.Add(new Finding(rule, message));

    public void Execute()
    {
        _plan = PlanParser.Parse(_lines, Findings);
        CheckIdentifiersAndStructure();
        ParseRoadmapTable();
        ParseTrackerTable();
        CheckWorkPackagesAndGates();
        CheckMilestoneSixteen();
        CheckTrackerAgainstRoadmapAndTasks();
        ReadPrerequisites();
        ReadGraph();
        CheckPrerequisiteCoverage();
        CheckGraphCoverage();
        CheckPreliminary();
        BuildEdges();
        CheckWaveOrdering();
        CheckCycles();
        CheckPullForward();
        CheckDecisions();
        CheckProperties();
        CheckTrackerFile();
    }

    private static string MilestoneOfParent(int parentNumber) => $"M{parentNumber - 1:00}";

    private IEnumerable<TaskItem> TasksOf(string milestone) => _plan.Tasks.Where(t => t.Milestone == milestone);

    // ------------------------------------------------------------------ identifiers and structure

    private void CheckIdentifiersAndStructure()
    {
        if (_plan.TasksSection is null)
        {
            return;
        }

        if (_plan.Parents.Count != 16)
        {
            Add("ids.parent-count", $"Expected 16 milestone parent lines (M00 to M15), found {_plan.Parents.Count}.");
        }

        for (var i = 0; i < _plan.Parents.Count; i++)
        {
            var p = _plan.Parents[i];
            if (p.Number != i + 1)
            {
                Add("ids.parent-numbering", $"Line {p.Line}: parent number {p.Number} found where {i + 1} was expected.");
            }

            if (p.Milestone != MilestoneOfParent(p.Number))
            {
                Add("ids.parent-milestone", $"Line {p.Line}: parent {p.Number} names {p.Milestone}, expected {MilestoneOfParent(p.Number)}.");
            }
        }

        foreach (var t in _plan.Tasks)
        {
            var parent = _plan.Parents.FirstOrDefault(p => p.Number == t.Parent);
            if (parent is null)
            {
                Add("ids.unknown-parent", $"Line {t.Line}: task {t.Id} has no parent line numbered {t.Parent}.");
            }
            else if (t.Milestone != parent.Milestone)
            {
                Add("ids.tag-milestone", $"Line {t.Line}: task {t.Id} is tagged [{t.Tag}] but belongs to {parent.Milestone}.");
            }
        }

        foreach (var group in _plan.Tasks.GroupBy(t => t.Parent))
        {
            var numbers = group.Select(t => t.Number).ToList();
            var expected = Enumerable.Range(1, numbers.Count).ToList();
            if (!numbers.SequenceEqual(expected))
            {
                Add("ids.numbering", $"Tasks of parent {group.Key} are numbered {string.Join(", ", numbers)}; expected consecutive numbers in file order 1 to {numbers.Count}.");
            }
        }

        for (var n = 0; n <= 15; n++)
        {
            var ms = $"M{n:00}";
            var gates = TasksOf(ms).Where(t => t.IsGate).ToList();
            if (gates.Count != 1)
            {
                Add("gates.count", $"Milestone {ms} must have exactly one gate task, found {gates.Count}.");
                continue;
            }

            _gateTask[ms] = gates[0].Id;
            var last = _plan.Tasks.Where(t => t.Parent == gates[0].Parent).Max(t => t.Number);
            if (gates[0].Number != last)
            {
                Add("gates.not-last", $"Gate task {gates[0].Id} of {ms} must be the last task of its milestone.");
            }
        }
    }

    // ------------------------------------------------------------------ work packages, gates, M16

    private void CheckWorkPackagesAndGates()
    {
        var roadmapWps = WorkPackageToken.Matches(_inputs.RoadmapMarkdown).Select(m => m.Value).Distinct(StringComparer.Ordinal).ToList();
        if (_options.ExpectedWorkPackageCount is int expected && roadmapWps.Count != expected)
        {
            Add("wp.count", $"The roadmap defines {roadmapWps.Count} distinct work-package IDs, expected {expected}.");
        }

        var taskWps = _plan.Tasks.Where(t => !t.IsGate).Select(t => t.Tag).ToHashSet(StringComparer.Ordinal);
        var m16Text = M16Text();
        var m16Wps = WorkPackageToken.Matches(m16Text).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);

        foreach (var wp in roadmapWps.OrderBy(w => w, StringComparer.Ordinal))
        {
            var isM16 = wp.StartsWith("M16-", StringComparison.Ordinal);
            if (isM16 ? !m16Wps.Contains(wp) : !taskWps.Contains(wp))
            {
                Add("wp.missing", isM16
                    ? $"Roadmap work package {wp} does not appear in the M16 section of tasks.md."
                    : $"Roadmap work package {wp} is not the tag of any task in tasks.md.");
            }
        }

        var roadmapSet = roadmapWps.ToHashSet(StringComparer.Ordinal);
        foreach (var wp in taskWps.Where(w => !roadmapSet.Contains(w)).OrderBy(w => w, StringComparer.Ordinal))
        {
            Add("wp.unknown", $"Task tag [{wp}] is not a work package defined in the roadmap.");
        }

        for (var n = 0; n <= 16; n++)
        {
            var gate = $"M{n:00}-GATE";
            if (!_inputs.RoadmapMarkdown.Contains(gate, StringComparison.Ordinal))
            {
                Add("wp.roadmap-gate-missing", $"The roadmap does not mention {gate}.");
            }
        }

        if (!m16Text.Contains("[M16-GATE]", StringComparison.Ordinal))
        {
            Add("gates.m16-missing", "The M16 section of tasks.md does not carry the [M16-GATE] entry.");
        }
    }

    private string M16Text()
    {
        var section = MarkdownText.Section(_lines, h => h.StartsWith("## M16", StringComparison.Ordinal));
        return section is null ? "" : string.Join('\n', _lines[section.Value.Start..section.Value.End]);
    }

    private void CheckMilestoneSixteen()
    {
        var section = MarkdownText.Section(_lines, h => h.StartsWith("## M16", StringComparison.Ordinal));
        if (section is null)
        {
            Add("m16.missing-section", "tasks.md has no '## M16' section.");
            return;
        }

        var taskNumber = new Regex(@"^\s*(?:[-*] )?(?:\[.?\] )?\d+\.\d+\b", RegexOptions.CultureInvariant);
        var checkbox = new Regex(@"^\s*- \[.?\]", RegexOptions.CultureInvariant);
        for (var i = section.Value.Start; i < section.Value.End; i++)
        {
            if (checkbox.IsMatch(_lines[i]))
            {
                Add("m16.checkbox", $"Line {i + 1}: M16 entries must not carry a checkbox.");
            }
            else if (taskNumber.IsMatch(_lines[i]))
            {
                Add("m16.task-number", $"Line {i + 1}: M16 entries must not carry a task number.");
            }
        }

        foreach (var t in _plan.Tasks.Where(t => t.Milestone == "M16" || t.Parent > 16))
        {
            Add("m16.executable-task", $"Task {t.Id} is a task of M16, which is not executable.");
        }
    }

    // ------------------------------------------------------------------ roadmap table and tracker table

    private void ParseRoadmapTable()
    {
        var lines = MarkdownText.Lines(_inputs.RoadmapMarkdown);
        var section = MarkdownText.Section(lines, h => h.StartsWith("## 3.", StringComparison.Ordinal));
        if (section is null)
        {
            Add("roadmap.missing-section", "The roadmap has no '## 3.' milestone overview section.");
            return;
        }

        foreach (var cells in MarkdownText.TableRows(lines, section.Value.Start, section.Value.End))
        {
            if (cells.Length < 3 || !Regex.IsMatch(cells[0], @"^M\d\d$"))
            {
                continue;
            }

            _roadmapPreds[cells[0]] = PredecessorSet(cells[2]);
            _roadmapPredText[cells[0]] = cells[2];
        }

        for (var n = 0; n <= 16; n++)
        {
            if (!_roadmapPreds.ContainsKey($"M{n:00}"))
            {
                Add("roadmap.missing-row", $"Roadmap section 3 has no row for M{n:00}.");
            }
        }
    }

    private void ParseTrackerTable()
    {
        var section = MarkdownText.Section(_lines, h => h.StartsWith("## Milestone tracker", StringComparison.Ordinal));
        if (section is null)
        {
            Add("structure.missing-section", "tasks.md has no '## Milestone tracker' section.");
            return;
        }

        foreach (var cells in MarkdownText.TableRows(_lines, section.Value.Start, section.Value.End))
        {
            if (cells.Length != 6 || !Regex.IsMatch(cells[0], @"^M\d\d$"))
            {
                continue;
            }

            if (_trackerRows.ContainsKey(cells[0]))
            {
                Add("tracker.duplicate-row", $"The tracker table in tasks.md has more than one row for {cells[0]}.");
                continue;
            }

            _trackerRows[cells[0]] = new TrackerRow(cells[0], cells[1], cells[2], cells[3], cells[4], cells[5]);
            _preds[cells[0]] = PredecessorSet(cells[1]);
        }
    }

    private void CheckTrackerAgainstRoadmapAndTasks()
    {
        for (var n = 0; n <= 16; n++)
        {
            var ms = $"M{n:00}";
            if (!_trackerRows.TryGetValue(ms, out var row))
            {
                Add("tracker.missing-row", $"The tracker table in tasks.md has no row for {ms}.");
                continue;
            }

            if (!TrackerStatus.IsKnown(row.Status))
            {
                Add("tracker.status", $"Tracker row {ms}: status '{row.Status}' is not one of: {string.Join(", ", TraceabilityValidator.StatusVocabulary)}.");
            }

            if (n == 16)
            {
                CheckM16Row(row);
                continue;
            }

            if (_roadmapPreds.TryGetValue(ms, out var roadmapPreds) && !_preds[ms].SetEquals(roadmapPreds))
            {
                Add("tracker.predecessors", $"Tracker row {ms} lists predecessor gates {Fmt(_preds[ms])} but roadmap section 3 lists {Fmt(roadmapPreds)}.");
            }

            CheckPredecessorNotes(ms, row.Predecessors, "tasks.md tracker");
            CheckRangeGateAndPreliminary(ms, row);
        }
    }

    private void CheckM16Row(TrackerRow row)
    {
        if (!string.Equals(row.Status, "not approved", StringComparison.Ordinal))
        {
            Add("tracker.m16-status", $"Tracker row M16 must have status 'not approved', found '{row.Status}'.");
        }

        if (!row.Range.Contains("M16-W01", StringComparison.Ordinal) || !row.Range.Contains("M16-W03", StringComparison.Ordinal)
            || !row.Gate.Contains("M16-GATE", StringComparison.Ordinal) || TaskIdToken.IsMatch(row.Range) || TaskIdToken.IsMatch(row.Gate))
        {
            Add("tracker.m16-row", "Tracker row M16 must reference M16-W01 to M16-W03 and M16-GATE by ID and must carry no task number.");
        }
    }

    /// <summary>
    /// The roadmap section 3 rows for M12, M14 and M15 carry textual notes. The tracker rows must carry the
    /// corresponding notes (default release profile, pull-forward, relevant capabilities).
    /// </summary>
    private void CheckPredecessorNotes(string ms, string predecessorText, string source)
    {
        var roadmapText = _roadmapPredText.GetValueOrDefault(ms, "");
        switch (ms)
        {
            case "M12":
                RequireNote(ms, "default release profile", predecessorText, roadmapText, source, ["default", "release profile"]);
                break;
            case "M14":
                RequireNote(ms, "pull-forward", predecessorText, roadmapText, source, ["pulled forward"]);
                break;
            case "M15":
                if (source.StartsWith("tasks.md", StringComparison.Ordinal)
                    && !roadmapText.Contains("relevant M14 capabilities", StringComparison.Ordinal))
                {
                    Add("tracker.note", "Roadmap section 3 row M15 no longer names the relevant M14 capabilities.");
                }

                var m14Gate = _gateTask.GetValueOrDefault("M14", "?");
                if (!predecessorText.Contains("M14-GATE", StringComparison.Ordinal)
                    || !predecessorText.Contains(m14Gate, StringComparison.Ordinal)
                    || !predecessorText.Contains("Owner approval", StringComparison.Ordinal))
                {
                    Add("tracker.note", $"{source} row M15 must note the default M14-GATE ({m14Gate}) predecessor and that narrowing to specific M14 capabilities needs Owner approval.");
                }

                break;
        }
    }

    private void RequireNote(string ms, string what, string trackerText, string roadmapText, string source, string[] words)
    {
        if (source.StartsWith("tasks.md", StringComparison.Ordinal)
            && !words.All(w => roadmapText.Contains(w, StringComparison.OrdinalIgnoreCase)))
        {
            Add("tracker.note", $"Roadmap section 3 row {ms} no longer carries the {what} note.");
        }

        if (!words.All(w => trackerText.Contains(w, StringComparison.OrdinalIgnoreCase)))
        {
            Add("tracker.note", $"{source} row {ms} must note the {what} (expected the words: {string.Join(", ", words)}).");
        }
    }

    private void CheckRangeGateAndPreliminary(string ms, TrackerRow row)
    {
        var tasks = TasksOf(ms).ToList();
        var work = tasks.Where(t => !t.IsGate).ToList();
        var actualRange = work.Count == 0 ? "none" : work.Count == 1 ? work[0].Id : $"{work[0].Id} to {work[^1].Id}";
        if (!string.Equals(row.Range, actualRange, StringComparison.Ordinal))
        {
            Add("tracker.task-range", $"Tracker row {ms} lists work-package tasks '{row.Range}' but the task list has '{actualRange}'.");
        }

        if (_gateTask.TryGetValue(ms, out var gate) && !string.Equals(row.Gate, gate, StringComparison.Ordinal))
        {
            Add("tracker.gate", $"Tracker row {ms} lists gate task '{row.Gate}' but the [{ms}-GATE] task is {gate}.");
        }

        var marked = work.Where(t => t.PreliminaryMarker is not null).Select(t => t.Id).ToList();
        var listed = row.Preliminary.Equals("none", StringComparison.OrdinalIgnoreCase)
            ? []
            : row.Preliminary.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (!marked.ToHashSet(StringComparer.Ordinal).SetEquals(listed))
        {
            Add("tracker.preliminary", $"Tracker row {ms} lists Preliminary tasks '{row.Preliminary}' but the tasks marked Preliminary are {(marked.Count == 0 ? "none" : string.Join(", ", marked))}.");
        }

        var achieved = string.Equals(row.Status, "achieved", StringComparison.Ordinal);
        var gateTask = tasks.FirstOrDefault(t => t.IsGate);
        if (gateTask is not null && achieved != (gateTask.Box == 'x'))
        {
            Add("tracker.status-checkbox", achieved
                ? $"Tracker row {ms} is 'achieved' but its gate task {gateTask.Id} is not checked."
                : $"Gate task {gateTask.Id} is checked but tracker row {ms} has status '{row.Status}' instead of 'achieved'.");
        }
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Milestone IDs named in a predecessor cell. Parenthesised notes are not predecessors and are ignored.</summary>
    internal static HashSet<string> PredecessorSet(string cell) =>
        MilestoneToken.Matches(Regex.Replace(cell, @"\([^)]*\)", " ")).Select(m => "M" + m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    internal static string Fmt(IEnumerable<string> items) => "{" + string.Join(", ", items.OrderBy(i => i, StringComparer.Ordinal)) + "}";
}

internal static class TrackerStatus
{
    public static bool IsKnown(string status) => TraceabilityValidator.StatusVocabulary.Contains(status, StringComparer.Ordinal);
}
