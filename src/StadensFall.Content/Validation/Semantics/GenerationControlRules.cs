using System.Globalization;
using StadensFall.Content.Diagnostics;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Content.Validation.Semantics;

/// <summary>
/// The six distinct meanings of a generation permission (requirements R23.1, design section 13, content contracts 3.9).
/// <list type="bullet">
/// <item><see cref="Fixed"/>: an explicitly defined value that must be preserved.</item>
/// <item><see cref="Constrained"/>: generation is permitted only within the declared constraint.</item>
/// <item><see cref="Generated"/>: generation is permitted under the applicable generator and catalogue rules.</item>
/// <item><see cref="Excluded"/>: generation is prohibited for the property. It does not by itself establish a known absence or unknown information.</item>
/// <item><see cref="IntentionallyAbsent"/>: the value is a known absence (<c>Known.Absent</c>) that must be preserved, and it is never filled by generation.</item>
/// <item><see cref="IntentionallyUnknown"/>: the value must remain unknown and is neither generated nor inferred.</item>
/// </list>
/// </summary>
public enum GenerationMode
{
    Fixed,
    Constrained,
    Generated,
    Excluded,
    IntentionallyAbsent,
    IntentionallyUnknown,
}

/// <summary>What kind of values a controlled property holds, which decides the meaning of a constraint.</summary>
public enum ControlledValueKind
{
    Text,
    Number,
    Date,
}

/// <summary>The constraint of a <see cref="GenerationMode.Constrained"/> control: a set of texts, a numeric range or a date range. Only the members that fit the property are meaningful.</summary>
public sealed record GenerationConstraint(
    IReadOnlyList<string>? Allowed = null,
    decimal? Min = null,
    decimal? Max = null,
    CivilDate? From = null,
    CivilDate? To = null);

public sealed record GenerationControl(GenerationMode Mode, GenerationConstraint? Constraint = null);

/// <summary>
/// One property with its explicit generation control (or none) and its authored value state, as the control rules see it. The vocabulary limits
/// (<see cref="AllowedTexts"/>, <see cref="RangeMin"/>, <see cref="RangeMax"/>) are content data, never engine constants.
/// </summary>
public sealed record ControlledProperty(
    string Subject,
    string Attribute,
    ControlledValueKind ValueKind,
    KnownState ValueState,
    IReadOnlyList<object> KnownValues,
    bool ValueIsGenerated,
    GenerationControl? Control,
    bool ControlRequired,
    DiagnosticLocation Where,
    DiagnosticLocation? ControlWhere = null,
    IReadOnlySet<string>? AllowedTexts = null,
    decimal? RangeMin = null,
    decimal? RangeMax = null);

/// <summary>
/// The content-level rules for generation controls (requirements R23.2, R23.3, R23.5, Property 3; contracts 3.9). Pure functions. Runtime generation is not
/// here (M03). The four cases of R23.2 stay distinct: a <b>missing</b> property is a missing member and never a permission to generate, an <b>explicit
/// absence</b> is <c>Known.Absent</c>, an <b>unknown</b> value is <c>Known.Unknown</c>, and a <b>permission to generate</b> is a <see cref="GenerationControl"/>.
/// <list type="bullet">
/// <item>No control on a property that <see cref="ControlledProperty.ControlRequired"/> (effectively case-relevant or protected, see <see cref="RelevanceRules"/>) is <c>SFC-SCEN-025</c>. Permission is never inferred from missing data (R23.3), and an uncontrolled background slot carries no permission at content level (contracts 3.9).</item>
/// <item><c>Fixed</c> requires a value: exact, approximate or an explicit absence. <c>Known.Unknown</c> is not a value (<c>SFC-SCEN-020</c>).</item>
/// <item><c>Constrained</c> requires a valid constraint of the right shape inside the vocabulary (<c>SFC-SCEN-021</c>). An authored value outside it conflicts (<c>SFC-SCEN-024</c>).</item>
/// <item><c>Generated</c> with a known value or an explicit absence is a conflict between a fixed fact and a permission (<c>SFC-SCEN-024</c>, R23.5). <c>Known.Unknown</c> is the normal state of a property that may be generated.</item>
/// <item><c>Excluded</c>, <c>IntentionallyAbsent</c> and <c>IntentionallyUnknown</c> must not carry a generated value (<c>SFC-SCEN-022</c>). An authored value on an <c>Excluded</c> property is allowed: authored content is not generation.</item>
/// <item><c>IntentionallyAbsent</c> requires the explicit absence <c>Known.Absent</c> (<c>SFC-SCEN-027</c>) and no generated value (<c>SFC-SCEN-022</c>). An unknown value or a known value contradicts it.</item>
/// <item><c>IntentionallyUnknown</c> requires <c>Known.Unknown</c> (<c>SFC-SCEN-023</c>). An exact or approximate value, or an explicit absence, contradicts it.</item>
/// </list>
/// </summary>
public static class GenerationControlRules
{
    public static IReadOnlyList<Diagnostic> Check(ControlledProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);
        var findings = new List<Diagnostic>();
        var name = $"{property.Subject} {property.Attribute}";
        IReadOnlyList<RelatedLocation> related = property.ControlWhere is null ? [] : [new RelatedLocation("generation_control", property.ControlWhere)];

        void Add(string code, string message) => findings.Add(Diagnostic.Create(code, message, property.Where, related));

        if (property.Control is null)
        {
            if (property.ControlRequired)
            {
                Add(DiagnosticCodes.ScenControlRequired, $"{name} has no explicit generation control. A case-relevant or protected property requires one, and permission to generate is never inferred from missing data (R23.3).");
            }

            return findings;
        }

