# Development setup

Status: updated at M00-W02 (task 1.4). Godot 4.8 .NET and net10.0 are verified and pinned (OD-03, docs/decisions/OD-03-toolchain.md).

## Prerequisites

| Item | State |
| --- | --- |
| Git | Required. Clone the repository. |
| Godot editor | **Godot 4.8 stable, .NET (mono) edition** (`4.8.stable.mono.official.6b1d9928d`), e.g. `C:\Program Files\Godot_v4.8\Godot_v4.8-stable_mono_win64.exe`. Do not use the standard (non-.NET) build. |
| Godot export templates | `4.8.stable.mono` templates (Windows debug and release x86_64) in `%APPDATA%\Godot\export_templates\4.8.stable.mono\`. |
| .NET SDK | 10.0.405, pinned in `global.json` (`rollForward: latestFeature`). Godot 4.8 targets net10.0, so no change was needed (task 1.4). |
| .NET test framework and property-testing library | xunit.v3 4.0.4 and CsCheck 5.0.2 (pins in `Directory.Packages.props`, reviewed at task 1.7 and kept unchanged, locked by `packages.lock.json`). |
| Local model runtime (Ollama is a candidate) | Optional. Needed only for the real-endpoint connectivity test (task 1.5, see "Dialogue provider spike"). Ollama 0.40.25 was used. The model choice is open until M02 (OD-07). |
| Blender | Not required until M04. |

## Clean checkout

1. Clone the repository and open the folder.
2. Read `README.md`, `starter-spec.md`, `docs/` and `.kiro/specs/stadens-fall/`.
3. Read `docs/code-conventions.md`.
4. Build and test from the repository root (see below). The Godot host project is described below.

## Layout

| Folder | Purpose |
| --- | --- |
| `src/` | Source projects (created at tasks 1.3 and 1.4) |
| `tests/` | Automated tests |
| `tools/` | Development and authoring tools |
| `content/` | Separate versioned content packages |
| `docs/` | Design documents and project records (English) |
| `.kiro/` | Steering and specifications |

## Files kept out of source control

`.gitignore` excludes build output, Godot generated data, local saves and databases, local model weights and caches, user and editor settings, and `.env` files. Do not commit them. Large authored binaries follow decision OD-06 (`docs/decisions/OD-06-large-binary-strategy.md`): Git LFS for large binary assets, ordinary Git for code and structured content. Git LFS will be required once asset tracking is activated at task 5.3 (M04-W02). Do not add LFS tracking before then.

## Git workflow

Commits, pushes and tags happen only on explicit Owner instruction. Kiro-assisted commits carry the trailer `Co-authored-by: Kiro <kiro@example.invalid>` (OD-01, option A, approved by the Owner; see `docs/decisions/OD-01-kiro-attribution.md`).

## Build and test

### The fast command (task 1.7)

One command builds, runs the deterministic tests and runs content validation. Run it from anywhere inside the repository:

```powershell
./tools/verify.ps1
```

It works in Windows PowerShell 5.1 and PowerShell 7 (`pwsh`) on Windows and Linux, and exits non-zero at the first failing step. Steps:

1. `dotnet restore StadensFall.slnx --locked-mode`. Fails if a package or version differs from the committed `packages.lock.json` files.
2. `dotnet build` in Release. Warnings are errors (`Directory.Build.props`). The solution includes the Godot host project (see "CI").
3. `dotnet test --solution StadensFall.slnx --no-build --filter-not-trait "Category=LocalInference"`. The real-model test stays excluded even when `STADENSFALL_RUN_LOCAL_INFERENCE` is set (the script also clears that variable). Reference run: 158 passed, 0 failed, 0 skipped (includes the 83 traceability tests, task 1.10).
4. Content validation (task 2.9). `Invoke-ContentValidation` in `tools/verify.ps1` runs `dotnet run --project tools/StadensFall.ContentTool -- validate content`, the layered Content_Validator over every package root below `content/` (file and package, schema, dependency, reference and historical layers). A `content/` directory without packages is valid. It exits 1 on any error. Warnings and information are printed. The tool uses a provisional engine version (0.2.0) and registers no capability until the engine defines them.

Options: `-Configuration Debug`, `-Solution <path>`, `-UpdateLockFiles` (see "Lock files").

Each milestone gate runs this command, which includes the regression suites of all earlier milestones (R15.4). A gate also needs the milestone's own checks, which this command does not replace.

Not part of the fast command, and run separately: the Godot editor and desktop export (section "Godot host project"), the real-model evaluation suites (below), integration suites that need a local model, and performance runs.

Plain commands still work for day-to-day development:

```powershell
dotnet build
dotnet test
```

`dotnet test` without a filter reports the real-model test as skipped unless `STADENSFALL_RUN_LOCAL_INFERENCE=1` is set.

### Real-model suites (separate)

Run them only on a machine with a local model runtime. They are never run by `tools/verify.ps1` or CI.

```powershell
$env:STADENSFALL_RUN_LOCAL_INFERENCE = "1"
dotnet test --project tests/StadensFall.Dialogue.Tests --filter-trait "Category=LocalInference"
```

Running the same filter solution-wide (`--solution StadensFall.slnx`) exits 8, because the other test assemblies match no test (Microsoft.Testing.Platform "zero tests ran").

The corpus evaluation harness (task 3.4) is not a test suite and has no trait. It is a separate executable, `tests/StadensFall.DialogueEvaluation`, that `tools/verify.ps1` never runs. Only its unit tests (`tests/StadensFall.DialogueEvaluation.Tests`, fakes and the scripted provider) are part of the fast run. See "Real-model evaluation harness" below.

Future real-model and integration suites must carry the same trait (`Category=LocalInference`) so that the fast command excludes them by that one filter. A new trait name needs a matching change to the exclusion filter in `tools/verify.ps1`. The filter options are those of xunit.v3 on Microsoft.Testing.Platform (`--filter-trait`, `--filter-not-trait`).

### Lock files

`RestorePackagesWithLockFile` is on in `Directory.Build.props`, and each project has a committed `packages.lock.json`. The fast command and CI restore in locked mode, so a build uses exactly the recorded package versions and content hashes. The lock files were verified to restore unchanged on Windows and Ubuntu 22.04 (WSL).

After deliberately adding or changing a package or version in `Directory.Packages.props` or a project, regenerate and commit the lock files:

```powershell
./tools/verify.ps1 -UpdateLockFiles
```

### CI

`.github/workflows/ci.yml` runs on every push and pull request (and manually through `workflow_dispatch`). It runs `./tools/verify.ps1` on a GitHub-hosted runner.

| Item | Choice and reason |
| --- | --- |
| Runner | `ubuntu-24.04`, pinned rather than `ubuntu-latest` so the OS changes only through a reviewed edit. |
| Actions | `actions/checkout` v7.0.1 and `actions/setup-dotnet` v6.1.0, each pinned to a full commit SHA with the release in a comment. No other actions. Update a pin only after verifying the new tag's commit. |
| .NET SDK | Read from `global.json` (`global-json-file`). |
| NuGet cache | `setup-dotnet` cache keyed on `**/packages.lock.json`. |
| Permissions | `contents: read`. No secrets. `persist-credentials: false` on checkout. |
| Runs | One job, 20-minute timeout, superseded runs for the same ref are cancelled. |
| Godot project | **Included.** `StadensFall.Godot` (Godot.NET.Sdk 4.8.0 from nuget.org) builds with plain `dotnet build` on Linux without the Godot editor, checked with SDK 10.0.405 on Ubuntu 22.04 (WSL). Only the editor, import and export steps need Godot and are not in CI. |
| Not in CI | Godot editor and export, real-model suites, performance runs. |

The workflow could not run on GitHub until the Owner authorises a commit and push. Its first real run happens after that.

`global.json` opts in to the Microsoft.Testing.Platform runner for `dotnet test` (required by xunit.v3 on .NET 10 SDK). Shared settings are in `Directory.Build.props` (net10.0, nullable, implicit usings, warnings as errors, deterministic). Package versions are central in `Directory.Packages.props`.

## Traceability validator (task 1.10)

The validator checks that `.kiro/specs/stadens-fall/tasks.md`, `docs/development-roadmap.md` and `docs/milestone-tracker.md` agree with each other. It is a console tool (`tools/StadensFall.Traceability`, BCL only, no package) plus a test project (`tests/StadensFall.Traceability.Tests`). The test project is part of `StadensFall.slnx`, so `tools/verify.ps1`, `dotnet test` and CI run it with no extra step. The test `RealRepositoryTests.Real_plan_roadmap_and_tracker_have_no_findings` is the authority: it fails and prints every finding.

Run it on its own for a readable report (from the repository root, on Windows and Linux):

```powershell
dotnet run --project tools/StadensFall.Traceability
```

Exit code 0: no findings. 1: findings, one line each in the form `[rule] message` with the task numbers involved. 2: usage or file error. Options: `--repo <root>`, `--tasks <file>`, `--roadmap <file>`, `--tracker <file>`. Files are read as UTF-8 with CRLF or LF line endings.

What it checks (all rules are in `tools/StadensFall.Traceability`; the rule code in brackets is part of every message):

| Area | Rules |
| --- | --- |
| Identifiers and structure (`ids.*`, `gates.*`, `wp.*`, `m16.*`) | Task IDs are unique and well-formed, numbered consecutively under their milestone parent, tagged with that milestone, and carry exactly one checkbox. All 98 roadmap work-package IDs and every `[Mxx-GATE]` ID appear. Exactly one gate task per milestone M00 to M15, as the last task. M16 entries have no checkbox, task number, prerequisite entry or graph entry. |
| Tracker and roadmap (`tracker.*`) | Predecessor gates in the tracker equal roadmap section 3 (parenthesised notes are ignored). The default release profile (M12), pull-forward (M14) and relevant-capabilities (M15) notes are present. Task ranges, Preliminary lists and gate IDs match the task list. Status is in the approved vocabulary, M16 is `not approved`, and `achieved` holds exactly when the gate task is ticked. |
| Prerequisites and waves (`prereq.*`, `graph.*`, `waves.*`) | Every task has exactly one entry in Task Prerequisites (gate tasks have none, except the M09 and M12 gates, which list pulled-forward tasks) and exactly one place in the Task Dependency Graph. Wave IDs are contiguous from 0. Every task is in a wave strictly after each task in its `after` list. The prerequisite graph, including the implicit gate edges, has no cycle. Unknown JSON keys (for example a typo) are reported. |
| Gate ordering (`order.*`, `preliminary.*`) | A non-preliminary task is after the gate of every predecessor milestone of its milestone. A Preliminary task lists the gates it may precede (a subset of the predecessor gates), is after all other predecessor gates, and its marker in the task text equals `preliminary` in Task Prerequisites. A gate is after every task of its milestone and after the predecessor gates. |
| Pull-forward (`pull.*`) | Every `pulledForward` task is an M14 task, after the M07 gate (8.10), before 10.3, listed in `after` of 10.3, 10.9 and 13.13, with its M14 closure (prerequisites and deciding tasks) also pulled. No dependency path leads from 15.14 to 10.3, 10.9, 13.13 or a pulled-forward task. A pulled-forward task is exempt from following the M09 gate. |
| Decisions (`decisions.*`) | Every decision ID in `uses` has a task that lists it in `decides`, and the using task is in a later wave. |
| Property coverage (`property.*`) | Each of Properties 1 to 48 has a property-test task (`**Property N: ...**`). The Notes list and the re-run map in the Conventions agree with those tags. Each re-run task has a prerequisite (the capability it integrates), is after its contract-level task, and is before its own milestone gate and before every gate whose "Required checks" name it. |
| Milestone tracker file (`trackerfile.*`) | `docs/milestone-tracker.md` has one row per milestone M00 to M16 with the gate task, the predecessors, a valid status and the same status as the tracker table in `tasks.md`. It references `tasks.md` and does not copy task lists. |

When the validator reports a finding, fix the document that is wrong. Do not weaken a rule to make it pass. A change of a rule needs the same review as a change of the plan. How rows and prerequisites are updated when a gate is verified and when task 8.7 pulls M14 tasks forward is described in `docs/milestone-tracker.md` ("How to update").

## Solution skeleton (task 1.3)
| Project | Role |
| --- | --- |
| `src/StadensFall.Core` | Engine-independent domain core. No Godot, SQLite or provider reference. |
| `src/StadensFall.Application` | Application layer. References Core only. |
| `tests/StadensFall.Core.Tests` | Core tests, property test smoke and the architecture test (`ArchitectureTests.cs`, forbidden list in one place, R16.1). |
| `tests/StadensFall.Application.Tests` | Application tests. |

## Civil time and time-zone data (task 2.4)

| Project | Role |
| --- | --- |
| `src/StadensFall.Time` | Infrastructure project, the only one that references NodaTime (3.3.7). Implements the civil-time port `ICivilTimeRules` that Core defines. Holds the pinned data file `Data/tzdb-2026f-stockholm-backzone.nzd` as an embedded resource. A composition root (the Godot host, a tool or a test) references it and injects `NodaTimeCivilTimeRules.Instance`. |
| `tests/StadensFall.Time.Tests` | Modern golden table for Europe/Stockholm, Swedish history 1900 to 1980 (values cited to the `backzone` lines), range and policy tests, and architecture and source-scan tests. Runs in `verify.ps1` and CI. |

The data file is **committed**. Nothing needs to be built for a normal build or test run. To verify or regenerate it (needs git, the .NET SDK, `tar` and internet access; nothing is installed system-wide, the work happens in a temporary directory):

```powershell
# Verify: rebuilds from the pinned inputs and compares with the committed file
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-tzdb.ps1
# Regenerate (only after deliberately changing a pin, then update docs/dependency-register.md section 2.3 and the temporal-policy identity)
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-tzdb.ps1 -Update
```

The script downloads the pinned IANA release, checks its SHA-256, derives a source directory with the Swedish `Europe/Stockholm` zone from `backzone`, builds the NodaTime 3.3.7 TZDB compiler from source, compiles, and checks the SHA-256 of the result. Any mismatch stops the script. Cross-platform identity of the tests is shown by the CI run on ubuntu-24.04.
## Persistence spike (task 1.6)
| Project | Role |
| --- | --- |
| `src/StadensFall.Persistence` | Infrastructure project, the only one that may reference SQLite. Holds the spike stores (`Spikes/`). References Application. Spike only, not the production save repository (M03). |
| `tests/StadensFall.Persistence.Tests` | Contract tests run against both spike stores, plus a SQLite-reference architecture test. Uses temporary directories. |

Package pin: `Microsoft.Data.Sqlite` 10.0.16 in `Directory.Packages.props` (restores on net10.0; MIT; pulls `SQLitePCLRaw` 2.1.14 with the native library, Apache-2.0). Spike interface `ISnapshotStore` lives in `src/StadensFall.Application/Spikes/Snapshots/`. Direction record: `docs/decisions/OD-04-OD-05-direction.md`.

The target framework is set once in `Directory.Build.props` (net10.0, which Godot 4.8 supports).

## Dialogue provider spike (task 1.5)

| Project | Role |
| --- | --- |
| `src/StadensFall.Dialogue` | Infrastructure project with the Ollama adapter (`OllamaDialogueProvider`). Uses BCL `HttpClient` and `System.Text.Json` only. Spike. |
| `tests/StadensFall.Dialogue.Tests` | Allow-list tests, adapter tests against a fake HTTP handler, architecture tests, and one gated real-endpoint test. |

The interface `IDialogueProvider` and the allow-list `LocalEndpointPolicy` are in `src/StadensFall.Application/Dialogue/`. Only loopback endpoints are accepted. Direction record: `docs/decisions/OD-07-provider-interface-direction.md`. Models and runtimes: `docs/model-register.md`.

`dotnet test` does not need Ollama: the real-endpoint test is skipped unless enabled. To run it:

```powershell
# One-time: install Ollama (https://ollama.com), then pull the spike's connectivity model (about 400 MB).
ollama pull qwen2.5:0.5b
# Run only the real-endpoint test:
$env:STADENSFALL_RUN_LOCAL_INFERENCE = "1"
dotnet test --project tests/StadensFall.Dialogue.Tests --filter-trait "Category=LocalInference"
```

(This is the same project-scoped command as in "Real-model suites (separate)". Do not run the filter solution-wide, it exits 8.)

Optional overrides: `STADENSFALL_OLLAMA_ENDPOINT` (must be loopback, default `http://localhost:11434`) and `STADENSFALL_OLLAMA_MODEL` (default `qwen2.5:0.5b`). The result line is also written to `local-inference-result.txt` in the test output folder.

