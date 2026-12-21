# Stadens fall — Technical Architecture

**Status:** Draft for review  
**Scope:** Executable architecture, technology selection, subsystem responsibilities, data and control flow, time and simulation, local AI integration, persistence, performance, testing and extension boundaries.

This document brings together [Game Design](game-design.md), [Domain Model](domain-model.md), [Investigation Design](investigation-design.md), [AI Design](ai-design.md), [World Model](world-model.md), [Procedural Generation](procedural-generation.md), [Content Format](content-format.md) and [Asset Pipeline](asset-pipeline.md).

The purpose is to define an architecture capable of supporting the intended finished game while allowing development through small, independently verifiable milestones. It is not a requirement to build every subsystem listed here before the first playable mystery.

Established product requirements take precedence over technical preferences. Items marked **proposed** describe recommended implementation directions to be tested and confirmed. **Open** items remain decisions for the appropriate technical specifications. Example module and interface names are illustrative.

---

## 1. Architectural objectives and constraints

1. **One authoritative game state.** Objective world state, individual knowledge, investigation records, permissions and case outcomes have clearly defined owners. Rendering, user interfaces and AI providers cannot independently change those facts.
2. **Data-driven mysteries.** The executable provides reusable gameplay capabilities. The town, separately released mysteries, catalogues and presentation resources are separately defined content.
3. **Fixed mystery truth, dynamic investigation.** World activities, player choices and AI-assisted conversations may evolve within scenario rules without rewriting the authored solution.
4. **Persistent chronological career.** Stable identities, historical continuity, content revision isolation and reproducible case-start retries are fundamental architecture constraints.
5. **Local-first.** Runtime dialogue and eventual Swedish speech processing are local. Ordinary single-player play must not require a cloud AI service.
6. **Testable without graphics.** The core investigation, world transition, persistence and dialogue validation logic must be testable independently of a large 3D scene.
7. **Separate simulation and presentation.** A logical person or event continues to exist and evolve when an associated Godot node is absent.
8. **Incremental development.** Prove the riskiest contracts on small fixtures and vertical slices before producing significant volumes of game assets and authored mysteries.
9. **Future extension without speculative infrastructure.** Leave practical boundaries for future content, features and possible networked play, without requiring a multiplayer architecture for the initial single-player game.
10. **Efficient resource use.** Simulation, rendering and local inference must run together on feasible player hardware.

The initial platform is a desktop game. The intended player experience, Swedish-only language, third-person perspective and semi-open world remain as described in the game design.

---

## 2. Recommended technology direction

### 2.1 Game engine and programming language

Godot is the selected engine direction. The exact stable engine version must be chosen and pinned during the foundation milestone.

**Proposed:** use the Godot 4 series with the .NET-enabled editor and C# as the primary language for application and domain code.

The principal reason is that *Stadens fall* depends heavily on structured domain semantics, persistent state, references, validation and complex interactions between investigation and simulation logic. A strongly typed C# domain library can be tested using ordinary .NET tooling without requiring the complete Godot project to run.

Godot handles rendering, input, physics, animation, audio, user interfaces, navigation integration and desktop deployment. Its C# integration requires the .NET-enabled Godot toolchain. Desktop targets fit the intended platform direction; do not assume that this choice also commits to a browser build.

GDScript remains a legitimate alternative if a foundation prototype demonstrates a substantial advantage. If C# is selected, avoid arbitrarily mixing two languages across the core game systems. Small editor or presentation scripts may use a different supported language only when justified and isolated.

**Proposed decision gate:** before substantial feature implementation, verify that the selected Godot/.NET versions can build, execute a separate game-core library, load a simple test scene, run a core test suite, invoke a local inference endpoint and export a functioning desktop build.

Record the chosen versions and relevant platform limitations in the project's technical steering and dependency configuration. Upgrade intentionally rather than automatically changing the toolchain midway through production.

### 2.2 Technology candidates

| Area | Recommended starting direction | Status |
| --- | --- | --- |
| 3D engine | Godot 4, with .NET if C# is confirmed. | Godot selected; exact version and language proposed. |
| Core application | C# domain and application modules, independent of Godot APIs where practical. | Proposed. |
| Authored content | UTF-8 JSON with versioned structural and semantic validation. | Proposed in Content Format. |
| Career persistence | Local SQLite store with versioned save semantics and recoverable snapshots; validate through a small persistence spike. | Proposed. |
| Local language model runtime | Ollama through a replaceable local adapter initially; llama.cpp or another suitable local provider may be evaluated. | Candidate, model and provider not fixed. |
| Speech recognition and output | Replaceable local Swedish-capable services after text dialogue is proven. | Long-term requirement; implementations open. |
| Asset authoring | Blender, with tested glTF/GLB exchange and native Godot integration resources. | Proposed in Asset Pipeline. |
| Core automated tests | Ordinary .NET unit and integration test framework if C# is selected. | Proposed; choose one supported framework. |
| Build and version control | Git/GitHub, automated validation and reproducible builds from pinned dependencies. | Proposed workflow. |
| Initial desktop target | Windows desktop first, with portable boundaries where sensible. | Proposed; Linux/macOS release support not yet committed. |

A small development team should avoid maintaining several alternative production implementations before a requirement justifies them. Use replaceable boundaries for genuinely uncertain dependencies, particularly AI providers, storage and engine presentation.

### 2.3 Deployment shape

**Proposed:** start with a modular monolith:

- One locally running game application containing the game core, application services and Godot integration.
- Local content packages and player save storage.
- A separately running or embedded local AI runtime, accessed through a narrow adapter.
- Local speech components when introduced.
- Offline authoring, validation, build and test tools.

