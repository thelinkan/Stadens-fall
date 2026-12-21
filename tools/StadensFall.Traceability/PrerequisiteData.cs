using System.Text.Json;

namespace StadensFall.Traceability;

internal sealed partial class ValidationRun
{
    private readonly Dictionary<string, string> _gatesJson = new(StringComparer.Ordinal);
    private readonly List<string> _pulled = [];
    private readonly List<PrereqEntry> _entryList = [];
    private readonly Dictionary<string, PrereqEntry> _entries = new(StringComparer.Ordinal);
    private readonly List<(int Id, List<string> Tasks)> _waves = [];
    private readonly Dictionary<string, int> _waveOf = new(StringComparer.Ordinal);
    private bool _prereqOk;
    private bool _graphOk;

    // ------------------------------------------------------------------ Task Prerequisites JSON

    private void ReadPrerequisites()
    {
        var section = MarkdownText.Section(_lines, h => h == "## Task Prerequisites");
        if (section is null)
        {
            Add("structure.missing-section", "tasks.md has no '## Task Prerequisites' section.");
            return;
        }

        var json = MarkdownText.JsonBlock(_lines, section.Value.Start, section.Value.End);
        if (json is null)
        {
            Add("prereq.missing-json", "The Task Prerequisites section has no ```json block.");
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                Add("prereq.invalid-json", "The Task Prerequisites JSON root must be an object.");
                return;
            }

            _prereqOk = true;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                switch (prop.Name)
                {
                    case "gates":
                        ReadGatesObject(prop.Value);
                        break;
                    case "pulledForward":
                        _pulled.AddRange(ReadStrings(prop.Value, "pulledForward"));
                        break;
                    case "tasks":
                        ReadTasksObject(prop.Value);
                        break;
                    default:
                        Add("prereq.unknown-field", $"Task Prerequisites: unknown top-level field '{prop.Name}'.");
                        break;
                }
            }
        }
        catch (JsonException ex)
        {
            _prereqOk = false;
            Add("prereq.invalid-json", $"The Task Prerequisites JSON cannot be parsed: {ex.Message}");
        }
    }

    private void ReadGatesObject(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            Add("prereq.invalid-json", "Task Prerequisites: 'gates' must be an object.");
            return;
        }

        foreach (var p in element.EnumerateObject())
        {
            if (p.Value.ValueKind != JsonValueKind.String)
            {
                Add("prereq.invalid-json", $"Task Prerequisites: gates.{p.Name} must be a task ID string.");
                continue;
            }

            _gatesJson[p.Name] = p.Value.GetString() ?? "";
        }
    }

    private void ReadTasksObject(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            Add("prereq.invalid-json", "Task Prerequisites: 'tasks' must be an object.");
            return;
        }

        foreach (var p in element.EnumerateObject())
        {
            var entry = new PrereqEntry { Id = p.Name };
            if (p.Value.ValueKind != JsonValueKind.Object)
            {
                Add("prereq.invalid-json", $"Task Prerequisites: the entry of task {p.Name} must be an object.");
                continue;
            }

            var hasAfter = false;
            foreach (var f in p.Value.EnumerateObject())
            {
                switch (f.Name)
                {
                    case "after":
                        hasAfter = true;
                        entry.After.AddRange(ReadStrings(f.Value, $"{p.Name}.after"));
                        break;
                    case "preliminary":
                        entry.HasPreliminary = true;
                        entry.Preliminary.AddRange(ReadStrings(f.Value, $"{p.Name}.preliminary"));
                        break;
                    case "decides":
                        entry.Decides.AddRange(ReadStrings(f.Value, $"{p.Name}.decides"));
                        break;
                    case "uses":
                        entry.Uses.AddRange(ReadStrings(f.Value, $"{p.Name}.uses"));
                        break;
                    default:
                        Add("prereq.unknown-field", $"Task Prerequisites: task {p.Name} has the unknown field '{f.Name}' (allowed: after, preliminary, decides, uses).");
                        break;
                }
            }

            if (!hasAfter)
            {
                Add("prereq.missing-after", $"Task Prerequisites: task {p.Name} has no 'after' list.");
            }

            _entryList.Add(entry);
            _entries.TryAdd(p.Name, entry);
        }
    }

    private List<string> ReadStrings(JsonElement element, string context)
    {
        var result = new List<string>();
        if (element.ValueKind != JsonValueKind.Array)
        {
            Add("prereq.invalid-json", $"Task Prerequisites: '{context}' must be an array of strings.");
            return result;
        }

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                Add("prereq.invalid-json", $"Task Prerequisites: '{context}' must contain only strings.");
                continue;
            }

            result.Add(item.GetString() ?? "");
        }

        return result;
    }

    // ------------------------------------------------------------------ Task Dependency Graph JSON

    private void ReadGraph()
    {
        var section = MarkdownText.Section(_lines, h => h == "## Task Dependency Graph");
        if (section is null)
        {
            Add("structure.missing-section", "tasks.md has no '## Task Dependency Graph' section.");
            return;
        }

        var json = MarkdownText.JsonBlock(_lines, section.Value.Start, section.Value.End);
        if (json is null)
        {
            Add("graph.missing-json", "The Task Dependency Graph section has no ```json block.");
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("waves", out var waves)
                || waves.ValueKind != JsonValueKind.Array)
            {
                Add("graph.invalid-json", "The Task Dependency Graph JSON must be an object with a 'waves' array.");
                return;
            }

            _graphOk = true;
            foreach (var w in waves.EnumerateArray())
            {
                if (w.ValueKind != JsonValueKind.Object
                    || !w.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var idValue)
                    || !w.TryGetProperty("tasks", out var tasks))
                {
                    Add("graph.invalid-json", "Every wave must be an object with an integer 'id' and a 'tasks' array.");
                    continue;
                }

                var list = ReadStrings(tasks, $"wave {idValue}.tasks");
                _waves.Add((idValue, list));
            }
        }
        catch (JsonException ex)
        {
            _graphOk = false;
            Add("graph.invalid-json", $"The Task Dependency Graph JSON cannot be parsed: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------ coverage

    private static bool LooksLikeM16(string id) => id.StartsWith("M16", StringComparison.Ordinal) || id.StartsWith("17.", StringComparison.Ordinal);

    private void CheckPrerequisiteCoverage()
    {
        if (!_prereqOk)
        {
            return;
        }

        foreach (var group in _entryList.GroupBy(e => e.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            Add("prereq.duplicate-entry", $"Task {group.Key} appears {group.Count()} times in Task Prerequisites; it must appear exactly once.");
        }

        foreach (var key in _entries.Keys)
        {
            if (LooksLikeM16(key))
            {
                Add("m16.in-prerequisites", $"Task Prerequisites has an entry '{key}' for M16, which is not executable.");
            }
            else if (!_plan.ById.ContainsKey(key))
            {
                Add("prereq.unknown-task", $"Task Prerequisites has an entry for '{key}', which is not a task in the task list.");
            }
        }

        foreach (var t in _plan.Tasks)
        {
            var hasEntry = _entries.ContainsKey(t.Id);
            if (t.IsGate)
            {
                if (hasEntry && t.Milestone is not ("M09" or "M12"))
                {
                    Add("prereq.gate-entry", $"Gate task {t.Id} must not have an entry in Task Prerequisites (only the M09 and M12 gates may list pulled-forward tasks).");
                }
            }
            else if (!hasEntry)
            {
                Add("prereq.missing-entry", $"Task {t.Id} has no entry in Task Prerequisites.");
            }
        }

        foreach (var entry in _entryList)
        {
            foreach (var a in entry.After)
            {
                if (a == entry.Id)
                {
                    Add("prereq.self-reference", $"Task {entry.Id} lists itself in 'after'.");
                }
                else if (!_plan.ById.ContainsKey(a))
                {
                    Add("prereq.unknown-prerequisite", $"Task {entry.Id} lists '{a}' in 'after', which is not a task in the task list.");
                }
            }
        }

        foreach (var key in _gatesJson.Keys.Where(k => !Enumerable.Range(0, 16).Any(n => k == $"M{n:00}")))
        {
            Add(LooksLikeM16(key) ? "m16.in-prerequisites" : "prereq.gates-mismatch", $"Task Prerequisites 'gates' has the unexpected key '{key}'.");
        }

        for (var n = 0; n <= 15; n++)
        {
            var ms = $"M{n:00}";
            if (!_gatesJson.TryGetValue(ms, out var id))
            {
                Add("prereq.gates-mismatch", $"Task Prerequisites 'gates' has no entry for {ms}.");
            }
            else if (_gateTask.TryGetValue(ms, out var actual) && id != actual)
            {
                Add("prereq.gates-mismatch", $"Task Prerequisites 'gates' maps {ms} to {id} but the [{ms}-GATE] task is {actual}.");
            }
        }
    }

    private void CheckGraphCoverage()
    {
        if (!_graphOk)
        {
            return;
        }

        for (var i = 0; i < _waves.Count; i++)
        {
            if (_waves[i].Id != i)
            {
                Add("graph.wave-ids", $"Wave IDs must be contiguous from 0: position {i} has id {_waves[i].Id}.");
                break;
            }
        }

        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (id, tasks) in _waves)
        {
            foreach (var t in tasks)
            {
                if (LooksLikeM16(t))
                {
                    Add("m16.in-graph", $"Wave {id} lists '{t}' for M16, which has no place in the Task Dependency Graph.");
                }
                else if (!_plan.ById.ContainsKey(t))
                {
                    Add("graph.unknown-task", $"Wave {id} lists '{t}', which is not a task in the task list.");
                }

                if (seen.TryGetValue(t, out var first))
                {
                    Add("graph.duplicate-task", $"Task {t} appears in more than one place in the graph (waves {first} and {id}); it must appear exactly once.");
                }
                else
                {
                    seen[t] = id;
                    _waveOf[t] = id;
                }
            }
        }

        foreach (var t in _plan.Tasks.Where(t => !_waveOf.ContainsKey(t.Id)))
        {
            Add("graph.missing-task", $"Task {t.Id} does not appear in the Task Dependency Graph.");
        }
    }

    private int? Wave(string id) => _waveOf.TryGetValue(id, out var w) ? w : null;
}