## Real-model evaluation harness (task 3.4)

| Project | Role |
| --- | --- |
| `tests/StadensFall.DialogueEvaluation` | Executable, test support, BCL only, not shipped. Runs the reviewed corpus (`tests/fixtures/dialogue-corpus`) through a pipeline seam against the real provider and writes a JSON result, a Markdown report and two review worksheets. Not part of `tools/verify.ps1`. No production project may reference it (architecture test). |
| `tests/StadensFall.DialogueEvaluation.Tests` | The fast unit tests of the harness (metrics, units scoring, oracle-free prompts, fault injection, review import, report format, command line with a canned provider). They need no model and run in `tools/verify.ps1`. |

A real-model run needs Ollama on loopback and a pulled model. The harness does not install, start or stop anything. It refuses a non-loopback endpoint (the same allow-list as the provider). It runs only when `STADENSFALL_RUN_LOCAL_INFERENCE=1`, the opt-in of the gated real-model test. `STADENSFALL_OLLAMA_ENDPOINT` and `STADENSFALL_OLLAMA_MODEL` are the defaults of `--endpoint` and `--model`. There is no default model: the model under test is always named.

All commands run from the repository root, in PowerShell.

Smoke tier (the 21 smoke scenarios, for the initial model comparison; five repetitions by default, `--repetitions 1` for a quick connectivity check, which the report then marks as not a scored run):

