using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Validation;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// Feature: stadens-fall, Property 34: Scenario and world-semantic validation (task 2.16; requirements R9.10, R38.3; content contracts 3.8, 3.11).
/// <para>
/// <b>Scope of this file.</b> Of the fault classes of Property 34, only one is defined precisely enough, and has the content forms it needs, at M01: an authored lie,
/// belief, report or observation that asserts what the character could not know, or that is inconsistent with the character's authored knowledge and beliefs
/// (R9.10, <c>SFC-SCEN-003</c>). The other classes (unmodelled-boundary evidence, history contradiction, dated-value overwrite, missing required evidence image or
/// interior, later-Mystery solvability) have no content kind to run on and are reported as blocked (content contracts 3.11 and the task 2.16 report). The checks
/// of prior statements and of the authorised change event need a statement form and an event kind, which do not exist either. Each deferred class is scheduled in
/// the task that introduces its content kind, with its Property 34 retest (tasks.md, Owner decision of 2026-12-31, contracts 3.11); none is verified here.
/// </para>
/// <para>
/// <b>Owner decisions on the <c>information_entry</c> kind (contracts 3.11).</b> Knowledge or belief, polarity and source are separate fields, and a holding grants no
/// disclosure permission and states no objective fact (metamorphic property and schema theory below). A holding of a protected proposition is stored under a protected
/// entry point (<c>SFC-SCEN-006</c>), and the narrative entry that discloses it is unaffected (placement property below).
/// </para>
/// <para>
/// <b>Property.</b> For any holding of one person (authored knowledge and beliefs of the <c>information_entry</c> kind, with direct observation or hearsay as source)
/// and any narrative entry of that person (every mode, every assertion set, with or without an authored cover story), the validator reports exactly the findings of
/// R9.10 that the oracle below derives, and nothing else. Holdings of another person never count.
/// </para>
/// <para>
/// <b>Oracle, independent of <c>PniConsistency</c>.</b> It is written from the rules of R9.10 and contracts 3.8 and shares no code with the engine: an observation
/// needs a first-hand holding of the same polarity, a belief or report needs a holding of the same polarity and contradicts one of the opposite polarity, a lie needs
/// a declared contrary basis that is held, does not repeat what is held and declares every held proposition it contradicts, and every assertion about a
/// proposition that the person does not hold needs the authored cover story (the exemption). The exemption never grants a holding: it only waives could-not-know.
/// </para>
/// </summary>
public sealed class ScenarioSemanticsPropertyTests
{
    private const string Narrative = "case/definitions/narrative.json";
    /// <summary>The fixture's holding of the protected proposition lives here (contracts 3.11: a holding of protected information is stored under a protected entry point).</summary>
    private const string Knowledge = "case/protected/knowledge.json";
    private const string Truth = "case/protected/truth.json";
    private const string People = "town/definitions/people.json";
    private const string Anna = "test:person/anna";
    private const string Bertil = "test:person/bertil";
    private const string EntryId = "test:pni/p34-entry";
    private const string CoverId = "test:cover/p34-entry";
    private const int Propositions = 4;

    private static string P(int i) => $"test:prop/p34-{i}";

    /// <summary>One person's holding of one proposition: 0 none, 1 knows it, 2 knows the opposite, 3 believes it, 4 believes the opposite.</summary>
    private sealed record Scenario(
        int[] AnnaHolds,
        bool[] AnnaFirstHand,
        int[] BertilHolds,
        int Mode,
        bool Disclose,
        int[] Asserts,
        int ContraryMask,
        bool Exempt,
        bool Reverse)
    {
        public override string ToString() =>
            $"anna holds [{string.Join(",", AnnaHolds)}] first-hand [{string.Join(",", AnnaFirstHand.Select(b => b ? 1 : 0))}], bertil holds [{string.Join(",", BertilHolds)}], mode {Modes[Mode]}, " +
            $"{(Disclose ? "disclose" : "withhold")}, asserts [{string.Join(",", Asserts)}] (0 none, 1 affirms, 2 denies), contrary mask {ContraryMask}, exempt {Exempt}, reversed {Reverse}";
    }

    private static readonly string[] Modes = ["observation", "belief", "report", "intentionally_contrary_to_belief", "omission"];

