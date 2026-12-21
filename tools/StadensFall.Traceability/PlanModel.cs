using System.Text.RegularExpressions;

namespace StadensFall.Traceability;

internal sealed record ParentItem(int Number, string Milestone, char Box, int Line);

internal sealed record TaskItem(
    string Id,
    int Parent,
    int Number,
    string Milestone,
    string Kind,
    char Box,
    int Line,
    IReadOnlyList<string> Body)
{
    public bool IsGate => Kind == "GATE";

    public string Tag => $"{Milestone}-{Kind}";

    /// <summary>Gate lists of the "Preliminary (permitted before predecessor gates: ...)" marker, or null when absent.</summary>
    public IReadOnlyList<string>? PreliminaryMarker
    {
        get
        {
            foreach (var line in Body)
            {
                var m = PlanParser.PreliminaryMarkerRegex.Match(line);
                if (m.Success)
                {
                    return m.Groups["list"].Value
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                }
            }

            return null;
        }
    }
}

internal sealed class PlanDocument
{
    public string[] Lines { get; init; } = [];
    public List<ParentItem> Parents { get; } = [];
    public List<TaskItem> Tasks { get; } = [];
    public Dictionary<string, TaskItem> ById { get; } = new(StringComparer.Ordinal);
    public (int Start, int End)? TasksSection { get; set; }
}

internal static class PlanParser
{
    public static readonly Regex PreliminaryMarkerRegex =
        new(@"\*\*Preliminary \(permitted before predecessor gates: (?<list>[^)]*)\)", RegexOptions.CultureInvariant);

    private static readonly Regex TaskLine = new(
        @"^ {0,4}- \[(?<box>[ x\-])\] (?<id>(?<p>[1-9]\d*)\.(?<n>[1-9]\d*)) \[(?<ms>M\d\d)-(?<kind>W\d\d|GATE)\](?: |$)",
        RegexOptions.CultureInvariant);

    private static readonly Regex ParentLine = new(
        @"^- \[(?<box>[ x\-])\] (?<p>[1-9]\d*)\. (?<ms>M\d\d) \u2014 ",
        RegexOptions.CultureInvariant);

    private static readonly Regex AnyCheckbox = new(@"^\s*- \[.?\]", RegexOptions.CultureInvariant);
    private static readonly Regex InlineCheckbox = new(@"\[[ xX\-]\]", RegexOptions.CultureInvariant);

    public static PlanDocument Parse(string[] lines, List<Finding> findings)
    {
        var doc = new PlanDocument { Lines = lines };
        var section = MarkdownText.Section(lines, h => h == "## Tasks");
        doc.TasksSection = section;
        if (section is null)
        {
            findings.Add(new Finding("structure.missing-section", "tasks.md has no '## Tasks' section."));
            return doc;
        }

        TaskItem? current = null;
        List<string>? currentBody = null;

        void Flush()
        {
            if (current is null || currentBody is null)
            {
                return;
            }

            var finished = current with { Body = currentBody };
            doc.Tasks.Add(finished);
            current = null;
            currentBody = null;
        }

        for (var i = section.Value.Start; i < section.Value.End; i++)
        {
            var line = lines[i];
            var parent = ParentLine.Match(line);
            if (parent.Success)
            {
                Flush();
                doc.Parents.Add(new ParentItem(int.Parse(parent.Groups["p"].Value), parent.Groups["ms"].Value, parent.Groups["box"].Value[0], i + 1));
                continue;
            }

            var task = TaskLine.Match(line);
            if (task.Success)
            {
                Flush();
                var id = task.Groups["id"].Value;
                if (InlineCheckbox.Matches(line).Count != 1)
                {
                    findings.Add(new Finding("ids.checkbox-count", $"Line {i + 1}: task {id} must carry exactly one checkbox."));
                }

                current = new TaskItem(
                    id,
                    int.Parse(task.Groups["p"].Value),
                    int.Parse(task.Groups["n"].Value),
                    task.Groups["ms"].Value,
                    task.Groups["kind"].Value,
                    task.Groups["box"].Value[0],
                    i + 1,
                    []);
                currentBody = [];
                continue;
            }

            if (AnyCheckbox.IsMatch(line))
            {
                Flush();
                findings.Add(new Finding(
                    "ids.malformed-task-line",
                    $"Line {i + 1}: checkbox line is not a well-formed task or parent line: '{Trim(line)}'."));
                continue;
            }

            currentBody?.Add(line);
        }

        Flush();

        foreach (var task in doc.Tasks)
        {
            if (doc.ById.TryGetValue(task.Id, out var first))
            {
                findings.Add(new Finding(
                    "ids.duplicate-task",
                    $"Task identifier {task.Id} is defined more than once (lines {first.Line} and {task.Line})."));
            }
            else
            {
                doc.ById[task.Id] = task;
            }
        }

        return doc;
    }

    private static string Trim(string line) => line.Length <= 80 ? line.Trim() : line.Trim()[..80];
}
