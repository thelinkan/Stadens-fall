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
/// <item>A <see cref="GenerationRelevance.Protected"/> classification never loses protection through a <see cref="GenerationRelevance.Background"/> one.
/// This is an explicit rule of scope (Owner decision of task 2.10, <see cref="IsDowngrade"/>), not a consequence of the order of the levels: a downgrade exists only
/// when a declaration attempts to lower a protected classification that applies within the same or a more general scope. A case-scoped background under a protected
/// person default (a case default or a case attribute), a case attribute background under a protected person attribute or a protected case default, and a person attribute
/// background under a protected person default are <c>SFC-SCEN-026</c>. A default never lowers a more specific protected attribute declaration (a case default of background
/// beside a protected person attribute is the intended pattern, and the overlay has to state a default). A person-scope background (default or attribute) with a protected case-scope declaration is <b>not</b> a downgrade:
/// case scope raises protection within its case. The effective relevance stays the most restrictive in every case. A more specific protected classification of a property whose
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

    /// <summary>
    /// True when <paramref name="background"/> attempts to lower <paramref name="protectedClassification"/>: the protected classification applies within the same
    /// or a more general scope than the background one. Case scope raises protection within its case and never lowers a person-scope classification, so a
    /// person-scope background under a case-scope protected classification is not a downgrade. The rule, over the four levels:
    /// <list type="table">
    /// <listheader><term>Background declaration</term><description>Downgrades a protected declaration at</description></listheader>
    /// <item><term><see cref="RelevanceLevel.PersonDefault"/></term><description>nothing (nothing is more general)</description></item>
    /// <item><term><see cref="RelevanceLevel.Property"/></term><description><see cref="RelevanceLevel.PersonDefault"/></description></item>
    /// <item><term><see cref="RelevanceLevel.CaseDefault"/></term><description><see cref="RelevanceLevel.PersonDefault"/> (a default never lowers a more specific protected attribute override)</description></item>
    /// <item><term><see cref="RelevanceLevel.CaseProperty"/></term><description><see cref="RelevanceLevel.PersonDefault"/>, <see cref="RelevanceLevel.Property"/> and <see cref="RelevanceLevel.CaseDefault"/></description></item>
    /// </list>
    /// A protected classification that is more specific than the background one, and one of the same level, never conflicts (a protected property of a background default is the intended pattern).
    /// </summary>
    public static bool IsDowngrade(RelevanceDeclaration background, RelevanceDeclaration protectedClassification)
    {
        ArgumentNullException.ThrowIfNull(background);
        ArgumentNullException.ThrowIfNull(protectedClassification);
        if (background.Relevance != GenerationRelevance.Background || protectedClassification.Relevance != GenerationRelevance.Protected)
        {
            return false;
        }

        return background.Level switch
        {
            RelevanceLevel.Property => protectedClassification.Level is RelevanceLevel.PersonDefault,
            RelevanceLevel.CaseDefault => protectedClassification.Level is RelevanceLevel.PersonDefault,
            RelevanceLevel.CaseProperty => protectedClassification.Level is RelevanceLevel.PersonDefault or RelevanceLevel.Property or RelevanceLevel.CaseDefault,
            _ => false,
        };
    }

    /// <summary>
    /// Reports every background declaration of <paramref name="declarations"/> that would downgrade a protected declaration (<see cref="IsDowngrade"/>). The
    /// protected declaration may be one of <paramref name="declarations"/> or one of <paramref name="applying"/>, the declarations of another definition that
    /// apply to the same property, for example the person's own declarations when <paramref name="declarations"/> are those of a case-scoped overlay. A finding
    /// is reported at the background declaration, so each definition reports only its own declarations. One finding per background declaration, naming the first
    /// protected declaration (the most general) that it would lower. The message names the attribute only when one of the two declarations is attribute-level.
    /// </summary>
    public static IReadOnlyList<Diagnostic> CheckNoDowngrade(
        string subject,
        string attribute,
        IReadOnlyList<RelevanceDeclaration> declarations,
        IReadOnlyList<RelevanceDeclaration>? applying = null)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        var all = declarations.Concat(applying ?? []).ToList();
        var findings = new List<Diagnostic>();
        foreach (var background in declarations.Where(d => d.Relevance == GenerationRelevance.Background).OrderBy(d => d.Level))
        {
            var lowered = all.Where(p => IsDowngrade(background, p)).OrderBy(p => p.Level).FirstOrDefault();
            if (lowered is null)
            {
                continue;
            }

            var named = IsPropertyLevel(background.Level) || IsPropertyLevel(lowered.Level) ? $"{subject} {attribute}" : subject;
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenRelevanceDowngrade,
                $"{named}: the {Describe(background.Level)} classification 'background' would downgrade the {Describe(lowered.Level)} classification 'protected'. A protected property never loses protection through a background classification, so its effective relevance stays protected.",
                background.Where,
                [new RelatedLocation("protected_classification", lowered.Where)]));
        }

        return findings;
    }

    private static bool IsPropertyLevel(RelevanceLevel level) => level is RelevanceLevel.Property or RelevanceLevel.CaseProperty;

    private static string Describe(RelevanceLevel level) => level switch
    {
        RelevanceLevel.PersonDefault => "person-default",
        RelevanceLevel.CaseDefault => "case-scoped person",
        RelevanceLevel.Property => "property-level",
        _ => "case-scoped property-level",
    };
}
