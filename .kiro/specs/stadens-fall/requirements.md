# Requirements Document

## Introduction

This is the master requirements document for **Stadens fall** (`stadens-fall`), a Swedish-language, single-player, third-person, semi-open-world police investigation game. It covers the whole intended development route, milestones M00 to M15, and records M16 as explicitly optional and deferred. It does not cover only the first playable version.

The document is derived from the project design baseline: `starter-spec.md`, `.kiro/steering/product.md` and the ten documents in `docs/`. It is a planning artefact. Nothing in it authorises implementation, a Git commit, a push or a release.

### How to read this document

- Requirements are grouped by capability. Each requirement lists its **Sources** (design document sections), the **Milestones** and work packages it serves, and its **Profile**.
- Milestone and work-package IDs (M00 to M16, M03-W02 and so on) are copied unchanged from `docs/development-roadmap.md`. Appendix B maps every work package to requirements. Appendix A lists each `[Mxx-GATE]` verification task and the condition under which the milestone is achieved.
- Source abbreviations: **SS** starter-spec, **PS** product steering, **GD** game-design, **DM** domain-model, **ID** investigation-design, **AI** ai-design, **WM** world-model, **PG** procedural-generation, **CF** content-format, **AP** asset-pipeline, **TA** technical-architecture, **RM** development-roadmap.
- Profile tags follow RM §21: **PROTOTYPE** (synthetic non-3D harness and integrated vertical slice, M01 to M06), **ALPHA** (complete internal Case 1, M09), **PUBLIC** (first public release, M12), **LATER** (required long-term capability, M13 to M15), **OPTIONAL** (M16, unapproved). A requirement tagged with an earlier profile continues to hold in every later profile.
- Items that the design documents mark proposed, open or deferred are not approved requirements. They appear in Appendix D (open-decision register) or as a decision task that a requirement obliges, never as a fixed choice.
- Player-facing material is Swedish. This document, source code and development documentation are English.
- This document contains no calendar estimates, and it does not define the story of Case 1 (RM M07-W01).
- This revision incorporates Owner decisions on archive availability, public communication, visual direction, player character creation and semantic attributes, the initial town, protected surroundings, continuous time and sleep, milestone status and dependency planning, and the approved resolution of C-01 and OD-08. Requirement IDs are unchanged. New acceptance criteria are appended or inserted within the affected requirement, and Appendices A to F are updated.

## Glossary

- **Game**: The complete Stadens fall product: executable, content packages and local runtimes.
- **Owner**: The project owner, who approves scope, milestones, commits and releases.
- **Kiro**: The AI development assistant working on this repository.
- **Player**: The person playing the game as the police investigation leader.
- **Game_Core**: The engine-independent domain library that owns authoritative world, knowledge, evidence, case and career state.
- **Application_Layer**: The use-case layer that validates commands, calls Game_Core and coordinates infrastructure.
- **Presentation_Layer**: The Godot scenes, input, camera, animation, audio and user interface.
- **Content_Loader**: The component that discovers, resolves, validates and loads content packages.
- **Content_Validator**: The layered validation capability (file, schema, reference, dependency, historical, scenario, realised-world, save/load).
- **Persistence_Service**: The component that writes and restores career saves, snapshots and case-start backups.
- **Dialogue_Service**: The component that interprets questions, selects permitted response meaning, realises and validates answers.
- **Dialogue_Provider**: A replaceable local model adapter used by Dialogue_Service.
- **Speech_Service**: The local Swedish speech recognition and speech synthesis adapters.
- **Investigation_Service**: The component that owns acquisition, records, assignments, permissions and submissions.
- **Case_Evaluator**: The scenario-rule component that assesses a submission and produces a qualitative outcome.
- **Police_Archive**: The read-only retrieval boundary over authored historical files and actual records of earlier played cases.
- **Journal**: The player-facing investigation record on the police-station computer, plus limited field access.
- **World_Clock**: The single authoritative game-time service.
- **Event_Scheduler**: The component that executes consequential events crossed by game time.
- **Generator**: The authoring-time and runtime procedural generation capability.
- **Transition_Service**: The component that performs the atomic between-case world transition.
- **Transport_Service**: The component that owns journeys, vehicle semantics and travel timing.
- **Asset_Pipeline**: The Blender-to-Godot source, export, import and validation workflow and its catalogues.
- **Authoring_Tools**: Creator-facing generation, review, validation and packaging tools.
- **Milestone_Tracker**: The record of milestone status, dependencies, evidence, decisions and blockers.
- **Spec_Plan**: The master requirements, design and task documents plus any child specifications.
- **Mystery**: A separately authored case definition with an authored start, a mandatory latest completion deadline and fixed truth.
- **Case**: One active play-through of a Mystery in a career.
- **Career**: The persistent player character, realised world and chronological history of played cases.
- **Case_Start_Backup**: The independent snapshot taken before interactive play of a Case begins.
- **Content_Lock**: The recorded exact set of content revisions resolved for a Case.
- **Source**: A physical or recorded origin of information that exists in the world and has not necessarily been acquired.
- **Acquired_Record**: A photograph, copy, secured item, transcript, report or archive reference that the investigation has actually preserved.
- **Permitted_Narrative_Information**: The authored scenario's specification of what a character may disclose or assert at a given moment, including any permitted false account, cover story or omission. It is distinct from objective truth, from what the character knows and believes, and from the words actually spoken.
- **Spoken_Answer**: The wording actually delivered to the Player in an interview and recorded as a statement.
- **Protected_Truth**: Authored objective case facts and the solution, hidden from normal play.
- **Gate_Task**: The explicit `[Mxx-GATE]` verification task that ends a milestone.
- **Public_Communication**: A Player-chosen act of seeking information from the public, such as publishing a suspect description or requesting witness accounts through a media channel.
- **Tip**: A voluntary communication from a person to the police. A Tip may be relevant, irrelevant or incorrect, and it is not verified fact.
- **Protected_Surroundings**: The set of persons, locations and time intervals around a victim or other important Mystery location that the Mystery author designates as needing authored or reviewed content. The author determines its extent for each Mystery.
- **Semantic_Attributes**: The physical attributes of a person: age, height, weight, eye colour, hair colour, hairstyle and shoe size. They are represented independently of the visual assets that depict the person. Height, weight, eye colour, hair colour, hairstyle and shoe size are stored values. Age is derived from the person's birth information and the world date (C-15).
- **Deferred_Scope**: Committed functionality that the Owner has approved for delivery after the first public release (for example M13 to M15 capabilities, or M10 and M11 if the release profile excludes them). It is distinct from Optional_Scope.
- **Optional_Scope**: Functionality that the complete single-player game does not need (M16 only) and that requires separate Owner approval before any design or implementation.

## Requirements

### Part 1: Governance and traceability

### Requirement 1: Binding Git workflow and Kiro attribution

**User Story:** As the Owner, I want to control every commit and publication, so that nothing enters history without my instruction and Kiro's contribution is credited correctly.

**Sources:** PS (Binding Git workflow), RM §2.5, SS §9. **Milestones:** all; verified at M00-W01 and M00-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHILE no explicit Owner instruction to commit the relevant changes exists, THE Kiro SHALL leave all changes uncommitted.
2. WHEN a task, test, milestone or release preparation completes, THE Kiro SHALL report changed files, test results and limitations and SHALL NOT treat completion as commit authorisation.
3. IF an operation would create a commit implicitly (automatic, fixup, amend or hook-driven), THEN THE Kiro SHALL refuse that operation unless the Owner instructed it for the relevant changes.
4. WHEN the Owner authorises a commit containing Kiro-assisted work, THE Kiro SHALL include the trailer `Co-authored-by: Kiro <kiro@example.invalid>`, the identity the Owner confirmed (OD-01), and SHALL preserve the human author.
5. IF the Kiro identity has not been confirmed by the Owner, THEN THE Kiro SHALL ask for it before the first authorised commit and SHALL NOT invent an address.
6. WHEN the Owner creates a commit manually, THE Kiro SHALL provide the co-author trailer for contributed work only.
7. WHEN a commit is authorised, THE Kiro SHALL scope it to the relevant work, SHALL confirm unclear scope and SHALL exclude unrelated pre-existing Owner changes.
8. IF a push, tag or publication is requested, THEN THE Kiro SHALL require a separate explicit Owner instruction for that action.
9. WHEN M00-W01 and M00-W05 are verified, THE Milestone_Tracker SHALL record that these rules are installed in product steering and in the starter specification.

### Requirement 2: Document authority, open decisions and conflict reporting

**User Story:** As the Owner, I want proposed and open design items kept distinct from approved ones, so that no unapproved decision silently becomes binding.

**Sources:** SS §2.1, RM §1, §22.2, PS (Development priorities). **Milestones:** M00-W05; every decision gate. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Spec_Plan SHALL treat Owner decisions and binding design statements as authoritative and SHALL treat items marked proposed, open or deferred as unapproved until the Owner approves them.
2. THE Spec_Plan SHALL contain an open-decision register with issue, source, recommendation or alternatives, affected milestones, latest safe decision point, Owner-approval requirement and verification plan (Appendix D).
3. WHEN two source documents conflict and the conflict cannot be reconciled by their agreed semantics, THE Kiro SHALL report the conflicting sections, a recommended approach and its consequences, and SHALL wait for an Owner decision.
4. IF a required design document is missing or has conflicting revisions, THEN THE Kiro SHALL report the problem and SHALL NOT reconstruct the missing design from assumptions.
5. WHEN a decision affects a fixed design principle, THE Kiro SHALL obtain Owner approval before changing it and SHALL record the decision with its rationale.
6. WHERE a decision is legitimately deferred, THE Spec_Plan SHALL name the milestone gate at which it must be resolved and the tasks that depend on it.

### Requirement 3: Milestone identity, work-package traceability and gate tasks

**User Story:** As the Owner, I want every milestone traceable to detailed tasks and to one explicit verification task, so that I can see exactly when a milestone is achieved.

**Sources:** RM §§2.1–2.3, 3, 20, SS §§7.5, 8. **Milestones:** M00 to M16 (M16 conditional). **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Spec_Plan SHALL preserve milestone IDs M00 to M16 and all work-package IDs of RM unchanged in requirements, design and tasks.
2. THE Spec_Plan SHALL assign every detailed task to one or more work-package IDs and SHALL record the roadmap predecessor gates of every milestone.
3. THE Spec_Plan SHALL contain exactly one executable `[Mxx-GATE]` task per milestone M00 to M15, placed after all prerequisite detailed tasks and their verification tasks, and SHALL contain exactly one `[M16-GATE]` entry that carries the status not approved and is neither executable nor required for completion of the intended single-player game until the Owner separately approves a specific M16 extension (Requirement 78).
4. WHEN a milestone spans several child specifications, THE Spec_Plan SHALL identify their integration dependencies and the single final task that verifies the combined result.
5. WHEN a Gate_Task passes, THE Milestone_Tracker SHALL state which milestone has been reached and SHALL link the test results and reproducible demonstration.
6. IF a milestone cannot be completed, THEN THE Milestone_Tracker SHALL mark it blocked or incomplete with the unmet conditions.
7. IF only infrastructure, placeholders, mocks or theoretical designs exist, THEN THE Milestone_Tracker SHALL NOT mark the Gate_Task complete.
8. THE Spec_Plan SHALL NOT claim a milestone is achieved unless all of the following hold: all required work packages and predecessor gates are done, the capability is demonstrable, required automated and manual checks pass, regression tests pass, applicable decisions are recorded, limitations are documented, the result is reproducible from the documented setup, and required Owner approval is given.
9. WHERE a capability is required by the approved Case 1 story but belongs to M14, THE Spec_Plan SHALL pull that capability forward as an explicit prerequisite of the M09 and M12 Gate_Tasks.

### Requirement 4: Scope profiles and release profile

**User Story:** As the Owner, I want prototype, alpha, public release, later and optional scope kept distinct, so that an internal prototype is never mistaken for a release.

**Sources:** RM §21, SS §6.1, RM M07-W05. **Milestones:** M07-W05, M09, M12. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Spec_Plan SHALL distinguish the non-3D synthetic prototype, the integrated 3D vertical slice, the internal Case 1 alpha, the first public release, the second released case, broader capabilities and optional extensions.
2. THE Spec_Plan SHALL treat local speech (M10) and personal plus colleague-assisted transport (M11) as part of the recommended first public release profile, subject to Owner approval at M07-W05.
3. IF the Owner approves a first-release profile without M10 or M11, THEN THE Spec_Plan SHALL record the deferral in the release scope and known limitations and SHALL retain the corresponding gate as committed later work.
4. THE Spec_Plan SHALL NOT ship a placeholder for any mechanic that the approved Case 1 story requires.
5. WHEN the M09 internal alpha is text-only or has limited transport, THE Spec_Plan SHALL NOT present it as the finished public feature set.
6. THE Spec_Plan SHALL represent M16 as Optional_Scope with the status not approved, SHALL NOT require M16 or M16-GATE for completion of the intended single-player game without separate Owner approval, and SHALL NOT treat networking or a player-facing scenario editor as a prerequisite of a complete single-player game.
7. THE Spec_Plan SHALL distinguish Deferred_Scope (committed work scheduled after the first public release, with its own milestone) from Optional_Scope (not needed for a complete single-player game), and SHALL NOT describe Deferred_Scope as optional.

### Requirement 5: Progress tracking and evidence

**User Story:** As the Owner, I want a lightweight tracker of milestone status, so that I can see progress without a duplicated backlog.

**Sources:** RM §2.4, SS §7.5. **Milestones:** M00-W05 onward. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Milestone_Tracker SHALL record, per milestone, ID, dependencies, related specs and task IDs, status, evidence links, decision references and blockers.
2. THE Milestone_Tracker SHALL use the statuses planned, in progress, blocked, ready for verification, achieved, deferred and not approved, where deferred means Deferred_Scope postponed by recorded Owner decision and not approved means scope that awaits Owner approval before design or implementation and is not required for completion of the intended single-player game. The Owner has approved these two additional statuses (C-13).
3. THE Milestone_Tracker SHALL reference detailed task status in the owning task list and SHALL NOT maintain an independently edited duplicate of it.
4. WHEN task order, scope or an agreed requirement changes, THE Kiro SHALL describe the impact on dependent milestones and SHALL obtain Owner approval for changes to product commitments.
5. THE Spec_Plan SHALL provide a traceability view from source section to requirement ID to milestone and work package to task or child spec to verification task, covering all 17 milestone IDs (M00 to M16) and all 98 roadmap work packages.
6. WHEN the Owner approves a deferral of a committed capability, THE Milestone_Tracker SHALL record the decision reference, the affected milestone or work package, the milestone that retains the deferred work and the resulting known limitation, and SHALL set the status to deferred.
7. WHEN the Owner approves an M16 extension, THE Milestone_Tracker SHALL change the status of the relevant M16 work package from not approved to planned only after the extension's own design and acceptance criteria exist and the Owner has separately approved the extension.

### Requirement 6: Master plan and child-specification coordination

**User Story:** As the Owner, I want the plan split into manageable specifications without losing the overall route, so that work stays reviewable and resumable.

**Sources:** SS §§7.4, 11. **Milestones:** all. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Spec_Plan SHALL maintain one master requirements, design and task plan covering M00 to M15 and M16 as optional.
2. WHEN child specifications are used, THE Spec_Plan SHALL list each child's scope, predecessor capabilities (including dependencies conditional on the approved public-release profile), owned work packages and final integration gate (Appendix F, approved by the Owner).
3. THE Spec_Plan SHALL keep exactly one authoritative task location for each piece of work.
4. THE Spec_Plan SHALL plan all work packages before implementation begins, and SHALL replace any design that depends on a later prototype with a concrete decision or validation task at the owning gate.
5. THE Spec_Plan SHALL NOT treat "a later spec will be created" as completion of a required capability.
6. THE Spec_Plan SHALL size detailed tasks so that each can be reviewed, tested and resumed in a later session.
7. THE Spec_Plan SHALL distinguish Owner-provided inputs and reviews from independently executable tasks.
8. WHEN child specifications are used, THE master Spec_Plan SHALL retain the overall architecture, the route M00 to M15, the dependency plan, the Milestone_Tracker and the traceability views.
9. WHEN a child specification makes an early architectural decision, THE Spec_Plan SHALL require that decision to consider the requirements of later milestones that constrain it, and SHALL NOT limit that consideration to the milestone currently being implemented.

### Part 2: Product invariants

### Requirement 7: The player solves the mystery

**User Story:** As a player, I want to reach the solution through my own reasoning, so that I feel I solved the case personally.

**Sources:** PS (Core player experience), GD §§1, 4.4, ID §§1, 9.3, AI §9.4. **Milestones:** M01, M06, M09, M12, M14-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Journal SHALL NOT display a flag, ranking, score or completion percentage that identifies an item, witness or suspect as decisive or indicates proximity to success.
2. WHEN the Player asks a colleague for advice, THE Investigation_Service SHALL give qualitative guidance based on information already acquired and SHALL NOT reveal the correct suspect, an undiscovered clue or the hidden success conditions.
3. THE Presentation_Layer SHALL offer the same interaction affordances to objects and people of equal type regardless of investigative relevance.
4. THE Game SHALL NOT select a suspect, build a final deduction or choose submission evidence on the Player's behalf.
5. WHERE suggested questions are offered, THE Dialogue_Service SHALL derive them from public details and acquired material and SHALL NOT derive them from Protected_Truth.
6. WHEN blind playtesters complete a Case, THE Owner review SHALL assess whether the Player, not a model or label, performed the deduction.

### Requirement 8: Swedish-only player-facing language

**User Story:** As a Swedish-speaking player, I want all game content in Swedish, so that the experience is coherent.

**Sources:** PS (Scope), GD §1.2, AI §1.1, TA §14. **Milestones:** M02, M06, M10, M12. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game SHALL present the interface, dialogue, documents and user documentation in Swedish.
2. THE Game SHALL write source code, identifiers, schema fields, diagnostics and development documentation in English.
3. THE Game SHALL NOT include a translation or localisation system.
4. WHEN a player-facing error is shown, THE Game SHALL present it in Swedish without disclosing Protected_Truth, future cases or protected locations.
5. WHERE document images contain names, dates or numbers, THE Asset_Pipeline SHALL derive that text from authoritative reviewed Swedish content and SHALL NOT rely on generated image text.

### Requirement 9: Separation of information layers

**User Story:** As a designer, I want world reality, knowledge, statements, evidence and conclusions kept distinct, so that reasoning stays meaningful.

**Sources:** DM §§1, 6, 14, GD §4.1, AI §3. **Milestones:** M01-W01, M01-W06, M02-W03. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL represent objective facts, individual knowledge or belief, statements, Acquired_Records, player notes and case evaluation as separate types with separate owners.
2. WHEN a person makes a false, mistaken or uncertain statement, THE Game_Core SHALL record the statement as made and SHALL NOT alter the objective fact.
3. THE Game_Core SHALL represent unknown, approximate and absent values distinctly from false and known values.
4. WHEN a later statement corrects or retracts an earlier one, THE Game_Core SHALL retain both statements with their provenance.
5. THE Game_Core SHALL allow one Source, statement or analysis to support several propositions and contradict others, without a one-to-one clue-to-conclusion mapping.
6. WHEN an acquired item is presented, THE Game_Core SHALL NOT store a correct interpretation of it on the Player's behalf.
7. FOR ALL pairs of an objective fact and a person who has not acquired it, THE Dialogue_Service SHALL NOT grant that person knowledge of the fact by its existence in case data alone.
8. THE Game_Core SHALL represent five layers separately for dialogue: objective truth, a character's knowledge, a character's beliefs (including mistaken or uncertain ones), Permitted_Narrative_Information, and the Spoken_Answer, and SHALL record for each case-relevant item its source, time, limitations and disclosure conditions.
9. WHERE a Mystery permits a character to lie, THE Game_Core SHALL record the lie as a statement made, SHALL NOT let it alter objective truth, and SHALL keep it within the Permitted_Narrative_Information.
10. THE Game_Core SHALL NOT let a character assert as a lie, belief or observation anything that the character could not know and that no authored constraint permits, and a lie SHALL remain consistent with the character's established knowledge, beliefs and prior statements until an authorised change occurs.
11. THE Journal SHALL NOT mark a statement as a lie or as true, and a statement SHALL remain a statement until the Player draws a conclusion.
12. IF two authored accounts of one person (at least one of them an authored lie) can apply simultaneously and make demonstrably contradictory assertions, THEN THE Content_Validator SHALL reject the content unless an explicitly authorised change of account separates them, and THE Dialogue_Service SHALL NOT let the order of the Player's questions decide which of two incompatible accounts becomes authoritative; WHEN such a pair nevertheless reaches the response planner, THE Dialogue_Service SHALL give neither account (Owner decision 2027-01-01; the condition-aware form of the check is completed with the condition language, task 3.12; an explicitly allowed lie and an authored lie use the same mechanism until reusable cover-story templates are approved, which may offer explicitly constrained alternatives but never unrestricted invention).
13. THE Dialogue_Service SHALL take the stated certainty of a statement from the authorised meaning, and the fact that a character lies SHALL NOT determine the expressed certainty and SHALL NOT create any Player-visible indicator (Owner decision 2027-01-01; see also criterion 11).

### Requirement 10: Stable identity and independent person dimensions

**User Story:** As a world designer, I want persistent identities independent of name, role and representation, so that people and places recur credibly.

**Sources:** DM §§2.1, 4, WM §6.1, CF §5, PG §5.1. **Milestones:** M01-W01, M03-W03, M13-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL give every persistent person, location, building, object, vehicle, garment, premise and record a stable identifier that survives change of name, role, residence, appearance, source file or asset.
2. THE Game_Core SHALL keep template, individual instance, representation and record distinct, so that two buildings from one template have distinct identities.
3. THE Game_Core SHALL model person provenance, historical presence, narrative recurrence and case involvement as independent dimensions of one person model.
4. WHEN a person is a witness, suspect, victim, perpetrator or colleague in a Case, THE Game_Core SHALL record that involvement for that Case only and SHALL preserve the person's identity afterwards.
5. IF a content update would reuse an existing identifier for a different entity, THEN THE Content_Validator SHALL reject the update.
6. THE Game_Core SHALL NOT use display names, street addresses, array positions, file paths, asset filenames or Godot node paths as the sole key of a domain entity.
7. THE Presentation_Layer SHALL NOT expose a person's provenance, protected status or true case involvement to the Player.

