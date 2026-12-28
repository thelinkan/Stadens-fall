# Stadens fall — Content Format

**Status:** Draft for review  
**Scope:** Organisation, identity, references, compatibility, distribution and validation of authored town, mystery and asset content.

This document refines [Game Design](game-design.md), [Domain Model](domain-model.md), [World Model](world-model.md), [Procedural Generation](procedural-generation.md), [Investigation Design](investigation-design.md) and [AI Design](ai-design.md).

Its purpose is to establish a durable content contract between the game engine, the authored town, individually released mysteries, reusable assets and persistent player careers. It describes the intended responsibilities and compatibility rules, not a complete implementation-ready schema.

Requirements follow the established game design. Items marked **proposed** are recommended technical directions to be refined during specification and prototyping. **Open** items are not yet fixed. All examples use illustrative identifiers, dates and package names; they do not establish canonical scenario content.

---

## 1. Design objectives

1. The game executable provides the engine and supported gameplay capabilities. It must not contain the complete town definition or hardcoded implementations of individual mysteries.
2. The town has its own separately distributed definition. Each mystery has its own separately distributed definition.
3. Reusable assets, catalogues and generation rules can expand independently of individual mysteries, subject to declared compatibility requirements.
4. Content refers to persistent, stable identities rather than display names, filenames or transient scene objects.
5. The installed content revision is distinct from the historical date at which a mystery takes place.
6. Starting an early mystery with later compatible content installed makes the historically applicable town available without revealing later mystery facts.
7. Installing new content does not modify an active investigation, including its saved states and preserved case-start backup.
8. The next chronological investigation may incorporate compatible missing content without regenerating valid established residents, possessions, interiors and histories.
9. Authored facts, ordinary generation permissions, realised world state, acquired evidence and player conclusions have separate responsibilities.
10. Content must be validated before it is used. Missing required data or incompatible versions must not silently alter a mystery's solution.
11. The format should support source control, maintainable authoring and gradual development of creation tools. It must not require a fully developed graphical scenario editor for the first case.

The long-term goal is to create additional mysteries primarily through data, assets and reusable gameplay capabilities rather than by adding custom engine code for each clue, witness or building.

---

## 2. Content architecture and ownership

### 2.1 Logical components

| Component | Responsibility |
| --- | --- |
| Game engine | World simulation, loading and validation, interaction rules, investigation mechanics, AI integration, save handling, rendering and supported condition/action capabilities. |
| Town definition | Shared geographical structure, addresses, premises, historical availability, recurring authored people, enduring relationships and historical world events. |
| Town extensions | Additions or controlled revisions to the shared town definition, such as a new district, a previously unmodelled interior or an additional authored household. |
| Individual mystery | Case start and deadline dates (case order is owned by the campaign sequence, Owner decision OD-21a, 2026-12-22), authored solution and events, relevant characters and knowledge, evidence, optional authored historical police files, scenario constraints, resources and outcome rules. |
| Shared catalogues and generation rules | Names, profiles, reusable templates, ordinary contents, appearance options, vehicles, clothing and compatible generation constraints. |
| Asset content | Models, textures, materials, scenes, animation, audio, images, documents and other presentation resources. |
| Player career/save data | Realised generated instances, historical progression, outcomes and actual archived records of played cases, valid persistent changes and active investigation state. |

These are logical ownership boundaries, not a mandatory number of files or installable packages.

A single logical town definition may consist of several source files and versioned extensions. To begin with, the first town release could be one relatively small definition. Later releases should not require all city content to be rewritten or duplicated in every mystery package.

A released mystery may depend on particular town and asset packages. It may also be distributed alongside a new town extension, but the mystery's definition and the extension's shared geographical content remain distinct. This enables earlier cases to expose an already existing street that was first modelled during development of a later mystery.

### 2.2 Authority over facts

A definition has a clear owner for the facts it introduces. Different content files may refer to those facts, but must not silently maintain competing authoritative copies.

Examples:

- The town definition owns the identity and location of an established hotel.
- The hotel room layout may refer to an interior template and asset scenes.
- An individual mystery defines a relevant booking, visitor, observation or piece of evidence.
- A realised career records ordinary generated hotel stays and persistent outcomes.
- The investigation records a copy of the hotel register only if acquired through gameplay.

If a later mystery involves an existing authored resident, the case references that person's established identity rather than creating a duplicate character. It can define the relevant involvement, knowledge and actions for that case, subject to the person's history and shared attributes.

If a new case introduces a character who remains in the town after the investigation, that person continues under the same identity. The content ownership strategy must make that identity and applicable historical background available to subsequent cases. Case involvement is not a permanent person type.

An authored historical event introduced with a mystery may affect subsequent shared world history. Its durable consequences must have an explicit representation accessible to subsequent world transitions. Avoid duplicating contradictory versions of that event in multiple packages.

### 2.3 Content is not saved state

Authored definitions describe permitted initial conditions, fixed historical facts, templates and behaviour rules. They must not be modified by a player's ordinary actions.

A generated family, the current locations of its possessions, a completed interview, a collected evidence item or the result of a previous investigation belongs to the appropriate career or active-case state.

The engine resolves content definitions and persistent state together. It must not write a particular player's generated population back into the distributed town definition.

---

## 3. Proposed source format and distribution format

### 3.1 Source representation

**Proposed:** use UTF-8 JSON as the initial canonical machine-readable representation for structured content definitions and package manifests, with a formal schema and additional semantic validation.

Reasons:

- Explicit, predictable handling of structured values, types and references.
- Straightforward use in source control and automated tests.
- Relatively simple integration with Godot and external authoring tools.
- Readable and editable by developers and AI coding assistants.
- No need to introduce an unrestricted scenario scripting language.

A collection of smaller, logically organised JSON files is preferable to a very large monolithic file. Use stable ordering and consistent formatting where practical to make changes reviewable in Git.

The source structure may contain long Swedish text, either as inline values or as references to separate UTF-8 text resources. Photographs, recordings, complex documents, meshes and other large binary resources are separate assets.

The game is Swedish-only. English names for schema fields, identifiers, developer documentation and diagnostics are appropriate. Player-facing text, names, records and dialogue content are Swedish. A translation system is not required merely to support separate text resources.

The detailed schema and toolchain must be established through technical specifications. YAML or an alternative human-friendly editor representation could be considered if justified, but avoid maintaining multiple independently editable canonical definitions for the same facts.

### 3.2 Source versus released package

**Proposed:** support ordinary directories of validated files during early development. Introduce a packaging process when needed for distribution and compatibility management.

A released content package contains or identifies:

- Its manifest.
- Structured definitions.
- Referenced content resources and asset mappings, or declared dependencies providing them.
- Schema and compatibility information.
- Appropriate integrity information.

The distributed representation may remain a directory or be compiled into an archive or other game-readable form. The exact container format, file extensions, compression and asset import strategy are open.

There is no requirement that an exported town package be a single JSON file. The logical town definition remains separate from the executable and separately versioned even when its physical representation consists of several files.

### 3.3 Data-defined behaviour

A mystery should select and configure gameplay capabilities implemented by the engine. Examples include an authorized access request, a scheduled weather change, a witness disclosure condition, a request to a specialist or a defined loss of evidence.

**Proposed:** use a constrained, typed set of conditions, triggers and effects rather than arbitrary executable code in content. Each supported behaviour has defined semantics, parameters and validation rules.

An exceptionally new investigation mechanic may require a new executable capability. The new mystery declares that requirement instead of relying on the engine to ignore an unsupported instruction.

This does not prohibit ordinary Godot scripts in the game's own trusted engine and presentation assets. The content contract must distinguish trusted program code from scenario data, especially if third-party authoring is later supported.

---

## 4. Package types and manifests

### 4.1 Package types

**Proposed:** support these logical package categories, allowing simpler packaging initially where appropriate.

| Type | Typical contents |
| --- | --- |
| Town base | Initial town structure, enduring shared definitions, identifiers and historical baseline. |
| Town extension | Additional blocks, new interiors, shared residents, additional premises and dated changes. |
| Mystery | One investigation's definition, chronology, protected facts, scenario-specific data, optional authored historical police archive records and dependencies. |
| Catalogue | Generation data and templates, clothing, appearance, furniture, vehicles and other selection metadata. |
| Asset bundle | Presentation resources and mappings required by other packages. |

The separation between catalogue and asset bundle is logical. For example, a clothing catalogue entry describes semantic characteristics and permissible combinations, while assets provide the appearance of the garment. They may be delivered together.

A mystery should not need a private duplicate of an ordinary shared building model merely to reuse it. Unique case resources, such as a particular authored document or required scene-specific object, may be distributed with the case or in an accompanying dependency.

### 4.2 Manifest responsibilities

Each distributable content package must provide sufficient metadata to determine its identity, version, requirements and compatibility before gameplay begins.

**Proposed** conceptual manifest fields:

| Field | Purpose |
| --- | --- |
| Package ID | Stable identity of the package, independent of display name or filename. |
| Package type | Which ownership and validation rules apply. |
| Package revision | Identifies a specific published content revision. |
| Schema version | Version of the definition/manifest format interpreted by the engine. |
| Engine compatibility | Minimum supported engine version or equivalent compatibility requirement. |
| Required capabilities | Features the engine must support for the content to function. |
| Dependencies | Other package identities and acceptable revisions or compatibility constraints. |
| Entry points | Definition roots and references to other resources within the package. |
| Content integrity | Information sufficient to detect incomplete, corrupted or unexpectedly modified packages. |
| Public metadata | Swedish player-facing title or descriptive text when applicable, without hidden case information. |

Compatibility and integrity metadata must be verifiable by the loader. The exact version syntax, hashes, signatures and manifest schema are open technical decisions.

Example of a minimal illustrative mystery manifest, not an approved schema:

```json
{
  "package_id": "stadens-fall.case.004",
  "package_type": "mystery",
  "revision": 1,
  "backward_compatible_since": 1,
  "schema_version": 1,
  "engine": { "min_version": "0.4.0" },
  "required_capabilities": [
    "investigation.interview",
    "investigation.evidence_collection",
    "world.case_transition"
  ],
  "dependencies": [
    {
      "package": "stadens-fall.town.base",
      "min_revision": 1
    },
    {
      "package": "stadens-fall.town.extension.002",
      "min_revision": 1
    }
  ],
  "entry_points": {
    "mystery": "case.json"
  }
}
```

(Owner decision OD-05, 2026-12-22: the revision members above follow [Content Contracts](content-contracts.md) §2 and §4, with integer revisions and `backward_compatible_since`. The example is still illustrative.) The version numbers, capabilities and package identifiers are placeholders. Real compatibility declarations must specify the supported ranges or other acceptance rules required by the adopted version policy. A simple minimum version must not be interpreted as a guarantee that every future revision is compatible.

### 4.3 Dependency resolution

Before initialising a new case, the loader should resolve a coherent set of compatible content revisions. It must identify missing dependencies, conflicting requirements, duplicate definitions and unsupported engine capabilities.