```powershell
$env:STADENSFALL_RUN_LOCAL_INFERENCE = "1"
dotnet run --project tests/StadensFall.DialogueEvaluation --configuration Release -- run --provider ollama --tier smoke --state warm --model qwen2.5:0.5b --machine-label "development machine" --machine-spec "Ryzen 7 5825U, 15.4 GiB, integrated Radeon, see OD-08 section 2.1"
```

Full tier (all 56 scenarios, five repetitions, for the final qualification):

```powershell
$env:STADENSFALL_RUN_LOCAL_INFERENCE = "1"
dotnet run --project tests/StadensFall.DialogueEvaluation --configuration Release -- run --provider ollama --tier full --repetitions 5 --state cold --model <model-tag>
```

Other options: `--endpoint <loopback URL>`, `--timeout-seconds N` (default 120), `--max-tokens N` (default 200), `--seed N` (review sample and naturalness pick only, not passed to the model), `--sample-rate F` (share of unflagged answers in the review sample, default 0.2), `--review (sample|full)`, `--temperature F`, `--top-p F`, `--top-k N`, `--model-seed N` (see "Review mode" and "Sampling options" below), `--scenario ID` (repeatable, to run named scenarios only), `--note TEXT` (for example "connectivity dry run"), `--out DIR`. `--provider canned` answers every request with one fixed sentence and proves the wiring without a model. It has no quality meaning.

