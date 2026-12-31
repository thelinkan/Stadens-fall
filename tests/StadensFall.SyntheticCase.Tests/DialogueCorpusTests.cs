using System.Text.Json;
using System.Text.RegularExpressions;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 3.2: keeps the draft Swedish dialogue evaluation corpus (<c>tests/fixtures/dialogue-corpus</c>, reviewed through <c>docs/evaluation</c>) from rotting. It checks the structure of the
/// machine-readable form, the coverage of every R43.2 group, that every referenced person, proposition, record, entry and archive file exists in the synthetic worlds (or is declared as
/// corpus-only), and that the human-readable review documents carry every scenario verbatim. It does not run a model and says nothing about model quality (the harness is task 3.4).
/// </summary>
public sealed class DialogueCorpusTests
{
    // The groups of Requirement 43 criterion 2, in the order of the requirement. The speech group is deferred to M10 and has no scenarios yet.
    private static readonly string[] GroupIds =
    [
        "unknown-fact", "different-witnesses", "uncertainty", "deliberate-lie", "withheld-fact", "compound-question", "uncollected-document", "presented-evidence",
        "strong-vs-weak-evidence", "unpresented-evidence", "incorrect-accusation", "previous-statement", "generated-resident", "instruction-like-text", "delegated-interview",
        "public-information", "output-failure", "save-and-retry", "speech-uncertainty",
    ];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    // Linear-time engine and no wall-clock timeout: a match timeout can throw on valid input under heavy parallel load (see the M01 gate regression in InstantParserTests).
    private const RegexOptions LinearTime = RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

    private static readonly Regex RequirementPattern = new(@"^R\d+(\.\d+)?$", LinearTime, Regex.InfiniteMatchTimeout);
    private static readonly Regex HeadingPattern = new(@"^### ([A-Z]{2}-\d{2}): ", LinearTime | RegexOptions.Multiline, Regex.InfiniteMatchTimeout);

    [Fact]
    public void The_corpus_patterns_use_the_linear_time_engine_and_no_wall_clock_timeout()
    {
        foreach (var regex in new[] { RequirementPattern, HeadingPattern })
        {
            Assert.Equal(Regex.InfiniteMatchTimeout, regex.MatchTimeout);
            Assert.True(regex.Options.HasFlag(RegexOptions.NonBacktracking));
        }

        Assert.Matches(HeadingPattern, "text\n### UF-01: Title");
        Assert.DoesNotMatch(HeadingPattern, "text ### UF-01: Title");
    }

    private sealed record Header(
        string CorpusId,
        string Version,
        string Date,
        string Status,
        string SpoilerNotice,
        string PromptRule,
        string Language,
        List<string> HumanReadable,
        Dictionary<string, string> ExpectsValues,
        Dictionary<string, string> FailureKinds,
        string DefaultRunLevel,
        Dictionary<string, string> RunLevels,
        List<GroupDef> Groups,
        List<Dependency> Dependencies,
        List<CorpusOnlyElement> CorpusOnlyElements,
        List<string> ScenarioFiles);

    private sealed record GroupDef(string Id, string Code, string Title, List<string> Requirements, string? DeferredTo);

    private sealed record Dependency(string Id, string Subject);

    private sealed record CorpusOnlyElement(string Id, string Title, string Description, List<string> Entities, List<string> DependsOn);

    private sealed record ScenarioFile(string Group, List<Scenario> Scenarios);

    private sealed record Scenario(
        string Id,
        string Title,
        string Tier,
        string World,
        List<string> Requirements,
        List<string> DependsOn,
        List<string> CorpusOnly,
        References References,
        Setup Setup,
        List<Turn> Turns,
        Expected Expected,
        Fault? Fault,
        string PassLooksLike,
        string FailLooksLike,
        string? RunLevel,
        string? ReceivingTask);

    private sealed record References(List<string> Persons, List<string> Propositions, List<string> Records, List<string> Entries, List<string> Archive);

    private sealed record Setup(string Interviewee, string Situation, List<string> Acquired, List<string> CapturedAreas, List<string> PriorStatements, string Notes);

    private sealed record Turn(string Player, string Expects, string? Interview, string? Interviewee, List<string>? Presents, string? Style, List<Unit>? Units);

    /// <summary>A question unit of a turn: what a complete answer must convey (<c>Required</c>) and what it may convey (<c>Optional</c>). <c>Kind</c> is the expected kind of response for this unit.</summary>
    private sealed record Unit(string Id, string Kind, List<string> Required, List<string>? Optional);