    private static readonly Gen<Scenario> ScenarioGen = Gen.Select(
        Gen.Int[0, 4].Array[Propositions],
        Gen.Bool.Array[Propositions],
        Gen.Int[0, 4].Array[Propositions],
        Gen.Select(Gen.Int[0, 4], Gen.Bool, Gen.Int[0, 2].Array[Propositions], (mode, disclose, asserts) => (mode, disclose, asserts)),
        Gen.Select(Gen.OneOf(Gen.Const(0), Gen.Int[0, (1 << Propositions) - 1]), Gen.Bool, Gen.Bool, (mask, exempt, reverse) => (mask, exempt, reverse)),
        (annaHolds, firstHand, bertilHolds, shape, extras) =>
            new Scenario(annaHolds, firstHand, bertilHolds, shape.mode, shape.disclose, shape.asserts, shape.mode == 3 ? extras.mask : 0, extras.exempt, extras.reverse));

    // ---- the oracle -------------------------------------------------------------------------------------------------------------------------------------------

    private static bool HasCover(Scenario s) => s.Exempt && s.Mode != 0 && s.Asserts.Any(a => a != 0);

    private static bool IsLie(Scenario s) => s.Mode == 3;

    /// <summary>What R9.10 says about the entry, as "kind|proposition" strings (empty proposition for an entry-level finding).</summary>
    private static List<string> Expected(Scenario s)
    {
        var findings = new List<string>();
        var asserted = Enumerable.Range(0, Propositions).Where(i => s.Asserts[i] != 0).ToList();
        var exempt = HasCover(s);
        bool Holds(int i) => s.AnnaHolds[i] != 0;
        bool HoldsPolarity(int i, int polarity) => ((s.AnnaHolds[i] == 1 || s.AnnaHolds[i] == 3) && polarity == 1) || ((s.AnnaHolds[i] == 2 || s.AnnaHolds[i] == 4) && polarity == 2);
        bool FirstHand(int i, int polarity) => HoldsPolarity(i, polarity) && s.AnnaFirstHand[i];

        if (s.Mode == 4 && asserted.Count > 0)
        {
            findings.Add("OmissionAssertsContent|");
        }

        if (!s.Disclose && s.Mode != 4)
        {
            findings.Add("WithholdMustBeOmission|");
        }

        if (s.Disclose && s.Mode != 4 && asserted.Count == 0)
        {
            findings.Add("DisclosureWithoutContent|");
        }

        foreach (var i in asserted)
        {
            var polarity = s.Asserts[i];
            switch (s.Mode)
            {
                case 0 when !FirstHand(i, polarity) && !exempt:
                    findings.Add($"CouldNotKnow|{P(i)}");
                    break;
                case 1 or 2:
                    if (HoldsPolarity(i, polarity))
                    {
                        break;
                    }

                    if (Holds(i))
                    {
                        findings.Add($"ContradictsHeldInformation|{P(i)}");
                    }
                    else if (!exempt)
                    {
                        findings.Add($"CouldNotKnow|{P(i)}");
                    }

                    break;
                case 3:
                    if (Holds(i))
                    {
                        // Exactly one polarity is held per proposition in this generator, so "same" and "opposite" exclude each other.
                        if (HoldsPolarity(i, polarity))
                        {
                            findings.Add($"LieAssertsHeldInformation|{P(i)}");
                        }
                        else if ((s.ContraryMask & (1 << i)) == 0)
                        {
                            findings.Add($"LieUndeclaredContradiction|{P(i)}");
                        }
                    }
                    else if (!exempt)
                    {
                        findings.Add($"CouldNotKnow|{P(i)}");
                    }

                    break;
            }
        }

        if (IsLie(s))
        {
            if (s.ContraryMask == 0)
            {
                findings.Add("LieHasNoContraryBasis|");
            }

            for (var i = 0; i < Propositions; i++)
            {
                if ((s.ContraryMask & (1 << i)) != 0 && !Holds(i))
                {
                    findings.Add($"LieContraryToUnheldProposition|{P(i)}");
                }
            }
        }

        findings.Sort(StringComparer.Ordinal);
        return findings;
    }

    private static readonly Regex Finding = new(@"what the character holds: (?<kind>\w+)(?: \((?<proposition>[^)]*)\))?\.$", RegexOptions.CultureInvariant);

