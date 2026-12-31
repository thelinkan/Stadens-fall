using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.31: the two synthetic content definitions are real, independent content sets that go through the real pipeline (validator, Content_Lock, locked validation, scenario-rule
/// reader), and each authors every OD-09 feature of contracts 3.12 as scenario data. The detailed verification of evaluation behaviour is task 2.32 and is not repeated here.
/// </summary>
public sealed class SyntheticContentTests
{
    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static SyntheticSpec SpecOf(string name) => SyntheticSpecs.All.Single(s => s.Name == name);

    private static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    [Theory]
    [MemberData(nameof(Names))]
    public void A_definition_validates_locks_and_opens_through_the_real_pipeline_with_exactly_its_own_closure(string name)
    {
        var spec = SpecOf(name);
        var world = SyntheticWorld.Build(spec);

        Assert.Equal(
            new[] { spec.CampaignPackageId, spec.CasePackageId, spec.TownPackageId }.Order(StringComparer.Ordinal),
            world.Lock.Packages.Select(p => p.Id.Value).Order(StringComparer.Ordinal));
        Assert.Equal(Id(spec.MysteryId), world.Lock.ActiveMystery.Mystery);
        Assert.Equal(Id(spec.CasePackageId), world.Lock.ActiveMystery.Package);
        Assert.NotEmpty(world.Resolver.Packages);

        // The archive set of the lock holds the files that an explicit rule admits and never the one that only a later case may see.
        var locked = world.Lock.ArchiveEntries.Select(e => e.Entry.Value).ToList();
        Assert.Contains(spec.ArchiveFiles.Single(f => f.Alias == "sammanfattning").Id, locked);
        Assert.DoesNotContain(spec.ArchiveFiles.Single(f => f.Alias == "senare").Id, locked);
        Assert.Equal(spec.ArchiveFiles.Count - 1, locked.Count);
    }

    [Fact]
    public void The_two_definitions_are_independent_content_sets()
    {
        var hamn = SyntheticWorld.Build(SyntheticSpecs.Hamn);
        var skog = SyntheticWorld.Build(SyntheticSpecs.Skog);

        // No package, no definition identifier and no namespace is shared, and the locks have nothing in common.
        Assert.Empty(hamn.Lock.Packages.Select(p => p.Id).Intersect(skog.Lock.Packages.Select(p => p.Id)));
        var hamnDefinitions = hamn.Resolver.Packages.SelectMany(p => p.Definitions).Select(d => d.Id.Value).ToHashSet();
        var skogDefinitions = skog.Resolver.Packages.SelectMany(p => p.Definitions).Select(d => d.Id.Value).ToHashSet();
        Assert.Empty(hamnDefinitions.Intersect(skogDefinitions));
        Assert.All(hamnDefinitions, id => Assert.StartsWith("test.hamn:", id, StringComparison.Ordinal));
        Assert.All(skogDefinitions, id => Assert.StartsWith("test.skog:", id, StringComparison.Ordinal));

        // The same engine, different content: another suspect, other combinations, another evaluation.
        Assert.NotEqual(hamn.Rules.Suspect, skog.Rules.Suspect);
        Assert.NotEqual(
            hamn.Rules.Combinations.Select(c => c.Id).Order(StringComparer.Ordinal),
            skog.Rules.Combinations.Select(c => c.Id).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_protected_scenario_rules_author_every_OD_09_feature_as_data(string name)
    {
        var world = SyntheticWorld.Build(SpecOf(name));
        var rules = world.Rules;

        // a mixed record: one acquisition that the harness can perform contains items that support and items that contradict (R31.14). Items that only sit in different
        // sources do not count.
        Assert.NotEmpty(MixedAcquisitions(SpecOf(name)));

        // an authored counter-evidence rule that a submission can really trigger
        Assert.NotEmpty(rules.CounterEvidence);
        Assert.All(rules.CounterEvidence, rule => Assert.True(CaseEvaluator.CanBeTriggered(rule, rules)));

        // two distinct items of one root origin, which therefore do not corroborate each other
        var sameRoot = rules.Items
            .SelectMany(a => rules.Items.Where(b => a.Id != b.Id && a.Origin.Equals(b.Origin)).Select(b => (a, b)))
            .ToList();
        Assert.NotEmpty(sameRoot);
        Assert.All(sameRoot, pair => Assert.False(rules.AreIndependent(pair.a, pair.b)));

        // a declared source dependency: an archive summary that repeats an interview is not independent of it
        var dependency = Assert.Single(rules.Dependencies);
        Assert.IsType<ArchiveEntryOrigin>(dependency.Origin);
        Assert.IsType<SourceOrigin>(dependency.DependsOn);
        var summary = rules.Items.Single(i => i.Origin.Equals(dependency.Origin));
        var interview = rules.Items.Single(i => i.Origin.Equals(dependency.DependsOn));
        Assert.False(rules.AreIndependent(summary, interview));

        // a partial capture: items bound to different capture areas of one source
        var areaItems = rules.Items.Where(i => i.Area is not null).ToList();
        Assert.True(areaItems.Count >= 2);
        Assert.Single(areaItems.Select(i => i.Origin).Distinct());
        Assert.True(areaItems.Select(i => i.Area).Distinct().Count() >= 2);
        var capturedSource = world.Investigation.Sources.Single(s => s.CaptureAreas.Count >= 2);
        Assert.All(areaItems, i => Assert.NotNull(capturedSource.FindArea(i.Area!)));

        // a photograph of one area contains only the items of that area (the real containment rule, on a real acquired record)
        var partial = new TextHarness(world);
        var areaSource = world.Spec.Sources.Single(s => s.Areas is { Count: >= 2 });
        var firstArea = areaSource.Areas![0];
        partial.Execute($"photo {areaSource.Alias} {firstArea.Alias}");
        var photographed = world.Investigation.Records.Single();
        var contained = rules.ItemsContainedIn([photographed]);
        Assert.NotEmpty(contained);
        Assert.All(contained, i => Assert.Equal(firstArea.Id, i.Area!.Id.Value));

        // a corroboration requirement (an independence constraint), satisfiable with really independent items (CanBeSatisfied honours the constraint),
        // and at least two sufficient combinations that differ in what they require
        Assert.Contains(rules.Combinations, c => c.Requires.Any(r => r.IndependentOf.Length > 0));
        Assert.True(rules.Combinations.Length >= 2);
        Assert.All(rules.Combinations, c => Assert.True(CaseEvaluator.CanBeSatisfied(c, rules)));
        var shapes = rules.Combinations
            .Select(c => string.Join(";", c.Requires.Select(r => $"{r.Proposition}:{r.MinStrength}").Order(StringComparer.Ordinal)))
            .ToList();
        Assert.Equal(shapes.Count, shapes.Distinct(StringComparer.Ordinal).Count());

        // a supplementation combination that also applies to an incorrect suspect (it is no correctness oracle), and every supplementation combination is attainable
        Assert.Contains(rules.Supplementation, s => s.Suspects is null || s.Suspects.Any(p => !p.Equals(rules.Suspect)));
        Assert.All(rules.Supplementation, c => Assert.True(CaseEvaluator.CanBeSatisfied(c, rules)));
    }

    /// <summary>
    /// The acquisitions that the harness can perform on a fresh world (a whole source, or one capture area of it) whose contained items include at least one supporting and at
    /// least one contradicting relation. Each acquisition is a real acquired record, and its items come from the real containment rule.
    /// </summary>
    private static List<string> MixedAcquisitions(SyntheticSpec spec)
    {
        var mixed = new List<string>();
        var acquisitions = spec.Sources.SelectMany(s =>
            new[] { (Source: s, Area: (SpecArea?)null) }.Concat((s.Areas ?? []).Select(a => (Source: s, Area: (SpecArea?)a))));
        foreach (var (source, area) in acquisitions)
        {
            var world = SyntheticWorld.Build(spec);
            var harness = new TextHarness(world);
            var verb = area is not null ? "photo" : source.Kind == SourceKind.Document ? "copy" : "secure";
            harness.Execute($"{verb} {source.Alias}{(area is null ? string.Empty : " " + area.Alias)}");
            var record = Assert.Single(world.Investigation.Records);
            var relations = world.Rules.ItemsContainedIn([record]).SelectMany(i => i.Relations).ToList();
            if (relations.Any(r => r.Polarity == RelationKind.Supports) && relations.Any(r => r.Polarity == RelationKind.Contradicts))
            {
                mixed.Add(area is null ? source.Alias : $"{source.Alias}/{area.Alias}");
            }
        }

        return mixed;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_mixed_record_keeps_its_supporting_effect_while_its_contradicting_item_triggers_the_authored_rule(string name)
    {
        // R31.14 on the synthetic content (the full verification is task 2.32). r1 and r2 are the supporting documents, r3 the mixed record, r4 the item of the route that the
        // contradicting item weakens. Hamn and skog use different documents for the same shape of check.
        var spec = SpecOf(name);
        var script = name == "hamn"
            ? """
              photo besoksbok sida-1
              copy forhor-gunnel
              copy hotellkvitto
              secure nyckel
              """
            : """
              copy vagbomslogg
              copy forhor-britt
              copy motesprotokoll
              secure stugnyckel
              """;
        var suspect = name == "hamn" ? "ragnar" : "bo";
        var harness = new TextHarness(SyntheticWorld.Build(spec));
        harness.Run(script);
        var transcript = harness.Run($"submit {suspect} r1 r2\nsubmit {suspect} r1 r4 r3\nsubmit {suspect} r1 r4\nsubmit {suspect} r1 r2 r3");

        var outcomes = transcript.Split('\n')
            .Where(l => l.StartsWith("  Åklagaren:", StringComparison.Ordinal))
            .Select(l => l.Contains("ofullständigt", StringComparison.Ordinal) ? "supplement" : l.Contains("avvisas", StringComparison.Ordinal) ? "rejected" : "success")
            .ToList();

        // Without the mixed record the supporting documents are not enough. With it, the contradicting item removes the route of r4 (the submission is only incomplete), and
        // the same route without the mixed record succeeds, so the contradiction is what lowered it. The mixed record's supporting item completes the other combination
        // although its contradicting item is submitted with it.
        Assert.Equal(["rejected", "supplement", "success", "success"], outcomes);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_town_holds_unrelated_people_and_ordinary_things_that_no_rule_or_authored_statement_mentions(string name)
    {
        var spec = SpecOf(name);
        var world = SyntheticWorld.Build(spec);

        var involved = world.Narratives.Select(n => n.Person).Append(world.Rules.Suspect).ToHashSet();
        var unrelatedPeople = world.People.Where(p => !involved.Contains(p.Value)).ToList();
        Assert.True(unrelatedPeople.Count >= 2);

        var itemSources = world.Rules.Items.Select(i => i.Origin).OfType<SourceOrigin>().Select(o => o.Source).ToHashSet();
        var ordinary = world.Investigation.Sources.Where(s => !itemSources.Contains(s.Id)).ToList();
        Assert.True(ordinary.Count >= 2);
        Assert.Contains(ordinary, s => s.Kind == SourceKind.Document);
        Assert.Contains(ordinary, s => s.Kind == SourceKind.PhysicalItem);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_authored_statements_cover_a_lie_a_mistaken_or_reported_belief_an_observation_and_a_withholding(string name)
    {
        var world = SyntheticWorld.Build(SpecOf(name));
        var modes = world.Narratives.Select(n => n.Mode).ToHashSet();

        Assert.Contains(AssertionMode.IntentionallyContraryToBelief, modes);
        Assert.Contains(AssertionMode.Observation, modes);
        Assert.Contains(AssertionMode.Omission, modes);
        Assert.True(modes.Contains(AssertionMode.Belief) || modes.Contains(AssertionMode.Report));
        Assert.Contains(world.Narratives, n => !n.Discloses);
    }

    [Fact]
    public void A_code_side_part_that_the_content_does_not_back_makes_the_build_fail()
    {
        var spec = SyntheticSpecs.Hamn;

        // a source that no definition of the content declares
        var invented = spec with { Sources = [.. spec.Sources, spec.Sources[0] with { Alias = "uppfunnen", Id = "test.hamn:record/finns-inte" }] };
        Assert.Contains("does not define", Assert.Throws<SyntheticCaseException>(() => SyntheticWorld.Build(invented)).Message, StringComparison.Ordinal);

        // a scripted answer about a topic that no authored narrative entry lets the person address: dialogue would invent content
        var fabricated = spec with { Questions = [.. spec.Questions, new("olle", "Vem gjorde det?", "test.hamn:prop/ragnar-hade-motiv", "Det var Ragnar.")] };
        Assert.Contains("would invent content", Assert.Throws<SyntheticCaseException>(() => SyntheticWorld.Build(fabricated)).Message, StringComparison.Ordinal);

        // a source of the wrong kind of definition
        var wrongKind = spec with { Sources = [spec.Sources[0] with { Kind = SourceKind.PhysicalItem }, .. spec.Sources.Skip(1)] };
        Assert.Contains("does not match", Assert.Throws<SyntheticCaseException>(() => SyntheticWorld.Build(wrongKind)).Message, StringComparison.Ordinal);
    }
}
