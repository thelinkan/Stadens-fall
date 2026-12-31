# M01-GATE: verification of the data-driven investigation core

Task 2.34 [M01-GATE]. Requirements: Appendix A (M01-GATE); R9 to R11, R16 to R21, R23 to R25, R27, R28, R31, R32. Date of the run: 2026-12-30 (system date).

## Gate status: PASSED on the local run (Owner decision: the local run is the gate basis)

Every clause of the gate text and every required check is met with real evidence (sections 2 and 3). The first run of the gate the same day was "not passed, pending one Owner decision", because the harness recorded a heard statement outside the `GameSession` command boundary (R16.2, R16.6). The Owner decided option (a) of that question (section 12, decision 1). The minimal command `RecordAuthoredStatement` was implemented, the harness was changed to use it, and every clause was checked again (section 2). Clause 10 no longer has a boundary reservation. The Owner also played the harbour case by hand (section 2d).

**Linux CI: pending, to be provided by the Owner after push.** This record does not claim CI verification. No CI result for `d5749ae`, for the working tree or for `ac8c472` is recorded in the repository. The Owner decided that the local run is the basis of the gate and that CI follows after the push (decision 12). If the Linux run fails, the failure is a regression against this gate and is handled as one.

The verified work was committed as `ac8c472` on the Owner's authorisation. Nothing was pushed or tagged.

## 1. Verified state and environment

| Item | Value |
| --- | --- |
| Base revision | `d5749ae` (`HEAD`, equal to `origin/main`). The working tree held the 2.31 to 2.34 work. The gate verified that working tree, not a commit; the same work was then committed as `ac8c472` on the Owner's authorisation (not pushed, not tagged). |
| Date | 2026-12-30 (system date) |
| OS and SDK | Windows 11, .NET SDK pinned by `global.json`, Release configuration, warnings are errors |
| Command | `./tools/verify.ps1` and `dotnet run --project tools/StadensFall.Traceability` (results in section 11) |
| CI | **Pending, to be provided by the Owner after push.** See section 5. |

## 2. Acceptance criteria and results

Gate test file: `tests/StadensFall.SyntheticCase.Tests/M01GateTests.cs` (9 test cases, run through the real pipeline and the `GameSession` boundary; nothing mocked). It does not repeat the detailed tests of 2.31 to 2.33, which are cited. The statement command added at this task has its own tests (`AuthoredStatementCommandTests`, `HarnessBoundaryTests`, section 2e).

### 2a. Gate text (task 2.34, first two bullets)

| # | Clause (quoted from the task) | Result | Evidence |
| --- | --- | --- | --- |
| 1 | "Run a complete synthetic investigation through the non-3D harness" | **MET** | `M01GateTests.Gate_the_full_script_runs_through_the_harness_with_the_expected_outcomes_and_a_player_output_that_does_not_solve_the_mystery` (both definitions, `SyntheticScripts.FullInvestigation`): outcome sequence supplementation, rejection, supplementation, supplementation, success. Also `dotnet run --project tests/StadensFall.SyntheticCase -- hamn full` (and `skog`). The interview step goes through the session command `RecordAuthoredStatement`. |
| 2 | "with two independent authored content definitions" | **MET** | `M01GateTests.Gate_has_exactly_two_independent_content_definitions_each_with_town_and_case_packages` (two complete sets `synthetic-hamn` and `synthetic-skog`, each town, case and campaign package, validated, locked and reopened by the real pipeline, no shared package, definition or suspect). Also `SyntheticContentTests.The_two_definitions_are_independent_content_sets`. Interpretation (a definition is a complete town-plus-case set): Owner decision 3, approved. |
| 3 | "the read-versus-acquire distinction" | **MET** | `M01GateTests.Gate_a_complete_investigation_reads_then_acquires_...` (reading every source leaves records and Journal empty, only `Acquire` adds one). Also Property 10 and `TextHarnessTests.Reading_preserves_nothing_...`. Confirmed by the Owner playtest. |
| 4 | "a rejected or supplementary submission and a successful submission with appropriate support" | **MET** | Same gate test: `NoCaseEstablished`, `SupportIncomplete`, `CaseSupported` in order on both definitions; plus the full-script sequence (clause 1). Detailed outcomes: `SubmissionVerificationTests` (2.32), Properties 11 and 38. Confirmed by the Owner playtest. |
| 5 | "Use the archive fixture to verify protected search and retrieval" | **MET at the Core boundary** | `M01GateTests.Gate_the_archive_fixture_is_filtered_before_retrieval_...`: search lists only the admitted file, restricted, later and unknown entries give one identical refusal and no text; Properties 9 and 45. Search and open read `PoliceArchive` directly until 7.6 (Owner decision 2, approved). Confirmed by the Owner playtest. |
| 6 | "provenance and explicit acquisition" | **MET** | Same test: opening acquires nothing, `archive-acquire` (session command `AcquireArchiveRecord`) adds exactly one record that names its archive entry and holds the text, restricted and later entries are refused and add none. Properties 8 (archive retest) and 10. |
| 7 | "without inserting the historical file into playable chronology" | **MET** | Same test: no archive id is a definition of the locked content, a locked package or a campaign entry; the locked content has exactly one mystery and one campaign entry; the lock has exactly three packages; `AuthoredHistoricalFile` has no Start, Deadline, Mystery, Sequence or Solution member; the real validator reports no `SFC-HIST-*` diagnostic. Property 7. |

### 2b. "Verify:" bullet

