namespace StadensFall.Content.Diagnostics;

/// <summary>
/// Diagnostic codes of content contracts section 9.2 that tasks up to 2.8 use. The table is extended by later tasks without renumbering.
/// Codes are strings of the form <c>SFC-&lt;LAYER&gt;-&lt;nnn&gt;</c>.
/// </summary>
public static class DiagnosticCodes
{
    public const string FileBadEncoding = "SFC-FILE-001";
    public const string FileSyntax = "SFC-FILE-002";
    public const string FileDuplicateMember = "SFC-FILE-003";
    public const string FileLimitExceeded = "SFC-FILE-004";
    public const string FileUnsafePath = "SFC-FILE-005";
    public const string FileNotNfc = "SFC-FILE-006";
    public const string FileNotCanonical = "SFC-FILE-007";
    public const string FileIntegrityMismatch = "SFC-FILE-008";
    public const string FileMissingOrUnlisted = "SFC-FILE-009";
    public const string FileMissingManifestOrNestedRoot = "SFC-FILE-010";
    public const string FileLink = "SFC-FILE-011";

    public const string SchemaViolation = "SFC-SCHEMA-001";
    public const string SchemaUnsupportedVersion = "SFC-SCHEMA-002";
    public const string SchemaNullOrUnknownMember = "SFC-SCHEMA-003";
    public const string SchemaInvalidIdentifier = "SFC-SCHEMA-004";
    public const string SchemaNumberForm = "SFC-SCHEMA-010";

    public const string RefDuplicateDefinition = "SFC-REF-004";
    public const string RefGeneratedIdentity = "SFC-REF-006";

    public const string DepMissing = "SFC-DEP-001";
    public const string DepNoSatisfyingRevision = "SFC-DEP-002";
    public const string DepConflictingConstraints = "SFC-DEP-003";
    public const string DepCycle = "SFC-DEP-004";
    public const string DepUnsupportedCapability = "SFC-DEP-005";
    public const string DepEngineVersion = "SFC-DEP-006";
    public const string DepDigestMismatch = "SFC-DEP-007";

    public const string HistInvalidSequence = "SFC-HIST-005";

    /// <summary>The layer encoded in a code (<c>SFC-FILE-001</c> gives <see cref="DiagnosticLayer.File"/>).</summary>
    public static DiagnosticLayer LayerOf(string code)
    {
        var parts = code.Split('-');
        if (parts.Length != 3 || parts[0] != "SFC")
        {
            throw new ArgumentException($"'{code}' is not a diagnostic code of the form SFC-<LAYER>-<nnn>.", nameof(code));
        }

        return parts[1] switch
        {
            "FILE" => DiagnosticLayer.File,
            "SCHEMA" => DiagnosticLayer.Schema,
            "REF" => DiagnosticLayer.Ref,
            "DEP" => DiagnosticLayer.Dep,
            "HIST" => DiagnosticLayer.Hist,
            "SCEN" => DiagnosticLayer.Scen,
            "WORLD" => DiagnosticLayer.World,
            "SAVE" => DiagnosticLayer.Save,
            _ => throw new ArgumentException($"Unknown diagnostic layer in '{code}'.", nameof(code)),
        };
    }

    /// <summary>Default severity from the table of contracts 9.2. <c>SFC-FILE-007</c> is a warning here (an error in the Release profile, applied by the caller).</summary>
    public static DiagnosticSeverity DefaultSeverity(string code) => code switch
    {
        FileNotCanonical => DiagnosticSeverity.Warning,
        "SFC-REF-007" => DiagnosticSeverity.Info,
        _ => DiagnosticSeverity.Error,
    };
}
