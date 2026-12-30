# OD-09: Evidence-sufficiency representation (strength, combinations, contradictions, counter-evidence)

**Status:** Approved by the Owner 2026-12-30 (task 2.27 [M01-W04]); follow-up decisions on the implementation of tasks 2.27 to 2.30 are recorded in section 14. Alternative A (authored qualitative combinations) is approved with the fourteen Owner decisions in section 1. **Where a decision differs from the original proposal, the decision governs**, and the superseded proposal text is marked "Superseded" in place and kept as historical record. Requirements: R31.1 to R31.14 (R31.13 asks for this record), R32.1, R32.2, R39.7; OD-09. Multiple perpetrators stay out of scope (OD-28, M14-W06).
**Scope of this record:** a decision record only. It changes no code. The contract consequences are recorded in `docs/content-contracts.md` section 3.12, `requirements.md` (R31 and R32, amended in place with dated Owner notes, IDs unchanged), `design.md` (section 8 Case_Evaluator, Property 11, Property 38, OD-09 rows) and `tasks.md` (2.28, 2.29, 2.30 and later tasks). Task 2.28 implements it and needs no further decision, except the items in section 12.
**Sources read:** R31, R32, R39, R25, R28; design section 2 (relations), section 8 (Case_Evaluator contract, counter-evidence), Property 11 and Property 38, open-decisions row OD-09; content-contracts 3.8 to 3.11; investigation-design 11.1 to 11.4, 12; domain-model 6.1 to 6.3; ai-design 4.4; roadmap M01-W04; Core types `AcquiredRecord`, `RecordPayload`, `Proposition`, `InformationRelation`, `RelationKind`, `Certainty`.

## 0. Summary of the approved model

The case against the perpetrator is represented as **authored, qualitative combinations of required propositions**, each requirement carrying a **minimum support strength** from a scale of two words, `indication` and `strong`. Authored **evidence items** (what a source or an acquisition establishes) relate to propositions with a polarity (`supports`, `contradicts`, `qualifies`) and a strength. The engine never infers a relation, never sums or counts, and never shows a score or a strength level. **Supplementation** is reached through explicitly authored supplementation combinations that may apply to any suspect, so it is not a correctness oracle. **Counter-evidence** is authored: `weaken` lowers the applicable support or prevents named combinations from being sufficient, `defeat` prevents a successful submission. Effects are deterministic, order-independent, set-valued and non-positive by construction. **Corroboration** and **source dependency** are explicit qualitative authoring (independence is judged on the underlying root origin, with declared derivation). Duplicate copies of identical information neither strengthen nor weaken the evaluation. The perpetrator, the evidence mappings, the combinations and the counter-evidence rules are protected scenario data under a protected entry point, never engine logic. An invalid submission (no suspect, or more than one) is a command rejection that mutates nothing. `Evaluate` returns only `Successful`, `SupplementationRequested` or `Rejected`.

## 1. Owner decisions (2026-12-30)

Recorded in substance verbatim. They are binding and override the proposal's recommendations wherever they differ.