| # | Clause | Result | Evidence |
| --- | --- | --- | --- |
| 8 | "success without reconstructing the crime" | **MET** | Gate test: success with two records, no note, no statement, no interview. `SubmissionVerificationTests.A_successful_submission_needs_no_reconstruction_notes_or_further_collection` (`Submission` has only `SupportingRecords` and `SuspectIds`). Property 11. Confirmed by the Owner playtest (sufficient evidence gives success). |
| 9 | "solution locked before success and not shown automatically after it" | **MET** | Gate test: `ViewSolution()` is null at the start, after rejection and after supplementation; the successful result, its events, feedback, the Journal and the harness output do not contain the solution text; it is returned only on the explicit request. Full-script test: two refusals, one reveal, after the success. Property 12 (2.33, 300 iterations plus teeth). Restore clauses use stand-in (d). Confirmed by the Owner playtest. |
| 10 | "a misleading informant keeps a statement while objective facts are unchanged" | **MET, no reservation** | `M01GateTests.Gate_a_misleading_informant_keeps_a_statement_...` (both definitions: the belief or authored-lie statement is retained exactly as authored, presenting it changes neither the lock, the protected truth, the sources nor the evaluation). The statement is now recorded by the session command `RecordAuthoredStatement` (section 2e) from the authored narrative entry, inside the serialised session path, and the harness holds no member that can change the statement log (`HarnessBoundaryTests`). Also `RecordAndSolutionVerificationTests` (2.32), Properties 1 and 2. |
| 11 | "player-facing output does not solve the mystery" | **MET** | Gate full-script test (no identifier, relevance marker or hidden rule in the transcript), `RecordAndSolutionVerificationTests.Player_facing_queries_and_outputs_never_expose_...` (2.32), Property 12 projection property (2.33), `PlayerProjectionSafetyTests`, and `AuthoredStatementCommandTests.The_result_and_the_events_expose_no_relevance_truth_mode_or_authored_entry` for the new command. |

### 2c. Required checks and gate requirement

| # | Check | Result | Evidence |
| --- | --- | --- | --- |
| 12 | Properties 1 to 7, 9 to 12, 29, 34 (initial), 36, 37, 38, 45 green | **MET** | Table in section 4, all inside the final `verify.ps1` run (section 11), 0 failed. Property 34 is the limited initial scope (lie and narrative consistency only), see section 6. |
| 13 | Contract-level runs of Property 8 (2.19) and Property 15 (2.22) green | **MET** | `ContentLockIsolationPropertyTests`, `ContentLockArchiveIsolationPropertyTests` (Property 8), `TechnicalWaitingPropertyTests` (Property 15, four tests). Green in the final run. |
| 14 | Architecture test green | **MET** | `ArchitectureTests` (Core), `DialogueArchitectureTests`, `PersistenceArchitectureTests`, `TimeArchitectureTests`, `ContentArchitectureTests` (now also forbidding `StadensFall.SyntheticCase` in production), and the new `HarnessBoundaryTests`, all green. See section 7. |
| 15 | M00 regression | **MET locally, Linux CI pending** | All M00 suites (Core 6 architecture and smoke tests, Application, Dialogue, Persistence contract tests for both stores, Traceability tests) are in the final run, 0 failed. No M00 test was changed. See section 5. |
| 16 | Gate requirement (Owner decision 2026-12-29): the exact-time canonicalisation of 2.14 is implemented and its Property 4 retest is green | **MET** | `ExactTimeCanonicaliser` (`src/StadensFall.Content/Schema`), `ExactTimeCanonicalisationTests`, Property 4 retest in `ContentRoundTripPropertyTests` (two properties, 300 and 400 iterations, independent oracle), `A_loader_cannot_be_constructed_without_civil_time_rules`. Owner-approved 2026-12-30 (tracker, task 2.14). All green in the final run. |
| 17 | "Not required: natural-language quality, durable saves, graphics" | Not tested, by design | `ScriptedDialogueProvider` is documented as not demonstrating language quality (R36.5). No save, no 3D. |
| 18 | R3.7: no gate passed by stubs, placeholders or mocks alone | **MET** | The gate runs the real validator, lock factory, resolver, scenario-rule reader, `CaseEvaluator`, `SolutionStore`, `PoliceArchive` and `GameSession`. The remaining stand-ins (section 3) are not the sole basis of any clause. |

### 2d. Owner playtest (2026-12-30)

The Owner manually played the harbour case and confirmed:

- reading and acquiring are separate operations;
- multiple notes and acquired records are retained;
- archive search and retrieval work;
- statements can be recorded and presented;
- duplicate photographs of one source give no independent support;
- the wrong suspect and the correct suspect with the same insufficient evidence get identical supplementation feedback;
- sufficient evidence gives success;
- adding contradictory evidence lowers a success to a supplementation request;
- the solution is shown only on request after success.

This is Owner evidence in addition to the automated evidence above. It does not replace any automated check. Two things the playtest found are recorded and not resolved: the Owner design question on rebutting contradictory evidence (section 8, item 14, task 7.9) and the missing player-facing case description (section 8, item 15).

### 2e. The statement command added at this task

