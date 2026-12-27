# Milestone tracker

This file is the Milestone_Tracker of the master spec. Task definitions, order and prerequisites live in `.kiro/specs/stadens-fall/tasks.md` and are referenced here, not duplicated (R5.3). Status values (R5.2): planned, in progress, blocked, ready for verification, achieved, deferred, not approved. The rules for updating a row are in "How to update" below. The traceability validator (task 1.10) checks this table on every run of `tools/verify.ps1`.

## Milestones

Gate task numbers refer to `tasks.md`. Predecessor gates are those of roadmap section 3 (`docs/development-roadmap.md`). The tracker table in `tasks.md` carries the same predecessors, the task ranges and the Preliminary tasks, and its Status column must equal the Status column here.

| Milestone | Gate task | Predecessors | Status | Evidence |
| --- | --- | --- | --- | --- |
| M00 | 1.11 (M00-GATE) | none | achieved | M00-GATE passed 2026-12-22 on revision 5079585 with Owner approval; record `docs/decisions/M00-GATE-verification.md`; decisions OD-01, OD-02, OD-03, OD-04/OD-05 (direction), OD-06, OD-07 (direction), OD-08 (provisional), C-05; see 'Task 1.11' below |
| M01 | 2.34 (M01-GATE) | M00 | in progress | task 2.1 decisions OD-05, OD-15, OD-21a (C-07) recorded and Owner questions Q1 to Q8 resolved, see 'Task 2.1' below; no gate evidence yet |
| M02 | 3.18 (M02-GATE) | M01 | planned | none yet |
| M03 | 4.24 (M03-GATE) | M01 | planned | none yet |
| M04 | 5.10 (M04-GATE) | M00, M01, M02 | planned | none yet |
| M05 | 6.25 (M05-GATE) | M01, M03 | planned | none yet |
| M06 | 7.17 (M06-GATE) | M02, M03, M04, M05 | planned | none yet |
| M07 | 8.10 (M07-GATE) | M04, M06 | planned | none yet |
| M08 | 9.8 (M08-GATE) | M03, M04, M05, M07 | planned | none yet |
| M09 | 10.9 (M09-GATE) | M06, M07, M08 | planned | none yet |
| M10 | 11.8 (M10-GATE) | M02, M06 | planned | none yet |
| M11 | 12.9 (M11-GATE) | M04, M05, M06 | planned | none yet |
| M12 | 13.13 (M12-GATE) | M09; M10 and M11 by default (per the Owner-approved release profile) | planned | none yet |
| M13 | 14.8 (M13-GATE) | M12, M03 | planned | none yet |
| M14 | 15.14 (M14-GATE) | M09 (features pulled forward when Case 1 needs them) | planned | none yet |
| M15 | 16.10 (M15-GATE) | M13, M14 (default predecessor: M14-GATE, 15.14; may be narrowed to specific verified M14 capabilities only with Owner approval once M15 scope is defined) | planned | none yet |
| M16 | M16-GATE (section "M16" of tasks.md; no task number) | separate Owner approval | not approved | none, not executable |

## How to update

Task 1.10 defines this procedure. The validator (`tools/StadensFall.Traceability`, run by `tools/verify.ps1` and CI) reports a violation of any rule below with the task numbers involved. Nothing here authorises a commit, push or tag.

### When a gate task is verified

1. Tick the gate task and the milestone's tasks in `tasks.md` (`- [x]`). Detailed task status lives only in those checkboxes.
2. In this table set the milestone's Status to `achieved` and fill the Evidence cell with links (or relative paths) to the evidence: test or CI runs, decision records in `docs/decisions/`, measurement records, Owner approvals. List decision IDs (OD-xx, C-xx) that the gate recorded or confirmed and the known limitations. Put longer text in a section below ("Verification evidence") and link it from the cell.
3. Set the same Status in the tracker table of `tasks.md` (section "Milestone tracker (R5)"). The two tables must agree. The validator also requires Status `achieved` exactly when the gate task is ticked.
4. Update the cross-cutting items the gate requires (roadmap section 22.3): setup documentation, provenance register, decision review, and the expansion plan when a new story was approved.
5. Run `./tools/verify.ps1`. Do not change predecessors, task ranges or gate numbers here. They are part of the plan and change only through an approved change to `tasks.md` and the roadmap.

### Other status changes

- `in progress`: set when the first task of the milestone is started. Not required by the validator, but keep it current.
- `ready for verification`: all work-package tasks are ticked and the gate task is being executed. The gate checkbox stays unticked.
- `blocked`: a prerequisite, decision or Owner input is missing. Name the blocking task or decision ID in the Evidence cell. Do not edit task order to work around the block.
- `deferred`: the Owner deferred the milestone's capability (for example M10 or M11 through the release profile, OD-17). Record the Owner decision and keep the milestone and its gate as Deferred_Scope. Only the dependency on that capability is removed from the M12 tasks 13.3 and 13.13, as task 8.7 specifies.
- `not approved`: only M16. Do not change it without a separate explicit Owner approval of a specific extension.

### When task 8.7 pulls M14 tasks forward (R3.9)

Task 8.7 selects the M14 capabilities that the approved Case 1 story needs. For the selected closure (the implementation task, every M14 task in its `after` list, the Decision tasks that gate it, and every property-based, re-run and integration task that verifies it; task 15.13 is never pulled forward):

1. In the Task Prerequisites JSON of `tasks.md`, list the task numbers in `pulledForward`.
2. In the Task Dependency Graph, move the tasks to waves after the M07 gate (8.10) and before 10.3. Renumber the later waves so that wave IDs stay contiguous from 0 and every task stays strictly after each task in its `after` list.
3. Add the tasks to the `after` lists of 10.3, and add entries for the M09 gate (10.9) and the M12 gate (13.13) that list them (gate tasks otherwise have no entry). Never add 15.14 as a prerequisite of 10.3, 10.9, 13.13 or a pulled-forward task.
4. Tracker rows: keep the predecessors of M14 as they are (the M14 row already notes the pull-forward). Add a line to the Evidence cell of M14 and M09 naming the pulled tasks. Task ranges and gate numbers do not change.
5. Run `./tools/verify.ps1`. The validator then checks that every pulled task is an M14 task, is after 8.10 and before 10.3, appears in the three `after` lists, has its whole M14 closure pulled, and has no dependency path from 15.14.

If M10 or M11 is deferred instead, follow the `deferred` rule above and remove only the matching dependency from 13.3 and 13.13.

## Verification evidence

### Task 1.1 [M00-W01]: repository organisation and steering verification

Status of task 1.1 is set by the orchestrator. Task 1.2 (OD-01 recording) is done, see below.

**Steering rules.** The binding Git workflow and Kiro attribution rules are present:

- `.kiro/steering/product.md`, section "Binding Git workflow and Kiro attribution": no commit without explicit Owner instruction, scoped commits, `Co-authored-by` trailer, push/tag/publication separate.
- `starter-spec.md` §9 "Binding Git workflow and Kiro co-authorship" (no commit without explicit Owner instruction, co-author trailer) and its pointer to the roadmap.
- `docs/development-roadmap.md` §2.5 "Binding Git workflow and Kiro attribution".

Steering and starter-spec originally showed the placeholder `Co-authored-by: Kiro <OWNER_APPROVED_KIRO_EMAIL>`. It has since been replaced (2026-12-21, Owner approval) with the identity used in commit 4f1fd15: `Co-authored-by: Kiro <kiro@example.invalid>`. OD-01 is recorded in task 1.2.

**Design documents listed in starter-spec §2.** All present: `.kiro/steering/product.md`, `docs/game-design.md`, `docs/domain-model.md`, `docs/investigation-design.md`, `docs/ai-design.md`, `docs/world-model.md`, `docs/procedural-generation.md`, `docs/content-format.md`, `docs/asset-pipeline.md`, `docs/technical-architecture.md`, `docs/development-roadmap.md`. One copy of each was found, so no conflicting revisions.

**Required revisions.**

- `docs/development-roadmap.md` contains §2.5 "Binding Git workflow and Kiro attribution".
- `docs/world-model.md` §6.1 "Person provenance, presence and case involvement" keeps narrative recurrence and case involvement as separate dimensions. It states that they are not mutually exclusive or permanent character classes and that case involvement is defined per mystery and context.

**Language policy (starter-spec §3).** Player-facing text is Swedish only and no localisation system is planned. Source code, technical specifications and development documents are English. Recorded in `docs/code-conventions.md`.

**Repository organisation.** Created `src/`, `tests/`, `tools/`, `content/` (each with a purpose README), `.gitignore`, `docs/code-conventions.md`, `docs/development-setup.md`. No projects, solutions or Godot files were created (tasks 1.3 and 1.4). The toolchain is pending verification at task 1.4 (OD-03). The large-binary strategy (OD-06) is undecided and the ignore rules do not pre-decide it.

**Known limitations.** The README is in Swedish by design (player-facing). Setup commands for building and testing do not exist until tasks 1.3 and 1.4.

### Task 1.2 [M00-W01]: Kiro attribution (OD-01) and large-binary strategy (OD-06)

Task 1.2 is **complete**: OD-01 approved by the Owner (option A) and OD-06 approved. The `OWNER_APPROVED_KIRO_EMAIL` placeholder was replaced in `.kiro/steering/product.md` and `starter-spec.md` on Owner approval (2026-12-21).

- **Alignment note (2026-12-21, Owner approval):** `docs/development-roadmap.md` §2.5, requirements R1.4 and the `tasks.md` Binding Git workflow section were aligned with the approved identity. In requirements Appendix D, the OD-32 decision point was corrected to M02-W02 (task 3.5) and OD-06 was marked RESOLVED.
- **OD-06: approved and recorded** in `docs/decisions/OD-06-large-binary-strategy.md`. Git LFS for large binary assets, ordinary Git for code and structured content, and model weights, saves, caches and settings excluded (already covered by `.gitignore`). Tracking rules and `.gitattributes` patterns are reviewed at M04-W02 (task 5.3). No LFS configuration has been added. `docs/development-setup.md` notes that Git LFS is required once tracking is activated.
- **OD-01: approved by the Owner, option A**, recorded in `docs/decisions/OD-01-kiro-attribution.md`. Trailer: `Co-authored-by: Kiro <kiro@example.invalid>` (non-routable domain, so GitHub shows no linked profile; revisit if a verified Kiro identity appears). Commit `4f1fd15` already used it and is retroactively confirmed. The placeholder `OWNER_APPROVED_KIRO_EMAIL` in `.kiro/steering/product.md` and `starter-spec.md` was replaced with `kiro@example.invalid` on Owner approval (2026-12-21).

### Task 1.9 [M00-W05]: baseline, release profile and open-decision register review

Task 1.9 is **complete**; both Owner items (OD-01 and the placeholder replacement) are resolved. Full record: `docs/decisions/M00-W05-baseline-review.md`.

- **Baseline:** Git commit `4f1fd15` (steering, `starter-spec.md`, the ten design documents, and the master requirements, design and task plan). The two Owner-approved docs edits (C-19 in `procedural-generation.md`, same-instant ordering in `technical-architecture.md`) are in that commit. Working copies of those documents match the commit.
- **OD-02: resolved** by Owner decision (binding decisions remain binding, proposed technologies remain proposals, unresolved decisions remain open until their scheduled decision points). **C-05: resolved.**
- **Release profile (OD-17):** unchanged and open. Recommended profile includes M10 and M11. Decided at task 8.7 (M07-W05).
- **Initial development scope:** confirmed by the Owner, M00 onward in the order of `tasks.md`; M16 not approved.
- **Open-decision register:** summarised in the record. OD-06 resolved; OD-08, OD-10 and OD-37 partly resolved; all others open until their scheduled decision tasks.
- **Done on Owner approval (2026-12-21):** `OWNER_APPROVED_KIRO_EMAIL` replaced in `.kiro/steering/product.md` and `starter-spec.md`.
- No commit, push or tag was made.

### Task 1.3 [M00-W02]: solution skeleton and architecture test

Status of task 1.3 is set by the orchestrator.

**Evidence.** `StadensFall.slnx` with `StadensFall.Core`, `StadensFall.Application` (references Core only) and their test projects. Pins: SDK 10.0.405 (`global.json`, latestFeature), net10.0, xunit.v3 4.0.4, CsCheck 5.0.2, Microsoft.Testing.Platform runner. `ArchitectureTests` fail if Core or Application reference Godot, SQLite or provider assemblies, or if Core references Application. `dotnet build`: 0 warnings, 0 errors. `dotnet test`: 7 passed, 0 failed.

**Known limitations.** Godot/.NET compatibility with net10.0 is verified at task 1.4 (OD-03) and the target framework may change. Package pins may be revised at task 1.7 (M00-W04).

### Task 1.5 [M00-W03]: local inference connectivity through a replaceable adapter (OD-07 direction)

Status of task 1.5 is set by the orchestrator. Full record: `docs/decisions/OD-07-provider-interface-direction.md`. Models: `docs/model-register.md`.

**Evidence.** `IDialogueProvider` (values-only records, `CancellationToken`, `ProviderResult<T>` with Unavailable/Timeout/Cancelled/Malformed/Rejected, `ProviderInfo`) and `LocalEndpointPolicy` (loopback allow-list, no DNS) in `StadensFall.Application/Dialogue/`. Ollama adapter in the new `StadensFall.Dialogue` project (BCL `HttpClient` plus `System.Text.Json`, loopback-only connect callback, no new package). `StadensFall.Dialogue.Tests`: allow-list, fake-handler adapter tests, architecture tests. Real run with `STADENSFALL_RUN_LOCAL_INFERENCE=1` against Ollama 0.40.25 and `qwen2.5:0.5b`: passed, response "Hello, how are you today?", latency 4,535 ms for the first call (includes model load, indicative, one machine). Default `dotnet build`: 0 warnings, 0 errors. Default `dotnet test`: 75 passed, 1 skipped (the gated real-endpoint test), 0 failed.