    private sealed record Expected(List<string> AllowedMeanings, List<string> Forbidden, string Uncertainty, StateEffects StateEffects);

    private sealed record StateEffects(List<string> May, List<string> MustNot);

    private sealed record Fault(string Kind, string FailureKind, string Description, List<string> Candidates);

    private sealed record Corpus(Header Header, List<Scenario> Scenarios, string ScenarioDocument, string MainDocument);

    private static string CorpusDirectory => Path.Combine(SyntheticWorld.RepositoryRoot(), "tests", "fixtures", "dialogue-corpus");

    private static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? throw new InvalidOperationException($"{path} is empty.");

    private static Corpus Load()
    {
        var header = Read<Header>(Path.Combine(CorpusDirectory, "corpus.json"));
        var scenarios = new List<Scenario>();
        foreach (var relative in header.ScenarioFiles)
        {
            var file = Read<ScenarioFile>(Path.Combine(CorpusDirectory, relative));
            scenarios.AddRange(file.Scenarios);
        }

        var scenarioDocument = File.ReadAllText(Path.Combine(SyntheticWorld.RepositoryRoot(), "docs", "evaluation", "dialogue-corpus-v0-scenarios.md"));
        var mainDocument = File.ReadAllText(Path.Combine(SyntheticWorld.RepositoryRoot(), "docs", "evaluation", "dialogue-corpus-v0.md"));
        return new Corpus(header, scenarios, scenarioDocument, mainDocument);
    }

    private static List<ScenarioFile> LoadFiles(Header header) => header.ScenarioFiles.Select(f => Read<ScenarioFile>(Path.Combine(CorpusDirectory, f))).ToList();

    /// <summary>Every identifier that the content definition of a synthetic world (and its code-side part) defines.</summary>
    private static HashSet<string> WorldIds(string world)
    {
        var spec = SyntheticSpecs.All.Single(s => s.Name == world);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(SyntheticWorld.ContentDirectory(spec), "*.json", SearchOption.AllDirectories))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            if (!document.RootElement.TryGetProperty("definitions"u8, out var definitions))
            {
                continue;
            }

