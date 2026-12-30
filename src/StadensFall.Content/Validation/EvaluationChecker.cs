using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Content.Validation;

/// <summary>
/// The structural checks of the minimal protected scenario-rule model of the Case_Evaluator (task 2.28, OD-09, contracts 3.12) for one mystery package: the kinds
/// <c>evidence_item</c>, <c>origin_dependency</c> and <c>case_evaluation</c>. They are checks of shape and consistency, and they decide nothing about the case: the correct suspect,
/// the evidence mappings, the combinations and the counter-evidence are scenario data. Reference existence and kind are the reference layer's, and a failure there suppresses only the
/// checks that need the target (contracts 6). The diagnostic codes SFC-SCEN-030 to SFC-SCEN-035 are approved (Owner, 2026-12-30).
/// <para>
/// Checks 8 (a counter-free realisation of every combination, the solvability class of R28.11, Property 34) and 12 (a requirement with a single supporting item and no alternative
/// route, a warning) are scheduled to task 8.4. Check 11 (feedback notes) is the reference layer's <c>text_ref</c> resolution here, and the spoiler review of the note text is task 8.4.
/// </para>
/// </summary>
internal static class EvaluationChecker
{
    private static readonly string[] Kinds = ["evidence_item", "origin_dependency", "case_evaluation"];

