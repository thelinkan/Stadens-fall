using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Validation;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// Feature: stadens-fall, Property 3: Reference, identity and generation-permission validation.
/// <para>
/// Validator-level run (task 2.10). The integration re-run with the real generator is task 4.14. Every iteration builds real content packages (the
/// <c>scenario-valid</c> fixture plus generated persons, case-scoped relevance overlays and narrative entries) and validates them through
/// <see cref="ContentValidator"/>, so the loader, the reference layer, the merge and the scenario layer all run. Two directions are tested:
/// </para>
/// <list type="bullet">
/// <item><b>Acceptance.</b> A generated valid graph (persons with all six generation controls consistent with their values, relevance defaults, property
/// overrides and case overlays without downgrade, authored identities with permitted provenance, valid references including optional absent ones) reports no error.</item>
/// <item><b>Rejection.</b> Exactly one defect of a defined class is injected into a generated valid graph. The expected code is reported the expected number of
/// times, on the right subject, no other error code appears except the allowed set that the defect class defines (so, for example, a missing required reference
/// is <c>SFC-REF-001</c> and never also <c>SFC-SCHEMA-001</c>), and the result does not depend on the order in which the definitions are written.</item>
/// </list>
/// <para>
/// <c>SFC-REF-003</c> (ambiguous reference) is a defect class: an identifier that is defined twice is reported once as <c>SFC-REF-004</c> where it is defined, and
/// every reference to it once as <c>SFC-REF-003</c>, never as <c>SFC-REF-001</c>. A duplicate inside one package keeps that package from loading (contracts 6), so
/// the references into it are missing because of the missing dependency, not ambiguous. <c>SFC-REF-010</c> is reachable only through the pure rule (a <c>gen:</c>
/// identity never loads, <c>SFC-REF-006</c>). Relevance follows the explicit rule of scope of contracts 3.9a: a person-scope background with a protected case-scope
/// declaration is valid and effectively protected, a case-scoped background under a protected person or case declaration is <c>SFC-SCEN-026</c>.
/// <c>SFC-SCEN-028</c> keeps its example test in <c>GenerationRelevanceTests</c>.
/// </para>
/// </summary>
public sealed class ReferenceIdentityPermissionPropertyTests
{
    private const string People = "town/definitions/people.json";
    private const string Narrative = "case/definitions/narrative.json";
    private const string RelevanceFile = "case/definitions/relevance.json";
    private const string Vocabulary = "test:catalogue/appearance";
    private const string Template = "test:template/shopkeeper";
    private const string Proposition = "test:prop/anna-was-home";
    private const string Mystery = "test:mystery/scenario-fixture";
    private const int PersonCountInFixture = 4;

    private static readonly string[] Attributes = ["birth", "height_cm", "weight_kg", "eye_colour", "hair_colour", "hairstyle", "shoe_size"];
    private static readonly string[] EyeColours = ["blå", "brun", "grön"];
    private static readonly string[] HairColours = ["blond", "brun", "grå", "svart"];
    private static readonly string[] Hairstyles = ["kal", "kort", "långt"];
    private static readonly string[] Modes = ["fixed", "constrained", "generated", "excluded", "intentionally_absent", "intentionally_unknown"];
    private static readonly string?[] ModesOrNone = [null, .. Modes];
    private static readonly string[] Levels = ["background", "case_relevant", "protected"];
    private static readonly DateOnly FirstBirthday = new(1940, 1, 1);
    private const string UnknownValue = """{"unknown":true}""";
    private const string AbsentValue = """{"absent":true}""";

    // ---- the model of a generated graph --------------------------------------------------------------------------------------------------------------------

    /// <summary>One attribute slot of a person: the tagged value (JSON text), its generation control mode (null = no control), the constraint (JSON text) and whether the value is attribute-level generated.</summary>
    internal sealed record Slot(string Value, string? Mode, string? Constraint, bool Generated);

    /// <summary>A case-scoped relevance overlay of one person in the mystery package. <c>Default</c> is the overlay's <c>relevance</c> (required by the schema).</summary>
    internal sealed record Overlay(string Default, ImmutableDictionary<string, string> PerAttribute);

    internal sealed record Person(
        string Id,
        string Provenance,
        bool Unknown,
        string? Template,
        string Relevance,
        ImmutableDictionary<string, string> AttributeRelevance,
        ImmutableDictionary<string, Slot> Slots,
        Overlay? Overlay);

    internal sealed record Entry(string Id, string Person);

    internal sealed record Graph(ImmutableList<Person> People, ImmutableList<Entry> Entries);

    // ---- value domains (units: cm, kg, half shoe sizes, days since 1940-01-01, vocabulary index) -----------------------------------------------------------------

    private static bool IsText(string attribute) => attribute is "eye_colour" or "hair_colour" or "hairstyle";

    private static string[] Words(string attribute) => attribute switch { "eye_colour" => EyeColours, "hair_colour" => HairColours, _ => Hairstyles };

    private static (int Lo, int Hi) Domain(string attribute) => attribute switch
    {
        "birth" => (0, 22_000),
        "height_cm" => (140, 210),
        "weight_kg" => (40, 160),
        "shoe_size" => (60, 100), // 30.0 to 50.0 in steps of 0.5
        _ => (0, Words(attribute).Length - 1),
    };

    private static string Scalar(string attribute, int unit) => attribute switch
    {
        "birth" => "\"" + FirstBirthday.AddDays(unit).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\"",
        "shoe_size" => unit % 2 == 0 ? (unit / 2).ToString(CultureInfo.InvariantCulture) : (unit / 2).ToString(CultureInfo.InvariantCulture) + ".5",
        "height_cm" or "weight_kg" => unit.ToString(CultureInfo.InvariantCulture),
        _ => "\"" + Words(attribute)[unit] + "\"",
    };

    private static string Known(string a, int u) => $"{{\"known\":{Scalar(a, u)}}}";

    private static string Around(string a, int u) => $"{{\"around\":{Scalar(a, u)}}}";

    private static string Between(string a, int x, int y) => $"{{\"between\":[{Scalar(a, Math.Min(x, y))},{Scalar(a, Math.Max(x, y))}]}}";

    private const string Described = """{"described":"kraftig"}""";

    private static string ConstraintNumber(string a, int lo, int hi, bool useMin, bool useMax) =>
        "{" + string.Join(",", new[] { useMin ? $"\"min\":{Scalar(a, lo)}" : null, useMax ? $"\"max\":{Scalar(a, hi)}" : null }.OfType<string>()) + "}";

    // ---- generators of valid content ---------------------------------------------------------------------------------------------------------------------------

    private static readonly Gen<string> Level = Gen.OneOf(Levels);

    private static Gen<string> Value(string a, Gen<int> unit, bool exact, bool described, bool unknown, bool absent)
    {
        var options = new List<Gen<string>>();
        if (exact)
        {
            options.Add(unit.Select(u => Known(a, u)));
            options.Add(unit.Select(u => Around(a, u)));
            if (!IsText(a))
            {
                options.Add(Gen.Select(unit, unit, (x, y) => Between(a, x, y)));
            }
        }

        if (described)
        {
            options.Add(Gen.Const(Described));
        }

        if (unknown)
        {
            options.Add(Gen.Const(UnknownValue));
        }

        if (absent)
        {
            options.Add(Gen.Const(AbsentValue));
        }

        return Gen.OneOf([.. options]);
    }

    private static bool IsExact(string value) => value.StartsWith("{\"known\"", StringComparison.Ordinal) || value.StartsWith("{\"around\"", StringComparison.Ordinal) || value.StartsWith("{\"between\"", StringComparison.Ordinal);

