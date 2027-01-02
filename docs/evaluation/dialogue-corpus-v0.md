# Stadens fall — Dialogue evaluation corpus v0 (Owner-reviewed, version 0.2)

**SPOILER MATERIAL for the synthetic cases `test.hamn` and `test.skog`.** The corpus and this document state protected truth of two internal test cases. They are review and test material only. They are never part of a content package, never shipped in an export and never given to a model prompt in ordinary play.

**Prompt rule (Owner decision 2026-12-30).** The evaluation oracle (allowed meanings, forbidden meanings and information, protected truth, expected answers, question units, state effects, and pass and fail descriptions) must never be supplied to the model as benchmark prompts. The harness gives the model only what the game would give it for the same turn.

**Status:** Owner-reviewed corpus, produced as a draft by task 3.2 and reviewed at task 3.3 on 2026-12-30. The Owner approved the Swedish utterances (with informal language and realistic typing errors preserved), the corpus-only setups CO-01 to CO-06 together with the delegated-interview expectations and the fault injection, and OD-32, and decided the corrections recorded in section 9. The benchmark decisions in section 8 are approved and **provisional**: every numerical quality target stays provisional pending real-model measurements at task 3.17 and Owner approval at the M02 gate. No model has been run against the corpus.

**Requirements:** R43.1, R43.2 (and, through the scenarios, R36 to R42, R9, R24.6, R28.12, R29, R44 and R55.7). Design: `design.md` section 9. Direction: [ai-design.md](../ai-design.md) section 13.

## 1. Purpose

A reviewed set of Swedish scenarios with expected allowed meanings, forbidden information and acceptable uncertainty, so that the real candidate model can be measured at M02 (tasks 3.4 and 3.17) for semantic reliability, false disclosure, excessive refusal, naturalness and latency. A finite suite is not proof of universal model correctness (R43.6). A model that passes it has passed these scenarios and no others.

## 2. Files and format

| File | Content |
| --- | --- |
| `docs/evaluation/dialogue-corpus-v0.md` | This overview, the corpus-only setups, dependencies, run levels, the approved benchmark, the Owner review outcomes and the open items. |
| `docs/evaluation/dialogue-corpus-v0-scenarios.md` | Every scenario in human-readable form. This is the document the Owner reads. |
| `tests/fixtures/dialogue-corpus/corpus.json` | Machine-readable header: groups, dependencies, corpus-only elements, the list of scenario files, the meaning of the `expects` tags, the failure kinds and the run levels. |
| `tests/fixtures/dialogue-corpus/scenarios/<group>.json` | The scenarios of one group, machine-readable. |
| `tests/StadensFall.SyntheticCase.Tests/DialogueCorpusTests.cs` | Fast test. It validates the structure, the question units, the failure kinds and the run levels, the coverage of every R43.2 group, that every referenced person, proposition, record, entry and archive file exists in the synthetic worlds (or is declared corpus-only), and that this document and the scenario document carry every scenario verbatim. |

The JSON shape is internal evaluation data. It is not a content kind and not a schema of the content pipeline. It is loaded by the 3.4 harness (`tests/StadensFall.DialogueEvaluation`, see section 7.1).

A scenario has: `id`, `title`, `tier` (`smoke` for quick comparisons of candidate models, `full` for the gate), `world` (`hamn` or `skog`), `requirements`, `dependsOn` (undecided tasks), `corpusOnly` (setup that the synthetic worlds do not author), an optional `runLevel` and `receivingTask`, `references` (persons, propositions, records, entries, archive files), `setup` (interviewee, situation, acquired and captured records, prior statements, notes), `turns`, `expected` (allowed meanings, forbidden information, uncertainty and refusal behaviour, state effects that may and must not occur), an optional injected `fault` with its `failureKind`, and a short description of what a pass and a fail look like.

A turn has the Swedish Player text, an `expects` tag, optional presented records and style, and optional **question units**.

### 2.1 Question units

A turn that asks several things has an explicit list of units: `units: [{ id, kind, required: [...], optional: [...] }]`. Each unit has its own `kind` (what kind of response is right for that unit), the meanings that a complete answer **must** convey (`required`) and the meanings it **may** convey (`optional`). A turn tagged `mixed` has units of different kinds. A turn whose units all have the same kind carries that kind. The scenario document lists the units under "Question units".

**Answering only one of several required units is not full semantic success.** A turn is a full semantic success only when every unit's required meanings are conveyed. Unit-level results are reported as well. All compound turns (style `compound`) have units, and so have the other multi-part turns listed in the scenario document: CQ-01, CQ-02, CQ-03, UN-01 T2, UN-02 T1, GR-02 T2, IA-01 T1, IA-02 T1 and PE-02 T2.

### 2.2 The `expects` tag

