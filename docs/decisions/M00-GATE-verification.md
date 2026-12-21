# M00-GATE: verification of the project foundation

Task 1.11 [M00-GATE]. Requirements: R1, R12 to R16; Appendix A (M00-GATE). Roadmap section 4.

**M00 is achieved (2026-12-22).** The Owner approved this record (section 12), F1 and F2 were fixed and verified before closure (section 7a), task 1.11 is ticked and M00 is `achieved` in both trackers.

## 1. Verified revision and environment

Note: the F1/F2 re-verification used a clean copy of 5079585 plus the corrected (then uncommitted) setup guide. The setup-guide fix will be in the commit that closes the gate.

| Item | Value |
| --- | --- |
| Revision | `507958504bfab2d64f7e6985134a319a131d994a` (short `5079585`, "Complete M00 work tasks 1.8 and 1.10"). `origin/main` equals this SHA (`git ls-remote`). |
| Date | 2026-12-21 (system date) |
| Fresh checkout | `git clone` of the local repository into `%TEMP%\sf-gate-m00`, then `git checkout 5079585...`. `git rev-parse HEAD` equals the SHA, `git status --porcelain` empty. No untracked files from the working copy leaked in. |
| OS | Microsoft Windows 11 Home 10.0.26300, x86_64 |
| .NET SDK | 10.0.405 (pinned by `global.json`) |
| Godot | 4.8.stable.mono.official.6b1d9928d (`Godot_v4.8-stable_mono_win64_console.exe`) |
| Ollama | 0.40.25, model `qwen2.5:0.5b`, endpoint `http://localhost:11434` |
| Hardware | See `docs/decisions/OD-08-provisional-performance-criteria.md` (Ryzen 7 5825U, about 15.4 GiB RAM, integrated GPU) |

## 2. Results per acceptance item

| # | Item (source) | Result | Evidence |
| --- | --- | --- | --- |
| 1 | Clean documented setup from a fresh checkout (roadmap §4, task 1.11) | **PASS (findings F1 and F2 resolved)** | Followed `docs/development-setup.md`. Build, tests, Godot import, export and the provider test all worked. Two documentation gaps (F1, F2) were found, fixed in the setup guide and re-verified from a clean copy of 5079585 plus the corrected setup guide (section 7a). |
| 2 | Successful build | **PASS** | `tools/verify.ps1`: locked restore ok (1.9 s), Release build 0 warnings and 0 errors (3.2 s). All 11 projects including `StadensFall.Godot`. |
| 3 | Automated core test | **PASS** | 158 passed, 0 failed, 0 skipped, 5 test assemblies. Listed per project: Core 6, Application 1, Dialogue 46, Persistence 22, Traceability 83 (158 total, equals the documented reference). |
| 4 | Fast command (1.7), local | **PASS** | `verify: all steps passed in 12,4s`, exit 0. NuGet packages were already cached on this machine, so this does not measure a cold restore. |
| 5 | Fast command (1.7) green in CI | **PASS** | See section 3. |
| 6 | Architecture test green | **PASS** | See section 4. |
| 7 | Traceability check retained (1.10) | **PASS** | `dotnet run --project tools/StadensFall.Traceability`: `Traceability: OK, no findings.`, exit 0. The 83 traceability tests passed inside the fast command. |
| 8 | Running minimal Godot scene | **PASS (finding F1 resolved)** | The setup guide now includes `dotnet build src/StadensFall.Godot` before the headless run. Following it literally on the clean copy: import exit 0, build exit 0, run printed `StadensFall.Godot: Core assembly = StadensFall.Core`, exit 0 (section 7a). |
| 9 | Working test desktop export | **PASS** | `--export-release "Windows Desktop"` exit 0. `StadensFall.exe` 104,797,696 bytes, folder 182.5 MB in 194 files. The exported exe ran headless: same output line, exit 0. |
| 10 | Basic local provider connection | **PASS (finding F2 resolved)** | The documented real-model command is now project-scoped and exits 0 on the clean copy: 1 passed, latency 2,324 ms, "Hello! How can I assist you today?" (section 7a). At the original gate run, the gated real-endpoint test passed against Ollama 0.40.25 and `qwen2.5:0.5b`. Response "Hello, how can I help you today?", latency 2,280 ms. An earlier solution-wide run in the same session gave 4,014 ms and "Hello, how can I assist you today?". Latencies are indicative, one machine, model load included in the first call. |
| 11 | Storage experiment | **PASS** | Persistence contract tests ran in the fast command for both implementations, 22 tests passed in the Persistence assembly. See section 5. |
| 12 | Technology decision record retained (1.2, 1.4, 1.5, 1.6) | **PASS** | See section 6. |
| 13 | Steering verification recorded (1.1) | **PASS** | Recorded in `docs/milestone-tracker.md`, "Task 1.1". Re-checked in the fresh checkout: `.kiro/steering/product.md` line 69 (no commit without explicit Owner instruction) and line 71 (trailer `Co-authored-by: Kiro <kiro@example.invalid>`, OD-01). `starter-spec.md` line 264 and roadmap §2.5 carry the same rules. |
| 14 | Owner approval: initial scope and material deviations | **APPROVED** | Section 12. |

