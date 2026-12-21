using System.Text;
using StadensFall.Traceability;

namespace StadensFall.Traceability.Tests;

internal sealed class FixtureTask
{
    public string Id { get; init; } = "";
    public string Milestone { get; init; } = "";
    public string Kind { get; set; } = "";
    public int Parent { get; init; }
    public int Number { get; init; }
    public char Box { get; set; } = ' ';
    public List<string> Body { get; } = [];
    public List<string> After { get; } = [];
    public List<string> Decides { get; } = [];
    public List<string> Uses { get; } = [];
    public List<string>? Preliminary { get; set; }
    public bool IsGate => Kind == "GATE";
}

/// <summary>
/// A small, valid synthetic plan with the real numbering of gates (1.11, 2.34, ... 16.10), written as the three
/// documents the validator reads. Tests change the model, call <see cref="Build"/> and assert the exact finding.
/// Every task has its own wave, in milestone order.
/// </summary>
internal sealed class PlanFixture
{
    public static readonly int[] WorkCounts = [10, 33, 17, 23, 9, 24, 16, 9, 7, 8, 7, 8, 12, 7, 13, 9];

    public static readonly ValidatorOptions Options = new() { ExpectedWorkPackageCount = 17 * 3, ExpectedPropertyCount = 4 };

    private static readonly string[] Predecessors =
    [
        "none", "M00", "M01", "M01", "M00, M01, M02", "M01, M03", "M02, M03, M04, M05", "M04, M06", "M03, M04, M05, M07",
        "M06, M07, M08", "M02, M06", "M04, M05, M06",
        "M09; M10 and M11 by default (per the Owner-approved release profile)",
        "M12, M03",
        "M09 (features pulled forward when Case 1 needs them)",
        "M13, M14 (default predecessor: M14-GATE, 15.14; may be narrowed to specific verified M14 capabilities only with Owner approval once M15 scope is defined)",
    ];

    private static readonly string[] RoadmapPredecessors =
    [
        "None", "M00", "M01", "M01", "M00, M01, M02", "M01, M03", "M02, M03, M04, M05", "M04, M06", "M03, M04, M05, M07",
        "M06, M07, M08", "M02, M06", "M04, M05, M06",
        "M09; M10 and M11 by default, subject to approved release profile",
        "M12, M03",
        "M09; individual features may be pulled forward when required",
        "M13, relevant M14 capabilities",
        "Separate product approval; relevant established capabilities",
    ];

    public List<FixtureTask> Tasks { get; } = [];
    public List<string> Order { get; set; } = [];
    public List<string> Pulled { get; } = [];
    public Dictionary<string, string> Status { get; } = [];
    public Dictionary<string, string> TrackerFileStatus { get; } = [];
    public List<string> RoadmapExtra { get; } = [];
    public List<string> M16Lines { get; } =
    [
        "- M16-W01 \u2014 Public scenario creation (not approved).",
        "- M16-W02 \u2014 Network or cooperative prototype (not approved).",
        "- M16-W03 \u2014 Additional platform evaluation (not approved).",
        "- **[M16-GATE]** Separate approval and acceptance \u2014 status: not approved; not executable.",
    ];

    public PlanFixture()
    {
        for (var p = 1; p <= 16; p++)
        {
            var ms = $"M{p - 1:00}";
            for (var n = 1; n <= WorkCounts[p - 1] + 1; n++)
            {
                var gate = n == WorkCounts[p - 1] + 1;
                Tasks.Add(new FixtureTask
                {
                    Id = $"{p}.{n}",
                    Milestone = ms,
                    Kind = gate ? "GATE" : $"W{(n - 1) % 3 + 1:00}",
                    Parent = p,
                    Number = n,
                });
            }

            Status[ms] = "planned";
            TrackerFileStatus[ms] = "planned";
        }

        Status["M16"] = "not approved";
        TrackerFileStatus["M16"] = "not approved";
        Order = Tasks.Select(t => t.Id).ToList();

        // Preliminary tasks (after the M00 gate or the earlier tasks of their milestone).
        SetPreliminary("5.1", "M01", "M02");
        SetPreliminary("5.2", "M01", "M02");
        SetPreliminary("8.1", "M04", "M06");
        SetPreliminary("8.3", "M04", "M06");
        SetPreliminary("11.1", "M02", "M06");
        SetPreliminary("12.1", "M04", "M05", "M06");
        SetPreliminary("14.1", "M12");

        // One decision, used later.
        this["2.1"].Decides.Add("OD-X");
        this["3.1"].Uses.Add("OD-X");
        this["3.1"].After.Add("2.1");

        // Properties 1 to 4. Property 2 has a contract-level task and a re-run.
        this["2.2"].Body.Add("    - **Property 1: First**");
        this["2.3"].Body.Add("    - **Property 2: Second**");
        this["4.2"].Body.Add("    - **Property 2: Second**");
        this["4.2"].After.Add("2.3");
        this["3.2"].Body.Add("    - **Property 3: Third**");
        this["6.1"].Body.Add("    - **Property 4: Fourth**");
        this["4.24"].Body.Add("    - Required checks: the re-run of property 2 (4.2); M00 regression.");
    }