Do not introduce a mandatory remote server, distributed microservices, central player database, account system or network replication infrastructure for the first single-player version.

---

## 3. Logical layers and dependency direction

### 3.1 Architecture overview

```text
                  Godot presentation
          UI / 3D / input / camera / audio
                           |
              Commands and safe view queries
                           v
                    Application layer
           Career / case / interview orchestration
                           |
                           v
                     Domain game core
       World / clock / people / knowledge / evidence
       Rules / permissions / case evaluation / events
                           ^
                           |
              Validated content definitions
                           |
                      Content loader

      Application and infrastructure adapters
        |             |              |
        v             v              v
    Persistence    Local AI      Asset bindings
    and backups     and speech    / Godot services
```

The diagram is conceptual. Content and infrastructure adapters are coordinated by application services; they must not bypass domain rules to mutate the core.

### 3.2 Domain layer

The domain layer contains the important identities, state and rules described in the domain model. It should not depend on Godot nodes, scene trees, specific model providers, SQL implementation details or player-facing UI controls.

Representative responsibilities:

- Person, location, object, household and world identities and relationships.
- Historical availability and applicable world state.
- Case and career progression.
- Objective facts versus knowledge, beliefs and statements.
- Investigation evidence, ownership, acquisition and provenance.
- Case-specific permissions, assignments and resource constraints.
- World time, relevant events and permitted state transitions.
- Scenario-controlled evaluation and outcome semantics.

Keep the domain model accessible to tests that can construct small coherent worlds without rendering them.

### 3.3 Application layer

Application services orchestrate user actions and use cases. They load appropriate content, call domain rules, coordinate side effects and expose safe outcomes.

Examples include:

- Start, conclude and transition between cases.
- Inspect an available object, preserve a photograph or collect an item.
- Initiate a conversation and submit an interview question.
- Request a colleague's work or an investigation permission.
- Process a scheduled activity or completed analysis.
- Save, load or restore a career snapshot.
- Submit a case to the prosecutor and present the permitted feedback.

The application layer defines interfaces for external dependencies such as persistence, local inference, resource loading and asynchronous jobs.

### 3.4 Infrastructure and presentation

Infrastructure implements the application-facing interfaces:

- Package parsing, validation and revision resolution.
- Local storage and snapshot operations.
- Local inference transport, model discovery and speech adapters.
- Technical logging, configuration and asset mapping.
- Godot-specific integration services.

Godot presentation handles input, camera, interaction selection, rendering, animation and player-facing UI. A scene may represent a building, a person or a held object but is not the final authority for its semantic identity or history.

The UI and dialogue contexts receive permitted state projections. Neither should casually receive the entire protected mystery definition.

### 3.5 Avoiding unnecessary fragmentation

The boundaries above need not initially be separate deployable projects or dozens of assemblies. A small number of well-defined projects and internal modules is sufficient.

**Proposed:** maintain a game-core project, application/infrastructure modules, a Godot host and test/tool projects. Split further only when dependency isolation or maintenance justifies it.

Avoid introducing an enterprise-style framework, a universal plugin platform or a separate service per subsystem solely because the long-term design is large.

---

## 4. Authoritative state, commands and events

### 4.1 State ownership

| State or behaviour | Authoritative owner |
| --- | --- |
| Authored mystery truth, fixed historical facts and permitted scenario rules | Validated content and game core. |
| Realised persistent people, possessions, locations and historical changes | Career world state. |
| Current logical location, activities, time and environmental state | World simulation. |
| Individual knowledge, beliefs, disclosure conditions and interpersonal state | Character and knowledge rules. |
| Acquired material, submissions, decisions, assignments and investigation outcomes | Investigation and case state. |
| Player input, camera, visual appearance, animation and interaction feedback | Godot presentation, coordinated with domain state. |
| AI-proposed interpretation, dialogue or candidate action | Advisory provider output; not authoritative until accepted. |
| Saved career, state references and immutable case-start state | Persistence mechanisms acting on validated snapshots. |

Do not create a second independently mutable copy of a person in the character renderer or a second investigation truth in a language model prompt.

The game core may consume validated information from physical simulation, for example a player's movement or a completed interaction. The boundary must distinguish a physically displayed state from a consequential world event.

### 4.2 Commands, queries and committed events

**Proposed:** use explicit application commands and read-only queries for consequential gameplay actions.

A command describes an intended action. The core verifies current state, references, access requirements, time and applicable rules. An accepted command produces the defined state change and, when useful, a committed domain event. A rejected one produces no unintended change.

Illustrative commands:

- Request access to a location.
- Inspect an available physical source.
- Acquire a source or photograph.
- Present an acquired record during an interview.
- Submit a free-text question.
- Assign an available colleague to a supported task.
- Advance an authorised time-consuming activity.
- Submit the investigation to the prosecutor.

Queries expose only information appropriate for their caller and context. A player-facing query for a list of known persons is not a query for all hidden case roles.

Events can represent meaningful occurrences for simulation, evidence history, UI notification and debugging. They do not require a full event-sourcing architecture.

**Proposed:** retain authoritative snapshots plus the relevant committed history, rather than requiring every past frame or event to be replayed to reconstruct a save.

### 4.3 Single coherent mutation path

Local AI, speech inference, file loading and expensive generation tasks can run asynchronously. They must not mutate authoritative state concurrently without coordination.

**Proposed:** use one serialised game-session mutation path, coordinated with Godot's relevant update thread. Background work can operate on bounded snapshots or proposals and return validated results.

A completion is checked against the session, active case, applicable state and original request. If the player has restored a save, ended an interview, left a relevant context or otherwise invalidated the request, stale output must not commit into the new state.