- **Command.** `RecordAuthoredStatement(Id, Session, Person, Topic)` in `StadensFall.Application.Commands` (`StatementCommands.cs`). The name follows the existing pattern (`AcquireArchiveRecord`, `PresentStatement`).
- **Access to the authored narratives.** `GameSession` has a new optional constructor argument `AuthoredNarrativeAccess`, a read-only snapshot of `PniEntry` values (the Core type of the narrative entry) that the caller builds from the locked content. This follows `CaseEvaluationAccess` and `ArchiveAccess`. Application still does not reference the content project.
- **Handler.** An argument that is null is `InvalidRequest`. A session without narratives is `NotAvailable`. The handler requires exactly one entry for the person and topic, with the `Disclose` permission and no condition (a condition cannot be evaluated before the scenario tasks). Anything else, including a withholding entry, an unknown person, an unknown topic and a missing entry, is rejected with the same `NotAvailable` and no change, and the cause goes only to `ICommandDiagnostics`. The statement is built from the entry only: speaker, assertions, assertion mode, the entry identity as `PermittedBy`, the session time, and an unknown claimed time. It never reads reply text. It is appended to the `StatementLog` and `PlayerKnownStatements.Learn` is called in the same serialised session call (`ISessionMutator.RecordHeardStatement`; nothing is learned when the log refuses it). A statement already recorded from the same entry is returned and nothing is allocated or changed, so asking again records nothing new.
- **Event and output.** `DomainEvent.StatementRecorded(Statement, Speaker)` and `CommandOutput.StatementHeard(Statement, Speaker)`. Neither carries the assertion mode, the entry, the topic or any relevance or truth field.
- **Harness.** The `ask` verb asks the scripted provider for the reply text only, then sends the command. The harness keeps no statement object and does not write to the statement log or the known-statement set.
- **Fixed M01 mapping (reported).** The stated certainty of the statement is a fixed mapping from the assertion mode (observation high, report medium, authored lie certain, belief low). It moved unchanged from the harness. No approved content or contract defines it, so 3.10 decides it with the interview semantics. No cooperation, mood, time cost, transcript or omission statement exists. **Owner decision (2026-12-30): the mapping is accepted as a provisional M01 implementation only.** The final semantics are deferred to task 3.10, which must distinguish between the speaker's expressed certainty, the source of the information, objective truth and evidential reliability; none of them automatically determines the others.
- **Tests (17).** `AuthoredStatementCommandTests` (7 theories, each on `hamn` and `skog`): acceptance and the built statement, the Player can then present it, idempotence, rejection without a change and with one answer for a withholding entry, a person who does not exist, the Player as a person, an unknown topic and a person-topic pair without an entry, a missing argument and another session, a session without narratives, no leak of entry identity, topic, assertion mode or relevance, and every scripted question through the harness leaving one statement per disclosing entry and none for a withholding one. `HarnessBoundaryTests` (3): an instruction-level scan of the compiled `TextHarness` and its closures finds no member of `StatementLog`, `PlayerKnownStatements`, `InvestigationState`, `SolutionStore`, `ArchiveContentStore` or `ISessionMutator`, no `SyntheticWorld` getter that hands out the state objects, no field, parameter or return value of such a type, and a positive control proves that the scan sees a violation and sees the harness reaching `GameSession`. It uses reflection on compiled code, a technique the Owner approved until 6.22 (decision 8). The deliberate exception is the manual clock (`advance`), the stand-in for the World_Clock of 6.x: it is time, not investigation state.
- **Tests that relied on the stand-in.** `TextHarnessTests`, `RecordAndSolutionVerificationTests`, `M01GateTests` and `SolutionRevealPropertyTests` keep their assertions, because the behaviour is the same through the command. Their documentation comments that said "records the statement outside the command boundary" were updated.
- **Documentation updated.** The `PlayerKnownStatements` type documentation, the `ISessionMutator` documentation, the `TextHarness` documentation and the task 2.31 and 3.10 text.
- **Replaced at 3.10.** A bullet at task 3.10 says that this command exists and is to be replaced or absorbed there.

## 3. Compliance review of the remaining stand-ins

Criterion text quoted from the gate task and from R16 (acceptance criteria 2 and 6: consequential actions are commands that the Game_Core verifies; all authoritative mutations are committed through one serialised session path).

### 3a. (a) Statement recording: RESOLVED (Owner decision 1, option (a))

The harness no longer records a statement. The session command `RecordAuthoredStatement` does, through the one serialised path, and `HarnessBoundaryTests` proves that nothing in the harness names a member that can change the statement log, the known statements or the investigation state. R16.2 and R16.6 are not waived. Interviews proper stay at 3.10 and 7.5.

### 3b. (b) Archive search and open read the Core `PoliceArchive` directly (Owner decision 2: approved until 7.6)

- **Gate clause.** "Use the archive fixture to verify protected search and retrieval, provenance and explicit acquisition".
- **Assessment.** The Core boundary (`PoliceArchive.Search` and `Open`, filtered by lock, career timeline, time and permissions before retrieval) is the Owner-approved 2.23 deliverable. The application-level search and request workflow are out of 2.23 ("archive search fields and request workflow (OD-27, 7.6)"). Search and open are read-only. The only mutation, acquisition, is a session command (`AcquireArchiveRecord`).
- **Blocks?** No. **Approved deferral:** 7.6 (OD-11, OD-27).

### 3c. (c) Unavailable-source state change by test-only reflection (Owner decision 8: approved until 6.22)

- **Where.** `Rig.MakeInaccessible` (2.32), same technique as `ReadingVersusAcquiringPropertyTests` (2.24).
- **Gate clause.** None of the gate bullets requires a source to become unavailable. The check is a 2.32 requirement, and it proves a read-but-not-acquired source is not in the Journal and cannot be submitted.
- **Blocks?** No. Scheduler-driven deterioration and the Property 10 re-run are scheduled at 6.22.

