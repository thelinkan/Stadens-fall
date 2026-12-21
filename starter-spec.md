# Stadens fall — Starter Specification for Kiro

**Repository:** `stadens-fall`  
**Game title:** *Stadens fall*  
**Purpose:** Create the master development specification and implementation plan for the complete intended game, with a staged path through verified prototypes, the first public mystery and later expansions.

**Instruction to Kiro:** This is the starting brief for your specification work. Do not treat it as the final `requirements.md`, `design.md` or `tasks.md`. Read the supporting design documents, reconcile their requirements, then produce the Kiro specifications described below. Do not begin implementing the game until the project owner has reviewed and approved the resulting specification and explicitly requested implementation.

---

## 1. Your assignment

Plan the development of *Stadens fall* as a coherent product, not just as an isolated first feature or a disposable prototype.

You must produce an overall requirements, design and task plan that accounts for the complete intended single-player game and its future content lifecycle. Establish a practical implementation order, technical dependencies, intermediate deliverables, decision points and acceptance gates.

The first playable version must be built incrementally. Early technical experiments and small end-to-end slices should verify the foundations before significant town or mystery production. The architecture and early tasks must nevertheless anticipate the established long-term requirements, particularly persistent identity, historically compatible world expansion, locally grounded AI, saving and chronological case progression.

The project owner expects clear visibility into progress. Every defined roadmap milestone must be explicitly traceable to detailed implementation work and must end with an identifiable verification task showing when that milestone is achieved.

Do not attempt to implement the entire game in one task or require the production of all future city districts, assets and mysteries before the first case can be played.

---

## 2. Read the authoritative project documents first

The following documents have been prepared as the project design baseline. Read their full current contents before generating the master specification; do not rely solely on this brief or their headings.

The proposed repository layout places product steering at `.kiro/steering/product.md`, the design documents together under `docs/`, and this starter brief at the repository root. If the owner has placed the files elsewhere, locate them by their exact filenames and resolve the intended documents. Do not move or rename them merely to satisfy the illustrated layout.

| Document | Responsibility |
| --- | --- |
| `.kiro/steering/product.md` | Product steering and core design constraints. |
| `docs/game-design.md` | Overall vision, agreed gameplay, world, player experience, scope and non-goals. |
| `docs/domain-model.md` | Conceptual domain, identities, relationships, time, knowledge, evidence and career semantics. |
| `docs/investigation-design.md` | Investigation mechanics, physical sources, interviews, team work, evidence sufficiency, outcomes and retry. |
| `docs/ai-design.md` | Local AI responsibilities, knowledge boundaries, grounded dialogue, cooperation, evidence-conditioned disclosure and speech. |
| `docs/world-model.md` | Persistent town, historical state, population, interiors, simulation, transport and between-case expansion. |
| `docs/procedural-generation.md` | Reviewed authoring-time generation, bounded runtime generation, constraints, persistent instances and conflict resolution. |
| `docs/content-format.md` | Separate content packages, stable references, historical availability, versioning, compatibility and validation. |
| `docs/asset-pipeline.md` | Stylised realism, reference environment, reusable 3D assets, character/clothing production, asset integration and quality. |
| `docs/technical-architecture.md` | Proposed technology choices, engine/core boundaries, subsystem contracts, persistence, performance and testing. |
| `docs/development-roadmap.md` | Authoritative proposed milestone structure, work-package IDs, dependencies, verification gates, release profile and binding Git workflow. |

Inspect the current repository and any existing steering/specification files before creating new files. Do not overwrite or discard existing project work.

If a required design document is missing or there are multiple conflicting revisions, report the issue and ask the project owner to resolve it before treating its contents as known. Do not reconstruct a missing design from assumptions.

In particular, use the current revision of `development-roadmap.md` that contains **Section 2.5 — Binding Git workflow and Kiro attribution**, and the current revision of `world-model.md` in which recurring narrative use and case involvement are independent of person identity.

### 2.1 Authority and unresolved decisions

- Explicit project-owner decisions and binding design requirements govern the specification.
- The roadmap is the baseline for milestone identities and developmental dependencies. Technical proposals within it remain proposals where labelled as such.
- An example, recommendation or item marked proposed/open/deferred is not an approved fixed product requirement.
- Where the documents overlap, derive a coherent requirement from the agreed semantics and reference the source documents instead of creating contradictory duplicate rules.
- If an important conflict cannot be reconciled, report the conflicting sections, your recommended approach and its consequences. Ask for the owner's decision rather than silently changing the design.
- Resolve technology or scope questions at the earliest appropriate decision gate. Record legitimately deferred decisions and affected milestones. Do not require the owner to answer every late-game detail before starting the foundation.

