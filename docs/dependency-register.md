# Stadens fall — Dependency Register

**Status:** Created at task 2.1 (M01-W02), 2026-12-22. Lists the third-party packages that the repository uses today, NodaTime (approved on 2026-12-22, referenced since task 2.4) and the schema-validation library, which is under evaluation (Owner decision, 2026-12-22).
**Purpose:** one place for version, licence, source and the task that adds or changes a dependency, so that licence and pinning questions are visible before code depends on them.

## Rules

- A package is added only with Owner approval, by the task named here, to `Directory.Packages.props` (central versions) and to the lock files (`packages.lock.json`). Floating version ranges are not used.
- Licences are taken from the package metadata (`.nuspec` licence expression or licence file) on 2026-12-22. They are not legal advice. The Owner decides on any licence that is not a plain permissive expression.
- Transitive packages are pinned by the lock files and are listed here only when they matter for licence or behaviour.
- Nothing in this register was added to a project, `Directory.Packages.props` or a lock file by task 2.1. Task 2.4 added NodaTime 3.3.7 (sections 2.1 and 2.3).

## 1. In use

| Package | Version | Licence | Source | Used by | Added by |
| --- | --- | --- | --- | --- | --- |
| xunit.v3 | 4.0.4 (`Directory.Packages.props`) | Apache-2.0 | https://www.nuget.org/packages/xunit.v3/4.0.4 | Test projects | M00 initial pins (Directory.Packages.props) |
| CsCheck | 5.0.2 (`Directory.Packages.props`) | Apache-2.0 | https://www.nuget.org/packages/CsCheck/5.0.2 | Property tests | M00 initial pins (Directory.Packages.props) |
| Microsoft.Data.Sqlite | 10.0.16 (`Directory.Packages.props`), with Microsoft.Data.Sqlite.Core 10.0.16 | MIT | https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.16 | `StadensFall.Persistence` only (OD-04 spike) | Task 1.6 (M00) |
| SQLitePCLRaw.bundle_e_sqlite3, .core, .lib.e_sqlite3, .provider.e_sqlite3 | 2.1.14 (resolved transitively, see `src/StadensFall.Persistence/packages.lock.json`) | Apache-2.0 | https://www.nuget.org/packages/SQLitePCLRaw.bundle_e_sqlite3/2.1.14 | Native SQLite for `StadensFall.Persistence` | Task 1.6 (M00), transitive |
| Godot.NET.Sdk (project SDK) and GodotSharp | 4.8.0 (`src/StadensFall.Godot/StadensFall.Godot.csproj`, `Godot.NET.Sdk/4.8.0`) | MIT (both packages) | https://www.nuget.org/packages/Godot.NET.Sdk/4.8.0 | `StadensFall.Godot` only | Task 1.4 (M00, OD-03) |
| NodaTime | 3.3.7 (`Directory.Packages.props`) | Apache-2.0 | https://www.nuget.org/packages/NodaTime/3.3.7 | `StadensFall.Time` only (civil-time adapter). Reaches test projects transitively. Core and Application never reference it (architecture tests). | Task 2.4 (M01, OD-15 Q1) |
| Corvus.Text.Json.Validator | 5.8.18 (`Directory.Packages.props`), with Corvus.Text.Json 5.8.18, Corvus.Regex.Ecma262 1.0.15 and NodaTime 3.3.1 (transitive) | Apache-2.0 (all) | https://www.nuget.org/packages/Corvus.Text.Json.Validator/5.8.18 | `StadensFall.Content` only (behind `ISchemaValidator`). Core and Application never reference it (architecture tests). | Task 2.8 (M01, OD-05 Q7). Evaluation in section 2.2. |
| Godot editor, .NET (mono) edition | 4.8 stable (`4.8.stable.mono.official.6b1d9928d`) | MIT | https://godotengine.org | Development and export (not a NuGet reference, see `docs/development-setup.md`) | Task 1.4 (M00, OD-03) |

