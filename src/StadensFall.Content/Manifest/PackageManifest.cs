using System.Globalization;
using StadensFall.Core.Identity;

namespace StadensFall.Content.Manifest;

/// <summary>Package types (content contracts section 2.1). <c>Campaign</c> is the sixth type decided by the Owner (Q6).</summary>
public enum PackageType
{
    TownBase,
    TownExtension,
    Mystery,
    Catalogue,
    AssetBundle,
    Campaign,
}

/// <summary>The single explicit mapping between <see cref="PackageType"/> and its snake_case content name (no reflection).</summary>
public static class PackageTypeNames
{
    public static IReadOnlyList<PackageType> All { get; } =
        [PackageType.TownBase, PackageType.TownExtension, PackageType.Mystery, PackageType.Catalogue, PackageType.AssetBundle, PackageType.Campaign];

    public static string ToContentName(PackageType type) => type switch
    {
        PackageType.TownBase => "town_base",
        PackageType.TownExtension => "town_extension",
        PackageType.Mystery => "mystery",
        PackageType.Catalogue => "catalogue",
        PackageType.AssetBundle => "asset_bundle",
        PackageType.Campaign => "campaign",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown package type."),
    };

    public static bool TryParse(string? name, out PackageType type)
    {
        foreach (var candidate in All)
        {
            if (string.Equals(ToContentName(candidate), name, StringComparison.Ordinal))
            {
                type = candidate;
                return true;
            }
        }

        type = default;
        return false;
    }
}

/// <summary>An engine version <c>MAJOR.MINOR.PATCH</c>, numeric, compared per component without pre-release identifiers (contracts section 4.1).</summary>
public readonly record struct EngineVersion(int Major, int Minor, int Patch) : IComparable<EngineVersion>
{
    public int CompareTo(EngineVersion other)
    {
        var c = Major.CompareTo(other.Major);
        if (c != 0)
        {
            return c;
        }

        c = Minor.CompareTo(other.Minor);
        return c != 0 ? c : Patch.CompareTo(other.Patch);
    }

    public static bool operator <(EngineVersion left, EngineVersion right) => left.CompareTo(right) < 0;

    public static bool operator >(EngineVersion left, EngineVersion right) => left.CompareTo(right) > 0;

    public static bool operator <=(EngineVersion left, EngineVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >=(EngineVersion left, EngineVersion right) => left.CompareTo(right) >= 0;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");

    public static bool TryParse(string? text, out EngineVersion version)
    {
        version = default;
        var parts = text?.Split('.');
        if (parts is not { Length: 3 })
        {
            return false;
        }

        var numbers = new int[3];
        for (var i = 0; i < 3; i++)
        {
            var part = parts[i];
            if (part.Length == 0 || (part.Length > 1 && part[0] == '0') || !part.All(char.IsAsciiDigit)
                || !int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }
        }

        version = new EngineVersion(numbers[0], numbers[1], numbers[2]);
        return true;
    }
}

/// <summary>Engine compatibility range <c>[MinVersion, MaxVersionExclusive)</c> (contracts section 4.4).</summary>
public sealed record EngineCompatibility(EngineVersion MinVersion, EngineVersion? MaxVersionExclusive)
{
    public bool Accepts(EngineVersion engine) => engine >= MinVersion && (MaxVersionExclusive is null || engine < MaxVersionExclusive.Value);
}

/// <summary>An engine capability the package needs, at an exact version (contracts section 4.4).</summary>
public sealed record CapabilityRequirement(string Id, int Version);

/// <summary>A dependency on another package (contracts section 2.2). Acceptance of a revision is defined in section 4.3.</summary>
public sealed record PackageDependency(AuthoredId Package, int MinRevision, int? MaxRevision, bool Optional);

/// <summary>Package-relative entry points: definition files or directories, and resource directories (contracts section 2.1).</summary>
public sealed record EntryPoints(IReadOnlyList<string> Definitions, IReadOnlyList<string> Resources);

public sealed record IntegrityFile(string Path, long Bytes, string Sha256);

/// <summary>Integrity information (contracts section 4.5). Detects corruption and incomplete installs. It is not tamper protection (OD-29).</summary>
public sealed record PackageIntegrity(IReadOnlyList<IntegrityFile> Files, string PackageDigest)
{
    public const string Algorithm = "sha256";
}

/// <summary>Public metadata: Swedish title and description without hidden case information (design D14).</summary>
public sealed record PublicMetadata(string? Title, string? Description);

/// <summary>
/// The typed package manifest (content contracts section 2). Only the loader and the tools create it, from a manifest that passed the bounded reader
/// and the schema layer. <c>required_generator_version</c> is reserved and is not part of schema version 1 (its syntax belongs to the generator task).
/// </summary>
public sealed record PackageManifest(
    AuthoredId PackageId,
    PackageType PackageType,
    int Revision,
    int BackwardCompatibleSince,
    int SchemaVersion,
    EngineCompatibility Engine,
    IReadOnlyList<CapabilityRequirement> RequiredCapabilities,
    IReadOnlyList<PackageDependency> Dependencies,
    EntryPoints EntryPoints,
    PackageIntegrity Integrity,
    PublicMetadata? PublicMetadata);