    public static void Check(ReferenceContext references, LoadedPackage package, DiagnosticCollector sink)
    {
        var definitions = package.Definitions.Where(d => Array.IndexOf(Kinds, d.Kind) >= 0).ToList();
        if (definitions.Count == 0)
        {
            return;
        }

        DiagnosticLocation Where(LoadedDefinition d, string pointer = "") =>
            new(package.Manifest.PackageId.Value, package.Manifest.Revision, d.File, d.Pointer + pointer, d.Id.Value);

        void Invalid(LoadedDefinition d, string pointer, string message) => sink.Add(Diagnostic.Create(DiagnosticCodes.ScenEvaluationInvalid, message, Where(d, pointer)));

        // 2. Placement (design D14): the protected scenario rules live under a protected entry point of a mystery package, reusing SFC-SCEN-006.
        foreach (var definition in definitions)
        {
            if (!(definition.File.StartsWith("protected/", StringComparison.Ordinal) && package.Manifest.PackageType == PackageType.Mystery))
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenProtectedPlacement,
                    $"The {definition.Kind} '{definition.Id}' is in '{definition.File}'. Protected scenario rules live under a protected entry point of a mystery package, with their own access path (design D14, contracts 3.12).",
                    Where(definition)));
            }
        }

        var items = definitions.Where(d => d.Kind == "evidence_item").ToList();
        var dependencies = definitions.Where(d => d.Kind == "origin_dependency").ToList();
        var evaluations = definitions.Where(d => d.Kind == "case_evaluation").ToList();
        var itemsValid = true;

        // Evidence items.
        var itemIds = items.Select(i => i.Id.Value).ToHashSet(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var relations = (item.Body.GetArray("relations")?.Items.OfType<ContentJsonObject>() ?? []).ToList();
            var seen = new HashSet<(string, string)>();
            for (var i = 0; i < relations.Count; i++)
            {
                var proposition = relations[i].GetString("proposition") ?? string.Empty;
                var polarity = relations[i].GetString("polarity") ?? string.Empty;
                if (!seen.Add((proposition, polarity)))
                {
                    Invalid(item, $"/relations/{i}", $"Evidence item '{item.Id}' states '{polarity}' for '{proposition}' twice.");
                    itemsValid = false;
                }
                else if ((polarity == "supports" && seen.Contains((proposition, "contradicts"))) || (polarity == "contradicts" && seen.Contains((proposition, "supports"))))
                {
                    Invalid(item, $"/relations/{i}", $"Evidence item '{item.Id}' both supports and contradicts '{proposition}'. One item says one thing about a proposition.");
                    itemsValid = false;
                }
            }

            if (item.Body.GetArray("derived_from")?.Items.OfType<ContentJsonString>().Any(s => s.Value == item.Id.Value) == true)
            {
                Invalid(item, "/derived_from", $"Evidence item '{item.Id}' is derived from itself.");
                itemsValid = false;
            }

            if (item.Body.GetString("area") is not null && item.Body.GetObject("origin")?.GetString("archive_entry") is not null)
            {
                Invalid(item, "/area", $"Evidence item '{item.Id}' names a capture area but its origin is an archive entry. An acquired archive record has no capture area, so the item could never be contained.");
                itemsValid = false;
            }

            if (item.Body.GetArray("derived_from")?.Items.OfType<ContentJsonString>().Any(s => !itemIds.Contains(s.Value)) == true)
            {
                itemsValid = false; // an unresolved or wrongly typed derivation is reported by the reference layer
            }
        }

        // 6. Derivation and dependency are acyclic.
        foreach (var item in items.Where(i => ReachesItself(i.Id.Value, items)))
        {
            sink.Add(Diagnostic.Create(DiagnosticCodes.ScenEvaluationDerivationCycle, $"Evidence item '{item.Id}' is derived from itself through other items.", Where(item, "/derived_from")));
            itemsValid = false;
        }

        var seenDependencies = new HashSet<string>(StringComparer.Ordinal);
        var dependencyEdges = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var dependency in dependencies)
        {
            var origin = OriginKey(dependency.Body.GetObject("origin"));
            var dependsOn = OriginKey(dependency.Body.GetObject("depends_on"));
            if (origin is null || dependsOn is null)
            {
                itemsValid = false;
                continue;
            }

            if (origin == dependsOn)
            {
                Invalid(dependency, "/depends_on", $"The origin dependency '{dependency.Id}' makes an origin depend on itself.");
                itemsValid = false;
            }
            else if (!seenDependencies.Add(origin))
            {
                Invalid(dependency, "/origin", $"The origin of '{dependency.Id}' already depends on another origin. Declare one dependency per origin.");
                itemsValid = false;
            }
            else
            {
                dependencyEdges[origin] = dependsOn;
            }
        }

        foreach (var dependency in dependencies)
        {
            var origin = OriginKey(dependency.Body.GetObject("origin"));
            if (origin is not null && dependencyEdges.ContainsKey(origin) && ChainCycles(origin, dependencyEdges))
            {
                sink.Add(Diagnostic.Create(DiagnosticCodes.ScenEvaluationDerivationCycle, $"The origin dependency '{dependency.Id}' is part of a cycle of dependencies or leads into one.", Where(dependency, "/depends_on")));
                itemsValid = false;
            }
        }

        // Case evaluation: scope (check 2), shape (checks 4 and 5), then the checks that need a readable model (7, 9, 10).
        var perMystery = new Dictionary<string, LoadedDefinition>(StringComparer.Ordinal);
        foreach (var evaluation in evaluations)
        {
            var body = evaluation.Body;
            var evaluationValid = true;
            if (body.GetString("mystery") is { } mysteryId)
            {
                if (references.Find(mysteryId) is { Kind: "mystery" } mystery
                    && !mystery.Sources.Any(s => s.PackageId == package.Manifest.PackageId.Value && s.Revision == package.Manifest.Revision))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenEvaluationScope,
                        $"The case evaluation '{evaluation.Id}' is for mystery '{mysteryId}', which is not defined in this mystery package. An evaluation lives in the package of its mystery (contracts 3.12).",
                        Where(evaluation, "/mystery")));
                    evaluationValid = false;
                }

                if (!perMystery.TryAdd(mysteryId, evaluation))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenEvaluationScope,
                        $"Mystery '{mysteryId}' has more than one case evaluation ('{perMystery[mysteryId].Id}' and '{evaluation.Id}'). A mystery has exactly one (contracts 3.12).",
                        Where(evaluation, "/mystery"),
                        [new RelatedLocation("first_evaluation", Where(perMystery[mysteryId]))]));
                    evaluationValid = false;
                }
            }

            evaluationValid &= CheckShape(evaluation, Invalid);
            if (!(evaluationValid && itemsValid))
            {
                continue;
            }

            var rules = ScenarioRulesReader.TryRead(
                package,
                id => references.Find(id) is { } found && EntityKindNames.TryParse(found.Kind, out var kind) ? (EntityKind?)kind : null);
            if (rules is null)
            {
                continue; // a reference that does not resolve is the reference layer's finding
            }

            CheckAttainable(evaluation, rules, Where, sink);
            CheckDeadRules(evaluation, rules, Where, sink);
            CheckOracle(evaluation, rules, Where, sink);
        }
    }

    private static string? OriginKey(ContentJsonObject? origin) =>
        origin?.GetString("source") is { } source ? "source|" + source
        : origin?.GetString("archive_entry") is { } entry ? "archive|" + entry
        : null;

    private static bool ChainCycles(string start, Dictionary<string, string> edges)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { start };
        var current = start;
        while (edges.TryGetValue(current, out var next))
        {
            if (!seen.Add(next))
            {
                return true;
            }

            current = next;
        }

        return false;
    }

    /// <summary>True when the derivation graph leads from the item back to itself through other items (a direct self-derivation is reported as invalid, not as a cycle).</summary>
    private static bool ReachesItself(string start, IReadOnlyList<LoadedDefinition> items)
    {
        var byId = items.ToDictionary(i => i.Id.Value, StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>(DerivedFrom(byId, start).Where(d => d != start));
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current == start)
            {
                return true;
            }

            if (visited.Add(current))
            {
                foreach (var next in DerivedFrom(byId, current))
                {
                    stack.Push(next);
                }
            }
        }

        return false;
    }

    private static IEnumerable<string> DerivedFrom(Dictionary<string, LoadedDefinition> byId, string id) =>
        byId.TryGetValue(id, out var definition) ? definition.Body.GetArray("derived_from")?.Items.OfType<ContentJsonString>().Select(s => s.Value) ?? [] : [];

    /// <summary>Identifier, requirement, independent_of and rule consistency of one evaluation (checks 4 and 5). Returns false when something was reported.</summary>
    private static bool CheckShape(LoadedDefinition evaluation, Action<LoadedDefinition, string, string> invalid)
    {
        var ok = true;
        var body = evaluation.Body;
        var combinationIds = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var (list, name) in new[] { (body.GetArray("combinations"), "combinations"), (body.GetArray("supplementation"), "supplementation") })
        {
            var entries = (list?.Items.OfType<ContentJsonObject>() ?? []).ToList();
            for (var c = 0; c < entries.Count; c++)
            {
                var id = entries[c].GetString("id") ?? string.Empty;
                var requirements = (entries[c].GetArray("requires")?.Items.OfType<ContentJsonObject>() ?? []).ToList();
                var requirementIds = requirements.Select(r => r.GetString("id") ?? string.Empty).ToList();
                if (combinationIds.ContainsKey(id))
                {
                    invalid(evaluation, $"/{name}/{c}/id", $"The combination identifier '{id}' is used twice in case evaluation '{evaluation.Id}'. Sufficient and supplementation combinations share one identifier space.");
                    ok = false;
                    continue;
                }

                combinationIds[id] = [.. requirementIds];
                if (requirementIds.Distinct(StringComparer.Ordinal).Count() != requirementIds.Count)
                {
                    invalid(evaluation, $"/{name}/{c}/requires", $"Combination '{id}' reuses a requirement identifier.");
                    ok = false;
                }

                for (var r = 0; r < requirements.Count; r++)
                {
                    foreach (var other in requirements[r].GetArray("independent_of")?.Items.OfType<ContentJsonString>() ?? [])
                    {
                        if (other.Value == requirementIds[r] || !requirementIds.Contains(other.Value))
                        {
                            invalid(evaluation, $"/{name}/{c}/requires/{r}/independent_of", $"Requirement '{requirementIds[r]}' of combination '{id}' names itself or a requirement that is not in the same combination in independent_of.");
                            ok = false;
                        }
                    }
                }
            }
        }

        var ruleIds = new HashSet<string>(StringComparer.Ordinal);
        var rules = (body.GetArray("counter_evidence")?.Items.OfType<ContentJsonObject>() ?? []).ToList();
        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            if (!ruleIds.Add(rule.GetString("id") ?? string.Empty))
            {
                invalid(evaluation, $"/counter_evidence/{i}/id", $"The counter-evidence rule identifier '{rule.GetString("id")}' is used twice.");
                ok = false;
            }

            var trigger = rule.GetObject("trigger");
            if (trigger?.GetObject("proposition_pattern") is null && trigger?.GetObject("origin_pattern") is null)
            {
                invalid(evaluation, $"/counter_evidence/{i}/trigger", $"Rule '{rule.GetString("id")}' has an empty trigger. Name a proposition pattern, an origin pattern or both.");
                ok = false;
            }

            foreach (var (pattern, name) in new[] { (trigger?.GetObject("proposition_pattern"), "proposition_pattern"), (trigger?.GetObject("origin_pattern"), "origin_pattern") })
            {
                if (pattern?.GetString("polarity") == "supports")
                {
                    invalid(evaluation, $"/counter_evidence/{i}/trigger/{name}/polarity", $"Rule '{rule.GetString("id")}' triggers on supporting information. The polarity of a trigger is contradicts or qualifies.");
                    ok = false;
                }
            }

            var target = rule.GetObject("target");
            var defeat = rule.GetString("effect") == "defeat";
            var targetsSubmission = target?.Get("submission") is not null;
            if (defeat != targetsSubmission)
            {
                invalid(evaluation, $"/counter_evidence/{i}/effect", $"Rule '{rule.GetString("id")}': defeat targets the submission, and weaken targets combinations or one requirement.");
                ok = false;
            }

            foreach (var name in target?.GetArray("combinations")?.Items.OfType<ContentJsonString>().Select(s => s.Value) ?? [])
            {
                if (!combinationIds.ContainsKey(name))
                {
                    invalid(evaluation, $"/counter_evidence/{i}/target/combinations", $"Rule '{rule.GetString("id")}' targets '{name}', which is not a combination of this evaluation.");
                    ok = false;
                }
            }

            if (target?.GetObject("requirement") is { } requirement
                && !(requirement.GetString("combination") is { } combination && combinationIds.TryGetValue(combination, out var known) && known.Contains(requirement.GetString("requirement") ?? string.Empty)))
            {
                invalid(evaluation, $"/counter_evidence/{i}/target/requirement", $"Rule '{rule.GetString("id")}' targets a requirement that is not in this evaluation.");
                ok = false;
            }
        }

        var noteIds = new HashSet<string>(StringComparer.Ordinal);
        var notes = (body.GetArray("feedback_notes")?.Items.OfType<ContentJsonObject>() ?? []).ToList();
        for (var i = 0; i < notes.Count; i++)
        {
            if (!noteIds.Add(notes[i].GetString("id") ?? string.Empty))
            {
                invalid(evaluation, $"/feedback_notes/{i}/id", $"The feedback note identifier '{notes[i].GetString("id")}' is used twice.");
                ok = false;
            }
        }

        return ok;
    }

    /// <summary>Check 7 (structural part): every requirement and every combination can be satisfied by the authored items. Whether a counter-free realisation exists is task 8.4.</summary>
    private static void CheckAttainable(LoadedDefinition evaluation, ScenarioRules rules, Func<LoadedDefinition, string, DiagnosticLocation> where, DiagnosticCollector sink)
    {
        foreach (var (list, name) in new[] { (rules.Combinations, "combinations"), (rules.Supplementation, "supplementation") })
        {
            foreach (var combination in list)
            {
                var index = IndexOf(evaluation.Body.GetArray(name), combination.Id);
                var reportedRequirement = false;
                foreach (var requirement in combination.Requires)
                {
                    if (!rules.Items.Any(item => item.Relations.Any(r =>
                            r.Polarity == StadensFall.Core.Information.RelationKind.Supports && r.Proposition.Equals(requirement.Proposition) && r.Strength >= requirement.MinStrength)))
                    {
                        var at = IndexOf(evaluation.Body.GetArray(name)?.Items.OfType<ContentJsonObject>().ElementAtOrDefault(index)?.GetArray("requires"), requirement.Id);
                        sink.Add(Diagnostic.Create(
                            DiagnosticCodes.ScenEvaluationUnattainable,
                            $"Requirement '{requirement.Id}' of combination '{combination.Id}' needs support for '{requirement.Proposition}' at least at {(requirement.MinStrength == EvidenceStrength.Strong ? "strong" : "indication")} level, and no authored evidence item gives it.",
                            where(evaluation, $"/{name}/{index}/requires/{at}")));
                        reportedRequirement = true;
                    }
                }

                if (!reportedRequirement && !CaseEvaluator.CanBeSatisfied(combination, rules))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenEvaluationUnattainable,
                        $"Combination '{combination.Id}' cannot be satisfied by any choice of authored evidence items. Its independent_of constraints need items of different root origins that do not exist.",
                        where(evaluation, $"/{name}/{index}")));
                }
            }
        }
    }

    private static void CheckDeadRules(LoadedDefinition evaluation, ScenarioRules rules, Func<LoadedDefinition, string, DiagnosticLocation> where, DiagnosticCollector sink)
    {
        foreach (var rule in rules.CounterEvidence.Where(r => !CaseEvaluator.CanBeTriggered(r, rules)))
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.ScenEvaluationDeadRule,
                $"Counter-evidence rule '{rule.Id}' can never be triggered: no authored evidence item matches its trigger.",
                where(evaluation, $"/counter_evidence/{IndexOf(evaluation.Body.GetArray("counter_evidence"), rule.Id)}/trigger")));
        }
    }

    /// <summary>
    /// Check 10 (interpretation (c), severity error, approved 2026-12-30; a structural safeguard, not a complete guarantee, see contracts 3.12 and task 8.4): when every supplementation combination applies only to the correct suspect, a request for supplementation would
    /// reveal that the suspect is correct, which OD-09 decision 1 forbids. An evaluation without supplementation combinations has no such oracle.
    /// </summary>
    private static void CheckOracle(LoadedDefinition evaluation, ScenarioRules rules, Func<LoadedDefinition, string, DiagnosticLocation> where, DiagnosticCollector sink)
    {
        if (rules.Supplementation.Length > 0 && rules.Supplementation.All(c => c.Suspects is { } suspects && suspects.All(s => s.Equals(rules.Suspect))))
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.ScenEvaluationCorrectnessOracle,
                $"Every supplementation combination of case evaluation '{evaluation.Id}' applies only to the correct suspect, so a request for supplementation would tell the Player that the suspect is correct. Let at least one apply to another person or to any suspect (OD-09 decision 1).",
                where(evaluation, "/supplementation")));
        }
    }

    private static int IndexOf(ContentJsonArray? array, string id)
    {
        var entries = (array?.Items.OfType<ContentJsonObject>() ?? []).ToList();
        var index = entries.FindIndex(o => o.GetString("id") == id);
        return index < 0 ? 0 : index;
    }
}
