using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 3.9, Property 48 (and Property 37 for the loaded content; R11.8, R11.12, R38.9, R55.11) with case data that comes from a LOADED package. The two synthetic content sets go through the real
/// pipeline, and the interviewee holdings and entries are built from the locked content as in <c>LoadedPackageLieTests</c>.
/// <para>
/// What the approved fixtures contain. The only dated values are the text of each source and of each capture area (a <see cref="History{T}"/> with one authored value from the start of the playable
/// range, built by the harness). No package defines a dated change, a semantic attribute of a person or a proposition about a past value, so the tests apply dated changes to the loaded sources (the
/// only dated store the content has) and check that nothing a person may say changes, that the as-of answers stay correct, and that acquired records stay as they were. Fixtures are not changed.
/// </para>
/// </summary>
public sealed class LoadedPackageHistoricalRetrievalTests
{
    private const long Day = 86_400_000L;

    private const string CareerHex = "0123456789abcdef0123456789abcdef";

    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static readonly KnowledgeGrant LoadedAssignment = KnowledgeGrant.ByAuthoredAssignment(AuthoredId.Parse("test:assignment/loaded-package").Value);

    private static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    private static PropositionId Topic(string text) => new(Id(text));

    private static IntervieweeHoldings HoldingsOf(SyntheticWorld world, EntityId person)
    {
        var reference = new Reference<PersonKind>(person);
        var knowledge = new KnowledgeState(reference);
        var beliefs = new BeliefState(reference);
        foreach (var held in world.Holdings.Where(h => h.Person.Equals(person)))
        {
            var information = new InformationEntry(held.Content, new InformationSource(held.Source, Known.Unknown<TimeKnown>()));
            if (held.IsKnowledge)
            {
                knowledge.Grant(information, LoadedAssignment);
            }
            else
            {
                beliefs.Add(new BeliefEntry(information, Certainty.Medium));
            }
        }

        var narratives = new PermittedNarrativeInformation();
        foreach (var n in world.Narratives.Where(n => n.Person.Equals(person)))
        {
            Assert.True(narratives.Add(new PniEntry(
                new PniEntryId(Id(n.EntryId)),
                reference,
                Topic(n.Topic),
                n.Mode,
                n.Discloses ? DisclosurePermission.Disclose : DisclosurePermission.Withhold,
                PniAuthorship.AuthoredByMystery,
                n.Asserts,
                condition: n.HasCondition ? new DisclosureCondition.Unevaluable(n.EntryId) : null,
                contraryTo: n.ContraryTo,
                knowledgeExemption: n.Exemption is { } exemption ? Id(exemption) : null,
                surface: n.Surface)));
        }

        var profile = new PersonProfile(person, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, [], new StatementLog(), narratives);
    }

    private static string Canon(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => "assert|" + string.Join(",", a.Entries) + "|" + string.Join(",", a.Content.Select(c => $"{c.Proposition}:{c.Polarity}")) + "|" + string.Join(",", a.Basis.Select(b => $"{b.Mode}/{b.HeldAs}/{b.Source?.ToString() ?? "-"}/{b.HeldCertainty?.ToString() ?? "-"}")),
        _ => meaning.ToString()!,
    };

    /// <summary>The plan of every person for every proposition of the package, as text.</summary>
    private static List<string> Everything(SyntheticWorld world)
    {
        var propositions = world.Narratives.Select(n => Topic(n.Topic))
            .Concat(world.Narratives.SelectMany(n => n.Asserts.Select(a => a.Proposition)))
            .Concat(world.Holdings.Select(h => h.Content.Proposition))
            .Distinct()
            .OrderBy(p => p.ToString(), StringComparer.Ordinal)
            .ToList();
        var result = new List<string>();
        foreach (var (alias, person) in world.People.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var holdings = HoldingsOf(world, person);
            foreach (var topic in propositions)
            {
                result.Add($"{alias}|{topic}|{Canon(ResponsePlanner.PlanTopic(holdings, topic))}");
            }
        }

        return result;
    }