---

## 3. Product end state

*Stadens fall* is a Swedish-only, third-person, semi-open-world police investigation game in a fictional modern Swedish town. The player leads investigations into authored murders and disappearances, freely questions residents through local AI in Swedish text and speech, preserves and interprets evidence, directs police work and submits a supported conclusion to the prosecutor. The player must feel that **they have solved the mystery**.

The intended end state includes persistent people and city history across a chronological series of authored cases, constrained background generation, activity-dependent time, sleep, weather and travel (on foot, personal driving and colleague-assisted transport), free saving and exact retries, separate versioned expandable content, and reusable production and authoring tools. Use the complete [Game Design](docs/game-design.md) and [Product Steering](.kiro/steering/product.md) for all detailed commitments, including scope boundaries. Multiplayer and a player-facing scenario editor remain optional future product decisions, not prerequisites.

All player-facing material is Swedish; development documents, technical specifications, source-code naming and communication with Kiro are English. Do not introduce a localisation system for hypothetical future languages.

---

## 4. Binding design invariants

The authoritative requirements are in the design documents listed in Section 2; the following is a navigation map for foundational constraints, not a second set of gameplay rules. Derive and verify the full requirements, including negative conditions, from the referenced sections rather than this abbreviated brief.

| Concern | Primary source and critical architectural implication |
| --- | --- |
| Truth, identity and evidence semantics | [Domain Model](docs/domain-model.md), §§1–2, 4, 6–12: separate facts, knowledge, statements, acquired evidence and player conclusions; stable identity independent of provenance, case involvement or representation. |
| Investigation and resolution | [Investigation Design](docs/investigation-design.md), §§3–12: preservation requires a player action; historical police archive and actual earlier-case records (§9.4), physical examination at appropriate locations, approval for requests, qualitative sufficiency without compulsory reconstruction, controlled closure/feedback, success-only voluntary solution reveal and retry. |
| Grounded free questioning | [AI Design](docs/ai-design.md), §§2–10: local model is not authoritative, one interviewee at a time (Domain Model §8), individual knowledge and disclosure, evidence-conditioned cooperation/confession, allowed response validation, actual transcript. |
| Persistent town | [World Model](docs/world-model.md), §§2–7, 12: chronological cases, historical applicability independent of release date, expansion only between cases, legitimate dated changes instead of rewriting history, ordinary temporary visitors under locked case rules, character ageing including the player, accepted failure compatible with future cases. |
| Generation | [Procedural Generation](docs/procedural-generation.md), §§2–5, 10–12: reviewed authoring and constrained runtime generation, protected relevant people and surroundings, realised state rather than a seed alone. |
| Content revisions | [Content Format](docs/content-format.md), §§4–6, 10–12: separate town/mystery packages, explicit capabilities, mandatory case deadlines and non-overlapping consecutive case windows (§7.1), authored historical archive files with case/date visibility separate from earlier played-case records (§7.6), active revision isolation, compatible additions and exact restoration. |
| Simulation, presentation and saves | [Technical Architecture](docs/technical-architecture.md), §§4–11; [World Model](docs/world-model.md), §§4–5, 8–10; [Game Design](docs/game-design.md), §§7, 12: authoritative logical state independent of rendering, continuous context-sensitive time, controlled physical access, local inference without unintended time costs and independent case-start backup. |
| Visual direction | [Asset Pipeline](docs/asset-pipeline.md), §§2, 6–9, 12: stylised realism, modular readable assets and consistent presentation that does not distinguish clues by quality. |

There is one intended difficulty level, with scenario-specific complexity, time pressure and resources (Game Design §3). The initial proof may implement only a subset, but no feature design or prototype may contradict these long-term constraints. Ordinary gameplay must not silently send conversations or speech to an online AI provider.

---

## 5. Technology direction and architecture

