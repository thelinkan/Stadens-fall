namespace StadensFall.Core.Identity;

/// <summary>
/// Reserved authored namespaces as data (content contracts section 3.1). This type only classifies.
/// The <c>Release</c> profile that rejects them (SFC-REF-005) belongs to the validator (task 2.9).
/// </summary>
public static class ReservedNamespaces
{
    /// <summary>Official content. <c>stadensfall</c> and <c>stadensfall.*</c>. Only official packages may use it.</summary>
    public const string Official = "stadensfall";

    /// <summary>Fixtures only. <c>test</c> and <c>test.*</c>.</summary>
    public const string Fixture = "test";

    /// <summary>Exact reserved names that the Release profile rejects.</summary>
    public static IReadOnlyList<string> RejectedInRelease { get; } = ["test", "engine", "core", "system", "gen"];

    /// <summary>True when the namespace is reserved in any way (official, engine-owned, generated or fixture).</summary>
    public static bool IsReserved(string ns) =>
        IsFamily(ns, Official) || IsFamily(ns, Fixture) || ns is "engine" or "core" or "system" or "gen";

    /// <summary>True when the Release profile would reject the namespace (<c>test</c>, <c>test.*</c>, <c>engine</c>, <c>core</c>, <c>system</c>, <c>gen</c>).</summary>
    public static bool IsRejectedInRelease(string ns) =>
        IsFamily(ns, Fixture) || ns is "engine" or "core" or "system" or "gen";

    /// <summary>True when only official packages may use the namespace.</summary>
    public static bool IsOfficialOnly(string ns) => IsFamily(ns, Official);

    private static bool IsFamily(string ns, string root) =>
        ns.Equals(root, StringComparison.Ordinal) || ns.StartsWith(root + ".", StringComparison.Ordinal);
}
