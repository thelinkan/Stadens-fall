# Stadens fall — Dependency Register

**Status:** Created at task 2.1 (M01-W02), 2026-12-22. Lists the third-party packages that the repository uses today, NodaTime (approved on 2026-12-22, not yet referenced) and the schema-validation library, which is under evaluation (Owner decision, 2026-12-22).
**Purpose:** one place for version, licence, source and the task that adds or changes a dependency, so that licence and pinning questions are visible before code depends on them.

## Rules

- A package is added only with Owner approval, by the task named here, to `Directory.Packages.props` (central versions) and to the lock files (`packages.lock.json`). Floating version ranges are not used.
- Licences are taken from the package metadata (`.nuspec` licence expression or licence file) on 2026-12-22. They are not legal advice. The Owner decides on any licence that is not a plain permissive expression.
- Transitive packages are pinned by the lock files and are listed here only when they matter for licence or behaviour.
- Nothing in this register was added to a project, `Directory.Packages.props` or a lock file by task 2.1.

## 1. In use

| Package | Version | Licence | Source | Used by | Added by |
| --- | --- | --- | --- | --- | --- |
| xunit.v3 | 4.0.4 (`Directory.Packages.props`) | Apache-2.0 | https://www.nuget.org/packages/xunit.v3/4.0.4 | Test projects | M00 initial pins (Directory.Packages.props) |
| CsCheck | 5.0.2 (`Directory.Packages.props`) | Apache-2.0 | https://www.nuget.org/packages/CsCheck/5.0.2 | Property tests | M00 initial pins (Directory.Packages.props) |
| Microsoft.Data.Sqlite | 10.0.16 (`Directory.Packages.props`), with Microsoft.Data.Sqlite.Core 10.0.16 | MIT | https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.16 | `StadensFall.Persistence` only (OD-04 spike) | Task 1.6 (M00) |
| SQLitePCLRaw.bundle_e_sqlite3, .core, .lib.e_sqlite3, .provider.e_sqlite3 | 2.1.14 (resolved transitively, see `src/StadensFall.Persistence/packages.lock.json`) | Apache-2.0 | https://www.nuget.org/packages/SQLitePCLRaw.bundle_e_sqlite3/2.1.14 | Native SQLite for `StadensFall.Persistence` | Task 1.6 (M00), transitive |
| Godot.NET.Sdk (project SDK) and GodotSharp | 4.8.0 (`src/StadensFall.Godot/StadensFall.Godot.csproj`, `Godot.NET.Sdk/4.8.0`) | MIT (both packages) | https://www.nuget.org/packages/Godot.NET.Sdk/4.8.0 | `StadensFall.Godot` only | Task 1.4 (M00, OD-03) |
| Godot editor, .NET (mono) edition | 4.8 stable (`4.8.stable.mono.official.6b1d9928d`) | MIT | https://godotengine.org | Development and export (not a NuGet reference, see `docs/development-setup.md`) | Task 1.4 (M00, OD-03) |

## 2. Approved or under evaluation, not yet added

### 2.1 NodaTime (OD-15 Q1)

| Item | Value |
| --- | --- |
| Package | NodaTime |
| Version to pin | **3.3.7** (latest stable on nuget.org, confirmed 2026-12-22) |
| Licence | Apache-2.0 (licence expression in the `.nuspec`, verified) |
| Source | https://www.nuget.org/packages/NodaTime/3.3.7, https://github.com/nodatime/nodatime |
| Target frameworks | net8.0, netstandard2.0 (runs on net10.0, verified by probe) |
| Dependencies | none on net8.0, `System.Runtime.CompilerServices.Unsafe` 6.1.2 on netstandard2.0 |
| Embedded TZDB | **2026f** (`TzdbDateTimeZoneSource.Default.TzdbVersion` = `2026f`, `VersionId` = `TZDB: 2026f (mapping: 49)`). The package version fixes the TZDB version. |
| Added by | **Task 2.4** (civil-time port in Core, adapter in the infrastructure project `StadensFall.Time`, proposed). Not referenced by Core, Application or Content. |
| Verification | Windows probe done at task 2.1 (offsets, gap, overlap, range edges, recorded in `docs/decisions/OD-15-temporal-policy.md`). **Linux not verified.** Task 2.4 acceptance criterion: the same golden-table tests for Europe/Stockholm run locally on Windows and in CI on ubuntu-24.04 with identical results, plus a test that asserts the TZDB version string. |
| Known defect (Owner decision, 2026-12-22) | Europe/Stockholm is a link to Europe/Berlin in the embedded TZDB, so 1900 to 1979 follows Germany's history. This is a defect to be resolved at task 2.4, not an accepted limitation (OD-15, contracts 7.3.2). No content may rely on pre-1980 Stockholm offsets until it is resolved. |
| Historical Swedish data (Owner decision, 2026-12-22) | NodaTime stays. Task 2.4 investigates first a pinned, reproducible TZDB-based solution using the IANA `backzone` data (option to evaluate, not asserted to work: a NodaTime-compatible data file built from a pinned IANA release including `backzone`, loaded through the NodaTime TZDB source API). Fallback: an Owner-reviewed, source-verified Swedish correction behind the civil-time port. The IANA release (data version) used is pinned and recorded here alongside the NodaTime version, and the temporal-policy identity changes if the data source changes. A data file or tool added by task 2.4 is entered in this register before it is added. |

