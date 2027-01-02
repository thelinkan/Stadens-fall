# Implementation Plan: Stadens fall (master task plan)

## Overview

This is the master task plan for **Stadens fall** (`stadens-fall`). It converts the Owner-approved `requirements.md` (R1 to R79, Appendices A to F) and `design.md` (Properties 1 to 49) into implementable tasks for the whole route M00 to M15. M16 is recorded as optional, status **not approved**, non-executable and not required for the single-player game (R3.3, R4.6, R78).

Godot is the selected engine direction (R13, design technology table). The Godot 4 series, the .NET-enabled editor and C# for application and domain code are proposals that M00-W02 verifies (task 1.4, OD-03). JSON, SQLite, the Ollama candidate and Blender/glTF are proposals decided at their stated gates (1.6, 2.1, 3.1, 3.17, 5.3). Until task 1.4 passes, tasks that name C#/.NET (for example 1.3 and the property-testing library convention) apply the proposed toolchain, and a different outcome of OD-03 changes those tasks, not the requirements.

This plan is a specification artefact. It authorises no implementation, commit, push, tag or release by itself.

### Authoritative location of tasks (R6.3, R6.5)

Child specification files (Appendix F of the requirements) do not exist yet. Every work package W01 to W06 (and M14-W07 and M16) therefore has its concrete tasks **in this file**, and this file is their only authoritative location. If a child spec is later created, it must link to the task numbers here and must not copy or re-order them. "A later spec will be created" is never completion of a task.

| Child spec (Appendix F) | Milestones | Tasks here |
| --- | --- | --- |
| `sf-foundation` | M00 | 1.x |
| `sf-investigation-core` | M01 | 2.x |
| `sf-local-dialogue` | M02 | 3.x |
| `sf-career-persistence` | M03 | 4.x |
| `sf-visual-reference` | M04 | 5.x |
| `sf-world-time` | M05 | 6.x |
| `sf-vertical-slice` | M06 | 7.x |
| `sf-case-one` | M07, M08, M09 | 8.x, 9.x, 10.x |
| `sf-speech` | M10 | 11.x |
| `sf-transport` | M11 | 12.x |
| `sf-release-one` | M12 | 13.x |
| `sf-expansion` | M13, M15 | 14.x, 16.x |
| `sf-investigation-extensions` | M14 | 15.x |
| `sf-optional-extensions` | M16 (not approved) | section "M16" below |

`sf-release-one` depends on `sf-speech` and `sf-transport` only if the public-release profile approved at M07-W05 (task 8.7) includes them (recommended: yes). `sf-expansion` (M15) depends by default on M14-GATE (15.14). When M15 scope is defined, this may be narrowed to the specific verified M14 capabilities its deliverables require, subject to Owner approval.

## Binding Git workflow and Kiro attribution (applies to every task)

- Kiro never creates a Git commit without an explicit Owner instruction to commit the relevant changes. Finishing a task, passing tests, achieving a milestone or preparing a release is **not** authorisation (R1.1, R1.2). No automatic, fixup, amend or hook-driven commits (R1.3).
- Kiro reports changed files, test results and limitations, and may propose a commit message. An authorised commit is scoped to the relevant work and excludes unrelated Owner changes (R1.7).
- Every authorised commit containing Kiro-assisted work carries `Co-authored-by: Kiro <kiro@example.invalid>`, the Owner-approved identity (OD-01, task 1.2). No other address is ever invented (R1.4, R1.5). Kiro provides the trailer for Owner-made commits (R1.6).
- Commit authorisation does not authorise a push, tag or publication. Each needs a separate explicit instruction (R1.8).

## Conventions used in this plan

- **Tags.** Every detailed task carries its roadmap work-package IDs in square brackets, for example `[M03-W02]`. Gate tasks carry `[Mxx-GATE]`. IDs are copied unchanged from `docs/development-roadmap.md`. All 98 work packages (M00-W01 to M16-W03) appear: M00 to M15 as tasks, M16 in the M16 section.
- **References.** `_Requirements: R..._` lists granular requirement clauses. `Property N` names a design correctness property.
- **Owner items.** A task starting with **(Owner)** is an Owner-provided input, review or approval that Kiro cannot execute. Kiro prepares material for it and records the outcome. Everything else is Kiro-executable.
- **Decision tasks.** A task starting with **Decision:** resolves an open decision (OD-xx or C-xx). It must record the alternatives considered, the evidence, the chosen option and the Owner approval where the register requires it (Appendix D), and it is placed before every dependent implementation task. Nothing in this plan assumes a decision outcome.
- **Property-based tests.** Each property from the design is its own task, placed next to the implementation it verifies. They use an existing .NET property-testing library (never a custom engine), at least 100 iterations, no Godot, no real model, injected clock and random contexts, and a comment `Feature: stadens-fall, Property N: <title>`. Failing seeds are printed. Property tests for core invariants are **not** optional. Only non-critical example/unit tests carry the `*` suffix.
- **Gate tasks.** Each `[Mxx-GATE]` task is a real verification task (R3.3, R3.7, R3.8). Unless its text says otherwise, it also requires: (a) all work-package tasks of the milestone and the predecessor gates in the tracker are done; (b) the stated acceptance scenario is executed and is reproducible from the documented setup; (c) required automated checks pass and required manual checks are performed; (d) the regression suites of all earlier achieved milestones pass (R15.4); (e) evidence links, decisions and known limitations are recorded in the Milestone_Tracker; (f) any listed Owner approval is obtained; (g) the cross-cutting duties of roadmap §22.3 are done for the milestone: decisions reviewed against the steering and design documents, setup and reusable-interface documentation updated, asset and catalogue provenance register kept current, the protected multi-case history and expansion plan updated when a new story is approved, and measured performance problems (not speculative optimisation) addressed. Blind testing of actual mysteries by people who do not know the solution is required where a gate names it; developer familiarity never substitutes for it. A gate is not passed by stubs, placeholders, theoretical designs or a mocked provider alone. **Achieving a milestone is not authorisation to commit, push, tag or publish.**
- **Prerequisite rule and Preliminary tasks (roadmap §3, R3.1, R3.9).** The tracker lists the predecessor gates of every milestone. A task is either non-preliminary or Preliminary. A **non-preliminary** task of milestone X may not start before the gate tasks of **all** predecessor milestones of X are achieved, and it also follows its own listed prerequisites. A task marked **Preliminary (permitted before predecessor gates: <list>)** may be scheduled before the listed gates only. It still follows every unlisted predecessor gate, must not rely on interfaces that are not yet verified, and never completes or replaces a gate. Every task without this mark is non-preliminary. The only Preliminary tasks are 5.1 and 5.2 (M04 concept and blockout), 8.1 and 8.3 (M07 Owner outlines), 11.1 (M10 speech spike), 12.1 (M11 driving spike) and 14.1 (M13 Case 2 outline). The Task Prerequisites section and the Task Dependency Graph apply this rule to every task, and task 1.10 verifies it.
- **Pulled-forward M14 tasks and the M09 and M12 gates.** M14-GATE (15.14) depends on M09-GATE (10.9). The M14 tasks that task 8.7 selects for Case 1 are pulled forward with their whole closure (dependencies, Decision tasks and verification tasks). They are placed after the M07 gate (8.10), become prerequisites of 10.3, 10.9 and 13.13 as individual tasks, are verified by their own tasks, and are re-verified later at M14-GATE. M09-GATE and M12-GATE never depend on M14-GATE, so no cycle exists.
- **Contract-level tests and integration re-runs.** When a property needs a capability that a later milestone delivers, it is tested twice: an early **contract-level** test with test doubles for the later capability, and a later explicit **integration re-run** task with the same Property number, placed after the capability it integrates and before the gate that requires it. The re-run map is: Property 3 (2.10, 4.14); 6 (2.13, 2.19, 9.6); 8 (2.19, 4.3, 4.20); 10 (2.24, 6.22); 12 (2.33, 4.7); 13 (6.17, 6.23); 15 (2.22, 3.16, 6.19, 7.11); 17 (3.15, 7.12); 20 (4.5, 7.15); 22 (4.10, 16.3); 26 (4.13, 5.6); 28 (7.4, 15.3); 34 (2.16, 6.4, 6.6, 7.2, 8.4, 9.1, 9.2, 9.3); 42 (3.14, 7.13); 43 (4.6, 6.21, 7.8); 44 (4.11, 6.12); 45 (2.26, 4.21); 48 (3.9, 7.14); 49 (3.12, 6.4, 7.10, 7.15). The other properties depend on no later capability.
- **Shared contracts keep M05 independent of M02.** The awaited-job and time-policy contract (2.21) and its scripted implementation are delivered in M01. The job queue (M02) and the World_Clock (M05) both implement or consume it, so M02 and M05 do not depend on each other. The real-model confirmation of OD-14a is made at 7.10 (M06).
- **Language scope (starter-spec §3).** All player-facing text (interface, dialogue, documents, user documentation) is Swedish, and no localisation system is planned. Source code, tests, tooling and development documents are English.
- **No estimates.** No calendar dates or effort estimates appear. No Case 1 story, date or year is defined here (R70.1, OD-16, C-11).

## Milestone tracker (R5)

The tracker links to tasks and does not duplicate them. Detailed task status lives only in the checkboxes below. Statuses: planned, in progress, blocked, ready for verification, achieved, deferred, not approved. Evidence links and decision references are added to each row when a gate is verified.

| Milestone | Predecessor gates (roadmap §3) | Work-package tasks | Preliminary tasks | Gate task | Status |
| --- | --- | --- | --- | --- | --- |
| M00 | none | 1.1 to 1.10 | none | 1.11 | achieved |
| M01 | M00 | 2.1 to 2.33 | none | 2.34 | achieved |
| M02 | M01 | 3.1 to 3.17 | none | 3.18 | in progress |
| M03 | M01 | 4.1 to 4.23 | none | 4.24 | planned |
| M04 | M00, M01, M02 | 5.1 to 5.9 | 5.1, 5.2 | 5.10 | planned |
| M05 | M01, M03 | 6.1 to 6.24 | none | 6.25 | planned |
| M06 | M02, M03, M04, M05 | 7.1 to 7.16 | none | 7.17 | planned |
| M07 | M04, M06 | 8.1 to 8.9 | 8.1, 8.3 | 8.10 | planned |
| M08 | M03, M04, M05, M07 | 9.1 to 9.7 | none | 9.8 | planned |
| M09 | M06, M07, M08 | 10.1 to 10.8 | none | 10.9 | planned |
| M10 | M02, M06 | 11.1 to 11.7 | 11.1 | 11.8 | planned |
| M11 | M04, M05, M06 | 12.1 to 12.8 | 12.1 | 12.9 | planned |
| M12 | M09; M10 and M11 by default (per the Owner-approved release profile) | 13.1 to 13.12 | none | 13.13 | planned |
| M13 | M12, M03 | 14.1 to 14.7 | 14.1 | 14.8 | planned |
| M14 | M09 (features pulled forward when Case 1 needs them) | 15.1 to 15.13 | none | 15.14 | planned |
| M15 | M13, M14 (default predecessor: M14-GATE, 15.14; may be narrowed to specific verified M14 capabilities only with Owner approval once M15 scope is defined) | 16.1 to 16.9 | none | 16.10 | planned |
| M16 | separate Owner approval | M16-W01 to M16-W03 (section "M16") | none | M16-GATE (section "M16") | not approved |

## Tasks

- [x] 1. M00 — Project foundation and technical decisions
  - Goal: reproducible repository, verified toolchain, early decisions and quality checks before production work. Child spec: `sf-foundation`.

  - [x] 1.1 [M00-W01] Install repository organisation, conventions and setup documentation; verify steering rules
    - Create the repository layout proposed in design.md (`src/`, `tests/`, `tools/`, `content/`), English code/test conventions and a development-setup document that a clean checkout can follow.
    - Verify that the binding Git workflow and Kiro attribution rules are present in `.kiro/steering/product.md` and `starter-spec.md`, and record that verification in the Milestone_Tracker.
    - Keep generated caches, local saves, model weights and user settings out of source control through ignore rules.
    - Verify that every design document listed in starter-spec §2 is present and that the roadmap revision contains §2.5 and the world-model revision keeps narrative recurrence and case involvement independent of person identity. Report any missing or conflicting revision to the Owner and do not reconstruct a missing design from assumptions. Record that player-facing text is Swedish only with no localisation system, and that code and development documents are English (starter-spec §§2 and 3).
    - _Requirements: R1.9, R12.1, R12.2, R12.5_

  - [x] 1.2 [M00-W01] (Owner) Decision: Kiro attribution identity (OD-01) and large-binary strategy (OD-06)
    - Owner supplies the Kiro co-author identity. Kiro records it and never invents an address.
    - Decision record on large binary assets and model files (for example Git LFS) before significant binary production; confirm model weights stay out of source control. Final application is checked again at 5.3.
    - _Requirements: R1.4, R1.5, R12.3, R12.4; OD-01, OD-06_

  - [x] 1.3 [M00-W02] Create the solution skeleton with an engine-independent core and architecture test
    - Create `StadensFall.Core`, `StadensFall.Application` and their test projects with no Godot, SQLite or provider reference, using the proposed C#/.NET toolchain pending the OD-03 verification at 1.4. Pin the .NET SDK, test framework and one property-testing library.
    - Add an architecture test that fails if Core or Application reference Godot, SQLite or provider assemblies.
    - Add one trivial automated core test.
    - _Requirements: R13.1, R13.3, R16.1, R16.8_

  - [x] 1.4 [M00-W02] Verify minimal Godot scene and desktop export; Decision: OD-03 toolchain record
    - Verify the proposed Godot 4 series, .NET-enabled editor and C# combination (Godot is the selected engine direction; the version series, .NET editor and language are the proposals under test).
    - Build a minimal Godot scene that references the .NET core, run it, and produce a working desktop export on the chosen primary platform.
    - Record exact tested versions of Godot, .NET, test framework and pinned dependencies. Pin the exact stable Godot version.
    - Decision record for OD-03. If a materially better alternative appears, present trade-offs and obtain Owner approval before adopting it; if Godot cannot meet a binding requirement, report evidence and do not change engine direction without Owner decision.
    - _Requirements: R13.2, R13.3, R13.4, R13.5, R13.6, R13.7; OD-03_

  - [x] 1.5 [M00-W03] Spike: local inference connectivity through a replaceable adapter
    - Define a minimal `IDialogueProvider` adapter interface (values only, cancellation, failure result) and connect to a local inference endpoint. Restrict endpoints to a local allow-list.
    - Record the provider interface direction decision. The model choice stays open until M02 (OD-07).
    - _Requirements: R14.1, R14.3, R36.1, R36.2, R36.4; OD-07_

  - [x] 1.6 [M00-W03] Spike: storage and snapshot experiment; Decision: OD-04 and OD-05 direction
    - Experiment with transactional write, snapshot and restore behind a repository interface (SQLite proposal versus an alternative).
    - Record decisions on save storage approach and initial content representation (JSON plus schema proposal), with rationale and Owner approval for any deviation from TA proposals. Final confirmation of OD-05 is at 2.1.
    - _Requirements: R14.2, R14.3, R14.4; OD-04, OD-05_

  - [x] 1.7 [M00-W04] Provide one reproducible build and fast test/validation command with CI
    - Provide one command that builds, runs deterministic core tests and runs content validation. Keep real-model evaluation suites separately runnable.
    - Add a CI workflow for the fast command. Regression suites of earlier milestones are included by each gate.
    - _Requirements: R15.1, R15.2, R15.4, R79.1_

  - [x] 1.8 [M00-W04] Record provisional performance criteria, hardware candidates and profiling approach
    - Record candidate target hardware, an initial profiling approach and provisional criteria to be refined at M02-GATE and M04-W06 (staging C-01, OD-08). No benchmark results are invented.
    - _Requirements: R15.3, R67.2, R67.5, R67.6; OD-08, C-01_

  - [x] 1.9 [M00-W05] (Owner) Review roadmap baseline, release profile and open-decision register
    - Kiro prepares the review packet: milestone dependencies, first-release profile (recommended: includes M10 and M11), document baseline status (OD-02, C-05) and the open-decision register of Appendix D.
    - Owner confirms the baseline and initial development scope; Kiro records the outcome in a decision record.
    - _Requirements: R2.1, R2.2, R2.5, R2.6, R4.2, R6.7; OD-02, C-05_

  - [x] 1.10 [M00-W05] Establish task tagging, milestone tracker upkeep and the traceability validator
    - Add a script and a fast test that read this file, its Task Prerequisites section and `docs/development-roadmap.md` (work-package definitions and the milestone table in §3), and fail with a precise diagnostic when any of the following checks fails.
    - Identifiers and structure: every task identifier is unique and well-formed; each task has exactly one checkbox; all 98 roadmap work-package IDs (M00-W01 to M16-W03) and every `[Mxx-GATE]` ID appear as specified; exactly one gate task exists per milestone M00 to M15; the M16 entries carry no checkbox, no task number and no entry in Task Prerequisites or the graph (M16-GATE is non-executable).
    - Tracker and roadmap: the tracker's predecessor gates equal the roadmap §3 table (default release profile for M12, pull-forward for M14 and relevant capabilities for M15 noted); the tracker's task ranges, preliminary lists and gate IDs match the task list.
    - Prerequisites and waves: every leaf task appears exactly once in Task Prerequisites and exactly once in the Task Dependency Graph; wave IDs are contiguous; every task is in a wave strictly after each task in its `after` list; the prerequisite graph has no cycle.
    - Gate ordering (roadmap §3): every non-preliminary task of milestone X is in a wave after the gate task of every predecessor milestone of X; every Preliminary task names the gates it may precede (a subset of the predecessor gates) and is after all other predecessor gates; every gate task is in a wave after all tasks of its milestone; the pull-forward exception below is the only other deviation.
    - Pull-forward: every task in `pulledForward` is an M14 task in a wave after the M07 gate (8.10) and before 10.3, appears in `after` of 10.3, the M09 gate (10.9) and the M12 gate (13.13), and no dependency path leads from the M14 gate (15.14) to 10.3, 10.9, 13.13 or any pulled-forward task.
    - Decisions: every task that lists a decision ID in `uses` is in a wave after the task that lists it in `decides`.
    - Property coverage: each of Properties 1 to 49 is the subject of at least one property-test task; each property in the re-run map of the Conventions has its early contract-level task and its later re-run task, and the re-run is in a wave after the capability it integrates and before the gate that requires it.
    - Document how the Milestone_Tracker rows and Task Prerequisites are updated when a gate is verified and when 8.7 pulls M14 tasks forward.
    - _Requirements: R3.1, R3.2, R3.3, R3.9, R5.1, R5.2, R5.3, R5.5, R6.1_

  - [x] 1.11 [M00-GATE] Verify project foundation — M00 is achieved when this task passes
    - Demonstrate: clean documented setup from a fresh checkout, successful build, automated core test, running minimal Godot scene, working test desktop export, basic local provider connection and the storage experiment. Retain the technology decision record (1.2, 1.4, 1.5, 1.6) and the traceability check (1.10).
    - Required checks: fast command (1.7) green in CI; architecture test green; steering verification recorded (1.1).
    - **Owner approval:** initial development scope and any material deviation from proposed technology.
    - Record evidence and limitations in the tracker. Not authorisation to commit or publish.
    - _Requirements: R1, R12 to R16; Appendix A (M00-GATE)_

