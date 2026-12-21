using Microsoft.Data.Sqlite;
using StadensFall.Application.Spikes.Snapshots;
using StadensFall.Persistence.Spikes;

namespace StadensFall.Persistence.Tests;

public sealed class SqliteSnapshotStoreTests : SnapshotStoreContractTests
{
    private string DatabasePath => Path.Combine(Directory, "saves.db");

    protected override ISnapshotStore CreateStore(Action<string>? faultInjector = null)
    {
        System.IO.Directory.CreateDirectory(Directory);
        return new SqliteSnapshotStore(DatabasePath) { FaultInjector = faultInjector };
    }

    protected override IReadOnlyList<string> MidWriteStages => [SqliteSnapshotStore.StageAfterInsert];

    protected override void CorruptStoredPayload(string id)
    {
        using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE snapshots SET payload = '{\"tampered\":true}' WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }
}

public sealed class FileSnapshotStoreTests : SnapshotStoreContractTests
{
    protected override ISnapshotStore CreateStore(Action<string>? faultInjector = null) =>
        new FileSnapshotStore(Directory) { FaultInjector = faultInjector };

    protected override IReadOnlyList<string> MidWriteStages =>
    [
        FileSnapshotStore.StageAfterTempFlushed,
        FileSnapshotStore.StageAfterSnapshotRenamed,
        FileSnapshotStore.StageAfterIndexTempFlushed,
    ];

    protected override void CorruptStoredPayload(string id)
    {
        var path = Path.Combine(Directory, $"snapshot-{id}.json");
        var text = File.ReadAllText(path);
        File.WriteAllText(path, text.Replace("\"Payload\":\"", "\"Payload\":\"x", StringComparison.Ordinal));
    }
}