    public FixtureTask this[string id] => Tasks.Single(t => t.Id == id);

    public string GateOf(string milestone) => Tasks.FirstOrDefault(t => t.Milestone == milestone && t.IsGate)?.Id ?? "?";

    private void SetPreliminary(string id, params string[] gates) => this[id].Preliminary = [.. gates];

    /// <summary>Pulls M14 tasks forward the way task 8.7 specifies, with a correct result.</summary>
    public void PullForward(params string[] ids)
    {
        foreach (var id in ids)
        {
            Pulled.Add(id);
            Order.Remove(id);
        }

        Order.InsertRange(Order.IndexOf("10.3"), ids);
        foreach (var consumer in new[] { "10.3", "10.9", "13.13" })
        {
            this[consumer].After.AddRange(ids);
        }
    }

    public PlanInputs Build() => new(RenderTasks(), RenderRoadmap(), RenderTracker());

    public IReadOnlyList<Finding> Validate() => TraceabilityValidator.Validate(Build(), Options);

    // ------------------------------------------------------------------ tasks.md

    public string RenderTasks()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Implementation Plan");
        sb.AppendLine();
        sb.AppendLine("## Conventions used in this plan");
        sb.AppendLine();
        sb.AppendLine("- **Contract-level tests and integration re-runs.** The re-run map is: Property 2 (2.3, 4.2). The other properties depend on no later capability.");
        sb.AppendLine();
        sb.AppendLine("## Milestone tracker (R5)");
        sb.AppendLine();
        sb.AppendLine("| Milestone | Predecessor gates (roadmap \u00a73) | Work-package tasks | Preliminary tasks | Gate task | Status |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- |");
        for (var n = 0; n <= 15; n++)
        {
            var ms = $"M{n:00}";
            var work = Tasks.Where(t => t.Milestone == ms && !t.IsGate).ToList();
            var prelim = work.Where(t => t.Preliminary is not null).Select(t => t.Id).ToList();
            sb.AppendLine($"| {ms} | {Predecessors[n]} | {work[0].Id} to {work[^1].Id} | {(prelim.Count == 0 ? "none" : string.Join(", ", prelim))} | {GateOf(ms)} | {Status[ms]} |");
        }

        sb.AppendLine($"| M16 | separate Owner approval | M16-W01 to M16-W03 (section \"M16\") | none | M16-GATE (section \"M16\") | {Status["M16"]} |");
        sb.AppendLine();
        sb.AppendLine("## Tasks");
        sb.AppendLine();
        foreach (var group in Tasks.GroupBy(t => t.Parent))
        {
            sb.AppendLine($"- [ ] {group.Key}. M{group.Key - 1:00} \u2014 Milestone {group.Key - 1}");
            sb.AppendLine("  - Goal: synthetic.");
            sb.AppendLine();
            foreach (var t in group)
            {
                sb.AppendLine($"  - [{t.Box}] {t.Id} [{t.Milestone}-{t.Kind}] Task {t.Id}");
                if (t.Preliminary is not null)
                {
                    sb.AppendLine($"    - **Preliminary (permitted before predecessor gates: {string.Join(", ", t.Preliminary)}).** Synthetic.");
                }

                foreach (var line in t.Body)
                {
                    sb.AppendLine(line);
                }

                sb.AppendLine();
            }
        }

        sb.AppendLine("## M16 \u2014 Optional future product extensions (status: NOT APPROVED, not executable)");
        sb.AppendLine();
        foreach (var l in M16Lines)
        {
            sb.AppendLine(l);
        }

