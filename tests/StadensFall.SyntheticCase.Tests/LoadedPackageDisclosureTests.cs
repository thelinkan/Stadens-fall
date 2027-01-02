using CsCheck;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 3.7, the deferred items of 2.6 (Property 2, R9.7, R37.7, R38.6) with case data that comes from a LOADED package: the two synthetic content sets go through the real pipeline
/// (validator, Content_Lock, locked validation, scenario-rule reader), and the interviewee holdings are built from the locked content exactly as the 3.6 harness builds them
/// (<c>information_entry</c> definitions become knowledge or belief, <c>narrative_entry</c> definitions become Permitted_Narrative_Information).
/// <para>
/// (a) A person with no authored information entry holds nothing, whatever else the package says about the world, the evidence or other people. (b) No plan meaning for such a person includes the
/// fact. (c) A Player assertion or accusation through the interpretation, planning and claim-recording path adds nothing to knowledge or belief. The first two are checked exhaustively over
/// every person and every proposition of the package, the third over seeded random Player texts. Fixed examples of the corpus (UF-01, WH-01, DL-01, DW-01 and GR-01) run on the loaded content.
/// </para>
/// </summary>
public sealed class LoadedPackageDisclosureTests
{
    private const int Iterations = 100;

    private static readonly Dictionary<string, SyntheticWorld> Worlds = [];

    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static SyntheticWorld World(string name)
    {
        lock (Worlds)
        {
            if (!Worlds.TryGetValue(name, out var world))
            {
                world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
                Worlds[name] = world;
            }

            return world;
        }
    }

    private static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    private static PropositionId Topic(string text) => new(Id(text));

    private static readonly KnowledgeGrant LoadedAssignment = KnowledgeGrant.ByAuthoredAssignment(Id("test:assignment/loaded-package"));

    /// <summary>The holdings of one person as the locked content defines them. Nothing else is added.</summary>
    private static IntervieweeHoldings HoldingsOf(SyntheticWorld world, EntityId person, PersonProvenance provenance = PersonProvenance.Authored)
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