    private static List<string> Actual(ContentValidationResult result, string entryId)
    {
        var found = Errors(result).Where(e => e.Code == DiagnosticCodes.ScenPniInconsistent && e.Subject.EntityId == entryId).Select(e =>
        {
            var m = Finding.Match(e.Message);
            Assert.True(m.Success, "Unexpected message: " + e.Message);
            return m.Groups["kind"].Value + "|" + m.Groups["proposition"].Value;
        }).ToList();
        found.Sort(StringComparer.Ordinal);
        return found;
    }

    // ---- rendering ----------------------------------------------------------------------------------------------------------------------------------------------

    private static JsonObject Info(string person, int proposition, int holds, bool firstHand) => new()
    {
        ["id"] = $"test:info/p34-{(person == Anna ? "anna" : "bertil")}-{proposition}",
        ["kind"] = "information_entry",
        ["person"] = person,
        ["proposition"] = P(proposition),
        ["polarity"] = holds is 1 or 3 ? "affirms" : "denies",
        ["state"] = holds is 1 or 2 ? "knowledge" : "belief",
        ["source"] = firstHand ? "direct_observation" : "communication",
    };

    private static FixtureSet Render(Scenario s)
    {
        var set = Fixture();
        var indices = Enumerable.Range(0, Propositions).ToList();
        foreach (var i in s.Reverse ? Enumerable.Reverse(indices) : indices)
        {
            set.AddDefinition(Narrative, new JsonObject { ["id"] = P(i), ["kind"] = "proposition", ["visibility"] = "public" }.ToJsonString());
            if (s.AnnaHolds[i] != 0)
            {
                set.AddDefinition(Narrative, Info(Anna, i, s.AnnaHolds[i], s.AnnaFirstHand[i]).ToJsonString());
            }

            if (s.BertilHolds[i] != 0)
            {
                set.AddDefinition(Narrative, Info(Bertil, i, s.BertilHolds[i], true).ToJsonString());
            }
        }

        var entry = new JsonObject
        {
            ["id"] = EntryId,
            ["kind"] = "narrative_entry",
            ["person"] = Anna,
            ["topic"] = P(s.Asserts.ToList().FindIndex(a => a != 0) is var t and >= 0 ? t : 0),
            ["mode"] = Modes[s.Mode],
            ["permission"] = s.Disclose ? "disclose" : "withhold",
            ["authorship"] = "authored_by_mystery",
            ["asserts"] = new JsonArray([.. indices.Where(i => s.Asserts[i] != 0).Select(i => (JsonNode)new JsonObject { ["proposition"] = P(i), ["polarity"] = s.Asserts[i] == 1 ? "affirms" : "denies" })]),
        };
        if (s.ContraryMask != 0)
        {
            entry["contrary_to"] = new JsonArray([.. indices.Where(i => (s.ContraryMask & (1 << i)) != 0).Select(i => (JsonNode)JsonValue.Create(P(i))!)]);
        }

        if (HasCover(s))
        {
            entry["knowledge_exemption"] = CoverId;
            set.AddDefinition(Narrative, new JsonObject
            {
                ["id"] = CoverId,
                ["kind"] = "cover_story",
                ["entry"] = EntryId,
                ["covers"] = new JsonArray([.. indices.Where(i => s.Asserts[i] != 0).Select(i => (JsonNode)new JsonObject { ["proposition"] = P(i), ["polarity"] = s.Asserts[i] == 1 ? "affirms" : "denies" })]),
            }.ToJsonString());
        }

        set.AddDefinition(Narrative, entry.ToJsonString());
        return set;
    }

    private static FixtureSet Fixture() => FixtureSet.Load("scenario-valid");

    // ---- Property 34, lie and narrative consistency ---------------------------------------------------------------------------------------------------------

