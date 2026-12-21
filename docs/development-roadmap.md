# Stadens fall — Development Roadmap

**Status:** Proposed development baseline for review  
**Purpose:** Connect the long-term product vision to a dependency-aware sequence of implementation milestones, demonstrable deliverables and release gates.

This roadmap is based on [Game Design](game-design.md), [Domain Model](domain-model.md), [Investigation Design](investigation-design.md), [AI Design](ai-design.md), [World Model](world-model.md), [Procedural Generation](procedural-generation.md), [Content Format](content-format.md), [Asset Pipeline](asset-pipeline.md), [Technical Architecture](technical-architecture.md) and the [Product Steering](../.kiro/steering/product.md).

It is intended to guide the starter specification and subsequent Kiro specifications. It defines durable milestone identities, required work and acceptance conditions, rather than prescribing every implementation class or creating the final Kiro task list in advance.

The milestone sequence and first-release scope are **proposed** for the project owner's approval. Established design requirements remain binding. Technical choices which remain open in the design documents must be resolved at the designated decision gates, not silently assumed to be approved.

No calendar dates, staffing estimates or release version numbers are fixed here. Effort and performance targets must be established through early prototypes and revised using actual results.

---

## 1. Development strategy

The long-term objective is a Swedish, locally AI-assisted, third-person investigation game set in an expandable, persistent fictional town. The first public investigation must be a complete mystery, not merely a technology demonstration.

Development should proceed in a sequence that proves different kinds of risk early:

1. Prove the engine/core separation and data-driven content contract.
2. Prove that the player can solve a small authored mystery with free Swedish questions and grounded responses, initially without a complete 3D world.
3. Prove that generated citizens, world identities, case history and content updates can be preserved across saves and chronological investigations.
4. Prove the graphical style, modular asset pipeline and integrated local-AI performance in a small playable environment.
5. Establish the basic living-world simulation and integrate investigation mechanics into the 3D environment.
6. Design and produce the compact initial town and its first complete authored investigation.
7. Verify text and speech dialogue, personal and colleague-assisted transport, release readiness and the agreed first-release scope.
8. Deliver future mysteries through the established content pipeline, gradually adding investigative mechanics, assets, interiors and adjoining town areas.

The work does not need to be strictly serial. In particular, city planning, concept art, a small reference scene and case outlines can develop in parallel with core engineering. Their approved production output must depend on the appropriate integration contracts, not on speculative interfaces.

Do not attempt to implement the entire future city, a full police procedural simulator, every clothing combination, complete traffic simulation or networking before validating the core experience.

### 1.1 Non-negotiable safeguards

All milestones must preserve these established requirements as soon as the relevant capability exists:

- The player, not the AI or UI, solves the mystery.
- The underlying mystery facts and solution remain authored and controlled.
- Actual events, character knowledge, witness statements, acquired evidence and player conclusions are distinct.
- Free questioning is grounded in the individual person's established information state.
- Content updates do not alter active investigations or their saved starting conditions.
- New careers use all compatible, historically applicable installed town content.
- Chronological case progression cannot be skipped or arbitrarily reordered.
- Accepted failure of an earlier case cannot make a subsequent case impossible.
- A case-start backup permits a retry without showing the solution after failure.
- Existing identities and history persist as the world grows.
- The game is Swedish-only for the player, with English development documentation.
- The intended game is single-player initially, with no simulation of unrelated crime or playable private life between cases.

A prototype can implement a limited subset, but it must not establish a conflicting architecture.

---

## 2. How Kiro must represent milestones and tasks

### 2.1 Stable milestone and work-package identifiers

Every milestone has an identifier of the form `M00`, `M01` and so on. Work packages use identifiers such as `M03-W02`. Every milestone ends with an explicit verification task carrying an identifier such as `M03-GATE`.

A roadmap work package describes required scope and a verifiable result. It can expand into one or more detailed requirements, designs and implementation/test tasks. The underlying Kiro task numbers may differ; the roadmap IDs must remain traceable.

When producing one or more Kiro specs:

- Preserve the milestone IDs in the relevant requirements, design and task descriptions.
- Assign each detailed task to the milestone/work packages it contributes to.
- Include the required dependencies rather than assuming an arbitrary chronological task list.
- Place the explicit milestone verification task immediately after all of its prerequisite detailed tasks and their verification tasks.
- State the milestone that has been reached when that verification task is successfully completed.
- When a milestone spans several feature specs, identify their integration dependencies and the final task/spec that verifies the combined result.
- If a milestone cannot be completed, mark it blocked or incomplete and explain the unmet conditions. Do not mark the gate complete because only the infrastructure or placeholders exist.

### 2.2 Example task mapping

The final Kiro `tasks.md` may use its normal numbering. The following is an illustrative extract for M03, not the final task list:

```markdown
- [ ] 7.1 [M03-W01] Implement versioned career snapshots and content locks
- [ ] 7.2 [M03-W02] Implement case-start backup and manual save/restore
- [ ] 7.3 [M03-W03] Persist generated inhabitants and owned items
- [ ] 7.4 [M03-W04] Implement chronological transition and expansion tests
- [ ] 7.5 [M03-W05] Verify interrupted saves and restore/update isolation
- [ ] 7.6 [M03-GATE] Verify and record achievement of M03 — Persistent career
  - Execute the defined milestone acceptance scenario and automated checks.
  - Attach or reference the test results and reproducible demonstration.
  - Confirm all blocking requirements and prerequisite milestones are satisfied.
  - Mark M03 achieved only after successful verification.
```

Actual work packages can need many more detailed tasks. The gate is a real test/review task, not a decorative heading, a claim of progress or a replacement for feature-level acceptance tests.

### 2.3 Definition of done for any milestone

A milestone is achieved only if:

1. All required work packages and relevant prerequisite gates are completed.
2. The expected user-visible or technical capability can be demonstrated.
3. Required automated tests pass and specified manual checks are performed.
4. Important existing capabilities still pass regression tests.
5. Applicable scope/architecture decisions are recorded.
6. Any known limitation is documented and does not invalidate the milestone.
7. The result is reproducible from the documented setup and the verified working-tree state or, when explicitly authorised by the project owner, a recorded commit. Completing a milestone does not require or authorise Kiro to create a commit.
8. Any explicitly required owner approval is obtained.

Code may be successfully implemented before a milestone is achieved. A failing real-model evaluation, unresolved compatibility problem or missing owner approval can block its gate despite passing compilation.

### 2.4 Progress and decision tracking

**Proposed:** maintain a lightweight milestone tracker with ID, dependencies, related specs/task IDs, status, evidence links, decision references and outstanding blockers. Suggested statuses: planned, in progress, blocked, ready for verification, achieved.

Do not maintain an independently edited duplicate detailed implementation backlog. Kiro's actual feature tasks remain the source of detailed implementation progress.

If task order, scope or an agreed requirement needs to change, explain the impact on dependent milestones, update the authoritative roadmap/decision as appropriate and obtain approval for changes to product commitments. Do not silently drop difficult capabilities.

### 2.5 Binding Git workflow and Kiro attribution

The project owner controls when changes are committed. The following rules apply to Kiro across every specification, milestone, implementation task and maintenance activity.