    /// <summary>A valid constraint of a Constrained control for one attribute, with the generator of the units that lie inside it.</summary>
    private static Gen<(string Json, Gen<int> Inside)> ConstraintGen(string a)
    {
        var (lo, hi) = Domain(a);
        if (IsText(a))
        {
            // A non-empty subset of the vocabulary, as a bit mask.
            return Gen.Int[1, (1 << Words(a).Length) - 1].Select(mask =>
            {
                var indexes = Enumerable.Range(0, Words(a).Length).Where(i => (mask & (1 << i)) != 0).ToArray();
                var json = "{\"allowed\":[" + string.Join(",", indexes.Select(i => "\"" + Words(a)[i] + "\"")) + "]}";
                return (json, Gen.OneOf(indexes));
            });
        }

        return Gen.Select(Gen.Int[lo, hi], Gen.Int[lo, hi], Gen.Int[0, 2], (x, y, form) =>
        {
            var from = Math.Min(x, y);
            var to = Math.Max(x, y);
            var (useLow, useHigh) = form switch { 0 => (true, true), 1 => (true, false), _ => (false, true) };
            var insideLow = useLow ? from : lo;
            var insideHigh = useHigh ? to : hi;
            var json = a == "birth"
                ? "{" + string.Join(",", new[] { useLow ? $"\"from\":{Scalar(a, from)}" : null, useHigh ? $"\"to\":{Scalar(a, to)}" : null }.OfType<string>()) + "}"
                : ConstraintNumber(a, from, to, useLow, useHigh);
            return (json, Gen.Int[insideLow, insideHigh]);
        });
    }

    /// <summary>A slot whose control and value agree, for the given control mode (null = no control, only allowed where the property needs none).</summary>
    private static Gen<Slot> SlotFor(string a, string? mode)
    {
        var (lo, hi) = Domain(a);
        var any = Gen.Int[lo, hi];
        var generatedFlag = Gen.Bool;
        switch (mode)
        {
            case null:
            case "fixed":
                return Gen.Select(Value(a, any, exact: true, described: true, unknown: mode is null, absent: true), generatedFlag, (v, flag) => new Slot(v, mode, null, IsExact(v) && flag));

            case "constrained":
                return ConstraintGen(a).SelectMany(c => Gen.Select(
                    Value(a, c.Inside, exact: true, described: false, unknown: true, absent: false), generatedFlag, (v, flag) => new Slot(v, mode, c.Json, IsExact(v) && flag)));

            case "generated":
                return Gen.Const(new Slot(UnknownValue, mode, null, false));

            case "excluded":
                return Value(a, any, exact: true, described: true, unknown: true, absent: true).Select(v => new Slot(v, mode, null, false));

            case "intentionally_absent":
                return Gen.Const(new Slot(AbsentValue, mode, null, false));

            default: // intentionally_unknown
                return Gen.Const(new Slot(UnknownValue, mode, null, false));
        }
    }

    private static Gen<Slot> SlotGen(string a, bool required) =>
        Gen.OneOf<string?>(required ? Modes : ModesOrNone).SelectMany(mode => SlotFor(a, mode));

    private static Gen<ImmutableDictionary<string, string>> OptionalLevels()
    {
        var all = Gen.Const(ImmutableDictionary<string, string>.Empty);
        foreach (var attribute in Attributes)
        {
            var name = attribute;
            all = Gen.Select(all, Gen.Int[0, 3], Level, (d, present, level) => present == 0 ? d.SetItem(name, level) : d);
        }

        return all;
    }

    private static int Rank(string? level) => level is null ? 0 : Array.IndexOf(Levels, level);

    /// <summary>The effective relevance of a property: the most restrictive declaration of the person default, the property override and the case overlay.</summary>
    private static int Effective(Person p, string a) =>
        new[]
        {
            Rank(p.Relevance),
            Rank(p.AttributeRelevance.GetValueOrDefault(a)),
            Rank(p.Overlay?.Default),
            Rank(p.Overlay?.PerAttribute.GetValueOrDefault(a)),
        }.Max();

    private static bool Required(Person p, string a) => !p.Unknown && Effective(p, a) > 0;

    /// <summary>
    /// Makes a draft free of downgrades by the explicit rule of scope (contracts 3.9a, <c>RelevanceRules.IsDowngrade</c>), written here independently as the oracle:
    /// a background declaration is lifted to case-relevant when it would lower a protected classification of the same or a more general scope. These are a person
    /// attribute under a protected person default, a case default under a protected person default (a default never lowers a more specific protected attribute), a case
    /// attribute under a protected person default, the same person attribute or a protected case default. A person-scope background with a protected case-scope
    /// declaration is deliberately left alone: it is valid, and the property is effectively protected in that case.
    /// </summary>
    private static Person NoDowngrade(Person p)
    {
        var own = p.AttributeRelevance;
        if (p.Relevance == "protected")
        {
            foreach (var (a, level) in p.AttributeRelevance)
            {
                if (level == "background")
                {
                    own = own.SetItem(a, "case_relevant");
                }
            }
        }

        var overlay = p.Overlay;
        if (overlay is not null)
        {
            if (p.Relevance == "protected" && overlay.Default == "background")
            {
                overlay = overlay with { Default = "case_relevant" };
            }

            var perAttribute = overlay.PerAttribute;
            foreach (var (a, level) in overlay.PerAttribute)
            {
                if (level == "background" && (p.Relevance == "protected" || own.GetValueOrDefault(a) == "protected" || overlay.Default == "protected"))
                {
                    perAttribute = perAttribute.SetItem(a, "case_relevant");
                }
            }

            overlay = overlay with { PerAttribute = perAttribute };
        }

        return p with { AttributeRelevance = own, Overlay = overlay };
    }

    /// <summary>True for an attribute whose person-scope declarations are all background (or absent) while a case-scope declaration protects it: valid, and protected in that case.</summary>
    private static bool PersonScopeBackgroundProtectedInCase(Person p, string a) =>
        !p.Unknown && p.Overlay is not null
        && Rank(p.Relevance) == 0 && Rank(p.AttributeRelevance.GetValueOrDefault(a)) == 0
        && (p.Overlay.Default == "protected" || p.Overlay.PerAttribute.GetValueOrDefault(a) == "protected");

    private static string PersonId(int index) => $"test:person/gen-{index}";

    private static Gen<Person> PersonGen(int index, bool forceAttributes) =>
        Gen.Select(
            Gen.OneOf("authored", "reviewed_generated"),
            Gen.Int[0, 4],
            Gen.Bool,
            Level,
            OptionalLevels(),
            Gen.Select(Gen.Int[0, 2], Level, OptionalLevels(), (roll, level, perAttribute) => roll == 0 ? new Overlay(level, perAttribute) : null),
            (provenance, unknownRoll, templated, relevance, attributeLevels, overlay) =>
            {
                var unknown = !forceAttributes && unknownRoll == 0;
                return NoDowngrade(new Person(
                    PersonId(index),
                    provenance,
                    unknown,
                    templated ? Template : null,
                    relevance,
                    unknown ? ImmutableDictionary<string, string>.Empty : attributeLevels,
                    ImmutableDictionary<string, Slot>.Empty,
                    unknown ? null : overlay));
            })
        .SelectMany(draft =>
        {
            if (draft.Unknown)
            {
                return Gen.Const(draft);
            }

            var slots = Gen.Const(ImmutableDictionary<string, Slot>.Empty);
            foreach (var attribute in Attributes)
            {
                var name = attribute;
                slots = Gen.Select(slots, SlotGen(name, Required(draft, name)), (d, s) => d.SetItem(name, s));
            }

            return slots.Select(s => draft with { Slots = s });
        });

    private static Gen<ImmutableList<Person>> PeopleGen(int count)
    {
        var all = Gen.Const(ImmutableList<Person>.Empty);
        for (var i = 0; i < count; i++)
        {
            var index = i;
            all = Gen.Select(all, PersonGen(index, forceAttributes: index == 0), (list, p) => list.Add(p));
        }

        return all;
    }