## 2. Approved or under evaluation (2.1 and 2.3 were added by task 2.4, 2.2 is not yet added)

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
| Added by | **Task 2.4**, done: pinned in `Directory.Packages.props`, referenced only by `src/StadensFall.Time` (civil-time port in Core, adapter in the infrastructure project). Lock files regenerated (`src/StadensFall.Time`, `tests/StadensFall.Time.Tests`). Not referenced by Core, Application or Content. |
| Verification | Windows probe done at task 2.1 (offsets, gap, overlap, range edges, recorded in `docs/decisions/OD-15-temporal-policy.md`). Task 2.4: 77 tests in `tests/StadensFall.Time.Tests` pass on Windows. **Linux not verified until CI runs after an Owner-authorised push.** Task 2.4 acceptance criterion: the same golden-table tests for Europe/Stockholm run locally on Windows and in CI on ubuntu-24.04 with identical results, plus a test that asserts the TZDB version string. |
| Known defect (Owner decision, 2026-12-22) | Europe/Stockholm is a link to Europe/Berlin in the **NodaTime-embedded** TZDB, so 1900 to 1979 follows Germany's history there. **Resolved at task 2.4 by section 2.3** (the game does not use the embedded zone data, only the pinned file of 2.3). The embedded data is still what `DateTimeZoneProviders.Tzdb` returns and is forbidden in the adapter. |
| Historical Swedish data (Owner decision, 2026-12-22) | NodaTime stays. Task 2.4 investigates first a pinned, reproducible TZDB-based solution using the IANA `backzone` data (option to evaluate, not asserted to work: a NodaTime-compatible data file built from a pinned IANA release including `backzone`, loaded through the NodaTime TZDB source API). Fallback: an Owner-reviewed, source-verified Swedish correction behind the civil-time port. The IANA release (data version) used is pinned and recorded here alongside the NodaTime version, and the temporal-policy identity changes if the data source changes. A data file or tool added by task 2.4 is entered in this register before it is added. |

### 2.2 Schema validation library: Corvus.Text.Json.Validator 5.8.18 selected (task 2.8)

**Owner decision, 2026-12-22.** Option C is the preferred direction. The library evaluation is a prerequisite of task 2.8 and is recorded in this section **before** any package is added to a project, `Directory.Packages.props` or a lock file. Nothing is added by this amendment.

**Evaluation checks (all candidates):** functionality against the portable subset of contracts section 6; diagnostics (instance location, keyword); .NET 10 compatibility; offline schema resolution (embedded schemas, no network fetch of `$ref` or `$schema`); security (bounded evaluation, regular-expression timeouts and ReDoS, no remote references); licences of direct and transitive dependencies. The selected library is used behind the schema-validation abstraction. Semantic validation stays separate (OD-05 Q7).

| Candidate | Role | Version | Licence | Dependencies | Status |
| --- | --- | --- | --- | --- | --- |
| **C: Corvus.Text.Json.Validator** | Preferred (Owner decision, 2026-12-22) | **5.8.18** (verified 2026-12-27) | Apache-2.0 (verified in the `.nuspec`) | Corvus.Text.Json 5.8.18, Corvus.Regex.Ecma262 1.0.15, NodaTime 3.3.1 (all Apache-2.0) | **Selected** at task 2.8: 5.8.18, Apache-2.0, evaluation record below. |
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

#### Evaluation record (task 2.8, 2026-12-27): candidate C passes, selected

Evaluated before any repository change, in a throw-away probe project under `%TEMP%` (net10.0, Windows, deleted afterwards). Package metadata read from nuget.org (`.nuspec` and catalogue entry).