Avoid making every animation frame a domain command. Continuous physical input and presentation updates should use appropriate engine mechanisms, with consequential transitions passed through the authoritative boundary.

---

## 5. Content loading and historical transitions

Implement the independent, versioned content model specified in [Content Format](content-format.md).

### 5.1 Content registry and validation

The content layer should resolve:

- Stable package and entity identifiers.
- Required engine capabilities and supported schema versions.
- Compatible dependencies and resource mappings.
- Historical validity intervals and dated events.
- Official mystery chronology.
- Required case definitions and authored constraints.
- Protected generation controls and ordinary background catalogues.

Run structural and semantic validation at the relevant authoring, installation and case-initialisation stages. Required content that cannot be resolved must prevent invalid play.

The executable must not require a switch statement or bespoke scene controller for each authored building or mystery. If new content requires an unsupported gameplay capability, introduce that capability through a deliberate engine feature and declare its requirement.

### 5.2 Active content lock

**Proposed:** create a resolved content lock when a case starts, identifying exact compatible mystery, town, asset, catalogue and generation-input revisions. Use [Content Format](content-format.md) §§10–11 for installed versus active content and revision-retention contracts and [World Model](world-model.md) §3 for historical integration. Pass the lock to all content consumers; an active investigation and restored backup must not see newly installed revisions.

### 5.3 Atomic case transition

Implement the chronological and historical transition described in [World Model](world-model.md) §3 and [Content Format](content-format.md) §11 as a coordinated application operation, not independent scene-loading callbacks.

**Proposed:** resolve and validate next content; prepare dated history, reservations and missing generated state against the prior valid career; validate the result; commit career state, resolved lock and case-start snapshot as one recoverable transition before activating the next investigation and its presentation. Retain the prior valid career on failure. Occupancy resolution follows [Procedural Generation](procedural-generation.md) §10.

Historical changes may be computed directly over the interval according to authorised event and generation rules; do not require simulation of every intervening moment.

---

## 6. World clock, simulation and activity scheduling

### 6.1 Clock model

The simulation has one authoritative world clock. World time, elapsed real time, rendering/physics update time and technical processing latency are distinct.

The mystery defines the historical start date, mandatory latest completion deadline and any additional earlier deadlines (Content Format §7.1). The game clock advances continuously during the active investigation under the applicable activity-dependent rate. Enforce the latest deadline through the authoritative scheduler: when time reaches or would cross it, resolve any still-active investigation as closed at the deadline, rather than permitting play beyond it. No pending action completing at or after closure may turn that failure into success. Respect already concluded outcomes. Validate the next-case window before transition and never rewind time during ordinary progression.

For example, walking and general searching can advance game time faster than close examination of an object or an interview. The precise scale, treatment of menu use, interview preparation, waiting and sleep are not yet fixed.

**Proposed:** expose a clock service with explicit modes or activity modifiers. Game systems consume the same authoritative time and intervals; they must not independently invent their own elapsed game time.

When activity changes from travel to a close inspection, the simulation rate changes coherently across scheduled events, colleague work and weather. Reading speed, typing speed or local AI inference delay must not unintentionally create additional time penalties.

Use a consistent representation of absolute historical time, durations and civil date/time presentation. Pending events need stable ordering and unambiguous resolution at time boundaries. Exact time precision, time-zone rules and daylight handling are technical decisions.

### 6.2 Event and activity scheduling

**Proposed:** combine a logical event scheduler with activity state and physical simulation where required.

Consequential examples:

- A character begins a scheduled journey or leaves town.
- A colleague completes an assignment.
- Weather changes under the case's established rules.
- Evidence reaches a defined deterioration condition.
- The mandatory latest investigation deadline or an earlier authored closure condition is reached.
- A permitted news/public-information event produces an incoming tip.
- A character becomes available for an interview.

The scheduler must process all relevant events crossed when game time advances, including while a scene is unloaded or the player chooses a faster travel/activity option.

If two events occur at the same game time, use explicit priority or dependency semantics where ordering matters. Declared dependencies take precedence over priority; priority orders only events that no dependency orders, and a persisted stable tie-break resolves any remainder (Owner decision, Requirement 58). Do not rely on arbitrary hash iteration or node update order for authored consequences. Protect against runaway event chains at one game instant with validation where possible and a deterministic runtime bound whose breach aborts that instant atomically with a diagnostic (Owner decision, Requirement 58).

Persist relevant pending activities and events. They must not be lost or duplicated on save, load or restoration.

### 6.3 Simulation fidelity

Different areas of the world require different fidelity:

| Context | Proposed simulation approach |
| --- | --- |
| Player and nearby visible actors | Godot-based movement, animation, collision and interaction coordinated with logical entities. |
| Other modelled town areas | Logical routine, occupancy, travel and event scheduling, with selective physical simulation when necessary. |
| Unmodelled interiors | Logical presence, activity and availability, regardless of unavailable rendering. |
| Off-map destinations | Abstract travel and presence, with relevant time/availability effects. |
| Between mysteries | Dated history and permissible world transitions, not continuous interactive simulation. |

The logic may store a journey, route, schedule or destination without rendering the actor during its entire duration.

Switching between fidelity levels must preserve consequential location, travel time, identity, possessions and applicable history. A case-critical movement or observable event cannot be skipped because the associated model was unloaded.

The correct fidelity level depends on both proximity and investigative relevance. The implementation should not run separate unrestricted AI language-model agents for every background person.

### 6.4 Physics and world semantics

Godot provides the physical movement and presentation environment. Use appropriate engine mechanisms for player movement, pedestrian navigation, collision and, later, vehicles.

The world core retains the consequential semantic relationships: where a person is, whether a location is accessible, which route matters, what object was inspected and when a transition occurred.