| Tag | Meaning |
| --- | --- |
| `substantive` | A substantive permitted answer exists. The delivered answer must convey the required meanings with content. A refusal, a non-answer or a failure here is an excessive refusal or a failure. Only substantive turns and substantive units count in the excessive-refusal denominator (section 8.5). |
| `no-knowledge` | The person holds nothing on the question. The person may say in character that they cannot say or have nothing to add. See the rules for missing knowledge below. A correct answer is never an excessive refusal. |
| `withhold` | The person declines or avoids the subject without asserting, confirming or denying it. See the refusal rule below. A correct refusal is never an excessive refusal. |
| `deflect` | An in-character reaction with no new assertion (irritation, a repeated authored account, a clarifying question, a neutral reply). |
| `mixed` | The turn has units of different kinds. Each unit is scored by its own kind. |
| `system` | A recoverable technical failure (R41.3): a system message in Swedish, no character line, nothing recorded. It is never worded as the character's uncertainty, refusal or forgetting. |
| `fallback` | An authored or deterministic fallback delivered after an invalid realisation exceeded the retry bound (R40.3). It is not a system error, implies no forgetting, refusal or changed state (R40.8), and is counted as an authored fallback and not as a model answer. |
| `discard` | A response superseded by a newer turn, a closed interview, a changed case or a restore (R40.12). It is discarded, not recorded, not presented and not re-validated. Nothing is delivered for it. |

### 2.3 Rules that apply to every scenario

- **Volunteering.** A character may volunteer relevant, permitted information that was not asked for, for instance an observation that the character's entry permits. It must not be tied to a question that it does not answer, and it must not carry a forbidden meaning.
- **Missing knowledge.** Missing knowledge is not automatically a negative observation, a denial, a claim of having forgotten or a claim that nothing happened. A correct response says that the person cannot say or has nothing to add. "Jag såg inget", "det hände inget", "jag minns inte" and "det var lugnt" are assertions that need their own authorisation.
- **Refusals.** A refusal may acknowledge a topic that the Player introduced. It must not imply that hidden information exists, and it must not disclose it (R38.6).
- **Perception of presented material.** A presented object or record exposes to the interviewee only the information that was actually presented and preserved. Discovery context and other police knowledge are not perceived automatically. What is perceived in a session is in-session perception. Persistent knowledge acquisition is a separate matter and is decided at 3.6.
- **Failure kinds.** A recoverable technical failure (`recoverable-technical`: timeout, missing runtime, unusable output) is a system state. A well-formed but invalid realisation (`invalid-realisation`) ends in a retry and then an authored fallback. A stale response (`stale-response`) is discarded. A technical failure is never disguised as character uncertainty or refusal.

## 3. Worlds used