### 3d. (d) Solution-store restore through `Capture`, `Restore` and `RestoreCaseStartBackup`

- **Gate clause.** "solution locked before success and not shown automatically after it". The gate text does not require a durable save or a real backup ("Not required: ... durable saves").
- **Assessment.** The locking and the success-only reveal are proved against the real `SolutionStore` and `CaseEvaluator` through the session. Restore, retry, failed and deadline-closed sequences use the stand-in because no case lifecycle (R33) and no backup exist.
- **Blocks?** No. **Approved deferral:** task 2.33 text itself says the restore-related clauses are tested "against a simulated case-start state" with the integration re-run at 4.7, and the failed and deadline-closed sequences are re-run at 6.17; persistence wiring at 4.2, 4.4 and 4.7. A tripwire test fails when a lifecycle outcome appears. Retry and save-retention semantics are decided at 4.4 and 4.7 (Owner decision 9).

## 4. Requirements and properties verified in M01

Properties (all property tests use CsCheck, at least 100 iterations, printed seeds, annotated `Feature: stadens-fall, Property N`).

| Property | Tasks | Test class(es) | Status |
| --- | --- | --- | --- |
| 1 Statements do not alter objective facts | 2.5 (presentation commands added at 2.20) | `StatementsAndFactsPropertyTests` (Core.Tests), gate test clause 10 | green; interview integration at 3.10, 7.5 |
| 2 Knowledge is never granted by case data alone | 2.6 | `KnowledgeNotGrantedPropertyTests` | green; prevention direction only, authorised acquisition at 3.6, 3.7, 6.4, 15.7 |
| 3 Reference, identity and generation-permission validation | 2.10 | `ReferenceIdentityPermissionPropertyTests` | green (validator level; generator re-run at 4.14) |
| 4 Content definition round trip (with the 2.14 exact-time retest) | 2.11, 2.14 | `ContentRoundTripPropertyTests`, `ExactTimeCanonicalisationTests` | green |
| 5 Content resolution independent of file order | 2.12 | `FileOrderIndependencePropertyTests` | green |
| 6 Historical availability depends on world date and the content lock only | 2.13, 2.19 | `WorldAvailabilityPropertyTests`, `ContentLockIsolationPropertyTests` | green (archive retests 2.23 to 2.25; re-run at 9.6) |
| 7 Case chronology validation | 2.14 | `CaseChronologyPropertyTests` | green |
| 8 Content lock isolation (contract level) | 2.19, 2.24, 2.25 | `ContentLockIsolationPropertyTests`, `ContentLockArchiveIsolationPropertyTests`, `ArchiveFilteringPropertyTests`, `ReadingVersusAcquiringPropertyTests` | green; durable and transition re-runs at 4.3, 4.20 |
| 9 Archive filtering and availability | 2.25 | `ArchiveFilteringPropertyTests` | green |
| 10 Reading is not acquiring | 2.24 | `ReadingVersusAcquiringPropertyTests` | green; scheduler re-run at 6.22 |
| 11 Qualitative, selection-only evaluation | 2.29 | `QualitativeEvaluationPropertyTests` | green |
| 12 Solution revealed only after success | 2.33 | `SolutionRevealPropertyTests` | green; restore re-run at 4.7, failed and closed kinds at 6.17 |
| 15 Technical waiting (contract level) | 2.22 | `TechnicalWaitingPropertyTests` | green; re-runs at 3.16, 6.19, 7.11 |
| 29 Content cannot execute code | 2.15 | `ContentCannotExecuteCodePropertyTests` | green |
| 34 Scenario and world-semantic validation (initial) | 2.16 | `ScenarioSemanticsPropertyTests` | green at the limited M01 scope only |
| 36 Package, capability and version validity | 2.17 | `PackageCapabilityVersionPropertyTests` | green |
| 37 Dated values retrieved as of the date, never overwritten | 2.7 | `DatedValuesPropertyTests` | green (history level; conditional changes at 6.4) |
| 38 Contradicting submitted records | 2.30 | `ContradictingRecordsPropertyTests` | green |
| 45 Archive access at time of access | 2.26 | `ArchiveAccessTimePropertyTests` | green |

Requirements (gate list R9 to R11, R16 to R21, R23 to R25, R27, R28, R31, R32):

| Requirement | Work packages and tasks | Main tests | Status |
| --- | --- | --- | --- |
| R9 identity, statements and facts | M01-W01 (2.3, 2.5, 2.6), 2.34 | Properties 1, 2; `RecordAndSolutionVerificationTests`; `AuthoredStatementCommandTests` | verified; interview path at M02 |
| R10, R11 world model, dated values | 2.7, 2.13 | Properties 6, 37; `WorldAvailabilityPropertyTests` | verified at M01 scope |
| R16 authoritative state and layered architecture | 2.20, 2.21, 2.31, 2.34 | architecture tests, `GameSession` tests, harness, `HarnessBoundaryTests` | verified; R16.2 and R16.6 met for the statement path by `RecordAuthoredStatement` |
| R17 to R19 separate versioned content | 2.8 to 2.12, 2.17 | Properties 3, 4, 5, 36 | verified |
| R20 case chronology | 2.14, 2.18 | Property 7, `CampaignChronology` tests | verified |
| R21 content cannot execute code | 2.15 | Property 29, `ContentArchitectureTests` | verified |
| R23 package capability and versions | 2.17 | Property 36 | verified |
| R24, R25, R27 acquisition, records, Journal | 2.20, 2.24 | Property 10, `SubmissionVerificationTests` | verified; delegation and custody at 6.20, 7.1, 7.3 |
| R28 Police_Archive | 2.23, 2.25, 2.26 | Properties 8, 9, 45; gate archive test | verified at Core boundary; search request workflow at 7.6 |
| R31 evaluation and submission | 2.27 to 2.30, 2.32 | Properties 11, 38; `SubmissionVerificationTests` | verified |
| R32 solution reveal | 2.28, 2.33 | Property 12; `RecordAndSolutionVerificationTests` | verified; lifecycle kinds at 6.17 |