| Item | Finding |
| --- | --- |
| Selected | **Corvus.Text.Json.Validator 5.8.18** (latest stable on nuget.org, published 2026-12-26; the 5.8 line has 18 patch releases, so the release cadence is high and the exact pin matters). Repository tag 5.8.18, commit `c08733b2e07c8ef931f6757afdfd86ad154752e0`, https://github.com/corvus-dotnet/Corvus.JsonSchema |
| Licence | **Apache-2.0** (licence expression in the `.nuspec`, same for all three packages below). `requireLicenseAcceptance` is `true` in the metadata; NuGet restore does not prompt for it, it is recorded here for Owner awareness. |
| Direct dependency (net10.0 group) | `Corvus.Text.Json` 5.8.18 (Apache-2.0, 2.6 MB package, `lib/net10.0`). Declared with `exclude="Build,Analyzers"`. |
| Transitive (net10.0 group, exactly three packages in `project.assets.json`) | `Corvus.Regex.Ecma262` 1.0.15 (Apache-2.0, 1.1 MB, ECMA-262 regular expressions, linear time without back-references), `NodaTime` 3.3.1 (Apache-2.0, already approved in section 2.1 at 3.3.7). No other packages on net10.0 (the `netstandard` groups add Microsoft BCL packages that this project does not resolve). Third-party notices of `Corvus.Text.Json` list Unicode data tables under the Unicode License V3 (permissive, data only). |
| Build-time code generation | **None reaches this repository.** `Corvus.Text.Json` and `Corvus.Regex.Ecma262` ship analyzer/source-generator assemblies in `analyzers/`, but the dependency declarations exclude `Analyzers` and `Build`, and the probe's `project.assets.json` shows no analyzer asset for any package. `Corvus.Text.Json` ships a `buildTransitive` target that only adds an AOT profile when `PublishAot=true` (it is not used here). The probe built with 0 warnings and no generated files. The runtime evaluator compiles schemas in memory, with no Roslyn. |
| Runtime code generation | The library can emit IL at run time after 1,000 validations (`AfterWarmUp`, the default). The project sets `JsonSchemaCodeGeneration.Disabled`, so every validation is interpreted and no dynamic code is emitted (deterministic, trimming-friendly). Tests assert the option. |
| net10.0 | Native `lib/net10.0` asset in all three packages. Pure managed code, no native binaries. |
| Windows / Linux | Windows verified by probe and tests. Linux **not verified locally** (no SDK installed there). The packages contain only managed assemblies, so results are expected to be identical. The same tests run in CI on ubuntu-24.04 after an Owner-authorised push. |
| Dialects | Draft 4, 6, 7, 2019-09 and 2020-12 (per its documentation). The project pins `defaultDialect` to 2020-12 and requires every embedded schema to declare `$schema` 2020-12 (lint test). |
| Offline resolution | `JsonSchema.Options(allowFileSystemAndHttpResolution: false, additionalDocumentResolver: ...)` serves schema documents from memory. Probed: a `$ref` to `urn:stadensfall:content:v1:defs#/$defs/identifier` resolved through the resolver, and a `$ref` to `https://example.invalid/x.json` failed at compile time with `JsonSchemaCompilationException` (no network access, no fetch). Standard metaschemas are embedded in the library. An unknown `$schema` URI compiled without a network fetch (the project's lint test rejects any `$schema` other than 2020-12). |
| Security | Regular expressions use `Corvus.Regex.Ecma262` with a per-match timeout (default 1 s, set explicitly to 1 s). Probed `^(a|aa)+\1$`: `RegexMatchTimeoutException`, which the wrapper turns into a diagnostic and never into "valid". Invalid or oversized patterns are refused when the schema is compiled. Invalid JSON input throws `JsonReaderException`, which the wrapper maps. The project's own bounded reader runs first (size, depth 32, strings), so the library only sees checked documents. The compiled-schema cache is process-global and keyed by canonical URI, so the wrapper passes `refreshCache: true` on every load and tests use distinct URIs. |
| Diagnostics | `JsonSchemaResultsCollector` (level `Detailed`) gives, per failure, the document location (RFC 6901 pointer), the schema location and a message. The failing keyword is the last segment of the schema location (`/properties/rooms/uniqueItems` gives `uniqueItems`). The collector also reports parent entries ("The value was expected to match the subschema.") and an empty-message `additionalProperties`/`items` entry, so the wrapper keeps only entries whose last schema segment is a portable-subset keyword and removes duplicates. Quirk: for `required` the document location is the pointer of the **absent property** (`/rooms`), not of the object. The wrapper reports it as given and the message names the property. Result order is stable across runs (probed three times) and the wrapper sorts by (pointer, keyword) anyway. |
| Behaviour confirmed by probe | `type`, `properties`, `required`, `additionalProperties: false`, `enum`, `const`, `pattern` (through `$ref` into `$defs`), `minimum`, `maximum`, `minLength`, `maxLength`, `items`, `prefixItems` (with `items: false`), `minItems`, `maxItems`, `uniqueItems`, `oneOf` and `$ref`/`$defs` evaluate as expected. Unknown `x-sf-*` keywords are tolerated. `type: integer` accepts `1.0` (as with JsonSchema.Net), so the project's reader enforces number tokens (contracts 5.1). The task 2.8 test suite repeats these cases against the wrapper. |
| Result | **Selected: option C.** Fallback B (JsonSchema.Net 8.0.5 with JsonPointer.Net 6.0.1 and Json.More.Net 2.2.0) was not needed and is not evaluated. The maintenance-fee chain (9.x) is not used. |
| Points for the Owner | (1) `Corvus.Text.Json` brings NodaTime **3.3.1** transitively into `StadensFall.Content`, while `Directory.Packages.props` pins 3.3.7 for `StadensFall.Time`. NuGet resolves the highest version in a project that sees both (so projects that reference both get 3.3.7), but `StadensFall.Content` alone resolves 3.3.1 (embedded TZDB differs, which does not matter because the game never uses the embedded zone data). No project code in `StadensFall.Content` uses NodaTime. Central transitive pinning is not enabled (a global build setting). (2) Release cadence: the exact version is pinned in `Directory.Packages.props` and the lock files, and an upgrade needs a register entry. |

### 2.3 Pinned time-zone data file (task 2.4, OD-15 Q1/Q2; added before wiring)

Resolves the Europe/Stockholm = Europe/Berlin defect with IANA's own `backzone` data (not with hand-written rules). Rebuilt and verified by `tools/build-tzdb.ps1` (section "Time-zone data" of `docs/development-setup.md`). Nothing here is installed system-wide; the compiler is built from source in a temporary directory.

| Item | Value |
| --- | --- |
| IANA release | **2026f** (`tzdata2026f.tar.gz`, 483,310 bytes, published 2026-10-28), https://data.iana.org/time-zones/releases/tzdata2026f.tar.gz |
| Tarball SHA-256 | `01B4A91CEC5167ED48C11E8AB78F2048CEAD78CE94B0CAFCAD0AE8C5A3044D3D` (computed on download, pinned in the script). IANA publishes a GPG signature (`.asc`) that was **not** verified (no gpg on the development machine). Owner decision 2026-12-22: the pinned SHA-256 is sufficient for development. Independent signature verification is a release-readiness item before the first public release (task 13.11). |
| Source and checksums | Source https://data.iana.org/time-zones/releases/tzdata2026f.tar.gz. Full values: tarball `01B4A91CEC5167ED48C11E8AB78F2048CEAD78CE94B0CAFCAD0AE8C5A3044D3D`, `backzone` Stockholm block `7F1456923E37E42042C6FC65E192FBD39AB30B7FAFB1EA2348659E65092300A1`, `windowsZones-49.xml` `B329FB0C7D2E54892D5ED2E880544287D31E721A2C2CE7435436D17CFED4370D`, result `.nzd` `77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266`. Also in `tools/build-tzdb.ps1` and `docs/decisions/OD-15-temporal-policy.md`. Owner approved the Stockholm-only `backzone` use (2026-12-22). |
| Data used from `backzone` | The `Zone Europe/Stockholm` block, lines 1561 to 1566 of `backzone`, verbatim (SHA-256 of the 6 LF-terminated lines `7F1456923E37E42042C6FC65E192FBD39AB30B7FAFB1EA2348659E65092300A1`). The one line `Link Europe/Berlin Europe/Stockholm` in `backward` is removed. This equals what `make PACKRATDATA=backzone PACKRATLIST=zone.tab` selects for this zone. No other zone changes. |
| Compiler | NodaTime.TzdbCompiler built from the NodaTime repository, tag **3.3.7**, commit `cee37f17fcb462d0d17c3374844e253c96e4a7cd` (Apache-2.0, https://github.com/nodatime/nodatime). Not published on NuGet. Its command-line library is vendored in the same repository. Build and run need only the .NET SDK. |
| CLDR input | `data/cldr/windowsZones-49.xml` of that commit (SHA-256 `B329FB0C7D2E54892D5ED2E880544287D31E721A2C2CE7435436D17CFED4370D`). Needed by the compiler only; the Windows mapping is never used by the game. Its revision tag is unexpanded, so `VersionId` reads `TZDB: 2026f (mapping: $Revision$)`. |
| Result | `src/StadensFall.Time/Data/tzdb-2026f-stockholm-backzone.nzd`, 133,014 bytes (not a large asset), embedded resource of `StadensFall.Time`. SHA-256 `77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266`. Four independent rebuilds on Windows gave the same hash (a Linux rebuild has not been run). The adapter checks this hash at start-up. |
| Licence | IANA tz database: public domain. NodaTime and its compiler: Apache-2.0. |
| Verification | `tools/build-tzdb.ps1` (no switch) rebuilds from the pinned inputs and compares with the committed file. Behaviour tests in `tests/StadensFall.Time.Tests` (Swedish history 1900 to 1980, cited to the `backzone` lines). |

## 3. Changing this register

A new or upgraded dependency needs an entry here (version, licence from package metadata, source, task, verification) before the `Directory.Packages.props` and lock file change is made, and the Owner approves any licence that is not Apache-2.0, MIT or BSD.