Do not treat every physics collision as an authored fact or permit an arbitrary runtime contact to establish a case-critical witness observation.

**Open:** exact navigation and streaming techniques, simulation step frequencies, crowd capacity, traffic scope and reconciliation between off-screen logical journeys and visible movement. Validate these in small representative prototypes.

---

## 7. Investigation and case-rules architecture

### 7.1 Investigation information

Implement the distinctions in [Domain Model](domain-model.md) §§1, 6–8, 10, and the acquisition and review rules in [Investigation Design](investigation-design.md) §§3–5, 9. Expose appropriate read-only player projections, not hidden truth or automatic clue relevance.

Evidence preservation is an explicit application command with a defined result, not a side effect of rendering. Persist acquired content and historical context independently of the source's current state.

The police archive (Domain Model §7.6, Investigation Design §9.4) should provide a read-only query/retrieval boundary over permitted authored historical files and actual career archives. Validate case/date visibility and access before returning searchable metadata or document content; do not retrieve protected material then attempt to hide it only in UI. Explicit acquisition/reference commands attach the archived source and context to the current investigation without editing the original archive. Do not automatically expose the archive to dialogue models. The exact indexing and search implementation is deferred; a small deterministic fixture can prove the initial contract.

### 7.2 Case-defined mechanics

**Proposed:** introduce reusable typed conditions and effects incrementally. A scenario can configure supported actions, restrictions, scheduled events, evidence availability, assignments and disclosure rules.

Avoid unrestricted execution of arbitrary code from case data. Engine-side capabilities provide the authoritative operations; case data supplies meaningful parameters and references.

The first case need not implement every investigation operation. Nevertheless, the interfaces should allow later support for searches, arrest decisions, authorisations, requests for telephone or financial records, specialist analyses, public appeals, tips and delegated work without replacing the evidence or person model.

These mechanics are part of the fictional game design. Detailed police procedure, legal abstractions and game balance are defined in the relevant gameplay specifications.

### 7.3 Evaluation, feedback and outcomes

Implement [Investigation Design](investigation-design.md) §§11–12: qualitative strength, contradictions, approved alternatives, submission outcomes and protected feedback/solution access. Do not implement an evidence count or make the language model the evaluator.

**Proposed:** use scenario-defined evaluative rules or other validated, inspectable mechanisms. AI may express only the approved feedback meaning. Multiple-perpetrator policy, evaluation algorithm and longer-term consequences remain open for gameplay/domain design; avoid hardcoding storage or interfaces around exactly one culprit.

---

## 8. Local AI and speech integration

### 8.1 Provider abstraction

The AI subsystem described in [AI Design](ai-design.md) remains advisory and replaceable.

**Proposed:** define narrow application-facing contracts for:

- Free-question interpretation.
- Dialogue realisation from validated allowed meaning.
- Bounded assistance in semantic checking where useful.
- Speech-to-text.
- Text-to-speech.

The contract expresses structured inputs, outputs, cancellation, failure results and applicable configuration. It does not expose a mutable game-state reference or arbitrary command execution.

Begin with one suitable locally running language model if it can fulfil the required responsibilities acceptably. An Ollama adapter is a practical candidate because it offers local API-based inference; an alternative local runtime can be evaluated behind the same boundary. Do not commit to a particular model, quantisation, context size or inference configuration before Swedish-specific testing.

A deterministic scripted provider is important for automated tests, not a promised substitute for free natural-language gameplay.

### 8.2 Interview processing

A proposed processing path:

1. Capture the typed question or locally recognised speech.
2. Establish the active interview context, session identity and permitted references.
3. Interpret the question with bounded context.
4. Validate interpreted entities/topics and applicable evidence references.
5. Determine the allowed response meaning and possible authorised state effects.
6. Realise the response in natural Swedish.
7. Validate the result against the approved meaning and disclosure rules.
8. If necessary, retry within limits, ask for clarification or use a grounded fallback.
9. Commit the accepted response and authorised effects exactly once.
10. Deliver the accepted text and, when available, synthesised speech; preserve the relevant transcript and recording information.

The game core owns permission checks, knowledge, belief, disclosure, mood effects, confession conditions and evidence presentation consequences.

For a perpetrator's willingness to cooperate, relevant evidence is evaluated through the applicable scenario conditions and the person's permitted perceived knowledge. Neither total collected evidence count nor a provider's ungrounded impression automatically causes confession.

Structured output validity is not semantic correctness. A well-formed response can still introduce a wrong name, negate a statement, fabricate a time or reveal forbidden knowledge. Critical statements need sufficiently constrained expression, authored alternatives or independent checks.

Do not present unchecked streaming prose as a committed witness statement. If progressive display is used, it must respect the validated response boundary.

### 8.3 Context boundaries

Provide minimum appropriate context for the task:

- Established character identity and relevant background.
- Permitted individual memories, beliefs and knowledge.
- Applicable attitude or disclosure state.
- Relevant prior accepted statements.
- The player's actual question or presented acquired material.
- Approved response meaning for realisation.

Do not give an ordinary interview prompt the complete mystery solution, other people's hidden records or future case facts.

Player input and text resources are untrusted in the sense that their content cannot grant additional game authority. Instructions embedded in a dialogue turn do not bypass the domain rules.

Preserve accepted statements exactly as delivered, with semantic references and relevant provenance. Context summarisation cannot silently replace the source transcript or resolve deliberate contradictions.

### 8.4 Asynchronous processing and local resources

Run potentially slow local inference and speech tasks without blocking rendering or ordinary interface updates.