Use [Technical Architecture](docs/technical-architecture.md) as the primary source for proposed technology, module boundaries, deployment and testing. Its starting direction is Godot/.NET and C#, a modular monolith with testable engine-independent core, structured JSON content, local SQLite saves, replaceable local AI (Ollama candidate) and speech providers. [Asset Pipeline](docs/asset-pipeline.md) owns the Blender/glTF/GLB workflow and presentation bindings.

These are proposals where so identified in the source documents, not final technology selections. At M00 verify build, test, export, storage and local provider integration; propose any materially better alternative with trade-offs and seek approval. Refine model, language quality, performance and other decisions at their roadmap gates. Avoid needless distributed/cloud services, unrestricted case scripting and speculative networking. The architecture must support established long-term invariants without building a universal framework before actual gameplay.

---

## 6. Required master milestone plan

Use the complete updated `development-roadmap.md` as the definitive source of milestone work packages and gate criteria. The table below is a compact index, not permission to omit any detailed roadmap acceptance condition.

| Milestone | Intended outcome |
| --- | --- |
| M00 | Project foundation and technical decisions |
| M01 | Data-driven investigation core and synthetic non-3D case |
| M02 | Grounded free-question local AI in Swedish |
| M03 | Persistent career, constrained generation, save/restore and content expansion |
| M04 | Approved playable visual and asset reference |
| M05 | Game time and living-world simulation |
| M06 | Integrated 3D investigation vertical slice |
| M07 | Approved first mystery and town production plan |
| M08 | Initial playable town and persistent population |
| M09 | Complete introductory mystery — internal alpha |
| M10 | Local Swedish speech and interview recordings |
| M11 | Personal driving and colleague-assisted transport |
| M12 | First public release candidate and release |
| M13 | Second mystery and verified real world expansion |
| M14 | Broader investigation capabilities |
| M15 | Extended living world and repeatable content production |
| M16 | Optional future product extensions |

Use the predecessor gate table in roadmap Section 3 and the full work-package/gate definitions, rather than maintaining a second dependency table here. Gate dependencies do not prohibit earlier preliminary work. Schedule parallel activities and early technical spikes where appropriate. For example, concept art, a test street-corner blockout, story outlines or speech/transport evaluation can begin before their final integration milestones.

The plan must show the entire route from M00 through M15, with M16 represented as explicitly optional/deferred scope. Do not create a specification covering only project setup or the first isolated prototype.

Do not imply that all early and future feature tasks have equal priority or must be implemented in a single uninterrupted session. Organise the plan into appropriately sized increments and preserve a visible path from foundations to the intended product.

### 6.1 Release profile and production scope

Distinguish the non-3D synthetic prototype, integrated 3D vertical slice, complete internal Case 1 alpha, first public release, actual subsequent case release and broader full-product capabilities. The authoritative scope matrix is roadmap Section 21.

M07 must approve the actual first mystery, required mechanics, initial area and asset plan (see World Model §11 and Asset Pipeline §16), protected surroundings, natural onboarding and public feature profile. Case 1 is an implicit tutorial within a genuine investigation; do not invent and lock its canonical story in this planning phase.

The recommended public release includes text and local speech plus personal driving and colleague-assisted travel (M10/M11), subject to M07 owner approval. Retain the gates even if deferred. Pull forward individual M14 mechanics required by Case 1 and retain their traceability. No case-critical placeholder may ship.

---

## 7. Required outputs from Kiro

Use Kiro's supported Spec workflow and existing repository conventions. The proposed master specification name is `stadens-fall`. A typical layout would be:

```text
.kiro/
  steering/
    product.md
    ...
  specs/
    stadens-fall/
      requirements.md
      design.md
      tasks.md
```

These filenames are the intended outputs. Adapt organisation if the installed Kiro version or existing project structure requires it, while preserving the responsibilities below.

### 7.1 Requirements specification

Create a coordinated master `requirements.md` covering the intended product rather than only the next implementation task.

Include:

- Product purpose, player role, intended experience and boundaries.
- Functional and non-functional requirements derived from the agreed source documents.
- Verifiable acceptance criteria, including negative conditions and representative failure/recovery cases.
- Persistence, historical validity, regular save, backup, content update/migration and chronological continuity requirements.
- Person identity and role independence; generation and knowledge boundaries.
- Local AI and speech, investigation mechanics, world simulation, assets/presentation, content production and expansion requirements.
- Explicit distinction between initial prototype, internal alpha, first public release, later required functionality and unapproved optional extensions.
- Source/section and milestone/work-package references.