    /// <summary>**Validates: Requirements R9.10, R38.3**</summary>
    [Fact]
    public void Property_34_a_narrative_entry_is_reported_exactly_when_it_asserts_what_the_person_could_not_know_or_contradicts_what_the_person_holds()
    {
        // Feature: stadens-fall, Property 34: Scenario and world-semantic validation
        var rejected = 0;
        var accepted = 0;
        var kinds = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        ScenarioGen.Sample(
            s =>
            {
                var expected = Expected(s);
                var result = Validate(Render(s));
                var actual = Actual(result, EntryId);
                Assert.True(
                    expected.SequenceEqual(actual),
                    $"Expected [{string.Join(", ", expected)}], reported [{string.Join(", ", actual)}]. All errors: {string.Join(" | ", Errors(result).Select(e => e.Code + " " + e.Subject.EntityId))}");

                // Nothing else is wrong with the generated content: the only errors are the findings of R9.10.
                Assert.All(Errors(result), e => Assert.Equal(DiagnosticCodes.ScenPniInconsistent, e.Code));

                if (expected.Count == 0)
                {
                    Interlocked.Increment(ref accepted);
                }
                else
                {
                    Interlocked.Increment(ref rejected);
                    foreach (var finding in expected)
                    {
                        kinds.AddOrUpdate(finding.Split('|')[0], 1, (_, n) => n + 1);
                    }
                }
            },
            iter: 300,
            print: s => s.ToString());

        // The sample is not vacuous: both outcomes occur. The coverage of every finding class does not depend on the seed: see the fixed scenarios below.
        Assert.True(accepted > 0 && rejected > 0, $"accepted {accepted}, rejected {rejected}, finding classes {string.Join(",", kinds.Keys.Order(StringComparer.Ordinal))}");
    }

    private static Scenario Fixed(int[] annaHolds, int mode, bool disclose, int[] asserts, int contraryMask = 0, bool exempt = false, bool[]? firstHand = null) =>
        new(annaHolds, firstHand ?? [true, true, true, true], [0, 0, 0, 0], mode, disclose, asserts, contraryMask, exempt, false);

    /// <summary>One fixed scenario for each finding class and for the permitted forms, so that no class depends on the seed of the sampled property.</summary>
    [Fact]
    public void Every_finding_class_is_produced_and_every_permitted_form_is_accepted_by_a_fixed_scenario()
    {
        var cases = new (string Name, Scenario Scenario, string[] Expected)[]
        {
            ("could not know", Fixed([0, 0, 0, 0], 1, true, [1, 0, 0, 0]), ["CouldNotKnow|" + P(0)]),
            ("contradicts held information", Fixed([2, 0, 0, 0], 2, true, [1, 0, 0, 0]), ["ContradictsHeldInformation|" + P(0)]),
            ("observation by hearsay", Fixed([1, 0, 0, 0], 0, true, [1, 0, 0, 0], firstHand: [false, true, true, true]), ["CouldNotKnow|" + P(0)]),
            ("lie without basis", Fixed([0, 0, 0, 0], 3, true, [1, 0, 0, 0], 0, true), ["LieHasNoContraryBasis|"]),
            ("lie contrary to an unheld proposition", Fixed([0, 0, 0, 0], 3, true, [1, 0, 0, 0], 2, true), ["LieContraryToUnheldProposition|" + P(1)]),
            ("lie that asserts what is held", Fixed([1, 1, 0, 0], 3, true, [1, 0, 0, 0], 2), ["LieAssertsHeldInformation|" + P(0)]),
            ("lie with an undeclared contradiction", Fixed([2, 1, 0, 0], 3, true, [1, 0, 0, 0], 2), ["LieUndeclaredContradiction|" + P(0)]),
            ("omission that asserts", Fixed([1, 0, 0, 0], 4, false, [1, 0, 0, 0]), ["OmissionAssertsContent|"]),
            ("withholding that is not an omission", Fixed([1, 0, 0, 0], 1, false, [1, 0, 0, 0]), ["WithholdMustBeOmission|"]),
            ("disclosure without content", Fixed([0, 0, 0, 0], 1, true, [0, 0, 0, 0]), ["DisclosureWithoutContent|"]),
            ("a belief that the person holds", Fixed([3, 0, 0, 0], 1, true, [1, 0, 0, 0]), []),
            ("a first-hand observation", Fixed([1, 0, 0, 0], 0, true, [1, 0, 0, 0]), []),
            ("a cover story permits an unheld assertion", Fixed([0, 0, 0, 0], 1, true, [1, 2, 0, 0], 0, true), []),
            ("an authored lie with a held basis and a cover story", Fixed([2, 0, 0, 0], 3, true, [0, 1, 0, 0], 1, true), []),
            ("a withholding omission", Fixed([0, 0, 0, 0], 4, false, [0, 0, 0, 0]), []),
        };
        foreach (var (name, scenario, expected) in cases)
        {
            Assert.True(Expected(scenario).SequenceEqual(expected.Order(StringComparer.Ordinal)), $"The oracle disagrees with the case '{name}': [{string.Join(", ", Expected(scenario))}]");
            var result = Validate(Render(scenario));
            var actual = Actual(result, EntryId);
            Assert.True(actual.SequenceEqual(expected.Order(StringComparer.Ordinal)), $"{name}: expected [{string.Join(", ", expected)}], reported [{string.Join(", ", actual)}]. {string.Join(" | ", Errors(result).Select(e => e.Code + " " + e.Message))}");
            Assert.All(Errors(result), e => Assert.Equal(DiagnosticCodes.ScenPniInconsistent, e.Code));
        }
    }