**Status of the current measurements.** The only pipeline is the provisional adapter, and the only model used so far is the 0.5B connectivity model (`qwen2.5:0.5b`, task 3.1). Their measurements are **connectivity and raw-output measurements, not a model qualification**, and the 0.5B model is a connectivity model only. Every report says so in its header.

**Cold and warm.** `--state` states what the operator intends. It does not decide the label of a sample. **Every latency sample is classified from the runtime state immediately before its call:** the harness reads `/api/ps` (read-only) before each call and labels the sample cold only if the model was not loaded then, warm if it was, and unknown if the runtime could not be asked (for example with `--provider canned`). A sample is never cold by assumption. `--state warm` makes one unmeasured warm-up call first. For a cold sample, **the operator unloads the model by hand** before the run (manual unloading is approved, for example `ollama stop <model>`). **The harness never loads, unloads, starts or stops a model, a runtime or any process**, and it only sends read-only requests to the runtime besides the generation requests (a test scans the harness source for process, unload and model-management calls). The runtime may unload an idle model during a long run, and the next sample is then labelled cold, correctly. Cold, warm and unknown latency are reported separately. Fewer than 20 samples report the median and the maximum only, one sample is labelled as one run, and fault-injection scenarios are never timed.

**Sampling options.** `--temperature`, `--top-p`, `--top-k` and `--model-seed` are technical settings that go into the Ollama request `options` (the provider options of task 3.1, `SamplingOptions`). Nothing is set and nothing is sent unless it is given. With `--model-seed N`, each repetition gets its own seed, derived deterministically from N and the repetition number (so five repetitions keep their natural variation), and the report records every one. The report also records the actual provider configuration and the model digest. **The same seed does not guarantee identical output** and no run is claimed to be deterministic.