        var hasValue = property.ValueState is KnownState.Known or KnownState.Approximate;
        switch (property.Control.Mode)
        {
            case GenerationMode.Fixed:
                if (property.ValueState == KnownState.Unknown)
                {
                    Add(DiagnosticCodes.ScenFixedWithoutValue, $"{name} is Fixed but its value is unknown. A fixed property needs a value (or an explicit absence) that is preserved.");
                }

                break;

            case GenerationMode.Constrained:
                var invalid = ConstraintProblems(property).ToList();
                foreach (var problem in invalid)
                {
                    Add(DiagnosticCodes.ScenInvalidConstraint, $"{name}: invalid constraint. {problem}");
                }

                if (invalid.Count == 0 && hasValue && property.Control.Constraint is { } constraint)
                {
                    foreach (var value in property.KnownValues.Where(v => !Satisfies(constraint, v)))
                    {
                        Add(DiagnosticCodes.ScenFixedFactConflictsWithPermission, $"{name}: the fixed value '{Format(value)}' lies outside the constraint that the Constrained control permits (R23.5).");
                    }
                }

                break;

            case GenerationMode.Generated:
                if (hasValue || property.ValueState == KnownState.Absent)
                {
                    Add(DiagnosticCodes.ScenFixedFactConflictsWithPermission, $"{name} is Generated but already has {(hasValue ? "an authored value" : "an explicit absence")}. A fixed fact and a permission to generate conflict (R23.5). Use Fixed to keep it, or leave the value unknown.");
                }

                break;

            case GenerationMode.Excluded:
                if (property.ValueIsGenerated)
                {
                    Add(DiagnosticCodes.ScenGeneratedValueForbidden, $"{name} is Excluded but carries a generated value. Generation is prohibited for it.");
                }

                break;

            case GenerationMode.IntentionallyAbsent:
                if (property.ValueState != KnownState.Absent)
                {
                    Add(DiagnosticCodes.ScenIntentionallyAbsentHasNoAbsence, $"{name} is IntentionallyAbsent but its value is {property.ValueState}. It must be the explicit absence Known.Absent and is never filled by generation.");
                }

                if (property.ValueIsGenerated)
                {
                    Add(DiagnosticCodes.ScenGeneratedValueForbidden, $"{name} is IntentionallyAbsent but carries a generated value.");
                }

                break;

            case GenerationMode.IntentionallyUnknown:
                if (property.ValueState != KnownState.Unknown)
                {
                    Add(DiagnosticCodes.ScenIntentionallyUnknownHasValue, $"{name} is IntentionallyUnknown but its value is {property.ValueState}. It must be Known.Unknown and is never generated or inferred.");
                }

                if (property.ValueIsGenerated)
                {
                    Add(DiagnosticCodes.ScenGeneratedValueForbidden, $"{name} is IntentionallyUnknown but carries a generated value.");
                }

                break;
        }

        return findings;
    }

    private static IEnumerable<string> ConstraintProblems(ControlledProperty property)
    {
        var c = property.Control!.Constraint;
        if (c is null)
        {
            yield return "A Constrained control needs a constraint.";
            yield break;
        }

        switch (property.ValueKind)
        {
            case ControlledValueKind.Text:
                if (c.Min is not null || c.Max is not null || c.From is not null || c.To is not null)
                {
                    yield return "A text property is constrained by 'allowed' only.";
                }

                if (c.Allowed is null || c.Allowed.Count == 0)
                {
                    yield return "'allowed' must list at least one value.";
                }
                else if (property.AllowedTexts is { } vocabulary)
                {
                    foreach (var outside in c.Allowed.Where(a => !vocabulary.Contains(a)))
                    {
                        yield return $"'{outside}' is not in the vocabulary.";
                    }
                }

                break;

            case ControlledValueKind.Number:
                if (c.Allowed is not null || c.From is not null || c.To is not null)
                {
                    yield return "A numeric property is constrained by 'min' and 'max' only.";
                }

                if (c.Min is null && c.Max is null)
                {
                    yield return "'min' or 'max' is required.";
                }
                else
                {
                    if (c.Min is { } min && c.Max is { } max && min > max)
                    {
                        yield return $"'min' {min.ToString(CultureInfo.InvariantCulture)} is above 'max' {max.ToString(CultureInfo.InvariantCulture)}.";
                    }

                    if ((c.Min is { } lo && property.RangeMin is { } rangeMin && lo < rangeMin) || (c.Max is { } hi && property.RangeMax is { } rangeMax && hi > rangeMax))
                    {
                        yield return "The range lies outside the range that the vocabulary allows.";
                    }
                }

                break;

            case ControlledValueKind.Date:
                if (c.Allowed is not null || c.Min is not null || c.Max is not null)
                {
                    yield return "A date property is constrained by 'from' and 'to' only.";
                }

                if (c.From is null && c.To is null)
                {
                    yield return "'from' or 'to' is required.";
                }
                else if (c.From is { } from && c.To is { } to && from > to)
                {
                    yield return $"'from' {from} is after 'to' {to}.";
                }

                break;
        }
    }

    private static bool Satisfies(GenerationConstraint c, object value) => value switch
    {
        string text => c.Allowed?.Contains(text, StringComparer.Ordinal) ?? true,
        decimal number => (c.Min is null || number >= c.Min) && (c.Max is null || number <= c.Max),
        CivilDate date => (c.From is null || date >= c.From) && (c.To is null || date <= c.To),
        _ => true,
    };

    private static string Format(object value) => value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString() ?? string.Empty;
}