**Direction.** Ollama as candidate behind a replaceable adapter, as proposed. No deviation, so no extra Owner approval needed (Owner may review). **OD-07 stays open** until M02 (task 3.1, M02-GATE). `qwen2.5:0.5b` is a connectivity model only. Licences verified: model Apache-2.0 (`ollama show --license`), Ollama MIT.

**Known limitations.** Connectivity only: no streaming, structured output, interpret/realise split or quality evaluation. One machine, Windows only. The interface is spike level and is extended at task 3.1.

### Task 1.6 [M00-W03]: storage and snapshot experiment (OD-04, OD-05 direction)

Status of task 1.6 is set by the orchestrator. Full record: `docs/decisions/OD-04-OD-05-direction.md`.

**Evidence.** Spike interface `ISnapshotStore` (Application), two implementations in the new `StadensFall.Persistence` project (SQLite via `Microsoft.Data.Sqlite` 10.0.16, and immutable snapshot files plus an atomically replaced index), and `StadensFall.Persistence.Tests` running one contract suite against both: round trip, restart, multiple snapshots and restore of an older one, failure injection at every mid-write stage (previous snapshot intact, nothing partial visible), schema version stored and checked, corruption detected, CsCheck round-trip property. Architecture tests keep SQLite out of Core and Application. `dotnet build`: 0 warnings, 0 errors. `dotnet test`: 29 passed, 0 failed.

**Direction.** OD-04: SQLite behind the repository interface, as proposed in TA §10.1. OD-05: UTF-8 JSON plus schema, as proposed. No deviation from the proposals, so no extra Owner approval needed (Owner may review). OD-05 is confirmed finally at task 2.1. OD-04 is finalised at M03 (M03-W01, M03-W05).

**Known limitations.** Simulated failures only (no process kill or power loss), single writer, no Godot export check of the native SQLite library, no throughput benchmark. The spike code is not production persistence.

### Task 1.4 [M00-W02]: Godot scene, desktop export and toolchain record (OD-03)

Status of task 1.4 is set by the orchestrator. Full record: `docs/decisions/OD-03-toolchain.md`.

**Evidence.** Pinned: Godot 4.8 stable .NET (`4.8.stable.mono.official.6b1d9928d`), Godot.NET.Sdk 4.8.0, .NET SDK 10.0.405 / runtime 10.0.16, net10.0 for all projects, xunit.v3 4.0.4, CsCheck 5.0.2, Microsoft.Data.Sqlite 10.0.16. `src/StadensFall.Godot` (minimal `Main.tscn` with Swedish label, `Main.cs` calling `CoreMarker`) builds under the repository settings, runs headless (prints `StadensFall.Godot: Core assembly = StadensFall.Core`, exit 0), exports to Windows desktop (`StadensFall.exe` 104,797,696 bytes, folder about 182.5 MB) and the exported build runs headless with the same output. `dotnet build`: 0 warnings, 0 errors. `dotnet test`: 29 passed, 0 failed.