Required content must be available. Optional content may enhance ambience only where the mystery remains valid without it.

**Proposed:** require an acyclic package dependency graph or another explicitly validated resolution mechanism. Distinguish a package-level dependency from domain relationships: people may have reciprocal relationships, but this does not justify unresolvable loading of their packages.

Do not rely on arbitrary filesystem traversal or the order in which the user installed packages to resolve competing definitions.

---

## 5. Stable identity and references

### 5.1 Identifier rules

Stable identifiers are required for persistent or referencable entities, including:

- Packages, mysteries and authored events.
- Locations, plots, buildings, entrances, premises and rooms.
- People, households, organisations and their relationships.
- Templates, catalogue entries and resources.
- Individual objects, vehicles, garments and relevant possessions.
- Propositions, observations, statements, evidence sources and other authored investigative information.
- Rules, protected constraints and relevant case-specific operations.

An identifier must remain the same when a person changes name, age, residence or role; when a building receives a new interior; or when the source definition moves to another file.

**Proposed:** use stable, namespaced authored identifiers and a separate collision-safe identity scheme for career-specific instances. Identifiers may be human-readable in source where useful, but must not be derived afresh from display names or source paths.

A person called Anna Andersson is not identified solely by that name. Two similar buildings created from one template do not share an individual location identifier. A model identifier does not identify a particular individual vehicle or coat.

Generated identities are created once and preserved in the career. An authored character is not silently assigned an existing generated person's identifier to satisfy a reservation.

### 5.2 References and validation

Every meaningful cross-reference must resolve to the intended type of entity in the selected content set or the appropriate runtime scope.

**Proposed:** express cross-references as explicit stable IDs, with a target type wherever needed for validation. For example, an interior definition may refer to an existing building; a case's witness information may refer to an existing person and an event or proposition.

Do not rely on:

- Human-readable names or street addresses as sole keys.
- Positions in arrays or alphabetical order.
- Temporary Godot node paths as domain identities.
- Relative file paths as persistent object identities.
- Asset filenames as canonical references to people or world objects.

File paths may legitimately identify resources inside a package's manifest or asset mapping. They do not replace stable domain identity.

The engine and validation tools must reject or explicitly resolve missing, ambiguous or incorrectly typed references. Optional absent references must be distinguishable from broken required references.

### 5.3 Revisions and ownership

Stable identity does not mean that every property is immutable forever. Historical changes, asset improvements and approved corrections can be represented by content revisions or dated events under the relevant rules.

A changed definition must not assign the identity to a different person, object or location. Do not recycle old IDs for unrelated content.

**Proposed:** retain stable mappings or explicit migrations when a representation or source schema changes. An engineering migration to a new identifier scheme must preserve existing save and evidence references or be declared incompatible; it must not silently lose them.

---

## 6. Town definitions and historical availability

### 6.1 Shared town data

The town definition should be able to describe:

- Town areas, streets, public spaces and off-map connections.
- Plots, structures, addresses, entrances and spatial relationships.
- Accessible interiors, their layouts and relevant physical anchors.
- Premises, businesses, institutions, occupancy and ordinary capacity.
- Shared authored residents, households, jobs, relationships and life events.
- Historical construction, demolition, opening, closure, movement and change of use.
- Ordinary world objects and relevant persistent authored belongings.
- Reservations, generation permissions and protected spatial or historical conditions.
- References to reusable assets, templates, environmental variants and travel connections.

The template, an individual building, its historical residents and the model used to render it are distinct. A later extension adding an interior to an existing building must refer to the existing building rather than introduce it as a new one.

Not every logical place needs a rendered interior. The definition of a person's residence or workplace can be valid before its interior is modelled.

### 6.2 Historical validity is not package publication

The definitions must distinguish when a package becomes available to the installation and when an entity exists or a particular attribute applies within the fictional chronology.

**Proposed:** support explicit historical validity intervals and dated events. A validity interval may have an open start or end where appropriate. Exact boundaries, time-zone handling, timestamp precision and date-only events need a consistent engine-wide policy.

For example, a hotel already present at the date of the first case may receive a modelled interior in a much later release. The newly available interior may appear in an early mystery when its historical state and case restrictions permit.

A resident who moves into town at a later date is not present earlier simply because their definition is installed. Similarly, a workplace, dwelling layout or vehicle model with a later historical introduction must not appear prematurely.

The loader may use future installed definitions to enforce harmless reservations or evaluate compatibility; future facts must not appear in the player's accessible knowledge, case material or dialogue context before they become applicable.

### 6.3 Additions and legitimate changes

Town extensions can add new definitions and extend existing ones. They can also describe dated changes to the historical state.

**Proposed:** support explicit operations or typed definition extensions with well-defined merge rules, rather than a generic last-file-wins override mechanism.

Examples:

- Add a street that existed at the historical start of the career.
- Add an interior representation for a known building.
- Define a business that opens at a specified historical date.
- Add a resident whose arrival occurs between two cases.
- Define a dated renovation that changes a building's layout.
- Add a reservation for an authored resident's future tenancy.

Changes may interact with already realised generated state. The resulting world transition must follow [Procedural Generation](procedural-generation.md), including preserving existing identities and historical records and resolving conflicts through legitimate historical changes.

If a new definition contradicts established authored or realised history or has no compatible resolution, validation must fail. An arbitrary overwrite is not a legitimate historical event. Validate authored history and occupancy requirements against supported prior careers with and without the new content preinstalled. A required dwelling change follows the relocation/departure policy in Procedural Generation §10.2. Do not publish a case requiring retroactive contradiction of an earlier observed tenancy.