- Kiro must never create a Git commit without an explicit instruction from the project owner that it is time to commit the relevant changes. Completing a task, passing tests, reaching a milestone or preparing a release is not commit authorisation.
- Kiro may implement changes, run checks, inspect diffs, and report that the working tree is ready for review. It must leave the changes uncommitted and wait for the owner if there is no explicit commit instruction. Do not bypass this rule through automatically triggered commits, amend operations, fixup commits or other implicit commit creation.
- When Kiro creates an explicitly authorised commit containing work it contributed to (including code, tests, documentation or configuration), include Kiro as a co-author using a Git commit-message trailer in the form `Co-authored-by: Kiro <kiro@example.invalid>`. This is the Owner-approved identity (OD-01, docs/decisions/OD-01-kiro-attribution.md); it is a reserved non-routable address, so GitHub shows no linked profile. Change it only with Owner approval. Never invent an email address or replace the human author's identity.
- If the owner creates the commit manually, Kiro should provide the appropriate co-author trailer for the contributed work. For a commit that does not contain Kiro-assisted work, do not add Kiro's attribution merely because Kiro was involved elsewhere in the project.
- A milestone report must identify the verified changes and test results even when they remain uncommitted. The owner can approve the commit afterwards.
- Scope authorisation to the relevant changes. Do not include unrelated pre-existing owner changes; confirm unclear commit scope. Push, tag and publication are separate actions and are not implied by commit authorisation. Preserve existing applicable author attribution. These rules apply during specification writing too.
- These binding rules already appear in the always-applied Product Steering document and the starter specification. Verify their installation and continuing applicability at M00 and across all subsequent specs.

GitHub's [co-authored commit documentation](https://docs.github.com/en/pull-requests/how-tos/commit-changes/creating-a-commit-with-multiple-authors) describes the trailer format and the need for an account-associated email address if attribution is to appear as a GitHub contribution.

---

## 3. Milestone overview

| ID | Milestone | Required predecessor gates for completion |
| --- | --- | --- |
| M00 | Project foundation and technical decisions | None |
| M01 | Data-driven investigation core | M00 |
| M02 | Grounded free-question local AI | M01 |
| M03 | Persistent career, generation and content expansion | M01 |
| M04 | Playable visual and asset reference | M00, M01, M02 |
| M05 | Game time and living-world simulation | M01, M03 |
| M06 | Integrated 3D investigation vertical slice | M02, M03, M04, M05 |
| M07 | First mystery and town production plan | M04, M06 |
| M08 | Initial playable town and persistent population | M03, M04, M05, M07 |
| M09 | Complete introductory mystery — internal alpha | M06, M07, M08 |
| M10 | Local Swedish speech and interview recordings | M02, M06 |
| M11 | Personal driving and colleague-assisted transport | M04, M05, M06 |
| M12 | First public release candidate and release | M09; M10 and M11 by default, subject to approved release profile |
| M13 | Second mystery and verified real expansion | M12, M03 |
| M14 | Broader investigation capabilities | M09; individual features may be pulled forward when required |
| M15 | Extended living world and repeatable content production | M13, relevant M14 capabilities |
| M16 | Optional future product extensions | Separate product approval; relevant established capabilities |

The table states completion dependencies, not that every work package in a milestone must wait until all predecessors have completed. M04 visual experiments, M07 authoring outlines and M10/M11 technical spikes can begin earlier. Avoid committing production assets or supported public functionality before their dependent interfaces and acceptance criteria are established.

M10 and M11 are separated so that delays in local speech or vehicle interaction do not prevent verification of the first complete text-driven internal case. The **recommended public-release profile** includes both. A different first-release profile requires an explicit product decision, and deferred capabilities must retain their own milestones.

M14 features required by the approved Case 1 story must be pulled forward and become prerequisites to the appropriate M09/M12 gates. A story may not rely on a placeholder mechanic in a public release.

M15 is a bounded expansion capability milestone, not a claim that the world's future supply of content is finite. Repeatable town and mystery releases continue afterwards. M16 is optional, not part of the definition of a complete single-player game.

---

## 4. M00 — Project foundation and technical decisions

**Objective:** establish a reproducible repository, selected initial toolchain, development workflow and risk gates before substantial production implementation.

**Required work packages**

- **M00-W01 — Project setup and steering.** Establish the GitHub project `stadens-fall`, repository organisation, English development documentation, approved steering documents, code/test conventions and a documented development setup. Verify the binding owner-controlled commit and Kiro co-authorship rules in Section 2.5 are installed in the existing permanent product steering, and confirm the correct attribution identity and a strategy for large binary assets and model files.
- **M00-W02 — Toolchain spike.** Verify the proposed Godot/.NET and C# toolchain, one independently testable core project, a minimal Godot scene and a working desktop export. Confirm a primary initial desktop platform and document actual tested versions.
- **M00-W03 — Technology decision checks.** Exercise basic local inference connectivity and a small storage/snapshot experiment. Confirm choices for the initial content representation, save storage approach and provider interface direction, including any decision to choose alternatives to proposals in the technical architecture.
- **M00-W04 — Early quality and build checks.** Set up an automated reproducible build and fast core-test/validation command. Record target hardware candidates, initial profiling approach and the explicit criteria to be refined during AI and visual prototypes.
- **M00-W05 — Project plan and traceability.** Review the roadmap, first-release profile, milestone dependencies, task-tagging scheme and open-decision register. Create the initial Kiro specification(s) in accordance with the starter specification.

**M00-GATE — Verify project foundation**

Demonstrate a clean documented setup, successful build, automated test, running minimal Godot scene, test desktop export, basic local provider connection and storage experiment. Confirm the selected production technology direction and retain a decision record.

Owner approval: initial development scope and any material deviations from proposed technology choices.

**Do not require:** finished graphics, a complete AI model selection, production city data or any authentic mystery content.

---

## 5. M01 — Data-driven investigation core

**Objective:** establish the smallest meaningful investigation model outside a 3D world and demonstrate that a case can be evaluated through correctly preserved information.

**Required work packages**

- **M01-W01 — Stable domain identity and references.** Implement the minimum person, location, object, world event, knowledge/proposition, statement, source, acquired material, case and career semantics. Person provenance, narrative recurrence, presence and case role are independent. Distinguish shared templates from individual instances.
- **M01-W02 — Separate content loading.** Establish minimal versioned town and mystery manifests, schema/reference validation, historical validity and supported capability checks using synthetic data. Reject broken required references and unsupported features. Require a valid authored case start and latest completion deadline; reject missing/invalid boundaries and any next start not strictly after the previous deadline, including across supported predecessor revisions. No case-specific executable code for basic identities.
- **M01-W03 — Investigation records and acquisition.** Implement a small authoritative application flow for inspecting a source, acquiring/copying it, recording separate statements, storing evidence and restricting player-facing information. Reading a source in situ does not automatically preserve it. Establish the historical police archive/source semantics with a small authored record fixture; distinguish archive records from current acquisitions and hidden case truth. Verify that case/date and permission restrictions filter both search metadata and source content; historical files are not playable cases.
- **M01-W04 — Initial case rules and submission.** Provide a configurable, testable evaluation mechanism distinguishing strong direct support, weaker indications, contradictions, relevant alternative combinations, correct suspect with insufficient evidence, supplementation and rejection. Require identification and sufficient evidence without a compulsory full reconstruction or trial. Only successful completion unlocks voluntary solution viewing; do not display the solution automatically or expose it through rejection, supplementation, failure or retry.
- **M01-W05 — Text/test harness.** Create a short synthetic case with a manageable number of authored characters, sources, uncertainties and permitted alternative investigative paths. Use a deterministic dialogue/test mechanism to exercise the loop independently of a real model.
- **M01-W06 — Core verification.** Test successful and insufficient submissions, wrong suspicions without mandatory immediate failure, unavailable uncollected sources, contradictory statements and preserved acquired sources. Verify that a successful submission can conclude without reconstruction, that the player can decline or explicitly request the unlocked solution, and that unsuccessful or incomplete submissions and restored case-start state cannot access it. Test that hidden facts do not appear in ordinary record queries.

