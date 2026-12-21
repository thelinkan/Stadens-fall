# OD-04 and OD-05 direction: save storage and initial content representation

Task 1.6 [M00-W03]. Status: **direction recorded, follows the technical architecture proposals (TA §2.2, §10.1). No deviation, so no extra Owner approval is required. The Owner may review.**

- **OD-04 (save storage):** direction is SQLite behind the save repository interface. Final decision is made at M03 (M03-W01 for the repository contract and M03-W05 for the recovery and media testing). Nothing here is the production `ISaveRepository`.
- **OD-05 (content representation):** direction is UTF-8 JSON plus schema, a directory in development. Final confirmation is task 2.1 (M01-W02).

## Experiment

A spike, deliberately separate from production code:

| Item | Location |
| --- | --- |
| Spike contract `ISnapshotStore` (write, list, read, read latest, snapshot id, schema version, exception types) | `src/StadensFall.Application/Spikes/Snapshots/ISnapshotStore.cs` |
| SQLite implementation (`Microsoft.Data.Sqlite`) | `src/StadensFall.Persistence/Spikes/SqliteSnapshotStore.cs` |
| Alternative: immutable snapshot files plus index | `src/StadensFall.Persistence/Spikes/FileSnapshotStore.cs` |
| Contract tests, run against both implementations | `tests/StadensFall.Persistence.Tests/` |

`StadensFall.Persistence` is the only project that references SQLite. `StadensFall.Core` and `StadensFall.Application` do not (existing architecture test plus `PersistenceArchitectureTests`).

**SQLite store.** One table `snapshots` (sequence, id, schema_version, created_utc, payload, sha256). Each write is one transaction. Default rollback journal, `synchronous=FULL`, pooling off.

**File store.** `snapshot-<id>.json` envelope (id, sequence, schema version, time, SHA-256, payload) written to a `.tmp` file, flushed with `FileStream.Flush(true)`, then renamed. `index.json` is rewritten through a flushed temp file and an atomic `File.Move(overwrite)`. The index replacement is the commit point. A snapshot file that the index does not list is invisible. Failure handling has no cleanup code on purpose, so leftovers resemble a real crash.

**Payload.** A small toy state (`ToyState`: career id, day, notes) serialised with `System.Text.Json`. This is not the save schema. It exercises UTF-8 JSON text including Swedish letters, quotes and escapes, and checks that the payload text round-trips byte-for-byte.

**Failure injection.** Each store has a `FaultInjector` hook called at named stages. Throwing there models an interruption:

- SQLite: after the insert, before commit.
- File store: after the snapshot temp file is flushed, after the snapshot rename but before the index is updated, after the index temp file is flushed but before its rename.

After each simulated failure a fresh store instance is opened (a restart) and the test asserts that the earlier snapshot is still listed and readable and nothing partial is visible, including when the failure is on the very first write.

## Results

Command: `dotnet build` then `dotnet test` from the repository root, on Windows with SDK 10.0.405.

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 29 passed, 0 failed, 0 skipped (7 existing tests and 22 new). The new tests are 10 contract tests per implementation (20) and 2 architecture tests. Whole test run about 5 s. Indicative only, one machine.

Contract tests, each passing on both implementations: empty store, write and restore round trip, survives a new store instance, multiple snapshots with restore of an older one, failure at every mid-write stage keeps the previous snapshot (and none is partial), failure on first write leaves an empty store, schema version stored and checked (a newer version is refused, not read), unknown id reported, damaged payload reported as corrupt while other snapshots stay readable, and a CsCheck property (25 random toy states round-trip exactly).

Measured size: the native SQLite library `e_sqlite3.dll` for win-x64 from the `SQLitePCLRaw.lib.e_sqlite3` 2.1.14 package is 2,008,576 bytes (about 2.0 MB). The managed wrapper assemblies were not measured. No throughput or latency benchmark was run, so none is claimed.

Not tested: real process kill or power loss (only simulated exceptions), concurrent writers, directory fsync after rename (not exposed by .NET on Windows), Linux and macOS behaviour, large media, large snapshots.

Licences (read from the restored package metadata, `.nuspec`): `Microsoft.Data.Sqlite` 10.0.16 is MIT. The bundled native build package `SQLitePCLRaw.lib.e_sqlite3` 2.1.14 is Apache-2.0. The SQLite engine itself is public domain (SQLite project statement; not part of the package metadata, not re-verified here). None of these restricts commercial distribution.

## Comparison

| Aspect | SQLite | Snapshot files plus index |
| --- | --- | --- |
| Transactional write | Provided by the engine (journal, atomic commit, durable with FULL sync) | Hand-built protocol (temp, flush, rename, index swap). Correct in the tests, but the correctness argument is ours to maintain |
| Interrupted write | Rolled back by the engine on next open | Leftover `.tmp` and unindexed files stay. They are invisible but need garbage collection |
| Multi-resource atomicity (snapshot rows plus many records) | One transaction covers all rows | One file per snapshot is atomic. Anything outside it (media) needs the same ordering protocol as with SQLite |
| Integrity | Engine checks structure, our checksum checks payload | Our checksum only. Index and files can disagree, and the tests cover a damaged payload but not a damaged index |
| Querying and growth | SQL for archive, history and statement lookups. Fits the append-only histories in design §12 | Whole-snapshot read. Querying needs loading into memory or an extra index |
| Snapshot cost | Rows per snapshot (cost depends on schema design, not measured) | Full copy per snapshot (simple, grows with every save) |
| Tooling | Standard DB browsers and CLI for inspection | Any text editor, trivially diffable |
| Dependency and size | Native library about 2.0 MB per platform, extra deployment concern with Godot export (not tested here) | None |
| Migration | Schema migration plus a recoverable original (design §12) | Each snapshot is immutable, so the original is naturally preserved |
| Licensing | MIT wrapper, Apache-2.0 native package, public-domain engine | None |

## Recommendation

Keep the TA proposals:

1. **OD-04: SQLite behind the save repository interface.** Both approaches pass the same contract, so correctness at this level does not decide it. SQLite is preferred because it supplies the transactional and recovery mechanism instead of us maintaining one, covers multi-record atomic writes, and supports the queryable, growing historical data in design §12. The file approach stays a documented fallback. It is the simpler choice if the native library proves a problem in the Godot export (not tested; to be checked in task 1.4 follow-up or M03) or if saves stay small and write-whole.
2. **OD-05: UTF-8 JSON plus schema for content**, as in TA. The spike shows `System.Text.Json` round-trips Swedish text and escapes exactly. Real schema, canonical form and bounded parsing are M01-W02 work. Final confirmation is task 2.1.

This follows the proposals, so it is recorded as the direction without a deviation. It is not a final decision. OD-04 is finalised at M03 (M03-W01 and M03-W05) after testing with the real save contents and media. OD-05 is finally confirmed at task 2.1.

## Follow-ups for later tasks

- M03: design the real `ISaveRepository`, save DTOs, media handling and slot classes. Replace or delete the spike code (`Spikes/` folders and `ISnapshotStore`). Add real-crash tests, concurrent-access policy and Godot-export checks.
- Package versions were chosen for net10.0 and may change at task 1.7 or if task 1.4 retargets.