---

## 7. Mystery definitions

### 7.1 Identity and chronology

Each mystery is a separately identifiable content definition with its own supported version and dependencies.

The definition includes at least:

- Stable mystery ID.
- Swedish title and player-facing initial description.
- Required historical starting date/time and required latest completion deadline (absolute fictional date/time or equivalent unambiguous representation). The case order is **not** a mystery field: it is the position in the campaign sequence (Owner decision OD-21a, 2026-12-22; see [Content Contracts](content-contracts.md) §8).
- Case type and opening conditions.
- Dependencies on engine capabilities and shared content.
- Required historical state and permitted consequences from prior cases.
- Scenario-specific resources, restrictions and initial conditions.

The career progresses through the defined chronological sequence, starting with the first mystery. The next mystery cannot be selected until the current investigation is successfully concluded or its failure is accepted.

**Decided (Owner decision OD-21a, 2026-12-22):** one official campaign sequence, a separately versioned `campaign` package, declares the canonical ordered case identities, validated against the start and deadline dates in individual mystery metadata. This prevents file naming, installation order or ambiguous equal dates from determining progression. The sequence may be extended in future content releases.

The source of the official sequence should have clear ownership. Do not maintain incompatible order lists in several packages.

Each mystery must define a latest completion deadline strictly after its start. The next mystery's authored start must be strictly later than its predecessor's latest deadline. Allow a credible author-defined margin; no global minimum margin is mandated. The authoring and loading validators must reject missing or invalid deadlines, equal boundaries or overlapping consecutive investigation windows, even if a particular player finished early.

The deadline is enforced in game time as defined by Investigation Design §10. A closed or successful case may advance only when concluded or its failure accepted; use the next authored start, never silently rewind the career. Validate newly released successors against all supported predecessor revisions (including saved active cases and start backups). Corrections cannot silently alter a locked active case's deadline to manufacture compatibility.

### 7.2 Authored facts, events and knowledge

A case definition represents the controlled mystery truth and required conditions, independently of what the player knows.

It should be able to define or reference:

- Fixed historical events and participants.
- Relevant actual and claimed times and locations.
- Objective facts and propositions with their intended meanings.
- Relevant persons, case roles and ordinary or protected surroundings.
- Individual observations, knowledge, belief, uncertainty and intentional withholding.
- Relevant statements, lies, mistakes and allowed disclosure conditions.
- Information that may spread and the rules or events by which it can spread.

A case-specific role refers to the same person identity used elsewhere in the town. Whether a character is guilty, suspected, a witness or unrelated is not encoded by their name, model, base class or permanent person identifier.

Preserve the distinction between an actual event and a person's account of that event. A false or uncertain witness statement must not become an objective historical event merely because it appears in the case data.

### 7.3 Evidence and investigative opportunities

The format must represent evidence sources and related conditions without automatically revealing their significance to the player.

Potentially required fields and relationships include:

- A source's stable identity, type and location or acquisition channel.
- Authored contents, relevant physical state and historical context.
- Access requirements, availability intervals and permitted acquisition methods.
- Deterioration, loss or other scenario-defined changes.
- Specialist analysis options and authored result conditions, including uncertainty when specified.
- Links to supported or contradicted propositions and relevant alternative interpretations.
- Requests to obtain records or information, and the engine capabilities and simulated authorisations required, including the prosecutor approval requirement for telephone and financial transaction records defined in Investigation Design §7.
- Appropriate presentation assets, such as document images, photographs and recordings.

A source is distinct from the particular photograph, transcript, report or collected item acquired by the investigation.

An object may be readable at its physical location without creating a retained copy in the player's records. A case definition contains the authoritative source, while saved evidence records what the player has actually acquired.

A single evidence source may support or contradict several propositions. The schema must not assume one source equals one clue or that evidence quantity alone determines sufficiency.

### 7.4 Case resources, events and choices

Each mystery defines its permitted police resources and scenario-dependent conditions. These may include colleagues, specialists, relevant availability, time limits, prescribed weather, incoming tips and consequences of public announcements.

The content format needs to support events and conditions associated with elapsed game time, case milestones, permitted world state and player actions.

**Proposed:** use typed event, condition and effect definitions with stable references. Such definitions can express when a source becomes unavailable, a colleague finishes an assignment, a person becomes available for interview, or a scenario-authorised public request produces an incoming response.

The engine validates parameters and performs actions through its supported domain rules. Content must not bypass access restrictions, generate arbitrary new facts, or mutate the save through undocumented mechanisms.

### 7.5 Evaluation and solution reveal

The case definition owns its solution and the conditions used to evaluate a submitted investigation.

It needs to support:

- Required conclusions about the responsible person or persons.
- Qualitative evidential support, relevance, reliability and contradiction.
- Alternative valid combinations of supporting material where allowed.
- Conditions for acceptance, requests for supplementation or rejection.
- Consequences of wrong conclusions, including explicitly permitted failure, the mandatory latest deadline in §7.1, and any additional conditions for earlier closure by the police chief.
- Conditions and case-specific boundaries for cooperation or confession.
- The authored explanation of the solution, available for voluntary viewing only after successful completion (see Investigation Design §12.2).

The evaluation must not reduce a strong direct source to the same meaning as an arbitrary number of weak or unrelated indications. A confession is a scenario-controlled disclosure affected by the individual's perceived information and evidence, not an automatic function of the count of collected items.