**M01-GATE — Verify data-driven investigation**

Run a complete synthetic investigation through the non-3D harness. Demonstrate two independent authored content definitions (town and case), an evidence acquisition distinction, a rejected or supplementary submission and a successful submission based on appropriate support. Use a minimal authored historical archive fixture to verify protected search/retrieval, source provenance and explicit acquisition without inserting the historical file into playable chronology.

Verify that the successful result is sufficient without reconstructing the crime, and that voluntary solution access is locked before success and does not appear automatically after success. A person who provides misleading or imperfect information retains the appropriate statement rather than rewriting the objective facts. The player-facing output must not solve the mystery for the player.

**Do not require:** natural-language AI quality, durable career saves, graphics, full police powers or the public first case story.

---

## 6. M02 — Grounded free-question local AI

**Objective:** demonstrate that a player can freely question individuals in Swedish and receive character-specific, logically grounded answers without compromising case truth.

This is a central product risk. Prove the actual interaction with a feasible locally running model before major city or mystery production.

**Required work packages**

- **M02-W01 — Local provider and evaluation corpus.** Implement an interchangeable local dialogue-provider interface and initial runtime adapter. Prepare reviewed synthetic Swedish scenarios and expected allowed meanings, forbidden information and acceptable uncertainty. Test candidate model quality, latency and resource consumption on representative hardware.
- **M02-W02 — Question interpretation and context.** Support natural written Swedish questions, follow-up, compound or ambiguous questions, references to known people and acquired evidence. Each interview has one interviewee even when questions refer to others; validate references and ask for clarification when meaningful uncertainty exists.
- **M02-W03 — Knowledge and disclosure.** Establish the core-controlled distinction between knowing, believing, withholding and lying. Implement bounded character-specific cooperation/mood effects and authored disclosure conditions. Model meaningful differences between ordinary helpful residents and reluctant persons.
- **M02-W04 — Grounded realisation and validation.** Restrict context, validate accepted response meaning and state transitions, and supply safe fallbacks or clarification on failure. Preserve exact delivered transcripts. Reject unauthorised assertions, changed qualifiers and duplicate effects.
- **M02-W05 — Perceived evidence and confession.** Demonstrate a scenario-defined willingness-to-cooperate change or confession based on strong versus weak evidence actually known/presented to that person, not the total number of collected items.
- **M02-W06 — Asynchronous execution and safety.** Establish cancellable, bounded local processing. Test provider unavailability, malformed output, timeouts, retries and stale results. Do not silently fall back to a cloud model or commit fabricated responses.
- **M02-W07 — Real-model assessment.** Run the Swedish synthetic case and targeted adversarial/uncertainty tests with the actual candidate, including interviews with ordinary non-critical persons. Compare naturalness, semantic reliability, latency and hardware requirements. Document the selected initial model/runtime configuration and limitations.

**M02-GATE — Verify grounded free dialogue**

A person can ask previously unlisted questions in Swedish, receive appropriate character-specific responses, challenge an account and complete a small controlled case via an actual local model.

The approved evaluation fixture must demonstrate no accepted forbidden disclosure or unauthorised state mutation under its covered tests. Naturalness and practical response time must meet the project owner's approved initial benchmark. A finite test suite is not proof of universal language-model correctness; critical information must still have sufficiently constrained mechanisms and validated fallbacks.

Test separate interviews with two people: each transcript and response belongs to its single interviewee; no group response or cross-character disclosure. A deterministic mock provider alone cannot satisfy this gate.

If this gate fails, prioritise improving the dialogue architecture, constraining critical wording, choosing a more suitable local model or revising feasible hardware expectations. Do not proceed to large-scale production on the assumption that a model will eventually become reliable.

---

## 7. M03 — Persistent career, generation and content expansion

**Objective:** prove the long-term world-content model using two or more tiny chronological test cases before producing the full city.

**Required work packages**

- **M03-W01 — Versioned persistent state and content locks.** Implement the selected storage/repository architecture, saved identities, resolved content revisions, historical state, evidence snapshots, relevant event/job state and a compatible manifest/version-retention mechanism.
- **M03-W02 — Saving and case-start restoration.** Implement consistent manual save, load and an independently preserved case-start backup. Restore the initial world and case state without applying later installed content, later outcomes or new generation results. Preserve acquired records and accepted statements. Archive only actual preserved records and outcomes of earlier concluded/accepted-failure investigations, not missing evidence or solution-only material. Restore the correct archive history on rewind, never later career records.
- **M03-W03 — Minimal procedural population.** Generate a small set of coherent households, residents, attributes and ordinary owned items in eligible locations while respecting authored/ reviewed people and reservations. Persist realised results rather than only a seed. Verify variation between careers and stability within one career.
- **M03-W04 — Historical transition and incremental integration.** Implement strict chronology, accepted failure progression, preinstalled later compatible content at new career start, and next-case addition of missing historically eligible content. Resolve a representative authored occupancy conflict through relocation to suitable newly added housing or a recorded move away from town, testing both outcomes without rewriting established history. Reject an incompatible required past tenancy. Verify ordinary progression advances to the next approved start strictly after the previous hard deadline, without rewinding time. Advance the persistent player character's age consistently with the fictional calendar, retaining identity and restoring the correct age on reload or retry.
- **M03-W05 — Failure recovery and compatibility.** Test interrupted writes, invalid or missing required revisions, failed transitions, missing or corrupt referenced media where applicable and obsolete asynchronous completions. Preserve a recoverable previous good state and clear failure reporting.

**M03-GATE — Verify persistent career**

Required integration scenario:

1. Start Case 1 with historically compatible content introduced by a later package, while excluding a deliberately future-dated resident or building.
2. Save an investigation containing generated people, belongings and acquired information.
3. Install another expansion during the active case and verify the current world and content set do not change.
4. Reload a progress save and then restore the original case-start backup; verify original circumstances and generated identities.
5. Conclude Case 1, including a test of accepted failure where supported, and advance only to Case 2. Verify actual archived records and outcome reflect each prior evidence route, do not expose missing evidence or the solution, and are absent from restored earlier career state.
6. Add previously missing eligible content and satisfy an authored dwelling reservation through a valid historical change. Test both a suitable newly added flat and a no-suitable-flat variant requiring recorded departure; neither loses earlier household identities, tenancy or statements. Reject a case requiring contradictory prior occupancy.
7. Verify continuity of original people, belongings and acquired records and confirm that the next case remains solvable. Use case dates spanning an age increment to demonstrate correct player age at each date and after restoring an earlier save, without changing the player's identity.
8. Inject a failed save or transition and demonstrate recovery of the previous valid state.

This can be completed using small synthetic fixtures. A fully modelled town is not needed.

**Integration note:** M03 can be developed alongside M02 after M01. Where the final persistence of real dialogue is exercised, repeat the appropriate checks against the M02 interface before M06.

---

## 8. M04 — Playable visual and asset reference

**Objective:** establish the approved graphic style and prove reusable asset production, character scale and presentation integration before significant town production.

**Required work packages**

