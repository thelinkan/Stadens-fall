# Milestone tracker

This file is the Milestone_Tracker of the master spec. Task definitions, order and prerequisites live in `.kiro/specs/stadens-fall/tasks.md` and are referenced here, not duplicated (R5.3). Status values: not started, in progress, achieved.

## Milestones

| Milestone | Gate task | Predecessors | Status | Evidence |
| --- | --- | --- | --- | --- |
| M00 | see tasks.md | none | in progress | See "Verification evidence" below |

Rows for M01 to M15 are added when the tracker is completed by the later M00 tasks (see tasks.md, tasks 1.2 to 1.10).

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