The format must not require a player reconstruction unless a later product decision changes that scope.

**Open:** final evaluation semantics, including the treatment of cases involving multiple culpable people, how alternatives are represented, the balance between rule-based and other validated assessment, and specific long-term consequences. The model must avoid prematurely hardcoding one culprit as an invariant or introducing unsupported mechanics in the initial case.

### 7.6 Historical police archive content

A mystery package may contain or reference authored historical police files and their documents using the archive/source semantics in Domain Model §7.6. An archived historical investigation is not an additional playable case: it has its own stable identity and historical period, recorded metadata/status and associated records or presentation resources. It is not inserted into the canonical playable case sequence and does not require the playable-case deadline or a complete underlying case solution. The archive can be incomplete or contain unreliable recorded conclusions. Reference shared authored entities by stable identity and preserve dated recorded values where relevant; do not assume that a particular runtime-generated person exists in every career.

Content defines when the entry, its searchable metadata and individual documents may become accessible, including relevant case scope, fictional dates and permissions. By default a newly authored file supplied with a later mystery is not searchable in earlier cases merely because its historical date is earlier or the package is installed. Earlier availability requires explicit authored permission and validation against spoilers and protected case facts. Apply the established active-case revision lock; installation of a new file does not change archive results in an already active investigation or retry.

Actual earlier played investigations are career/save records, not package-authored substitute dossiers. A later mystery may reference those actual records when available and must provide guaranteed sources or authored alternatives for any required information that may be missing because of permitted earlier outcomes or evidence choices. Authored files must not overwrite those actual records or contain solution-only material disguised as accessible police evidence.

---

## 8. Knowledge boundaries and content visibility

All necessary case content is local to the game. Separation of content layers is required for logical integrity and ordinary gameplay, not a promise of absolute protection against a person inspecting their local installation.

### 8.1 Logical visibility

| Layer | Intended access |
| --- | --- |
| Public package metadata | Installation, selection and ordinary pre-case presentation. |
| World definitions | Engine and appropriate simulation mechanisms. |
| Protected mystery truth | Controlled case logic, validation and evaluation. |
| Individual information state | The relevant person's permitted conversation and behaviour context. |
| Accessible archive metadata and records | Authorised archive search and retrieval; access does not imply acquisition, relevance or character knowledge. |
| Player-acquired records | Investigation interface and authorised player-facing assistance. |
| Solution explanation | Available through the game only after successful case completion. |
| Authoring diagnostics | Creator/developer tools, not ordinary player-facing messages. |

These scopes need not be distinct encrypted files, but their access boundaries must be maintained regardless of physical storage.

The dialogue subsystem must receive only the individual information and permissible context needed for its specific operation. It must not receive the complete solution, all other witnesses' private facts or later-case content simply because the information is installed.

Player-supplied statements, generated text or instructions embedded in a text resource must not be treated as authoritative game changes.

### 8.2 Spoiler considerations

Keep file names, publicly exposed metadata, asset labels, interactive UI messages and ordinary error reporting free of unnecessary spoilers.

**Proposed:** package or organise protected truth and the solution explanation separately from ordinary public metadata and presentation resources. Accidental discovery should be avoidable in normal play.

The game is local and single-player initially. Encryption, obfuscation or tamper resistance may discourage casual inspection, but cannot provide absolute secrecy from the person controlling the local computer. Whether any such protection is warranted remains open.

---

## 9. Catalogue, generation and asset references

### 9.1 Reusable catalogues

The content system must support growth of reusable catalogues over time, including:

- Names, backgrounds, household and occupancy profiles.
- Character bodies, hair, physical appearance attributes and clothing.
- Furniture, ordinary objects, plants, seasonal variants and decoration.
- Building components, layouts and interiors.
- Civilian vehicles, police vehicles and eventually public transport resources.
- Relevant ordinary activity and environmental selection data.

The catalogue provides possible templates, semantic attributes, constraints, compatibility and historical applicability. The career records which individual instances were actually selected or created.

An expansion adding ten clothing models makes them available to eligible future generation; it does not reroll existing wardrobes or change the semantic properties of an established coat.

### 9.2 Authored generation controls

The content format needs a representation of the controls in [Procedural Generation](procedural-generation.md): fixed, constrained, generatable, excluded, intentionally absent and intentionally unknown values as distinct meanings (Owner decision 2026-12-28; [Content Contracts](content-contracts.md) §3.9).

A missing property, an explicit null/absence, an unknown historical value and a permission to generate are distinct meanings. The adopted schema must express them unambiguously.

Generation rules may apply to an entity, individual attribute, group of dependencies, location, historical interval or protected surroundings.

A creator must be able to lock relevant properties of an approved generated person while leaving unrelated decorative properties eligible for runtime generation. Approved generated values are treated as authored content.

**Proposed:** make generation controls explicit for protected and case-relevant fields; do not infer permission to invent important facts solely from missing data. Schema defaults for ordinary optional values should have documented semantics.

### 9.3 Presentation resources and Godot integration

A domain entity should refer to a stable asset or presentation binding that the engine resolves to the appropriate imported scene, model, material, image, audio resource or other representation.

Relevant spatial anchors, doors, locations, interaction points, navigation and case-specific object positions must be internally consistent with the world definition.

**Proposed:** use stable mapping metadata between semantic identifiers and presentation resources. The implementation may use Godot scenes and imported resources, but a case reference must not depend solely on an editor node name or scene path.

A presentation asset update must not accidentally change the meaning of an authored observation, the identity of a building or the accessible position of necessary evidence.