- **M04-W01 — Concept and blockout.** Produce the reference Swedish street corner: mixed-use building, ground-floor shop, pavement, road, tree on the pavement and adjacent parked car. Include representative residents and a small accessible room or shop interior. Start concepts and blockout after M00 if useful.
- **M04-W02 — Asset import contract.** Verify shared metric scale, axes, pivots, materials, UV approach, collisions, navigation/placement/interaction anchors and stable asset mappings through the chosen Blender/Godot workflow. Approve an initial reusable building/material kit.
- **M04-W03 — Third-person reference scene.** Implement a simple playable movement/camera/interaction reference using actual domain identity bindings. Demonstrate that loading/unloading presentation does not replace the underlying logical person or object.
- **M04-W04 — Character and outfit prototype.** Demonstrate compatible body/appearance choices, a shared rig or explicitly supported rig families, basic movement and an outdoor-to-indoor clothing transition using owned garment state. Test semantic appearance and colour variants.
- **M04-W05 — Close inspection and seasonal proof.** Show an ordinary readable object at a supported close-inspection distance, with coherent visual treatment of ordinary and important resources. Prototype a seasonal tree or environment variant with stable logical identity.
- **M04-W06 — Visual/technical review.** Measure rendering, representative movement, character presentation, local real-model inference and combined CPU/GPU/memory use. Approve initial supported hardware, frame/responsiveness and asset budget targets based on results.

**M04-GATE — Verify visual reference and asset pipeline**

Deliver an owner-approved playable reference scene, representative editable asset sources, documented reusable export/import conventions and a measured combined-performance report.

Demonstrate a recognisable coherent style at the intended gameplay camera, usable door/room movement, clothing compatibility and seasonal variant support. A good static concept image or a frame-rate result from an empty scene is not sufficient.

No large-volume character or town asset production should be treated as approved before this gate.

---

## 9. M05 — Game time and living-world simulation

**Objective:** make a small town feel logically active when the player is present and remain consistent when locations are not rendered.

**Required work packages**

- **M05-W01 — Authoritative continuous clock.** Implement historical start date, durations and a single game-time service. Support configurable activity-dependent rates, including general movement/search, close inspection and interview/reading contexts. Define exact initial time and pause rules.
- **M05-W02 — Event scheduler.** Execute relevant crossed events when time advances, including off-screen events. Persist pending state and verify stable ordering, no duplication on restore, authored weather transitions and a representative evidence-loss or availability condition.
- **M05-W03 — Resident activities and presence.** Implement logical daily locations, homes, workplaces, opening/availability periods, ordinary agendas, arrivals/departures and abstract off-map trips. An unmodelled interior may represent a valid logical location without allowing the player to enter. Demonstrate ordinary temporary arrivals/departures, including bounded generated visitors using existing case-locked rules and assets; preserve relevant identities and records, without new case facts or expansion updates.
- **M05-W04 — Fidelity and presentation coordination.** Demonstrate nearby physical actors and logical off-screen activity. Preserve meaningful locations, travel duration and identity across load/unload boundaries. Constrain generated observations to avoid uncontrolled case-critical witnesses.
- **M05-W05 — Sleep, waiting and consequences.** Implement the initial required sleep behaviour and player choice of timing, including possible night work. Define a manageable fatigue/availability abstraction and case-controlled time limits. Enforce every case's mandatory latest completion deadline through game time, and support additional earlier authored closure conditions. At the deadline the police chief closes any unresolved investigation, distinct from an ordinary prosecutor rejection; retain failed outcome/retry and non-spoiling feedback. Clock jumps and late assignment results must not bypass closure. Integrate time-cost policy for pending AI work rather than penalising slow hardware.
- **M05-W06 — Background assignments and environment.** Support scheduled colleague activity, completion notifications and authored environmental state. Use inexpensive predictable ordinary routines rather than independent LLM-driven background agents.

**M05-GATE — Verify living-world time**

Demonstrate a compact test environment where several residents move between ordinary activities, a colleague's work and an authored environmental/evidence event occur even off-screen, and the player can change from travel to careful examination/interview without inconsistent time effects.

Save and restore pending activities; confirm they are not skipped or repeated. Demonstrate the chosen simple sleep mechanism and controlled night work. Test mandatory closure at and when crossing the hard deadline, including unresolved supplementation, pending work, save/reload and earlier success; no solution access on failure and no conversion of success to failure. Test optional earlier closure separately; a comparable fixture without that earlier condition remains open until its own mandatory deadline unless otherwise concluded. Verify retry and accepted-failure progression to the later authored case start.

Exact traffic, broad life simulation and all seasonal assets are not required here.

---

## 10. M06 — Integrated 3D investigation vertical slice

**Objective:** combine previously verified subsystems into a small but genuine playable investigation loop in Godot.

**Required work packages**

- **M06-W01 — Case launch and player presence.** Start a synthetic case in a small accessible environment with a player character, simple supported appearance/age choices or representative prototype equivalents, stable world identities and third-person navigation.
- **M06-W02 — Physical interaction and evidence.** Inspect ordinary and authored relevant objects, read a note at its location, photograph or collect it when allowed, and review the acquired historical record. Include access controls for a modelled private interior and a simple consent or authorisation path. Where a physical object is secured and remains available, support inspecting it later at an appropriate accessible evidence/examination location; the journal provides acquired records, not unrestricted virtual access to the object.
- **M06-W03 — Free in-world interview.** Approach individual people and ask unrestricted written Swedish questions via the actual local dialogue mechanism. Support suggested questions and explicit reference to acquired evidence. Preserve actual transcripts and ordinary resident interaction. Verify interviews are conducted separately with one interviewee at a time (including independently recorded delegated interviews when supported), not as group questioning.
- **M06-W04 — Investigation computer and field information.** Provide a usable Swedish investigation journal at the police station or reference workplace. Expose appropriate acquired records, notes and limited field access; do not reveal hidden case truth or automatic final deductions. Provide basic controlled police archive lookup/retrieval using representative authored and prior-played fixtures and explicit acquisition/reference; verify provenance, case/date permissions and no spoiler metadata. The archive need not be used by Case 1.
- **M06-W05 — Basic team task and specialist proof.** Delegate at least one supported task to a colleague, with time, availability, provenance and completion. Demonstrate a delegated interview or examination result, including case-defined uncertainty where applicable.
- **M06-W06 — Submission and retry.** Provide a basic prosecutor submission interaction using selected suspect/conclusion and supporting evidence. Demonstrate feedback requesting supplementation, success without a compulsory reconstruction, optional solution viewing after success only, and unsuccessful outcome with case-start retry.
- **M06-W07 — Integration regression.** Verify clock, world identity, save/content locks, pending AI cancellation, evidence preservation, local processing and combined performance in the integrated 3D slice.

**M06-GATE — Verify integrated investigation**

A tester can enter the small game world, explore, secure information, freely question people, organise evidence, request colleague work, make a reasoned submission and reach the correct outcome without a developer manually editing game state.

The tester must also be able to make an insufficient or incorrect submission with appropriate feedback and recover via the supported save/retry mechanism. Verify on-site reading versus preserved records, later physical examination at an appropriate accessible location, single-interviewee transcripts, basic archive retrieval using permitted authored and actual prior-case records, and the success-only voluntary solution reveal. The player, not a model or revealed clue labels, performs the deduction.

This is an internal synthetic vertical slice, not the official first mystery or a public release.

---

## 11. M07 — First mystery and town production plan

**Objective:** approve a complete fictional first investigation and the minimum world/feature production scope needed to make it enjoyable, self-contained and extensible.