### Requirement 11: Temporal model

**User Story:** As a designer, I want distinct kinds of time, so that history, statements and content releases are never conflated.

**Sources:** DM §2.2, WM §2.1, CF §6.2. **Milestones:** M01-W02, M05-W01. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL distinguish actual event time, claimed time, validity intervals, observation time, statement or acquisition time, historical availability and installed content revision.
2. WHEN a person changes residence or employment, THE Game_Core SHALL retain the former and new relationships with their validity periods.
3. WHEN a person has died at a historical date, THE Game_Core SHALL keep the person as an identifiable historical individual and SHALL NOT make the person available as a living resident after that date.
4. THE Game_Core SHALL evaluate historical validity against the world date and SHALL NOT evaluate it against the content release date.
5. THE Game_Core SHALL represent both exact and approximate times.
6. THE Spec_Plan SHALL record a decision on time precision, civil date handling and time-zone policy at the first gate that needs it (OD-15).
7. THE Game_Core SHALL store every changeable physical attribute and state of a person, object, building, premises, vehicle, ownership, tenancy and occupancy as dated values with validity intervals, and SHALL NOT overwrite an earlier value with a later one. THE Game_Core SHALL permit a value whose validity interval starts after the current world date.
8. WHEN a witness description, an archive record, a statement about an earlier time or an authored observation refers to a past date, THE Game_Core SHALL retrieve the objective value valid at that date and SHALL NOT use the current value. This retrieval supplies objective world state and record content only, and SHALL NOT bypass the knowledge, belief and disclosure model of Requirements 9 and 38.
9. WHEN an attribute or state changes after a value was observed, recorded or acquired, THE Game_Core SHALL keep the earlier observation, record or Acquired_Record with the value it captured.
10. WHERE a value for the requested date is unknown, THE Game_Core SHALL return an unknown or approximate result (Requirement 9) and SHALL NOT substitute the nearest or current value.
11. WHEN the current state is requested, THE Game_Core SHALL return the value whose validity interval contains the current world date, and SHALL NOT return the most recently stored entry where that entry is future-dated.
12. WHEN dialogue refers to a past value, THE Dialogue_Service SHALL base the answer on the character's knowledge, belief and Permitted_Narrative_Information, and SHALL NOT replace a character's recollection, mistaken observation or authored lie with the objective value valid at that date.
13. THE Game_Core SHALL distinguish, for a statement about the past, the time when the described fact or activity applied, the time when the person acquired the information, and the time when the person made the statement (Owner decision 2027-01-01; criterion 1 lists the kinds of time, and this criterion states that the three are never merged in a dialogue answer).
14. WHEN the Player asks about a historical period, THE Dialogue_Service SHALL resolve the question against the person's established knowledge and beliefs about the requested period and SHALL NOT resolve it against the objective historical values, SHALL preserve uncertainty and provenance, and SHALL NOT require a separately authored question topic for every date (Owner decision 2027-01-01).
15. THE Spec_Plan SHALL prepare the temporal semantic boundary of criteria 13 and 14 in M02 and SHALL schedule the full content integration with the historical world model and the relationship model in the tasks that own those models (Owner decision 2027-01-01).

### Part 3: Foundation and architecture

### Requirement 12: Project foundation and steering

**User Story:** As the Owner, I want a reproducible, documented repository foundation, so that all later work starts from agreed conventions.

**Sources:** RM M00-W01, TA §14, AP §15.1. **Milestones:** M00-W01. **Profile:** PROTOTYPE.

#### Acceptance Criteria

1. THE Spec_Plan SHALL include repository organisation, code and test conventions and a documented development setup that a clean checkout can follow.
2. WHEN M00-W01 is verified, THE Milestone_Tracker SHALL record that the binding Git workflow of Requirement 1 is installed in permanent product steering.
3. THE Spec_Plan SHALL include a decision on a strategy for large binary assets and model files before significant binary asset production starts.
4. THE Spec_Plan SHALL record the Owner-confirmed Kiro attribution identity before the first authorised commit.
5. THE Spec_Plan SHALL keep generated caches, local saves, model weights and user-specific settings out of ordinary source control unless the binary-asset decision says otherwise.

### Requirement 13: Toolchain spike

**User Story:** As a developer, I want the selected Godot engine and the proposed .NET and C# toolchain proven early, so that production does not start on an unworkable stack.

**Sources:** TA §§2.1, 2.2, RM M00-W02. **Milestones:** M00-W02. **Profile:** PROTOTYPE.

#### Acceptance Criteria

1. WHEN the toolchain spike runs, THE Spec_Plan SHALL demonstrate a build and an automated test of an independently testable core project that has no Godot dependency.
2. WHEN the toolchain spike runs, THE Spec_Plan SHALL demonstrate a minimal Godot scene running and a working desktop export on the chosen primary platform.
3. THE Spec_Plan SHALL record the exact tested versions of Godot, .NET, test framework and other pinned dependencies.
4. IF the spike shows a materially better alternative to the proposed .NET and C# language toolchain or to the proposed Godot version series, THEN THE Kiro SHALL present the alternative with trade-offs and SHALL obtain Owner approval before adopting it.
5. WHERE C# is selected, THE Spec_Plan SHALL isolate any use of another language to small, justified editor or presentation scripts.
6. THE Spec_Plan SHALL treat Godot as the selected engine direction (TA §2.1) and SHALL NOT present it as one of several equally open alternatives, SHALL treat the Godot 4 series, the .NET-enabled editor and C# as proposals that M00-W02 verifies, and SHALL pin the exact stable Godot version during the foundation milestone.
7. IF the spike shows that Godot itself cannot meet a binding requirement, THEN THE Kiro SHALL report the evidence and trade-offs to the Owner and SHALL NOT change the engine direction without Owner approval.

### Requirement 14: Technology decision checks

**User Story:** As the Owner, I want local inference connectivity and storage proven before real saves exist, so that those choices are evidence-based.

**Sources:** TA §§2.2, 10.1, AI §11.1, RM M00-W03. **Milestones:** M00-W03. **Profile:** PROTOTYPE.

#### Acceptance Criteria

1. WHEN the decision checks run, THE Spec_Plan SHALL demonstrate a connection from the Application_Layer to a local inference endpoint through a replaceable adapter interface.
2. WHEN the decision checks run, THE Spec_Plan SHALL demonstrate a small storage and snapshot experiment that covers transactional write, snapshot and restore.
3. THE Spec_Plan SHALL record decisions on initial content representation, save storage approach and provider interface direction before real saves accumulate.
4. IF an alternative to a proposal in TA is chosen, THEN THE Spec_Plan SHALL record the rationale and the Owner approval.

### Requirement 15: Early build and quality checks

**User Story:** As a developer, I want a fast reproducible build and test command, so that regressions are caught continuously.

**Sources:** TA §15.5, RM M00-W04. **Milestones:** M00-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Spec_Plan SHALL provide an automated reproducible build and a fast deterministic core-test and content-validation command.
2. THE Spec_Plan SHALL keep real-model evaluations separable from the fast deterministic test run.
3. THE Spec_Plan SHALL record candidate target hardware, an initial profiling approach and provisional criteria to be refined by the AI and visual prototypes (OD-08).
4. WHEN a milestone gate runs, THE Spec_Plan SHALL include the regression suites of all earlier achieved milestones.

### Requirement 16: Authoritative state and layered architecture

**User Story:** As an architect, I want one authoritative game state behind a command boundary, so that rendering, UI and AI can never silently change facts.

**Sources:** TA §§1, 3, 4, 11, WM §2.3. **Milestones:** M01, M03, M06; cross-cutting. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL contain domain state and rules without a dependency on Godot nodes, scene trees, a specific model provider or SQL details.
2. THE Application_Layer SHALL expose consequential actions as commands that Game_Core verifies against current state, references, access and rules.
3. IF a command is invalid or unauthorised, THEN THE Application_Layer SHALL reject it and SHALL leave state unchanged.
4. THE Application_Layer SHALL serve queries through read-only projections that contain only information appropriate to the caller and context.
5. WHEN a Godot scene instance is created or unloaded, THE Game_Core SHALL retain the logical identity and consequential state of its entity.
6. THE Application_Layer SHALL commit all authoritative mutations through one serialised session path, and background work SHALL return validated results to that path.
7. WHEN a background result arrives after the session, Case or interview context it belonged to has changed, THE Application_Layer SHALL discard it without mutating current state.
8. THE Game_Core SHALL be testable with small synthetic fixtures without rendering a 3D scene.

### Part 4: Content, packages and chronology

### Requirement 17: Separate versioned content packages

**User Story:** As a content creator, I want town and mysteries distributed separately from the executable, so that new cases need no engine change.

**Sources:** CF §§1–4, WM §3.1, PS (Town and career). **Milestones:** M01-W02, M07-W06, M08-W06, M12-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Content_Loader SHALL load the town definition and each Mystery as separately versioned content that the executable does not hardcode.
2. THE Content_Loader SHALL read a manifest with package ID, type, revision, schema version, engine compatibility, required capabilities, dependencies, entry points and integrity information.
3. IF a package requires an engine capability the Game does not support, THEN THE Content_Loader SHALL fail loading or progression with a clear error and SHALL NOT omit the mechanic.
4. IF a required dependency is missing, conflicting or cyclic, THEN THE Content_Loader SHALL prevent the Case from starting.
5. THE Content_Loader SHALL resolve competing definitions by declared dependencies and typed merge rules and SHALL NOT resolve them by file order or last-file-wins.
6. WHEN two Mysteries reference the same shared person or building, THE Content_Loader SHALL resolve one identity without duplicate definitions or case-specific executable code.
7. WHEN a source file is renamed without an ID change, THE Content_Loader SHALL keep every domain reference valid.

### Requirement 18: Stable identifiers and reference validation

**User Story:** As a content creator, I want broken or ambiguous references rejected, so that invalid content never reaches play.

**Sources:** CF §5, §14.1, TA §5.1. **Milestones:** M01-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Content_Validator SHALL verify that every required cross-reference resolves to an existing entity of the intended type.
2. IF a required reference is missing, ambiguous or of the wrong type, THEN THE Content_Validator SHALL reject the content with an actionable diagnostic.
3. THE Content_Validator SHALL distinguish an optional absent reference from a broken required reference.
4. THE Content_Validator SHALL verify package-level dependency closure and schema and engine compatibility.
5. WHEN content is parsed and printed again, THE Content_Loader SHALL produce a semantically equivalent definition (round-trip property for the canonical content representation).
6. IF a malformed generation permission is present, THEN THE Content_Validator SHALL reject the content.

### Requirement 19: Historical validity and content availability

**User Story:** As a player starting an early case, I want the full historically applicable town without anachronisms, so that the world is complete and consistent.

**Sources:** CF §6.2, WM §§2.1, 3.2, GD §8.3. **Milestones:** M01-W02, M03-W04, M08. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN a new career starts Case 1 with later compatible content installed, THE Content_Loader SHALL make all historically applicable areas, interiors, businesses and residents available.
2. IF a building, business, resident, vehicle or relationship has a historical start after the Case's world date, THEN THE Game_Core SHALL NOT present it in that Case.
3. THE Content_Loader SHALL NOT expose future facts to the Player, case material or dialogue context before they become applicable.
4. WHEN an interior is added to a previously exterior-only building, THE Content_Loader SHALL bind it to the existing building identity and history.
5. THE Content_Validator SHALL reject a definition that contradicts established authored or realised history, and SHALL NOT accept an arbitrary overwrite as a historical event.
6. THE Spec_Plan SHALL include an explicit rule for dated changes (renovation, demolition, change of use, relocation) distinct from harmless asset improvements.
7. WHEN a dated change to a building, premises, ownership or tenancy is applied, THE Game_Core SHALL preserve the preceding dated state so that a Case, record or statement concerning an earlier date resolves to the state valid at that date (Requirement 11).

### Requirement 20: Case chronology, windows and deadlines

**User Story:** As a designer, I want every Mystery to have a start, a mandatory deadline and a non-overlapping window, so that chronology is unambiguous.

**Sources:** CF §7.1, GD §12, ID §10, PS (Town and career). **Milestones:** M01-W02, M03-W04, M05-W05, M13-W01. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Content_Validator SHALL require each Mystery to have an authored start and an authored latest completion deadline strictly later than the start.
2. IF a Mystery lacks a valid start or deadline, THEN THE Content_Validator SHALL reject it.
3. IF a Mystery's start is not strictly later than its predecessor's latest deadline, THEN THE Content_Validator SHALL reject it, including when the conflict arises against any supported predecessor revision.
4. THE Content_Validator SHALL accept a valid later start with an author-defined margin and SHALL NOT impose a global minimum margin.
5. THE Content_Validator SHALL reject equal boundaries and overlapping consecutive windows even if a particular player finished early.
6. IF a content correction would change a locked active Case's deadline, THEN THE Content_Loader SHALL keep the locked deadline.
7. THE Spec_Plan SHALL include a single owner of the official campaign sequence, and Owner approval of its source (OD-21a).

### Requirement 21: Typed behaviour, content security and layered validation

**User Story:** As a maintainer, I want content to configure supported behaviour without executing arbitrary code, so that content is safe and verifiable.

**Sources:** CF §§3.3, 7.4, 14, TA §13.2. **Milestones:** M01-W02, M07-W06, M15-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Content_Loader SHALL accept scenario behaviour only as typed conditions, triggers and effects with defined semantics and validated parameters.
2. IF content attempts arbitrary code execution, filesystem writes outside its data scope or process execution, THEN THE Content_Loader SHALL reject it.
3. THE Content_Validator SHALL apply layered checks: file and package, schema, reference, dependency, historical, scenario, realised world and save-load compatibility.
4. WHEN required data or assets cannot be loaded, THE Content_Loader SHALL prevent the relevant Case from starting with a recoverable error.
5. IF a required evidence image, interior or case-critical visual feature is missing, THEN THE Content_Loader SHALL prevent play and SHALL NOT substitute unrelated content.
6. WHERE a missing asset is optional and decorative, THE Content_Loader SHALL use an explicitly compatible fallback that preserves semantic and historical consistency.
7. THE Content_Validator SHALL use bounded parsing and validated resource paths.

### Requirement 22: Content lock and revision retention

**User Story:** As a player, I want my active case and retry backup to keep their original content, so that updates never change a case underneath me.

**Sources:** CF §§10, 12, TA §§5.2, 10.6, WM §3.5. **Milestones:** M03-W01, M03-W02, M12-W06, M13-W03. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN a Case starts, THE Transition_Service SHALL record a Content_Lock with the exact package IDs and revisions of the Mystery, town, assets, catalogues and generation inputs, and the generator version (Requirement 54, C-19). THE Persistence_Service SHALL keep that locked generator version accessible to the Case, its saves and its Case_Start_Backup for as long as permitted in-case generation (Requirement 56) can occur.
2. WHILE a Case or its Case_Start_Backup is active, THE Content_Loader SHALL resolve content, including Police_Archive entries and their availability rules, only from the Content_Lock and SHALL NOT use the newest installed revision.
3. THE Persistence_Service SHALL retain every revision referenced by a supported save or backup, or a verified equivalent representation.
4. IF a required revision is missing or unsupported, THEN THE Persistence_Service SHALL report the problem and SHALL NOT substitute another revision.
5. WHEN a released Mystery is corrected, THE Content_Loader SHALL NOT apply the correction to an already started supported Case.
6. WHEN a save-schema migration runs, THE Persistence_Service SHALL preserve meaning, SHALL keep an original recoverable save, and SHALL NOT rewrite authored truth, evidence or outcomes.
7. THE Spec_Plan SHALL record a revision-retention and severe-defect policy, with the initial policy at M03-W01 and the final policy at M12-W01 (OD-19).

### Requirement 23: Generation controls in content

**User Story:** As an author, I want to say which properties are fixed, constrained, generated, excluded, intentionally absent or intentionally unknown, so that generation never invents case-critical facts.

**Sources:** PG §3, CF §9.2. **Milestones:** M01-W02, M03-W03, M15-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Content_Loader SHALL represent fixed, constrained, generated, excluded, intentionally absent and intentionally unknown values as distinct meanings, where intentionally absent preserves a known absence and prohibits filling the value through generation, intentionally unknown preserves uncertainty and prohibits inventing a value, and excluded prohibits generation without by itself establishing a known absence or unknown information.
2. THE Content_Loader SHALL treat a missing property, an explicit absence, an unknown historical value and a permission to generate as four distinct cases.
3. WHERE a property is case-relevant or protected, THE Content_Validator SHALL require an explicit generation control and SHALL NOT infer permission to generate from missing data.
4. WHEN an author approves generated material, THE Authoring_Tools SHALL store it as authored content with optional provenance, and THE Generator SHALL NOT regenerate it at play start.
5. IF fixed facts and generation permissions conflict, THEN THE Content_Validator SHALL report an actionable diagnostic naming the conflicting definitions.
6. THE Content_Loader SHALL record the generator version that a package's generation permissions require, and IF neither the installed generator version nor the generator version locked for the Case satisfies it, THEN THE Content_Loader SHALL prevent progression with a clear error (Requirements 17 and 54). Installing a newer generator version SHALL NOT by itself invalidate a supported active Case or save.

### Part 5: Investigation

### Requirement 24: Reading a source versus acquiring it

**User Story:** As a player, I want to choose what to preserve at a scene, so that gathering information involves real decisions.

**Sources:** ID §§3.2–3.3, DM §7.2, WM §5.3. **Milestones:** M01-W03, M06-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the Player reads a document or note at its location without photographing, copying or securing it, THE Investigation_Service SHALL NOT add its contents to the Journal.
2. IF the Player leaves without preserving a read source, THEN THE Journal SHALL NOT reproduce the source contents, including through selection of the visited location.
3. WHEN the Player photographs a document, THE Investigation_Service SHALL preserve only the information the photograph captured and SHALL keep it reviewable after the Player leaves.
4. WHILE the source is present, accessible and unchanged, THE Game SHALL allow the Player to return and read it again.
5. THE Journal SHALL distinguish a Player-written note about an unpreserved document from an Acquired_Record of that document.
6. WHEN an unpreserved note is mentioned in an interview, THE Dialogue_Service SHALL NOT treat the mention as presentation of acquired evidence.

### Requirement 25: Acquired evidence, provenance and survival of sources

**User Story:** As a player, I want preserved evidence to stay available with its context, so that my record is reliable even if the original changes.

**Sources:** ID §§3.4, 4.1–4.2, DM §7.3, CF §7.3, AP §12.3. **Milestones:** M01-W03, M03-W01, M06-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the Player or a colleague acquires material, THE Investigation_Service SHALL record source, discovery context, time, responsible person and relationship to the original.
2. THE Investigation_Service SHALL distinguish an uncollected Source, a collected item, a requested record and a received record.
3. WHEN an original Source later changes, moves or disappears, THE Investigation_Service SHALL keep the Acquired_Record with its historical content and context.
4. THE Game SHALL NOT reconstruct an acquired photograph from later asset or object state.
5. WHEN an item is secured, THE Investigation_Service SHALL keep the physical item, its photograph and any specialist report as separate related records.
6. THE Investigation_Service SHALL NOT require the Player to perform irrelevant administrative steps to preserve an item correctly.

### Requirement 26: Physical examination and specialist analysis

**User Story:** As a player, I want to examine secured objects and request specialist work, so that physical evidence matters.

**Sources:** ID §§3.2, 4.3, 9.1, DM §7.4. **Milestones:** M06-W02, M06-W05, M14-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHERE a secured object remains available, THE Game SHALL let the Player inspect it at an appropriate accessible custody or examination location, and THE Journal SHALL provide only its recorded description, photographs and reports.
2. WHEN a specialist examination is requested, THE Investigation_Service SHALL return the authored result with its time cost, provenance and stated limitations.
3. IF the authored result is incomplete or uncertain, THEN THE Investigation_Service SHALL keep it incomplete or uncertain and SHALL NOT randomise or sharpen it.
4. WHEN an irrelevant object is examined, THE Investigation_Service SHALL return a plausible ordinary result without introducing case-relevant facts.
5. THE Investigation_Service SHALL make available actions depend on object type, state and rules, and SHALL NOT make them depend on an internal relevance label.

### Requirement 27: Investigation journal and player notes

**User Story:** As a player, I want an organised record I can annotate, so that I can reason without being told the answer.

**Sources:** ID §§9.1–9.3, GD §4.4, DM §7.5. **Milestones:** M01-W03, M06-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Journal SHALL present acquired interviews, documents, evidence descriptions, reports, requests and archive references with their source.
2. THE Journal SHALL store Player notes and associations separately from source content so that annotations never alter an original record.
3. WHEN the Player edits or deletes a note, THE Journal SHALL leave the underlying Acquired_Record unchanged.
4. WHERE a summary or timeline is offered, THE Journal SHALL preserve qualifications and source references and SHALL NOT disclose hidden deductions.
5. THE Journal SHALL NOT list only the relevant witnesses, generate a correct suspect list or disclose the evidence the scenario requires.
6. THE Journal SHALL be associated with the police-station computer, and field access SHALL be limited to the feature set the Owner approves (OD-11).

### Requirement 28: Police archive

**User Story:** As a player, I want to research historical police files and my own earlier cases, so that archive material can supply leads without solving the case.

**Sources:** ID §9.4, DM §7.6, CF §7.6 and §15 (archive acceptance scenario), TA §7.1, RM M03-W02, M14-W02. **Milestones:** M01-W03, M03-W02, M06-W04, M13-W01, M14-W02. **Profile:** PROTOTYPE (fixture), LATER (full).

#### Acceptance Criteria

