using CsCheck;
using StadensFall.Core.Information;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Property 2: Knowledge is never granted by case data alone. Validates R9.7, R37.7, R38.6.
/// Covered with the types that exist today: authored grants into <see cref="KnowledgeState"/>, world events applied to
/// <see cref="WorldFacts"/>, statements by other people in the <see cref="StatementLog"/>, and the could-not-know rule of
/// <see cref="PniConsistency"/> as the stand-in for "no allowed response meaning includes the fact". Not covered (no type
/// exists yet): Player assertions and accusations, loaded case data, allowed response meanings. See the milestone tracker.
/// </summary>
public class KnowledgeNotGrantedPropertyTests
{
    private const int PropositionCount = 4;
    private const int PersonCount = 3;

    private sealed record Grant(int Person, int Proposition, bool Affirms);

    private sealed record Said(int Speaker, int Proposition, bool Affirms, int Mode);

    private sealed record WorldChange(int Proposition, bool Truth);

    private static PropositionId Prop(int i) => Info.Prop("p" + i);

    private static StadensFall.Core.Identity.Reference<StadensFall.Core.Identity.PersonKind> Person(int i) => Info.Person("s" + i);

    private static Assertion Claim(int proposition, bool affirms) => affirms ? Info.Yes(Prop(proposition)) : Info.No(Prop(proposition));

    private static readonly Gen<Grant> GrantGen = Gen.Select(
        Gen.Int[0, PersonCount - 1], Gen.Int[0, PropositionCount - 1], Gen.Bool, (p, f, a) => new Grant(p, f, a));

    private static readonly Gen<Said> SaidGen = Gen.Select(
        Gen.Int[0, PersonCount - 1], Gen.Int[0, PropositionCount - 1], Gen.Bool, Gen.Int[0, 3], (s, f, a, m) => new Said(s, f, a, m));

    private static readonly Gen<WorldChange> WorldGen = Gen.Select(
        Gen.Int[0, PropositionCount - 1], Gen.Bool, (f, t) => new WorldChange(f, t));

    private static readonly AssertionMode[] Modes =
        [AssertionMode.Observation, AssertionMode.Belief, AssertionMode.Report, AssertionMode.IntentionallyContraryToBelief];

    private static PniEntry EntryFor(int person, int index, AssertionMode mode, Assertion assertion) =>
        new(
            new PniEntryId(Info.Authored("test:pni/e" + person + "-" + index)),
            Person(person),
            assertion.Proposition,
            mode,
            DisclosurePermission.Disclose,
            PniAuthorship.AuthoredByMystery,
            [assertion],
            contraryTo: mode == AssertionMode.IntentionallyContraryToBelief ? [assertion.Proposition] : null);

    /// <summary>**Validates: Requirements R9.7, R37.7, R38.6**</summary>
    [Fact]
    public void Property_2_knowledge_is_never_granted_by_case_data_alone()
    {
        Gen.Select(GrantGen.List[0, 6], WorldGen.List[0, 8], SaidGen.List[0, 10], (grants, world, said) => (grants, world, said)).Sample(t =>
        {
            var knowledge = Enumerable.Range(0, PersonCount).Select(i => new KnowledgeState(Person(i))).ToArray();
            var beliefs = Enumerable.Range(0, PersonCount).Select(i => new BeliefState(Person(i))).ToArray();
            var facts = new WorldFacts();
            var log = new StatementLog();

            // Case data: authored grants, the objective world, and what people say. Only the grants may reach KnowledgeState.
            foreach (var g in t.grants)
            {
                knowledge[g.Person].Grant(Info.Entry(Claim(g.Proposition, g.Affirms)), Info.Assigned());
            }

            for (var i = 0; i < t.world.Count; i++)
            {
                facts.Apply(Info.WorldEvent(Info.Event("w" + i), EventProvenance.Authored, Info.Set(Prop(t.world[i].Proposition), t.world[i].Truth)));
            }

            for (var i = 0; i < t.said.Count; i++)
            {
                var s = t.said[i];
                var mode = Modes[s.Mode];
                log.Append(new Statement(
                    Info.Stmt(1000 + i), Person(s.Speaker), StatementKind.Assertion, [Claim(s.Proposition, s.Affirms)],
                    Known.Unknown<StadensFall.Core.Time.TimeKnown>(), Info.At(1000 + i), Certainty.Medium, mode,
                    permittedBy: mode == AssertionMode.IntentionallyContraryToBelief ? new PniEntryId(Info.Authored("test:pni/l" + i)) : null));
            }

            for (var p = 0; p < PersonCount; p++)
            {
                // Knowledge is exactly the authored grants for that person: no fact, statement or truth added anything.
                var expected = t.grants.Where(g => g.Person == p).Select(g => Claim(g.Proposition, g.Affirms)).ToArray();
                if (!knowledge[p].Entries.Select(e => e.Information.Content).SequenceEqual(expected)
                    || knowledge[p].Entries.Any(e => e.Grant.Kind != KnowledgeGrantKind.AuthoredAssignment)
                    || beliefs[p].Entries.Count != 0)
                {
                    return false;
                }

                // For every fact the person has no grant for, no permitted assertion without an authored exemption is allowed.
                var context = new PniCheckContext(knowledge[p], beliefs[p], [], log);
                for (var f = 0; f < PropositionCount; f++)
                {
                    if (t.grants.Any(g => g.Person == p && g.Proposition == f))
                    {
                        continue;
                    }

                    if (knowledge[p].Holds(Prop(f)))
                    {
                        return false;
                    }

                    foreach (var mode in Modes)
                    {
                        foreach (var affirms in new[] { true, false })
                        {
                            var findings = PniConsistency.Check(EntryFor(p, f, mode, Claim(f, affirms)), context);
                            if (!findings.Any(v => v.Kind == PniViolationKind.CouldNotKnow && Equals(v.Proposition, Prop(f))))
                            {
                                return false;
                            }
                        }
                    }
                }
            }

            return true;
        });
    }

    [Fact]
    public void A_true_world_fact_and_another_persons_statement_leave_a_person_without_knowledge_of_it()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("w0"), EventProvenance.Authored, Info.Set(Prop(0), true)));
        var log = new StatementLog();
        log.Append(Info.Say(1000, Person(1), [Info.Yes(Prop(0))]));
        var anna = new KnowledgeState(Person(0));
        Assert.False(anna.Holds(Prop(0)));
        var entry = EntryFor(0, 0, AssertionMode.Belief, Info.Yes(Prop(0)));
        var findings = PniConsistency.Check(entry, new PniCheckContext(anna, new BeliefState(Person(0)), [], log));
        Assert.Contains(findings, v => v.Kind == PniViolationKind.CouldNotKnow);
    }
}