Story outlines and a rough long-term town plan may start during M00/M01. The gate depends on the M04 visual and M06 interaction proofs so the approved case is achievable using known capabilities or clearly scheduled additions.

**Required work packages**

- **M07-W01 — Case 1 authored outline.** Decide its start and mandatory latest completion deadline with sufficient investigation time, opening circumstances (murder or disappearance), fixed true sequence, important persons/roles, motives, information sources, ordinary misleading material, conclusion and success/failure conditions. Store protected truth separately from player-facing description.
- **M07-W02 — Evidence and witness design.** Define the qualitative submission requirements, valid alternative paths where appropriate, contradictions, potential missed opportunities, protected relevant neighbours, possible absence and information spread. Explicitly decide which people and facts are authored/reviewed rather than generated. If the story uses archived investigations, define their source content, availability and required mechanics, without making optional records from prior played cases essential without alternatives.
- **M07-W03 — Implicit onboarding.** Design natural situations introducing the police station, journal, physical investigation, questioning, basic authorisation and colleagues without exposing deductions or requiring conspicuous tutorial instructions. Set manageable resource and time constraints appropriate to the introductory case within the game's single difficulty level; do not plan separate easy/medium/hard rule sets.
- **M07-W04 — Town plan across cases.** Approve a compact first town layout, fixed landmark locations, logical addresses, accessible interior list and an indicative expansion plan for several future cases. Distinguish directly required locations, ordinary ambience, future interior expansion and longer-term adjoining districts. Keep later case stories provisional, preserving the rule that a successor starts strictly after the previous latest deadline with a credible margin. Validate author-controlled housing/history against supported prior careers when planning future occupancy.
- **M07-W05 — Release profile and mechanics traceability.** Identify all mechanics required by the approved story, including any M14 capability that must be implemented earlier. Confirm whether local speech and personal/colleague vehicle travel are required for the first public release (recommended yes). Decide scope of player customisation, field access, permissions, specialist work, weather, traffic, sleep and onboarding implementation needed for the story.
- **M07-W06 — Asset and validation register.** Convert the town/case plan to a bounded list of required asset families, models, authored records, reusable material, AI character profiles and ordinary generation controls. Establish acceptance scenarios, permitted earlier/later states and asset ownership/approval responsibilities.

**M07-GATE — Approve first-case production plan**

The project owner approves the first mystery outline, its investigation logic, intended mechanics, initial geographical plan and public-release profile. Confirm the single difficulty level, with variation defined by each mystery's complexity, resource and time constraints rather than selectable difficulty presets.

All functionality required by the story is either proven already or linked to an explicit prerequisite work package and acceptance gate. The production list is achievable without a full city or unrelated simulation. A future industrial area, station or other distant district is not required merely because it might be useful later.

Do not proceed with large-scale scenario-dependent asset production if the main story, historical setting or necessary mechanics are unresolved.

---

## 12. M08 — Initial playable town and persistent population

**Objective:** produce the compact, coherent town centre needed for Case 1 and establish reusable ambience for subsequent mysteries.

**Required work packages**

- **M08-W01 — Authored town structure.** Build the approved geographical area with the square, town hall, police station, mixed-use apartment buildings, office premises, town hotel, restaurant/pub and river boundary as appropriate to the approved plan. A railway station is optional unless confirmed necessary.
- **M08-W02 — Modular asset production and interiors.** Produce approved case-required accessible interiors and enough credible surroundings. Keep non-required buildings exterior-only where appropriate, with stable addresses and future-compatible anchors. Use reviewed geometry, materials and reusable modules.
- **M08-W03 — Realised residents and ordinary contents.** Populate authored and reviewed relevant residents and eligible procedurally generated households/ordinary people. Give residents coherent fixed homes and workplaces as appropriate. Generate compatible appearance, wardrobes, furniture and ordinary possessions with stable persistence and validated placement.
- **M08-W04 — Businesses, visitors and daily life.** Populate public locations, shops, workplaces, ordinary citizens and appropriate temporary hotel visitors with plausible schedules, access restrictions and supported free dialogue. Keep ordinary generated observations controlled. Create ordinary ambience not relevant to the investigation.
- **M08-W05 — Production-level performance and historical variants.** Apply the approved first-case season/time/weather, suitable vegetation and vehicle ambience. Verify navigation, scale, access, source readability and integrated local AI performance with representative resident counts. Ensure expansion and later interior bindings use approved contracts.
- **M08-W06 — Town package validation.** Publish the initial town and supporting asset/catalogue definitions as separate validated development packages. Verify generated backgrounds across several careers and preserve existing state on reload.

**M08-GATE — Verify first playable town**

The approved central area is navigable and coherently populated, with the necessary station and investigation location interiors. The player can encounter ordinary citizens who are grounded in the world and approach them for free dialogue when available.

The town feels like a small town rather than a collection of obvious clues. Not every landmark or building requires an accessible interior. Assets, generated state, scene bindings and compatible performance satisfy the approved scope.

Do not compensate for empty world ambience by expanding the geographic area beyond the production budget.

---

## 13. M09 — Complete introductory mystery (internal alpha)

**Objective:** deliver the first official authored mystery as a complete playthrough, initially suitable for internal testing.

**Required work packages**

- **M09-W01 — Authored case package.** Implement Case 1 as a separately versioned mystery with authored events, relevant characters/knowledge, initial resources, evidence, restrictions, weather/time and evaluation rules. Reference the town rather than duplicate shared residents or locations.
- **M09-W02 — Protected and ordinary surroundings.** Implement reviewed relevant neighbours, witnesses, absent persons and controlled red herrings. Establish appropriate non-critical generated population, belongings and ordinary items without allowing contradictions or artificial clue markers.
- **M09-W03 — Full required investigation flow.** Complete all approved Case 1 mechanics, including the relevant access conditions, physical collection/photography, interviews, records, colleague assignments, specialist findings and prosecutor feedback. Pull forward required M14 capabilities as explicit dependencies.
- **M09-W04 — Natural guidance.** Deliver an introductory experience in which colleagues and context explain how to use tools and resources, not how to solve the case. Verify player appearance/age selection at the approved scope, station/field interface accessibility and appropriate sleep/time handling.
- **M09-W05 — Failure, retry and completion.** Verify successful submission without compulsory reconstruction, near-sufficient submission requiring further work, wrong accusation and authored failure condition as applicable (including police-chief closure in a supporting fixture if not used by Case 1). Confirm voluntary solution viewing is unlocked only by success and is not shown automatically; unsuccessful outcomes do not reveal the perpetrator, decisive undiscovered evidence or solution. Preserve freely saved state and independently restore the start backup.
- **M09-W06 — Blind playtesting and review.** Run representative playthroughs by testers not given the solution. Review whether free questions, evidence acquisition, uncertainty, time pressure, ordinary inhabitants and guidance create the intended feeling of personally solving a mystery. Test multiple eligible generated worlds and fix logical gaps.

**M09-GATE — Verify complete internal Case 1**

A player without prior knowledge of the solution can begin and complete the first authored investigation from start to prosecutor handover through the game's implemented interfaces, without developer assistance or manual state intervention.

Where the scenario permits, more than one valid acquisition or interview route can succeed. An accidental omission of essential information is caught through testing rather than compensated by exposing the answer.

The result must be a genuine case with credible ambience and implicit onboarding, not a merely scripted test of features. Owner review of gameplay and case logic is required.

The internal alpha may be text-only and use limited transport if M10/M11 are still in progress. It must not be presented as the finished public feature set if those capabilities remain mandatory in the approved release profile.

