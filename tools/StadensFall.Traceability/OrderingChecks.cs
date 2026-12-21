using System.Text.RegularExpressions;

namespace StadensFall.Traceability;

internal sealed partial class ValidationRun
{
    private static readonly Regex PropertyTag = new(@"\*\*Property (\d+):", RegexOptions.CultureInvariant);
    private static readonly Regex MapEntry = new(@"(?:Property\s+)?(\d+)\s*\(([^)]*)\)", RegexOptions.CultureInvariant);

    private readonly List<Edge> _edges = [];

    // ------------------------------------------------------------------ Preliminary tasks

    private void CheckPreliminary()
    {
        foreach (var entry in _entryList.Where(e => e.HasPreliminary))
        {
            if (!_plan.ById.TryGetValue(entry.Id, out var task))
            {
                continue;
            }

            var preds = _preds.GetValueOrDefault(task.Milestone) ?? [];
            if (task.IsGate || entry.Preliminary.Count == 0)
            {
                Add("preliminary.invalid", $"Task {entry.Id} has a 'preliminary' list that is empty or belongs to a gate task.");
            }

            foreach (var g in entry.Preliminary.Where(g => !preds.Contains(g)))
            {
                Add("preliminary.not-predecessor", $"Preliminary task {entry.Id} may precede gate {g}, which is not a predecessor gate of {task.Milestone} ({Fmt(preds)}).");
            }
        }

        foreach (var task in _plan.Tasks.Where(t => !t.IsGate))
        {
            var marker = task.PreliminaryMarker;
            var json = _entries.GetValueOrDefault(task.Id);
            var jsonList = json is { HasPreliminary: true } ? json.Preliminary : null;
            if (!_prereqOk)
            {
                continue;
            }

            if (marker is null && jsonList is null)
            {
                continue;
            }

            if (marker is null || jsonList is null || !marker.ToHashSet(StringComparer.Ordinal).SetEquals(jsonList))
            {
                Add("preliminary.mismatch", $"Task {task.Id}: the Preliminary marker in the task text ({(marker is null ? "absent" : Fmt(marker))}) differs from 'preliminary' in Task Prerequisites ({(jsonList is null ? "absent" : Fmt(jsonList))}).");
            }
        }
    }

    // ------------------------------------------------------------------ edges, waves, cycles

    private void BuildEdges()
    {
        var pulled = _pulled.ToHashSet(StringComparer.Ordinal);
        foreach (var entry in _entryList)
        {
            foreach (var a in entry.After.Where(a => _plan.ById.ContainsKey(a)))
            {
                if (_plan.ById.ContainsKey(entry.Id))
                {
                    _edges.Add(new Edge(a, entry.Id, "waves.after-prerequisite", $"{a} is listed in 'after' of {entry.Id}"));
                }
            }
        }

        foreach (var t in _plan.Tasks)
        {
            var preds = _preds.GetValueOrDefault(t.Milestone) ?? [];
            if (t.IsGate)
            {
                foreach (var w in TasksOf(t.Milestone).Where(x => !x.IsGate))
                {
                    _edges.Add(new Edge(w.Id, t.Id, "order.gate-after-milestone-task", $"gate {t.Id} must follow every task of {t.Milestone}, including {w.Id}"));
                }

                foreach (var p in preds.Where(p => _gateTask.ContainsKey(p)))
                {
                    _edges.Add(new Edge(_gateTask[p], t.Id, "order.gate-after-predecessor-gate", $"gate {t.Id} must follow {_gateTask[p]}, the {p} gate (predecessor of {t.Milestone})"));
                }

                continue;
            }

            var exempt = new HashSet<string>(StringComparer.Ordinal);
            var isPreliminary = false;
            if (_entries.TryGetValue(t.Id, out var entry) && entry.HasPreliminary)
            {
                exempt.UnionWith(entry.Preliminary);
                isPreliminary = true;
            }

            if (t.Milestone == "M14" && pulled.Contains(t.Id))
            {
                exempt.Add("M09");
            }

            foreach (var p in preds.Where(p => !exempt.Contains(p) && _gateTask.ContainsKey(p)))
            {
                var kind = isPreliminary ? "Preliminary task, not exempt from" : "non-preliminary task of " + t.Milestone + " must follow";
                _edges.Add(new Edge(_gateTask[p], t.Id, "order.predecessor-gate", $"{kind} the {p} gate {_gateTask[p]} (predecessor of {t.Milestone})"));
            }
        }
    }