**Direction.** Follows the proposals (Godot 4 .NET, C#, net10.0). No retargeting and no deviation, so no extra Owner approval needed (Owner may review).

**Known limitations.** Headless runs only (no windowed or GPU check), native SQLite not yet checked in an export (task 1.6 follow-up), Windows x86_64 only. Godot needs its own `StadensFall.Godot.sln` beside `project.godot` for export.
### Task 1.7 [M00-W04]: one reproducible build and fast test/validation command with CI
Status of task 1.7 is set by the orchestrator. Usage: `docs/development-setup.md` ("Build and test").
**Evidence.** `tools/verify.ps1` runs locked restore, Release build (warnings are errors), deterministic tests with `--filter-not-trait "Category=LocalInference"`, and a content-validation placeholder, and exits non-zero on any failure. Local run on Windows (with `STADENSFALL_RUN_LOCAL_INFERENCE=1` set in the calling shell, to prove the exclusion): restore, build 0 warnings and 0 errors, 75 passed, 0 failed, 0 skipped, content step "no content packages yet", exit 0, about 16 s. A stray file in `content/` made the command exit 1. NuGet lock files (`packages.lock.json`, 9 projects) are committed and `RestorePackagesWithLockFile` is on in `Directory.Build.props`. On Ubuntu 22.04 (WSL, SDK 10.0.405) locked restore passed, the whole solution including `StadensFall.Godot` built with 0 warnings and 0 errors, and the tests passed (75). `.github/workflows/ci.yml`: Ubuntu 24.04 runner, `actions/checkout` v7.0.1 and `actions/setup-dotnet` v6.1.0 pinned to full SHAs, `contents: read`, no secrets, concurrency cancel, 20-minute timeout, runs `./tools/verify.ps1`. YAML parsed with PyYAML. The real-model suite stays separate (`--filter-trait "Category=LocalInference"` with the environment variable).
**Known limitations.** The workflow has not run on GitHub because nothing is pushed. The first real CI run follows an Owner-authorised commit and push (the Ubuntu 22.04 check is a stand-in for the 24.04 runner). Content validation is a placeholder until task 2.9. CI covers neither the Godot editor and export nor the real-model suite. Earlier milestone entries were not changed.
**CI result.** First GitHub Actions run passed on ubuntu-24.04 for commit d3d4a97 (job 'CI / Build, test and validate', 30 s), confirming locked restore on Linux, verify.ps1 under pwsh and the NuGet cache. Source: Owner-provided screenshot of the GitHub checks panel.

### Task 1.8 [M00-W04]: provisional performance criteria, hardware candidates and profiling approach (OD-08, C-01)

Status of task 1.8 is set by the orchestrator. Full record: `docs/decisions/OD-08-provisional-performance-criteria.md`.

**Evidence.** The record is provisional and sets no targets (R67.7). It contains: the development machine as one hardware candidate (AMD Ryzen 7 5825U, 8 cores and 16 threads, about 15.4 GiB RAM, integrated AMD Radeon graphics with 512 MiB dedicated memory, no discrete GPU, Windows 11 Home 10.0.26300, NVMe SSD), placeholders for a minimum and a recommended candidate class with open questions, the performance dimensions to measure (no numeric thresholds), the profiling approach and recording rules, the indicative facts from tasks 1.4, 1.5 and 1.6 (labelled not benchmarks), and the decision points: M02-GATE (tasks 3.3 and 3.18), M04-W06 (tasks 5.8 and 5.9) and the release hardware decision (task 13.6), each needing Owner approval. Hardware was read with read-only queries only.

**Known limitations.** No benchmark was run and no tool was installed. The GPU memory figure is the integrated GPU's reserved carve-out (`Win32_VideoController` and the registry agree), not its shared-memory capacity. Whether Ollama uses the GPU on this machine is not checked. Minimum and recommended candidates are not chosen. `docs/benchmarks/` does not exist yet. Earlier milestone entries were not changed.

### Task 1.10 [M00-W05]: task tagging, milestone tracker upkeep and the traceability validator

Status of task 1.10 is set by the orchestrator. Usage and rule list: `docs/development-setup.md` ("Traceability validator"). Update procedure: "How to update" above.

**Evidence.** `tools/StadensFall.Traceability` (console tool and library, BCL only, no package) reads `.kiro/specs/stadens-fall/tasks.md`, `docs/development-roadmap.md` and this file and reports each violated rule with a rule code and the task numbers involved. `tests/StadensFall.Traceability.Tests` has 83 tests: one run against the real files (zero findings), line-ending and byte-order-mark variants, command-line exit codes, and one synthetic fixture per rule that breaks exactly that rule and asserts the diagnostic. Checks: identifiers and structure; tracker versus roadmap section 3 (including the M12, M14 and M15 notes), task ranges, Preliminary lists and gate IDs; prerequisites and waves (one entry and one graph place per task, contiguous wave IDs, strictly later waves, no cycle); gate ordering with the Preliminary exception; pull-forward rules and the 15.14 path ban; decisions (`uses` after `decides`); Property 1 to 48 coverage and the re-run map; all 98 work-package IDs; one gate per milestone M00 to M15; no M16 checkbox, number, prerequisite or graph entry; this tracker file. `./tools/verify.ps1`: 158 passed, 0 failed (Windows).

**Result on the real plan.** The validator found no inconsistency in the task list, Task Prerequisites or Task Dependency Graph. This tracker now has rows M00 to M16 with the approved status vocabulary. One status-only edit in `tasks.md`: the M00 row of its tracker table was set from `planned` to `in progress` so that it equals this file.

**Known limitations.** The validator checks structure and ordering, not whether a task's content or requirement references are right. The "capability a re-run integrates" is checked as a non-empty `after` list plus the ordering rules, because tasks.md does not name the capability in machine-readable form. A pulled-forward closure is checked through `after` and decision links only. The Linux run is covered by CI after an Owner-authorised push.

### Task 1.11 [M00-GATE]: verification of the project foundation

Full record: `docs/decisions/M00-GATE-verification.md`. Status: **gate passed and M00 achieved on 2026-12-22** after Owner approval. Task 1.11 is ticked and M00 is `achieved` in both trackers. The Owner's approvals are recorded and F1 and F2 were resolved before closure.

**Evidence.** Revision `5079585` (`507958504bfab2d64f7e6985134a319a131d994a`, equals `origin/main`) checked out clean in a fresh clone outside the repository. `tools/verify.ps1`: restore, Release build 0 warnings and 0 errors, 158 passed, 0 failed, 0 skipped, exit 0. Architecture tests (Core, Dialogue, Persistence) and both storage implementations' contract tests passed. Traceability validator: no findings. Godot 4.8 .NET: headless scene printed `StadensFall.Godot: Core assembly = StadensFall.Core`, Windows export `StadensFall.exe` 104,797,696 bytes ran headless with the same output (exit 0). Real Ollama 0.40.25 test with `qwen2.5:0.5b` passed (2,280 ms, indicative). CI passed on GitHub for `d3d4a97` (30 s) and `5079585` (41 s), ubuntu-24.04, source: Owner screenshots. No item failed.

**Findings (resolved 2026-12-22).** F1: the documented headless Godot run needed `dotnet build src/StadensFall.Godot` first. F2: the solution-wide real-model command exited 8 although its test passed. Both are fixed in `docs/development-setup.md`: the build step was added (with a note that export does not need it), and the real-model command is project-scoped, with a note on exit 8. Re-verified on a clean copy of 5079585 plus the corrected setup guide. Import, build, headless run, export and exported exe all exited 0 with the expected line, and the real-model command passed 1 test with exit 0. Record section 7a.

**Owner approvals (2026-12-22):** initial development scope M01 to M15 according to the approved task plan, M16 unapproved. The technology choices and minor implementation decisions (record section 11) are approved, and all known limitations (record section 9) are accepted. F1 and F2 had to be fixed before closure, which is done.

### Task 2.1 [M01-W02]: content representation, time policy and campaign-sequence ownership (OD-05, OD-15, OD-21a, C-07)

Status of task 2.1 is set by the orchestrator. Records: `docs/decisions/OD-05-content-format.md`, `docs/decisions/OD-15-temporal-policy.md`, `docs/decisions/OD-21a-campaign-sequence.md`. Detailed syntax and validation contracts for tasks 2.2 to 2.19: `docs/content-contracts.md`.

**Evidence.** The three Owner decisions (2026-12-22) are recorded with rationale, consequences and dependent tasks, and each decision record is now `closed` with an "Owner resolution of open questions (2026-12-22)" section. `docs/content-contracts.md` specifies the package layout and manifest, identifier grammar and typed references, the generated-identity scheme with the save-branch rule (3.4.1), revision and compatibility rules, integrity digest and Content_Lock content (including the TZDB and temporal policy version), canonical JSON form with the decimal rule (5.1), the JSON Schema dialect and library, the time contract (7), the campaign sequence with the adoption rule (8.7) and the diagnostic code table. `docs/dependency-register.md` lists existing and approved-but-not-added dependencies. design.md, content-format.md and tasks.md (bullets in 2.4 and 2.8 only) were aligned. No production code, schema, content or test was added, nothing was added to `Directory.Packages.props` or lock files, and nothing was committed.

**Owner resolutions recorded (2026-12-22).** Q1 NodaTime with a pinned TZDB behind an engine-owned port. Q2 historical rules of the pinned TZDB, fixed UTC+01:00 before 1980 removed. Q3 offsets always required. Q4 `gen:<career-id>:<counter>` with persisted counter and branch rule. Q5 integer revisions with declared and verified compatibility. Q6 `campaign` package type. Q7 an established JSON Schema library (JsonSchema.Net). Q8 playable range 1900 to 2199, historical information not limited to it. Clarification A (adoption of a compatible append-only campaign revision at a transition), B (decimals decided per schema) and C (documentation alignment).

**Verified versions and probes (Windows, temporary projects under `%TEMP%`, deleted).** NodaTime 3.3.7 (Apache-2.0), embedded TZDB 2026f. Europe/Stockholm: +01:00 on 1900-01-01, +02:00 on 1916-06-01, +01:00 on 1950-06-01 and 1979-06-01, +02:00 on 1980-06-01. 2010-03-28 02:00 to 02:59 local is skipped (count 0), 2010-10-31 02:30 local is ambiguous (count 2). JsonSchema.Net 9.7.3 (net10.0 target, draft 2020-12 probe passed). Details: `docs/decisions/OD-15-temporal-policy.md`, `OD-05-content-format.md`, `docs/dependency-register.md`.

**Verification plan.** Linux behaviour of NodaTime is not verified at task 2.1. Task 2.4 acceptance criterion: golden-table tests for Europe/Stockholm run locally on Windows and in CI on ubuntu-24.04 with identical results. Task 2.8 acceptance criterion: behaviour tests of the selected schema-validation library for the portable subset of contracts section 6 (library evaluated first, see the amendment below).

**Owner attention (as recorded at task 2.1, all five items resolved or assigned by the amendment below).** (1) JsonSchema.Net 9.x binaries are under the Open Source Maintenance Fee Agreement, not MIT as expected. (2) NodaTime's Europe/Stockholm is Germany's history for 1900 to 1979. (3) Provisional historical date range 1600 to 2199 and pre-1900 handling. (4) Adoption fallback under the locked campaign revision. (5) Retention of old TZDB data.

**Amendment (Owner decision, 2026-12-22; documentation only, no dependency added).** (1) Schema library: option C preferred, evaluate `Corvus.Text.Json.Validator` first at task 2.8, fallback JsonSchema.Net 8.0.5, maintenance-fee-licensed 9.x chain not approved. (2) The Stockholm = Berlin result is a defect to be resolved at task 2.4 (investigate IANA `backzone` integration, Owner-reviewed correction as fallback, Swedish historical reference tests for 1900 to 1980). No content may rely on pre-1980 Stockholm offsets until then. (3) No 1600 lower bound, the selected Gregorian date representation decides the range (task 2.4), playable range 1900 to 2199 unchanged. (4) Adoption fallback under the locked revision approved. (5) Old TZDB handling approved: mechanism at M03-W01, retention policy before M12, no silent replacement of an unavailable version. Updated: contracts 6, 7, 8.7, 12, OD-05, OD-15, OD-21a, dependency register, tasks 2.4 and 2.8 bullets.
**Known limitations.** The contracts are documentation and are verified only by the tests of tasks 2.2 to 2.19. Numeric limits, the generated-identity branch details and the historical date range are provisional. The documentation alignment of "canonical order" (CF §7.1, design section 13) is done.

### Task 2.2 [M01-W01]: stable identity and reference contracts (R10.1 to R10.4, R10.6, R10.7)

Status of task 2.2 is set by the orchestrator.

**Evidence.** New namespace `StadensFall.Core.Identity` (Core only, no new package, lock files unchanged): `EntityKind` with the explicit mapping `EntityKindNames` (C# `Premises`, recorded in contracts 3.5); `AuthoredId` (contracts 3.1 grammar, ordinal, rejects uppercase, `_`, whitespace, non-ASCII, paths, file names, `gen:`, with a failure reason as a value) and `ReservedNamespaces` (reserved and Release-rejected namespaces as data); `CareerId`, `BranchId`, `GeneratedId` (`gen:<32 hex>:<counter>`) and `GeneratedIdentityKey` (id plus branch carried next to it); `EntityIdentity` and `EntityId` (kind plus authored or generated identity, never equal across schemes); `TemplateId`, `EntityInstance`, `RepresentationRef` (distinct from `EntityId`); `PersonProfile` (`PersonProvenance`, `HistoricalPresence`, `NarrativeRecurrence`, values from world-model 6.1) and the separate per-Case `CaseInvolvement` with `InvolvementRole`; `Reference<T>` with `IEntityResolver` (explicit scope) and `ResolutionResult` (Found, Missing, WrongKind, Ambiguous, Omitted; `IsError(ReferenceRequirement)` for R18.3). Tests: `tests/StadensFall.Core.Tests/IdentityTests.cs`, including two CsCheck round-trip properties. `tools/verify.ps1` passed (239 tests, 0 failed, 87 in Core.Tests), traceability: no findings.

**Deferred.** Generated-id allocator, lineage validity, restore branching, save merging and `SFC-SAVE-001`: M03-W01. Diagnostic mapping, Release-profile namespace enforcement, duplicate-identifier detection (`SFC-REF-004`): task 2.9. `SemanticAttributes`: task 2.4. Dated presence history: time model (task 2.4). Player-facing projection test that provenance, protected status and true involvement are absent (R10.7): task 2.20 (no projection type exists yet). Formal Property 3: task 2.10.

**Owner decision, 2026-12-22.** The Owner approved task 2.2 and the `Premises` entity kind name. Identity and provenance consistency checks are deferred to task 2.9, with the four-category clarification (fixed authored entities, reviewed and fixed generated content, authored templates, career-specific generated instances) recorded in `docs/content-contracts.md` section 3.7. Status cells are unchanged.

### Task 2.3 [M01-W01]: information-layer types (R9.1 to R9.11)

Status of task 2.3 is set by the orchestrator.

**Evidence.** New namespace `StadensFall.Core.Information` (Core only, no new package, lock files unchanged). `Known<T>` is a sealed case hierarchy (`Exact`, `Approximate` with an `Approximation<T>` of estimate, range or qualifier, `Unknown`, `Absent`) with no `null`, no implicit conversion and `Match`; `Known.Of/Approximately/Unknown/Absent` construct it. `PropositionId`, `Proposition` (id plus optional typed subjects, no parsing), `Assertion` (proposition plus `Polarity`), `InformationItemId`, `InformationRelation` (`Supports`, `Contradicts`, `Qualifies`) and `InformationRelations` (many-to-many, authored, no inference). `WorldEvent` (with `EventProvenance`: authored, scheduled, generated within constraints, player-caused) and `WorldFacts`, which changes only through `Apply(WorldEvent)`, answers `Unknown` for a never-set proposition, and rejects a duplicate event and a generated event that would overwrite an authored fact. `Observation`, `InformationSource`, `KnowledgeState` (granted only by `KnowledgeGrant`: authored assignment or permitted event; no member takes `WorldFacts`) and `BeliefState`. `Statement` and the append-only `StatementLog` with supersede links (linear chains, same speaker, not by an earlier statement; retraction is a statement kind). `AssertionMode` and `PniEntry` / `PermittedNarrativeInformation`, and the pure `PniConsistency.Check` for R9.10. Minimal `StadensFall.Core.Time.WorldInstant` and `TimeKnown` exactly as in the design sketch (no civil logic); contracts 7.2 notes that task 2.4 extends them. Tests: `InformationTests.cs`, `PniConsistencyTests.cs` in `tests/StadensFall.Core.Tests`, including CsCheck properties. `tools/verify.ps1` passed, traceability: no findings.

**Consistency check rules (R9.10) and limits.** Observation needs a matching observation or first-hand entry. Belief and Report need a held entry with the same polarity. A lie must name held propositions it is contrary to, must not repeat what is held, must declare each held proposition it contradicts, and must not contradict a standing prior statement of the same person. Asserting an unheld proposition needs an authored `KnowledgeExemption`. After the entry's authored change event has occurred, the contradiction rules lapse and the could-not-know rule stays. Limits: propositions and polarity only (no knowledge that two propositions exclude each other, so such links are declared), conditions are not evaluated, correctness of knowledge against `WorldFacts` is not checked, and wording is not compared.

**Owner decision, 2026-12-22.** The Owner approved task 2.3 (commit e9ecfd4), approved `ContraryTo` and `KnowledgeExemption` with the semantics recorded in `docs/content-contracts.md` section 3.8, and confirmed the reciprocal rule that an entity with a `gen:` identity has entity provenance `RuntimeGenerated` (section 3.7). Validation tests are assigned to task 2.9. Section 3.8 records two code discrepancies (entry-wide `KnowledgeExemption`, unchecked `ContraryTo` on non-lies), also fixed at 2.9. Status cells are unchanged.

**Deferred.** R9.11: `AssertionMode` and `PniEntry` carry `NotForPlayerProjectionAttribute`, but no Player projection exists, so the test that `JournalView` and other projections omit it is task 2.20. R9.6: no type here has a field for a Player interpretation (tested by member-name scan); acquisition and presentation are task 2.20. Formal Properties 1, 2 and 41: tasks 2.5, 2.6 and 3.8. Check of knowledge correctness against authored truth, content-level PNI validation and diagnostic mapping: task 2.9. Dialogue use of the check: task 3.6. Time-type extension (TimeInterval, History<T>, civil port, authored forms, bound invariants): task 2.4. Claimed events beyond a statement's claimed time, event participants and locations: later schema tasks.

### Task 2.4 [M01-W01]: time types and dated-value histories (R11.1 to R11.3, R11.5, R11.7 to R11.11, R55.8, R55.10)

Task 2.4 is completed by the orchestrator after the Linux verification evidence below.

**Evidence.** Core (`StadensFall.Core.Time`): `WorldInstant` (checked arithmetic, playable-range constants `PlayableStart` -2,208,992,400,000 and `PlayableEnd` 7,258,114,799,999), `TimeKnown` (factories and `IsValid()`; shape unchanged), `TimeInterval` (half-open, explicit open ends, `Overlaps`), `Dated<T>`, append-only `History<T>` (`TryAppend`/`Append`, `AsOf(WorldInstant)`, `AsOf(TimeKnown)`, `Current(now)` = `AsOf(now)`, no "latest" accessor), `CivilDate` (0001-01-01 to 9999-12-31, authored forms to 2199-12-31), `CivilDateTime`, `UtcOffset`, the port `ICivilTimeRules` with `LocalTimeMapping` and `ResolveExact`, and the authored forms `AuthoredTime`. `StadensFall.Core.Identity.SemanticAttributes` (birth as `Known<CivilDate>`, derived `AgeAt`) and `SemanticAttributeHistories` (R55.11). New project `src/StadensFall.Time` (NodaTime 3.3.7, the only reference) with the pinned data file built by `tools/build-tzdb.ps1`. New tests: `tests/StadensFall.Time.Tests` (77) and Core tests for the time types, history, authored forms and semantic attributes. `./tools/verify.ps1` (locked restore, lock files regenerated) passes with 433 tests on Windows. Traceability: no findings.

**Stockholm defect.** Resolved by IANA `backzone` data (investigation record: `docs/decisions/OD-15-temporal-policy.md`, "Task 2.4 outcome"; pins: `docs/dependency-register.md` section 2.3). Policy identity is now **Stockholm-2** (version 2). The Swedish reference tests cite the `backzone` lines 1561 to 1566 and the EU rules in `europe` lines 586 to 591.

**Known limitations.** Linux identity was verified by the CI run on ubuntu-24.04 (see "Linux verification evidence"). The IANA GPG signature was not verified. The data approach (Stockholm-only backzone) was approved by the Owner. `PersonProfile` does not yet carry `SemanticAttributes`. The `ValueSource` enum of `Dated<T>` is a minimal stand-in for the generation provenance of R22.1 and R54.8.

**Deferred.** ISO 8601 parsing and printing of exact times and the JSON forms: tasks 2.8 and 2.11. Diagnostics mapping of `AuthoredTimeError`, `HistoryAppendResult` and `ExactTimeResolution` (`SFC-SCHEMA-005` to `009`): tasks 2.8 and 2.9. Property 37 (dated values) and the authorship rule of design D15 (a definition that overwrites instead of appending is rejected): task 2.7. Hooking `SemanticAttributes` into `PersonProfile` and the generator: with the tasks that create people. World_Clock: 6.1. Retention of old data files for saves: M03-W01 and before M12. The test that a dialogue must not use `AsOf` to bypass knowledge (R11.12) belongs to the M02 dialogue tasks; here it is documentation only.

**Owner decisions and follow-ups (2026-12-22; task 2.4 completed after Linux CI passed, see "Linux verification evidence").** Stockholm-only `backzone`, policy Stockholm-2 and `ValueSource` as provisional attribute-level provenance are approved. The pinned SHA-256 values are sufficient for development (full values and the IANA URL in `docs/dependency-register.md` section 2.3, `OD-15` and `tools/build-tzdb.ps1`); verifying the IANA GPG signature independently is a release-readiness item of task 13.11. `History<T>` stays chronological: `TryRecord(change, now)` was added so that a scheduled future change does not block an earlier legitimate change and gameplay never rewrites the past (contracts section 7.6); retroactive correction or migration is not defined. Owner clarifications (2026-12-22, documentation only, made before task 2.4 was completed): scheduled `History<T>` entries are unconditional, conditional future changes are not stored as scheduled entries (mechanism: task 6.4), scheduled values never reach player projections or present-time `AsOf`/`Current` (tests: 2.7, 2.20), and required physical attributes (2.9, 4.9) allow `Known.Unknown`; see `docs/content-contracts.md` sections 7.6 and 3.7 and `OD-15`. Scheduled obligations: attaching `SemanticAttributes` to person profiles and defining the content vocabularies of allowed colour and size values are tasks 4.9 (generation and catalogue) and 2.9 (validation). No colour or size value is hardcoded in Core (`SemanticAttributes` uses `Known<string>`, `Known<int>` and `Known<decimal>`).

**Linux verification evidence.** The Owner reported on 2026-12-22 that the GitHub Actions run on ubuntu-24.04 passed for the pushed head 3d6c4a4 (which includes 90ef7db). The run executed `tools/verify.ps1`, so the same Europe/Stockholm golden table and Swedish historical tests (policy Stockholm-2 version 2, embedded `tzdb-2026f-stockholm-backzone.nzd`) ran on Linux as on Windows (437+ tests). Run number and duration were not reported and are not recorded here. Task 2.4 is completed by the orchestrator after this evidence.

### Task 2.5 [M01-W01]: property test for statements and objective facts (Property 1; R9.2, R9.4, R9.9)

Status of task 2.5 is set by the orchestrator.

**Evidence.** `tests/StadensFall.Core.Tests/StatementsAndFactsPropertyTests.cs` (CsCheck, no new package). `Property_1_statements_do_not_alter_objective_facts_and_every_statement_is_retained` generates an initial `WorldFacts` (0 to 6 events of any provenance over four propositions) and 1 to 16 commands over three speakers: statement (any assertion mode), correction, retraction and authored lie (`IntentionallyContraryToBelief`, with a `PermittedBy` PNI entry, polarity chosen against the objective truth where one is known). After every command it checks that (a) every proposition's `Truth` and `Record` and `AppliedEvents` equal the snapshot taken before the sequence (R9.2, R9.9); (b) the log holds every statement so far, unchanged and in order, each with its speaker, mode, permission and occasion (R9.4); (c) a correction or retraction and the statement it supersedes are both present and linked (R9.4). One example test covers a lie against a true fact. `tools/verify.ps1`: all steps passed, 439 tests, 0 failed. Traceability validator: no findings.

**Known limitations.** The task text names "presentation" commands. No presentation type exists in Core (acquisition and presentation are task 2.20), so no presentation command is generated and none was invented. `WorldFacts` has no member that accepts a statement, so (a) is largely structural; the property still guards against future coupling (for example a log that applies content to facts) and the existing reflection tests cover the signature boundary. Statement provenance is the data `Statement` carries today (speaker, time made, occasion, mode, permission). Commands that the log rejects (invalid supersede links) are not generated, since those are covered by `StatementLogTests`.

**Deferred.** Presentation commands in this property: re-run or extend at task 2.20 when presentation exists. Properties 2 and 41: tasks 2.6 and 3.8. Status cells are unchanged.

### Task 2.6 [M01-W01]: property test for knowledge not granted by case data (Property 2; R9.7, R37.7, R38.6)

Status of task 2.6 is set by the orchestrator.

**Evidence.** `tests/StadensFall.Core.Tests/KnowledgeNotGrantedPropertyTests.cs` (CsCheck, no new package). `Property_2_knowledge_is_never_granted_by_case_data_alone` generates, for three persons and four propositions, 0 to 6 authored knowledge grants, 0 to 8 objective world events (applied to `WorldFacts`) and 0 to 10 statements by any of the persons (any assertion mode, lies with a `PermittedBy` id). It checks that (a) each person's `KnowledgeState` holds exactly the authored grants made for that person, all of kind `AuthoredAssignment`, and no `BeliefState` entry appears (R9.7); (b) for every proposition a person has no grant for, `KnowledgeState.Holds` is false, and a PNI entry without `KnowledgeExemption` that asserts it, in each of the modes Observation, Belief, Report and lie and with either polarity, yields a `CouldNotKnow` finding from `PniConsistency` for that proposition (R37.7, R38.6, as the available stand-in for "no allowed response includes it"). One example test covers a true world fact plus another person's statement. `tools/verify.ps1`: all steps passed, 441 tests, 0 failed. Traceability validator: no findings.

**Known limitations.** Three parts of Property 2 cannot be tested with existing types and no production type was invented: (1) case data as loaded content (the loader is task 2.8; the test builds the same data in code); (2) "allowed response meaning" (`ResponsePlan`, task 3.6); (3) a Player assertion or accusation (no Player statement or accusation command exists; commands are task 2.20, submission is 2.28). `KnowledgeState` has no member that accepts `WorldFacts` or statements, so (a) is largely structural; the property guards against future coupling. Beliefs are not generated, so a believed fact is out of scope here.

**Deferred.** Items (1) to (3) are added explicitly to task 3.7 in `tasks.md` (Property 19, R38.6), the first task where all three types exist. Status cells are unchanged.

**Owner clarification (2026-12-22).** Property 2 must distinguish unauthorised knowledge acquisition from legitimate acquisition through permitted events, observations or conversations. Characters must be able to acquire new knowledge during gameplay through authorised mechanisms. Learning that another person made a statement must not automatically establish the statement's meaning as an objective fact; it may yield at most knowledge or belief that the statement was made, per the character's own belief rules. Tests must cover both prevention of unauthorised acquisition and successful authorised acquisition.

**Coverage.** The current 2.6 test covers only the prevention direction. The authorised-acquisition direction is deferred to tasks 3.6 (conversation), 3.7 (both directions, Property 19), 6.4 (events and observations) and 15.6/15.7 (information transfer, Property 27), where explicit test items were added in `tasks.md`. No code or status changed.

### Task 2.7 [M01-W01]: property test for dated values (Property 37; R11.2, R11.7 to R11.11, R19.7)

Status of task 2.7 is set by the orchestrator.

**Evidence.** `tests/StadensFall.Core.Tests/DatedValuesPropertyTests.cs` (CsCheck, no new package, 200 to 400 iterations per property, each commented `Feature: stadens-fall, Property 37: ...`). Histories are generated with 1 to 8 entries, distinct values (so any leaked or substituted value is detectable), optional stated closed ends, and a random world time `now`. Owner-requested extension, four more properties (nine in total): (6) a query before the first recorded value, as instant, `Current` and range, is the `Unknown` case, checked explicitly and not through the reference model; (7) with `History<Known<int>>`, an entry whose stored value is `Known.Unknown` or `Known.Absent` is returned as `Exact(stored)` for every instant of its interval, differs from the no-entry `Unknown`, and never falls back to an earlier or later value; (8) such explicit values survive `TryAppend` and `TryRecord` unchanged for earlier instants; (9) a range spanning entries with different values is `Approximate` (no value, never `Unknown` or `Exact`), also when one value is an explicit `Unknown`; two entries holding the same explicit value give that value. No production change was needed. Original five properties: (1) `AsOf` and `Current` equal a reference model for every instant, and a range answer that is not approximate equals the answer for every instant of the range (no nearest or current value substituted, R11.10); (2) present-time `AsOf` and `Current` never return a scheduled value (the Owner clarification of 2026-12-22), `Scheduled` and `Recorded` partition the entries, and a scheduled latest entry is not the current state (R11.11); (3) an entry becomes recorded and current exactly at its start as the same entry, with no copy or move, and reading never mutates the history; (4) `TryAppend` and `TryRecord` never change an earlier entry's value, start or source or an earlier answer (an implied end may only be closed at the new start), rejected changes leave the history unchanged, and a value captured for an earlier date is unchanged (R11.9); (5) `TryRecord` rejects a start before `now` as `Retroactive` and never changes an answer for an instant before `now`. Example tests in `HistoryTests.cs` were not duplicated. `tools/verify.ps1`: all steps passed, 450 tests, 0 failed. Traceability validator: OK, no findings.

**Limitations.** The test uses `History<int>` built in code, not loaded content. Conditional future changes, save and load, the D15 content-level rule and player projections cannot be tested with existing types, and no production type was invented.

**Deferred (explicit in `tasks.md`).** Conditional changes never stored as scheduled entries or effective before their event: task 6.4 (acceptance test added there). Saving and loading preserves as-of answers: task 4.5. The design D15 authorship rule (a definition that overwrites instead of appending is rejected): task 2.16, which needs the loader (2.8) and validator (2.9). Player-projection level of scheduled values: task 2.20 (already listed). Status cells are unchanged.

### Task 2.8 [M01-W02]: package manifests, content loader and typed behaviour (R17.1 to R17.7, R18.5, R21.1, R21.2, R21.7)

Status of task 2.8 is set by the orchestrator. This pass is a coherent first slice, not the complete task: the remaining items are listed in the task text of `tasks.md`.

**Schema library (OD-05 Q7, option C).** Evaluated before any repository change, in a throw-away probe under `%TEMP%`: **Corvus.Text.Json.Validator 5.8.18** (Apache-2.0) passes and is selected. Transitive on net10.0: Corvus.Text.Json 5.8.18, Corvus.Regex.Ecma262 1.0.15, NodaTime 3.3.1 (all Apache-2.0). Analyzer and source-generator assets of these packages are excluded by their dependency declarations and none reaches the build. Run-time IL generation is disabled in the project. Full record (licences, dialects, offline resolution, regex timeout, diagnostics quirks, Linux status, points for the Owner) in `docs/dependency-register.md` section 2.2. Fallback JsonSchema.Net 8.0.5 was not needed; the maintenance-fee 9.x chain is not used. Pinned in `Directory.Packages.props`, lock files regenerated (`src/StadensFall.Content`, `tests/StadensFall.Content.Tests`; no other lock file changed).

**Evidence.** New project `src/StadensFall.Content` (references Core only) with tests `tests/StadensFall.Content.Tests` (192 tests) and fixture `tests/fixtures/content/valid-mystery/` (nothing under `content/`, so the `verify.ps1` placeholder stays valid). Embedded schemas `schemas/content/v1/{defs,manifest,definitions}.schema.json`. `tools/verify.ps1`: all steps passed, 642 tests, 0 failed (first run had one failure in `OllamaDialogueProviderTests.Default_client_refuses_connection_when_nothing_listens_on_loopback`, result Timeout instead of Unavailable, a loopback timing test in a project this task does not touch; the repeat run passed). Traceability validator: see the result line in the report of this pass.
- Schema layer (contracts §6): `ISchemaValidator` (no library type in the public API, architecture-tested), `CorvusSchemaValidator`, `SchemaCatalogue` (embedded resources, offline), `PortableSubsetLint` (checks the embedded schemas and typed-behaviour parameter schemas). Behaviour tests of the portable subset: `type`, `properties`, `required`, `additionalProperties`, `enum`, `const`, `pattern` through `$ref` into `$defs`, `minimum`, `maximum`, `minLength`, `maxLength`, `items`, `prefixItems`, `minItems`, `maxItems`, `uniqueItems`, `oneOf`, tolerance of `x-sf-*`, pointer and keyword mapping, deterministic order, no external `$ref` fetch, regex timeout as violation, fixed no-code-generation configuration.
- Reader and printer (contracts §5): UTF-8 without BOM, strict RFC 8259, duplicate names (also by escaping), NFC and lone surrogates, no `null`, number token grammar (integer part at most 2^53 − 1, at most 9 fractional digits, no exponent, no `-0`), every limit of §5.1 with its name in the message, depth 32; canonical print (sorted by UTF-8 bytes, two-space indent, escaping rules, decimals without trailing zeros, set arrays via a resolver). The round-trip property over generated input is task 2.11 and is not written.
- Packages (contracts §1, §2, §4.5): `IPackageSource` (directory, in-memory, sub-tree), discovery with nested-root rejection, path rules of §1 rule 7 (including case collisions and Windows reserved names), manifest model/schema/reader/writer, package digest, loader checks for links, extensions, entry points, integrity (size, SHA-256, unlisted and missing files, digest), engine range, capabilities, schema version (explicit set, no "greater or equal"), text resources (BOM, UTF-8, NFC, CRLF as format finding), duplicate definition ids, mystery and campaign shape, format check (`SFC-FILE-007`, error in `Release`).
- Dependencies and merge (§4.3, R17.4, R17.5): `DependencyResolver` (highest satisfying revision, declared `backward_compatible_since`, optional dependencies, DEP-001 to DEP-004, DEP-007, order-independent), `DefinitionMerger` and `IDefinitionMergeRule` (typed rule per kind, packages ordered by declared dependencies, otherwise REF-004 naming every definition).
- Typed behaviour (R21.1, R21.2): `BehaviourRegistry` with typed conditions, triggers and effects, closed parameter schemas, no scripting host, no delegates, no process execution; architecture tests scan the project's references and source for scripting, dynamic loading, network, process and file system use outside `PackageSources.cs`, and for hardcoded `stadensfall:` content identifiers.

**Limitations.** (1) Linux is not verified for the schema library and the new tests until CI runs after an Owner-authorised push. (2) The numeric limits stay provisional; they are exercised by tests at the boundary values but not tuned. (3) The definition envelope schema keeps the members of a definition open (`additionalProperties: true` on the definition item only) until kind-specific schemas exist (2.9 and the content tasks); it accepts a `gen:` identity in order to report it as `SFC-REF-006` rather than as a schema error. (4) Definition files are format-checked with all arrays treated as ordered. (5) No typed behaviour, capability or merge rule is registered by the engine, so no mechanic is invented; the tests use test-only registrations. (6) `Corvus.Text.Json` brings NodaTime 3.3.1 into `StadensFall.Content` while `StadensFall.Time` uses 3.3.7 (resolved to 3.3.7 wherever both are referenced; Content code does not use NodaTime).

**Clarifications applied to the contracts (for Owner confirmation, no status change).** (a) Resource path rule 7: segments are also rejected if they contain a character that is invalid in Windows file names (`< > : " | ? *`), so that a package behaves identically on both platforms; `:` also closes the drive-letter and alternate-data-stream cases. (b) `.gitattributes` now forces LF for `content/**`, `tests/fixtures/content/**` and `schemas/**` (`core.autocrlf=true` would otherwise change the bytes that integrity hashes cover). (c) `required_generator_version` stays rejected by schema version 1 until the generator task defines its syntax.

**Deferred (explicit in `tasks.md`).** Remaining items (a) to (e) of task 2.8, and: kind-specific schemas, `x-sf-*` semantics, `SFC-REF-005`, behaviour-capability cross-check, generation controls and the real validator: task 2.9. Property 4: task 2.11. Property 5: task 2.12. Content_Lock and `SFC-DEP-008`: task 2.18. Status cells are unchanged.