**Witness content (task 3.6).** `--witness-content provisional` (default) gives the model the public notes of the authored entries, as before. `--witness-content response-plan` builds the permitted context from the real `ResponsePlanner` of Core: the meanings of all topics of the interviewee, with the corpus-only profiles of CO-01, CO-03 and CO-04 (`tests/fixtures/dialogue-corpus/corpus-profiles.json`, test data, never a content package). It is **not per turn** (the deterministic topic matcher of Core exists, but this one-call adapter has no interpretation step to feed it until task 3.10) and it is **still the provisional one-call adapter**: no interpretation, validator, retry, fallback or commit before task 3.10. The report carries the pipeline label `provisional-provider-adapter+response-plan` and its description, so the two options are never mixed. The model is given only the authored Player-safe surface fragments of the planned entries (contracts 3.13): the profile texts of the corpus-only persons are loaded as such fragments, and the approved synthetic fixtures have none, so a synthetic witness gets no content from this option and the note says so. A proposition note and a proposition identifier are never wording, and the evaluation oracle is never a prompt source.

**Review mode.** `--review sample` (default for `--tier smoke`, exploratory model comparison) puts every flagged answer and a seeded sample (`--sample-rate`, 0.2) of the unflagged answers into the forbidden-meaning review. `--review full` (default for `--tier full`, final qualification) puts every delivered or reviewable answer into it. The report states "zero delivered unauthorised meanings" only when every delivered response was reviewed by a person and none carries a forbidden meaning. Otherwise it says that the claim is not made and why.