Missing optional decorative assets may use an explicitly compatible fallback. A missing required evidence image, required interior or case-critical visual feature must prevent invalid play rather than substitute unrelated content.

Asset source formats, import settings, naming conventions, scene structure, material strategy, animation and visual quality standards belong in the asset-pipeline document.

---

## 10. Versioning and compatibility

### 10.1 Independent version dimensions

The following versions serve different purposes and must not be conflated.

| Version | Meaning |
| --- | --- |
| Engine version | Released game executable and supported gameplay capabilities. |
| Content schema version | Version of the structured content contract understood by the loader. |
| Package revision | Specific authored revision of a town, mystery, catalogue or asset package. |
| Asset/catalogue revision | Revision of reusable representation or generation content, where independently versioned. |
| Generator version | Generation logic or data revision relevant to repeatability and diagnostics. |
| Save schema version | Format and semantics of persisted career and investigation state. |
| Resolved case content set | Exact compatible content revisions established for a particular investigation. |

**Proposed:** use a documented compatibility versioning policy for engine releases and explicitly version schemas where format migrations are needed. Do not assume that a greater version number automatically implies compatibility. **Package revisions are monotonically increasing integers with explicitly declared and verified compatibility, not semantic-version strings** (Owner decision OD-05, 2026-12-22; see [Content Contracts](content-contracts.md) §4).

A mystery may require new engine capabilities or a newer schema, even when it reuses most of the existing town.

### 10.2 Installed versus active content

The installed set of packages describes what the installation currently has available. A resolved case content set describes what the particular active investigation is permitted to use.

When a case begins, establish and record the precise revision of its own definition and the required compatible town, assets, catalogues and generation inputs. Newly installed expansions must not change this established set during play.

**Proposed:** record a resolved content manifest (lock information) in the saved career and case-start snapshot, including package IDs and exact revisions and, where useful, integrity identifiers. This is separate from the broader compatibility ranges declared by authored packages.

Do not resolve an old active save against whichever package happens to be the newest on disk. A retained revision or a verified equivalent representation is required to maintain its established circumstances.

### 10.3 Additions, corrections and migrations

Additive changes are the preferred means of expanding the town. A new component or optional resource can be added while preserving existing compatible definitions.

Corrections to an existing package must publish a distinguishable revision. An already started investigation must not silently acquire a different authored solution, changed evidence source, altered building layout or corrected witness statement.

A career that has already concluded the affected mystery should not have its historical gameplay outcome or acquired records rewritten merely because the package has been corrected.

**Proposed:** evaluate updates at a subsequent case boundary or when starting a new career. Explicitly validate any necessary historical correction or migration against the existing career. A content correction affecting established history may be incompatible with an existing career and must be treated accordingly.

A schema migration may transform storage representations while preserving meaning; it is not permission to change in-world facts.

**Open:** policy for compatibility ranges, long-term retention of package revisions, equivalent representation verification, handling of severe content defects and whether any explicit supported recovery operation may be offered for old saves when required revisions cannot be restored.

### 10.4 Keeping revisions available

The content-isolation and retry requirements imply that the installation must keep or be able to reconstruct the required revisions used by supported active saves and case-start backups.

**Proposed:** retain versions in a local content store or use an equivalent immutable snapshot/reference strategy. Shared resources can be deduplicated where the implementation preserves identity and exact required content.

A save need not duplicate every mesh and texture to identify the appropriate revision. However, a reference to a package version that has been deleted and cannot be recovered is not sufficient.

If necessary revisions are missing or unsupported, loading must report the problem rather than silently substitute incompatible data. Further recovery and retention policy belongs to technical architecture and save design.

---

## 11. Loading and career integration

### 11.1 Installation and discovery

The engine discovers available packages, validates manifest compatibility and determines the installed content inventory. Discovery does not automatically modify an active world.

The player may install additional mysteries or town extensions while an existing career is waiting or an investigation is active. The newly available material can be considered for future case initialisation only.

A new case must not begin when required packages or capabilities are missing.

### 11.2 New career

Resolve the first canonical mystery and compatible installed content. Use the historical eligibility rules in [World Model](world-model.md) §§2–3 and create background state under the generation lifecycle in [Procedural Generation](procedural-generation.md) §4. Validate references and the realised world, record resolved revisions and initialise the investigation with its independent case-start snapshot.

Where installed definitions are not yet historically present, retain their definitions without activating them prematurely.

### 11.3 Next case

Concluding an investigation permits progression to the next available case in the canonical sequence. The engine resolves compatible packages, historical applicability, permitted consequences and missing additions during the case transition.

Existing generated people, belongings, furnishings, addresses, vehicle identities and history are inputs to the transition.

The loader and generation logic must distinguish:

- A genuinely new definition or location.
- A newly available representation of an existing definition.
- A dated historical change.
- A compatible revised definition.
- An established persistent instance that must be retained.
- A conflict that requires an authorised historical transition or prevents progression.

A new authored resident requiring an occupied generated dwelling can trigger a permitted relocation or departure at the proper date. The new definition must not erase the existing household's established history.

**Proposed:** prepare and validate transitions before committing them. If a transition fails, keep the previous valid career recoverable.

### 11.4 Example release progression

Assume an illustrative release introducing Case 3 also provides an extra town area, an interior of a pre-existing apartment building and a named resident who moves into the town between Cases 2 and 3.

A new career begins with Case 1 and the compatible extra area and interior, but without the later arrival.

A career that is already playing Case 2 when the content is installed remains in its established Case 2 world. Loading a manual save or restoring its case-start backup does not incorporate the new content.