    private void CheckWaveOrdering()
    {
        foreach (var e in _edges)
        {
            if (Wave(e.From) is not int from || Wave(e.To) is not int to)
            {
                continue;
            }

            if (to <= from)
            {
                Add(e.Rule, $"Task {e.To} (wave {to}) must be in a wave strictly after {e.From} (wave {from}): {e.Reason}.");
            }
        }
    }

    private void CheckCycles()
    {
        var ids = _plan.Tasks.Select(t => t.Id).Distinct(StringComparer.Ordinal).ToList();
        var outgoing = ids.ToDictionary(i => i, _ => new List<string>(), StringComparer.Ordinal);
        var indegree = ids.ToDictionary(i => i, _ => 0, StringComparer.Ordinal);
        foreach (var e in _edges.DistinctBy(e => (e.From, e.To)))
        {
            outgoing[e.From].Add(e.To);
            indegree[e.To]++;
        }

        var queue = new Queue<string>(ids.Where(i => indegree[i] == 0));
        var removed = 0;
        while (queue.Count > 0)
        {
            var n = queue.Dequeue();
            removed++;
            foreach (var m in outgoing[n])
            {
                if (--indegree[m] == 0)
                {
                    queue.Enqueue(m);
                }
            }
        }

        if (removed == ids.Count)
        {
            return;
        }

        var remaining = ids.Where(i => indegree[i] > 0).ToHashSet(StringComparer.Ordinal);
        var cycle = FindCycle(remaining, outgoing);
        Add("prereq.cycle", cycle is null
            ? $"The prerequisite graph has a cycle among: {string.Join(", ", remaining.OrderBy(r => r, StringComparer.Ordinal))}."
            : $"The prerequisite graph has a cycle: {string.Join(" -> ", cycle)}.");
    }

    private static List<string>? FindCycle(HashSet<string> nodes, Dictionary<string, List<string>> outgoing)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        var path = new List<string>();

        List<string>? Visit(string n)
        {
            state[n] = 1;
            path.Add(n);
            foreach (var m in outgoing[n].Where(nodes.Contains))
            {
                if (state.GetValueOrDefault(m) == 1)
                {
                    var start = path.IndexOf(m);
                    return [.. path.Skip(start), m];
                }

                if (state.GetValueOrDefault(m) == 0 && Visit(m) is { } found)
                {
                    return found;
                }
            }

            path.RemoveAt(path.Count - 1);
            state[n] = 2;
            return null;
        }

        foreach (var n in nodes.OrderBy(x => x, StringComparer.Ordinal))
        {
            if (state.GetValueOrDefault(n) == 0 && Visit(n) is { } cycle)
            {
                return cycle;
            }
        }

