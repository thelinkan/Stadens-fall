using StadensFall.Content.Diagnostics;

namespace StadensFall.Content.Schema;

/// <summary>Maps schema violations to diagnostics (contracts 9.2), the same way for the loader and for the authoring tool.</summary>
internal static class SchemaDiagnostics
{
    public static IEnumerable<Diagnostic> From(SchemaValidationOutcome outcome, DiagnosticLocation location)
    {
        foreach (var violation in outcome.Violations)
        {
            var unknown = violation.Keyword == "additionalProperties";
            var message = unknown
                ? $"Unknown member at '{violation.Pointer}' (additionalProperties is false)."
                : $"{violation.Keyword}: {violation.Message}";
            if (unknown && violation.Pointer.EndsWith("/required_generator_version", StringComparison.Ordinal) && violation.Pointer.Count(c => c == '/') == 1)
            {
                message = "required_generator_version is reserved. This engine defines no generator version, so a package that requires one is rejected and is never used with the requirement ignored (R23.6).";
            }

            yield return Diagnostic.Create(
                unknown ? DiagnosticCodes.SchemaNullOrUnknownMember : DiagnosticCodes.SchemaViolation,
                message,
                location with { Pointer = violation.Pointer });
        }
    }
}