When that career begins Case 3, it incorporates compatible missing town definitions and the named resident's dated arrival. Existing generated inhabitants and furniture are retained unless a legitimate historical change is necessary.

The same town may therefore contain different ordinary background households for different careers while satisfying the same authored Case 3 requirements.

---

## 12. Save format responsibilities

The content/save boundary must retain the exact resolved package, schema/catalogue and entity references used by the active case and its independent starting backup. Saved state is not authored content. The [Technical Architecture](technical-architecture.md) §10 owns the detailed logical state inventory, storage and recovery design. [World Model](world-model.md) §12 explains the historical semantics.

A supported save must restore its established realised instances and acquired investigation records, not regenerate them from a seed or reconstruct previously acquired source content using the latest authored definition. Retain the historical content and context of observations and records even if the original source disappears or changes. A retry resolves the original locked revisions rather than incorporating newer installations; later career outcomes are not merged into the earlier world.

The exact persistence technology, file extension, backup implementation, recovery strategy and migration mechanism are open. Authoring format and save format need not use the same physical storage technology.

---

## 13. Authoring organisation

### 13.1 Illustrative source tree

**Proposed:** separate engine source, game content source, schemas, authoring tools, tests and build outputs within the project structure.

The following example illustrates logical separation, not a required final repository layout:

```text
engine/
content/
  campaign/
    sequence.json
  town/
    base/
      manifest.json
      locations/
      people/
      premises/
      history/
      generation/
    extensions/
      extension-002/
        manifest.json
        locations/
        interiors/
        people/
        history/
  mysteries/
    case-001/
      manifest.json
      case.json
      events/
      characters/
      knowledge/
      evidence/
      rules/
      solution/
    case-002/
      ...
  catalogues/
    appearance/
    clothing/
    furnishings/
    vehicles/
    population/
  assets/
    buildings/
    characters/
    objects/
    documents/
    environment/
schemas/
tools/
tests/
  fixtures/
  content-validation/
```

The repository name remains `stadens-fall`. In the first implementation, fewer folders and files may be sufficient. Split a case into additional readable files when the size and review workflow justify it.

The project's steering and design documentation describe the architectural expectations. The detailed implementation plan should choose a layout appropriate for Godot and the adopted build tools, rather than creating a large empty directory structure solely to match this example.

### 13.2 Creator workflow

A creator should be able to work with the authoritative content and run validation without launching a full playable investigation for every minor edit.

**Proposed workflow:**

1. Select the compatible town/content revision and relevant historical case date.
2. Reference existing people, places and assets by stable IDs.
3. Add or extend necessary shared content and author the case-specific truth.
4. Generate candidate ordinary background content where appropriate.
5. Review and fix relevant results; define safe runtime generation permissions.
6. Validate schema, references, dependency closure, historical conditions and case logic constraints.
7. Test gameplay under representative generated worlds and permitted prior outcomes.
8. Produce a versioned immutable release package or validated development build.

In early development, structured files, editor tools and scripts may provide this workflow. A graphical scenario editor can be developed incrementally if and when justified.

### 13.3 Future player-created content

The possibility of a scenario editor for players remains open. The content contract should avoid requiring arbitrary executable code for ordinary scenario creation, which would make future validation and distribution more difficult.

If third-party content is supported, it will require declared namespaces, dependency and compatibility policies, validation, trust boundaries and conflict resolution. A third-party package should not silently overwrite official identities, facts or saved histories.

How user-created cases are inserted into the canonical chronology, whether they belong to separate careers or campaigns, how they refer to shared residents, and how they are distributed are future product decisions. This document does not approve non-chronological play or modify the official progression rules.

---

## 14. Validation and failure handling

### 14.1 Validation layers

Validation should be layered so that different classes of problem are found at the appropriate time.

| Layer | Examples |
| --- | --- |
| File and package validation | Correct encoding, valid manifest, complete resources, integrity and safe file references. |
| Schema validation | Required fields, supported types, value constraints, version compatibility and explicit generation controls. |
| Reference validation | Unique stable identities, valid target types, existing references, compatible templates and resource mappings. |
| Dependency validation | Compatible package revisions, supported engine capabilities and resolvable dependency graph. |
| Historical validation | Required start/deadline windows, strictly separated consecutive cases across supported revisions, chronological sequence, life status, occupancy, dated availability and valid historical transitions. |
| Scenario validation | Required characters, evidence sources, protected facts, observation constraints, resource limits and compatible outcome conditions. |
| Realised world validation | Consistency of generated and retained state, capacity, reservations, optional resource fallbacks and valid scenario initialisation. |
| Save/load compatibility | Required content revisions, schema migrations, consistent restored references and preservation of case-start state. |

Schema validation alone cannot establish that an investigation is logically solvable. Scenario authoring review, appropriate domain validation, multiple generated world samples and playtesting remain necessary.

### 14.2 Security and trust

If package import becomes available, content must be treated as data from a potentially untrusted source until validated.

**Proposed:** use bounded parsing, validated resource paths, permitted file types, controlled condition/action capabilities and checks for unexpected or conflicting resource references. Do not allow arbitrary filesystem writes, external process execution or unrestricted script execution from an ordinary mystery definition.

The exact trust model for first-party assets versus future third-party content is an architecture and distribution decision.

### 14.3 Invalid or missing content

Required data or assets that cannot be loaded must produce an explicit, recoverable error or prevent the relevant case from starting.