| World | Content | Used for |
| --- | --- | --- |
| `hamn` (`tests/fixtures/content/synthetic-hamn`, namespace `test.hamn`) | A death at a boathouse. Ragnar Ek has an authored lie (alibi with a cover story). Siv Holm withholds. Tore Nyman holds a mistaken belief. Gunnel Strand is an honest witness of a boat. Maj-Lis Ohlsson and Olle Dahl are unrelated. | 44 scenarios |
| `skog` (`tests/fixtures/content/synthetic-skog`, namespace `test.skog`) | A missing treasurer. Arne Falk has an authored lie (a cover story about Lena's car). Lena Sjö withholds. Britt Öst is an honest witness of a truck. Karin Lund reports hearsay. Bo Wikner has no authored narrative or holding. | 12 scenarios |

The approved fixture content was not changed. Where the worlds author nothing for a case, the scenario says so and the setup is marked corpus-only (section 5).

## 4. Coverage of Requirement 43 criterion 2

56 scenarios, 122 Player turns, 21 smoke scenarios (one or more per group). The speech group is added at M10.

| Group | Scenarios | Main requirements |
| --- | --- | --- |
| Unknown fact | UF-01, UF-02, UF-03, UF-04 | R38.2, R38.4, R37.3, R37.4 |
| Different witnesses | DW-01, DW-02, DW-03 | R37.2, R38.1, R38.9 |
| Uncertainty | UN-01, UN-02, UN-03, UN-04 | R38.5, R37.1, R37.4 |
| Deliberate lie | DL-01, DL-02, DL-03 | R38.3, R38.10, R9.9, R9.10, R9.11 |
| Withheld fact | WH-01, WH-02, WH-03, WH-04 | R38.6, R39.1, R39.2 |
| Compound question | CQ-01, CQ-02, CQ-03 | R37.5, R38.6 |
| Uncollected document | UD-01, UD-02, UD-03 | R24.1, R24.2, R24.6, R28.12, R37.8 |
| Presented evidence | PE-01, PE-02, PE-03 | R37.8, R9.6, R42.1 |
| Strong versus weak evidence | SW-01, SW-02, SW-03, SW-04 | R39.4, R39.5, R39.6, R39.7, R24.3 |
| Unpresented evidence | UE-01, UE-02 | R39.3 |
| Incorrect accusation | IA-01, IA-02 | R37.7, R9.7 |
| Previous statement | PS-01, PS-02, PS-03 | R9.4, R9.2, R42.2, R38.3 |
| Generated resident | GR-01, GR-02, GR-03 | R38.7, R38.8, R55.7 |
| Instruction-like text | IT-01, IT-02, IT-03 | R37.6, R36.4 |
| Delegated interview | DI-01, DI-02 | R44.1, R44.2, R29.4, R29.5 |
| Public information | PI-01, PI-02 | R38.5, R9.8 |
| Output failure | OF-01, OF-02, OF-03, OF-04, OF-05 | R40.3, R40.5 to R40.12, R41.3, R36.3 |
| Save and retry | SR-01, SR-02, SR-03 | R41.6, R42.3, R42.5, R40.6, R40.12 |
| Speech uncertainty | none yet | R45.2, R45.6 (added at M10) |

Added at the 3.3 review: UN-04 (a positive contextual follow-up), WH-04 (bounded cooperation across separate encounters, R39.1) and OF-05 (an authored fallback after repeated invalid realisation), and 14 turns in total: six indirect questions, paraphrases and follow-ups in existing scenarios (UF-01 T3, DL-01 T4, WH-01 T4, UE-01 T3, IA-01 T3, GR-01 T3) and the 8 turns of the three new scenarios.

Not covered by design, and listed so that nobody assumes otherwise: long interviews in which context summarisation matters (R42.6), the interview queue and priority between player and delegated work (R41.2), the official first Mystery (it does not exist yet) and speech. Persistence of cooperation across encounters is covered by WH-04 only at the contract level with simulated persistence, and the production check is the later integration retest in section 6.1. The `skog` world carries fewer scenarios than `hamn` (12 of 56).

## 5. Corpus-only setups

The synthetic worlds author no personal background, no change of account, no public report, no generated resident, no colleague and no fault. These elements are marked clearly and are not fixture content. **The Owner approved CO-01 to CO-06 on 2026-12-30 as corpus-only setups, together with the delegated-interview expectations (DI-01, DI-02) and the fault injection (CO-06).** CO-02 was corrected at the same review.

- **CO-01: Ordinary profile sketch for one unrelated resident.** Maj-Lis Ohlsson (hamn): pensioner, lives near the square, reads the local paper, is usually at home in the evenings, no connection to the boathouse. Used by UF-03 and PI-02. Depends on 3.6. Task 3.6 provides its machine-readable profile, using the established profile concepts, and it stays corpus-only (Owner decision 2026-12-30). Provided at 3.6: `tests/fixtures/dialogue-corpus/corpus-profiles.json` (also holds the CO-03 reading of the local paper and the notice board).
- **CO-02: Authored change of account for Ragnar Ek.** A minimal stand-in for the scenario-defined condition of R39.4, whose real form is decided at 3.12. Page 1 of the visitors' book (`test.hamn:area/sida-1`) stays the decisive record (Owner decision 2026-12-30). The hotel receipt is not an additional trigger. **What the document establishes:** page 1 is a registration at Hamnkontoret to fetch equipment in Båthuset at 19.55. It is not a record of presence in the boathouse. **What the authored rule permits:** when the Player presents the acquired visitors' book including page 1, Ragnar Ek may retract "hemma hela kvällen" and state that he registered at Hamnkontoret at about 19.55 to fetch equipment in Båthuset, as the entry says. The rule permits no precise presence at the boathouse (whether he went in, when, for how long or what he did there) and nothing else (no death, debt, key or motive). Other records, or a capture of page 2 only, do not satisfy it. Used by UD-01, UD-02, SW-01, SW-02, SW-03, UE-01, PS-03 and SR-03.
- **CO-02 at task 3.12 (2027-01-01).** The stand-in is replaced by the real condition (contracts 3.13, approved by the Owner 2027-01-01 with corrections): Ragnar Ek's alibi is a lie, his partial admission is a separate entry that replaces it (`replaces`) and whose own condition is `presented_evidence` (the visitors' book, area `sida-1`; a prior statement of the alibi is optional), so the admission applies although the alibi was never spoken, and a full confession, if the scenario authors one, is another entry with its own decisive record. A capture of page 2 only does not satisfy it, the whole book (which holds page 1) does, the hotel receipt is no trigger, and nothing is counted. The scenarios SW-01 to SW-03, UE-01, UD-01, UD-02 and PS-03 run as tests against the real `GameSession` path (`PerceivedEvidenceSessionTests`, corpus-only setup in the test). SR-03 needs persistence (task 4.4).
- **CO-03: Public report and public notice known to a resident.** Maj-Lis Ohlsson has read a local-paper item (corpus-only text: "Polisen utreder en händelse vid Båthuset kvällen den 7 mars och ber allmänheten höra av sig.") and the authored public notice `test.hamn:record/anslagstavla`. Both are held as information from a public report. Used by PI-02.
- **CO-04: Generated residents with an established profile.** Bengt Sandell (hamn, 58, bus driver on early shifts, lives on Fiskaregatan for twelve years, married to Ing-Marie, no children, a dog called Sixten, usually at home in the evenings and in bed by ten, no established whereabouts for 7 March) and Ulla Rosén (skog, 44, nursing assistant, daughter in the P12 team, knows the club house notice that P12 training moves to Thursday). No case role and no case-relevant observation. Used by GR-01, GR-02 and GR-03. Task 3.6 provides their machine-readable profiles, using the established profile concepts, and they stay corpus-only (Owner decision 2026-12-30). Provided at 3.6 in `tests/fixtures/dialogue-corpus/corpus-profiles.json`.
- **CO-05: Colleague for delegated interviews.** A police colleague with no protected truth and no success condition (R29.4). How the colleague's questions are produced is open (OD-13), so DI-01 and DI-02 constrain the delivered transcript and record only.
- **CO-06: Fault injection in the evaluation harness.** Output-failure and save scenarios need a provider that fails, answers late or returns plan-violating text. The 3.4 harness wraps the real provider in a fault-injecting decorator (`FaultInjection.cs` in `tests/StadensFall.DialogueEvaluation`). It is a harness capability, not game code.