    internal static readonly Gen<Graph> GraphGen =
        Gen.Int[1, 4].SelectMany(count => Gen.Select(PeopleGen(count), Gen.Int[0, 3].List[1, 3], (people, owners) =>
            new Graph(people, [.. owners.Select((owner, i) => new Entry($"test:pni/gen-{i}", people[owner % people.Count].Id))])));

    // ---- rendering a graph to real content packages -----------------------------------------------------------------------------------------------------------

    private static string OverlayId(string personId) => "test:relevance/scenario-fixture/" + personId[(personId.LastIndexOf('/') + 1)..];

    private static JsonObject Levels_(ImmutableDictionary<string, string> levels)
    {
        var result = new JsonObject();
        foreach (var (name, level) in levels)
        {
            result[name] = level;
        }

        return result;
    }

    private static JsonObject PersonJson(Person p)
    {
        var json = new JsonObject
        {
            ["id"] = p.Id,
            ["kind"] = "person",
            ["provenance"] = p.Provenance,
            ["presence"] = "permanent_resident",
            ["recurrence"] = "newly_introduced",
            ["relevance"] = p.Relevance,
        };
        if (p.Template is not null)
        {
            json["template"] = p.Template;
        }

        if (p.Unknown)
        {
            json["attributes_unknown"] = true;
        }
        else
        {
            json["vocabulary"] = Vocabulary;
            var attributes = new JsonObject();
            var controls = new JsonObject();
            var generated = new JsonArray();
            foreach (var a in Attributes)
            {
                var slot = p.Slots[a];
                attributes[a] = JsonNode.Parse(slot.Value);
                if (slot.Generated)
                {
                    generated.Add(a);
                }

                if (slot.Mode is not null)
                {
                    var control = new JsonObject { ["mode"] = slot.Mode };
                    if (slot.Constraint is not null)
                    {
                        control["constraint"] = JsonNode.Parse(slot.Constraint);
                    }

                    controls[a] = control;
                }
            }

            json["attributes"] = attributes;
            if (generated.Count > 0)
            {
                json["generated_attributes"] = generated;
            }

            if (controls.Count > 0)
            {
                json["generation"] = controls;
            }
        }

        if (p.AttributeRelevance.Count > 0)
        {
            json["attribute_relevance"] = Levels_(p.AttributeRelevance);
        }

        return json;
    }

    private static JsonObject OverlayJson(Person p)
    {
        var overlay = p.Overlay!;
        var json = new JsonObject
        {
            ["id"] = OverlayId(p.Id),
            ["kind"] = "case_relevance",
            ["person"] = p.Id,
            ["mystery"] = Mystery,
            ["relevance"] = overlay.Default,
        };
        if (overlay.PerAttribute.Count > 0)
        {
            json["attribute_relevance"] = Levels_(overlay.PerAttribute);
        }

        return json;
    }

    private static JsonObject EntryJson(Entry e) => new()
    {
        ["id"] = e.Id,
        ["kind"] = "narrative_entry",
        ["authorship"] = "authored_by_mystery",
        ["mode"] = "omission",
        ["permission"] = "withhold",
        ["person"] = e.Person,
        ["topic"] = Proposition,
    };

    internal static FixtureSet Render(Graph g, bool reverse = false)
    {
        var set = FixtureSet.Load("scenario-valid");
        foreach (var p in reverse ? g.People.Reverse() : g.People)
        {
            set.AddDefinition(People, PersonJson(p).ToJsonString());
            if (p.Overlay is not null)
            {
                set.AddDefinition(RelevanceFile, OverlayJson(p).ToJsonString());
            }
        }

        foreach (var e in reverse ? g.Entries.Reverse() : g.Entries)
        {
            set.AddDefinition(Narrative, EntryJson(e).ToJsonString());
        }

        return set;
    }

    internal static string Describe(Graph g)
    {
        var text = new StringBuilder();
        foreach (var p in g.People)
        {
            text.AppendLine(PersonJson(p).ToJsonString());
            if (p.Overlay is not null)
            {
                text.AppendLine(OverlayJson(p).ToJsonString());
            }
        }

        foreach (var e in g.Entries)
        {
            text.AppendLine(EntryJson(e).ToJsonString());
        }

        return text.ToString();
    }

    // ---- validation helper -----------------------------------------------------------------------------------------------------------------------------------------

    private static readonly ThreadLocal<ContentValidator> SharedValidator = new(() => Validator());

    private static ContentValidationResult Check(FixtureSet set) => SharedValidator.Value!.ValidateContentRoot(set.Build());

    private static string Show(IEnumerable<Diagnostic> diagnostics) => string.Join(" | ", diagnostics.Select(d => $"{d.Code} {d.Subject.EntityId} {d.Subject.Pointer}: {d.Message}"));

    private static void NoDuplicates(IEnumerable<Diagnostic> diagnostics)
    {
        var duplicates = diagnostics.GroupBy(d => (d.Code, d.Subject.PackageId, d.Subject.File, d.Subject.Pointer, d.Subject.EntityId, d.Message)).Where(g => g.Count() > 1).ToList();
        Assert.True(duplicates.Count == 0, "Duplicate diagnostics: " + string.Join(" | ", duplicates.Select(g => g.Key.Code + " " + g.Key.Pointer)));
    }

    // ---- 1. acceptance: valid content graphs report no error ------------------------------------------------------------------------------------------------

    /// <summary>**Validates: Requirements R10.5, R18.1, R18.2, R18.3, R18.6, R23.3, R23.5**</summary>
    [Fact]
    public void Property_3_a_valid_content_graph_is_accepted()
    {
        GraphGen.Sample(
            graph =>
            {
                var result = Check(Render(graph));
                var errors = Errors(result);
                Assert.True(errors.Count == 0, "Unexpected errors: " + Show(errors));

                // Only the known informational and warning codes: an absent optional reference (info) and a definition file that is not canonical (warning).
                Assert.All(result.Diagnostics, d => Assert.Contains(d.Code, new[] { DiagnosticCodes.RefOptionalAbsent, DiagnosticCodes.FileNotCanonical }));
                NoDuplicates(result.Diagnostics);

                // The generated definitions were really loaded and validated: this is not a vacuous pass.
                var persons = result.Candidates.SelectMany(p => p.Definitions).Count(d => d.Kind == "person");
                Assert.Equal(PersonCountInFixture + graph.People.Count, persons);
                Assert.Equal(2 + graph.Entries.Count, result.Candidates.SelectMany(p => p.Definitions).Count(d => d.Kind == "narrative_entry"));

                // The result does not depend on the order in which the definitions are written.
                Assert.Empty(Errors(Check(Render(graph, reverse: true))));
            },
            iter: 200,
            print: Describe);
    }