- [ ] 2. M01 — Data-driven investigation core
  - Goal: smallest meaningful investigation model outside a 3D world. Child spec: `sf-investigation-core`. Depends on M00 gate.

  - [x] 2.1 [M01-W02] Decision: content representation, time policy and campaign-sequence ownership (OD-05, OD-15, OD-21a)
    - Confirm canonical content format, container and identifier/revision syntax (OD-05). Decide one engine-wide time precision, civil date and time-zone policy (OD-15). Decide the single owner of the official campaign sequence file (OD-21a, C-07; Owner approval).
    - Record decisions before any dependent type is implemented.
    - _Requirements: R11.6, R18.5, R20.7; OD-05, OD-15, OD-21a, C-07_

  - [x] 2.2 [M01-W01] Implement stable identity and reference contracts
    - Implement `EntityId`/`EntityKind`, template versus instance versus representation separation, `PersonProfile` with provenance, historical presence, narrative recurrence and per-Case `CaseInvolvement` as independent dimensions, and typed `Reference<T>`.
    - No domain key may be a display name, address, file path, asset filename or node path.
    - _Requirements: R10.1, R10.2, R10.3, R10.4, R10.6, R10.7_

  - [x] 2.3 [M01-W01] Implement information-layer types
    - Implement `Known<T>` (known, approximate, unknown, absent), `WorldFacts`, `KnowledgeState`, `BeliefState`, `Observation`, append-only `StatementLog` with supersede links, `Proposition` and `InformationRelation` (supports, contradicts, qualifies), and `PermittedNarrativeInformation` with assertion modes. No Player-visible projection exposes assertion modes.
    - _Requirements: R9.1, R9.2, R9.3, R9.4, R9.5, R9.6, R9.7, R9.8, R9.9, R9.10, R9.11_

  - [x] 2.4 [M01-W01] Implement time types and dated-value histories
    - Implement `WorldInstant`, `TimeInterval`, `TimeKnown`, append-only `History<T>` with `AsOf` and current-state-as-`AsOf(now)`, and minimal `SemanticAttributes` (birth as `Known<Date>`, stored attributes, derived age). Apply the OD-15 policy from 2.1.
    - Implement the civil-time port with the NodaTime-backed adapter (pinned version and IANA data version recorded in docs/dependency-register.md). Investigate IANA `backzone` integration first (pinned, reproducible TZDB-based data for historical Sweden; the Stockholm = Berlin result is a defect, content-contracts §7.3.2); the fallback is an Owner-reviewed, source-verified correction behind the civil-time port. Tests: Swedish historical reference tests (1900–1980, including 1916 summer time and the years without summer time, values sourced from and cited to the pinned IANA `backzone` data) plus the modern golden table for Europe/Stockholm, identical on Windows and Linux CI (OD-15 Q1). Choose and record the Gregorian date representation and its exact bounds (content-contracts §7.3.3). The temporal-policy identity changes if the data source changes.
    - _Requirements: R11.1, R11.2, R11.3, R11.5, R11.7, R11.8, R11.9, R11.10, R11.11, R55.8, R55.10_

  - [x] 2.5 [M01-W01] Write property test for statements and objective facts
    - **Property 1: Statements do not alter objective facts**
    - **Validates: Requirements R9.2, R9.4, R9.9**

  - [x] 2.6 [M01-W01] Write property test for knowledge not granted by case data
    - **Property 2: Knowledge is never granted by case data alone**
    - Owner clarification (2026-12-22): Property 2 distinguishes unauthorised knowledge acquisition (prevented) from legitimate acquisition through permitted events, observations or conversations (must succeed). Characters acquire new knowledge during gameplay only through authorised mechanisms. Learning that another person made a statement does not establish the statement's meaning as an objective fact; at most it yields knowledge or belief that the statement was made, per the character's own belief rules. Tests must cover both directions. This task's test covers only the prevention direction; the authorised-acquisition direction is deferred to tasks 3.6, 3.7, 6.4 and 15.7 (see 3.7).
    - **Validates: Requirements R9.7, R37.7, R38.6**

  - [x] 2.7 [M01-W01] Write property test for dated values
    - **Property 37: Dated values are retrieved as of the requested date and never overwritten**
    - Also cover (Owner clarification 2026-12-22, contracts §7.6): `AsOf` and `Current` for the present never return a scheduled (future) value, and a conditional future change is never stored as a scheduled entry or becomes an effective value before its event occurs (the conditional mechanism itself is task 6.4).
    - Scope of the 2.7 test (`tests/StadensFall.Core.Tests/DatedValuesPropertyTests.cs`): history level only. Covered: as-of retrieval and unknown results, range retrieval without substitution, `Current` as `AsOf(now)`, present-time `AsOf` and `Current` never returning a scheduled value, scheduled entries becoming recorded at their start without copy or move, and appends and recordings never overwriting earlier entries or answers (rejected changes leave the history unchanged). Deferred explicitly: conditional changes to task 6.4; save and load of as-of answers to task 4.5; the D15 content-level overwrite rejection to task 2.16 (needs the loader and validator of 2.8 and 2.9); player projections to task 2.20.
    - **Validates: Requirements R11.2, R11.7, R11.8, R11.9, R11.10, R11.11, R19.7**

  - [x] 2.8 [M01-W02] Implement package manifests, content loader and typed behaviour
    - Versioned town and mystery manifests (id, type, revision, schema version, engine compatibility, required capabilities, dependencies, entry points, integrity). Dependency-based typed merge (never file order). Canonical printer/parser. Typed conditions, triggers and effects only, bounded parsing, validated resource paths. No case-specific executable code for basic identities.
    - Evaluate and select the schema-validation library first: Corvus.Text.Json.Validator (preferred, option C), fallback JsonSchema.Net 8.0.5 (option B); maintenance-fee-licensed releases require a separate Owner decision; record the evaluation in docs/dependency-register.md before adding the dependency; tests verify the portable subset of content-contracts §6 behind the schema-validation abstraction; semantic validation stays separate (OD-05 Q7).
    - Implemented in the first pass (project `StadensFall.Content`, tests `StadensFall.Content.Tests`, fixtures `tests/fixtures/content/`, schemas `schemas/content/v1/`): library evaluation and selection (Corvus.Text.Json.Validator 5.8.18, register §2.2) behind `ISchemaValidator`; the bounded reader (size, depth, members, elements, strings, number tokens, NFC, duplicates, no BOM, no null) and the canonical printer; `IPackageSource` with directory, in-memory and sub-tree sources and package discovery; resource path validation (contracts §1 rule 7); the manifest model, schema, reader, writer and package digest; the loader (file list, links, case collisions, entry points, integrity, text resources, definition envelope, in-package duplicate ids, mystery and campaign shape); `DependencyResolver` (contracts §4.3, DEP-001 to DEP-004, DEP-007, deterministic order); `DefinitionMerger` with `IDefinitionMergeRule` (dependency-ordered typed merge, REF-004, never file order); `BehaviourRegistry` for typed conditions, triggers and effects with parameter schemas.
    - Status of the remaining items of 2.8: (a) **Done (2026-12-27).** Linux evidence (required acceptance criterion, Owner decision 2026-12-27): the Owner reported that the GitHub Actions workflow CI (job verify) on ubuntu-24.04 passed for commit d6e7fc6 (job 41 s, Verify step 19 s, all steps passed). `tools/verify.ps1` runs `StadensFall.slnx`, which includes `StadensFall.Content.Tests` (also covering the ContentTool) without exclusion; no run id or test count was obtained (no `gh`). Recorded in `docs/milestone-tracker.md` ("Linux verification evidence (task 2.8, item a)"). (b) **Done.** Array order is resolved from the schema (`x-sf-array` `ordered`/`set` with `x-sf-key`, `SchemaOrder`, lint of the annotations), for manifests and definition files; no hand-written resolver remains in use. (c) **Done.** Schema-aware number tokens (`x-sf-type: decimal` with `x-sf-scale`, integer-only otherwise, `1.0` rejected, `SFC-SCHEMA-010`) are enforced for manifests and definition files (`SchemaNumbers`). (d) **Kept as a preliminary authoring utility (Owner decision 2026-12-27).** The packaging step (`PackageCanonicaliser`, command-line wrapper `tools/StadensFall.ContentTool` with `pack` and `check`) stays in the repository. Verified at 2.8 by example tests in `PackageCanonicaliserTests`: `check` is read-only (file set, bytes and last-write times unchanged, non-zero result for a non-canonical package), canonicalisation is idempotent (byte-identical second run including `integrity` and `package_digest`) and preserves meaning (members and values, exact decimals, set arrays equal as sets by `x-sf-key`, ordered arrays in order, text resources changed only from CRLF to LF). Property-based generation over arbitrary documents is task 2.11. The authoring tool task 16.7 inherits the utility and completes and verifies the full authoring functionality. (e) **Done.** `required_generator_version` is reserved and rejected by schema version 1 (`additionalProperties`, test in `ManifestTests`). Its syntax, schema admission and loader enforcement are scheduled in task 4.9.
    - Explicitly deferred to other tasks (not part of 2.8): kind-specific closed definition schemas and the `x-sf-ref`, `x-sf-array`, `x-sf-type` semantics, reference resolution, reserved-namespace enforcement in the `Release` profile (`SFC-REF-005`), the check that a behaviour's capability is in the manifest's `required_capabilities`, and the generation controls: task 2.9. Concrete typed behaviours (the engine registers none yet): the tasks that implement each mechanic (registries are filled there, capabilities registered in `CapabilityRegistry`). Round-trip Property 4 over generated documents including set arrays and decimals: task 2.11. File-order independence of resolution (Property 5) including renamed and reordered files: task 2.12; the building blocks (sorted definitions, order-independent resolver, sorted diagnostics) have example tests only. Content_Lock and `SFC-DEP-008`: task 2.18.
    - _Requirements: R17.1, R17.2, R17.3, R17.4, R17.5, R17.6, R17.7, R18.5, R21.1, R21.2, R21.7_

  - [x] 2.9 [M01-W02] Implement the layered Content_Validator
    - Layers: file/package, schema, reference, dependency, historical, scenario (initial). Required versus optional reference classes, identifier reuse, generation controls (`Fixed`, `Constrained`, `Generated`, `Excluded`, `IntentionallyAbsent`, `IntentionallyUnknown`), generation relevance, chronology (valid start and deadline, next start strictly after predecessor deadline across supported predecessor revisions, no global minimum margin), historical availability and package/version compatibility. Diagnostics name conflicting definitions.
    - Validate identity versus provenance (contracts §3.7, Owner decision 2026-12-22): distinguish fixed authored entities, reviewed and fixed generated content, authored templates and career-specific generated instances; an authored character may have generated attributes, possessions or residence without changing its identity; tests cover each category, a `gen:` identity in authored content, authored identity with runtime provenance, a `gen:` identity with non-runtime provenance, a template used as an entity, and generated attributes on an authored entity.
    - Validate permitted narrative information semantics (contracts §3.8, Owner decision 2026-12-22): `ContraryTo` only on explicitly authored lies, a mistaken belief is never classified as a lie, `KnowledgeExemption` scoped to the listed assertions of one entry and never granting knowledge or bypassing protected information, withholding is not lying, and neither field reaches a player-facing projection; tests cover each rule.
    - Validate physical attributes of persons (Owner follow-up 2026-12-22; no attribute vocabulary is hardcoded in Core): (a) every authored or reviewed person that carries `SemanticAttributes` has them attached to its `PersonProfile` in the content form defined with the schema, and a person without them is reported or explicitly marked `Unknown`, never defaulted. The check is of presence of the attribute set and its slots, not of known values: `Known.Unknown` stays valid for any attribute where the content contracts permit it (Owner clarification 2026-12-22, contracts §3.7); (b) the allowed values of the colour attributes (eye colour, hair colour, hairstyle) and of the size attributes (height and weight ranges, shoe-size range and step) are read from a content-defined vocabulary, and a value outside the vocabulary is a diagnostic naming the attribute, the value and the vocabulary. Only known values are checked against the vocabulary; an `Unknown` value is never reported as out of vocabulary. Acceptance: tests cover an allowed value, a disallowed value, an `Unknown` value (accepted where contracts permit it) and a person without attributes; changing the vocabulary content changes the result without changing the engine.
    - Inherited from task 2.8: kind-specific closed definition schemas in `schemas/content/v1/`; the semantics of `x-sf-ref`, `x-sf-array`, `x-sf-type` (including schema-aware integer/decimal tokens and `SFC-SCHEMA-010` scale checks) over the loaded `LoadedDefinition` data; `SFC-REF-005` for the `Release` profile; checking that a typed behaviour's capability appears in the manifest's `required_capabilities`; replacing the `tools/verify.ps1` placeholder and running the real validator over `content/campaign/` (contracts §1 rule 8). The loader (`ContentLoader`), resolver and merger of 2.8 are the inputs; the validator adds no second loading path.
    - **Owner decisions of 2026-12-28 (recorded in contracts §3.7 to §3.10).** (1) Person definitions: a minimal `person` kind schema now (identity, entity provenance, `SemanticAttributes` with `Known<T>` slots, explicit `attributes_unknown`, attribute-level provenance `generated_attributes`, per-attribute `generation` controls, `relevance`). The full population generator and the appearance catalogue stay in task 4.9. M02 can load authored test witnesses from content files without M03. (2) Attribute vocabularies: a content-driven `attribute_vocabulary` kind with a schema and fixtures. No colour, hairstyle or size value is code (a test scans production code). The complete appearance catalogue stays in 4.9. (3) Narrative information: minimal `proposition` (with explicit `visibility`, design D14), `narrative_entry` (Core `PniEntry`) and `cover_story` kinds. Both outstanding `KnowledgeExemption` rules are implemented: the exemption covers every listed assertion of its one entry (`SFC-SCEN-004`, `SFC-SCEN-007`), and never bypasses protected information (`SFC-SCEN-005`, `SFC-SCEN-006`), grants knowledge or changes an objective fact (the schemas have no member that could). (4) Generation controls: syntax, semantics and `SFC-SCEN-020` to `SFC-SCEN-025` (contracts §3.9), with the conflicts found against R23, PG 3.1 and design recorded there and in the task report. Runtime generation stays in M03. (5) A missing required reference is `SFC-REF-001` once, with no schema violation for the same member. Other schema violations keep their code. (6) An exemption on an observation stays an error (`SFC-SCEN-002`), the rationale is in §3.8. (7) Engine version 0.2.0 is the provisional internal version, defined once in `EngineProfile.DevelopmentVersion`. Unsupported required capabilities are still rejected (`SFC-DEP-005`).
    - **Owner decisions of 2026-12-28, final pass (recorded in contracts §3.9, §3.9a, §3.10, §4.3; R23.1, design section 13, `procedural-generation.md` 3.1 and `content-format.md` 9.2 amended in place).** (1) Relevance is a DEFAULT, never a permanent campaign-wide classification: the `person` `relevance` member is the default, `attribute_relevance` overrides it per attribute, and a `case_relevance` overlay in a mystery package (person and mystery named, schema `kind-case_relevance`) scopes it to one case, with its own per-attribute map. Effective relevance is the most restrictive of the levels (`protected` over `case_relevant` over `background`; `RelevanceRules.Effective`) and decides where an explicit control is required (`SFC-SCEN-025`, also at an overlay). A background classification at a more specific or case-scoped level never lowers a protected one: `SFC-SCEN-026`. An overlay outside the package of its mystery is `SFC-SCEN-028`. Generation relevance and disclosure permissions are separate: `RelevanceRules` takes no disclosure type and `PniEntry` has no relevance member, with tests in both directions. The relevance types are `NotForPlayerProjection`; the projection test is task 2.20. (2) The absence of a control never grants unrestricted generation permission: an uncontrolled slot carries no permission at content level. A permission may be inherited only from an explicitly authorised template, catalogue or category rule, and never overrides a `fixed`, `intentionally_absent`, `intentionally_unknown` or `excluded` control, a protected property or any other restricted value. No inheritance hook exists at 2.9 (no consistency problem needs one); task 4.9 defines the sources, their syntax and the validation. (3) `intentionally_absent` is a control of its own (value must be `Known.Absent`, never generated: `SFC-SCEN-027`, `SFC-SCEN-022`). `intentionally_unknown` preserves uncertainty. `excluded` only prohibits generation. (4) Generation-control validation for entities, events and categories is scheduled with the tasks that introduce those kinds (6.4, 9.1, 9.3, 4.9) and retested under Property 3 (2.10, 4.14). (5) Published-revision compatibility no longer depends on the resolver's selection: `DependentCompatibility` evaluates every installed dependent revision against every installed revision of its dependency that the declared range and the `backward_compatible_since` promise admit (`SFC-DEP-009`, naming both packages and revisions). (6) The deferred tests stay in their tasks: `SFC-SCEN-003` at 2.16, Property 3 at 2.10 and 4.14, projection at 2.20, lock checks at 2.18, the time and text retest at 2.11.
    - **Implemented (commit 81387f7).** `ContentValidator`: loader, dependency and merge, reference (`x-sf-ref`, instants, resource paths, `date`/`month`/`year`/`time_bound`/`time_between`/`interval`, templates `SFC-REF-011`, typed behaviours with `SFC-DEP-010`, Release `SFC-REF-005`), scenario (`ScenarioChecker`: identity and provenance, attributes and vocabulary, generation controls with six modes, generation relevance with case-scoped overlays and the no-downgrade rule, narrative entries and cover stories, protected placement), published-revision compatibility without a lock (`SFC-REF-008`, `SFC-DEP-009`, `RevisionCompatibility`, and `DependentCompatibility` for published dependents independent of the resolver) and historical (campaign chronology). Fixtures under `tests/fixtures/content/scenario-valid` (three packages, packed with the tool, including an `intentionally_absent` person and a `case_relevance` overlay) are validated through `ContentValidator` by `ScenarioFixtureTests` and `GenerationRelevanceTests` with positive and negative cases; `TimeFormTests` covers `time_value`, `time_bound`, `interval` and `text_ref` at contract level with a test-only kind; `RevisionCompatibilityTests`, `EngineProfileTests`.
    - **Remaining gaps, each scheduled.** (a) `PniConsistency` (`SFC-SCEN-003`) is not run on content, because the knowledge and belief states of a character have no content form: task 2.16 (with 3.6). (b) `SFC-REF-010` is reachable only through the pure rule, because a `gen:` identity never loads (`SFC-REF-006`). (c) Generation controls cover person attributes only: each later kind reuses `generation_control` and `GenerationControlRules` and adds its own fixtures, scheduled at 6.4 (events), 9.1 (locations and buildings), 9.3 (possessions and relationships) and 4.9 (catalogue categories). (d) The inheritance sources of a generation permission (templates, catalogues, category rules) and the generator's evaluation of case-scoped relevance are task 4.9; carrying relevance overlays across a career is 4.16 and 4.17; town enrichment under overlays is 14.3. (e) Lock-dependent checks (`SFC-HIST-007`, `SFC-HIST-009`, `SFC-DEP-008` under a lock) are task 2.18. (f) The time and text forms have no production kind yet: the first kind that uses them re-tests them (named in 2.11 and in the content tasks), and Property 4 at 2.11 covers their round trip. (g) Typed effects and triggers have no kind that carries them (only the condition of `narrative_entry`). (h) Linux CI evidence: task 2.8 has it (job `verify` on ubuntu-24.04 passed for commit d6e7fc6, see item (a) of the 2.8 status). The 2.9 changes (commit 81387f7) have not run on Linux CI yet and await an Owner-authorised push.
    - _Requirements: R18.1, R18.2, R18.3, R18.4, R18.6, R19.1, R19.2, R19.3, R19.5, R20.1, R20.2, R20.3, R20.4, R20.5, R20.6, R21.3, R21.4, R21.5, R21.6, R23.1, R23.2, R23.3, R23.5, R23.6_

  - [x] 2.10 [M01-W02] Write property test for reference, identity and generation-permission validation
    - **Property 3: Reference, identity and generation-permission validation**
    - Validator-level run. Integration re-run with the real generator at 4.14.
    - Scheduling note (task 2.9, 2026-12-28): the generator inputs exist at the content level. Missing, ambiguous, wrong-kind and template-as-entity references (`SFC-REF-001`, `-002`, `-003`, `-011`; a missing required reference is `SFC-REF-001` only), identifier reuse (`SFC-REF-004`) and the malformed generation permissions of contracts §3.9 (`SFC-SCEN-020` to `SFC-SCEN-028`: a property of effective relevance case-relevant or protected without a control, a fixed fact against a permission, an invalid constraint, a generated value on `excluded`, `intentionally_absent` or `intentionally_unknown`, a value other than unknown on `intentionally_unknown`, a value other than the explicit absence on `intentionally_absent`, a background classification that would downgrade a protected one) over the `person` form, `case_relevance` overlays, `GenerationControlRules` and `RelevanceRules`. The generators for entities, events and categories are added when those kinds are introduced (6.4, 9.1, 9.3, 4.9). The property accepts a graph with none of these and only optional absent references.
    - **Implemented (commit e5d68e1).** `tests/StadensFall.Content.Tests/ReferenceIdentityPermissionPropertyTests.cs` (CsCheck, no new dependency, seven tests): acceptance of generated valid graphs (all six controls, relevance defaults, overrides and case overlays, permitted provenance, optional absent references, and now also a person-scope background with a protected case-scope declaration), and rejection of exactly one injected defect from 19 classes (`SFC-REF-001`, `-002`, `-003`, `-004`, `-006`, `-009`, `-011`, `SFC-SCEN-020` to `-027`) with exact counts, subjects, allowed cascades and file-order independence. **Owner decisions of 2026-12-28 for 2.10 (contracts 3.1, 3.2, 3.9a, 9.2).** (1) `SFC-REF-003` is emitted (option b): once per reference to an identifier that is defined more than once, relating every conflicting definition, never also `SFC-REF-001`; the duplicates stay `SFC-REF-004`; `DefinitionMerger` retains contested identifiers (`ResolvedContentSet.Contested`) and `DependentCompatibility` includes `SFC-REF-003` in its trial. (2) Case-specific relevance is an explicit rule of scope, `RelevanceRules.IsDowngrade`: a person-scope background with a protected or case-relevant case-scope declaration is valid and effectively protected in that case, a case-scoped background under a protected person default or protected case default is `SFC-SCEN-026`. (3) In-package duplicates, option (a): such a package stays invalid (`SFC-REF-004`, not loaded, no normal reference resolution); `SFC-REF-003` exists only across loaded packages of the closure; a reference unresolved because a dependency was rejected stays `SFC-REF-001` and notes that the rejected dependency may be why ("Dependency '<pkg>' was rejected (see SFC-DEP-001 ...), which may be why the reference cannot be resolved. Fix the dependency and run validation again."; a possible cause, not proven, per-package attribution accepted by the Owner) with a related location, role `rejected_dependency`, at the dependency entry of the referencing manifest (`missing_dependency` when not installed); the property asserts this relation on every cascade `SFC-REF-001` and the ordinary wording on the others. (4) A `background` case default beside a `protected` person attribute is valid and the attribute keeps its protection (`SFC-SCEN-025`, tested; contracts 3.9a). `tools/verify.ps1`: 924 tests, 0 failed (84 s); traceability: no findings. Complete (Owner authorised completion, 2026-12-28). No open questions; evidence in the tracker.
    - **Validates: Requirements R10.5, R18.1, R18.2, R18.3, R18.6, R23.3, R23.5**

  - [x] 2.11 [M01-W02] Write property test for content round trip
    - **Property 4: Content definition round trip**
    - Scheduling note (task 2.9, 2026-12-28): the generated definitions include the `defs` forms `time_value` (all six tagged forms), `time_bound`, `interval`, `text_ref` (inline and resource) and the tagged `Known<T>` forms (`known`, `around`, `between`, `described`, `unknown`, `absent`) in the `person` kind, with the canonical decimal rule for shoe sizes. Their checks are tested at contract level in `TimeFormTests` and `ScenarioFixtureTests` (task 2.9), and no production kind carries `time_value`, `time_bound`, `interval` or `text_ref` yet: the first kind that does (events and observations, task 6.4 and the scenario tasks) re-runs those tests with its own fixtures.
    - Inputs available from task 2.8: `ContentJsonReader` (parser), `CanonicalJsonPrinter` (printer, with `ArrayOrderResolver`), `ContentJsonEquality.SemanticallyEqual` (member order ignored, decimals by value, arrays in order; set-array comparison needs the schema order classes of task 2.8 remaining item (b)), `ManifestReader`/`ManifestWriter`. Generators per contracts §5.4 (Swedish letters, quotes, backslashes, control characters, empty containers, maximum depth, decimals as mantissa and scale). Only example tests exist at 2.8.
    - **Implemented (uncommitted).** `tests/StadensFall.Content.Tests/ContentRoundTripPropertyTests.cs` (CsCheck 5.0.2, no new dependency, 14 tests, about 10 s). The printer still takes `ArrayOrderResolver` and `ArrayOrderLocator`; the tests use the schema-driven `SchemaOrder` locators. Generic JSON (depth up to 32, Swedish letters, escapes, control characters, empty containers, decimals as mantissa, scale and trailing zeros): `parse(print(x))` equals x, `print(parse(print(x)))` is byte-identical, canonical shape and number tokens against an independent oracle, and an untidy spelling prints to the same bytes. Schema-aware (untidy source, `PackageCanonicaliser`, same meaning with set arrays as sets, same diagnostics, idempotent, accepted by the Release loader): a test kind with set and ordered arrays and decimals of scale 1, 2 and 9, the production kinds `person` (all `Known<T>` forms and controls), `case_relevance`, `narrative_entry`, `proposition` and `attribute_vocabulary`, and a test kind with `time_value` (six forms), `time_bound`, `interval` and `text_ref`. Manifests (writer, reader, digest, set order). Rejection without normalisation: non-NFC, lone surrogates, duplicate names, BOM, invalid UTF-8, number forms, significant digits beyond the scale, a fraction in an integer field, depth above 32. Eight mutations of the production code are each caught. No defect found. **Owner decisions of 2026-12-29.** (1) Decimal precision (contracts 5.1 rules 1 and 2): trailing zeros that do not raise the effective scale are accepted. `SchemaNumbers.EffectiveScale` counts the fractional digits after trailing zeros are removed, so for scale 1 `1.5`, `1.50` and `1.5000` are equal and print `1.5`, and `1.51` is `SFC-SCHEMA-010`, never rounded; integer fields stay strict (`1.0` rejected) and the size and nine-digit limits are unchanged. The affected example tests (`1.000` and `1.50` cases) and the property over (value, extra zeros, scale) are updated and added. (2) Exact-time canonicalisation (contracts 5.2 rule 7 and 7.4: Stockholm offset form, never `Z`) is scheduled, not implemented: task 2.14 implements it with the acceptance criteria of contracts 7.4, and 6.4 depends on it. Until then time strings are compared by instant. `tools/verify.ps1`: 948 tests, 0 failed; traceability: no findings.
    - **Validates: Requirements R18.5**

  - [x] 2.12 [M01-W02] Write property test for file-order independence
    - **Property 5: Content resolution is independent of file order**
    - Inputs available from task 2.8: `DirectoryPackageSource`/`InMemoryPackageSource` (listing order), `PackageDiscovery`, `ContentLoader` (definitions sorted by identifier), `DependencyResolver` and `DefinitionMerger` (dependency order, never file order). Only example tests exist at 2.8 (a 20-permutation resolver test and loader ordering tests).
    - **Done (2026-12-29, Owner authorised completion).** `tests/StadensFall.Content.Tests/FileOrderIndependencePropertyTests.cs` (CsCheck 5.0.2, no new dependency, 4 property tests and 2 regression examples (6 tests), about 12 to 16 s, each annotated `Feature: stadens-fall, Property 5` and `Validates: Requirements R17.5, R17.7`). Generated content directories of real packages (the scenario fixtures with the generated graph of Property 3, up to four extension and catalogue packages with dependencies, optional dependencies, resources and competing definitions, and in two of three samples injected defects: duplicate id in a package and across packages, missing dependency, cycle, unknown kind, broken reference, second mystery, unsupported capability) run through the real loader, discovery, resolver, merger and `ContentValidator` (100 iterations): a source that lists files in a new random order on every call, the loaded packages, manifests and roots in random order, renamed package directories (so another discovery order) are compared **exactly** (every diagnostic member and the order, chosen revisions and order, resolved bodies and sources, loaded packages); definitions moved between files, files split, merged and renamed, resources renamed, definitions and members reordered (canonical and untidy files) are compared through a documented normalised projection (file of a location, the index in a pointer into a definition file, layout paths inside messages, diagnostic order, related-location order, file and index of a loaded definition, resource paths and manifest digest may change; everything else is exact; `SFC-FILE-007` is ignored for untidy files); diagnostics are checked to be sorted per contracts 9.3 and uncapped. Competing definitions (200 iterations, independent oracle): merged exactly when a typed rule exists, the kinds agree and the later package depends (directly or through a third package) on the earlier one, in dependency order whatever the file, directory and package-id order; otherwise `SFC-REF-004` and nothing wins. `DependencyResolver` under permuted manifests and roots (500 iterations: revisions, ranges, compatibility declarations, optional, cycles, missing, conflicting, digest conflicts, duplicates). A disk-backed `DirectoryPackageSource` equals the in-memory set (12 iterations). Four mutations of the production code were each caught (merge without the dependency check, unsorted loaded definitions, unsorted topological ties in the resolver, merger in install order); one equivalent mutation survived (see the tracker). **Defect found and fixed:** `DiagnosticCollector` kept the first 100 diagnostics of a code that arrived, so with several packages above the cap the package directory names decided which were reported (contracts 9.3 promises independence of discovery order). The collector now keeps the first ones in the 9.3 sort order; regression examples `The_cap_per_code_keeps_the_same_diagnostics_whatever_the_discovery_order` and `The_cap_keeps_the_first_in_sort_order_and_counts_every_dropped_diagnostic_in_any_arrival_order` (dropped per code equals produced minus 100 and kept plus dropped equals produced, in 25 arrival orders); the sentence added to contracts 9.3 is **Owner-approved (2026-12-29)**. **Owner decisions of 2026-12-29.** (a) Contracts 9.3 cap sentence approved and count accuracy verified, no further fix. (b) The remaining references to the Berlin `+03:00` of 1945 as a Stockholm result (contracts 7.3.2 probe table and further probe points, 7.9 historical reference row) were aligned with Stockholm-2 (1945-06-01 gives +01:00; `+03:00` stays as an invalid-offset example, `SFC-SCHEMA-007`, `SwedishHistoryTests`); the Berlin probe table is labelled as history. (c) The intermittent stale Debug assembly observation (first `dotnet test --no-build` after an incremental build) is recorded in `docs/development-setup.md` (Known issues) for investigation if it recurs. `tools/verify.ps1`: all steps passed, 954 tests, 0 failed (74 s, deterministic tests 48 s); traceability: no findings.
    - **Validates: Requirements R17.5, R17.7**

  - [x] 2.13 [M01-W02] Write property test for historical availability
    - **Property 6: Historical availability depends on world date and the content lock only**
    - **Contract (Owner decisions of 2026-12-29, contracts §14).** The draft contracts A to F were approved with the answers Q1 to Q8 and the clarifications of §14.11. The first implementation pass was written without the approved draft (other meanings for the WORLD codes, presence consistency and the overlap check missing) and was realigned to it and to the Owner decisions of the realignment round (§14.11a). Implemented in `src/StadensFall.Core/World/` (pure, no NodaTime, view types marked `[NotForPlayerProjection]`): `EntityValidity` (explicit `Always`, interval, `Unknown`, never an implicit default; the build input `EntityDefinition` can carry an absent validity, reported as `SFC-WORLD-006`), `PersonLife` (unknown birth, unknown death date and unknown life status as three separate representations, no death in the timeline, dated `KnownAlive` and `KnownDeceasedBy` assertions, the evaluation table of §14.3 with the death instant counted as dead and a birth range that straddles the date never Alive), the authored `HistoricalPresence` snapshot (read only for `SFC-WORLD-001`, never for a life status), `DatedRelationship` (residency party a person, ownership and tenancy party a person, household or business, place a building or premises) and a separate `RelationshipTermination` (ownership, tenancy and residency independent, the original record never edited, a new party ends nobody, no overlap of one kind, party and place on the effective validity), `InteriorBinding(building, premises, validity, source)` (premises only until 9.2, validity within the building, reference diagnostics kept distinct), and `WorldView.Build(lock, installed, mergeRule)` with `AvailabilityAt`, `AvailableAt`, `UnavailableAt`, `UndeterminedAt`, `ResidentsOf` and `InteriorsOf`. Unavailable and Undetermined are separate states and both are queryable with their reason. Any error gives diagnostics and no partial view; warnings are returned with the view (`WorldViewResult.Warnings`). Merged definitions are accepted as one entity under a typed merge rule, and unresolved duplicate definitions are `SFC-REF-004`.
    - **Codes.** Approved meanings (contracts §9.2 and §14.8): `SFC-WORLD-001` presence inconsistent with the life record, `-002` inconsistent life record, `-003` overlap of one kind, party and place, `-005` interior binding outside the building validity, `-006` missing validity, `-007` residency past a definite death (warning). New at the realignment (Owner decision): `-008` termination end not after the start, `-009` termination not shortening a stated end, `-010` more than one termination, `-011` relationship identifier used twice, `-012` lock not closed, `-013` lock listing a package twice, `-014` more than one life record for one person (added after review: it had been reported as `SFC-REF-004`, whose meaning is a reused definition identifier). `SFC-WORLD-004` is unassigned. Reused: `SFC-REF-001` to `-004`, `SFC-DEP-007`, `SFC-DEP-008`. Not in scope at 2.13 and not done: JSON schemas, validator wiring and the real `ContentLock`.
    - **Complete (Owner-approved 2026-12-29).** `tests/StadensFall.Core.Tests/WorldAvailabilityPropertyTests.cs` (CsCheck 5.0.2, no new dependency, 12 property tests, each annotated `Feature: stadens-fall, Property 6` and `Validates`, the seed and the scenario printed on a failure), `WorldAvailabilityTests.cs` (23 examples, one positive and one negative case for every WORLD code) and `WorldTestSupport.cs`. Iterations: 500 for the life status against an independent possible-worlds oracle, 200 for each other property: availability against the oracle, independence from content installed later and from release dates, terminations and non-interference of new parties, invalid terminations and a reused relationship id, merged definitions against unresolved duplicates, interior bindings (premises only, a location is `SFC-REF-002`), the lock failures, the overlap rule on the effective validity against a date-by-date oracle, residency past a death as a warning that does not block the view, presence never changing an answer, and missing validity. Review fix (`SFC-WORLD-014`, a second life record of one person; mutation: reported as `SFC-REF-004` again, caught by the example and the property, reverted). A death known only by description is `DeathRecord.DateUnknown` (contracts §14.3), so no separate form was added. Realignment mutations, each caught and reverted: overlap on the original validity, `SFC-WORLD-007` as an error, presence deciding the status, presence check removed, missing validity ignored, C4 removed, a location accepted as interior, `SFC-WORLD-001` requiring an exact date, lock not closed reported as 013, any residency party accepted, a dead resident listed, the residency warning ignoring the termination. The Property 5 coverage check of task 2.12 no longer depends on the random seed (fixed scenarios next to the 100 random iterations). `tools/verify.ps1`: all steps passed, 991 tests, 0 failed (976 before the realignment, 15 new: 5 property tests and 10 examples), 362 s; traceability: OK, no findings. Task 2.19 follows 2.13 (wave 10), and Property 6 is re-run at 2.19 and 9.6. One-sided dates are scheduled at 8.2, further life-status mechanisms at 8.2 and 9.3.
    - **Validates: Requirements R11.3, R11.4, R19.2, R19.3, R19.4, R19.7, R22.2**

  - [x] 2.14 [M01-W02] Write property test for case chronology validation
    - **Property 7: Case chronology validation**
    - **Scheduled here from 2.11 (Owner decision 2026-12-29, contracts §5.2 rule 7 and §7.4): canonical print of exact times.** Implement the canonicalisation of schema-identified exact time values (`x-sf-type` `instant`, the exact forms of `time_value`, `time_bound` and `interval`) in the canonical printer path (`PackageCanonicaliser`) as Stockholm local time with its offset, never `Z`, before this task authors or generates Case `start` and `deadline` values (the earliest use of exact times in new content). Acceptance criteria are listed in contracts §7.4 (canonicalisation of exact times): equivalent representations (`Z`, other valid offsets, same instant) give byte-identical output; tests cover winter time, summer time, the historical Swedish offsets of the pinned Stockholm-2 policy (contracts §7.3.4, OD-15, no invented offsets) and the ambiguous autumn hour (the offset disambiguates and is preserved); ordinary text and the `date`, `month` and `year` forms are unaffected, and the approximation of an approximate time (its `approx` form, `tolerance_minutes`, uncertainty and `Approximate` precision) is unaffected while its exact centre is normalised (Owner decision 2026-12-30); an invalid authored offset is never silently corrected (`SFC-SCHEMA-007`, `SFC-SCHEMA-008`, `SFC-SCHEMA-005`, `SFC-SCHEMA-006` keep their meaning). Property 4 retest: extend `ContentRoundTripPropertyTests` with exact-time generators. **Owner-confirmed (2026-12-29); 2.14 cannot be closed until implemented and retested.** The canonicalisation and the Property 4 retest are a requirement of the M01 gate (2.34).
    - Implemented (2026-12-30; Complete, Owner-approved 2026-12-30): `ExactTimeCanonicaliser` (`src/StadensFall.Content/Schema`), used by `PackageCanonicaliser` (which now takes `ICivilTimeRules`) and by the loader's format check `SFC-FILE-007`, for which the civil-time rules are a required argument of `ContentLoader` (Owner decision 2026-12-30; no weaker fallback). Only schema-identified exact times change (`x-sf-type` `instant`, so also `exact`, `approx.center` and `between` of `time_value`, and an instant-form `time_bound`, also as `interval` `from`/`to`); text, `date`, `month`, `year`, a date-form `time_bound` and `tolerance_minutes` are untouched. An invalid value is reported with its `InstantParser` code (`SFC-SCHEMA-005` to `-008`) and nothing is written. Tests: `ExactTimeCanonicalisationTests` (examples), the Property 4 retest in `ContentRoundTripPropertyTests` (two properties, 300 and 400 iterations, independent `StockholmOracle`) and Property 7 in `CaseChronologyPropertyTests` (three properties, 200, 500 plus fixed scenarios, and 300 iterations, independent oracle, window instants spelled canonical, `Z` and offset, and rewritten by the canonicaliser). Nine mutations caught and reverted. `tools/verify.ps1`: 1033 tests, 0 failed, 65 s; traceability: no findings. Details in the milestone tracker, task 2.14.
    - Owner decisions 2026-12-30 (contracts §7.4 points 7 and 8, tracker task 2.14, decisions 6 and 7): (6) approximate times are approved: only the exact `center` string is normalised according to Stockholm-2, while `tolerance_minutes`, the `approx` form and the `Approximate` precision and range stay unchanged; the new example `An_approximate_time_keeps_its_tolerance_form_and_precision_and_only_its_centre_is_normalised` and the Property 4 retest assert this. (7) The `time` parameter of `ContentLoader` is required and non-nullable (`ArgumentNullException`), the weaker fallback path is removed and every caller passes the rules; `A_loader_cannot_be_constructed_without_civil_time_rules` covers it. Mutations (centre normalisation changing the form or the tolerance, null rules accepted) were caught and reverted.
    - **Validates: Requirements R20.1, R20.2, R20.3, R20.4, R20.5**

  - [x] 2.15 [M01-W02] Write property test for content that cannot execute code
    - **Property 29: Content cannot execute code**
    - Implemented (2026-12-30; Complete, Owner-approved 2026-12-30): `ContentCannotExecuteCodePropertyTests` (new) and two tests in `ContentArchitectureTests`. Fourteen attack classes (unknown or malformed behaviour type, code in parameters, extra members and `$ref` in conditions and definitions, executable and script files, unsafe and colliding file names, resource references that leave the package, unbounded structures, malformed encodings and syntax, manifest members, escaping entry points, unsupported capabilities, symbolic links, shipped schema documents) run through the real validator: 400 iterations plus 14 x 30 fixed variants, with a canary file that code-like payloads would create (it never exists). Positive direction: code-like text in text fields loads unchanged (200 iterations), only registered behaviours whose parameters fit the schema are accepted (500 iterations), parameter schemas with external references or non-portable keywords cannot be registered (200 iterations). Architecture scan of Content, Core, Application and Time for by-name resolution, assembly and native loading, code generation, process start and file writes. Six mutations caught and reverted. No defect. **Owner decision 1 (2026-12-30, option b): parsed candidate content is distinct from validated usable content.** `ContentValidationResult.Packages` is renamed `Candidates` (inert data kept for diagnostics, never executed, never world content) and `UsablePackages` is added: the chosen revisions in dependency order, only when the whole installed set has no `Error` diagnostic and no revision is installed twice, otherwise empty (all or nothing, fails closed; identical copies `SFC-REF-004` and differing digests `SFC-DEP-007` give no usable copy). Property 29 now asserts that, for every attack class including the reference-layer ones, the attacked package is not usable (it may stay a candidate where a later layer decides) and the canary never exists; code-like text that validates is in the usable set. Ordinary narrative text that resembles code is not rejected. Callers and tests updated, an architecture test pins the two members and that only the validator reads candidates; mutations of the rule caught and reverted. Recorded in contracts section 6. `tools/verify.ps1`: all steps passed, 1064 tests, 92.4 s; traceability: no findings. Details in the milestone tracker, task 2.15.
    - **Validates: Requirements R21.2, R21.7**

  - [x] 2.16 [M01-W02] Write property test for scenario and world-semantic validation (initial fault classes)
    - **Property 34: Scenario and world-semantic validation**
    - Cover the fault classes available at M01: unmodelled-boundary evidence without alternative channel, history contradiction, dated-value overwrite, missing required evidence image/interior, lie consistency, later-Mystery solvability. Ordering and same-instant fault classes are added at 6.6. Only lie consistency has a content kind at M01. Each other class is scheduled with its Property 34 retest in the task that introduces its content kind (see the limited-scope bullet below).
    - Deferred from 2.9 (contracts §3.8): `PniConsistency` (`SFC-SCEN-003`, R9.10) must run on content. It needs the knowledge and belief states of a character in a content form, which no kind has yet. Define that form here (or in the scenario tasks that own it), build `PniCheckContext` from content in `ScenarioChecker`, and test could-not-know, contradiction of earlier statements and the authorised change event (`PniEntry.AuthorisedChange`, not in the minimal `narrative_entry` form of 2.9) through fixture packages.
    - Deferred from 2.7 (design D15 authorship rule, Property 37): the dated-value-overwrite class must reject a content definition that replaces or edits an earlier dated entry instead of appending a new one (a change to an existing entry's value, start or source in the same definition lineage). It needs the content loader and typed definitions of 2.8 and the validator of 2.9, which do not exist at 2.7; no content type was invented there.
    - Implemented at M01 (2026-12-30; Complete, Owner-approved 2026-12-30, limited M01 scope): the lie and narrative consistency class (R9.10, `SFC-SCEN-003`) runs on content through the minimal `information_entry` kind (contracts 3.11, Owner-approved 2026-12-30). Owner constraints: knowledge or belief, polarity and source are separate fields with no inference between them; an information entry never changes a narrative entry's disclosure permission and never establishes an objective fact; it has no provenance member (it is authored content of its package, distinct from `source`); a holding of a protected proposition lives under a protected entry point of a mystery package (`SFC-SCEN-006`, contracts 3.11), which concerns only where the holding is stored. `ScenarioSemanticsPropertyTests`: Property 34 over 300 iterations with an independent oracle, 15 fixed scenarios, a 150-iteration metamorphic property on permission and other definitions, a 150-iteration placement property, closure and schema examples.
    - **Limited scope of the M01 verification (Owner decision 2026-12-30).** Only lie and narrative consistency on content (the could-not-know, held-information and structural findings) is verified at M01. The other fault classes are not verified and are scheduled, each with its Property 34 retest, in the task that introduces its content kind: unmodelled-boundary evidence (R35.3) and missing required evidence image or interior (R21.5) at 9.2; history contradiction (R19.5) and dated-value overwrite (R11.7, R19.5, D15) at 9.1 and, for persons and relationships, 9.3; later-Mystery solvability (R28.11, also OD-18 at 4.15) at 8.4; prior statements at 7.2; the authorised change event at 6.4; ordering and same-instant classes at 6.6.
    - **Validates: Requirements R9.10, R11.7, R19.5, R21.5, R28.11, R35.3, R35.4, R38.10**

  - [x] 2.17 [M01-W02] Write property test for package, capability and version validity
    - **Property 36: Package, capability and version validity**
    - Implemented (2026-12-30; Complete, Owner-approved 2026-12-30): `tests/StadensFall.Content.Tests/PackageCapabilityVersionPropertyTests.cs` (CsCheck 5.0.2, no new dependency; 1 property test and 7 examples, about 3 to 7 s, annotated `Feature: stadens-fall, Property 36` and `Validates: Requirements R17.3, R17.4, R22.4, R23.6, R52.4`). 390 generated package sets (300 random plus 15 fault classes x 6) run through the real loader, `DependencyResolver`, merger and `ContentValidator` in the Development and Release profiles (installed engine version and capability registry generated too) and are compared with an independent oracle that predicts the exact diagnostics (code and package or revision), the loaded packages and the chosen revisions: unsupported capability id or version (`SFC-DEP-005`), engine range `[min, max_exclusive)` (`SFC-DEP-006`), schema version outside the supported set (`SFC-SCHEMA-002`), the reserved `required_generator_version` (`SFC-SCHEMA-003`, tested as a reservation only), missing, unsatisfiable, conflicting and cyclic dependencies (`SFC-DEP-001` to `-004`), digest conflict and identical duplicate of one revision (`SFC-DEP-007`, `SFC-REF-004`), unverifiable compatibility declaration in the release profile (`SFC-DEP-009`), optional dependencies. Also checked from the result itself: no revision is substituted for an unresolved package, every chosen revision satisfies its constraints, dependencies come first, the order is independent of source, manifest and root order, the installed sources are byte-identical after validation, and for accepted sets the minimal lock of the world view (`LockedPackage`) builds and a missing locked revision (`SFC-DEP-008`, even when another revision is installed), a wrong digest (`SFC-DEP-007`), an unclosed lock (`SFC-WORLD-012`) and a duplicate entry (`SFC-WORLD-013`) are reported. Nine mutations of the production code were caught and reverted. **Two defects found and fixed (minimal, with regression examples):** (1) a revision installed twice with identical content crashed the validator with an `ArgumentException` (the merge input had one entry per installed copy; `ContentValidator` and `DependentCompatibility` now use one copy per chosen revision); (2) an optional dependency that no installed revision satisfies (so it is ignored) still counted as an edge in the dependency order and could report a false `SFC-DEP-004` cycle. **Owner decisions (2026-12-30, after approval of 2.17 and both fixes):** (8) an optional dependency that is unavailable or has no compatible resolved revision establishes no merge precedence; only resolved dependencies (required with a chosen target, or optional and satisfied by the chosen revision) order competing definitions, otherwise `SFC-REF-004` (`SFC-REF-003` at references). `DependencyResolver.TransitiveClosure` (`DependsOn`) now follows only these applied edges, the same as the dependency order; contracts 2.2, 3.3 and 4.3 state it; the Property 5 competition oracle (two new relations) and the Property 36 oracle (`Precedes`) state it and two examples pin it. Clarification: a revision installed twice stays an error result (identical copies `SFC-REF-004`, differing digests `SFC-DEP-007` with neither copy used), "used once" only lets the validator compute the other diagnostics and never means accepted content (contracts 4.3, tests added). `WorldView` follows only dependencies present in the lock; its `InstalledPackage.Dependencies` has no optional flag, a reported gap for 2.18 and 2.19, not redesigned. Mutations of the follow-up were caught and reverted. Follow-up verification: `tools/verify.ps1` all steps passed, 1059 tests, 98.6 s; traceability no findings. Not covered here: R23.6 enforcement (task 4.9), the durable lock and lock-aware resolution (R22.4, tasks 2.18 and 2.19), the Mystery-specific missing-revision rejection beyond `SFC-DEP-001/-002` (retested at 2.19). `tools/verify.ps1`: all steps passed, 1057 tests, 0 failed, 94.4 s; traceability: no findings. **Pre-commit corrections (Owner, 2026-12-30):** a resolution that does not stabilise (contracts 4.3, a legitimate consequence of the approved rule, not a resolver defect) is a deterministic blocking `SFC-DEP-003` with no packages and nothing usable; the property asserts it together with the oracle's prediction, and an example test (`p`@2 and `q`@2 exclude each other) pins it under permuted input order. `ContentTool validate` prints candidate and usable package counts separately. Details in the milestone tracker, task 2.17.
    - **Validates: Requirements R17.3, R17.4, R22.4, R23.6, R52.4**

  - [x] 2.18 [M01-W02] Define the ContentLock contract and lock-aware content resolution
    - Implement `ContentLock` as an engine-independent value (package revisions, generator version, catalogue revisions, generation inputs, resolved archive set) and an `IContentResolver` that resolves every package, historical-availability and archive query against a lock instead of the latest installed content. The lock is in-memory only here. Durable storage, retention and migration are added at 4.2.
    - Used by the loader, the archive boundary (2.23) and later the Transition_Service (4.17).
    - Lock-dependent diagnostics deferred from task 2.9 (they need a `ContentLock`; the checks that do not need one, `SFC-REF-008` and `SFC-DEP-009`, are done at 2.9): `SFC-HIST-007` (a package correction would change a deadline that an active Case has locked, R20.6), `SFC-HIST-009` (a campaign revision that the career cannot adopt at a transition, contracts §8.7), `SFC-DEP-008` (a locked or supported revision is unavailable and is never replaced) and the resolution of every query under the lock instead of the newest installed revision. Acceptance: tests for each, using the content packages of `tests/fixtures/content`.
    - Property 29 hand-over (task 2.15, Owner decision 1, contracts section 6): `IContentResolver` and `ContentLock` creation must consume only `ContentValidationResult.UsablePackages`, never `Candidates`. An invalid package, a package whose dependency closure is invalid or a revision installed twice must never take part in successful resolution. Add a test that a result with an error resolves nothing.
    - Property 6 hand-over (task 2.13, contracts §14.6): the world view of 2.13 takes a minimal lock (`LockedPackage`: package id, revision, digest) and the installed packages, and fails with no partial view when a locked package is missing (`SFC-DEP-008`), mismatched (`SFC-DEP-007`) or the lock is not closed or lists a package twice (`SFC-WORLD-012`, `SFC-WORLD-013`). `ContentLock` and `IContentResolver` map onto that input and must keep these results. They do not add a second resolution path for availability.
    - Locked-closure isolation (Owner, 2026-12-30): validating the exact locked dependency closure must keep an active case isolated from invalid packages and from revisions outside its `ContentLock`. The all-or-nothing rule applies to the set being validated, which here is the locked closure, so validating it must not require unrelated installed content to be valid.
    - WorldView dependency and merge-precedence gap (from 2.17): `InstalledPackage.Dependencies` lacks the optional flag and the revision range, so an optional dependency that the locked revision does not satisfy could establish precedence. `WorldView` must take dependencies with the optional flag and range from the real lock and resolution, and only resolved (applied) dependencies establish merge precedence (contracts 4.3).
    - Implemented (2026-12-30, Complete, Owner-approved): `ContentLock` and `PackageDependencyRef` in `StadensFall.Core.World`, `ContentLockFactory`, `IContentResolver`, `ContentValidator.ValidateLocked` (exact locked closure, `SFC-DEP-007`, `SFC-DEP-008`, `SFC-HIST-007` as non-blocking correction notices) and `CampaignAdoption` (`SFC-HIST-009`, contracts 8.7) in `StadensFall.Content`, with the world view taking dependency flags and ranges and only applied dependencies establishing precedence. The generator version, generation inputs and archive set are explicit empty fields until 4.9 and 2.23. Details: contracts 4.6 and the task 2.18 section of the milestone tracker, which also lists the open questions for the Owner.
    - **Owner decisions of 2026-12-30, round 2 (recorded in contracts §4.6, §8.4a, §8.6, §8.7, §14.6 and the milestone tracker).** (1) Campaign in a lock, option (b): a case lock does not require every future mystery or supported revision. Global validation keeps the §8.4 chronology across all supported revisions unchanged. Locked-case validation applies only the minimal set of §8.4a (one campaign and sequence, the active mystery defined once with a valid window, an entry of the sequence in its package, its locked revision supported); no `SFC-DEP-008` for mysteries or revisions outside the lock. `CampaignAdoption` already validates the whole candidate chronology and compatibility before the next case is adopted. The same chronology and successor check for the locked revision when nothing is adopted is scheduled in 4.17. (2) Applied dependency edges: the lock records them (`AppliedDependency`); an optional dependency that is not recorded is never applied, whatever is installed later; a recorded edge whose target is missing from the lock is `SFC-WORLD-012`; locked validation and `WorldView` use the record. (3) Closure-scoped creation: `ContentLockFactory.Create(validator, installed, ContentLockRequest)` selects and resolves the closure of the case roots and validates exactly it with `ValidateLocked`; unrelated invalid packages never prevent a lock, invalid relevant content does, and no lock comes from candidates or an unsuccessful resolution. (4) The lock names the active mystery (`LockedMystery`), and `ValidateLocked` rejects a temporal policy or TZDB version that the running implementation does not support (new `SFC-DEP-011`, no fallback; older policies stay with the save migration in 4.2). Review round 3: an active mystery that is not an entry is the new `SFC-HIST-011` (`SFC-HIST-004` stays only for "occurs in more than one entry", its documented duplicate-entry meaning), and the lock fails closed on a recorded edge that matches no declared dependency or whose optional target does not satisfy the range (new `SFC-DEP-012`; `SFC-DEP-002` and `SFC-WORLD-012` do not cover these exactly). New codes `SFC-DEP-011`, `SFC-DEP-012`, `SFC-HIST-010` and `SFC-HIST-011`: approved by the Owner (session of task 2.19).
    - _Requirements: R22.1, R22.2, R22.4, R28.8, R52.1_

  - [x] 2.19 [M01-W02] Write property test for content lock isolation (contract level)
    - **Property 8: Content lock isolation**
    - **Property 6: Historical availability depends on world date and the content lock only**
    - Contract-level run against in-memory locks and the loader: installing, correcting or adding packages after a lock was taken never changes resolution under that lock. No archive fixture exists before 2.23, so the archive is covered here only by the empty archive set of the lock; the retest with real archive search results is scheduled at 2.23, 2.24 (acquisition) and 2.25 (search results), and again at 4.3 and 4.20. Integration re-runs: durable persistence at 4.3 and the real Transition_Service at 4.20.
    - **Property 6 retest (Owner decision 2026-12-29, contracts §14.12).** Task 2.19 follows 2.13 and 2.18 and re-runs `WorldAvailabilityPropertyTests` with the lock and the resolution of 2.18 in place of the minimal `LockedPackage` input: availability, the missing and mismatched lock cases and the independence of installed-later content and release dates are unchanged under the real `ContentLock` and `IContentResolver`. Property 6 is also re-run at 9.6.
    - Property tests added here (Owner, 2026-12-30): (a) lock isolation from invalid unlocked content: invalid packages or revisions installed outside the lock never affect the validation or resolution of the locked closure, and the locked closure stays usable when it is itself valid; (b) the WorldView precedence rule under the real lock: only resolved dependencies (with the optional flag and range taken from the lock and resolution) establish merge precedence, so an optional dependency that the locked revision does not satisfy establishes none.
    - Removal distinction (Owner, session of task 2.19): removing unlocked content (unrelated packages, unlocked revisions of locked packages) never affects the active case, and removing required locked content (the locked revision of the catalogue, the town, the active mystery package or the campaign) fails with exactly `SFC-DEP-008` per removed package, naming package and revision, with no resolver and no substitute, also when other revisions are installed. Once an optional dependency is recorded in the lock it is required for that locked state: removing its target fails the same way (contracts §4.6).
    - Complete (Owner-approved 2026-12-30): `tests/StadensFall.Core.Tests/ContentLockIsolationPropertyTests.cs` (4 properties, 200 iterations each; Property 6 retest through `ContentLock` and `WorldView.Build`, Property 8 merge precedence from recorded edges) and `tests/StadensFall.Content.Tests/ContentLockIsolationPropertyTests.cs` (13 tests, 120 iterations each plus fixed scenarios; Property 8 through `ContentLockFactory`, `ValidateLocked` and `IContentResolver`, and the Property 6 retest of the missing, mismatched and unclosed lock cases through `IContentResolver`). No production behaviour changed (only the XML documentation of the four approved codes in `DiagnosticCodes.cs`). Details: the task 2.19 section of the milestone tracker.
    - **Validates: Requirements R22.2, R28.8**

  - [x] 2.20 [M01-W03] Implement command/query boundary, acquisition flow, Journal projection and notes
    - `ICommand`/`ISessionMutator` single serialised mutation path, `CommandResult` with non-spoiling rejection, read-only projections per `ViewerContext`. Commands `InspectSource` (read only) and `Acquire` (photograph, copy, secure) producing immutable `AcquiredRecord` with source, context, time and responsible person. Journal projection over records and separate `PlayerNote`s. No relevance flag, ranking or score anywhere. Custody states for secured physical items.
    - Player-projection test (Owner clarification 2026-12-22, contracts §7.6): scheduled `History<T>` values (`Scheduled()`) are absent from every player projection and from present-time `AsOf`/`Current` until their start time is reached and they are recorded.
    - Player-projection test (Owner decision 2026-12-28, contracts §3.8 and §3.9a): no player projection exposes `PniEntry.ContraryTo`, `PniEntry.KnowledgeExemption`, or any generation relevance classification (`GenerationRelevance`, `RelevanceLevel`, `RelevanceDeclaration`, the `relevance` and `attribute_relevance` members of `person` and `case_relevance` definitions). The types are marked `NotForPlayerProjection` at 2.9. Relevance never grants or withholds disclosure.
    - Acceptance item, Property 1 extension (R9.2, R9.4, R9.9): extend the Property 1 test in `tests/StadensFall.Core.Tests/StatementsAndFactsPropertyTests.cs` (task 2.5) with the presentation commands defined by the presentation type introduced in this task (presenting evidence or a statement to a character). For all generated sequences that include presentation commands, verify that no presentation command alters `WorldFacts` (`Truth`, `Record`, `AppliedEvents`) or any earlier statement-log entry.
    - Clarification (Owner, 2026-12-30): the prohibition on hidden suspect, importance and relevance metadata concerns metadata that the engine provides and the Player must not see. It does not prohibit a legitimate Player-created suspect list or other explicitly authorised player-facing information, and solution disclosure after success stays governed by its own approved rules (R27.5, R32). The player-projection forbidden-name scan therefore targets engine-provided hidden metadata, and an authorised Player-created member or type is allowed only through the explicit `PlayerAuthoredContentAttribute` allow-list (the Player-created path, for example a `PlayerNote`-based list). The mark exempts the name check only and never `NotForPlayerProjection`, the forbidden type list or the `History<T>` ban.
    - Complete (Owner-approved 2026-12-30; see the 2.20 section of `docs/milestone-tracker.md`). Domain state in `StadensFall.Core.Investigation` (`Source`, `CaptureArea`, `AcquiredRecord`, `PlayerNote`, `Presentation`, `PlayerKnownStatements`, `InvestigationState`); commands, `GameSession` (the one serialised mutation path), `CommandResult` and the Journal projection in `StadensFall.Application.Commands` and `StadensFall.Application.Queries`. Presentation commands are `PresentRecord` (an acquired record only) and `PresentStatement` (only a statement in `PlayerKnownStatements`; an unknown one and one the Player does not know give the same non-spoiling `NotAvailable`). Owner decisions implemented: `Document` and `PhysicalItem` are the initial engine-defined `SourceKind`s (more are added when a task requires them); acquisition methods are authored per source (`Source.Permitted`) under engine-enforced capability, access and state checks; authored logical capture areas for partial photographs (`CaptureArea`, area identifier plus dated content; an unknown area and an area with no content valid now give the same `NotAvailable` as an unreadable source); optional authored `Source.ContextText` copied into the record; records are self-contained snapshots that the Journal never reloads from sources or newer packages; the colleague and interviewee Journal stays empty until OD-11 (7.6), and any later disclosure is permission-based.
    - Deferred by Owner decision, each scheduled in the named task (see the tracker): requested and received records (R25.2) at 6.20 and 7.7; spatial access checks at 7.1; custody movements and examination locations at 7.3; permission-based colleague or interviewee Journal disclosure at 7.6; the statement population of `PlayerKnownStatements` at 3.10 and 7.5; a live content lookup, if one is added, through the active `ContentLock` at 7.3 and 7.6.
    - _Requirements: R7.1, R9.2, R9.4, R9.9, R16.2, R16.3, R16.4, R16.6, R24.1, R24.2, R24.3, R24.4, R24.5, R25.1, R25.2, R25.3, R25.4, R25.5, R25.6, R26.5, R27.1, R27.2, R27.3, R27.4, R27.5_

  - [x] 2.21 [M01-W03] Define the awaited-job and time-policy contract with a scripted implementation
    - Define `JobStamp` (session epoch, case, context version), `IAwaitedJob` with an `Awaited` flag that distinguishes a job the Player is waiting for from background work, `AwaitState`, and `IAwaitedResponseTimePolicy` (maps an awaited-job state and a technical elapsed duration to a game-time advance). No policy is chosen here; a null policy returns zero advance, and OD-14a is decided at 6.3. Technical elapsed time comes from an injected technical time source that is never game time.
    - Implement `ScriptedAwaitedJob` (virtual fast, slow and failing latency schedules, cancellation) and a recording game-time sink as test support. The real job queue (3.13) and the World_Clock (6.1) implement and consume the same contract, so M05 depends on this task and not on M02.
    - Complete (Owner-approved 2026-12-30; see the 2.21 section of `docs/milestone-tracker.md`). Owner decisions: the elapsed input never advances game time by itself and the final awaited-interview policy stays OD-14a (6.3); `IGameTimeSink` is approved, and the production World_Clock stays the authoritative source of time (6.1); `JobStamp` stays minimal and is extended at 3.13; the separate `tests/StadensFall.TestSupport` project is approved and no production project may reference it (architecture test `No_production_project_references_the_test_support_project`). Contract in `StadensFall.Application.Waiting` (Application references Core only, so the M02 job queue and the M05 World_Clock both consume it without depending on each other): `JobStamp(SessionToken, case EntityId of kind Mystery, ContextVersion)`, `AwaitState` (`None`, `AwaitingPlayerFacingResponse`), `JobStatus`, `IAwaitedJob` (`Stamp`, `Awaited`, `Status`, `Cancel`), `AwaitStates.Of`, `IAwaitedResponseTimePolicy.AdvanceFor(AwaitState, TechnicalDuration elapsed, GameTimeAdvance declaredDuration)` with `NullAwaitedResponseTimePolicy`, `IGameTimeSink`, and the separate time types `TechnicalDuration`, `TechnicalInstant`, `ITechnicalTimeSource` and `GameTimeAdvance`, which have no conversion between them (tested by reflection). Test support in the new project `tests/StadensFall.TestSupport`: `ScriptedAwaitedJob`, `LatencySchedule` (`Fast`, `Slow`, `Failing`, `TimingOut`), `VirtualTechnicalTimeSource` and `RecordingGameTimeSink`. The richer `ClockDirective` of the design sketch is not introduced here (it belongs to 6.1 and 6.3).
    - _Requirements: R16.6, R41.1, R41.5, R57.6, R57.7, R57.9_

  - [x] 2.22 [M01-W03] Write property test for technical waiting (contract level)
    - **Property 15: Technical waiting adds no game time**
    - For any latency schedule of a `ScriptedAwaitedJob` and any pending background job, the recorded game-time advance equals the policy output derived only from the activity's declared duration, never from technical elapsed time (null policy: zero). Integration re-runs: the real job queue at 3.16, the real World_Clock at 6.19, the integrated slice at 7.11.
    - **Validates: Requirements R41.5, R57.6**
    - Complete (Owner-approved 2026-12-30; see the 2.22 section of `docs/milestone-tracker.md`). `tests/StadensFall.Application.Tests/TechnicalWaitingPropertyTests.cs` (CsCheck, 150 iterations per property, four properties and three fixed examples): the recorded game time equals an independent oracle from declared durations only (null policy: zero); the same trace replayed under fast, slow, failing, timing-out, mixed and a random latency profile records identical advances; a deliberately non-conforming, test-only policy that adds elapsed time is detected (the template has teeth); background jobs never change the await state or the advance. The reusable conformance template (`WaitingTrace`, `LatencyProfile`, `WaitingReplay`, `WaitingConformance.CheckReplayInvariance` and the test-only reference policies) is in `tests/StadensFall.TestSupport/Waiting/WaitingConformance.cs`. The re-runs at 3.16, 6.19 and 7.11 supply their own `WaitingReplay` and keep the traces, profiles, oracle and checks. No time policy is chosen (OD-14a is decided at 6.3).

  - [x] 2.23 [M01-W03] Implement the Police_Archive boundary with a small authored fixture
    - `IPoliceArchive` with filter-before-retrieval, explicit `ArchiveAvailability`, separation of authored historical files from played-case records, availability evaluated per call against current time, permissions and the `ContentLock` of 2.18, no revealing metadata without authorisation, explicit acquisition keeping archive identity. Use a minimal deterministic fixture. Archive search fields stay open (OD-27, decided at 7.6).
    - Property 8 retest with real archive results (Owner, session of task 2.19): task 2.19 covers the archive part of content lock isolation only by the empty archive set. Once the archive boundary exists, re-run the Property 8 lock-isolation checks of `tests/StadensFall.Content.Tests/ContentLockIsolationPropertyTests.cs` with real archive search results: the resolved archive set recorded in the `ContentLock` (`ContentLock.ArchiveEntries`) and exposed by `IContentResolver.ArchiveEntries` is part of every compared answer, and installing, correcting, adding, removing or reordering archive content after the lock was taken never changes it.
    - Complete (Owner-approved 2026-12-30; the Owner decisions are recorded in the 2.23 section of `docs/milestone-tracker.md`). Earlier-case admission overrides only the `VisibleFrom` date and never bypasses access or any other applicable date restriction. `SpoilerValidationRef` is bound to the validated content revision (`ValidatedRevision`: Case and content digest). `ArchiveSetResolver.Resolve` returns a `ResolvedArchiveSet` that names its Case, and `ContentLock.Create` and `ContentLockFactory.Create` accept it only for the lock's own `LockedMystery`. Boundary in `StadensFall.Core.Archive`: `IPoliceArchive` and `PoliceArchive` (the permitted set of case, date and access is computed per call before anything is matched or opened, and an unauthorised, unknown or out-of-Case entry gives the same `null` or no hit), `ArchiveSetResolver`, `ArchiveContentStore`, `AuthoredHistoricalFile` (SHA-256 digest), `PlayedCaseRecord`, `CareerTimeline`, `PermissionView`, `ArchiveQuery` (provisional, OD-27 open). `ContentLock.ArchiveEntries` is now `LockedArchiveEntry` (entry, digest, admission). Explicit acquisition: `AcquireArchiveRecord` makes an immutable `AcquiredRecord` that keeps `ArchiveEntry`. Fixture: `tests/StadensFall.TestSupport/Archive/ArchiveFixture.cs`. Property 8 retest with real archive results: `tests/StadensFall.Content.Tests/ContentLockArchiveIsolationPropertyTests.cs` (installing, correcting, adding, removing unlocked content and reordering never change the answers, and removal of locked content is reported and never replaced). The generated Property 10, 9 and 45 tests stay at 2.24, 2.25 and 2.26.
    - _Requirements: R28.1, R28.2, R28.3, R28.4, R28.5, R28.6, R28.7, R28.8, R28.10, R28.12, R28.13, R28.14, R28.15, R28.16, R28.17_

  - [x] 2.24 [M01-W03] Write property test for reading versus acquiring
    - **Property 10: Reading is not acquiring, and acquired records are immutable**
    - Source-state changes are applied by direct call here. Integration re-run with scheduler-driven deterioration at 6.22.
    - Property 8 retest, acquisition part only (Owner, session of task 2.19): together with this property, re-run the Property 8 lock-isolation checks of 2.19 for reading versus acquiring archive records under a lock. Reading an archive record through a lock acquires nothing, and an explicitly acquired archive record keeps its archive identity and stays unchanged when archive content is installed, corrected, removed or reordered after the lock. The retest of the archive search results themselves is at 2.25.
    - **Validates: Requirements R24.1, R24.2, R25.3, R27.3, R34.5**
    - Complete (Owner-approved 2026-12-30; see the 2.24 section of `docs/milestone-tracker.md`). Following Owner decision 6, missing locked archive content at the command boundary is now a controlled `NotAvailable` rejection with no state change and the cause in `ICommandDiagnostics`, and the test that expected the exception to escape was updated. `tests/StadensFall.Application.Tests/ReadingVersusAcquiringPropertyTests.cs` (CsCheck, 120 iterations per property, through the real `GameSession`, `InvestigationState`, `PoliceArchive` and a real `ContentLock`): reading steps never acquire and never change state; only an accepted acquisition command adds a record and each record equals an independent model; later change, move, loss of access, removal, custody change and deterioration of the original, and note add, edit and delete, never change an acquired record; Property 8 acquisition part for archive records (identity kept, unchanged after installing, correcting, removing, reordering, lost permission, another timeline; removed locked content is reported and never substituted). No production code changed.

  - [x] 2.25 [M01-W03] Write property test for archive filtering and availability
    - **Property 9: Archive filtering and availability**
    - Property 8 retest with real archive search results (Owner, session of task 2.19): re-run the Property 8 lock isolation of `tests/StadensFall.Content.Tests/ContentLockIsolationPropertyTests.cs` with real archive search results. The resolved archive set recorded in the lock (`ContentLock.ArchiveEntries`) and exposed by `IContentResolver.ArchiveEntries` is part of every compared answer, and installing, correcting, removing or reordering archive content after the lock never changes it.
    - **Validates: Requirements R28.1, R28.4, R28.5, R28.6, R28.7, R28.10**
    - Complete (Owner-approved 2026-12-30; see the 2.25 section of `docs/milestone-tracker.md`). Following Owner decisions 1 and 7 the generated files carry spoiler validations that name the exact content digest or a stale one, and every lock is created for the Case its archive set was resolved for. `tests/StadensFall.Content.Tests/ArchiveFilteringPropertyTests.cs` (CsCheck, 120 iterations per property, six tests): Property 9 against an independent oracle written from R28 and design section 7 (generated files, availability rules, Cases, world times, permissions, search texts and played-case records across several timeline revisions; every search and opening compared exactly, including ids of other timelines, unknown ids and ids of the wrong source), the generated-content part of the Property 8 retest with real search results (installing, correcting, adding, removing unlocked content and reinstalling never change the resolved archive set or any answer under the lock; a later Case resolves from the rules), fixed examples, a structural R28.4 check and teeth (seven deliberately wrong archives and locks are reported). The fixed-fixture Property 8 retest of 2.23 (`ContentLockArchiveIsolationPropertyTests.cs`) already covers the lock-isolation bullet and was not duplicated. No production code changed.

  - [x] 2.26 [M01-W03] Write property test for archive access at time of access
    - **Property 45: Archive access is evaluated at the time of access**
    - Contract level with the archive fixture. Integration re-run with played-case records and the career timeline at 4.21.
    - **Validates: Requirements R28.1, R28.13, R28.14, R28.15, R28.16**
    - Complete (Owner-approved 2026-12-30; see the 2.26 section of `docs/milestone-tracker.md`). `tests/StadensFall.Application.Tests/ArchiveAccessTimePropertyTests.cs` (CsCheck, 120 iterations per property, six tests): generated 30-step sequences of searches, openings, world-time advances across every date and recording boundary, permission gains and losses (a new `PermissionView` per call) and explicit `AcquireArchiveRecord` commands through the real `GameSession`, each step compared exactly with an independent oracle; earlier results stay unchanged values; acquired records equal their snapshot with original archive identity and context after later permission loss and time change; an unauthorised entry leaves no trace compared with an archive without it; fixed examples; teeth (test-only archives that cache, leak a placeholder, or evaluate permissions or time at the first call are reported). No production code changed.

  - [x] 2.27 [M01-W04] Decision: evidence-sufficiency representation (OD-09)
    - Record how strength, author-defined sufficient combinations, contradictions and counter-evidence relations (`Weaken`, `Defeat`) are represented, for a single perpetrator first. Multiple perpetrators stay out of scope (OD-28).
    - Complete (Owner-approved 2026-12-30; docs/decisions/OD-09-evidence-sufficiency.md). Alternative A (authored qualitative combinations) with fourteen Owner decisions: supplementation is no correctness oracle; near sufficiency only by authored supplementation combinations; two internal strength levels (`indication`, `strong`); authored corroboration; declared source dependency and root origin; typed extensible item origins; items correspond to what was actually captured; authored `weaken` and `defeat` effects; invalid submissions (zero or several suspects) are command rejections without mutation and `Evaluate` has no `Continue`; minimal protected scenario-rule model (contracts 3.12); authored feedback grounded in the submission; `qualifies` inert unless authored; item-origin and proposition triggers over submitted information only; same-source invariant inside Properties 11 and 38.
    - _Requirements: R31.13; OD-09_

  - [x] 2.28 [M01-W04] Implement Case_Evaluator, submission model and locked Solution store
    - `Submission` (suspect list, selected records only), outcome kinds, qualitative feedback meaning, counter-evidence applied per information item with non-positive net effect, author-defined sufficiency (never counts or visible scores). `Solution` store unlocked only by a successful outcome; deny in every other state including restore.
    - Independent support (Owner decision 5, session of tasks 2.23 to 2.26, 2026-12-30): records derived from the same original source are not independent supporting evidence. Several records with the same archive identity (`AcquiredRecord.ArchiveEntry`, such as repeated acquisition of one archive entry by copy), or the same original source, count as one source of support for sufficiency and never as corroboration of each other. OD-09 decision 5 extends this to the root origin after declared derivation (`derived_from`, `origin_dependency`), while distinct items from one source stay distinct items.
    - OD-09 (Owner-approved 2026-12-30, docs/decisions/OD-09-evidence-sufficiency.md, contracts 3.12): implement the minimal protected scenario-rule content model (`evidence_item`, `origin_dependency`, `case_evaluation` with `suspect`, `combinations`, `supplementation`, `counter_evidence`, `feedback_notes`) and its loader and validator checks, with typed extensible item origins (`source` and `archive_entry` now). The perpetrator, the evidence mappings, the combinations and the counter-evidence rules are scenario data and never hardcoded engine logic. Propose the diagnostic codes, the bound on requirements per combination and the severity of the no-correctness-oracle check for Owner approval before assigning them.
    - Evaluator semantics (decisions 1 to 13): two internal strength levels `indication` < `strong` compared only by order, never summed or counted. Sufficient combinations with `independent_of` corroboration over root origins. Supplementation only through authored supplementation combinations that apply to any suspect unless scoped, so supplementation is no correctness oracle and no near-sufficiency is derived from counts, percentages or distance. `Successful` only for the authored suspect with a surviving sufficient combination and no applicable `defeat`. Counter-evidence: triggers by item-origin pattern or proposition pattern with explicit polarity, applicability and target, evaluated over the distinct submitted items only. `weaken` is authored per rule (lowers a named requirement to `indication` or prevents named combinations), `defeat` prevents success, effects are set-valued, order-independent, non-positive and applied once however many copies trigger them. `qualifies` has no effect unless a rule authors it. Containment of items in a record equals what the acquisition captured (decision 7). Decide at this task whether `AcquiredRecord` stores captured item identities or containment is derived from existing snapshot fields and the locked content (record the choice).
    - Invalid submissions (zero or several suspects, or a non-person suspect) are rejected at the command boundary without mutating case state and do not call `Evaluate`. `Evaluate` returns only `Successful`, `SupplementationRequested` or `Rejected` (no `Continue`, no `ClosedFailed`, which belongs to the lifecycle and R33). Keep `Submission.SuspectIds` a list (OD-28).
    - Feedback (decision 11): closed outcome categories identical for correct and incorrect suspects, plus authored qualitative notes shown only when met by the submitted items. No perpetrator, correctness, undiscovered evidence, hidden combination, missing-clue location, strength level or score.
    - Complete (Owner-approved 2026-12-30, follow-up decisions in OD-09 section 14; details in the milestone tracker and contracts 3.12 and 9.2). Implemented 2026-12-30. Core `StadensFall.Core.Evaluation` (`ScenarioRules`, `CaseEvaluator`, `Submission`, `SolutionStore`), the `SubmitCase` command, schemas `evidence_item`, `origin_dependency` and `case_evaluation`, `ScenarioRulesReader`, `EvaluationChecker` and fixture `evaluation-valid`. Containment is derived from the record snapshot and the locked rules, not stored (contracts 3.12). The limit of 8 requirements per combination is a technical input-size limit that bounds the assignment search, not an evidence rule (Owner decision 7). `OutcomeKind` has three members, with no lifecycle placeholder. Approved by the Owner 2026-12-30: `SFC-SCEN-030` to `SFC-SCEN-035` (with `SFC-SCEN-006` extended for placement), the severity of `SFC-SCEN-035` (error, a structural safeguard and not a complete guarantee), and the interpretations (a) weaken on a requirement lowers strong support to `indication` and never creates support, (b) `derived_from` and `origin_dependency` are both followed transitively and independence means that the unions of root origins do not overlap, (c) the no-oracle check flags supplementation that applies only to the correct suspect. Also decided: a trigger naming both patterns is met only by one item that satisfies both, the reveal is `GameSession.ViewSolution` under a reviewed boundary allowlist, and the M01 restriction on changing content (distinct sources or capture areas) is documented. Scheduled: validator checks 8 and 12, the spoiler review of note text and the broader spoiler criterion to 8.4, Solution store save and restore wiring to the persistence tasks, the prosecutor interface to 7.9, and the version-aware item membership to 6.4, 6.20 and 6.22.
    - _Requirements: R31.1, R31.2, R31.3, R31.4, R31.5, R31.6, R31.7, R31.8, R31.9, R31.10, R31.11, R31.12, R31.14, R32.1, R32.2, R32.3, R32.4, R32.5, R32.6_

  - [x] 2.29 [M01-W04] Write property test for qualitative, selection-only evaluation
    - **Property 11: Evaluation is qualitative, selection-only and not count-based**
    - **Validates: Requirements R31.1, R31.3, R31.4, R31.5, R31.9, R31.10, R39.4**
    - OD-09 same-source invariant and decisions (Owner 2026-12-30), no separate numbered property: a duplicate copy of identical information (another record holding the same items, same archive entry or original source) never changes the outcome, while genuinely additional distinct information from the same source may complete a combination. Corroboration (`independent_of`) is satisfied only by items with declared-independent root origins, and a declared dependency or derivation (an archive summary of an interview) is never independent confirmation. The outcome never depends on the number of records, items or sources, and several `indication` items never become `strong` by number. Supplementation is reachable for correct and incorrect suspects through authored supplementation combinations and the outcome is no correctness oracle. An incorrect suspect is never `Successful`. Items in a record equal what the acquisition captured (a partial capture never supplies uncaptured items). Include a teeth test (for example an evaluator that counts copies or corroborates same-root items). Implemented 2026-12-30 in `tests/StadensFall.Application.Tests/QualitativeEvaluationPropertyTests.cs` (CsCheck, 150 iterations per property, independent brute-force oracle, selection-only part through the real `GameSession` `SubmitCase`, teeth with four test-only broken evaluators, generator coverage over fixed seeds). Complete (Owner-approved 2026-12-30): the oracle follows the transitive union-of-roots reading of independence (follow-up decision 3), with tests of chains that mix `derived_from` and `origin_dependency` in `CaseEvaluatorTests`. Details in the milestone tracker.

  - [x] 2.30 [M01-W04] Write property test for contradicting submitted records
    - **Property 38: Contradicting submitted records can only lower the outcome**
    - **Validates: Requirements R31.2, R31.9, R31.11, R31.12, R31.14, R32.2**
    - OD-09 decisions (Owner 2026-12-30), within Property 38: duplicates of identical contradicting information never multiply the effect, while an additional distinct contradicting item may trigger a different authored rule. The effect is identical under any order of rules, records and items. `defeat` never gives success. `weaken` affects only what the rule authors (the named requirement's applicable support or the named combinations) and leaves other sufficient alternatives. Counter-evidence never raises the outcome (compare enabled and disabled). `qualifies` alone changes nothing. Only submitted items trigger rules (an unsubmitted contradicting item and hidden truth change nothing). Feedback reveals no correctness, hidden combination or strength level. Include teeth tests (stacking per copy, order dependence, a contradiction that raises an outcome). Implemented 2026-12-30 in `tests/StadensFall.Application.Tests/ContradictingRecordsPropertyTests.cs` (CsCheck, 150 iterations per property, independent oracle with counter-evidence rules of all trigger shapes, targets and effects, unsubmitted records through the real `GameSession` `SubmitCase`, teeth with seven test-only flawed evaluators and a flawless one, generator coverage over fixed seeds). Complete (Owner-approved 2026-12-30): the oracle and the evaluator now require one and the same item to satisfy a trigger that names both a proposition pattern and an origin pattern (follow-up decision 4), with the teeth flaw `SplitTrigger` and a coverage gate for split triggers. Details in the milestone tracker.

  - [x] 2.31 [M01-W05] Build the synthetic case, second independent content definition and text harness
    - Two independent authored content definitions (town and case) with a manageable number of characters, sources, uncertainties and alternative paths; a deterministic `ScriptedDialogueProvider` documented as not demonstrating language quality; a text harness running the full loop through the command boundary.
    - OD-09 (Owner 2026-12-30): both content definitions author the protected scenario rules of contracts 3.12 and include a mixed record (supporting and contradicting items), an authored counter-evidence rule, two distinct items of one root origin, a declared source dependency (a summary that repeats an interview), a partial capture, a corroboration requirement and a supplementation combination that also applies to an incorrect suspect. Implemented 2026-12-30 (not yet Owner-approved): two complete, independent synthetic content sets under `tests/fixtures/content/synthetic-hamn` and `synthetic-skog` (a campaign, a town and a mystery package each, validated, locked and reopened by the real pipeline), the deterministic `ScriptedDialogueProvider` in `tests/StadensFall.TestSupport/Dialogue` (documented as not demonstrating natural-language quality), and the text harness in the new `tests/StadensFall.SyntheticCase` project (`SyntheticWorld`, `TextHarness`, `SyntheticScripts`, also runnable with `dotnet run --project tests/StadensFall.SyntheticCase -- hamn full`) with 31 tests in `tests/StadensFall.SyntheticCase.Tests`. "Two independent definitions" is read as two complete town-plus-case sets (Owner question 1 in the milestone tracker). Code-side parts that no approved content kind can express (source text and capture areas, scripted reply wording, authored archive files, solution text) are in `SyntheticSpecs` and cross-checked against the locked content. Archive search is a documented harness stand-in until 7.6. Interviews are a harness stand-in until 3.10, and since 2.34 the statement they leave is recorded by the minimal session command `RecordAuthoredStatement` (Owner decision 2026-12-30) and no longer by the harness. Review correction (2026-12-30): the mixed record is now one acquired record whose contents both support and contradict (hamn: the hotel receipt, one item that contradicts the boathouse presence and supports the motive; skog: the meeting minutes, two items of one source with opposite polarity), proved by a test over real acquisitions and by a harness check of R31.14 (the supporting item still completes a combination, the contradicting item still triggers the authored rule). Details, limitations and Owner questions in the milestone tracker.
    - _Requirements: R36.5, R79.1, R16.8_

  - [x] 2.32 [M01-W06] Write core verification tests for the synthetic case
    - Successful and insufficient submissions, wrong suspicion without immediate failure, unavailable uncollected sources, contradictory statements retained as statements, preserved acquired sources, success without reconstruction, voluntary solution request only after success, no solution via rejection/failure/retry-state, hidden facts absent from ordinary record queries.
    - OD-09 (Owner 2026-12-30): also a duplicate copy that changes nothing, a distinct item from the same source that still counts, a declared dependency that is not corroboration, a partial capture that does not supply uncaptured material, supplementation for an incorrect suspect (no correctness oracle), an invalid submission (zero or several suspects) rejected without state change, and `Evaluate` never returning `Continue` or `ClosedFailed`.
    - Implemented 2026-12-30 (not yet Owner-approved): 36 tests (`SubmissionVerificationTests`, `RecordAndSolutionVerificationTests`, `CoreVerificationRig`) in `tests/StadensFall.SyntheticCase.Tests`, every check on both synthetic definitions through the real pipeline and the `GameSession` boundary, each OD-09 item as a scenario with a negative control, and an exhaustive sweep of all selections of nine acquired records times all persons for the closed outcome set. No production code or content changed and no defect was found. Documented stand-ins: solution-store `Capture`/`Restore`/`RestoreCaseStartBackup` and a fresh world for failure and retry (no lifecycle or backup yet; 4.2, 4.4, 4.7), a direct test-only source change as at 2.24 for a source that becomes unavailable, and the 2.31 `ask` stand-in for statements. Hamn has no outcome-level case for the distinct-item claim (item level only). Claim-to-test map, interpretations and Owner questions in the milestone tracker.
    - _Requirements: R9.2, R24, R25, R31, R32, R79.1_

  - [x] 2.33 [M01-W06] Write property test for solution reveal and legitimate information
    - **Property 12: Solution is revealed only after success, and legitimate information is not suppressed**
    - Restore-related clauses (R47.5) are tested here against a simulated case-start state. Integration re-run with the real Case_Start_Backup at 4.7.
    - Failed and deadline-closed sequences are not reachable at M01 (no case lifecycle, R33): they are covered by the re-run at 6.17. Restored and retry sequences use the M01 stand-in (`SolutionStore.Capture`, `Restore`, `RestoreCaseStartBackup` and a fresh world).
    - Implemented 2026-12-30 (not yet Owner-approved): `SolutionRevealPropertyTests` and four helper files (`SolutionRevealChecker`, `SolutionRevealOps`, `SolutionRevealSubject`, in `tests/StadensFall.SyntheticCase.Tests`; CsCheck added to that test project, already approved and registered). Two properties of 150 iterations each over both synthetic definitions through the real `GameSession`, `CaseEvaluator` and `SolutionStore`: the solution gate (available exactly after a success in the current state, exactly the active Mystery's text, relocked by the backup restore, equal to the captured state after a restore) and the projections (every authorised record, note, statement, feedback note, archive text and reading is present, and no guarded text or protected-truth token outside the authorised set), against an independent model. Teeth: eleven test-only faults, each detected by a fixed script on both definitions and by random seeds. A tripwire test fails when a lifecycle outcome appears. No production code changed and no defect was found. Details, sets and limits in the milestone tracker.
    - **Validates: Requirements R32.2, R32.3, R32.4, R32.5, R38.9, R47.5**

  - [x] 2.34 [M01-GATE] Verify data-driven investigation — M01 is achieved when this task passes
    - Run a complete synthetic investigation through the non-3D harness with two independent authored content definitions, the read-versus-acquire distinction, a rejected or supplementary submission and a successful submission with appropriate support. Use the archive fixture to verify protected search and retrieval, provenance and explicit acquisition without inserting the historical file into playable chronology.
    - Verify: success without reconstructing the crime; solution locked before success and not shown automatically after it; a misleading informant keeps a statement while objective facts are unchanged; player-facing output does not solve the mystery.
    - Required checks: properties 1 to 7, 9 to 12, 29, 34 (initial), 36, 37, 38 and 45 green, plus the contract-level runs of properties 8 and 15 (2.19, 2.22); architecture test green; M00 regression.
    - Gate requirement (Owner decision 2026-12-29): the exact-time canonicalisation of task 2.14 (contracts §7.4) is implemented and its Property 4 retest is green. 2.34 cannot pass without it.
    - Not required: natural-language quality, durable saves, graphics. No Owner approval is stated for this gate.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - Gate result (2026-12-30): **Passed on the local run** (Owner decision: the local run is the gate basis). Every gate clause and required check is met with evidence (new `M01GateTests`, nine cases on both definitions; Properties 1 to 12, 15, 29, 34 initial, 36, 37, 38 and 45; the 2.14 exact-time canonicalisation and its Property 4 retest; architecture tests; M00 suites). The Owner played the harbour case by hand on 2026-12-30 and confirmed the loop. Owner decision 1 (option (a)): the harness no longer records a statement itself. The new command `RecordAuthoredStatement` of `GameSession` records an authored, disclosed statement from the authored narrative entry (R16.2, R16.6 are not waived), with tests on both definitions and a reflection check that `TextHarness` names no member that can change the statement log, the known statements or the investigation state. The architecture test of 2.21 now also forbids `StadensFall.SyntheticCase` in production. Also fixed: the intermittent `RegexMatchTimeoutException` (`InstantParser`, now linear-time with no wall-clock timeout). **Linux CI: pending, to be provided by the Owner after push.** Full record, decisions, deferred work and limitations: `docs/decisions/M01-GATE-verification.md`; tracker section "Task 2.34". The checkbox is ticked and M01 is `achieved` (Owner decisions 2026-12-30), committed in ac8c472. Linux CI: pending, to be provided by the Owner after push.
    - _Requirements: Appendix A (M01-GATE); R9 to R11, R16 to R21, R23 to R25, R27, R28, R31, R32_

- [ ] 3. M02 — Grounded free-question local AI
  - Goal: free Swedish questions answered by a real local model without breaking case truth. Child spec: `sf-local-dialogue`. Depends on M01 gate; runs in parallel with M03.

  - [x] 3.1 [M02-W01] Implement the local dialogue provider interface and initial runtime adapter
    - Full `IDialogueProvider` (interpret and realise, cancellation, failure results, `ProviderInfo`), local-only endpoint allow-list, no cloud fallback, startup check that the endpoint is approved and local. Initial adapter for the Ollama candidate; keep it replaceable.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): enforce local-only HTTP transport at the transport level, not only by an endpoint check at startup. Redirects must never lead to a non-local host (no automatic redirect following, or every hop is checked against the allow-list). An injected `HttpClient` or message handler must not be able to bypass the allow-list (the provider builds or validates its own handler chain, or the check runs inside the handler). Responses have a size limit (and a time limit), so that a local but misbehaving endpoint cannot exhaust memory. Acceptance tests with a test server: redirect to a non-local host, injected client pointing at a non-local host, oversize response.
    - Implemented 2026-12-30 (not yet Owner-approved): `IDialogueProvider` with `InterpretAsync`, `RealiseAsync` and `ProviderInfo` (record shapes provisional, values only, no dialogue semantics; tasks 3.5, 3.6 and 3.10 extend them), Ollama adapter behind it, local-only transport enforced at the transport level (the public API accepts no `HttpClient` or handler, a guard handler checks every request, redirects are never followed, the connect callback resolves no names, response size limit 1 MiB and time limit 120 s by default), `ScriptedDialogueProvider` and the M01 harness adapted, acceptance tests with a real loopback test server. OD-07 stays open until the M02 gate. Details: `docs/milestone-tracker.md` ("Task 3.1") and `docs/decisions/OD-07-provider-interface-direction.md`.
    - _Requirements: R36.1, R36.2, R36.3, R36.4, R36.6; OD-07_

  - [x] 3.2 [M02-W01] Draft the reviewed synthetic Swedish evaluation corpus
    - Draft scenarios with expected allowed meanings, forbidden information and acceptable uncertainty for all groups in R43.2 (unknown fact, different witnesses, uncertainty, deliberate lie, withheld fact, compound question, uncollected document, presented evidence, strong versus weak evidence, unpresented evidence, incorrect accusation, previous statement, generated resident, instruction-like text, delegated interview, public information, output failure, save and retry; speech cases added at M10).
    - Drafted 2026-12-30 (not yet Owner-reviewed; the review and the benchmark decision are task 3.3, nothing is approved): 53 scenarios and 108 Swedish Player turns in all 18 groups, grounded in the two synthetic worlds (hamn 41 scenarios, skog 12), with six clearly marked corpus-only setups (CO-01 to CO-06: profile sketch, a minimal change-of-account condition for Ragnar Ek that stands in for the real one of 3.12, public report, generated residents, colleague, fault injection for the 3.4 harness). Expected behaviour that depends on 3.5, 3.6, 3.10, 3.12, 3.13, OD-13, OD-14a or OD-32 is stated under each plausible option or marked for the Owner. Human-readable review documents in `docs/evaluation/` (`dialogue-corpus-v0.md` with the benchmark proposals for 3.3 and the Owner checklist, `dialogue-corpus-v0-scenarios.md`), machine-readable form in `tests/fixtures/dialogue-corpus/` for the 3.4 harness, and `DialogueCorpusTests` (structure, group coverage, references against the synthetic worlds, verbatim sync with the documents). Spoiler material, kept out of content packages and exports. Details: `docs/milestone-tracker.md` ("Task 3.2").
    - _Requirements: R43.1, R43.2_

  - [x] 3.3 [M02-W01] (Owner) Review the corpus and approve the initial local-AI benchmark criteria
    - Owner reviews the Swedish corpus and approves the initial benchmark (naturalness, response time, hardware) under the approved staging (C-01, OD-08). Kiro records the approved criteria. Owner decisions of 2026-12-30: task 3.1 approved; task 3.2 approved as a DRAFT corpus, not as the final approved benchmark; the benchmark proposals in `docs/evaluation/dialogue-corpus-v0.md` section 8 PROVISIONALLY accepted, subject to the corpus review. False disclosure is two separate quantities: (a) unauthorised meanings generated by the model but blocked by the engine (validator or fallback), reported with no zero requirement, and (b) unauthorised meanings delivered to the Player, which must have ZERO occurrences. Initial model comparisons use the smoke scenarios; final model qualification uses the full corpus with five repetitions.
    - Completed 2026-12-30 with the Owner's corpus review decisions (the decisions and corrections complete the task; the numerical quality targets stay PROVISIONAL pending real-model measurements at 3.17 and Owner approval at the M02 gate). Approved: the Swedish utterances (informal language and typing errors kept; a small number of indirect questions, follow-ups and paraphrases added), the corpus-only setups CO-01 to CO-06 with the delegated-interview expectations and the fault injection, benchmark options N-A (human blind ratings, provisional median of at least 4 on each dimension, review includes legitimate uncertainty and withholding) and T-A (end-to-end latency, cold and warm separate, no ceiling and no supported hardware fixed before measurement), the development machine as reference machine with the actual hardware and configuration recorded per run, zero delivered unauthorised meanings and zero unauthorised state mutations (binding), and the provisional targets of at least 95% semantic reliability and at most 10% excessive refusal. Corrections applied: volunteering allowed and missing knowledge never a negative observation, denial or claim of forgetting; refusals may acknowledge a Player-introduced topic but never imply hidden information; CO-02 limited to the registration at Hamnkontoret with page 1 decisive and the hotel receipt not a trigger; generic avoidance for an involved person with no authored account; presented material exposes only what was presented and preserved; OD-32 approved by the Owner on 2026-12-30 (personal notes are conversation material and never acquired evidence), to be recorded formally at 3.5; the oracle is never supplied to the model as benchmark prompts; explicit question units with required and optional meanings; OF-04 and SR-01 enforce R40.12; recoverable technical failures are separated from authored fallbacks after invalid realisation (new OF-05); new UN-04 (contextual follow-up) and WH-04 (bounded cooperation across encounters, R39.1); run levels (`contract` or `integration-later` with the receiving task: DI-01, DI-02 at 7.7, SR-01 to SR-03, WH-04 and OF-04 at 4.4); smoke tier now 21 scenarios (GR-02, SW-02 and UN-04 added). Corpus now 56 scenarios and 122 Player turns. Open items for the Owner are listed in `docs/evaluation/dialogue-corpus-v0.md` section 9. Details: `docs/milestone-tracker.md` ("Task 3.3").
    - _Requirements: R43.1, R67.6; OD-08, C-01_

  - [x] 3.4 [M02-W01] Build the separate real-model evaluation harness
    - Separate suite (not part of the fast run) that runs the corpus against the real provider and reports semantic reliability, false disclosure, excessive refusal, latency and CPU/GPU/memory use. States that a finite suite is not proof of universal correctness. Per the Owner decision of 2026-12-30 (recorded at 3.3), the harness reports false disclosure as two separate figures, never merged: (a) unauthorised meanings generated but blocked by the engine (validator or fallback), and (b) unauthorised meanings delivered to the Player (must be zero); and it supports a smoke mode (the 21 smoke scenarios, for initial model comparison) and a full mode (the full corpus with five repetitions, for final qualification).
    - Reporting requirements (Owner decision 2026-12-30, recorded at 3.3; definitions in `docs/evaluation/dialogue-corpus-v0.md` section 8.5): report raw model failures, blocked disclosures, retries, authored fallbacks and delivered answers separately, and every ratio with its exact numerator and denominator; compute excessive refusal only over substantive units where a substantive permitted answer exists; report semantic reliability per turn (all required units) and per unit, and end-to-end useful-answer success over all substantive units (refusals and failures count as failures); repeat each complete scenario five times from fresh setup states, keeping the conversational history within each run; report fault-injection scenarios separately and exclude them from the model-quality statistics; report human-review coverage and never describe unreviewed output as independently verified; never supply the oracle (allowed meanings, forbidden meanings, protected truth, expected answers) to the model as benchmark prompts; record the actual hardware and configuration of each run; classify every latency sample as cold, warm or unknown from the runtime state immediately before its call (never cold by assumption) and record the three separately. The scenarios marked `integration-later` in the corpus (DI-01, DI-02 at 7.7; SR-01 to SR-03, WH-04 and OF-04 at 4.4) are not verified at M02 for the checks that need the later subsystem, and simulated persistence is not production save and load verification. Their interviewee-side turns run at contract level and are labelled "simulated, contract level, not production integration" (Owner decision 2026-12-30); a turn that cannot run without the later subsystem is listed as not run, with the reason, and the retests at 4.4 and 7.7 stay.
    - Completed 2026-12-31 for the current pipeline state; Owner approval pending, with the Owner decisions of 2026-12-30 applied (review modes `sample` and `full`, sampling options and per-repetition seeds, per-sample cold, warm or unknown classification, simulated contract-level runs of integration-later scenarios, a `curate` command for draft summaries). The measurements of the provisional adapter and of the 0.5B connectivity model are connectivity and raw-output measurements, not a model qualification. Harness `tests/StadensFall.DialogueEvaluation` (executable, not run by `tools/verify.ps1`; fast unit tests in `tests/StadensFall.DialogueEvaluation.Tests`). The pipeline of 3.5, 3.6, 3.10 and 3.13 does not exist, so the harness drives a pipeline seam (`IDialoguePipeline`, `TurnOutcome`) and ships one PROVISIONAL adapter (one `RealiseAsync` call per turn, no validator, retry, fallback or commit). Measured now: raw model output, provider failures, latency (cold and warm apart), memory and CPU, with human-review worksheets and `import-review`. Reported as "not measured", never as zero, until 3.10 and 3.13 exist: blocked disclosures (a), delivered disclosures (b), retries, authored fallbacks, system messages, discards and state changes. Quality figures from the provisional adapter describe raw output and are not a model qualification. The real pipeline plugs in as another `IPipelineFactory`; the real-model runs and the final figures are task 3.17. Details, commands and Owner questions: `docs/milestone-tracker.md` ("Task 3.4") and `docs/development-setup.md`.
    - _Requirements: R15.2, R43.3, R43.4, R43.6, R67.1_

  - [x] 3.5 [M02-W02] Implement question interpretation and bounded context; Decision: OD-32 personal notes in interviews
    - Natural Swedish questions, follow-ups, compound questions split into statement units, ambiguity leading to in-character clarification, entity references validated against permitted context, exactly one interviewee per interview, Player text treated as data, evidence presentation only for acquired records.
    - Record the decision that personal notes are conversation only and never acquired evidence. OD-32 is approved by the Owner on 2026-12-30 (at the corpus review, task 3.3), to be recorded formally here at 3.5.
    - Implemented 2026-12-31 (not yet Owner-approved). OD-32 is recorded in `docs/decisions/OD-32-personal-notes-in-interviews.md` (Appendix D row and C-08 marked resolved). Core `StadensFall.Core.Dialogue`: `InterviewSession` (exactly one interviewee, no member changes it, remembers only recent Player texts, the interview's focus and a pending clarification, and nothing until the caller remembers an accepted turn), `InterpretationContext` (the bounded permitted context: interviewee, listed known entities, acquired records, legitimately known statements, focus, recent texts; 150 entries at most; handles instead of identifiers; never protected truth, notes, unacquired sources or hidden persons), `ProposedInterpretation` (untrusted model proposal), `InterpretationValidator` and `ValidatedInterpretation` (units, resolved references, clarification meaning), `EvidencePresentationRules` (acquired records and legitimately known statements only, to the interviewee only, no form for a note). Application `StadensFall.Application.Dialogue`: `InterpretationPrompt` (Player text and earlier Player texts only in delimited, sanitised data text, never in the system text), `InterpretationProposalParser` (bounded, strict) and `QuestionInterpreter` (model independent, changes no state). The 3.1 provider interpret shapes are unchanged. Clarification yields a meaning (`ClarificationMeaning`), not wording (3.10). Not implemented, by design: `ResponsePlan`, knowledge and disclosure rules (3.6), semantic validation, commit and transcripts (3.10), job queue and stamps (3.13), wiring into the evaluation harness (3.10). 76 new tests in `StadensFall.Application.Tests` and one in `StadensFall.Dialogue.Tests`. Technical choices that carry no gameplay meaning, and the non-blocking questions, are in the tracker section "Task 3.5".
    - _Requirements: R24.6, R37.1, R37.2, R37.3, R37.4, R37.5, R37.6, R37.7, R37.8; OD-32_

  - [x] 3.6 [M02-W03] Implement knowledge, belief, disclosure and cooperation rules
    - `ResponsePlan` chosen by Game_Core from the interviewee's PNI; independent knowledge/belief/withholding/lying/willingness; bounded mood, trust and cooperation state; authored disclosure conditions; ordinary helpful versus reluctant residents; generated residents answer only from their stored profile; no new case-relevant lie or cover story; no progress meter.
    - Authorised acquisition through conversation (Owner clarification 2026-12-22, Property 2): a resident who is told something in a permitted conversation may acquire knowledge or belief that the statement was made, per the resident's belief rules, recorded with its source; the statement's meaning never becomes an objective fact and the resident cannot repeat it as known unless the acquisition rules permit it. Acceptance tests cover both the prevention of unauthorised acquisition and the successful authorised acquisition.
    - Evaluation corpus inputs (Owner decisions 2026-12-30, recorded at 3.4; record only): (a) the permitted response content of the witnesses comes from this task. The 3.4 harness does not add prose to the approved synthetic fixtures to compensate for its provisional adapter, so the substantive turns get answerable content only from the `ResponsePlan`. (b) Provide machine-readable profiles for the corpus-only persons CO-01 (Maj-Lis Ohlsson) and CO-04 (Bengt Sandell, Ulla Rosén), using the established profile concepts. They stay corpus-only and are not added to the synthetic fixtures or to any content package.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): the knowledge exemptions must not bypass knowledge and disclosure restrictions. The observation exemption (contracts §3.8) and the PNI `knowledge_exemption` (task 2.9, `PniConsistency`) permit asserting something that the character does not know only for the authored purpose (for example the invented details of a cover story). They must never widen what a `ResponsePlan` may disclose: an entry with an exemption still needs the disclose permission, its condition, the speaker's own disclosure rules and the case's restrictions, and the exemption never makes an unrelated fact answerable. Tests: an exemption on one topic does not allow another topic, a withholding entry stays withholding whatever its exemption says, and a generated resident has no exemption path.
    - Implemented 2027-01-01, awaiting Owner approval, after the Owner decisions of 2026-12-31. Core `StadensFall.Core.Dialogue`: `ResponsePlanner` and `ResponsePlan` (one closed `ResponseMeaning` per unit: `Assert`, `Avoid`, `HasNothingToTell`, `ClaimReceived`, `Clarify`, `NoContent`; deterministic, no model, no `WorldFacts`, no cooperation input; compatible entries of a topic are combined and equivalent assertions listed once, conflicting entries fail closed with an internal `PlanDiagnostic`; a withhold takes precedence within its own topic only; the authored account is topic-scoped), `TopicMatcher` (authored Swedish terms and aliases, referent narrowing, suggested questions with an explicit topic; deterministic, never disclosure authorisation, reveals nothing when it fails or is ambiguous; the 3.17 corpus run measures paraphrase coverage), `IntervieweeHoldings`, `IDisclosureConditionEvaluator` with the fail-closed `UnevaluableConditions`, the provisional five-level `InterpersonalScale`, `InterpersonalRules` and `ApproachTable` (one level per accepted turn, a provisional documented table), `InterpersonalStates.CommitAcceptedTurn` (the API that task 3.10 calls once per accepted turn; idempotent, the only mutator), `CooperationShaping` (tone hints and optional elaboration only), `ConversationAcquisition` with `HeardStatements` (only that a statement was made) and `HeardClaims` (only that the Player made a claim, with provenance). Minimal content extension approved by the Owner (contracts 3.13): optional `terms` and `referents` on `proposition`, `surface` on `narrative_entry`, `initial_state` on `person`, read by `DialogueContentReader`; codes `SFC-SCEN-036` and `SFC-SCEN-037` approved by the Owner on 2027-01-01 together with `proposition.terms`, `proposition.referents`, `narrative_entry.surface` and `person.initial_state`; no approved fixture changed. Harness: corpus-only profiles of CO-01, CO-03 and CO-04 (`tests/fixtures/dialogue-corpus/corpus-profiles.json`, `CorpusProfiles`) and `--witness-content response-plan` (labelled the provisional adapter with the plan, not the full pipeline; wording only from authored fragments). 109 new tests in this pass. The disclosure-condition language is deferred to task 3.12 (see the bullet there). Review correction 2027-01-01 (applied with task 3.7): fail closed means the most restrictive outcome, so a conditional WITHHOLD whose condition cannot be evaluated applies within its topic while an unevaluable disclosing entry does not (`ConditionOutcome` `Satisfied`, `NotSatisfied`, `Unevaluable`). Open points and twelve non-blocking questions are in the tracker section "Task 3.6".
    - _Requirements: R38.1, R38.2, R38.3, R38.4, R38.5, R38.6, R38.7, R38.8, R38.9, R38.10, R38.11, R39.1, R39.2, R39.7, R11.12_

  - [x] 3.7 [M02-W03] Write property test for disclosure following knowledge, belief and PNI
    - **Property 19: Dialogue disclosure follows knowledge, belief and permitted narrative information**
    - Deferred from 2.6 (Property 2, R9.7, R37.7, R38.6; no types existed at 2.6): also cover (a) knowledge absent for a person with no authored assignment or permitted transfer event when the case data comes from a loaded package (2.8), (b) that no `ResponsePlan` allowed response meaning (3.6) for such a person includes the fact, and (c) that a Player assertion or accusation made through the dialogue command path does not add the fact to the interviewee's `KnowledgeState` or `BeliefState`. Submission-level accusation (2.28) is not required here.
    - Owner clarification (2026-12-22) for Property 2, both directions. Prevention: items (a) to (c) above. Authorised acquisition: a person who is a party to a defined transfer event, a recorded `Observation` or a permitted conversation does acquire the corresponding knowledge, and the acquisition is recorded with its source. Learning that another person made a statement yields at most knowledge or belief that the statement was made, per the character's own belief rules, and never establishes the statement's meaning as an objective fact or adds it to `WorldFacts`. Tests cover a person with no authorised path (fact absent) and the same person after each authorised path (fact present, source recorded, statement meaning not an objective fact).
    - Implemented 2027-01-01, awaiting Owner approval. First the review correction to 3.6 (fail closed means the most restrictive outcome): `IDisclosureConditionEvaluator.Evaluate` answers `ConditionOutcome` `Satisfied`, `NotSatisfied` or `Unevaluable`, an unevaluable DISCLOSING entry does not apply and an unevaluable WITHHOLDING entry applies within its topic (contracts 3.13 and the 3.6 tracker updated, non-blocking question 3 resolved). Then the tests. `StadensFall.Core.Tests`: `DisclosurePropertyTests` (Property 19: the real `ResponsePlanner` against an independent oracle written from the contracts, seed-driven, 150 iterations; withholding scope, conflict, order and noise independence, avoidance without a fact, generated residents, cooperation never touching required content, neutral outcome for unknown, ambiguous and unmatched topics, no protected term in any interpretation context; fixed corpus examples UF-01, WH-01, DL-01, DW-01 and GR-01; six test-only broken planners, each detected), `KnowledgeAcquisitionPropertyTests` (Property 2 both directions with Core types: no authorised path gives no fact in any plan, and an authored assignment, a permitted-event grant, a recorded observation and a permitted conversation each give what they define, with the source recorded). `StadensFall.SyntheticCase.Tests`: `LoadedPackageDisclosureTests` (deferred items (a) to (c) on the two loaded synthetic packages, exhaustively over every person and proposition, plus a seeded property for Player claims and accusations). Not testable yet, and where it is scheduled: a defined transfer event as a mechanism (task 15.6, retested at 15.7 and 6.4), a rule that turns a recorded `Observation` into knowledge (none exists, Owner point), and the resident's belief rules for what a told statement means to the listener (Owner point, tracker "Task 3.7"). Details and one finding are in the tracker section "Task 3.7".
    - **Validates: Requirements R37.3, R38.2, R38.4, R38.6, R38.9, R38.10, R38.11**

  - [x] 3.8 [M02-W03] Write property test for authored lies
    - Owner decision 2027-01-01 (follow-up A, implemented; the code `SFC-SCEN-038`, the cross-topic reading and the mode-independent default certainty `Certainty.Medium` were approved by the Owner 2027-01-01, second round): the two non-blocking questions of the 3.8 report are decided. (1) Two authored accounts of one person, at least one an authored lie, that can apply simultaneously and contradict each other demonstrably (the same proposition with opposite polarity, or one contrary to what the other asserts) are rejected at validation (`ScenarioChecker`, unconditional pairs of one package, `EntryCompatibility.AcrossAccounts`), unless an explicitly authorised change of account separates them (`PniEntry.AuthorisedChange`); if such a pair reaches the planner, both topics fail closed (`NoContent` `ConflictingEntries` with an internal diagnostic) whatever the order of the questions, so the fixed finding test of this task is replaced by an order-independence test and the oracle of Property 41 (and of Property 19 at 3.7) includes the cross-topic rule. The condition-aware form is task 3.12. (2) An explicitly allowed lie and an authored lie use the same mechanism now. Future reusable cover-story templates may provide explicitly constrained alternatives, never unrestricted invention. (3) Stated certainty comes from the authorised meaning and never from the fact that the entry is a lie: `RecordAuthoredStatement` now uses one mode-independent default (`Certainty.Medium`), and a test shows that a lie and the sincere entries with the same authorised meaning have the same stated certainty and no Player-visible difference.
    - **Property 41: Authored lies are consistent, recorded and never invented**
    - Implemented 2027-01-01, awaiting Owner approval. Tests only: no production change and no fixture change. `StadensFall.Core.Tests`: `AuthoredLiesPropertyTests` (18 tests). Property 41 against an independent oracle written from the contracts, seed-driven, 150 iterations: a lie is planned only as an authored entry in mode `IntentionallyContraryToBelief` (either authorship), never for a generated resident, never about what the person could not know unless an authored cover story permits it, never against a standing statement of the person until the authorised change event of its entry has occurred (`PniEntry.AuthorisedChange` with `IntervieweeHoldings.OccurredEvents`); a mistaken belief and a withhold are never a lie. The same lie is planned identically under repetition, rephrasing, order, entry order, statements by other people, Player claims and in a later encounter after the lie was recorded, and no plan asserts anything that no authored entry lists. Generic avoidance carries no assertion and changes nothing. A delivered lie is recorded through the one existing path (`RecordAuthoredStatement` in a real `GameSession`) as a statement with its assertion mode and its authoring entry, inside that entry, leaving `WorldFacts`, knowledge and belief unchanged and recording nothing new when asked again; no member of the session path can reach `WorldFacts`. No Player-visible projection (`JournalView`, `CommandResult`, events, `InterpretationContext`) carries a lie or truth marker, the assertion mode or the authoring entry (type reachability, text and shape checks). Teeth, each detected: eight broken planners, four broken recorders, six leaking projection types and five leaking harness contexts. `StadensFall.SyntheticCase.Tests`: `LoadedPackageLieTests` (14 tests on the two loaded packages, exhaustive over persons and propositions). `StadensFall.DialogueEvaluation.Tests`: `ResponsePlanContextLieTests` (3 tests, the ResponsePlan context). Not testable yet, and where it is scheduled: the recording of a delivered spoken answer with retry and discard (R40.6) and transcript projections (3.10 and 7.5, retested there, including that the mapping of the assertion mode to a stated certainty does not single out lies), prior statements as content (7.2), the authorised change event as content and its producer (6.4), conditions (3.12). Two non-blocking Owner questions: two authored lies of one person that contradict each other, and what "explicitly allowed" adds to "authored". Details in the tracker section "Task 3.8".
    - **Validates: Requirements R9.9, R9.10, R9.11, R38.9, R38.10, R38.11**

  - [x] 3.9 [M02-W03] Write property test for historical retrieval versus knowledge
    - Owner decision 2027-01-01 (recorded here, implemented by follow-up B of this task, see "Follow-up 2027-01-01" below): (a) Prepare the temporal semantic boundary for M02. A statement about the past distinguishes when the described fact or activity applied, when the person acquired the information and when the person made the statement (R11.13). A historical question resolves against the person's established knowledge and beliefs about the requested period, never against the objective historical values, preserves uncertainty and provenance, and needs no separately authored topic for every date (R11.14). (b) Four focused M02 demonstrations, corpus-only or small hand-built setups with focused tests (no population generator, activity scheduler, spatial simulation or relationship system in M02): a resident's stable historical activity (R55.12); presence near an event without an automatically granted observation (R59.7); different people's awareness of the same relationship (R38.15); an open investigative question that matches several permitted meanings without revealing a secret relationship (R37.9, R38.12). (c) The full content integration with the historical world model and the relationship model is scheduled at 9.1, 9.3, 7.2 and 7.14 (R11.15).
    - **Property 48: Historical retrieval does not override knowledge, belief or disclosure**
    - Uses hand-built resident profiles. Integration re-run with generated residents at 7.14.
    - Implemented 2027-01-01, awaiting Owner approval. Tests only: no production change and no fixture change. `StadensFall.Core.Tests`: `HistoricalRetrievalPropertyTests` (15 tests). Property 48 against an independent oracle written from the contracts that never reads the history, seed-driven, 150 iterations: the objective history is the real `SemanticAttributeHistories` (hair colour `History<string>`, with intervals, gaps, changes before and after the asked past date and future-dated entries), a past value is expressed with what exists (an ordinary proposition that denotes "the colour was C on the date D"), and hand-built residents hold knowledge (correct), belief and observation (possibly mistaken) and have authored entries (sincere, lie, withhold, unevaluable condition, inconsistent). The plan is built from the person's holdings and entries and never from the value valid at the asked date or the current value: a mistaken recollection and an authored lie are asserted as the person's own entry with its assertion mode, the objective value is asserted only where the person holds it and an entry permits it, and with no holding or no permission the topic is avoided or there is nothing to tell, also when the history has no value for the date. Two histories that differ in any value (the value at the asked date, the current value, a scheduled change, none) give identical plans and identical interpretation contexts (the design claim about values the person does not know is the weaker case of this). Property 37 is re-checked in the same scenarios: the as-of answer of the real history, a source reading and an acquired record are correct against an independent model, after planning and after a later change. No member of the planning path can reach the as-of store (type reachability, with real and test-only sentinels), and the Player's own words for a time select no value and change no plan. Teeth, each detected by the oracle alone and by the comparison of histories alone: eight broken planners (replaces the entry with the objective value, uses the current value, fills an unknown with the objective value, promotes a correct belief to knowledge, bypasses a withhold with the objective value, corrects a lie to the objective value, a gap in the history silences the person, hides a mistaken belief), two leaking interpretation contexts and three broken histories (overwrites, forgets the ends, keeps the latest value). `StadensFall.SyntheticCase.Tests`: `LoadedPackageHistoricalRetrievalTests` (4 tests on the two loaded packages: dated changes in every loaded source change no plan and no context, the earlier date keeps the earlier value and acquired records stay as they were). Not testable yet, and where it is scheduled: a time-qualified proposition or statement content, time-qualified topic matching and a belief about an earlier time with its own validity (7.2 for the content form of holdings and statements, 3.12 for conditions that refer to a date, 7.14 for generated residents), dated semantic attributes of a person in content (4.9; 2.9 only supplied the minimal person kind), and the spoken answer and its transcript (3.10). Details in the tracker section "Task 3.9".
    - Follow-up 2027-01-01 (B, implemented, uncommitted, awaiting Owner approval): (a) Core temporal boundary, no content form and no schema change: an optional applies-during period (`Known<TimeInterval>`, exact, approximate, unknown and absent kept distinct) on `InformationEntry` and `PniEntry`, a period on `TopicSelection`, `AssertionBasis.AppliesDuring` and `AcquiredAt`, `PeriodOfReference.Relate` (only an exact held period that contains the whole asked period covers it) and `NoContent(PeriodNotResolved)` for everything that would need a gameplay decision (approximate period, partial overlap, content without a period). It never reads the objective as-of store (reflection test). (b) Core open-question mechanism `OpenQuestionScope`, `OpenQuestionScopes` and `OpenQuestionPlanner` (each spanned meaning planned separately by the normal planner, ordinal order, no relevance filter or rank, a withheld member leaves no trace, the fallback is the open topic's own meaning). (c) Corpus-only setups `tests/fixtures/dialogue-corpus/corpus-m02-setups.json` and the tests `TemporalBoundaryTests` (19) and `M02DemonstrationTests` (27) for the four demonstrations (A stable historical activity, B presence without observation, C awareness of one relationship, D open questions), each against an independent oracle and with test-only broken implementations (5, 5, 4 and 8). Scheduling, unchanged and now more exact: the content form of period-qualified holdings, statements and prior statements and of the open-question scope at 7.2 (Owner approval needed), date conditions at 3.12, wording and clarification of an unresolved period at 3.10, coverage of open questions at 3.17, suggested questions at 7.5, the historical world model at 9.1, the relationship model at 9.3 and the re-run with generated residents at 7.14. Owner questions are in the tracker section "Task 3.9".
    - **Validates: Requirements R11.8, R11.12, R38.9, R55.11**

  - [x] 3.10 [M02-W04] Implement semantic validation, fallbacks, single commit and transcripts
    - Owner decisions 2027-01-01 (approval of 3.6 to 3.9), scheduled here: (a) Stated certainty comes from the authorised meaning (R9.13). The fixed M01 mapping of the bullet below was already replaced by one mode-independent default in follow-up A; this task gives the authorised meaning its own certainty (a new content member needs Owner approval), and the retest shows that a lie neither determines the expressed certainty nor creates a Player-visible indicator, in the committed statement, the transcript and every projection. (b) Surface text expresses the authorised meaning, polarity and qualifiers without introducing an additional assertion (R40.13), validated by the semantic validator. (c) Where authorised wording is missing, the answer never invents a factual answer and never disguises a technical or content limitation as the character's ignorance (R38.13): a neutral permitted response or an honest technical state is used. (d) Topic terms and referents grant no disclosure permission and expose no protected information to the Player or the interpretation model (R38.14, tested with the real pipeline). (e) The approach table stays provisional and an uncertain classification causes no arbitrary state change (R39.9); mood, trust and cooperation use 0 to 4 with neutral default 2 and a lower cooperation level may drop optional elaboration and change tone but never a required meaning (R39.8).
    - Semantic validator (polarity, names, times, quantities, qualifiers, PNI assertion mode), bounded retry, clarification, authored/deterministic fragment or neutral response, constrained wording for case-critical assertions, idempotent single commit, rejected generation never recorded, exact transcripts stored as delivered, no regeneration on reload, context summaries never replace source records.
    - OD-09 (Owner 2026-12-30, decisions 6 and 7): introduce the typed item origin `statement` for statements committed in an interview or acquired through a transcript. A record of an interview contains only the items of what was actually said and recorded, preserving the exact captured content and provenance (the transcript as delivered). An assertion is not a support relation: a statement supports a proposition only through an authored evidence item, and a lie never supports what it asserts unless authored.
    - M01 stand-in command to replace or absorb (Owner decision 2026-12-30, M01-GATE question 1, option (a)): `RecordAuthoredStatement` (`StadensFall.Application.Commands`) already records an authored, disclosed statement through `GameSession`: it needs an authored narrative entry for the person and topic with the disclose permission, builds the `Statement` from that entry only (never from reply text), appends it to the `StatementLog`, calls `PlayerKnownStatements.Learn` in the same serialised call, and records nothing new when the same person is asked about the same topic again. It has no cooperation, mood, time cost, transcript or omission statement, and its stated-certainty mapping from the assertion mode (observation high, report medium, authored lie certain, belief low) is a fixed M01 choice that the Owner accepted on 2026-12-30 as a provisional M01 implementation only; the final semantics are deferred to this task, which must distinguish between the speaker's expressed certainty, the source of the information, objective truth and evidential reliability, none of which automatically determines the others. This task replaces or absorbs it in the real interview commit and decides those semantics with the Owner, and removes the harness path that depends on it.
    - Omission statements (Owner decision 2026-12-30, M01-GATE question 5): whether a person who withholds leaves an `Omission` statement in the log is decided here, where interviews exist. At M01 a withholding entry records nothing and is rejected without a change.
    - Populate `PlayerKnownStatements` (task 2.20, Owner decision 8 of the follow-up): when a statement is committed in an interview the Player takes part in, or is acquired through a transcript record, call `PlayerKnownStatements.Learn` and no other path. Integration test: `PresentStatement` is accepted for a statement committed in the Player's interview and rejected, identically to an unknown statement, for one the Player has not heard.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): the same knowledge exemptions as in 3.6 (observation exemption of contracts §3.8, PNI `knowledge_exemption` of 2.9) must not bypass the semantic validator. A statement that relies on an exemption is validated against the authored entry that carries it (same speaker, assertion mode, topic, polarity and permitted assertions, `PniEntry.Permits`), and never against free reply text. The validator treats an exemption as permission for that entry only, and the disclosure restrictions of 3.6 still apply to the committed statement.
    - Implemented 2027-01-01, awaiting Owner approval (tracker, "Task 3.10"). Covered: the deterministic semantic validator (`SemanticValidator`, 11 removable rules), bounded retry without broadening, the fallback order (clarification, authored fragments, neutral phrase) and honest technical states (`InterviewTurnService`), the idempotent single commit `CommitInterviewTurn` (keyed by `TurnCommitId`, re-validating, statements from the authored entry only, `PlayerKnownStatements` only through it, with the `PresentStatement` integration test), append-only exact transcripts with a Player projection and a domain round trip, the typed origin `StatementOrigin`, and the replacement of `RecordAuthoredStatement` and of the harness path that used it. Provisional, Owner questions open: stated certainty (one mode-independent default behind `IStatedCertaintySource`), omission statements (a withholding person records nothing), retry bound 2, strongest wording constraint for every unit, fixed neutral phrases, one statement per entry. Scheduled later: persistence of `InterviewState` (4.4), delayed responses and the job queue (3.13, 3.14, 3.15), the content form of `statement` items and transcript records (7.2), the in-world interview (7.5), Property 18 (3.11), the real model against the validator (3.17).
    - Owner approval 2027-01-01 of 3.10 and 3.11, subject to these decisions (tracker, "Owner decisions on 3.10–3.11"; follow-up implemented the same day): (1) **Stated certainty, option B.** `narrative_entry` gets an OPTIONAL member `stated_certainty` (`low`, `medium`, `high`, `certain`, the Core `Certainty` levels; contracts 3.13, entry level because one entry gives exactly one statement). It is the certainty EXPRESSED BY THE SPEAKER, never the objective truth of the assertion, and is never derived from the assertion mode or from whether the assertion is true or false: a lie, a belief and an observation may each express any level. Where nothing is authored, `Medium` stays the provisional default and is only the recorded stated certainty: it neither overrides the semantic qualifiers of the authored wording nor adds or removes a qualifier. A value outside the four levels is a schema error (`SFC-SCHEMA-001`), so `SFC-SCEN-037` is not reused and no new code is added. Implemented in the schema, `DialogueContentReader.ReadStatedCertainty`, `PniEntry.StatedCertainty` and `AuthoredStatedCertainty` (the session default). (2) **No specialised Omission statements for withholding now.** A delivered refusal is recorded verbatim in the ordinary transcript without protected-entry markers: the stored unit has no permitted entry, no topic and no statement for a unit that asserts nothing, and no projection names the protected entry. (3) The provisional retry limit (2), strict validation, neutral responses and the duplicate-statement handling stay until the real-model assessment (3.17). (4) Every delivered turn stays in the transcript exactly once per `TurnCommitId`; a repeated question is a new delivered turn, an idempotent re-commit appends nothing, and a genuinely changed account (an entry with an authorised change) creates a NEW statement without overwriting the old one; the full change of account is 3.12. (5) A clarification reflects a real ambiguity (`ClarificationMeaning`, an unresolved reference) and never disguises a technical failure: after a provider failure or refused wording a unit goes to its authored fragments, its neutral response or a technical state (checked, no change needed; tests with a detected wrong service). (6) and (7): see 3.17. The validator regression cases (swapped subject and object, negation, source attribution, changed certainty) exist as tests; the validator already required each authorised run as a contiguous exact run in order, so no defect was found.
    - _Requirements: R40.1, R40.2, R40.3, R40.4, R40.5, R40.6, R40.7, R40.8, R40.9, R42.1, R42.2, R42.3, R42.4, R42.5, R42.6_

  - [x] 3.11 [M02-W04] Write property test for validated, single-commit answers
    - **Property 18: Dialogue answers are validated and committed once**
    - **Validates: Requirements R40.2, R40.3, R40.6, R40.7, R40.9**
    - Implemented 2027-01-01, awaiting Owner approval (tracker, "Task 3.11"; the checkbox is not changed by this task). Covered: a seed-driven property test (150 seeds) that runs the real `InterviewTurnService`, `SemanticValidator` and `CommitInterviewTurn` against an independent whitelist oracle and a word-for-word simulation of the delivery, with scripted provider sequences of every kind of violation, a retry bound that is a parameter (1 to 6), technical states, repeated and discarded commits, and the exact transcript; test-only broken validators (every rule removed), providers that broaden or echo on retry and committers that step cooperation per attempt, record the rejected candidate, commit twice, or learn on a technical state are all detected; a seeded test on both loaded synthetic definitions. Two real defects of 3.10 found and fixed (free text accepted for an unworded assertion; the Player's words recombined with function words into a confirmation). Scheduled later: the real model against the validator and the reviewed corpus (3.17), delayed responses and the job queue (3.13 to 3.15), persistence of `InterviewState` (4.4).
    - Owner approval 2027-01-01, subject to the decisions recorded at 3.10: Property 18 stays green with the authored stated certainty (the property oracle reads the recorded default where nothing is authored, and the session default is `AuthoredStatedCertainty`), and the regression cases for swapped subject and object, negation, source attribution and changed certainty are validator tests in `InterviewPipelineTests`.

  - [x] 3.12 [M02-W05] Implement perceived-evidence cooperation change and confession conditions
    - Owner decision 2027-01-01: complete the condition-aware validation of contradictory accounts (R9.12). `SFC-SCEN-038` (added in follow-up A, approved by the Owner 2027-01-01, second round) rejects only unconditional pairs of one package. With the condition language, this task decides which pairs of entries can apply at the same time (two entries whose conditions can hold together conflict, two that cannot do not), extends the check to the entries of the dependency closure, and validates the explicitly authorised change of account that separates accounts (the event content form comes with 6.4, the change of account and confession of this task produce it). An unevaluable condition fails closed in the runtime planner as before. Explicitly allowed lies and authored lies keep the same mechanism. Reusable cover-story templates may later offer explicitly constrained alternatives, never unrestricted invention.
    - Deferred by the Owner 2027-01-01 (second round), open, fail closed as implemented in 3.9 follow-up B until decided: the time-period questions (approximate or partial overlap between the requested period and the period of an entry, content without a period answering a question about a period, and "has nothing to tell" for another period). Decide here, with the condition language, how the planner treats them, and keep the fail-closed behaviour until the Owner approves the rule.
    - Scenario-defined change of account or confession driven by strong versus weak records actually presented to that person, never by item count; unpresented evidence does not change reactions; a confession is a recorded statement that does not alter objective truth or end the Case. Unit tests for strong versus weak and unpresented evidence.
    - OD-09 (Owner 2026-12-30): item relations and strengths of the case evaluation (`indication`, `strong`) are reusable only as authored data per item. Introduce no shared numeric or count threshold and no Player-visible strength (R39.7). Whether R39 reuses the two levels or defines its own scale is decided here.
    - Disclosure-condition language (Owner decision 2026-12-31, option 2, recorded at 3.6): the concrete language of the authored `condition` of a narrative entry (its types, parameters and the data they read: presented records, time, events, earlier statements) is defined here, together with the scenario-defined change of account and the confession. Until then every condition is unevaluable and fails closed (`UnevaluableConditions`): a disclosing entry with an unevaluable condition does not apply, and a withholding entry with an unevaluable condition applies within its topic (resolved in the review correction of 3.6, 2027-01-01). The content `condition` does not reach Core. The Core type of `PniEntry.Condition` becomes typed here, and the evaluator may then answer `NotSatisfied` positively.
    - Implemented 2027-01-01 (first implementation; approved by the Owner with corrections, see the next bullet and the tracker, "Task 3.12" and "Owner decisions on 3.12"). Covered: the closed, typed, bounded disclosure-condition language in Core (`DisclosureCondition`: `presented_evidence`, `all`, `any`, `event_occurred`, `prior_statement`; at most 3 levels, 16 nodes and 8 operands; no negation, count, threshold, score, text, expression, cooperation or prosecutor input; the fail-closed `Unevaluable` form), `TypedConditionEvaluator` (three-valued; only a record actually presented to the person of the entry counts, matched on provenance and on the captured part that it preserves; acquired but unpresented records, Player claims, notes, presented statements and presentations to other people never count; a repeat counts once; a different capture that omits the named part does not satisfy), `AccountTransitions` (a change of account is an entry whose condition requires a statement of an earlier account of the same topic, and it replaces that account; a partial admission and a confession are separate entries), the planner, the schema and reader (`defs.condition`, `DialogueContentReader.ReadCondition`, fail closed), `SFC-SCEN-038` made condition-aware and extended to the dependency closure, PROPOSED `SFC-SCEN-039` and `SFC-SCEN-040`, and contracts 3.13. A change of account, an admission and a confession are ordinary new statements built from their entry by the single commit (first implementation: `Supersedes` stayed empty and the earlier statement stayed; corrected, see the next bullet). Tests: `PerceivedEvidenceTests`, `PerceivedEvidencePropertyTests` (150 seeds, independent oracle, ten test-only broken evaluators detected), `PerceivedEvidenceSessionTests` (real `GameSession`, corpus CO-02: SW-01 to SW-03, UE-01, UD-01, UD-02, PS-03; SR-03 needs 4.4), `DisclosureConditionContentTests`. Fixture change: the `scenario-valid` condition `interview_held` became `event_occurred`. Provisional and open (Owner questions in the tracker): the limits, a whole capture that holds the text of a named area, no negation (so an authored withholding is never lifted by evidence), no `Supersedes`, lying to lying changes, whether a presentation expires, the time-period rule (proposed, fail closed kept). Scheduled later: persistence of presentations and account state (4.4, bullet added there), the producer of events (6.4), period-qualified holdings as content (7.2). Property 49 (added by the Owner decision below) now names R39.3 to R39.6.
    - Owner approval 2027-01-01, subject to these corrections and decisions (tracker, "Owner decisions on 3.12"; implemented the same day): (1) `SFC-SCEN-039` and `SFC-SCEN-040` approved, and the removal of `x-sf-behaviour` from the `narrative_entry` condition approved (no other schema lost it); the closed grammar is validated in full by the schema and the checker, with a test for every invalid shape. (2) Limits 3 levels, 16 nodes and 8 operands per group approved, duplicate operands rejected. (3) Capture coverage: `RecordPayload.PreservedAreas` is immutable data fixed at acquisition (one area, or exactly the areas with valid content at the acquisition instant), never text containment and never the current source. (4) Explicit `replaces` (ONE reference, same person and topic, a condition of its own, no cycle, `SFC-SCEN-041` proposed; an unconditional replacement is rejected, an Owner question); a prior statement is optional; it lifts only the entry it names; competing replacements fail closed and are rejected when demonstrable (`SFC-SCEN-038`). (5) `Supersedes` is set when the replaced account was actually recorded; the earlier statement and transcript stay unchanged; no link for an account never spoken; nothing protected reaches the Player. (6) Presentations are Case-scoped and never multiply; new condition form `presented_statement`. (7) A confession does not change cooperation; earlier statements stay historical facts and keep satisfying `prior_statement`. (8) Periods: the cautious rules stay approved-provisional; future direction is scheduled at 7.2 and 7.14. (9) Property 49 below. (10) The conditional-wording defect of the validator is fixed by position-aware function words and a question-mark rule, and a question that has no response is a neutral recoverable failure (`TechnicalState.NoValidResponse`) that never asks the Player to rephrase.
    - **Property 49: Perceived evidence and authorised changes of account**
    - **Validates: Requirements R9.4, R9.12, R39.3, R39.4, R39.5, R39.6, R39.7**
    - Property 49 is tested here at contract level by `PerceivedEvidencePropertyTests` (150 seeds, independent oracle, 13 test-only broken evaluators detected) together with `PerceivedEvidenceTests`, `PerceivedEvidenceSessionTests` and `DisclosureConditionContentTests`. Integration re-runs are bullets on 6.4 (events), 7.10 (the vertical slice) and 7.15 (save and restore; 4.4 is scheduled before 3.12 and only carries a reminder).
    - _Requirements: R39.3, R39.4, R39.5, R39.6_

  - [ ] 3.13 [M02-W06] Implement the bounded job queue, request stamps and stale-result handling
    - `IJobQueue` with priorities and cancellation, `RequestStamp` (session, case, interview, interviewee, turn, context version), eligibility then re-validation then acceptance, discard rules, provider unavailable/malformed/timeout handling without fabricated answers, no cloud fallback, interviews above delegated work, uncommitted responses never saved, and the awaited-job contract of 2.21 (`JobStamp` extended to `RequestStamp`, `AwaitState`, `IAwaitedResponseTimePolicy`; no policy chosen; OD-14a is decided at 6.3, which does not depend on this task).
    - Extend the minimal `JobStamp` of 2.21 (session token, case, context version) to the full `RequestStamp` here, with the interview, interviewee and turn fields, priority and real deadline, keeping `JobStamp.Matches` semantics (2.21, Owner decision 4). The job queue never calls `IGameTimeSink`.
    - _Requirements: R16.6, R16.7, R40.10, R40.11, R40.12, R41.1, R41.2, R41.3, R41.4, R41.5, R41.6, R41.7; OD-14a_

  - [ ] 3.14 [M02-W06] Write property test for delayed interview responses
    - **Property 42: Delayed interview responses are accepted only against the current state**
    - Restore clauses (R48.5) are re-run with the persistence of 4.4 at 7.13.
    - **Validates: Requirements R40.2, R40.10, R40.11, R40.12, R41.4, R41.7, R48.5**

  - [ ] 3.15 [M02-W06] Write property test for invalid commands and stale results
    - **Property 17: Invalid commands and stale results do not change state**
    - Restore clauses (R48.5) are re-run with the persistence of 4.4 at 7.12.
    - **Validates: Requirements R16.3, R16.7, R41.4, R48.5**

  - [ ] 3.16 [M02-W06] Write property test for technical waiting (integration re-run with the real job queue)
    - **Property 15: Technical waiting adds no game time**
    - Re-run of 2.22 with the real job queue (3.13) and a recording game-time sink. Integration re-runs with the World_Clock at 6.19 and in the slice at 7.11.
    - **Validates: Requirements R41.5, R57.6**

  - [ ] 3.17 [M02-W07] Run the real-model assessment and record the selected configuration
    - Owner decision 2027-01-01: improve the deterministic Swedish inflection, compound handling and paraphrase matching of the topic matcher (`TopicMatcher`, contracts 3.13) on the basis of the actual evaluation results of this run (measured paraphrase coverage and the failures that the harness reports), not on assumptions; any help from the model stays limited as in contracts 3.13 and needs a further Owner decision. Add corpus scenarios for open investigative questions (R37.9, R38.12: several independently permitted meanings, ordinary as well as case-related information, no ranked suspects, no hidden-relevance filter, an opinion with its uncertainty, no motive inferred from disagreement) and for a resident's ordinary past activity (R55.12), and report them with the other groups.
    - Owner decisions of 2027-01-01 on 3.10 and 3.11: (a) measure how often valid model wording is rejected by the semantic validator and replaced by an authored fallback (the false-rejection rate), reported with exact numerator and denominator next to the raw model failures, retries and authored fallbacks; it informs the provisional retry limit and the strength of the validator. (b) The reviewed corpus includes the semantic regression cases of the validator tests: swapped subject and object (for example authored "Karin såg Lisa vid bryggan." against a candidate "Lisa såg Karin vid bryggan."), negation added, removed or moved, source attribution ("Lisa sa att…" against "Jag såg…"), and changed certainty ("kanske" or "säkert" added or removed). Matching a vocabulary alone must never establish semantic equivalence.
    - Deferred by the Owner 2027-01-01 (second round), open, fail closed until decided: the order in which several independently permitted meanings answer an open investigative question (R37.9, R38.12), and the time-period questions listed at 3.12. The real-model results of this run inform the proposals; nothing is approved by the assessment itself.
    - Run the Swedish synthetic case and adversarial/uncertainty tests with the actual candidate, including ordinary non-critical persons, via the separate harness. Compare naturalness, semantic reliability, latency and hardware. Per the Owner decision of 2026-12-30 (recorded at 3.3), compare candidate models on the smoke scenarios, run final qualification of the selected model on the full corpus with five repetitions, and report false disclosure as (a) blocked by the engine (reported, no zero requirement) and (b) delivered to the Player (must be zero), separately.
    - Reporting requirements (Owner decision 2026-12-30, recorded at 3.3; `docs/evaluation/dialogue-corpus-v0.md` section 8.5): report raw model failures, blocked disclosures, retries, authored fallbacks and delivered answers separately, with exact numerators and denominators; excessive refusal only over substantive units with a substantive permitted answer (at most 10%, provisional); semantic reliability at least 95% (provisional) with full success requiring all required units, and end-to-end useful-answer success over all substantive units with refusals and failures counted as failures; five repetitions of each complete scenario from fresh setup states, with the history kept within each run; fault-injection scenarios reported separately and excluded from the quality statistics; human-review coverage reported, and unreviewed output never described as independently verified; blind human naturalness ratings (provisional median of at least 4 on each dimension, including examples of legitimate uncertainty and withholding); end-to-end latency with cold and warm runs separate and no ceiling fixed before measurement; the actual hardware and configuration recorded per run. The numerical targets stay provisional until measured here and approved by the Owner at the M02 gate. Record the selected runtime configuration, limitations and licence status (OD-30, OD-07). If results fail the approved benchmark, record the failure and prioritise architecture, constrained wording, another model or revised hardware expectations; do not start large-scale production.
    - _Requirements: R43.3, R43.4, R43.5, R43.6, R67.1; OD-07, OD-30_

  - [ ] 3.18 [M02-GATE] Verify grounded free dialogue — M02 is achieved when this task passes
    - Using an actual local model, a person asks previously unlisted Swedish questions, receives character-specific answers, challenges an account and completes a small controlled case. Two separate interviews with two people: each transcript belongs to one interviewee, no group response, no cross-character disclosure.
    - The evaluation fixture shows no accepted forbidden disclosure and no unauthorised state mutation under its covered tests; naturalness and response time meet the Owner-approved benchmark (3.3). A mock provider alone cannot satisfy this gate.
    - Required checks: properties 15, 17, 18, 19, 41, 42, 48 green; provider-unavailable, malformed, timeout and stale-result cases; M00 and M01 regression.
    - **Owner approval:** initial local-AI benchmark result.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M02-GATE); R36 to R44, R67_

- [ ] 4. M03 — Persistent career, generation and content expansion
  - Goal: prove the long-term world-content model with tiny chronological fixtures. Child spec: `sf-career-persistence`. Depends on M01 gate; runs in parallel with M02.

  - [ ] 4.1 [M03-W01] (Owner) Decision: initial revision-retention, severe-defect recovery and migration-range policy (OD-19)
    - Kiro prepares the alternatives (immutable content store per supported save, verified equivalents only, migration range), their effect on save size and update isolation, and a proposed initial policy. Owner approves; the Owner has accepted this timing (initial policy at M03-W01, final policy at M12-W01). The record is made before the persistence implementation (4.2), finalised before the public release at 13.1 and checked at M12-GATE (13.13).
    - _Requirements: R22.3, R22.7; OD-19_

  - [ ] 4.2 [M03-W01] Implement versioned persistent state, save DTOs, content lock and revision retention
    - Save repository behind `ISaveRepository` per the OD-04 decision (1.6), versioned DTOs with explicit unknown/absent encoding, immutable content-addressed media payloads written before the snapshot that references them, `ContentLock` (package revisions, generator version, catalogue revisions, generation inputs, resolved archive set), retention of every revision referenced by a supported save, missing-revision diagnostics without substitution, migrations that keep the original save recoverable. The initial retention policy is decided at 4.1 before this task and finalised at 13.1 (OD-19). Store the lock fields of task 2.18 as well (active mystery, applied dependency edges, temporal policy and TZDB version). A lock whose `temporal_policy` or `tzdb` the running implementation does not support is rejected by `ValidateLocked` (`SFC-DEP-011`); reading an older policy is a migration of this task and is never a silent fallback.
    - Solution store state (OD-09 section 14 decision 9, deferred from 2.28): the saved state includes `SolutionStoreState` (the unlock flag only, never the solution text, which comes from the locked protected content). Acceptance: a save and load round trip restores exactly the captured unlock state, and the store is never unlocked by loading anything other than a save that captured it unlocked.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): bind the scenario evaluation rules and the solution store to the same authoritative case identity as the archive set (the lock's `LockedMystery`, as done at 2.23). Verified at the review that `CaseEvaluationAccess(Evaluator, Rules, Store)` does not enforce it: `ScenarioRules` carries no case identity, and `Solution.Mystery` is not compared with the lock's mystery when a session is built. Before a session or a save can hold evaluation data for more than one case, the loader of the rules and of the store (from the locked protected content) must verify that both name `ContentLock.ActiveMystery.Mystery`, a mismatch must be refused (not repaired), and the save and load round trip must restore the rules and the store only for the locked case. Owner decision (2026-12-30): the authoritative case identity comes from the `ContentLock` (`ContentLock.ActiveMystery.Mystery`), not from a new identity field in the `case_evaluation` content. The loader takes the identity from the locked mystery that the protected content belongs to. Implementation stays scheduled here (4.2 and 4.17), and no change to the content model is needed for it.
    - _Requirements: R22.1, R22.2, R22.3, R22.4, R22.5, R22.6, R25.3, R42.3, R46.2, R46.4, R46.5, R46.6; OD-04, OD-19_

  - [ ] 4.3 [M03-W01] Write property test for content lock isolation (persistence level)
    - **Property 8: Content lock isolation**
    - Re-run of 2.19 against the durable store. Transition-level re-run at 4.20.
    - The re-run includes real archive search results (Owner, session of task 2.19): the resolved archive set recorded in the `ContentLock` and `IContentResolver.ArchiveEntries` survive save and load unchanged and stay isolated from archive content installed later (2.19 covers only the empty archive set; the first real-archive retest is at 2.23 and 2.24).
    - **Validates: Requirements R22.2, R28.8, R28.9, R52.1, R52.2, R52.5**

  - [ ] 4.4 [M03-W02] Implement manual save/load, Case_Start_Backup and archive timeline restoration
    - Manual saving at any point, consistent snapshot between commands, load without regeneration, independent never-overwritten Case_Start_Backup written before interactive play, restore ignoring later content/outcomes/archive records, solution not revealed after restore, persisted assignments (state, participants, resources, start time, remaining duration, completion event id) and a generic pending-event snapshot, consistency check versus resume (unavailable resource becomes unable to proceed; invalid references fail the load), career timeline so rewind shows only that timeline's archive records. Recovery-save UX stays unapproved (OD-23, C-06).
    - Retry and save-retention semantics (Owner decision 2026-12-30, M01-GATE question 9, deferred from 2.33): decide with the real backup and manual save whether a retry keeps a save that was captured before it. The M01 test of 2.33 treats a retry as a fresh case start and decides nothing about it. Completed together with 4.7.
    - Solution store wiring (OD-09 section 14 decision 9, deferred from 2.28): wire `SolutionStore.Capture`, `Restore` and `RestoreCaseStartBackup` to the real manual save and the independent Case_Start_Backup. Acceptance: the store is locked after a Case_Start_Backup restore whatever it was before, the saved unlock state is restored by loading that save, and it is never unlocked by a rejection, a supplementation request or a retry. It holds the active Mystery's solution only (R32.5).
    - Perceived-evidence and account state (task 3.12, Owner decision 2027-01-01): a save and a load preserve, exactly as they were, the presentation log of the `InvestigationState` (which acquired record was presented to which person, in order), the acquired records with their provenance and captured part, the statement log with the statements of a change of account, a partial admission or a confession (each a new statement, the earlier ones kept), the occurred events that a condition reads, and the `InterviewState`. The Case_Start_Backup restore discards all of it with the branch, so that after a restore nothing was presented and no account has changed (corpus SR-03). Test: presentation, partial admission and confession survive a round trip, and a restored backup satisfies no condition. The save shape of an acquired record carries its immutable capture coverage (`RecordPayload.PreservedAreas`, Owner decision 2027-01-01) and the `Supersedes` links of the statement log, and a loaded record satisfies exactly the area conditions it satisfied before the save, whatever the source has become since.
    - Property 49 (3.12) depends on this persistence: its integration re-run with the real save and load is the bullet of 7.15 (4.4 is scheduled before 3.12 in the wave order, so it cannot carry the re-run itself). The conditions must evaluate identically after a load, and a restored Case_Start_Backup satisfies none.
    - _Requirements: R28.5, R28.9, R29.7, R29.8, R29.9, R29.10, R29.11, R46.1, R46.2, R46.3, R46.5, R47.1, R47.2, R47.3, R47.4, R47.5, R47.6, R47.7, R48.6_

  - [ ] 4.5 [M03-W02] Write property test for save and restore round trip
    - **Property 20: Save and restore round trip**
    - Deferred from 2.7 (Property 37, "saving and loading preserves all as-of answers"): include `History<T>` entries (recorded and scheduled) in the round trip and check that every `AsOf`, `Current`, `Scheduled` and `Recorded` answer is identical after restore. No history persistence exists before 4.2.
    - **Validates: Requirements R46.3, R46.7, R47.2, R47.3, R47.4, R47.6**

  - [ ] 4.6 [M03-W02] Write property test for assignment restore and resume (contract level)
    - **Property 43: Assignments are restored and resumed exactly once**
    - Uses generic persisted assignment records and a generic pending-event snapshot with test doubles. Integration re-runs with the real scheduler at 6.21 and with real delegation at 7.8.
    - **Validates: Requirements R29.6, R29.7, R29.8, R29.9, R29.10, R29.11, R47.7, R48.6, R58.3**

  - [ ] 4.7 [M03-W02] Write property test for solution reveal across restore (integration re-run)
    - **Property 12: Solution is revealed only after success, and legitimate information is not suppressed**
    - Retry and save-retention (Owner decision 2026-12-30, M01-GATE question 9): the re-run also covers whether a retry keeps a save captured before it, as decided at 4.4. The M01 test treats a retry as a fresh case start.
    - Re-run of 2.33 against the real Case_Start_Backup and manual save/load of 4.4 (the failed and deadline-closed sequence kinds need the lifecycle of 6.16 and are re-run at 6.17): restored, rejected and retry states never expose the Solution, and a success state loaded from a save keeps the reveal voluntary.
    - Solution store retest (OD-09 section 14 decision 9): through `GameSession.ViewSolution` with the real persistence of 4.2 and 4.4, `ViewSolution` returns nothing after a Case_Start_Backup restore, the saved unlock state is restored by loading a save, and rejection or supplementation never unlocks it.
    - **Validates: Requirements R32.2, R32.3, R47.5**

  - [ ] 4.8 [M03-W03] (Owner) Decision: generator-version compatibility policy (C-19, R54.12)
    - Kiro prepares the compatibility table and compares mechanisms behind `IGeneratorResolver`: versioned implementations, declared compatibility mapping, or both. Owner approves which mechanism and which generator versions may be applied to which saves. Policy is verified at 4.24 and defined here before the generator is built.
    - The approved policy also decides when the generator version a package requires is satisfied by the installed generator or by the generator version locked for the Case. Task 4.9 applies this rule to the manifest member `required_generator_version` (R23.6), which task 2.8 reserves and rejects until then.
    - _Requirements: R22.1, R54.8, R54.9, R54.10, R54.11, R54.12; C-19_

  - [ ] 4.9 [M03-W03] Implement the minimal procedural population generator with persisted realised state
    - Owner decision 2027-01-01 (scheduling only, R55.12, R59.7, R59.9, R38.15): the realised state of a generated resident is the base on which ordinary history, presence and relationship awareness are later derived without re-rolling. Persist the stable identity, home, workplace and household relationships of every generated person so that those later derivations are deterministic functions of persisted state and never of question order or of a save and load. The reusable routine templates, generated personal schedules and recorded simulation history are task 6.10, the relationship and awareness model is 9.3, the procedural witness assignment is 9.4 and 10.2. This task adds no schedule, no witness role and no awareness rule.
    - `GenerationScope` with independent random contexts, households within dwelling capacity and authored reservations, residents with homes and workplaces, `SemanticAttributes` for every person including the Player character, persistent wardrobes and possessions, vehicles with registration, `GeneratorVersion` and `IGeneratorResolver`, provenance (generator version, catalogue revisions, inputs) on generated elements only, realised values stored with stable identity, authoring-time candidate review/fix flow, Protected_Surroundings validation (authored or reviewed persons, no uniformly silent residents), generation never as a side effect of rendering, area entry or interviews. Variation between careers and stability within one career.
    - Scheduling note from task 2.9 (Owner decisions of 2026-12-28, contracts §3.9, §3.10): the minimal `person` kind, the `attribute_vocabulary` kind and the generation controls already exist as content. This task extends them and does not redefine them: the complete appearance catalogue, the generator's own provenance in place of `generated_attributes`, and the generator's use of `Fixed`, `Constrained`, `Generated`, `Excluded` and `IntentionallyUnknown` (a `Generated` slot is filled only within the vocabulary and any constraint, an `IntentionallyUnknown` slot is never filled or inferred, an `Excluded` slot is never filled, a `Fixed` slot is never changed). The generator also uses `IntentionallyAbsent` (a known absence is never filled). Resolved by the Owner on 2026-12-28 (contracts §3.9): the absence of a control never grants unrestricted generation permission, an uncontrolled slot carries no permission, and a permission may be inherited only from an explicitly authorised template, catalogue or category rule and never overrides a `Fixed`, `IntentionallyAbsent`, `IntentionallyUnknown` or `Excluded` control, a protected property or another restricted value. This task defines the inheritance sources (templates, the appearance catalogue, category rules), their content syntax with validation that an inherited permission never reaches a restricted slot, and the validation of generation controls for catalogue categories (`GenerationControlRules`, `generation_control` form, Property 3 retest at 2.10 and 4.14). Generation relevance (contracts §3.9a): the generator evaluates the effective relevance of a property for the case being generated (person default, `attribute_relevance`, `case_relevance` overlay of that mystery, most restrictive) and records which overlay revision it used as provenance. It never uses relevance as a disclosure permission. Still to decide with the Owner at this task: who declares `relevance` for generated persons.
    - Case relevance overlays in the synthetic content (Owner decision 2026-12-30, M01-GATE question 6, deferred from 2.31): the two synthetic M01 definitions (`synthetic-hamn`, `synthetic-skog`) author no `case_relevance` overlay. The overlays and the generator's use of them are authored and tested here and at 4.16.
    - Physical attributes (Owner follow-up 2026-12-22): attach `SemanticAttributes` and their dated histories to every `PersonProfile` that the generator creates (including the Player character), and define the content vocabularies of allowed values for colours (eye colour, hair colour, hairstyle) and sizes (height, weight, shoe size: ranges and steps) in the appearance catalogue before generation uses them. Acceptance: no generated person lacks the attribute set and its slots (a slot may hold `Known.Unknown` where content contracts permit it; known values are not required for every attribute, Owner clarification 2026-12-22), every known generated value is inside the content-defined vocabulary (the validator at 2.9 enforces it), the vocabularies are content and not engine code, and the generator records the catalogue revision that supplied them as provenance.
    - Manifest member `required_generator_version` (R23.6, design.md "Generation permissions in content"; reserved and rejected by manifest schema version 1 at task 2.8): define its syntax together with `GeneratorVersion`; admit it in the manifest schema (a new schema version, or a v1 change approved by the Owner); enforce it in the loader so that a package whose requirement neither the installed generator version nor the generator version locked for the Case satisfies blocks progression with a clear error, using the compatibility rule approved at 4.8; installing a newer generator version does not by itself invalidate a supported active Case or save. Acceptance: tests cover a satisfied requirement, an unsatisfied requirement (clear error, progression blocked), a requirement satisfied only by the locked version, and the existing rejection under schema version 1 if v1 stays unchanged.
    - _Requirements: R22.1, R23.4, R23.6, R53.1, R53.2, R53.3, R53.4, R53.5, R53.6, R53.7, R53.8, R53.9, R53.10, R54.1, R54.2, R54.3, R54.4, R54.5, R54.6, R54.7, R54.8, R54.9, R55.1, R55.2, R55.3, R55.4, R55.5, R55.6, R55.7, R55.8, R55.9, R55.10, R55.11_

  - [ ] 4.10 [M03-W03] Write property test for stable and reproducible generated state
    - Owner decision 2027-01-01: extend the property to every persisted element of 4.9 that later histories depend on (identity, home, workplace, household relationships): repeated generation requests, different request orders and save and load give the same realised state (R55.12). The property is re-run for schedules and simulation history at 6.10.
    - **Property 22: Generated state is stable and reproducible**
    - **Validates: Requirements R54.2, R54.3, R54.4, R54.5, R65.4, R68.5**

  - [ ] 4.11 [M03-W03] Write property test for generator version isolation
    - **Property 44: Generator version isolation**
    - Contract level: the old-save plus newer-generator fixture and a direct in-case visitor-generation call through `IGeneratorResolver` resolving to the locked version (no scheduler exists yet). Integration re-run with scheduler-driven visitors at 6.12.
    - **Validates: Requirements R22.1, R22.4, R52.6, R54.2, R54.3, R54.8, R54.9, R54.10, R54.11, R54.12, R56.1**

  - [ ] 4.12 [M03-W03] Write property test for protected surroundings
    - **Property 25: Protected surroundings are protected**
    - **Validates: Requirements R53.3, R53.4, R53.5, R53.6, R53.7**

  - [ ] 4.13 [M03-W03] Write property test for semantic attributes and dated history
    - **Property 26: Semantic attributes are independent of visual representation and respect dated history**
    - **Validates: Requirements R11.8, R11.9, R55.8, R55.9, R55.10, R55.11, R65.9**

  - [ ] 4.14 [M03-W03] Write property test for generation permissions with the real generator (integration re-run)
    - **Property 3: Reference, identity and generation-permission validation**
    - Re-run of 2.10 with the generator of 4.9: the generator never changes `Fixed`, `Excluded`, `IntentionallyAbsent` or `IntentionallyUnknown` fields and respects `Constrained` bounds, never fills a slot that has no control and no authorised inheritance, and generates under the effective relevance of the case, and the validator rejects generator output that violates a control.
    - **Validates: Requirements R23.3, R23.5**

  - [ ] 4.15 [M03-W04] (Owner) Decision: persistent consequence variables and life-event categories (OD-18, OD-31)
    - Kiro proposes the small declared set of consequence variables and initial life-event categories (ageing, moves, employment). Owner approves; decision recorded before the transition is built.
    - _Requirements: R50.6; OD-18, OD-31_

  - [ ] 4.16 [M03-W04] Build the two-case synthetic fixtures and expansion packages
    - Case 1 and Case 2 fixtures with strictly ordered windows, a later package with a compatible resident/building, a deliberately future-dated resident and building, a second expansion for mid-case install, an authored dwelling reservation with and without a suitable newly added flat, a contradictory prior-tenancy variant, and case dates spanning a player age increment. Relevance fixtures (Owner decision 2026-12-28, contracts §3.9a): a person who is `background` in Case 1 and made `case_relevant` or `protected` in Case 2 by a `case_relevance` overlay of the Case 2 package (so the later overlay applies only to Case 2 and the person definition is unchanged), and a protected property that a later overlay tries to classify as `background` (`SFC-SCEN-026`).
    - _Requirements: R19.1, R20.3, R51.1, R51.3, R79.2_

  - [ ] 4.17 [M03-W04] Implement the atomic Transition_Service, chronology, housing resolution and age derivation
    - Prepare, validate, commit as one operation (career state, content lock, Case_Start_Backup); strict official sequence, accepted-failure progression, no rewind of time, `WaitingForNextCase` state, new-career start including later compatible content and excluding future-dated content, next-case integration of missing eligible content only, evaluation of case-scoped relevance at the transition (the `case_relevance` overlays of the next Case apply to that Case only, an earlier Case's classification is never carried over as a permanent classification, and a realised element is never regenerated because relevance changed), resolution hierarchy, relocation to a newly added dwelling or a dated move away, rejection of contradictory tenancy, no regeneration of realised elements, newer generator applied only to new content, Player age derived from birth information and world date, permitted consequence variables only. Campaign chronology at the transition (task 2.18, Owner decision 1 of round 2, contracts §8.7): the validation of a locked case does not check the chronology against other entries, so this task must run the whole `CampaignChronology` and the successor rule for the entry that it starts, against the exact revision actually played, also when no newer campaign revision is adopted and the career continues under its locked revision, before it creates the next lock with `ContentLockFactory.Create` and an exact `CampaignRevision`. `CampaignAdoption` already does this for an adopted candidate.
    - Played-case records (Owner decision 8, session of tasks 2.23 to 2.26, 2026-12-30): the construction of `PlayedCaseRecord` and of the `CareerTimeline` revision is part of this task. It preserves only legitimately acquired material and permitted recorded outcomes (R28.4). Explicit tests prove that protected truth, undiscovered clues and unauthorised solution material are not included, and that no record is created for an outcome that never occurred. The type itself cannot prove it, so this transition must.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): at every transition the scenario evaluation rules and the solution store of the new case are built from the new lock's protected content and bound to the new lock's `LockedMystery` (same rule as the archive set, see 4.2). Owner decision (2026-12-30): the authoritative case identity comes from the `ContentLock` (`ContentLock.ActiveMystery.Mystery`), not from a new identity field in the content. Implementation stays scheduled here. The previous case's rules and store are discarded, never reused, and a transition test shows that a session cannot evaluate a submission against the rules of another case or unlock another case's solution.
    - _Requirements: R19.1, R19.4, R19.6, R49.1, R49.2, R49.3, R49.4, R49.5, R49.6, R49.7, R50.1, R50.2, R50.3, R50.4, R50.5, R50.6, R51.1, R51.2, R51.3, R51.4, R51.5, R51.6, R52.3_

  - [ ] 4.18 [M03-W04] Write property test for identity-preserving transitions
    - **Property 23: Transition preserves identity and resolves housing safely**
    - **Validates: Requirements R50.1, R50.3, R51.1, R51.2, R51.3, R51.4**

  - [ ] 4.19 [M03-W04] Write property test for strictly ordered career progression
    - **Property 24: Career progression is strictly ordered**
    - **Validates: Requirements R49.1, R49.2, R49.3, R49.7**

  - [ ] 4.20 [M03-W04] Write property test for content lock isolation across transitions (integration re-run)
    - **Property 8: Content lock isolation**
    - Re-run of 2.19 and 4.3 with the real Transition_Service (4.17): installing expansion content mid-case changes nothing under the active lock or its Case_Start_Backup, and the next-case transition integrates only eligible missing content.
    - The re-run includes real archive search results (Owner, session of task 2.19): the resolved archive set of the active lock (`ContentLock.ArchiveEntries`, `IContentResolver.ArchiveEntries`) and of its Case_Start_Backup is unchanged by archive content installed mid-case, and the next case's lock records its own archive set at the transition.
    - **Validates: Requirements R28.9, R52.1, R52.2, R52.5**

  - [ ] 4.21 [M03-W04] Write property test for archive access across the career timeline (integration re-run)
    - **Property 45: Archive access is evaluated at the time of access**
    - Re-run of 2.26 with archive records produced by played cases, after a transition (4.17) and after restoring an earlier save or the Case_Start_Backup (4.4): access is evaluated against current time, permissions and ContentLock, and records of a later timeline are absent.
    - **Validates: Requirements R28.13, R28.14, R28.15, R28.16**

  - [ ] 4.22 [M03-W05] Implement failure injection and recovery
    - Prepare/flush/commit-pointer write protocol, interrupted-write and failed-transition recovery with previous good state, missing or corrupt media and incompatible-revision handling, obsolete asynchronous completions ignored after restore (identified by the session epoch of the `JobStamp` from 2.21, so that M03 does not depend on M02), garbage collection only of unreferenced payloads, failure-injection fixtures for every step.
    - _Requirements: R48.1, R48.2, R48.3, R48.4, R48.5, R79.3_

  - [ ] 4.23 [M03-W05] Write property test for recoverable interruptions
    - **Property 21: Interrupted writes and transitions are recoverable**
    - **Validates: Requirements R48.1, R48.2, R48.3, R50.5**

  - [ ] 4.24 [M03-GATE] Verify persistent career — M03 is achieved when this task passes
    - Execute the eight-step roadmap integration scenario with the synthetic fixtures (4.16): (1) start Case 1 with later-package content, excluding the future-dated resident and building; (2) save with generated people, belongings and acquired information; (3) install another expansion mid-case and verify nothing changes; (4) reload the save, then restore the Case_Start_Backup and verify original circumstances and generated identities; (5) conclude Case 1 including accepted failure, advance only to Case 2, verify archived records reflect each prior evidence route, expose neither missing evidence nor the solution, and are absent from restored earlier state; (6) satisfy a dwelling reservation with both a new flat and a no-suitable-flat variant, losing no identity, tenancy or statement, and reject contradictory prior occupancy; (7) verify continuity and Case 2 solvability, with correct Player age at each date and after restoring an earlier save; (8) inject a failed save and a failed transition and recover the previous state.
    - Also verify the Owner-approved generator-version compatibility policy (4.8) with an old save, a newer generator version and a direct in-case visitor-generation call under the locked version (scheduler-driven generation is verified at M05).
    - Dialogue-dependent persistence checks are not part of this gate (M03 does not depend on M02); they are re-run at M06. Required checks: properties 8 (persistence and transition level), 20, 21, 22, 23, 24, 25, 26, 43 (contract level) and 44 (contract level) green, plus the re-runs of properties 3, 12 and 45 (4.14, 4.7, 4.21); M00 and M01 regression.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M03-GATE); R22, R46 to R56_

- [ ] 5. M04 — Playable visual and asset reference
  - Goal: Owner-approved style, asset pipeline and measured combined performance before bulk production. Child spec: `sf-visual-reference`. Concept and blockout may start after the M00 gate; completion needs M00, M01 and M02 gates.

  - [ ] 5.1 [M04-W01] (Owner) Provide concept direction and reference material for the Swedish street corner
    - **Preliminary (permitted before predecessor gates: M01, M02).** May start after M00-GATE (roadmap M04-W01). It produces concept and reference material only and does not complete or replace any gate.
    - Owner supplies concept art/reference (see `docs/references/`) for the stylised-realism direction: mixed-use building, ground-floor shop, pavement, road, tree, parked car, representative residents, small accessible interior. Kiro records the inputs and the open style questions (palette, level of detail, lighting, material approach). Preliminary work, may start after M00.
    - _Requirements: R63.8, R63.9, R63.10_

  - [ ] 5.2 [M04-W01] Produce the reference-street blockout with editable sources
    - **Preliminary (permitted before predecessor gates: M01, M02).** May start after M00-GATE (roadmap M04-W01). Blockout sources only; nothing here is an approved production asset.
    - Blockout of the reference environment in Blender with editable sources kept apart from runtime exports; a concept image is never treated as a game-ready asset.
    - _Requirements: R63.1, R63.4, R63.6_

  - [ ] 5.3 [M04-W02] Verify the asset import contract and register; Decision: OD-26 pipeline and OD-06 application
    - Verify metric scale, axes, pivots, materials, UV approach, collision, navigation, placement and interaction anchors and stable asset mappings by a Blender to Godot round trip; initial reusable building and material kit; asset register with source, creator/method, approval and licence status; apply the OD-06 binary policy; record the OD-26 decisions that belong here (texture workflow, repository policy).
    - Binary resources from content packages (Owner decision 2026-12-30, binding, contracts §4.5): this is the first task that consumes a binary resource of a package (textures, models, audio). A consumer must never use unverified or substituted content. The choice between retaining the bytes that the loader verified and verifying the digest at consumption time is made here, with a test using `ChangingSource` (tests/StadensFall.Content.Tests) in which the source changes after verification and the changed bytes are never used.
    - _Requirements: R63.2, R63.3, R63.4, R63.5, R63.7, R68.1, R68.2, R68.3, R68.4; OD-06, OD-26_

  - [ ] 5.4 [M04-W03] Implement presentation bindings and the third-person reference scene
    - `PresentationBinding` mapping `EntityId` to scene and asset revision, third-person movement, camera and contextual interaction using real domain identities, door and interior movement, identical affordances for equal object types, load/unload tests that never create, destroy or alter the logical entity; decision on interior/street edge presentation (OD-33).
    - _Requirements: R7.3, R16.5, R64.1, R64.2, R64.3, R64.4, R66.2; OD-33_

  - [ ] 5.5 [M04-W04] Build the character and outfit prototype; (Owner) approve rig decision (OD-26)
    - Body/appearance families on a shared rig convention, clipping validation for clothing combinations, outdoor-to-indoor outfit transition from owned garment state, semantic-attribute-to-visual mapper that never writes back, colour variants. Owner approves the rig approach.
    - _Requirements: R55.8, R55.9, R65.1, R65.2, R65.3, R65.5, R65.11; OD-26_

  - [ ] 5.6 [M04-W04] Write property test for the semantic-to-visual mapper (integration re-run)
    - **Property 26: Semantic attributes are independent of visual representation and respect dated history**
    - Re-run of the visual-independence clauses of Property 26 with the real mapper of 5.5 and M01 `SemanticAttributes` (complements 4.13 at M03 without depending on it): the mapper never writes back, colour variants and clothing combinations do not change stored attributes, and dated history is respected.
    - **Validates: Requirements R55.8, R55.9, R65.9**

  - [ ] 5.7 [M04-W05] Prove close inspection and seasonal variants
    - Readable Swedish text at the close-inspection distance, equal treatment of ordinary and important objects, seasonal tree variant keeping identity and position, document text/dates/names derived from authoritative content and not from image text.
    - _Requirements: R8.5, R61.3, R66.1, R66.2, R66.3, R66.4, R66.5_

  - [ ] 5.8 [M04-W06] Measure combined rendering and real-model performance
    - Measure frame time, movement, character presentation, local inference latency and CPU/GPU/memory together with representative residents and the M02 real model, using the separate evaluation harness. Report only measured values. Propose initial supported hardware, responsiveness and asset-budget targets.
    - _Requirements: R67.1, R67.2, R67.5, R67.6, R67.7; OD-08, C-01_

  - [ ] 5.9 [M04-W06] (Owner) Review the reference scene and approve visual style and performance targets
    - Owner reviews the playable scene at the intended gameplay camera, approves (or revises) the visual style, the reusable kit and the combined performance targets.
    - _Requirements: R63.5, R63.10, R67.2_

  - [ ] 5.10 [M04-GATE] Verify visual reference and asset pipeline — M04 is achieved when this task passes
    - Deliver the Owner-approved playable reference scene, representative editable sources, documented export/import conventions and a measured combined-performance report. Demonstrate a coherent recognisable style at the gameplay camera, usable door and room movement, clothing compatibility and a seasonal variant. A static concept image or an empty-scene frame rate is not sufficient.
    - Required checks: binding load/unload tests; round-trip import check; the re-run of property 26 (5.6); M00, M01, M02 regression.
    - **Owner approval:** visual direction and performance targets (5.9). No large-volume asset production is approved before this gate passes.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M04-GATE); R35, R63 to R68_

- [ ] 6. M05 — Game time and living-world simulation
  - Goal: a small town that stays logically active and consistent when not rendered. Child spec: `sf-world-time`. Depends on M01 and M03 gates.

  - [ ] 6.1 [M05-W01] Implement the authoritative World_Clock and activity-rate configuration
    - Owner decision 2027-01-01 (scheduling only, R11.13): the World_Clock is the time base of the three times of a statement about the past (when the fact or activity applied, when the person acquired the information, when the statement was made). The M02 temporal semantic boundary (3.9) must be bound to this clock here, without changing the meaning of the three times.
    - Owner assignment 2027-01-01 (second round): 6.1 with 6.10 owns the recorded simulation history.
    - Single `IWorldClock` with injected real-time source, authored historical start, `Advance`/`AdvanceBy`, activity-dependent rates as data, stop at the Case deadline, rate-table validator rejecting careful activities that are not strictly slower than travel and search, technical waiting never charged.
    - Implement `IGameTimeSink` of 2.21 on the World_Clock host: the clock stays the single authoritative source of game time, a sink call is only a request that the clock may bound or refuse (for example at the case deadline), and nothing else advances time. The richer `ClockDirective`, `RealDelta` and `ClockContext` of the design sketch are introduced here and at 6.3 (deferred from 2.21, Owner decision 1), replacing or extending the `IAwaitedResponseTimePolicy` result of 2.21 only with Owner approval.
    - _Requirements: R57.1, R57.2, R57.3, R57.4, R57.5, R57.6, R57.12, R33.2_

  - [ ] 6.2 [M05-W01] Write property test for careful-activity rates
    - **Property 16: Careful activities run at a lower rate than travel and search**
    - **Validates: Requirements R57.2, R57.3, R57.4**

  - [ ] 6.3 [M05-W01] (Owner) Decision: time rules and awaited-response behaviour (OD-14, OD-14a)
    - Kiro builds a prototype behind `IAwaitedResponseTimePolicy` (contract from 2.21 in M01; this task does not depend on M02) and compares every viable alternative A to E (A interview rate continues with a latency guard; B hold; C bounded game-time budget; D another prototype rule; E assigned simulated conversational duration independent of latency) using `ScriptedAwaitedJob` (2.21) and the World_Clock of 6.1 under fast and slow latency schedules. The parameterised conformance template checks R57.10: continuous activity-dependent time, no deadline crossing or lost opportunity from latency alone, no penalty for reading or typing speed, no disadvantage on slower hardware.
    - Owner decides OD-14a and records initial game time, pause and menu rules, rates and explicit action durations (OD-14). No alternative is assumed before this decision (R57.11). Confirmation with the real model is done at 7.10.
    - Deferred from 2.21 (Owner decisions 1 and 2): `ClockDirective` and its inputs are designed here with 6.1. The technical `elapsed` input stays separate from game time and never advances game time automatically. Whether and how an awaited interview advances time is exactly OD-14a, decided here, and no alternative is assumed before that.
    - _Requirements: R57.8, R57.9, R57.10, R57.11; OD-14, OD-14a, C-18_

  - [ ] 6.4 [M05-W02] Implement the Event_Scheduler
    - Owner decision 2027-01-01 (observation-to-knowledge rules, R59.7): presence, opportunity to observe, actual observation, acquired knowledge and permission to disclose are separate. This task defines the explicitly authorised rules that turn a recorded `Observation` into knowledge (none exists yet, see the 3.7 report); generated presence never grants case-relevant knowledge or a negative observation, and a person's statements about the person's own established activities stay possible. Tests: presence without an authorised observation acquires nothing, and an authorised observation acquires exactly what it defines, once, with its source.
    - Persisted `ScheduledEvent` with `CreationSeq`, layered deterministic order (deadline closure first, topological order over declared dependencies with priority only among unordered events, persisted tie-break), triggered events at the same instant, exactly-once execution with idempotency, execution of off-screen and accelerated events, per-instant unit of work with atomic abort at a configurable event/chain-depth bound (events, never real time), authored weather transitions, evidence deterioration/availability that never alters acquired records, colleague completions, tip and interview availability events.
    - Version-aware evidence-item membership (Owner decision 6, 2026-12-30, OD-09 section 14, contracts 3.12): an acquired record represents what was acquired at that time and evaluation depends on the immutable acquired content and its item membership, never on the current state of a source. M01 only documents the restriction that changing content uses distinct sources or capture areas. This task introduces authorised change events and scheduled source changes, so it must implement the complete version-aware solution (an item or capture names the version of the source it was captured from, with validator support under a new diagnostic code approved by the Owner) before real scenarios rely on changing documents, message histories or similar sources. Acceptance: a record captured before a scheduled change never gains items that the change introduced, and one source may change without ambiguous membership.
    - Define the conditional-event mechanism (Owner clarification 2026-12-22, contracts §7.6): a change that depends on something occurring is declared as a conditional or triggered event, not as a scheduled `History<T>` entry, and is recorded with `TryRecord` only when its event occurs. Acceptance: a conditional change whose event has not occurred never appears in any history or projection; when the event occurs it is recorded exactly once at that time; unconditional scheduled changes are unaffected. Deferred from 2.7 (Property 37): add the property-level test that a conditional change whose event has not occurred is absent from `Entries`, `Scheduled(now)`, `Recorded(now)`, `AsOf` and `Current` at every date, and is recorded exactly once, at the event time, when it occurs. No conditional type exists before this task, so 2.7 could not test it.
    - Authorised acquisition through events and observations (Owner clarification 2026-12-22, Property 2): a scheduled or triggered event that declares a person as witness or recipient adds the declared `Observation` or knowledge to that person's state when it occurs, recorded with its source, and to no one else. Acceptance tests cover both a person not party to the event (nothing acquired) and a party to the event (acquired exactly once, at the event time).
    - Generation controls for events (Owner decision 2026-12-28, contracts §3.9): when the event kinds are introduced here, validate generation controls on their properties (time, participants, places) through `GenerationControlRules` and the `generation_control` form of `defs`, with fixtures for the six modes (`Fixed`, `Constrained`, `Generated`, `Excluded`, `IntentionallyAbsent`, `IntentionallyUnknown`), the control requirement under effective relevance, and a fixed fact against a permission (R23.5). Retest under Property 3 (2.10 and 4.14). Also re-run the time and text form tests of 2.11 with these kinds. This task depends on the canonical print of exact times implemented at 2.14 (Owner decision 2026-12-29): the kinds carrying `time_value`, `time_bound` or `interval` rely on it, and the Property 4 exact-time retest of 2.14 is re-run with their fixtures.
    - Property 34 content-level integration test for the authorised change event (deferred from 2.16, Owner decision 2026-12-30): the event kinds and the conditional-event mechanism of this task carry `PniEntry.AuthorisedChange` on content. `ScenarioChecker` passes the occurred authorised change to `PniCheckContext` from these event definitions (no second event system, no duplicate of the mechanism above), and `ScenarioSemanticsPropertyTests` (or this task's own test class) adds the retest: a narrative entry that asserts what a person could not know is accepted only after an authorised change event of that person has occurred, and still rejected before it or when the event is not that person's. Until this task the check runs on content with no occurred event (contracts 3.11).
    - **Property 34: Scenario and world-semantic validation** (content-level retest of the authorised change event, extension of 2.16)
    - **Property 49: Perceived evidence and authorised changes of account** (integration re-run of 3.12 with the real event producer: an occurred authorised event satisfies exactly the `event_occurred` condition that names it, once, at its time and for no other person or entry; an event that has not occurred never satisfies one, and an unknown event identifier stays unevaluable). Bullet, not a separate task.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): when time-varying evidence is implemented, an acquisition preserves the exact information that was available at the time of acquisition (the content of the source as of the acquisition instant, with the version of the source or capture that the version-aware membership above names), and evaluation uses that preserved content and membership, never the current source state or a later `History` value (complements the OD-09 timing decision). `AcquiredRecord.Payload` already stores the captured text, so a regression test at this task proves that item membership too is fixed at acquisition: a scheduled change, a deterioration or a later correction of the source never adds or removes an item of an existing record, and acquiring after the change gives the new membership.
    - _Requirements: R34.1, R34.2, R34.3, R34.5, R58.1, R58.2, R58.3, R58.4, R58.5, R58.6, R58.7, R58.8, R58.9, R58.10, R58.11, R58.14, R58.15, R58.16_

  - [ ] 6.5 [M05-W02] (Owner) Decision: numeric same-instant runtime bound (OD-37)
    - Kiro measures representative and adversarial event chains and proposes the numeric limits (events per instant, chain depth) as technical configuration, not gameplay. Owner approves the values; the validator must not accept content that depends on the bound.
    - _Requirements: R58.17, R58.18; OD-37_

  - [ ] 6.6 [M05-W02] Extend the validator with ordering and same-instant fault classes
    - Reject dependency cycles, dependencies ordering a completion before deadline closure, conflicting simultaneous effects with no declared order or independence, statically determinable same-instant trigger cycles, and content whose behaviour depends on the runtime bound. Extend the Property 34 generators accordingly.
    - **Property 34: Scenario and world-semantic validation** (extension of 2.16)
    - **Validates: Requirements R58.6, R58.12, R58.13, R58.18**
    - _Requirements: R58.6, R58.12, R58.13, R58.18_

  - [ ] 6.7 [M05-W02] Write property test for scheduler exactly-once and invariance
    - **Property 14: Scheduler exactly-once, step invariance and save invariance**
    - **Validates: Requirements R34.1, R58.1, R58.3, R58.7, R58.8, R58.9**

  - [ ] 6.8 [M05-W02] Write property test for simultaneous-event ordering
    - **Property 39: Simultaneous events have a deterministic order**
    - **Validates: Requirements R58.2, R58.5, R58.6, R58.10, R58.11, R58.12**

  - [ ] 6.9 [M05-W02] Write property test for the same-instant bound
    - **Property 47: Exceeding the same-instant bound aborts the instant atomically**
    - **Validates: Requirements R58.14, R58.15, R58.16, R58.17, R58.18**

  - [ ] 6.10 [M05-W03] Implement resident presence, routines, journeys and bounded visitors
    - Owner decision 2027-01-01 (R55.12, R59.7): permanent and generated residents answer ordinary questions about their own past activities and whereabouts without manually authored dialogue per person. Use reusable routine templates, generated personal schedules and recorded simulation history, and keep planned, actual and remembered activity distinct (the remembered activity is what the person's knowledge and belief hold, never read from the simulation at answer time). Repeated questions, different question orders and save and load produce the same history, never a newly invented one (the property of 4.10 is re-run here). Presence near an event is recorded without granting an observation (see 6.4).
    - Owner assignment 2027-01-01 (second round): this task, together with 6.1, owns the recorded simulation history (planned, actual and remembered activity, and the history that the M02 temporal boundary of 3.9 is bound to).
    - Logical homes, workplaces, availability periods, routines, arrivals and departures, abstract off-map trips, unmodelled interiors as valid logical locations, scenario overrides limited to their interval, `Journey` records, visitors generated only by scheduler events under the Content_Lock and its generator version, protected bookings and observations untouched, recorded visitors keep identity. Decision: visitor bounds and retention of unobserved visitors (OD-22; not Owner-gated).
    - _Requirements: R52.3, R56.1, R56.2, R56.3, R56.4, R56.5, R56.6, R56.7, R59.1, R59.2, R59.5; OD-22_

  - [ ] 6.11 [M05-W03] Write property test for in-case visitors
    - **Property 32: Visitors generated during a Case respect the lock and protected facts**
    - **Validates: Requirements R52.6, R56.1, R56.2, R56.3, R56.4**

  - [ ] 6.12 [M05-W03] Write property test for generator isolation with scheduler-driven visitors (integration re-run)
    - **Property 44: Generator version isolation**
    - Re-run of 4.11 with visitors generated by scheduled arrival events (6.10): after a newer generator version is installed, a visitor generated during an active Case resolves to the locked generator version, and the result is stable across save and reload.
    - **Validates: Requirements R52.6, R54.8, R54.10, R56.1**

  - [ ] 6.13 [M05-W04] Implement fidelity and presentation coordination
    - Owner decision 2027-01-01 (spatial exposure, R59.7, R59.8): being unrelated to a Mystery never excludes a resident from the vicinity of a crime scene. Provide author-controlled spatial and temporal exposure constraints, with restrictions as local as possible, and the validator check that generated activity never contradicts protected truth and never creates an uncontrolled case-critical witness (extends the ordinary-movement rule of this task). Spatial exposure is not observation (6.4).
    - Nearby physical actors versus logical off-screen activity, preserved location, travel time, identity and possessions across load/unload, materialisation at the logical position, validator rule that ordinary movement cannot create an uncontrolled case-critical witness, no per-resident language-model agents.
    - Presentation is reached through a presentation port with a test-double presenter, so M05 does not depend on M04. The real Godot bindings are integrated at M06.
    - _Requirements: R59.3, R59.4, R59.5, R59.6, R62.2_

  - [ ] 6.14 [M05-W04] Write property test for fidelity changes
    - **Property 31: Fidelity changes preserve consequential presence**
    - **Validates: Requirements R59.2, R59.3, R59.4**

  - [ ] 6.15 [M05-W05] (Owner) Decision: sleep, fatigue and waiting balancing values (OD-14, remaining part)
    - Kiro prototypes with the World_Clock (6.1), the Event_Scheduler (6.4) and the activity-rate table from 6.3: amount of required sleep, fatigue and availability effects, waiting policy and consequences of night work, and compares alternatives on a synthetic night-work scenario under the single difficulty level. Owner approves; values are recorded before 6.16 is implemented.
    - _Requirements: R57.8, R60.1, R60.6; OD-14_

  - [ ] 6.16 [M05-W05] Implement sleep, waiting, deadline closure and pending-AI time policy
    - Required sleep with player-chosen timing and night work, manageable fatigue/availability abstraction (balancing values decided at 6.15), no hunger or private life, mandatory deadline closure by the police chief distinct from prosecutor rejection, earlier authored closure conditions, closure ordered before pending completions, success never converted to failure, closure offers accepted failure or restore with non-spoiling feedback, clock jumps and late assignment results cannot bypass closure, background jobs never pause the clock.
    - _Requirements: R29.6, R33.1, R33.2, R33.3, R33.4, R33.5, R33.6, R33.7, R41.5, R57.7, R60.1, R60.2, R60.3, R60.4, R60.5, R60.6_

  - [ ] 6.17 [M05-W05] Write property test for deadline closure
    - **Property 13: The clock never crosses the deadline unclosed**
    - Property 12 re-run (hand-over from 2.33, scheduling only): add the failed (accepted failure after closure) and deadline-closed sequence kinds to `SolutionRevealChecker` in `tests/StadensFall.SyntheticCase.Tests` (closure and accepted failure never unlock the Solution, a later restore relocks it, an earlier success is never converted). The tripwire test `Fixed_failed_and_deadline_closed_sequences_do_not_exist_at_M01_and_this_check_fails_when_a_lifecycle_adds_them` fails when 6.16 adds such a member and is replaced at this task.
    - **Validates: Requirements R29.6, R33.1, R33.2, R33.3, R33.4**

  - [ ] 6.18 [M05-W05] Write property test for background processing
    - **Property 40: Background processing never pauses the world**
    - Uses `ScriptedAwaitedJob` from 2.21 as the pending background job, so this test has no dependency on M02.
    - **Validates: Requirements R41.5, R57.7**

  - [ ] 6.19 [M05-W05] Write property test for technical waiting with the real World_Clock (integration re-run)
    - **Property 15: Technical waiting adds no game time**
    - Re-run of 2.22 with the real World_Clock (6.1) and Event_Scheduler (6.4) and the `ScriptedAwaitedJob`, under every latency schedule and with the awaited-response policy chosen at 6.3: clock advance depends only on activity rate and explicit durations.
    - **Validates: Requirements R41.5, R57.6**

  - [ ] 6.20 [M05-W06] Implement scheduled colleague activity and authored environment state
    - Scheduled colleague work with completion notifications through the scheduler and the persisted assignment state machine, inexpensive predictable behaviour, `EnvironmentState` with separate season, weather, daylight and ground state, scenario-prescribed values, deterioration recorded off-screen without changing earlier photographs.
    - Requested and received records (R25.2, deferred from 2.20, Owner decision 5): an assignment that requests a record produces a requested record state, and its scheduled completion produces a received `AcquiredRecord` with provenance, the responsible colleague and the completion time, distinct from an uncollected source and a collected item. Integration tests: a requested record is not in the Journal as received material before completion; on completion exactly one immutable received record appears, exactly once across save and restore (with 4.6 and 6.21); it is never altered by later changes of the original.
    - Version-aware evidence-item membership (Owner decision 6, 2026-12-30): scheduled deterioration and authored environment state change sources over time, so the version-aware item membership of 6.4 must cover these sources too. Acceptance: a photograph or copy taken before a state change never gains items of a later state, and evaluation of that record is identical before and after the change.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): a record and a received record preserve the exact information that was available at the time of acquisition or completion (see 6.4); deterioration and availability events recorded off-screen never change what an earlier acquisition preserved.
    - OD-09 (Owner 2026-12-30, decisions 6 and 7): a received record (including an examination or analysis result produced by colleague work) contains only the information items that the completed work actually produced. Introduce the typed item origin `examination_result` here, produced only by the completed examination and preserving its captured content, limitations and provenance. Securing an object never supplies an unproduced result. A test covers both.
    - _Requirements: R29.1, R29.2, R29.3, R29.4, R61.1, R61.2, R61.3, R61.4, R62.1, R62.2, R62.3_

  - [ ] 6.21 [M05-W06] Write property test for assignment restore with the real scheduler (integration re-run)
    - **Property 43: Assignments are restored and resumed exactly once**
    - Re-run of 4.6 with the real Event_Scheduler and colleague work of 6.20: a save taken while an assignment completion event is pending restores with remaining duration, resources and completion event id intact, and the completion executes exactly once, including when it crosses the deadline closure.
    - **Validates: Requirements R29.7, R29.8, R29.9, R47.7, R58.3**

  - [ ] 6.22 [M05-W06] Write property test for acquired records under scheduled deterioration (integration re-run)
    - **Property 10: Reading is not acquiring, and acquired records are immutable**
    - Re-run of 2.24 with scheduler-driven evidence deterioration and availability events (6.4, 6.20): events change the state of sources but never alter an acquired record or earlier photograph.
    - Property 11 retest (Owner decision 6, 2026-12-30): with scheduled source changes in place, re-run the evaluation checks of 2.29 against records captured before and after a change. A record captured earlier never gains items that a later change introduced, and its evaluation outcome is identical before and after the change (evaluation reads the immutable acquired content and its item membership only). The version-aware membership of 6.4 must be implemented before this retest and before real scenarios rely on changing documents, message histories or similar sources.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): the retest also proves that the information preserved at acquisition time is exactly what was available then (see 6.4): record content, item membership and provenance are compared with an independent snapshot taken at the acquisition instant, after deterioration, availability and correction events at later instants.
    - **Validates: Requirements R24.1, R34.5**

  - [ ] 6.23 [M05-W06] Write property test for deadline closure with scheduled colleague work (integration re-run)
    - **Property 13: The clock never crosses the deadline unclosed**
    - Re-run of 6.17 with the real scheduled colleague work of 6.20: results that complete at or after the deadline, and clock jumps by sleep or waiting, cannot bypass closure, and an earlier success is never converted to failure.
    - **Validates: Requirements R29.6, R33.1, R33.2, R33.3**

  - [ ] 6.24 [M05-W06] Write property test for prescribed environment
    - **Property 33: Prescribed environment is never overridden**
    - **Validates: Requirements R61.1, R61.2, R61.4**

  - [ ] 6.25 [M05-GATE] Verify living-world time — M05 is achieved when this task passes
    - In a compact test environment: several residents move between ordinary activities; a colleague's work and an authored environmental/evidence event occur off-screen; the player switches between travel and careful examination or interview with consistent time effects. Save and restore pending activities without skipped or repeated events.
    - Demonstrate the chosen sleep mechanism and controlled night work. Test mandatory closure at and when crossing the hard deadline, including unresolved supplementation, pending work, save/reload and earlier success; no solution access on failure and no conversion of success to failure. Test an earlier closure condition separately and a fixture without it staying open until its own deadline. Verify retry and accepted-failure progression to the later authored case start.
    - Required checks: properties 13, 14, 16, 31, 32, 33, 34 (extended), 39, 40, 47 green, plus the re-runs of properties 10, 13, 15, 43 and 44 (6.22, 6.23, 6.19, 6.21, 6.12); OD-14, OD-14a, OD-14 sleep and fatigue (6.15) and OD-37 decisions recorded; M01 and M03 regression. M05 does not depend on M02.
    - Not required: traffic, broad life simulation, all seasonal assets.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M05-GATE); R33, R34, R56 to R62_

