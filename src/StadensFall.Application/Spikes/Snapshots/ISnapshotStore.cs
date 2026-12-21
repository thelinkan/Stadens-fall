namespace StadensFall.Application.Spikes.Snapshots;

// SPIKE (task 1.6, M00-W03, OD-04). Not the production ISaveRepository (M03). The contract exists only to compare
// storage approaches. Do not build on it; see docs/decisions/OD-04-OD-05-direction.md.

/// <summary>Metadata of one committed, immutable snapshot.</summary>
/// <param name="Id">Opaque snapshot identifier.</param>
/// <param name="Sequence">Strictly increasing commit order, starting at 1.</param>
/// <param name="SchemaVersion">Version of the payload schema recorded at write time.</param>
/// <param name="CreatedUtc">Write time (UTC).</param>
public sealed record SnapshotInfo(string Id, long Sequence, int SchemaVersion, DateTimeOffset CreatedUtc);

/// <summary>A snapshot together with its UTF-8 JSON payload.</summary>
public sealed record SnapshotData(SnapshotInfo Info, string PayloadJson);

/// <summary>The requested snapshot does not exist among committed snapshots.</summary>
public sealed class SnapshotNotFoundException(string id)
    : Exception($"Snapshot '{id}' was not found.");

/// <summary>The snapshot was written with a newer schema than the reader supports. It is not silently read.</summary>
public sealed class SnapshotSchemaVersionException(string id, int stored, int supported)
    : Exception($"Snapshot '{id}' has schema version {stored}, but only versions up to {supported} are supported.");

/// <summary>The stored snapshot failed its integrity check. It is never presented as a successful load.</summary>
public sealed class SnapshotCorruptException(string id, string reason)
    : Exception($"Snapshot '{id}' is corrupt: {reason}");

/// <summary>
/// Spike contract for transactional snapshot storage. A write either commits completely and becomes the latest
/// snapshot, or leaves every earlier snapshot intact and no partial snapshot visible.
/// </summary>
public interface ISnapshotStore
{
    /// <summary>Writes a new snapshot. Returns its metadata only after the write is durable and visible.</summary>
    SnapshotInfo Write(int schemaVersion, string payloadJson);

    /// <summary>Lists committed snapshots in commit order (oldest first).</summary>
    IReadOnlyList<SnapshotInfo> List();

    /// <summary>
    /// Reads a committed snapshot by id.
    /// </summary>
    /// <exception cref="SnapshotNotFoundException">No such committed snapshot.</exception>
    /// <exception cref="SnapshotSchemaVersionException">Stored schema version is above <paramref name="maxSupportedSchemaVersion"/>.</exception>
    /// <exception cref="SnapshotCorruptException">Stored data fails its integrity check.</exception>
    SnapshotData Read(string id, int maxSupportedSchemaVersion);

    /// <summary>Reads the most recently committed snapshot, or null when none exists.</summary>
    SnapshotData? ReadLatest(int maxSupportedSchemaVersion);
}