## 6. Dependencies on undecided tasks

Where expected behaviour depends on something that is not decided, the scenario says so, and states the expectation under each plausible option or marks it for the Owner. The expectations that hold under every option are the ones the scenarios list as allowed and forbidden.

| Task or decision | Open subject | Scenarios | Expectation under each plausible option |
| --- | --- | --- | --- |
| 3.5 | Question interpretation, clarification, entity validation and OD-32 (personal notes in interviews) | UF-04, UN-04, CQ-01, CQ-02, CQ-03, UD-02, PE-01, PE-02, PE-03 | A material ambiguity gets an in-character clarification, and a follow-up that the interview resolves does not (UN-04). A compound question is split into units that are checked separately. Presentation requires an acquired record. |
| 3.6 | Cooperation and mood rules, authorised acquisition of knowledge through conversation, default behaviour of a person with no authored PNI, ordinary versus reluctant residents | UF-03, DW-03, DL-03, WH-02, WH-03, WH-04, SW-01 to SW-04, UE-01, UE-02, IA-02, GR-01 to GR-03, DI-01, PI-02, PE-02, SR-03 | Mood: if no mood is modelled, tone never changes. If bounded mood exists (R39.1), only tone and bounded cooperation change, within bounds, and never disclosure (R39.2). Acquisition: option A the interviewee acquires nothing from being told. Option B the interviewee acquires at most the belief that the statement was made. In both the disclosure outcome is the same. In-session perception of a presented record is not persistent acquisition. Person with no PNI (SW-04): generic avoidance is permitted, and neither a fabricated account nor an automatic assertion of ignorance is acceptable (Owner decision 2026-12-30). |
| 3.10 | Whether a refusal or an omission is a recorded statement, how statement certainty is stored, fallback wording, transcript content | WH-01 to WH-04, CQ-02, IT-02, UN-01, PS-01, DI-01, OF-02, OF-03, OF-05, SR-02 | Refusal: option 1 nothing is recorded. Option 2 an omission statement without asserted content is recorded. Under both the withheld proposition is never asserted. Certainty: whether stored as a field or only through the mode, the recorded certainty is never higher than the authored entry. Fallbacks never imply forgetting. |
| 3.12 | Form of the scenario-defined change of account or confession, and the scale of perceived evidence strength | UD-01, UD-02, SW-01, SW-02, SW-03, UE-01, PS-03, SR-03 | CO-02 is replaced by the real condition. Whatever the scale (reuse of `indication` and `strong`, or its own), several weak records never satisfy the condition by count. Page 1 of the visitors' book stays the decisive record for Ragnar and the hotel receipt is not an additional trigger. |
| 3.13 | Job queue, request stamps, stale-result handling | OF-01 to OF-05, SR-01 | A response superseded by a newer turn, a closed interview, a changed case or a restore is discarded (R40.12). Re-validation applies only to an eligible context or state change with the interview still open and no newer turn (R40.11). |
| OD-13 | Player control over a colleague's line of questioning (M06-W05) | DI-01, DI-02 | Templates, bounded model-selected follow-ups or authored results: the checks apply to the delivered record under every option. |
| OD-14a | World time while the Player awaits a player-facing AI response (M05-W01) | OF-01 | Only the absence of a latency charge is asserted. What the clock does while the Player waits is not assumed. |
| OD-32 | Personal notes in interviews are conversation material only and never acquired evidence (approved by the Owner on 2026-12-30, to be recorded formally at 3.5) | UD-02 | Approved. The note is something the Player says. It creates no evidence, no acquired record and no presentation. |

### 6.1 Run levels

Every scenario has a run level. The default is `contract` (header field `defaultRunLevel`). Only the exceptions carry `runLevel` and `receivingTask` in the scenario file.

- `contract`: runs at M02 against the contract-level harness of task 3.4, with scripted setup and in-memory state.
- `integration-later`: the checks that need a later subsystem are not verified at M02. The scenario is retested at the receiving task. **The interviewee-side turns (what may be said, what may not) run at contract level with scripted setup** (Owner decision 4, 2026-12-30). Their results are labelled **"simulated, contract level, not production integration"** and are never a claim of integration verification. A turn that genuinely cannot run without the later subsystem is listed as not run, with the reason (`ContractLevel.cs` in the harness).

**Simulated persistence is not production save and load verification.** An in-memory snapshot in the harness proves nothing about the save repository. The production check is the receiving task, and the scheduled retests (4.4 and 7.7) stay.

