using StadensFall.Content.Manifest;

namespace StadensFall.Content.Loading;

/// <summary>
/// The engine capability registry (content contracts section 4.4): for each capability id, the explicit set of supported integer versions.
/// A capability that the engine dropped fails loudly. Nothing is registered by default: the mechanics that the engine really provides register
/// their capabilities (later tasks), so no capability is invented here.
/// </summary>
public sealed class CapabilityRegistry
{
    private readonly Dictionary<string, SortedSet<int>> _supported = new(StringComparer.Ordinal);

    public CapabilityRegistry Register(string id, params int[] versions)
    {
        if (!_supported.TryGetValue(id, out var set))
        {
            _supported[id] = set = [];
        }

        foreach (var version in versions)
        {
            set.Add(version);
        }

        return this;
    }

    public bool Supports(string id, int version) => _supported.TryGetValue(id, out var set) && set.Contains(version);

    public IReadOnlyList<int> VersionsOf(string id) => _supported.TryGetValue(id, out var set) ? [.. set] : [];
}

/// <summary>The content-facing facts about the running engine: its version, the schema versions it supports and its capabilities.</summary>
public sealed record EngineProfile(EngineVersion Version, IReadOnlySet<int> SupportedSchemaVersions, CapabilityRegistry Capabilities)
{
    /// <summary>The content schema versions that exist at M01: version 1 only (contracts section 4.2). There is no "greater or equal" rule.</summary>
    public static IReadOnlySet<int> M01SchemaVersions { get; } = new HashSet<int> { 1 };
}

/// <summary>Validation profile (contracts 5.3 and 3.1). <c>Release</c> turns the format check into an error.</summary>
public enum ValidationProfile
{
    Development,
    Release,
}
