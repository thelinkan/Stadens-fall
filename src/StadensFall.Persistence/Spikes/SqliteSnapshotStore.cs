using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using StadensFall.Application.Spikes.Snapshots;

namespace StadensFall.Persistence.Spikes;

/// <summary>
/// SPIKE (task 1.6): SQLite implementation. One transaction per snapshot write; the rollback journal makes the
/// commit atomic and durable (synchronous=FULL). Not production persistence (M03).
/// </summary>
public sealed class SqliteSnapshotStore : ISnapshotStore
{
    public const string StageAfterInsert = "sqlite:after-insert-before-commit";

    private readonly string _connectionString;

    /// <summary>Test hook: called with a stage name inside the write. Throwing simulates a failure at that point.</summary>
    public Action<string>? FaultInjector { get; set; }

    public SqliteSnapshotStore(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false, // no pooled handles keep the file locked after disposal
        }.ToString();

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS snapshots (
                sequence       INTEGER PRIMARY KEY AUTOINCREMENT,
                id             TEXT    NOT NULL UNIQUE,
                schema_version INTEGER NOT NULL,
                created_utc    TEXT    NOT NULL,
                payload        TEXT    NOT NULL,
                sha256         TEXT    NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    public SnapshotInfo Write(int schemaVersion, string payloadJson)
    {
        var id = Guid.NewGuid().ToString("N");
        var created = DateTimeOffset.UtcNow;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO snapshots (id, schema_version, created_utc, payload, sha256)
            VALUES ($id, $version, $created, $payload, $sha);
            SELECT last_insert_rowid();
            """;
        insert.Parameters.AddWithValue("$id", id);
        insert.Parameters.AddWithValue("$version", schemaVersion);
        insert.Parameters.AddWithValue("$created", created.ToString("O", CultureInfo.InvariantCulture));
        insert.Parameters.AddWithValue("$payload", payloadJson);
        insert.Parameters.AddWithValue("$sha", Sha256Hex(payloadJson));
        var sequence = (long)insert.ExecuteScalar()!;

        FaultInjector?.Invoke(StageAfterInsert);

        transaction.Commit();
        return new SnapshotInfo(id, sequence, schemaVersion, created);
    }

    public IReadOnlyList<SnapshotInfo> List()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, sequence, schema_version, created_utc FROM snapshots ORDER BY sequence";
        using var reader = command.ExecuteReader();
        var result = new List<SnapshotInfo>();
        while (reader.Read())
        {
            result.Add(ReadInfo(reader));
        }

        return result;
    }

    public SnapshotData Read(string id, int maxSupportedSchemaVersion)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, sequence, schema_version, created_utc, payload, sha256
            FROM snapshots WHERE id = $id
            """;
        command.Parameters.AddWithValue("$id", id);
        return ReadOne(command, id, maxSupportedSchemaVersion) ?? throw new SnapshotNotFoundException(id);
    }

    public SnapshotData? ReadLatest(int maxSupportedSchemaVersion)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, sequence, schema_version, created_utc, payload, sha256
            FROM snapshots ORDER BY sequence DESC LIMIT 1
            """;
        return ReadOne(command, "latest", maxSupportedSchemaVersion);
    }

    private static SnapshotData? ReadOne(SqliteCommand command, string label, int maxSupportedSchemaVersion)
    {
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var info = ReadInfo(reader);
        if (info.SchemaVersion > maxSupportedSchemaVersion)
        {
            throw new SnapshotSchemaVersionException(info.Id, info.SchemaVersion, maxSupportedSchemaVersion);
        }

        var payload = reader.GetString(4);
        if (!string.Equals(Sha256Hex(payload), reader.GetString(5), StringComparison.Ordinal))
        {
            throw new SnapshotCorruptException(info.Id, "checksum mismatch (" + label + ")");
        }

        return new SnapshotData(info, payload);
    }

    private static SnapshotInfo ReadInfo(SqliteDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetInt64(1),
            reader.GetInt32(2),
            DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    internal static string Sha256Hex(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