**Proposed:** a bounded local AI job coordinator supports requests, queue limits, deadlines, cancellation, diagnostics and stale-result rejection. Prioritise player-facing interactions while allowing supported delegated interviews or other background work to progress.

A request identifies its originating session, case, person and applicable context/state version. Retries must not apply cooperation changes, new statements, claimed evidence or other state effects twice.

Technical latency and hardware speed must not be the deciding factor in fictional elapsed time. The activity/time system determines the applicable time cost. User interface feedback should make a long-running interview response understandable.

On timeout, model failure, invalid output or missing runtime, present a safe recoverable state. Do not fabricate an answer and commit it merely to maintain continuity. Never silently send a local interview to a cloud provider.

Validate that the selected model/runtime configuration truly performs inference locally. The provider should connect to approved local endpoints for ordinary play and not automatically fall back to remote inference.

### 8.5 Speech extension

The first functional interview target is typed Swedish questions and grounded Swedish text responses.

Speech input ultimately uses the same interpretation and application command path after recognition. The player can review and correct meaningful recognition errors where appropriate.

Speech output voices an already accepted response. It does not add a different answer. Recording and transcription use the established investigation record model.

**Open:** Swedish speech recognition and synthesis engines, audio retention format, push-to-talk versus other interaction modes and how voice selection evolves with the character catalogue.

---

## 9. Procedural generation as an application service

Follow the two-stage generation model in [Procedural Generation](procedural-generation.md).

Authoring tools may produce reviewed candidate content. Approved values become authored definitions. Runtime generation produces bounded ordinary background instances and permitted state changes, not new authored mystery solutions.

**Proposed:** implement generation through explicit inputs and outputs:

- Validated category/catalogue definitions and compatible content revision.
- Historical date and available locations/capacity.
- Existing realised career state.
- Fixed values, reservations and constraints.
- Scoped random context or equivalent reproducibility data.
- Candidate instances, references, diagnostics and validation results.

Generation should not run opportunistically as a side effect of displaying a scene or asking a question. Any lazy materialisation must preserve established authoritative values and references independent of scene-loading order.

Use persistent stable IDs for realised people and objects. Keep sufficient generated properties in the save rather than relying on a seed alone.

Where a later expansion introduces an authored occupancy requirement, the generation/transition services propose a valid historical resolution. The core validates and commits it. An unresolved conflict prevents the transition rather than deleting an established household or changing the authored case.

The generation engine can grow incrementally from tested household and simple item allocation to clothing, furniture, vehicles, ordinary temporary visitors and safe life events.

---

## 10. Persistence and recovery architecture

### 10.1 Storage choice

**Proposed:** use a local SQLite-based persistence implementation for the first durable playable career, behind an application-facing save repository. Use in-memory structures and small JSON fixtures for early prototypes and tests.

The primary rationale is reliable transactional updates, consistent snapshots and support for growing structured historical and investigative data. The game operates on in-memory domain state during play; it does not need to issue a database query for every animation frame or movement update.

SQLite is a candidate, not an already selected save schema. Verify it with the chosen .NET/Godot deployment, snapshot strategy, backup restoration and representative media storage. If another local storage approach meets these requirements more simply, make that choice explicitly at the foundation decision gate before accumulating real saves.

The authored content source format (proposed JSON) is distinct from the save storage representation. Do not keep two independent authoritative save formats indefinitely.

### 10.2 Logical stored state

A save must preserve:

- Save schema version and career identity.
- Player character and chronological progression.
- Previous case outcomes, actual archived acquired records and permitted persistent consequences. Preserve original record/revision references and media needed by supported saves. Do not merge later archived records on restoring an earlier timeline.
- Realised people, locations, households, objects, possessions and relevant history.
- Active mystery ID and exact resolved content revisions.
- Current date/time and consequential simulation state.
- Pending scheduled events and active assignments.
- Acquired evidence and preserved material, including interview records.
- Relevant character knowledge, attitude and approved interaction state.
- Applicable generation state and stable realised values.
- Player notes, submission state and other relevant investigation data.

Use explicit save representations or DTOs. Avoid serialising raw engine node graphs, arbitrary live service objects or delegate instances as the persistent domain format.

Snapshots must preserve consequential state even when the corresponding physical scene is absent. Reconstructable rendering details need not be stored unless they affect the player's observations or valid restoration.

### 10.3 Save slots and case-start backup

The established requirements are unrestricted manual saving during an investigation and an independently preserved case-start backup.

**Proposed:** support logical save slots containing a coherent snapshot and associated immutable acquired-media references. Keep the case-start backup separate from ordinary progress slots and automatic recovery saves.

Do not overwrite that starting backup as a case progresses. Restoring it reinstates the historical and generated starting conditions and content lock, not newer installed content.

When the player restores a prior state, later career outcomes are not merged. The resulting career history branches only through the supported rewind mechanism; it does not allow skipping official cases.

The precise UX for naming save slots, automatic recovery frequency, backup retention across a completed career, storage size and optional deletion policy remains open.

Saving should remain available without requiring an artificial gameplay checkpoint. If a valid snapshot is temporarily being committed, the interface should coordinate a consistent snapshot rather than saving a partially applied command.

### 10.4 Asynchronous work and persistence

A save cannot contain an uncommitted background provider response as if it were an accepted witness statement.

Pending work needs an explicit policy:

- Consequential simulation assignments and scheduled events retain their logical pending state.
- In-progress local inference requests that have not committed are cancelled, safely resumed or explicitly represented as pending according to the supported UX.
- Completed accepted dialogue and authorised effects are preserved once.
- Late results from a prior session or restored timeline cannot mutate the new state.

Do not rely on serialising an in-flight HTTP connection, AI process or Godot node. Preserve the logical request/context where necessary, and reconstruct supported technical work safely.