1. **Supplementation and suspect correctness.** A supplementation request must not confirm that the submitted suspect is correct. Both correct and incorrect suspects may receive supplementation requests, depending on the submitted material and authored rules. Internal evaluation may distinguish suspect correctness, but player-facing feedback must not provide a hidden-correctness oracle. Success still requires the correct suspect and sufficient submitted evidence. *(Supersedes the proposal's question 1 recommendation (a).)*
2. **Near sufficiency.** Authors may explicitly define combinations that justify supplementation. Near sufficiency is not calculated from missing-item counts, percentages, numerical distance or hidden scores. *(Replaces the `near` subsets of the proposal by authored supplementation combinations that are not tied to the correct suspect.)*
3. **Strength levels.** Two qualitative levels initially: `indication` and `strong` (strong support). Absence of support is not an evidence item or an additional authored strength level. Several weak indications must not automatically become strong support merely through their number. Strength classifications remain internal. *(Renames `direct` to `strong`.)*
4. **Corroboration.** Explicitly authored corroboration requirements through independent sources are allowed. Corroboration is a qualitative relationship, not an item-count threshold.
5. **Source dependency.** Authors may declare dependent sources and derived information (for example an archive summary that repeats an earlier interview is not independent confirmation of that interview). The underlying origin of relevant information is tracked, including derivation where applicable. Multiple records from the same underlying source must not multiply its support. Distinct information items obtained from the same source must not be discarded merely because they share an origin. *(Extends Owner decision 5 of 2026-12-30 on independent support, recorded at task 2.28, from "same archive identity or original source" to the root origin with declared derivation.)*
6. **Item origins.** The extensible origin model is approved. Typed origins are introduced when interview statements, examination results and other acquisition forms are implemented, preserving their captured content and provenance.
7. **Acquisition methods and partial captures.** The information items in an acquired record must correspond to what was actually captured, copied, received, observed or established by that acquisition. A partial photograph must not acquire uncaptured material. Securing a physical object must not automatically acquire examination results that have not yet been produced.
8. **Counter-evidence effects.** Authored qualitative effects, not a universal numerical or one-step deduction rule. `weaken` may lower the applicable support or prevent a particular combination from being sufficient. Other genuinely sufficient alternatives may remain available. `defeat` keeps the approved meaning: an applicable defeat rule prevents a successful submission. Effects are deterministic, order-independent and non-positive. Multiple copies of the same contradicting information do not multiply its effect.
9. **Edge outcomes.** An incorrect suspect cannot produce Success. Rejection and supplementation are non-terminal. Zero suspects or more than one suspect are invalid submissions under the current single-perpetrator policy, without mutating case state. The suspect-list representation stays for future OD-28 support. `Continue` is not required as an evaluator result. Deadline closure and `ClosedFailed` belong to the case lifecycle, not the evidence evaluator.
10. **Protected perpetrator and scenario rules.** For M01, a minimal protected scenario-rule content model is defined, sufficient for the synthetic cases. The correct suspect, evidence mappings, sufficient combinations and counter-evidence rules are scenario data, not hardcoded engine logic. The full protected-truth and Case 1 authoring model remains in M07.
11. **Feedback and hints.** Qualitative authored feedback may explain what the submitted material establishes, its limitations and contradictions. It must not reveal undiscovered evidence, required hidden combinations, locations of missing clues, the perpetrator or the correctness of a suspicion. Feedback uses only authorised meaning grounded in the submission. It exposes no internal strength levels or progress scores.
12. **Qualifies.** `qualifies` preserves qualifications, uncertainty and limitations of an assertion. It does not automatically establish truth, strengthen support or act as counter-evidence. Any effect on sufficiency must be explicitly authored.
13. **Counter-evidence triggers.** Triggers support item-origin patterns and proposition patterns, with explicit polarity, applicability and target. Only genuinely submitted information may trigger them. Counter-evidence is never inferred from hidden truth or unsubmitted records.
14. **Same-source invariant.** Documented explicitly within the existing Properties 11 and 38, with corresponding property tests (written at 2.29 and 2.30). A duplicate copy of identical information neither strengthens nor weakens the evaluation further. Acquiring genuinely additional information from the same source may still matter. No separate numbered design property.

## 2. Mapping from submitted records to information items and propositions (R31.14, R9.5, R9.6; decisions 6, 7, 10)

**Problem.** `AcquiredRecord` is an immutable snapshot with a text payload, an original source, an optional archive identity and an optional capture area. It has no list of information items and must not carry a relevance label (R7.1, R9.6, domain model section 1). `InformationRelation` (Core) already relates an item to a proposition (`Supports`, `Contradicts`, `Qualifies`), but only `Statement` and `Observation` items have an id factory, and the relation has no strength.

**Approved model.**

1. **Evidence item (authored, protected).** A content form `evidence_item` describes one piece of information that an origin establishes: an `origin`, an optional `area`, optional `derived_from` (section 5), and a list of authored `relations` to propositions. It is a statement about what the item establishes, so it is protected mystery truth (D14), is never part of a record or of any Journal or record projection and is never shown to the Player.
2. **Typed origins (decision 6).** The origin model is an extensible, closed set of typed origins. At M01 two are defined: `source` (an evidence source entity) and `archive_entry`. Further typed origins are introduced by the task that implements their acquisition form, each preserving captured content and provenance: interview statements (`statement`, task 7.2 and the dialogue tasks), examination and analysis results (`examination_result`, M06), and any later acquisition form. Until its form exists a validator rejects an origin kind that is not yet defined. Authors never use a kind that the engine cannot yet acquire. Whether a statement is a lie is part of the statement layer, and an assertion is not a support relation: a statement supports the proposition it asserts only if an evidence item authored for it says so.
3. **Containment follows what was captured (decision 7).** A record contains an item only when the item belongs to what that acquisition actually captured, copied, received, observed or established. A partial capture contains only the items of its captured area, so a partial photograph never acquires uncaptured material. A record with no capture area (a whole-source capture) contains the items of its origin that have no area or any area of that source. An item whose origin is an examination result is contained only in a record that the examination produced, so securing a physical object contains none of its not-yet-produced examination results. Containment is a pure function of the record snapshot (its origin, archive identity, capture area and producing acquisition) and the locked content. It never depends on a later content revision (the active `ContentLock` decides) and never on acquired records outside the submission.
4. **Per-item assessment.** The evaluator works on the set of **distinct items** contained in the submitted records. Each item is assessed separately, so a mixed record is legitimate: its supporting items support, its contradicting items contradict, and neither affects the other (R31.14). An item cannot both support and contradict the same proposition, as in `InformationRelations.Add`. An item that several submitted records contain (a photograph and a copy of one source, a repeated archive acquisition) is **one** item, so duplicate copies of identical information are one input (decision 14).
5. **No relevance leakage.** The Player-facing projection of a record is unchanged. The evaluator reads the item relations only inside the Case_Evaluator. Records of irrelevant or misleading sources have items with no relation, or relations to propositions that no combination uses. The absence of an item or relation is not evidence for anything (domain model 6.3), and absence of support is neither an item nor a strength level (decision 3).

*Superseded:* the proposal said an item is contained when its origin equals the record's archive identity or original source and its area matches, with all origin kinds beyond `source` and `archive_entry` left open. Decisions 6 and 7 replace this with the typed-origin model and the capture-based containment above.

## 3. Qualitative strength (R31.2, R31.5, R39.7; decision 3)

- Strength is an **ordered qualitative scale of two words**: `indication` < `strong`. Stored as words, never as numbers. A `Certainty`-like enum of Core (`Low` to `Certain`) is deliberately not reused: it describes a person's held certainty, not what an item establishes. A further level may be added only by a new Owner decision.
- **Where it lives.** Strength is a member of each authored item relation (`item → proposition`, polarity `supports`, `contradicts` or `qualifies`) and of each requirement (`min_strength`). It is not on the record, the proposition or the combination. The same item can support one proposition strongly and another only as an indication.
- **No arithmetic.** Strengths are compared only by the order (`>=`). They are never added, averaged, multiplied or counted. Two or more `indication` items never make a `strong` one (decision 3). There is no numeric member anywhere in the schema (the closed schema rejects `weight`, `score`, `count`, `threshold`).
- **Never shown.** Strength is protected content and internal (decision 3). It never appears in a Player view, a feedback text or a progress indicator (R31.5, R39.7).

*Superseded:* the proposal's name `direct` is replaced by `strong`, and its question 3 (two or three levels) is answered: two.

## 4. Author-defined sufficient combinations and supplementation combinations (R31.3, R31.4, R31.5; decisions 1, 2, 10)

One `case_evaluation` definition per mystery (protected) holds the evaluation rules of a single perpetrator:

- `suspect`: the person who is the culpable person. For M01 this is the protected perpetrator datum (decision 10). When the full mystery truth kind exists (M07) the validator checks consistency with it and the owner of the datum is decided then.
- `combinations`: a list of **sufficient combinations**. Each has an `id` and `requires`, a list of **requirements**. A requirement has an `id`, a `proposition`, and a `min_strength`. It is **satisfied** when at least one contained, distinct, supporting item for that proposition has strength `>= min_strength`. A combination is **sufficient** when all its requirements are satisfied and its corroboration constraints (section 5) hold.
- `supplementation`: a list of authored **supplementation combinations**. Each has an `id`, `requires` (requirements as above) and an optional `suspects` (a set of person references to which it applies; absent means it applies to **any submitted suspect**). A supplementation combination is **satisfied** by the same evaluation as a sufficient combination. Nothing is derived from missing items, percentages or distance (decision 2).
- **Any-combination acceptance (R31.4).** The submission is sufficient when **at least one** sufficient combination is sufficient after counter-evidence. No other record is required, so no requirement to submit every clue or reconstruct the crime.
- **Not a count (R31.5).** The number of items, records or sources never enters the decision. Adding records that complete no combination cannot turn a non-successful outcome into success.
- **Suspect binding (R31.3, R31.6).** `Successful` requires both that the submitted suspect equals the authored `suspect` and that a sufficient combination survives counter-evidence. A correct suspect without a sufficient combination in the submission is never `Successful`, even if the Player's other acquired records would complete one (R31.9). An incorrect suspect is never `Successful`.
- **Outcome.** `Successful` as above. Otherwise `SupplementationRequested` when a supplementation combination applicable to the submitted suspect is satisfied after counter-evidence. Otherwise `Rejected`. Both are non-terminal (decision 9).
- **No correctness oracle (decision 1).** Because a supplementation combination applies to any suspect unless the author scopes it, a Player cannot infer from the outcome that the submitted suspect is right. The evaluator distinguishes suspect correctness internally only. The validator reports a `case_evaluation` whose supplementation combinations all apply only to the correct suspect (they would reveal correctness), see section 9.

*Superseded:* the proposal's `near` requirement subsets of a sufficient combination, and its question 1 recommendation (a) "accept the inference" that supplementation reveals the suspect is right. Both are replaced by the authored supplementation combinations above (decisions 1 and 2).

## 5. Independent support, corroboration and source dependency (Owner decision 5 of 2026-12-30 at task 2.28; decisions 4, 5, 14)

**Rule in force.** Records derived from the same original source are not independent supporting evidence. Several records of the same archive entry or the same original source count as one source of support, and never corroborate each other (carried forward from the earlier Owner decision, extended by decision 5 below).

**Root origin and declared derivation (decision 5).**

- The **root origins** of an item are (amended by follow-up decision 3, section 14, which replaces the original "in order" reading): the **union** of (1) the end of the declared **origin dependency** chain (`origin_dependency`: an origin that depends on another origin, for example an archive entry that summarises an interview) of the item's own origin, or the origin itself when it declares none (archive identity first, then the original source), and (2) the root origins of every item in the item's own `derived_from`. Chains and derivations are followed to their end, transitively through both mechanisms. Derivation and dependency are acyclic (a validator check). A record with no archive identity and no original source stands alone as its own root.
- Root origin is only what independence is judged on. It never removes an item: **distinct information items obtained from the same source stay distinct items** and each can satisfy its own requirement. Only repeated, identical information is collapsed (one item, however many records contain it, section 2.4), and two items with the same root origin cannot corroborate each other.
- An archive summary that repeats an earlier interview is authored with `origin_dependency` (or the summary item with `derived_from` the interview item). It is then **not independent confirmation** of that interview. A summary that adds genuinely new information is its own evidence item, and that item still counts.

**Corroboration (decision 4).** An optional requirement member `independent_of: [requirement ids of the same combination]` states that the item used for this requirement must have a root origin different from the root origin of the item used for each listed requirement. A combination with `independent_of` is sufficient only if an assignment of items exists that meets all requirements and independence constraints. There is no `count`, `at_least_n` or threshold member. Two requirements on one proposition that are `independent_of` each other express "two independent supports of this fact" without a number. The evaluator searches the (small) assignment deterministically, and the validator bounds the number of requirements per combination (the bound is set at 2.28 and recorded in contracts).

**Tested (decision 14).** Duplicate copies of identical information neither strengthen nor weaken the evaluation. A second distinct item from the same root origin may still satisfy a different requirement but never corroborates. Tests are written at 2.29 and 2.30 within Properties 11 and 38.

*Superseded:* the proposal's `SourceKey` collapse (archive identity, else original source, else record) as the only independence notion, and its question 5 recommendation (a) (no author-declared dependency). The `SourceKey` rule remains the default when nothing is declared.

## 6. Contradictions and counter-evidence relations (R31.2, R31.9, R31.11, R31.12, R31.14, C-20; decisions 8, 12, 13, 14)

**Distinct concepts.**

- A **contradicting item relation** (`item contradicts proposition`) is a fact about what an item establishes. It has **no effect on its own**. R31.12 forbids inferring an effect from the mere presence of a record.
- A **`qualifies` relation** preserves a qualification, uncertainty or limitation of an assertion (decision 12). It does not establish truth, strengthen support or act as counter-evidence. Its only automatic use is as source material for authored feedback about limitations (section 8). It affects sufficiency only through an explicit authored rule that names it.
- A **counter-evidence rule** is authored in `case_evaluation.counter_evidence` as `{ id, trigger, applies_to, target, effect }`.
  - **Trigger (decision 13).** Either a **proposition pattern** `{ proposition, polarity, min_strength? }` (some submitted, distinct item has that relation to that proposition with at least that strength) or an **item-origin pattern** `{ origin, polarity, proposition? }` (some submitted, distinct item of that typed origin, with that polarity and optionally for that proposition). `polarity` is explicit (`contradicts` or `qualifies`, never implied). Patterns may be combined in one trigger with all of them required, and **one and the same item must satisfy all of them** (follow-up decision 4, section 14). A missing `applies_to` means any suspect. A trigger reads only items contained in the submitted records. It never reads the hidden truth, the proposition's objective status or an unsubmitted record.
  - **Applicability.** `applies_to` names the suspects the rule concerns (a set of person references, or `any`), so a contradiction of the case against the perpetrator is not applied to the case against another person unless authored.
  - **Target.** `submission` (the whole submission), one or more `combinations` (sufficient and supplementation combination ids), or one `requirement` of a combination.
  - **Effect (decision 8).** `weaken` or `defeat`.
    - `weaken` with target `combinations`: the named combinations are **not sufficient** (or not satisfied, for supplementation combinations). Other genuinely sufficient alternatives remain available.
    - `weaken` with target `requirement`: the applicable support of that requirement is **lowered to `indication`** for evaluation (an item that would satisfy `strong` now satisfies only `indication`). It may leave the requirement satisfied if its `min_strength` is `indication`. Approved wording (follow-up decision 2, section 14): strong support is reduced to indication, existing indication remains indication, missing support remains missing, and weakening never creates support.
    - `defeat` (target `submission`): the submission cannot be `Successful`. It may still be `SupplementationRequested` or `Rejected` as the remaining supplementation combinations give.
    - There is no universal "one step" or numeric deduction. Each rule states what it lowers.

**Semantics, determinism and order-independence.** The support computation (which combinations are satisfied) reads only `supports` relations. Counter-evidence rules are then applied as a **set**: a rule is triggered or not, from the set of distinct submitted items. A triggered rule applies once, however many items, records or copies trigger it (decision 8, 14). The effect of the set is the intersection of the individual restrictions (a combination is not sufficient if any triggered `weaken` names it, a requirement is lowered if any triggered rule lowers it, the submission cannot succeed if any triggered `defeat` applies). Intersection of restrictions is independent of the order of rules, of records and of items, and deterministic.

**Non-positive net effect (R31.14), by construction.**

1. The support computation reads only `supports`. `contradicts`, `qualifies` and counter-evidence rules are never inputs to it.
2. Each effect only removes satisfaction or lowers strength. None adds a satisfied combination or raises a strength.
3. The outcome is a monotone function of (satisfied sufficient combinations, satisfied supplementation combinations, suspect, defeat). Therefore `outcome(with rules) <= outcome(with rules disabled)` on the order `Successful > SupplementationRequested > Rejected` for every submission. A mixed record's supporting items keep their effect because step 1 does not depend on contradicting items.
4. A `defeat` that applies to the submission gives no `Successful` outcome. A `weaken` that names only some combinations leaves the others.

**Only submitted items count (R31.9).** The evaluator is called with the submitted records only (the unchanged `ICaseEvaluator.Evaluate` signature), so an acquired but unsubmitted contradicting item triggers nothing.

**How it is tested (2.30, Property 38).** The oracle evaluates each submission twice, with all counter-evidence rules enabled and disabled, and asserts `enabled <= disabled`. Further checks are listed in tasks 2.29 and 2.30 and include: duplicate copies of a contradicting item never multiply the effect, the effect is identical under any order of rules, records and items, `defeat` never gives success, `weaken` affects only what it names, `qualifies` alone changes nothing, and an unsubmitted contradicting item changes nothing. A **teeth** test uses a deliberately broken evaluator (for example one that lets a contradiction raise a status, that stacks a `weaken` per item or per copy, or that depends on the order) and must be reported.

**Mixed records.** A record with items `i1 supports P1` and `i2 contradicts P2` contributes `i1` to support and `i2` to the triggers of any rule on `P2`, independently. The Player selects records, not items, so a mixed record's contradicting item always applies when the record is submitted. Authors must know this when they choose capture areas and sources.

*Superseded:* the proposal's fixed semantics (`weaken` lowers a combination status by one step, `defeat` sets a combination to `None`, an at-most-once set of statuses), its question 8 recommendation (a), and its trigger forms (proposition and strength, with an optional named item). Decisions 8 and 13 replace them with authored effects and the two trigger forms above.

## 7. Submission, invalid submissions and outcome mapping (R31.2, R31.6, R32.1, R32.2; decisions 1, 9)

**Invalid submissions (decision 9).** A submission with no suspect or with more than one suspect is invalid under the current single-perpetrator policy. It is rejected at the command boundary as an invalid command and **mutates no case state** (no record, no outcome, no clock change). `Evaluate` is not called for it. The suspect list (`Submission.SuspectIds`) stays a list so that OD-28 (several culpable persons, M14-W06) can later give it meaning without a contract change. A suspect that is not a person, or a record that was not acquired, is likewise an invalid submission, as the command boundary already does for unknown references.

| Situation (valid submission, submitted items only) | Outcome (`OutcomeKind`) |
| --- | --- |
| Suspect is the authored `suspect`, a sufficient combination survives counter-evidence, no `defeat` applies | `Successful` |
| Not `Successful`, and a supplementation combination applicable to the submitted suspect is satisfied after counter-evidence | `SupplementationRequested` (non-terminal, for a correct or an incorrect suspect) |
| Otherwise | `Rejected` (non-terminal) |
| Invalid submission (zero or several suspects) | not an outcome: command rejection, no mutation |

`Evaluate` returns only `Successful`, `SupplementationRequested` and `Rejected` (decision 9). `Continue` is not an evaluator result. Deadline closure and `ClosedFailed` belong to the case lifecycle (R33), not to `Evaluate`. A wrong suspect never gives `Continue` or `ClosedFailed` from the evaluator. A consequence of a wrong accusation beyond `Rejected` is an authored scenario consequence outside `Evaluate` (ID 12.1, R31.6).

## 8. Feedback (R31.7, R31.11, R32.2; decisions 1, 11)

`FeedbackMeaning` is the only text-bearing output and stays a closed qualitative meaning that a language model may only phrase, never evaluate (R31.7). Feedback is built only from the submission:

- **Outcome categories.** A small closed set, for example `CaseSupported` (success), `SupportIncomplete` (supplementation), `NoCaseEstablished` (rejection). The rejection category is the same for a wrong suspect and for the right suspect with insufficient support. The supplementation category is the same for any suspect. Neither reveals suspect correctness (decision 1).
- **Authored feedback notes.** The `case_evaluation` may carry `feedback_notes`: `{ id, when, text_ref }`, where `when` is a proposition pattern over the submitted items (what the submitted material establishes, `supports` or `contradicts`, or a limitation from a `qualifies` relation). The text states what the submitted material establishes, its limitations or its contradiction. A note is shown only when its pattern is met by items of the submission, so it can never refer to undiscovered or unsubmitted material. The `text_ref` follows contracts sections 1 and 7.4 and is reviewed for spoilers by the existing validation approach.
- **Never in feedback (decision 11):** the perpetrator, the correctness of a suspicion, undiscovered evidence, a required hidden combination, a combination id or requirement id, the location of a missing clue, a strength level or any score or progress state. Contradiction feedback may name which **submitted** record conflicts, nothing else.
- Illustrative Swedish phrasing (not approved text): "Underlaget visar inte att den misstänkte är skyldig.", "Underlaget behöver kompletteras.", "En av handlingarna i underlaget talar emot slutsatsen."

*Superseded:* the proposal's category `OnlyIndicationsOfRequiredKind` (it exposed strength), its category `NoCaseAgainstSuspect` naming (the meaning stays but must not suggest correctness) and its question 11 recommendation (a) "no authored hints". Decision 11 allows authored qualitative notes as above.

## 9. Content representation (summary; the contract is `docs/content-contracts.md` section 3.12)

Both kinds are closed schemas and live in a `mystery` package under a **protected entry point** (`protected/`, D14), as protected propositions and holdings do (`SFC-SCEN-006` family). They are internal, `NotForPlayerProjection`, validation and evaluation data. The perpetrator, the evidence mappings, the combinations and the counter-evidence rules are data (decision 10). Illustrative identifiers and members only: the authoritative form is in the contract.

```json
{ "definitions": [
  { "kind": "evidence_item", "id": "ex:item/register-line-3",
    "origin": { "source": "ex:source/guest-register" },
    "area": "ex:area/register-page-2",
    "relations": [
      { "proposition": "ex:prop/a-was-at-hotel", "polarity": "supports",    "strength": "strong" },
      { "proposition": "ex:prop/b-was-at-hotel", "polarity": "contradicts", "strength": "indication" } ] },

  { "kind": "case_evaluation", "id": "ex:evaluation/main", "mystery": "ex:mystery/m",
    "suspect": "ex:person/a",
    "combinations": [
      { "id": "route-a",
        "requires": [
          { "id": "means",        "proposition": "ex:prop/a-had-means",    "min_strength": "strong" },
          { "id": "opportunity",  "proposition": "ex:prop/a-was-at-hotel", "min_strength": "indication" },
          { "id": "opportunity2", "proposition": "ex:prop/a-was-at-hotel", "min_strength": "indication",
            "independent_of": ["opportunity"] } ] } ],
    "supplementation": [
      { "id": "means-only", "requires": [ { "id": "means", "proposition": "ex:prop/a-had-means", "min_strength": "indication" } ] } ],
    "counter_evidence": [
      { "id": "alibi",
        "trigger": { "proposition": "ex:prop/a-was-at-hotel", "polarity": "contradicts", "min_strength": "strong" },
        "applies_to": ["ex:person/a"], "target": { "combinations": ["route-a"] }, "effect": "weaken" } ] },

  { "kind": "origin_dependency", "id": "ex:dependency/summary-of-interview",
    "origin": { "archive_entry": "ex:archive/summary-1" }, "depends_on": { "source": "ex:source/interview-1" } }
] }
```

Core types are decided at 2.28 (names provisional). `InformationRelation` and `InformationRelations` are not changed by this record. `ICaseEvaluator.Evaluate(Submission, IReadOnlyList<AcquiredRecord>, ScenarioRules)` keeps its signature. `OutcomeKind` is decided at 2.28: either the enumeration is reduced to the three evaluator results with `ClosedFailed` owned by the case lifecycle, or the existing members are kept and `Evaluate` is specified to return only the three. Either way, the observable contract is decision 9.

**Validator checks needed** (diagnostic codes to be assigned at 2.28 with Owner approval; none assigned here):

- References resolve: propositions, person, mystery, source or archive entry, capture area, combination and requirement ids, supplementation ids.
- Both kinds (and `origin_dependency`) only under a protected entry point of a mystery package, and exactly one `case_evaluation` per mystery.
- No numeric or score-like member (closed schema). Strength words only `indication` and `strong`. No "absent support" member.
- An item does not both support and contradict the same proposition. Item origin kinds are only those defined (decision 6).
- Requirement, combination, supplementation and rule ids unique within scope. A combination has at least one requirement. `independent_of` names other requirements of the same combination, none of itself, and the number of requirements per combination is bounded.
- `derived_from` and `origin_dependency` are acyclic and refer to existing items and origins.
- Every requirement is attainable: some authored item supports its proposition at `>= min_strength`. Every `independent_of` pair is attainable from two items with different root origins.
- A combination has a counter-free realisation: some choice of items satisfies it without containing an item that triggers a rule that defeats or removes it (the solvability class of R28.11 and Property 34, scheduled at 8.4).
- A counter-evidence trigger is satisfiable by some item (otherwise a dead rule, warning). `applies_to` suspects are persons.
- **No correctness oracle (decision 1):** a `case_evaluation` is reported when every supplementation combination applies only to the correct suspect and none to another person. Severity (error or warning) is proposed at 2.28 and approved with the diagnostic codes.
- Feedback notes: `text_ref` resolves and passes the spoiler review. A note's pattern uses only propositions that a submission can contain.
- An alternative route exists (more than one combination or two items per requirement): warning only, because investigation-design asks for alternate credible paths "where feasible".

## 10. Interaction with R39 (perceived evidence strength), only as required

R39 is not designed here. The representation must only support it later:

- Item relations and strengths are available as authored data per item, independent of the case-evaluation combinations, so a later confession rule (R39.4: one decisive record, never several weak items by count) can refer to a **single item or record** without reusing the sufficiency combinations.
- What a character perceives follows what was actually presented (R39.3). Nothing in `case_evaluation` is visible to dialogue except through later, separately authored scenario rules (D14).
- The same non-count, non-score, non-meter discipline applies (R39.7). No shared numeric strength exists.
- Whether R39 reuses `indication` and `strong` or defines its own perceived-strength scale is left to M02-W05 (task 3.12). This record keeps the scale confined to `evidence_item` and `case_evaluation`.

## 11. Alternatives considered (historical record)

| Criterion | **A. Qualitative combinations with ordered strength and authored counter-evidence (approved)** | B. Numeric weights with thresholds | C. Argument and defeat graph | D. Item-level checklist combinations (sets of named items) |
| --- | --- | --- | --- | --- |
| Correct against R31.4, R31.5, ID 11.2 | Yes. Any author-defined combination, no count, no score | Weak. Hidden score and count-like thresholds contradict the "not a generic point towards a fixed score" direction of ID 11.2 and the spirit of R31.5. Several weak items can reach the threshold, which R39.4 forbids for confession and invites for submission | Yes in principle (alternatives, contradictions) | Yes for R31.4 (each route is a set), but ties routes to specific items |
| R31.14 non-positive net effect | By construction (support from `supports` only, effects only restrict) | Holds only if every counter weight is non-positive and combined additively. Easy to break with an authored positive weight | **Breaks.** Reinstatement lets a defeater of a defeater raise the outcome. Needs extra restrictions | Holds if contradictions only lower |
| Per-item assessment, mixed records | Yes | Yes | Yes | Yes |
| Alternative routes without enumerating items | Yes (routes are over propositions, any supporting item qualifies) | Yes, but opaque | Yes | **No.** Every item combination must be enumerated |
| Authoring effort | Moderate | Low to write, high to tune and explain | High and error-prone | Low for small cases, grows combinatorially |
| Testability (Property 11, 38, same-source invariant) | High: small finite oracle, exact outcomes, monotonicity checkable by evaluating twice | High for outcomes, but tests tune numbers rather than meaning | Low to moderate | High |
| Spoiler safety | High: closed categories, no numbers | A near-threshold number invites exposing progress | Moderate | High |
| Simplicity | Moderate | Highest | Lowest | High |

B and C are rejected for the reasons in the table. D is rejected as the primary representation. Its idea of naming a specific item survives as the item-origin trigger pattern (decision 13).

## 12. Open items and conflicts

**Resolved by Owner decisions (no conflict remains):**

1. *R32.1* lists outcomes of the Case_Evaluator that include "continue" and "closed or failed". Decision 9 says `Continue` is not an evaluator result and that deadline closure and `ClosedFailed` belong to the case lifecycle. R32.1 and the design `OutcomeKind` comment are amended in place (dated Owner note, ID unchanged). Not a residual conflict.
2. *R31.2* names "correct suspect with insufficient evidence" as a distinction. Decision 1 keeps that distinction **internal** and forbids a player-facing oracle. R31.2 is amended in place to say so.
3. *Design section 8 `Weaken` wording* ("a sufficient combination downgrades to supplementation or rejection") is replaced by the authored effects of decision 8. Property 38's outcome-strength ordering `Successful > SupplementationRequested > Rejected` is unchanged and remains satisfied (section 6).
4. *The proposal's question 14* (same-source property): answered by decision 14, within Properties 11 and 38, no new numbered property.

**Open implementation points (not Owner product decisions; settled at 2.28 with the diagnostic codes, subject to Owner approval where marked):**

- How the record snapshot determines its contained items (decision 7). The record must carry or be able to derive from the acquisition what was captured (origin, archive identity, capture area, and for non-source origins the producing event). Whether a stored list of captured item identities is added to `AcquiredRecord` or the containment is derived from existing snapshot fields plus the locked content is decided at 2.28. The Core investigation tasks that create each acquisition form must preserve the captured content (section 13).
- Diagnostic codes (new `SFC-SCEN-` codes, one per distinct error) and the severity of the no-oracle check. Owner approval at 2.28.
- The bound on requirements per combination (corroboration search).
- Whether `OutcomeKind` is reduced to the three evaluator results or kept (section 9).

**Not decided here, explicitly deferred:** multiple perpetrators (OD-28, M14-W06). The full protected-truth and Case 1 authoring model (M07). Origin kinds for interview statements (7.2 and the dialogue tasks) and examination results (M06).

## 13. Consequences for task 2.28 and later tasks

- **2.28.** Implement the minimal protected content model of contracts 3.12, the evaluator with the semantics of decisions 1 to 13, the typed-origin and root-origin tracking, `Submission`, invalid-submission rejection without mutation, `Evaluate` returning only three outcomes, the feedback rules of section 8, and the locked `Solution` store. Diagnostic codes proposed for Owner approval.
- **2.29 (Property 11).** Adds the same-source invariant, corroboration through declared-independent root origins only, no count dependence, weak indications never strong by number, and supplementation not a correctness oracle. **2.30 (Property 38).** Adds duplicates of a contradicting item never multiplying, order-independence, `defeat` preventing success, `weaken` as authored, and `qualifies` inert.
- **2.31, 2.32.** The synthetic cases include a mixed record, a counter-evidence rule, two items of one root origin, a declared dependency, a partial capture, and a supplementation combination for an incorrect suspect.
- **3.12 (perceived evidence).** Reuse of item relations only as authored data, no shared numeric threshold (R39.7).
- **7.2 and the interview tasks.** Introduce the typed origin `statement` with captured content and provenance. **M06 analysis tasks (6.20 and the analysis forms).** Introduce `examination_result`, produced only by an examination. **7.3 (custody, securing).** Securing contains no unproduced examination results. **Photograph and partial capture tasks (7.3, 7.6 where capture is created).** Containment equals the captured area.
- **7.9 (prosecutor submission interface, OD-10).** The Player selects records, so a mixed record's contradicting items always apply. Feedback uses only section 8.
- **8.4 (later-case solvability and validator).** The validator checks of section 9. **M07 (Case 1 content).** The full protected-truth model and authoring rules. The `suspect` datum is reconciled with it.
- **content-contracts.md** section 3.12 records the contract. The diagnostics table gains the codes when 2.28 assigns them.

## 14. Owner follow-up decisions (2026-12-30, on the uncommitted work of tasks 2.27 to 2.30)

Binding. They approve the items that task 2.28 left to the Owner and refine the semantics where stated. Where a decision differs from sections 1 to 13, this section governs.

1. **Diagnostic codes `SFC-SCEN-030` to `SFC-SCEN-035` are approved** with the meanings and severities of contracts section 9.2 (`SFC-SCEN-035` is an error). `SFC-SCEN-035` is a **structural safeguard, not a complete guarantee** against revealing the correct suspect through supplementation feedback: it only catches an evaluation in which every supplementation combination is scoped to the correct suspect. The broader spoiler validation remains an explicit acceptance criterion of task 8.4. A supplementation request must not, by itself, establish that the submitted suspect is correct.
2. **Weakening (approved).** Strong support is reduced to indication. Existing indication remains indication. Missing support remains missing. Weakening never creates support. `defeat` remains a separate mechanism. (Tests: `Weakening_lowers_strong_support_to_indication_keeps_indication_and_never_creates_support`.)
3. **Source independence (approved), with both mechanisms followed transitively.** Two items are independent only when their underlying sources do not overlap. A derived document, an archive summary or a copied statement never becomes independent corroboration merely because it has a different identifier. The safe reading is implemented: the root origins of an item are the **union** of the end of its own origin-dependency chain and the roots of everything it is derived from, each followed transitively through `derived_from` and `origin_dependency`. This refines section 5, whose original ordering (derived-from roots *instead of* the own origin) could report two items as independent although an item and what it summarises came from different sources. The 2.29 oracle follows the same reading. (Tests: `Root_origins_follow_derived_from_and_origin_dependency_transitively_and_mixed`.)
4. **Counter-evidence triggers.** When one trigger names both a proposition pattern and an origin pattern, **the same evidence item must satisfy both**. Unrelated items never combine to activate a trigger. A rule that needs several distinct items would need an explicit future representation, which is not built. A missing `applies_to` means any suspect. The validator's dead-rule check (contracts 3.12 check 9, `SFC-SCEN-034`) uses the same rule. (Tests: `A_trigger_with_a_proposition_pattern_and_an_origin_pattern_needs_one_item_that_meets_both`, the 2.30 oracle, and the teeth flaw `SplitTrigger`.)
5. **Projection boundary.** The legitimate player-facing concepts keep their natural names. The reveal is `GameSession.ViewSolution` (returning `SolutionReveal`), and the suspect selection is `Submission.SuspectIds`. The boundary naming test has a reviewed allowlist naming exactly these members and the reason for each. The allowlist exempts nothing else: it does not exempt the projection roots, `NotForPlayerProjection`, the forbidden type list, or the locking of the solution, which stays null before a successful submission, after a rejection, during supplementation and after the Case_Start_Backup is restored.
6. **Evidence item timing.** An acquired record represents what was actually acquired at that particular time (a photograph of a message history never gains later messages). Evaluation depends on the immutable acquired content and its evidence-item membership, never on the current state of the source. For M01 the documented restriction (authors use distinct sources or capture areas for content that changes) is accepted because it keeps membership unambiguous (contracts 3.12). The complete, version-aware solution is scheduled on the tasks that introduce mutable information sources and scheduled source changes (6.4, 6.20, 6.22 with the Property 10 re-run, and the Property 11 retest) and must exist before real scenarios rely on changing documents or message histories. No new diagnostic code is introduced.
7. **Combination length.** `MaxRequirementsPerCombination` is a **technical input-size limit**, not an evidence rule and not a permanent gameplay restriction. It bounds the backtracking assignment search (worst case the product of the candidate counts per requirement). The value is raised from 6 to **8** (schema `maxItems`, with `independent_of` at 7), which is large enough for any meaningful route while the worst case stays small. A larger limit needs a better search first.
8. **Test reliability.** Mandatory coverage comes from explicit deterministic scenarios, not from a large set of fixed seeds. Property 5's coverage of a resolvable set with several packages (and of the codes missing, no satisfying revision and cycle) now comes from explicit scenarios, and the 2,000-seed loop is removed. The randomised samples keep their iteration counts. The cheap oracle-only generator-coverage tests of 2.29 and 2.30 are kept as gates on the generators.
9. **Deferrals (approved), each with an acceptance criterion on its receiving task:** real save and Case_Start_Backup wiring of the Solution store (persistence tasks, with a save and restore retest), the prosecutor interface and Swedish feedback (7.9), validator checks 8 and 12 and the spoiler review of notes together with decision 1's broader spoiler criterion (8.4), and the solution text and protected truth (M07).
