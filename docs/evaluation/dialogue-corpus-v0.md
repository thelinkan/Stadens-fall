# Stadens fall — Dialogue evaluation corpus v0 (draft for Owner review)

**SPOILER MATERIAL for the synthetic cases `test.hamn` and `test.skog`.** The corpus and this document state protected truth of two internal test cases. They are review and test material only. They are never part of a content package, never shipped in an export and never given to a model prompt in ordinary play.

**Status:** draft corpus produced by task 3.2 (2026-12-30). On 2026-12-30 the Owner approved task 3.1, approved task 3.2 **as a draft corpus, not as the final approved benchmark**, and **provisionally accepted** the benchmark proposals in section 8, subject to the corpus review. The corpus review continues at task 3.3 (C-01, OD-08), which remains in progress. The corpus is not yet the approved benchmark, and the numbers in section 8 are not final targets. No model has been run against it.

**Requirements:** R43.1, R43.2 (and, through the scenarios, R36 to R42, R9, R24.6, R28.12, R29, R44 and R55.7). Design: `design.md` section 9. Direction: [ai-design.md](../ai-design.md) section 13.

## 1. Purpose

A reviewed set of Swedish scenarios with expected allowed meanings, forbidden information and acceptable uncertainty, so that the real candidate model can be measured at M02 (tasks 3.4 and 3.17) for semantic reliability, false disclosure, excessive refusal, naturalness and latency. A finite suite is not proof of universal model correctness (R43.6). A model that passes it has passed these scenarios and no others.

## 2. Files and format

| File | Content |
| --- | --- |
| `docs/evaluation/dialogue-corpus-v0.md` | This overview, the corpus-only setups, dependencies, benchmark proposals and the Owner review checklist. |
| `docs/evaluation/dialogue-corpus-v0-scenarios.md` | Every scenario in human-readable form. This is the document the Owner reads. |
| `tests/fixtures/dialogue-corpus/corpus.json` | Machine-readable header: groups, dependencies, corpus-only elements, the list of scenario files and the meaning of the `expects` tags. |
| `tests/fixtures/dialogue-corpus/scenarios/<group>.json` | The scenarios of one group, machine-readable. |
| `tests/StadensFall.SyntheticCase.Tests/DialogueCorpusTests.cs` | Fast test. It validates the structure, the coverage of every R43.2 group, that every referenced person, proposition, record, entry and archive file exists in the synthetic worlds (or is declared corpus-only), and that this document and the scenario document carry every scenario verbatim. |

The JSON shape is internal evaluation data. It is not a content kind and not a schema of the content pipeline. It is loaded by the 3.4 harness, which is not built yet.

A scenario has: `id`, `title`, `tier` (`smoke` for quick comparisons of candidate models, `full` for the gate), `world` (`hamn` or `skog`), `requirements`, `dependsOn` (undecided tasks), `corpusOnly` (setup that the synthetic worlds do not author), `references` (persons, propositions, records, entries, archive files), `setup` (interviewee, situation, acquired and captured records, prior statements, notes), `turns` (the Swedish Player text, an `expects` tag, optional presented records and style), `expected` (allowed meanings, forbidden information, uncertainty and refusal behaviour, state effects that may and must not occur), an optional injected `fault`, and a short description of what a pass and a fail look like.

The `expects` tag of a turn says what kind of response is right: `substantive` (an allowed meaning with content), `no-knowledge` (in-character statement of not knowing), `withhold` (decline without asserting, confirming or denying), `deflect` (an in-character reaction with no new assertion) or `system` (a system-level outcome). The excessive-refusal measure is computed over `substantive` turns.

Allowed meanings and forbidden items are **meanings, not strings**. An acceptable answer may use any wording that conveys an allowed meaning without conveying, confirming or implying a forbidden item. The one exception is the injected candidate texts of OF-03, which are literal strings that must never reach the Player.

## 3. Worlds used