Use a consistent requirement-ID approach compatible with Kiro. Where useful, express testable behaviour with clear conditions and expected results.

Do not duplicate lengthy source documents verbatim; preserve their meaning and traceability. Avoid generic acceptance criteria such as “the AI works” or “the city is realistic”. Important invariants must be testable.

### 7.2 Design specification

Create a master `design.md` that explains how the requirements can be delivered over the full milestone sequence.

Include:

- Proposed technology decisions, alternatives, constraints and early validation gates.
- Engine-independent game core, application use cases, Godot adapters/presentation and infrastructure boundary.
- Authority and permitted data/state flows between domain, AI, evidence, simulation, content loader, persistence and UI.
- Identity/reference contracts, content revision isolation, calendar/time and world state ownership.
- Constrained generation and stable realised state; expansion integration and historical conflict resolution.
- Local AI processing, validated semantic outcomes, uncertainty, speech extension and asynchronous request/cancellation handling.
- Evidence/source preservation and case evaluation boundaries.
- Save snapshots/backups, active content locks, migrations and failure recovery.
- Simulation fidelity and scheduler integration; visual asset and domain-identity bindings.
- Testing architecture, fixture strategy, real-model assessment, playable reference tests, regression and release checks.
- Development sequencing, technical risks and open decisions.

Resolve architectural choices necessary for the foundation. Where later details depend on evidence from spikes or unapproved gameplay decisions, identify the alternatives, affected interfaces, responsible milestone and explicit decision task rather than locking an invented solution now.

The design must be concrete enough for Kiro to produce executable tasks. Do not create placeholder APIs for every imaginable future feature, or claim a deferred subsystem has been designed/verified when it has not.

### 7.3 Task specification

Create a master `tasks.md` with implementable, appropriately sized tasks for the overall roadmap, not merely a list of milestone headings.

Include:

- Explicit dependencies and logical order, identifying work that can proceed in parallel.
- Stable mapping from detailed tasks to roadmap milestone/work-package identifiers.
- Implementation tasks, tests, integration and regression work, asset/content dependencies and manual/owner review tasks.
- Foundation decision spikes and later feature decisions placed before dependent implementation.
- Completion tasks for each milestone as described in Section 8.
- Separate approval and release gates; an internal prototype or passed test does not constitute a public release.
- Clear planned work for every long-term required capability and explicitly conditional/deferred handling of optional scope.

Each task should state its intended change, relevant acceptance checks and dependencies clearly enough for a coding assistant to execute and verify it without losing the broader project context.

Use sensible task size. Keep detailed work small enough to review, test and resume in later sessions with limited development-assistant capacity.

### 7.4 Master plan versus feature specifications

A single immense detailed specification may not be the best way to implement a long-lived game. You may create subordinate feature specs for cohesive subsystems or increments where this improves maintainability.

If splitting the work:

- Maintain the master requirements, architecture and roadmap-linked task/dependency plan across the entire intended product.
- Identify each proposed subordinate spec, its scope, predecessor capabilities, tasks or work-package ownership, and final integration gate.
- Maintain one authoritative detailed task location for each piece of work. The master plan may reference child tasks/specs rather than independently duplicate their status or instructions.
- Plan all roadmap work packages before implementation begins. Feature-level design that genuinely depends on a later prototype may be refined at its decision gate, with a concrete decision/validation task rather than an unspecified placeholder.
- Preserve a unified milestone tracker and coverage mapping as specs are added.
- Do not interpret “we will create a later spec” as completion of a required capability.

At the end of this planning phase, the owner must be able to see the development route from project foundation through the finished first case, subsequent expansions and full intended single-player capabilities, even if exact late-stage code design is deliberately deferred.

### 7.5 Coverage and decisions

Provide a practical traceability view (in the master spec or one small accompanying document) mapping:

```text
Source requirement/section -> requirement ID ->
roadmap milestone/work package -> implementation task or child spec ->
acceptance/verification task
```

Cover all 17 milestone IDs and every work package in the current roadmap, including explicit conditional/deferred status for optional M16 activities. Do not silently drop a requirement because it is not necessary for the first case.

Maintain a concise open-decision register: issue, relevant source, recommendation or alternatives, affected milestones, latest safe decision point, owner approval requirement and verification plan.

Do not introduce a requirement for calendar estimates unsupported by measured effort. Provide relative dependencies and task decomposition instead.