1. THE Police_Archive SHALL return only records and metadata permitted by case, date and permission visibility, and SHALL filter before retrieval rather than hide results in the interface.
2. THE Police_Archive SHALL distinguish authored historical files from actual preserved records and recorded outcomes of earlier played Cases.
3. WHEN the Player finds or reads an archive record, THE Investigation_Service SHALL NOT treat it as acquired until the Player preserves or explicitly references it with its original archive identity and context.
4. THE Police_Archive SHALL NOT contain Protected_Truth, unacquired documents, missing clues or solution-only material of an earlier Case.
5. WHEN an earlier career state is restored, THE Police_Archive SHALL show only records belonging to that restored timeline.
6. THE Police_Archive SHALL NOT make a newly authored historical police file searchable in a Case merely because the file's fictional date is earlier than the Case or because its package is installed.
7. WHERE a historical police file explicitly permits availability in an earlier Case and passes spoiler validation against that Case's protected facts, WHEN a new career starts with the file's package already installed, THE Police_Archive SHALL make the file available in that earlier Case according to the file's availability rules.
8. WHILE a Case is active, THE Police_Archive SHALL keep its archive availability unchanged when new content is installed.
9. WHEN a Case_Start_Backup is restored or a manual save is loaded, THE Police_Archive SHALL apply the archive availability of the original Content_Lock and SHALL NOT apply content installed afterwards.
10. WHEN a later Case starts, THE Police_Archive SHALL make newly installed archive content available according to the availability rules of each entry, its documents and its metadata.
11. WHEN a later Mystery requires information that permitted earlier outcomes may have left missing, THE Content_Validator SHALL require a guaranteed source or a supported alternative.
12. THE Dialogue_Service SHALL NOT receive archive content except as acquired material the Player legitimately presents.
13. WHEN the Player searches or opens an archive record, THE Police_Archive SHALL evaluate case and date visibility and access authorisation at that moment, using the current world time and the Player's current permissions within the Content_Lock.
14. WHEN a permission applicable to an archive record is lost or gained after an earlier search, THE Police_Archive SHALL apply the change to later searches and later openings only, and SHALL NOT change records already acquired.
15. WHILE access authorisation for an archive record is absent, THE Police_Archive SHALL return neither the record nor metadata that reveals its existence, and SHALL NOT substitute a cached earlier result.
16. WHEN the Player acquired an archive record while permitted, THE Investigation_Service SHALL keep that Acquired_Record with its original archive identity and context after a later loss of permission (Requirement 25).
17. THE Spec_Plan SHALL record how the archive permission model relates to the permission model of Requirement 30 under OD-12 and OD-27.

### Requirement 29: Assignments, delegation and advice

**User Story:** As a player, I want to delegate work and receive records, so that I can balance personal effort against colleague time.

**Sources:** ID §6, AI §9.3, GD §6.1. **Milestones:** M06-W05, M14-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the Player delegates a supported task, THE Investigation_Service SHALL create an assignment with target, question, required resources and time, and SHALL track it as pending, in progress, completed or unable to proceed.
2. WHEN an assignment completes, THE Investigation_Service SHALL deliver a record that states what was done, who did it and what was acquired.
3. IF the required colleague, access, authorisation or prerequisite is unavailable, THEN THE Investigation_Service SHALL report the assignment as unable to proceed with a non-spoiling reason.
4. THE Investigation_Service SHALL NOT give a colleague access to Protected_Truth or success conditions.
5. WHEN a colleague conducts an interview, THE Dialogue_Service SHALL apply the same knowledge and disclosure rules as for the Player.
6. IF a late assignment result arrives after the Case deadline closed the investigation, THEN THE Investigation_Service SHALL NOT convert the failed outcome into success.
7. WHEN a save is loaded or a Case_Start_Backup is restored, THE Persistence_Service SHALL restore every pending and in-progress assignment with its status, participants, required resources, start time and remaining duration relative to the restored world time.
8. WHEN a restored assignment is resumed, THE Event_Scheduler SHALL schedule its completion according to the restored world time and remaining duration, and SHALL NOT lose the completion or deliver it twice (Requirement 58).
9. WHEN an assignment is already completed in the saved state, THE Persistence_Service SHALL restore its delivered record and SHALL NOT recreate or redeliver it.
10. WHEN the restored world time, after loading, has already passed an assignment's completion time, THE Event_Scheduler SHALL deliver the completion once in the ordering of Requirement 58, unless the Case deadline closure precedes it, in which case criterion 6 applies.
11. WHEN a restored assignment is itself valid and consistent but its colleague or resource is unavailable in the restored state, THE Investigation_Service SHALL record a transition of the assignment to unable to proceed under criterion 3, SHALL keep the save loading successfully, and SHALL NOT silently discard the assignment. An assignment with missing or invalid references is not covered by this criterion and is handled under Requirement 48 criterion 6.

### Requirement 30: Permissions and authorisation

**User Story:** As a player, I want a simplified but enforced model of police authority, so that decisions have consequences.

**Sources:** ID §7, GD §6.2, CF §7.3. **Milestones:** M06-W02, M14-W01, M14-W02. **Profile:** PROTOTYPE (basic), LATER (full).

#### Acceptance Criteria

1. WHEN the Player requests entry to a private modelled space, THE Investigation_Service SHALL permit it only through voluntary consent or an applicable authorisation and SHALL report refusal otherwise.
2. THE Investigation_Service SHALL treat a permission request, its outcome and the later action as separate events.
3. WHEN telephone or financial transaction records are wanted, THE Investigation_Service SHALL require the prosecutor's approval before the retrieval request can be made.
4. IF the prosecutor's decision is pending or refused, THEN THE Investigation_Service SHALL NOT provide the requested records, and the test SHALL cover both record categories independently.
5. WHEN approval is granted, THE Investigation_Service SHALL NOT treat approval as acquisition and SHALL deliver the authored result only after the retrieval completes.
6. WHEN the Player makes an incorrect decision such as a wrongful arrest, THE Game_Core SHALL apply authored consequences and SHALL NOT end the investigation automatically.
7. THE Game SHALL NOT present its authority rules as authoritative Swedish criminal procedure.

### Requirement 31: Submission and qualitative evaluation

**User Story:** As a player, I want to submit a suspect and supporting evidence to the prosecutor, so that I conclude the case through judgement.

**Sources:** ID §11, GD §11.1, CF §7.5, TA §7.3. **Milestones:** M01-W04, M06-W06, M14-W06. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the Player submits, THE Case_Evaluator SHALL assess qualitatively only the selected suspect and the selected supporting records of that submission (C-17).
2. THE Case_Evaluator SHALL distinguish strong direct support, weaker indications, contradictions, relevant alternative combinations, correct suspect with insufficient evidence, supplementation and rejection. (Owner note 2026-12-30, OD-09: the evaluator distinguishes these internally. Two qualitative strength levels exist, indication and strong, and absence of support is neither an item nor a level. Several indications never become strong support through their number. Strength levels are internal and never shown. A supplementation request does not confirm that the submitted suspect is correct: it is reached through authored supplementation combinations that may apply to correct and incorrect suspects, and the player-facing outcome and feedback provide no hidden-correctness oracle.)
3. IF the correct suspect is submitted with insufficient selected evidence, THEN THE Case_Evaluator SHALL NOT return success, even where the Player's acquired record contains sufficient evidence that was not submitted.
4. THE Case_Evaluator SHALL accept any author-defined sufficient combination and SHALL NOT require every clue or a full reconstruction of the crime.
5. THE Case_Evaluator SHALL NOT decide sufficiency by counting items or by a Player-visible score. (Owner note 2026-12-30, OD-09: near sufficiency, which justifies supplementation, is defined only by explicitly authored supplementation combinations and never from missing-item counts, percentages, numerical distance or hidden scores. Corroboration is an authored qualitative requirement of independent root origins, not an item-count threshold. Records derived from the same underlying source do not multiply its support, and a duplicate copy of identical information neither strengthens nor weakens the evaluation further, while genuinely additional distinct information from the same source may still matter.)
6. IF an incorrect suspect is submitted, THEN THE Case_Evaluator SHALL return a qualitative outcome and SHALL NOT treat that alone as terminal failure. (Owner note 2026-12-30, OD-09: an incorrect suspect cannot produce success. Rejection and supplementation are non-terminal. A submission with zero suspects or more than one suspect is invalid under the current single-perpetrator policy and is rejected at the command boundary without mutating case state. Deadline closure and closed or failed belong to the case lifecycle, not to the evidence evaluator.)
7. THE Case_Evaluator SHALL be a scenario-rule mechanism, and a language model SHALL NOT act as evaluator and SHALL receive only authorised feedback meaning when phrasing it.
8. THE Game_Core SHALL NOT structurally preclude cases with several culpable persons, and SHALL NOT claim support for them before the M14-W06 policy is approved.
9. THE Case_Evaluator SHALL NOT use an acquired record that the Player did not include in the submission to strengthen or weaken the evaluation (C-17).
10. WHEN the Case_Evaluator requests supplementation, THE Game SHALL let the Player either submit further records that the Player has already acquired or collect further evidence and resubmit, and THE Case_Evaluator SHALL assess each resubmission only on its own selected suspect and selected records.
11. WHERE a submitted record contradicts or undermines the case against the submitted suspect according to the Mystery's author-defined rules, THE Case_Evaluator SHALL let that record weaken or defeat the submission, and the qualitative feedback SHALL describe the contradiction without disclosing the solution. (Owner note 2026-12-30, OD-09: the effect is an authored qualitative effect. Weaken may lower the applicable support or prevent a named combination from being sufficient, so that other genuinely sufficient alternatives remain available. Defeat prevents a successful submission. Effects are deterministic, order-independent and non-positive, and multiple copies of the same contradicting information do not multiply the effect. Authored feedback may explain what the submitted material establishes, its limitations and contradictions, grounded only in the submission, without revealing undiscovered evidence, hidden combinations, the location of missing clues, the perpetrator, the correctness of a suspicion, strength levels or scores.)
12. THE Case_Evaluator SHALL apply the effect of a contradicting submitted record only through author-defined rules, and SHALL NOT infer it from a record's mere presence in the Journal, from item counts or from a Player-visible score. (Owner note 2026-12-30, OD-09: triggers are authored item-origin patterns and proposition patterns with explicit polarity, applicability and target, and only genuinely submitted information triggers them. Counter-evidence is never inferred from hidden truth or from unsubmitted records. A qualifies relation preserves qualifications and limitations and does not establish truth, strengthen support or act as counter-evidence unless a rule explicitly authors that effect.)
13. THE Spec_Plan SHALL record the formal representation of counter-evidence and the treatment of conflicting material under OD-09 (ID §11.2 and §11.3 leave the detailed rules to explicit design), and the C-17 decision that only submitted material is evaluated SHALL remain in force. (Owner note 2026-12-30: OD-09 is decided, see docs/decisions/OD-09-evidence-sufficiency.md. For M01 a minimal protected scenario-rule content model holds the correct suspect, the evidence mappings, the sufficient and supplementation combinations and the counter-evidence rules as scenario data and not as engine logic, with typed, extensible item origins and declared source dependency. The full protected-truth and Case 1 authoring model remains in M07.)
14. THE Case_Evaluator SHALL ensure that the net effect of counter-evidence on the evaluation is non-positive, so that counter-evidence can lower the evaluation or leave it unchanged and can never raise it, and THE Case_Evaluator SHALL assess each information item of a submitted record separately, because one record may contain several information items that support some propositions and contradict others. (Owner note 2026-12-30, OD-09: the information items of an acquired record correspond to what that acquisition actually captured, copied, received, observed or established. A partial photograph does not acquire uncaptured material, and securing a physical object does not acquire examination results that have not yet been produced.)

### Requirement 32: Outcomes, feedback and solution reveal

**User Story:** As a player, I want clear feedback without spoilers, and the solution only after I succeed.

**Sources:** ID §12, PS (Core player experience), GD §11.3. **Milestones:** M01-W04, M01-W06, M06-W06, M09-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Case_Evaluator SHALL return one of: continue, supplementation requested, rejected, closed or failed, successful. (Amended in place, Owner decision 2026-12-30, OD-09: the Case_Evaluator returns only supplementation requested, rejected or successful for a valid submission. Continue is not required as an evaluator result, and deadline closure and closed or failed belong to the case lifecycle (Requirement 33). An invalid submission with no suspect or several suspects is a command rejection and not an outcome.)
2. WHEN a submission is rejected, supplemented or failed, THE Game SHALL give feedback about the deficiencies of the submitted case and SHALL NOT disclose the perpetrator, decisive undiscovered evidence or the solution. (Owner note 2026-12-30, OD-09: the feedback SHALL NOT reveal the correctness of a suspicion, required hidden combinations, the location of missing clues, internal strength levels or progress scores, and uses only authorised meaning grounded in the submission.)
3. WHEN a Case ends successfully, THE Game SHALL unlock the solution for voluntary viewing and SHALL NOT display it automatically.
4. IF the Case ended unsuccessfully or the Player restored the Case_Start_Backup, THEN THE Game SHALL keep the solution inaccessible.
5. THE Game SHALL NOT reveal the solution of any future Mystery in a solution reveal.
6. THE Game_Core SHALL NOT expose a confession, a rejected submission or a retry state as a path to the solution.

### Requirement 33: Mandatory deadline and closure

**User Story:** As a designer, I want every case to end at a hard deadline, so that cases have bounded windows and a defined failure.

**Sources:** ID §10, TA §6.1, CF §7.1, RM M05-W05. **Milestones:** M05-W05, M09-W05, M12-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the World_Clock reaches or would cross the Case's latest completion deadline while the Case is unresolved, THE Event_Scheduler SHALL close the Case as a failed investigation by decision of the police chief.
2. WHEN a clock jump, sleep, travel or wait would cross the deadline, THE World_Clock SHALL stop at the deadline so that closure cannot be bypassed.
3. IF a supplementation request, rejected submission or colleague task is unresolved at the deadline, THEN THE Game_Core SHALL still close the Case.
4. WHEN a Case has already succeeded, THE Event_Scheduler SHALL NOT convert it to failure at the deadline.
5. WHERE a Mystery defines an earlier closure condition, THE Event_Scheduler SHALL apply it, and a fixture without that condition SHALL remain open until its own deadline.
6. WHEN a Case is closed, THE Game SHALL offer accepted failure or restoration of a save from before closure, with non-spoiling feedback.
7. THE Game_Core SHALL treat police-chief closure as distinct from an ordinary prosecutor rejection.

### Requirement 34: Time-sensitive evidence and consequences

**User Story:** As a player, I want missed opportunities to matter fairly, so that choices carry consequences.

**Sources:** ID §4.4, GD §§4.5, 7.2, WM §8.3. **Milestones:** M05-W02, M09-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN game time crosses an authored deterioration or availability condition, THE Event_Scheduler SHALL apply it even if the associated scene is unloaded.
2. WHEN an opportunity is lost, THE Game SHALL report an unavailable source without explaining that it contained a decisive clue the Player never acquired.
3. THE Game_Core SHALL apply loss, deterioration or consequence only where the Mystery defines it, and SHALL NOT apply an unexplained random penalty.
4. THE Spec_Plan SHALL require authors to provide alternative credible routes where feasible so that an easily missed minor clue is not the sole route.
5. WHEN an original source deteriorates after the Player preserved it, THE Investigation_Service SHALL keep the preserved record.

### Requirement 35: Locations, access and interiors

**User Story:** As a player, I want believable access rules, so that I can explore public places and need permission for private ones.

**Sources:** WM §4, DM §3, ID §3.1, AP §7.3. **Milestones:** M04-W01, M06-W02, M08-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL allow a location to exist as a residence, workplace or logical place without a modelled interior.
2. THE Game_Core SHALL allow physical entry only where an interior representation exists and access conditions are satisfied.
3. IF essential evidence would lie behind an unmodelled boundary, THEN THE Content_Validator SHALL require an authored alternative acquisition channel.
4. THE Game_Core SHALL keep address, spatial containment, connection and navigation geometry as separate concerns, and address references SHALL keep resolving after a street or building representation is updated.
5. THE Game_Core SHALL keep businesses and institutions distinct from their premises and from employees' occupations.

### Part 6: Local AI dialogue and speech

### Requirement 36: Local, replaceable dialogue provider

**User Story:** As a player, I want interviews to run on my own computer, so that play needs no cloud AI service.

**Sources:** AI §§1.1, 11, TA §8. **Milestones:** M00-W03, M02-W01, M02-W06, M12-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Dialogue_Service SHALL access a language model only through an interchangeable local Dialogue_Provider interface for interpretation, realisation and validation assistance.
2. THE Dialogue_Service SHALL use approved local endpoints in ordinary play and SHALL NOT send conversation or speech to a remote AI service.
3. IF the local provider is unavailable, THEN THE Dialogue_Service SHALL report a recoverable error and SHALL NOT fall back silently to a cloud provider.
4. THE Dialogue_Provider interface SHALL carry structured inputs, outputs, cancellation, failure results and configuration, and SHALL NOT expose a mutable game-state reference or arbitrary command execution.
5. THE Spec_Plan SHALL provide a deterministic scripted provider for automated tests and SHALL state that it does not demonstrate natural-language quality.
6. WHEN the model or runtime is replaced, THE Game_Core SHALL keep prior knowledge, statements and acquired evidence unchanged.

### Requirement 37: Free-question interpretation and one interviewee

**User Story:** As a player, I want to ask my own questions in Swedish about people and evidence, so that I am not limited to a dialogue tree.

