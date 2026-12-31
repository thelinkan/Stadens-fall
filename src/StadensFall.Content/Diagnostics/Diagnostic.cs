namespace StadensFall.Content.Diagnostics;

/// <summary>Diagnostic severity (content contracts section 9.1).</summary>
public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error,
}

/// <summary>Diagnostic layers in reporting order (contracts section 6, R21.3).</summary>
public enum DiagnosticLayer
{
    File,
    Schema,
    Ref,
    Dep,
    Hist,
    Scen,
    World,
    Save,
}

/// <summary>
/// Where a diagnostic points (contracts section 9.1). <see cref="File"/> is package-relative and <see cref="Pointer"/> is an RFC 6901 JSON Pointer.
/// </summary>
public sealed record DiagnosticLocation(
    string? PackageId = null,
    int? Revision = null,
    string? File = null,
    string? Pointer = null,
    string? EntityId = null)
{
    public static DiagnosticLocation None { get; } = new();
}

/// <summary>A second definition or location involved in a diagnostic, for example the other side of a conflict (R18.2, R23.5).</summary>
public sealed record RelatedLocation(string Role, DiagnosticLocation Location);

/// <summary>
/// A validation diagnostic (contracts section 9.1). English and developer facing. Player-facing messages are separate (R79.5).
/// </summary>
public sealed record Diagnostic
{
    public Diagnostic(
        string code,
        DiagnosticSeverity severity,
        string message,
        DiagnosticLocation subject,
        IReadOnlyList<RelatedLocation>? related = null,
        string? hint = null)
    {
        Code = code;
        Severity = severity;
        Layer = DiagnosticCodes.LayerOf(code);
        Message = message;
        Subject = subject;
        Related = related ?? [];
        Hint = hint;
    }

    public string Code { get; }

    public DiagnosticSeverity Severity { get; }

    public DiagnosticLayer Layer { get; }

    public string Message { get; }

    public DiagnosticLocation Subject { get; }

    public IReadOnlyList<RelatedLocation> Related { get; }

    public string? Hint { get; }

    /// <summary>Creates a diagnostic with the default severity of its code (<see cref="DiagnosticCodes.DefaultSeverity"/>).</summary>
    public static Diagnostic Create(
        string code,
        string message,
        DiagnosticLocation? subject = null,
        IReadOnlyList<RelatedLocation>? related = null,
        string? hint = null) =>
        new(code, DiagnosticCodes.DefaultSeverity(code), message, subject ?? DiagnosticLocation.None, related, hint);

    public override string ToString() => $"{Code} {Severity}: {Message}";
}

/// <summary>Orders and caps diagnostics so that reporting never depends on discovery or file order (contracts section 9.3).</summary>
public sealed class DiagnosticCollector
{
    private readonly List<Diagnostic> _items = [];
    private readonly Dictionary<string, int> _perCode = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _dropped = new(StringComparer.Ordinal);

    /// <param name="capPerCode">Maximum number of diagnostics kept per code (provisional default 100, contracts 9.3).</param>
    public DiagnosticCollector(int capPerCode = 100)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capPerCode, 1);
        CapPerCode = capPerCode;
    }

    public int CapPerCode { get; }

    /// <summary>Number of diagnostics dropped per code because of the cap.</summary>
    public IReadOnlyDictionary<string, int> Dropped => _dropped;

    public bool HasErrors => _items.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>
    /// Adds a diagnostic. When the cap of its code is reached, the kept diagnostics of that code are the first ones in the order of contracts 9.3 and not the first ones
    /// that arrived, so the result never depends on discovery or file order (a later diagnostic that sorts before the last kept one replaces it).
    /// </summary>
    public void Add(Diagnostic diagnostic)
    {
        _perCode.TryGetValue(diagnostic.Code, out var count);
        if (count >= CapPerCode)
        {
            _dropped[diagnostic.Code] = _dropped.GetValueOrDefault(diagnostic.Code) + 1;
            var last = _items.Where(d => d.Code == diagnostic.Code).MaxBy(d => d, SortOrder)!;
            if (SortOrder.Compare(diagnostic, last) < 0)
            {
                _items[_items.IndexOf(last)] = diagnostic;
            }

            return;
        }

        _perCode[diagnostic.Code] = count + 1;
        _items.Add(diagnostic);
    }

    /// <summary>
    /// Adds the counts that an earlier layer dropped with its own cap (contracts 9.3): the layer handed over only the diagnostics that it kept, so without this the omitted
    /// count would be lost. Together with the kept diagnostics added by <see cref="AddRange"/> the dropped count of a code stays the number produced minus the limit.
    /// </summary>
    public void AddDropped(IReadOnlyDictionary<string, int> dropped)
    {
        ArgumentNullException.ThrowIfNull(dropped);
        foreach (var (code, count) in dropped)
        {
            _dropped[code] = _dropped.GetValueOrDefault(code) + count;
        }
    }

    public void AddRange(IEnumerable<Diagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            Add(diagnostic);
        }
    }

    /// <summary>The kept diagnostics sorted by (package_id, revision, file, pointer, code), ordinal.</summary>
    public IReadOnlyList<Diagnostic> ToSortedList() => Sort(_items);

    /// <summary>Sorts diagnostics by (package_id, revision, file, pointer, code), ordinal, then by message so equal keys stay deterministic.</summary>
    public static IReadOnlyList<Diagnostic> Sort(IEnumerable<Diagnostic> diagnostics) => diagnostics.OrderBy(d => d, SortOrder).ToList();

    private static readonly IComparer<Diagnostic> SortOrder = Comparer<Diagnostic>.Create(CompareForSort);

    private static int CompareForSort(Diagnostic x, Diagnostic y)
    {
        var order = string.CompareOrdinal(x.Subject.PackageId ?? string.Empty, y.Subject.PackageId ?? string.Empty);
        order = order != 0 ? order : (x.Subject.Revision ?? 0).CompareTo(y.Subject.Revision ?? 0);
        order = order != 0 ? order : string.CompareOrdinal(x.Subject.File ?? string.Empty, y.Subject.File ?? string.Empty);
        order = order != 0 ? order : string.CompareOrdinal(x.Subject.Pointer ?? string.Empty, y.Subject.Pointer ?? string.Empty);
        order = order != 0 ? order : string.CompareOrdinal(x.Code, y.Code);
        return order != 0 ? order : string.CompareOrdinal(x.Message, y.Message);
    }
}