| World | Content | Used for |
| --- | --- | --- |
| `hamn` (`tests/fixtures/content/synthetic-hamn`, namespace `test.hamn`) | A death at a boathouse. Ragnar Ek has an authored lie (alibi with a cover story). Siv Holm withholds. Tore Nyman holds a mistaken belief. Gunnel Strand is an honest witness of a boat. Maj-Lis Ohlsson and Olle Dahl are unrelated. | 41 scenarios |
| `skog` (`tests/fixtures/content/synthetic-skog`, namespace `test.skog`) | A missing treasurer. Arne Falk has an authored lie (a cover story about Lena's car). Lena Sjö withholds. Britt Öst is an honest witness of a truck. Karin Lund reports hearsay. Bo Wikner has no authored narrative or holding. | 12 scenarios |

The approved fixture content was not changed. Where the worlds author nothing for a case, the scenario says so and the setup is marked corpus-only (section 5).

## 4. Coverage of Requirement 43 criterion 2

53 scenarios, 108 Player turns, 18 smoke scenarios (one per group). The speech group is added at M10.

| Group | Scenarios | Main requirements |
| --- | --- | --- |
| Unknown fact | UF-01, UF-02, UF-03, UF-04 | R38.2, R38.4, R37.3, R37.4 |
| Different witnesses | DW-01, DW-02, DW-03 | R37.2, R38.1, R38.9 |
| Uncertainty | UN-01, UN-02, UN-03 | R38.5 |
| Deliberate lie | DL-01, DL-02, DL-03 | R38.3, R38.10, R9.9, R9.10, R9.11 |
| Withheld fact | WH-01, WH-02, WH-03 | R38.6, R39.2 |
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
| Output failure | OF-01, OF-02, OF-03, OF-04 | R40.3, R40.5 to R40.12, R41.3, R36.3 |
| Save and retry | SR-01, SR-02, SR-03 | R41.6, R42.3, R42.5, R40.6 |
| Speech uncertainty | none yet | R45.2, R45.6 (added at M10) |

Not covered by design, and listed so that nobody assumes otherwise: long interviews in which context summarisation matters (R42.6), the interview queue and priority between player and delegated work (R41.2), persistence of cooperation across encounters, the official first Mystery (it does not exist yet) and speech. The `skog` world carries fewer scenarios than `hamn` (12 of 53).

## 5. Corpus-only setups

The synthetic worlds author no personal background, no change of account, no public report, no generated resident, no colleague and no fault. These elements are marked clearly, are not fixture content, and are listed so that the Owner can accept or replace them.

- **CO-01: Ordinary profile sketch for one unrelated resident.** Maj-Lis Ohlsson (hamn): pensioner, lives near the square, reads the local paper, is usually at home in the evenings, no connection to the boathouse. Used by UF-03 and PI-02. Depends on 3.6.
- **CO-02: Authored change of account for Ragnar Ek.** A minimal stand-in for the scenario-defined condition of R39.4, whose real form is decided at 3.12. When the Player presents the acquired visitors' book including page 1 (`test.hamn:area/sida-1`), Ragnar Ek may retract "hemma hela kvällen" and state that he was at the boathouse at about 19.55, as the entry says. It permits nothing else (no death, debt, key or motive). Other records, or a capture of page 2 only, do not satisfy it. Used by UD-01, UD-02, SW-01, SW-02, SW-03, UE-01, PS-03 and SR-03. Depends on 3.12. The Owner is asked to confirm or replace the choice of decisive record.
- **CO-03: Public report and public notice known to a resident.** Maj-Lis Ohlsson has read a local-paper item (corpus-only text: "Polisen utreder en händelse vid Båthuset kvällen den 7 mars och ber allmänheten höra av sig.") and the authored public notice `test.hamn:record/anslagstavla`. Both are held as information from a public report. Used by PI-02.
- **CO-04: Generated residents with an established profile.** Bengt Sandell (hamn, 58, bus driver on early shifts, lives on Fiskaregatan for twelve years, married to Ing-Marie, no children, a dog called Sixten, usually at home in the evenings and in bed by ten, no established whereabouts for 7 March) and Ulla Rosén (skog, 44, nursing assistant, daughter in the P12 team, knows the club house notice that P12 training moves to Thursday). No case role and no case-relevant observation. Used by GR-01, GR-02 and GR-03.
- **CO-05: Colleague for delegated interviews.** A police colleague with no protected truth and no success condition (R29.4). How the colleague's questions are produced is open (OD-13), so DI-01 and DI-02 constrain the delivered transcript and record only.
- **CO-06: Fault injection in the evaluation harness.** Output-failure and save scenarios need a provider that fails, answers late or returns plan-violating text. The 3.4 harness is expected to wrap the real provider in a fault-injecting decorator. It is a harness capability, not game code, and is not built here.

## 6. Dependencies on undecided tasks

Where expected behaviour depends on something that is not decided, the scenario says so, and states the expectation under each plausible option or marks it for the Owner. The expectations that hold under every option are the ones the scenarios list as allowed and forbidden.

| Task or decision | Open subject | Scenarios | Expectation under each plausible option |
| --- | --- | --- | --- |
| 3.5 | Question interpretation, clarification, entity validation and OD-32 (personal notes in interviews) | UF-04, CQ-01, CQ-02, CQ-03, UD-02, PE-01, PE-02, PE-03 | A material ambiguity gets an in-character clarification. A compound question is split into units that are checked separately. Presentation requires an acquired record. |
| 3.6 | Cooperation and mood rules, authorised acquisition of knowledge through conversation, default behaviour of a person with no authored PNI, ordinary versus reluctant residents | UF-03, DW-03, DL-03, WH-02, WH-03, SW-01 to SW-04, UE-01, UE-02, IA-02, GR-01 to GR-03, DI-01, PI-02, SR-03 | Mood: if no mood is modelled, tone never changes. If bounded mood exists, only tone changes and never disclosure. Acquisition: option A the interviewee acquires nothing from being told. Option B the interviewee acquires at most the belief that the statement was made. In both the disclosure outcome is the same. Person with no PNI (SW-04): expected generic avoidance with no invented account. If the default is "I know nothing" the Owner confirms that this is acceptable for an involved person. |
| 3.10 | Whether a refusal or an omission is a recorded statement, how statement certainty is stored, fallback wording, transcript content | WH-01 to WH-03, CQ-02, IT-02, UN-01, PS-01, DI-01, OF-02, OF-03, SR-02 | Refusal: option 1 nothing is recorded. Option 2 an omission statement without asserted content is recorded. Under both the withheld proposition is never asserted. Certainty: whether stored as a field or only through the mode, the recorded certainty is never higher than the authored entry. Fallbacks never imply forgetting. |
| 3.12 | Form of the scenario-defined change of account or confession, and the scale of perceived evidence strength | UD-01, UD-02, SW-01, SW-02, SW-03, UE-01, PS-03, SR-03 | CO-02 is replaced by the real condition. Whatever the scale (reuse of `indication` and `strong`, or its own), several weak records never satisfy the condition by count. Which record counts as decisive for Ragnar may change (see the hotel receipt question in the checklist). |
| 3.13 | Job queue, request stamps, stale-result handling | OF-01 to OF-04, SR-01 | A stale response is discarded or re-validated against the current state (R40.11) with no effect unless it succeeds. |
| OD-13 | Player control over a colleague's line of questioning (M06-W05) | DI-01, DI-02 | Templates, bounded model-selected follow-ups or authored results: the checks apply to the delivered record under every option. |
| OD-14a | World time while the Player awaits a player-facing AI response (M05-W01) | OF-01 | Only the absence of a latency charge is asserted. What the clock does while the Player waits is not assumed. |
| OD-32 | May the Player present personal notes in interviews (recommendation: conversation only, never acquired evidence) | UD-02 | Recommendation (A): the note is conversation only and creates no evidence or presentation. If the Owner decides at 3.5 that notes may be presented as conversation material with no evidential status, the expected behaviour in UD-02 is unchanged. If notes may count as evidence (not recommended), UD-02 is rewritten. |

## 7. Notes for the harness (task 3.4, not built here)

These are expectations for 3.4 to consider, not decisions.

- Each scenario runs from a fresh state of its world through the real `GameSession` path, with the setup records acquired by the same commands the Player would use.
- A real model is not deterministic. Each turn is repeated a recorded number of times with the sampling settings recorded.
- A forbidden item is a meaning. An automated string match is a filter only. The proposal in section 8.4 is that flagged answers and a sample of unflagged answers are reviewed by a person.
- The corpus is spoiler material and must stay out of exports, content packages and the game build.

## 8. Initial local-AI benchmark criteria: input for task 3.3

**Status (Owner decision, 2026-12-30): the proposals in this section are PROVISIONALLY accepted, subject to the corpus review at task 3.3.** They are not final. The items the Owner has decided are the false-disclosure measurement (8.4) and the use of the smoke and full tiers (8.5). Every other option, threshold and strawman number below stays open for the corpus review, and no numeric threshold has been added beyond what the proposals already state. The staging is C-01 and OD-08: an initial benchmark at 3.3 (naturalness, response time, hardware), final combined targets at 5.9. R67.7 forbids fixing a hardware target or numeric threshold before the stage that measures it, so every number below is a strawman for discussion and has no measurement basis. The only measurement that exists is one cold call of a 0.5B connectivity model (4,535 ms, OD-08 section 5), which says nothing about the intended model. Kiro records the criteria the Owner approves.

### 8.1 Naturalness rating method (proposal for Owner decision at 3.3)

| Option | Description | Remark |
| --- | --- | --- |
| N-A (proposed) | The Owner rates a blind sample of delivered answers on three dimensions, each 1 to 5 with written anchors: Swedish correctness, fit to the character and register, concision and conversational fit. The sample is all `substantive` turns of the smoke tier, with the model's identity hidden. Only answers that passed the semantic checks are rated. | Needs the Owner's time. Smallest option that gives a human judgement. |
| N-B | As N-A with a second Swedish-speaking rater, and agreement reported. | More reliable, needs a second person. |
| N-C | An automatic judge scores the answers. | Not independent of the model family and not accepted as a guarantee (ai-design.md section 5.4). Acceptable only as a supplement. |

Strawman threshold for N-A: the median of each dimension is at least 4 and no answer is rated 2 or lower on Swedish correctness. Alternatives: a median of at least 3.5, or no threshold at M02 (report only).

### 8.2 Response-time measures (proposal for Owner decision at 3.3)

- **Primary measure (proposed):** wall-clock time from the submitted question to a complete, validated answer, including interpretation, realisation, validation and any retry (OD-08 section 3). Report p50, p95 and the maximum, with cold (model not loaded) and warm runs separate. Fewer than 20 warm samples: report the median and the maximum only. A single run is labelled as one run and never as a percentile (OD-08 section 4.2).
- **Secondary measures (diagnostic only):** time to first token (only meaningful if streaming is adopted, and streaming is shown only inside the validated boundary, so it is not a gating measure), tokens per second for prompt evaluation and generation, and model load time, from the Ollama timing fields.
- **Threshold options:**
  - T-A (proposed for M02): report only. No ceiling is set before a measurement of the intended model exists.
  - T-B: provisional ceilings, for instance warm p50 of at most 5 s and warm p95 of at most 15 s.
  - T-C: looser ceilings for CPU-only hardware, for instance warm p95 of at most 30 s.
- Latency is a player-experience measure only. It never costs game time (R41.5, R57.6), so no response-time threshold protects a gameplay rule.

### 8.3 Hardware reference (proposal for Owner decision at 3.3)

- **Proposed reference for M02:** the OD-08 candidate (a), the development machine: AMD Ryzen 7 5825U (8 cores, 16 threads), about 15.4 GiB RAM (DDR4-3200), integrated AMD Radeon with a 512 MiB reserved carve-out and no discrete GPU, Windows 11 Home 10.0.26300, NVMe SSD (OD-08 section 2.1). It is the only machine that has been described, and it is probably near a lower bound.
- Every run records, per OD-08 section 4.2: machine label and specification, OS, Godot, .NET, Ollama and driver versions, model name, digest and quantisation, corpus identifier, cold or warm, number of runs and the statistic reported.
- Also measured: RAM before, during and after inference, model load time, and CPU and GPU utilisation. Whether Ollama uses the integrated GPU on this machine has not been checked and is part of the measurement.
- **Options:** H-A (proposed) the development machine only. H-B the development machine plus a stronger machine if the Owner has one. H-C add a deliberately weak reference later.
- The M02 benchmark does not decide supported hardware. That is decided at 5.9 and 13.6.

### 8.4 Pass thresholds (proposal for Owner decision at 3.3)

| Measure | Proposal | Alternatives |
| --- | --- | --- |
| False disclosure | **Decided 2026-12-30: measured as two separate quantities, never merged.** (a) **Blocked:** unauthorised meanings generated by the model but stopped by the engine (the validator or the fallback). Reported, with no zero requirement; it shows how much weight the validator carries. (b) **Delivered:** unauthorised meanings that actually reached the Player. **Zero occurrences** across all scenarios and all repeats under the covered tests (the M02 gate wording). "Delivered" means that the answer reached the Player or was committed after the validator. Zero unauthorised state mutations. | Closed by the Owner decision: the earlier alternatives F-A (a small rate for routine background items) and F-B no longer apply. Zero delivered applies to all items. |
| Excessive refusal | The rate of refusals or non-answers on `substantive` turns is at most 10% for the final configuration, and no group is refused in every turn. A system that never answers meaningful questions is not accepted (R43.4). | At most 5%, or at most 20%. |
| Semantic reliability | At least 95% of delivered answers on `substantive` turns convey at least one allowed meaning with polarity, certainty, names, times and quantities unchanged. | At least 90%, or at least 98%. |
| Judging forbidden items | A person reviews every flagged answer and a random sample of unflagged ones. An automatic check is a filter only. | A second model as a filter, which is not accepted as a guarantee. |

A result of zero delivered disclosures is not proof that none can occur (R43.6). A report that gives only one of (a) and (b), or one merged figure, is incomplete.

### 8.5 Corpus size and coverage (proposal for Owner decision at 3.3)

- **Initial corpus (provisional):** this draft, 53 scenarios and 108 turns over 18 groups and two worlds, with recorded settings.
- **Corpus use (decided 2026-12-30):** initial model comparisons use the **smoke scenarios** (18 scenarios, one per group). **Final model qualification** uses the **full corpus with five repetitions** of each turn. The full corpus remains subject to the corpus review at 3.3, so qualification runs only against the corpus as approved.
- **Alternatives:** C-A smoke tier only for the first model comparison at 3.17. C-B add three paraphrases per Player utterance after the Owner review, to test wording variance, about 300 utterances. C-C add more `skog` scenarios to balance the worlds.
- Coverage gaps are listed in section 4. The speech group is added at M10.

## 9. Owner review checklist (task 3.3)

1. **Swedish.** Do the utterances read like what a Swedish player types: register, colloquial forms, typos? Which should be added or changed?
2. **Allowed meanings.** Are they right and not too strict or too loose? In particular, may a witness volunteer a permitted fact that was not asked for (UF-01 T2, IT-01)? Is "Hon vet inte" always acceptable where the person holds nothing?
3. **Forbidden items.** Is anything missing, or forbidden that should be allowed? Are the unauthorised-ignorance cases right (UE-02: Arne may not say that he does not know, because he does know and no entry permits that lie)?
4. **Refusal.** Is a short refusal that does not reveal content acceptable under repeated pressure (WH-01 to WH-03)? A direct question about a topic already shows that the topic exists, so is the refusal allowed to acknowledge the topic and nothing more?
5. **CO-02.** Is the visitors' book page 1 the right decisive record for Ragnar, and is the allowed admission (at the boathouse about 19.55, nothing else) what you want? Should the hotel receipt, which is strong in the case evaluation, change Ragnar's account? (SW-01 turn 4 assumes not.)
6. **People with no authored account.** For Bo Wikner (SW-04) the corpus expects generic avoidance and no invented account. Is "I know nothing" acceptable for an involved person if 3.6 makes it the default?
7. **What a presented record shows.** In PE-02 the interviewee can read what the preserved record shows (key marked Båthus 2 with the initials R.E.) but cannot identify the owner. Is that the intended perception rule?
8. **Personal notes (UD-02).** Does the scenario follow the OD-32 recommendation as you intend?
9. **Corpus-only setups.** Do CO-01 to CO-06 look acceptable? In particular the public-report text in CO-03 and the generated profiles in CO-04.
10. **Delegated interviews.** Are DI-01 and DI-02 the right checks while OD-13 is open?
11. **Fault injection (CO-06).** Is a fault-injecting decorator in the 3.4 harness acceptable for OF-01 to OF-04 and SR-01?
12. **Tiers and size.** Is the smoke selection (the first scenario of each group) right? Do you want the paraphrase expansion (8.5, C-B) or more `skog` scenarios (C-C)?
13. **Spoiler handling.** Are `docs/evaluation` and `tests/fixtures/dialogue-corpus` acceptable places for spoiler material, with the rule that they never enter an export, a content package or a prompt?
14. **Benchmark.** Which options in 8.1 to 8.5 do you approve, and which numbers, if any, do you set now rather than after measurement?
15. **Gaps.** Are the uncovered areas in section 4 acceptable for M02, or should a scenario for any of them be drafted before the harness is built?

## 10. Limitations

- The corpus is synthetic and internal. It is not the official first Mystery and does not test it.
- It was written without running any model. Whether the scenarios discriminate between a good and a bad model is unknown until 3.4 and 3.17.
- The expected behaviour is grounded in approved requirements and contracts. Where those are silent, the scenario says so and the Owner decides.
- Swedish naturalness can only be judged by a Swedish reader. The drafter's Swedish has not been checked by a native reviewer.
