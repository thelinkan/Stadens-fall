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

    /// <summary>
    /// The engine version for content validation: the provisional internal development version <b>0.2.0</b> (Owner decision, task 2.9). This is the one
    /// authoritative place. The content tool, the game host and the tests take the version from here, and no other place may hard-code it. The engine
    /// has no release number yet, so the value is replaced here, and only here, when it does.
    /// </summary>
    public static EngineVersion DevelopmentVersion { get; } = new(0, 2, 0);

    /// <summary>
    /// The engine profile that the tool and the host validate against: <see cref="DevelopmentVersion"/>, the supported schema versions and the capabilities that
    /// <paramref name="capabilities"/> registers. No capability is registered by default (none is invented), so a package that requires one is rejected
    /// (<c>SFC-DEP-005</c>) until the mechanic that provides it registers it.
    /// </summary>
    public static EngineProfile CreateDevelopment(Action<CapabilityRegistry>? capabilities = null)
    {
        var registry = new CapabilityRegistry();
        capabilities?.Invoke(registry);
        return new EngineProfile(DevelopmentVersion, M01SchemaVersions, registry);
    }
}

/// <summary>Validation profile (contracts 5.3 and 3.1). <c>Release</c> turns the format check into an error.</summary>
public enum ValidationProfile
{
    Development,
    Release,
}