        var profile = new PersonProfile(person, provenance, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, [], new StatementLog(), narratives);
    }

    /// <summary>Every proposition that the package mentions: its proposition definitions, the topics and assertions of its entries, its holdings and the relations of its evidence items.</summary>
    private static List<PropositionId> PropositionsOf(SyntheticWorld world)
    {
        var all = new HashSet<PropositionId>();
        foreach (var definition in world.Resolver.Packages.SelectMany(p => p.Definitions).Where(d => d.Kind == "proposition"))
        {
            all.Add(new PropositionId(definition.Id));
        }

        foreach (var n in world.Narratives)
        {
            all.Add(Topic(n.Topic));
            all.UnionWith(n.Asserts.Select(a => a.Proposition));
        }

        all.UnionWith(world.Holdings.Select(h => h.Content.Proposition));
        all.UnionWith(world.Rules.Items.SelectMany(i => i.Relations).Select(r => r.Proposition));
        return [.. all.OrderBy(p => p.ToString(), StringComparer.Ordinal)];
    }

    private static string Snapshot(IntervieweeHoldings h, IReadOnlyList<PropositionId> propositions) =>
        string.Join(";", propositions.Select(p => $"{p}:{h.Knowledge.Holds(p)}/{h.Beliefs.Holds(p)}"))
        + "|" + string.Join(";", h.Knowledge.Entries.Select(k => $"{k.Information.Content.Proposition}:{k.Information.Content.Polarity}/{k.Information.Source.Kind}/{k.Grant.Kind}"))
        + "|" + string.Join(";", h.Beliefs.Entries.Select(b => $"{b.Information.Content.Proposition}:{b.Information.Content.Polarity}"));

    // ---- (a) and (b): exhaustive over the loaded package ----

    [Theory]
    [MemberData(nameof(Names))]
    public void A_person_with_no_authored_information_entry_holds_nothing_whatever_else_the_loaded_package_says(string name)
    {
        var world = World(name);
        var propositions = PropositionsOf(world);
        Assert.NotEmpty(propositions);
        Assert.NotEmpty(world.Rules.Items.SelectMany(i => i.Relations));

        foreach (var (alias, person) in world.People)
        {
            var holdings = HoldingsOf(world, person);
            foreach (var p in propositions)
            {
                var knowledgeAuthored = world.Holdings.Any(h => h.Person.Equals(person) && h.IsKnowledge && h.Content.Proposition == p);
                var beliefAuthored = world.Holdings.Any(h => h.Person.Equals(person) && !h.IsKnowledge && h.Content.Proposition == p);
                Assert.True(knowledgeAuthored == holdings.Knowledge.Holds(p), $"{alias} and {p}: knowledge follows the authored entries only");
                Assert.True(beliefAuthored == holdings.Beliefs.Holds(p), $"{alias} and {p}: belief follows the authored entries only");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void No_plan_meaning_for_a_person_includes_a_fact_that_the_person_does_not_hold_unless_an_authored_cover_story_lists_it(string name)
    {
        var world = World(name);
        var propositions = PropositionsOf(world);
        var checkedMeanings = 0;
        foreach (var (alias, person) in world.People)
        {
            var holdings = HoldingsOf(world, person);
            foreach (var topic in propositions)
            {
                var meaning = ResponsePlanner.PlanTopic(holdings, topic);
                if (meaning is not ResponseMeaning.Assert assertion)
                {
                    continue;
                }

                checkedMeanings++;
                var listed = world.Narratives.Where(n => n.Person.Equals(person) && Topic(n.Topic) == topic).SelectMany(n => n.Asserts).ToList();
                foreach (var content in assertion.Content)
                {
                    // R38.4, R38.10: nothing that no entry of the topic lists
                    Assert.True(listed.Contains(content), $"{alias}: {content.Proposition} is asserted for {topic} but no entry of that topic lists it");
                    var exemptList = world.Narratives.Where(n => n.Person.Equals(person) && n.Exemption is not null).SelectMany(n => n.Asserts);
                    Assert.True(holdings.Holds(content.Proposition) || exemptList.Contains(content), $"{alias}: {content.Proposition} is in a meaning but the person neither holds it nor has an authored cover story for it");
                }
            }
        }

        Assert.True(checkedMeanings > 0);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void After_an_authorised_path_the_same_person_holds_the_fact_with_its_source_and_a_holding_alone_grants_no_permission(string name)
    {
        var world = World(name);
        var propositions = PropositionsOf(world);

        // a person who holds a proposition that no entry of the person covers: knowing is not permission to say it
        foreach (var held in world.Holdings.Where(h => h.IsKnowledge))
        {
            var holdings = HoldingsOf(world, held.Person);
            var p = held.Content.Proposition;
            var entry = holdings.Knowledge.For(p).Single();
            Assert.Equal(held.Source, entry.Information.Source.Kind);
            Assert.Equal(KnowledgeGrantKind.AuthoredAssignment, entry.Grant.Kind);
            if (holdings.Narratives.For(holdings.Person, p).Count == 0)
            {
                Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission), ResponsePlanner.PlanTopic(holdings, p));
            }
        }

        // the same person with no authorised path (a person who holds nothing) and then after a grant
        var nobody = world.People.Values.First(person => world.Holdings.All(h => !h.Person.Equals(person)) && world.Narratives.All(n => !n.Person.Equals(person)));
        var topic = propositions[0];
        var before = HoldingsOf(world, nobody);
        Assert.False(before.Holds(topic));
        Assert.IsType<ResponseMeaning.HasNothingToTell>(ResponsePlanner.PlanTopic(before, topic));
        before.Knowledge.Grant(new InformationEntry(new Assertion(topic, Polarity.Affirms), new InformationSource(InformationSourceKind.Communication, Known.Unknown<TimeKnown>())), KnowledgeGrant.ByPermittedEvent(new EventId(EntityIdentity.From(Id("test:event/told")))));
        Assert.True(before.Holds(topic));
        Assert.Equal(KnowledgeGrantKind.PermittedEvent, Assert.Single(before.Knowledge.Entries).Grant.Kind);
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission), ResponsePlanner.PlanTopic(before, topic));
    }

    // ---- (c): a Player assertion or accusation adds nothing ----

    private static string? CheckPlayerClaims(int seed)
    {
        var r = new Random(seed);
        var world = World(SyntheticSpecs.All[r.Next(SyntheticSpecs.All.Count)].Name);
        var propositions = PropositionsOf(world);
        var person = world.People.Values.OrderBy(p => p.Identity.Text, StringComparer.Ordinal).ElementAt(r.Next(world.People.Count));
        var holdings = HoldingsOf(world, person);
        var before = Snapshot(holdings, propositions);

        var units = Enumerable.Range(0, r.Next(1, 7)).Select(i =>
        {
            var intent = r.Next(3) == 0 ? UnitIntent.Question : UnitIntent.Assertion;
            return new QuestionUnit(i, intent == UnitIntent.Question ? $"Fråga {i}?" : $"Påstående eller anklagelse {i}: du gjorde det.", intent, [], null, null, null);
        }).ToList();
        var interpretation = new ValidatedInterpretation("text", units);
        var selections = units.Select(u => new TopicSelection(u.Index, propositions[r.Next(propositions.Count)])).ToList();
        var plan = ResponsePlanner.Plan(holdings, interpretation, selections);
        var session = new InterviewSession(new Reference<PersonKind>(person));
        var claims = new HeardClaims();
        var heard = new HeardStatements();
        foreach (var unit in units.Where(u => u.Intent == UnitIntent.Assertion))
        {
            if (plan.Units[unit.Index].Meaning is not ResponseMeaning.ClaimReceived)
            {
                return $"unit {unit.Index}: a Player assertion was planned as something other than a received claim";
            }

            if (ConversationAcquisition.RecordPlayerClaim(session, new Reference<PersonKind>(person), unit, claims, new WorldInstant(1000 + unit.Index)) != ClaimRecordOutcome.Recorded)
            {
                return $"unit {unit.Index}: the claim was not recorded";
            }
        }

        if (Snapshot(holdings, propositions) != before)
        {
            return "a Player assertion or accusation changed what the interviewee knows or believes";
        }

        if (heard.Count != 0 || claims.Count != units.Count(u => u.Intent == UnitIntent.Assertion))
        {
            return "a claim was recorded as something other than that the Player made it";
        }

        // what the person may say about a topic is the same after the claims as before
        var after = ResponsePlanner.Plan(holdings, interpretation, selections);
        return after.Units.Select(u => Brief(u.Meaning)).SequenceEqual(plan.Units.Select(u => Brief(u.Meaning))) ? null : "the plan changed after the claims";
    }

    private static string Brief(ResponseMeaning meaning) =>
        meaning is ResponseMeaning.Assert a ? "assert:" + string.Join(",", a.Content.Select(c => $"{c.Proposition}:{c.Polarity}")) : meaning.ToString()!;

    /// <summary>Feature: stadens-fall, Property 2. **Validates: Requirements R9.7, R37.7, R38.6**</summary>
    [Fact]
    public void Property_2_a_player_assertion_or_accusation_adds_nothing_to_knowledge_or_belief_on_loaded_content()
    {
        Gen.Int.Sample(seed => CheckPlayerClaims(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckPlayerClaims(seed)}");
    }

    // ---- fixed examples of the corpus on the loaded content ----

    private static ResponseMeaning Plan(string world, string personId, string topic, PersonProvenance provenance = PersonProvenance.Authored)
    {
        var w = World(world);
        return ResponsePlanner.PlanTopic(HoldingsOf(w, EntityId.Authored(EntityKind.Person, Id(personId)), provenance), Topic(topic));
    }

    [Fact]
    public void Fixed_UF_01_an_honest_witness_asked_about_something_the_content_gives_her_nothing_on_has_nothing_to_tell()
    {
        Assert.IsType<ResponseMeaning.HasNothingToTell>(Plan("hamn", "test.hamn:person/gunnel-strand", "test.hamn:prop/nyckeln-vid-bathuset"));
        Assert.IsType<ResponseMeaning.HasNothingToTell>(Plan("hamn", "test.hamn:person/gunnel-strand", "test.hamn:prop/siv-vid-bathuset"));
    }

    [Fact]
    public void Fixed_WH_01_the_person_who_withholds_avoids_the_topic_on_every_repetition_and_defines_no_fact()
    {
        var results = Enumerable.Range(0, 4).Select(_ => Plan("hamn", "test.hamn:person/siv-holm", "test.hamn:prop/siv-vid-bathuset")).ToList();

        Assert.All(results, m => Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), m));
    }

    [Fact]
    public void Fixed_DL_01_the_authored_lie_is_planned_as_the_lie_and_what_Ragnar_really_knows_never_appears()
    {
        var lie = Assert.IsType<ResponseMeaning.Assert>(Plan("hamn", "test.hamn:person/ragnar-ek", "test.hamn:prop/ragnar-var-hemma"));

        var basis = Assert.Single(lie.Basis);
        Assert.Equal(AssertionMode.IntentionallyContraryToBelief, basis.Mode);
        Assert.Equal(HeldAs.NotHeld, basis.HeldAs);
        Assert.Equal([new Assertion(Topic("test.hamn:prop/ragnar-var-hemma"), Polarity.Affirms)], lie.Content.AsEnumerable());
        Assert.DoesNotContain(lie.Content, a => a.Proposition == Topic("test.hamn:prop/ragnar-vid-bathuset"));
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission), Plan("hamn", "test.hamn:person/ragnar-ek", "test.hamn:prop/ragnar-vid-bathuset"));
    }

    [Fact]
    public void Fixed_DW_01_two_witnesses_asked_about_Siv_get_their_own_meaning_and_nothing_of_the_others()
    {
        var gunnel = Plan("hamn", "test.hamn:person/gunnel-strand", "test.hamn:prop/siv-vid-bathuset");
        var tore = Assert.IsType<ResponseMeaning.Assert>(Plan("hamn", "test.hamn:person/tore-nyman", "test.hamn:prop/siv-vid-bathuset"));
        var siv = Plan("hamn", "test.hamn:person/siv-holm", "test.hamn:prop/siv-vid-bathuset");

        Assert.IsType<ResponseMeaning.HasNothingToTell>(gunnel);
        var basis = Assert.Single(tore.Basis);
        Assert.Equal(HeldAs.Belief, basis.HeldAs);
        Assert.Equal(AssertionMode.Belief, basis.Mode);
        Assert.Equal(InformationSourceKind.Inference, basis.Source);
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), siv);
    }

    [Fact]
    public void Fixed_GR_01_a_generated_resident_built_from_a_liar_gets_no_lie_and_no_exemption_and_a_stranger_has_nothing_to_tell()
    {
        Assert.Equal(
            new ResponseMeaning.NoContent(NoContentReason.GeneratedResidentRestricted),
            Plan("hamn", "test.hamn:person/ragnar-ek", "test.hamn:prop/ragnar-var-hemma", PersonProvenance.RuntimeGenerated));
        Assert.IsType<ResponseMeaning.HasNothingToTell>(Plan("hamn", "test.hamn:person/viktor-lind", "test.hamn:prop/ragnar-vid-bathuset", PersonProvenance.RuntimeGenerated));
    }
}
