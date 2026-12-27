namespace StadensFall.Content.Json;

/// <summary>
/// Parsing limits (content contracts section 5.1, requirement R21.7). All values are provisional and are confirmed or corrected by tests
/// (contracts section 12, tasks 2.8 and 2.15). Exceeding a limit is SFC-FILE-004 and names the limit.
/// </summary>
public sealed record ContentJsonLimits
{
    /// <summary>The initial values of section 5.1.</summary>
    public static ContentJsonLimits Default { get; } = new();

    /// <summary>JSON document size in bytes (4 MiB).</summary>
    public int MaxDocumentBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>Text resource size in bytes (1 MiB).</summary>
    public int MaxTextResourceBytes { get; init; } = 1024 * 1024;

    /// <summary>Nesting depth of objects and arrays.</summary>
    public int MaxDepth { get; init; } = 32;

    /// <summary>Length of any inline string, in UTF-8 bytes (64 KiB at reader level, the text-field limit). Schemas set the 4 KiB limit of other strings with <c>maxLength</c>.</summary>
    public int MaxStringBytes { get; init; } = 64 * 1024;

    /// <summary>Length of a property name, in characters.</summary>
    public int MaxPropertyNameLength { get; init; } = 64;

    public int MaxMembersPerObject { get; init; } = 1_024;

    public int MaxElementsPerArray { get; init; } = 10_000;

    public int MaxDefinitionsPerDocument { get; init; } = 10_000;

    public int MaxFilesPerPackage { get; init; } = 20_000;

    public int MaxPathLength { get; init; } = 240;

    public int MaxPathSegmentLength { get; init; } = 64;
}