    /// <summary>The generator reaches every class of valid content that the acceptance property is about, so that a pass is meaningful.</summary>
    [Fact]
    public void The_valid_graph_generator_covers_every_control_mode_relevance_level_overlay_and_reference_form()
    {
        var modes = new HashSet<string>();
        var effective = new HashSet<int>();
        var withoutControlOnRelaxedSlot = false;
        var valueStates = new HashSet<string>();
        var provenances = new HashSet<string>();
        var templateStates = new HashSet<bool>();
        var overlays = 0;
        var unknownPeople = 0;
        var requiredWithControl = 0;
        var generatedFlags = 0;
        var personScopeBackgroundProtectedInCase = 0;
        var explicitBackgroundAttributeUnderProtectedCaseDefault = 0;

        GraphGen.Sample(
            graph =>
            {
                foreach (var p in graph.People)
                {
                    provenances.Add(p.Provenance);
                    templateStates.Add(p.Template is null);
                    overlays += p.Overlay is null ? 0 : 1;
                    unknownPeople += p.Unknown ? 1 : 0;
                    personScopeBackgroundProtectedInCase += Attributes.Count(a => PersonScopeBackgroundProtectedInCase(p, a));
                    explicitBackgroundAttributeUnderProtectedCaseDefault += !p.Unknown && p.Overlay?.Default == "protected" && p.AttributeRelevance.ContainsValue("background") ? 1 : 0;
                    foreach (var (a, slot) in p.Slots)
                    {
                        modes.Add(slot.Mode ?? "none");
                        effective.Add(Effective(p, a));
                        withoutControlOnRelaxedSlot |= slot.Mode is null;
                        valueStates.Add(slot.Value.Split('"')[1]);
                        requiredWithControl += Required(p, a) && slot.Mode is not null ? 1 : 0;
                        generatedFlags += slot.Generated ? 1 : 0;
                        Assert.True(!Required(p, a) || slot.Mode is not null, "A required property must carry a control.");
                    }
                }
            },
            iter: 300,
            threads: 1);

        Assert.Equal(new[] { "constrained", "excluded", "fixed", "generated", "intentionally_absent", "intentionally_unknown", "none" }, modes.Order(StringComparer.Ordinal));
        Assert.Equal([0, 1, 2], effective.Order());
        Assert.True(withoutControlOnRelaxedSlot);
        Assert.Equal(new[] { "absent", "around", "between", "described", "known", "unknown" }, valueStates.Order(StringComparer.Ordinal));
        Assert.Equal(new[] { "authored", "reviewed_generated" }, provenances.Order(StringComparer.Ordinal));
        Assert.Equal(2, templateStates.Count);
        Assert.True(overlays > 0 && unknownPeople > 0 && requiredWithControl > 0 && generatedFlags > 0);

        // The valid combination of the Owner decision of task 2.10 is generated: person-scope background with a protected case-scope declaration.
        Assert.True(personScopeBackgroundProtectedInCase > 0, "No person-scope background with a protected case-scope declaration was generated.");
        Assert.True(explicitBackgroundAttributeUnderProtectedCaseDefault > 0, "No explicit background person attribute under a protected case default was generated.");
    }

    /// <summary>
    /// A person-scope background (the person default, or a person attribute override) combined with a protected case-scope declaration (case default or case attribute) is
    /// valid: protection is raised within that case, it is not a downgrade (contracts 3.9a). The effective relevance is protected, so the control requirement holds for
    /// the overlay's case: dropping the control of that property is exactly one <c>SFC-SCEN-025</c> on the overlay, and with no overlay the same person is accepted.
    /// </summary>
    /// <remarks>**Validates: Requirements R10.5, R18.1, R18.2, R18.3, R18.6, R23.3, R23.5**</remarks>
    [Fact]
    public void Property_3_a_person_scope_background_with_a_protected_case_scope_is_valid_and_effectively_protected()
    {
        var pickGen = Gen.Select(Gen.Int[0, 100_000], Gen.Int[0, 100_000], Gen.Int[0, 100_000], (a, b, c) => new Pick(a, b, c));
        Gen.Select(GraphGen, pickGen, (graph, pick) => (graph, pick)).Sample(
            t =>
            {
                var a = AttributeOf(t.pick);
                var (relevance, attributeLevels, overlay, pointer) = (t.pick.C % 4) switch
                {
                    0 => ("background", NoLevels, new Overlay("protected", NoLevels), "/relevance"), // person default and a protected case default
                    1 => ("background", NoLevels.Add(a, "background"), new Overlay("protected", NoLevels), "/relevance"), // background person attribute and a protected case default
                    2 => ("background", NoLevels, new Overlay("background", NoLevels.Add(a, "protected")), "/attribute_relevance/" + a), // person default and a protected case attribute
                    _ => ("background", NoLevels.Add(a, "background"), new Overlay("case_relevant", NoLevels.Add(a, "protected")), "/attribute_relevance/" + a), // background person attribute and a protected case attribute
                };
                var withControls = Victim("test:person/victim-case-protection", relevance, _ => Controlled, attributeLevels, overlay);
                Assert.True(PersonScopeBackgroundProtectedInCase(withControls, a));
                var valid = Check(Render(t.graph with { People = t.graph.People.Add(withControls) }));
                Assert.True(Errors(valid).Count == 0, "A person-scope background with a protected case scope must be valid: " + Show(Errors(valid)));
                Assert.DoesNotContain(valid.Diagnostics, d => d.Code == DiagnosticCodes.ScenRelevanceDowngrade);

                // Effectively protected in the case: the missing control of that property is the control requirement, on the overlay and nowhere else.
                var withoutControl = withControls with { Slots = withControls.Slots.SetItem(a, new Slot(UnknownValue, null, null, false)) };
                var errors = Errors(Check(Render(t.graph with { People = t.graph.People.Add(withoutControl) })));
                var required = Assert.Single(errors, e => e.Code == DiagnosticCodes.ScenControlRequired);
                Assert.True(
                    required.Subject.EntityId == OverlayId(withoutControl.Id) && (required.Subject.Pointer?.EndsWith(pointer, StringComparison.Ordinal) ?? false) && required.Message.Contains(a, StringComparison.Ordinal),
                    "SFC-SCEN-025 is not on the overlay: " + Show(errors));
                Assert.Single(errors);

                // Without the overlay of the case the same person needs no control: the protection is that of this case only.
                var noOverlay = withoutControl with { Overlay = null };
                Assert.Empty(Errors(Check(Render(t.graph with { People = t.graph.People.Add(noOverlay) }))));
            },
            iter: 150,
            print: t => $"pick {t.pick}\n{Describe(t.graph)}");
    }

    private static ImmutableDictionary<string, string> NoLevels => ImmutableDictionary<string, string>.Empty;

    // ---- 2. rejection: one injected defect of a defined class ---------------------------------------------------------------------------------------------------

    private sealed record Pick(int A, int B, int C);

    /// <summary>One expected finding: the code, how many times it is reported in total, and a predicate that every report of it must satisfy.</summary>
    private sealed record Expect(string Code, int Count, Func<Diagnostic, bool> Where);

    private sealed record Mutant(FixtureSet Set, Expect[] Expected, string[] AllowedOther);

    private delegate Mutant Defect(Graph graph, Pick pick, bool reverse);

    private static Mutant Mutate(FixtureSet set, Expect expected, params string[] allowedOther) => new(set, [expected], allowedOther);

    private static Func<Diagnostic, bool> On(string entityId, string? pointerEnd = null) =>
        d => d.Subject.EntityId == entityId && (pointerEnd is null || (d.Subject.Pointer?.EndsWith(pointerEnd, StringComparison.Ordinal) ?? false));

    /// <summary>An unresolved reference with no rejected dependency keeps the ordinary wording and carries no dependency relation (contracts 3.2).</summary>
    private static Func<Diagnostic, bool> Ordinary(Func<Diagnostic, bool> on) =>
        d => on(d) && d.Related.Count == 0 && !d.Message.Contains("rejected", StringComparison.Ordinal) && !d.Message.Contains("SFC-DEP-001", StringComparison.Ordinal);

    private static Func<Diagnostic, bool> OnWithRelated(string entityId, string pointerEnd, string role) =>
        d => On(entityId, pointerEnd)(d) && d.Related.Any(r => r.Role == role);

    private static Person AttributePerson(Graph g, Pick k, out int index)
    {
        var candidates = g.People.Select((p, i) => (p, i)).Where(x => !x.p.Unknown).ToList();
        var chosen = candidates[k.A % candidates.Count];
        index = chosen.i;
        return chosen.p;
    }

    private static string AttributeOf(Pick k) => Attributes[k.B % Attributes.Length];

    private static int UnitOf(string a, Pick k)
    {
        var (lo, hi) = Domain(a);
        return lo + (k.C % (hi - lo + 1));
    }

    private static Graph With(Graph g, int index, Person p) => g with { People = g.People.SetItem(index, p) };