---

## 14. M10 — Local Swedish speech and interview recordings

**Objective:** extend the proven text interview mechanism to spoken Swedish without creating a separate or less controlled investigation path.

**Required work packages**

- **M10-W01 — Local speech provider evaluation.** Select and validate Swedish-capable offline speech recognition and synthesis under the approved hardware constraints. Define understandable setup, microphone controls, voice selection and failure feedback.
- **M10-W02 — Speech input.** Convert spoken questions into reviewable/correctable text using an appropriate explicit or supported recording interaction, then route them through the existing question interpretation and authorisation path.
- **M10-W03 — Speech output.** Render accepted Swedish answers using supported local voices. Do not let synthesis alter the actual answer, and do not require advanced facial emotional performance or lip synchronisation.
- **M10-W04 — Interview recording and transcript.** Preserve the actual delivered questions and statements with appropriate provenance and the supported audio/recording retention mechanism. Ensure records remain compatible with manual saves, restoration and existing text interviews.
- **M10-W05 — Local concurrency and regression.** Test speech, local dialogue inference, rendering and background jobs together. Handle failed recognition, wrong names/numbers, missing or unavailable services, cancellation and pending work without duplicate state changes.

**M10-GATE — Verify speech-enabled interviews**

A player can conduct a representative interview in spoken Swedish, correct significant misrecognition, hear the accepted response and review the recording/transcript through the investigation records. Typed input remains available.

The same grounding and knowledge constraints hold for both text and speech, and all runtime processing remains local in ordinary play. Required performance and usability targets must be demonstrated on the agreed hardware.

The initial voice catalogue can be modest. Advanced voice performance and detailed character-specific emotional animation are not prerequisites.

---

## 15. M11 — Personal driving and colleague-assisted transport

**Objective:** support the player's choice between personally driving to observe surroundings and travelling with a colleague when personal control is unnecessary.

**Required work packages**

- **M11-W01 — Logical journeys and route connections.** Extend the established spatial and time model with supported travel origins, destinations, durations and route state. Preserve observations and case events during relevant travel.
- **M11-W02 — Initial drivable vehicle family.** Establish common vehicle presentation controls, collision/scale, driver/passenger anchors, suitable vehicle semantics, ownership/instance identity and a limited historically appropriate asset catalogue including necessary police and civilian assets.
- **M11-W03 — Personal driving.** Implement manageable third-person vehicle controls and entry/exit. Allow observation along the route, stopping where appropriately supported and travel time consistent with the world clock.
- **M11-W04 — Colleague-assisted travel.** Implement the supported alternative in which the player is driven. Decide and verify the presentation and timing of the journey, including whether acceleration or an arrival transition is available. Do not silently present skipped observations as acquired evidence.
- **M11-W05 — Relevant traffic and persistence.** Establish enough ordinary traffic/parked vehicles for the initial area and relevant case routes. Retain consequential vehicle locations, registrations and journeys. Avoid full metropolitan traffic simulation.
- **M11-W06 — Case and performance integration.** Verify personal and delegated transport through representative streets, events, saved states and relevant observations without unnecessary physics or AI performance cost.

**M11-GATE — Verify two transport options**

A player can reach a supported destination by driving personally or using colleague transport. The different methods respect the intended observation opportunities, authoritative clock, vehicle identity and simulation continuity.

The initial route network and vehicle catalogue can be small. Public transport, larger fleets and more sophisticated traffic remain expandable later.

---

## 16. M12 — First public release candidate and release

**Objective:** turn the first complete internal mystery into a deliverable game with the approved public feature set, reliable installation, coherent presentation and meaningful player guidance.

**Required work packages**

- **M12-W01 — Scope and feature integration.** Verify M09 and the M07-approved public profile. By default complete M10 and M11 before release; if either is explicitly deferred, state that in the release scope and retain a committed later gate. Complete every M14 capability required by Case 1.
- **M12-W02 — End-to-end quality and user testing.** Conduct blind Swedish playtests with different permitted generated backgrounds. Verify the implicit tutorial, character presence, access, time, evidence preservation, free interviews, investigator control and prosecutor outcome. Check successful, incomplete and failed paths. Success permits optional viewing of the solution without automatic display or compulsory reconstruction; all other paths withhold protected solution content. Verify that no selectable difficulty rule sets exist, and repeat the M05/M06 closure, physical-evidence-location and one-interviewee checks using the released game build and suitable fixtures.
- **M12-W03 — Persistence and content resilience.** Verify normal and case-start saves, reload, restore, interruption recovery, schema/version warnings and update isolation. Use synthetic subsequent-case packages to prove career progression even before a second public mystery exists.
- **M12-W04 — Packaging, setup and local inference.** Deliver a validated Windows or otherwise approved desktop release, compatible model/runtime setup, necessary content packages, dependency/license documentation and Swedish player-facing instructions. Verify that ordinary play does not require cloud inference.
- **M12-W05 — Performance, usability and accessibility.** Run representative measurements against approved hardware and graphics/AI targets. Ensure important visual/document information is readable, supported controls are discoverable, and provider/content errors are recoverable and clear without spoilers.
- **M12-W06 — Release integrity.** Verify production asset provenance and package revision retention. Produce reproducible release artifacts, build/test results, release notes, known limitations and installation checks. Preserve the baseline revisions required by supported Case 1 saves.

**M12-GATE — Approve and publish first release**

The project owner approves the release candidate after required tests, scope verification and gameplay review. Publish the release only through the authorised release process.

Case 1 constitutes a genuine complete investigation. After it concludes, the career waits for the next released case rather than offering an unrelated open-world activity mode.

Do not claim the long-term feature set is finished. Explicitly distinguish approved deferred capabilities from defects or unfinished essential Case 1 mechanics.

---

## 17. M13 — Second mystery and verified real world expansion

**Objective:** prove that the architecture and production process work for an actual subsequent authored mystery, including migration of careers created using the first public release.

**Required work packages**

- **M13-W01 — Case 2 production plan.** Author the next chronological mystery with a start strictly after the previous mystery's latest deadline across supported revisions and its own mandatory deadline; leave a credible interval. Establish relevant histories and allowed effects of Case 1 outcomes without requiring contradictory prior tenancy. If using the prior-case archive, verify required information is guaranteed or has a supported alternative after different evidence paths or accepted failure. Reuse shared locations and people where credible. Verify solvability after accepted failure of Case 1.
- **M13-W02 — Town enrichment.** Add a bounded adjacent area, an interior in an existing building, new authored people or another approved combination according to the case and production roadmap. Establish historical applicability independent of release date.
- **M13-W03 — Update and continuity verification.** Test Case 1 careers created before the expansion, active Case 1 saves and retries after installation, and new careers begun after Case 2 content is installed. Validate deadline-window compatibility for all supported revisions; where authored housing is needed, prove both approved household relocation/departure fallbacks without rewriting history using real or representative fixtures. Preserve generated households, identities, outfits, furnishings and historical records unless legitimately changed.
- **M13-W04 — Actual cross-case continuity.** Reuse at least one previously established authored person or institution where compatible with the story. Define and test relevant dated transitions, including a future arrival, move, employment change or other life event as appropriate. Verify that the player character ages consistently across the actual case dates and preserves identity, age and history through save/retry.
- **M13-W05 — Complete second investigation and release review.** Verify Case 2's complete gameplay, alternative supported paths, outcome conditions and actual expansion dependencies. Update the roadmap, migration tests and production records using lessons from Case 1.