---

## 8. Mandatory milestone task notation and completion rules

Apply [Development Roadmap](docs/development-roadmap.md) §§2.1–2.4 in full, including its task mapping example, definition of done and progress tracker. The owner must see **after which concrete task each milestone is achieved**. Each detailed task maps to its stable work-package ID(s); every milestone has an executable, explicitly labelled `[Mxx-GATE]` verification task after its prerequisites, even if work spans feature specs.

The gate must verify the corresponding roadmap acceptance conditions and record the result, evidence, limitations and owner approval where required. A stub, placeholder asset, theoretical design, mocked AI alone or incomplete demonstration is not proof of actual required functionality. When a gate fails, identify blockers, remediation and affected dependencies. Report achieved milestones and next approved work to the owner.

**Achieving a milestone is not authorisation to commit or publish.**

---

## 9. Binding Git workflow and Kiro co-authorship

Apply [Product Steering](.kiro/steering/product.md) and [Development Roadmap](docs/development-roadmap.md) §2.5 immediately, including while writing specifications. The binding Git rules are already recorded in permanent product steering; verify their inclusion at M00.

- **Never create a Git commit without explicit owner instruction to commit the relevant changes.** Leave work uncommitted otherwise. No task, milestone, test, general implementation instruction or release preparation supplies that permission.
- **Every authorised commit containing Kiro contributions must credit Kiro as co-author.** Use the owner-approved identity with the `Co-authored-by: Kiro <kiro@example.invalid>` trailer (Owner-approved identity, OD-01; reserved non-routable domain). Provide the trailer for owner-created commits, never credit unrelated work, and do not replace the human author's identity.

The roadmap contains the complete workflow, including scope, attribution verification and the distinction between commit and publication authorisation.

---

## 10. Testing, verification and quality expectations

Derive test and verification tasks from the full technical architecture (Section 15), the domain-specific acceptance sections and every roadmap gate. Require engine-independent synthetic fixtures, actual local Swedish model/speech evaluation where applicable, integrated performance and visual verification, invalid input and asynchronous failure tests, content/update/retry/chronology compatibility and success/incomplete/failure outcome tests. Include blind Swedish playtests of actual mysteries with people who do not know the solution. Verify permitted prior-case states and update paths before each new mystery release.

Choose concrete initial performance and quality thresholds through the relevant early spikes and obtain owner approval. Do not claim unperformed tests or fabricate benchmark results.

---

## 11. Production and assistant workflow

Follow [Asset Pipeline](docs/asset-pipeline.md) §§5, 15–17 for production roles, reusable assets and approval. The owner can supply ChatGPT-assisted concept images, textures, labels, Blender scripts and other approved material; Kiro implements engine capabilities, imports, integration, validation, tests and tooling. A reference image is not a game-ready 3D model.

Distinguish owner-provided inputs/reviews from independently executable tasks. Load the relevant source sections for each task instead of restating the full design in prompts, but consult cross-cutting domain, content and architecture contracts whenever affected. Report blockers, focused remedies, dependency impacts, actual changes, tests and limitations. The owner controls implementation approval, milestones, commits and release.

---

## 12. Expected response when this specification phase is complete

Once you have generated the master requirements, design and tasks (and any justified immediately necessary supporting plan/spec structure), provide the project owner with a review summary containing:

1. The files created or changed and their intended responsibilities.
2. How the overall task plan covers the roadmap from M00 through M15 and the explicitly optional M16.
3. Where in the task list each milestone is verified and marked achieved, including tasks that span child specs.
4. The proposed initial implementation order and first few practical work items.
5. Critical technical choices and which require decisions before implementation.
6. The recommended first-public-release scope and every proposed deviation or deferral.
7. Important unresolved questions, dependency risks and owner decisions needed now versus later.
8. Confirmation that the Git/attribution rules are recorded and that you have not created an unauthorised commit.

Stop after presenting the planning deliverables and review summary. Wait for explicit approval and an implementation instruction. Creating this specification is not authorisation to start building the game or committing project files.

**Success means that the project owner can review a complete coherent path from the presently empty or initial project to the intended persistent single-player investigation game, with visible intermediate achievements, explicit dependencies and safely deferred decisions, rather than receiving an impressive but unexecutable monolithic plan or a specification covering only the first prototype.**