    // ---- fixed examples ---------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_authored_lie_of_the_fixture_is_consistent_because_the_person_holds_what_it_is_contrary_to()
    {
        Assert.Empty(Errors(Validate(Fixture())));
    }

    [Fact]
    public void Removing_the_authored_holding_makes_the_lie_a_finding_with_no_basis_to_be_contrary_to()
    {
        var set = Fixture().Remove(Knowledge);
        var errors = Errors(Validate(set));
        Assert.Equal(["LieContraryToUnheldProposition|test:prop/real-culprit"], Actual(Validate(set), "test:pni/anna-alibi"));
        Assert.All(errors, e => Assert.Equal(DiagnosticCodes.ScenPniInconsistent, e.Code));
    }

    [Fact]
    public void A_holding_in_a_package_outside_the_dependency_closure_of_the_entry_does_not_count()
    {
        // The case package depends on the town package, not the other way round. A narrative entry of the town package does not see a holding that the case package
        // contributes for the same person (it is outside the entry's closure), so the holding grants nothing there. The same entry in the case package sees it.
        JsonObject Entry(string id) => new()
        {
            ["id"] = id,
            ["kind"] = "narrative_entry",
            ["person"] = Anna,
            ["topic"] = "test:prop/p34-closure",
            ["mode"] = "belief",
            ["permission"] = "disclose",
            ["authorship"] = "authored_by_mystery",
            ["asserts"] = new JsonArray(new JsonObject { ["proposition"] = "test:prop/p34-closure", ["polarity"] = "affirms" }),
        };

        var set = Fixture()
            .AddDefinition(People, new JsonObject { ["id"] = "test:prop/p34-closure", ["kind"] = "proposition", ["visibility"] = "public" }.ToJsonString())
            .AddDefinition(People, Entry("test:pni/p34-in-town").ToJsonString())
            .AddDefinition(Narrative, Entry("test:pni/p34-in-case").ToJsonString())
            .AddDefinition(Narrative, new JsonObject
            {
                ["id"] = "test:info/p34-closure",
                ["kind"] = "information_entry",
                ["person"] = Anna,
                ["proposition"] = "test:prop/p34-closure",
                ["polarity"] = "affirms",
                ["state"] = "belief",
                ["source"] = "communication",
            }.ToJsonString());
        var result = Validate(set);
        Assert.All(Errors(result), e => Assert.Equal(DiagnosticCodes.ScenPniInconsistent, e.Code));
        Assert.Equal(["CouldNotKnow|test:prop/p34-closure"], Actual(result, "test:pni/p34-in-town"));
        Assert.Empty(Actual(result, "test:pni/p34-in-case"));
    }

    [Fact]
    public void An_information_entry_with_an_unknown_state_or_a_member_outside_the_form_is_a_schema_error()
    {
        var bad = Fixture().EditDefinition(Knowledge, "test:info/anna-knows-real-culprit", d => d["state"] = "certain");
        Assert.Contains(Errors(Validate(bad)), e => e.Code.StartsWith("SFC-SCHEMA-", StringComparison.Ordinal));
        var extra = Fixture().EditDefinition(Knowledge, "test:info/anna-knows-real-culprit", d => d["certainty"] = "high");
        Assert.Contains(Errors(Validate(extra)), e => e.Code.StartsWith("SFC-SCHEMA-", StringComparison.Ordinal));
    }

    [Fact]
    public void A_template_cannot_hold_information_where_a_person_is_required()
    {
        var set = Fixture().EditDefinition(Knowledge, "test:info/anna-knows-real-culprit", d => d["person"] = "test:template/shopkeeper");
        Assert.Contains(DiagnosticCodes.RefTemplateUsedAsEntity, Errors(Validate(set)).Select(e => e.Code));
    }

    // ---- Owner decision 2 (task 2.16): what a holding is not -----------------------------------------------------------------------------------------------------