        sb.AppendLine();
        sb.AppendLine("## Notes");
        sb.AppendLine();
        sb.AppendLine("- **Property coverage.** Properties 1 to 4 are placed at: 1 (2.2), 2 (2.3, 4.2), 3 (3.2), 4 (6.1). Where several tasks are listed, the first is the contract-level test.");
        sb.AppendLine();
        sb.AppendLine("## Task Prerequisites");
        sb.AppendLine();
        sb.AppendLine("```json");
        sb.AppendLine(RenderPrerequisites());
        sb.AppendLine("```");
        sb.AppendLine();
        sb.AppendLine("## Task Dependency Graph");
        sb.AppendLine();
        sb.AppendLine("```json");
        sb.AppendLine(RenderGraph());
        sb.AppendLine("```");
        return sb.ToString();
    }

    private static string Quote(IEnumerable<string> items) => "[" + string.Join(", ", items.Select(i => $"\"{i}\"")) + "]";

    private string RenderPrerequisites()
    {
        var gates = string.Join(", ", Enumerable.Range(0, 16).Select(n => $"\"M{n:00}\": \"{GateOf($"M{n:00}")}\""));
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"  \"gates\": {{{gates}}},");
        sb.AppendLine($"  \"pulledForward\": {Quote(Pulled)},");
        sb.AppendLine("  \"tasks\": {");
        var entries = Tasks.Where(t => !t.IsGate || t.After.Count > 0).ToList();
        for (var i = 0; i < entries.Count; i++)
        {
            var t = entries[i];
            var parts = new List<string> { $"\"after\": {Quote(t.After)}" };
            if (t.Preliminary is not null)
            {
                parts.Add($"\"preliminary\": {Quote(t.Preliminary)}");
            }

            if (t.Decides.Count > 0)
            {
                parts.Add($"\"decides\": {Quote(t.Decides)}");
            }

            if (t.Uses.Count > 0)
            {
                parts.Add($"\"uses\": {Quote(t.Uses)}");
            }

            sb.AppendLine($"    \"{t.Id}\": {{{string.Join(", ", parts)}}}{(i < entries.Count - 1 ? "," : "")}");
        }

        sb.AppendLine("  }");
        sb.Append('}');
        return sb.ToString();
    }

    private string RenderGraph()
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"waves\": [");
        for (var i = 0; i < Order.Count; i++)
        {
            sb.AppendLine($"    {{ \"id\": {i}, \"tasks\": [\"{Order[i]}\"] }}{(i < Order.Count - 1 ? "," : "")}");
        }

        sb.AppendLine("  ]");
        sb.Append('}');
        return sb.ToString();
    }

    // ------------------------------------------------------------------ roadmap and tracker file

    public string RenderRoadmap()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Roadmap");
        sb.AppendLine();
        sb.AppendLine("## 3. Milestone overview");
        sb.AppendLine();
        sb.AppendLine("| ID | Milestone | Required predecessor gates for completion |");
        sb.AppendLine("| --- | --- | --- |");
        for (var n = 0; n <= 16; n++)
        {
            sb.AppendLine($"| M{n:00} | Milestone {n} | {RoadmapPredecessors[n]} |");
        }

        sb.AppendLine();
        sb.AppendLine("## 4. Work packages");
        sb.AppendLine();
        for (var n = 0; n <= 16; n++)
        {
            for (var w = 1; w <= 3; w++)
            {
                sb.AppendLine($"- **M{n:00}-W{w:00} \u2014 Package.** Synthetic.");
            }

            sb.AppendLine($"**M{n:00}-GATE \u2014 Verify**");
        }

        foreach (var extra in RoadmapExtra)
        {
            sb.AppendLine(extra);
        }

        return sb.ToString();
    }

    public string RenderTracker()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Milestone tracker");
        sb.AppendLine();
        sb.AppendLine("Task definitions live in `.kiro/specs/stadens-fall/tasks.md`.");
        sb.AppendLine();
        sb.AppendLine("## Milestones");
        sb.AppendLine();
        sb.AppendLine("| Milestone | Gate task | Predecessors | Status | Evidence |");
        sb.AppendLine("| --- | --- | --- | --- | --- |");
        for (var n = 0; n <= 15; n++)
        {
            var ms = $"M{n:00}";
            sb.AppendLine($"| {ms} | {GateOf(ms)} ({ms}-GATE) | {Predecessors[n]} | {TrackerFileStatus[ms]} | none yet |");
        }

        sb.AppendLine($"| M16 | M16-GATE (no task number) | separate Owner approval | {TrackerFileStatus["M16"]} | none |");
        return sb.ToString();
    }
}