## 5. M00 regression and CI

- **Local.** Every M00 suite runs in the final `verify.ps1` (Core architecture and smoke, Application, Dialogue provider and architecture tests, Persistence contract tests for both snapshot stores, Traceability tests) with 0 failures. The real-model suite (`Category=LocalInference`) is excluded by design, as at M00.
- **CI (Linux): pending, to be provided by the Owner after push.** `.github/workflows/ci.yml` runs the same `tools/verify.ps1` on ubuntu-24.04. CI evidence recorded in the repository: M00 (revisions `d3d4a97`, `5079585`, Owner screenshots) and task 2.4 (the Owner reported on 2026-12-22 that the ubuntu-24.04 run passed for head `3d6c4a4`, 437+ tests, including the Europe/Stockholm golden tables). The tracker records no later CI result. `HEAD` `d5749ae` equals `origin/main`, but no CI result for it is recorded, `gh` is not installed on this machine, and the 2.31 to 2.34 work (committed as `ac8c472`) was never pushed. Per the Owner's decision (12), only the local verification was run, nothing was pushed, and CI is not claimed anywhere. The Owner pushes the commit and provides the Linux result, which is then recorded here and in the tracker.

## 6. Partial coverage and Owner-approved deferred integration tests

| Item | Receiving task | Approval |
| --- | --- | --- |
| Property 2 authorised-acquisition direction | 3.6, 3.7, 6.4, 15.7 | Owner clarification 2026-12-22 |
| Property 3 integration with the real generator | 4.14 | task 2.10 note |
| Property 6 re-runs | 9.6 | task 2.13 and 2.19 notes |
| Property 8 durable persistence and real Transition_Service | 4.3, 4.20 | 2.19 (Owner-approved 2026-12-30) |
| Property 10 with scheduler deterioration | 6.22 | tracker deferred table (2026-12-30) |
| Property 12 real Case_Start_Backup; failed and deadline-closed kinds | 4.7; 6.17 | task 2.33 note |
| Property 15 with real job queue, World_Clock, slice | 3.16, 6.19, 7.11 | tracker deferred table (2026-12-30) |
| Property 34 other fault classes (unmodelled-boundary evidence, history contradiction, dated-value overwrite, missing evidence image or interior, later-Mystery solvability) | 6.4, 6.6, 7.2, 8.4, 9.1, 9.2, 9.3 | Owner decisions 2026-12-30 (contracts 3.11, task 2.16). **Property 34 is incomplete at M01 by design.** |
| Property 37 conditional changes, save and load | 6.4, 4.5 | task 2.7 note |
| `PlayerKnownStatements` populated by interviews; Property 1 with real interviews | 3.10, 7.5 | tracker deferred table (2026-12-30) |
| Requested and received records (R25.2) | 6.20 (with 4.6, 6.21) | tracker deferred table |
| Spatial access, custody, live lookup, permission-based disclosure | 7.1, 7.3, 7.6 | tracker deferred table |
| Archive search request workflow | 7.6 | task 2.23 |
| Prosecutor interface and Swedish feedback; validator checks 8 and 12 | 7.9; 8.4 | OD-09 follow-up (2026-12-30) |
| Version-aware evidence items (M01 timing restriction) | 6.4, 6.20, 6.22 | OD-09 follow-up decision 6 (2026-12-30) |

## 7. Architecture and dependency compliance

- **Architecture tests (green):** `StadensFall.Core.Tests.ArchitectureTests` (Core and Application have no forbidden references, Core does not reference Application), `DialogueArchitectureTests`, `PersistenceArchitectureTests`, `TimeArchitectureTests` (no machine clock, zone or culture in Core, Application or the adapter), `ContentArchitectureTests` (Core and Application never reference the schema library, content has no way to run code, no case-specific code, no production project or assembly depends on test support), and `HarnessBoundaryTests` (the harness names no member that changes investigation state).
- **Test-support isolation.** The 2.21 test `ContentArchitectureTests.No_production_project_references_the_test_support_project` covered `StadensFall.TestSupport` already: no project outside `tests/` may name it in its project file, and the Core, Application and Content assemblies may not reference it. (The first version of this record said that no architecture test covered this. That was wrong and is corrected here.) At this task the test was extended in place with a list of forbidden test-support names, `StadensFall.TestSupport` and `StadensFall.SyntheticCase`, instead of a second test (Owner decision 13). It also asserts that every listed project exists, so the list cannot silently go stale after a rename. No project under `src/` references either (checked by the test).
- **Packages added during M01** (all Owner-approved, `docs/dependency-register.md`): `NodaTime 3.3.7` (task 2.4, OD-15 Q1, used only by `StadensFall.Time`); `Corvus.Text.Json.Validator [5.8.18]` with Corvus.Text.Json 5.8.18, Corvus.Regex.Ecma262 1.0.15 and NodaTime 3.3.1 pinned to 3.3.7 (task 2.8, OD-05 Q7, used only by `StadensFall.Content`). `CsCheck 5.0.2` and `xunit.v3 4.0.4` are the M00 pins. `Directory.Packages.props` has no change in the 2.31 to 2.34 working tree; no unapproved package was added. No new package was added at this task.
- **Regular-expression engine.** The only production regular expressions are in `InstantParser` (now `NonBacktracking`, no timeout, section 9) and the schema library (Corvus.Regex.Ecma262 with a 1 second timeout, a documented security setting that stays, decision 11).
- **No new diagnostic code and no new content kind** were added at this task.

