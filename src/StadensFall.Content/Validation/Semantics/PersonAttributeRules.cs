using System.Globalization;
using StadensFall.Content.Diagnostics;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Content.Validation.Semantics;

public sealed record IntRange(int Min, int Max)
{
    public bool Contains(int value) => value >= Min && value <= Max;
}

/// <summary>A shoe-size range with a step: the allowed values are <c>Min</c>, <c>Min + Step</c>, ... up to <c>Max</c>.</summary>
public sealed record SteppedDecimalRange(decimal Min, decimal Max, decimal Step)
{
    public bool Contains(decimal value) => value >= Min && value <= Max && (value - Min) % Step == 0;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Min} to {Max} in steps of {Step}");
}

/// <summary>
/// The content-defined vocabulary of the physical attributes of persons (contracts 3.7): the allowed colours and hairstyles and the ranges of height, weight and
/// shoe size. The engine holds no value. The vocabulary is data that a catalogue provides (the <c>attribute_vocabulary</c> kind, contracts 3.10; the complete appearance catalogue is task 4.9), and
/// this type only carries it to the validator. Changing the data changes the result without changing the engine.
/// </summary>
public sealed class PersonAttributeVocabulary
{
    public PersonAttributeVocabulary(
        string id,
        IEnumerable<string> eyeColours,
        IEnumerable<string> hairColours,
        IEnumerable<string> hairstyles,
        IntRange heightCm,
        IntRange weightKg,
        SteppedDecimalRange shoeSize)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(heightCm);
        ArgumentNullException.ThrowIfNull(weightKg);
        ArgumentNullException.ThrowIfNull(shoeSize);
        if (shoeSize.Step <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(shoeSize), "The shoe-size step must be positive.");
        }

        Id = id;
        EyeColours = eyeColours.ToHashSet(StringComparer.Ordinal);
        HairColours = hairColours.ToHashSet(StringComparer.Ordinal);
        Hairstyles = hairstyles.ToHashSet(StringComparer.Ordinal);
        HeightCm = heightCm;
        WeightKg = weightKg;
        ShoeSize = shoeSize;
    }

    /// <summary>Identifier of the vocabulary (for example the authored identifier of the catalogue definition), named in diagnostics.</summary>
    public string Id { get; }

    public IReadOnlySet<string> EyeColours { get; }

    public IReadOnlySet<string> HairColours { get; }

    public IReadOnlySet<string> Hairstyles { get; }

    public IntRange HeightCm { get; }

    public IntRange WeightKg { get; }

    public SteppedDecimalRange ShoeSize { get; }
}

/// <summary>
/// A person and the semantic attributes attached to its profile. <see cref="MarkedUnknown"/> is the explicit statement that the attributes are not known
/// (contracts 3.7: "reported or explicitly marked Unknown, never defaulted").
/// </summary>
public sealed record PersonAttributeRecord(
    EntityId Person,
    PersonProvenance Provenance,
    SemanticAttributes? Attributes,
    bool MarkedUnknown,
    DiagnosticLocation Where);

/// <summary>
/// The physical-attribute rules of task 2.9 (contracts 3.7, Owner follow-up 2026-12-22). (a) Presence: every authored or reviewed person has a semantic attribute
/// set attached, or is explicitly marked Unknown. The check is of presence, so <c>Known.Unknown</c> in any slot stays valid. (b) Vocabulary: only known values
/// are compared with the vocabulary, that is exact values and the values inside an approximation. An <c>Unknown</c>, <c>Absent</c> or described value is never out
/// of vocabulary. Runtime-generated persons are not checked here: the generator (task 4.9) attaches their attributes.
/// </summary>
public static class PersonAttributeRules
{
    public static IReadOnlyList<Diagnostic> Check(IEnumerable<PersonAttributeRecord> people, PersonAttributeVocabulary vocabulary)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(vocabulary);
        var findings = new List<Diagnostic>();
        foreach (var person in people.Where(p => p.Provenance != PersonProvenance.RuntimeGenerated))
        {
            if (person.Attributes is null)
            {
                if (!person.MarkedUnknown)
                {
                    findings.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenPersonWithoutAttributes,
                        $"Person '{person.Person.Identity.Text}' has no semantic attributes and is not marked Unknown. Attributes are never defaulted (contracts 3.7).",
                        person.Where));
                }

                continue;
            }

            var a = person.Attributes;
            CheckString(findings, person, "EyeColour", a.EyeColour, vocabulary.EyeColours, vocabulary);
            CheckString(findings, person, "HairColour", a.HairColour, vocabulary.HairColours, vocabulary);
            CheckString(findings, person, "Hairstyle", a.Hairstyle, vocabulary.Hairstyles, vocabulary);
            CheckNumber(findings, person, "HeightCm", a.HeightCm, v => vocabulary.HeightCm.Contains(v), $"{vocabulary.HeightCm.Min} to {vocabulary.HeightCm.Max}", vocabulary);
            CheckNumber(findings, person, "WeightKg", a.WeightKg, v => vocabulary.WeightKg.Contains(v), $"{vocabulary.WeightKg.Min} to {vocabulary.WeightKg.Max}", vocabulary);
            CheckNumber(findings, person, "ShoeSize", a.ShoeSize, vocabulary.ShoeSize.Contains, vocabulary.ShoeSize.ToString(), vocabulary);
        }

        return findings;
    }

    private static IEnumerable<T> KnownValues<T>(Known<T> value) =>
        value.Match<IEnumerable<T>>(
            exact: v => [v],
            approximate: a => a.Form switch
            {
                ApproximationForm.Around => [a.Estimate!],
                ApproximationForm.Between => [a.Lower!, a.Upper!],
                _ => [],
            },
            unknown: () => [],
            absent: () => []);

    private static void CheckString(List<Diagnostic> findings, PersonAttributeRecord person, string attribute, Known<string> value, IReadOnlySet<string> allowed, PersonAttributeVocabulary vocabulary)
    {
        foreach (var known in KnownValues(value).Where(v => !allowed.Contains(v)))
        {
            findings.Add(Outside(person, attribute, known, $"one of {{{string.Join(", ", allowed.Order(StringComparer.Ordinal))}}}", vocabulary));
        }
    }

    private static void CheckNumber<T>(List<Diagnostic> findings, PersonAttributeRecord person, string attribute, Known<T> value, Func<T, bool> allowed, string described, PersonAttributeVocabulary vocabulary)
        where T : IFormattable
    {
        foreach (var known in KnownValues(value).Where(v => !allowed(v)))
        {
            findings.Add(Outside(person, attribute, known.ToString(null, CultureInfo.InvariantCulture), described, vocabulary));
        }
    }

    private static Diagnostic Outside(PersonAttributeRecord person, string attribute, string value, string allowed, PersonAttributeVocabulary vocabulary) =>
        Diagnostic.Create(
            DiagnosticCodes.ScenAttributeOutsideVocabulary,
            $"Person '{person.Person.Identity.Text}': {attribute} '{value}' is outside the vocabulary '{vocabulary.Id}' (allowed: {allowed}).",
            person.Where);
}