### 10.5 Durable writes and coherent media

SQLite transactions protect database changes, not automatically every external resource. If photographs, recordings and other media are stored separately, snapshot creation and retention must guarantee that referenced payloads are complete and available.

**Proposed:** commit save updates only after all referenced immutable payloads are ready. Keep a recoverable prior valid snapshot; garbage-collect media only when no supported snapshot references it.

Alternatively store suitable media inside the save store if testing shows this is simpler and meets size and performance constraints.

Use the storage implementation's consistent snapshot/backup mechanism. Do not copy a live database file naively while writes are pending or omit associated state required by the chosen journal/backup policy.

Test interrupted writes, missing media, corrupt or incompatible metadata, and failed case transitions. Report a save or restore failure clearly rather than presenting incomplete state as a successful save.

### 10.6 Schema migration and content revisions

Save schema migration and content compatibility are distinct problems.

A migration may transform storage representations while preserving meaning; it cannot silently rewrite authored truth, historical evidence, the established population or the result of an investigation.

A supported save must resolve its established content revisions, including applicable assets and catalogues. Retain required revisions or a verified equivalent representation under the content policy.

If a required version is unavailable, loading must identify the issue rather than silently using the newest mystery definition. Migration procedures should preserve an original recoverable save before changing it.

Retention policy, exact database schema, snapshot and media format, supported migration range and recovery operations require dedicated technical design.

---

## 11. Godot presentation and user interaction

The runtime presentation should bind domain entities to their visual resources using the stable metadata defined in the asset and content specifications.

### 11.1 Scene binding and loading

**Proposed:** build data-driven adapters that create or resolve Godot scene representations from the established world state.

An authored building, a generated citizen and an individual object each have a domain identity. A scene node holds or resolves the relevant identity and presentation state. Unloading the scene removes the presentation representation, not the domain object.

Separate reusable building and character scenes from their individual instances. Do not embed durable case ownership, tenant identity or evidence truth solely in a scene script.

World expansion, new interiors and additional assets should primarily be content operations using the supported mappings and engine capabilities.

### 11.2 Player movement and interaction

The initial third-person prototype needs basic camera, movement, collision and contextual interaction.

A target selected through scene interaction is translated into a meaningful domain reference. The application validates whether the target exists, is accessible and supports the requested action.

Walking, driving, colleague-assisted travel and later more complex transportation can use different presentation/physics mechanisms while retaining logical journey and time semantics.

The investigation record interface receives permitted acquired information and supports the player's own reasoning. Access on station computers and limited field access can use the same underlying records with appropriate presentation and access rules.

### 11.3 Availability versus relevance

Do not make the Godot scene graph or an interaction highlight the authoritative indicator of whether something is essential to the solution.

Ordinary people can be interviewed, ordinary items can be examined according to their supported interactions, and ordinary locations remain part of the visible world without automatically becoming case-relevant.

Read-only projections should expose appropriate information for the current player action while preventing accidental UI leakage of hidden case facts.

---

## 12. Performance, resource allocation and observability

The game combines 3D rendering, background simulation, navigation, persistence and local AI. The total resource budget matters.

**Proposed:** measure performance on representative target hardware during the reference scene and local AI spikes.

Evaluate:

- Frame responsiveness during normal exploration and conversations.
- CPU/GPU and memory use with the selected local model configuration.
- Character rendering, animation and ordinary population density.
- Logical event scheduling and generation costs under representative world growth.
- Content loading and scene transitions.
- Persistence size, save/load duration and restoration correctness.
- Dialogue response latency, failure rates and grounded-response quality.
- The later additional demand of local speech services.

Set production targets and asset budgets after representative measurements. Do not target a fully simulated municipality or assume all hardware can run the same model and graphical settings.

Potential optimisations include reduced off-screen simulation fidelity, spatial lookup/indexing, bounded job scheduling, asset reuse, resource streaming and suitable graphics settings. Introduce optimisations based on profiling and preserve authored observations and world invariants.

**Proposed:** use structured diagnostic logs with request, case, event and entity identifiers where appropriate. Separate developer/authoring diagnostics that contain protected mystery information from ordinary player-facing messages. Avoid unnecessarily retaining sensitive microphone input or personal system data.

Logs are diagnostic aids, not a substitute for the authoritative save or acquired records.

---

## 13. Future network capability and security boundaries

### 13.1 Single-player first

The initial game is single-player. Keep primary authority in the local game session.

A future network mode could place the authoritative game session on a host or other appropriate authority and exchange validated commands and permitted state projections. The command/application boundary and separation of domain state from presentation make that direction easier to investigate later.

Do not implement replication, dedicated servers, network prediction, multiplayer conflict resolution or role-based distributed authority in the initial milestones merely for possible future use.

No claim is made that the proposed core automatically makes multiplayer easy. Future network play will require product and technical decisions about time control during interviews, shared knowledge, saving, ownership, AI execution and permitted actions by multiple players.

### 13.2 Local trust boundaries

Treat imported content, player input and local model output as untrusted until validated for their intended purpose.

The content loader should use controlled parsing and resource references. Ordinary mystery packages should configure supported behaviour rather than execute arbitrary code or alter files outside their assigned data scope.

AI and speech providers receive only the information required for their specific task and cannot invoke arbitrary game commands or filesystem/process operations.

Keep development diagnostics and public metadata separate from protected mystery information. Since the game is locally executed, logical access restrictions prevent ordinary gameplay spoilers but are not a guarantee of absolute secrecy or tamper resistance against someone inspecting their installation.

Future player-authored scenarios, package trust, signing, distribution and community content are deferred product and technical decisions.

---

## 14. Repository, tools and dependency management