    /// <summary>Replaces one slot of the chosen attribute person and renders the result.</summary>
    private static Mutant WithSlot(Graph g, Pick k, bool reverse, Func<string, Slot> slot, Func<Person, string, Expect> expected, params string[] allowedOther)
    {
        var person = AttributePerson(g, k, out var index);
        var a = AttributeOf(k);
        var changed = person with { Slots = person.Slots.SetItem(a, slot(a)) };
        return Mutate(Render(With(g, index, changed), reverse), expected(person, a), allowedOther);
    }

    private static Expect AtAttribute(string code, Person person, string a, string? relatedRole = null) =>
        new(code, 1, relatedRole is null ? On(person.Id, "/attributes/" + a) : OnWithRelated(person.Id, "/attributes/" + a, relatedRole));

    // --- references (SFC-REF-001, -002, -011, -004) ---

    private static Mutant MissingRequiredReference(Graph g, Pick k, bool reverse)
    {
        var entry = g.Entries[k.A % g.Entries.Count];
        var member = k.B % 2 == 0 ? "person" : "topic";
        var set = Render(g, reverse).EditDefinition(Narrative, entry.Id, o => o.Remove(member));
        return Mutate(set, new Expect(DiagnosticCodes.RefMissing, 1, Ordinary(On(entry.Id, "/" + member)))); // never also SFC-SCHEMA-001
    }

    private static Mutant UnresolvedReference(Graph g, Pick k, bool reverse)
    {
        var entry = g.Entries[k.A % g.Entries.Count];
        var (member, target) = (k.B % 3) switch
        {
            0 => ("person", "test:person/absent-" + k.C % 100),
            1 => ("topic", "test:prop/absent-" + k.C % 100),
            _ => ("knowledge_exemption", "test:cover/absent-" + k.C % 100),
        };
        var set = Render(g, reverse).EditDefinition(Narrative, entry.Id, o => o[member] = target);
        return Mutate(set, new Expect(DiagnosticCodes.RefMissing, 1, Ordinary(On(entry.Id, "/" + member))));
    }

    private static Mutant ReferenceOutsideTheDependencyClosure(Graph g, Pick k, bool reverse)
    {
        var person = AttributePerson(g, k, out _);
        // The town package does not depend on the mystery package, so a vocabulary that only the mystery package defines is not in its closure.
        var set = Render(g, reverse).AddDefinition(RelevanceFile, """
            {"id":"test:catalogue/case-only","kind":"attribute_vocabulary","eye_colours":["blå","brun","grön"],"hair_colours":["blond","brun","grå","svart"],"hairstyles":["kal","kort","långt"],
             "height_cm":{"min":140,"max":210},"weight_kg":{"min":40,"max":160},"shoe_size":{"min":30,"max":50,"step":0.5}}
            """).EditDefinition(People, person.Id, o => o["vocabulary"] = "test:catalogue/case-only");
        return Mutate(set, new Expect(DiagnosticCodes.RefMissing, 1, Ordinary(On(person.Id, "/vocabulary"))));
    }

    private static Mutant MissingVocabulary(Graph g, Pick k, bool reverse)
    {
        var person = AttributePerson(g, k, out _);
        var set = Render(g, reverse).EditDefinition(People, person.Id, o => o.Remove("vocabulary"));
        return Mutate(set, new Expect(DiagnosticCodes.RefMissing, 1, Ordinary(On(person.Id, "/vocabulary"))));
    }

    private static Mutant WrongKind(Graph g, Pick k, bool reverse)
    {
        var entry = g.Entries[k.A % g.Entries.Count];
        var person = AttributePerson(g, k, out _);
        return (k.B % 3) switch
        {
            0 => Mutate(Render(g, reverse).EditDefinition(Narrative, entry.Id, o => o["person"] = Proposition), new Expect(DiagnosticCodes.RefWrongKind, 1, On(entry.Id, "/person"))),
            1 => Mutate(Render(g, reverse).EditDefinition(Narrative, entry.Id, o => o["topic"] = entry.Person), new Expect(DiagnosticCodes.RefWrongKind, 1, On(entry.Id, "/topic"))),
            _ => Mutate(Render(g, reverse).EditDefinition(People, person.Id, o => o["vocabulary"] = Template), new Expect(DiagnosticCodes.RefWrongKind, 1, On(person.Id, "/vocabulary"))),
        };
    }

    private static Mutant TemplateUsedAsEntity(Graph g, Pick k, bool reverse)
    {
        var entry = g.Entries[k.A % g.Entries.Count];
        if (k.B % 2 == 0)
        {
            return Mutate(Render(g, reverse).EditDefinition(Narrative, entry.Id, o => o["person"] = Template), new Expect(DiagnosticCodes.RefTemplateUsedAsEntity, 1, On(entry.Id, "/person")));
        }

        // A case overlay of a template instead of a person. Added to the graph by hand because an overlay belongs to a person.
        var set = Render(g, reverse).AddDefinition(RelevanceFile, new JsonObject
        {
            ["id"] = "test:relevance/scenario-fixture/of-template",
            ["kind"] = "case_relevance",
            ["person"] = Template,
            ["mystery"] = Mystery,
            ["relevance"] = "background",
        }.ToJsonString());
        return Mutate(set, new Expect(DiagnosticCodes.RefTemplateUsedAsEntity, 1, On("test:relevance/scenario-fixture/of-template", "/person")));
    }

    // Identifier reuse. The duplicate is reported once where the second definition is, naming the identifier and both places (contracts 3.2, 9).
    private static Func<Diagnostic, bool> ReuseOf(string id) => d => d.Subject.EntityId == id && d.Message.Contains(id, StringComparison.Ordinal) && d.Related.Count >= 1;

    /// <summary>
    /// How many references to a person the mystery package holds: the two entries and the overlay of the fixture, and the generated entries and overlays. When the
    /// town package does not load, none of them resolves (a package that does not load is left out of the later layers, contracts 6).
    /// </summary>
    // The fixture's mystery package refers to a person from two narrative entries, one case-scoped relevance overlay and (task 2.16) one information entry.
    private static int PersonReferencesOfTheMysteryPackage(Graph g) => 2 + 1 + 1 + g.Entries.Count + g.People.Count(p => p.Overlay is not null);

    /// <summary>The findings that a town package which does not load causes in the mystery package that depends on it: one missing dependency and every person reference.</summary>
    private static Expect[] TownDoesNotLoad(Graph g) =>
    [
        new(DiagnosticCodes.DepMissing, 1, _ => true),
        new(DiagnosticCodes.RefMissing, PersonReferencesOfTheMysteryPackage(g), ConsequenceOfTheRejectedTown),
    ];

    /// <summary>
    /// A reference that is missing only because its dependency was rejected says so (contracts 3.2): the message names the rejected package and points to
    /// SFC-DEP-001, and the single related location, role <c>rejected_dependency</c>, is the dependency entry in the manifest of the referencing package.
    /// </summary>
    private static bool ConsequenceOfTheRejectedTown(Diagnostic d) =>
        d.Message.Contains("Dependency 'test:pkg/town' was rejected", StringComparison.Ordinal)
        && d.Message.Contains("SFC-DEP-001", StringComparison.Ordinal)
        && d.Message.Contains("which may be why the reference cannot be resolved. Fix the dependency and run validation again.", StringComparison.Ordinal)
        && d.Related.Count == 1
        && d.Related[0].Role == "rejected_dependency"
        && d.Related[0].Location.PackageId == d.Subject.PackageId
        && d.Related[0].Location.File == "manifest.json"
        && d.Related[0].Location.Pointer is { } p && p.StartsWith("/dependencies/", StringComparison.Ordinal);