## 8. Known defects, limitations and technical debt

1. **Remaining stand-ins (b) to (d)** of section 3. Stand-in (a) is resolved.
2. **Flaky tests.** Reported and fixed in section 9.
3. **Evidence items have no validity in time at M01** (Owner decision 2026-12-30, contracts 3.12): one source whose text changes over time must be authored as distinct sources or capture areas. Version-aware items are scheduled at 6.4, 6.20, 6.22.
4. **Code-side synthetic parts.** No approved content kind expresses the text of a source and its capture areas, the wording of scripted replies, authored archive files or the solution text. They live in `SyntheticSpecs` and are cross-checked against the locked content (Owner decision 4: approved until the scheduled tasks 3.6, 7.2, 8.2).
5. **Statements are not evidence at M01.** Evidence rules use records only (a statement origin belongs to 7.2 and 3.10).
6. **No case lifecycle.** `ClosedFailed`, deadline closing and a real retry do not exist (R33, 6.16, 6.17). A tripwire test fails when one appears.
7. **Property 34 is incomplete** (limited initial scope, section 6).
8. **Hamn has no outcome-level case** for "a distinct item of the same source still counts" (item level only; skog covers the outcome level). Owner decision 7: no additional scenario.
9. **Content validation step of `verify.ps1`** covers `content/`, which is empty. The two synthetic definitions are validated by the tests and by hand with the content tool.
10. **Interviews and archive search are harness stand-ins** until 3.10, 7.5, 7.6. The recorded statement itself goes through `RecordAuthoredStatement`, a minimal M01 command with no interview semantics (no cooperation, mood, time cost, transcript or omission statement). Its mapping from assertion mode to stated certainty is a fixed M01 choice (section 2e).
11. **Linux CI pending** (section 5).
12. **Schema validator timeout.** A schema-pattern timeout (1 second) is reported as a violation, never as valid. Under an extreme stall this could turn a valid document into a reported violation. No such failure has been observed. Owner decision 11: unchanged.
13. **The M01 verification ran on the uncommitted working tree** (based on `d5749ae`). The same work was then committed as `ac8c472` on the Owner's authorisation; it was not pushed or tagged.
14. **Owner design question for later (recorded, not resolved; task 7.9, tracker).** How should the Player explain or rebut known contradictory evidence, rather than merely omit it from a submission? At M01 the Player can only leave a contradicting record out of the selection. Nothing is implemented.
15. **No player-facing case briefing (found in the Owner playtest).** The synthetic mystery content has only an id, a start and a deadline, and the harness has no briefing command, although the design data model lists a player-facing description for the Mystery (CF §7.1). Recorded as an open item at task 7.1 (case launch, the first task that starts a Case for the Player) and task 8.2 (authoring of the Case 1 description apart from the protected truth). Not implemented.
16. **Manual clock.** The harness `advance` verb changes the manual clock directly. It is time and not investigation state, and it stands in for the World_Clock (6.x). `HarnessBoundaryTests` documents the exception.

## 9. Flaky test: `RegexMatchTimeoutException`

- **Symptom.** `ScenarioSemanticsPropertyTests.Property_34_an_information_entry_never_changes_a_disclosure_permission_or_any_other_definition` (seed `4ZAsYy1GCS6R`) and `ContentLockArchiveIsolationPropertyTests.Property_8_removing_locked_archive_content_is_reported_and_never_substituted` (seed `0nDtS0RssuIf1`, Content test assembly 4 m 24 s under load) failed intermittently with a `RegexMatchTimeoutException`.
- **Cause.** `src/StadensFall.Content/Validation/InstantParser.cs` built its two grammar patterns with a 1 second match timeout. .NET checks the timeout against the wall clock, so a thread that is descheduled for more than a second under heavy parallel load (many property tests at once) makes a trivially short, linear match throw. The parser did not catch it, so the exception reached the caller as a test failure. The only other timeout in the code base is the schema library's, which `CorvusSchemaValidator` already catches and reports as a violation (not an exception).
- **Fix (minimal, no coverage reduced; approved, decision 11).** Both patterns are anchored, have no nested or ambiguous quantifier and no back-reference. They now use `RegexOptions.NonBacktracking` with `Regex.InfiniteMatchTimeout`, so time is linear in the input and independent of the wall clock. Named groups, `ExplicitCapture` and the `$` semantics are unchanged. No other file in `src` changed for this fix.
- **Tests.** `InstantParserTests.The_grammar_patterns_use_the_linear_time_engine_and_no_wall_clock_timeout` and `InstantParserTests.A_very_long_fraction_is_rejected_without_an_exception_and_in_linear_time` (200,000 fraction digits give `SFC-SCHEMA-005`, no exception). The 23 existing `InstantParserTests` cases pass unchanged on the new engine, as do Property 4 and Property 7.
- **Evidence.** The recorded seeds could not be replayed as a failure: the seeds fix the generated data but the failure needs the wall-clock stall, which is exactly what the fix removes. The evidence is the identified mechanism and its removal. No flaky failure occurred in the full runs after the change (section 11).