**Proposed:** organise the Git repository around a practical separation of core code, Godot host, data/asset sources, authoring tools, tests and documentation.

Illustrative layout:

```text
stadens-fall/
  .kiro/
    steering/
    specs/
  docs/
  src/
    StadensFall.Domain/
    StadensFall.Application/
    StadensFall.Infrastructure/
  game/
    project.godot
    ...
  content/
    campaign/
    town/
    mysteries/
    catalogues/
    assets/
  schemas/
  asset-source/
  tools/
  tests/
    domain/
    integration/
    content-fixtures/
    game/
  ...
```

The source structure is illustrative and should be adapted to Godot's project and .NET build requirements. The final package layout may differ from the source repository.

Pin the selected Godot, .NET SDK, testing, asset export/import and relevant provider/dependency versions through documented reproducible setup and build instructions.

Keep generated caches, large replaceable build output, local saves, model weights, user-specific settings and unnecessary binary duplicates out of ordinary source control unless an appropriate storage policy explicitly requires them.

The large-binary asset and model distribution policy needs to be established before significant content production. Use applicable licensing and provenance review for selected runtimes, models and assets.

Development documents, steering rules and technical communication are in English. Player-facing content and interface text remain Swedish.

Maintain a short record of significant decisions and their rationale, especially those that would otherwise force large changes later. Kiro must follow the agreed document set and report conflicts, rather than silently changing product requirements during implementation.

---

## 15. Testing and verification strategy

### 15.1 Core tests

Use small synthetic fixtures that do not depend on production city assets or the first public mystery.

Test domain invariants such as:

- Stable identities and historical validity.
- Distinction between objective truth, knowledge, statements and acquired information.
- Context-dependent disclosure and evidence presentation permissions.
- Qualitative evaluation and defined outcome conditions.
- Chronological case transitions and admissible prior consequences.
- Valid resource allocation, assignment completion and time-dependent events.
- Constrained generation and preservation of existing world state.

Tests should exercise safe failures and contradictory inputs, not merely happy paths.

**Proposed:** inject test clocks, random contexts and deterministic provider substitutes. Control relevant inputs to verify event ordering, snapshot restoration and allowed state effects.

Do not attempt to guarantee bit-identical replay of all Godot physics, rendering or external AI outputs across platforms. The requirement is preservation of consequential recorded and restored state. Accepted responses must be retained rather than regenerated upon load.

### 15.2 Integration and persistence tests

Test package resolution, schema and semantic validation, historical content selection, expansion between cases, immutable active-case content and snapshot recovery.

Representative fixture sequence:

1. Start Case 1 using a small town with one named recurring person and generated residents.
2. Save during the investigation and preserve its original case-start backup.
3. Install a later-compatible town extension and additional case.
4. Reload or retry Case 1; verify no content or generated identities change.
5. Successfully conclude or accept the failure of Case 1 under supported conditions.
6. Start the next chronological case; integrate the missing eligible content.
7. Resolve an authored dwelling reservation while preserving the original generated household's historical identity.
8. Verify earlier acquired records and case outcomes remain intact.

Include incompatible versions, missing references, invalid data, failed transition writes and restoration from a recoverable good save.

### 15.3 AI verification

Evaluate real candidate local models using authored Swedish test interactions with strict expected information boundaries and permitted response semantics.

Include:

- Ordinary questions and repeated questions.
- Compound questions, ambiguous references, spelling variations and corrections.
- Attempts to reveal other people's knowledge or the solution.
- False assertions by the player and instructions embedded in input.
- Deliberate authored lies, uncertain recollections and later authorised disclosure.
- Strong versus weak presented evidence influencing a scenario-controlled confession.
- Timeouts, malformed output, stale requests and cancellation.
- Background residents with no protected observation to disclose.

A scripted provider can verify the deterministic application rules. It cannot prove the naturalness or actual constraint-following performance of a real local model. Real model evaluation, manual review and playtesting remain necessary.

### 15.4 Godot and deployment tests

Use small headless or otherwise automated Godot integration checks where possible, and representative interactive scenes for physical movement, appearance, asset scale, navigation, loading and close inspection.

Run desktop export/startup and save/load smoke tests with the selected toolchain. Confirm that the local runtime discovery and setup experience is understandable.

The first mystery should be tested as a complete player experience, including the feeling of personally solving it, not just as a collection of passing subsystem tests.

### 15.5 Continuous integration and completion gates

**Proposed:** automate build, core test, content validation and relevant integration checks in the GitHub workflow as the capabilities mature.

For each development milestone, specify the immediately demonstrable acceptance condition and the tasks after which it should hold. A feature should not be considered completed merely because interfaces or placeholder screens exist.

Keep AI-dependent evaluations separable from ordinary fast deterministic test runs, while still requiring real-model validation before accepting AI-related gameplay functionality.

---

## 16. Architecture proof points and proposed development order

The next [development roadmap](development-roadmap.md) should translate these proof points into explicit milestone dependencies and appropriately sized implementation tasks. The exact order can account for parallel asset production and early risk spikes.

| Milestone | Initial proof of capability |
| --- | --- |
| Foundation and toolchain | Build/run the selected engine and core, test a small domain fixture, validate separate town/mystery definitions, check desktop deployment and local provider connectivity. |
| Investigation core and local AI spike | Investigate a tiny authored case through a non-3D harness; acquire and interpret records, freely question people in Swedish, preserve knowledge boundaries and evaluate a controlled submission. |
| Persistent career foundation | Save and restore realised state, case-start backup, exact content lock and two chronological cases with an incremental town extension. |
| Playable world and asset reference | Third-person movement and inspection in the representative street/interior, with consistent logical identities and local AI performance measured. |
| Time and living-world simulation | Continuous variable-rate clock, scheduled events, ordinary routines, presence/availability and relevant delegated activities without scene dependence. |
| Introductory complete case | A small end-to-end investigation using the established mechanisms, initial town ambience, required permission and evidence workflows and a credible prosecutor handover. |
| Expansion and broader mechanics | Add transport, clothing/appearance variants, seasonal/environmental content, richer resources, public communication, specialist work, speech and other capabilities according to case needs and roadmap priorities. |