## 3. CI evidence

Source for both runs: Owner-provided screenshots of the GitHub checks panel (not independently re-read by Kiro).

| Revision | Job | Runner | Duration | Result |
| --- | --- | --- | --- | --- |
| `d3d4a97` | Build, test and validate | ubuntu-24.04 | 30 s | passed |
| `5079585` (verified revision) | Build, test and validate | ubuntu-24.04 | 41 s | passed |

CI runs `./tools/verify.ps1`, the same command as step 4 above.

## 4. Architecture tests (all passed in the fast command)

- `StadensFall.Core.Tests.ArchitectureTests`: `Core_has_no_forbidden_references`, `Application_has_no_forbidden_references`, `Core_does_not_reference_Application`, `Detector_flags_a_forbidden_name`.
- `StadensFall.Dialogue.Tests.DialogueArchitectureTests`: `Core_and_Application_do_not_reference_HTTP_or_Dialogue`, `Dialogue_references_no_third_party_provider_SDK`, `Dialogue_references_Application_and_HttpClient`.
- `StadensFall.Persistence.Tests.PersistenceArchitectureTests`: `Persistence_references_SQLite`, `Core_and_Application_do_not_reference_SQLite_or_Persistence`.

## 5. Storage experiment (contract tests, run against both implementations)

`SqliteSnapshotStoreTests` and `FileSnapshotStoreTests`, each with: `Empty_store_lists_nothing_and_has_no_latest`, `Write_then_restore_round_trips_exactly`, `Snapshot_survives_a_new_store_instance`, `Multiple_snapshots_can_be_listed_and_an_older_one_restored`, `Failure_at_every_mid_write_stage_keeps_the_previous_snapshot_and_shows_nothing_partial`, `Failure_on_the_very_first_write_leaves_the_store_empty`, `Schema_version_is_stored_and_checked`, `Unknown_snapshot_id_is_reported`, `Damaged_payload_is_reported_and_other_snapshots_stay_readable`, `Property_any_toy_state_round_trips`. All passed.

## 6. Decision records

| Record | Stated status | Consistent with the approved scope? |
| --- | --- | --- |
| `OD-01-kiro-attribution.md` | Approved by Owner (option A) | Yes. The trailer matches steering. |
| `OD-03-toolchain.md` | Verified, follows proposals, no deviation | Yes. Not claimed as more than a toolchain verification. |
| `OD-04-OD-05-direction.md` | Direction recorded, no deviation. OD-04 final at M03 (M03-W01, M03-W05). OD-05 final at 2.1. | Yes. Neither is called final. |
| `OD-06-large-binary-strategy.md` | Approved by Owner. Review at task 5.3. | Yes. |
| `OD-07-provider-interface-direction.md` | Direction recorded. Model and runtime choice stays OPEN until M02. | Yes. |
| `OD-08-provisional-performance-criteria.md` | Provisional, no targets. Thresholds open until M02-GATE and M04-W06. | Yes. |
| `M00-W05-baseline-review.md` | Baseline review with Owner confirmation of OD-02 and C-05 | Yes. |
| `docs/model-register.md` | Present. Lists `qwen2.5:0.5b` (Apache-2.0) and Ollama 0.40.25 (MIT) as spike entries only. No weights in the repository (`git ls-files` found no model files). | Yes. |

## 7. Findings

- **F1 (setup doc gap, moderate). RESOLVED 2026-12-22, see section 7a.** The documented Godot sequence (`--import --quit`, then the headless run) does not build the C# assembly. On the fresh checkout the run printed `ERROR: Cannot instantiate C# script because the associated class could not be found. Script: 'res://Main.cs'.` The fast command builds Release, and Godot loads the Debug assembly. The Godot process then did not quit and stayed running until it was stopped by hand. After `dotnet build src/StadensFall.Godot` (Debug) the same run worked and exited 0. The "Open in the editor" row mentions building, but the command block does not. **Proposed remediation:** add `dotnet build src/StadensFall.Godot` before the headless run in `docs/development-setup.md`. Applied after the Owner required it before gate closure.
- **F2 (setup doc gap, minor). RESOLVED 2026-12-22, see section 7a.** The solution-wide real-model command in "Real-model suites (separate)" passes the test (1 passed) but exits with code 8, because the four other test assemblies match no test ("Zero tests ran", Microsoft.Testing.Platform exit code 8). The `--project tests/StadensFall.Dialogue.Tests` form from the "Dialogue provider spike" section exits 0. **Proposed remediation:** prefer the `--project` form in the real-model section, or document the exit code. Applied (both) after the Owner required it before gate closure.
- **F3 (observation).** The fast command ran with a warm NuGet cache. A cold-cache restore is not demonstrated locally. CI (clean runner, cache keyed on lock files) covers it.
- **F4 (observation).** The working copy of the repository had one uncommitted change at gate time (`tasks.md`, task 1.11 marked in progress, plus the untracked `tasks.meta.json`). It is outside the verified revision, which was checked out clean.
- My first attempts to run Godot and the exported exe through a wrapper script produced no result because of how that wrapper passed arguments. This was a tooling error in this verification and is not a defect of the project. The documented commands were then run through the same wrapper with quoting fixed.