    private static string ContextOf(SyntheticWorld world)
    {
        var (_, person) = world.People.OrderBy(p => p.Key, StringComparer.Ordinal).First();
        var context = InterpretationContext.Build(new InterviewSession(new Reference<PersonKind>(person)), "Gunnel Strand", [], [], world.Investigation, world.KnownStatements, world.Statements, "Vad stod det då?");
        return string.Join("|", context.Entries.Select(e => $"{e.Handle}:{e.Label}:{string.Join(",", e.Aliases)}")) + $"|{world.Investigation.Records.Count}";
    }

    private static IEnumerable<History<string>> Histories(Source source) => [source.Content, .. source.CaptureAreas.Select(a => a.Content)];

    private static AcquisitionMethod? MethodOf(Source source) =>
        source.Offers(AcquisitionMethod.Copy) ? AcquisitionMethod.Copy : source.Offers(AcquisitionMethod.Photograph) && source.AllowsWholeCapture ? AcquisitionMethod.Photograph : null;

    [Theory]
    [MemberData(nameof(Names))]
    public void The_loaded_sources_return_the_authored_value_for_a_date_inside_their_validity_and_unknown_before_it(string name)
    {
        var world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
        Assert.NotEmpty(world.Investigation.Sources);
        foreach (var source in world.Investigation.Sources)
        {
            foreach (var history in Histories(source))
            {
                var entry = Assert.Single(history.Entries);
                Assert.Equal(Known.Of(entry.Value), history.AsOf(world.CaseStart));
                Assert.Equal(history.AsOf(world.CaseStart), history.Current(world.CaseStart));
                Assert.IsType<Known<string>.Unknown>(history.AsOf(WorldInstant.PlayableStart.PlusMilliseconds(-1)));
            }

            Assert.Equal(source.Content.AsOf(world.CaseStart).TryGetValue(out var text) ? text : null, world.Investigation.Read(source.Id, world.CaseStart));
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Dated_changes_of_the_loaded_sources_change_no_plan_and_no_context_keep_the_earlier_value_for_the_earlier_date_and_leave_acquired_records_as_they_were(string name)
    {
        var world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
        var career = CareerId.Parse(CareerHex).Value;
        long counter = 5_000;
        RecordId NewId() => new(EntityIdentity.From(new GeneratedId(career, ++counter)));

        // the Player has already acquired what each source allows, at the start of the case
        var acquired = new List<(AcquiredRecord Record, string Text)>();
        foreach (var source in world.Investigation.Sources)
        {
            if (MethodOf(source) is { } method)
            {
                var result = world.Investigation.Acquire(source.Id, method, world.Player, world.CaseStart, NewId);
                Assert.True(result.IsAcquired);
                acquired.Add((result.Record!, result.Record!.Payload.CapturedText));
            }
        }

        Assert.NotEmpty(acquired);
        var plansBefore = Everything(world);
        var contextBefore = ContextOf(world);
        var readsBefore = world.Investigation.Sources.ToDictionary(s => s.Id, s => world.Investigation.Read(s.Id, world.CaseStart));
        Assert.Contains(plansBefore, p => p.Contains("|assert|", StringComparison.Ordinal));

        // a dated change one day into the case, in every source and area: the objective value of the source changes from then on
        var changeAt = world.CaseStart.PlusMilliseconds(Day);
        foreach (var source in world.Investigation.Sources)
        {
            foreach (var history in Histories(source))
            {
                history.Append(new Dated<string>("Ändrad text efter en dag.", TimeInterval.StartingAt(changeAt), ValueSource.Authored));
            }
        }

        // what any person may say is unchanged, and so is what the interpretation model is given
        Assert.Equal(plansBefore, Everything(world));
        Assert.Equal(contextBefore, ContextOf(world));

        // the objective value still depends on the date: the earlier date keeps the earlier value, the later date has the later value, and nothing was overwritten
        foreach (var source in world.Investigation.Sources)
        {
            Assert.Equal(readsBefore[source.Id], world.Investigation.Read(source.Id, world.CaseStart));
            Assert.Equal("Ändrad text efter en dag.", world.Investigation.Read(source.Id, changeAt.PlusMilliseconds(Day)));
            Assert.Equal(2, source.Content.Entries.Count);
        }

        // a record made before the change is a snapshot of the value valid then
        Assert.All(acquired, a => Assert.Equal(a.Text, world.Investigation.FindRecord(a.Record.Id)!.Payload.CapturedText));
    }
}
