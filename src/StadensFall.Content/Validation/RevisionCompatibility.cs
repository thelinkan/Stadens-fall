using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;

namespace StadensFall.Content.Validation;

/// <summary>
/// Checks of a declared compatibility against the published revisions that do not depend on a Content_Lock (contracts 4.3, task 2.9). A revision r that declares
/// <c>backward_compatible_since = k</c> with <c>k &lt; r</c> says that it remains compatible with revision k. The declaration is verified, never trusted:
/// every identifier that revision k defines must still exist in r with the same kind (<c>SFC-REF-008</c>, one diagnostic per identifier), and the failure of
/// any such identifier makes the declaration unverified (<c>SFC-DEP-009</c>, naming both revisions). The second half of the rule, that every published
/// dependent still validates against r, runs in <see cref="ContentValidator"/> because it needs the reference layer. Revision numbers are never evidence:
/// when revision k is not installed the declaration cannot be verified, which is an error in the <see cref="ValidationProfile.Release"/> profile only.
/// The lock-dependent checks (<c>SFC-HIST-007</c> locked deadlines) are task 2.18.
/// </summary>
internal static class RevisionCompatibility
{
    public static void Check(IReadOnlyList<LoadedPackage> loaded, ValidationProfile profile, DiagnosticCollector sink)
    {
        foreach (var revision in loaded)
        {
            var manifest = revision.Manifest;
            if (manifest.BackwardCompatibleSince >= manifest.Revision)
            {
                continue;
            }

            var earlier = loaded.FirstOrDefault(p => p.Manifest.PackageId == manifest.PackageId && p.Manifest.Revision == manifest.BackwardCompatibleSince);
            var where = new DiagnosticLocation(manifest.PackageId.Value, manifest.Revision, "manifest.json", "/backward_compatible_since");
            if (earlier is null)
            {
                if (profile == ValidationProfile.Release)
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.DepCompatibilityNotVerified,
                        $"Package '{manifest.PackageId}' revision {manifest.Revision} declares compatibility with revision {manifest.BackwardCompatibleSince}, which is not available, so the declaration cannot be verified (contracts 4.3).",
                        where));
                }

                continue;
            }

            var current = revision.Definitions.ToDictionary(d => d.Id.Value, StringComparer.Ordinal);
            var failures = 0;
            foreach (var definition in earlier.Definitions)
            {
                var related = new[] { new RelatedLocation("earlier_revision", new DiagnosticLocation(manifest.PackageId.Value, earlier.Manifest.Revision, definition.File, definition.Pointer, definition.Id.Value)) };
                if (!current.TryGetValue(definition.Id.Value, out var now))
                {
                    failures++;
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.RefIdentifierChangedKind,
                        $"'{definition.Id}' ({definition.Kind}) is defined in revision {earlier.Manifest.Revision} of '{manifest.PackageId}' but no longer in revision {manifest.Revision}, which declares compatibility with it.",
                        where,
                        related));
                }
                else if (now.Kind != definition.Kind)
                {
                    failures++;
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.RefIdentifierChangedKind,
                        $"'{definition.Id}' was a {definition.Kind} in revision {earlier.Manifest.Revision} and is a {now.Kind} in revision {manifest.Revision} of '{manifest.PackageId}'. An identifier never changes kind (contracts 3.1).",
                        new DiagnosticLocation(manifest.PackageId.Value, manifest.Revision, now.File, now.Pointer, now.Id.Value),
                        related));
                }
            }

            if (failures > 0)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.DepCompatibilityNotVerified,
                    $"Package '{manifest.PackageId}' revision {manifest.Revision} declares backward_compatible_since {manifest.BackwardCompatibleSince}, but {failures} identifier(s) of that revision are missing or changed kind. The declaration is not verified (contracts 4.3).",
                    where));
            }
        }
    }
}