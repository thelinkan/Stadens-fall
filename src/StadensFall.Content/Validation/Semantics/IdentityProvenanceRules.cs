using StadensFall.Content.Diagnostics;
using StadensFall.Core.Identity;

namespace StadensFall.Content.Validation.Semantics;

/// <summary>
/// One person as the identity rules see it: the entity identity, how the entity itself came to exist, whether it was declared in authored content,
/// and which of its attributes, possessions or residence were generated. <see cref="GeneratedAttributes"/> is attribute-level provenance. It never
/// changes or implies the identity category (contracts 3.7), so no rule reads it.
/// </summary>
public sealed record PersonIdentityDeclaration(
    EntityId Id,
    PersonProvenance Provenance,
    bool DeclaredInAuthoredContent,
    DiagnosticLocation Where,
    IReadOnlyList<string>? GeneratedAttributes = null);

/// <summary>
/// The consistency rules of content contracts 3.7 (Owner decision 2026-12-22). Four categories exist: fixed authored entities (authored identity, provenance
/// <c>Authored</c>), reviewed and fixed generated content (a new authored identity, provenance <c>ReviewedGenerated</c>), authored templates (a
/// <see cref="TemplateId"/>, never an entity) and career-specific generated instances (<c>gen:</c> identity, provenance <c>RuntimeGenerated</c>).
/// Pure function over declarations. It reports nothing for generated attributes on an authored entity.
/// </summary>
public static class IdentityProvenanceRules
{
    public static IReadOnlyList<Diagnostic> Check(IEnumerable<PersonIdentityDeclaration> people, IEnumerable<TemplateId>? templates = null)
    {
        ArgumentNullException.ThrowIfNull(people);
        var templateIds = (templates ?? []).Select(t => t.Id.Value).ToHashSet(StringComparer.Ordinal);
        var findings = new List<Diagnostic>();
        foreach (var person in people)
        {
            var generated = person.Id.Identity.IsGenerated;
            if (generated && person.DeclaredInAuthoredContent)
            {
                findings.Add(Diagnostic.Create(
                    DiagnosticCodes.RefGeneratedIdentity,
                    $"Generated identity '{person.Id.Identity.Text}' is not valid in authored content. Approved generated material is stored under a new authored identifier (contracts 3.4).",
                    person.Where));
            }

            if (generated && person.Provenance != PersonProvenance.RuntimeGenerated)
            {
                findings.Add(Diagnostic.Create(
                    DiagnosticCodes.RefGeneratedIdentityWrongProvenance,
                    $"'{person.Id.Identity.Text}' has a generated identity but the provenance {person.Provenance}. A gen: identity has the provenance RuntimeGenerated (contracts 3.7).",
                    person.Where));
            }

            if (!generated && person.Provenance == PersonProvenance.RuntimeGenerated)
            {
                findings.Add(Diagnostic.Create(
                    DiagnosticCodes.RefAuthoredIdentityRuntimeProvenance,
                    $"'{person.Id.Identity.Text}' has an authored identity but the provenance RuntimeGenerated. An authored identity has the provenance Authored or ReviewedGenerated (contracts 3.7).",
                    person.Where));
            }

            if (!generated && templateIds.Contains(person.Id.Identity.Text))
            {
                findings.Add(Diagnostic.Create(
                    DiagnosticCodes.RefTemplateUsedAsEntity,
                    $"'{person.Id.Identity.Text}' is an authored template identifier and is used as an entity identifier. A template is never an entity (contracts 3.7).",
                    person.Where));
            }
        }

        return findings;
    }
}
