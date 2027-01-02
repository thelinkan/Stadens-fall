# Design Document

## Overview

This is the master design for **Stadens fall** (`stadens-fall`). It explains how the requirements in `requirements.md` (R1 to R79, Appendices A to F) can be delivered across milestones M00 to M15, with M16 recorded as optional and not approved. It follows `starter-spec.md` §7.2 and uses `docs/technical-architecture.md` (TA) as the primary source for technology and module boundaries.

This document is a planning artefact. It does not authorise implementation, a Git commit, a push or a release (R1).

### Design stance

- **Proposals stay proposals.** Godot 4 with .NET and C#, JSON content, SQLite saves, an Ollama-candidate local runtime and the Blender/glTF workflow are proposals (TA §2.2). They are confirmed or replaced at the M00 gates and later decision tasks. Open decisions are referenced by their register ID (OD-xx, Appendix D of the requirements) and tensions by C-xx (Appendix E). They are not duplicated here and not resolved here.
- **Foundation contracts are concrete, later subsystems are not.** Sections 1 to 15 and 20 to 22 give concrete contracts for the capabilities that M00 to M06 build and that constrain everything later. Section 19 lists later capabilities (M10, M11, M13 to M15) with their alternatives, affected interfaces, owning milestone and decision task. Those are not designed in detail and no placeholder APIs are provided for them. Section 17 (public communication) is a contract-level constraint only, built at M14.
- **No story content.** This design does not define the story, start date or year of Case 1 (R70.1, R71.9, OD-16, C-11). Examples use abstract dates such as `D0`.
- **Specification only.** Interface sketches in C# illustrate contracts. They are not final signatures.

### Key design decisions

| # | Decision | Rationale | Source |
| --- | --- | --- | --- |
| D1 | Engine-independent `GameCore` library behind an `Application` command and query boundary. Godot is an adapter. | Testable without rendering (R16.8). Entities survive scene load and unload (R16.5, R64.2). | R16, TA §3 |
| D2 | One serialised session mutation path. Background work returns proposals tagged with a `SessionToken` and context version. | Stale results cannot mutate restored or changed state (R16.6, R16.7, R41.4, R48.5). | TA §4.3 |
| D3 | Information layers are separate types with separate owners: `WorldFacts`, `KnowledgeState`, `StatementLog`, `AcquiredRecords`, `PlayerNotes`, `CaseEvaluation`. | R9 | DM §§1, 6 |
| D4 | The dialogue model is advisory. `GameCore` selects the allowed meaning and effects, and a validator gates delivery. | R40, R36 | AI §§5 to 6 |
| D5 | Reads versus acquisition is an explicit `Acquire` command. The Journal projects only `AcquiredRecords` and `PlayerNotes`. | R24, R25, R27 | ID §3 |
| D6 | A `ContentLock` is created at case start and is the only way any consumer resolves content during a case, including archive entries. | R22, R28.8, R28.9, R52 | CF §§10 to 12 |
| D7 | Persist realised state, never seeds alone. Generation is invoked only by authoring tools, by the case transition (including new-career initialisation) and by scheduler-driven bounded visitor events under the active Content_Lock. Bounded visitor generation is a separate mechanism from integrating new-version content or characters, which happens only at the between-case transition and never in an active Case or its backups (C-16, resolved). Generation is never a side effect of rendering, area entry or an interview. | R52.6, R54, R56 | PG §§4 to 5, WM §6.4 |
| D8 | A single `World_Clock` with activity-dependent rates. Technical latency is never game time. | R57, R41.5 | WM §9.1 |
| D9 | The scheduler is time-ordered, deterministic and persisted. Events are processed over intervals independent of loaded scenes. | R58 | TA §6.2 |
| D10 | The case transition is one prepare, validate and commit operation producing career state, lock and case-start backup together. | R50.2, R48.3 | WM §3 |
| D11 | Semantic attributes are stored on the person, independent of visual assets. | R55.8, R55.9, R65.9, R65.11 | AP §8 |
| D12 | `Public_Communication` and Tips are scenario-defined events. Neither the dialogue model nor the generator creates a Tip. | R76.10 to R76.17 | ID §8 |
| D13 | Presence, routines and journeys are logical state owned by the simulation. Presentation only materialises them, at a fidelity chosen by proximity and investigative relevance. | R59, R62 | WM §8.2, TA §6.3 |
| D14 | Protected mystery truth, public metadata, archive content, acquired records and the solution explanation are separate logical stores with separate projection paths. Physical storage may be shared. | R7, R9, R28 | CF §8.1 |
| D15 | Semantic person data (birth information, body measures, colouring) is stored on the person. Age is derived from birth information and the world date for all persons. A chosen Player age at creation sets the birth information (C-15, resolved). | R55.8, R65.9 | PG §6.1, WM §6.2 |

## Architecture

### Layers and dependency direction

```mermaid
flowchart TD
    subgraph Presentation["Presentation_Layer (Godot)"]
        UI[UI, Journal, Submission screens]
        Scene[3D scenes, camera, input, audio]
        Bind[Asset and identity bindings]
    end
    subgraph App["Application_Layer"]
        Cmd[Command handlers]
        Qry[Read-only projections]
        Orch[Interview, Transition, Save orchestrators]
        Jobs[Bounded async job queue]
    end
    subgraph Core["Game_Core (no Godot, no SQL, no provider)"]
        World[World state and identity]
        Clock[World_Clock and Event_Scheduler]
        Know[Knowledge and Statements]
        Inv[Investigation, Archive view, Permissions]
        Eval[Case_Evaluator]
        Disc[Disclosure and Cooperation rules]
    end
    subgraph Infra["Infrastructure adapters"]
        Content[Content_Loader and Content_Validator]
        Store[Persistence_Service]
        AI[Dialogue_Provider adapters]
        Speech[Speech_Service adapters]
        Gen[Generator]
    end
    UI --> Qry
    UI --> Cmd
    Scene --> Cmd
    Bind --> Qry
    Cmd --> Core
    Qry --> Core
    Orch --> Core
    Orch --> Jobs
    Jobs --> AI
    Jobs --> Speech
    Orch --> Store
    Orch --> Content
    Orch --> Gen
    Content --> Core
    Gen --> Core
```

Dependency rules, enforced by project references and an architecture test (Testing Strategy):

1. `GameCore` references no Godot, SQLite, HTTP or provider assembly.
2. `Application` references `GameCore` and defines interfaces (`IDialogueProvider`, `ISaveRepository`, `IContentSource`, `ISpeechRecognizer`, `ISpeechSynthesizer`, `IClock`, `IRandomContext`). `Infrastructure` implements them.
3. `Presentation` references `Application` only for commands and projections. It never receives `GameCore` mutable types.
4. Authoring tools reference `GameCore`, `Content` and `Generator`. They do not reference `Presentation`.

### State ownership

| State or behaviour | Authoritative owner |
| --- | --- |
| Authored mystery truth, fixed historical facts, scenario rules | Validated content, read through the `ContentLock` by `GameCore` |
| Realised people, possessions, locations, historical changes | Career world state |
| Logical location, activity, time, environmental state | World simulation (`World_Clock`, `Event_Scheduler`, presence model) |
| Knowledge, beliefs, disclosure and interpersonal state | Knowledge and disclosure rules in `GameCore` |
| Acquired material, submissions, decisions, assignments, outcomes | Investigation and case state |
| Input, camera, appearance, animation, interaction feedback | Godot presentation, coordinated with domain state |
| Interpretation, dialogue or candidate action from a provider | Advisory proposal, not authoritative until accepted |
| Saved career, state references, immutable case-start state | `Persistence_Service` acting on validated snapshots |

No second mutable copy of a person lives in the character renderer, and no second investigation truth lives in a model prompt (TA §4.1). A physically displayed state is distinct from a consequential world event. Continuous input and animation do not pass through the command boundary. Consequential transitions do.

### Proposed project layout

Proposed, confirmed at M00-W01 and M00-W02 (TA §3.5, OD-03):

```text
src/
  StadensFall.Core/            domain model and rules, no engine dependency
  StadensFall.Application/     commands, projections, orchestrators, interfaces
  StadensFall.Content/         schemas, loader, validator, package model
  StadensFall.Generation/      generator, constraint model, authoring support
  StadensFall.Persistence/     snapshot, save repository, migration
  StadensFall.Dialogue/        provider adapters, interpretation, validation
  StadensFall.Speech/          adapters (introduced at M10)
  StadensFall.Godot/           Godot host project, scenes, bindings
tests/
  Core.Tests, Application.Tests, Content.Tests, Persistence.Tests,
  Dialogue.Tests (deterministic), Dialogue.Evaluation (real-model, separate)
tools/
  Authoring (validate, generate, package)
content/
  town/, mysteries/, catalogues/        separate versioned packages
```

The count of projects is a proposal. Split or merge only when dependency isolation justifies it (TA §3.5).

### Technology decisions, alternatives and early validation gates

| Area | Proposal | Alternatives to consider | Constraint | Decided at | Register |
| --- | --- | --- | --- | --- | --- |
| Engine and language | Godot is the selected engine direction (TA §2.1). Godot 4 series, the .NET-enabled editor and C# for application and domain code are proposals that M00-W02 verifies, with the exact stable Godot version pinned in the foundation milestone (R13.6). | Another Godot 4 version series or another .NET language toolchain if the spike shows a materially better option (needs Owner approval, R13.4). GDScript for small presentation scripts only. A change of engine is considered only if the spike shows that Godot itself cannot meet a binding requirement, and then only after the evidence and trade-offs are reported and the Owner decides (R13.7). | No second language across core systems; small isolated scripts allowed (R13.5) | M00-W02 | OD-03 |
| Content | UTF-8 JSON plus schema, directory in development, package when needed | A binary container only if a spike justifies it | Canonical form round-trips (R18.5); bounded parsing (R21.7) | M01-W02 | OD-05 |
| Save storage | SQLite behind `ISaveRepository` | Immutable snapshot files plus index | Transactional write, interrupted-write recovery (R48) | M00-W03, M03-W05 | OD-04 |
| Large binaries | Policy decided before M04-W02 (for example Git LFS) | Plain Git for small assets | Model weights and saves stay out of source control (R12.5) | before M04-W02 | OD-06 |
| Local model runtime | Ollama-candidate behind `IDialogueProvider` | llama.cpp server, embedded runtime | Local only, no cloud fallback (R36.2, R36.3) | M02-W01, final at M02-GATE | OD-07, OD-30 |
| Speech | Replaceable local adapters | Different engines per direction | Introduced at M10, after text dialogue (R45) | M10-W01 | OD-21b |
| Assets | Blender sources, glTF/GLB exchange, native Godot resources | Direct `.blend` import | Editable source separate from export (R63.4) | M04-W01, M04-W02 | OD-26 |
| Tests | One .NET test framework plus one property-testing library | Two frameworks | PBT libraries are used as-is, not written from scratch | M00-W04 | none |
| Performance targets | Measure first, set targets from measurements (staged per C-01) | Fixed targets chosen earlier | No fabricated or unperformed benchmark results (R67.5) | M00-W04, M02-GATE, M04-W06 | OD-08 |
| Licences and distribution | Licence register for runtimes, models and assets before bundling | Decide at release only | Verify before bundling (R68, R74) | M02-W07, M12-W04 | OD-30 |

Early validation gates (all in M00, R13 to R15):

- **M00-W02 spike:** build `Core` without Godot, run an automated test, run a minimal Godot scene, produce a desktop export, record pinned versions.
- **M00-W03 checks:** call a local inference endpoint through the adapter interface, run a transactional write, snapshot and restore experiment.
- **M00-W04:** one fast deterministic command (build, core tests, content validation), real-model evaluation kept separate, provisional performance criteria (C-01, OD-08).

If a spike shows a better alternative to the proposed Godot version series or the .NET and C# toolchain, it is presented with trade-offs and needs Owner approval (R13.4, R14.4). The engine direction itself changes only on Owner decision after evidence that Godot cannot meet a binding requirement (R13.7).

## Components and Interfaces

### 1. Identity and reference contracts (R10, R18)

Every persistent entity has a stable `EntityId`. Identity is independent of name, role, address, asset, file path and scene node path (R10.6).

```csharp
public readonly record struct EntityId(EntityKind Kind, string Value); // opaque, unique per kind

public enum EntityKind { Person, Location, Building, Premise, Object, Vehicle, Garment,
                         Record, Household, Business, Mystery, Package, Asset }

// Template, instance, representation and record stay separate types (R10.2).
public sealed record PersonProfile(EntityId Id, PersonProvenance Provenance, SemanticAttributes Attributes, /* ... */);
public sealed record CaseInvolvement(EntityId CaseId, EntityId PersonId, InvolvementRole Role); // per Case only (R10.4)
```

Rules:

- **Identifier schemes (proposal, OD-05).** Authored entities use stable namespaced identifiers. Career-specific instances (generated people, households, garments, vehicles, records) use a separate collision-safe scheme. Neither is derived afresh from display names, file paths or node paths. A model or asset identifier never identifies an individual vehicle or coat. A generated identity is never reassigned to an authored character to satisfy a reservation (CF §5.1).
- A representation migration keeps existing save and evidence references valid or declares the save incompatible. It never loses them silently (CF §5.3).
- `PersonProvenance`, historical presence, narrative recurrence and `CaseInvolvement` are independent properties of one `PersonProfile` (R10.3). Case involvement is never a field of identity.
- `Content_Validator` rejects an identifier reused for a different entity (R10.5) and any required reference that is missing, ambiguous or of the wrong type (R18.1, R18.2). Optional absent references are a separate diagnostic class (R18.3).
- References carry the intended `EntityKind`. `Reference<T>` resolution takes a `ContentLock` or a `WorldView` and never reads global state.
- Presentation bindings map `EntityId` to scene and asset identifiers (section 13). The reverse mapping is not authoritative.
- `Presentation_Layer` projections never include provenance, protected status or true case involvement (R10.7).

### 2. Information layers (R9)

```mermaid
flowchart LR
    WF[WorldFacts objective] --- note1[never altered by statements]
    KS[KnowledgeState per person: knows, believes, unsure, unaware]
    SL[StatementLog: statement as made, provenance, retraction links]
    AR[AcquiredRecords: preserved material, immutable content]
    PN[PlayerNotes and associations]
    CE[CaseEvaluation]
    WF -->|permitted derivation by content rules only| KS
    KS -->|disclosure rules| SL
    SL -->|player acquires via Acquire| AR
    AR -->|presented in interview| KS
    PN -.references.-> AR
    AR --> CE
```

Design points:

- `Truth` values use a tri-valued `Known<T>` type: `Known(value)`, `Approximate(range or qualifier)`, `Unknown` and `Absent`. Unknown, approximate and absent are distinct from false (R9.3, R23.2).
- A `Statement` stores speaker, content, time claimed, time made, stated certainty and an optional `Supersedes` link. A correction creates a new statement and keeps both (R9.4).
- One source, statement or analysis may support several `Proposition` ids and contradict others. There is no one-to-one clue-to-conclusion mapping (R9.5). Interpretations are never stored on the Player's behalf (R9.6).
- `KnowledgeState` is derived from authored assignment and permitted events only. A fact existing in case data does not give anyone knowledge (R9.7).
- **Relations between information and propositions.** An information item (statement, observation, record, analysis result) relates to a `Proposition` by an explicit `InformationRelation { Supports, Contradicts, Qualifies }`. A source may carry several items and relate to several propositions in either direction. The absence of a stored fact is never evidence that the proposition is false (DM §6.3). Relations are authored. They are not inferred by a model.
- **Events.** An objective `WorldEvent` and a claimed event are separate. The statement that claims an event is itself a communication event. Events carry provenance (authored, scheduled, generated within safe constraints, player-caused), so authored case facts are never overwritten by a generated event (DM §5).
- **Observation and belief.** An `Observation` (what a person or recording source perceived, possibly ambiguous or wrong) and a `Belief` entry (with source, time obtained, certainty) are distinct from the `Statement` that a person later makes. A statement may match the belief, contradict it, or be incomplete (DM §§6.1, 6.2).
- **Time-of-knowledge.** A knowledge entry records when and from whom the information was obtained, where known, so that a person who only read a newspaper report is distinguishable from a direct witness (AI §9.1).
- **Five dialogue layers (R9.8).** Dialogue uses five separately typed layers, each with its own owner and no implicit conversion between them:

| Layer | Type | Owner and content |
| --- | --- | --- |
| Objective truth | `WorldFacts` | Authored and realised facts. Altered only by world events, never by statements. |
| Knowledge | `KnowledgeState` | What the person knows (a correct, source-backed item). |
| Belief | `BeliefState` | What the person believes, including mistaken or uncertain items, with source, time obtained and certainty. A belief may contradict objective truth. |
| Permitted narrative information | `PermittedNarrativeInformation` (PNI) | Authored disclosure and assertion permissions per person, topic and condition: what may be disclosed, withheld or asserted, including authored lies, cover stories and omissions, each tagged with its assertion mode (`Observation`, `Belief`, `Report`, `IntentionallyContraryToBelief`, `Omission`). |
| Spoken answer | `SpokenAnswer` | The wording delivered to the Player and recorded as a `Statement`. |

  Each case-relevant item carries source, time, limitations and disclosure conditions (R9.8).
- **Authored lies (R9.9, R9.10, R9.11).** A lie is a PNI entry with mode `IntentionallyContraryToBelief`, authored by the Mystery or explicitly allowed by it. When delivered it is recorded as a `Statement` like any other. It never alters `WorldFacts` and stays inside the PNI. The validator checks authored lies for consistency with the character's authored knowledge, beliefs and earlier statements and rejects an entry that asserts what the character could not know when no authored constraint permits it. A lie stays consistent with established knowledge, beliefs and prior statements until an authored change event occurs. The `StatementLog` keeps an internal `AssertionMode` for validation and evaluation. `JournalView` and every Player projection omit it, so the Journal never marks a statement as a lie or as true and a statement remains a statement until the Player draws a conclusion (R9.11).

### 2a. Dated values and as-of retrieval (R11.7 to R11.12, R19.7, R55.11)

Every changeable physical attribute or state of a person, object, building, premises, vehicle, ownership, tenancy and occupancy is stored as an append-only history of dated values. Nothing is overwritten. A value whose validity starts after the current world date may be stored (R11.7).

```csharp
public sealed record Dated<T>(T Value, TimeInterval Validity, Provenance Source);   // Validity.ToExclusive may be open-ended

public sealed class History<T>                                                    // append-only, per (EntityId, attribute)
{
    public void Append(Dated<T> change);                    // closes the previous open interval at change.Validity.From; never edits earlier values
    public Known<T> AsOf(TimeKnown when);                   // value valid at the date, or Approximate, Unknown, Absent
    public IReadOnlyList<Dated<T>> Entries { get; }
}
```

- `AsOf(date)` returns the value whose validity interval contains the date. It never falls back to the current or the nearest value. A date with no covering interval returns `Unknown`. A date with an approximate bound or a gap returns `Approximate` or `Unknown` (R11.10, R9.3).
- **Current state is `AsOf(now)`, not the latest entry.** A current-state query returns the value whose validity interval contains the current world date. A future-dated entry (for example a planned renovation) is stored but is not returned until its interval begins, and it is never the answer merely because it was stored last (R11.11). `Entries[^1]` is not a current-state accessor.
- **`AsOf` supplies objective world state and record content only (R11.8).** Archive documents, authored observations and physical traces use `AsOf` for the dated objective value. `AsOf` is never a shortcut around the knowledge model. A witness's or resident's spoken statement about a past value is built from that person's `KnowledgeState`, `BeliefState` and `PermittedNarrativeInformation` (sections 2 and 9), and the objective `AsOf` value is the answer only where the person knows it correctly and may disclose it. A recollection, mistaken observation or authored lie is never replaced by the objective value valid at that date (R11.12, R38.9). The dialogue context builder has no access to `History<T>.AsOf` for protected objective values. It receives only the person's own knowledge and belief entries.
- An `AcquiredRecord` and an `Observation` store the value they captured. A later change to the attribute adds a new entry in the history and leaves the record unchanged (R11.9, R25.3).
- Dated changes to a building, premises, ownership or tenancy (renovation, change of use, relocation) append a new entry and preserve the preceding state, so a Case, record or statement about an earlier date resolves to the state valid then (R19.7).
- Semantic attributes other than age, garments, hairstyle, vehicle registration and residence are histories too (R55.11). Birth information is a single `Known<Date>` value and age is derived from it, so age needs no history.
- Save DTOs persist the histories, so a restore reproduces the same `AsOf` answers (section 12).
- Dated-value authorship: a content definition that overwrites an earlier value instead of appending a dated change is rejected (R19.5, Property 34).