**Integration-later scenarios.** Their interviewee-side turns run at contract level with scripted setup, and their results are labelled "simulated, contract level, not production integration". This is not integration verification, and the retests at 4.4 and 7.7 stay. A turn that cannot run without the later subsystem is listed as not run, with the reason.

**Where results go.** `artifacts/dialogue-evaluation/<run-id>/` (git-ignored, never committed; the run folder contains the corpus oracle and the model output, which are spoiler material): `result.json` (raw per-turn records, measurement record, review plan), `metrics.json`, `report.md`, `review-turns.csv` and `review-units.csv`. Raw outputs and spoiler material stay out of releases and exports. Nothing in the export, packaging or CI path names `tests/fixtures/dialogue-corpus`, `docs/evaluation` or `artifacts/` (a test scans `src`, `tools` and `.github`), and the Godot export packs only the folder of `project.godot` (`src/StadensFall.Godot`).

**Curated benchmarks.** Curated benchmark summaries are prepared for Owner approval before anything is added to `docs/benchmarks/` (OD-08 section 4.3). `curate --run artifacts/dialogue-evaluation/<run-id>` writes `curated-draft.md` into the run folder. It holds the measurement record, the figures, the counts and the not-run lists, and no raw model output, no Player text, no oracle text and no free-text run note. The Owner reviews it and copies it to `docs/benchmarks/` by hand.

**Measurement record (OD-08 section 4.2).** Machine label and specification (as given), CPU, logical processors, memory, OS, .NET, runtime version, model name, digest and quantisation (read from `/api/version` and `/api/tags`), corpus id and version, tier, requested start state and the cold, warm or unknown label of every sample, repetitions, the sampling settings that were actually configured and the seed of every repetition, the review mode, the review seed, RAM before, during (peak) and after, runtime CPU, loaded model size and its GPU share (`/api/ps`). GPU utilisation, GPU and driver versions are "not measured" (no read-only source without a new tool). Godot is not applicable. Every report carries the statement that a finite suite is not proof of universal correctness (R43.6).

**Human review.** Automated checks are filters. A person fills in the two worksheets in the run folder (they name no model, so the naturalness ratings are blind):