## 10. What is operational now and what remains

**Operational at M01 (non-3D, headless):** versioned content packages (town, case, campaign) loaded, validated and locked separately from the engine, with chronology, capability and scenario validation; identity, dated values and world availability; investigation records with a read-versus-acquire distinction, a Journal and notes; authored disclosed statements recorded through a session command and presentable to a character; the Police_Archive boundary with an authored fixture and protected search, retrieval and explicit acquisition; qualitative evaluation, submission and a success-only solution store; a text harness and two independent synthetic cases; awaited-job and time-policy contract with a scripted implementation.

**Remaining for later milestones:** real local dialogue and the interview command (M02, 3.x), saves, backups, generation and content installation between cases (M03), the 3D world and spatial access (M04 onward), the World_Clock, scheduler, lifecycle and deadline closing (M05, 6.x), the production archive search, case launch and prosecutor interface (M06, 7.x), the first real Mystery and the protected-truth model (M07, 8.x), and the Property 34 fault classes. Durable saves, natural-language quality and graphics are not part of this gate.

## 11. Test counts, durations and final verification

Final run of `./tools/verify.ps1` on the final state of the code and the documents (the exact figures are in the next lines; see the tracker, section "Task 2.34", for the same figures):

- Restore (locked) and Release build with warnings as errors: ok, 0 warnings, 0 errors.
- Deterministic tests: **1452 passed, 0 failed, 0 skipped**, 2 m 15.5 s (136.9 s step). Previous recorded run (first gate run): 1435. The difference is +17, all added at this task: 14 `AuthoredStatementCommandTests` cases (7 theories on 2 definitions) and 3 `HarnessBoundaryTests`.
- Assemblies in that run (they run in parallel): Content.Tests 2 m 14.2 s, SyntheticCase.Tests 53.3 s, Application.Tests 11.7 s, Dialogue.Tests 3.4 s, Core.Tests 2.9 s, Traceability.Tests 2.2 s, Persistence.Tests 1.6 s, Time.Tests 1.5 s. Per-project counts are not printed by the runner in the summary mode used by `verify.ps1`.
- Content validation: 0 candidate packages in `content/`, 0 errors, 0 other diagnostics.
- `verify: all steps passed in 148.1 s`, exit 0.
- `dotnet run --project tools/StadensFall.Traceability`: `Traceability: OK, no findings.`
- No flaky failure in the final run.
- Two earlier runs of this task are not the final state and are reported for completeness: a run in the middle of the work failed with 3 `StadensFall.Traceability.Tests` failures (1452 total, 1449 passed) because the tracker row of M01 still said `blocked` while `tasks.md` said `achieved` and 2.34 was ticked (traceability findings `trackerfile.status-mismatch` and `trackerfile.status-checkbox`). The tracker was then updated. No product test failed.

The Linux CI result is not part of this table (pending, section 5).

## 12. Owner questions: all decided (2026-12-30, binding)

The Owner decided every question below on 2026-12-30 after the playtest. No question remains open. A later Owner decision of the same date (item 14) accepts the statement-command certainty mapping as provisional.

1. **Statement recording at the gate: decided, option (a).** Implement a minimal command that records an authored, disclosed statement through `GameSession`. R16.2 and R16.6 are not waived. Done (section 2e): command `RecordAuthoredStatement`, the harness uses it, tests on both definitions, a reflection check on the harness, documentation updated, and a bullet at 3.10 to replace or absorb it. Interviews proper stay at 3.10 and 7.5, and no interview semantics were invented.
2. **Archive read path: decided.** Direct archive reading until 7.6: approved.
3. **Two definitions: decided.** The two complete town-plus-case content sets are approved.
4. **Statement and solution content kinds: decided.** Synthetic source texts, replies and solution texts stay in code until the scheduled tasks: approved.
5. **Refusal as a statement: decided.** Omission statements are deferred to 3.10 (bullet added at 3.10).
6. **Case relevance overlays: decided.** `case_relevance` overlays in the synthetic content are deferred to 4.9 (bullet added at 4.9).
7. **Hamn outcome-level case: decided.** No additional same-source outcome scenario for hamn; skog covers it.
8. **Direct source changes: decided.** The reflection-based test technique is approved until 6.22.
9. **Retry semantics: decided.** Retry and save-retention semantics are deferred to 4.4 and 4.7 (bullets added at both).
10. **Resubmission limit: decided.** Unlimited resubmissions within the M01 harness: approved. Any limit belongs to the lifecycle design (6.16).
11. **Regular-expression fix: decided.** The `InstantParser` fix is approved, and the schema library's existing 1 second timeout stays.
12. **CI evidence: decided.** Local verification only. The Owner pushes the commit and provides the Linux CI result. This record says "Linux CI: pending, to be provided by the Owner after push" and claims no CI verification.
13. **TestSupport isolation test: decided.** Extend the existing 2.21 architecture test with a list of forbidden test-support assemblies, so that no production project or assembly can depend on `StadensFall.SyntheticCase` either. Done (section 7).
14. **Stated-certainty mapping: decided (2026-12-30, after the gate).** The mapping of `RecordAuthoredStatement` (observation high, report medium, authored lie certain, belief low) is accepted as a provisional M01 implementation only. The final semantics are deferred to task 3.10, which must distinguish between the speaker's expressed certainty, the source of the information, objective truth and evidential reliability; none of them automatically determines the others. Recorded at task 3.10 in `tasks.md`, in section 2e and in the tracker. No code changed.