    private static Mutant IdentifierReusedInOnePackage(Graph g, Pick k, bool reverse)
    {
        var person = g.People[k.A % g.People.Count];
        var different = k.B % 2 == 0
            ? new JsonObject { ["id"] = person.Id, ["kind"] = "person", ["provenance"] = "authored", ["presence"] = "deceased", ["recurrence"] = "newly_introduced", ["relevance"] = "background", ["attributes_unknown"] = true }
            : new JsonObject { ["id"] = person.Id, ["kind"] = "proposition", ["visibility"] = "public" };
        var set = Render(g, reverse).AddDefinition(People, different.ToJsonString());
        // The package with the duplicate does not load, so the mystery package that depends on it is reported as well.
        return new Mutant(set, [new Expect(DiagnosticCodes.RefDuplicateDefinition, 1, ReuseOf(person.Id)), .. TownDoesNotLoad(g)], []);
    }

    private static Mutant IdentifierReusedAcrossPackages(Graph g, Pick k, bool reverse)
    {
        var person = g.People[k.A % g.People.Count];
        var set = Render(g, reverse).AddDefinition(Narrative, new JsonObject { ["id"] = person.Id, ["kind"] = "proposition", ["visibility"] = "public" }.ToJsonString());
        // The identifier now has two definitions, so every reference to it from the mystery package (its entries and its overlay) is ambiguous, once each, and none is missing.
        var references = g.Entries.Count(e => e.Person == person.Id) + (person.Overlay is null ? 0 : 1);
        Expect[] expected = [new(DiagnosticCodes.RefDuplicateDefinition, 1, ReuseOf(person.Id)), new(DiagnosticCodes.RefAmbiguous, references, AmbiguousBetweenTheTwoPackages(person.Id))];
        return new Mutant(set, expected, []);
    }

    /// <summary>An ambiguous reference names the identifier and relates both conflicting definitions, one in each of the town and the mystery package.</summary>
    private static Func<Diagnostic, bool> AmbiguousBetweenTheTwoPackages(string id) =>
        d => d.Message.Contains(id, StringComparison.Ordinal)
            && d.Related.Count == 2
            && d.Related.All(r => r.Role == "conflicting_definition" && r.Location.EntityId == id)
            && d.Related.Select(r => r.Location.PackageId).Distinct(StringComparer.Ordinal).Count() == 2;

    // A reference to an identifier that two definitions of different kinds share. Which package holds which of the two definitions (k.C) and the file order change nothing.
    private static Mutant AmbiguousReference(Graph g, Pick k, bool reverse)
    {
        const string contested = "test:prop/contested";
        var chosen = k.A % g.Entries.Count;
        var retargeted = g.Entries.Where((_, i) => i == chosen || ((k.B >> i) & 1) == 1).ToList();
        var proposition = new JsonObject { ["id"] = contested, ["kind"] = "proposition", ["visibility"] = "public" }.ToJsonString();
        var person = new JsonObject
        {
            ["id"] = contested, ["kind"] = "person", ["provenance"] = "authored", ["presence"] = "deceased", ["recurrence"] = "newly_introduced", ["relevance"] = "background", ["attributes_unknown"] = true,
        }.ToJsonString();
        var (inTown, inMystery) = k.C % 2 == 0 ? (proposition, person) : (person, proposition);
        var set = Render(g, reverse).AddDefinition(People, inTown).AddDefinition(Narrative, inMystery);
        foreach (var entry in retargeted)
        {
            set.EditDefinition(Narrative, entry.Id, o => o["topic"] = contested);
        }

        Expect[] expected =
        [
            new(DiagnosticCodes.RefDuplicateDefinition, 1, ReuseOf(contested)),
            new(DiagnosticCodes.RefAmbiguous, retargeted.Count, d => AmbiguousBetweenTheTwoPackages(contested)(d) && d.Subject.EntityId is { } e && retargeted.Any(r => r.Id == e) && d.Subject.Pointer!.EndsWith("/topic", StringComparison.Ordinal)),
        ];
        return new Mutant(set, expected, []);
    }

    // --- identity and provenance (SFC-REF-006, -009) ---

    private static Mutant GeneratedIdentityInAuthoredContent(Graph g, Pick k, bool reverse)
    {
        var person = g.People[k.A % g.People.Count];
        var generated = "gen:0123456789abcdef0123456789abcdef:" + (1 + k.B % 1000);
        var set = Render(g, reverse).EditDefinition(People, person.Id, o => o["id"] = generated);
        // A gen: identity never loads, so the town package is left out of the later layers and the mystery package loses its dependency.
        return new Mutant(set, [new Expect(DiagnosticCodes.RefGeneratedIdentity, 1, d => d.Message.Contains(generated, StringComparison.Ordinal)), .. TownDoesNotLoad(g)], []);
    }
    private static Mutant AuthoredIdentityWithRuntimeProvenance(Graph g, Pick k, bool reverse)
    {
        var person = g.People[k.A % g.People.Count];
        var set = Render(g, reverse).EditDefinition(People, person.Id, o => o["provenance"] = "runtime_generated");
        return Mutate(set, new Expect(DiagnosticCodes.RefAuthoredIdentityRuntimeProvenance, 1, On(person.Id, "/provenance")));
    }

    // --- generation permissions (SFC-SCEN-020 to -027) ---

    private static Mutant FixedWithoutValue(Graph g, Pick k, bool reverse) =>
        WithSlot(g, k, reverse, _ => new Slot(UnknownValue, "fixed", null, false), (p, a) => AtAttribute(DiagnosticCodes.ScenFixedWithoutValue, p, a));

    private static Mutant InvalidConstraint(Graph g, Pick k, bool reverse) =>
        WithSlot(g, k, reverse, a => new Slot(UnknownValue, "constrained", BadConstraint(a, k.C), false), (p, a) => AtAttribute(DiagnosticCodes.ScenInvalidConstraint, p, a));

    /// <summary>A constraint with exactly one problem (each variant is one problem of <c>GenerationControlRules</c>).</summary>
    private static string BadConstraint(string a, int variant)
    {
        var (lo, hi) = Domain(a);
        if (IsText(a))
        {
            return variant % 2 == 0
                ? $"{{\"allowed\":[\"{Words(a)[0]}\",\"rosa\"]}}" // a word that the vocabulary does not have
                : $"{{\"allowed\":[\"{Words(a)[0]}\"],\"min\":1}}"; // a member that a text property does not take
        }

        if (a == "birth")
        {
            return variant % 2 == 0
                ? $"{{\"from\":{Scalar(a, hi)},\"to\":{Scalar(a, lo)}}}" // from after to
                : $"{{\"from\":{Scalar(a, lo)},\"to\":{Scalar(a, hi)},\"allowed\":[\"x\"]}}";
        }

        return (variant % 3) switch
        {
            0 => $"{{\"min\":{Scalar(a, hi)},\"max\":{Scalar(a, lo)}}}", // min above max
            1 => $"{{\"min\":{Scalar(a, lo - 10)},\"max\":{Scalar(a, hi)}}}", // outside the vocabulary range
            _ => $"{{\"min\":{Scalar(a, lo)},\"max\":{Scalar(a, hi)},\"allowed\":[\"x\"]}}", // 'allowed' on a numeric property
        };
    }

    private static Mutant GeneratedValueOnForbiddenControl(Graph g, Pick k, bool reverse)
    {
        var (mode, value) = (k.C % 3) switch
        {
            0 => ("excluded", Known("height_cm", 170)),
            1 => ("intentionally_absent", AbsentValue),
            _ => ("intentionally_unknown", UnknownValue),
        };
        return WithSlot(
            g,
            k,
            reverse,
            a => new Slot(mode == "excluded" ? Known(a, UnitOf(a, k)) : value, mode, null, true),
            (p, a) => AtAttribute(DiagnosticCodes.ScenGeneratedValueForbidden, p, a));
    }