### 3. Time, calendar and the World_Clock (R11, R57, R60)

Time kinds are separate types (R11.1): `EventTime` (actual), `ClaimedTime` (as asserted), `ValidityInterval`, `ObservedAt`, `AcquiredAt`, `HistoricalAvailability` and `ContentRevision`.

```csharp
public readonly record struct WorldInstant(long Milliseconds);   // absolute, Unix epoch milliseconds, civil mapping policy separate (Owner decision OD-15, 2026-12-22: unit-explicit name, was Ticks)
public sealed record TimeInterval(WorldInstant From, WorldInstant ToExclusive);
public readonly record struct TimeKnown(WorldInstant Earliest, WorldInstant Latest);   // exact when equal

public enum ClockActivity { Travel, Search, CloseInspection, Reading, Interview, Waiting, Sleeping }

public interface IWorldClock
{
    WorldInstant Now { get; }
    ClockActivity Activity { get; }
    void SetActivity(ClockActivity activity);               // changes rate, not stored events
    AdvanceResult Advance(RealDelta frame);                  // continuous progression under the current rate
    AdvanceResult AdvanceBy(GameDuration duration);          // explicit action duration (R57.5), sleep, wait
}
public sealed record AdvanceResult(WorldInstant From, WorldInstant To, bool StoppedAtDeadline, WorldInstant? AbortedAtInstant); // To never exceeds AbortedAtInstant (R58.16)
```

Rules:

1. `IWorldClock` is the only source of game time (R57.1). It takes an injected real-time source in tests.
2. The rate table is data (`ActivityRates`, game time per unit of real time). Close inspection, reading and interview use a lower rate than travel and search, so the Player has time to read, examine and compose questions (R57.3). The configuration validator rejects a table where a careful activity is not strictly lower. The values are open decisions (OD-14, decided at M05-W01 and M05-W05).
3. `Advance` and `AdvanceBy` never move beyond the Case deadline. They stop at the deadline and report `StoppedAtDeadline` so closure cannot be bypassed (R33.2).
4. Technical waiting (inference, speech processing, loading, saving, hardware speed) is distinct from simulated time. The clock does not charge game time for technical waiting as such, and has no dependency on provider latency (R57.6, R41.5).
5. Background processing that the Player is not awaiting never pauses the world. While such jobs are pending, the clock continues under the current activity rate and the scheduler keeps processing crossed events. No `Application` component calls a pause on account of pending jobs (R57.7, R41.5).
6. Exact precision, civil date handling and time-zone policy are fixed by one engine-wide decision at M01-W02 (OD-15). Everything else in this design uses `WorldInstant` and does not assume a representation.
7. Historical validity is evaluated against the world date, never the release date of content (R11.4).
8. The initial clock value of a Mystery is its authored start (R57.12).

**Interaction of clock and job queue (C-18, OD-14a).** The clock and the job queue (section 10) are independent components that meet only through an `AwaitState` value that the interview orchestrator publishes to the clock host.

```mermaid
flowchart LR
    Q[IJobQueue: background and awaited jobs] -->|JobKind and Awaited flag| O[Interview or Application orchestrator]
    O -->|AwaitState: None or AwaitingPlayerFacingResponse| H[Clock host]
    H -->|SetActivity and Advance| C[IWorldClock]
    C -->|crossed interval| S[Event_Scheduler]
    Q -. no direct dependency .-> C
```

- **Background jobs** (delegated colleague interview realisation, prefetch, save-time work, speech preparation that the Player is not awaiting) have `Awaited = false`. They have no entry point to the clock. The clock advances at the current activity rate and the scheduler processes crossed events while they run. Their completion is applied afterwards through the stamped single mutation path and uses no game time of its own.
- **Technical wait.** A job that the Player awaits is shown as a pending state in the UI. Its latency is real time and is never converted into game time as such (R57.6).
- **Awaited player-facing response (OD-14a, open).** Only this one case is open. The design does not choose. The clock host takes an `IAwaitedResponseTimePolicy` that the prototype swaps, and the contract is:

```csharp
public interface IAwaitedResponseTimePolicy
{
    // Called while AwaitState == AwaitingPlayerFacingResponse. Returns how the clock behaves this frame.
    ClockDirective OnFrame(RealDelta frame, ClockContext ctx);   // ctx includes activity, deadline proximity, pending consequences
    // ClockDirective can express: Continue(rate), Hold, Budget(maxGameTime), AssignDuration(gameTime on delivery).
    // A policy must not read provider latency or hardware timing as an input to the game time it grants.
}
```

  Alternatives to evaluate by prototype at M05-W01, each tested against the constraints below:

  | Alternative | Behaviour while awaiting | Concern to test |
  | --- | --- | --- |
  | A | The interview-rate continues unchanged, as in any interview moment. | Outcome could depend on latency, so a guard is needed so that latency alone cannot cross a deadline or consume a time-limited opportunity. |
  | B | The clock is held at the instant the question was submitted and resumes with the delivery of the answer. | Must not stop the scheduler for events that background work depends on, and must not allow time-out exploitation. |
  | C | The clock runs at the interview rate up to a bounded game-time budget per response and is then held until delivery. | The budget value is a balancing decision and must be independent of hardware speed. |
  | D | Another rule that the prototype proposes. | Must meet every constraint. |
  | E | A simulated conversational duration is assigned to the exchange independently of the actual inference latency (for example derived from the length or kind of the question and answer, or from an authored duration). The clock applies that duration when the answer is delivered. | The duration rule must not read wall-clock or provider timing, must be identical on fast and slow hardware, and must not charge the Player for typing or reading speed. |

  The seam is fixed and the choice is not. `IAwaitedResponseTimePolicy` returns a `ClockDirective` that can express continue, hold, bounded budget and an assigned simulated duration, so A to E are all implementable behind it. The M05-W01 prototype compares every viable alternative against the constraints below, and the Owner decides with that evidence (R57.9). This design chooses none.

  Constraints that every alternative must meet (R57.10, C-18): time stays continuous and activity-dependent, no deadline crossing, lost opportunity or scheduled consequence results solely from inference latency or hardware speed, reading and typing speed are not penalised, and no alternative disadvantages a Player solely because that Player's hardware responds more slowly. Until the Owner resolves OD-14a at M05-W01, the design, the tests and the properties assume neither that the clock freezes nor that it runs at wall-clock speed during an awaited response, and assume none of A to E (R57.11). Property 15 and Property 40 are therefore stated for background and non-awaited waiting. The awaited case is covered by a policy-parameterised conformance test template that runs once a policy exists and checks hardware-speed independence by replaying one Player trace under several latency schedules.

### 4. Event_Scheduler (R34, R58, R33, R62)

```csharp
public interface IEventScheduler
{
    void Schedule(ScheduledEvent e);                                 // persisted
    IReadOnlyList<EventOutcome> Process(TimeInterval crossed, ISessionMutator m);
    SchedulerSnapshot Snapshot();                                    // pending events and assignments
}
public sealed record ScheduledEvent(EventId Id, WorldInstant At, int Priority, IReadOnlyList<EventId> After, long CreationSeq, TypedEffect Effect);   // CreationSeq is assigned and persisted by the scheduler
```

Design points:

- **Ordering rule at one instant (R58.2, R58.5, R58.11).** Events are first grouped by instant `At`. Among the events eligible at an instant the order is built in three layers, and it is not a single lexicographic sort key, because a declared dependency must beat priority:
  1. **Deadline closure first**, where R58.11 applies. A closure at the instant runs before every pending completion due at or after that instant.
  2. **Dependency-respecting deterministic order.** The remaining events are ordered by a topological order of the declared `After` relation (Kahn's algorithm). Whenever several events are ready (all declared predecessors executed), the next one is chosen by `(Priority, CreationSeq, EventId)`. `Priority` is explicit and authored and orders only events that no declared dependency orders relative to each other. A lower-priority predecessor therefore always runs before its higher-priority dependent.
  3. **Persisted tie-break.** `CreationSeq` is a persisted monotonic counter assigned when the event is scheduled, and `EventId` is the persistent identity. Together they give a total order that is stable across save and load.

  Hash iteration, node update order, collection enumeration order and load order are never inputs (R58.5). Because the order is a function of the pending set, the declared relation and the persisted tie-break values, any permutation of insertion, discovery or load order yields the same result (Property 39).
- **Incompatible ordering constraints are rejected at validation (R58.12).** `Content_Validator` rejects a dependency cycle, and a dependency that would order a completion before the deadline closure against layer 1, with a diagnostic naming the conflicting events.
- **Conflicting effects (R58.6).** Simultaneous events whose effects touch the same state are applied in the order above, and the later effect sees the state left by the earlier one. Two events with conflicting effects on the same state and without a declared ordering or a declared independence are a content error. `Content_Validator` rejects them (Property 34).
- **Triggered events and chain protection (R58.10, R58.13 to R58.18).** An event executed at instant `t` may schedule a further event due at `t`. `Process` adds it to the eligible set for `t` with the trigger in its `After` set, so it runs after its trigger within the same order, and drains the set for `t` until empty. Protection has two parts:
  - *Validation (R58.13).* Where the typed triggers and effects let a same-instant triggering cycle be determined from the declarations, `Content_Validator` rejects the content with a diagnostic naming the events of the cycle. Cycles that depend on runtime state cannot be found statically and fall to the runtime bound.
  - *Runtime bound (R58.14, R58.17, R58.18).* The scheduler counts events processed and trigger-chain depth per instant. The limits are counted in events, never in elapsed real time, so the same state yields the same result under any step size and on any hardware. They are read from engine and technical configuration (a `SchedulerLimits` setting), not from Mystery content, and are a technical safety limit and not a gameplay restriction. The numeric values are set at M05-W02 from testing and measurement with Owner approval (OD-37). `Content_Validator` rejects content whose intended gameplay depends on the bound, for example a chain that is only finite because the bound cuts it off. Changing the configured bound leaves the outcomes of every valid content definition unchanged when its same-instant processing stays within both the old and the new bound.
  - *Atomic abort (R58.15, R58.16).* Processing of one instant is a unit of work on a working copy of the affected state, committed together with the executed markers only when the instant drains. If a limit is exceeded, the unit of work is discarded. The state returns to the last consistent state before that instant began, every event that was pending then stays pending, and a diagnostic is emitted with the instant, the bound and the identifiers of the events in the chain. No consequential event is skipped and no instant is left partially applied. `AdvanceResult` reports `AbortedAtInstant`, the clock does not advance beyond that instant, and the Application layer shows a recoverable Swedish error that discloses no protected truth and leaves the Player able to load a save. Aborting never silently drops or reorders an event, and a later retry of the same state aborts the same way (determinism).
- **Exactly once (R58.7).** Each event has an `ExecutedAt` marker persisted in the scheduler snapshot together with the state changes it caused, in one commit. A rescheduled, retried or re-evaluated event re-uses its idempotency key and applies no already-applied effect.
- **Step and save invariance (R58.8, R58.9).** `Process` is a function of the pending set and the crossed interval `(from, to]`. The same total interval processed as one step or as many smaller steps yields the same executed events in the same order and the same resulting state, each exactly once. Saving and restoring between any two steps gives the same subsequent state and order as continuing without a save, because the snapshot holds the pending set, the executed markers, `CreationSeq` and the clock instant. Events in unloaded scenes and during accelerated activities are executed the same way (R58.1, R58.3).
- Event kinds are `TypedEffect` values with defined semantics: weather transition, colleague completion, evidence deterioration or availability, tip arrival, interview availability, deadline closure (R58.4).
- Deadline closure is an event owned by the scheduler, derived from the Mystery's authored `LatestCompletionDeadline` and any earlier authored closure conditions. A Case that already succeeded is not converted to failure at the deadline (R33.4). Police-chief closure is distinct from prosecutor rejection (R33.7). Closure is resolved when time reaches or would cross the deadline. The closure event is ordered first at its instant (layer 1 above, R58.11), so a pending assignment or analysis completing at or after closure cannot turn the closed failure into success and delivers no new acquired record to the closed Case (TA §6.1, RM M05-W05, R29.6). Closure is final in its own branch only. Restoring an earlier save is a separate branch (C-10).
- Evidence deterioration changes the state of the source only. An already acquired record is never changed (R25.3, R34.5, R61.4).
- Colleague and resident behaviour use inexpensive predictable mechanisms. There are no LLM agents per resident (R59.5, R62.2).

### 5. Command and query boundary (R16)

```csharp
public interface ICommand { CommandId Id { get; } SessionToken Session { get; } }
public interface ICommandHandler<TCommand> where TCommand : ICommand
{
    CommandResult Handle(TCommand command, ISessionMutator session);   // validates against current state
}
public sealed record CommandResult(CommandStatus Status, IReadOnlyList<DomainEvent> Events, PlayerMessage? Message);
// Status: Accepted, Rejected(reason code, non-spoiling). A Rejected result leaves state unchanged (R16.3).
```

- All authoritative mutations pass through `ISessionMutator`, one serialised path per session (R16.6). Godot calls it from the main thread only.
- Illustrative initial commands (not an exhaustive API): `InspectSource`, `Acquire` (photograph, copy, secure), `RequestAccess`, `AskQuestion`, `PresentRecord`, `Assign`, `Submit`, `Sleep`, `Wait`, `SaveGame`, `LoadGame`, `RestoreCaseStart`. Later commands are added when their milestone starts.
- Queries return read-only projection records (`JournalView`, `InterviewView`, `LocationView`, `ArchiveSearchResult`). A projection builder takes a `ViewerContext` (Player, Colleague(id), Interviewee(id)) and a `ContentLock`. Projection builders are the only place that decides what a caller may see. Protected truth has no projection (R7, R10.7, RK-08).
- Rejection reasons are Swedish player messages without spoilers (R8.4). Developer diagnostics go to a separate structured log (R79.5).

### 6. Investigation: sources, acquisition, journal, notes (R24 to R27)

State model:

```csharp
public sealed record Source(EntityId Id, SourceKind Kind, EntityId LocatedAt, SourceState State);   // exists in the world
public sealed record AcquiredRecord(RecordId Id, RecordKind Kind, EntityId? OriginalSource, WorldInstant AcquiredAt,
    EntityId AcquiredBy, string DiscoveryContext, RecordPayload Payload);          // immutable
public sealed record PlayerNote(NoteId Id, string Text, IReadOnlyList<RecordId> Links);
```

- **Custody and physical sources.** A `Source` that is secured keeps its physical state and location (`Custody`: in situ, secured at station, at examination location). The Journal holds the `AcquiredRecord` only. A secured object that remains available is inspected again at an appropriate accessible evidence or examination location, not through the Journal (RM M06-W02, ID §3.3). An `AcquiredRecord` holds integrity, quality and limitation data, which are related to but not the same as the condition of the original source (ID §4.4).
- **Discovery context.** Documenting or securing a source stores location, time, responsible person and the relation to the original. The Player is never required to perform irrelevant administrative steps for correct collection (ID §3.4).
- **No unintended guidance in the Journal.** The Journal has no crucial-item flag, no list of only relevant witnesses, no generated suspect list, no completion percentage and no listing of the exact evidence a scenario needs (ID §9.3). A previously visited location cannot be selected in the Journal to recover unpreserved material (ID §3.3).
- **Documents and photographs.** The authoritative document definition (text, dates, names, case-critical marks) is separate from its presentation. A revised presentation never changes it (R66.5). An acquired photograph keeps the historical content it captured, or a verified equivalent. It is never re-rendered from later asset states (AP §12.3).
- `InspectSource` is a read. It adds nothing to the Journal and returns the displayed text to the UI only (R24.1, R24.2). The Player may return and read again while the source is present and unchanged (R24.4).
- `Acquire` creates an `AcquiredRecord` with source, context, time, responsible person and relationship to the original (R25.1). `Payload` stores what the photograph or copy captured, as authored text or media references into the lock. It never reconstructs from later object state (R25.4).
- An item secured, its photograph and a specialist report are three separate related records (R25.5).
- `Journal` is a projection over `AcquiredRecords` and `PlayerNotes`. Notes reference records. Editing or deleting a note never changes a record (R27.2, R27.3). A Player-written note about an unpreserved document is a note and not an acquired record (R24.5, OD-32).
- No Journal, project or UI element carries a relevance flag, ranking or score (R7.1, R27.5). Actions offered on a source depend on its type, state and rules, not on an internal relevance label (R26.5).
- Physical examination and specialist analysis return authored results with cost, provenance and limitations. Incomplete or uncertain results stay so (R26.2, R26.3). Examination of irrelevant objects returns ordinary authored or template results (R26.4).
- Assignments are `Assignment` records with a state machine (pending, in progress, completed, unable to proceed) driven by the scheduler (R29.1). A completed assignment delivers an `AcquiredRecord` that states who did what (R29.2). Colleagues never receive protected truth or success conditions (R29.4). Colleague interviews go through the same dialogue pipeline and knowledge rules as the Player (R29.5, R44.2).
- **Assignment persistence and resume (R29.7 to R29.11, R47.7).**

```csharp
public sealed record Assignment(AssignmentId Id, AssignmentState State, IReadOnlyList<EntityId> Participants,
    ResourceClaim Resources, WorldInstant StartedAt, GameDuration Remaining,   // Remaining relative to the saved world time
    EventId? CompletionEvent, RecordId? DeliveredRecord);
```

  A snapshot stores each assignment with state, participants, required resources, start time and remaining duration, plus the id of its completion event and, once delivered, the delivered record id. Restore first runs a **consistency check** and then a **resume**. The two outcomes are different and are never merged (R29.11, R48.6):
  - *Inconsistent save (R48.6).* If any stored assignment has a missing or invalid reference (a nonexistent colleague identity, a missing referenced record, an incompatible revision, or a completion event id absent from the scheduler snapshot), the whole load is unsuccessful. The previous good state stays recoverable, a clear diagnostic is reported, and the partly restored state is discarded and never presented as a loaded game. No `UnableToProceed` transition is applied to an inconsistent assignment.
  - *Consistent save (R29.11).* If every reference is valid, the load succeeds and the steps below apply.

  Resume order: (1) restore the assignments and the scheduler snapshot; (2) for each `InProgress` assignment, re-register its completion at `restoredNow + Remaining` through the same `EventId` and idempotency key, so no completion is lost or doubled; (3) for an assignment already `Completed`, restore its `DeliveredRecord` and neither recreate nor redeliver it; (4) for an assignment whose completion time is at or before the restored world time without a delivery marker, deliver once through the ordinary scheduler ordering (`Process`), unless deadline closure precedes it, in which case R29.6 applies and no record is delivered; (5) for a valid and consistent assignment whose colleague or resource is merely unavailable in the restored state, record a state transition to `UnableToProceed` with a non-spoiling reason, keep the load successful and keep the assignment and its history, never discarding it silently (R29.11). An assignment started after the restored state is absent from it, which holds for a Case_Start_Backup too.
- Advice is qualitative text built from acquired records only (R7.2).

### 7. Police_Archive (R28, R52.5)

`Police_Archive` is a read-only retrieval boundary with two sources:

- **AuthoredHistoricalFile**: part of a package, with an `ArchiveAvailability` rule.
- **PlayedCaseRecord**: preserved records and recorded outcomes of earlier played Cases in the current career timeline.

```csharp
public sealed record ArchiveAvailability(
    WorldDateRule VisibleFrom,                 // case and date visibility
    IReadOnlyList<EntityId> EarlierCasesPermitted,   // explicit permission for an earlier Case (R28.7)
    SpoilerValidationRef Validation);

public interface IPoliceArchive
{
    ArchiveSearchResult Search(ArchiveQuery q, ContentLock lock, CareerTimeline timeline, WorldInstant now, PermissionView permissions);  // filters BEFORE retrieval, evaluated at call time
    ArchiveDocument? Open(ArchiveEntryId id, ContentLock lock, CareerTimeline timeline, WorldInstant now, PermissionView permissions);
}
```

Availability rules (revised R28.6 to R28.10):

| Rule | Mechanism |
| --- | --- |
| R28.1 filter before retrieval | The index query is built from the permitted set. Entries outside it are never returned or counted. The UI does not hide results. |
| R28.6 no availability by date alone | A newly authored file's fictional date earlier than the Case does not make it searchable. Installation of its package does not either. Availability needs an explicit rule. |
| R28.7 earlier-Case availability | A file is available in an earlier Case only if its `ArchiveAvailability` names that permission and spoiler validation passed against that Case's protected facts. When a new career starts with the package already installed, the file is in the lock's resolved archive set for that Case. |
| R28.8 and R28.9 active-case stability | The resolved archive set is part of the `ContentLock`. Installing content during a Case, loading a manual save or restoring a Case_Start_Backup uses the original lock's set. |
| R28.10 later Cases | When a later Case starts, the transition recomputes the set from each entry's availability rules, documents and metadata. |
| R28.5 timeline | `PlayedCaseRecord` entries belong to a `CareerTimeline` revision. Restoring an earlier state shows only that state's records. |
| R28.3 acquisition | `Open` returns a view. Only `Acquire` or an explicit reference command creates an `AcquiredRecord` that keeps the original archive identity and context. |
| R28.4 no protected content | `PlayedCaseRecord` contains only preserved, acquired material and recorded outcomes. Protected truth and unacquired items are not stored in an archive record, so they cannot be retrieved. |
| R28.11 later-Case solvability | `Content_Validator` checks that information required by a later Mystery is available by a guaranteed source or a supported alternative across permitted earlier outcomes. |
| R28.12 dialogue | The archive is not part of dialogue context. Only an `AcquiredRecord` that the Player presents enters it. |
| R28.13 to R28.15 access at time of access | `Search` and `Open` take the current `WorldInstant` and a `PermissionView` of the Player's present permissions (from the permission model, section 8), both evaluated at the moment of the call and within the `ContentLock`. Case and date visibility and access authorisation are part of the permitted-set computation. Without authorisation the result contains neither the record nor metadata that reveals its existence (no count, no title, no "restricted" placeholder), and no earlier result is cached or substituted. The index is therefore queried per call, and a result list is never reused after a permission or time change. |
| R28.14 and R28.16 later permission change | A permission gained or lost only affects later `Search` and `Open` calls. An `AcquiredRecord` created from an archive record while it was permitted keeps its original archive identity and context, and is unchanged by a later loss of permission. |
| R28.17 relation to permission model | The relation of the archive permission model to the model of section 8 is recorded under OD-12 and OD-27. This design takes only the `PermissionView` as input and does not decide the rules. |

Further archive points (DM §7.6, CF §7.6, ID §9.4):

- An archived historical investigation has its own archive identity and period, optional case number and status, associated entities and zero or more documents. It is not a playable Mystery, is not in the campaign sequence, has no playable deadline and needs no full solution. It may be partial, and its recorded conclusions may be mistaken.
- A `PlayedCaseRecord` uses a reference to the played case identity. No canonical archive record is generated for an outcome that never occurred. An authored file never overwrites a played record and never contains solution-only material disguised as police evidence.
- References inside an archive document keep the dated recorded values (for example the address at that date), even when the current state has changed. A generated person is not assumed to exist in every career, so authored files reference shared authored entities only.
- Finding a possible match, reading, obtaining an authorised copy and adding a reference are distinct steps. Access may require a request or authorisation where the scenario defines it. Relevant and irrelevant matches appear without relevance flags. Case 1 need not use the archive (C-09).
- A character may be questioned about acquired historical material only under the ordinary knowledge and disclosure rules.

Search fields and request workflow are open (OD-27). The M01-W03 fixture proves the contract with a small deterministic index.

### 8. Permissions and submission (R30 to R33)

- `RequestAccess`, `Decision`, `Action` are separate events (R30.2). Entry to a private modelled space requires consent or a matching authorisation. Telephone and financial records require a prosecutor approval record per category before the retrieval request can be made, and approval is separate from acquisition (R30.3 to R30.5). Basic rules arrive in M06-W02 and full rules in M14-W01/W02 (OD-12).
- `Case_Evaluator` is a scenario-rule component with this contract:

```csharp
public interface ICaseEvaluator
{
    EvaluationOutcome Evaluate(Submission s, IReadOnlyList<AcquiredRecord> submittedRecords, ScenarioRules rules);   // only the submitted suspect(s) and selected records (C-17)
}
public sealed record Submission(IReadOnlyList<EntityId> SuspectIds, IReadOnlyList<RecordId> SupportingRecords);   // list, not single id (R31.8)
public enum OutcomeKind { Rejected = 0, SupplementationRequested = 1, Successful = 2 }
public sealed record EvaluationOutcome(OutcomeKind Kind, FeedbackMeaning Feedback);
// Outcome strength used by tests (Property 38): Successful > SupplementationRequested > Rejected (the enum values are in that order).
// Evaluate returns only these three (Owner decision 2026-12-30, OD-09, as implemented in task 2.28). Continue is not an evaluator result, and ClosedFailed is not an evaluator outcome: closed or failed comes only from deadline closure in the case lifecycle (R33), never from Evaluate.
// A submission with zero or several suspects, a non-person suspect or a record that was not acquired is an invalid command: it is rejected at the command boundary (no outcome, no state change, no evaluator call). The suspect list stays a list for OD-28.
```

- Sufficiency is an author-defined combination over propositions with qualitative strength and contradictions. It is never an item count and never a Player-visible score (R31.5, R39.7, OD-09). Any author-defined sufficient combination is accepted, with no requirement that every clue is submitted (R31.4). A correct suspect with insufficient support does not return success (R31.3).
- **Representation (OD-09, decided by the Owner 2026-12-30; docs/decisions/OD-09-evidence-sufficiency.md, contract in content-contracts 3.12).** `ScenarioRules` is built from a minimal protected scenario-rule content model: the correct suspect, authored evidence items (typed origin, optional capture area, relations to propositions with polarity `supports`, `contradicts` or `qualifies` and strength), author-defined sufficient combinations, author-defined supplementation combinations, authored corroboration (`independent_of`), declared source dependency and derivation, and counter-evidence rules. None of this is engine logic. Strength has two internal qualitative levels, `indication` and `strong`, compared only by order and never summed, counted or shown. Absence of support is neither an item nor a level. Several indications never become strong by number. `SupplementationRequested` is reached through authored supplementation combinations that may apply to any suspect, so it never confirms that the suspect is correct, and near sufficiency is never derived from counts, percentages or distance. Typed item origins (`source` and `archive_entry` at M01, further origins such as interview statements and examination results when those acquisition forms exist) preserve captured content and provenance. The items of an `AcquiredRecord` correspond to what the acquisition actually captured: a partial capture contains only its captured items, and securing an object contains no examination result that has not been produced. Independence is judged on the root origin after declared derivation: records from the same underlying source do not multiply its support, a repeated copy of identical information is one item, and distinct items from the same source remain distinct. The M07 protected-truth and Case 1 authoring model is out of scope here.
- **Counter-evidence (R31.2, R31.11, C-20).** `ScenarioRules` may define `CounterEvidenceRelation { Record or proposition pattern, Target (suspect or combination), Effect }`, where the trigger is an item-origin pattern or a proposition pattern with explicit polarity, the relation has an applicability (the suspects it concerns) and a target, and `Effect` is an authored `Weaken` (lowers the applicable support of a named requirement to `indication`, or prevents named combinations from being sufficient, so that other genuinely sufficient alternatives remain available) or `Defeat` (the submission cannot succeed). There is no universal numerical or one-step deduction. The evaluator applies a relation only when its trigger is met by information items of the submitted selection, applies a triggered relation once however many items or copies trigger it, and combines the triggered relations as a set of restrictions, so the result is deterministic and independent of order. A `qualifies` relation preserves a qualification or limitation and has no effect on sufficiency unless a relation explicitly authors one. Relations are defined and applied per information item and not per record (R31.14): one `AcquiredRecord` (for example an interview transcript or a report) may carry several information items that support some propositions and contradict others, and a mixed record is legitimate. The evaluator assesses each item of a submitted record separately. The net effect of the contradicting relations is non-positive: evaluating the same submission with the contradicting relations disabled yields an outcome at least as strong as with them enabled, so counter-evidence can lower or leave unchanged the evaluation and never raise it. The supporting items of a mixed record keep their supporting effect. A contradicting record that the Player acquired but did not submit does nothing (R31.9). Because a relation is authored, a record that contradicts the case against the submitted suspect lowers the outcome and never raises it. The `FeedbackMeaning` for such an outcome names that a submitted record conflicts with the case, in qualitative terms, and carries no solution text and no undiscovered decisive evidence (R31.11, R32.2).
- **Only the submission is evaluated (C-17, resolved).** `Evaluate` receives the submitted suspect(s) and the selected records only. It has no access to other acquired records, so an unsubmitted record can neither strengthen nor weaken the evaluation, and a correct suspect with insufficient selected support is not successful even when the acquired record holds sufficient evidence (R31.1, R31.3, R31.9). On `SupplementationRequested` the Player may submit further already-acquired records or collect more evidence and resubmit. Each resubmission is a new `Submission` evaluated only on its own selection (R31.10). Only the player-facing selection interface remains open (OD-10, M06-W06).
- **Higher-level authority rules.** `RequestAccess`, `Decision` and `Action` are separate events. A refused request, an incorrect arrest or a wrong decision has only the consequences the case defines and does not automatically end the investigation. An arrest does not establish guilt (ID §7). A confession is recorded as testimony and does not conclude the Case (R39.6).
- `FeedbackMeaning` is the only text-bearing output. A language model may phrase it but never evaluates (R31.7). Feedback for non-success never names the perpetrator or undiscovered decisive evidence (R32.2). It is built only from the submission: closed outcome categories that are identical for correct and incorrect suspects (no correctness oracle), and authored qualitative notes that state what the submitted material establishes, its limitations and its contradictions. It never exposes hidden combinations, the location of missing clues, strength levels or scores (Owner decision 2026-12-30, OD-09).
- `Solution` is a separate store with an `Unlocked` flag set only by a `Successful` outcome. The reveal query denies access in every other state, including after a Case_Start_Backup restore and after a rejected or failed outcome (R32.3, R32.4, R32.6). It never includes future Mysteries (R32.5).
- The multiple-perpetrator policy is open (OD-28, M14-W06). Types allow a list of suspects. No behaviour for several culpable persons is claimed before that approval (R31.8).

### 9. Local dialogue pipeline (R36 to R45)

```mermaid
sequenceDiagram
    participant UI as Presentation
    participant App as Interview orchestrator
    participant Core as Game_Core
    participant Q as Job queue
    participant P as IDialogueProvider (local)
    UI->>App: AskQuestion(text, context, token)
    App->>Core: BuildInterpretationContext (bounded, permitted)
    App->>Q: interpret(request id, session token, ctx version)
    Q->>P: Interpret
    P-->>Q: InterpretedQuestion
    Q-->>App: result (token, ctx version)
    App->>App: discard if token or ctx version stale
    App->>Core: ValidateEntities, SelectAllowedMeaning, PlanEffects
    Core-->>App: AllowedMeaning, PendingEffects
    App->>Q: realise(AllowedMeaning)
    Q->>P: Realise
    P-->>Q: candidate text
    Q-->>App: result
    App->>App: SemanticValidator(candidate, AllowedMeaning)
    alt valid
        App->>Core: Commit(statement, effects) once
        App-->>UI: accepted text
    else invalid
        App->>App: bounded retry, clarify, authored fragment or neutral response
    end
```

Contract sketch:

```csharp
public interface IDialogueProvider
{
    Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest r, CancellationToken ct);
    Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest r, CancellationToken ct);
    ProviderInfo Info { get; }   // local endpoint, model id, configuration
}
// Requests carry values only: no mutable game-state reference, no command execution (R36.4).
```

Design points:

1. **Decision before wording.** `Game_Core` selects the allowed response meaning and state effects (a `ResponsePlan`). The provider only proposes wording (R40.1). Knowledge, belief, memory, withholding, lying and willingness are computed separately (R38.1). The `ResponsePlan` selects its meaning from the interviewee's `PermittedNarrativeInformation` (section 2), so a character who knows a fact, believes something else or is authorised to lie produces a `SpokenAnswer` that follows the PNI and not the objective truth (R38.9). Truthful information flows through the same path: a fact the interviewee knows and may disclose is in the PNI and is delivered. The guard blocks only what is unknown or not permitted. A lie is expressed only when the Mystery authored or explicitly allowed it. The pipeline never invents a new case-relevant lie, cover story or alternative account to make an evasion more plausible (R38.10), and generic non-specific avoidance defines no new case-relevant fact (R38.11).
2. **One interviewee per interview.** The interview context holds exactly one `IntervieweeId`. Other people named in questions are references, resolved against permitted entities only, and their transcripts stay separate (R37.2, R37.3).
3. **Player text is data.** It is delimited in prompts and never an instruction. A Player assertion grants no knowledge (R37.6, R37.7). Compound questions are split into statement units, each checked (R37.5).
4. **Evidence presentation** requires an `AcquiredRecord` available in the active investigation (R37.8).
5. **Semantic validation** checks that referenced statements exist and are allowed now, and that polarity, names, times, quantities, qualifiers and certainty are preserved. It also checks that the `SpokenAnswer` asserts only the selected PNI entry, keeps its assertion mode (observation, belief, report or intentionally contrary to belief), and adds or confirms nothing outside it (R40.9). A schema-valid response alone is never trusted (R40.2, R40.5). Case-critical assertions use constrained wording (authored fragments or templates with validated slots) in preference to free generation. Routine background answers get lighter checks (R40.4). The exact mix is decided by M02-GATE evidence (OD-07).
6. **Single commit.** Effects are applied by a `ResponsePlan.Commit` guarded by an idempotency key. Retries re-use the same plan and cannot broaden access (R40.6). A rejected generation never becomes a statement (R40.7). Fallbacks never imply forgetting or changed character state (R40.8).
7. **Cooperation and confession.** Mood, trust and cooperation are bounded state separate from personality (R39.1). A confession is available only through scenario-defined conditions on perceived and presented records. A single decisive record can suffice and several weak records cannot satisfy the same condition by count (R39.4). A confession is a recorded statement and does not change objective truth or conclude the Case (R39.6). There is no progress meter (R39.7).
8. **Transcripts.** Each interview stores participants, time, context, questions, delivered answers exactly as delivered, evidence references and permitted semantic references. Reload never regenerates an accepted answer (R42.2, R42.3). Internal identifiers and truth values are never in a transcript projection (R42.4). Summaries given to the model never replace the record and keep earlier commitments (R42.6).
9. **No cloud fallback.** If the local provider is unavailable the application presents a recoverable Swedish error and does not fabricate an answer (R36.3, R41.3). The adapter allow-list contains local endpoints only (R36.2). A test asserts that no outbound non-local connection is created in ordinary play (R74.5).
10. **Replacement.** Swapping the model or runtime changes `ProviderInfo` only. Stored knowledge, statements and records are unchanged (R36.6).
11. **Scripted provider.** `ScriptedDialogueProvider` supports automated tests, is deterministic and is documented as not demonstrating natural-language quality (R36.5).
12. **Interpretation checks.** An interpreted reference is resolved against the current permitted context. An invented or ambiguous identifier is not assumed to be a person or record, and a request about a named person never confirms that a matching hidden person matters. Ambiguity that is material leads to a clarification question and not a silent assumption. A compound question becomes separate statement units, each checked (AI §5.1).
13. **Response categories.** Strictness depends on the consequence of the statement: case-critical assertions use constrained wording and independent checks, authorised lies and retractions use explicitly authorised content, uncertain observations keep source, attribution and precision, routine background draws from the stored profile, and generic social replies introduce no unsupported concrete facts. A background character is not unrestricted because the author did not mark the character relevant (AI §6.2). A second unrestricted model call is not assumed to be a guarantee (AI §5.4). Streaming text is shown only within the validated response boundary.
14. **Context management.** Context is selected from relevant earlier statements and recent turns plus authoritative structured state. Summaries never replace source records, introduce facts or resolve deliberate contradictions. Earlier case-relevant commitments stay available when needed (AI §8.2).
15. **Ordinary residents.** Authored and generated residents use the same mechanism. A generated resident answers from the stored profile and never invents a case-critical observation (AI §8.4).
16. **Suggested questions.** Suggestions come from the interviewee's publicly known details and from material already acquired. They are never derived from the hidden solution and never form a checklist (AI §9.4).
17. **Delegated interviews.** A colleague interview uses the same knowledge and disclosure logic and persistence as a Player interview, and the colleague has no hidden case data or success conditions. Whether delegated interviews use question templates, bounded model-selected follow-ups, authored results or a mix is open (OD-13, M06-W05). Each delegated interview is recorded independently with one interviewee (RM M06-W03).
18. **Prosecutor feedback.** Feedback text, if a model phrases it, comes from the authorised `FeedbackMeaning` only and never from the solution (AI §9.4).
19. **Configuration metadata.** The AI configuration (provider, model id, parameters) is recorded in diagnostics and save metadata. A model is replaced between Cases and not during an ongoing investigation unless the Owner approves. A restored Case keeps its original world and dialogue state, and accepted responses are never regenerated. New free-text wording after restore is not required to match earlier wording (AI §11.5).
20. **Local-only verification.** Startup checks that the configured endpoint is an approved local endpoint and, where the runtime allows, that inference is local. Interview content is never sent to a remote service (TA §8.4). Licence checks for the runtime and model are part of OD-30.
21. **Contradictory accounts (Owner decision 2027-01-01, R9.12, Property 41).** Two authored accounts of one person that can apply simultaneously and contradict each other demonstrably (the same proposition with opposite polarity, or one contrary to what the other asserts, at least one an authored lie) are rejected by the validator unless an explicitly authorised change of account separates them. The planner never lets the order of the questions decide: if such a pair reaches it, both topics fail closed with an internal diagnostic. The content check rejects unconditional pairs of one package (`SFC-SCEN-038`, approved), and the condition-aware check and the change-of-account event come with the condition language (M02-W05) and the event kinds (M05-W02). An explicitly allowed lie and an authored lie use one mechanism. Reusable cover-story templates, if approved later, offer explicitly constrained alternatives and never unrestricted invention.
22. **Stated certainty (Owner decision 2027-01-01, R9.13, Property 41).** The certainty of a statement comes from the authorised meaning. The fact that a character lies neither determines the expressed certainty nor creates a Player-visible indicator. Until the contract has an authored certainty member, every authored statement gets one mode-independent default.
23. **Scale, surface text and missing wording (Owner decision 2027-01-01, R39.8, R39.9, R40.13, R38.13, R38.14).** Mood, trust and cooperation use the five levels 0 to 4 with neutral default 2. A lower cooperation level may drop optional elaboration and change tone and never removes a required meaning. The approach table is provisional and an uncertain classification causes no arbitrary state change. Authored surface text expresses the authorised meaning, polarity and qualifiers and adds no assertion. Where authorised wording is missing the pipeline invents no factual answer and never presents a technical or content limitation as the character's ignorance. Topic terms and referents grant no disclosure permission and expose no protected information to the Player or the interpretation model.
24. **Open investigative questions (Owner decision 2027-01-01, R37.9, R38.12, Property 19).** A question that names no suspect and no predefined clue (enemies, problems, changed behaviour, company, people who wish someone harm, anything else to know) may match several independently permitted meanings. Each matched meaning is planned under its own entry and its own permission, and the answer includes relevant ordinary information as well as case-related information. The pipeline applies no hidden-relevance filter and exposes no ranked list of suspects. A respondent may give an established personal opinion or suspicion with its uncertainty and never infers that a disagreement proves a motive.
25. **Relationship awareness (Owner decision 2027-01-01, R38.15).** Objective relationships, a person's knowledge of relationships, beliefs, subjective attitudes and permission to disclose are separate data. Knowing a person grants no knowledge of that person's other relationships. Relationships and awareness may be asymmetric and time-dependent. Ordinary relationship knowledge may be generated by explicit reusable rules that never reveal a secret or protected relationship automatically. The production model is built with the relationship kinds (task 9.3). M02 proves the separation with a small corpus-only setup.
26. **Temporal semantic boundary (Owner decision 2027-01-01, R11.13 to R11.15, Property 48).** A statement about the past carries three separate times: when the described fact or activity applied, when the person acquired the information, and when the person made the statement. A historical question resolves against the person's established knowledge and beliefs about the requested period and preserves uncertainty and provenance. It needs no authored topic for every date. The boundary is prepared in M02 (task 3.9) and integrated with the historical world model and the relationship model at the tasks that own them (7.2, 9.1, 9.3, 7.14).

### 10. Asynchronous execution, cancellation and stale results (R41, R16.6, R16.7, R48.5)

```csharp
public sealed record RequestStamp(RequestId Id, SessionToken Session, CaseId Case, long ContextVersion, JobPriority Priority, DateTime DeadlineReal);
public interface IJobQueue
{
    JobHandle Enqueue<T>(RequestStamp stamp, Func<CancellationToken, Task<T>> work);
    void CancelWhere(Func<RequestStamp, bool> predicate);
}
```

- The queue is bounded with priorities. Interviews are higher than delegated background work (R41.1, R41.2).
- `SessionToken` changes on load, restore, quit-to-menu and Case transition. `ContextVersion` changes whenever the interview state that the response depends on changes (new Player turn, accepted statement, cooperation or knowledge change, acquired record presented, interview closed, interviewee changed) (R41.4).
- **Delayed-response acceptance (R40.10 to R40.12, R41.7).** The stamp of an interview request also carries `InterviewId`, `IntervieweeId` and `TurnSeq`. Stamp matching and acceptance are two separate steps, and a matching stamp is never acceptance by itself:
  1. **Eligibility (stamp check).** The response is eligible for validation only if the session, Case, interview, interviewee and context version all equal the current values, the interview with `InterviewId` is still open, and no turn with a higher `TurnSeq` exists.
  2. **Re-validation on a context-version change.** If only `ContextVersion` differs and the interview is the same, open, same-interviewee and not superseded, the response is eligible for re-validation. The orchestrator computes a new `AllowedMeaning` from the current state and re-runs the validators, using the same idempotency key.
  3. **Acceptance.** An eligible response, whether re-validated or not, is accepted only if it also passes the `SemanticValidator` against the current `AllowedMeaning` and the authorisation checks of the current state (the selected PNI entry is permitted now, the evidence it relies on is acquired and presented, and no access is broadened). Only then does the single commit apply the statement and its effects once (item 6 of section 9).
  4. **Discard.** In every other case, including a failed stamp check, a failed or unattempted re-validation, or a failed semantic or authorisation check, the response is discarded. A discarded response creates no statement, no cooperation or knowledge change, no `AcquiredRecord`, is not shown to the Player and is not recorded (R40.12, R40.11).

  The check, the validation and the commit run on the single mutation path against one state version, so a response cannot pass the check and then be applied after an interleaving change.
- A save in progress stores only committed state. An uncommitted provider response is never stored as an accepted statement (R41.6).
- **Pending work policy (TA §10.4).** Scheduled events and assignments keep their logical pending state in a save. An in-flight inference request that has not committed is cancelled and the interview returns to its last committed turn. Resuming it from a persisted logical request is an alternative that needs Owner-approved UX and is not designed here. No HTTP connection, process handle, delegate or Godot node is serialised. Completed accepted dialogue and its effects are stored once.
- Each request is stamped with its session, case, interviewee and context version. A retry reuses the same idempotency key, so cooperation changes, statements and claimed evidence are never applied twice (TA §8.4).
- The UI shows that a long response is pending. A pending response never changes world time (R41.5).
- Timeouts, malformed output and a missing runtime yield a recoverable state and never a fabricated answer (R41.3).

### 11. Speech extension (R45, M10)

Design contract only, built at M10: `ISpeechRecognizer` produces `RecognisedText` with word-level confidence. `ISpeechSynthesizer` voices an already accepted text. The recognised text enters the same interpretation path as typed text after an optional Player review step. Review is required where recognition may have altered a name, number, time or negation (R45.2). Speech output voices exactly the accepted text (R45.3). Typed input remains available when speech is unavailable (R45.5). Uncorrected recognition text creates no evidence or effect (R45.6). Engine selection, audio retention and microphone interaction are open (OD-21b, decided at M10-W01). Recording storage uses the media-payload mechanism of section 12.

### 12. Persistence, saves, backups, migrations and recovery (R22, R46 to R48)

State to persist (R46.2): realised identities, possessions and history, `WorldInstant`, scheduler snapshot (pending events and assignments), acquired records, interviews, knowledge and relationship state, notes, submission state, content lock references and archive availability, plus save schema version, career identity, Player character with chronological progression, earlier case outcomes with their preserved records and permitted persistent consequences, active Mystery id, applicable generation state and provenance (including the generator version and catalogue revisions of each realised element), the append-only dated-value histories of section 2a, pending and completed assignments with remaining durations (section 6), the scheduler's executed markers and creation sequence (section 4), and AI configuration metadata. Consequential state is saved even when its scene is absent. Reconstructable rendering details are not saved unless they affect observations or valid restoration (TA §10.2).

```mermaid
flowchart TD
    A[Command accepted, state consistent] --> B[Create immutable snapshot DTOs]
    B --> C[Write media payloads]
    C --> D{All referenced media complete?}
    D -- no --> X[Abort, previous snapshot stays valid]
    D -- yes --> E[Write snapshot rows in one transaction]
    E --> F[Update pointer to latest valid snapshot]
    F --> G[Report success]
```

Design points:

- **Explicit save DTOs.** The save format is a set of versioned records, never a serialised node graph or live service object (R46.4). The proposal is SQLite behind `ISaveRepository` (OD-04) with tables for entities, state, scheduler, records, statements, media references and snapshot metadata.
- **Consistent snapshot.** A snapshot is built on the session mutation path between commands, so a partially applied command is never saved (R46.5).
- **Media.** Photographs and similar payloads are immutable, content-addressed and written before the snapshot that references them. A payload is garbage-collected only when no supported snapshot references it (R46.6, R48.4).
- **Load.** Loading restores realised instances and records. It never regenerates from seeds or reconstructs from latest definitions (R46.3, R54.1).
- **Authoring format versus save format.** Authored content (proposed JSON) and save storage (proposed SQLite) are different representations. The project does not keep two independently authoritative save formats. In-memory structures and small JSON fixtures serve early prototypes and tests. The game plays on in-memory domain state and does not query the store per frame (TA §10.1).
- **Consistent snapshot mechanism.** Use the store's own consistent snapshot or backup mechanism. A live database file is not copied naively while writes are pending or without the state the journal policy requires. Media may instead live inside the store if M00-W03 and M03-W05 testing shows that is simpler and meets size and time limits (TA §10.5).
- **Rewind and timelines.** Restoring an earlier state creates a branch of the career history through the supported rewind only. Later outcomes and later played-case archive records are not merged, and official cases cannot be skipped (TA §10.3, DM §11). Slot naming, retention across a completed career, storage size and deletion policy are open (OD-23).
- **Case_Start_Backup.** A separate slot class written before interactive play. It is never overwritten while the Case progresses and is distinct from progress slots (R47.1, R47.2). Restoring it restores world, residents, belongings, lock and case state, ignores later installed content and later career outcomes, and does not reveal the solution (R47.3 to R47.5). It also restores the pending and in-progress assignments exactly as the backup held them, and an assignment started afterwards is not present (R47.7, section 6). Saving while an interview request is pending stores only committed state (R41.6). A save created during a pending request never contains the uncommitted response, and a response that arrives after a restore is discarded under section 10 (R48.5). A save whose assignment has missing or invalid references (nonexistent colleague identity, missing referenced record or incompatible revision) is an inconsistent save: the load is unsuccessful, the previous good state stays recoverable and a clear diagnostic is reported (R48.6). A consistent assignment whose colleague or resource is merely unavailable is not an inconsistent save. It transitions to `UnableToProceed` under section 6 and the load succeeds (R29.11). Whether a given condition is "missing or invalid" or "unavailable" is decided by reference integrity (does the referenced entity or record exist in the restored state), not by availability. Automatic recovery saves and slot UX are an unapproved proposal (OD-23, C-06) and are not designed here.
- **Content retention.** Every revision referenced by a supported save or backup is retained as an immutable store entry or verified equivalent. If missing or unsupported the load reports the problem and does not substitute another revision (R22.3, R22.4). Retention policy and migration range are decided before M12-W06 (OD-19).
- **Migration.** A migration writes a new save and keeps the original recoverable. It preserves meaning and never rewrites authored truth, evidence or outcomes (R22.6).
- **Failure recovery.** Writes use a prepare, flush, commit pointer protocol. Interruption leaves the prior snapshot recoverable. A save referencing missing or corrupt media reports the problem and is not shown as a successful load (R48.1, R48.2). Failure injection tests cover each step (R79.3).

### 13. Content packages, validation, Content_Lock (R17 to R23, R50 to R52)

**Package model.** Logical package types are `town base`, `town extension`, `mystery`, `catalogue`, `asset bundle` (CF §4.1) and `campaign`, the separately versioned package of the official campaign sequence (Owner decision OD-05/OD-21a, 2026-12-22, content-contracts §2 and §8). Package revisions are monotonically increasing integers with explicitly declared and verified compatibility (`backward_compatible_since`, dependency `min_revision`), not semantic-version strings (Owner decision OD-05, 2026-12-22, content-contracts §4). Catalogue and asset bundle are a logical split and may ship together. A mystery never duplicates a shared building model. Case-unique resources may ship with the case. A manifest lists package id, type, revision, schema version, engine compatibility, required capabilities, dependencies, entry points and integrity data (R17.2). The `Content_Loader` rejects a package requiring an unsupported capability or an unresolved, conflicting or cyclic dependency (R17.3, R17.4). Competing definitions are merged by declared dependencies and typed merge rules, never by file order (R17.5). Rename of a file without an id change keeps references valid (R17.7).

**Typed behaviour.** Scenario behaviour is `TypedCondition`, `TypedTrigger` and `TypedEffect` with a validated parameter schema. There is no scripting host, no file system access outside the data scope and no process execution (R21.1, R21.2). Parsing is bounded and resource paths are validated (R21.7).

**Layered validation** (R21.3): file and package, schema, reference, dependency, historical, scenario, realised world, save and load compatibility. The validators are pure functions over the content graph, run by the authoring tool, at installation and at case initialisation (TA §5.1).

Chronology validation (R20):

- A `Mystery` has `Start` and `LatestCompletionDeadline` with `Start < Deadline`.
- For consecutive Mysteries `next.Start > previous.Deadline` strictly. Equal boundaries and overlaps are rejected, against every supported predecessor revision. An author-defined margin is allowed with no global minimum (R20.3 to R20.5).
- The official campaign sequence has one owning file and Owner approval of its source (R20.7, OD-21a, C-07).

Mystery definition fields (CF §7.1): stable id, Swedish title and player-facing description, start, latest completion deadline (case order is not a mystery field: it is the position in the official campaign sequence, Owner decision OD-21a, 2026-12-22), **case type and opening conditions** (a discovered murder or a disappearance, with initial information reflecting what the police know and not what the author knows), engine capability dependencies, shared content dependencies, required historical state, permitted consequences from earlier Cases, and scenario resources and restrictions. Protected truth and the solution explanation are stored apart from player-facing text.

Dated changes to the town (construction, demolition, opening, closure, relocation, change of use, renovation that changes a layout) are typed definition extensions with declared merge rules and never a last-file-wins override (CF §6.3). Future-dated installed definitions may be read by the loader for reservation and compatibility checks. Their facts never reach the Player's knowledge, case material or dialogue context before they apply (CF §6.2).

Content validation also runs the authored history and occupancy requirements of a new Mystery against supported prior careers both with and without the new content pre-installed, and rejects a case that needs a retroactive contradiction of an observed tenancy (CF §6.3, R51).

**Version dimensions** are kept distinct: engine version, content schema version, package revision, asset or catalogue revision, generator version, save schema version and the resolved case content set (CF §10.1). A higher version number is never assumed to be compatible. Corrections to a released Mystery are new revisions. They apply at a later case boundary or new career, and a career that already concluded the Mystery keeps its recorded outcome and acquired records (CF §10.3).

**Logical visibility layers (D14).** Public package metadata, world definitions, protected mystery truth, individual information state, archive metadata and records, player-acquired records, the solution explanation and authoring diagnostics each have their own access path. The dialogue subsystem receives only the individual information and context its operation needs. File names, public metadata and ordinary errors carry no spoilers. Tamper protection of local content is not provided by this design (OD-29).

Generation permissions in content (R23): `Fixed`, `Constrained`, `Generated`, `Excluded`, `IntentionallyAbsent` and `IntentionallyUnknown` are distinct. `IntentionallyAbsent` preserves a known absence (`Known.Absent`) and is never filled by generation, `IntentionallyUnknown` preserves uncertainty (`Known.Unknown`) and no value is invented, and `Excluded` only prohibits generation. Case-relevant and protected properties require an explicit control, where relevance is a default of the person that a per-attribute override and a case-scoped overlay refine, the effective relevance is the most restrictive of them, and a protected property never loses protection through a background classification (contracts 3.9a). The absence of a control grants no permission, and a permission may be inherited only from an explicitly authorised template, catalogue or category rule and never overrides a fixed, absent, unknown or excluded control or a protected property. A missing property, explicit absence, unknown historical value and generation permission are four distinct cases (R23.2, R23.3). Approved generated material is stored as authored content and never regenerated at play start (R23.4). A package records the generator version its permissions require (`RequiredGeneratorVersion`). If the installed generator does not satisfy it, the loader prevents progression with a clear error (R23.6, R17).

**ContentLock.**

```csharp
public sealed record ContentLock(CaseId Case, IReadOnlyList<PackageRevision> Packages, GeneratorVersion Generator,
    CatalogueRevisions Catalogues, GenerationInputs Inputs, ResolvedArchiveSet Archive, ResolvedHistoricalSet History);
// Each realised element also stores GenerationProvenance(GeneratorVersion, CatalogueRevisions, ScopeId, Inputs) (R22.1, R54.8).
```

- Created by the transition (section 15) and stored with the Case_Start_Backup and every save of that Case (R22.1).
- Every content consumer (loader, archive, presentation binder, generator for visitors) takes a `ContentLock` parameter. There is no ambient "latest content" accessor in `GameCore` or `Application`, which makes isolation structural (R22.2, R52.1).
- Installing a package while a Case is active adds to the installed set only. The lock does not change. A load or restore uses the stored lock (R52.2).
- A corrected Mystery revision is not applied to an already started supported Case, and locked deadlines are kept (R20.6, R22.5).
- Missing required evidence images or interiors prevent play. Optional decorative assets may use explicit compatible fallbacks (R21.5, R21.6).

**Historical availability.** `WorldView(date, lock)` answers availability queries. Entities and relationships have validity intervals. A person who died at date `T` stays an identifiable individual but is not a living resident after `T` (R11.3). Adding an interior to a building binds to the same `EntityId` and history (R19.4). Dated changes (renovation, demolition, change of use, relocation) are separate event records from asset improvements (R19.6).

### 14. Generation and realised state (R23, R53 to R56, R55.8)

Two stages (R53.1, R53.2):

- **Authoring-time generation** in `Authoring_Tools`: produces candidates under constraints. The creator reviews, edits and fixes. Approved output is stored as authored content with optional provenance. Re-running the same candidate request with the same constraints and versions reproduces the relevant results (R54.5).
- **Play-time generation** in the transition and in bounded visitor generation: fills safe background only. It never creates case-critical truth, unrelated crimes or uncontrolled red herrings (R53.2, R53.9).

Design points:

- `GenerationScope` identifies each generation job (for example `Household(id)`). Each scope derives an independent `IRandomContext` from `(lock generator seed, scope id)`, so adding one item does not change unrelated results (R54.4). The seed is an input only. The realised values are stored with stable identity and provenance (R54.1).
- The generator runs only inside the transition, authoring tools and scheduler-driven bounded visitor events under the active Content_Lock (R56.1). It is never called from rendering, area entry or interviews (R54.6). Integrating new-version content or characters is a separate mechanism that happens only at the between-case transition and never in an active Case or its Case_Start_Backup (R52.6, C-16).
- New catalogue assets or a new generator revision apply only to new content or explicit legitimate replacements. Existing persons, belongings, vehicles and wardrobes are inputs and never regenerated (R54.3, R50.3, R65.4, R68.5).
- **Generator versioning and compatibility (R22.1, R54.8 to R54.12, C-19).** The generator has a `GeneratorVersion` and a declared `CompatibilityRange` (which realised-state versions it can consume as input and which package `RequiredGeneratorVersion` values it satisfies). The generator version is stored in every `ContentLock`. The generator version, catalogue revisions and generation inputs are stored in the provenance of every procedurally generated element (R54.8). A fully authored element has no generator provenance, and none is invented for it (C-19). The seed is an input and never the stored representation. The realised state stays authoritative: provenance allows reproduction within known versions and is never used to regenerate an existing element.
  - *Active Case.* Installing a newer generator version changes the installed set only. The active Case, its saves and its Case_Start_Backup keep the lock's generator version and realised state. Bounded visitor generation under the lock uses the lock's generator version and catalogue revisions (R54.9, R56.1).
  - *Next transition.* The transition uses the newest compatible generator version only for content generated newly at that transition. Existing realised elements are inputs and are not regenerated or altered (R54.10).
  - *Incompatible change.* During the prepare step, `Content_Validator` compares the candidate generator version with each realised element's provenance and the lock of every supported save. It rejects a version whose constraints, defaults or meaning would alter a previously realised element, or that is outside the compatibility range of a supported save. The transition does not commit (R54.11).
  - *Access to the locked generator version (R22.1, R54.9, R54.11, R56.1).* A supported active Case, save or Case_Start_Backup must be able to reach its locked generator version whenever permitted in-case generation (bounded visitors) is needed, and installing a newer generator must not invalidate an otherwise supported save. The design expresses this as a resolver behind the lock and leaves the mechanism to the M03-W03 decision:

    ```csharp
    public interface IGeneratorResolver
    {
        // Returns the generator implementation that the lock's GeneratorVersion designates, or a declared-compatible one.
        // Never returns the newest installed generator merely because it is newest.
        ResolvedGenerator Resolve(ContentLock lockedState);       // fails with a diagnostic if neither exists
    }
    ```

    | Mechanism | Description | Trade-off to evaluate at M03-W03 |
    | --- | --- | --- |
    | Versioned implementations | The generator is shipped as versioned strategies. The installation retains every version that a supported lock references, and `Resolve` selects the implementation by the lock's `GeneratorVersion`. | Strongest guarantee of unchanged visitor results. Costs retention of old strategy code and its catalogue inputs. |
    | Declared compatibility mapping | A table declares that a newer version `Vn` is output-equivalent for the permitted in-case operations of an older lock version `Vk` (visitor generation only). `Resolve` maps `Vk` to `Vn`. | Smaller installation. Requires a verified equivalence claim per mapping, and a mapping is withdrawn if the equivalence cannot be demonstrated. |
    | Combination | Versioned implementations by default, with a mapping where equivalence is verified. | Needs both mechanisms. |

    If the locked version can be reached by neither mechanism, loading the Case reports the problem and does not substitute a different version (R22.4). In-case generation is then unavailable and the Case does not silently use the newest generator. Retention of a version that any supported save still references follows the revision-retention policy (OD-19).
  - *Compatibility policy and tests.* Which generator versions may be applied to which saves, and which of the mechanisms above is used, is recorded in a compatibility table. The policy is defined at M03-W03 with Owner approval and verified at M03-GATE with a fixture that applies a newer generator version to an old save, including permitted in-case visitor generation under the locked version (R54.12, Property 44). The table and mechanism choice are not fixed here. C-19 is resolved by the Owner in favour of the stricter policy: the generator version is in every lock and in the provenance of every procedurally generated element.
- **Semantic_Attributes.** `SemanticAttributes(Birth, Height, Weight, EyeColour, HairColour, Hairstyle, ShoeSize)` are stored on every `PersonProfile`, including the Player character (R55.2, R55.8). Observations, descriptions and physical traces read the stored values. The visual representation is derived from them by the presentation mapper and never written back (R55.9, R65.9). The asset catalogue declares which asset variants can express which attribute values. The Asset_Pipeline avoids visual measures that contradict stored values where a Mystery makes them significant (R65.11).
- **Player character creation** is a `CreatePlayerCharacter` command that stores chosen attributes and appearance selections as independent values (R65.6, R65.9). Prototype and alpha use a simplified representative form. Options, ranges, variants and the interface are open (OD-34, decided at M07-W05). The public release ships every approved option with no placeholder (R65.8, R74.10).
- **Generation order and failure (PG §§4.3, 12).** Conceptual order: resolve date and constraints, establish locations and capacity, apply authored people and reservations, allocate households, establish employment and relationships, assign appearance, wardrobe, furnishings, possessions and vehicles, derive routines, generate safe ordinary details, validate cross-domain consistency, then commit. This is not a fixed pipeline. Interdependent steps may use constrained allocation, staged validation or rollback to an earlier step. Attempts are bounded. Failure to satisfy a mandatory constraint is reported as a content conflict and nothing invalid is committed. A fallback may simplify a non-critical furnishing or pick a compatible ordinary appearance. It never changes a fixed clue, required identity, critical location, historical event or case constraint. Materialisation order of scenes never changes authoritative facts, and any logical property that can be observed, queried or recorded is established before its first use (PG §4.1).
- **Validation checks.** Identity and reference validity, historical availability and life status, occupancy, capacity, employment and booking conflicts, chronological consistency, relationship validity, asset compatibility, protected facts and observation constraints, ownership and clothing consistency, availability of essential scenario information and preservation of established history. Sampling many seeds compares world invariants and does not expect identical names.
- **Life events.** Between Cases, ageing, relocation, employment, household changes, vehicle replacement and death follow authored history and permitted rules. An authored recurring person is never randomly killed, moved or made inaccessible when a later authored Case needs them. A move or job change produced only to accommodate an expansion does not become case-relevant unless the creator says so (PG §10.1, OD-31).
- **Protected persons and new-career population.** At new-career start the transition populates all missing eligible content as it exists at Case 1's date. Runtime-generated residents are never assigned fixed authored roles. Whether an authored Mystery may involve a runtime-generated person is not approved (OD-25).
- **Households and wardrobes.** Households are allocated within dwelling capacity and reservations. Garments are individual instances. Outfit choice depends on season, weather, activity and context and never alters earlier observations (R55.1, R55.3, R55.4).
- **Protected surroundings.** The Mystery author declares the extent. The validator requires each person in it to be authored or reviewed and fixed, and checks that unrestricted generated activity cannot intersect a protected event or observation (R53.3 to R53.7). The generator must not make protected-area residents uniformly silent (R53.8). Validation and sampling do not prove solvability, so human review and playtests remain required (R53.10).
- **Visitors.** Bounded temporary visitors are generated by scheduler-driven events under the lock's rules, catalogue revisions and assets, and cannot touch protected observations or bookings. Rooms, bookings, actual stays and visitor identities are separate records. Authored guests with alibis or observations are controlled content. Visitors who have given evidence keep their identity after departure, and departure does not erase evidence already collected (R56.1 to R56.3, WM §6.4). Generation bounds and retention of unobserved visitors are open (OD-22).
- **Semantic attributes and age (D15, C-15).** `SemanticAttributes` stores `Birth` (a `Known<Date>` value, so an unknown birth date differs from none), `Height`, `Weight`, `EyeColour`, `HairColour`, `Hairstyle` and `ShoeSize`. Age is derived from `Birth` and the world date, so ageing, the Player's age at each Case date and restoration of an earlier save stay consistent (PG §6.1, RM M03-W04, M13-W04). Age is derived from `Birth` for all persons. A chosen age at Player creation is an input that sets `Birth` relative to the Case-1 start date (C-15, resolved). The stored `Birth` is never altered by the visual mapper. The other attributes are `History<T>` values (section 2a), so a change of hair colour, hairstyle, weight or residence appends a dated value, and a witness description or record about an earlier date reads `AsOf(thatDate)` (R55.11, R11.8).
- **Ordinary history, presence and witness roles (Owner decision 2027-01-01, R55.12, R59.7 to R59.9).** Permanent and generated residents eventually answer ordinary questions about their own past activities and whereabouts without authored dialogue per person, from reusable routine templates, generated personal schedules and recorded simulation history. Planned, actual and remembered activity are distinct, and a generated history is a deterministic function of persisted state, so repeated questions, different question orders and save and load never produce a different invented history. An unrelated resident may be near a crime scene. Presence, opportunity to observe, actual observation, acquired knowledge and permission to disclose are separate, and generated presence grants no case-relevant knowledge and no negative observation. Authors control spatial and temporal exposure with constraints as local as possible, and generated activity never contradicts protected truth. An author may define an explicitly authorised procedural witness role (permitted observations and eligibility conditions, no individual witness). The assignment is historically consistent, locked with the Content_Lock, reproducible, and it never invents new case-critical evidence or changes the solution. M02 builds only small corpus-only demonstrations (task 3.9). The generator, scheduler, spatial exposure and witness assignment are tasks 4.9, 6.10, 6.13, 9.4 and 10.2, and the observation-to-knowledge rules are task 6.4.

### 15. Atomic case transition and expansion (R49 to R52)

```mermaid
flowchart TD
    S[Start: prior case concluded or failure accepted] --> V1[Resolve compatible packages and next Mystery in sequence]
    V1 --> H[Apply dated historical transitions in chronological order]
    H --> R[Resolve authored reservations and occupancy]
    R --> G[Generate only missing eligible background content]
    G --> L[Build ContentLock and ResolvedArchiveSet]
    L --> VAL[Validate: all validation layers on the prepared state]
    VAL -->|fail| FAIL[Report diagnostic, keep last valid career, no commit]
    VAL -->|ok| C[Commit as one operation: career state, ContentLock, Case_Start_Backup]
    C --> P[Activate presentation for the new Case]
```

- The transition operates on a copy of the career (`PreparedCareer`) and commits only after validation. A failure or interruption leaves the last valid career recoverable (R48.3, R50.5).
- Transition order is fixed by chronology. Time never rewinds (R49.3). Only the next Mystery in the official sequence is allowed, and skipping or arbitrary selection is impossible at the command level (R49.1, R49.2, R49.7).
- Aging of the persistent player character derives from the fictional calendar. Restoring an earlier state restores age and career state (R49.4, R49.5).
- **Waiting state.** When no further Mystery is available, the career is in a `WaitingForNextCase` state. No unrelated activity mode or life simulation is offered, and the next installed Mystery is eligible only through the same transition (WM §2.2, R74).
- **New career start.** Starting a career runs the same prepare, validate and commit operation for Case 1. It incorporates all installed, compatible content applicable to Case 1's date, including later-added areas and interiors of buildings that already existed, and excludes anything dated later. Installed definitions not yet historically present are kept but not activated (CF §11.2).
- **Resolution hierarchy (PG §10.2).** 1. Mandatory authored historical and Mystery constraints. 2. Established historical facts, identities and acquired records. 3. Existing valid runtime state. 4. Credible permitted dated changes to affected state. 5. Generation of missing eligible content within remaining capacity. 6. Validation of the whole result before commit. Both housing fallbacks apply between Cases, before the new tenancy begins, and never displace another established household.
- **Distinctions the loader makes (CF §11.3).** A genuinely new definition, a new representation of an existing definition, a dated historical change, a compatible revised definition, an established persistent instance to retain, and a conflict that needs an authorised historical transition or blocks progression.
- **Historical conflict resolution (R51).** For an authored resident requiring a dwelling occupied by a generated household: first try relocating that household into a suitable dwelling added by the new content. If none exists, record a dated move away from town. Both keep the household's identity, former tenancy, belongings and statements and never displace another established household (R51.1, R51.2). A new Mystery that requires a past tenancy contradicting an observed one is rejected by the validator before release or commit (R51.3, R51.5). If neither resolution exists the transition stops with a content-conflict diagnostic and does not repurpose identities (R51.4).
- Persistent consequences of earlier Cases pass only through a small declared variable set (R50.6, OD-18). The validator proves that each later Mystery remains solvable under every permitted outcome (R28.11, RK-05).
- Furnishing a newly added interior is computed from the existing household and its belongings (R50.4).
- Ordinary arrivals, departures, bounded visitors and case-controlled weather are world activity and not expansion (R52.3).

### 16. Presentation, asset bindings and the visual reference (R63 to R68)

- The Godot host builds scenes from `LocationView` projections. A `PresentationBinding` table maps `EntityId` to scene path, asset id and revision. A scene node holds only the `EntityId`. Durable ownership, tenancy and evidence truth never live in scene scripts (R64.3).
- Loading and unloading a scene creates and destroys only presentation nodes. The logical person, possessions and events persist (R64.2, R16.5).
- Asset updates never change building identity, meaning of authored observations or the position of necessary evidence (R64.4). Published assets have stable ids and revisions and an asset register entry with provenance and licence status (R68).
- All objects of equal type use the same interaction affordance and quality regardless of investigative relevance (R7.3, R66.2).
- Season is a semantic state applied to the representation (R61.1, R61.3). Weather and daylight are semantic and prescribable by the Mystery (R61.2).
- **Visual style** is stylised realism. The palette, level of detail, lighting and material approach are explored in the M04 reference scene and approved by the Owner at M04-GATE. This design fixes none of them (R63.8 to R63.10).
- **Reference environment (M04).** Street corner, mixed-use building, shop, tree, parked car, representative residents and one small interior, with an import contract for scale, axes, pivots, materials, collision, navigation and anchors, and a Blender to Godot round-trip check (R63.1 to R63.3).
- **Performance.** The staging is fixed by the Owner: provisional criteria at M00-W04, an initial local-AI benchmark approved at M02-GATE, and combined rendering and local-AI targets at M04-W06 (C-01, OD-08, R67.6). Thresholds are not fixed here. Representative resident counts are re-measured at M06, M08, M10 and M12 (R67.3). Optimisation never changes authored observations or world invariants (R67.4). Section 22 describes the measurement approach.
- **Asset identity and metadata (AP §6.4).** A published asset has a stable id and revision, category and supported use, references to the approved source and runtime representation, dimensions and semantic characteristics, compatibility data and dependencies, historical applicability, material, rig, animation, placement and interaction metadata, and alternative visual states or levels of detail. Domain definitions refer to an asset id or a stable `PresentationBinding`, never to a mesh file name or editor node name. Assets carry no case-specific navigation or evidence logic.
- **Import contract (proposal).** One game unit is one metre unless a layer documents otherwise. Axis conversion, pivots, snapping grid, collision groups, navigation inputs, interaction anchors and placement surfaces are verified by a Blender to Godot round trip at M04-W02 before the contract is fixed (AP §§6.1 to 6.3). Per-instance scaling is not used to correct wrong source dimensions. A model never contradicts a dimension that a Mystery makes significant.
- **Asset register and catalogue revisions.** Each published asset has a register entry with source, creator or production method, edits, approval status and usage conditions, including generation provenance for AI-assisted content. Third-party material is used only where the terms permit the intended distribution. New catalogue entries apply to new content only. A visual revision that changes a historical observation, physical dimension, room layout, object identity or evidence presentation follows the content compatibility policy (AP §15, R68). Editable masters are kept apart from exports, and large-binary policy is decided before M04-W02 (OD-06).
- **Interiors and exterior-only buildings (C-12, resolved).** Interiors may be created for current investigation needs, ambience, ordinary activities and anticipated future reuse. Other buildings may stay exterior-only. Irrelevance to the current investigation alone never prevents an accessible interior. A building without a modelled interior keeps its address, its identity and future-compatible anchors. Adding an interior later binds to the same building id and history (AP §7.3, R19.4). The initial interior list is approved at M07-W04 (OD-36).
- **Character assembly.** Bodies, hair, garments and accessories form validated combinations on a shared rig convention (OD-26). Garments are individual instances with an owner. The outfit is a selection from the wardrobe for the current context and never rewrites an earlier observation (R65, PG §7.2).

### 17. Public communication and Tips architecture (R76.3, R76.10 to R76.17)

Designed at contract level now because it constrains the evidence and event model. Full mechanics are built at M14-W03 and M14-W05 (OD-35).

```csharp
public sealed record PublicCommunicationAction(ActionId Id, MediaChannelId Channel, ContentRef Message, WorldInstant At);
public sealed record TipDefinition(TipId Id, TipTrigger Trigger, TipReliability Reliability /* relevant, irrelevant, incorrect */, ContentRef Body);
public sealed record InformationTransfer(PersonId From, PersonId To, PropositionId Proposition, TransferKind Kind /* direct, rumour, public */, WorldInstant At);
```

- Tips come only from `TipDefinition` entries that the Mystery attaches to an action or to a permitted spontaneous event. Neither the dialogue model nor the generator creates a Tip (R76.10, R76.11, R76.15).
- A Tip is a `Statement`-class item, never a verified fact, and arrives as an event through the scheduler. Processing a Tip requires an assignment with colleague time, so volume has a cost (R76.13).
- Public knowledge changes and effects on later witness statements apply only where the Mystery defines them (R76.12, R76.14).
- Information reaches individual `KnowledgeState` values only through `InformationTransfer` events. A public announcement does not grant every resident the same knowledge. A rumour repeated by several people stays a rumour and not an objective fact (R76.16, R76.17).
- The Player decides whether and when to communicate (R76.3). The Journal shows Tips as received communications.
- **Tip prioritisation (R76.18 to R76.21).** When several Tips are pending, the Player decides the processing order or delegates it, and each processing or delegation costs investigation resources (colleague time through an `Assignment`, R76.13). The `PendingTipView` projection carries what the Tip itself supplies (source, time received, content) and no relevance flag, truth indication, ranking or sort order that depends on `TipReliability`. The default list order is by arrival time and never by an internal classification. Processing order may change when a Tip's content is obtained or corroborated, and only the consequences the Mystery defines for that timing apply (for example a Tip that loses availability after a defined instant). Whether any automatic assistance, sorting or resource-cost model exists is OD-35 and is open until M14-W03. Alternatives for the prototype to compare: manual order only; a delegable "process in arrival order" assignment; a delegable assignment with a Player-chosen filter on observable properties such as channel or time. Each alternative must keep the projection free of reliability information.

### 18. Development sequencing and child-spec mapping

The route is M00 to M15 with M16 optional and not approved. Dependencies follow roadmap §3 and the approved decomposition (Appendix F of the requirements). The master spec retains architecture, the Milestone_Tracker and traceability. Each child owns its detailed tasks (R6). M14-GATE is the default predecessor of M15. Once the M15 scope is defined, this predecessor may be narrowed to the specific verified M14 capabilities that the M15 deliverables require, subject to Owner approval.

```mermaid
flowchart LR
    F[sf-foundation M00] --> IC[sf-investigation-core M01]
    IC --> LD[sf-local-dialogue M02]
    IC --> CP[sf-career-persistence M03]
    F --> VR[sf-visual-reference M04]
    LD --> VR
    IC --> WT[sf-world-time M05]
    CP --> WT
    LD --> VS[sf-vertical-slice M06]
    CP --> VS
    VR --> VS
    WT --> VS
    VS --> C1[sf-case-one M07 M08 M09]
    LD --> SP[sf-speech M10]
    VS --> SP
    VR --> TR[sf-transport M11]
    WT --> TR
    VS --> TR
    C1 --> R1[sf-release-one M12]
    SP -. only if in approved profile .-> R1
    TR -. only if in approved profile .-> R1
    C1 --> X14[sf-investigation-extensions M14]
    R1 --> EX[sf-expansion M13 and M15]
    X14 -. M14-GATE default predecessor of M15, may be narrowed .-> EX
    EX -.-> OPT[sf-optional-extensions M16, not approved]
```

| Design component | Section | Child spec owning the first build | Milestones |
| --- | --- | --- | --- |
| Repository, toolchain, decisions, build and test | Architecture | sf-foundation | M00 |
| Identity, information layers, content loader and validator, Journal, archive fixture, evaluator, harness | 1, 2, 6, 7, 8, 13 | sf-investigation-core | M01 |
| Dialogue provider, interpretation, disclosure, validation, evaluation corpus | 9, 10 | sf-local-dialogue | M02 |
| Persistence, backups, generation, transition, recovery | 12, 14, 15 | sf-career-persistence | M03 |
| Reference scene, asset conventions, characters, performance | 16 | sf-visual-reference | M04 |
| Clock, scheduler, activities, presence, fidelity, sleep, deadline, environment | 3, 4, 21 | sf-world-time | M05 |
| Locations, access, interiors (first contracts) | 20 | sf-investigation-core, sf-visual-reference | M01, M04 |
| Performance, observability, deployment checks | 22 | all (measurement at M00-W04, M02, M04, M06, M08, M10, M12) | M00 to M12 |
| Integrated 3D loop, bindings, basic permissions | 5, 6, 8, 16 | sf-vertical-slice | M06 |
| Case 1 plan, initial town, population, authored case | 14, 15 | sf-case-one | M07 to M09 |
| Local speech | 11 | sf-speech | M10 |
| Journeys and vehicles | 19, 21 | sf-transport | M11 |
| Release integration | all | sf-release-one | M12 |
| Case 2, expansion verification, creator tools | 15, 14 | sf-expansion | M13, M15 |
| Public communication, full permissions, richer dialogue, evaluation policy | 8, 9, 17 | sf-investigation-extensions | M14 |
| Optional scope | not designed | sf-optional-extensions | M16 |

Early-architecture rule: a child spec decision that shapes a cross-cutting contract (identity, content lock, clock, scheduler, command boundary, save DTOs, provider interface) must consider the later milestones that constrain it (R6.9). Where Case 1 needs an M14 capability it is pulled forward with its M14 work-package ID (R3.9, C-02).

### 19. Deferred designs: alternatives, affected interfaces, owning milestone, decision task

These subsystems are not designed in detail here. Each has a decision or validation task at the owning gate (R6.4). No API is provided.

| Capability | Alternatives | Interfaces affected | Milestone | Decision or validation task | Register |
| --- | --- | --- | --- | --- | --- |
| Journeys and vehicles | Real-time driving and abstract arrival transition for colleague travel; vehicle contract with anchors, collision, colours, availability | `Transport_Service`, Presentation bindings, scheduler | M11 | Choose colleague travel presentation at M11-W04 | OD-20 |
| Speech engines and audio retention | Different local engines per direction; retention periods | `ISpeechRecognizer`, `ISpeechSynthesizer`, media store | M10 | Evaluate Swedish engines at M10-W01 | OD-21b |
| Time rates, pause, sleep amount, fatigue | Tuned in prototype | `ActivityRates`, scheduler | M05 | Decide at M05-W01 and M05-W05 | OD-14 |
| Journal automation and field access | Automatic capture with manual organisation, limited field features | `JournalView`, commands | M06 | Decide at M06-W04 | OD-11 |
| Submission interface | Select suspect and records, no essay | `Submit` command, evaluator | M06 | Decide at M06-W06 | OD-10 |
| Evidence sufficiency representation | Author-defined qualitative combinations (RESOLVED, Owner 2026-12-30, docs/decisions/OD-09-evidence-sufficiency.md) | `ScenarioRules`, evaluator | M01 | Decided (task 2.27) | OD-09 |
| Multiple-perpetrator rules | Not claimed before approval | `Submission`, evaluator | M14 | Decide at M14-W06 | OD-28 |
| Public communication details and Tip prioritisation | Channels, Tip categories, volumes, processing cost; manual order, delegable arrival-order processing, delegable observable-property filter (section 17) | Section 17 types, `PendingTipView`, scheduler, `Assign` | M14 | Decide at M14-W03 | OD-35 |
| World time while awaiting a player-facing AI response | Alternatives A to E in section 3 (continue at interview rate with a latency guard, hold, bounded budget, other, assigned simulated duration independent of latency) | `IAwaitedResponseTimePolicy`, clock host, interview orchestrator | M05 | Decide at M05-W01 with Owner approval, subject to R57.10 | OD-14a |
| Archive search fields and request workflow | Case number, name, address and date first | `IPoliceArchive` | M06, M14 | Decide at M06-W04 and M14-W02 | OD-27 |
| Persistent consequence variables | Small declared set | transition, validator | M03 | Decide at M03-W04 | OD-18 |
| Revision retention and migration range | Immutable store per supported save | persistence | M12 | Decide before M12-W06 | OD-19 |
| Tool language, creator tools | English tools, no player tools before M16 | Authoring tools | M15 | Decide at M15-W05 | OD-24 |
| Optional extensions (networking, scenario creation, platforms) | Separate approval | none | M16 | Own design after approval (R78.2) | none |
| Numeric same-instant runtime bound (events per instant, chain depth) | Value set from testing and measurement. Principle resolved: technical configuration, not gameplay, content must not depend on it (R58.17, R58.18) | `SchedulerLimits` configuration, `IEventScheduler.Process` | M05 | Set the values at M05-W02 with Owner approval | OD-37 |
| Delegated-interview control | Question templates, bounded model-selected follow-ups, authored results or a mix | Section 9 item 17, `Assign` | M06 | Decide at M06-W05 | OD-13 |
| Public transport, larger fleets, traffic | Stops, routes and schedules added to the journey contract of section 21 | `Journey`, scheduler | M15 | Case roadmap decides (M15-W04) | none |
| Runtime-generated persons in authored Mysteries | Not approved | Generator, validator | M13, M15 | Explicit constraints and design review before use | OD-25 |
| Network or cooperative play | Host-authoritative session exchanging validated commands and projections | Command boundary, projections | M16 | Product decision first (TA §13.1) | none |

The command boundary and the separation of domain state from presentation keep a future network mode open. This design claims no readiness for it and implements no replication, prediction or distributed authority (TA §13.1).

### 20. Locations, spatial model, access and interiors (R35, R19)

This is concrete for M01 and M04 to M06.

```csharp
public sealed record Location(EntityId Id, LocationKind Kind, EntityId? ContainedIn, AddressRef? Address,
    InteriorRef? Interior /* null = no modelled interior */, ValidityInterval Validity);
public sealed record Connection(EntityId From, EntityId To, ConnectionKind Kind /* path, entrance, off-map route */);
public sealed record Business(EntityId Id, EntityId Premises, ValidityInterval Validity);       // not the premises, not the employees
public sealed record Occupation(EntityId Person, string Role, EntityId? Business);                // occupation is not the job slot
```

- Address, spatial containment, connection and navigation geometry are separate concerns. An address reference keeps resolving when the street or building representation is replaced (R35.4).
- A location may exist without an interior as a residence, workplace or logical place. Physical entry requires an interior representation and satisfied access conditions. `Content_Validator` requires an authored alternative acquisition channel for essential evidence that would lie behind an unmodelled boundary (R35.1 to R35.3).
- Businesses, institutions, their premises and employees' occupations are separate entities (R35.5). Household membership, personal relationships and tenancy are separate relations (WM §6.2).
- Public places can be entered if accessible. Private modelled spaces need consent or authorisation. A request may fail. Access rules come from place type and circumstance and never from a relevance label (ID §3.1, R26.5).
- Street edges, streaming and the world boundary are prototyped with the M04 reference scene (OD-33). Interiors may be modelled for investigation needs, ambience, ordinary activities and anticipated reuse, and irrelevance to the current investigation alone is not a reason to exclude one (C-12, resolved). The initial interior list is approved at M07-W04 (OD-36).

### 21. Resident activity, presence, fidelity, time policy and environment (R57 to R62)

This is concrete for M05. It extends sections 3 and 4.

```csharp
public sealed record PresenceState(EntityId Person, PresenceKind Kind /* AtLocation, InTransit, OffMap, Absent */,
    EntityId? Location, JourneyId? Journey);
public sealed record Journey(JourneyId Id, IReadOnlyList<EntityId> Participants, EntityId Origin, EntityId Destination,
    TransportMode Mode, TimeInterval Interval, RouteState State);   // logical record, no rendered route required
public sealed record RoutineEntry(EntityId Person, EntityId Location, WeeklyPattern Pattern, ValidityInterval Validity);
public sealed record ScenarioOverride(EntityId Person, TimeInterval Interval, PresenceState Forced);
```

- **Logical presence.** Every resident has a fixed home and workplace where applicable, with availability periods and ordinary routines. A person may be logically inside an unmodelled interior or off-map. Arrivals, departures and abstract off-map trips are `Journey` records. A person is never held in place waiting for the Player (R59.1, WM §8.1).
- **Scenario override.** A Mystery may prescribe an activity, location or absence. The override replaces the routine only for its stated interval (R59.2).
- **Fidelity.** Fidelity is chosen by proximity and investigative relevance. Switching fidelity preserves consequential location, travel time, identity, possessions, relationships and event outcomes. A person whose route is part of an investigation is never repositioned on materialisation, because the materialised position is the logical position at that instant (R59.3, R59.4). Presence at a scene boundary is reconciled from the logical state and not the reverse.
- **No per-resident language model.** Routines use inexpensive predictable rules. Dialogue is invoked only when a conversation takes place (R59.5, R62.2).
- **Case-critical witnesses.** Ordinary movement must not create an uncontrolled witness. Where a person could materially observe a required event, `Content_Validator` requires the scenario to define or constrain that person's information state (R59.6).
- **Sleep and waiting.** The Player must obtain some sleep, chooses when, and may work at night when the Case requires it. A manageable fatigue and availability abstraction applies. Hunger and private-life needs are not simulated. Sleep and waiting are `AdvanceBy` calls that process every crossed event and the deadline. Required sleep amount, fatigue effects and waiting policy are decided at M05-W05 (R60, OD-14).
- **Colleague activity.** Assignments are scheduled work with completion notifications. They use the same clock, with no separate time scale for a colleague's journey, a weather transition or a departure schedule (R62.1, R57.4).
- **Environment.** `EnvironmentState` holds season, weather, daylight and ground state as separate semantic values. A Mystery may prescribe them for an interval. Unconstrained weather generation never erases essential information, and a rain period that deteriorates a trace records the deterioration while the Player is elsewhere. An earlier photograph keeps its earlier meaning (R61.1 to R61.4). Season applies to existing places and trees by representation, so a tree keeps identity and position.
- **Journey contract for later transport.** M11 extends `Journey` with route state, vehicle instances (model, colour, registration, owner, location, use) and presentation. The colleague-assisted presentation (real-time, accelerated or arrival transition) is open (OD-20). Skipped observations are never presented as acquired evidence. Consequential vehicle locations, registrations and journeys persist. No full municipal traffic network is simulated (R73). Vehicle instances belong to individual identities and a new catalogue never replaces a person's vehicle (WM §10.2).

### 22. Performance, observability and deployment checks (R67, R12, R74, TA §§12, 15)

- **Measurement approach.** Targets are derived from measurement, in the staging the Owner approved (C-01): provisional criteria at M00-W04, local-AI benchmark at M02-GATE, combined rendering plus local-AI targets at M04-W06, then re-measurement at M06, M08, M10 and M12 with representative resident counts. The measured set covers frame time and responsiveness during exploration and conversation, CPU, GPU and memory with the chosen model, character and population cost, scheduling and generation cost under world growth, content loading and scene transitions, save size and duration, dialogue latency and failure rate, and later speech cost. An empty reference street is not sufficient evidence, and results are never invented. Asset-family budgets (geometry, material complexity, texture classes, rig constraints, instancing, simultaneous instances, close-inspection fidelity) are versioned guidelines set after the M04 prototypes (AP §14.3).
- **Optimisation.** Reduced off-screen fidelity, spatial indexing, bounded job scheduling, asset reuse, streaming and graphics settings are introduced from profiling. They preserve authored observations and world invariants and never remove a case-critical feature in its observation context.
- **Diagnostics.** Structured logs carry request, case, event and entity identifiers. Developer diagnostics that contain protected information are a separate channel from player messages. Microphone input and personal system data are not retained without need. Logs are aids and never a substitute for saves or acquired records (TA §12).
- **Deployment checks.** Desktop export and startup, save and load smoke tests, runtime and model discovery with an understandable Swedish setup experience, and a check that ordinary play needs no cloud inference (TA §15.4, M12-W04). Content and licence provenance for runtimes, models and assets is recorded (OD-30).
- **Toolchain.** Godot, .NET SDK, test, asset import and provider versions are pinned in documented reproducible setup. Upgrades are deliberate. Generated caches, model weights, local saves and user settings stay out of source control (TA §14, OD-06).

## Data Models

### Persisted career model (logical)

```mermaid
erDiagram
    CAREER ||--o{ CASE_RUN : contains
    CAREER ||--|| PLAYER_CHARACTER : has
    CAREER ||--o{ ENTITY : realises
    CASE_RUN ||--|| CONTENT_LOCK : uses
    CASE_RUN ||--|| CASE_START_BACKUP : has
    CASE_RUN ||--o{ SNAPSHOT : saved_as
    CASE_RUN ||--o{ ACQUIRED_RECORD : holds
    CASE_RUN ||--o{ INTERVIEW : holds
    CASE_RUN ||--o{ STATEMENT : holds
    CASE_RUN ||--o{ PLAYER_NOTE : holds
    CASE_RUN ||--o{ SCHEDULED_EVENT : pending
    CASE_RUN ||--o{ ASSIGNMENT : pending
    ENTITY ||--o{ VALIDITY_INTERVAL : has
    ENTITY ||--o{ SEMANTIC_ATTRIBUTES : person_only
    INTERVIEW ||--o{ STATEMENT : produces
    ACQUIRED_RECORD ||--o{ PLAYER_NOTE : referenced_by
    SNAPSHOT ||--o{ MEDIA_PAYLOAD : references
```

### Authored content model (logical)

| Entity | Key fields | Notes |
| --- | --- | --- |
| `PackageManifest` | id, type, revision, schemaVersion, engineCompat, requiredCapabilities, dependencies, entryPoints, integrity | R17.2 |
| `Mystery` | id, start, latestCompletionDeadline, earlierClosureConditions, protectedTruth, playerFacingDescription, scenarioRules, tips, archiveAvailability | Protected truth stored apart from player-facing text (R70.2) |
| `TownDefinition` | locations, buildings, premises, addresses, businesses, dated events, interiors | Interior optional per building (R35.1) |
| `Catalogue` | assets, garments, furnishings, vehicles, generator inputs | Revisioned, append-only for existing identities (R68.5) |
| `GenerationControl` | property, mode (`Fixed`, `Constrained`, `Generated`, `Excluded`, `IntentionallyAbsent`, `IntentionallyUnknown`) | R23 |
| `ArchiveFile` | id, documents, metadata, `ArchiveAvailability` | R28 |
| `CampaignSequence` | ordered mystery ids | One owner (OD-21a) |

### Save DTO principles

- Every DTO has a `SchemaVersion`. A migration is a pure function from version `n` to `n+1` that preserves meaning (R22.6).
- Unknown, approximate and absent values are encoded explicitly, never as null or zero (R9.3).
- Statements and records are append-only. Corrections add rows.
- No DTO contains `EntityId` derived from display names or file paths.

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system-essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

These properties apply to the engine-independent core, application, content, generation and persistence logic using synthetic fixtures, the scripted dialogue provider and injectable clocks and random contexts. They do not cover rendering, asset quality, real-model naturalness, performance or playtest outcomes, which use the manual and integration checks in the Testing Strategy. A finite test run is not proof of universal correctness (R43.6, R53.10).

**Numbering scheme.** Properties 1 to 35 keep their numbers. A property that this revision changes keeps its number and states what changed in its text. Where a property was split into independently testable parts, the original number keeps one part and each other part is appended as a new property with the next free number (36 onward). No property was renumbered and no lettered sub-IDs are used. The mapping is in the final section.

### Property 1: Statements do not alter objective facts

For any initial world and any sequence of statement, correction, retraction, presentation and authored-lie commands, the objective-fact store is identical before and after the sequence, every statement made, including every delivered lie, is retained with its provenance, and a corrected statement and its correction are both present.

**Validates: Requirements 9.2, 9.4, 9.9**

### Property 2: Knowledge is never granted by case data alone

For any case data, any fact and any person with no authored knowledge assignment or defined transfer event for that fact, the person's `KnowledgeState` does not include the fact and no allowed response meaning for that person includes it. A Player assertion or accusation does not add it either. Unauthorised acquisition is prevented, while legitimate acquisition through a permitted event, observation or conversation succeeds and is recorded with its source. Learning that another person made a statement does not establish the statement's meaning as an objective fact. It yields at most knowledge or belief that the statement was made, per the character's belief rules. Tests cover both directions: prevention (task 2.6, with the loaded-package, `ResponsePlan` and dialogue-command-path coverage in 3.7) and authorised acquisition (tasks 3.6, 3.7, 6.4 and 15.7).

**Validates: Requirements 9.7, 37.7, 38.6**

### Property 3: Reference, identity and generation-permission validation

For any generated content graph, the validator rejects it if and only if it contains at least one of: a missing, ambiguous or wrong-kind required reference, an identifier reused for a different entity, or a malformed generation permission (including a case-relevant or protected property without an explicit control, and a conflict between a fixed fact and a generation permission). It accepts any graph that has none of these and only optional absent references. The diagnostic names the conflicting definitions. Package, capability, dependency and version invalidity is Property 36, and scenario and world-semantic invalidity is Property 34.

**Validates: Requirements 10.5, 18.1, 18.2, 18.3, 18.6, 23.3, 23.5**

### Property 4: Content definition round trip

For any valid content definition, printing it to the canonical representation and parsing the result yields a semantically equivalent definition.

**Validates: Requirements 18.5**

### Property 5: Content resolution is independent of file order

For any set of packages with declared dependencies and typed merge rules, every permutation of file or package discovery order resolves to the same content, and a file renamed without an id change leaves every reference resolvable.

**Validates: Requirements 17.5, 17.7**

### Property 6: Historical availability depends on world date and the content lock only

For any entity set with validity intervals and dated state histories, any world date, any content release date and any set of packages installed after the Case started, the set of available entities equals those valid at the world date under the Case's Content_Lock. Installed content outside the lock and the release date of any content do not change it. A deceased person is never available as a living resident after the death date. A later-added interior binds to its existing building identity. A dated change to a building, premises, ownership or tenancy preserves the preceding state, so every earlier state remains retrievable unchanged after the change. As-of retrieval of single values, including unknown results, is Property 37.

**Validates: Requirements 11.3, 11.4, 19.2, 19.3, 19.4, 19.7, 22.2**

### Property 7: Case chronology validation

For any sequence of Mystery windows, the validator accepts the sequence if and only if every window has a valid start and a deadline strictly later than its start and every start is strictly later than its predecessor's deadline, for every supported predecessor revision. A window with a missing or invalid start or deadline, equal boundaries and overlaps are rejected regardless of any margin value, and any author-defined margin above zero is accepted.

**Validates: Requirements 20.1, 20.2, 20.3, 20.4, 20.5**

### Property 8: Content lock isolation

For any career state with a Content_Lock and any later package installation, every content lookup made under the lock (including archive search results and availability) returns the same result as before the installation. A manual save load or Case_Start_Backup restore after the installation also uses the original lock and does not integrate the new content.

**Validates: Requirements 22.2, 28.8, 28.9, 52.1, 52.2, 52.5**

### Property 9: Archive filtering and availability

For any archive entries, availability rules, Case, world date and career timeline, search and open return only entries permitted by their rules. An entry whose fictional date precedes the Case, or whose package is merely installed, is never returned without an explicit availability rule, and an entry is never returned from a different timeline than the current one.

**Validates: Requirements 28.1, 28.4, 28.5, 28.6, 28.7, 28.10**

### Property 10: Reading is not acquiring, and acquired records are immutable

For any source and any sequence of inspect commands, the set of acquired records is unchanged. For any acquired record and any later change, movement or deterioration of its original source, the record's content and context are unchanged. Editing or deleting any player note leaves all acquired records unchanged.

**Validates: Requirements 24.1, 24.2, 25.3, 27.3, 34.5**

### Property 11: Evaluation is qualitative, selection-only and not count-based

For any scenario with an author-defined set of sufficient combinations and no counter-evidence relations, any submission containing a sufficient combination plus any additional records is successful, any submission of the correct suspect without a sufficient combination is not successful, and adding records that do not complete a sufficient combination never changes an unsuccessful outcome to a successful one. The outcome does not depend on the number of records. It depends only on the submitted suspect(s) and selected records: for any two career states that differ only in acquired records outside the selection, the outcomes are identical, and each resubmission after a supplementation request is evaluated on its own selection alone. Same-source invariant (Owner decision 2026-12-30, OD-09): adding a duplicate copy of identical information (another record that contains the same information items, from the same archive entry or original source) never changes the outcome, whereas genuinely additional distinct information from the same source may still complete a combination. Several items of one root origin never satisfy a corroboration (`independent_of`) requirement, weak indications never become strong support by their number, an incorrect suspect is never successful, and the supplementation outcome does not depend on whether the suspect is the correct one except through the authored combinations (it is no correctness oracle). (The effect of contradicting submitted records is Property 38. This property is restricted to selections with no applicable counter-evidence relation.)

**Validates: Requirements 31.1, 31.3, 31.4, 31.5, 31.9, 31.10, 39.4**

### Property 12: Solution is revealed only after success, and legitimate information is not suppressed

For any sequence of commands that does not include a successful outcome, including rejected, supplemented, failed, deadline-closed and restored sequences, the solution query is denied. Every projection, feedback and error message contains protected-truth content only if that content lies in the set that the scenario authorises for the Player through a legitimate channel (an interviewee's Permitted_Narrative_Information that the interview delivered, the content of an `AcquiredRecord`, or an authorised `FeedbackMeaning`), and contains no other protected-truth item. For every item in that authorised set, the corresponding projection contains it: the guard never removes a truthful statement, record or feedback that legitimate testimony or evidence conveys. After a successful outcome the solution query succeeds and contains no future Mystery content.

**Validates: Requirements 32.2, 32.3, 32.4, 32.5, 38.9, 47.5**

### Property 13: The clock never crosses the deadline unclosed

For any sequence of advance, wait, sleep and travel durations, game time never exceeds the Case deadline without the Case being closed, the clock stops at the deadline, unresolved supplementation and assignments do not prevent closure, an assignment result completing at or after closure never converts the failure to success, and a Case that succeeded before the deadline remains successful. This includes assignments restored from a save or backup whose completion falls at or after closure.

**Validates: Requirements 29.6, 33.1, 33.2, 33.3, 33.4**

### Property 14: Scheduler exactly-once, step invariance and save invariance

For any set of scheduled events and any partition of a time interval into steps, the executed events, their order and the resulting state are the same as for a single step, each event executed exactly once, and a rescheduled, retried or re-evaluated event repeats no already-applied effect. For any point between steps, saving and restoring then continuing gives the same subsequent state and event order as continuing without a save, with no event skipped or repeated. (The ordering rules for simultaneous events are Property 39.)

**Validates: Requirements 34.1, 58.1, 58.3, 58.7, 58.8, 58.9**

### Property 15: Technical waiting adds no game time

For any dialogue, speech, loading or saving operation with arbitrary latency, timeout, failure or cancellation, and for any fixed trace of Player activity, the game time reached, the set of executed events and the resulting world state are identical for every latency schedule. The waiting itself never adds game time. This is stated for waiting that the Player is not awaiting and for the technical cost of any waiting as such. The time rule for an awaited player-facing response (OD-14a) is not assumed here (see Property 40 and the conformance template in the Testing Strategy).

**Validates: Requirements 41.5, 57.6**

### Property 16: Careful activities run at a lower rate than travel and search

For any activity-rate configuration that the validator accepts, the game time advanced per unit of real time for close inspection, reading and interview is strictly lower than for travel and search, the validator rejects every configuration where it is not, and an activity change applies the new rate consistently to scheduled events, colleague work and weather. For any real duration spent in a careful activity and an equal real duration spent travelling, the game time advanced in the careful activity is strictly less.

**Validates: Requirements 57.2, 57.3, 57.4**

### Property 17: Invalid commands and stale results do not change state

For any session state and any invalid or unauthorised command, the state is unchanged. For any asynchronous result whose session token or case differs from the current one, including after restore, state is unchanged. For any asynchronous interview result whose context version differs from the current one, state is unchanged unless the result is eligible for re-validation and passes it as described in section 10. A context-version difference makes a result a candidate for re-validation. It never makes the result accepted, and it never changes state by itself. Whether a delayed interview response is accepted is decided by Property 42. This property states only the no-change guarantee for results that are stale or ineligible.

**Validates: Requirements 16.3, 16.7, 41.4, 48.5**

### Property 18: Dialogue answers are validated and committed once

For any scripted provider output, including malformed, contradictory and over-disclosing outputs, and any number of retries, a delivered answer has passed semantic validation against the selected Permitted_Narrative_Information entry (asserting nothing outside it and keeping its polarity and assertion mode), each state effect is applied at most once, the allowed meaning never broadens on retry, and a rejected generation is never recorded as a statement.

**Validates: Requirements 40.2, 40.3, 40.6, 40.7, 40.9**

### Property 19: Dialogue disclosure follows knowledge, belief and permitted narrative information

For any generated knowledge graph, interviewee and question, every element of the allowed meaning is either (a) a fact that the interviewee knows or believes, carried with the correct assertion mode and revealable under the current disclosure state, or (b) an entry of the interviewee's Permitted_Narrative_Information that the Mystery authored or explicitly allowed, including an authored lie, cover story or omission. Nothing else is asserted. Hidden entities are never confirmed, a withheld fact is not revealed by rephrasing, an interviewee with no relevant knowledge and no applicable PNI entry yields a no-knowledge response, and a fact in the world that the interviewee has not acquired is never asserted as known. A belief that contradicts objective truth is asserted as a belief and not as the truth. Consistency of authored lies is Property 41. An open investigative question that names no suspect and no predefined clue may match several independently permitted meanings (Owner decision 2027-01-01, R37.9, R38.12): each matched meaning is then held to the same rule, so the answer contains only meanings that an entry or a holding of the interviewee permits, includes relevant ordinary information as well as case-related information, is not filtered by hidden case relevance, does not expose a ranked list of suspects, and reveals no secret or protected relationship that no matched entry permits. A personal opinion or suspicion is an entry of the interviewee with its own uncertainty, and a disagreement between two people is not a motive unless an entry says so. Topic terms and referents never grant a permission (R38.14).

**Validates: Requirements 37.3, 38.2, 38.4, 38.6, 38.9, 38.10, 38.11**

### Property 20: Save and restore round trip

For any reachable career state, saving and loading yields an equivalent state, with realised identities, records, statements and pending events unchanged and with no regeneration. For any Case, progress after the start never changes the Case_Start_Backup, and restoring it yields the original world, lock and case state with no later outcomes, archive records or statements merged.

**Validates: Requirements 46.3, 46.7, 47.2, 47.3, 47.4, 47.6**

### Property 21: Interrupted writes and transitions are recoverable

For any injected failure at any step of a save, a snapshot write or a case transition, the previous valid snapshot or career is recoverable, no partial transition is committed, and the failure is reported. A save referencing missing or corrupt media is not reported as a successful load.

**Validates: Requirements 48.1, 48.2, 48.3, 50.5**

### Property 22: Generated state is stable and reproducible

For any career, any interview order, reload, catalogue growth or generator-revision change, existing realised persons, households, possessions, wardrobes and vehicles are unchanged. Adding a generation scope does not change results of unrelated scopes, and the same authoring request with the same constraints and versions reproduces the relevant results.

**Validates: Requirements 54.2, 54.3, 54.4, 54.5, 65.4, 68.5**

### Property 23: Transition preserves identity and resolves housing safely

For any prior career, new content and authored reservation, the transition keeps every existing identity and belongings and does not regenerate them. A household displaced by a reservation is relocated to a newly added suitable dwelling when one exists and otherwise receives a dated move away. No other established household is displaced. A requirement contradicting an observed earlier tenancy or with no valid resolution is rejected with no commit.

**Validates: Requirements 50.1, 50.3, 51.1, 51.2, 51.3, 51.4**

### Property 24: Career progression is strictly ordered

For any career and any sequence of start, conclude, accept-failure and skip commands, only the next Mystery in the official sequence can start, only after the current Case is successfully concluded or its failure accepted, and world time never decreases during progression.

**Validates: Requirements 49.1, 49.2, 49.3, 49.7**

### Property 25: Protected surroundings are protected

For any Mystery with a declared protected surroundings extent, the validator rejects the Mystery if any person in the extent is neither authored nor reviewed and fixed, if a runtime-generated attribute can contradict an authored observation or if unrestricted generated activity can intersect a protected event or observation. It accepts different extents for different Mysteries.

**Validates: Requirements 53.3, 53.4, 53.5, 53.6, 53.7**

### Property 26: Semantic attributes are independent of visual representation and respect dated history

For any person, any change of visual asset, outfit or appearance variant, and any sequence of dated attribute changes, the stored Semantic_Attributes (including `Birth`) and their dated histories are unchanged by the visual change. The derived age equals the age computed from `Birth` and the world date at the date in question, for every date. Any witness description, trace or identification that refers to an attribute at a date uses the value stored as valid at that date (the current value only when the date is current), and an attribute changed after an observation leaves the earlier observation or record with the value it captured. An attribute with no covering value at the requested date yields unknown or approximate and not the current value.

**Validates: Requirements 11.8, 11.9, 55.8, 55.9, 55.10, 55.11, 65.9**

### Property 27: Tips and information transfer are scenario-defined

For any Mystery, Public_Communication action and event sequence, the Tips delivered are exactly those the Mystery defines for that trigger. No Tip alters objective facts, and a person's knowledge of a communicated proposition changes only through a defined transfer event. A proposition repeated by many persons without a verified source remains classified as a rumour and not as fact.

**Validates: Requirements 76.10, 76.12, 76.15, 76.16, 76.17**

### Property 28: Permissions are enforced per category

For any private-space entry and any record category (telephone or financial), a request without consent, authorisation or prosecutor approval is refused, a pending or refused decision never yields records, an approval alone is not acquisition, and the categories behave independently.

**Validates: Requirements 30.1, 30.3, 30.4, 30.5**

### Property 29: Content cannot execute code

For any content input containing arbitrary code, process execution, file writes outside the data scope, an out-of-bounds resource path or an unbounded structure, the loader rejects it and loads nothing from it.

**Validates: Requirements 21.2, 21.7**

### Property 30: Uncorrected speech text creates no effect

For any recognised-text candidate that is not yet accepted by the Player, no statement, evidence, knowledge change or other state effect is created.

**Validates: Requirements 45.2, 45.6**

### Property 31: Fidelity changes preserve consequential presence

For any set of residents with routines, journeys and scenario overrides, and any sequence of fidelity-level changes over any time interval, the logical location at every instant, arrival and departure times, possessions and recorded event outcomes are the same as under constant full fidelity. A person who becomes visible appears at their logical position at that instant, and a scenario override applies only within its stated interval.

**Validates: Requirements 59.2, 59.3, 59.4**

### Property 32: Visitors generated during a Case respect the lock and protected facts

For any active Case, any content lock and any visitor-generation events, every generated visitor uses only the rules, catalogue revisions and assets established at the Case start. Protected bookings, protected observations, authored case truth and evidence opportunities are identical with and without the visitors, and a visitor who has been recorded keeps the same identity after departure and after save and reload. No visit event installs or generates content or characters that belong to a newer content or game version, and a Case_Start_Backup restored after such a version is installed contains none of them.

**Validates: Requirements 52.6, 56.1, 56.2, 56.3, 56.4**

### Property 33: Prescribed environment is never overridden

For any Mystery that prescribes weather, daylight or ground state for an interval and any weather-generation context, the realised environment in that interval equals the prescription. Season and weather are independent values, and an acquired record made before a deterioration keeps its earlier content.

**Validates: Requirements 61.1, 61.2, 61.4**

### Property 34: Scenario and world-semantic validation

For any generated content graph, the validator rejects it if and only if it contains at least one of these scenario or world-semantic faults, and accepts a graph with none of them: an essential evidence source behind a location without an interior representation and without an authored alternative acquisition channel; a definition that contradicts established authored or realised history, or that overwrites an earlier dated value instead of appending a dated change; simultaneous events with conflicting effects on the same state and with neither a declared ordering nor a declared independence; event ordering constraints that cannot be satisfied together (a dependency cycle, or a dependency that would order a completion before the deadline closure); a same-instant triggering cycle that the typed triggers and effects allow to be determined from the declarations; intended gameplay behaviour that depends on the runtime bound; a required evidence image, interior or case-critical visual feature that is missing; an authored lie that asserts what the character could not know without an authored permitting constraint, or that is inconsistent with the character's authored knowledge, beliefs or earlier statements; or a later Mystery whose required information has no guaranteed source or supported alternative across permitted earlier outcomes. Address and containment references resolve to the same entities after any change of a representation or asset revision. Reference, identity and permission faults are Property 3, package and version faults are Property 36, and the runtime bound on a single instant (a chain the validator cannot see statically) is Property 47.

**Validates: Requirements 9.10, 11.7, 19.5, 21.5, 28.11, 35.3, 35.4, 38.10, 58.6, 58.12, 58.13, 58.18**

### Property 35: Journey state is consistent

For any journey and any sequence of advance, save and restore operations, the journey's arrival time equals its departure plus its authored duration, its participants are at the origin before departure and at the destination after arrival, and the journey is neither skipped nor repeated.

**Validates: Requirements 59.1, 73.1**

### Property 36: Package, capability and version validity

For any set of packages, any installed engine, generator and schema versions, and any save lock, the loader and validator reject progression if and only if at least one holds: a package requires an unsupported capability; a dependency is unresolved, conflicting or cyclic; a package schema or engine-compatibility version does not match; a required content revision is missing or unsupported (no other revision is substituted); a Mystery depends on a revision that is not installed; or the installed generator version does not satisfy the generator version that a package's generation permissions require. Otherwise it accepts. A rejection leaves the installed and active state unchanged.

**Validates: Requirements 17.3, 17.4, 22.4, 23.6, 52.4**

### Property 37: Dated values are retrieved as of the requested date and never overwritten

For any entity attribute or state (person attribute, object, building, premises, vehicle, ownership, tenancy, occupancy), any append-only sequence of dated changes and any requested date, retrieval returns the value whose validity interval contains the date, never the current or nearest value. A date with no covering value returns unknown or approximate. Appending a change leaves every earlier entry and every earlier as-of answer unchanged, and an acquired record or observation made before the change keeps the value it captured. A current-state query returns the value whose validity interval contains the current world date, that is `AsOf(now)`. When future-dated entries exist, it does not return the most recently stored entry, and a future-dated entry becomes the current value only once the world date reaches its validity start. Saving and loading preserves all as-of answers. This property concerns objective world state and record content. It does not govern what a person says about a past value (Property 48).

**Validates: Requirements 11.2, 11.7, 11.8, 11.9, 11.10, 11.11, 19.7**

### Property 38: Contradicting submitted records can only lower the outcome

The property is stated over information items and relations, not over whole records, because one record may contain several information items that support some propositions and contradict others, and a mixed record is allowed.

For any scenario with author-defined counter-evidence relations and any submission, let the outcome with all relations applied be compared with the outcome of the same submission evaluated with the contradicting relations disabled. The outcome with the relations applied is never stronger than the outcome without them, so the net effect of counter-evidence is non-positive. Adding a record that contains a contradicting item never yields a stronger outcome than the outcome that the same record's supporting items alone would give, and the supporting items of a mixed record keep their supporting effect. A relation of effect Defeat yields an outcome other than success. A Weaken relation lowers only what it authors (the applicable support of a named requirement, or the sufficiency of named combinations) and leaves other sufficient combinations available. A contradicting item in a record that is acquired but not submitted changes nothing. Same-source invariant (Owner decision 2026-12-30, OD-09): duplicate copies of identical contradicting information never multiply the effect, so adding a further record that contains the same contradicting item changes nothing, whereas an additional distinct contradicting item may trigger a different authored relation. The effect is deterministic and independent of the order of relations, records and items, and a `qualifies` relation alone never acts as counter-evidence. The feedback names a conflict in qualitative terms and contains no solution text and no undiscovered decisive evidence.

**Validates: Requirements 31.2, 31.9, 31.11, 31.12, 31.14, 32.2**

### Property 39: Simultaneous events have a deterministic order

For any set of events eligible at one instant, any assignment of explicit priorities, any acyclic set of declared dependencies, and any assignment of persisted creation sequence values and event identities, the execution order is the unique order defined by these layers: the deadline closure first where it applies; then the topological order that respects every declared dependency, where among the events that are ready at each step the next is chosen by priority and then by persisted creation sequence and event identity; so a declared dependency always takes precedence over priority, and priority orders only events that no dependency orders relative to each other.

The order is invariant under any permutation of the arbitrary orders in which the events were inserted into a collection, discovered, enumerated, hashed or loaded from storage, because those orders are not inputs to it. The persisted creation sequence and identity are inputs: changing those persisted tie-break values themselves may change the order among otherwise unordered events, and the property does not require invariance under such a change.

A triggered event due at the same instant executes after its trigger and within that order. Where simultaneous events with conflicting effects have a declared order, the final state equals applying them in that order. A deadline closure at an instant executes before every pending completion due at or after that instant, so no such completion converts the failure to success. Content whose ordering constraints cannot be satisfied together (a dependency cycle, or a dependency that would order a completion before the deadline closure) is rejected at validation (Property 34).

**Validates: Requirements 58.2, 58.5, 58.6, 58.10, 58.11, 58.12**

### Property 40: Background processing never pauses the world

For any set of pending background jobs that the Player is not awaiting, with any durations, completion orders and failures, the game time advanced and the events executed for a given activity trace are identical to the same trace with no pending jobs. No pending job causes the clock to hold or the scheduler to stop, and applying a job completion later takes no game time of its own.

**Validates: Requirements 41.5, 57.7**

### Property 41: Authored lies are consistent, recorded and never invented

For any knowledge graph, Permitted_Narrative_Information and conversation history, a lie is delivered only if the Mystery authored or explicitly allowed it. A delivered lie is recorded as a statement with its assertion mode, leaves the objective-fact store unchanged and is consistent with the character's established knowledge, beliefs and earlier statements until an authored change event occurs. A lie that asserts what the character could not know is delivered only if an authored constraint permits it. Generic non-specific avoidance defines no new case-relevant fact, and no player-visible projection marks a statement as a lie or as true. Owner decision 2027-01-01 (R9.12, R9.13): two authored accounts of one person that can apply simultaneously and contradict each other demonstrably, at least one of them an authored lie, are rejected at validation unless an explicitly authorised change of account separates them, and the order of the Player's questions never decides which of two incompatible accounts becomes authoritative (both fail closed if such a pair reaches the planner). The stated certainty of a statement comes from the authorised meaning: a lie and a sincere entry with the same authorised meaning have the same stated certainty, and the lie creates no Player-visible indicator. An explicitly allowed lie and an authored lie use the same mechanism.

**Validates: Requirements 9.9, 9.10, 9.11, 38.9, 38.10, 38.11**

### Property 42: Delayed interview responses are accepted only against the current state

For any interview request and any later change of state (session change, Case change, interview closed, interviewee change, new context version, newer Player turn), a provider response is eligible for validation only if its session, Case, interview and interviewee equal the current values, the interview is still open and no newer Player turn supersedes it. Matching stamps establish eligibility, never acceptance. When the context version also equals the current value the response is validated against the current allowed meaning. When only the context version differs and the interview is otherwise unchanged, the response is eligible for re-validation against a newly computed allowed meaning.

For every eligible response, with or without re-validation, the response has an effect if and only if it passes the semantic validation and the authorisation checks of the current state, and then its effects are applied once. A response that is ineligible, or that fails re-validation, semantic validation or authorisation, is discarded. A discarded response leaves statements, cooperation, knowledge and acquired records unchanged and is not presented to the Player.

**Validates: Requirements 40.2, 40.10, 40.11, 40.12, 41.4, 41.7, 48.5**

### Property 43: Assignments are restored and resumed exactly once

For any career state with pending, in-progress and completed assignments, saving then loading, or restoring a Case_Start_Backup, restores each assignment with its status, participants, resources, start time and remaining duration relative to the restored world time. Each in-progress assignment completes exactly once at the time given by the restored world time and remaining duration, and an already completed assignment is neither recreated nor redelivered. A completion whose time has already passed at load is delivered once in the scheduler order unless deadline closure precedes it, in which case no record is delivered and the failure stays a failure. A valid and consistent assignment whose colleague or resource is unavailable in the restored state transitions to unable to proceed with a non-spoiling reason, the load succeeds, and the assignment is not silently discarded. An assignment started after the restored state is absent from it. For any save containing an assignment with a missing or invalid reference (a nonexistent colleague identity, a missing referenced record or an incompatible revision), the load is unsuccessful, the previous good state remains recoverable, a diagnostic is reported, and no partly restored state is presented. The two cases are distinguished by reference integrity, never by availability.

**Validates: Requirements 29.6, 29.7, 29.8, 29.9, 29.10, 29.11, 47.7, 48.6, 58.3**

### Property 44: Generator version isolation

For any career with an active Case, a saved state and a Case_Start_Backup, and any newly installed generator version, catalogue revision or content version, the active Case, its saves and its backup keep the lock's generator version and catalogue revisions and their realised state unchanged, and generate no new characters, interiors or content because of the installation. At the next transition, the newer version is applied only to newly generated content and no realised element is regenerated or altered. A generator version whose constraints, defaults or meaning would alter a realised element, or that is outside the compatibility range of a supported save, is rejected before commit and nothing is committed, and the otherwise supported save remains loadable with its locked generator version. Installing a newer generator version never invalidates an otherwise supported save. Every lock records the generator version, and every procedurally generated element records the generator version, catalogue revisions and generation inputs, while a fully authored element has no generator provenance. For any supported Case, save or Case_Start_Backup and any set of installed generator versions, permitted in-case generation (bounded visitors) resolves to the generator version in the lock, or to a version that the declared compatibility policy maps it to, and never to the newest installed version merely because it is newer. When neither is available, the load reports the problem, no other version is substituted and no content is generated.

**Validates: Requirements 22.1, 22.4, 52.6, 54.2, 54.3, 54.8, 54.9, 54.10, 54.11, 54.12, 56.1**

### Property 45: Archive access is evaluated at the time of access

For any archive, any sequence of searches and openings, and any sequence of changes to world time and to the Player's permissions within a Content_Lock, each search and opening returns exactly the entries that the case and date visibility and the permissions at that call permit. An entry without access authorisation contributes neither its content nor any metadata that reveals its existence, including counts, and no earlier result is reused. A permission change affects only later calls. An acquired record that was created while permitted is unchanged after a later loss of permission and keeps its original archive identity and context.

**Validates: Requirements 28.1, 28.13, 28.14, 28.15, 28.16**

### Property 46: Tip presentation does not reveal relevance

For any set of pending Tips and any two assignments of reliability (relevant, irrelevant, incorrect) to the same Tips, the Tip projection (content, order and any flags offered to the Player) is identical. The projection contains no relevance flag, truth indication or ranking, and processing a Tip, or delegating the processing order, deducts the defined investigation resources. The consequences of processing order apply only where the Mystery defines them.

**Validates: Requirements 76.13, 76.18, 76.19, 76.20**

### Property 47: Exceeding the same-instant bound aborts the instant atomically

For any set of pending events, any state and any step size, if processing the events of one instant would exceed the configured bound on events processed or trigger-chain depth, the bound is exceeded identically for every step size and every real-time schedule (it is counted in events), and the result is that the state equals the last consistent state before that instant began, every event that was pending then is still pending with unchanged executed markers, no effect of that instant is partially applied, a diagnostic names the instant, the bound and the events in the chain, and the clock does not advance beyond that instant. Repeating the processing from the same state aborts again in the same way. When the bound is not exceeded, processing is unaffected by it. The bound is read from technical configuration and not from content. For any valid content definition, any state and any two configured bounds such that the same-instant processing stays within both, the executed events, their order and the resulting state are identical under either bound. Content whose intended behaviour depends on the bound is rejected by the validator.

**Validates: Requirements 58.14, 58.15, 58.16, 58.17, 58.18**

### Property 48: Historical retrieval does not override knowledge, belief or disclosure

For any person, any past date and any dated objective history, a spoken answer about the past value is built from the person's knowledge, belief and Permitted_Narrative_Information, and not from the objective value valid at that date. Where the person's recollection, mistaken observation or authored lie differs from the objective value, the delivered answer asserts the person's own entry with its assertion mode and not the objective value. The objective value is delivered only where the person knows it correctly and may disclose it. For any two histories that differ only in objective values the person does not know, the answers are identical. Objective as-of retrieval remains correct for records, archive documents and authored observations (Property 37). Owner decision 2027-01-01 (R11.13, R11.14): a statement about the past keeps apart the time when the described fact or activity applied, the time when the person acquired the information and the time when the person made the statement, and a historical question resolves against the person's established knowledge and beliefs about the requested period, with uncertainty and provenance preserved and no authored topic per date. The resident's ordinary past activity follows the same rule: it is what the person's stored history and knowledge hold (planned, actual and remembered activity are distinct) and it is the same on every repetition, question order and reload (R55.12).

**Validates: Requirements 11.8, 11.12, 38.9, 55.11**

### Property 49: Perceived evidence and authorised changes of account

For any person with authored Permitted_Narrative_Information, any acquired records, statements and events, any sequence of acquisitions, presentations (to that person and to others), notes, claims and questions, and any mood, trust and cooperation level: (a) evidence that was acquired but not presented to the person never changes what the person says, and neither does a presentation to another person, a note, a claim of the Player or a quotation of the Player's own words; (b) a change of account, a partial admission or a confession is given only by an entry whose own authored condition, a member of the closed condition language (specified evidence presented to that person, the person's own recorded statement presented to that person, an authorised event, a statement made, in explicit conjunctions and alternatives), is satisfied. A record satisfies a condition only if it was made from the named source and preserved what the condition names, judged by the coverage that the record fixed when it was acquired and never by comparing text or reading the current source. The result never depends on the number of records, presentations or repetitions, and the language has no count, threshold, score, negation or cooperation input, so several weak items never satisfy what one decisive record does; (c) an earlier account, or one specific withholding entry, is replaced only by an entry that names it as `replaces` (same person and topic) while that entry's own condition is satisfied: only the named entry stops applying, every other withholding of the topic still applies, and a prior statement is optional. Two applicable replacements of one entry that contradict each other fail closed whatever the order of the entries. A condition that cannot be evaluated never opens a disclosing entry; (d) the earlier statement, its transcript and the objective facts stay as they were: a statement that a new account replaces is superseded only if it was actually recorded, it remains a historical fact, and nothing is invented for an account that was never spoken; (e) a confession is a recorded statement: it alters no objective fact and no knowledge or belief, does not change cooperation, does not conclude the Case or unlock the solution, and a character with no confession entry never confesses.

**Validates: Requirements 9.4, 9.12, 39.3, 39.4, 39.5, 39.6, 39.7**

## Error Handling

| Failure | Handling | Source |
| --- | --- | --- |
| Invalid or unauthorised command | `Rejected` result with a non-spoiling Swedish message, state unchanged, developer diagnostic with ids | R16.3, R8.4, R79.5 |
| Local provider unavailable, timed out or malformed | Recoverable state in the interview, no fabricated answer, no cloud fallback | R36.3, R41.3 |
| Semantic validation fails | Bounded retry, clarification question, authored or deterministic fragment or neutral permitted response | R40.3 |
| Stale completion after restore or context change | Discard silently, log a developer diagnostic, no effect on state or statements. If only the context version changed and the interview is otherwise unchanged, re-validate first and apply only on success | R40.10 to R40.12, R41.4, R41.7, R48.5 |
| Inconsistent save: assignment with missing or invalid references | Load is unsuccessful, previous good state stays recoverable, clear diagnostic, no partial state presented | R48.6 |
| Valid assignment whose colleague or resource is unavailable after restore | State transition to unable to proceed with a non-spoiling reason, load succeeds, assignment kept | R29.11 |
| Same-instant event processing exceeds the runtime bound | Abort the instant atomically, restore the last consistent state, keep events pending, diagnostic with instant, bound and event ids, clock held at that instant, recoverable Swedish error without protected truth | R58.14 to R58.16 |
| Same-instant trigger cycle or unsatisfiable ordering in content | Content error at validation naming the events | R58.12, R58.13 |
| Generator version incompatible with a realised element or supported save | Reject the application of the newer version before the transition commits, nothing committed. The supported save stays loadable with its locked generator version | R54.11 |
| Locked generator version cannot be resolved when permitted in-case generation is needed | Report the problem, do not substitute another generator version, no visitor is generated | R22.1, R22.4, R54.9 |
| Conflicting simultaneous events without declared order | Content error at validation | R58.6 |
| Archive request without current authorisation | Return no record and no revealing metadata | R28.15 |
| Package with unsupported capability, missing, conflicting or cyclic dependency | Case cannot start, clear error, nothing omitted | R17.3, R17.4 |
| Required evidence image or interior missing | Prevent play, no substitution | R21.5 |
| Missing or unsupported content revision for a save | Report, no substitution | R22.4 |
| Interrupted write | Previous snapshot stays valid, report failure | R48.1 |
| Save with missing media or metadata | Report problem, not a successful load | R48.2 |
| Transition validation failure or interruption | Last valid career stays, content-conflict diagnostic, no commit | R48.3, R50.5, R51.4 |
| Deadline reached | Case closed by police chief, player offered accepted failure or restore, no solution | R33.6, R32.4 |
| Hidden information in errors | Player messages built from non-spoiling templates. Developer diagnostics containing protected truth are a separate channel and never shown to the Player | R8.4, R79.5 |

Error codes are English identifiers. Player-facing texts are Swedish (R8). Diagnostics carry request, Case, event and entity identifiers.

## Testing Strategy

Property-based testing is appropriate for this feature's engine-independent logic: validators, resolvers, scheduler, clock, evaluator, persistence round trips, generation stability and dialogue gating with a scripted provider. It is not appropriate for Godot rendering and layout, asset quality, real-model naturalness, performance targets or playtests. Those use example-based tests, integration checks and manual review.

### Test layers

| Layer | Content | Technique | Milestones |
| --- | --- | --- | --- |
| Core unit and property tests | Properties 1 to 49 (Core, Application, Content, Persistence, Simulation) | One .NET test framework plus one existing property-testing library, no custom PBT engine | M01 onward |
| Synthetic fixtures | Two independent small content definitions, small worlds without rendering, injectable `IClock`, `IRandomContext`, `ScriptedDialogueProvider` | Example and property tests | M01 onward (R79.1) |
| Integration fixture sequence | Start, save, install extension, reload or retry, conclude, transition, resolve reservation, verify records (TA §15.2) | Example tests | M03, M13 (R79.2) |
| Failure injection | Incompatible versions, missing references, invalid data, failed transition writes, recovery | Example tests plus Property 21 | M01, M03, M12 (R79.3) |
| Architecture test | `Core` and `Application` have no reference to Godot, SQLite or provider assemblies | Smoke test over assembly references | M00 onward |
| Real-model evaluation | Reviewed Swedish corpus covering the groups in R43.2, measuring false disclosure and excessive refusal, latency and hardware use | Separate suite, not part of the fast run, a finite suite is not proof | M02 (R43), M10, M12 |
| Godot integration | Identity binding survives load and unload, Journal and interaction flows, import round trip | Example tests, snapshot tests of UI where useful | M04, M06 |
| Deployment and CI | Desktop export and startup, save and load smoke, runtime discovery and setup, one fast command (build, core tests, content validation) with real-model and integration suites separable | Smoke tests and CI workflow, automated as capabilities mature (TA §§15.4, 15.5) | M00-W04, M12-W04 |
| Performance | Combined frame time, local inference latency, memory | Measured runs, no fabricated results | M00-W04, M02, M04, M06, M08, M10, M12 |
| Playtests and review | Blind Swedish playtests across generated backgrounds, success, incomplete and failure paths | Manual, Owner review | M06, M09, M12 |
| Release checks | Deadline closure, single interviewee, save and restore, update isolation, no outbound non-local AI traffic, licence documentation | Example tests and manual checklist | M12 (R74) |

### Property test configuration

- Run a minimum of 100 iterations per property test.
- Implement each correctness property with a single property-based test.
- Tag each test with a comment of the form `Feature: stadens-fall, Property {number}: {property title}`.
- Generators produce small synthetic worlds, content graphs, command sequences, event sets, time partitions and scripted provider outputs. Failure injection uses a deterministic fault schedule.
- Property tests run without Godot, a real model or the network, with injected clock and random contexts. Seeds of failing runs are printed so they can be replayed (R79.6: no claim of bit-identical replay of rendering, physics or model output).

### Unit and example tests

Additional example and conformance tests from this revision:

- **Awaited-response time conformance template (OD-14a).** A parameterised test over `IAwaitedResponseTimePolicy`. For any candidate policy among A to E and any two latency schedules for the same Player trace, no deadline crossing, lost opportunity or scheduled consequence differs, time stays continuous and activity-dependent, reading and typing speed are not penalised, and a slower-responding hardware profile never leaves the Player worse off than a faster one (R57.10, C-18). The template ships without a policy and is activated when the Owner resolves OD-14a. No test assumes a frozen or wall-clock clock during an awaited response (R57.11).
- **Old save with newer generator.** A fixture applies a newer generator version to an old save and checks the compatibility table: compatible versions leave realised elements unchanged, an incompatible version is rejected before commit, the old save stays loadable, and permitted in-case visitor generation runs under the locked generator version through `IGeneratorResolver` (R54.12, verified at M03-GATE).
- **Same-instant chain protection.** Example fixtures for a statically detectable trigger cycle (rejected at validation with the cycle named), a runtime-only chain that exceeds the bound (atomic abort, events still pending, clock held, Swedish error shown, save loadable), and the same chain under different step sizes (R58.13 to R58.16, Property 47).
- **Dialogue about a past value.** A fixture with a witness whose recollection differs from the objective dated value, and one with an authored lie, checks that the answer follows the witness's entries (R11.12, Property 48).
- **Assignment restore fixtures.** Pending, in-progress, completed, past-due, post-closure and unavailable-colleague cases (R29.7 to R29.11).
- **Archive permission walk-through.** Search, lose permission, search again, regain, with an acquired record kept throughout (R28.13 to R28.16).
- **Rate configuration.** Examples that the validator rejects a rate table where a careful activity is not slower than travel (R57.3).

Unit tests cover specific examples and conditions that properties do not enumerate well: the wording of non-spoiling rejection messages, the M03 integration scenario steps, the two housing fallbacks with real or representative fixtures, the age-consistency case, a fixture without an earlier closure condition remaining open until its own deadline (R33.5), police-chief closure in a supporting fixture, the 3D slice loop, and the presence of exactly one `[Mxx-GATE]` entry per milestone in the task list (R3.3).

### Milestone gates

Each milestone gate task verifies its Appendix A conditions, includes regression suites of earlier achieved milestones (R15.4) and records evidence, limitations and the required Owner approval. A gate is not passed by stubs, placeholders, theoretical designs or a mocked provider alone (R3.7). Passing a gate never authorises a commit or publication (R1).

## Risks and Open Items

Risks RK-01 to RK-14 and their mitigations are in Appendix E of the requirements. This design addresses them as follows.

| Risk | Design response |
| --- | --- |
| RK-01 semantically wrong dialogue | Game_Core chooses the meaning, semantic validator, constrained wording for critical facts, M02-GATE before production |
| RK-02 rendering and inference compete | Bounded job queue, combined measurements at M04, M06, M08, M10, M12 |
| RK-03 generated residents change | Realised state persisted, scoped random contexts, Property 22 |
| RK-04 revision retention | Content-addressed immutable store per supported save, decision before M12-W06 (OD-19) |
| RK-05 later Case unsolvable | Guaranteed-source validation across permitted outcomes (R28.11), allowed-consequence fixtures |
| RK-06 stale results | Session token and context version, Property 17 |
| RK-07 interrupted save or transition | Prepare, validate, commit, Property 21 |
| RK-08 hidden information leaks | Projection builders per viewer, filter before retrieval, separate diagnostics, Property 12 |
| RK-09 art volume | Reference scene, modular kit, bounded initial area, M04-GATE |
| RK-10 speech quality | Separate gate M10, early spike, release-profile decision (OD-17) |
| RK-11 M14 scope creep | Pull forward only story-required capabilities |
| RK-12 flaky real-model tests | Real-model suite separate from the fast run, semantic expectations |
| RK-13 licences | Licence register before bundling (OD-30) |
| RK-14 limited assistant capacity | Small tasks, one authoritative task location (R6) |

### Decisions needed from the Owner

No open decision is resolved by this design. The following are the decisions that gate the earliest work and are listed for visibility only:

- OD-01 Kiro co-author identity, before the first authorised commit.
- OD-02 and C-05 baseline status of Draft and Proposed documents, at M00-W05.
- OD-03 Godot and .NET versions, language and primary platform, at M00-W02.
- OD-04 save storage and OD-06 large binary policy, at M00-W03 and before M04-W02.
- OD-07 and OD-08 local model approach and performance staging, at M02-W01 and M02-GATE.
- OD-05, OD-15 and OD-21a (campaign sequence ownership) at M01-W02.

### Notes for the Owner

These are observations from this design pass, not decisions.

1. **Archive availability and the lock (R28.7, R28.10).** The design places the resolved archive set inside the `ContentLock`. A new career that starts Case 1 with a package already installed therefore sees an explicitly permitted historical file, while a career that began earlier does not. This follows R28.6 to R28.10 as written. No conflict was found.
2. **Submission as a list.** `Submission` carries a list of suspects so that the types do not preclude several culpable persons (R31.8). The behaviour is not claimed before OD-28 is decided.
3. **C-12 resolved.** Interiors may be created for investigation needs, ambience, ordinary activities and anticipated reuse. Other buildings may stay exterior-only, and irrelevance to the current investigation alone does not prevent an accessible interior (R71.3). Roadmap wording for M08-W02 remains the Owner's to align.
4. **C-15 resolved: stored age versus derived age.** R65.9 says the Game_Core stores the Player's chosen age and the other Semantic_Attributes as independent values. PG §6.1 says age is derived from birth information and the current date, and RM M03-W04 and M13-W04 require the Player's age to advance with the fictional calendar and be correct after restoring an earlier save. A stored static age cannot meet both. The design stores birth information and derives age (D15), and treats the chosen age at creation as an input. The Owner resolved this: age is derived from birth information for all persons, and a chosen Player age sets the birth information.
5. **C-16 resolved: generation during an active Case.** TA §9 says generation should not run opportunistically as a side effect of displaying a scene or asking a question. PG §4.1, WM §6.4, R56.1 and RM M05-W03 allow bounded temporary visitors to be generated during an active Case. R54.6 forbids generation only as a side effect of rendering, area entry or an interview. The design reconciles these by allowing generation only through scheduler-driven events under the Case's lock (D7, Property 32). The Owner resolved this: scheduler-driven bounded visitor generation under the active Content_Lock is separate from integrating new-version content or characters, which happens only at the between-case transition and never in an active Case or its backups (R52.6).
6. **C-17 resolved: submission evaluates the selection only.** DM §10.3 and RM M06-W06 describe a submission of a selected suspect and supporting evidence. ID §11.3 proposes that the prosecutor evaluates the selected support in the context of the complete acquired record. The Owner resolved this: the evaluator receives only the submitted suspect(s) and selected records (section 8, Property 11). Only the player-facing selection interface remains open (OD-10, M06-W06).
7. **Open decisions unchanged.** This revision resolved none of OD-01 to OD-36 or OD-14a. Godot is the selected engine direction. The Godot 4 series, the .NET-enabled editor, C#, JSON, SQLite, the Ollama candidate, and Blender and glTF remain proposals, and no Case 1 story, start date or year is defined.
8. **OD-14a stays open (Owner decision on alternatives).** Section 3 now lists alternatives A to E behind `IAwaitedResponseTimePolicy`. E assigns a simulated conversational duration independently of inference latency. The M05-W01 prototype compares every viable alternative, and none may disadvantage a Player solely because of slower hardware (R57.9 to R57.11, C-18). The design chooses none, and Property 15 and Property 40 cover only technical waiting and background work. No question remains.
9. **C-19 resolved (Owner approved).** The generator version is in every `ContentLock` and in the provenance of every procedurally generated element. Fully authored elements carry no artificial generator provenance. A supported Case, save or backup reaches its locked generator version through `IGeneratorResolver` (section 14), and installing a newer generator does not invalidate a supported save (Property 44). Which mechanism is used (versioned implementations, a declared compatibility mapping or both) and the compatibility table are decided at M03-W03 with Owner approval and verified at M03-GATE. That decision is scheduled and not open here.
10. **C-20 and OD-09, counter-evidence.** The evaluator applies author-defined counter-evidence relations to submitted records only (section 8, Property 38). This design fixes only the contract. OD-09 is decided (Owner, 2026-12-30, task 2.27): strength, combinations and `Weaken` versus `Defeat` are represented as in section 8 and docs/decisions/OD-09-evidence-sufficiency.md.
11. **R29.11 versus R48.6 resolved.** A valid assignment with an unavailable colleague or resource transitions to unable to proceed and the load succeeds. A save with missing or invalid references is an unsuccessful load that keeps the previous good state and reports a diagnostic. The two are distinguished by reference integrity (section 6, section 12, Property 43).
12. **R57.3 confirmed.** Careful activities use a strictly lower rate than travel and search. Equal rates are rejected by the validator (Property 16).
13. **Tip triage (OD-35).** Section 17 and Property 46 constrain the projection (no relevance flag, ranking or reliability-dependent order) and leave the mechanism open. The alternatives named there are examples and not a recommendation.
14. **Event-chain protection is now covered by requirements (R58.12 to R58.16).** The earlier question about a design-only chain bound is withdrawn. Static detection of cycles is in Property 34, and the runtime bound with atomic abort is Property 47. The bound question is resolved in principle (R58.17, R58.18, OD-37): the limits (events per instant and chain depth) are technical configuration values and not gameplay restrictions, content must not depend on them, and changing them must not alter outcomes of valid content within both bounds (Property 47). Only the numeric values remain, and M05-W02 sets them from testing and measurement with Owner approval.
15. **Reading of R11.12 and R55.11.** Objective as-of retrieval serves world state and records, and dialogue uses `KnowledgeState`, `BeliefState` and PNI (section 2a, Properties 37 and 48). No conflict was found.
16. **Ordering rule restated (R58.5).** Dependencies outrank priority, and the order is a layered procedure and not a single sort key (section 4, Property 39). Property 39 requires invariance under insertion, enumeration and load order, and not under changes to the persisted tie-break values.

### Property mapping for this revision

| Property | Change | New or related properties |
| --- | --- | --- |
| 1 | Includes delivered authored lies, adds R9.9 | 41 |
| 3 | Generalised to reference, identity and generation-permission faults | 34, 36 |
| 6 | Adds content lock and preserved dated states | 37 |
| 7 | Adds the missing start or deadline case (R20.2) | none |
| 11 | Restricted to selections without counter-evidence | 38 |
| 12 | Allows truthful information from legitimate channels | none |
| 13 | Adds R29.6 | 43 |
| 14 | Adds step and save invariance, exactly-once effects. Ordering moved out. Holds for instants that are not aborted | 39, 47 |
| 15 | Technical waiting adds no game time, latency independent | 40 |
| 16 | Strictly lower rate for careful activities, validator rejection | none |
| 17 | Context-version difference only permits re-validation and never acceptance. Reconciled with section 10 | 42 |
| 18 | Adds PNI validation (R40.9) | none |
| 19 | Disclosure follows knowledge, belief and PNI, including authored lies | 41 |
| 26 | Adds dated attribute history | 37 |
| 34 | Generalised to scenario and world-semantic faults. Adds ordering-constraint conflicts and static same-instant cycles. Runtime bound moved to Property 47 | 3, 36, 47 |
| 37 | Current state is `AsOf(now)` and not the latest entry. Scope limited to objective state | 48 |
| 38 | Restated over information items and relations, net effect non-positive, mixed records allowed | none |
| 39 | Layered order with dependencies above priority. Invariance under arbitrary orders only | none |
| 42 | Stamp match is eligibility. Acceptance needs semantic and authorisation validation | none |
| 43 | Distinguishes consistent unavailable resource from inconsistent save | none |
| 44 | Generator version in every lock and in procedural provenance. Locked version stays accessible. Newer generator never invalidates a supported save | none |
| 36 to 48 | New (36 package and version validity, 37 dated values, 38 counter-evidence, 39 simultaneous ordering, 40 background processing, 41 authored lies, 42 delayed responses, 43 assignment restore, 44 generator version isolation, 45 archive access time, 46 Tip presentation, 47 same-instant bound and atomic abort, 48 historical retrieval does not override knowledge, belief or disclosure) | |
| 2, 4, 5, 8, 9, 10, 20 to 25, 27 to 33, 35 | Unchanged | |