    private static readonly string[] StructuralKinds = ["OmissionAssertsContent", "WithholdMustBeOmission", "DisclosureWithoutContent"];

    /// <summary>The structural findings of contracts 3.8, written from the mode, the permission and the assertion list only: a holding is not an input.</summary>
    private static List<string> StructuralExpected(Scenario s)
    {
        var asserted = s.Asserts.Any(a => a != 0);
        var result = new List<string>();
        if (s.Mode == 4 && asserted)
        {
            result.Add("OmissionAssertsContent|");
        }

        if (!s.Disclose && s.Mode != 4)
        {
            result.Add("WithholdMustBeOmission|");
        }

        if (s.Disclose && s.Mode != 4 && !asserted)
        {
            result.Add("DisclosureWithoutContent|");
        }

        result.Sort(StringComparer.Ordinal);
        return result;
    }

    private static List<string> Others(ContentValidationResult result) =>
        [.. result.Diagnostics.Where(d => d.Subject.EntityId != EntryId && d.Subject.EntityId?.StartsWith("test:info/p34-", StringComparison.Ordinal) != true)
            .Select(d => $"{d.Severity} {d.Code} {d.Subject.EntityId}").Order(StringComparer.Ordinal)];

    /// <summary>
    /// **Validates: Requirements R9.7, R9.8, R9.10, R38.3** (Owner decision 2 of task 2.16). Metamorphic: the same narrative entry is validated with the generated holdings
    /// of its person and with no holdings at all. What the entry may disclose (its permission and the structural findings that depend on it) is the same in both, so a
    /// holding never makes a disclosure valid and never forbids a withholding, and no other subject (propositions, cover story) is affected by any holding: a
    /// holding is not a world fact and not a permission.
    /// </summary>
    [Fact]
    public void Property_34_an_information_entry_never_changes_a_disclosure_permission_or_any_other_definition()
    {
        // Feature: stadens-fall, Property 34: Scenario and world-semantic validation
        ScenarioGen.Sample(
            s =>
            {
                var bare = s with { AnnaHolds = [0, 0, 0, 0], BertilHolds = [0, 0, 0, 0] };
                var withHoldings = Validate(Render(s));
                var withoutHoldings = Validate(Render(bare));
                var expected = StructuralExpected(s);
                Assert.Equal(expected, Actual(withHoldings, EntryId).Where(f => StructuralKinds.Contains(f.Split('|')[0])).ToList());
                Assert.Equal(expected, Actual(withoutHoldings, EntryId).Where(f => StructuralKinds.Contains(f.Split('|')[0])).ToList());
                Assert.Equal(Others(withoutHoldings), Others(withHoldings));
            },
            iter: 150,
            print: s => s.ToString());
    }

    /// <summary>
    /// **Validates: Requirements R9.7, R9.8, R9.10** (Owner decision 2). Knowledge or belief, the polarity and the source are separate fields: every combination
    /// is valid content, and the check reads each only where its rule says so. An observation is backed only by a held item of the same polarity whose source is a
    /// direct observation, whatever the state. A belief assertion is backed by a held item of the same polarity whatever the state and the source (R9.10).
    /// </summary>
    [Theory]
    [InlineData("direct_observation")]
    [InlineData("communication")]
    [InlineData("public_report")]
    [InlineData("record")]
    [InlineData("inference")]
    [InlineData("prior_experience")]
    [InlineData("authored_assignment")]
    public void Knowledge_belief_polarity_and_source_are_independent_fields_and_nothing_is_inferred_between_them(string source)
    {
        foreach (var state in new[] { "knowledge", "belief" })
        {
            foreach (var polarity in new[] { "affirms", "denies" })
            {
                foreach (var (mode, backed) in new[] { ("observation", source == "direct_observation"), ("belief", true) })
                {
                    var set = Fixture();
                    set.AddDefinition(Narrative, new JsonObject { ["id"] = P(0), ["kind"] = "proposition", ["visibility"] = "public" }.ToJsonString());
                    set.AddDefinition(Narrative, new JsonObject
                    {
                        ["id"] = "test:info/p34-anna-0",
                        ["kind"] = "information_entry",
                        ["person"] = Anna,
                        ["proposition"] = P(0),
                        ["polarity"] = polarity,
                        ["state"] = state,
                        ["source"] = source,
                    }.ToJsonString());
                    set.AddDefinition(Narrative, new JsonObject
                    {
                        ["id"] = EntryId,
                        ["kind"] = "narrative_entry",
                        ["person"] = Anna,
                        ["topic"] = P(0),
                        ["mode"] = mode,
                        ["permission"] = "disclose",
                        ["authorship"] = "authored_by_mystery",
                        ["asserts"] = new JsonArray(new JsonObject { ["proposition"] = P(0), ["polarity"] = "affirms" }),
                    }.ToJsonString());
                    var result = Validate(set);
                    var actual = Actual(result, EntryId);
                    var expected = polarity == "affirms" ? (backed ? [] : new List<string> { "CouldNotKnow|" + P(0) }) : (mode == "belief" ? ["ContradictsHeldInformation|" + P(0)] : ["CouldNotKnow|" + P(0)]);
                    Assert.True(
                        expected.SequenceEqual(actual),
                        $"{state} {polarity} from {source}, {mode} entry: expected [{string.Join(", ", expected)}], reported [{string.Join(", ", actual)}].");
                    Assert.All(Errors(result), e => Assert.Equal(DiagnosticCodes.ScenPniInconsistent, e.Code));
                }
            }
        }
    }

