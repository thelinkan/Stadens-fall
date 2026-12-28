using StadensFall.Content.Diagnostics;
using StadensFall.Core.Information;

namespace StadensFall.Content.Validation.Semantics;

/// <summary>
/// The generation relevance of a property (Owner decision 2026-12-28, contracts 3.9a). The order is the order of restriction: a <see cref="Protected"/>
/// property is more restricted than a <see cref="CaseRelevant"/> one, which is more restricted than a <see cref="Background"/> one. This is <b>generation
/// relevance</b> only. It never grants or withholds disclosure (that is <c>DisclosurePermission</c> of a narrative entry), and it is internal: no player
/// projection may show it (task 2.20).
/// </summary>
[NotForPlayerProjection]
public enum GenerationRelevance
{
    Background = 0,
    CaseRelevant = 1,
    Protected = 2,
}

/// <summary>The scope that a relevance classification is declared at, from the most general to the most specific (contracts 3.9a).</summary>
[NotForPlayerProjection]
public enum RelevanceLevel
{
    /// <summary>The default of the person (<c>relevance</c> of the person definition).</summary>
    PersonDefault = 0,

    /// <summary>The default of the person within one mystery (<c>relevance</c> of a <c>case_relevance</c> definition).</summary>
    CaseDefault = 1,

    /// <summary>One attribute of the person (<c>attribute_relevance</c> of the person definition).</summary>
    Property = 2,

    /// <summary>One attribute of the person within one mystery (<c>attribute_relevance</c> of a <c>case_relevance</c> definition).</summary>
    CaseProperty = 3,
}

/// <summary>One declared classification of one property, with where it was declared. Internal metadata.</summary>
[NotForPlayerProjection]
public sealed record RelevanceDeclaration(RelevanceLevel Level, GenerationRelevance Relevance, DiagnosticLocation Where);

/// <summary>
/// The rules for combining relevance classifications (contracts 3.9a). Pure functions, no dependency on disclosure permissions or on the generation controls:
/// <list type="bullet">
/// <item>The <b>effective</b> relevance of a property is the most restrictive of every declaration that applies (<see cref="Effective"/>). An absent
/// declaration is <see cref="GenerationRelevance.Background"/>. A person is therefore never permanently classified: a background person of one case may be
/// case-relevant in a later one, and individual properties may differ.</item>
/// <item>A <see cref="GenerationRelevance.Protected"/> classification never loses protection through a <see cref="GenerationRelevance.Background"/> one. A
/// background declaration at a more specific level than a protected one (the order of <see cref="RelevanceLevel"/>) is <c>SFC-SCEN-026</c>. The effective relevance stays protected. A more specific protected classification of a property whose
/// default is background is the intended pattern and is not a finding.</item>
/// <item>An effective relevance of case-relevant or protected requires an explicit generation control (<see cref="RequiresControl"/>, R23.3).</item>
/// </list>
/// </summary>
public static class RelevanceRules
{
    public static GenerationRelevance Effective(IEnumerable<RelevanceDeclaration> declarations)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        return declarations.Select(d => d.Relevance).DefaultIfEmpty(GenerationRelevance.Background).Max();
    }

    public static bool RequiresControl(GenerationRelevance relevance) => relevance is GenerationRelevance.CaseRelevant or GenerationRelevance.Protected;

    /// <summary>Reports every background declaration that would downgrade a protected declaration of a more general level. One finding per background declaration.</summary>
    public static IReadOnlyList<Diagnostic> CheckNoDowngrade(string subject, string attribute, IReadOnlyList<RelevanceDeclaration> declarations)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        var findings = new List<Diagnostic>();
        foreach (var background in declarations.Where(d => d.Relevance == GenerationRelevance.Background).OrderBy(d => d.Level))
        {
            var protectedAbove = declarations.Where(d => d.Relevance == GenerationRelevance.Protected && d.Level < background.Level).OrderBy(d => d.Level).FirstOrDefault();
            if (protectedAbove is null)
            {
                continue;
            }

            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenRelevanceDowngrade,
                $"{subject} {attribute}: the {Describe(background.Level)} classification 'background' would downgrade the {Describe(protectedAbove.Level)} classification 'protected'. A protected property never loses protection through a background classification, so its effective relevance stays protected.",
                background.Where,
                [new RelatedLocation("protected_classification", protectedAbove.Where)]));
        }

        return findings;
    }

    private static string Describe(RelevanceLevel level) => level switch
    {
        RelevanceLevel.PersonDefault => "person-default",
        RelevanceLevel.CaseDefault => "case-scoped person",
        RelevanceLevel.Property => "property-level",
        _ => "case-scoped property-level",
    };
}