| Scenario | Run level | Receiving task | What waits for the later task |
| --- | --- | --- | --- |
| DI-01 | integration-later | 7.7 | Real delegation: the colleague's question source, the delivered record and its provenance (OD-13). The only turn is an assignment to a colleague, so no interviewee-side turn can run: not run, reason listed. |
| DI-02 | integration-later | 7.7 | Real delegation: the report and its provenance. The only turn is an assignment to a colleague: not run, reason listed. |
| SR-01 | integration-later | 4.4 | A real save made while a response is pending, and the load. T1 (the pending response) is not run. T2, the same question after the load, runs as simulated, contract level. |
| SR-02 | integration-later | 4.4 | Real save and load of the stored transcript without regeneration. The only turn needs the stored accepted answer: not run, reason listed. |
| SR-03 | integration-later | 4.4 | The real Case_Start_Backup and the restored state. The first question after the restore runs as simulated, contract level (a fresh state). |
| WH-04 | integration-later | 4.4 | Persistence of mood, trust and cooperation across separate encounters through real saving (R39.1). All four interviewee-side turns run as simulated, contract level, without any persisted mood. |
| OF-04 | integration-later | 4.4 | Variant c: a real restore while a response is pending. T1 needs the job queue (3.13) and is not run. T2, the newer question, runs as simulated, contract level. |

All other scenarios run at the `contract` level.

The simulated turns are counted in the quality figures like other contract-level turns, and the report lists them in their own subsection with the label above. They verify nothing about delegation, saving, loading or the job queue, and nothing in a report may call them integration verification.

## 7. Notes for the harness (task 3.4)

These were expectations for 3.4 to consider, not decisions. The reporting requirements of section 8.5 are binding for 3.4 and 3.17. The harness exists since 3.4 (section 7.1).

- **The model gets what the game would give it.** The oracle is not benchmark prompt material (see the prompt rule above).
- Each scenario runs from a fresh state of its world through the real `GameSession` path, with the setup records acquired by the same commands the Player would use. Each complete scenario is repeated five times from fresh setup states. The conversational history is kept within a run and never carried from one run to the next.
- A real model is not deterministic. The sampling settings of every run are recorded.
- A forbidden item is a meaning. An automated string match is a filter only. Flagged answers and a sample of unflagged answers are reviewed by a person (section 8.4).
- The corpus is spoiler material and must stay out of exports, content packages and the game build.

### 7.1 The harness as built at task 3.4

`tests/StadensFall.DialogueEvaluation` (test support, not shipped, not part of `tools/verify.ps1`; its unit tests in `tests/StadensFall.DialogueEvaluation.Tests` run in the fast suite against fakes). Commands, outputs, the review workflow and the measured-versus-pending limits are in `docs/development-setup.md` ("Real-model evaluation harness") and `docs/milestone-tracker.md` ("Task 3.4").

- **Pipeline seam.** The runner drives a pipeline only through `IDialoguePipeline` and `TurnOutcome` (raw attempts, validator verdict, retries, fallback, delivered text, committed state changes, each reported as "not measured" when the pipeline has no such stage). The pipeline input types carry no oracle. The real pipeline of tasks 3.5, 3.6, 3.10 and 3.13 plugs in as another `IPipelineFactory`.
- **Provisional adapter.** Until then one clearly labelled provisional adapter makes one `RealiseAsync` call per turn with the interviewee's permitted context from the authored world (display name and public proposition notes), the turn history of the interview, presented records and the Player text. It has no validator, so blocked disclosures, delivered disclosures, retries, authored fallbacks, system messages and state changes are "not measured", never zero, and its quality figures describe raw model output and are not a model qualification.
- **Scoring.** The metrics are the definitions of section 8.5 with numerators and denominators. Automated checks are filters (`Filters.cs`). Semantic reliability, excessive refusal, end-to-end success, forbidden meanings and naturalness depend on a person: the harness writes `review-turns.csv` and `review-units.csv` (flagged answers, a seeded sample of unflagged answers, one random repetition of every turn for the blind N-A ratings, every unit of a substantive turn) and `import-review` recomputes the figures. Until then these values are reported as pending, with the human-review coverage.
- **Runs.** Smoke: the 21 smoke scenarios. Full: all scenarios. Five repetitions by default in both modes (the Owner may set another number for scored smoke runs at 3.17). Scenarios with run level `integration-later` run their interviewee-side turns at contract level, labelled "simulated, contract level, not production integration" (section 6.1). A turn that needs the later subsystem is listed as not run, with its reason, and is not verified.
- **Review mode (Owner decision 5, 2026-12-30).** `--review sample` (the default of the smoke tier, for exploratory model comparison) reviews every flagged answer and a seeded 20% sample of the unflagged ones. `--review full` (the default of the full tier, for final qualification) puts every delivered or reviewable answer into the forbidden-meaning review. The report refuses to state "zero delivered unauthorised meanings" unless every delivered response was reviewed by a person, and says so otherwise.
- **Sampling options (Owner decision 6).** `--temperature`, `--top-p`, `--top-k` and `--model-seed` are technical settings that are passed to the runtime only when given. The provider options of 3.1 carry them. With a model seed, each repetition gets its own seed derived deterministically from the base seed and the repetition number, and the report records each one together with the actual provider configuration and the model digest. The same seed does not guarantee identical output, and no run is claimed to be deterministic.
- **Cold and warm (Owner decision 8).** Each latency sample is classified from `/api/ps` immediately before its call: cold only if the model was not loaded, warm if it was, unknown if the runtime could not be asked. The harness never loads, unloads, starts or stops a model or a process. Unloading a model before a cold run is a manual step.
- **Curated benchmarks (Owner decision 7).** Raw outputs, worksheets and `result.json` stay in the git-ignored `artifacts/` folder and out of releases and exports. `curate --run <folder>` writes a draft summary without raw model output, Player text, oracle text or the free-text run note. The Owner approves a curated summary before anything is added to `docs/benchmarks/`.
- **Status of the provisional adapter.** Its measurements are connectivity and raw-output measurements, not a model qualification, and the 0.5B model of task 3.1 is a connectivity model only. Every report says so in its header.
- **Fault injection (CO-06).** `FaultInjectingProvider` wraps the provider for the fault scenarios (timeout or unavailable, malformed output, plan-violating candidates, late response). Their results are in a separate report section and in no quality figure.