        return null;
    }

    // ------------------------------------------------------------------ pull-forward

    private void CheckPullForward()
    {
        foreach (var dup in _pulled.GroupBy(p => p, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            Add("pull.duplicate", $"pulledForward lists {dup.Key} more than once.");
        }

        var pulled = _pulled.Distinct(StringComparer.Ordinal).ToList();
        var flow = _options.RequiredFlowTask;
        var gate07 = _gateTask.GetValueOrDefault("M07");
        var gate09 = _gateTask.GetValueOrDefault("M09");
        var gate12 = _gateTask.GetValueOrDefault("M12");
        var gate14 = _gateTask.GetValueOrDefault("M14");

        if (pulled.Count > 0 && !_plan.ById.ContainsKey(flow))
        {
            Add("pull.flow-task-missing", $"pulledForward is not empty but the consumer task {flow} does not exist.");
        }

        var consumers = new[] { flow, gate09, gate12 }.Where(c => c is not null && _plan.ById.ContainsKey(c)).Cast<string>().ToList();
        var pulledSet = pulled.ToHashSet(StringComparer.Ordinal);
        foreach (var id in pulled)
        {
            if (!_plan.ById.TryGetValue(id, out var task))
            {
                Add("pull.unknown-task", $"pulledForward lists {id}, which is not a task in the task list.");
                continue;
            }

            if (task.Milestone != "M14" || task.IsGate)
            {
                Add("pull.not-m14", $"pulledForward lists {id}, which is not a (non-gate) M14 task.");
            }

            if (Wave(id) is int w)
            {
                if (gate07 is not null && Wave(gate07) is int w07 && w <= w07)
                {
                    Add("pull.before-m07-gate", $"Pulled-forward task {id} (wave {w}) must be in a wave after the M07 gate {gate07} (wave {w07}).");
                }

                if (Wave(flow) is int wf && w >= wf)
                {
                    Add("pull.not-before-flow", $"Pulled-forward task {id} (wave {w}) must be in a wave before {flow} (wave {wf}).");
                }
            }

            foreach (var c in consumers)
            {
                if (!(_entries.TryGetValue(c, out var ce) && ce.After.Contains(id, StringComparer.Ordinal)))
                {
                    Add("pull.missing-link", $"Pulled-forward task {id} must be listed in 'after' of {c}.");
                }
            }

            if (_entries.TryGetValue(id, out var entry))
            {
                foreach (var a in entry.After.Where(a => _plan.ById.TryGetValue(a, out var at) && at.Milestone == "M14" && !at.IsGate && !pulledSet.Contains(a)))
                {
                    Add("pull.closure", $"Pulled-forward task {id} depends on M14 task {a}, which is not pulled forward (the whole closure must be pulled).");
                }

                foreach (var u in entry.Uses)
                {
                    foreach (var decider in _entryList.Where(e => e.Decides.Contains(u, StringComparer.Ordinal)).Select(e => e.Id))
                    {
                        if (_plan.ById.TryGetValue(decider, out var dt) && dt.Milestone == "M14" && !pulledSet.Contains(decider))
                        {
                            Add("pull.closure", $"Pulled-forward task {id} uses decision {u}, which is decided by M14 task {decider}; that Decision task is not pulled forward.");
                        }
                    }
                }
            }
        }

        if (gate14 is null)
        {
            return;
        }

        var parent = new Dictionary<string, string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        queue.Enqueue(gate14);
        while (queue.Count > 0)
        {
            var n = queue.Dequeue();
            foreach (var e in _edges.Where(e => e.From == n))
            {
                if (e.To != gate14 && parent.TryAdd(e.To, n))
                {
                    queue.Enqueue(e.To);
                }
            }
        }

        foreach (var target in consumers.Concat(pulled.Where(p => _plan.ById.ContainsKey(p))).Distinct(StringComparer.Ordinal))
        {
            if (!parent.ContainsKey(target))
            {
                continue;
            }

            var chain = new List<string> { target };
            while (parent.TryGetValue(chain[^1], out var p))
            {
                chain.Add(p);
            }

            chain.Reverse();
            Add("pull.m14-gate-path", $"A dependency path leads from the M14 gate {gate14} to {target}: {string.Join(" -> ", chain)}. M09-GATE and M12-GATE must never depend on M14-GATE.");
        }
    }

    // ------------------------------------------------------------------ decisions

    private void CheckDecisions()
    {
        var deciders = _entryList
            .SelectMany(e => e.Decides.Select(d => (Decision: d, Task: e.Id)))
            .ToLookup(x => x.Decision, x => x.Task, StringComparer.Ordinal);

        foreach (var user in _entryList)
        {
            foreach (var d in user.Uses)
            {
                if (!deciders.Contains(d))
                {
                    Add("decisions.undecided", $"Task {user.Id} uses decision {d}, but no task lists it in 'decides'.");
                    continue;
                }

                foreach (var decider in deciders[d])
                {
                    if (Wave(user.Id) is int wu && Wave(decider) is int wd && wu <= wd)
                    {
                        Add("decisions.order", $"Task {user.Id} (wave {wu}) uses decision {d} but must be in a wave strictly after {decider} (wave {wd}), which decides it.");
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------ properties

    private void CheckProperties()
    {
        var actual = new SortedDictionary<int, List<string>>();
        foreach (var t in _plan.Tasks)
        {
            foreach (var n in t.Body.SelectMany(l => PropertyTag.Matches(l).Select(m => int.Parse(m.Groups[1].Value))).Distinct())
            {
                if (!actual.TryGetValue(n, out var list))
                {
                    actual[n] = list = [];
                }

                list.Add(t.Id);
            }
        }

        for (var n = 1; n <= _options.ExpectedPropertyCount; n++)
        {
            if (!actual.ContainsKey(n))
            {
                Add("property.uncovered", $"Property {n} is not the subject of any property-test task.");
            }
        }

        foreach (var n in actual.Keys.Where(n => n < 1 || n > _options.ExpectedPropertyCount))
        {
            Add("property.unknown", $"Task(s) {string.Join(", ", actual[n])} test Property {n}, which is outside 1 to {_options.ExpectedPropertyCount}.");
        }

        var notes = FindMap("are placed at:", ". Where several");
        var rerun = FindMap("The re-run map is:", ". The other properties");
        if (notes is null)
        {
            Add("property.map-missing", "The Notes do not contain the 'Property coverage' list ('... are placed at: ...').");
        }
        else
        {
            foreach (var n in actual.Keys.Union(notes.Keys).OrderBy(n => n))
            {
                var a = actual.GetValueOrDefault(n) ?? [];
                var b = notes.GetValueOrDefault(n) ?? [];
                if (!a.ToHashSet(StringComparer.Ordinal).SetEquals(b))
                {
                    Add("property.notes-mismatch", $"Property {n}: the Notes list tasks {Fmt(b)} but the tasks carrying '**Property {n}:**' are {Fmt(a)}.");
                }
            }
        }

        if (rerun is null)
        {
            Add("property.map-missing", "The Conventions do not contain the re-run map ('The re-run map is: ...').");
            return;
        }

        foreach (var (n, list) in rerun.OrderBy(kv => kv.Key))
        {
            var a = actual.GetValueOrDefault(n) ?? [];
            if (list.Count < 2)
            {
                Add("property.rerun-incomplete", $"Property {n} is in the re-run map but lists fewer than two tasks (contract-level task and re-run).");
                continue;
            }

            if (!a.ToHashSet(StringComparer.Ordinal).SetEquals(list))
            {
                Add("property.rerun-mismatch", $"Property {n}: the re-run map lists {Fmt(list)} but the tasks carrying '**Property {n}:**' are {Fmt(a)}.");
            }

            CheckRerunOrder(n, list);
        }
    }

    private void CheckRerunOrder(int property, List<string> list)
    {
        var contract = list[0];
        foreach (var r in list.Skip(1))
        {
            if (!_plan.ById.TryGetValue(r, out var task))
            {
                continue;
            }

            if (!(_entries.TryGetValue(r, out var e) && e.After.Count > 0))
            {
                Add("property.rerun-no-capability", $"Re-run task {r} of Property {property} has no prerequisite naming the capability it integrates.");
            }

            if (Wave(contract) is int wc && Wave(r) is int wr && wr <= wc)
            {
                Add("property.rerun-order", $"Property {property}: re-run {r} (wave {wr}) must be in a wave after its contract-level task {contract} (wave {wc}).");
            }

            if (_gateTask.TryGetValue(task.Milestone, out var ownGate) && Wave(ownGate) is int wg && Wave(r) is int wr2 && wr2 >= wg)
            {
                Add("property.rerun-after-gate", $"Property {property}: re-run {r} (wave {wr2}) must be in a wave before the {task.Milestone} gate {ownGate} (wave {wg}).");
            }

            foreach (var gate in _plan.Tasks.Where(t => t.IsGate))
            {
                var required = gate.Body.Where(l => l.Contains("Required checks", StringComparison.Ordinal));
                if (required.Any(l => TaskIdToken.Matches(l).Any(m => m.Value == r))
                    && Wave(gate.Id) is int wgate && Wave(r) is int wrun && wrun >= wgate)
                {
                    Add("property.rerun-after-required-gate", $"Property {property}: re-run {r} (wave {wrun}) must be in a wave before gate {gate.Id} (wave {wgate}), whose required checks name it.");
                }
            }
        }
    }

    private Dictionary<int, List<string>>? FindMap(string startMarker, string endMarker)
    {
        var text = string.Join(' ', _lines.Where(l => l.Contains(startMarker, StringComparison.Ordinal)));
        if (text.Length == 0)
        {
            return null;
        }

        var start = text.IndexOf(startMarker, StringComparison.Ordinal) + startMarker.Length;
        var end = text.IndexOf(endMarker, start, StringComparison.Ordinal);
        var body = end < 0 ? text[start..] : text[start..end];
        var map = new Dictionary<int, List<string>>();
        foreach (Match m in MapEntry.Matches(body))
        {
            map[int.Parse(m.Groups[1].Value)] = m.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }

        return map;
    }

    // ------------------------------------------------------------------ docs/milestone-tracker.md

    private void CheckTrackerFile()
    {
        if (_inputs.TrackerMarkdown is null)
        {
            return;
        }

        var lines = MarkdownText.Lines(_inputs.TrackerMarkdown);
        if (!_inputs.TrackerMarkdown.Contains("tasks.md", StringComparison.Ordinal))
        {
            Add("trackerfile.no-reference", "docs/milestone-tracker.md must reference tasks.md for task definitions (R5.3).");
        }

        var section = MarkdownText.Section(lines, h => h.StartsWith("## Milestones", StringComparison.Ordinal));
        if (section is null)
        {
            Add("trackerfile.missing-section", "docs/milestone-tracker.md has no '## Milestones' section.");
            return;
        }

        var rows = MarkdownText.TableRows(lines, section.Value.Start, section.Value.End);
        var header = rows.FirstOrDefault(r => r.Length > 0 && r[0].Equals("Milestone", StringComparison.OrdinalIgnoreCase));
        int Col(string name) => header is null ? -1 : Array.FindIndex(header, c => c.Equals(name, StringComparison.OrdinalIgnoreCase));
        int cGate = Col("Gate task"), cPreds = Col("Predecessors"), cStatus = Col("Status");
        if (header is null || cGate < 0 || cPreds < 0 || cStatus < 0)
        {
            Add("trackerfile.columns", "The milestone table in docs/milestone-tracker.md needs the columns Milestone, Gate task, Predecessors and Status.");
            return;
        }

        var byMilestone = rows.Where(r => r.Length > 0 && Regex.IsMatch(r[0], @"^M\d\d$")).GroupBy(r => r[0], StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        for (var n = 0; n <= 16; n++)
        {
            var ms = $"M{n:00}";
            if (!byMilestone.TryGetValue(ms, out var found))
            {
                Add("trackerfile.missing-row", $"docs/milestone-tracker.md has no row for {ms}.");
                continue;
            }

            if (found.Count > 1)
            {
                Add("trackerfile.duplicate-row", $"docs/milestone-tracker.md has {found.Count} rows for {ms}.");
            }

            var row = found[0];
            if (row.Length <= Math.Max(cGate, Math.Max(cPreds, cStatus)))
            {
                Add("trackerfile.columns", $"docs/milestone-tracker.md: the row for {ms} has too few cells.");
                continue;
            }

            CheckTrackerFileRow(ms, row[cGate], row[cPreds], row[cStatus]);
        }
    }

    private void CheckTrackerFileRow(string ms, string gateCell, string predsCell, string status)
    {
        if (!TrackerStatus.IsKnown(status))
        {
            Add("trackerfile.status", $"docs/milestone-tracker.md row {ms}: status '{status}' is not one of: {string.Join(", ", TraceabilityValidator.StatusVocabulary)}.");
        }

        if (_trackerRows.TryGetValue(ms, out var planRow) && !string.Equals(planRow.Status, status, StringComparison.Ordinal))
        {
            Add("trackerfile.status-mismatch", $"{ms}: docs/milestone-tracker.md says '{status}' but the tracker table in tasks.md says '{planRow.Status}'. Update both together.");
        }

        if (ms == "M16")
        {
            if (!status.Equals("not approved", StringComparison.Ordinal))
            {
                Add("trackerfile.m16-status", $"docs/milestone-tracker.md row M16 must have status 'not approved', found '{status}'.");
            }

            if (!gateCell.Contains("M16-GATE", StringComparison.Ordinal) || TaskIdToken.IsMatch(gateCell))
            {
                Add("trackerfile.gate", "docs/milestone-tracker.md row M16 must reference M16-GATE by ID and carry no task number.");
            }

            return;
        }

        if (_gateTask.TryGetValue(ms, out var gate))
        {
            if (!Regex.IsMatch(gateCell, $@"(?<![\d.]){Regex.Escape(gate)}(?![\d])"))
            {
                Add("trackerfile.gate", $"docs/milestone-tracker.md row {ms} lists gate task '{gateCell}' but the [{ms}-GATE] task is {gate}.");
            }

            var gateTask = _plan.ById[gate];
            if (status.Equals("achieved", StringComparison.Ordinal) != (gateTask.Box == 'x'))
            {
                Add("trackerfile.status-checkbox", $"docs/milestone-tracker.md row {ms} has status '{status}' but gate task {gate} is {(gateTask.Box == 'x' ? "checked" : "not checked")}.");
            }
        }

        var expected = _roadmapPreds.GetValueOrDefault(ms) ?? _preds.GetValueOrDefault(ms);
        var actual = PredecessorSet(predsCell);
        if (expected is not null && !actual.SetEquals(expected))
        {
            Add("trackerfile.predecessors", $"docs/milestone-tracker.md row {ms} lists predecessor gates {Fmt(actual)} but roadmap section 3 lists {Fmt(expected)}.");
        }

        CheckPredecessorNotes(ms, predsCell, "docs/milestone-tracker.md tracker");
    }
}