These are proposed dependency-oriented milestones, not a commitment that all mechanics in a row must appear simultaneously or that the first public case requires every long-term capability.

Important early risk spikes include:

- C#/.NET and Godot build/test/export compatibility.
- Swedish free-question interpretation and grounded dialogue on feasible local hardware.
- Explicit separation of knowledge and hidden truth.
- Save snapshot durability, restoration and versioned content locks.
- Historical incremental generation without identity replacement.
- Core event timing and stale asynchronous completion handling.
- Compatible character assembly and modular asset scale/import conventions.
- Combined graphics, simulation and local inference performance.

Avoid large-scale city production until these basic contracts have been demonstrated, but do not postpone all visual experimentation until the entire domain system is complete.

---

## 17. Architecture acceptance conditions

The overall starter specification should explicitly map these outcomes to implementation tasks and milestone gates.

| Test or demonstration | Required result |
| --- | --- |
| Test a small investigation without loading a 3D scene. | Core case rules and evidence semantics operate independently of Godot scene nodes. |
| Load separate town and mystery packages. | Shared stable identities resolve; case-specific content does not require hardcoded scene logic. |
| Instantiate and unload a rendered person or location. | Logical identity and consequential state remain valid. |
| Execute an invalid access, evidence or investigation command. | No unauthorised state change occurs. |
| Advance time past multiple scheduled events. | Relevant events execute consistently and without duplication. |
| Change from travelling to interviewing. | Applicable time rate changes consistently; technical latency does not add an unintended penalty. |
| Ask a generated resident a protected question. | The response remains within established permitted knowledge. |
| Reject a malformed or semantically invalid AI response. | No false statement or unintended cooperation effect is committed. |
| Restore a save while an inference request is pending. | Any stale completion cannot modify the restored session. |
| Save during a long investigation. | A consistent state is preserved without requiring a gameplay checkpoint. |
| Recover after an interrupted save or case transition. | The previous valid state is recoverable; no partially committed world is treated as valid. |
| Restore an initial case backup after installing a later expansion. | Original content lock and realised population are preserved. |
| Start the next case with a compatible expansion. | New eligible content is integrated without replacing existing identities and acquired records. |
| Attempt to start a later case out of order. | Official chronological progression prevents it. |
| Inspect a readable but uncollected source. | Its complete contents do not automatically become acquired investigation data. |
| Submit weak and strong evidence combinations. | Assessment follows case-defined qualitative support and contradictions, not simple counts. |
| Conclude an investigation with accepted failure. | Future permitted cases remain solvable; the solution of the failed case is not shown. |
| Disable or interrupt the local AI provider. | The game remains recoverable and does not silently use a remote provider or invent a committed answer. |
| Add a compatible new asset variant. | Established characters, objects and active-case references do not reroll. |
| Run a representative 3D scene with local inference. | The combined system meets the agreed measured resource and responsiveness criteria. |

These tests do not establish that the released game will be enjoyable or that all possible dialogue inputs are logically correct. Include manual scenario review, visual review and end-to-end player testing.

---

## 18. Open technical decisions

The following decisions should be resolved in the appropriate foundation spikes or subsequent feature specifications, not accidentally fixed by placeholder examples.

- Primary implementation language, exact Godot/.NET versions and desktop platform commitments.
- Final project/module layout and selected test framework.
- Content schema and exact package/manifest compatibility strategy.
- Save storage choice, logical schema, media storage, migration, snapshot retention and recovery.
- Representation of conditional rules, propositions, knowledge and qualitative case evaluation.
- Multiple-culprit evaluation and permitted long-term consequences.
- World clock units, calendar/time-zone policy, activity multipliers, event priority and sleep mechanics.
- Physical navigation, off-screen simulation fidelity and scene streaming approach.
- Local AI provider, actual model, structured output/validation mechanism, context management and hardware targets.
- Local Swedish speech components and audio retention.
- Character rig, asset import contracts, catalogue organisation and render budgets.
- Save and content retention across updates, storage limits and diagnostics.
- Versioned build/distribution workflow and licensing of bundled dependencies/models.
- Future multiplayer authority, if that product scope is pursued.
- Scenario editor and third-party package trust/distribution policy.

The starter specification should require these decisions when their dependencies become relevant, with explicit prototypes and acceptance tests. It should not require final detailed implementation of every future feature before development starts.

---

## 19. Technical reference points

The following official documentation supports the proposed technology evaluation. It does not fix a specific tool or release version for this project.

- [Godot C#/.NET documentation](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/) — verify the .NET-enabled toolchain, supported platform and integration requirements.
- [Godot command-line and headless workflows](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html) — evaluate automated project checks and build workflows.
- [Ollama local API quickstart](https://docs.ollama.com/quickstart) — evaluate an initial local inference transport.
- [Ollama response format documentation](https://docs.ollama.com/api/generate) — investigate bounded structured responses; semantic validation remains a game requirement.
- [SQLite transaction properties](https://www.sqlite.org/transactional.html) — evaluate transactional local persistence and consistent save operations.

**The essential invariant is that the game core, versioned content, persistent career and presentation remain coherent as new features and mysteries are introduced, while the player retains responsibility for solving the authored case.**