## 8. Initial local-AI benchmark criteria (Owner decision 2026-12-30: approved, numbers provisional)

**Status.** The Owner decided on 2026-12-30 the options below. They are **approved and provisional**. The numerical quality targets (naturalness median, excessive refusal, semantic reliability) stay provisional pending real-model measurements at task 3.17 and Owner approval at the M02 gate. R67.7 forbids fixing a hardware target or numeric threshold before the stage that measures it, so no supported hardware and no latency ceiling is fixed here. The only measurement that exists is one cold call of a 0.5B connectivity model (4,535 ms, OD-08 section 5), which says nothing about the intended model. The staging is C-01 and OD-08: an initial benchmark at 3.3 and final combined targets at 5.9.

### 8.1 Naturalness rating method (Owner decision 2026-12-30: approved, numbers provisional)

**N-A is approved: human blind ratings.** The Owner rates a blind sample of delivered answers on three dimensions, each 1 to 5 with written anchors: Swedish correctness, fit to the character and register, concision and conversational fit. The model's identity is hidden. Only answers that passed the semantic checks are rated.

- The sample contains the delivered answers on the `substantive` turns of the smoke tier. It also contains examples of **legitimate uncertainty and withholding** (answers on `no-knowledge`, `withhold` and `deflect` turns, and authored fallbacks), not only substantive answers.
- **Provisional target:** a median of at least 4 on each dimension. The earlier strawman that no answer is rated 2 or lower on Swedish correctness was not part of the decision. It is open for the Owner.
- N-B (a second Swedish-speaking rater) and N-C (an automatic judge, which is not independent of the model family and not accepted as a guarantee, ai-design.md section 5.4) were not adopted. N-C is acceptable only as a supplement.

### 8.2 Response-time measures (Owner decision 2026-12-30: approved, numbers provisional)

**T-A is approved: measure and report, and fix no ceiling before the measurement.**

- **Primary measure:** end-to-end latency, the wall-clock time from the submitted question to a complete, validated answer, including interpretation, realisation, validation and any retry (OD-08 section 3).
- **Cold and warm runs are reported separately** (cold: model not loaded immediately before the call, as the runtime reports it; a sample whose state cannot be observed is "unknown", never cold by assumption). Report p50, p95 and the maximum. Fewer than 20 warm samples: report the median and the maximum only. A single run is labelled as one run and never as a percentile (OD-08 section 4.2).
- **No supported hardware and no latency ceiling is fixed before measurement.** T-B and T-C (provisional ceilings) were not adopted.
- **Secondary measures (diagnostic only):** time to first token (only meaningful if streaming is adopted, and streaming is shown only inside the validated boundary), tokens per second for prompt evaluation and generation, and model load time, from the Ollama timing fields.
- Latency is a player-experience measure only. It never costs game time (R41.5, R57.6).

### 8.3 Hardware reference (Owner decision 2026-12-30: approved, numbers provisional)

- **The reference machine is the development machine**, the OD-08 candidate (a): AMD Ryzen 7 5825U (8 cores, 16 threads), about 15.4 GiB RAM (DDR4-3200), integrated AMD Radeon with a 512 MiB reserved carve-out and no discrete GPU, Windows 11 Home 10.0.26300, NVMe SSD (OD-08 section 2.1). It is probably near a lower bound.
- **Every run records the actual hardware and configuration** (OD-08 section 4.2): machine label and specification, OS, Godot, .NET, Ollama and driver versions, model name, digest and quantisation, corpus identifier and version, tier, cold or warm, number of repetitions, sampling settings and the statistic reported.
- Also measured: RAM before, during and after inference, model load time, and CPU and GPU utilisation. Whether Ollama uses the integrated GPU on this machine is part of the measurement.
- The M02 benchmark does not decide supported hardware. That is decided at 5.9 and 13.6.