No required item failed.

## 7a. Resolution of F1 and F2 (2026-12-22)

**Changes to `docs/development-setup.md`** (uncommitted at the time of this verification):

- F1, Godot command block: `dotnet build src/StadensFall.Godot` added between the import and the headless run, with the comment that this builds Debug, the configuration Godot loads, and that without it Godot cannot instantiate `Main.cs` and the process does not exit (the fast command builds Release). The export block now states that export does not need this build because Godot export runs `dotnet publish` itself. The note that the output folder must be created first is kept.
- F2, "Real-model suites (separate)": the solution-wide command was replaced by `dotnet test --project tests/StadensFall.Dialogue.Tests --filter-trait "Category=LocalInference"`, with a note that the solution-wide filter exits 8 because the other test assemblies match no test (Microsoft.Testing.Platform "zero tests ran"). The cross-reference in "Dialogue provider spike" now says it is the same project-scoped command and warns against the solution-wide form.
- No other changes to the setup guide.

**Verified checkout:** a clean copy of 5079585 plus the corrected setup guide. The local repository was cloned into a new folder `%TEMP%\sf-gate-m00-fixA-<timestamp>`, and `507958504bfab2d64f7e6985134a319a131d994a` was checked out. `git rev-parse HEAD` matched the SHA, and `git status --porcelain` was empty. Only the corrected `docs/development-setup.md` was then copied in from the working copy, after which the status was ` M docs/development-setup.md` and nothing else. No Godot Debug assembly existed before the steps. The documented commands were run literally, with no extra steps, using `C:\Program Files\Godot_v4.8\Godot_v4.8-stable_mono_win64_console.exe`. Every Godot and exe call ran under a timeout-and-kill safeguard (none fired).

| Step (as documented) | Exit code | Key output |
| --- | --- | --- |
| `& $godot --headless --path src/StadensFall.Godot --import --quit` | 0 | `[ DONE ] loading_editor_layout` |
| `dotnet build src/StadensFall.Godot` | 0 | `Build succeeded. 0 Warning(s) 0 Error(s)` |
| `& $godot --headless --path src/StadensFall.Godot -- --quit-after-ready` | 0 | `StadensFall.Godot: Core assembly = StadensFall.Core` |
| `ni -ItemType Directory exports/windows -Force`, then `& $godot --headless --path src/StadensFall.Godot --export-release 'Windows Desktop' '../../exports/windows/StadensFall.exe'` | 0 | `[ DONE ] savepack`. `StadensFall.exe` 104,797,696 bytes, 194 files, 182.5 MB. |
| `& exports/windows/StadensFall.exe --headless -- --quit-after-ready` | 0 | `StadensFall.Godot: Core assembly = StadensFall.Core` |
| `$env:STADENSFALL_RUN_LOCAL_INFERENCE = "1"`, then `dotnet test --project tests/StadensFall.Dialogue.Tests --filter-trait "Category=LocalInference"` (Ollama 0.40.25, `qwen2.5:0.5b`, `http://localhost:11434`) | 0 | `Test run summary: Passed! total: 1 failed: 0 succeeded: 1 skipped: 0`. Result file: `latency_ms=2324 (indicative, one machine) text=Hello! How can I assist you today?` |

Supporting checks:

- Export without the prior build: a second clean copy (`sf-gate-m00-fixB-<timestamp>`, same SHA plus the corrected guide) ran only the import and export steps. Export exit 0, the same 194-file output, and the exported exe ran with exit 0 and the expected line. This confirms the statement in the export block.
- The solution-wide note: `dotnet test --solution StadensFall.slnx --filter-trait "Category=LocalInference"` on the clean copy reported `Zero tests ran` and `Exit code: 8` for the Core, Application, Persistence and Traceability test assemblies, and the overall exit was 8.
- Harness note: one earlier attempt passed `'Windows Desktop'` through `Start-Process -ArgumentList` without quoting, so Godot reported `Invalid export preset name: Windows.` That was a fault in the verification harness (Windows PowerShell 5.1 does not quote array elements that contain spaces) and not in the guide. It was fixed and the full sequence was rerun from a new clean copy, with the results above.
- Clean-up: all clones and temp outputs were removed. Afterwards no `Godot`, `StadensFall` or `dotnet` process was running.