    /// <summary>A holding states what a person holds, nothing more: the closed schema has no member for a truth value, a permission, a disclosure or a provenance.</summary>
    [Theory]
    [InlineData("truth")]
    [InlineData("true")]
    [InlineData("objective")]
    [InlineData("permission")]
    [InlineData("disclosure")]
    [InlineData("provenance")]
    [InlineData("certainty")]
    public void An_information_entry_has_no_member_for_truth_permission_disclosure_or_provenance(string member)
    {
        var set = Fixture().EditDefinition(Knowledge, "test:info/anna-knows-real-culprit", d => d[member] = "yes");
        Assert.Contains(Errors(Validate(set)), e => e.Code.StartsWith("SFC-SCHEMA-", StringComparison.Ordinal));
    }

    [Fact]
    public void A_withholding_entry_stays_a_withholding_when_the_person_holds_the_topic()
    {
        // Anna holds the protected proposition (the fixture). A disclosing entry without content is still a finding, and a withholding omission is still accepted.
        var set = Fixture();
        set.AddDefinition(Narrative, """{"id":"test:pni/p34-silent","kind":"narrative_entry","person":"test:person/anna","topic":"test:prop/real-culprit","mode":"omission","permission":"withhold","authorship":"authored_by_mystery"}""");
        set.AddDefinition(Narrative, """{"id":"test:pni/p34-empty","kind":"narrative_entry","person":"test:person/anna","topic":"test:prop/real-culprit","mode":"belief","permission":"disclose","authorship":"authored_by_mystery"}""");
        var result = Validate(set);
        Assert.Empty(Actual(result, "test:pni/p34-silent"));
        Assert.Equal(["DisclosureWithoutContent|"], Actual(result, "test:pni/p34-empty"));
    }

    // ---- Owner decision 5 (task 2.16): placement of a holding of protected information ---------------------------------------------------------------------------

    private sealed record Placement(bool Protected, bool UnderProtected, bool Denies, bool Knowledge, int Source)
    {
        public override string ToString() =>
            $"proposition {(Protected ? "protected" : "public")}, holding under {(UnderProtected ? "protected/" : "definitions/")}, {(Denies ? "denies" : "affirms")}, {(Knowledge ? "knowledge" : "belief")}, source {Sources[Source]}";
    }

    private static readonly string[] Sources = ["direct_observation", "communication", "public_report", "record", "inference", "prior_experience", "authored_assignment"];

    private const string PlacedProposition = "test:prop/p34-place";
    private const string PlacedHolding = "test:info/p34-place";
    private const string PlacedEntry = "test:pni/p34-place";

    private static readonly Gen<Placement> PlacementGen = Gen.Select(Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool, Gen.Int[0, 6], (p, u, d, k, s) => new Placement(p, u, d, k, s));