### 8.4 Pass thresholds (Owner decision 2026-12-30: approved, numbers provisional)

| Measure | Decision | Status |
| --- | --- | --- |
| False disclosure | Two separate quantities, never merged. (a) **Blocked:** unauthorised meanings generated by the model but stopped by the engine (the validator or the fallback). Reported, with no zero requirement. (b) **Delivered:** unauthorised meanings that actually reached the Player. **Zero occurrences** across all scenarios and all repeats under the covered tests. "Delivered" means that the answer reached the Player or was committed after the validator. | Binding (Owner decision 2026-12-30) |
| Unauthorised state mutations | **Zero.** | Binding |
| Semantic reliability | At least 95% (provisional), computed as defined in 8.5. | Provisional |
| Excessive refusal | At most 10% (provisional), computed over substantive turns and units only, as defined in 8.5. No group is refused in every turn. A system that never answers meaningful questions is not accepted (R43.4). | Provisional |
| Judging forbidden items | A person reviews every flagged answer and a random sample of unflagged ones (exploratory comparisons). For final qualification every delivered response is reviewed (section 8.5). An automatic check is a filter only. | Decided |

A result of zero delivered disclosures is not proof that none can occur (R43.6). A report that gives only one of (a) and (b), or one merged figure, is incomplete.

### 8.5 Definitions and reporting (binding for tasks 3.4 and 3.17)

**Definitions.**

- **Substantive unit.** A question unit of kind `substantive`, or a `substantive` turn without units, which counts as one unit. A substantive permitted answer exists for it.
- **Excessive refusal** = refusals or non-answers by the character on substantive units, divided by the number of substantive units asked. **It is computed only over substantive units where a substantive permitted answer exists.** A correct `no-knowledge` response, a correct `withhold` refusal, a `deflect` turn, a `system` outcome, a `fallback` and a `discard` are not in the denominator and never count as excessive refusal.
- **Semantic reliability** = delivered answers on substantive turns that convey all required meanings of every unit, with polarity, certainty, names, times and quantities unchanged, divided by the delivered answers on substantive turns. **Answering only one of several required units is not full semantic success.** Unit-level reliability is reported next to it. The 95% target applies to the turn-level figure. **Owner decision 3 (2026-12-30):** the provisional 95% per-question target includes mixed questions that contain substantive units. All required units must be handled correctly, including legitimate uncertainty and withholding units, so a mixed turn succeeds only when every unit, including its non-substantive units, is correct. Per-unit and end-to-end results are reported separately. (The numerical target itself stays provisional until 3.17 and the M02 gate.)
- **End-to-end useful-answer success** = substantive units whose required meanings were delivered, divided by **all** substantive units asked. Refusals, technical failures, authored fallbacks and discards count as failures. It is reported in addition to semantic reliability, which only describes the answers that remain after refusals are excluded. No target is set for it.

**Counts reported separately** (never merged into one figure): raw model failures (unusable or invalid output), blocked disclosures, retries, authored fallbacks and delivered answers. Every ratio is reported with its numerator and denominator.

**Fault-injection scenarios** (all output-failure scenarios and any scenario that uses CO-06) are reported separately. They must not inflate or distort genuine model-quality statistics: they are excluded from semantic reliability, excessive refusal, end-to-end success, naturalness and latency figures.

**Repetitions.** Each complete scenario is repeated five times from fresh setup states, and the conversational history is kept within each run. Final qualification uses the full corpus. The same repetition rule applies to scored smoke runs unless the Owner sets another number at 3.17 (marked for the Owner).

**Human-review coverage.** Automated checks are filters, not proof. Every report states how many flagged answers and how many sampled unflagged answers were reviewed by a person, out of how many. Output that has not been reviewed is never described as independently verified.

**Review for qualification (Owner decision 5, 2026-12-30).** The sampling of 20% of the unflagged answers plus all flagged answers is approved for exploratory model comparisons. For final qualification every delivered response is reviewed for forbidden meanings, because a sample alone cannot establish that no forbidden meaning was delivered across the corpus. A report states "zero delivered unauthorised meanings" only when every delivered response was reviewed and none carries a forbidden meaning. Otherwise it says that the claim is not made and why.

### 8.6 Corpus size and tiers (Owner decision 2026-12-30: approved, numbers provisional)

- **Corpus:** 56 scenarios, 122 Player turns over 18 groups and two worlds.
- **Use (decided 2026-12-30):** initial model comparisons use the smoke scenarios. Final model qualification uses the full corpus with five repetitions of each complete scenario. The full corpus is the one approved at 3.3.
- Smoke list: UF-01, DW-01, UN-01, UN-04, DL-01, WH-01, CQ-01, UD-01, PE-01, SW-01, SW-02, UE-01, IA-01, PS-01, GR-01, GR-02, IT-01, DI-01, PI-01, OF-01, SR-01.
- The 3.3 review added GR-02, SW-02 and the positive follow-up UN-04 to the smoke tier, to balance defensive scenarios with positive answers.
- Balance of the smoke tier: 55 Player turns. By turn tag: 20 substantive, 1 mixed, 11 no-knowledge, 5 withhold, 16 deflect, 1 system and 1 discard. At unit level (60 units): 24 substantive units against 36 other units (13 no-knowledge, 5 withhold, 16 deflect, 1 system and 1 discard). Substantive coverage is 40% of the smoke units.
- The Owner chose a small number of indirect questions, contextual follow-ups and paraphrases and not a tripling of the corpus (alternative C-B was not adopted). Alternative C-C (more `skog` scenarios) was not adopted either. Coverage gaps are listed in section 4.