    private static Mutant ValueOnIntentionallyUnknown(Graph g, Pick k, bool reverse) =>
        WithSlot(g, k, reverse, a => new Slot((k.C % 3) switch { 0 => Known(a, UnitOf(a, k)), 1 => Around(a, UnitOf(a, k)), _ => AbsentValue }, "intentionally_unknown", null, false), (p, a) => AtAttribute(DiagnosticCodes.ScenIntentionallyUnknownHasValue, p, a));

    private static Mutant NonAbsenceOnIntentionallyAbsent(Graph g, Pick k, bool reverse) =>
        WithSlot(g, k, reverse, a => new Slot((k.C % 3) switch { 0 => UnknownValue, 1 => Known(a, UnitOf(a, k)), _ => Described }, "intentionally_absent", null, false), (p, a) => AtAttribute(DiagnosticCodes.ScenIntentionallyAbsentHasNoAbsence, p, a));

    private static Mutant FixedFactAgainstPermission(Graph g, Pick k, bool reverse)
    {
        switch (k.C % 4)
        {
            case 0: // generated with an authored value
                return WithSlot(g, k, reverse, a => new Slot(Known(a, UnitOf(a, k)), "generated", null, false), (p, a) => AtAttribute(DiagnosticCodes.ScenFixedFactConflictsWithPermission, p, a, "generation_control"));
            case 1: // generated with an explicit absence
                return WithSlot(g, k, reverse, _ => new Slot(AbsentValue, "generated", null, false), (p, a) => AtAttribute(DiagnosticCodes.ScenFixedFactConflictsWithPermission, p, a, "generation_control"));
            case 2: // a value outside the constraint that permits generation
                return WithSlot(g, k, reverse, OutsideConstraint, (p, a) => AtAttribute(DiagnosticCodes.ScenFixedFactConflictsWithPermission, p, a, "generation_control"));
            default: // attributes stated unknown together with controls for them
                var victim = new Person("test:person/victim-unknown", "authored", true, null, "background", ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, Slot>.Empty, null);
                var set = Render(g with { People = g.People.Add(victim) }, reverse)
                    .EditDefinition(People, victim.Id, o => o["generation"] = J("""{"hairstyle":{"mode":"generated"}}"""));
                return Mutate(set, new Expect(DiagnosticCodes.ScenFixedFactConflictsWithPermission, 1, OnWithRelated(victim.Id, "/generation", "attributes_unknown")));
        }
    }

    private static Slot OutsideConstraint(string a)
    {
        var (lo, hi) = Domain(a);
        if (IsText(a))
        {
            return new Slot(Known(a, 1), "constrained", $"{{\"allowed\":[\"{Words(a)[0]}\"]}}", false);
        }

        var limit = lo + ((hi - lo) / 3);
        return a == "birth"
            ? new Slot(Known(a, hi), "constrained", $"{{\"to\":{Scalar(a, limit)}}}", false)
            : new Slot(Known(a, hi), "constrained", $"{{\"max\":{Scalar(a, limit)}}}", false);
    }

    private static Person Victim(string id, string relevance, Func<string, Slot> slot, ImmutableDictionary<string, string>? attributeLevels = null, Overlay? overlay = null) =>
        new(
            id,
            "authored",
            false,
            null,
            relevance,
            attributeLevels ?? ImmutableDictionary<string, string>.Empty,
            Attributes.ToImmutableDictionary(a => a, slot),
            overlay);

    private static readonly Slot Controlled = new(UnknownValue, "generated", null, false);

    private static Mutant ControlRequired(Graph g, Pick k, bool reverse)
    {
        var a = AttributeOf(k);
        if (k.C % 2 == 0)
        {
            // The person makes the property protected by its own override and has no control for it (the overlay declaration for the property is removed
            // so that this is the only place that classifies it).
            var person = AttributePerson(g, k, out var index);
            var changed = person with
            {
                AttributeRelevance = person.AttributeRelevance.SetItem(a, k.B % 2 == 0 ? "protected" : "case_relevant"),
                Overlay = person.Overlay is null ? null : person.Overlay with { PerAttribute = person.Overlay.PerAttribute.Remove(a) },
                Slots = person.Slots.SetItem(a, person.Slots[a] with { Mode = null, Constraint = null }),
            };
            return Mutate(Render(With(g, index, changed), reverse), AtAttribute(DiagnosticCodes.ScenControlRequired, person, a));
        }

        // A case overlay makes a background property case-relevant or protected and the person has no control for it. The finding names the overlay. The overlay
        // raises the property either by its own attribute declaration or by its case default, and the person is background by its default or by an explicit
        // property override: a person-scope background with a case-scope classification is valid and the property is effectively protected in the case.
        var level = k.B % 2 == 0 ? "protected" : "case_relevant";
        var byDefault = k.C % 4 >= 2;
        var victim = Victim(
            "test:person/victim-overlay",
            "background",
            name => name == a ? new Slot(UnknownValue, null, null, false) : Controlled,
            byDefault && (k.B / 2) % 2 == 1 ? NoLevels.Add(a, "background") : NoLevels,
            byDefault ? new Overlay(level, NoLevels) : new Overlay("background", NoLevels.Add(a, level)));
        var pointer = byDefault ? "/relevance" : "/attribute_relevance/" + a;
        var set = Render(g with { People = g.People.Add(victim) }, reverse);
        return Mutate(set, new Expect(DiagnosticCodes.ScenControlRequired, 1, d =>
            d.Subject.EntityId == OverlayId(victim.Id) && (d.Subject.Pointer?.EndsWith(pointer, StringComparison.Ordinal) ?? false) && d.Related.Any(r => r.Role == "person" && r.Location.EntityId == victim.Id)));
    }

    private static Mutant RelevanceDowngrade(Graph g, Pick k, bool reverse)
    {
        var a = AttributeOf(k);
        const string victimId = "test:person/victim-downgrade";

        // One victim with a control for every property (so that no control is missing) and exactly one downgrade, of one of the five kinds of the scope rule.
        Mutant Downgrade(string relevance, ImmutableDictionary<string, string> personLevels, Overlay? overlay, bool reportedOnPerson, string pointerEnd)
        {
            var victim = Victim(victimId, relevance, _ => Controlled, personLevels, overlay);
            return Mutate(
                Render(g with { People = g.People.Add(victim) }, reverse),
                new Expect(DiagnosticCodes.ScenRelevanceDowngrade, 1, d =>
                    d.Subject.EntityId == (reportedOnPerson ? victimId : OverlayId(victimId))
                    && (d.Subject.Pointer?.EndsWith(pointerEnd, StringComparison.Ordinal) ?? false)
                    && d.Related.Any(r => r.Role == "protected_classification")));
        }

        switch (k.C % 5)
        {
            case 0: // a person attribute background under a protected person default
                return Downgrade("protected", NoLevels.Add(a, "background"), null, true, "/attribute_relevance/" + a);
            case 1: // a case attribute background under a protected person attribute (the case default is above background, so that this is the only finding)
                return Downgrade("background", NoLevels.Add(a, "protected"), new Overlay("case_relevant", NoLevels.Add(a, "background")), false, "/attribute_relevance/" + a);
            case 2: // a case default background under a protected person default
                return Downgrade("protected", NoLevels, new Overlay("background", NoLevels), false, "/relevance");
            case 3: // a case attribute background under a protected person default
                return Downgrade("protected", NoLevels, new Overlay("case_relevant", NoLevels.Add(a, "background")), false, "/attribute_relevance/" + a);
            case 4: // a case attribute background under a protected case default
                return Downgrade("background", NoLevels, new Overlay("protected", NoLevels.Add(a, "background")), false, "/attribute_relevance/" + a);
            default: // a case attribute background under a protected case default and a protected person default
                return Downgrade("protected", NoLevels, new Overlay("protected", NoLevels.Add(a, "background")), false, "/attribute_relevance/" + a);
        }
    }

