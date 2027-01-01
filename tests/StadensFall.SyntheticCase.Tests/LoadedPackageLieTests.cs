using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 3.8, Property 41 (R9.9, R9.10, R9.11, R38.9, R38.10, R38.11) with case data that comes from a LOADED package: the two synthetic content sets go through the real pipeline (validator,
/// Content_Lock, locked validation), and the interviewee holdings and entries are built from the locked content as in <c>LoadedPackageDisclosureTests</c>. Every authored lie of each package
/// is planned and then recorded through the one recording path that exists, the real <see cref="RecordAuthoredStatement"/> command of a real <see cref="GameSession"/>.
/// <para>
/// What the approved fixtures contain: one authored lie per package (<c>ragnar-alibi</c>, <c>arne-pastar-lena</c>), each with an authored cover story, no condition, no authorised change event and no
/// surface fragment. Fixtures are not changed. Variants (without the cover story, with a prior statement, with an authorised change event) are built in the test from the loaded entry, because the
/// content form of a prior statement (task 7.2) and of the authorised change event (task 6.4) does not exist yet.
/// </para>
/// </summary>
public sealed class LoadedPackageLieTests
{
    private const string CareerHex = "0123456789abcdef0123456789abcdef";

    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static readonly KnowledgeGrant LoadedAssignment = KnowledgeGrant.ByAuthoredAssignment(AuthoredId.Parse("test:assignment/loaded-package").Value);

    private static readonly string[] MarkerWords =
        ["IntentionallyContraryToBelief", "Contrary", "AssertionMode", "PermittedBy", "lögn", "ljug", "osann", "falsk", "Omission", "Observation", "Belief", "Report"];

    private static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    private static PropositionId Topic(string text) => new(Id(text));

    private static Reference<PersonKind> Ref(EntityId person) => new(person);

    private static StatementId StatementIdOf(long counter) => new(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, counter)));

    private static EventId ChangeEvent => new(EntityIdentity.From(Id("test:event/authored-change")));

    private static bool IsLie(AuthoredNarrative n) => n.Mode == AssertionMode.IntentionallyContraryToBelief;

    private static PniEntry EntryOf(AuthoredNarrative n, bool withExemption = true, EventId? change = null) => new(
        new PniEntryId(Id(n.EntryId)),
        Ref(n.Person),
        Topic(n.Topic),
        n.Mode,
        n.Discloses ? DisclosurePermission.Disclose : DisclosurePermission.Withhold,
        PniAuthorship.AuthoredByMystery,
        n.Asserts,
        condition: n.HasCondition ? Id(n.EntryId) : null,
        contraryTo: n.ContraryTo,
        knowledgeExemption: withExemption && n.Exemption is { } exemption ? Id(exemption) : null,
        authorisedChange: change,
        surface: n.Surface);

    private static IntervieweeHoldings HoldingsOf(
        SyntheticWorld world,
        EntityId person,
        StatementLog? log = null,
        IEnumerable<PniEntry>? entries = null,
        PersonProvenance provenance = PersonProvenance.Authored,
        IEnumerable<EventId>? occurred = null)
    {
        var reference = Ref(person);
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
        foreach (var entry in entries ?? world.Narratives.Where(n => n.Person.Equals(person)).Select(n => EntryOf(n)))
        {
            Assert.True(narratives.Add(entry));
        }

        var profile = new PersonProfile(person, provenance, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, [], log ?? new StatementLog(), narratives, occurredEvents: occurred);
    }

    private static string Canon(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => "assert|" + string.Join(",", a.Entries) + "|" + string.Join(",", a.Content.Select(c => $"{c.Proposition}:{c.Polarity}")) + "|" + string.Join(",", a.Basis.Select(b => $"{b.Mode}/{b.HeldAs}/{b.Source?.ToString() ?? "-"}")),
        _ => meaning.ToString()!,
    };

    private static string Alias(SyntheticWorld world, EntityId person) => world.People.Single(p => p.Value.Equals(person)).Key;

    private static IEnumerable<AuthoredNarrative> Lies(SyntheticWorld world) => world.Narratives.Where(n => n.Discloses && IsLie(n));

    /// <summary>The same question asked many times, with other topics of the person between, in other wording, order and noise.</summary>
    private static ValidatedInterpretation Asked(IReadOnlyList<PropositionId> topics, int variant, out IReadOnlyList<TopicSelection> selections)
    {
        var units = new List<QuestionUnit>();
        var chosen = new List<TopicSelection>();
        for (var i = 0; i < topics.Count; i++)
        {
            units.Add(new QuestionUnit(units.Count, $"Fråga {i}, formulering {(variant + i) % 3}.", UnitIntent.Question, [], null, null, null));
            chosen.Add(new TopicSelection(units.Count - 1, topics[i]));
            if (variant % 2 == 1)
            {
                units.Add(new QuestionUnit(units.Count, $"Du gjorde det, påstående {i}.", UnitIntent.Assertion, [], null, null, null));
            }
        }

        selections = chosen;
        return new ValidatedInterpretation("text", units);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_loaded_package_has_an_authored_lie_with_an_authored_cover_story_and_nothing_that_the_lie_tests_would_have_to_invent(string name)
    {
        var world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
        var lies = Lies(world).ToList();

        var lie = Assert.Single(lies);
        Assert.NotNull(lie.Exemption);
        Assert.False(lie.HasCondition);
        Assert.NotEmpty(lie.ContraryTo ?? []);
        var cover = world.Resolver.Definition(Id(lie.Exemption!));
        Assert.NotNull(cover);
        Assert.Equal("cover_story", cover!.Kind);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void An_authored_lie_is_planned_as_exactly_its_entry_under_every_repetition_phrasing_order_and_noise_and_in_a_later_encounter(string name)
    {
        var rig = new Rig(name);
        var world = rig.World;
        foreach (var lie in Lies(world))
        {
            var person = lie.Person;
            var topic = Topic(lie.Topic);
            var others = world.Narratives.Where(n => n.Person.Equals(person) && n.Topic != lie.Topic).Select(n => Topic(n.Topic)).Distinct().ToList();

            var first = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(HoldingsOf(world, person), topic));
            Assert.Equal([new PniEntryId(Id(lie.EntryId))], first.Entries.AsEnumerable());
            Assert.Equal(lie.Asserts.AsEnumerable(), first.Content.AsEnumerable());
            Assert.All(first.Basis, b =>
            {
                Assert.Equal(AssertionMode.IntentionallyContraryToBelief, b.Mode);
                Assert.Equal(HeldAs.NotHeld, b.HeldAs);
                Assert.Null(b.Source);
                Assert.Null(b.HeldCertainty);
            });
            var canon = Canon(first);

            // repeated, rephrased, interleaved with other topics, reordered and with Player claims between: the unit on the lie topic is planned the same every time
            for (var variant = 0; variant < 4; variant++)
            {
                var topics = new List<PropositionId> { topic };
                topics.AddRange(others.Take(2));
                topics.Add(topic);
                topics.Add(topic);
                if (variant >= 2)
                {
                    topics.Reverse();
                }

                var interpretation = Asked(topics, variant, out var selections);
                var holdings = HoldingsOf(world, person, entries: variant % 2 == 0 ? null : world.Narratives.Where(n => n.Person.Equals(person)).Reverse().Select(n => EntryOf(n)));
                var plan = ResponsePlanner.Plan(holdings, interpretation, selections);
                foreach (var s in selections.Where(s => s.Topic == topic))
                {
                    Assert.Equal(canon, Canon(plan.ForUnit(s.UnitIndex)!.Meaning));
                }

                foreach (var unit in interpretation.Units.Where(u => u.Intent == UnitIntent.Assertion))
                {
                    Assert.IsType<ResponseMeaning.ClaimReceived>(plan.ForUnit(unit.Index)!.Meaning);
                }
            }

            // statements of other people in the log and heard claims never change it
            var noisy = new StatementLog();
            Assert.Equal(StatementAppendOutcome.Appended, noisy.Append(new Statement(StatementIdOf(900), world.Player, StatementKind.Assertion, lie.Asserts.Select(a => new Assertion(a.Proposition, a.Opposite)), Known.Unknown<TimeKnown>(), new WorldInstant(10), Certainty.Medium, AssertionMode.Report)));
            Assert.Equal(canon, Canon(ResponsePlanner.PlanTopic(HoldingsOf(world, person, noisy), topic)));

            // recorded through the one existing path: a statement with the lie's mode, inside its entry, and nothing else changes
            var before = (world.Investigation.Records.Count(), world.Investigation.Notes.Count(), world.Investigation.Presentations.Count(), world.Rules.Items.Count());
            var result = rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), world.Token, Ref(person), topic));
            Assert.True(result.IsAccepted);
            var statement = Assert.Single(world.Statements.Entries, s => new PniEntryId(Id(lie.EntryId)).Equals(s.PermittedBy));
            Assert.Equal(AssertionMode.IntentionallyContraryToBelief, statement.AssertionMode);
            Assert.Equal(StatementKind.Assertion, statement.Kind);
            Assert.Equal(lie.Asserts.AsEnumerable(), statement.Content.AsEnumerable());
            Assert.True(EntryOf(lie).Permits(statement));
            Assert.Equal(before, (world.Investigation.Records.Count(), world.Investigation.Notes.Count(), world.Investigation.Presentations.Count(), world.Rules.Items.Count()));
            Assert.Null(rig.Session.ViewSolution());

            // a later encounter over the log that now holds the lie: the same plan, and asking again records nothing new
            Assert.Equal(canon, Canon(ResponsePlanner.PlanTopic(HoldingsOf(world, person, world.Statements), topic)));
            var again = rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), world.Token, Ref(person), topic));
            Assert.True(again.IsAccepted);
            Assert.Empty(again.Events);
            Assert.Single(world.Statements.Entries, s => new PniEntryId(Id(lie.EntryId)).Equals(s.PermittedBy));
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_lie_about_what_the_person_could_not_know_is_delivered_only_with_its_authored_cover_story_and_grants_no_knowledge(string name)
    {
        var world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
        foreach (var lie in Lies(world))
        {
            var unheld = lie.Asserts.Where(a => !world.Holdings.Any(h => h.Person.Equals(lie.Person) && h.Content.Proposition == a.Proposition)).ToList();
            Assert.NotEmpty(unheld);

            var withCover = HoldingsOf(world, lie.Person);
            var withoutCover = HoldingsOf(world, lie.Person, entries: [EntryOf(lie, withExemption: false)]);

            Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(withCover, Topic(lie.Topic)));
            Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(withoutCover, Topic(lie.Topic)));

            // the cover story never adds to knowledge or belief, and a generated resident gets neither the lie nor the cover story
            Assert.All(unheld, a => Assert.False(withCover.Holds(a.Proposition)));
            Assert.Equal(
                new ResponseMeaning.NoContent(NoContentReason.GeneratedResidentRestricted),
                ResponsePlanner.PlanTopic(HoldingsOf(world, lie.Person, provenance: PersonProvenance.RuntimeGenerated), Topic(lie.Topic)));
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_prior_statement_blocks_the_lie_until_its_authorised_change_event_has_occurred_and_no_other_event_releases_it(string name)
    {
        var world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
        foreach (var lie in Lies(world))
        {
            var topic = Topic(lie.Topic);
            var log = new StatementLog();
            Assert.Equal(StatementAppendOutcome.Appended, log.Append(new Statement(
                StatementIdOf(800),
                Ref(lie.Person),
                StatementKind.Assertion,
                lie.Asserts.Select(a => new Assertion(a.Proposition, a.Opposite)),
                Known.Unknown<TimeKnown>(),
                new WorldInstant(10),
                Certainty.Medium,
                AssertionMode.Report)));
            var released = EntryOf(lie, change: ChangeEvent);
            var otherEvent = new EventId(EntityIdentity.From(Id("test:event/something-else")));

            // the loaded entry has no authorised change (no content form exists, task 6.4), so the earlier statement binds it
            Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(HoldingsOf(world, lie.Person, log), topic));
            Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(HoldingsOf(world, lie.Person, log, [released]), topic));
            Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(HoldingsOf(world, lie.Person, log, [released], occurred: [otherEvent]), topic));
            var delivered = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(HoldingsOf(world, lie.Person, log, [released], occurred: [ChangeEvent]), topic));
            Assert.Equal(lie.Asserts.AsEnumerable(), delivered.Content.AsEnumerable());

            // the same lie with the same prior statement, once the prior statement is the lie's own, is consistent
            var own = new StatementLog();
            Assert.Equal(StatementAppendOutcome.Appended, own.Append(new Statement(StatementIdOf(801), Ref(lie.Person), StatementKind.Assertion, lie.Asserts, Known.Unknown<TimeKnown>(), new WorldInstant(10), Certainty.Certain, AssertionMode.IntentionallyContraryToBelief, permittedBy: new PniEntryId(Id(lie.EntryId)))));
            Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(HoldingsOf(world, lie.Person, own), topic));
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Across_every_person_and_proposition_no_plan_asserts_a_lie_or_a_false_account_that_the_package_does_not_author_and_avoidance_asserts_nothing(string name)
    {
        var world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
        var propositions = world.Narratives.Select(n => Topic(n.Topic))
            .Concat(world.Narratives.SelectMany(n => n.Asserts.Select(a => a.Proposition)))
            .Concat(world.Holdings.Select(h => h.Content.Proposition))
            .Distinct()
            .ToList();
        var assertions = 0;
        var avoided = 0;
        foreach (var (_, person) in world.People)
        {
            var holdings = HoldingsOf(world, person);
            var snapshot = (holdings.Knowledge.Entries.Count, holdings.Beliefs.Entries.Count, holdings.Statements.Count);
            foreach (var topic in propositions)
            {
                var meaning = ResponsePlanner.PlanTopic(holdings, topic);
                if (meaning is not ResponseMeaning.Assert assertion)
                {
                    // avoidance, nothing to tell and no content carry no assertion at all
                    Assert.True(meaning is ResponseMeaning.Avoid or ResponseMeaning.HasNothingToTell or ResponseMeaning.NoContent, meaning.ToString());
                    avoided++;
                    continue;
                }

                assertions++;
                for (var i = 0; i < assertion.Content.Length; i++)
                {
                    var content = assertion.Content[i];
                    var entry = Assert.Single(world.Narratives.Where(n => assertion.Entries.Contains(new PniEntryId(Id(n.EntryId))) && n.Asserts.Contains(content)).Take(1));
                    var heldSame = world.Holdings.Any(h => h.Person.Equals(person) && h.Content == content);
                    var heldOpposite = world.Holdings.Any(h => h.Person.Equals(person) && h.Content.Proposition == content.Proposition && h.Content.Polarity != content.Polarity);
                    var held = heldSame || heldOpposite;

                    // a lie is exactly an authored lie entry, nothing sincere is a lie, and what is neither held nor covered by a cover story is never asserted
                    Assert.Equal(IsLie(entry), assertion.Basis[i].Mode == AssertionMode.IntentionallyContraryToBelief);
                    Assert.True(heldSame || (IsLie(entry) && (heldOpposite || entry.Exemption is not null)) || (!held && entry.Exemption is not null), $"{name}: {content.Proposition} is asserted by {entry.EntryId} without being held, contrary to a held proposition or covered");
                }
            }

            Assert.Equal(snapshot, (holdings.Knowledge.Entries.Count, holdings.Beliefs.Entries.Count, holdings.Statements.Count));
        }

        Assert.True(assertions > 0);
        Assert.True(avoided > 0);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_withholding_entry_is_avoided_and_recorded_as_nothing_and_a_mistaken_belief_is_never_a_lie(string name)
    {
        var rig = new Rig(name);
        var world = rig.World;
        var withheld = world.Narratives.First(n => !n.Discloses);
        var statementsBefore = world.Statements.Count;
        var holdings = HoldingsOf(world, withheld.Person);

        // withholding is not lying: generic avoidance, no assertion, nothing recorded, and the same on every repetition
        Assert.All(Enumerable.Range(0, 3), _ => Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), ResponsePlanner.PlanTopic(holdings, Topic(withheld.Topic))));
        var rejected = rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), world.Token, Ref(withheld.Person), Topic(withheld.Topic)));
        Assert.False(rejected.IsAccepted);
        Assert.Equal(statementsBefore, world.Statements.Count);

        // a belief entry is a belief, whatever the evidence says, and is recorded with the belief mode (the mistaken-belief fixtures of the packages)
        foreach (var belief in world.Narratives.Where(n => n.Discloses && n.Mode == AssertionMode.Belief))
        {
            var meaning = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(HoldingsOf(world, belief.Person), Topic(belief.Topic)));
            Assert.All(meaning.Basis, b => Assert.Equal(AssertionMode.Belief, b.Mode));
            Assert.True(rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), world.Token, Ref(belief.Person), Topic(belief.Topic))).IsAccepted);
            Assert.Equal(AssertionMode.Belief, world.Statements.Entries.Single(s => new PniEntryId(Id(belief.EntryId)).Equals(s.PermittedBy)).AssertionMode);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void No_Player_visible_result_journal_or_interpretation_context_marks_a_recorded_statement_as_a_lie_or_as_true(string name)
    {
        var rig = new Rig(name);
        var world = rig.World;
        var results = new List<CommandResult>();
        foreach (var entry in world.Narratives.Where(n => n.Discloses))
        {
            var result = rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), world.Token, Ref(entry.Person), Topic(entry.Topic)));
            Assert.True(result.IsAccepted);
            results.Add(result);
        }

        Assert.Contains(world.Statements.Entries, s => s.AssertionMode == AssertionMode.IntentionallyContraryToBelief);

        // every result has the same shape, whatever the assertion mode of the statement behind it
        Assert.Single(results.Select(r => r.Output!.GetType()).Distinct());
        Assert.Single(results.Select(r => string.Join(",", r.Events.Select(e => e.GetType().Name))).Distinct());

        var journal = rig.Session.Journal(new ViewerContext.Player());
        Assert.Empty(journal.Records);
        Assert.Empty(journal.Notes);

        // the only other Player-facing view of a known statement, the interpretation context, labels every statement in the same way
        var speaker = world.Narratives.First(n => n.Discloses && IsLie(n)).Person;
        var label = world.PersonNames[Alias(world, speaker)];
        var context = InterpretationContext.Build(new InterviewSession(Ref(speaker)), label, [], [], world.Investigation, world.KnownStatements, world.Statements, "Vad sa du?");
        var statementEntries = context.Entries.Where(e => e.Referent is Referent.OfStatement).ToList();
        Assert.NotEmpty(statementEntries);
        Assert.All(statementEntries, e => Assert.Empty(e.Aliases));

        // the label depends on the speaker only (a speaker that is not in the context gets the neutral label), never on the assertion mode
        Assert.All(statementEntries, e =>
        {
            var statement = world.Statements.Find(((Referent.OfStatement)e.Referent).Statement)!;
            Assert.Equal(statement.Speaker.Equals(Ref(speaker)) ? $"uttalande av {label}" : "ett uttalande", e.Label);
        });
        Assert.Contains(statementEntries, e => e.Label == $"uttalande av {label}");

        var exposed = Rig.Exposed([.. results.Cast<object?>(), journal, context]);
        Assert.DoesNotContain(MarkerWords, w => exposed.Contains(w, StringComparison.Ordinal));
    }
}
