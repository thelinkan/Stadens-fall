using System.Text;
using System.Text.Json;
using StadensFall.Application.Spikes.Snapshots;

namespace StadensFall.Persistence.Spikes;

/// <summary>
/// SPIKE (task 1.6): the alternative. Immutable snapshot files plus an index. A snapshot is written to a temporary
/// file, flushed to disk, then renamed into place. The index is rewritten the same way and its atomic replacement is
/// the commit point. A snapshot file that is not listed in the index is invisible. Single writer assumed.
/// Not production persistence (M03).
/// </summary>
public sealed class FileSnapshotStore : ISnapshotStore
{
    public const string StageAfterTempFlushed = "file:after-snapshot-temp-flushed";
    public const string StageAfterSnapshotRenamed = "file:after-snapshot-renamed-before-index";
    public const string StageAfterIndexTempFlushed = "file:after-index-temp-flushed-before-rename";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly string _directory;

    /// <summary>Test hook: called with a stage name inside the write. Throwing simulates a crash at that point.</summary>
    public Action<string>? FaultInjector { get; set; }

    public FileSnapshotStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
    }

    private string IndexPath => Path.Combine(_directory, "index.json");

    private string SnapshotPath(string id) => Path.Combine(_directory, $"snapshot-{id}.json");

    public SnapshotInfo Write(int schemaVersion, string payloadJson)
    {
        // No cleanup on failure by design: a real crash cannot clean up either. Leftover *.tmp files and
        // unindexed snapshot files are ignored by readers.
        var index = LoadIndex();
        var id = Guid.NewGuid().ToString("N");
        var info = new SnapshotInfo(
            id,
            index.Count == 0 ? 1 : index[^1].Sequence + 1,
            schemaVersion,
            DateTimeOffset.UtcNow);

        var envelope = new Envelope(info.Id, info.Sequence, info.SchemaVersion, info.CreatedUtc,
            SqliteSnapshotStore.Sha256Hex(payloadJson), payloadJson);

        var snapshotTemp = SnapshotPath(id) + ".tmp";
        WriteFlushed(snapshotTemp, JsonSerializer.Serialize(envelope, Json));
        FaultInjector?.Invoke(StageAfterTempFlushed);

        File.Move(snapshotTemp, SnapshotPath(id));
        FaultInjector?.Invoke(StageAfterSnapshotRenamed);

        var newIndex = new List<SnapshotInfo>(index) { info };
        var indexTemp = IndexPath + ".tmp";
        WriteFlushed(indexTemp, JsonSerializer.Serialize(new IndexDocument(newIndex), Json));
        FaultInjector?.Invoke(StageAfterIndexTempFlushed);

        File.Move(indexTemp, IndexPath, overwrite: true); // commit point
        return info;
    }

    public IReadOnlyList<SnapshotInfo> List() => LoadIndex();

    public SnapshotData Read(string id, int maxSupportedSchemaVersion)
    {
        var info = LoadIndex().FirstOrDefault(i => i.Id == id) ?? throw new SnapshotNotFoundException(id);
        return ReadSnapshot(info, maxSupportedSchemaVersion);
    }

    public SnapshotData? ReadLatest(int maxSupportedSchemaVersion)
    {
        var index = LoadIndex();
        return index.Count == 0 ? null : ReadSnapshot(index[^1], maxSupportedSchemaVersion);
    }

    private SnapshotData ReadSnapshot(SnapshotInfo info, int maxSupportedSchemaVersion)
    {
        if (info.SchemaVersion > maxSupportedSchemaVersion)
        {
            throw new SnapshotSchemaVersionException(info.Id, info.SchemaVersion, maxSupportedSchemaVersion);
        }

        var path = SnapshotPath(info.Id);
        if (!File.Exists(path))
        {
            throw new SnapshotCorruptException(info.Id, "snapshot file is missing");
        }

        Envelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<Envelope>(File.ReadAllText(path, Utf8), Json);
        }
        catch (JsonException)
        {
            throw new SnapshotCorruptException(info.Id, "snapshot file is not valid JSON");
        }

        if (envelope is null || envelope.Id != info.Id || envelope.Payload is null
            || !string.Equals(SqliteSnapshotStore.Sha256Hex(envelope.Payload), envelope.Sha256, StringComparison.Ordinal))
        {
            throw new SnapshotCorruptException(info.Id, "checksum mismatch");
        }

        return new SnapshotData(info, envelope.Payload);
    }

    private List<SnapshotInfo> LoadIndex()
    {
        if (!File.Exists(IndexPath))
        {
            return [];
        }

        var document = JsonSerializer.Deserialize<IndexDocument>(File.ReadAllText(IndexPath, Utf8), Json)
            ?? throw new InvalidDataException("Snapshot index is empty.");
        return [.. document.Entries];
    }

    private static void WriteFlushed(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(Utf8.GetBytes(text));
        stream.Flush(flushToDisk: true); // fsync / FlushFileBuffers
    }

    private sealed record Envelope(
        string Id, long Sequence, int SchemaVersion, DateTimeOffset CreatedUtc, string Sha256, string Payload);

    private sealed record IndexDocument(IReadOnlyList<SnapshotInfo> Entries);
}