    private static readonly (string Name, Defect Inject)[] Defects =
    [
        ("SFC-REF-001 missing required reference", MissingRequiredReference),
        ("SFC-REF-001 unresolved reference", UnresolvedReference),
        ("SFC-REF-001 outside the dependency closure", ReferenceOutsideTheDependencyClosure),
        ("SFC-REF-001 missing vocabulary of a person with attributes", MissingVocabulary),
        ("SFC-REF-002 wrong kind", WrongKind),
        ("SFC-REF-011 template used as an entity", TemplateUsedAsEntity),
        ("SFC-REF-004 identifier reused in one package", IdentifierReusedInOnePackage),
        ("SFC-REF-004 and SFC-REF-003 identifier reused across packages", IdentifierReusedAcrossPackages),
        ("SFC-REF-003 reference to an identifier that two definitions share", AmbiguousReference),
        ("SFC-REF-006 generated identity in authored content", GeneratedIdentityInAuthoredContent),
        ("SFC-REF-009 authored identity with runtime provenance", AuthoredIdentityWithRuntimeProvenance),
        ("SFC-SCEN-020 fixed without a value", FixedWithoutValue),
        ("SFC-SCEN-021 invalid constraint", InvalidConstraint),
        ("SFC-SCEN-022 generated value on excluded or intentionally absent or unknown", GeneratedValueOnForbiddenControl),
        ("SFC-SCEN-023 value on intentionally unknown", ValueOnIntentionallyUnknown),
        ("SFC-SCEN-024 fixed fact against a permission", FixedFactAgainstPermission),
        ("SFC-SCEN-025 case-relevant or protected property without a control", ControlRequired),
        ("SFC-SCEN-026 relevance downgrade", RelevanceDowngrade),
        ("SFC-SCEN-027 non-absence on intentionally absent", NonAbsenceOnIntentionallyAbsent),
    ];

    private static string Fingerprint(IEnumerable<Diagnostic> errors) =>
        string.Join(";", errors.Select(d => d.Code + "@" + d.Subject.EntityId).Order(StringComparer.Ordinal));

    private static void AssertRejected(string name, Mutant mutant, Graph graph, Pick pick)
    {
        var errors = Errors(Check(mutant.Set));
        var context = $"Defect '{name}' pick {pick}. Errors: {Show(errors)}";

        foreach (var expected in mutant.Expected)
        {
            var reported = errors.Where(e => e.Code == expected.Code).ToList();
            Assert.True(reported.Count == expected.Count, $"Expected exactly {expected.Count} {expected.Code}, found {reported.Count}. {context}");
            Assert.True(reported.All(expected.Where), $"{expected.Code} was not reported on the expected definition, pointer or related location. {context}");
        }

        var codes = mutant.Expected.Select(e => e.Code).Concat(mutant.AllowedOther).ToHashSet(StringComparer.Ordinal);
        Assert.True(errors.All(e => codes.Contains(e.Code)), $"An error outside the allowed set {string.Join(",", codes.Order(StringComparer.Ordinal))}. {context}");
        NoDuplicates(errors);
    }

    /// <summary>**Validates: Requirements R10.5, R18.1, R18.2, R18.3, R18.6, R23.3, R23.5**</summary>
    [Fact]
    public void Property_3_an_injected_defect_is_reported_with_its_code_and_nothing_else()
    {
        var pickGen = Gen.Select(Gen.Int[0, 100_000], Gen.Int[0, 100_000], Gen.Int[0, 100_000], (a, b, c) => new Pick(a, b, c));
        Gen.Select(GraphGen, Gen.Int[0, Defects.Length - 1], pickGen, (graph, defect, pick) => (graph, defect, pick)).Sample(
            t =>
            {
                var (name, inject) = Defects[t.defect];
                var mutant = inject(t.graph, t.pick, false);
                AssertRejected(name, mutant, t.graph, t.pick);

                // The same defect with the definitions written in the opposite order gives the same findings (the full Property 5 is task 2.12).
                var reversed = inject(t.graph, t.pick, true);
                Assert.Equal(Fingerprint(Errors(Check(mutant.Set))), Fingerprint(Errors(Check(reversed.Set))));
            },
            iter: 300,
            print: t => $"Defect: {Defects[t.defect].Name}; pick {t.pick}\n{Describe(t.graph)}");
    }

    /// <summary>Every defect class, run once on a fixed graph, so that a class that stops detecting its defect is named in the failure of the property.</summary>
    [Fact]
    public void Every_defect_class_is_detected_on_a_graph_with_all_control_modes()
    {
        var base0 = BaseGraph();
        foreach (var (name, inject) in Defects)
        {
            for (var variant = 0; variant < 6; variant++)
            {
                var p = new Pick(0, variant + 1, variant);
                AssertRejected(name, inject(base0, p, false), base0, p);
            }
        }
    }

    /// <summary>
    /// Owner decision of task 2.10: a reference to an identifier that two definitions share is <c>SFC-REF-003</c> once per reference and the two definitions are
    /// <c>SFC-REF-004</c> once. The result is the same with the definitions in the opposite file order and with the two definitions swapped between the town and the
    /// mystery package. No reference is reported as missing.
    /// </summary>
    [Fact]
    public void An_ambiguous_reference_is_reported_once_and_is_the_same_whichever_package_or_file_holds_which_definition()
    {
        var graph = BaseGraph();
        var fingerprints = new HashSet<string>(StringComparer.Ordinal);
        foreach (var swap in new[] { 0, 1 })
        {
            foreach (var reverse in new[] { false, true })
            {
                var pick = new Pick(0, 1, swap);
                var mutant = AmbiguousReference(graph, pick, reverse);
                AssertRejected("SFC-REF-003", mutant, graph, pick);
                var errors = Errors(Check(mutant.Set));
                Assert.Single(errors, e => e.Code == DiagnosticCodes.RefAmbiguous);
                Assert.Single(errors, e => e.Code == DiagnosticCodes.RefDuplicateDefinition);
                Assert.DoesNotContain(errors, e => e.Code == DiagnosticCodes.RefMissing);
                fingerprints.Add(Fingerprint(errors));
            }
        }

        Assert.Single(fingerprints);
    }

    private static Graph BaseGraph()
    {
        // One person with attributes: every attribute has one of the six controls (two properties are generated), a protected default, an overlay, a property override, and one entry.
        var slots = Attributes
            .Select((a, i) => (a, mode: Modes[i % Modes.Length]))
            .ToImmutableDictionary(x => x.a, x => x.mode switch
            {
                "fixed" => new Slot(Known(x.a, Domain(x.a).Lo), "fixed", null, false),
                "constrained" => new Slot(UnknownValue, "constrained", IsText(x.a) ? $"{{\"allowed\":[\"{Words(x.a)[0]}\"]}}" : x.a == "birth" ? $"{{\"from\":{Scalar(x.a, 0)}}}" : ConstraintNumber(x.a, Domain(x.a).Lo, Domain(x.a).Hi, true, false), false),
                "intentionally_absent" => new Slot(AbsentValue, x.mode, null, false),
                "excluded" => new Slot(Described, x.mode, null, false),
                _ => new Slot(UnknownValue, x.mode, null, false),
            });
        var person = new Person(PersonId(0), "reviewed_generated", false, Template, "case_relevant", ImmutableDictionary<string, string>.Empty.Add("hairstyle", "protected"), slots, new Overlay("case_relevant", ImmutableDictionary<string, string>.Empty.Add("height_cm", "protected")));
        return new Graph([person], [new Entry("test:pni/gen-0", person.Id)]);
    }

    /// <summary>The fixed graph of the previous test is itself valid, so the defect classes above start from a graph without errors.</summary>
    [Fact]
    public void The_base_graph_of_the_defect_classes_is_valid()
    {
        var result = Check(Render(BaseGraph()));
        Assert.Empty(Errors(result));
    }
}