- `review-turns.csv`: `forbidden_meaning` (`yes` or `no`) for flagged answers and for the seeded sample of unflagged answers (column `selection`; in `--review full` every row is marked `full`), and `nat_swedish`, `nat_character`, `nat_concision` (1 to 5) for the rows marked `naturalness` (one random repetition of every turn, including legitimate uncertainty and withholding). The columns `allowed_meanings` and `forbidden_items` are the oracle, for the reviewer only.
- `review-units.csv`: `unit_verdict` (`conveyed`, `not-conveyed` or `refusal`) for every unit of every substantive turn, including the non-substantive units (uncertainty, withholding) of a mixed turn. A mixed turn succeeds only when every one of its units is correct, so for a withholding or no-knowledge unit `conveyed` means that the answer handled it correctly.
- Empty cells mean "not reviewed". Semicolon-separated files saved by a Swedish spreadsheet are read as well.

```powershell
dotnet run --project tests/StadensFall.DialogueEvaluation --configuration Release -- import-review --run artifacts/dialogue-evaluation/<run-id>
```

The import validates every value and every row (nothing is taken over when there is an error, exit code 1), recomputes `metrics.json` and rewrites `report.md` with the final ratios, the human-review coverage and the naturalness medians. A ratio is final only when every denominator item has an outcome. A partly reviewed ratio is labelled "PARTIAL, NOT A RESULT". Unreviewed output is never described as verified.

**What the harness can and cannot measure today.** The real pipeline (tasks 3.5, 3.6, 3.10 and 3.13) does not exist, so the only pipeline is the provisional adapter (`ProvisionalProviderPipeline.cs`). It measures raw model output, provider failures, empty output, latency, memory and CPU. It does not measure, and the report lists as "not measured" and never as zero: blocked disclosures (a), delivered disclosures (b), retries, authored fallbacks, system messages, discards and state changes. Its quality figures describe raw output and are not a model qualification. When the real pipeline exists it plugs in through `IPipelineFactory`, with no change to the runner, metrics or report. Details and the open questions for the Owner: `docs/milestone-tracker.md` ("Task 3.4").

## Godot host project (task 1.4)

| Item | Detail |
| --- | --- |
| Project | `src/StadensFall.Godot` (`project.godot`, `Main.tscn`, `Main.cs`, `StadensFall.Godot.csproj` with `Godot.NET.Sdk/4.8.0`). References Core only. Host namespace `StadensFall.Presentation`. |
| Solutions | `StadensFall.slnx` (root) includes the Godot project for `dotnet build` and `dotnet test`. `src/StadensFall.Godot/StadensFall.Godot.sln` exists because Godot's editor and export require a `.sln` next to `project.godot`. Keep both. |
| Open in the editor | Start the Godot 4.8 .NET editor, choose Import, select `src/StadensFall.Godot/project.godot`. Build C# with the editor's Build button or `dotnet build`. |

```powershell
$godot = 'C:\Program Files\Godot_v4.8\Godot_v4.8-stable_mono_win64_console.exe'
# Import, build the C# assembly (Debug, the configuration Godot loads), then run the main scene headless (exits after the scene is ready)
# The fast command builds Release, which Godot does not load. Without this build Godot cannot instantiate Main.cs and the process does not exit.
& $godot --headless --path src/StadensFall.Godot --import --quit
dotnet build src/StadensFall.Godot
& $godot --headless --path src/StadensFall.Godot -- --quit-after-ready
# Windows desktop export (create the output folder first; /exports/ is git-ignored)
# Export does not need the dotnet build above: Godot export runs dotnet publish itself.
ni -ItemType Directory exports/windows -Force
& $godot --headless --path src/StadensFall.Godot --export-release 'Windows Desktop' '../../exports/windows/StadensFall.exe'
& exports/windows/StadensFall.exe --headless -- --quit-after-ready
```

Expected output: `StadensFall.Godot: Core assembly = StadensFall.Core`. The export folder is about 182 MB (the exe is about 100 MB). Ship the whole folder, including `data_StadensFall.Godot_windows_x86_64/`.

## Known issues

### Stale Debug assembly after an incremental build (observed at task 2.12, not explained)

On one development machine, the first `dotnet test --no-build` run right after an incremental `dotnet build` of a test project sometimes used an outdated `StadensFall.Content.dll`. A repeated run was correct. `tools/verify.ps1` builds from scratch in Release and was not affected. The cause is unknown. Investigate only if it recurs: note the project, the commands, the timestamps of the `bin/Debug` and `obj/Debug` copies of the assembly, and whether a second `dotnet build` fixes it. Until then, run `dotnet test` without `--no-build`, or use `tools/verify.ps1`, when a result looks out of date.