### 2.2 Schema validation library: under evaluation (task 2.8)

**Owner decision, 2026-12-22.** Option C is the preferred direction. The library evaluation is a prerequisite of task 2.8 and is recorded in this section **before** any package is added to a project, `Directory.Packages.props` or a lock file. Nothing is added by this amendment.

**Evaluation checks (all candidates):** functionality against the portable subset of contracts section 6; diagnostics (instance location, keyword); .NET 10 compatibility; offline schema resolution (embedded schemas, no network fetch of `$ref` or `$schema`); security (bounded evaluation, regular-expression timeouts and ReDoS, no remote references); licences of direct and transitive dependencies. The selected library is used behind the schema-validation abstraction. Semantic validation stays separate (OD-05 Q7).

| Candidate | Role | Version | Licence | Dependencies | Status |
| --- | --- | --- | --- | --- | --- |
| **C: Corvus.Text.Json.Validator** | Preferred (Owner decision, 2026-12-22) | **Unverified.** To be determined at task 2.8 (no version is recorded here) | Apache-2.0 per the Owner's information, **unverified** until checked in the package metadata at task 2.8 | **Unverified**, direct and transitive to be listed at task 2.8 | Under evaluation. Appears to support Draft 2020-12 runtime validation. Not probed. |
| **B: JsonSchema.Net 8.0.5** | Fallback if C does not satisfy the checks | 8.0.5, with JsonPointer.Net 6.0.1, Json.More.Net 2.2.0 and Humanizer.Core (version to be pinned at 2.8; 3.0.1 is the net9.0/net10.0 dependency group of JsonPointer.Net 6.0.1) | MIT per the package metadata recorded at task 2.1 (to be re-verified when pinned) | Transitive dependencies to be listed at task 2.8 | Fallback. Behaviour not yet probed. Targets net8.0, net9.0, net10.0, netstandard2.0 per task 2.1 metadata. |

**Not approved.** The maintenance-fee-licensed releases JsonSchema.Net 9.x, JsonPointer.Net 7.x and Json.More.Net 3.x are **not approved** (Owner decision, 2026-12-22) and need a separate Owner decision before any use. Finding at task 2.1: the 9.x NuGet binaries carry the Open Source Maintenance Fee Agreement (`OSMFEULA.txt`) instead of an MIT expression. The agreement applies a fee only to users with revenue-generating activity and annual gross revenue of at least US$10,000, says it is not a licence fee, and leaves the MIT source and self-compiled binaries free.

**Historical evidence (task 2.1, not a candidate).** The probe below ran on JsonSchema.Net 9.7.3 and documents the behaviour that the selected library must also show. It does not select that version.

| Item | Value |
| --- | --- |
| Source | https://www.nuget.org/packages/JsonSchema.Net/, https://github.com/json-everything/json-everything |
| Versions probed at task 2.1 | JsonSchema.Net 9.7.3 (OSMFEULA.txt, net8.0, net9.0, net10.0, net11.0, netstandard2.0), JsonPointer.Net 7.1.1 (OSMFEULA.txt), Json.More.Net 3.1.1 (OSMFEULA.txt), Humanizer.Core 3.0.10 (MIT). All in the "Not approved" chain except Humanizer.Core. |
| Probe | Windows, net10.0: draft 2020-12 `additionalProperties: false`, `required`, `enum`, `pattern`, `$ref` into `$defs`, `uniqueItems`, `prefixItems`, `oneOf`, `maximum`; unknown keywords `x-sf-ref` and `x-sf-array` tolerated; failing instances report instance location (JSON Pointer), evaluation path and keyword (details in `docs/decisions/OD-05-content-format.md`). |
| Notes | The probe showed `type: integer` accepting `1.0`, so the project's reader enforces number tokens (contracts 5.1). Version 9.x evaluates `JsonElement` (not `JsonNode`) instances. |

**Added by:** task 2.8, after the evaluation above, behind a small interface in the content project. Not referenced by Core or Application. Acceptance criterion: automated tests verify the portable subset of contracts section 6 against the selected, pinned version, and semantic validation stays separate.

## 3. Changing this register

A new or upgraded dependency needs an entry here (version, licence from package metadata, source, task, verification) before the `Directory.Packages.props` and lock file change is made, and the Owner approves any licence that is not Apache-2.0, MIT or BSD.