**M13-GATE — Verify real second-case expansion**

Demonstrate that a player who began when only Case 1 was available and a new player who begins with Cases 1 and 2 installed can each progress in the canonical sequence without inconsistent history.

Historically compatible later-added places are available earlier for the new career. Active saves retain their established content. The older career integrates eligible additions only between cases and preserves its realised residents and evidence records. Case 2 remains solvable under permitted Case 1 outcomes. The same player character has the age appropriate to each mystery's fictional date, including restoration of earlier saves; if the actual dates do not cross an age increment, use the synthetic M03 fixture as additional proof.

Owner review and release approval are required before public distribution of the second mystery.

---

## 18. M14 — Broader investigation capabilities

**Objective:** extend reusable police investigation mechanics and scenario authoring capabilities beyond the initial subset, one feature specification at a time.

This milestone is intentionally decomposable. Any capability required by Case 1 must be completed and verified before the M09/M12 gates. Other capabilities can be introduced with suitable subsequent mysteries rather than adding all of them before further content production.

| Work package | Capability and required proof |
| --- | --- |
| M14-W01 | **Broader access, authorisation and arrest decisions.** More complete supported access/search/arrest workflows, including mistakes and case-defined consequences. Verify that approval and rights are enforced through game rules and that a wrong decision does not automatically end every investigation. |
| M14-W02 | **Requested records and specialist analysis.** Support case-defined telephone records and financial transaction information only after the prosecutor's approval for the relevant request, and other investigation information through appropriate fictional authorisation workflows (Investigation Design §7). For each of the two record categories, test pending, refused and approved authorisation decisions: prevent the actual retrieval request until approval, and provide the authored records only after an authorised retrieval completes, with provenance and time costs. Expand specialist tasks and authored uncertain/incomplete results; verify access and absence of invented certainty. Extend historical police archive search by approved case, person, address, date, recorded identifiers and other fields, with appropriate access/request workflows. Verify authored historical files supplied with later mysteries and earlier played-case records remain separate, future/restricted entries do not leak through results, and available archives do not automatically identify decisive clues. |
| M14-W03 | **Public communication and incoming tips.** Support player decisions to publish descriptions, request witness accounts via media and receive spontaneous tips. Verify authored potential benefits, information spread, witness influence and meaningful consequences without uncontrolled new truth. |
| M14-W04 | **Team resources and investigative guidance.** Expand scenario-defined staffing, work allocation, delegated questioning, advice and competing opportunities. Verify that team work and guidance do not solve the mystery on behalf of the player. |
| M14-W05 | **Richer social and evidential conditions.** Expand supported attitudes, repeated interviews, memories, constrained information spread, witness consistency, stronger/contradictory evidence and case-defined confession conditions. Validate actual model behaviour against the core safeguards. |
| M14-W06 | **Complex case structure.** Design and approve the evaluation rules for multiple responsible persons or more complex submissions before using them in a released case. Support both murder and disappearance case openings as required, appropriate controlled alternatives and permitted long-term outcomes. |
| M14-W07 | **Integrated scenario fixtures.** Demonstrate the above approved mechanisms through separate test fixtures and later compatible real mysteries. Extend regression and authoring validation so new capabilities do not break earlier supported cases. |

**M14-GATE — Verify expanded investigation capability baseline**

Each work package has its own feature acceptance tests and approved design where necessary. Verify the separate prosecutor-approval flows and negative access tests in M14-W02 before claiming either record category is supported. M14 is achieved when the agreed broader police investigation capability set is implemented and verified; it does not require that each case uses every mechanic.

For multiple perpetrators, the precise gameplay policy is an unresolved product decision. Complete the corresponding design and verification before claiming support; do not invent the final policy in implementation. If that optional capability is explicitly deferred further, record the remaining scope.

Procedural or legal abstractions remain game mechanics defined by the relevant specifications. Full real-world police procedure is not a goal.

---

## 19. M15 — Extended living world and repeatable content production

**Objective:** extend the scope of the persistent town and make subsequent mystery production sustainable. Initial capability proofs are required; unlimited future content additions are not completion requirements.

**Required work packages**

- **M15-W01 — Incremental area and interior growth.** Deliver another bounded compatible expansion or enrichment release, including common building template reuse where appropriate. Maintain a multi-case spatial roadmap that grows toward future required locations without isolated empty districts.
- **M15-W02 — Expandable appearance and environment catalogues.** Add representative new bodies/hair/garments, furniture, vehicles and seasonal vegetation states through the established catalogue and asset pipeline. Verify preservation of existing characters, belongings and locations.
- **M15-W03 — Historical life transitions.** Expand supported constrained life events and ageing, residential/employment changes, temporary visitors, travel to/from town and appropriate generated deaths. Preserve historical identity, previously acquired records and authored future requirements.
- **M15-W04 — Broader transport and activity.** Introduce public transport capabilities (such as stops, routes and schedules) and additional relevant traffic where the case roadmap requires them. Expand activity scheduling and logical off-map presence without requiring full metropolitan simulation.
- **M15-W05 — Creator tools.** Improve internal tools to define chronology, authored facts, individual knowledge, generation constraints and reservations; generate and selectively regenerate candidates; review/fix content; validate references, dependencies and historical conflicts; and publish separate versioned packages.
- **M15-W06 — Repeatable release and compatibility workflow.** Streamline asset/content import, authoring, validation, build/release testing and version retention. Test representative combinations of previous outcomes, installed releases and ongoing saves.

**M15-GATE — Verify scalable content production**

Produce and validate a representative new mystery or substantial content extension mostly using established data, catalogue and reusable gameplay capabilities rather than custom hardcoded mechanics for each ordinary object or person.

Demonstrate controlled background life transitions, historical consistency, expandable assets, reusable authoring workflows and improved production efficiency. Confirm that the core experience remains coherent under the greater world scale.

A historical storyline can continue through future mysteries indefinitely. Ongoing content planning and releases are repeated production cycles, not a requirement to model every district of a complete city.

---

## 20. M16 — Optional future product extensions

**Objective:** evaluate possible future modes and creator-facing products without committing the initial project to unsuitable complexity.

**Possible work packages, requiring separate approval**

- **M16-W01 — Public scenario creation.** Determine whether a player-facing editor, curated content tools or another publishing workflow is appropriate. Resolve content trust, namespaces, compatibility, chronology, distribution and conflict policy before allowing imported user-authored mysteries.
- **M16-W02 — Network/cooperative prototype.** Decide the intended multiplayer experience, time during interviews, shared investigation records, authority, AI processing and saves. Prototype the required authority and communication model only after product approval.
- **M16-W03 — Additional platform or presentation capability evaluation.** Consider additional desktop platforms, accessibility improvements or richer presentation features when justified by product requirements and resources.

**M16-GATE — Separate approval and acceptance**

No optional feature is assumed necessary for completion of the single-player game. A selected extension requires its own approved design, implementation specs and acceptance criteria. The initial architecture must not misrepresent speculative readiness as implemented multiplayer or a public scenario editor.

---

## 21. First-release scope summary

The following profile is recommended for the first public release, subject to the M07 owner approval. It distinguishes the internal alpha from the long-term complete product direction.

