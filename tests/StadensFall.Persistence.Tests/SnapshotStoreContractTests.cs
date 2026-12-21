using System.Text.Json;
using CsCheck;
using StadensFall.Application.Spikes.Snapshots;
using Xunit;

namespace StadensFall.Persistence.Tests;

/// <summary>Toy state used as the spike payload. It is not the real save schema.</summary>
public sealed record ToyState(string CareerId, int Day, string[] Notes);

/// <summary>
/// SPIKE (task 1.6): contract tests run against every <see cref="ISnapshotStore"/> implementation
/// (R14.2 to R14.4, R48.1). Derived classes supply the store under test.
/// </summary>
public abstract class SnapshotStoreContractTests : IDisposable
{
    private const int SupportedVersion = 2;

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "stadensfall-spike-" + Guid.NewGuid().ToString("N"));

    protected string Directory => _directory;

    /// <summary>Creates a store over <see cref="Directory"/>. Several instances may be created to simulate a restart.</summary>
    protected abstract ISnapshotStore CreateStore(Action<string>? faultInjector = null);

    /// <summary>Stage names at which a failure must leave earlier snapshots intact and nothing partial visible.</summary>
    protected abstract IReadOnlyList<string> MidWriteStages { get; }

    /// <summary>Damages the stored payload of a committed snapshot without going through the store.</summary>
    protected abstract void CorruptStoredPayload(string id);

    public void Dispose()
    {
        if (System.IO.Directory.Exists(_directory))
        {
            System.IO.Directory.Delete(_directory, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    private static string Serialize(ToyState state) => JsonSerializer.Serialize(state);

    private static ToyState Deserialize(string json) => JsonSerializer.Deserialize<ToyState>(json)!;

    private static void AssertSame(ToyState expected, ToyState actual)
    {
        Assert.Equal(expected.CareerId, actual.CareerId);
        Assert.Equal(expected.Day, actual.Day);
        Assert.Equal(expected.Notes, actual.Notes);
    }

    private static readonly ToyState Sample1 = new("karriär-å", 3, ["Fönstret stod öppet", "Vittne: \"Åsa\""]);
    private static readonly ToyState Sample2 = new("karriär-å", 4, ["Ny anteckning"]);

    [Fact]
    public void Empty_store_lists_nothing_and_has_no_latest()
    {
        var store = CreateStore();
        Assert.Empty(store.List());
        Assert.Null(store.ReadLatest(SupportedVersion));
    }

    [Fact]
    public void Write_then_restore_round_trips_exactly()
    {
        var store = CreateStore();
        var payload = Serialize(Sample1);

        var info = store.Write(1, payload);
        var restored = store.Read(info.Id, SupportedVersion);

        Assert.Equal(payload, restored.PayloadJson);
        AssertSame(Sample1, Deserialize(restored.PayloadJson));
        Assert.Equal(info, restored.Info);
        Assert.Equal(1, info.SchemaVersion);
    }

    [Fact]
    public void Snapshot_survives_a_new_store_instance()
    {
        var info = CreateStore().Write(1, Serialize(Sample1));

        var reopened = CreateStore();

        Assert.Equal([info], reopened.List());
        Assert.Equal(Serialize(Sample1), reopened.ReadLatest(SupportedVersion)!.PayloadJson);
    }

    [Fact]
    public void Multiple_snapshots_can_be_listed_and_an_older_one_restored()
    {
        var store = CreateStore();
        var first = store.Write(1, Serialize(Sample1));
        var second = store.Write(1, Serialize(Sample2));

        Assert.Equal([first.Id, second.Id], store.List().Select(i => i.Id));
        Assert.True(second.Sequence > first.Sequence);
        AssertSame(Sample2, Deserialize(store.ReadLatest(SupportedVersion)!.PayloadJson));
        AssertSame(Sample1, Deserialize(store.Read(first.Id, SupportedVersion).PayloadJson));
    }

    [Fact]
    public void Failure_at_every_mid_write_stage_keeps_the_previous_snapshot_and_shows_nothing_partial()
    {
        var good = CreateStore().Write(1, Serialize(Sample1));

        foreach (var stage in MidWriteStages)
        {
            var failing = CreateStore(s =>
            {
                if (s == stage)
                {
                    throw new IOException("simulated failure at " + stage);
                }
            });

            Assert.Throws<IOException>(() => failing.Write(1, Serialize(Sample2)));

            // A fresh instance models a restart after the failure.
            var after = CreateStore();
            Assert.Equal([good.Id], after.List().Select(i => i.Id));
            var latest = after.ReadLatest(SupportedVersion)!;
            Assert.Equal(good.Id, latest.Info.Id);
            AssertSame(Sample1, Deserialize(latest.PayloadJson));
        }

        // Writing still works after the failures.
        var next = CreateStore().Write(1, Serialize(Sample2));
        Assert.Equal(2, CreateStore().List().Count);
        Assert.Equal(next.Id, CreateStore().ReadLatest(SupportedVersion)!.Info.Id);
    }

    [Fact]
    public void Failure_on_the_very_first_write_leaves_the_store_empty()
    {
        foreach (var stage in MidWriteStages)
        {
            var failing = CreateStore(s =>
            {
                if (s == stage)
                {
                    throw new IOException("simulated failure at " + stage);
                }
            });

            Assert.Throws<IOException>(() => failing.Write(1, Serialize(Sample1)));
            Assert.Empty(CreateStore().List());
            Assert.Null(CreateStore().ReadLatest(SupportedVersion));
        }
    }

    [Fact]
    public void Schema_version_is_stored_and_checked()
    {
        var store = CreateStore();
        var old = store.Write(1, Serialize(Sample1));
        var newer = store.Write(SupportedVersion + 1, Serialize(Sample2));

        Assert.Equal([1, SupportedVersion + 1], store.List().Select(i => i.SchemaVersion));
        Assert.Equal(1, store.Read(old.Id, SupportedVersion).Info.SchemaVersion);
        Assert.Throws<SnapshotSchemaVersionException>(() => store.Read(newer.Id, SupportedVersion));
        Assert.Throws<SnapshotSchemaVersionException>(() => store.ReadLatest(SupportedVersion));
        Assert.Equal(SupportedVersion + 1, store.Read(newer.Id, SupportedVersion + 1).Info.SchemaVersion);
    }

    [Fact]
    public void Unknown_snapshot_id_is_reported()
    {
        var store = CreateStore();
        Assert.Throws<SnapshotNotFoundException>(() => store.Read("missing", SupportedVersion));
    }

    [Fact]
    public void Damaged_payload_is_reported_and_other_snapshots_stay_readable()
    {
        var store = CreateStore();
        var good = store.Write(1, Serialize(Sample1));
        var bad = store.Write(1, Serialize(Sample2));

        CorruptStoredPayload(bad.Id);

        Assert.Throws<SnapshotCorruptException>(() => CreateStore().Read(bad.Id, SupportedVersion));
        AssertSame(Sample1, Deserialize(CreateStore().Read(good.Id, SupportedVersion).PayloadJson));
    }

    [Fact]
    public void Property_any_toy_state_round_trips()
    {
        var text = Gen.Char["abcåäöÅÄÖ 0123\"\\\n\t"].List[0, 12].Select(chars => new string([.. chars]));
        var gen = Gen.Select(text, Gen.Int, text.List[0, 4]);

        // Each iteration uses its own store so iterations stay independent.
        gen.Sample(
            t =>
            {
                var state = new ToyState(t.Item1, t.Item2, [.. t.Item3]);
                var store = CreateStore();
                var payload = Serialize(state);
                var info = store.Write(1, payload);
                var restored = store.Read(info.Id, SupportedVersion);
                Assert.Equal(payload, restored.PayloadJson);
                AssertSame(state, Deserialize(restored.PayloadJson));
            },
            iter: 25,
            threads: 1);
    }
}