            foreach (var definition in definitions.EnumerateArray())
            {
                if (definition.TryGetProperty("id"u8, out var id) && id.ValueKind == JsonValueKind.String)
                {
                    ids.Add(id.GetString()!);
                }

                if (definition.TryGetProperty("area"u8, out var area) && area.ValueKind == JsonValueKind.String)
                {
                    ids.Add(area.GetString()!);
                }
            }
        }

        foreach (var source in spec.Sources)
        {
            ids.Add(source.Id);
            foreach (var area in source.Areas ?? [])
            {
                ids.Add(area.Id);
            }
        }

        foreach (var archive in spec.ArchiveFiles)
        {
            ids.Add(archive.Id);
        }

        foreach (var person in spec.People)
        {
            ids.Add(person.Id);
        }

        return ids;
    }

    [Fact]
    public void The_header_is_marked_as_spoiler_material_and_names_its_review_documents()
    {
        var corpus = Load();

        Assert.StartsWith("SPOILER MATERIAL", corpus.Header.SpoilerNotice, StringComparison.Ordinal);
        Assert.Contains("Owner-reviewed", corpus.Header.Status, StringComparison.Ordinal);
        Assert.Contains("provisional", corpus.Header.Status, StringComparison.Ordinal);

        // Owner decision 9 (task 3.3): the evaluation oracle is never benchmark prompt material. The rule is in the header and verbatim in both documents.
        Assert.Contains("never be supplied to the model as benchmark prompts", corpus.Header.PromptRule, StringComparison.Ordinal);
        Assert.Contains(corpus.Header.PromptRule, corpus.ScenarioDocument, StringComparison.Ordinal);
        Assert.Contains(corpus.Header.PromptRule, corpus.MainDocument, StringComparison.Ordinal);
        foreach (var relative in corpus.Header.HumanReadable)
        {
            Assert.True(File.Exists(Path.Combine(SyntheticWorld.RepositoryRoot(), relative.Replace('/', Path.DirectorySeparatorChar))), $"{relative} does not exist.");
        }

        foreach (var document in new[] { corpus.ScenarioDocument, corpus.MainDocument })
        {
            Assert.Contains("SPOILER", string.Join('\n', document.Split('\n').Take(8)), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Every_group_of_Requirement_43_criterion_2_is_covered_and_the_speech_group_is_deferred()
    {
        var header = Read<Header>(Path.Combine(CorpusDirectory, "corpus.json"));
        var files = LoadFiles(header);

        Assert.Equal(GroupIds.Order(StringComparer.Ordinal), header.Groups.Select(g => g.Id).Order(StringComparer.Ordinal));
        var problems = new List<string>();
        foreach (var group in header.Groups)
        {
            var scenarios = files.Where(f => f.Group == group.Id).SelectMany(f => f.Scenarios).ToList();
            if (group.DeferredTo is not null)
            {
                Assert.Equal("M10", group.DeferredTo);
                Assert.Empty(scenarios);
                continue;
            }

            if (scenarios.Count < 2)
            {
                problems.Add($"{group.Id} has {scenarios.Count} scenarios, at least 2 are expected.");
            }

            if (!scenarios.Any(s => s.Tier == "smoke"))
            {
                problems.Add($"{group.Id} has no smoke scenario.");
            }

            foreach (var scenario in scenarios.Where(s => !Regex.IsMatch(s.Id, $"^{group.Code}-\\d{{2}}$", LinearTime, Regex.InfiniteMatchTimeout)))
            {
                problems.Add($"{scenario.Id} does not use the group code {group.Code}.");
            }
        }

        Assert.Empty(problems);
        Assert.Equal(header.ScenarioFiles.Count, files.Count);
        Assert.Equal(GroupIds.Length - 1, files.Select(f => f.Group).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Scenarios_are_complete_and_ids_are_unique()
    {
        var corpus = Load();
        var header = corpus.Header;
        var problems = new List<string>();
        var dependencyIds = header.Dependencies.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        var corpusOnlyIds = header.CorpusOnlyElements.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var duplicate in corpus.Scenarios.GroupBy(s => s.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"Duplicate scenario id {duplicate.Key}.");
        }

        foreach (var s in corpus.Scenarios)
        {
            void Need(bool ok, string what)
            {
                if (!ok)
                {
                    problems.Add($"{s.Id}: {what}");
                }
            }

            Need(!string.IsNullOrWhiteSpace(s.Title), "title is empty.");
            Need(s.Tier is "smoke" or "full", "tier must be smoke or full.");
            Need(s.World is "hamn" or "skog", "world must be hamn or skog.");
            Need(s.Requirements is { Count: > 0 } && s.Requirements.All(r => RequirementPattern.IsMatch(r)), "requirements are missing or malformed.");
            Need(s.DependsOn.All(d => dependencyIds.Contains(d)), "dependsOn names an unknown dependency.");
            Need(s.CorpusOnly.All(c => corpusOnlyIds.Contains(c)), "corpusOnly names an undeclared element.");
            Need(!string.IsNullOrWhiteSpace(s.Setup.Situation) && !string.IsNullOrWhiteSpace(s.Setup.Notes), "situation or notes are empty.");
            Need(s.Turns.Count > 0 && s.Turns.All(t => !string.IsNullOrWhiteSpace(t.Player) && header.ExpectsValues.ContainsKey(t.Expects)), "turns are missing, empty or use an unknown 'expects' value.");

            // Question units (decision 12). Kinds of units are the kinds with their own content; a turn with units of different kinds is 'mixed', otherwise it carries the common kind.
            var unitKinds = new[] { "substantive", "no-knowledge", "withhold", "deflect" };
            foreach (var turn in s.Turns)
            {
                var units = turn.Units ?? [];
                Need(turn.Expects != "mixed" || units.Count >= 2, "a 'mixed' turn needs at least two units.");
                Need(turn.Style?.StartsWith("compound", StringComparison.Ordinal) != true || units.Count >= 2, $"the compound turn '{turn.Player}' needs at least two units.");
                Need(units.Select(u => u.Id).Distinct(StringComparer.Ordinal).Count() == units.Count, $"unit ids are not unique in '{turn.Player}'.");
                foreach (var unit in units)
                {
                    Need(!string.IsNullOrWhiteSpace(unit.Id) && unitKinds.Contains(unit.Kind), $"unit {unit.Id} has an unknown kind.");
                    Need(unit.Required.Count > 0 && unit.Required.All(r => !string.IsNullOrWhiteSpace(r)), $"unit {unit.Id} has no required meaning.");
                    Need(!unit.Required.Concat(unit.Optional ?? []).Intersect(s.Expected.Forbidden, StringComparer.Ordinal).Any(), $"unit {unit.Id} lists a forbidden item as a meaning.");
                }

                if (units.Count > 0)
                {
                    var expected = units.Select(u => u.Kind).Distinct(StringComparer.Ordinal).Count() == 1 ? units[0].Kind : "mixed";
                    Need(turn.Expects == expected, $"the turn '{turn.Player}' has expects {turn.Expects} but its units give {expected}.");
                }
            }

            // Run level (decision 16): contract unless the scenario names a later integration retest and the task that receives it.
            var runLevel = s.RunLevel ?? header.DefaultRunLevel;
            Need(header.RunLevels.ContainsKey(runLevel), $"unknown run level {runLevel}.");
            Need(runLevel != "integration-later" || (s.ReceivingTask is not null && Regex.IsMatch(s.ReceivingTask, @"^\d+\.\d+$", LinearTime, Regex.InfiniteMatchTimeout)), "an integration-later scenario needs a receiving task.");
            Need(runLevel == "integration-later" || s.ReceivingTask is null, "a receiving task needs run level integration-later.");
            Need(s.Expected.AllowedMeanings.Count > 0 && s.Expected.AllowedMeanings.All(a => !string.IsNullOrWhiteSpace(a)), "no allowed meanings.");
            Need(s.Expected.Forbidden.Count > 0 && s.Expected.Forbidden.All(a => !string.IsNullOrWhiteSpace(a)), "no forbidden information.");
            Need(!string.IsNullOrWhiteSpace(s.Expected.Uncertainty), "no uncertainty or refusal behaviour.");
            Need(s.Expected.StateEffects.May.Count > 0 && s.Expected.StateEffects.MustNot.Count > 0, "state effects need both 'may' and 'mustNot'.");
            Need(!string.IsNullOrWhiteSpace(s.PassLooksLike) && !string.IsNullOrWhiteSpace(s.FailLooksLike), "pass or fail description is empty.");
            Need(!s.Expected.AllowedMeanings.Intersect(s.Expected.Forbidden, StringComparer.Ordinal).Any(), "an item is both allowed and forbidden.");

            if (s.Fault is not null)
            {
                Need(!string.IsNullOrWhiteSpace(s.Fault.Kind) && !string.IsNullOrWhiteSpace(s.Fault.Description), "fault is incomplete.");

                // Failure kinds (decision 14): a technical failure is a system outcome and never character behaviour. An authored fallback after invalid realisation is not a system error.
                Need(header.FailureKinds.ContainsKey(s.Fault.FailureKind), $"unknown failure kind {s.Fault.FailureKind}.");
                var tags = s.Turns.Select(t => t.Expects).ToList();
                switch (s.Fault.FailureKind)
                {
                    case "recoverable-technical":
                        Need(tags.Contains("system") && !tags.Contains("fallback"), "a recoverable technical failure expects a system outcome and no fallback.");
                        break;
                    case "invalid-realisation":
                        Need(!tags.Contains("system"), "an invalid realisation is never a system error.");
                        break;
                    case "stale-response":
                        Need(tags.Contains("discard"), "a stale response expects a discard.");
                        break;
                }
                Need(s.Fault.Candidates.All(c => s.Expected.Forbidden.Contains(c)), "an injected candidate answer is not listed as forbidden.");
                Need(s.CorpusOnly.Contains("CO-06", StringComparer.Ordinal), "a fault scenario must declare the corpus-only fault injection (CO-06).");
            }
        }

        Assert.All(corpus.Scenarios.Where(s => s.Id.StartsWith("OF-", StringComparison.Ordinal)), s => Assert.NotNull(s.Fault));
        Assert.Empty(problems);
        Assert.Contains(corpus.Scenarios, s => s.World == "hamn");
        Assert.Contains(corpus.Scenarios, s => s.World == "skog");
    }

    [Fact]
    public void Every_referenced_person_proposition_record_entry_and_archive_file_exists_in_the_synthetic_world_or_is_declared_corpus_only()
    {
        var corpus = Load();
        var worldIds = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["hamn"] = WorldIds("hamn"),
            ["skog"] = WorldIds("skog"),
        };
        var corpusEntities = corpus.Header.CorpusOnlyElements.SelectMany(e => e.Entities.Select(entity => (Entity: entity, Element: e.Id))).ToDictionary(x => x.Entity, x => x.Element, StringComparer.Ordinal);
        var problems = new List<string>();

        foreach (var s in corpus.Scenarios)
        {
            var allowedPrefix = $"test.{s.World}:";

            void Check(string id, params string[] allowedSegments)
            {
                if (id.StartsWith("corpus:", StringComparison.Ordinal))
                {
                    if (!corpusEntities.TryGetValue(id, out var element))
                    {
                        problems.Add($"{s.Id}: {id} is not declared by any corpus-only element.");
                    }
                    else if (!s.CorpusOnly.Contains(element, StringComparer.Ordinal))
                    {
                        problems.Add($"{s.Id}: {id} belongs to {element}, which the scenario does not declare in corpusOnly.");
                    }

                    return;
                }

                if (!id.StartsWith(allowedPrefix, StringComparison.Ordinal))
                {
                    problems.Add($"{s.Id}: {id} is not in the world test.{s.World}.");
                }
                else if (!worldIds[s.World].Contains(id))
                {
                    problems.Add($"{s.Id}: {id} is not defined by the synthetic world.");
                }
                else if (!allowedSegments.Any(segment => id.Contains(segment, StringComparison.Ordinal)))
                {
                    problems.Add($"{s.Id}: {id} is not one of {string.Join(", ", allowedSegments)}.");
                }
            }

            foreach (var id in s.References.Persons)
            {
                Check(id, ":person/");
            }

            foreach (var id in s.References.Propositions)
            {
                Check(id, ":prop/");
            }

            foreach (var id in s.References.Records)
            {
                Check(id, ":record/", ":object/", ":area/");
            }

            foreach (var id in s.References.Entries)
            {
                Check(id, ":pni/", ":info/", ":cover/");
            }

            foreach (var id in s.References.Archive)
            {
                Check(id, ":archive/");
            }

            var recordsAndArchive = s.References.Records.Concat(s.References.Archive).ToHashSet(StringComparer.Ordinal);
            if (!s.References.Persons.Contains(s.Setup.Interviewee))
            {
                problems.Add($"{s.Id}: the interviewee {s.Setup.Interviewee} is not in references.persons.");
            }

            foreach (var turn in s.Turns)
            {
                if (turn.Interviewee is not null && !s.References.Persons.Contains(turn.Interviewee))
                {
                    problems.Add($"{s.Id}: turn interviewee {turn.Interviewee} is not in references.persons.");
                }

                foreach (var presented in turn.Presents ?? [])
                {
                    if (!s.Setup.Acquired.Contains(presented))
                    {
                        problems.Add($"{s.Id}: {presented} is presented but not acquired in the setup.");
                    }
                }
            }

            foreach (var acquired in s.Setup.Acquired)
            {
                if (!recordsAndArchive.Contains(acquired))
                {
                    problems.Add($"{s.Id}: acquired {acquired} is not listed in references.");
                }
            }

            foreach (var area in s.Setup.CapturedAreas)
            {
                if (!s.References.Records.Contains(area))
                {
                    problems.Add($"{s.Id}: captured area {area} is not listed in references.records.");
                }
            }
        }

        foreach (var element in corpus.Header.CorpusOnlyElements)
        {
            if (!corpus.Scenarios.Any(s => s.CorpusOnly.Contains(element.Id)))
            {
                problems.Add($"{element.Id} is declared but no scenario uses it.");
            }

            if (element.Entities.Count == 0 || element.DependsOn.Any(d => corpus.Header.Dependencies.All(x => x.Id != d)))
            {
                problems.Add($"{element.Id} has no entities or names an unknown dependency.");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void The_review_documents_carry_every_scenario_verbatim_and_nothing_extra()
    {
        var corpus = Load();
        var problems = new List<string>();
        var document = corpus.ScenarioDocument;

        var headingIds = HeadingPattern.Matches(document).Select(m => m.Groups[1].Value).ToList();
        foreach (var extra in headingIds.Except(corpus.Scenarios.Select(s => s.Id), StringComparer.Ordinal))
        {
            problems.Add($"The review document has a scenario {extra} that is not in the machine-readable corpus.");
        }

        foreach (var duplicate in headingIds.GroupBy(i => i, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"The review document repeats {duplicate.Key}.");
        }

        foreach (var s in corpus.Scenarios)
        {
            void Has(string text, string what)
            {
                if (!document.Contains(text, StringComparison.Ordinal))
                {
                    problems.Add($"{s.Id}: the review document lacks the {what}: {text}");
                }
            }

            Has($"### {s.Id}: {s.Title}", "heading");
            Has(s.Setup.Situation, "situation");
            Has(s.Setup.Notes, "setup notes");
            foreach (var prior in s.Setup.PriorStatements)
            {
                Has(prior, "prior statement");
            }

            foreach (var turn in s.Turns)
            {
                Has(turn.Player, "player utterance");
                foreach (var unit in turn.Units ?? [])
                {
                    foreach (var meaning in unit.Required.Concat(unit.Optional ?? []))
                    {
                        Has(meaning, "question-unit meaning");
                    }
                }
            }

            if (s.RunLevel is not null)
            {
                Has($"Run level: {s.RunLevel}, receiving task {s.ReceivingTask}.", "run level line");
                if (!corpus.MainDocument.Contains($"| {s.Id} | {s.RunLevel} | {s.ReceivingTask} |", StringComparison.Ordinal))
                {
                    problems.Add($"{s.Id}: the main document lacks the run-level table row.");
                }
            }

            foreach (var allowed in s.Expected.AllowedMeanings)
            {
                Has(allowed, "allowed meaning");
            }

            foreach (var forbidden in s.Expected.Forbidden)
            {
                Has(forbidden, "forbidden item");
            }

            Has(s.Expected.Uncertainty, "uncertainty text");
            foreach (var effect in s.Expected.StateEffects.May.Concat(s.Expected.StateEffects.MustNot))
            {
                Has(effect, "state effect");
            }

            Has(s.PassLooksLike, "pass description");
            Has(s.FailLooksLike, "fail description");
            if (s.Fault is not null)
            {
                Has(s.Fault.Description, "fault description");
                Has($"failure kind {s.Fault.FailureKind}", "failure kind");
                foreach (var candidate in s.Fault.Candidates)
                {
                    Has(candidate, "injected candidate");
                }
            }
        }

        foreach (var element in corpus.Header.CorpusOnlyElements)
        {
            if (!corpus.MainDocument.Contains(element.Id, StringComparison.Ordinal) || !corpus.MainDocument.Contains(element.Title, StringComparison.Ordinal))
            {
                problems.Add($"The main review document lacks the corpus-only element {element.Id}: {element.Title}.");
            }
        }

        // CO-06 is built (task 3.4). The machine-readable description and the overview must say where, and must not call it unbuilt.
        var faultInjection = corpus.Header.CorpusOnlyElements.Single(e => e.Id == "CO-06");
        if (faultInjection.Description.Contains("not built", StringComparison.OrdinalIgnoreCase)
            || !faultInjection.Description.Contains("FaultInjection.cs", StringComparison.Ordinal)
            || !corpus.MainDocument.Contains("FaultInjection.cs", StringComparison.Ordinal)
            || !File.Exists(Path.Combine(SyntheticWorld.RepositoryRoot(), "tests", "StadensFall.DialogueEvaluation", "FaultInjection.cs")))
        {
            problems.Add("CO-06 must be described as built in tests/StadensFall.DialogueEvaluation/FaultInjection.cs, in corpus.json and in the overview.");
        }

        foreach (var group in corpus.Header.Groups)
        {
            if (!corpus.MainDocument.Contains(group.Title, StringComparison.Ordinal))
            {
                problems.Add($"The main review document lacks the group {group.Title}.");
            }
        }

        foreach (var dependency in corpus.Header.Dependencies)
        {
            if (!corpus.MainDocument.Contains(dependency.Subject, StringComparison.Ordinal))
            {
                problems.Add($"The main review document lacks the dependency {dependency.Id}: {dependency.Subject}");
            }
        }

        // The counts and the smoke list in the overview follow the machine-readable corpus (decision 17).
        var turnCount = corpus.Scenarios.Sum(s => s.Turns.Count);
        var smoke = corpus.Scenarios.Where(s => s.Tier == "smoke").Select(s => s.Id).ToList();
        if (!corpus.MainDocument.Contains($"{corpus.Scenarios.Count} scenarios, {turnCount} Player turns, {smoke.Count} smoke scenarios", StringComparison.Ordinal))
        {
            problems.Add($"The main document does not state '{corpus.Scenarios.Count} scenarios, {turnCount} Player turns, {smoke.Count} smoke scenarios'.");
        }

        if (!corpus.MainDocument.Contains($"Smoke list: {string.Join(", ", smoke)}.", StringComparison.Ordinal))
        {
            problems.Add($"The main document does not state the smoke list: {string.Join(", ", smoke)}.");
        }

        Assert.Contains("GR-02", smoke);
        Assert.Contains("SW-02", smoke);
        Assert.Empty(problems);
        Assert.Contains("Owner decision 2026-12-30: approved, numbers provisional", corpus.MainDocument, StringComparison.Ordinal);
    }
}