| Area | Internal Case 1 alpha (M09) | Recommended first public release (M12) | Later growth |
| --- | --- | --- | --- |
| Story | One complete genuine introductory case. | Validated complete Case 1 with natural onboarding. | Chronological authored cases, both supported openings and increasing complexity. |
| Town | Compact planned centre with ordinary ambience and required accessible interiors. | Approved initial area and readable, coherent presentation. | Adjacent areas, deeper interiors, reused locations and new assets. |
| Population | Authored/reviewed relevant people plus persistent generated ordinary residents. | Free questioning of available residents and eligible visitors, coherent routines. | Richer households, careers, life events and transport. |
| Dialogue | Actual local free Swedish text. | Both text and local speech by default; preserved interview records. | Richer voices and additional dialogue/social capabilities. |
| Police work | Core evidence, interviews, journal, access, delegation and prosecutor submission as required; basic archive capability proven with a fixture. | All approved Case 1 mechanics complete. | More complex authorisations, police archive research, records, public appeals, tips, analyses and resource choices. |
| Time | Continuous activity-dependent clock, basic sleep and case-defined conditions. | Validated and balanced time, weather and opportunity consequences for Case 1. | More varied schedules and case-specific pressures. |
| Transport | Walking, supported prototype travel and basic vehicle ambience. | Personal driving and colleague-assisted travel by default. | Larger fleet, relevant traffic and public transport. |
| Player | Limited character creation appropriate to approved alpha scope. | Approved appearance and age choices. | Controlled historical ageing and catalogue growth. |
| Persistence | Manual save, restore, exact content lock and case-start backup. | Proven durable save/update isolation and chronological capability. | Actual additional released cases, maintained historical continuity and migrations. |
| Authoring | Structured data and internal generation/validation workflow. | Reproducible first content package release. | Improved internal authoring tools, possible public tools only after approval. |
| Networking | Not required. | Not included. | Separate optional future decision. |

Do not confuse an internal milestone with a public release commitment. If the owner elects to release without speech or driving, explicitly revise the table and known limitations, keep both milestones as required long-term work, and do not claim those features are present.

All case-critical features and information required by Case 1 must function at its release. Additional police mechanics should be introduced where they enhance later mysteries rather than forcing each possible operation into a short introductory case.

---

## 22. Cross-cutting work, risks and decision checkpoints

### 22.1 Early risks

| Risk | Where it is addressed | Required evidence or response |
| --- | --- | --- |
| Local Swedish AI invents facts or cannot sustain natural dialogue. | M02, M06 | Real-model assessment and grounded output safeguards; limit critical wording and context, change provider/model if necessary. |
| Local AI competes excessively with rendering. | M02, M04, M06, M10 | Representative hardware benchmarks and approved settings/model/asset budgets. |
| Generated citizens change on update or reload. | M03, M13 | Actual content integration and stable-identity tests, persisted realised state. |
| A later mystery conflicts with prior failures or city history. | M03, M07, M13 | Allowed-consequence fixtures, historical validation and authored compatibility review. |
| Invalid save or missing package revision. | M03, M12, M13 | Recoverable storage, revision retention and explicit compatibility diagnostics. |
| Graphics production becomes too expensive. | M04, M07, M08 | Approved visual reference, modular asset kit, bounded initial area and reuse roadmap. |
| Full game requires unsupported police mechanics. | M07, M09, M14 | Feature traceability to the story; pull forward explicit required work rather than introduce workarounds. |
| Case feels like a tutorial or automatic deduction. | M06, M07, M09 | Blind playtests and owner review of player reasoning and contextual guidance. |
| Speech recognition or driving proves more difficult than expected. | M10, M11 | Early spikes, separate completion gates, explicit decision if public scope must change. |
| Chronological content and future case development become unmanageable. | M13, M15 | Real expansion release test, authoring validation and multi-case spatial/content planning. |

If a major risk materialises, adjust the plan based on evidence. Do not bypass safeguards by creating automatic case-solving AI, regenerating people's histories or weakening case content isolation.

### 22.2 Decisions that must be resolved by a gate

| Decision | Must be resolved by |
| --- | --- |
| Primary toolchain, language, initial platform and storage direction | M00 |
| Initial domain/content representation and qualitative submission prototype | M01 |
| Initial local dialogue model/runtime, validation and test criteria | M02 |
| Save revisions, snapshot/backup and chronological integration semantics | M03 |
| Visual direction, asset scale, initial rig and measured graphics/AI targets | M04 |
| Initial time scales, sleep, scheduler and logical activity rules | M05 |
| Integrated interaction/journal, first ordinary permission and assignment implementations | M06 |
| First mystery story/start/latest completion deadline, initial geography, required mechanics and public release profile | M07 |
| Speech recognition/output, recording, microphone and audio retention policy | M10 |
| Personal and assisted travel presentation and interaction | M11 |
| Public deployment, compatible hardware and package/model distribution policy | M12 |
| Real cross-case compatibility and production expansion experience | M13 |
| Exact policies for broader mechanics and multiple culpable people | Before the feature or case that needs them; within M14 when not required earlier |
| Public scenario tools and multiplayer product decisions | M16, only if approved |

Choices in one milestone can be intentionally limited to the required use cases, but incompatible long-term assumptions must be identified before dependent production.

### 22.3 Work that runs through all milestones

- Automated tests, content validation and regression checks.
- Review of decisions against the authoritative steering and design documents.
- Incremental documentation of setup and reusable interfaces.
- Asset catalogue provenance and compatible version tracking.
- Addressing real measured performance issues rather than speculative optimisation.
- Updating the protected multi-case history and expansion plan as new stories become approved.
- Blind testing of actual mysteries; internal developer familiarity is not a substitute.

---

## 23. Traceability to the design documents

The starter specification and detailed Kiro specs should reference the full relevant requirements, not treat this summary table as a replacement for them.

| Steering/design area | Principal milestones |
| --- | --- |
| Product steering and game design: overall experience, Swedish-only, chronological semi-open world | M00, M06, M07, M09, M12, M13 |
| Domain model: stable identity, knowledge, events, relationships and evidence semantics | M01, M02, M03, M05, M06, M14 |
| Investigation design: physical collection, records, dialogue, decisions, team work, evaluation and outcomes | M01, M02, M06, M09, M10, M14 |
| AI design: local grounded free dialogue, cooperation, evidence-conditioned disclosure and speech | M02, M06, M10, M14 |
| World model: persistent town, historical state, daily activity, time, seasons and travel | M03, M05, M08, M11, M13, M15 |
| Procedural generation: authored/reviewed versus runtime background generation, persistent results and reservations | M03, M08, M13, M15 |
| Content format: separate packages, identities, history, compatibility and update isolation | M01, M03, M07, M12, M13, M15 |
| Asset pipeline: visual reference, modular building, character/wardrobe, vehicles, seasonal variants and production workflow | M04, M08, M11, M12, M15 |
| Technical architecture: domain separation, local providers, durable saves, time, performance, validation and deployment | M00 through M15; especially M01–M06 and M12 |
| Future editor or networking | M16 after explicit approval |

A feature can contribute to several milestones. Its detailed task should identify the principal work package and any later integration/verification requirements.

---

## 24. Instructional handover to the starter specification

The [starter specification](../starter-spec.md) owns Kiro's planning instructions and deliverable structure. It must reference the full design baseline and this roadmap's stable work packages, predecessor gates, decision checkpoints, scope matrix, traceability and binding Git rules. Kiro may split feature specifications while maintaining one coordinated master plan and demonstrable milestone tracker.

Do not require every future mystery or deferred implementation detail to be fixed in advance. The measure of progress is verified capability enabling the player to investigate and personally solve authored mysteries in a coherent, persistent and expanding Swedish town.