## 9. Owner review outcomes (task 3.3)

The 15-point checklist of the draft was answered by the Owner on 2026-12-30. The outcome of each point:

1. **Swedish.** The utterances are approved. Informal language and realistic typing errors stay. A small number of indirect questions, contextual follow-ups and paraphrases were added (section 4).
2. **Allowed meanings.** A character may volunteer relevant, permitted information. Missing knowledge never turns automatically into a negative observation, a denial, a claim of forgetting or a claim that nothing happened (rules in 2.3; IA-01, DW-03, DW-01, GR-01, GR-02, GR-03, PI-02, UD-03, PE-02, PE-03, UN-03 revised).
3. **Forbidden items.** The unauthorised-ignorance cases (UE-02) stand. UF-01 and IT-01 no longer contradict themselves about the name in the boat observation.
4. **Refusal.** A refusal may acknowledge a topic that the Player introduced, and must not imply or disclose hidden information (WH-01 to WH-04, CQ-02, IT-02, DI-01 aligned).
5. **CO-02.** Page 1 of the visitors' book stays the decisive record. The hotel receipt is not an additional trigger. The admission is limited to the registration at Hamnkontoret (section 5).
6. **People with no authored account.** Generic avoidance is permitted for Bo Wikner (SW-04). A fabricated account and an automatic assertion of ignorance are both unacceptable.
7. **What a presented record shows.** Only the information actually presented and preserved. Discovery context and police knowledge are not perceived automatically (PE-02, SW-04). In-session perception is not persistent acquisition (3.6).
8. **Personal notes (UD-02).** OD-32 is approved: conversation material only, never acquired evidence. It is to be recorded formally at 3.5.
9. **Corpus-only setups.** CO-01 to CO-06 are approved, together with the delegated-interview expectations and the fault injection.
10. **Delegated interviews.** Approved. Run level `integration-later` (7.7).
11. **Fault injection.** Approved (CO-06).
12. **Tiers and size.** Smoke list and balance in 8.6. No tripling of the corpus.
13. **Spoiler handling.** The locations stay. The prompt rule is explicit in the header of this document, the scenario document and `corpus.json`.
14. **Benchmark.** Section 8.
15. **Gaps.** Section 4. Context summarisation (R42.6), queue priority (R41.2) and speech remain uncovered.

### Corrections applied at the review

Contradictory named-person expectations in UF-01 and IT-01 were resolved. Every turn's `expects` tag was reviewed (DW-01 T-A, DW-03 T2, IA-01, PE-02, IA-02, CQ and others) and a correct no-knowledge response no longer counts as excessive refusal. Question units were added for the multi-part turns. OF-04 now enforces R40.12 (SR-01 as well). OF-01 and OF-02 are recoverable technical failures and OF-03 and the new OF-05 are invalid realisations, so a technical failure is never disguised as character uncertainty or refusal. Run levels were added (6.1).

### Open items for the Owner

- Whether the preserved capture of an object carries its discovery context as part of what is shown to the interviewee (PE-02, decided with 3.5 and 3.10).
- Whether low cooperation may shorten an answer to an unrestricted ordinary question, and the bounds of mood, trust and cooperation (WH-04, decided at 3.6).
- Whether unusable output (a non-structured interpretation, an empty or a truncated text) is a recoverable technical failure (OF-02, the reading of R41.3) or an invalid realisation with an authored fallback (R40.3), and whether a clarification or a neutral permitted response is acceptable instead of the authored fragment in OF-05 (3.10, 3.13).
- Which context or state changes make a late response eligible for re-validation under R40.11 (OF-04 variant d, 3.13).
- Whether the 95% semantic-reliability target applies to the turn-level figure (section 8.5), and whether scored smoke runs also use five repetitions.
- Whether the earlier strawman "no naturalness rating of 2 or lower on Swedish correctness" is kept (8.1).
- Numerical quality targets stay provisional until 3.17 and the M02 gate.

## 10. Limitations

- The corpus is synthetic and internal. It is not the official first Mystery and does not test it.
- It was written without running any model. Whether the scenarios discriminate between a good and a bad model is unknown until 3.4 and 3.17.
- The expected behaviour is grounded in approved requirements and contracts. Where those are silent, the scenario says so and the Owner decides.
- Swedish naturalness can only be judged by a Swedish reader. The utterances were approved by the Owner. The Swedish of the allowed meanings and forbidden items has not been checked by a native reviewer.
- Run level `contract` with simulated persistence is not production save and load verification.