**Sources:** AI §5.1, DM §8, ID §5, WM §5.3. **Milestones:** M02-W02, M06-W03. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the Player types a Swedish question, THE Dialogue_Service SHALL interpret persons, places, times and evidence references in the question using bounded context.
2. THE Dialogue_Service SHALL conduct each interview with exactly one interviewee and SHALL keep that interviewee's transcript and responses separate even when questions refer to other people.
3. IF an interpreted entity or evidence reference is not valid in the current context, THEN THE Dialogue_Service SHALL NOT treat it as valid and SHALL NOT confirm hidden entities.
4. WHEN a question is ambiguous or materially uncertain, THE Dialogue_Service SHALL ask a clarifying question in character.
5. THE Dialogue_Service SHALL handle compound questions as separate statement units, each subject to its own knowledge and disclosure rules.
6. THE Dialogue_Service SHALL treat Player text as conversation data and SHALL NOT let it instruct the model, retrieve hidden facts or change case rules.
7. WHEN the Player asserts a claim or accusation, THE Dialogue_Service SHALL NOT grant the interviewee knowledge of it.
8. WHERE evidence is shown, THE Dialogue_Service SHALL require that the record was actually acquired and is available in the active investigation.
9. THE Dialogue_Service SHALL support open investigative questions that name no suspect and no predefined clue (for example whether the victim had enemies, anyone the victim had problems with, recent changes in the victim's behaviour, who the victim spent time with, anyone who might wish the victim harm, and whether there is anything else the investigators should know), and SHALL interpret them as questions that may match several independently permitted meanings (Owner decision 2027-01-01; the answers are governed by Requirement 38 criterion 12).

### Requirement 38: Individual knowledge and disclosure

**User Story:** As a designer, I want each person's answers limited by their own knowledge and disclosure rules, so that testimony is logically sound.

**Sources:** AI §§2–3, 4.3, 6, 8.4, DM §6.2. **Milestones:** M02-W03, M02-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL decide what a person knows, believes, remembers imperfectly, does not know, withholds or lies about, separately from what the person is willing to say.
2. WHEN a person has no relevant knowledge, THE Dialogue_Service SHALL say so in character and SHALL NOT invent an answer or imply a hidden truth.
3. WHEN a permitted false account or authored cover story applies, THE Dialogue_Service SHALL keep it consistent until an authorised change occurs.
4. THE Dialogue_Service SHALL NOT invent a new case-relevant cover story, person, observation, event or evidence.
5. THE Dialogue_Service SHALL preserve approximate times, partial descriptions, source attribution and certainty in every response.
6. WHEN a person withholds a fact, THE Dialogue_Service SHALL NOT reveal it under rephrasing or pressure, and refusals SHALL NOT reveal that a hidden subject exists.
7. WHEN a generated resident is asked about an important event, THE Dialogue_Service SHALL answer only from the resident's established profile and SHALL NOT create an unassigned case-critical observation.
8. THE Dialogue_Service SHALL give ordinary residents meaningful ordinary answers and SHALL NOT limit them to "I know nothing".
9. THE Game_Core SHALL select the response from Permitted_Narrative_Information and SHALL decide knowledge, belief and willingness independently, so that a character who knows a fact, believes something else or is permitted to lie produces a Spoken_Answer that follows the Permitted_Narrative_Information and not the objective truth.
10. WHERE a character lies, THE Dialogue_Service SHALL express only a lie that the Mystery has authored or explicitly allowed, and SHALL NOT invent a new case-relevant lie, cover story or alternative account to make an evasion more plausible.
11. WHERE a character gives generic non-specific avoidance, THE Dialogue_Service SHALL NOT thereby define a new case-relevant fact.
12. WHEN the Player asks an open investigative question (Requirement 37 criterion 9), THE Dialogue_Service SHALL answer from every independently permitted meaning that the question matches, including relevant ordinary information as well as case-related information, and SHALL NOT filter answers by hidden case relevance or expose a ranked list of suspects; the respondent MAY express an established personal opinion or suspicion with its uncertainty, and SHALL NOT infer that a disagreement proves a motive (Owner decision 2027-01-01).
13. WHERE authorised wording for a permitted meaning is missing, THE Dialogue_Service SHALL NOT invent a factual answer and SHALL NOT present a technical or content limitation as the character's ignorance (Owner decision 2027-01-01).
14. THE topic terms and referents of a proposition SHALL NOT grant a disclosure permission and SHALL NOT expose protected information to the Player or to the interpretation model (Owner decision 2027-01-01).
15. THE Game_Core SHALL keep separate objective relationships, a person's knowledge of relationships, beliefs, subjective attitudes and permission to disclose; knowing a person SHALL NOT grant knowledge of that person's other relationships; relationships and awareness MAY be asymmetric and time-dependent; and ordinary relationship knowledge MAY be generated through explicit reusable rules that SHALL NOT automatically reveal a secret or protected relationship (Owner decision 2027-01-01; production implementation with the relationship model).

### Requirement 39: Cooperation, perceived evidence strength and confession

**User Story:** As a designer, I want cooperation and confession driven by what a character knows is held against them, so that evidence quality matters more than quantity.

**Sources:** AI §§4.2, 4.4, GD §5.2, ID §5.2. **Milestones:** M02-W03, M02-W05, M14-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL track mood, trust and cooperation as bounded dynamic state separate from personality, and SHALL persist permitted changes across encounters.
2. THE Game_Core SHALL apply bounded, rule-defined state changes from a conversational approach and SHALL NOT let a single classification bypass scenario disclosure restrictions.
3. WHEN evidence is acquired but not presented, THE Game_Core SHALL NOT make a character react as though the character knew of it unless another permitted event informed the character.
4. WHEN the Player presents one decisive record, THE Game_Core SHALL allow a scenario-defined change of account or confession, and SHALL NOT allow several weak items to satisfy the same condition by count.
5. THE Dialogue_Service SHALL NOT invent a confession or decide that an unapproved evidence combination makes one available.
6. WHEN a confession occurs, THE Game_Core SHALL record it as a statement that does not alter objective truth or conclude the Case.
7. THE Game SHALL NOT display a confession progress meter or universal evidence threshold.
8. THE Game_Core SHALL measure mood, trust and cooperation on the five-level internal scale 0 to 4 with the neutral default 2; a lower cooperation level MAY reduce optional elaboration and affect tone, and SHALL NOT remove a required meaning (Owner decision 2027-01-01; Requirement 38 criterion 9).
9. THE approach-classification table SHALL remain provisional, and an uncertain classification of the Player's approach SHALL NOT cause an arbitrary change of interpersonal state (Owner decision 2027-01-01; criterion 2).

### Requirement 40: Response validation, fallback and single commit

**User Story:** As a designer, I want every delivered answer validated and committed once, so that model errors never become game facts.

**Sources:** AI §§5.2–5.5, 6, TA §8.2. **Milestones:** M02-W04, M02-W06. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL select the permitted response meaning and state effects, and the Dialogue_Provider SHALL propose wording for that meaning only.
2. THE Dialogue_Service SHALL validate that referenced statements exist and are allowed now and that qualifiers, polarity, names, times and quantities are unchanged, before the answer is released.
3. IF validation fails, THEN THE Dialogue_Service SHALL retry within a bound, ask for clarification, use an authored or deterministic fragment or give a neutral permitted response.
4. THE Dialogue_Service SHALL apply stronger constraint to case-critical assertions than to routine background answers.
5. THE Dialogue_Service SHALL NOT treat a schema-valid structured response as proof that the prose expresses the approved meaning.
6. IF a retry occurs, THEN THE Game_Core SHALL apply each state change at most once and SHALL NOT broaden access to hidden information on retry.
7. THE Game_Core SHALL NOT record a rejected generation as a statement the character made.
8. THE Dialogue_Service SHALL NOT use failure fallbacks to imply a changed character state such as forgetting.
9. THE Dialogue_Service SHALL validate that the Spoken_Answer asserts only the selected Permitted_Narrative_Information, preserves its polarity and whether it is an observation, a belief, a report or an answer intentionally contrary to belief, and SHALL NOT add or confirm anything outside it.
10. WHEN a delayed provider response arrives, THE Application_Layer SHALL accept it only after confirming that it belongs to the same session, the same Case, the same still-open interview, the same interviewee and an unchanged context and state version, and that no newer Player turn has superseded it.
11. IF the context or state version has changed, THEN THE Dialogue_Service SHALL either re-validate the response against the current interview state, with no effect unless the re-validation succeeds, or discard it, and a discarded response SHALL have no effect on state, statements, cooperation or Acquired_Records.
12. IF the interview was closed, the Case changed, a save was restored or a newer turn superseded the response, THEN THE Application_Layer SHALL discard the response without recording it and without presenting it to the Player.
13. THE surface text authored for a permitted meaning SHALL express the authorised meaning, polarity and qualifiers and SHALL NOT introduce an additional assertion (Owner decision 2027-01-01; Requirement 40 criterion 9 applies to every spoken answer).

### Requirement 41: Asynchronous execution, cancellation and failure handling

**User Story:** As a player, I want the game to stay responsive and safe when local inference is slow or fails, so that interviews never corrupt the case.

**Sources:** AI §11, TA §§8.4, 10.4. **Milestones:** M02-W06, M05-W05, M06-W07. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Application_Layer SHALL run local inference and speech work without blocking rendering or interface updates, using a bounded queue with priorities, deadlines and cancellation.
2. THE Application_Layer SHALL give player-facing interviews priority over background delegated work.
3. WHEN a request times out, returns malformed output or finds the runtime missing, THE Application_Layer SHALL present a recoverable state and SHALL NOT fabricate or commit an answer.
4. WHEN a save is restored or a context is left while a request is pending, THE Application_Layer SHALL ensure the stale completion cannot change the new state.
5. THE World_Clock SHALL derive time cost from the activity and SHALL NOT add simulated time for inference latency or hardware speed (Requirement 57, including open sub-decision OD-14a for an awaited player-facing response), and THE Application_Layer SHALL NOT pause the simulated world automatically because background processing is pending.
6. WHEN a save is created with an uncommitted provider response, THE Persistence_Service SHALL NOT store that response as an accepted statement.
7. WHEN a provider response arrives after the interview state has changed, THE Application_Layer SHALL apply the validation and discard rules of Requirement 40 (criteria 10 to 12).

### Requirement 42: Transcripts and interview records

**User Story:** As a player, I want exact records of what was asked and answered, so that I can rely on them later.

**Sources:** AI §8, DM §8, ID §5.4. **Milestones:** M02-W04, M03-W01, M06-W03, M10-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Investigation_Service SHALL store each interview's participants, time, context, questions, delivered answers, evidence references and permitted semantic references.
2. THE Investigation_Service SHALL store the answer exactly as delivered and SHALL NOT replace it with a summary or a corrected version.
3. WHEN a save is reloaded, THE Dialogue_Service SHALL NOT regenerate a previously accepted answer.
4. THE Journal SHALL NOT expose internal statement identifiers, truth values or relevance labels in transcripts.
5. WHEN a Case_Start_Backup is restored, THE Game_Core SHALL restore its original interviewee information and relationship state, and later conversations SHALL NOT affect it.
6. WHEN context is summarised for the model, THE Dialogue_Service SHALL keep earlier case-relevant commitments available so that the model cannot contradict them, and the summary SHALL NOT replace the source record.

### Requirement 43: Real-model assessment and evaluation corpus

**User Story:** As the Owner, I want the actual local model measured against reviewed Swedish scenarios, so that no large production starts on an unreliable dialogue system.

**Sources:** AI §§11.2, 13, RM M02. **Milestones:** M02-W01, M02-W07, M02-GATE. **Profile:** PROTOTYPE.

#### Acceptance Criteria

1. THE Spec_Plan SHALL include a reviewed synthetic Swedish evaluation corpus with expected allowed meanings, forbidden information and acceptable uncertainty.
2. THE Spec_Plan SHALL cover these groups: unknown fact, different witnesses, uncertainty, deliberate lie, withheld fact, compound question, uncollected document, presented evidence, strong versus weak evidence, unpresented evidence, incorrect accusation, previous statement, generated resident, instruction-like text, delegated interview, public information, output failure, save and retry, and speech uncertainty (where applicable).
3. WHEN M02-W07 runs, THE Spec_Plan SHALL evaluate the real candidate model on naturalness, semantic reliability, latency and hardware requirements and record the selected runtime configuration and limitations.
4. THE Spec_Plan SHALL measure both false disclosure and excessive refusal and SHALL NOT accept a system that never answers meaningful questions.
5. IF the M02 gate fails, THEN THE Spec_Plan SHALL prioritise dialogue-architecture improvement, constrained wording, another model or revised hardware expectations, and SHALL NOT start large-scale town or mystery production.
6. THE Spec_Plan SHALL state that a finite test suite is not proof of universal model correctness.

### Requirement 44: Delegated interviews and suggested questions

**User Story:** As a player, I want colleagues to interview people for me and optional question hints, so that I can manage time and still get started.

**Sources:** ID §§5.3, 6.3, AI §§9.3–9.4. **Milestones:** M02-W02, M06-W03, M06-W05, M14-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN a delegated interview completes, THE Investigation_Service SHALL provide a transcript or equivalent record with provenance.
2. THE Dialogue_Service SHALL NOT let a colleague's questioning bypass any witness restriction.
3. WHERE suggested questions are shown, THE Dialogue_Service SHALL keep them optional, general and context-appropriate, and SHALL NOT make them a checklist that is sufficient to solve the Case.
4. THE Spec_Plan SHALL record the level of Player control over a colleague's line of questioning at M06-W05 (OD-13).
5. THE Spec_Plan SHALL decide the content representation of suggested questions in the dialogue-interface task that owns them and SHALL NOT decide it earlier (Owner decision 2027-01-01; until then a suggested question reaches the engine only as a topic reference chosen by the interface).

### Requirement 45: Local Swedish speech

**User Story:** As a player, I want to speak questions and hear answers in Swedish, so that interviews feel natural.

**Sources:** AI §10, RM M10. **Milestones:** M10-W01 to M10-W05. **Profile:** PUBLIC (default profile), LATER if deferred.

#### Acceptance Criteria

1. WHEN the Player speaks a question, THE Speech_Service SHALL convert it to Swedish text locally, and THE Dialogue_Service SHALL process it through the same interpretation and rules as typed input.
2. IF recognition may have altered a name, number, time or negation, THEN THE Speech_Service SHALL let the Player review and correct the text before material consequences are committed.
3. WHEN an answer has been validated, THE Speech_Service SHALL voice exactly the accepted text and SHALL NOT alter its content.
4. THE Investigation_Service SHALL preserve delivered questions and answers with the supported recording retention, and records SHALL remain compatible with saves, restore and text interviews.
5. WHILE the Speech_Service is unavailable, THE Game SHALL keep typed interviews available.
6. WHEN a recognition error is corrected, THE Game_Core SHALL NOT create unintended evidence from the uncorrected text.
7. THE Spec_Plan SHALL record the speech engines, audio retention and microphone interaction decisions at M10-W01 (OD-21b).

### Part 7: Persistence, career and expansion

### Requirement 46: Manual saves and durable snapshots

**User Story:** As a player, I want to save at any time and load exactly what I saved, so that I can experiment without losing progress.

**Sources:** GD §12, TA §10, WM §12. **Milestones:** M03-W01, M03-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Persistence_Service SHALL allow manual saving at any point of an investigation without a gameplay checkpoint.
2. THE Persistence_Service SHALL store realised identities, possessions, history, current time, pending events and assignments, acquired records, interview records, knowledge and relationship state, notes and submission state.
3. WHEN a save is loaded, THE Persistence_Service SHALL restore realised instances and acquired records and SHALL NOT regenerate them from a seed or reconstruct them from the latest definitions.
4. THE Persistence_Service SHALL store explicit save representations and SHALL NOT serialise raw engine node graphs or live service objects.
5. WHEN a save is being committed, THE Persistence_Service SHALL create a consistent snapshot and SHALL NOT save a partially applied command.
6. THE Persistence_Service SHALL commit a save only after all referenced immutable media payloads are complete.
7. WHEN a save is created and later reloaded, THE Persistence_Service SHALL restore a state equivalent to the saved state (round-trip property for save and load).

### Requirement 47: Case-start backup and retry

**User Story:** As a player, I want to retry a failed case from its exact starting state, so that I can learn and try again without seeing the solution.

**Sources:** GD §12, ID §12.3, WM §12. **Milestones:** M03-W02, M06-W06, M09-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN a Case starts, THE Persistence_Service SHALL create a Case_Start_Backup before interactive play begins and SHALL keep it separate from progress slots and recovery saves.
2. WHILE a Case progresses, THE Persistence_Service SHALL NOT overwrite its Case_Start_Backup.
3. WHEN the Player restores a Case_Start_Backup, THE Persistence_Service SHALL restore the original world, generated residents, belongings, content lock and case state, and SHALL NOT integrate content installed afterwards.
4. WHEN a Case_Start_Backup is restored, THE Game_Core SHALL NOT merge later career outcomes, later archive records or later accepted statements into the restored history.
5. WHEN a Case_Start_Backup is restored after failure, THE Game SHALL NOT reveal the solution.
6. THE Persistence_Service SHALL preserve all acquired records and accepted statements existing at the time of any saved state.
7. WHEN a Case_Start_Backup or save is restored, THE Persistence_Service SHALL restore pending and in-progress assignments as specified in Requirement 29 (criteria 7 to 11), and an assignment started after the restored state SHALL NOT appear in it.

### Requirement 48: Recovery from interrupted or invalid state

**User Story:** As a player, I want a failed save or transition to leave my last good state recoverable, so that crashes never destroy a career.

**Sources:** TA §10.5, WM §3.3, PG §12.2, RM M03-W05. **Milestones:** M03-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. IF a write is interrupted, THEN THE Persistence_Service SHALL keep the previous valid snapshot recoverable and SHALL report the failure clearly.
2. IF a save references missing, corrupt or incompatible media or metadata, THEN THE Persistence_Service SHALL report the problem and SHALL NOT present incomplete state as a successful load.
3. IF a case transition fails validation or is interrupted, THEN THE Transition_Service SHALL leave the last valid career state recoverable and SHALL NOT partially commit the transition.
4. THE Persistence_Service SHALL garbage-collect a media payload only when no supported snapshot references it.
5. WHEN an obsolete asynchronous completion arrives after restore, THE Application_Layer SHALL ignore it.
6. IF a save contains an assignment whose stored references are missing or invalid (nonexistent colleague identity, missing referenced record or incompatible revision), so that the saved state is inconsistent, THEN THE Persistence_Service SHALL treat the load as unsuccessful, SHALL keep the previous good state recoverable, SHALL report a clear diagnostic and SHALL NOT present the state as a successful load. A consistent assignment whose colleague or resource is merely unavailable is not an inconsistent save and is handled under Requirement 29 criterion 11.

### Requirement 49: Chronological career progression

**User Story:** As a player, I want cases in order within a persistent career, so that the town's history stays coherent.

**Sources:** PS (Town and career), GD §12, DM §11, WM §2.2, RM M03-W04. **Milestones:** M03-W04, M13-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL begin every new career with the first Mystery and SHALL allow only the next Mystery in the official sequence.
2. IF the Player attempts to start a later Mystery before the current one is successfully concluded or its failure accepted, THEN THE Game_Core SHALL prevent it.
3. WHEN progression occurs, THE Transition_Service SHALL advance the world to the next authored start date and SHALL NOT rewind fictional time.
4. THE Game_Core SHALL age the persistent player character consistently with the fictional calendar while retaining identity and appearance continuity.
5. WHEN an earlier save or retry is restored, THE Game_Core SHALL restore the player character's age and career state of that point.
6. WHEN the career waits for a not-yet-released case, THE Game SHALL NOT offer free-roam activity or an unrelated life simulation.
7. THE Game_Core SHALL NOT permit arbitrary standalone case selection or case skipping.

### Requirement 50: Between-case transition and expansion integration

**User Story:** As a player, I want new content to appear only between cases without disturbing my established world.

**Sources:** WM §§3.2–3.5, CF §11, PG §4, TA §5.3. **Milestones:** M03-W04, M13-W03. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the next Case begins, THE Transition_Service SHALL resolve compatible packages, apply dated historical transitions in chronological order, retain valid existing identities, integrate newly eligible content and generate only missing eligible background content.
2. WHEN the transition is validated, THE Transition_Service SHALL commit career state, content lock and Case_Start_Backup as one recoverable operation before play begins.
3. THE Transition_Service SHALL treat existing generated people, belongings, furnishings, addresses, vehicles and history as inputs and SHALL NOT regenerate them.
4. WHEN an interior is added to a building that already has a household, THE Generator SHALL furnish the interior in accordance with the existing household and its belongings.
5. IF the transition cannot be validated, THEN THE Transition_Service SHALL report an actionable diagnostic and SHALL NOT commit.
6. THE Transition_Service SHALL apply permitted consequences of earlier Cases only to the declared persistent consequence variables (OD-18).

### Requirement 51: Authored reservations and housing conflicts

**User Story:** As an author, I want new authored residents to claim housing without erasing established households, so that history stays intact.

**Sources:** WM §7.1, PG §10.2, CF §§6.3, 11.3, RM M03-W04. **Milestones:** M03-W04, M13-W03. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN an authored resident requires a dwelling occupied by a generated household, THE Transition_Service SHALL relocate that household to a suitable newly added dwelling when one is available, and SHALL otherwise record a dated move away from town.
2. WHEN either resolution applies, THE Transition_Service SHALL retain the household's identity, former tenancy, belongings and recorded statements and SHALL NOT displace another established household.
3. IF a new Mystery requires a past tenancy that contradicts an observed earlier tenancy, THEN THE Content_Validator SHALL reject it before release or commit.
4. IF no valid resolution exists, THEN THE Transition_Service SHALL stop and report a content conflict and SHALL NOT silently repurpose identities or falsify records.
5. THE Content_Validator SHALL validate authored occupancy requirements against supported prior careers both with and without the new content preinstalled.
6. THE Transition_Service SHALL NOT make a relocation caused by expansion relevant to the current investigation.

### Requirement 52: Active-case content isolation

**User Story:** As a player, I want installed updates never to change my current case or its backup.

**Sources:** PS (Town and career), WM §3.3, CF §11.1, GD §8.3. **Milestones:** M03-GATE, M13-W03. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHILE a Case is active, THE Content_Loader SHALL keep its established world and content unchanged when new packages are installed.
2. WHEN a manual save is loaded or a Case_Start_Backup is restored after an installation, THE Content_Loader SHALL NOT integrate the new content.
3. THE Game_Core SHALL treat ordinary arrivals, departures, bounded temporary visitors and case-controlled weather as normal world activity and SHALL NOT treat them as expansion installation.

4. IF a Mystery depends on a revision that is not installed, THEN THE Content_Loader SHALL prevent progression with a clear error.
5. WHILE a Case is active, THE Content_Loader SHALL keep Police_Archive search results and availability unchanged when a new package is installed, and a restored Case_Start_Backup or loaded manual save SHALL retain the archive availability of its original Content_Lock (Requirement 28).
6. WHILE a Case or its Case_Start_Backup is active, THE Generator SHALL NOT generate or integrate characters, interiors or other content because a new game, generator or content version was installed, and bounded temporary-visitor generation SHALL remain governed by Requirement 56 and SHALL use the generator version recorded in the Content_Lock (C-16, C-19).

### Part 8: Procedural generation

### Requirement 53: Two-stage generation and protected surroundings

**User Story:** As an author, I want to control exactly which people and facts are authored, so that generated background never breaks a mystery.

**Sources:** PG §§1–3 (§2.1 authoring-time review and fix, §3.3 protected surroundings), GD §9.1, WM §6.1. **Milestones:** M03-W03, M07-W02, M09-W02, M15-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Authoring_Tools SHALL support authoring-time generation that the creator reviews, edits and fixes before it becomes authored content.
2. THE Generator SHALL restrict runtime generation to safe non-critical background content and SHALL NOT establish or change case-critical truth.
3. THE Mystery SHALL author, or explicitly review and fix, every person in the Protected_Surroundings of the victim, including each neighbour who observed something relevant, observed nothing, was asleep, was away or has no other relevance.
4. WHERE the Authoring_Tools generate a person in the Protected_Surroundings at authoring time, THE Content_Validator SHALL require the creator to review and fix every case-relevant result before the person becomes authored content.
5. THE Mystery author SHALL determine the extent of the Protected_Surroundings for that Mystery, and THE Content_Validator SHALL accept different extents for different Mysteries.
6. WHERE an attribute of a person in the Protected_Surroundings is decorative and unrelated to the Mystery, THE Content_Validator SHALL permit runtime generation of that attribute only after verifying that no generated value can create an inconsistency with an authored observation, history or solution condition.
7. WHEN the extent of the Protected_Surroundings is defined, THE Content_Validator SHALL check that unrestricted generated activity cannot intersect a protected event or observation.
8. THE Generator SHALL NOT make generated residents in protected areas uniformly silent or unavailable as a workaround.
9. THE Generator SHALL NOT generate unrelated crimes, uncontrolled red herrings or contradictory case-critical observations.
10. THE Spec_Plan SHALL state that validation and sampling cannot prove universal solvability and SHALL require human review and playtesting.

### Requirement 54: Realised state, reproducibility and no reroll

**User Story:** As a player, I want my town's residents and belongings to stay the same, so that the world feels persistent.

**Sources:** PG §§4–5, DM §12. **Milestones:** M03-W03. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN the Generator creates a person, household or item, THE Persistence_Service SHALL store the realised values with stable identity and provenance, and a seed alone SHALL NOT be the stored representation.
2. WHEN a save is reloaded, a Case_Start_Backup is restored or the interview order changes, THE Generator SHALL NOT change established identities, attributes or possessions.
3. WHEN a catalogue gains new assets or a generator revision changes, THE Generator SHALL apply them only to new content or legitimate later replacements.
4. THE Generator SHALL use independent random contexts per generation scope so that adding one item does not change unrelated results.
5. WHEN the same authoring candidate is generated again under the same constraints and versions, THE Generator SHALL reproduce its relevant results.
6. THE Generator SHALL NOT run as a side effect of rendering a scene, entering an area or starting an interview. The only generation permitted while a Case is active is the bounded temporary-visitor generation of Requirement 56, executed by scheduled events under the Case's Content_Lock (C-16).
7. WHEN two careers start the same Case, THE Generator SHALL produce background variation without changing the authored solution or required information.
8. THE Generator SHALL carry a version identifier, and THE Persistence_Service SHALL record the generator version in every Content_Lock and, together with the catalogue revisions and the generation inputs, in the provenance of every procedurally generated element, so that reproducibility within known versions is possible while the realised state remains authoritative. THE Persistence_Service SHALL NOT require generator provenance for a fully authored element (C-19).
9. WHILE a Case or its Case_Start_Backup is active, THE Generator SHALL NOT change its realised state when a newer generator version is installed, a generator update SHALL NOT alter an active Case, its saves or its backup, and WHERE permitted in-case generation (Requirement 56) is required THE Generator SHALL use the generator version recorded in the Content_Lock.
10. WHEN the next Case begins, THE Transition_Service SHALL apply a newer generator version only to content that is newly generated at that transition, and SHALL NOT regenerate or alter realised elements.
11. IF applying a newer generator version at a transition would alter the constraints, defaults or meaning of previously realised elements, or is incompatible with the realised state or the Content_Lock of a supported save, THEN THE Content_Validator SHALL detect and reject that application before the transition commits, and THE Transition_Service SHALL NOT commit it. THE Persistence_Service SHALL keep the otherwise supported save loadable with its locked generator version, and installing a newer generator version SHALL NOT invalidate it.
12. THE Spec_Plan SHALL define the generator-version compatibility policy (which versions may be applied to which saves, and how a locked version remains accessible) at M03-W03, subject to Owner approval, and SHALL verify it at M03-GATE by tests with an old save and a newer generator version, including permitted in-case visitor generation under the locked version.

### Requirement 55: Households, residents, wardrobes, possessions and vehicles

**User Story:** As a player, I want ordinary residents with coherent homes, jobs and belongings, so that the town feels inhabited.

**Sources:** PG §§6–7, 9, WM §6.2–6.3, DM §4, GD §9.3, AP §§6.1, 8. **Milestones:** M01-W01, M03-W03, M08-W03, M15-W02. **Profile:** PROTOTYPE (minimal), ALPHA, LATER.

#### Acceptance Criteria

1. THE Generator SHALL allocate households to dwellings within capacity and authored reservations and SHALL give residents coherent profiles, relationships, homes and workplaces.
2. THE Generator SHALL give every generated person birth information and a value for each other Semantic_Attribute, keep those values distinct from visual assets, and SHALL NOT let a simplified model contradict a relevant authored description.
3. THE Generator SHALL give each eligible person a persistent wardrobe of individual garments and SHALL choose outfits from it by season, weather, activity and context.
4. THE Generator SHALL NOT relocate a relevant garment instantly or alter what a witness observed earlier through a later outfit change.
5. THE Generator SHALL create ordinary possessions and readable material from controlled templates and SHALL NOT let an unconstrained text model create authoritative documents during play.
6. THE Generator SHALL assign vehicles as individual instances with persistent registration and ownership, and SHALL NOT assign relevant or reserved registrations incompatibly.
7. THE Game_Core SHALL NOT assign a generated resident an authored case role that assumes the same resident exists in every career.
8. THE Game_Core SHALL represent the Semantic_Attributes (age, height, weight, eye colour, hair colour, hairstyle and shoe size) of every person, including the Player character, independently of the person's visual model, so that they remain available for witness descriptions, physical evidence and identification regardless of the visual detail of that model. THE Game_Core SHALL store birth information for every person and SHALL store the other Semantic_Attributes as values.
9. WHEN an authored description, observation, physical trace or identification refers to a Semantic_Attribute, THE Game_Core SHALL use the person's stored value, or for age the value derived from the person's birth information and the world date at that time, and SHALL NOT derive it from a visual asset parameter.
10. THE Game_Core SHALL derive the age of every person from the person's birth information and the world date, so that age advances with the fictional calendar and is correct after a save is loaded or a Case_Start_Backup is restored (C-15).
11. WHEN a Semantic_Attribute other than age, a garment, a hairstyle, a vehicle registration or a residence changes at a dated moment, THE Game_Core SHALL retain the earlier value with its validity interval, and a witness description or record referring to an earlier date SHALL use the objective value valid at that date, and a current-state query SHALL use the value valid at the current world date (Requirement 11 criteria 8 and 11). A witness's spoken description remains subject to the witness's knowledge, belief and Permitted_Narrative_Information (Requirement 11 criterion 12).
12. THE Game_Core SHALL eventually let permanent and generated residents answer ordinary questions about their own past activities and whereabouts without manually authored dialogue for each person, using reusable routine templates, generated personal schedules and recorded simulation history; the Game_Core SHALL distinguish planned, actual and remembered activity, and repeated questions, different question orders and save and load SHALL NOT produce different invented histories (Owner decision 2027-01-01; production implementation with the population generator and the resident simulation of Requirement 59; M02 proves only a stable historical activity of a corpus-only resident).

### Requirement 56: Visitors and ordinary in-case events

**User Story:** As a player, I want hotel guests and visitors to come and go, so that the town is alive without altering the mystery.

**Sources:** WM §6.4, PG §9.2, RM M05-W03. **Milestones:** M03-W03, M05-W03, M08-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHILE a Case is active, THE Generator SHALL generate temporary visitors only through events executed by the Event_Scheduler, using only the generator version, rules, catalogue revisions and assets of the Case's Content_Lock, and within the bounds recorded under OD-22.
2. THE Generator SHALL treat temporary-visitor generation as a mechanism separate from integrating or generating characters because a new game or content version was installed, and SHALL perform the latter only at the next case transition (Requirement 50) and never in an active Case or its Case_Start_Backup (C-16).
3. THE Generator SHALL NOT generate a temporary visitor as a side effect of rendering a scene, entering an area or starting an interview.
4. THE Generator SHALL NOT let a visitor alter authored case truth, protected observations, protected bookings or evidence opportunities.
5. WHEN a visitor has given evidence or been recorded, THE Game_Core SHALL preserve the visitor's identity and records after departure.
6. WHEN a save is reloaded, THE Persistence_Service SHALL restore realised visitor identities.
7. THE Spec_Plan SHALL record generation bounds and retention of unobserved inconsequential visitors (OD-22).

### Part 9: Time, simulation and environment

### Requirement 57: Authoritative clock and activity-dependent time

**User Story:** As a player, I want time to pass at a pace suited to what I am doing, so that I can read and think without pressure.

**Sources:** WM §9.1, GD §7.1, TA §6.1, RM M05-W01. **Milestones:** M05-W01, M02-W06, M06-W07. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE World_Clock SHALL be the single source of game time for all systems, and no system SHALL maintain independent game time.
2. WHILE a Case is active, THE World_Clock SHALL advance game time continuously at a rate that depends on the current activity, with configurable rates for general movement and search, close inspection, interview and reading contexts.
3. THE World_Clock SHALL apply to close examination of an object, to reading and to interviews a rate that is strictly lower than the rate applied to travel and to general searching, so that the Player has time to read, examine details and compose questions without pressure from reading or typing speed. The exact rates remain open balancing values under OD-14 (criterion 8).
4. WHEN the activity changes (for example from travel to inspection), THE World_Clock SHALL change the rate coherently for scheduled events, colleague work and weather.
5. WHERE a supported action has an explicit duration rule, THE World_Clock SHALL advance game time by that duration when the action completes, in addition to the continuous activity-dependent progression.
6. THE World_Clock SHALL keep technical waiting time (local inference, speech processing, loading and saving latency, and hardware speed) distinct from simulated time, and THE World_Clock SHALL NOT charge game time for technical waiting as such.
7. WHILE background processing that the Player is not awaiting is pending, THE World_Clock SHALL continue to advance under the current activity rate, and THE Application_Layer SHALL NOT pause the simulated world automatically because of that processing.
8. THE Spec_Plan SHALL record the initial game time, pause rules, menu treatment, time rates and explicit action durations at M05-W01 as balancing decisions that remain open until then (OD-14).
9. THE Spec_Plan SHALL record as open sub-decision OD-14a how world time behaves while the Player awaits a player-facing AI response (TA §§6.1 and 8.4 state only that latency must not create unintended time penalties and leave the interview-time rule open), and SHALL resolve OD-14a at M05-W01 with Owner approval, subject to criterion 10. The candidate alternatives A to E are defined in the OD-14a entry of Appendix D, and the M05-W01 prototype SHALL compare every viable alternative against criterion 10 before the Owner decides.
10. THE resolution of OD-14a SHALL satisfy the agreed constraints that time is continuous and activity-dependent, that no deadline crossing, lost opportunity or scheduled consequence results solely from inference latency or hardware speed, that reading and typing speed are not penalised (criterion 3), and that no alternative disadvantages a Player solely because that Player's hardware responds more slowly (C-18).
11. UNTIL OD-14a is resolved, THE Spec_Plan SHALL NOT assume either that the clock freezes during an awaited response or that it runs at wall-clock speed during it, and SHALL NOT assume any single alternative A to E.
12. WHEN a Mystery starts, THE World_Clock SHALL begin at the authored historical start time.

### Requirement 58: Event scheduling and persistence of pending events

**User Story:** As a designer, I want consequential events to run exactly once even off-screen, so that the world stays consistent.

**Sources:** TA §6.2, WM §8.3, RM M05-W02. **Milestones:** M05-W02 (runtime ordering and bound), M01-W02 (validation of ordering constraints and same-instant cycles). **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN game time advances, THE Event_Scheduler SHALL execute every relevant crossed event, including events in unloaded scenes and during accelerated activities.
2. WHEN two events occur at the same time and order matters, THE Event_Scheduler SHALL order them by the ordering rule of criterion 5 and SHALL NOT use hash or node order.
3. WHEN a save is restored, THE Event_Scheduler SHALL neither skip nor repeat pending events or assignments.
4. THE Event_Scheduler SHALL include authored weather transitions, colleague completions, evidence availability, incoming tips, deadlines and interview availability.
5. WHEN two or more events are eligible at the same game time, THE Event_Scheduler SHALL order them in this sequence: first the Case deadline closure, where criterion 11 applies; then a deterministic order that respects every declared dependency, with explicit authored priority applied only among events that no declared dependency orders relative to each other, so that a declared dependency always takes precedence over priority; and finally a persisted stable tie-break key derived from persistent event identity and creation order. THE Event_Scheduler SHALL NOT order events by hash iteration, node update order or load order.
6. WHEN simultaneous events have conflicting effects on the same state, THE Event_Scheduler SHALL resolve the conflict by the declared ordering, and IF the content declares neither ordering nor independence for events whose effects conflict, THEN THE Content_Validator SHALL reject the content.
7. THE Event_Scheduler SHALL execute each event exactly once, and an event that is rescheduled, retried or re-evaluated SHALL NOT repeat state effects that were already applied.
8. FOR ALL event sets and start states, advancing game time in one step to a target time SHALL produce the same resulting state and the same event order as advancing in several smaller steps to that time (step-size invariance).
9. FOR ALL event sets, saving and loading at any point between steps SHALL produce the same subsequent state and event order as continuing without a save (save and load invariance).
10. WHEN an event executed at a time boundary triggers a further event due at the same game time, THE Event_Scheduler SHALL order the triggered event after its trigger and within the same deterministic ordering.
11. WHEN the Case deadline coincides with other events at the same game time, THE Event_Scheduler SHALL order the deadline closure before any pending completion due at or after that time, so that no such completion converts the failure into success (TA §6.1, Requirement 33).
12. IF event content declares ordering constraints that cannot be satisfied together (a dependency cycle, or a dependency that would order a completion before the deadline closure in conflict with criterion 11), THEN THE Content_Validator SHALL reject the content with a diagnostic naming the conflicting events.
13. WHERE the typed triggers and effects of event content allow a same-instant triggering cycle to be determined from the declarations, THE Content_Validator SHALL reject the content with a diagnostic naming the events of the cycle.
14. THE Event_Scheduler SHALL enforce a deterministic runtime bound on the number of events processed and on the depth of the trigger chain at a single game instant, measured in events and not in elapsed real time, and the bound SHALL give the same result for the same state under any step size.
15. IF processing at a single game instant exceeds the runtime bound, THEN THE Event_Scheduler SHALL abort the processing of that instant atomically, SHALL restore the last consistent state from before that instant's processing began, SHALL keep every event that was pending at that point pending, and SHALL report a diagnostic with the instant, the bound and the identifiers of the events in the chain. THE Event_Scheduler SHALL NOT skip a consequential event silently or leave a partially applied instant.
16. WHEN processing of an instant is aborted under criterion 15, THE World_Clock SHALL NOT advance beyond that instant, and THE Application_Layer SHALL present a recoverable Swedish error that does not disclose Protected_Truth and leaves the Player able to load a save.
17. THE Spec_Plan SHALL set the numeric value of the runtime bound of criterion 14 at M05-W02 from testing and measurement, subject to Owner approval (OD-37), and THE Event_Scheduler SHALL read that value from configuration as a technical safety limit and not as a gameplay restriction.
18. THE Content_Validator SHALL NOT accept content whose intended gameplay behaviour depends on the runtime bound of criterion 14, and WHEN the configured bound is changed, THE Event_Scheduler SHALL produce unchanged outcomes for every valid content definition whose same-instant processing stays within both the previous and the new bound.

### Requirement 59: Resident activity, presence and simulation fidelity

**User Story:** As a player, I want residents to have believable routines and presence, so that the town does not wait for me.

**Sources:** WM §8, TA §6.3, AP §14.2. **Milestones:** M05-W03, M05-W04, M08-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL give residents logical homes, workplaces, availability periods, routines, arrivals and departures, including abstract off-map trips and presence in unmodelled interiors.
2. WHEN a scenario prescribes an activity, location or absence, THE Game_Core SHALL override the routine for that person only for the stated interval.
3. WHEN a location changes simulation fidelity, THE Game_Core SHALL preserve consequential location, travel time, identity, possessions, relationships and event outcomes.
4. THE Game_Core SHALL NOT reposition a person arbitrarily when the person becomes visible if the person's route is part of an investigation.
5. THE Game SHALL NOT run a separate language-model agent for each background resident.
6. WHEN ordinary background movement could create a case-critical witness, THE Content_Validator SHALL require the scenario to define or constrain the information state.
7. THE Game_Core SHALL NOT exclude a resident from the geographical vicinity of a crime scene solely because the resident is unrelated to the Mystery, and SHALL keep separate presence, opportunity to observe, actual observation, acquired knowledge and permission to disclose; generated presence SHALL NOT automatically grant case-relevant knowledge or a negative observation, and statements about the person's own established activities remain possible (Owner decision 2027-01-01).
8. THE Game_Core SHALL provide for author-controlled spatial and temporal exposure constraints that restrict generated activity as locally as possible, and generated activities SHALL NOT contradict protected truth (Owner decision 2027-01-01; production implementation with the spatial model and the resident simulation).
9. THE Game_Core SHALL prepare for explicitly authorised procedural witness roles, where an author defines permitted observations and eligibility conditions without selecting the individual witness; the assignment SHALL be historically consistent, locked and reproducible, and SHALL NOT invent new case-critical evidence or change the solution (Owner decision 2027-01-01; production implementation of the assignment is deferred to the tasks named in the tracker, and the observation-to-knowledge rules are authorised separately).

### Requirement 60: Sleep, waiting and time policy for deadlines

**User Story:** As a player, I want to need some sleep but choose when to take it and work through a night when the case demands, so that I manage my time.

**Sources:** WM §9.1, GD §§7.1–7.2, 15 (time and sleep balance), ID §10. **Milestones:** M05-W05, M09-W04. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL require the Player character to obtain some sleep during an investigation.
2. THE Game SHALL let the Player choose when to sleep and SHALL allow night work when the Case requires it.
3. THE Game_Core SHALL apply a manageable fatigue and availability abstraction defined at M05-W05, and SHALL NOT simulate hunger or private-life needs.
4. WHEN time passes during sleep or waiting, THE Event_Scheduler SHALL process every crossed event and the Case deadline.
5. THE Game_Core SHALL support earlier authored closure conditions in addition to the mandatory deadline.
6. THE Spec_Plan SHALL record the amount of required sleep, the fatigue effects and the waiting policy at M05-W05 as balancing decisions that remain open until then (OD-14).

### Requirement 61: Calendar, weather, daylight and seasons

**User Story:** As a designer, I want weather and season treated separately and controllable by the scenario, so that environmental evidence is consistent.

**Sources:** WM §9.2–9.3, AP §11, DM §13.2. **Milestones:** M05-W02, M04-W05, M08-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Game_Core SHALL hold season and weather as separate semantic states and SHALL NOT depend on a visual effect to decide environmental consequences.
2. WHERE weather, daylight or ground state affects an authored event, observation or trace, THE Mystery SHALL be able to prescribe those conditions, and THE Game_Core SHALL NOT let unconstrained weather generation erase essential information.
3. WHEN the season changes between Cases, THE Presentation_Layer SHALL change the representation of existing places and trees and SHALL keep their identity and position.
4. WHEN an authored rain period deteriorates an outdoor trace, THE Game_Core SHALL record the deterioration while the player is elsewhere, and a photograph acquired earlier SHALL keep its earlier meaning.

### Requirement 62: Colleague activity and environment

**User Story:** As a designer, I want colleague work and environment to progress cheaply and predictably, so that delegation is credible.

**Sources:** RM M05-W06, WM §8.2. **Milestones:** M05-W06. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Event_Scheduler SHALL run scheduled colleague activity and notify the Player on completion.
2. THE Game_Core SHALL implement routine colleague and resident behaviour with inexpensive predictable mechanisms and SHALL NOT use independent LLM-driven agents.
3. THE Game_Core SHALL hold authored environmental state independently of presentation.

### Part 10: Presentation and assets

### Requirement 63: Visual reference environment and asset import contract

**User Story:** As the Owner, I want a small approved playable reference before large-scale production, so that style and pipeline are proven early.

**Sources:** AP §§2, 4, 6, 16, GD §13.1. **Milestones:** M04-W01, M04-W02. **Profile:** PROTOTYPE.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL produce a playable reference scene containing a street corner, mixed-use building, ground-floor shop, pavement, road, tree, parked car, representative residents and a small accessible interior.
2. THE Asset_Pipeline SHALL define and verify metric scale, axes, pivots, materials, UV approach, collisions and navigation, placement and interaction anchors with stable asset mappings through the chosen Blender and Godot workflow.
3. WHEN a representative model is exported and re-imported through the documented workflow, THE Asset_Pipeline SHALL preserve scale, orientation, material mapping and visible shape.
4. THE Asset_Pipeline SHALL keep editable sources separate from runtime exports and SHALL reproduce exports from documented inputs.
5. THE Asset_Pipeline SHALL approve an initial reusable building and material kit and SHALL NOT start large-volume asset production before the Owner approves the M04 gate.
6. THE Spec_Plan SHALL NOT treat a concept image as a game-ready 3D asset.
7. WHEN two buildings share a template, THE Asset_Pipeline SHALL keep distinct addresses, occupancy and contents.
8. THE Asset_Pipeline SHALL realise the agreed visual direction of stylised realism: recognisable Swedish environments, believable proportions, and simplified yet consistent geometry, texture and character detail, that is neither photorealistic nor highly exaggerated low-poly cartoon.
9. THE Asset_Pipeline SHALL apply one coherent style across characters, buildings, interiors, vegetation, vehicles and ordinary objects in the reference scene.
10. THE Spec_Plan SHALL treat the precise implementation of the visual style (palette, level of detail, lighting, texture and material approach) as subject to experimentation in the reference scene and to Owner approval at the M04 gate, and SHALL NOT fix it beforehand.

### Requirement 64: Third-person reference and presentation bindings

**User Story:** As a developer, I want presentation bound to domain identity, so that loading and unloading never changes the world.

**Sources:** TA §11, AP §6.4, CF §9.3. **Milestones:** M04-W03, M06-W01. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Presentation_Layer SHALL provide third-person movement, camera and contextual interaction in the reference scene using real domain identity bindings.
2. WHEN presentation is loaded or unloaded, THE Presentation_Layer SHALL NOT create, destroy or alter the underlying logical person or object.
3. THE Presentation_Layer SHALL resolve scene and asset use through stable bindings and SHALL NOT embed durable ownership, tenancy or evidence truth in a scene script.
4. WHEN an asset is updated, THE Asset_Pipeline SHALL NOT change the identity of a building, the meaning of an authored observation or the accessible position of necessary evidence.

### Requirement 65: Characters, appearance and outfits

**User Story:** As a player, I want residents who look distinct and consistent, so that I recognise people across cases.

**Sources:** AP §§6.1, 8–9, PG §7, DM §4.2, GD §§2.1, 9.3, RM M06-W01, M09-W04, §21 (player profile row). **Milestones:** M04-W04, M06-W01, M08-W03, M09-W04, M12-W01, M15-W02. **Profile:** PROTOTYPE (representative player creation), ALPHA (approved alpha scope), PUBLIC (complete approved creation options), LATER.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL provide a limited validated set of body and appearance families, shared rig conventions and clothing combinations, and SHALL define supported variants before bulk production.
2. WHEN a person moves from outdoors to indoors, THE Presentation_Layer SHALL show a coherent outfit transition using owned garment state while the garment remains the same individual possession.
3. THE Asset_Pipeline SHALL validate clothing, body and accessory combinations for clipping before they are allowed in generation.
4. WHEN a new hairstyle, garment or body asset is added, THE Generator SHALL NOT change existing persons' appearance or wardrobes.
5. THE Presentation_Layer SHALL keep a recurring person recognisable between cases apart from legitimate dated appearance changes.
6. THE Game SHALL provide limited Player character creation, including appearance and age, as a required feature of the intended game, using the supported character system.
7. WHILE the Game is in the prototype or alpha profile, THE Game SHALL provide at least a simplified representative form of Player character creation, and THE Spec_Plan SHALL record the Owner-approved scope of that simplification.
8. WHEN the first public release candidate is verified, THE Game SHALL support every Player character creation option that the Owner has approved, and SHALL NOT ship a placeholder in place of an approved option.
9. WHEN the Player creates the character, THE Game_Core SHALL treat the chosen age as an input that sets the character's birth information relative to the world date at the start of the Career, SHALL store the other Semantic_Attributes as independent values, and SHALL derive the character's age from the birth information and the world date thereafter (C-15). THE Presentation_Layer SHALL derive the visual representation from these attributes without altering them.
10. THE Spec_Plan SHALL record the creation options, value ranges, asset variants and creation interface as design decisions to be approved by the Owner (OD-34).
11. THE Asset_Pipeline SHALL NOT represent a person's Semantic_Attributes (including body height and shoe size) with visual measurements that contradict the stored values where a Mystery makes them significant.

### Requirement 66: Close inspection, seasonal proof and equal treatment of objects

**User Story:** As a player, I want readable objects whose quality does not reveal their importance, so that I judge relevance myself.

**Sources:** AP §§1, 11–12, GD §4.2. **Milestones:** M04-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Presentation_Layer SHALL show a readable ordinary object at the supported close-inspection distance with legible Swedish text.
2. THE Asset_Pipeline SHALL produce relevant and comparable ordinary items at the same quality, style and level of detail.
3. WHEN a season variant of a tree is shown, THE Presentation_Layer SHALL keep its identity, position and spatial relationships.
4. WHEN an in-place note is displayed, THE Presentation_Layer SHALL NOT register a preserved copy.
5. WHEN an authoritative document is revised in presentation, THE Asset_Pipeline SHALL NOT alter its text, dates, names or case-critical marks.

### Requirement 67: Combined performance budgets

**User Story:** As the Owner, I want measured combined performance of rendering and local AI, so that targets are evidence-based.

**Sources:** AP §14, TA §12, AI §11.3, RM M04-W06. **Milestones:** M02-W07, M04-W06, M06-W07, M08-W05, M10-W05, M12-W05. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. WHEN M04-W06 runs, THE Spec_Plan SHALL measure frame time, movement, character presentation, local inference latency and CPU, GPU and memory use together, and SHALL NOT use an empty reference street as sufficient evidence.
2. THE Spec_Plan SHALL set initial supported hardware, responsiveness and asset-budget targets from measurements and obtain Owner approval.
3. THE Spec_Plan SHALL re-measure against the approved targets at M06, M08, M10 and M12 using representative resident counts.
4. WHERE optimisation reduces simulation or visual fidelity, THE Spec_Plan SHALL preserve authored observations and world invariants.
5. THE Spec_Plan SHALL NOT reference fabricated or unperformed benchmark results.
6. THE Spec_Plan SHALL stage the performance criteria as the Owner has approved (C-01, OD-08): provisional criteria at M00-W04, an Owner-approved initial local-AI benchmark at M02-GATE, and final combined rendering and local-AI targets at M04-W06 derived from measured results.
7. THE Spec_Plan SHALL treat actual hardware targets and thresholds as subject to later measurement and Owner approval, and SHALL NOT fix them before the stage that measures them.

### Requirement 68: Asset provenance, rights and catalogue versioning

**User Story:** As the Owner, I want every asset's origin and usage rights recorded, so that the release is legally sound.

**Sources:** AP §§5, 15, TA §14. **Milestones:** M04-W02, M12-W06, M15-W02. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL maintain an asset register with source, creator or production method, approval state and usage conditions.
2. WHERE content is AI-assisted or third-party, THE Asset_Pipeline SHALL record its provenance and licence status.
3. THE Asset_Pipeline SHALL NOT include extracted proprietary assets or unreviewed assets with unclear rights in a release.
4. WHEN an asset is published, THE Asset_Pipeline SHALL assign a stable ID and revision and SHALL publish only reviewed candidates.
5. WHEN a catalogue update is installed, THE Asset_Pipeline SHALL NOT replace assets used by existing persistent people, vehicles, clothing or possessions.

### Part 11: Milestone deliveries

### Requirement 69: Integrated 3D investigation vertical slice

**User Story:** As the Owner, I want a complete small playable investigation loop in Godot, so that the integrated architecture is proven before production.

**Sources:** RM M06, ID §14, TA §16. **Milestones:** M06-W01 to M06-W07. **Profile:** PROTOTYPE.

#### Acceptance Criteria

1. WHEN a tester starts the synthetic Case, THE Game SHALL let the tester explore, secure information, freely question individual people, organise evidence, request colleague work, submit to the prosecutor and reach the correct outcome without developer intervention.
2. WHEN the tester makes an insufficient or incorrect submission, THE Game SHALL give non-spoiling feedback and SHALL support recovery through save or retry.
3. THE Game SHALL demonstrate on-site reading versus preserved records, later physical examination at an accessible location, single-interviewee transcripts, basic archive retrieval from authored and prior-played fixtures and success-only solution reveal.
4. THE Game SHALL demonstrate access control and a consent or authorisation path for a modelled private interior.
5. THE Game SHALL integrate and regress clock, identity, save and content lock, pending AI cancellation, evidence preservation and local processing in the 3D slice.
6. THE Spec_Plan SHALL state that the slice is internal and synthetic and is neither the official first Mystery nor a public release.
7. THE Game SHALL start the synthetic Case with a Player character created through simple supported appearance and age choices or representative prototype equivalents (Requirement 65).

### Requirement 70: First mystery and town production plan

**User Story:** As the Owner, I want the first case and its minimum world and mechanics approved before production, so that production is bounded and achievable.

**Sources:** RM M07, GD §14, AP §16, WM §11. **Milestones:** M07-W01 to M07-W06. **Profile:** ALPHA.

#### Acceptance Criteria

1. THE Spec_Plan SHALL NOT define the canonical story, date or solution of Case 1 before M07-W01, and SHALL treat the Case 1 outline as an Owner-approved authored input.
2. WHEN M07-W01 completes, THE Spec_Plan SHALL contain Case 1's start, mandatory latest deadline, opening circumstances, truth, roles, motives, sources, misleading material and success and failure conditions, with Protected_Truth stored separately from player-facing description.
3. THE Spec_Plan SHALL define qualitative submission requirements, valid alternative paths, contradictions, missed opportunities and the Protected_Surroundings of the victim (Requirement 53), and SHALL state which people and facts are authored or reviewed rather than generated.
4. THE Spec_Plan SHALL design implicit onboarding with manageable resource and time constraints within a single difficulty level, and SHALL NOT plan separate easy, medium or hard rule sets.
5. THE Spec_Plan SHALL approve a compact first town layout, fixed landmarks, logical addresses, accessible interior list and indicative expansion plan, distinguishing required locations, ambience, future interiors and long-term districts.
6. THE Spec_Plan SHALL identify every mechanic the approved story needs, pull required M14 capabilities forward, and decide whether speech and personal and colleague transport are required for the first public release.
7. WHEN M07-GATE completes, THE Spec_Plan SHALL link each story-required functionality to a proven capability or an explicit prerequisite work package and gate.
8. THE Spec_Plan SHALL NOT require a full city or a distant district merely because it may be useful later.

### Requirement 71: Initial playable town and persistent population

**User Story:** As a player, I want a compact, populated town centre, so that the world feels alive rather than a collection of clues.

**Sources:** RM M08, WM §§1, 11.1, GD §§8.1, 8.4 (initial area, restaurant and pub), AP §§7.3, 16.2. **Milestones:** M08-W01 to M08-W06. **Profile:** ALPHA.

#### Acceptance Criteria

1. THE Content_Loader SHALL load the approved initial area (square, town hall, police station, mixed-use apartment buildings, office premises, town hotel, a restaurant, a pub and the river boundary, where the restaurant may be part of the hotel) as separate validated town and catalogue packages.
2. THE Asset_Pipeline SHALL produce every accessible interior that the approved Case 1 plan requires, and SHALL give every building without a modelled interior a stable address and anchors for later interiors.
3. WHERE the Owner-approved asset plan includes an accessible interior for ambience or everyday activity, ordinary exploration, reuse in future Mysteries or gradual enrichment of the town, THE Asset_Pipeline SHALL produce that interior under the existing building identity, and THE Spec_Plan SHALL NOT exclude an accessible interior solely because it has no relevance to the current investigation. Interiors MAY be created for current investigation requirements, ambience, ordinary activities and anticipated future reuse, and other buildings MAY remain exterior-only.
4. THE Spec_Plan SHALL NOT require every building in the initial area to have a modelled interior.
5. THE Generator SHALL populate authored and reviewed residents and persistent generated households with coherent homes, workplaces, wardrobes, furniture and possessions.
6. WHEN the Player approaches an available resident, THE Dialogue_Service SHALL support free dialogue irrespective of the resident's importance.
7. WHEN several careers are generated for the same Case, THE Content_Validator SHALL verify consistency across them and preservation on reload.
8. THE Spec_Plan SHALL NOT expand the geographic area to compensate for an under-populated world.
9. THE Game SHALL present the town as a fictional town in an unspecified part of Sweden in modern times, with authored chronological dates, and THE Spec_Plan SHALL NOT establish a canonical starting year (2010 is only illustrative).
10. THE Spec_Plan SHALL treat a railway station as optional, and SHALL include it in the initial town only where the Owner-approved town plan or Case 1 plan requires it, after evaluating the long-term town expansion strategy and anticipated reuse across future Mysteries (OD-36).

### Requirement 72: Complete introductory mystery (internal alpha)

**User Story:** As the Owner, I want the first authored case completed end to end, so that the core experience is proven with a genuine investigation.

**Sources:** RM M09, GD §14, PS (Scope and creative direction). **Milestones:** M09-W01 to M09-W06. **Profile:** ALPHA.

#### Acceptance Criteria

1. THE Content_Loader SHALL load Case 1 as a separately versioned Mystery that references shared town residents and locations rather than duplicating them.
2. THE Game SHALL implement every mechanic that the approved Case 1 requires, including access conditions, physical collection or photography, interviews, records, colleague assignments, specialist findings and prosecutor feedback.
3. THE Game SHALL introduce tools through colleagues and context and SHALL NOT use a conspicuous tutorial or explain how to solve the Case.
4. WHEN testers who do not know the solution play Case 1, THE Game SHALL let them complete it from start to prosecutor handover through the implemented interfaces without developer assistance.
5. WHERE the scenario permits more than one valid route, THE Game SHALL accept each valid route.
6. THE Game SHALL demonstrate successful submission, near-sufficient submission, wrong accusation and an authored failure condition (including police-chief closure in a supporting fixture where Case 1 does not use it).
7. IF an essential piece of information is accidentally unobtainable, THEN THE Spec_Plan SHALL correct it through content testing and SHALL NOT compensate by exposing the answer.
8. WHEN M09-GATE completes, THE Owner SHALL review gameplay and Case logic and approve.
9. THE Game SHALL let the tester create the Player character with the appearance and age options approved for the alpha scope, and THE Spec_Plan SHALL verify station and field interface access and sleep and time handling at M09-W04.

### Requirement 73: Personal driving and colleague-assisted transport

**User Story:** As a player, I want to drive myself or be driven, so that I can observe surroundings or save effort.

**Sources:** RM M11, WM §10, GD §7.4, AP §10. **Milestones:** M11-W01 to M11-W06. **Profile:** PUBLIC (default profile).

#### Acceptance Criteria

1. THE Transport_Service SHALL represent journeys with participants, origin, destination, mode, interval and route state, and SHALL preserve observations and Case events during travel.
2. THE Asset_Pipeline SHALL provide a vehicle representation contract (dimensions, anchors, collision, colours, historical availability) for a limited civilian and police catalogue.
3. WHEN the Player drives personally, THE Presentation_Layer SHALL provide entry, exit, manageable controls and observation along the route with time consistent with the World_Clock.
4. WHEN the Player is driven by a colleague, THE Transport_Service SHALL apply the approved presentation and timing and SHALL NOT present skipped observations as acquired evidence.
5. THE Game_Core SHALL retain consequential vehicle locations, registrations and journeys and SHALL NOT simulate a full municipal traffic network.
6. THE Spec_Plan SHALL record the colleague-assisted travel presentation decision at M11 (OD-20).

### Requirement 74: First public release candidate and release

**User Story:** As the Owner, I want a validated, installable first release, so that players can play a complete case.

**Sources:** RM M12, SS §§6.1, 10. **Milestones:** M12-W01 to M12-W06. **Profile:** PUBLIC.

#### Acceptance Criteria

1. WHEN M12 begins, THE Spec_Plan SHALL verify M09 and the M07-approved public profile and SHALL require M10 and M11 unless the Owner approved a different profile.
2. THE Spec_Plan SHALL include blind Swedish playtests across different permitted generated backgrounds, covering successful, incomplete and failed paths.
3. THE Game SHALL repeat the deadline closure, physical-evidence-location and single-interviewee checks on the released build, and SHALL confirm that no selectable difficulty rule sets exist.
4. THE Game SHALL verify normal and case-start saves, reload, restore, interruption recovery, version warnings and update isolation, using synthetic subsequent-case packages to prove career progression.
5. THE Spec_Plan SHALL produce a validated desktop release with compatible model and runtime setup, content packages, dependency and licence documentation and Swedish instructions, and SHALL verify that ordinary play needs no cloud inference.
6. THE Spec_Plan SHALL verify readability, discoverable controls and clear recoverable provider and content errors without spoilers.
7. THE Spec_Plan SHALL produce reproducible release artefacts, release notes, known limitations and the baseline revisions that supported Case 1 saves require.
8. WHEN M12-GATE completes, THE Owner SHALL approve the release candidate, and publication SHALL occur only through the authorised release process and a separate Owner instruction.
9. THE Spec_Plan SHALL NOT claim the long-term feature set is finished and SHALL distinguish approved deferrals from defects.
10. WHEN the release candidate is verified, THE Game SHALL provide every Player character creation option (including appearance and age) that the Owner has approved, with the Semantic_Attributes stored independently of the visual representation (Requirement 65), and SHALL NOT ship a placeholder in place of an approved option.
11. IF the Owner approves a first-release profile that defers speech or transport, THEN THE Spec_Plan SHALL record the Deferred_Scope decision and SHALL remove the corresponding dependency of the release on M10 or M11 only for that deferred capability.

### Requirement 75: Second mystery and verified real expansion

**User Story:** As the Owner, I want a real second case released through the normal pipeline, so that expansion and migration are proven.

**Sources:** RM M13, WM §3.4, CF §11.4. **Milestones:** M13-W01 to M13-W05. **Profile:** LATER.

#### Acceptance Criteria

1. THE Spec_Plan SHALL author Case 2 with a start strictly after Case 1's latest deadline across supported revisions, verify solvability after accepted failure of Case 1 and verify archive information is guaranteed or has a supported alternative.
2. WHEN a career begun when only Case 1 was available installs Case 2, THE Transition_Service SHALL integrate eligible content only at the next case boundary and SHALL preserve its realised residents and evidence records.
3. WHEN a new career begins with Cases 1 and 2 installed, THE Content_Loader SHALL make historically compatible later-added places available earlier and SHALL keep future arrivals absent.
4. THE Spec_Plan SHALL test active Case 1 saves and retries after installation, and SHALL prove both housing fallbacks with real or representative fixtures.
5. THE Game_Core SHALL reuse at least one previously established authored person compatibly, test at least one dated transition and keep the player character's age consistent across actual case dates, using the synthetic M03 fixture where dates do not cross an age increment.
6. WHEN M13-GATE completes, THE Owner SHALL review and approve before public distribution of the second Mystery.

### Requirement 76: Broader investigation capabilities

**User Story:** As a designer, I want reusable investigation mechanics added feature by feature, so that later cases are richer without custom code.

**Sources:** RM M14, ID §§7–8, GD §§6, 6.3, AI §§4, 9.1–9.2, 9.4, WM §8. **Milestones:** M14-W01 to M14-W07. **Profile:** LATER, as Deferred_Scope (individual capabilities are pulled forward where Case 1 needs them, and no M14 capability is optional).

#### Acceptance Criteria

1. WHEN M14-W01 is delivered, THE Investigation_Service SHALL enforce access, search and arrest decisions through game rules, with mistakes carrying authored consequences without automatically ending the Case.
2. WHEN M14-W02 is delivered, THE Investigation_Service SHALL support requested telephone and financial records only after prosecutor approval, test pending, refused and approved decisions per category, and extend archive search without leaking restricted or future entries.
3. WHEN M14-W03 is delivered, THE Investigation_Service SHALL let the Player decide whether and when to carry out Public_Communication, SHALL support publishing suspect descriptions and requesting witness accounts through media channels, and SHALL treat every resulting Tip as distinct from verified fact (criteria 10 to 15 specify the behaviour).
4. WHEN M14-W04 is delivered, THE Investigation_Service SHALL support scenario-defined staffing, work allocation, delegated questioning and advice that does not solve the Case.
5. WHEN M14-W05 is delivered, THE Dialogue_Service SHALL support richer attitudes, repeated interviews, controlled information transfer between individual characters (criterion 16) and confession conditions validated against the core safeguards with the real model.
6. WHEN M14-W06 is delivered, THE Case_Evaluator SHALL support murder and disappearance openings and approved handling of multiple culpable persons, and the policy SHALL be approved by the Owner before release in a case.
7. WHEN M14-W07 is delivered, THE Spec_Plan SHALL provide integrated fixtures and regression tests so that new capabilities do not break earlier supported cases.
8. WHEN M14-GATE runs, THE Spec_Plan SHALL verify each delivered capability by its own acceptance tests and SHALL NOT require every Case to use every mechanic.
9. THE Spec_Plan SHALL NOT invent the multiple-perpetrator policy during implementation.
10. WHEN the Player carries out Public_Communication, THE Investigation_Service SHALL generate only the Tips that the Mystery defines for that action, and those Tips SHALL be able to be relevant, irrelevant or incorrect.
11. WHERE the Mystery or a permitted event defines it, THE Investigation_Service SHALL deliver a spontaneous contact with the police, including a contact that has no preceding Public_Communication.
12. WHEN Public_Communication changes public knowledge, THE Game_Core SHALL apply the scenario-defined effects on public knowledge and on subsequent witness statements, and SHALL NOT apply an effect that the Mystery has not defined.
13. WHEN a Tip arrives, THE Investigation_Service SHALL require investigation resources (colleague time or assignments) to process and investigate it, so that the volume of incoming Tips has a consequence for the remaining investigation.
14. THE Game_Core SHALL give Public_Communication scenario-defined benefits and consequences, so that it is a meaningful investigative decision and not merely a way to unlock dialogue.
15. THE Investigation_Service SHALL NOT let Public_Communication or a Tip introduce an uncontrolled case-critical fact or alter authored truth, and THE Dialogue_Service SHALL NOT create an unplanned Tip.
16. WHEN information is communicated to a person, THE Game_Core SHALL record what was communicated, to whom and when, SHALL transfer information between individual characters only through defined scenario-controlled events and rules, and SHALL NOT grant every resident the same knowledge from a public announcement or rumour.
17. THE Game_Core SHALL NOT treat a rumour or public claim as objective fact because several persons repeat it, and THE Dialogue_Service SHALL let a person distinguish a publicly reported fact from a direct observation.
18. WHEN several Tips are pending, THE Investigation_Service SHALL let the Player decide the order in which Tips are processed, or delegate it, and each processing or delegation SHALL cost investigation resources (colleague time or assignments) per criterion 13.
19. THE Investigation_Service SHALL present each pending Tip with the information the Tip itself supplies and SHALL NOT present a relevance flag, truth indication, ranking or sort order that reveals which Tips are relevant, irrelevant or incorrect.
20. WHEN the order of processing Tips changes when each Tip's content is obtained or corroborated, THE Game_Core SHALL apply the consequences that the Mystery defines for that timing (including a Tip losing availability), and SHALL NOT apply an undefined consequence.
21. THE Spec_Plan SHALL keep the prioritisation or triage mechanism (any automatic assistance, sorting and resource costs) within OD-35 as an open decision, because ID §8 and GD §6.3 do not define it, and SHALL NOT fix it before M14-W03.
22. THE Spec_Plan SHALL treat each M14 capability as an agreed long-term capability and SHALL NOT treat it as optional; WHEN the Owner approves deferring or changing an M14 capability, THE Milestone_Tracker SHALL record that decision (Requirement 5).

### Requirement 77: Extended living world and repeatable content production

**User Story:** As the Owner, I want a sustainable content-production process, so that mysteries keep arriving without rework.

**Sources:** RM M15, PG §§10, 13–14, AP §16. **Milestones:** M15-W01 to M15-W06. **Profile:** LATER.

#### Acceptance Criteria

1. THE Spec_Plan SHALL deliver another bounded town expansion or enrichment through the established package pipeline with common building templates and without isolated empty districts.
2. THE Asset_Pipeline SHALL add representative new bodies, hair, garments, furniture, vehicles and seasonal states without changing existing characters, belongings or locations.
3. THE Generator SHALL support constrained life events (ageing, moves, employment, visitors, deaths) that preserve identity, acquired records and authored future requirements.
4. WHERE the case roadmap requires it, THE Transport_Service SHALL add public transport stops, routes and schedules.
5. THE Authoring_Tools SHALL support chronology, authored facts, knowledge, generation constraints and reservations, candidate generation and selective regeneration, review, validation and publishing of separate versioned packages.
6. WHEN M15-GATE runs, THE Spec_Plan SHALL demonstrate a new Mystery or substantial extension built mainly from established data and reusable capabilities, with representative combinations of prior outcomes, installed releases and ongoing saves tested.
7. THE Spec_Plan SHALL treat M14-GATE as the default predecessor of M15, and WHEN M15 scope is defined, THE Spec_Plan MAY narrow that dependency to the specific verified M14 capabilities that M15 deliverables require, subject to Owner approval.

### Requirement 78: Optional future product extensions

**User Story:** As the Owner, I want future extensions evaluated separately, so that the single-player game is not burdened by speculative scope.

**Sources:** RM M16, GD §15, CF §13.3, TA §13. **Milestones:** M16-W01 to M16-W03. **Profile:** OPTIONAL.

#### Acceptance Criteria

1. THE Spec_Plan SHALL mark M16, M16-GATE, M16-W01 (public scenario creation), M16-W02 (network or cooperative prototype) and M16-W03 (additional platforms or presentation) as Optional_Scope with the status not approved, conditional on separate Owner approval, and SHALL represent M16-GATE in the master plan without making it executable or required for completion of the intended single-player game until that approval exists.
2. IF the Owner approves an M16 extension, THEN THE Spec_Plan SHALL require its own design, specifications and acceptance criteria before implementation.
3. THE Spec_Plan SHALL NOT implement networking, replication or public scenario tooling in M00 to M15.
4. WHERE player-created content is evaluated, THE Spec_Plan SHALL resolve trust, namespaces, compatibility, chronology, distribution and conflict policy first, and SHALL NOT allow imported content to bypass chronological progression.

### Part 12: Cross-cutting quality

### Requirement 79: Testing, verification and diagnostics

**User Story:** As the Owner, I want verification matched to risk, so that gates rest on real evidence rather than claims.

**Sources:** TA §15, AI §13, ID §14, SS §10. **Milestones:** all. **Profile:** PROTOTYPE onward.

#### Acceptance Criteria

1. THE Spec_Plan SHALL provide engine-independent synthetic fixtures for core invariants, including safe-failure and contradictory-input tests, with injectable clocks, random contexts and deterministic providers.
2. THE Spec_Plan SHALL include the representative integration fixture sequence of TA §15.2 (start, save, install extension, reload or retry, conclude, transition, resolve reservation, verify records).
3. THE Spec_Plan SHALL include failure injection for incompatible versions, missing references, invalid data, failed transition writes and recovery from a good save.
4. THE Spec_Plan SHALL require real-model evaluation, manual review and blind playtesting in addition to deterministic tests.
5. THE Game SHALL write structured diagnostics with request, Case, event and entity identifiers, and developer diagnostics containing Protected_Truth SHALL stay separate from player-facing messages.
6. THE Spec_Plan SHALL NOT claim tests that were not performed and SHALL NOT claim bit-identical replay of rendering, physics or model output.
7. WHEN the Spec_Plan reports a milestone result, THE Kiro SHALL report actual changes, test results, limitations and blockers.

## Appendix A: Milestone gate register

Each milestone M00 to M15 ends with exactly one executable Gate_Task in `tasks.md` that carries the roadmap ID below. M16-GATE has the status not approved and becomes executable only after separate Owner approval of a specific extension (Requirement 3, Requirement 78). "Achieved when" condenses the RM acceptance conditions; the full conditions in RM remain authoritative. Predecessors are the RM §3 completion dependencies. They do not prohibit earlier preliminary work.

| Gate_Task | Milestone | Predecessor gates | Achieved when | Owner approval | Requirements |
| --- | --- | --- | --- | --- | --- |
| M00-GATE | Project foundation and technical decisions | none | Clean documented setup, build, automated test, minimal Godot scene, test desktop export, local provider connection and storage experiment all demonstrated; technology direction and decision record confirmed | Initial scope and any deviation from proposed technology | R1, R12–R16 (R13 per TA §2.1: Godot selected, version and C# proposals) |
| M01-GATE | Data-driven investigation core | M00 | Complete synthetic investigation in the non-3D harness with two independent content definitions, acquisition distinction, a rejected or supplementary and a successful submission, archive fixture, locked solution reveal and no spoiling output | none stated | R9–R11, R16–R21, R23–R25, R27–R28, R31–R32 (R11 dated values; R31 contradicting submitted records) |
| M02-GATE | Grounded free-question local AI | M01 | Free Swedish questions answered by a real local model, two separate single-interviewee interviews, no accepted forbidden disclosure or unauthorised state change under the approved fixture; mock provider alone insufficient | Initial local-AI benchmark (approved staging, C-01 and OD-08) | R36–R44, R67 |
| M03-GATE | Persistent career, generation and content expansion | M01 | All eight steps of the RM M03 integration scenario pass, including active-case isolation, restore, accepted failure, both housing fallbacks, age continuity and failed-write recovery; the Owner-approved generator-version compatibility policy (C-19, defined at M03-W03) is verified with an old save, a newer generator version and permitted in-case visitor generation under the locked version | Generator-version compatibility policy (at M03-W03) | R22, R46–R56 |
| M04-GATE | Visual and asset reference | M00, M01, M02 | Owner-approved playable reference scene, editable sources, documented conventions and measured combined-performance report | Visual direction and performance targets | R35, R63–R68 |
| M05-GATE | Game time and living-world simulation | M01, M03 | Residents, colleague work and authored environmental event proceed off-screen under one clock; pending state survives save and restore; sleep and night work, mandatory and earlier closure, retry and accepted-failure progression verified | none stated | R33–R34, R56–R62 |
| M06-GATE | Integrated 3D investigation vertical slice | M02, M03, M04, M05 | A tester completes the full loop in the 3D slice without developer state editing, including insufficient submission and retry | Owner review of the slice | R24–R32, R37, R42–R44, R47, R64, R69 |
| M07-GATE | First-case production plan approved | M04, M06 | Owner approves Case 1 outline, investigation logic, mechanics, initial geography and public-release profile; all story-required functionality is proven or linked to an explicit prerequisite | Case 1 plan and release profile | R4, R53, R70 |
| M08-GATE | Initial playable town and persistent population | M03, M04, M05, M07 | Approved central area navigable and populated; ordinary residents approachable for free dialogue; assets, state, bindings and performance meet approved scope | Owner review of town | R35, R55, R59, R71 |
| M09-GATE | Complete introductory mystery (internal alpha) | M06, M07, M08 | An untutored player completes Case 1 through the implemented interfaces without developer assistance, with implicit onboarding, credible ambience, player character creation at the approved alpha scope and appropriate sleep and time handling | Owner review of gameplay and Case logic | R32, R47, R53, R60, R65, R72 |
| M10-GATE | Local Swedish speech and interview recordings | M02, M06 | Representative spoken Swedish interview with correction of misrecognition, spoken answer and recording review; typed input retained; local processing only | none stated | R45 |
| M11-GATE | Personal driving and colleague-assisted transport | M04, M05, M06 | A supported destination is reached by both methods with consistent observation, clock, vehicle identity and simulation continuity | none stated | R73 |
| M12-GATE | First public release candidate and release | M09; M10 and M11 by default | Owner approves the candidate after required tests, scope verification (including every approved player character creation option) and gameplay review; publication by authorised process only | Release candidate and publication | R3, R4, R22, R65, R67, R68, R74 |
| M13-GATE | Second mystery and verified expansion | M12, M03 | Careers begun before and after Case 2 installation each progress consistently; Case 2 solvable after permitted Case 1 outcomes; active saves retain content | Review before public distribution of Case 2 | R22, R28, R49, R51, R75 |
| M14-GATE | Broader investigation capability baseline | M09 (individual features pulled forward when required) | Each delivered capability passes its own acceptance tests; prosecutor-approval flows and negative access tests verified | Multiple-perpetrator policy before it is claimed | R26, R28–R31, R39, R76 |
| M15-GATE | Scalable content production | M13 and M14-GATE (default; may be narrowed to the specific verified M14 capabilities that M15 deliverables require once M15 scope is defined, subject to Owner approval) | A new Mystery or substantial extension produced mostly from established data and reusable capabilities with representative compatibility combinations | none stated | R55, R65, R68, R77 |
| M16-GATE | Optional extensions (status: not approved; Optional_Scope; not executable and not required for completion of the intended single-player game) | Separate approval | A selected extension has its own approved design, specs and acceptance criteria | Required for any extension | R3, R5, R78 |

## Appendix B: Work-package traceability

Every roadmap work package maps to at least one requirement. Detailed tasks inherit these mappings. The Requirements column lists the requirements that the work package must satisfy.

| Work package | Requirements |
| --- | --- |
| M00-W01 | R1, R12 |
| M00-W02 | R13 |
| M00-W03 | R14, R36 |
| M00-W04 | R15, R67 |
| M00-W05 | R1, R2, R3, R5, R6 |
| M01-W01 | R9, R10, R11, R55 |
| M01-W02 | R11, R17, R18, R19, R20, R21, R23, R58 |
| M01-W03 | R24, R25, R27, R28 |
| M01-W04 | R31, R32 |
| M01-W05 | R16, R79 |
| M01-W06 | R9, R11, R24, R25, R31, R32 |
| M02-W01 | R36, R43 |
| M02-W02 | R37, R44 |
| M02-W03 | R9, R38, R39 |
| M02-W04 | R40, R41, R42 |
| M02-W05 | R39 |
| M02-W06 | R36, R40, R41, R57 |
| M02-W07 | R43, R67 |
| M03-W01 | R22, R25, R42, R46 |
| M03-W02 | R28, R29, R46, R47 |
| M03-W03 | R22, R23, R52, R53, R54, R55, R56 (includes the generator-version compatibility policy, R54.12, C-19) |
| M03-W04 | R19, R20, R49, R50, R51 |
| M03-W05 | R48 |
| M04-W01 | R35, R63 |
| M04-W02 | R63, R68 |
| M04-W03 | R64 |
| M04-W04 | R55, R65 |
| M04-W05 | R61, R66 |
| M04-W06 | R67 |
| M05-W01 | R11, R57 |
| M05-W02 | R34, R58, R61 (includes setting the configurable same-instant runtime bound of R58.14, R58.17 and R58.18 by testing and measurement, Owner-approved, OD-37) |
| M05-W03 | R56, R59 |
| M05-W04 | R59 |
| M05-W05 | R33, R41, R60 |
| M05-W06 | R62 |
| M06-W01 | R64, R65, R69 |
| M06-W02 | R24, R25, R26, R30, R35 |
| M06-W03 | R37, R42, R44 |
| M06-W04 | R27, R28 |
| M06-W05 | R26, R29, R44 |
| M06-W06 | R31, R32, R47 |
| M06-W07 | R16, R41, R57, R67, R69 |
| M07-W01 | R70 |
| M07-W02 | R53, R70 |
| M07-W03 | R70 |
| M07-W04 | R70, R71 |
| M07-W05 | R4, R70 |
| M07-W06 | R17, R70 |
| M08-W01 | R71 |
| M08-W02 | R35, R71 |
| M08-W03 | R55, R65, R71 |
| M08-W04 | R56, R59, R71 |
| M08-W05 | R61, R67, R71 |
| M08-W06 | R17, R71 |
| M09-W01 | R72 |
| M09-W02 | R53, R72 |
| M09-W03 | R3, R72 |
| M09-W04 | R60, R65, R72 |
| M09-W05 | R32, R33, R34, R47, R72 |
| M09-W06 | R7, R72 |
| M10-W01 | R45 |
| M10-W02 | R45 |
| M10-W03 | R45 |
| M10-W04 | R42, R45 |
| M10-W05 | R41, R45, R67 |
| M11-W01 | R73 |
| M11-W02 | R73 |
| M11-W03 | R73 |
| M11-W04 | R73 |
| M11-W05 | R73 |
| M11-W06 | R73 |
| M12-W01 | R3, R4, R65, R74 |
| M12-W02 | R33, R74 |
| M12-W03 | R22, R46, R48, R74 |
| M12-W04 | R17, R36, R74 |
| M12-W05 | R67, R74 |
| M12-W06 | R22, R68, R74 |
| M13-W01 | R20, R28, R75 |
| M13-W02 | R19, R75 |
| M13-W03 | R22, R50, R51, R52, R75 |
| M13-W04 | R10, R49, R75 |
| M13-W05 | R75 |
| M14-W01 | R30, R76 |
| M14-W02 | R28, R30, R76 |
| M14-W03 | R76 |
| M14-W04 | R29, R44, R76 |
| M14-W05 | R39, R76 |
| M14-W06 | R31, R76 |
| M14-W07 | R76, R79 |
| M15-W01 | R77 |
| M15-W02 | R55, R65, R68, R77 |
| M15-W03 | R77 |
| M15-W04 | R77 |
| M15-W05 | R21, R23, R53, R77 |
| M15-W06 | R77 |
| M16-W01 | R78 |
| M16-W02 | R78 |
| M16-W03 | R78 |

## Appendix C: Source-section traceability

Each design document section family maps to the requirements that carry its binding content. A section not listed carries only illustrative, proposed or open material that appears in Appendix D.

| Source | Requirements |
| --- | --- |
| PS (product steering) | R1, R4, R7, R8, R20, R32, R49, R50, R52 |
| GD §§1–3 vision, flow, mystery design | R7, R8, R31, R49 |
| GD §§4–6 evidence, interviews, police work (incl. §6.3 public communication) | R24–R27, R29, R30, R37–R39, R76 |
| GD §7 time, sleep, weather, transport | R57, R60, R61, R73 |
| GD §§8–10 town, population, assets (incl. §8.4 initial area, §9.1 neighbours, §9.3 appearance) | R19, R35, R50, R53, R55, R65, R71 |
| GD §§11–12 resolution, saving | R31–R33, R46, R47, R49 |
| GD §§13–16 style (§13.1 stylised realism), onboarding, scope, success | R63, R65, R66, R70, R72 |
| DM §§1–2, 14 layers, identity, time | R9, R10, R11 |
| DM §§3–5 town, person, events | R10, R11, R35, R55 |
| DM §§6–10 knowledge, evidence, interviews, case | R9, R24–R32, R38, R42 |
| DM §§11–12 career, generation | R49, R50, R51, R54 |
| ID §§1–5 | R7, R24–R26, R37, R42, R44 |
| ID §§6–8 (§8 public information and tips) | R29, R30, R76 |
| ID §9 | R27, R28 |
| ID §§10–12 | R32, R33, R34, R47 |
| ID §13–14 authoring and verification | R70, R72, R79 |
| AI §§1–4 | R36, R38, R39 |
| AI §§5–8 | R37, R40, R41, R42 |
| AI §§9–10 (§9.1 information spread, §9.2 spontaneous contact) | R29, R44, R45, R76 |
| AI §§11–13 | R36, R41, R43, R67 |
| WM §§1–3 | R17, R19, R49, R50, R52 |
| WM §§4–5 | R35, R24 |
| WM §§6–7 | R10, R51, R53, R55, R56 |
| WM §§8–10 | R57–R62, R73 |
| WM §11–12 | R47, R70, R71 |
| PG §§1–5 (§2.1 authoring-time review, §3.3 protected surroundings) | R23, R53, R54 |
| PG §§6–9 | R55, R56 |
| PG §10–13 | R50, R51, R77 |
| CF §§1–4 | R17, R21 |
| CF §5, 14 | R18, R21 |
| CF §6 | R19 |
| CF §7 (§7.6 archive availability) | R20, R25, R28, R31, R52, R70 |
| CF §§8–9 | R21, R23, R64 |
| CF §§10–12 | R22, R50, R52 |
| AP §§1–9 (§8 characters and semantic attributes) | R55, R63, R65, R66 |
| AP §§10–13 | R61, R66, R73 |
| AP §§14–17 (§16.2 initial town asset scope) | R67, R68, R71 |
| TA §§1–5 | R13, R14, R16, R22 |
| TA §§6–7 | R28, R31, R33, R57, R58, R59 |
| TA §8 | R36, R37, R40, R41, R45 |
| TA §§9–10 | R46–R48, R54 |
| TA §§11–15 | R64, R67, R79 |
| RM §2 and §§4–20 | R1, R3, R5; M-specific requirements per Appendix B |
| SS | R2, R3, R4, R6, R79 |

## Appendix D: Open-decision register

Each entry is unresolved and not approved unless its Recommendation column begins with RESOLVED (Owner-approved). OD-34, OD-35 and OD-36 are Owner-approved for inclusion in this register and remain OPEN until their decision points. "Latest safe decision point" is the earliest gate task that would be unsafe to complete without it. Recommendations are proposals for the Owner to accept or change.

| ID | Issue | Source | Recommendation or alternatives | Affected milestones | Latest safe decision point | Owner approval | Verification plan |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OD-01 | Owner-approved Kiro co-author identity (placeholder email) | PS, RM §2.5 | RESOLVED (option A approved by Owner; recorded in docs/decisions/OD-01-kiro-attribution.md): `Co-authored-by: Kiro <kiro@example.invalid>`. Kiro never invents another address | all | Before first authorised commit | Required | M00-W01 checks steering and that the trailer is available to the Owner |
| OD-02 | Status of documents marked Draft or Proposed as binding baseline | SS §2.1, document headers | Treat statements stated as binding as binding and proposals as proposals; Owner confirms baseline at M00-W05 | all | M00-W05 | Required | Review of this register at M00-W05 |
| OD-03 | Exact Godot version, .NET and C# (versus GDScript) as proposals, primary platform. The engine direction itself (Godot) is selected (TA §2.1) and is not open. | TA §2 | Godot 4 series with .NET and C# proposed; Windows first | M00 onward | M00-W02 | Required for deviations | Build, test, scene and export spike |
| OD-04 | Save storage (SQLite versus alternative) and media storage | TA §10 | SQLite behind a save repository; media in store or immutable files | M03, M12 | M00-W03 | Required | Storage and snapshot experiment; interrupted-write test at M03-W05 |
| OD-05 | Canonical content format, container, identifier syntax and revision syntax | CF §§3, 5, 16 | RESOLVED (Owner decision, 2026-12-22, task 2.1; docs/decisions/OD-05-content-format.md, detailed contracts in docs/content-contracts.md): UTF-8 JSON is the canonical structured format, with JSON Schema plus semantic validation; logically organised directories and separate files during development, with longer Swedish texts and other resources stored separately and referenced; stable namespaced authored identifiers and collision-safe persisted identities for generated entities, independent of display names, file paths and presentation assets; independently versioned packages and schema versions, explicit compatibility rules and exact revision locking, with no assumption that a newer revision is compatible; the final distribution container and compression are deferred until distribution requirements justify the decision | M01, M03, M07, M12 | M01-W02 (decided) | Not required unless deviating | Validation and round-trip tests |
| OD-06 | Large binary and model distribution policy (for example Git LFS) | TA §14, AP §15 | RESOLVED (Owner decision, task 1.2; docs/decisions/OD-06-large-binary-strategy.md): Git LFS for large version-controlled binary assets (Blender sources, large textures, audio, 3D models); ordinary Git for source code, specifications, structured content and small assets; generated caches, build artefacts, local settings, saves and AI model weights excluded; AI models obtained separately with documented versions, sources and licences (docs/model-register.md); LFS storage and bandwidth monitored. The detailed asset-tracking rules (.gitattributes patterns, extensions and size thresholds) are reviewed at M04-W02 (task 5.3) before significant asset production | M04, M08, M12 | M00-W01 (decided); tracking rules reviewed at M04-W02 (task 5.3) | Required | Documented policy and a clean-checkout test |
| OD-07 | Local model, runtime, structured-output and semantic-validation approach | AI §14, TA §8 | Candidate Ollama behind adapter; hybrid constrained wording if free generation is unreliable | M02, M06, M10, M12 | M02-W01; final at M02-GATE | Required | M02 evaluation corpus with the real model |
| OD-08 | Hardware targets and latency benchmark | AI §11.2, AP §14.1, RM M02-GATE | RESOLVED (Owner-approved staging, see C-01): provisional criteria at M00-W04, initial local-AI benchmark approved at M02-GATE, final combined rendering and local-AI targets at M04-W06 from measured results. The actual hardware targets and thresholds remain subject to later measurement and Owner approval. | M00, M02, M04, M10, M12 | Staging approved; thresholds at M02-GATE and M04-W06 | Staging approved; thresholds required | Measured reports; re-measure at M06, M08, M10, M12 |
| OD-09 | Formal evidence-sufficiency representation, including counter-evidence and contradicting submitted records (Requirement 31 criteria 11 to 13) | DM §10.3, ID §11.2, CF §7.5 | RESOLVED (Owner decision, 2026-12-30, task 2.27; docs/decisions/OD-09-evidence-sufficiency.md, contract in docs/content-contracts.md section 3.12): author-defined qualitative combinations over propositions, single perpetrator first; two internal strength levels (indication, strong); authored supplementation combinations that are no correctness oracle; authored corroboration and declared source dependency; authored weaken and defeat counter-evidence; typed extensible item origins; a minimal protected scenario-rule content model at M01 | M01, M06, M14 | M01-W04 (decided) | Approved | Strong-versus-weak, alternative-route and contradiction tests |
| OD-10 (PARTLY RESOLVED) | Submission interface detail. RESOLVED (Owner, C-17): the prosecutor evaluates only the selected suspect and selected supporting records, and unsubmitted acquired records neither strengthen nor weaken the evaluation. OPEN: the player-facing selection interface. | ID §11, GD §11.1 | Select suspect and evidence; no essay; interface decided at M06-W06 | M06, M09 | M06-W06 (interface) | Required for the interface | Playtest; M06-GATE; unsubmitted-record tests under Requirement 31 |
| OD-11 | Automation level of Journal, timelines and field access | GD §4.4, ID §9, §15 | Automatic capture, manual organisation; limited field features | M06, M09 | M06-W04 | Required | Playtest against Requirement 7 |
| OD-12 | Permission and authority rules and thresholds | ID §7 | Simplified rules per case; prosecutor approval for phone and financial records | M06, M14 | M06-W02 (basic); M14-W01 | Required | Negative access tests |
| OD-13 | Control over delegated interviews and suggested-question policy | ID §6.3, AI §9.3 | Subject and purpose first; richer control later | M06, M14 | M06-W05 | Required | Delegated-interview tests against Requirement 29 |
| OD-14 | Time multipliers, menu and pause treatment, explicit action durations, required amount of sleep, fatigue effects, waiting | GD §§7, 15, WM §9.1 | Prototype and tune; single clock; continuous activity-dependent time and required sleep are agreed, the values are open | M05, M09 | M05-W01 and M05-W05 | Required | M05-GATE scenario |
| OD-14a (OPEN; new sub-decision of OD-14) | How world time behaves while the Player awaits a player-facing AI response: whether the clock continues at the interview rate, is held, or follows another rule, without hardware-dependent outcomes or latency penalties. Background processing must not pause the world automatically (Requirement 57). | TA §§6.1, 8.4, GD §7.1 | Decide at M05-W01 by prototype with the real model, comparing every viable alternative against the constraints in Requirement 57 criterion 10 (including that no alternative may disadvantage a Player solely because of slower hardware). Alternatives: A, the interview rate continues unchanged (needs a guard so that latency alone cannot cross a deadline or consume a time-limited opportunity); B, the clock is held at the instant of the question and resumes with delivery of the answer (must not stop events that background work depends on); C, the clock runs at the interview rate up to a bounded game-time budget per response and is then held (budget independent of hardware speed); D, another rule proposed by the prototype; E, a simulated conversational duration is assigned independently of actual inference latency (for example derived from the question and answer content or a fixed authored cost per exchange). No alternative is chosen yet. | M02, M05, M06 | M05-W01 | Required | M05-GATE and M06-W07 scenario with slow and fast provider |
| OD-15 | Time precision, calendar and time-zone policy | DM §2.2, TA §6.1 | RESOLVED (Owner decision, 2026-12-22, task 2.1; docs/decisions/OD-15-temporal-policy.md, detailed contracts in docs/content-contracts.md section 7): Gregorian calendar; Europe/Stockholm as the civil time zone, independent of the player's machine settings; integer absolute world time with millisecond precision internally, with authored event precision, date-only information, approximate times and uncertain intervals kept distinct from the clock precision; ISO 8601 for exact authored timestamps with unambiguous offset handling and deterministic historical conversions on every supported platform; half-open validity intervals [start, end); unknown and approximate information preserved without invented timestamps. Required tests: midnight, date boundaries, leap years, daylight-saving transitions, historical validity, ambiguous and nonexistent local times | M01, M05 | M01-W02 (decided) | Not required | Boundary and ordering tests |
| OD-16 | Case 1 story, start date and year, deadline and geography | GD §15, RM M07 | Owner-authored; not invented in this plan | M07 onward | M07-W01 | Required | M07-GATE |
| OD-17 | Whether speech and driving are required for the first public release | RM §3, §21 | Recommended: required | M07, M12 | M07-W05 | Required | M07-GATE and M12-W01 |
| OD-18 | Persistent consequence variables carried between cases | WM §7.2, GD §12 | Small declared set; each later Case validated against every permitted outcome | M03, M13 | M03-W04 | Required | Allowed-consequence fixtures |
| OD-19 | Revision retention policy, severe-defect recovery and migration range | CF §10.3, TA §10.6 | Immutable content store per supported save; verified equivalents only. The Owner accepts that the initial policy is recorded at M03-W01 and the final policy is decided at M12-W01, earlier than the previously stated latest safe point before M12-W06. | M03, M12, M13 | M03-W01 (initial); M12-W01 (final) | Required | Missing-revision and migration tests |
| OD-20 | Presentation of colleague-assisted travel | WM §10.1 | Prototype real-time and arrival transition; keep observation semantics | M11 | M11-W04 | Required | M11-GATE |
| OD-21 | Split into OD-21a and OD-21b (Owner decision); see the two entries below. | CF §7.1, AI §10 | Not applicable | M01, M10 | Not applicable | Not applicable | Not applicable |
| OD-21a | Official campaign sequence ownership (split from OD-21, Owner decision) | CF §7.1 | RESOLVED (Owner decision, 2026-12-22, task 2.1; docs/decisions/OD-21a-campaign-sequence.md, detailed contracts in docs/content-contracts.md section 8): a single, separately versioned official campaign definition (for example content/campaign/sequence.json) is the authoritative owner of case ordering; individual mystery definitions own their authored start times, deadlines and scenario-specific conditions, and chronological consistency is validated against the official sequence; campaign order is never inferred from file names, installation order or package discovery and there is no independently editable duplicate order definition; new official releases may extend the sequence under the approved chronology, compatibility and save-preservation rules | M01 | M01-W02 (decided) | Required | Sequence validation |
| OD-21b | Speech engines and audio retention (split from OD-21, Owner decision) | AI §10 | Local engines selected after Swedish tests | M10 | M10-W01 | Required | Speech evaluation |
| OD-22 | Visitor generation bounds and retention of unobserved visitors | PG §9.2, WM §6.4 | Bounded by capacity; retain only recorded or observed identities | M03, M05, M08 | M05-W03 | Not required | Save and reload tests |
| OD-23 | Automatic recovery saves, slot UX and backup retention | GD §12, TA §10.3 | Proposed in GD; not required until Owner approves | M03, M12 | M03-W02 | Required if added | Recovery tests |
| OD-24 | Editor and tool interface language; extent of player-facing tools | GD §1.2, CF §13.3 | Keep tools English; no player tools before M16 | M15, M16 | M15-W05 | Required | Review |
| OD-25 | Whether authored mysteries may involve runtime-generated persons | PG §5.1, §15 | Not required initially; needs explicit constraints | M13, M15 | M13-W01 | Required | Design review before use |
| OD-26 | Character rig, body variation, texture workflow, repository policy | AP §18 | Decide from the reference scene | M04, M08 | M04-W02 and M04-W04 | Required | M04-GATE |
| OD-27 | Archive search fields, request workflow, time cost and relation of archive access permissions to the permission model (Requirement 28 criteria 13 to 17) | ID §9.4 | Start with case number, name, address and date | M06, M14 | M06-W04; M14-W02 | Required | Fixture tests |
| OD-28 | Multiple-perpetrator submission rules | GD §3.3, DM §10.3 | Decide at M14-W06 with approved design | M14 | M14-W06 | Required | Dedicated fixtures |
| OD-29 | Tamper protection or obfuscation of local content | CF §8.2 | Not required; logical separation only | M12 | M12-W06 | Required | Review |
| OD-30 | Model and runtime licences and distribution | AI §11.2, TA §14 | Verify licences before bundling | M02, M12 | M02-W07; M12-W04 | Required | Licence register |
| OD-31 | Initial life-event categories and probabilities | PG §10.1 | Start with ageing, moves and employment | M03, M15 | M03-W04; M15-W03 | Not required | Historical-transition tests |
| OD-32 | May the Player present personal notes in interviews | ID §§3.3, 5.2 | RESOLVED (Owner decision, approved 2026-12-30 at the corpus review of task 3.3 and recorded at task 3.5; docs/decisions/OD-32-personal-notes-in-interviews.md): personal notes are conversation material only and never acquired evidence. A note read aloud is something the Player says, it is never presented and creates no record, statement origin, knowledge or presentation | M02, M06 | M02-W02 (task 3.5, decided) | Required | Dialogue tests |
| OD-33 | Interior and street edge presentation, streaming and world boundary | WM §4.3 | Prototype with the reference scene | M04, M08 | M04-W03 | Not required | Navigation and loading tests |
| OD-34 (OPEN; approved for inclusion) | Player character creation options, value ranges, asset variants and creation interface (creation itself is required) | GD §§2.1, 15, AP §8, RM M07-W05, §21 | Decide the alpha scope at M07-W05 and the complete public-release options before M12-W01; keep the Semantic_Attributes independent of assets | M04, M06, M09, M12 | M07-W05 | Required | Creation tests per approved option; Requirement 65 |
| OD-35 (OPEN; approved for inclusion) | Public communication design: media channels, Tip categories and volumes, Tip prioritisation or triage mechanism (Player decision or delegation, any assistance, ordering effects; Requirement 76 criteria 18 to 21), resource cost of processing Tips, information-transfer rules between characters | GD §6.3, ID §8, AI §9.1–9.2 | Scenario-defined per Mystery; define the reusable rules at M14-W03 and M14-W05 | M14 | M14-W03 | Required | Dedicated fixtures against Requirement 76 criteria 10 to 17 |
| OD-36 (OPEN; approved for inclusion) | Accessible interiors beyond Case 1 needs (ambience, ordinary activities, exploration, reuse) and inclusion of a railway station in the initial town | GD §8.4, WM §11.1, AP §16.2, RM M07-W04, M08-W01, M08-W02 | Approve the interior list at M07-W04 and treat the station as optional unless the town plan or Case 1 plan requires it. The evaluation considers the long-term town expansion strategy and anticipated reuse across future Mysteries, not solely Case 1 requirements, and does not exclude an interior only because it is irrelevant to the current investigation (C-12). | M07, M08 | M07-W04 | Required | M07-GATE review shows the interior and station decisions weighed against long-term expansion and reuse; Requirement 71 |
| OD-37 (PARTLY RESOLVED) | Numeric runtime limit for same-instant event chains (R58.14). RESOLVED (Owner decision): the limit is a configurable technical safety limit, not a gameplay restriction; content must not rely on it for gameplay behaviour, and changing it must not alter outcomes of valid content that stays within the bound (R58.17, R58.18). OPEN: the numeric value. | TA §6.2, RM M05-W02 | Set the value at M05-W02 from testing and measurement of representative and adversarial event chains; keep it in configuration | M05 | M05-W02 | Value required | Step-size and save-load invariance tests (R58.8, R58.9) at old and new bounds; abort-and-restore test (R58.15) |
| OD-38 (OPEN; its inclusion in the register was approved by the Owner 2027-01-01, second round; the decision itself stays open) | Content representation of three items that the Owner decision of 2027-01-01 left to later tasks: suggested questions (R44.5), explicitly authorised procedural witness roles and spatial and temporal exposure constraints (R59.8, R59.9), and reusable relationship-awareness rules (R38.15) | Owner decision 2027-01-01, GD §§5, 6, ID §5 | Decide each at its owning task with a contract change and Owner approval; add no content kind before that | M06, M08, M09 | 7.5 (suggested questions); 9.3 (relationship rules); 9.4 (witness roles and exposure constraints) | Required | Fixtures at the owning task; M02 proves only the four corpus-only demonstrations of task 3.9 |

## Appendix E: Contradictions, tensions and architectural risks

### Contradictions and tensions

No document statement was found that directly contradicts a binding principle. The following tensions need an explicit decision or an explicit plan. They are recorded and not silently resolved.

| ID | Observation | Sections | Recommended handling | Owner decision |
| --- | --- | --- | --- | --- |
| C-01 | The M02 gate requires an Owner-approved latency benchmark, but hardware targets are only set at M04-W06, which depends on M02. | RM M02-GATE, M00-W04, M04-W06 | RESOLVED (Owner-approved): provisional criteria at M00-W04, initial local-AI benchmark approved at M02-GATE, final combined targets at M04-W06 from measurements (OD-08). Actual thresholds remain subject to later measurement and approval. | Resolved |
| C-02 | M09 and M12 depend on any M14 mechanic Case 1 needs, but the Case 1 outline is only approved at M07, after the master plan is written. | RM §3, M07-W05, M09-W03 | Include explicit M07-W05 traceability and a reserved pull-forward integration point before M09-W03; do not pre-select mechanics | No |
| C-03 | M05 depends on M01 and M03 but M05-W05 sets time-cost policy for pending AI work, which needs the M02 interface. | RM §3, M05-W05 | M05 defines the policy against the provider interface; actual integration is verified at M06-W07 | No |
| C-04 | M10 lists predecessors M02 and M06 but its gate needs agreed hardware targets set in M04. | RM M10-GATE | Satisfied transitively through M06; record the dependency in the tracker | No |
| C-05 | Many source documents carry Draft or Proposed status while product steering and the game design are stated as approved. | document headers | Confirm baseline status of each document at M00-W05 (OD-02) | Yes |
| C-06 | The game design proposes separate automatic recovery saves; the roadmap lists only manual saves and the case-start backup. | GD §12, RM M03-W02 | Treat as unapproved (OD-23) | Yes if wanted |
| C-07 | The official case sequence source is only proposed in CF, while WM and RM treat a canonical sequence as binding. | CF §7.1, WM §2.2 | RESOLVED by OD-21a (Owner decision, 2026-12-22, task 2.1; docs/decisions/OD-21a-campaign-sequence.md): one separately versioned official campaign definition owns case order | Yes |
| C-08 | Whether Player-written notes may be shown in an interview is not stated; AI design excludes unpreserved notes from evidence. | ID §§3.3, 5.2, AI §5.1 | RESOLVED by OD-32 (Owner decision, approved 2026-12-30, recorded at task 3.5; docs/decisions/OD-32-personal-notes-in-interviews.md): conversation, never evidence | Yes |
| C-09 | The roadmap lists archive lookup at M06 while Case 1 need not use the archive. | ID §9.4, RM M06-W04 | Prove with fixtures; do not make Case 1 depend on it | No |
| C-10 | Closure at the deadline forbids further work, while the Player may restore a save from before closure. | ID §10 | Consistent: closure is final in the restored branch only; both are specified in Requirement 33 | No |
| C-11 | The game design uses 2010 as an illustrative start year, which could be read as canonical. | GD §8.1 | Treat as illustrative; fix dates only at M07-W01 (Requirement 71.9) | Yes (M07) |
| C-12 | RM M08-W02 says to keep non-required buildings exterior-only where appropriate, while the Owner now permits accessible interiors for ambience, exploration, reuse and enrichment. AP §16.2 and WM §11.1 prioritise investigation-required interiors but do not forbid others. | RM M08-W02, AP §16.2, WM §11.1, GD §8.2 | RESOLVED (Owner): the current RM M08-W02 wording is acceptable because it says "where appropriate". Clarification to apply at the next roadmap revision (RM is not edited now): interiors may be created for current investigation requirements, ambience, ordinary activities and anticipated future reuse; other buildings may remain exterior-only; absence of relevance to the current investigation must not, by itself, prevent an accessible interior from being created. Requirement 71.3 follows this wording. | Resolved |
| C-13 | RM §2.4 lists five suggested milestone statuses as a proposal, while Requirement 5 now adds deferred and not approved. | RM §2.4 | APPROVED (Owner): the added statuses deferred and not approved are approved as an extension of the proposed list (Requirement 5). | Approved |
| C-14 | RM §3 names M16 as requiring separate product approval, while the roadmap development rules call for a gate per milestone. | RM §§2.3, 3, 20 | APPROVED (Owner): M16-GATE remains represented in the master plan with the status not approved. It is not executable and not required for completion of the intended single-player game without separate Owner approval (Requirements 3, 4 and 78). | Approved |
| C-15 | R65.9 and PG §6.1 differ: a stored static age cannot stay correct as the fictional calendar advances or after reload. | R55, R65, PG §6.1, RM M03-W04, M13-W04 | RESOLVED (Owner): age is derived from birth information and the world date for every person. The Player's chosen age at creation sets the birth information. Age remains available as a Semantic_Attribute independent of visual detail (Requirements 55 and 65). | Resolved |
| C-16 | TA §9 and R54.6 restrict generation during play, while PG §4.1 and WM §6.4 allow bounded temporary visitors in an active Case. | R52, R54, R56, TA §9, PG §4.1, WM §6.4 | RESOLVED (Owner): visitor generation is a separate mechanism from integrating content or characters of a newly installed version. It is permitted only through scheduled events under the active Content_Lock and never as a side effect of rendering, area entry or an interview. New-version content is never generated or integrated into an active Case or its backups (Requirements 52, 54 and 56). | Resolved |
| C-17 | ID §11.3 suggests the prosecutor considers the complete acquired record, while DM §10.3 and RM M06-W06 describe a submission of a selected suspect and records. | R31, R32, ID §11.3, DM §10.3, RM M06-W06 | RESOLVED (Owner): the prosecutor evaluates only the submitted suspect and selected records. After a request for supplementation the Player may submit more acquired records or collect more evidence and resubmit. The player-facing selection interface stays open under OD-10 (Requirement 31). | Resolved |
| C-18 | The earlier wording of R57.6 and R41.5 could be read as freezing world time during any technical wait, while TA §6.1 and §8.4 only forbid unintended latency penalties and leave interview-time behaviour during an awaited response unresolved. The Owner now also requires that background processing never pauses the world automatically. | R41, R57, TA §§6.1, 8.4, ID §10 | Revised wording separates technical waiting from simulated time, keeps background work non-pausing, and records OD-14a (awaited player-facing response) as open with candidate alternatives A to E, of which E assigns a simulated conversational duration independent of inference latency. The M05-W01 prototype compares the viable alternatives, and no alternative may disadvantage a Player solely because of slower hardware (Requirement 57 criteria 9 to 11). Reading confirmed by the Owner; the choice among alternatives remains open. | Reading confirmed; choice open (OD-14a, M05-W01) |
| C-19 | PG §5 records generator revision "where required for reproducibility", while Requirement 54 criterion 8 and Requirement 22 now require the generator version in every Content_Lock and realised element. PG does not define compatibility rules between generator versions and old saves. | R22, R23, R54, PG §§4–5, 11–12 | RESOLVED (Owner approved the stricter policy): the generator version is recorded in every Content_Lock and in the provenance of every procedurally generated element; fully authored elements need no artificial generator provenance. A supported active Case or save must still be able to access its locked generator version when permitted in-case generation (bounded visitors) is required, and installing a newer generator must not invalidate an otherwise supported save. The compatibility policy is defined at M03-W03, subject to Owner approval, and verified at M03-GATE (Requirements 22, 23, 52, 54 and 56). PG §5 is amended accordingly. | Resolved (policy content approved at M03-W03) |
| C-20 | ID §11.3 proposes the prosecutor consider the complete acquired record; Requirement 31 criteria 11 and 12 let only submitted contradicting records weaken a submission. | R31, ID §11.3 | Consistent with C-17 (Owner-resolved); no change, recorded for traceability. | Resolved by C-17 |

### Architectural risks

| ID | Risk | Mitigation | Where addressed |
| --- | --- | --- | --- |
| RK-01 | Fluent but semantically wrong dialogue breaks the mystery | Validated meaning, constrained wording for critical facts, real-model gate, no large production before M02-GATE | R36–R43 |
| RK-02 | Rendering and local inference compete for CPU, GPU and memory | Combined measurements and budgets at M04, M06, M08, M10, M12 | R67 |
| RK-03 | Generated residents change when content or catalogue changes | Persist realised state, stable IDs, no reroll tests | R54, R50 |
| RK-04 | Revision retention grows without bound or is lost | Immutable content store, retention policy (initial M03-W01, final M12-W01) | R22, OD-19 |
| RK-05 | A later Mystery becomes unsolvable after a permitted earlier outcome | Allowed-consequence fixtures, validation across prior states, guaranteed sources | R28, R75, OD-18 |
| RK-06 | Stale asynchronous results mutate a restored session | Request identity and context version, discard on mismatch | R16, R41, R48 |
| RK-07 | Interrupted save or transition corrupts a career | Prepare and validate then commit, previous valid state kept | R48 |
| RK-08 | Hidden information leaks through debug output, UI, archive or errors | Read-only projections, filter-before-retrieval, separate diagnostics | R16, R28, R79 |
| RK-09 | Art production exceeds capacity | Reference scene, modular kit, bounded initial area, M04 gate | R63, R71 |
| RK-10 | Swedish speech recognition quality or hardware load blocks M10 | Separate gate, early spike, explicit release-profile decision | R45, OD-17 |
| RK-11 | M14 scope creep delays Case 1 | Pull forward only story-required capabilities | R3, R76 |
| RK-12 | Real-model tests are non-deterministic and flaky | Keep them separate from fast tests; evaluate by semantic expectations | R15, R43 |
| RK-13 | Model and runtime licences restrict distribution | Licence register before bundling | OD-30 |
| RK-14 | A single developer assistant has limited capacity across sessions | Small reviewable tasks, one authoritative task location | R6 |

## Appendix F: Child-specification decomposition (Owner-approved)

This decomposition is approved by the Owner, subject to the corrections incorporated below (conditional release dependencies and the M15 dependency on M14). The master `stadens-fall` specification keeps the requirements, architecture, dependency plan and milestone tracker. Each child owns the detailed tasks of its work packages. The master tracker links to each child's tasks and does not duplicate them.

| Child spec | Scope | Work packages owned | Predecessor capabilities | Final integration gate |
| --- | --- | --- | --- | --- |
| `sf-foundation` | Repository, toolchain, decisions, build and test | M00-W01 to M00-W05 | none | M00-GATE |
| `sf-investigation-core` | Domain identity, content loading and validation, records, evaluation, test harness | M01-W01 to M01-W06 | sf-foundation | M01-GATE |
| `sf-local-dialogue` | Provider, interpretation, knowledge and disclosure, validation, evaluation | M02-W01 to M02-W07 | sf-investigation-core | M02-GATE |
| `sf-career-persistence` | Saves, backups, generation, transitions, recovery | M03-W01 to M03-W05 | sf-investigation-core | M03-GATE |
| `sf-visual-reference` | Reference scene, asset conventions, characters, performance | M04-W01 to M04-W06 | sf-foundation, sf-local-dialogue | M04-GATE |
| `sf-world-time` | Clock, scheduler, activities, sleep, deadline, environment | M05-W01 to M05-W06 | sf-investigation-core, sf-career-persistence | M05-GATE |
| `sf-vertical-slice` | Integrated 3D investigation loop | M06-W01 to M06-W07 | sf-local-dialogue, sf-career-persistence, sf-visual-reference, sf-world-time | M06-GATE |
| `sf-case-one` | Case 1 plan, initial town, population, authored case, onboarding, alpha | M07-W01 to M07-W06, M08-W01 to M08-W06, M09-W01 to M09-W06 | sf-vertical-slice | M09-GATE (with M07-GATE and M08-GATE inside) |
| `sf-speech` | Local speech input, output, recordings | M10-W01 to M10-W05 | sf-local-dialogue, sf-vertical-slice | M10-GATE |
| `sf-transport` | Journeys, vehicles, driving, colleague travel | M11-W01 to M11-W06 | sf-visual-reference, sf-world-time, sf-vertical-slice | M11-GATE |
| `sf-release-one` | Release integration, quality, packaging | M12-W01 to M12-W06 | sf-case-one (always); sf-speech and sf-transport only where the public-release profile approved at M07-W05 includes M10 and M11 | M12-GATE |
| `sf-expansion` | Case 2, migration, extended world, creator tools | M13-W01 to M13-W05, M15-W01 to M15-W06 | sf-release-one (M13 and M15); sf-investigation-extensions, with M14-GATE as the default predecessor of M15 (narrowing to specific verified M14 capabilities requires Owner approval) (M15 only) | M13-GATE, M15-GATE |
| `sf-investigation-extensions` | Broader mechanics, delivered feature by feature | M14-W01 to M14-W07 | sf-case-one | M14-GATE |
| `sf-optional-extensions` | Optional_Scope, status not approved; created only after separate Owner approval | M16-W01 to M16-W03 | Separate approval | M16-GATE |

Each child spec that covers a pulled-forward M14 capability inherits that capability's requirement from Requirement 76 and keeps its M14 work-package ID.

Rules that apply to every child specification:

- Each implementation and verification task has exactly one authoritative location (Requirement 6). The master tracker links to child tasks and does not copy them.
- A child specification must not limit architectural planning to its currently implemented milestone. Requirements of later milestones that constrain an early architectural decision must be considered before that decision (Requirement 6).
- The `sf-release-one` dependency on `sf-speech` and `sf-transport` follows the public-release profile approved at M07-W05. The recommended profile includes both. If the Owner approves a profile that defers either capability, the dependency is removed for that capability only, and the capability becomes recorded Deferred_Scope with its own gate (Requirements 4 and 74).
- The dependency of M15 on the relevant M14 capabilities is represented as `sf-expansion` (M15 work packages) depending on `sf-investigation-extensions`. M14-GATE is the default predecessor of M15 for now. When M15 scope is defined, the dependency may be narrowed to the specific verified M14 capabilities that its deliverables require, subject to Owner approval.
- Deferred_Scope (M13 to M15 and any release-profile deferral) is committed later work. Optional_Scope (`sf-optional-extensions`, M16) is not needed for a complete single-player game.