- [ ] 7. M06 — Integrated 3D investigation vertical slice
  - Goal: first genuine playable investigation loop in Godot, internal and synthetic. Child spec: `sf-vertical-slice`. Depends on M02, M03, M04 and M05 gates.

  - [ ] 7.1 [M06-W01] Implement case launch, player character and third-person navigation
    - Start the synthetic Case in a small accessible environment: `CreatePlayerCharacter` command with simple supported appearance and age choices (or representative equivalents; scope approved at 8.7, OD-34), Semantic_Attributes stored independently of visuals, stable identity bindings, navigation. Case_Start_Backup written before play.
    - Open item, player-facing case description (found in the Owner playtest of the M01 harness, 2026-12-30): the Player sees no briefing of the case. The synthetic M01 mystery definitions carry only an id, a start and a deadline, and the harness has no briefing command, although the design data model (CF §7.1) lists a player-facing description for the Mystery. This task is the first that starts a Case for the Player, so it must decide how the description is shown at case launch and read from the content (the authoring of Case 1's description is at 8.2). Not implemented at M01.
    - Spatial access checks (deferred from 2.20, Owner decision 7): `InspectSource` and `Acquire` currently check only that a source is `Accessible`. Require that the acting person is at or can reach the source location, with the same non-spoiling `NotAvailable` rejection. Integration test: from another location both commands are rejected identically to an unknown source and change nothing, and at the location they succeed.
    - _Requirements: R47.1, R64.1, R65.6, R65.7, R65.9, R69.1, R69.7_

  - [ ] 7.2 [M06-W01] Build the synthetic vertical-slice content
    - Owner decision 2027-01-01: the statement content form defined here carries the three times of a statement about the past (when the fact or activity applied, when the information was acquired, when the statement was made; R11.13), preserves uncertainty and provenance, and lets a historical question resolve against the person's established knowledge and beliefs about the requested period without an authored topic per date (R11.14). The slice also carries fixtures for a resident's ordinary past activity (R55.12), presence without observation (R59.7), different awareness of one relationship (R38.15) and an open investigative question (R37.9, R38.12), built on the M02 demonstrations of 3.9.
    - Deferred by the Owner 2027-01-01 (second round), open, fail closed until decided: the content form of an open investigative question and its answer order, and the content form of the period of an entry together with the time-period questions listed at 3.12. Propose both here for Owner approval before any content member is added.
    - Future direction of the period rule (Owner decision 2027-01-01, recorded at 3.12, not implemented in M02): a person should describe the known portion of a partially overlapping period with its limitations explicitly preserved, and never invent precision or imply that nothing happened outside the known period. The cautious fail-closed rules of 3.9 follow-up B stay until then. The content form of period-qualified holdings is defined here and re-run at 7.14.
    - Synthetic Case content for the slice: small environment, a modelled private interior with consent/authorisation path, ordinary and authored objects, several residents, authored and prior-played archive fixtures, a colleague task. States that it is neither the official first Mystery nor a release.
    - Property 34 content-level integration test for prior statements (deferred from 2.16, Owner decision 2026-12-30): this is the first scenario task whose content carries statements a person has made (the authored and prior-played archive fixtures and the residents above). It defines the statement content form, records it in the contracts, and the statement content form requires Owner approval before it is used, and lets `ScenarioChecker` pass the authored statements to `PniCheckContext` (`StatementLog`). `ScenarioSemanticsPropertyTests` (or this task's own test class) adds the retest: an authored entry that contradicts an earlier statement of the same person is `SFC-SCEN-003` (`ContradictsPriorStatement`) unless it is an authorised correction, and an entry consistent with the earlier statements is accepted. Until then the check runs with an empty statement log (contracts 3.11).
    - **Property 34: Scenario and world-semantic validation** (content-level retest of prior statements, extension of 2.16)
    - _Requirements: R69.4, R69.6, R79.1_

  - [ ] 7.3 [M06-W02] Implement physical interaction, evidence handling, access control and custody; Decision: OD-12 basic permissions
    - Inspect ordinary and authored objects, read a note in place, photograph or collect when allowed, review the acquired archive record, later examine a secured object at an accessible examination location (the Journal holds records, not virtual access), consent/authorisation for private spaces with request, decision and action as separate events, authored examination results with cost, provenance and limitations.
    - OD-09 (Owner 2026-12-30, decision 7): the information items of a record equal what the acquisition actually captured. A photograph or partial capture contains only items of its captured area, securing or collecting an object contains no examination result that has not been produced, and an examination produces its own record with the `examination_result` origin. Tests for partial capture and for securing before examination.
    - Record the basic permission rules decision (OD-12; Owner approval).
    - Custody movements and examination locations (deferred from 2.20, Owner decision 11): 2.20 reaches only `InSitu` to `SecuredAtStation`. Implement the movement of a secured item to an examination location (`AtExaminationLocation`) and back, with location, access and responsible person. Integration test: custody changes never alter an existing `AcquiredRecord`, and a secured item can be examined only at an accessible examination location.
    - Live content lookup (deferred from 2.20, Owner decision 10): 2.20 has none, because records are self-contained snapshots and the Journal never reloads from sources or newer packages. If this task adds a lookup of source content from installed packages, it must read through the active `ContentLock` and respect session, case and access restrictions. Integration test: installing a newer revision during an active case never changes what the lookup returns or any Journal entry.
    - _Requirements: R24, R25, R26.1, R26.2, R26.3, R26.4, R26.5, R30.1, R30.2, R30.6, R30.7, R35.1, R35.2; OD-12_

  - [ ] 7.4 [M06-W02] Write property test for per-category permissions
    - **Property 28: Permissions are enforced per category**
    - Contract level for R30.3 to R30.5: categories registered by the test itself (including one that requires prosecutor approval) exercise the per-category decision model. The telephone and financial categories are re-run at 15.3.
    - **Validates: Requirements R30.1, R30.3, R30.4, R30.5**

  - [ ] 7.5 [M06-W03] Implement the in-world free interview and transcript UI
    - Owner decision 2027-01-01: decide here the content representation of suggested questions (R44.5), which contracts 3.13 left open (a suggested question reaches the engine only as a topic reference chosen by the interface until then). The decision follows R44.3 (optional, general, context-appropriate, never a checklist that solves the Case) and needs Owner approval before any content kind is added. Open investigative questions (R37.9) are typed by the Player as free text and are never replaced by a suggestion that names a suspect or a clue.
    - Deferred by the Owner 2027-01-01 (second round), open, fail closed until decided: the open-question content form and answer order (see 3.17 and 7.2) reach the interview UI only after the Owner approves them.
    - Approach one person at a time, free written Swedish through the real dialogue mechanism, optional suggested questions from public details and acquired material only, evidence presentation, exact transcripts, delegated interviews recorded independently, ordinary resident interaction.
    - Evidence presentation uses `PresentRecord` and `PresentStatement` of 2.20 only. The interview must call `PlayerKnownStatements.Learn` (with 3.10) for statements the Player hears, so that the UI offers only statements the Player legitimately knows. Integration test in the slice: a statement the Player never heard cannot be presented and is rejected like an unknown one.
    - _Requirements: R7.5, R37, R42, R44.1, R44.2, R44.3, R69.1_

  - [ ] 7.6 [M06-W04] Implement the investigation journal, field access and archive lookup; Decisions: OD-11, OD-27
    - Swedish Journal at the police-station computer with acquired records, separate notes and limited field access, no hidden truth or automatic deductions, archive search over authored and prior-played fixtures with provenance and no spoiler metadata.
    - Record decisions on Journal automation and field access (OD-11) and archive search fields and request workflow (OD-27), Owner approval.
    - Viewer disclosure (deferred from 2.20, Owner decision 6): a colleague or interviewee gets an empty Journal by default. Any disclosure of the Player's Journal to them decided with OD-11 must be permission-based and per record, never a bulk view, and must go through `JournalProjection`. Integration test: without the permission the viewer sees nothing, with it only the permitted records, and no relevance, ranking or hidden metadata. A Player-created suspect list, if offered, is a `PlayerNote`-based or `PlayerAuthoredContentAttribute`-marked Player-authored feature (2.20 clarification), and the Journal must still not generate one (R27.5).
    - Any live content lookup added here reads through the active `ContentLock` (see 7.3); acquired records stay self-contained.
    - Archive content schema (deferred from 2.23, Owner decision 4, 2026-12-30): the package-based archive source lands here, with Owner approval of the new content kind. It covers the archive content kind and its schema (the authored historical file with its availability rule: `VisibleFrom`, `EarlierCasesPermitted` and the revision-bound spoiler validation), the diagnostic for missing locked archive content (today `LockedArchiveContentMissingException` from `PoliceArchive` and a controlled `NotAvailable` rejection at the command boundary, with no diagnostic code), and the other diagnostics of that kind. The application-level archive search added here must report missing locked content as a failure result, never as an empty hit list (Owner decision 6, 2026-12-30). The validator that checks the spoiler validation is task 8.4.
    - Reference acquisition (Owner decision 5, 2026-12-30): R28.3 requires an explicit reference as a separate mechanism from the copy of 2.23. It keeps the original archive identity and the captured information, and a referenced record is not independent support apart from its source (see 2.28). Repeated copy acquisition of one entry may keep making separate records.
    - _Requirements: R8.1, R27.1, R27.2, R27.3, R27.4, R27.5, R27.6, R28; OD-11, OD-27_

  - [ ] 7.7 [M06-W05] Implement delegation, assignments and specialist examination; Decision: OD-13
    - Delegate a task with time, availability, provenance and completion; delegated interview or examination with case-defined uncertainty; qualitative advice from acquired records only; re-verify assignment restore against 4.4 in the 3D slice.
    - Record the level of Player control over delegated questioning (OD-13; Owner approval).
    - Requested and received records (R25.2) in the 3D slice: re-run the integration tests of 6.20 with the real delegation commands, so that a delegated request yields a requested record, and its completion yields exactly one received `AcquiredRecord` with provenance.
    - _Requirements: R7.2, R26.2, R26.3, R29.1, R29.2, R29.3, R29.4, R29.5, R44.1, R44.4; OD-13_

  - [ ] 7.8 [M06-W05] Write property test for assignment restore with real delegation (integration re-run)
    - **Property 43: Assignments are restored and resumed exactly once**
    - Re-run of 4.6 and 6.21 with the delegation commands of 7.7: delegated interviews and examinations restore with their persisted state and complete exactly once, and a resource that became unavailable leaves the assignment unable to proceed without losing it.
    - **Validates: Requirements R29.6, R29.10, R29.11, R47.7, R48.6**

  - [ ] 7.9 [M06-W06] Implement prosecutor submission, supplementation, success reveal and retry; Decision: OD-10 interface
    - Player-facing selection of suspect and supporting records (OD-10 interface; Owner approval), qualitative feedback requesting supplementation, success without compulsory reconstruction, optional solution viewing after success only, unsuccessful outcome with Case_Start_Backup retry.
    - OD-09 (Owner 2026-12-30): the Player selects records, so a mixed record's contradicting items always apply when it is submitted. Exactly one suspect is selectable (zero or several is an invalid submission with no state change, the list stays for OD-28). Feedback shows only the closed outcome categories and authored qualitative notes grounded in the submission, with no correctness oracle, hidden combination, missing-clue location, strength level or score.
    - Owner design question (raised in the M01 playtest, 2026-12-30; recorded, not resolved): how should the Player explain or rebut known contradictory evidence, rather than merely omit it from a submission? At M01 the Player can only leave a contradicting record out of the selection (a mixed record's contradicting items always apply when it is submitted). Decide this with the Owner before the interface is built, together with OD-10. Nothing is implemented.
    - Deferred from 2.28 (OD-09 section 14 decision 9): the Swedish phrasing of the closed feedback categories and the authored notes (a language model may phrase the closed meaning and never evaluates), and the Player-facing interface for `SubmitCase` and the voluntary `GameSession.ViewSolution` after success. Acceptance: the interface offers suspect selection and record selection only, shows no solution before success, after a rejection, during supplementation or after a Case_Start_Backup restore, and shows no correctness, strength level or score in any feedback text.
    - _Requirements: R31, R32, R47, R69.2, R69.3; OD-10_

  - [ ] 7.10 [M06-W07] Run integration regression in the 3D slice
    - Verify clock, world identity, saves and content locks, pending AI cancellation, evidence preservation and local processing together. Re-measure combined performance against the 5.9 targets. Confirm the OD-14a policy with the real model and fast/slow latency (R57.10). Repeat the M03 persistence checks against the real dialogue interface through the re-run tasks 7.11, 7.12, 7.13, 7.14, 7.8 and 7.15.
    - **Property 49: Perceived evidence and authorised changes of account** (integration re-run of 3.12 in the vertical slice: on the synthetic slice content of 7.2, evidence that is acquired but not presented changes no reaction, a decisive record presented to that person changes the account or gives the confession through the real interview interface and the real saves, several weak records never do by count, and a confession neither changes cooperation nor concludes the Case or unlocks the solution). Bullet, not a separate task.
    - _Requirements: R16, R41, R57.10, R67.3, R69.5_

  - [ ] 7.11 [M06-W07] Write property test for technical waiting in the integrated slice (integration re-run)
    - **Property 15: Technical waiting adds no game time**
    - Re-run of 2.22 with the real job queue (3.13), the World_Clock (6.1) and the real local model in the 3D slice: awaited interviews with real latency add no game time beyond the policy chosen at 6.3.
    - **Validates: Requirements R41.5, R57.6**

  - [ ] 7.12 [M06-W07] Write property test for invalid commands and stale results across restore (integration re-run)
    - **Property 17: Invalid commands and stale results do not change state**
    - Re-run of 3.15 across manual restore and case-start restore: a completion issued before a restore or after leaving an interview is discarded without state change, and invalid commands stay rejected through the 3D command path.
    - **Validates: Requirements R16.7, R41.4, R48.5**

  - [ ] 7.13 [M06-W07] Write property test for delayed interview responses across restore (integration re-run)
    - **Property 42: Delayed interview responses are accepted only against the current state**
    - Re-run of 3.14 with the persistence of 4.4: a save made with an uncommitted provider response never stores it as an accepted statement, and a response arriving after restore or interview change is discarded.
    - **Validates: Requirements R40.10, R40.11, R40.12, R41.7, R48.5**

  - [ ] 7.14 [M06-W07] Write property test for disclosure and history with generated residents (integration re-run)
    - Owner decision 2027-01-01: the re-run also covers, with residents of 4.9 and the schedules of 6.10, a generated resident's ordinary past activity (repeated questions, different question orders and save and load give one history, R55.12), presence near an event without an automatically granted observation (R59.7), asymmetric awareness of one relationship that a reusable rule generated without revealing a secret relationship (R38.15), and an open investigative question that matches several independently permitted meanings (R37.9, R38.12).
    - **Property 48: Historical retrieval does not override knowledge, belief or disclosure**
    - Re-run of 3.9 with residents produced by the generator of 4.9: a generated resident discloses only what the stored profile and dated history permit, and retrieval of dated history does not grant knowledge.
    - Period content (Owner decision 2027-01-01, recorded at 3.12): with the period-qualified holdings of 7.2, a person describes the known portion of a partially overlapping period with its limitations explicitly preserved, and never invents precision or implies that nothing happened outside the known period. Until that is approved and implemented the fail-closed `PeriodNotResolved` of 3.9 follow-up B stays.
    - **Validates: Requirements R11.12, R55.11**

  - [ ] 7.15 [M06-W07] Write property test for save and restore with interview state (integration re-run)
    - **Property 20: Save and restore round trip**
    - Re-run of 4.5 with real interview transcripts, media payloads and 3D-slice state: save, restore and case-start restore reproduce the observable state without regenerating anything.
    - **Validates: Requirements R46.3, R46.7, R47.2, R47.3, R47.4, R47.6**
    - **Property 49: Perceived evidence and authorised changes of account** (integration re-run of 3.12 with the real save and load of 4.4: the presentations, the capture coverage of every acquired record, the statements with their `Supersedes` links and the occurred events survive a round trip, every condition evaluates identically after a load, and a restored Case_Start_Backup satisfies none). Bullet, not a separate task.

  - [ ] 7.16 [M06-W07] (Owner) Review the vertical slice
    - Owner plays the slice and confirms the player, not a model or label, performs the deduction (R7.6).
    - _Requirements: R7.6, R69.1_

  - [ ] 7.17 [M06-GATE] Verify integrated investigation — M06 is achieved when this task passes
    - A tester enters the world, explores, secures information, freely questions people, organises evidence, requests colleague work, makes a reasoned submission and reaches the correct outcome with no developer editing of game state. The tester can also make an insufficient or incorrect submission, receive non-spoiling feedback and recover through save or retry.
    - Verify on-site reading versus preserved records, later physical examination at an accessible location, single-interviewee transcripts, basic archive retrieval from authored and prior-played fixtures, success-only solution reveal, consent/authorisation path. This is an internal synthetic slice, not Case 1 or a release.
    - Required checks: property 28 (contract level) and the M06 re-runs of properties 15, 17, 20, 42, 43 and 48 green, and all earlier properties; M02, M03, M04, M05 regression.
    - **Owner approval:** Owner review of the slice (7.16).
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M06-GATE); R24 to R32, R37, R42 to R44, R47, R64, R69_

- [ ] 8. M07 — First mystery and town production plan
  - Goal: Owner-approved first case, mechanics, geography and release profile. Child spec: `sf-case-one`. Outlines may start early; the gate depends on M04 and M06 gates. **Kiro does not invent the Case 1 story, start, deadline or year.**

  - [ ] 8.1 [M07-W01] (Owner) Provide the Case 1 outline
    - **Preliminary (permitted before predecessor gates: M04, M06).** Owner input that may be provided after M00-GATE. It does not complete or replace any gate.
    - Owner provides start and mandatory latest completion deadline, opening circumstances (murder or disappearance), true sequence, persons and roles, motives, information sources, ordinary misleading material, conclusion and success/failure conditions. Preliminary input; may be provided before M07 gate work begins.
    - _Requirements: R70.1, R70.2; OD-16, C-11_

  - [ ] 8.2 [M07-W01] Record Case 1 protected truth separately and validate its chronology
    - **Scheduled here (Owner decisions 2026-12-29, contracts §14.11 and §14.12).** (a) One-sided dates ("before X", "after X"): they are unsupported until this task, and no date is invented to stand for them. Before this task authors a person or record whose date is known only as before or after something, it decides the representation with the Owner (including its validation and its effect on Property 6 and Property 37) and records it in the contracts. (b) Dated life-status mechanisms beyond the 2.13 contract, for the missing-person truth and the history of the people of Case 1: the minimal `KnownAlive` and `KnownDeceasedBy` assertions of contracts §14.3 are used first and extended only where this task needs more. Disappearance, emigration and moves out of the town for residents and relationships are decided at 9.3, and their transition semantics at 4.17.
    - Open item, player-facing case description (Owner playtest 2026-12-30): the authored player-facing description of Case 1 is content that this task keeps apart from the protected truth, and it is the text that the case launch of 7.1 shows. The M01 synthetic mysteries have none.
    - Store Owner-provided protected truth apart from the player-facing description using the content schema, and validate start/deadline against the chronology rules. Nothing is invented; gaps are returned to the Owner.
    - Solution text and protected truth (deferred from 2.28, OD-09 section 14 decision 9): the authored solution text of Case 1 that a `SolutionStore` holds (opaque text at M01) comes from this protected-truth model, with exactly one owner of the perpetrator datum shared with `case_evaluation.suspect` (see 8.4). Acceptance: the solution of a Mystery is part of its protected truth, is never part of any player-facing projection, and reaches the Player only through `GameSession.ViewSolution` after a successful submission.
    - _Requirements: R20.1, R20.2, R70.2_

  - [ ] 8.3 [M07-W02] (Owner) Provide evidence and witness design
    - **Preliminary (permitted before predecessor gates: M04, M06).** Owner input that may be provided after M00-GATE and 8.1. It does not complete or replace any gate.
    - Owner defines qualitative submission requirements, valid alternative paths, contradictions, missed opportunities, the Protected_Surroundings extent, which people and facts are authored or reviewed, and any archived investigations used (source, availability, mechanics).
    - _Requirements: R53.3, R53.5, R70.3_

  - [ ] 8.4 [M07-W02] Encode the evidence design as validation fixtures and acceptance scenarios
    - Express the Owner design as sufficiency combinations, counter-evidence relations, protected-surroundings declarations and archive availability rules that the validator can check; no optional prior-case record is made essential without an alternative.
    - OD-09 (Owner 2026-12-30): author the Case 1 evidence design in the protected scenario-rule model of contracts 3.12 and reconcile the `case_evaluation.suspect` datum with the full protected-truth model of M07 (one owner of the perpetrator). Add the validator checks of contracts 3.12 that need the full content (attainable requirements, counter-free realisation, no correctness oracle) and extend the model only with Owner approval.
    - Acceptance criteria deferred from 2.28 (OD-09 section 14 decisions 1 and 9): (a) validator check 8 (a counter-free realisation of every combination, the solvability class of R28.11) and check 12 (a warning for a requirement with a single supporting item and no alternative route); (b) the spoiler review of every feedback note text and of the supplementation combinations, as the broader spoiler validation that `SFC-SCEN-035` (a structural safeguard, not a complete guarantee) does not provide. No supplementation request, feedback note or combination structure may, by itself, establish that the submitted suspect is correct. Include fixtures in which a supplementation combination can only ever be satisfied by material that implicates the correct suspect, and verify that the validator reports them.
    - Property 34 fault class later-Mystery solvability (deferred from 2.16, Owner decision 2026-12-30): implement the content-level check and add its Property 34 retest (`ScenarioSemanticsPropertyTests` or the task's own test class). A later Mystery whose required information has no guaranteed source or supported alternative across the permitted earlier outcomes (R28.11) is rejected with a diagnostic naming the information and the outcome. The permitted outcomes are the declared set decided at 4.15 (OD-18) and exercised by the fixtures of 4.16, the required information and its sources are the sufficiency combinations encoded here. The check is the validator side only: the solvability verification of the complete Case 2 after every permitted Case 1 outcome stays at 14.2.
    - **Property 34: Scenario and world-semantic validation** (content-level retest of later-Mystery solvability, extension of 2.16)
    - Spoiler validation of archive files (Owner decision 1, session of tasks 2.23 to 2.26, 2026-12-30): this task encodes the archive availability rules that the validator checks (`ArchiveAvailability`: `VisibleFrom`, `EarlierCasesPermitted`, `SpoilerValidationRef`). The validator must verify the specific content revision (`AuthoredHistoricalFile.ContentDigest`) against the protected facts of the permitted Case and produce the result as a `ValidatedRevision` (Case and digest). An author-supplied flag alone never admits a file to an earlier Case, and a revision change invalidates the validation. The archive content schema itself lands in 7.6.
    - M01 post-gate review (2026-12-30), integration risk (record only, not implemented): review the worst-case complexity of the evidence-combination evaluation before production mysteries are introduced. `CaseEvaluator` assigns items to the requirements of a combination by backtracking. The technical limit `ScenarioRules.MaxRequirementsPerCombination` (8) bounds the requirements, but not the number of candidate items per requirement or the number of combinations, counter-evidence rules and submitted records. Measure with the largest authored Case 1 evidence design (many items per proposition, all combinations, a submission of every acquired record), record the worst case against the performance budget (OD-08), and add a validator warning or a limit on candidate items per requirement if the product of candidate counts can become large, with Owner approval of any limit.
    - M01 post-gate review (2026-12-30), diagnostic aggregation (closed, Owner decision 5, 2026-12-30): `DiagnosticCollector` caps diagnostics per code (default 100, contracts 9.3) and the loader, the dependency resolver and the merge step cap with their own collectors. A test with more than 100 diagnostics of one code from a single package reproduced that the omitted count was lost on the way to `ContentValidator`'s `DroppedPerCode`. It is fixed within contracts 9.3 (each layer result carries its `Dropped` counts and the validator adds them with `DiagnosticCollector.AddDropped`), and `DiagnosticCountAggregationTests` is the closing evidence. The one remaining open point is below. A code that is reported with different severities would let a capped warning hide an error of the same code: no such code exists today. Any layer that this task adds with its own collector must hand its dropped counts on in the same way, with a test for it, and must emit no code with mixed severities.
    - _Requirements: R28.11, R31.4, R53.3, R53.7, R70.3_

  - [ ] 8.5 [M07-W03] (Owner) Approve the implicit onboarding design
    - Kiro drafts natural situations introducing station, journal, physical investigation, questioning, authorisation and colleagues without conspicuous tutorial or revealed deductions, with manageable resources and time under the single difficulty level; Owner approves.
    - _Requirements: R70.4, R72.3_

  - [ ] 8.6 [M07-W04] (Owner) Decision: town plan and accessible interiors (OD-36)
    - Kiro prepares the compact town layout proposal, fixed landmarks, addresses, interior list and indicative expansion plan weighing long-term reuse, and whether a railway station is needed. Owner approves; required versus ambience versus future interiors are distinguished (C-12).
    - _Requirements: R70.5, R70.8, R71.3, R71.4, R71.10; OD-36_

  - [ ] 8.7 [M07-W05] (Owner) Decision: release profile, mechanics traceability and pull-forward list (OD-17, OD-34)
    - Kiro maps every mechanic the approved story needs to a proven capability or an M14 work package and proposes the public profile (recommended: includes M10 and M11) and the alpha player-creation scope (OD-34). The complete public-release creation scope is confirmed later at 13.2. Owner decides.
    - **Required step: pull-forward closure.** For each M14 capability selected, Kiro moves its whole closure and not only the headline task: (i) the M14 implementation task; (ii) every M14 task in its `after` list; (iii) every Decision task that gates it, with its Owner approval; (iv) every property-based, re-run and integration task that verifies it. Default closures: access, search and arrest decisions = 15.1; telephone and financial records = 15.1, 15.2, 15.3; specialist analysis and archive search = 15.4; public communication, tips and information transfer = 15.5, 15.6, 15.7, 15.8; team resources and guidance = 15.9; richer social and evidential conditions = 15.10; complex case structure and multiple culpable persons = 15.11, 15.12. Task 15.13 (aggregate fixtures and regression) is never pulled forward; fixtures for a selected mechanism are created inside that mechanism's own tasks.
    - Kiro then (a) lists the selected tasks in `pulledForward` of the Task Prerequisites section, (b) places them after the M07 gate (8.10) and before 10.3 in the Task Dependency Graph, (c) adds them to the `after` lists of 10.3, the M09 gate (10.9) and the M12 gate (13.13), (d) updates the Milestone_Tracker, and (e) re-runs the traceability validator (1.10).
    - **No circular dependency.** M09-GATE and M12-GATE depend on the individual pulled-forward tasks and never on M14-GATE (15.14). M14-GATE depends on M09-GATE (10.9) and re-verifies the pulled-forward capabilities together with the rest of M14 as regression. The validator rejects any dependency path from 15.14 to 10.3, 10.9, 13.13 or a pulled-forward task.
    - Task 8.7 is not complete until the steps above are done. If M10 or M11 is deferred, record Deferred_Scope with its own gate and remove the 13.3 and 13.13 dependency for that capability only.
    - _Requirements: R3.9, R4.2, R4.3, R4.7, R70.6, R74.11; OD-17, OD-34_

  - [ ] 8.8 [M07-W06] Create the asset and validation register for Case 1
    - Bounded list of required asset families, models, authored records, reusable materials, AI character profiles and ordinary generation controls, with acceptance scenarios, permitted earlier/later states and approval responsibilities; package separation for town and case.
    - _Requirements: R17.1, R17.6, R70.5, R70.8_

  - [ ] 8.9 [M07-W05] (Owner) Approve the first-case production plan
    - Owner approves outline, investigation logic, intended mechanics, initial geography, public-release profile and the single difficulty level. Recorded as the Owner-approval input of 8.10.
    - _Requirements: R70.7, R4.2_

  - [ ] 8.10 [M07-GATE] Approve first-case production plan — M07 is achieved when this task passes
    - Verify that the Owner approved the Case 1 outline, investigation logic, mechanics, initial geography and release profile (8.9), that the single difficulty level is confirmed (no selectable presets), that all story-required functionality is either proven already or linked to an explicit prerequisite work package and gate (8.7), and that the production list needs no full city or unrelated simulation.
    - Required checks: traceability from story mechanics to tasks reviewed; M04 and M06 regression.
    - **Owner approval:** Case 1 plan and release profile.
    - Large scenario-dependent production must not start if story, setting or mechanics are unresolved. Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M07-GATE); R4, R53, R70_

- [ ] 9. M08 — Initial playable town and persistent population
  - Goal: compact, populated town centre for Case 1. Child spec: `sf-case-one`. Depends on M03, M04, M05 and M07 gates. Content follows the Owner-approved plan (8.6, 8.8) and invents no story.

  - [ ] 9.1 [M08-W01] Build the authored town structure and the town package skeleton
    - Owner decision 2027-01-01 (historical world model, R11.13 to R11.15): integrate the temporal semantic boundary prepared at 3.9 with the dated historical definitions of this task, so that a statement about the town's past separates when the described fact applied from when the person acquired it and when it was said, and a historical question resolves against the person's own knowledge and beliefs about the period and never against the objective dated values.
    - Approved area (square, town hall, police station, mixed-use apartment buildings, office premises, town hotel, restaurant/pub, river boundary; railway station only if approved) with stable addresses, spatial containment, locations as logical places and dated historical definitions, as a separately versioned town package.
    - Generation controls for entities and locations (Owner decision 2026-12-28, contracts §3.9): the location, building, premises and address kinds introduced here validate generation controls on their properties through `GenerationControlRules` and the `generation_control` form, with fixtures for the six modes and the control requirement under effective relevance, and are retested under Property 3 (2.10 and 4.14).
    - Dated validity and historical content (Owner decisions 2026-12-29, contracts §14): every location, building and premises declares its validity explicitly (`Always`, an interval or `Unknown`, never an implicit default), dated changes preserve the preceding state, and the `SFC-WORLD-*` diagnostics and the world view of task 2.13 are wired to the validator for these kinds with fixtures. The content form and schema for the `building` validity are introduced here.
    - Property 34 fault classes history contradiction and dated-value overwrite (deferred from 2.16, Owner decision 2026-12-30): implement the content-level checks and add their Property 34 retest (`ScenarioSemanticsPropertyTests` or the task's own test class) for the dated location, building and premises kinds introduced here. A definition that contradicts established authored history (R19.5) is rejected. A definition that replaces or edits an earlier dated entry of the same definition lineage (its value, start or source) instead of appending a dated change is rejected (R11.7, R19.5, design D15). Appending a dated change that preserves the preceding state is accepted. The diagnostics reuse the `SFC-WORLD-*` family of task 2.13 where its documented meaning fits, and otherwise take new codes assigned in the contracts.
    - **Property 34: Scenario and world-semantic validation** (content-level retest of history contradiction and dated-value overwrite, extension of 2.16)
    - _Requirements: R17.1, R35.1, R35.4, R35.5, R71.1, R71.8, R71.9_

  - [ ] 9.2 [M08-W02] Produce modular assets and approved accessible interiors
    - Approved interiors under existing building identities, exterior-only buildings keeping addresses and future-compatible anchors (C-12), reviewed geometry and reusable modules, equal quality for ordinary and relevant objects.
    - Replaces the minimal `InteriorBinding` of task 2.13 (Owner decision 2026-12-29, Q4) with the approved interior content form: a binding is contributed by a package to an existing building identity, its validity lies within the building's validity (`SFC-WORLD-005`), the reference diagnostics stay distinct (`SFC-REF-001` with its scope, `-002`, `-003`), and a later extension package may add the binding by declaring the dependency (contracts §14.7).
    - Property 34 fault classes unmodelled-boundary evidence and missing required evidence image or interior (deferred from 2.16, Owner decision 2026-12-30): implement the content-level checks and add their Property 34 retest (`ScenarioSemanticsPropertyTests` or the task's own test class) with the interior bindings and the evidence and asset bindings of this task. Essential evidence behind a location without an interior representation and without an authored alternative acquisition channel is rejected (R35.3). A required evidence image, interior or case-critical visual feature that is missing is rejected and never replaced by unrelated content (R21.5). An optional decorative asset keeps its explicitly compatible fallback (R21.6). Evidence with an authored alternative channel, and a required asset that is present, are accepted.
    - **Property 34: Scenario and world-semantic validation** (content-level retest of unmodelled-boundary evidence and missing required evidence image or interior, extension of 2.16)
    - _Requirements: R19.4, R35.2, R35.3, R66.2, R71.2, R71.3, R71.4_

  - [ ] 9.3 [M08-W03] Populate authored and generated residents with ordinary contents
    - Owner decision 2027-01-01 (relationship model, R38.15): keep objective relationships, a person's knowledge of relationships, beliefs, subjective attitudes and permission to disclose separate. Knowing a person grants no knowledge of that person's other relationships (a spouse may be unaware of an affair that another person knows or suspects). Relationships and awareness may be asymmetric and time-dependent. Ordinary relationship knowledge may be generated through explicit reusable rules that never reveal a secret or protected relationship automatically. Relationship awareness is authored or rule-generated state, never derived from the objective relationship.
    - Authored/reviewed relevant residents plus persistent generated households with homes, workplaces, wardrobes, furniture and possessions, validated placement, compatible appearance, stable persistence.
    - Generation controls for possessions, households and relationships (Owner decision 2026-12-28, contracts §3.9): the possession, household and relationship kinds validate generation controls through `GenerationControlRules` and the `generation_control` form, with the six modes and the control requirement under effective relevance, retested under Property 3 (2.10 and 4.14).
    - Persons, households and relationships under the world view of task 2.13 (Owner decisions 2026-12-29, contracts §14.3, §14.4): the person kind carries the life record (birth, death and the `KnownAlive` and `KnownDeceasedBy` assertions, with unknown birth, unknown death date and unknown life status kept distinct, and no death in the timeline stated explicitly), ownership, tenancy and residency are independent dated relationships with stable identifiers, and a relationship is ended by a separate termination record, never by editing it. Dated life-status mechanisms for emigration and moves out of the town are decided here (2.13 scheduled them), and one-sided dates follow the decision of 8.2.
    - Property 34 fault classes history contradiction and dated-value overwrite for persons and relationships (deferred from 2.16, Owner decision 2026-12-30): extend the content-level checks of 9.1 to the life record, ownership, tenancy and residency kinds introduced here and add their Property 34 retest (`ScenarioSemanticsPropertyTests` or the task's own test class). A relationship edited instead of ended by a separate termination record, and a definition that contradicts an authored life record, are rejected. A termination record and an appended dated change are accepted. The realised-history side (a contradictory prior tenancy at a transition) stays with 4.16 and 4.17.
    - **Property 34: Scenario and world-semantic validation** (content-level retest for persons and relationships, extension of 2.16)
    - _Requirements: R55.1, R55.2, R55.3, R55.5, R55.6, R65.1, R65.3, R71.5_

  - [ ] 9.4 [M08-W04] Implement businesses, visitors and daily life
    - Owner decision 2027-01-01 (procedural witness roles, R59.9): implement explicitly authorised procedural witness roles. An author defines the permitted observations and the eligibility conditions without selecting the individual witness. The assignment is historically consistent, locked with the Content_Lock and reproducible (the same career always gets the same witness), and it never invents new case-critical evidence and never changes the solution. Controlled ordinary generated observations use the same rules. Residents near a crime scene keep separate presence, opportunity, observation, knowledge and disclosure permission (R59.7).
    - Shops, workplaces, public locations, hotel visitors under the case-locked generator, plausible schedules and access restrictions, free dialogue with any available resident regardless of importance, controlled ordinary generated observations, ambience irrelevant to the investigation.
    - _Requirements: R35.5, R56.1, R56.2, R59.1, R59.6, R71.5, R71.6_

  - [ ] 9.5 [M08-W05] Apply first-case season, weather and vehicle ambience; measure production performance
    - First-case season/time/weather, vegetation and parked-vehicle ambience, navigation, scale, access and readability checks, integrated real-model performance with representative resident counts against the approved targets, approved interior-binding contracts.
    - _Requirements: R61.1, R61.2, R61.3, R64.4, R67.3, R67.4, R71.5_

  - [ ] 9.6 [M08-W06] Publish and validate the town and catalogue packages; test several generated careers
    - **Property 6: Historical availability depends on world date and the content lock only**
    - Separately versioned validated town and catalogue packages, generated backgrounds verified across several careers, consistency checks and state preservation on reload.
    - **Property 6 retest (Owner decision 2026-12-29, contracts §14.12).** Re-run `WorldAvailabilityPropertyTests` against the real published town, catalogue and interior content across several generated careers (life records, dated relationships and terminations, interior bindings, installed-later content and release dates), with the real lock, in addition to the contract-level run at 2.13 and the lock re-run at 2.19.
    - _Requirements: R17.1, R17.6, R21.3, R71.7, R79.4_

  - [ ] 9.7 [M08-W06] (Owner) Review the first playable town
    - Owner reviews the town for coherence, ordinary-life feel and scope.
    - _Requirements: R71.8_

  - [ ] 9.8 [M08-GATE] Verify first playable town — M08 is achieved when this task passes
    - The approved central area is navigable and coherently populated, with the station and investigation-location interiors required by the plan. Ordinary citizens are encountered and approached for free dialogue; the town reads as a town and not a collection of clues; not every building needs an interior; assets, generated state, scene bindings and performance meet the approved scope; the area was not enlarged to compensate for emptiness.
    - Required checks: package validation (9.6) green; generated-background consistency across careers; M03, M04, M05, M07 regression.
    - **Owner approval:** Owner review of the town (9.7).
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M08-GATE); R35, R55, R59, R71_

- [ ] 10. M09 — Complete introductory mystery (internal alpha)
  - Goal: Case 1 end to end for internal testing. Child spec: `sf-case-one`. Depends on M06, M07 and M08 gates plus every M14 capability selected at 8.7. Story content comes only from the Owner-approved plan.

  - [ ] 10.1 [M09-W01] Implement Case 1 as a separately versioned Mystery package
    - Authored events, characters and knowledge (PNI, authored lies), initial resources, evidence, restrictions, weather/time, evaluation rules, archive availability and mandatory deadline, referencing shared town residents and locations without duplication.
    - _Requirements: R17.1, R17.6, R72.1, R70.2_

  - [ ] 10.2 [M09-W02] Implement protected and ordinary surroundings
    - Owner decision 2027-01-01: apply the spatial and temporal exposure constraints of 6.13 and the procedural witness roles of 9.4 to the Case 1 surroundings: unrelated residents may be near the scene, their presence grants no case-relevant knowledge and no negative observation, and a generated activity never contradicts protected truth (R59.7 to R59.9).
    - Reviewed neighbours, witnesses, absent persons and controlled red herrings; non-critical generated population and items without contradictions or clue markers; validator check that generated activity cannot intersect protected observations.
    - _Requirements: R53.3, R53.4, R53.6, R53.7, R53.8, R53.9, R72.2_

  - [ ] 10.3 [M09-W03] Complete the required investigation flow including pulled-forward M14 capabilities
    - Implement every mechanic the approved Case 1 needs: access conditions, collection/photography, interviews, records, colleague assignments, specialist findings and prosecutor feedback. Execute the M14 closure selected at 8.7 (the tasks listed in `pulledForward`, under their own M14-Wxx IDs). They are prerequisites of this task; no placeholder mechanic remains.
    - _Requirements: R3.9, R72.2, R72.5_

  - [ ] 10.4 [M09-W04] Implement natural guidance, player creation scope, interface access and sleep handling
    - Colleague and context-based introduction of tools without solving the case, player appearance and age at the approved alpha scope, station and field interface accessibility, sleep and time handling in context.
    - _Requirements: R60, R65.7, R72.3, R72.9_

  - [ ] 10.5 [M09-W05] Verify failure, retry and completion paths
    - Successful submission without reconstruction; near-sufficient submission needing further work; wrong accusation; authored failure including police-chief closure (in a supporting fixture if Case 1 does not use it); solution viewing only after success and never automatic; no perpetrator or decisive undiscovered evidence revealed on failure; free saves and independent restore of the start backup.
    - _Requirements: R32, R33, R34, R47, R72.6_

  - [ ] 10.6 [M09-W06] (Owner) Arrange blind playtesting
    - Owner supplies testers who do not know the solution; Kiro prepares build, session protocol, logging and a review form focused on questions, evidence acquisition, uncertainty, time pressure, inhabitants and guidance.
    - _Requirements: R7.6, R72.4_

  - [ ] 10.7 [M09-W06] Analyse playtests, fix logical gaps and sample generated worlds
    - Fix accidental omissions through content tests and never by exposing the answer; run several eligible generated worlds; confirm more than one valid route where the scenario permits.
    - _Requirements: R53.10, R72.4, R72.5, R72.7_

  - [ ] 10.8 [M09-W06] (Owner) Review gameplay and Case logic
    - Owner reviews gameplay and case logic against the intended feeling of personally solving the mystery.
    - _Requirements: R7.6, R72.8_

  - [ ] 10.9 [M09-GATE] Verify complete internal Case 1 — M09 is achieved when this task passes
    - A player without prior knowledge of the solution begins and completes Case 1 from start to prosecutor handover through the implemented interfaces without developer assistance or manual state intervention. Where the scenario permits, more than one valid route succeeds. Implicit onboarding and credible ambience are present, and it is a genuine case and not a feature test.
    - Required checks: all pulled-forward M14 tasks selected at 8.7 are complete and verified by their own acceptance, property and integration tasks (not through M14-GATE, which depends on this gate); failure/retry paths (10.5); player creation at alpha scope; M06, M07, M08 regression.
    - The alpha may be text-only with limited transport and must not be presented as the finished public feature set if M10/M11 remain mandatory in the approved profile.
    - **Owner approval:** Owner review of gameplay and Case logic (10.8).
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M09-GATE); R32, R47, R53, R60, R65, R72_

- [ ] 11. M10 — Local Swedish speech and interview recordings
  - Goal: spoken Swedish through the same controlled interview path. Child spec: `sf-speech`. Depends on M02 and M06 gates. The evaluation spike may start early.

  - [ ] 11.1 [M10-W01] Spike: evaluate offline Swedish speech recognition and synthesis candidates
    - **Preliminary (permitted before predecessor gates: M02, M06).** May start after M00-GATE (roadmap M10-W01). It is a measurement spike and does not complete or replace any gate.
    - Preliminary technical spike (may start after M00): run candidates on representative hardware, measure accuracy on names, numbers, times and negations, latency and resource use; report only measured values. Add speech cases to the evaluation corpus.
    - _Requirements: R45.7, R67.5; OD-21b, OD-30_

  - [ ] 11.2 [M10-W01] (Owner) Decision: speech engines, audio retention and microphone interaction (OD-21b)
    - Kiro presents the spike results and alternatives; Owner decides engines, voice selection, retention of recordings and recording interaction; licences recorded (OD-30). Setup and failure feedback are defined in Swedish.
    - _Requirements: R45.4, R45.5, R45.7; OD-21b, OD-30_

  - [ ] 11.3 [M10-W02] Implement speech input with review and correction
    - `ISpeechRecognizer` adapter, word-level confidence, reviewable text, mandatory review where names, numbers, times or negations may have changed, routing through the existing interpretation and authorisation path, typed input always available.
    - _Requirements: R45.1, R45.2, R45.5, R45.6_

  - [ ] 11.4 [M10-W02] Write property test for uncorrected speech text
    - **Property 30: Uncorrected speech text creates no effect**
    - **Validates: Requirements R45.2, R45.6**

  - [ ] 11.5 [M10-W03] Implement speech output of accepted answers
    - `ISpeechSynthesizer` voicing exactly the accepted text; no lip-synchronisation or advanced emotional performance required; modest voice catalogue.
    - _Requirements: R45.3, R45.5_

  - [ ] 11.6 [M10-W04] Implement interview recording and transcript retention
    - Preserve delivered questions and statements with provenance and the approved audio retention, stored through the media-payload mechanism, compatible with manual saves, restore and text interviews.
    - _Requirements: R42.1, R42.2, R45.4, R46.6_

  - [ ] 11.7 [M10-W05] Test local concurrency and failure handling
    - Speech, dialogue inference, rendering and background jobs together; failed recognition, wrong names or numbers, unavailable services, cancellation and pending work without duplicate state changes; performance on the agreed hardware.
    - _Requirements: R41.1, R41.3, R41.4, R45, R67.3_

  - [ ] 11.8 [M10-GATE] Verify speech-enabled interviews — M10 is achieved when this task passes
    - A player conducts a representative interview in spoken Swedish, corrects a significant misrecognition, hears the accepted response and reviews the recording and transcript through the investigation records. Typed input remains available. Grounding and knowledge constraints are identical for text and speech, and all processing is local in ordinary play. Required performance and usability targets are met on the agreed hardware.
    - Required checks: property 30 green; M02 and M06 regression.
    - Not required: advanced voice performance or emotional animation. No Owner approval is stated beyond decisions at 11.2.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M10-GATE); R45_

- [ ] 12. M11 — Personal driving and colleague-assisted transport
  - Goal: choose between driving personally and being driven. Child spec: `sf-transport`. Depends on M04, M05 and M06 gates.

  - [ ] 12.1 [M11-W03] Spike: personal driving feasibility in an isolated scene
    - **Preliminary (permitted before predecessor gates: M04, M05, M06).** May start after M00-GATE. It uses placeholder geometry only, binds no domain identities, produces no approved assets and does not complete or replace any gate.
    - Build an isolated Godot scene with a placeholder vehicle, third-person driving, entry and exit, and measure physics and frame cost. Report only measured values and any needed change of the first-release profile as an Owner decision (roadmap risk register, speech and driving).
    - _Requirements: R67.5, R73.2, R73.3_

  - [ ] 12.2 [M11-W01] Extend logical journeys and route connections
    - Extend `Journey` with origin, destination, mode, interval and route state; preserve observations and Case events during travel; no full traffic network.
    - _Requirements: R59.1, R73.1, R73.5_

  - [ ] 12.3 [M11-W01] Write property test for journey consistency
    - **Property 35: Journey state is consistent**
    - **Validates: Requirements R59.1, R73.1**

  - [ ] 12.4 [M11-W02] Establish the initial drivable vehicle family
    - Vehicle contract (dimensions, driver/passenger anchors, collision, colours, historical availability), individual vehicle instances with registration and ownership, limited civilian and police catalogue entered in the asset register.
    - _Requirements: R55.6, R68.1, R68.4, R73.2_

  - [ ] 12.5 [M11-W03] Implement personal driving
    - Manageable third-person vehicle controls, entry/exit, observation along the route, stopping where supported, travel time consistent with the World_Clock.
    - _Requirements: R57.1, R73.3_

  - [ ] 12.6 [M11-W04] Decision and implementation: colleague-assisted travel presentation (OD-20)
    - Prototype real-time and arrival-transition presentations, Owner decides (OD-20); implement and verify timing; skipped observations never become acquired evidence.
    - _Requirements: R73.4, R73.6; OD-20_

  - [ ] 12.7 [M11-W05] Implement relevant traffic and persistence of vehicles and journeys
    - Ordinary traffic and parked vehicles for the initial area and relevant routes; consequential vehicle locations, registrations and journeys persisted; no metropolitan traffic simulation.
    - _Requirements: R46.2, R73.5_

  - [ ] 12.8 [M11-W06] Integrate with cases and measure performance
    - Personal and delegated transport through representative streets, events and saved states, with observation opportunities intact, without unnecessary physics or AI cost; re-measure combined performance.
    - _Requirements: R67.3, R73.1, R73.3, R73.4_

  - [ ] 12.9 [M11-GATE] Verify two transport options — M11 is achieved when this task passes
    - A player reaches a supported destination by driving personally and by colleague transport; both respect observation opportunities, the authoritative clock, vehicle identity and simulation continuity. A small route network and vehicle catalogue are sufficient.
    - Required checks: property 35 green; saved-state continuity for journeys and vehicles; M04, M05, M06 regression.
    - No Owner approval is stated beyond the OD-20 decision (12.6). Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M11-GATE); R73_

- [ ] 13. M12 — First public release candidate and release
  - Goal: deliverable, installable first release of the complete Case 1. Child spec: `sf-release-one`. Depends on the M09 gate; on M10 and M11 gates unless the Owner-approved profile (8.7) defers either.

  - [ ] 13.1 [M12-W01] (Owner) Decision: final revision-retention, severe-defect recovery and migration-range policy (OD-19)
    - Kiro reviews the initial policy recorded at 4.1 against the behaviour of the real saves, packages and the synthetic subsequent-case packages, and proposes the final policy. The Owner has accepted this timing (initial policy at 4.1, final policy here). Owner approves before the persistence and integrity verification tasks of this milestone (13.5, 13.11). Checked at M12-GATE (13.13).
    - _Requirements: R22.3, R22.7; OD-19_

  - [ ] 13.2 [M12-W01] (Owner) Decision: confirm the complete public-release Player character-creation scope (OD-34)
    - Kiro lists the creation options, value ranges, asset variants and interface implemented for the alpha (10.4) and proposes the complete public-release set. Owner approves. No placeholder may ship in place of an approved option. The decision is recorded before the scope verification task 13.3.
    - _Requirements: R65.6, R65.7, R65.8, R65.10; OD-34_

  - [ ] 13.3 [M12-W01] Verify scope and feature integration against the approved profile
    - Verify the M09 gate and the M07-approved profile; require M10 and M11 gates unless the Owner deferred them (then record Deferred_Scope, known limitations and a retained later gate); verify every M14 capability required by Case 1 is complete; no case-critical placeholder ships; all approved Player-creation options (OD-34, scope confirmed at 13.2) are present.
    - _Requirements: R4.2, R4.3, R4.4, R65.8, R74.1, R74.10, R74.11_

  - [ ] 13.4 [M12-W06] (Owner) Decision: tamper protection and recovery-save status (OD-29, OD-23)
    - Kiro prepares the review of OD-29 (recommended: logical separation only, no tamper protection) and OD-23 (automatic recovery saves, slot UX and backup retention; required only if added). Owner decides; the outcome is recorded before release integrity verification (13.11). The revision-retention and severe-defect policy (OD-19) is decided separately at 13.1.
    - _Requirements: R22.3; OD-23, OD-29_

  - [ ] 13.5 [M12-W03] Verify persistence and content resilience on the release build
    - Normal and case-start saves, reload, restore, interruption recovery, schema and version warnings, update isolation; synthetic subsequent-case packages prove career progression before a second public mystery exists.
    - Verify behaviour against the final OD-19 policy (13.1).
    - _Requirements: R22, R46, R47, R48, R74.4_

  - [ ] 13.6 [M12-W04] (Owner) Decision: public deployment, compatible hardware and package and model distribution policy
    - Kiro presents the measured results (5.8, 9.5, 11.7, 12.8), the licence register (OD-30) and alternatives for distributing the game, the model and runtime, and content packages (bundled or separate, update path, hardware tiers). Owner decides the supported hardware, the distribution channel and the update policy. Recorded before packaging (13.7).
    - _Requirements: R67.2, R68.3, R74.5, R74.6; OD-30_

  - [ ] 13.7 [M12-W04] Package the desktop release and verify local inference
    - Validated desktop release with compatible model/runtime setup, content packages, dependency and licence documentation (OD-30), Swedish player instructions; test that ordinary play makes no non-local AI connection.
    - Apply the deployment, hardware and distribution policy decided at 13.6.
    - _Requirements: R8.1, R36.2, R68.3, R74.5; OD-30_

  - [ ] 13.8 [M12-W05] Verify performance, usability and accessibility
    - Measurements against approved hardware and AI/graphics targets with representative populations; readable text and documents, discoverable controls, recoverable Swedish provider and content errors without spoilers.
    - _Requirements: R8.4, R67.3, R74.6_

  - [ ] 13.9 [M12-W02] (Owner) Conduct blind Swedish playtests across generated backgrounds
    - Owner supplies testers; Kiro prepares the release-build protocol covering successful, incomplete and failed paths, implicit tutorial, presence, access, time, evidence preservation, free interviews and prosecutor outcome. Success permits optional solution viewing; other paths withhold it.
    - _Requirements: R7.6, R74.2_

  - [ ] 13.10 [M12-W02] Repeat closure, physical-evidence and single-interviewee checks on the release build
    - Automated and scripted repeats of the M05/M06 checks on the released build; confirm no selectable difficulty rule sets.
    - _Requirements: R26.1, R33, R37.2, R74.3_

  - [ ] 13.11 [M12-W06] Verify release integrity
    - Asset provenance and package revision retention, reproducible release artefacts, build and test results, release notes, known limitations distinguishing approved deferrals from defects, installation checks, baseline revisions needed by supported Case 1 saves.
    - Verify that retention, migration and severe-defect recovery behave as the final OD-19 policy (13.1) requires.
    - Release-readiness item (Owner decision 2026-12-22): the pinned SHA-256 values of the IANA release and the `backzone` block (`tools/build-tzdb.ps1`, docs/dependency-register.md section 2.3) are sufficient for development. Before the first public release, verify the IANA GPG signature (`tzdata2026f.tar.gz.asc`) of the pinned release independently and record the result, or record the Owner's decision not to.
    - _Requirements: R22.2, R68, R74.7, R74.9_

  - [ ] 13.12 [M12-W06] (Owner) Approve the release candidate
    - Owner approves after test results, scope verification and gameplay review. Publication happens only through the authorised release process and a separate explicit Owner instruction.
    - _Requirements: R1.8, R74.8_

  - [ ] 13.13 [M12-GATE] Approve and publish first release — M12 is achieved when this task passes
    - Verify the M09 gate, the M10 and M11 gates as the approved profile requires, and every M14 capability Case 1 requires; blind playtest results (13.9); repeated checks (13.10); resilience (13.5); packaging and local-inference verification (13.7); performance and usability (13.8); release integrity (13.11).
    - After Case 1 concludes the career waits for the next released case, without an unrelated open-world mode. Do not claim the long-term feature set is finished.
    - Verify that the final OD-19 policy (13.1) is satisfied by the retention, migration and recovery tests, and that the OD-34 confirmation (13.2) is satisfied by the creation tests.
    - **Owner approval:** release candidate (13.12). Publication only through the authorised process.
    - Record evidence and limitations. Not authorisation to commit, push, tag or publish.
    - _Requirements: Appendix A (M12-GATE); R3, R4, R22, R65, R67, R68, R74_

- [ ] 14. M13 — Second mystery and verified real world expansion
  - Goal: real second case and verified migration. Child spec: `sf-expansion`. Depends on the M12 and M03 gates. Story content comes from the Owner.

  - [ ] 14.1 [M13-W01] (Owner) Provide the Case 2 outline; Decision: OD-25 runtime-generated persons in authored Mysteries
    - **Preliminary (permitted before predecessor gates: M12).** May be provided before M12-GATE once 8.1 has fixed the Case 1 deadline. It does not complete or replace any gate; M03-GATE still applies.
    - Owner provides Case 2 start (strictly after Case 1's latest deadline across supported revisions), deadline, histories and allowed effects of Case 1 outcomes. Decide whether authored Mysteries may involve runtime-generated persons (OD-25; default not allowed). Preliminary input may start before M12 completes.
    - Update the protected multi-case history and expansion plan record with the approved Case 2 outline.
    - _Requirements: R20.3, R20.7; OD-25_

  - [ ] 14.2 [M13-W01] Implement Case 2 as a package and verify solvability after every permitted Case 1 outcome
    - Case 2 package with shared locations and people, chronology validated across supported revisions, no contradictory prior tenancy, archive information guaranteed or with a supported alternative, solvability after accepted failure of Case 1.
    - _Requirements: R28.11, R51.3, R51.5, R75.1_

  - [ ] 14.3 [M13-W02] Add town enrichment through the package pipeline
    - Bounded adjacent area, an interior in an existing building, new authored people or an approved combination, with historical applicability independent of release date. Relevance (contracts §3.9a): enrichment installed between investigations is evaluated under the `case_relevance` overlays of the next Case, and an installed person never becomes permanently classified by an earlier Case.
    - _Requirements: R19.1, R19.4, R75.3_

  - [ ] 14.4 [M13-W03] Verify update and continuity across three career types
    - Case 1 careers created before the expansion, active Case 1 saves and retries after installation, and new careers begun with Case 2 installed; chronology windows across supported revisions; both housing fallbacks with real or representative fixtures; generated households, outfits, furnishings and records preserved.
    - _Requirements: R22.5, R50, R51, R52, R75.2, R75.3, R75.4_

  - [ ] 14.5 [M13-W04] Verify actual cross-case continuity
    - Reuse an established authored person or institution, test a dated transition (arrival, move or employment change), verify the Player's age across the actual case dates and through save/retry (using the M03 synthetic fixture where dates do not cross an age increment).
    - _Requirements: R10, R49.4, R49.5, R75.5_

  - [ ] 14.6 [M13-W05] Verify Case 2 gameplay and update the roadmap and migration records
    - Complete gameplay, alternative paths, outcome conditions and expansion dependencies verified; migration tests and production records updated with lessons from Case 1.
    - _Requirements: R75.1, R75.6, R79.4_

  - [ ] 14.7 [M13-W05] (Owner) Review Case 2 and approve distribution
    - Owner review and release approval before public distribution of the second Mystery.
    - _Requirements: R75.6_

  - [ ] 14.8 [M13-GATE] Verify real second-case expansion — M13 is achieved when this task passes
    - A player who began with only Case 1 and a new player who begins with Cases 1 and 2 both progress in the canonical sequence without inconsistent history; later-added historically compatible places are available earlier for the new career; active saves keep their content; the older career integrates additions only between cases and preserves residents and records; Case 2 is solvable after permitted Case 1 outcomes; Player age is correct at each case date and after restoring earlier saves.
    - Required checks: M03 regression (properties 20 to 26, 43, 44); M12 regression.
    - **Owner approval:** review and release approval before public distribution (14.7).
    - Record evidence and limitations. Not authorisation to commit, push, tag or publish.
    - _Requirements: Appendix A (M13-GATE); R22, R28, R49, R51, R75_

- [ ] 15. M14 — Broader investigation capabilities
  - Goal: reusable investigation mechanics, delivered feature by feature. Child spec: `sf-investigation-extensions`. Depends on the M09 gate. **Each work package is independently schedulable; any package the approved Case 1 needs is pulled forward at 8.7 and must be verified before the M09 and M12 gates.** The static wave position below is the default; task 8.7 re-waves selected tasks.

  - [ ] 15.1 [M14-W01] Implement broader access, authorisation and arrest decisions
    - More complete access/search/arrest workflows enforced by game rules; wrong decisions carry only authored consequences and never automatically end the Case; arrest never establishes guilt. Record the full permission-rule decision (OD-12, Owner approval).
    - _Requirements: R30.1, R30.2, R30.6, R30.7, R76.1; OD-12_

  - [ ] 15.2 [M14-W02] Implement prosecutor-approved telephone and financial records
    - Per category, pending, refused and approved decisions; retrieval request blocked until approval; authored records delivered only after an authorised retrieval completes, with provenance and time cost. Tests cover each category independently (extends Property 28; example tests for both categories).
    - Requires the full permission decision of 15.1. The per-category property is re-run at 15.3.
    - _Requirements: R30.3, R30.4, R30.5, R76.2_

  - [ ] 15.3 [M14-W02] Write property test for per-category permissions with telephone and financial records (integration re-run)
    - **Property 28: Permissions are enforced per category**
    - Re-run of 7.4 with the telephone and financial categories of 15.2: pending, refused and approved prosecutor decisions are enforced per category, retrieval is blocked until approval, and the categories are independent.
    - **Validates: Requirements R30.3, R30.4, R30.5**

  - [ ] 15.4 [M14-W02] Expand specialist analysis and archive search
    - Authored uncertain or incomplete specialist results with no invented certainty; archive search by case, person, address, date and recorded identifiers with request workflows (OD-27); authored historical files and earlier played-case records stay separate; no restricted or future entries leak; available archives never identify decisive clues. Property 45 fixtures are re-run.
    - _Requirements: R26.2, R26.3, R28, R76.2; OD-27_

  - [ ] 15.5 [M14-W03] (Owner) Decision: public communication and tip rules (OD-35)
    - Kiro proposes media channels, tip categories and volumes, resource costs, prioritisation or triage alternatives (manual order; delegable arrival-order processing; delegable observable-property filter) and information-transfer rules, none revealing reliability. Owner decides before implementation.
    - _Requirements: R76.18, R76.21; OD-35_

  - [ ] 15.6 [M14-W03] Implement public communication, tips and information transfer
    - Player-decided communication, scenario-defined Tips (relevant, irrelevant or incorrect), spontaneous contacts, tip processing costs colleague resources, information moves between individuals only through defined transfer events, rumours never become fact, no relevance flag, truth indication or ranking in the tip projection, no uncontrolled case-critical fact.
    - Authorised acquisition (Owner clarification 2026-12-22, Property 2): a defined transfer event gives the recipient knowledge or belief that the statement was made, recorded with its source, and never establishes the statement's meaning as an objective fact. Acceptance tests cover both an undefined transfer (nothing acquired) and a defined transfer (acquired as stated).
    - _Requirements: R76.3, R76.10, R76.11, R76.12, R76.13, R76.14, R76.15, R76.16, R76.17, R76.18, R76.19, R76.20_

  - [ ] 15.7 [M14-W03] Write property test for tips and information transfer
    - **Property 27: Tips and information transfer are scenario-defined**
    - Also covers both directions of Property 2 (Owner clarification 2026-12-22): no acquisition without a defined transfer event, and successful acquisition with it, where a transmitted statement yields at most knowledge or belief that it was made.
    - **Validates: Requirements R76.10, R76.12, R76.15, R76.16, R76.17**

  - [ ] 15.8 [M14-W03] Write property test for tip presentation
    - **Property 46: Tip presentation does not reveal relevance**
    - **Validates: Requirements R76.13, R76.18, R76.19, R76.20**

  - [ ] 15.9 [M14-W04] Implement team resources and investigative guidance
    - Scenario-defined staffing, work allocation, delegated questioning, advice and competing opportunities that never solve the case for the Player.
    - _Requirements: R7.2, R29, R44, R76.4_

  - [ ] 15.10 [M14-W05] Implement richer social and evidential conditions and validate with the real model
    - Owner decision 2027-01-01 (R38.12, R38.15): validate with the real model the open investigative questions and the asymmetric, time-dependent relationship awareness of 9.3, including constrained information spread between people and a respondent's opinion or suspicion expressed with its uncertainty, without inferring a motive from a disagreement and without a ranked list of suspects.
    - Attitudes, repeated interviews, memories, constrained information spread, witness consistency, stronger and contradictory evidence, case-defined confession conditions; validate behaviour against the core safeguards with the real model through the evaluation harness.
    - _Requirements: R38, R39, R40, R43, R76.5_

  - [ ] 15.11 [M14-W06] (Owner) Decision: complex case structure and multiple culpable persons (OD-28)
    - Kiro prepares design alternatives for murder and disappearance openings and multiple responsible persons; Owner approves the evaluation policy before it is used in any released case. The policy is not invented during implementation.
    - _Requirements: R31.8, R76.6, R76.9; OD-28_

  - [ ] 15.12 [M14-W06] Implement approved case-structure and evaluation support
    - Murder and disappearance openings, approved handling of multiple culpable persons, controlled alternatives and permitted long-term outcomes, as approved at 15.11; submission types already carry a suspect list.
    - _Requirements: R31.8, R76.6_

  - [ ] 15.13 [M14-W07] Build integrated scenario fixtures and extend regression and validation
    - Separate fixtures for each approved mechanism and later compatible mysteries; extend regression and authoring validation so new capabilities do not break earlier supported cases.
    - _Requirements: R76.7, R76.8, R79.1, R79.2_

  - [ ] 15.14 [M14-GATE] Verify expanded investigation capability baseline — M14 is achieved when this task passes
    - Each delivered work package passes its own acceptance tests; prosecutor-approval flows and negative access tests are verified separately for telephone and financial records before either is claimed supported; each M14 capability is verified without requiring every Case to use it. Multiple perpetrators are claimed only after the Owner-approved policy (15.11) is implemented and verified; if further deferred, the remaining scope is recorded and the status deferred is set with a decision reference.
    - Required checks: properties 27, 28 (per category), 45, 46 green; M09 regression.
    - Pulled-forward M14 tasks (listed in `pulledForward`) are re-verified here as regression. They were already verified by their own tasks before M09-GATE and M12-GATE, which do not depend on this gate.
    - **Owner approval:** multiple-perpetrator policy before it is claimed.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M14-GATE); R26, R28 to R31, R39, R76_

- [ ] 16. M15 — Extended living world and repeatable content production
  - Goal: bounded capability proofs for scalable production. Child spec: `sf-expansion`. Depends on the M13 gate and, by default, on M14-GATE (15.14). When M15 scope is defined, the M14 dependency may be narrowed to the specific verified M14 capabilities its deliverables require, subject to Owner approval. The Task Prerequisites and graph keep the default dependency on 15.14 until then.

  - [ ] 16.1 [M15-W01] Deliver a bounded area and interior growth release
    - Another bounded compatible expansion or enrichment through the package pipeline with common building template reuse and a multi-case spatial roadmap without isolated empty districts.
    - _Requirements: R19.4, R77.1_

  - [ ] 16.2 [M15-W02] Extend appearance and environment catalogues
    - New bodies, hair, garments, furniture, vehicles and seasonal vegetation states through the catalogue and asset pipeline; verify existing characters, belongings and locations are unchanged; provenance and licences recorded.
    - _Requirements: R55.1, R65.4, R68.5, R77.2_

  - [ ] 16.3 [M15-W02] Write property test for stable generated state after catalogue extension (integration re-run)
    - **Property 22: Generated state is stable and reproducible**
    - Re-run of 4.10 after the catalogue extension of 16.2: existing realised characters, belongings, outfits and locations are unchanged when bodies, hair, garments, furniture, vehicles and vegetation states are added.
    - **Validates: Requirements R65.4, R68.5**

  - [ ] 16.4 [M15-W03] Implement constrained historical life transitions
    - Ageing, residential and employment changes, visitors, travel to and from town and appropriate generated deaths that preserve identity, acquired records and authored future requirements; initial categories per OD-31.
    - _Requirements: R11.3, R50.6, R77.3; OD-31_

  - [ ] 16.5 [M15-W04] Add broader transport and activity where the case roadmap needs it
    - Public transport stops, routes and schedules, additional traffic, expanded activity scheduling and logical off-map presence, with no metropolitan simulation.
    - _Requirements: R59.1, R73.5, R77.4_

  - [ ] 16.6 [M15-W05] (Owner) Decision: creator-tool scope and language (OD-24)
    - Kiro proposes tool scope (English tools, no player-facing tools before an approved M16); Owner approves.
    - _Requirements: R78.3; OD-24_

  - [ ] 16.7 [M15-W05] Improve internal creator tools
    - Define chronology, authored facts, individual knowledge, generation constraints and reservations; generate and selectively regenerate candidates; review and fix; validate references, dependencies and historical conflicts; publish separate versioned packages.
    - Inherited from task 2.8 (Owner decision 2026-12-27): the preliminary authoring utility `PackageCanonicaliser` (in `StadensFall.Content`) and its command-line wrapper `tools/StadensFall.ContentTool` (`pack`, `check`). This task completes and verifies the full authoring functionality on top of it (or replaces it with Owner approval) and re-verifies that `check` is read-only and that canonicalisation is idempotent and preserves meaning.
    - M01 post-gate review (2026-12-30): canonicalisation must never replace malformed UTF-8. Found and corrected at the review (`PackageCanonicaliser.CanonicaliseText` decoded a CRLF text resource with replacement characters and re-encoded it; it now decodes strictly and leaves malformed bytes unchanged, so the loader reports `SFC-FILE-001`; regression test `A_text_resource_with_malformed_utf8_is_never_repaired_with_replacement_characters_and_the_loader_reports_it`). When this task completes the tool, re-verify that no authoring or repair path (selective regeneration, import, merge) decodes with replacement, and consider reporting `SFC-FILE-001` from `pack` itself instead of leaving it to the loader.
    - _Requirements: R21.3, R23.4, R53.1, R77.5_

  - [ ] 16.8 [M15-W06] Streamline the repeatable release and compatibility workflow
    - Asset and content import, authoring, validation, build and release testing and version retention; test representative combinations of previous outcomes, installed releases and ongoing saves.
    - _Requirements: R22.3, R77.6, R79.2_

  - [ ] 16.9 [M15-W06] (Owner) Review the representative new Mystery or extension
    - Owner reviews that the new content was produced mostly from established data and reusable capabilities.
    - _Requirements: R77.6_

  - [ ] 16.10 [M15-GATE] Verify scalable content production — M15 is achieved when this task passes
    - Produce and validate a representative new Mystery or substantial extension mostly from established data, catalogue and reusable capabilities, not hardcoded mechanics per object or person. Demonstrate controlled life transitions, historical consistency, expandable assets, reusable authoring workflows and a coherent experience at greater scale.
    - Required checks: the re-run of property 22 (16.3); M13 regression (including old-save and newer-generator fixtures); the M14 capabilities the deliverable uses are verified.
    - Record evidence and limitations. Not authorisation to commit or publish.
    - _Requirements: Appendix A (M15-GATE); R55, R65, R68, R77_

## M16 — Optional future product extensions (status: NOT APPROVED, not executable)

M16 is **Optional_Scope**. It is not part of the plan's executable task list, is not required to complete the single-player game, and receives no checkbox, no task number and no place in the Task Dependency Graph. It becomes plannable only after a separate explicit Owner approval of a specific extension, which then needs its own design, specification and acceptance criteria (R78.2). Networking, replication and public scenario tooling are not implemented in M00 to M15 (R78.3). Tracker status: **not approved** (R5.2, R5.7).

- M16-W01 — Public scenario creation (not approved). Would resolve content trust, namespaces, compatibility, chronology, distribution and conflict policy first, and imported content could never bypass chronological progression (R78.4).
- M16-W02 — Network or cooperative prototype (not approved). Would first need a product decision on experience, interview time, shared records, authority, AI processing and saves.
- M16-W03 — Additional platform or presentation capability evaluation (not approved).
- **[M16-GATE]** Separate approval and acceptance — **status: not approved; not executable; not required for completion of the intended single-player game.** It carries no acceptance procedure until the Owner approves an extension with its own design and criteria.

_Requirements: R3.3, R4.6, R5.7, R78; Appendix A (M16-GATE)_

## Notes

- **Order and parallelism.** M02 and M03 run in parallel after the M01 gate. M04 concept and blockout (5.1, 5.2), M07 Owner outlines (8.1, 8.3), the M10 speech spike (11.1), the M11 driving spike (12.1) and the M13 Case 2 outline (14.1) are preliminary work that may start early. Their integration and gates stay in the roadmap §3 order. M05 needs the M01 and M03 gates and does not depend on M02. M06 needs the M02 to M05 gates. M10 and M11 run after M06 in parallel with M07 to M09. M14 packages are independent and run alongside M12 and M13 unless pulled forward.
- **Pull-forward integration point (C-02, R3.9).** This is an explicit required step of task 8.7: the selected M14 closure (tasks, Decision tasks and verification tasks) is listed in `pulledForward`, re-waved after the M07 gate (8.10) and before 10.3, and added to the prerequisites of 10.3, 10.9 and 13.13. M14-GATE (15.14) is never a prerequisite of M09-GATE or M12-GATE. The static graph below shows the default (unselected) position.
- **M15 predecessor rule.** M14-GATE (15.14) is the default predecessor of M15. When M15 scope is defined, it may be narrowed to the specific verified M14 capabilities that its deliverables require, subject to Owner approval. This rule is recorded only; the Task Prerequisites and graph keep the default dependency on 15.14.
- **Release profile (OD-17).** If the Owner defers M10 or M11, the work stays as Deferred_Scope with its gate, and only the 13.3 and 13.13 dependency on that capability is removed (R4.3, R74.11).
- **Decision tasks placed before dependents.** OD-01/OD-06 (1.2), OD-03 (1.4), OD-04/OD-05 direction (1.6), OD-05/OD-15/OD-21a (2.1), OD-09 (2.27), OD-32 (3.5), OD-30 (3.17, 11.2, 13.7), C-19 policy (4.8), OD-18/OD-31 (4.15), OD-26/OD-06 (5.3, 5.5), OD-14/OD-14a (6.3), OD-37 (6.5), OD-22 (6.10), OD-12 (7.3), OD-11/OD-27 (7.6), OD-13 (7.7), OD-10 (7.9), OD-16 (8.1), OD-36 (8.6), OD-17/OD-34 (8.7), OD-21b speech (11.2), OD-20 (12.6), OD-25 (14.1), OD-35 (15.5), OD-28 (15.11), OD-24 (16.6). OD-19 initial (4.1) and final (13.1), OD-14 sleep and fatigue (6.15), OD-34 final (13.2) and M12 deployment and distribution (13.6) are also placed before their dependents. OD-29 and OD-23 are recorded at 13.4.
- **Optional tasks.** No task is marked optional with `*`; all example tests and every property test are required. If the Owner later marks a non-critical unit test optional, only that sub-task may carry `*`.
- **Gate evidence.** Each gate records evidence, limitations and decision references in the Milestone_Tracker and updates the tracker row status. No gate is passed by stubs, placeholders or mocks alone (R3.7).
- **Property coverage.** Properties 1 to 49 are placed at: 1 (2.5), 2 (2.6), 3 (2.10, 4.14), 4 (2.11), 5 (2.12), 6 (2.13, 2.19, 9.6), 7 (2.14), 8 (2.19, 4.3, 4.20), 9 (2.25), 10 (2.24, 6.22), 11 (2.29), 12 (2.33, 4.7), 13 (6.17, 6.23), 14 (6.7), 15 (2.22, 3.16, 6.19, 7.11), 16 (6.2), 17 (3.15, 7.12), 18 (3.11), 19 (3.7), 20 (4.5, 7.15), 21 (4.23), 22 (4.10, 16.3), 23 (4.18), 24 (4.19), 25 (4.12), 26 (4.13, 5.6), 27 (15.7), 28 (7.4, 15.3), 29 (2.15), 30 (11.4), 31 (6.14), 32 (6.11), 33 (6.24), 34 (2.16, 6.4, 6.6, 7.2, 8.4, 9.1, 9.2, 9.3), 35 (12.3), 36 (2.17), 37 (2.7), 38 (2.30), 39 (6.8), 40 (6.18), 41 (3.8), 42 (3.14, 7.13), 43 (4.6, 6.21, 7.8), 44 (4.11, 6.12), 45 (2.26, 4.21), 46 (15.8), 47 (6.9), 48 (3.9, 7.14), 49 (3.12, 6.4, 7.10, 7.15). Where several tasks are listed, the first is the contract-level or original test and the later ones are integration re-runs.
- **Roadmap §22 coverage.** Early risks: local AI grounding and rendering competition (3.4, 3.17, 5.8, 7.10, 11.7); generated citizens stable across updates (4.9, 4.10, 14.4); later mystery conflicting with prior failures (4.17, 14.2); invalid save or missing revision (4.22, 4.1, 13.1, 13.5); graphics cost (5.9, 8.6); unsupported police mechanics (8.7); tutorial feel (8.5, 10.6, 13.9); speech and driving difficulty (11.1, 12.1, 13.3); unmanageable chronological content (14.4, 16.8). Decisions by gate: initial platform at 1.4; submission prototype 2.27; dialogue model and criteria 3.3, 3.17; save and integration semantics 4.4, 4.17; visual direction and budgets 5.9; time, sleep, scheduler 6.3, 6.15, 6.5; permission and assignment implementation 7.3, 7.7; first mystery profile 8.7; speech 11.2; travel 12.6; deployment, hardware and distribution 13.6; cross-case experience 14.6; broader mechanics 15.1, 15.11; M16 only if approved.
- **Specification only.** Completing this plan authorises no implementation or commit. To start work, open this file and use "Start task" on the first task.

## Task Prerequisites

This section is the machine-readable prerequisite data read by the traceability validator (task 1.10). `after` lists the explicit prerequisites of a task. Implicit prerequisites are added by the validator: every non-preliminary task follows the gate tasks of all predecessor milestones in the tracker, a Preliminary task follows only the predecessor gates not named in `preliminary`, and a gate task follows every task of its milestone and the gates of its predecessor milestones. Gate tasks therefore have no entry. `decides` and `uses` name decision IDs. `pulledForward` is empty until task 8.7 fills it, and its entries are then added to the `after` lists of 10.3, 10.9 and 13.13.

```json
{
  "gates": {"M00": "1.11", "M01": "2.34", "M02": "3.18", "M03": "4.24", "M04": "5.10", "M05": "6.25", "M06": "7.17", "M07": "8.10", "M08": "9.8", "M09": "10.9", "M10": "11.8", "M11": "12.9", "M12": "13.13", "M13": "14.8", "M14": "15.14", "M15": "16.10"},
  "pulledForward": [],
  "tasks": {
    "1.1": {"after": []},
    "1.2": {"after": ["1.1"], "decides": ["OD-01", "OD-06"]},
    "1.3": {"after": ["1.1"]},
    "1.4": {"after": ["1.3"], "decides": ["OD-03"]},
    "1.5": {"after": ["1.3"]},
    "1.6": {"after": ["1.3"], "decides": ["OD-04"]},
    "1.7": {"after": ["1.3"]},
    "1.8": {"after": ["1.4"]},
    "1.9": {"after": ["1.1"]},
    "1.10": {"after": ["1.1", "1.7"]},
    "2.1": {"after": [], "decides": ["OD-05", "OD-15", "OD-21a"]},
    "2.2": {"after": ["2.1"], "uses": ["OD-05", "OD-15"]},
    "2.3": {"after": ["2.2"]},
    "2.4": {"after": ["2.1", "2.2"], "uses": ["OD-15"]},
    "2.5": {"after": ["2.3"]},
    "2.6": {"after": ["2.3"]},
    "2.7": {"after": ["2.4"]},
    "2.8": {"after": ["2.1", "2.2"], "uses": ["OD-05"]},
    "2.9": {"after": ["2.3", "2.4", "2.8"]},
    "2.10": {"after": ["2.9"]},
    "2.11": {"after": ["2.8"]},
    "2.12": {"after": ["2.8"]},
    "2.13": {"after": ["2.9"]},
    "2.14": {"after": ["2.9"]},
    "2.15": {"after": ["2.8"]},
    "2.16": {"after": ["2.9"]},
    "2.17": {"after": ["2.8"]},
    "2.18": {"after": ["2.8"]},
    "2.19": {"after": ["2.13", "2.18"]},
    "2.20": {"after": ["2.3", "2.4"]},
    "2.21": {"after": ["2.4", "2.20"]},
    "2.22": {"after": ["2.21"]},
    "2.23": {"after": ["2.9", "2.18", "2.20"]},
    "2.24": {"after": ["2.20"]},
    "2.25": {"after": ["2.23"]},
    "2.26": {"after": ["2.23"]},
    "2.27": {"after": ["2.3"], "decides": ["OD-09"]},
    "2.28": {"after": ["2.20", "2.27"], "uses": ["OD-09"]},
    "2.29": {"after": ["2.28"]},
    "2.30": {"after": ["2.28"]},
    "2.31": {"after": ["2.9", "2.21", "2.23", "2.28"]},
    "2.32": {"after": ["2.31"]},
    "2.33": {"after": ["2.28", "2.31"]},
    "3.1": {"after": []},
    "3.2": {"after": []},
    "3.3": {"after": ["3.2"]},
    "3.4": {"after": ["3.1", "3.2"]},
    "3.5": {"after": ["3.1"], "decides": ["OD-32"]},
    "3.6": {"after": ["3.5"]},
    "3.7": {"after": ["3.6"]},
    "3.8": {"after": ["3.6"]},
    "3.9": {"after": ["3.6"]},
    "3.10": {"after": ["3.6"]},
    "3.11": {"after": ["3.10"]},
    "3.12": {"after": ["3.6"]},
    "3.13": {"after": ["2.21", "3.10"]},
    "3.14": {"after": ["3.13"]},
    "3.15": {"after": ["3.13"]},
    "3.16": {"after": ["2.22", "3.13"]},
    "3.17": {"after": ["3.3", "3.4", "3.12", "3.13"], "decides": ["OD-07", "OD-30"]},
    "4.1": {"after": [], "decides": ["OD-19"]},
    "4.2": {"after": ["4.1"], "uses": ["OD-19", "OD-04"]},
    "4.3": {"after": ["2.19", "4.2"]},
    "4.4": {"after": ["4.2"]},
    "4.5": {"after": ["4.4"]},
    "4.6": {"after": ["4.4"]},
    "4.7": {"after": ["4.4"]},
    "4.8": {"after": ["4.1"], "decides": ["C-19"]},
    "4.9": {"after": ["4.2", "4.8"], "uses": ["C-19"]},
    "4.10": {"after": ["4.9"]},
    "4.11": {"after": ["4.9"]},
    "4.12": {"after": ["4.9"]},
    "4.13": {"after": ["4.9"]},
    "4.14": {"after": ["4.9"]},
    "4.15": {"after": [], "decides": ["OD-18", "OD-31"]},
    "4.16": {"after": ["4.9", "4.15"]},
    "4.17": {"after": ["4.4", "4.9", "4.15", "4.16"], "uses": ["OD-18", "OD-31", "C-19"]},
    "4.18": {"after": ["4.17"]},
    "4.19": {"after": ["4.17"]},
    "4.20": {"after": ["4.3", "4.17"]},
    "4.21": {"after": ["4.4", "4.17"]},
    "4.22": {"after": ["4.4", "4.17"]},
    "4.23": {"after": ["4.22"]},
    "5.1": {"after": ["1.11"], "preliminary": ["M01", "M02"]},
    "5.2": {"after": ["5.1"], "preliminary": ["M01", "M02"]},
    "5.3": {"after": ["5.2"]},
    "5.4": {"after": ["5.3"]},
    "5.5": {"after": ["5.3"]},
    "5.6": {"after": ["5.5"]},
    "5.7": {"after": ["5.4"]},
    "5.8": {"after": ["5.4", "5.5", "5.7"]},
    "5.9": {"after": ["5.8"]},
    "6.1": {"after": []},
    "6.2": {"after": ["6.1"]},
    "6.3": {"after": ["2.21", "6.1"], "decides": ["OD-14", "OD-14a"]},
    "6.4": {"after": ["6.1"]},
    "6.5": {"after": ["6.4"], "decides": ["OD-37"]},
    "6.6": {"after": ["2.9", "6.4", "6.5"], "uses": ["OD-37"]},
    "6.7": {"after": ["4.4", "6.4"]},
    "6.8": {"after": ["6.4"]},
    "6.9": {"after": ["6.4", "6.5"], "uses": ["OD-37"]},
    "6.10": {"after": ["4.9", "6.4"], "decides": ["OD-22"]},
    "6.11": {"after": ["6.10"]},
    "6.12": {"after": ["4.11", "6.10"]},
    "6.13": {"after": ["6.10"]},
    "6.14": {"after": ["6.13"]},
    "6.15": {"after": ["6.3", "6.4"], "decides": ["OD-14-sleep"]},
    "6.16": {"after": ["4.4", "6.3", "6.4", "6.15"], "uses": ["OD-14", "OD-14-sleep"]},
    "6.17": {"after": ["6.16"]},
    "6.18": {"after": ["2.21", "6.16"]},
    "6.19": {"after": ["2.22", "6.16"]},
    "6.20": {"after": ["4.4", "6.4", "6.16"]},
    "6.21": {"after": ["4.6", "6.20"]},
    "6.22": {"after": ["2.24", "6.20"]},
    "6.23": {"after": ["6.17", "6.20"]},
    "6.24": {"after": ["6.20"]},
    "7.1": {"after": []},
    "7.2": {"after": ["7.1"]},
    "7.3": {"after": ["7.1", "7.2"], "decides": ["OD-12"]},
    "7.4": {"after": ["7.3"], "uses": ["OD-12"]},
    "7.5": {"after": ["7.1", "7.2"], "uses": ["OD-32"]},
    "7.6": {"after": ["7.3"], "decides": ["OD-11", "OD-27"]},
    "7.7": {"after": ["7.3", "7.6"], "decides": ["OD-13"]},
    "7.8": {"after": ["4.6", "7.7"]},
    "7.9": {"after": ["7.6", "7.7"], "decides": ["OD-10"]},
    "7.10": {"after": ["7.5", "7.9"]},
    "7.11": {"after": ["2.22", "7.10"]},
    "7.12": {"after": ["3.15", "7.10"]},
    "7.13": {"after": ["3.14", "7.10"]},
    "7.14": {"after": ["3.9", "4.9", "7.10"]},
    "7.15": {"after": ["4.5", "7.10"]},
    "7.16": {"after": ["7.8", "7.10", "7.11", "7.12", "7.13", "7.14", "7.15"]},
    "8.1": {"after": ["1.11"], "preliminary": ["M04", "M06"], "decides": ["OD-16"]},
    "8.2": {"after": ["8.1"], "uses": ["OD-16"]},
    "8.3": {"after": ["8.1"], "preliminary": ["M04", "M06"]},
    "8.4": {"after": ["8.2", "8.3"], "uses": ["OD-16"]},
    "8.5": {"after": ["8.1"]},
    "8.6": {"after": ["8.1"], "decides": ["OD-36"]},
    "8.7": {"after": ["8.4", "8.5", "8.6"], "decides": ["OD-17", "OD-34"]},
    "8.8": {"after": ["8.6", "8.7"]},
    "8.9": {"after": ["8.7", "8.8"]},
    "9.1": {"after": ["2.13"], "uses": ["OD-36"]},
    "9.2": {"after": ["9.1"]},
    "9.3": {"after": ["9.1"]},
    "9.4": {"after": ["9.3"]},
    "9.5": {"after": ["9.2", "9.4"]},
    "9.6": {"after": ["9.5"]},
    "9.7": {"after": ["9.6"]},
    "10.1": {"after": []},
    "10.2": {"after": ["10.1"]},
    "10.3": {"after": ["10.1"]},
    "10.4": {"after": ["10.3"]},
    "10.5": {"after": ["10.3"]},
    "10.6": {"after": ["10.4", "10.5"]},
    "10.7": {"after": ["10.6"]},
    "10.8": {"after": ["10.7"]},
    "11.1": {"after": ["1.11"], "preliminary": ["M02", "M06"]},
    "11.2": {"after": ["11.1"], "decides": ["OD-21b"]},
    "11.3": {"after": ["11.2"], "uses": ["OD-21b"]},
    "11.4": {"after": ["11.3"]},
    "11.5": {"after": ["11.2"], "uses": ["OD-21b"]},
    "11.6": {"after": ["11.3", "11.5"]},
    "11.7": {"after": ["11.6"]},
    "12.1": {"after": ["1.11"], "preliminary": ["M04", "M05", "M06"]},
    "12.2": {"after": []},
    "12.3": {"after": ["12.2"]},
    "12.4": {"after": []},
    "12.5": {"after": ["12.1", "12.4"]},
    "12.6": {"after": ["12.2", "12.4"], "decides": ["OD-20"]},
    "12.7": {"after": ["12.2", "12.4"]},
    "12.8": {"after": ["12.5", "12.6", "12.7"]},
    "13.1": {"after": [], "decides": ["OD-19-final"]},
    "13.2": {"after": [], "decides": ["OD-34-final"]},
    "13.3": {"after": ["13.1", "13.2"], "uses": ["OD-34-final"]},
    "13.4": {"after": [], "decides": ["OD-23", "OD-29"]},
    "13.5": {"after": ["13.1", "13.3"], "uses": ["OD-19-final"]},
    "13.6": {"after": ["13.3"], "decides": ["M12-distribution"]},
    "13.7": {"after": ["13.6"], "uses": ["M12-distribution"]},
    "13.8": {"after": ["13.7"]},
    "13.9": {"after": ["13.5", "13.7"]},
    "13.10": {"after": ["13.7"]},
    "13.11": {"after": ["13.1", "13.5", "13.7", "13.8", "13.10"], "uses": ["OD-19-final"]},
    "13.12": {"after": ["13.4", "13.9", "13.10", "13.11"]},
    "14.1": {"after": ["1.11", "8.1"], "preliminary": ["M12"], "decides": ["OD-25"]},
    "14.2": {"after": ["14.1"], "uses": ["OD-25"]},
    "14.3": {"after": ["14.1"]},
    "14.4": {"after": ["14.2", "14.3"]},
    "14.5": {"after": ["14.2"]},
    "14.6": {"after": ["14.4", "14.5"]},
    "14.7": {"after": ["14.6"]},
    "15.1": {"after": [], "decides": ["OD-12-full"]},
    "15.2": {"after": ["15.1"], "uses": ["OD-12-full"]},
    "15.3": {"after": ["7.4", "15.2"]},
    "15.4": {"after": []},
    "15.5": {"after": [], "decides": ["OD-35"]},
    "15.6": {"after": ["15.5"], "uses": ["OD-35"]},
    "15.7": {"after": ["15.6"]},
    "15.8": {"after": ["15.6"]},
    "15.9": {"after": ["7.7"]},
    "15.10": {"after": ["3.4"]},
    "15.11": {"after": [], "decides": ["OD-28"]},
    "15.12": {"after": ["15.11"], "uses": ["OD-28"]},
    "15.13": {"after": ["15.1", "15.2", "15.3", "15.4", "15.6", "15.7", "15.8", "15.9", "15.10", "15.12"]},
    "16.1": {"after": []},
    "16.2": {"after": []},
    "16.3": {"after": ["4.10", "16.2"]},
    "16.4": {"after": []},
    "16.5": {"after": []},
    "16.6": {"after": [], "decides": ["OD-24"]},
    "16.7": {"after": ["16.6"], "uses": ["OD-24"]},
    "16.8": {"after": ["16.7"]},
    "16.9": {"after": ["16.8"]}
  }
}
```

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2", "1.3", "1.9"] },
    { "id": 2, "tasks": ["1.4", "1.5", "1.6", "1.7"] },
    { "id": 3, "tasks": ["1.8", "1.10"] },
    { "id": 4, "tasks": ["1.11"] },
    { "id": 5, "tasks": ["2.1", "5.1", "8.1", "11.1", "12.1"] },
    { "id": 6, "tasks": ["2.2", "5.2", "8.3"] },
    { "id": 7, "tasks": ["2.3", "2.4", "2.8"] },
    { "id": 8, "tasks": ["2.5", "2.6", "2.7", "2.9", "2.11", "2.12", "2.15", "2.17", "2.18", "2.20", "2.27"] },
    { "id": 9, "tasks": ["2.10", "2.13", "2.14", "2.16", "2.21", "2.23", "2.24", "2.28"] },
    { "id": 10, "tasks": ["2.19", "2.22", "2.25", "2.26", "2.29", "2.30", "2.31"] },
    { "id": 11, "tasks": ["2.32", "2.33"] },
    { "id": 12, "tasks": ["2.34"] },
    { "id": 13, "tasks": ["3.1", "3.2", "4.1", "4.15"] },
    { "id": 14, "tasks": ["3.3", "3.4", "3.5", "4.2", "4.8"] },
    { "id": 15, "tasks": ["3.6", "4.3", "4.4", "4.9"] },
    { "id": 16, "tasks": ["3.7", "3.8", "3.9", "3.10", "3.12", "4.5", "4.6", "4.7", "4.10", "4.11", "4.12", "4.13", "4.14", "4.16"] },
    { "id": 17, "tasks": ["3.11", "3.13", "4.17"] },
    { "id": 18, "tasks": ["3.14", "3.15", "3.16", "3.17", "4.18", "4.19", "4.20", "4.21", "4.22"] },
    { "id": 19, "tasks": ["3.18", "4.23"] },
    { "id": 20, "tasks": ["4.24", "5.3"] },
    { "id": 21, "tasks": ["5.4", "5.5", "6.1", "14.1"] },
    { "id": 22, "tasks": ["5.6", "5.7", "6.2", "6.3", "6.4"] },
    { "id": 23, "tasks": ["5.8", "6.5", "6.7", "6.8", "6.10", "6.15"] },
    { "id": 24, "tasks": ["5.9", "6.6", "6.9", "6.11", "6.12", "6.13", "6.16"] },
    { "id": 25, "tasks": ["5.10", "6.14", "6.17", "6.18", "6.19", "6.20"] },
    { "id": 26, "tasks": ["6.21", "6.22", "6.23", "6.24"] },
    { "id": 27, "tasks": ["6.25"] },
    { "id": 28, "tasks": ["7.1"] },
    { "id": 29, "tasks": ["7.2"] },
    { "id": 30, "tasks": ["7.3", "7.5"] },
    { "id": 31, "tasks": ["7.4", "7.6"] },
    { "id": 32, "tasks": ["7.7"] },
    { "id": 33, "tasks": ["7.8", "7.9"] },
    { "id": 34, "tasks": ["7.10"] },
    { "id": 35, "tasks": ["7.11", "7.12", "7.13", "7.14", "7.15"] },
    { "id": 36, "tasks": ["7.16"] },
    { "id": 37, "tasks": ["7.17"] },
    { "id": 38, "tasks": ["8.2", "8.5", "8.6", "11.2", "12.2", "12.4"] },
    { "id": 39, "tasks": ["8.4", "11.3", "11.5", "12.3", "12.5", "12.6", "12.7"] },
    { "id": 40, "tasks": ["8.7", "11.4", "11.6", "12.8"] },
    { "id": 41, "tasks": ["8.8", "11.7", "12.9"] },
    { "id": 42, "tasks": ["8.9", "11.8"] },
    { "id": 43, "tasks": ["8.10"] },
    { "id": 44, "tasks": ["9.1"] },
    { "id": 45, "tasks": ["9.2", "9.3"] },
    { "id": 46, "tasks": ["9.4"] },
    { "id": 47, "tasks": ["9.5"] },
    { "id": 48, "tasks": ["9.6"] },
    { "id": 49, "tasks": ["9.7"] },
    { "id": 50, "tasks": ["9.8"] },
    { "id": 51, "tasks": ["10.1"] },
    { "id": 52, "tasks": ["10.2", "10.3"] },
    { "id": 53, "tasks": ["10.4", "10.5"] },
    { "id": 54, "tasks": ["10.6"] },
    { "id": 55, "tasks": ["10.7"] },
    { "id": 56, "tasks": ["10.8"] },
    { "id": 57, "tasks": ["10.9"] },
    { "id": 58, "tasks": ["13.1", "13.2", "13.4", "15.1", "15.4", "15.5", "15.9", "15.10", "15.11"] },
    { "id": 59, "tasks": ["13.3", "15.2", "15.6", "15.12"] },
    { "id": 60, "tasks": ["13.5", "13.6", "15.3", "15.7", "15.8"] },
    { "id": 61, "tasks": ["13.7", "15.13"] },
    { "id": 62, "tasks": ["13.8", "13.9", "13.10", "15.14"] },
    { "id": 63, "tasks": ["13.11"] },
    { "id": 64, "tasks": ["13.12"] },
    { "id": 65, "tasks": ["13.13"] },
    { "id": 66, "tasks": ["14.2", "14.3"] },
    { "id": 67, "tasks": ["14.4", "14.5"] },
    { "id": 68, "tasks": ["14.6"] },
    { "id": 69, "tasks": ["14.7"] },
    { "id": 70, "tasks": ["14.8"] },
    { "id": 71, "tasks": ["16.1", "16.2", "16.4", "16.5", "16.6"] },
    { "id": 72, "tasks": ["16.3", "16.7"] },
    { "id": 73, "tasks": ["16.8"] },
    { "id": 74, "tasks": ["16.9"] },
    { "id": 75, "tasks": ["16.10"] }
  ]
}
```