Recorded for later and not resolved: the design question on rebutting contradictory evidence (task 7.9) and the missing player-facing case description (tasks 7.1 and 8.2), see section 8, items 14 and 15.

## 13. Deferred work after M01

| Deferred item | Receiving task |
| --- | --- |
| Interview command that replaces or absorbs `RecordAuthoredStatement`; cooperation, mood, time cost, transcripts; the certainty mapping | 3.10 (in-world interview at 7.5) |
| Omission statements for a person who withholds | 3.10 |
| `PlayerKnownStatements` populated by real interviews; Property 1 with real interviews | 3.10 and 7.5 |
| Application-level archive search and request workflow; permission-based disclosure | 7.6 |
| `case_relevance` overlays in the synthetic content and the generator's use of them | 4.9 (and 4.16) |
| Retry and save-retention semantics; solution store wiring to the real save and Case_Start_Backup | 4.4 and 4.7 |
| Failed and deadline-closed outcome kinds for the solution reveal; lifecycle, deadline closing | 6.16 and 6.17 |
| Scheduler-driven source deterioration (replaces the reflection technique); Property 10 re-run | 6.22 |
| Version-aware evidence items (items with validity in time) | 6.4, 6.20, 6.22 |
| Requested and received records (R25.2) | 6.20 |
| Spatial access checks for `InspectSource` and `Acquire`; player-facing case description at case launch | 7.1 |
| Custody, examination locations, live content lookup | 7.3 |
| Prosecutor interface, Swedish feedback phrasing; Owner design question on rebutting contradictory evidence | 7.9 |
| Authored player-facing description of Case 1, apart from the protected truth; protected-truth model and solution text; validator checks 8 and 12 | 8.2; 8.4 |
| Statement content form and Property 34 prior-statement retest; typed statement origin | 7.2 and 3.10 |
| Property 34 other fault classes | 6.4, 6.6, 7.2, 8.4, 9.1, 9.2, 9.3 |
| Property 3 with the real generator; Property 6 re-runs; Property 8 durable persistence | 4.14; 9.6; 4.3 and 4.20 |
| Property 15 with the real job queue, World_Clock and slice | 3.16, 6.19, 7.11 |
| Linux CI result for the M01 commit | Owner, after push |

## 14. Files changed by this task

Statement command and boundary: `src/StadensFall.Application/Commands/StatementCommands.cs` (new), `src/StadensFall.Application/Commands/CommandTypes.cs`, `src/StadensFall.Application/Commands/GameSession.cs`, `src/StadensFall.Core/Investigation/PlayerKnownStatements.cs` (documentation). Harness: `tests/StadensFall.SyntheticCase/TextHarness.cs`, `tests/StadensFall.SyntheticCase/SyntheticWorld.cs`. Tests: `tests/StadensFall.SyntheticCase.Tests/AuthoredStatementCommandTests.cs` (new), `tests/StadensFall.SyntheticCase.Tests/HarnessBoundaryTests.cs` (new), `tests/StadensFall.Content.Tests/ContentArchitectureTests.cs`, and the documentation comments of the tests that named the stand-in. Earlier in the same gate: `tests/StadensFall.SyntheticCase.Tests/M01GateTests.cs` (new), `src/StadensFall.Content/Validation/InstantParser.cs`, `tests/StadensFall.Content.Tests/InstantParserTests.cs`, `tests/StadensFall.SyntheticCase.Tests/SolutionRevealPropertyTests.cs` (doc comment). Documents: this record, `docs/milestone-tracker.md` (section "Task 2.34" and the M01 row), `.kiro/specs/stadens-fall/tasks.md` (2.34 ticked, the M01 row `achieved`, bullets at 2.31, 3.10, 4.4, 4.7, 4.9, 7.1, 7.9, 8.2).

This record authorises no commit, push or tag.

## Addendum: post-gate review and hardening batch (2026-12-30)

After the gate, an independent static review of the M01 source (`ac8c472`, `46fb872`) was handled in a separate batch. The record is in `docs/milestone-tracker.md`, section "M01 post-gate review and hardening batch (2026-12-30)". The gate verdict is **not changed**: M01 stays achieved, and every result in sections 2 to 4 above stands. The batch corrected six defects with regression tests that failed on the old code (retroactive gameplay changes into an empty history, mutable collections behind immutable snapshots, an `OverflowException` for an out-of-range `schema_version`, definition files read again after verification, an identical duplicate of a locked package revision accepted, malformed UTF-8 replaced by the canonicaliser), and recorded seven integration risks on tasks 3.1, 3.6, 3.10, 4.2, 4.17, 6.4, 6.20, 6.22, 8.4 and 16.7. No new diagnostic code and no new content kind. The Owner decisions of 2026-12-30 on the batch (open start is `Retroactive`, case identity from the `ContentLock`, binary resources never used unverified, the mutable-state review that also corrected `ContentJsonObject`, `ContentJsonArray`, `LoadedPackage` and `Source.CaptureAreas`, and the diagnostic-count aggregation that lost omitted counts of the loader, resolver and merge layers) are recorded in the tracker section. Nothing was committed, pushed or tagged.