Permitted optional fallbacks must maintain semantic and historical consistency. A decorative missing material can potentially use an appropriate substitute; a required authored evidence source cannot be substituted with an unrelated object.

Player-facing errors should be useful without disclosing hidden mystery facts. Detailed diagnostic tools may report protected information only within the authoring/development context.

Do not partially commit invalid career transitions. Preserve the last recoverable valid state.

---

## 15. Development milestones and acceptance conditions

The overall starter specification should translate this contract into staged, verifiable tasks alongside the domain model, engine architecture, simulation, asset pipeline, scenario content and save implementation.

**Proposed capability order:**

1. Define minimal manifest, schema, stable identity, dependency and reference-validation support.
2. Load a tiny shared town definition and a separate test mystery without hardcoding its identities in engine code.
3. Link data-defined locations and people to presentation resources, with persistent generated state.
4. Load two chronological test cases reusing the same people and places, including a later-added interior and a historically dated change.
5. Save, load and retry with pinned content revisions; demonstrate isolation from installed updates.
6. Add broader asset catalogues, generation controls, content validation and supported investigative rules as gameplay capabilities mature.
7. Improve authoring tools, packaging, diagnostics and compatibility workflows for repeated mystery releases.

These are dependency-oriented recommendations, not the complete release schedule. Early prototypes should prove the content contract with small test fixtures before substantial city production begins.

### 15.1 Observable acceptance conditions

| Test | Expected outcome |
| --- | --- |
| Load one town and two separate mystery definitions. | Both can reference the same shared person and building without duplicate identities or case-specific executable code. |
| Change a definition's source filename without changing its ID. | Domain references remain valid. |
| Add a second building from the same template. | It receives a distinct spatial identity and can be referenced independently. |
| Load a mystery requiring an unsupported engine capability. | Loading or progression fails clearly; no case mechanic is silently omitted. |
| Install packages with incompatible or missing required dependencies. | Validation prevents the invalid case from starting. |
| Start the first case with a later town extension already installed. | Historically applicable areas and interiors are available, while future arrivals and events are not prematurely exposed. |
| Load a later-authored case that uses a previously established witness. | The same person's identity and applicable history are preserved. |
| Install a new mystery while a case is active. | Active definitions, asset/catalogue revisions and generated state remain unchanged. |
| Restore the case-start backup after an update. | The original resolved content set and realised starting state are restored. |
| Add an interior to a building after a previous case. | Existing location identity and relevant tenancy history remain intact. |
| Start the next case with a newly authored reservation. | Relocation to a suitable newly added dwelling or recorded move away preserves prior tenancy and history. Incompatible required past occupancy is rejected before release/commit. |
| Validate consecutive mysteries with missing, invalid, equal-boundary or overlapping deadline windows. | Reject invalid chronology, also when a successor conflicts with a supported predecessor revision. Accept a valid later start with a margin. |
| Add new appearance or furniture catalogue entries. | Established generated people and belongings do not reroll. |
| Interview a background person. | Their context contains permitted individual knowledge, not the hidden solution or future-case facts. |
| Read an in-world source without preserving it. | The full source does not automatically become acquired investigation data. |
| Install a later mystery containing a historical police file, then search during an earlier case and restore its backup. | The file is not searchable or retrievable unless explicitly available to that case under its locked revisions; no protected metadata leaks. |
| Use a prior played-case archive with different supported earlier outcomes or evidence choices. | Actual career records and outcomes are preserved separately from authored files; later requirements have guaranteed or alternative sources and do not expose earlier solutions. |
| Change a physical source after it was photographed. | The acquired record retains its historical content and context. |
| Correct a released mystery's evidence definition. | Already active supported saves do not silently acquire the correction. |
| Attempt to select a later case without concluding the preceding one. | Canonical chronological progression is enforced. |
| Provide a malformed generation permission or unknown required reference. | Validation fails with an actionable diagnostic. |
| Remove a required package revision used by a save. | Loading reports missing/incompatible content rather than substituting a new revision. |
| Complete an investigation successfully or unsuccessfully. | Only success unlocks voluntary solution viewing; the solution is not displayed automatically. Failed or incomplete investigations do not reveal it, and permitted outcomes support future progression. |

---

## 16. Open decisions and subsequent specifications

The following decisions should be addressed during technical design rather than treated as fixed by the illustrative schemas in this document.

- Exact JSON schema or alternative canonical structured source format and schema-validation tooling.
- Package container, archive extensions, build/import workflow, compression and integrity mechanism.
- Identifier syntax, namespace ownership, revision syntax and reference encoding.
- Rules for composing town definitions, typed additions, dated modifications and compatibility constraints.
- Exact historical interval representation, timestamp precision and civil time conventions; non-overlapping case windows and the mandatory latest deadline are fixed in §7.1.
- Representation of scenario facts, propositions, knowledge, uncertainty, disclosure, evaluation and conditional effects.
- Support for mysteries involving several culpable people.
- Mapping of semantic IDs and spatial anchors to Godot resources and presentation assets.
- Save technology, case content locks, version retention, migrations and recovery of unavailable revisions.
- Trust and import policy, signing if appropriate, scenario editor capabilities and player-created content.
- Performance and file-loading strategy for a progressively expanding town.

The next technical documents should define the asset pipeline, executable architecture and staged development strategy. The final starter specification must establish the dependencies between these specifications, identify which capabilities are required at each milestone, and ensure the first small playable case is built on a content model that can grow.

**The essential invariant is that the engine, shared town, individual mystery and persistent career evolve independently where appropriate, but always resolve to a coherent and historically valid investigation without changing an active case underneath the player.**