    private static FixtureSet RenderPlacement(Placement p)
    {
        var set = Fixture();
        set.AddDefinition(p.Protected ? Truth : Narrative, new JsonObject { ["id"] = PlacedProposition, ["kind"] = "proposition", ["visibility"] = p.Protected ? "protected" : "public" }.ToJsonString());
        set.AddDefinition(p.UnderProtected ? Truth : Narrative, new JsonObject
        {
            ["id"] = PlacedHolding,
            ["kind"] = "information_entry",
            ["person"] = Anna,
            ["proposition"] = PlacedProposition,
            ["polarity"] = p.Denies ? "denies" : "affirms",
            ["state"] = p.Knowledge ? "knowledge" : "belief",
            ["source"] = Sources[p.Source],
        }.ToJsonString());

        // The disclosure path: a report that states exactly what the person holds. Its placement is in the public definitions in every sample.
        set.AddDefinition(Narrative, new JsonObject
        {
            ["id"] = PlacedEntry,
            ["kind"] = "narrative_entry",
            ["person"] = Anna,
            ["topic"] = PlacedProposition,
            ["mode"] = "report",
            ["permission"] = "disclose",
            ["authorship"] = "authored_by_mystery",
            ["asserts"] = new JsonArray(new JsonObject { ["proposition"] = PlacedProposition, ["polarity"] = p.Denies ? "denies" : "affirms" }),
        }.ToJsonString());
        return set;
    }

    /// <summary>
    /// **Validates: Requirements R9.10, R38.3** (Owner decision 5 of task 2.16, design D14). A holding of a protected proposition is accepted under a protected
    /// entry point and is <c>SFC-SCEN-006</c> anywhere else. A holding of a public proposition is accepted under either. The narrative entry that discloses what
    /// the person holds is never affected by where the holding is stored.
    /// </summary>
    [Fact]
    public void Property_34_a_holding_of_a_protected_proposition_must_be_stored_under_a_protected_entry_point_and_disclosure_is_unaffected()
    {
        // Feature: stadens-fall, Property 34: Scenario and world-semantic validation
        PlacementGen.Sample(
            p =>
            {
                var result = Validate(RenderPlacement(p));
                var expectedMisplaced = p.Protected && !p.UnderProtected;
                var errors = Errors(result);
                Assert.True(
                    errors.Count == (expectedMisplaced ? 1 : 0),
                    $"Expected {(expectedMisplaced ? "one finding" : "no error")}, reported: {string.Join(" | ", errors.Select(e => e.Code + " " + e.Subject.EntityId))}");
                if (expectedMisplaced)
                {
                    Assert.Equal(DiagnosticCodes.ScenProtectedPlacement, errors[0].Code);
                    Assert.Equal(PlacedHolding, errors[0].Subject.EntityId);
                }

                // The narrative entry has no finding of any kind, wherever the holding is stored.
                Assert.DoesNotContain(result.Diagnostics, d => d.Subject.EntityId == PlacedEntry && d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning);
            },
            iter: 150,
            print: p => p.ToString());
    }

    [Fact]
    public void A_holding_of_a_protected_proposition_is_accepted_under_protected_and_rejected_under_definitions()
    {
        Assert.DoesNotContain(DiagnosticCodes.ScenProtectedPlacement, Errors(Validate(Fixture())).Select(e => e.Code));

        // Move the fixture holding (a holding of real-culprit, which is protected) into the public definitions.
        var moved = Fixture().Remove(Knowledge);
        moved.AddDefinition(Narrative, """{"id":"test:info/anna-knows-real-culprit","kind":"information_entry","person":"test:person/anna","polarity":"affirms","proposition":"test:prop/real-culprit","source":"direct_observation","state":"knowledge"}""");
        var errors = Errors(Validate(moved));
        var finding = Assert.Single(errors);
        Assert.Equal(DiagnosticCodes.ScenProtectedPlacement, finding.Code);
        Assert.Equal("test:info/anna-knows-real-culprit", finding.Subject.EntityId);
        Assert.Equal("definitions/narrative.json", finding.Subject.File);
    }

    [Fact]
    public void A_holding_of_a_public_proposition_under_a_protected_entry_point_is_accepted_because_the_symmetry_rule_is_stated_for_propositions_only()
    {
        var set = Fixture();
        set.AddDefinition(Narrative, """{"id":"test:prop/p34-open","kind":"proposition","visibility":"public"}""");
        set.AddDefinition(Truth, """{"id":"test:info/p34-open","kind":"information_entry","person":"test:person/anna","polarity":"affirms","proposition":"test:prop/p34-open","source":"communication","state":"belief"}""");
        Assert.Empty(Errors(Validate(set)));
    }
}