## 8. Regression

None. M00 is the first milestone, so there are no earlier achieved milestones to re-run.

## 9. Known limitations (carried over from tasks 1.3 to 1.10)

- Godot runs are headless only. No windowed or GPU check was made. Export and run are Windows x86_64 only.
- Native SQLite inside the Godot export is not verified (the persistence spike is not part of the Godot host).
- Persistence failures are simulated, not process kills or power loss. Single writer. No throughput benchmark. Spike code is not production persistence.
- Ollama connectivity only: no streaming, structured output, interpret/realise split or quality evaluation. One machine, Windows only. `qwen2.5:0.5b` is not a candidate dialogue model.
- Content validation is a placeholder until task 2.9. CI does not cover the Godot editor, export or the real-model suite.
- Performance criteria are provisional, with no targets and no benchmarks (OD-08).
- The traceability validator checks structure and ordering, not the content correctness of tasks or requirement references.
- CI results are taken from Owner screenshots.
- The asset provenance register is not applicable yet (no assets). The model register covers the spike model and runtime.

## 10. Cross-cutting duties (roadmap §22.3, gate convention item g)

| Duty | State |
| --- | --- |
| Automated tests, content validation, regression checks | Done. Fast command and CI. Content validation is a placeholder until 2.9. |
| Decisions reviewed against steering and design documents | Done. Section 6. No decision claims more than was approved. |
| Setup and reusable-interface documentation | Done for the milestone. F1 and F2 are resolved (section 7a). `docs/development-setup.md` covers the toolchain, projects and `IDialogueProvider`, `ISnapshotStore`. |
| Asset and catalogue provenance register | Asset register: not applicable (no assets before M04). Model register: current. |
| Multi-case history and expansion plan | Not applicable (no story approved). |
| Measured performance problems | None observed. The only measurements are indicative (fast command 12.4 s, one inference call 2.3 to 4.0 s). No speculative optimisation was done. |
| Blind testing of mysteries | Not applicable (the gate does not name it). |

## 11. Deviations from proposed technology

| Item | Material? | Reasoning |
| --- | --- | --- |
| Godot 4.8 stable .NET, C#, net10.0 | No | These are the proposals. OD-03 verified them. |
| .NET SDK 10.0.405 with `rollForward: latestFeature` | No | A pin of the proposed toolchain. |
| SQLite (`Microsoft.Data.Sqlite` 10.0.16) as save storage direction | No | As proposed (TA §10.1). Final decision at M03. |
| UTF-8 JSON plus schema as content direction | No | As proposed. Final confirmation at 2.1. |
| Ollama candidate behind `IDialogueProvider` | No | As proposed. OD-07 stays open until M02. |
| Microsoft.Testing.Platform runner, xunit.v3 4.0.4, CsCheck 5.0.2 | No | Concrete choices within the proposal "a .NET test framework and a property-testing library". The platform opt-in is required by xunit.v3 on the .NET 10 SDK. Test-only. |
| NuGet lock files and locked restore | No | Strengthens reproducibility (R15.1). |
| CI on `ubuntu-24.04` (verify.ps1 under pwsh) | No | Hosted runner choice. Primary platform for play is Windows. The Godot export is not in CI. |
| Extra `StadensFall.Godot.sln` beside `project.godot` | No | Godot export requires it. The root `StadensFall.slnx` remains the main solution. |
| Additional projects `StadensFall.Dialogue` and `StadensFall.Persistence` | No | Infrastructure projects as the layering requires, guarded by architecture tests. |

Kiro's assessment: no material deviation. The Owner decides.

## 12. Owner approval

The Owner was asked to decide the following. Decisions recorded 2026-12-22.

1. **Initial development scope.** Approved: M01 to M15 according to the approved task plan (`tasks.md`). M16 remains unapproved.
2. **Deviations from proposed technology.** Approved: the technology choices and minor implementation decisions in section 11.
3. **Known limitations.** Approved: all known limitations in section 9 are accepted.
4. **Documentation edits F1 and F2.** The Owner required them to be fixed before the gate closes. Done: see section 7a.

The gate was closed on 2026-12-22: task 1.11 is ticked and M00 is `achieved` in both trackers (procedure: `docs/milestone-tracker.md`, "How to update"). This record authorises no commit, push or tag.
