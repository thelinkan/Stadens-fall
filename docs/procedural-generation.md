# Stadens fall — Procedural Generation

**Status:** Draft for review  
**Scope:** Authoring-time and runtime generation of the town's inhabitants, households, ordinary activities, interiors, possessions, vehicles and other non-critical world details.

This document refines [Game Design](game-design.md), [Domain Model](domain-model.md), [World Model](world-model.md), [Investigation Design](investigation-design.md) and [AI Design](ai-design.md).

Its purpose is to define how procedural generation supports a believable, expandable town without compromising the logical integrity of handcrafted mysteries. It describes the intended long-term capability and the boundaries that must be respected from the beginning. It is not a specification of particular random-number generators, data formats, 3D asset tools or a complete scenario editor.

Statements marked **proposed** are recommended design directions for later approval or technical refinement. **Open** items remain decisions for subsequent specifications. The examples below do not establish canonical characters, dates, scenery or mysteries.

---

## 1. Purpose and fundamental principles

Procedural generation reduces the amount of content that must be created individually while making the town feel populated, varied and persistent.

Its purpose is not to generate the murder mystery itself. The authored truth, decisive historical events, required witnesses, evidence sources and valid solution conditions remain controlled by the scenario creator.

The following principles apply:

1. Generate ordinary detail around the authored mystery, not alternatives to its truth.
2. Allow the creator to choose what is fixed, what may vary within constraints and what can be left to ordinary generation.
3. Review and fix generated material whenever its interpretation could affect the logic of a mystery.
4. Preserve established generated people, belongings and histories throughout a career.
5. Produce variation between careers without making solvability depend on random luck.
6. Reuse shared models and assets while preserving distinct individual identities.
7. Do not distinguish authored and generated content visually or by giving generated characters a fundamentally different interaction mechanism.
8. Keep character provenance, narrative recurrence, presence in the town and involvement in a particular mystery separate.
9. Add compatible expansion content only between investigations, not while a case is active or being restored from a save.
10. Generate only as much as the available world, asset library and simulation budget can credibly support.

A small number of convincing households, shops and ordinary residents is preferable to a very large population with inconsistent or repetitive behaviour.

---

## 2. Two stages of generation

### 2.1 Authoring-time generation

The creator may generate candidate content during development, before distributing a town or mystery definition. Examples include:

- A group of neighbours in an apartment building.
- Names, family relationships, occupations and personal backgrounds.
- A timetable of ordinary activities for a particular person.
- The furnishings of an apartment.
- A collection of ordinary objects for a shop, office or hotel room.
- Building or interior variants derived from reusable templates.
- Candidate vehicle assignments and ordinary clothing combinations.

The creator can examine, edit, regenerate selected elements, reject candidates and approve the result.

Once the result is reviewed and fixed, it becomes authored content for the purposes of the game. It may retain information about its origin for future editing, but the runtime game must respect the approved values just as it respects manually written content.

The creator should not have to write every irrelevant physical attribute by hand. A generated neighbour can be reviewed and fixed in all respects material to the case, while unrelated decorative attributes remain eligible for bounded runtime generation.

Authoring-time tools may use traditional procedural algorithms or AI assistance. AI can propose descriptions and candidate content; human review and validation establish what becomes authoritative. The scope of the eventual authoring interface, including possible release to players, remains open.

### 2.2 Runtime generation

Runtime generation occurs without individual human review of its results. It therefore operates under more restrictive rules.

It can provide:

- Non-critical residents and households in eligible dwellings.
- Ordinary possessions and furniture within permitted locations.
- Background workers and harmless routine activities.
- Temporary hotel guests and other visitors.
- Ordinary accessories, clothing combinations and vehicle assignments.
- Safe, historically compatible life changes for generated background residents.
- Ambient variations in locations and objects that do not alter authored facts.

The underlying identity and significant generated properties are established before they can be used in observations, conversations or records. A person must not acquire a different address, shoe size or occupation each time a dialogue model is prompted about them.

Runtime generation is not the same as runtime dialogue. The dialogue system expresses or interprets a person's established knowledge and behaviour. It must not independently generate a new biography, case-changing observation or objective event simply to answer a question.

### 2.3 Comparison

| Aspect | Authoring-time generation | Runtime generation |
| --- | --- | --- |
| Review | Creator reviews and can adjust the result. | Automated validation under stricter constraints. |
| Case-critical information | May propose material that becomes fixed authored truth after review. | Cannot independently establish or change case-critical truth. |
| Timing | During production or revision of content packages. | At career initialisation, case boundaries or permitted ordinary in-case events. |
| Output | Approved definitions and optional remaining generation constraints. | Realised instances and state belonging to one career. |
| Variation | Approved content remains fixed for players of that revision. | Eligible background details can differ between careers. |
| Failure | Author receives diagnostics and can revise the candidate. | Retry safely, use a compatible fallback or report an unresolved content problem. |

---

## 3. Author control and generation boundaries

### 3.1 Control over individual properties

**Proposed:** the content model should allow a creator to express several kinds of control over individual properties or groups of dependent properties.

| Control | Meaning | Example |
| --- | --- | --- |
| Fixed | An explicitly chosen value or relationship. | A known resident lived in a specific flat at a specified date. |
| Constrained | A value may be generated only within an allowed range or set. | An ordinary item of furniture must fit a particular space and period. |
| Generated | The generator selects a value under shared validity rules. | A background resident's name or harmless preference. |
| Excluded | A value, entity, event or category must not be generated in the given context. Excluded prohibits generation only; it does not by itself establish a known absence or unknown information. | A relevant hotel room cannot be assigned to an unrelated guest during a fixed booking. |
| Intentionally absent | The content explicitly records a known absence; generation must not fill the value. | A person has no vehicle, or was away at the relevant time. |
| Intentionally unknown | The content explicitly preserves uncertainty; generation must not invent a value. | A particular historical detail is not known to a witness. |

These are conceptual controls rather than a required file schema. The distinction between an unspecified value and an explicitly absent or unknown value is important. Intentionally absent and intentionally unknown are two separate controls (Owner decision 2026-12-28; [Content Contracts](content-contracts.md) §3.9).

Generation permissions may apply to an entity, attribute, location, interval, event or set of relationships. A partially authored person does not become an unrestricted generated person merely because some appearance details were left unspecified.

The absence of an explicit generation control never grants unrestricted generation permission. A permission may be inherited only from an explicitly authorised template, catalogue or category rule, and never overrides a fixed, protected or otherwise restricted value (Owner decision 2026-12-28; sources and validation are defined with runtime generation). Relevance to a case is a default of the person that may be refined per case and per property. The effective relevance is the most restrictive of the levels, protected relevance is never downgraded, relevance is separate from disclosure permissions, and it is never shown to the player ([Content Contracts](content-contracts.md) §3.9a).

### 3.2 Dependency and impact

A value can be important even if it is not itself a piece of evidence. A combination of apparently harmless generated attributes can create a contradiction.

For example, footwear, a person's presence and their movement history may each seem ordinary. If a mystery relies on a particular observation about those details, the creator must control the relevant combination rather than independently allowing each attribute to vary.

The authoring workflow should identify and validate dependencies between generated properties, authored observations, historical events and solution conditions.

**Proposed:** represent explicit protection or reservation of case-relevant facts and their dependencies. Constraints may need to apply beyond the direct participants of a case to neighbouring locations, relevant time intervals and other possible observers.

A fixed authored statement is not necessarily objective truth. The generator must distinguish an actual event, a witness's belief, a deliberate false statement and a record of what was said. It must not change reality simply to make every witness statement factually correct.

### 3.3 Protected surroundings

People living directly around a victim or other important mystery location should be individually authored or generated, reviewed and fixed during creation, including those who observed nothing or were away.

The creator must be able to specify the extent of the protected surroundings. In one case this may be the immediate neighbours; in another it may extend to people associated with a courtyard, workplace or other relevant location.

In an eight-flat building, for example, four flats may have authored or reviewed households and four may have runtime-generated households. This is safe only when the activities, possible knowledge and whereabouts of the generated households cannot invalidate the scenario.

Do not generate unrelated residents into a protected role merely because spare housing capacity exists. Do not make them uniformly silent or unavailable as a workaround; the player should still be able to question them naturally within their established knowledge.

### 3.4 Authoring validation

A creator should receive actionable diagnostics when fixed facts and generation permissions conflict. Examples include:

- An occupancy reservation that conflicts with a required household or hotel booking.
- A required person who would not be alive or available at the specified date.
- A case-relevant appearance or item attribute that cannot be represented adequately by available assets.
- An unrestricted activity intersecting a protected event or observation.
- A generated object placement that obstructs required access or evidence collection.
- An essential information source that depends on a randomly generated identity or unguaranteed outcome.

Validation reduces risk but cannot prove that every possible natural-language conversation or player strategy is logically sound. Scenario review, simulation tests and human playtesting remain necessary.

---

## 4. Generation lifecycle

### 4.1 When generation is permitted

| Phase | Intended behaviour |
| --- | --- |
| Content authoring | Propose, review and fix new definitions and assets. |
| New career | Populate all missing eligible content in the installed, compatible town as it exists at the first case's date. |
| Starting the next case | Add missing compatible world content, resolve historical transitions and generate only required additions or legitimate new state. |
| Active investigation | Simulate established people, objects and events; permit bounded ordinary temporary arrivals and other explicitly permitted background events. |
| Save or load | Preserve or restore realised state. Do not reroll identities, possessions or important details. |
| Restoring a case-start backup | Restore established initial state and content without incorporating expansion updates. |
| Waiting between released mysteries | No continuously playable or simulated town lifecycle is required. |

The distinction between adding expansion content and ordinary world events must be maintained. A hotel guest can arrive during an investigation under rules established when that case began. A newly installed hotel extension or newly authored resident cannot be incorporated mid-case.

Runtime generation must not be triggered merely because a camera sees a building, a person enters a loaded scene or an interview begins. Physical streaming can reconstruct representations of already established logical entities.

**Proposed:** defer expensive visual instantiation or harmless decorations where useful, but ensure any logical property capable of being observed, queried or recorded is consistently established before its first use. Materialisation order must not affect authoritative facts.

### 4.2 Incremental generation

Follow [World Model](world-model.md) §§3.2–3.5 and 7 for historical eligibility and between-case expansion. Generation receives eligible missing content and existing realised state as inputs, not a request to recreate the world.

Preserve prior households, residents, attributes, addresses, relationships, wardrobes, vehicles, furnishings, observations and stable entity identities except through legitimate dated events. New catalogue entries apply to new content or legitimate later replacements, never as a trigger for global regeneration.

### 4.3 Generation dependencies

**Proposed:** generate and validate against dependencies, approximately in the following conceptual order:

1. Resolve historical date, compatible content and authored constraints.
2. Establish eligible locations, premises, structural layouts and capacities.
3. Apply authored people, existing persistent state, historical events and reserved resources.
4. Allocate eligible households, residences and other background population.
5. Establish compatible employment, social relationships and ordinary profiles.
6. Assign appearance, clothing, furniture, possessions and vehicles.
7. Derive routine activities, availability, travel and other permitted dependencies.
8. Generate safe ordinary details associated with the resulting world.
9. Validate cross-domain consistency and case requirements.
10. Commit the new or updated world state, then initialise the active investigation and its start snapshot.

This is not a commitment to a specific implementation pipeline. Some decisions are interdependent and may require constrained allocation, staged validation or a controlled rollback to an earlier step.

An existing household is an input to an expansion transition, not a candidate to be regenerated from a new seed.

---

## 5. Stable identity, randomness and persistence

### 5.1 Identity is independent of generation

Use the stable identity and role rules in [Domain Model](domain-model.md) §§2.1, 4.4 and [World Model](world-model.md) §6.1 for all realised people, items, stays and records. Runtime-generated residents must not be assigned predetermined authored roles that assume every career contains the same randomly generated person. A future capability to refer to generated residents in authored mysteries would require explicit constraints and validation; it is not required initially.

### 5.2 Randomness and reproducibility

**Proposed:** maintain a career-level generation seed with derived independent random streams or equivalent scoped generation context.

A generation scope could be associated with an eligible building, dwelling, household, person, item category or temporary stay. The aim is to avoid changing unrelated generation results merely because another subsystem generates one additional item.

Do not treat a seed as the only saved representation of an established world. Results may differ when the generator, asset catalogue, content revision or algorithm changes.

The realised state is authoritative. A seed is useful for controlled initialisation, debugging and reproducible authoring candidates within known versions.

Relevant generation provenance may include:

- Source definition or template.
- Content revision and generator version for every procedurally generated element (Owner decision C-19). Fully authored elements need no artificial generator provenance. The generator version is also recorded in the case's content lock, so that a supported active case or save can still use its locked generator for permitted in-case generation such as bounded temporary visitors, and installing a newer generator does not invalidate an otherwise supported save. The compatibility policy is defined at M03-W03.
- Constraints governing the generated element.
- Stable instance identity.
- Whether a value was generated, reviewed and fixed, or manually overridden.
- Applicable historical period.

Technical design determines which provenance details are retained in release saves and which are needed only by authoring or diagnostic tools.

### 5.3 Persistence requirements

Persist the realised values and provenance described in §5.2 under the save and exact retry contracts in [Content Format](content-format.md) §12 and [World Model](world-model.md) §12. Previously delivered statements must not be regenerated. Existing people and possessions may change only through legitimate world events, never catalogue installation or restoring/retrying a save.

---

## 6. Population, households and ordinary backgrounds

### 6.1 Names and demographic attributes

Generate a coherent profile using the historical date, Swedish setting, household context, applicable culture and available assets. Names, birth information and age should be compatible with the person's background and the intended setting.

Name distributions should support variety. Identical names are possible in a real town; they are not identifiers. Where duplicate or similar names create ambiguity in protected case information, the author can explicitly constrain them.

Age is derived from birth information and the current date, not selected afresh for every mystery. The world must support legitimate changes in appearance with age while retaining continuity.

Physical attributes are separate but constrained where needed for plausibility and available visual representations: height, weight, eye colour, hair colour, hairstyle, shoe size and other supported characteristics.

Avoid assigning attitudes, honesty, cooperation or relevance to criminal activity merely from demographic attributes. Personality and behavioural characteristics belong to the independently established person profile.

### 6.2 Households and occupancy

Households should be generated in relation to dwelling capacity, available interiors and the desired population density.

Examples include individuals, couples, families with children, older residents, students and other plausible household arrangements. Not every household is a biological family, and a shared address does not establish a particular relationship.

**Proposed:** use a set of weighted household profiles with configurable constraints, rather than independently generating all people and trying to assign them arbitrarily to flats.

A household profile can inform:

- Number and age range of residents.
- Relationship structure.
- Appropriate furniture and ordinary possessions.
- Broad work, school or retirement circumstances.
- Vehicle access and routine activity needs.

Weights and demographic distributions must be configurable. The game does not require exact census replication or a detailed economic simulation.

Allocate housing with respect to authored reservations and current occupancy. The generator must not assign more households to a dwelling than the established model permits.

### 6.3 Employment, relationships and routines

Where applicable, residents need a fixed residence and workplace. A workplace can be a location without a modelled interior, or an abstract outside-town location.

Occupation, employer, work location and current employment status are distinct concepts. Generate them in ways consistent with available organisations and role capacity. Not every resident has paid employment.

Ordinary people may have interests, preferences, personality, acquaintances and typical routines. These details support natural conversation and the impression of established lives.

Avoid building an exhaustive social graph solely to fill data. Generate relationships sufficient for credible households, workplaces, neighbourhoods and conversations, with protected relevant relationships fixed by the author.

Routines should be compatible with locations, travel duration, work or school hours and the individual's current circumstances. Being home, working, visiting the hotel or travelling outside town must not create incompatible simultaneous presence.

Cooperation, mood and goals may change through valid simulation and dialogue interactions, as defined in the AI and world model designs. The generator supplies the established starting context, not a new random personality for each conversation.

---

## 7. Appearance, wardrobe and personal possessions

### 7.1 Semantic and visual attributes

An individual may have semantic characteristics used in a conversation or observation independently of the fidelity of their character model.

The available catalogue determines which body, head, hair, clothing and accessory combinations can be represented. Case-critical visual features must be adequately supported; a simplified model must not depict the opposite of a relevant authored description.

**Proposed:** catalogue entries expose selection metadata, including applicable historical periods, supported body configurations, compatible combinations, semantic characteristics and relevant contexts. Exact asset tags and authoring tools belong in the asset-pipeline specification.

Adding a new hairstyle or clothing model must not silently change existing characters. A compatible new model may be chosen during later generation or used for an explicitly defined change of appearance.

### 7.2 Wardrobe ownership and selection

Generate a reasonable wardrobe for each eligible person, rather than independently inventing a new outfit whenever they enter a scene.

Wardrobe contents may depend on the person, occupation, historical period, preferences, available assets and relevant seasonal conditions. A garment is an individual object where its ownership, location or history matters.

Outfit selection during play should use the existing wardrobe and consider:

- Season, weather and temperature.
- Indoor or outdoor activity.
- Work, ordinary leisure or other relevant context.
- Personal preferences and established routines.
- Authored clothing requirements and historical observations.
- Physical location and availability of owned garments.

A resident may remove outdoor clothing at home or work while retaining it during a short shop visit. Selection must not instantly teleport a relevant garment from a previous location or replace an authored outfit.

The initial version does not require a large wardrobe catalogue or detailed clothing-care mechanics. It should establish the separation between ownership, current wear, semantic appearance and visual representation so that later assets can extend it.

### 7.3 Possessions

Ordinary possessions are generated from the household's circumstances, available asset catalogue, room or storage context and historical date.

Potential examples include books, decorative items, kitchen equipment, bags, clothing, papers and furniture. They should support variation and plausible context without revealing their investigative relevance by inconsistent production quality.

If readable text, numbers, names or dates are generated for an object, the information must be consistent with its established ownership and context. It must not accidentally create a false case-critical record or an uncontrolled alternative explanation.

**Proposed:** use controlled templates and structured data for ordinary readable material, with more detailed reviewed text authored where relevant. Do not let an unconstrained dialogue or text-generation model produce authoritative documents during play.

Not every background item needs exhaustive interaction. The nature of available actions should be consistent with its representation and affordances. Reading an in-world source does not automatically preserve it as an investigation record.

---

## 8. Buildings, interiors and ambience

### 8.1 City geometry and authored structure

The town's major streets, plots, building positions, addresses and case-relevant spatial relationships must be established through versioned town definitions. Authors may use procedural tools to construct or propose reusable areas during production.

A new career must not randomly relocate the police station, victim's residence or other authored places. Previously established city geography remains compatible with future authored mysteries.

**Proposed:** runtime generation is primarily used to populate and furnish established locations and select compatible ordinary variants. Unreviewed runtime changes to structural layouts or street networks are not part of the initial generation scope.

The city can use repeated building and interior templates. For example, several apartment buildings may share an exterior and floor-plan family while retaining distinct addresses, occupants and individual furnishings.

### 8.2 Interior generation

Distinguish fixed construction and fixtures from movable furnishings, household belongings, authored evidence and transient world state.

An ordinary office may use a fixed interior with authored desks and standard furnishings. A residential dwelling can contain a persistent household-specific variation of the same structural layout.

**Proposed:** procedural furnishing uses predefined placement rules or suitable positions, room types, dimensions, asset compatibility and required access clearances. This is preferable to placing all assets at arbitrary coordinates and relying on later correction.

The generator must preserve required walkable paths, entrances, sight lines, access to interactive objects and authored item locations.

A dwelling can have persistent occupants before it has a modelled interior. When an expansion adds that interior at a subsequent case boundary, the generator should furnish it in accordance with the existing household and its established belongings, rather than invent a different family to fit a template.

### 8.3 Environment and ordinary visual variation

Allow controlled variation in harmless details such as ordinary decoration, some colours or materials, planting and other appropriate ambience.

Tree species and locations can be established in the logical world; seasonal presentation changes according to date and environmental conditions. A tree does not become a new unrelated instance each autumn.

Changes in asset availability are distinct from fictional historical changes. A visually improved tree model does not itself imply that a real tree was replanted.

Case-critical weather, vegetation, visibility or ground conditions remain under scenario control. Background variation must respect them.

---

## 9. Vehicles, temporary visitors and travel

### 9.1 Vehicle assignment

Vehicles are individual instances distinct from reusable model assets. Runtime generation can assign period-appropriate vehicles to eligible residents or households with plausible ownership, registration, colour and location.

Registration values that are relevant or reserved by a mystery cannot be assigned incompatibly to unrelated vehicles. All relevant observations and records must identify the same vehicle consistently across time.

A vehicle may be owned by an individual, household, organisation or another supported owner. Access to a vehicle need not imply ownership.

Preserve established vehicle assignments across investigations unless a legitimate dated event changes them. Future additions to the vehicle catalogue support new generation and ordinary replacements, not wholesale regeneration.

### 9.2 Visitors and hotel guests

Hotel rooms have stable identities. Bookings, actual stays, guests and room availability are distinct.

Generate non-critical temporary visitors under capacity, arrival and departure constraints. Their background, purpose of stay, relevant schedule and conversation profile should be coherent.

A protected booking, visitor, record or time interval must not be contradicted by a generated stay. Ordinary guests cannot override authored reservations.

Ordinary visitors may be generated, arrive or depart during an active investigation without violating the rule that expansion content is integrated only between cases, provided their generation rules, catalogue revisions and assets were established at case start. They must not alter authored mystery facts, create case-critical observations or evidence, override protected bookings, or incorporate new content.

The departure of a guest does not erase their identity or previously recorded statements. If the scenario supports contacting them later, their historical stay and individual identity must remain consistent.

### 9.3 Traffic and trips

The simulation may derive ordinary journeys from routines, destinations and available transport. It need not generate or simulate every traffic participant in a full surrounding municipality.

People and vehicles associated with consequential observations must have consistent locations and journey history. A visual ambience actor that is accessible to the player cannot invent an entirely new identity or unrelated history when approached.

Travel outside the modelled town can be represented abstractly when the required observations, duration and availability are respected.

---

## 10. Historical change and content conflict resolution

### 10.1 Between-case life events

Generated background residents may experience ordinary life changes, including ageing, relocation, employment changes, household changes, vehicle replacement and death.

The historical interval between cases determines applicable transitions. Continuous simulation of every intervening day is unnecessary.

Generation of life events must respect fixed authored history, current state, previously observed facts and relevant future constraints contained in compatible installed content. It must not retroactively alter the truth of a previous investigation.

An authored recurring person must not be randomly killed, moved away or made inaccessible if a later authored case requires their presence. Authored life events and explicitly permitted changes govern such people.

Generated residents generally remain in the town across mysteries, subject to legitimate changes. The town should not be repopulated simply to introduce variety.

**Open:** the initial supported life-event categories, probability distributions, historical granularity and limits on changes. Begin with simple, verifiable transitions and expand only as appropriate.

### 10.2 Reservations and conflicts

Future installed authored content may reserve a dwelling, job, room, relationship, vehicle or other resource for a historical period. Such constraints can prevent inappropriate generation without revealing future case information.

A career may predate an expansion that introduces a new authored requirement, so advance reservations cannot solve every conflict.

**Proposed:** use a resolution hierarchy:

1. Respect mandatory authored historical and mystery constraints.
2. Preserve established historical facts, identities and acquired records.
3. Keep existing valid runtime state wherever possible.
4. Resolve affected current state through credible, permitted dated changes.
5. Generate missing eligible content within the remaining capacity and constraints.
6. Validate the complete result before committing changes.

For a generated family occupying a flat required by a later authored resident, the approved fallbacks are relocation to a suitable newly added dwelling when one is available, or a dated move away from town when appropriate (including when there is no suitable newly added dwelling). Apply the change between cases within the compatible historical interval, before the new tenancy begins. Retain the family's identity and former tenancy, relevant belongings and recorded statements; departure changes presence, not historical existence. Do not displace another established household or silently generate a conflicting tenancy to satisfy relocation.

New case authors must allow a legitimate incoming tenancy in every supported prior career, including those created before the expansion was available. A new authored resident cannot be required to have occupied a dwelling in a past interval where an established generated family lived. Use compatible dated arrival, another location or prior reservation where the required history was already protected; otherwise correct the case before release. If no valid resolution is available, the generator must stop or report a content conflict. It must not silently repurpose the generated family's identities, falsify recorded history or invalidate the incoming case.

A move, changed job or other event produced solely to accommodate an expansion must not automatically become relevant to the current investigation. The creator controls any case-critical significance.

### 10.3 Case outcomes

Procedural generation must respect explicitly supported consequences of earlier investigations. It must not autonomously create a branching alternate town history that is incompatible with future authored cases.

Future cases must remain solvable after any permitted outcome of earlier investigations, including accepted failure. The content-authoring workflow needs to consider the allowed prior states.

---

## 11. Integration with AI and investigative information

All people, including ordinary generated inhabitants, should support the same player-facing free-question mechanism.

Provide dialogue with a bounded, established personal profile and relevant knowledge, not unlimited access to the world's authored truth or future content. Generated people may discuss their lives, relationships and activities according to their information state.

The fact that a person is not relevant to the mystery does not mean they should only say that they know nothing. They can provide meaningful ordinary answers while accurately indicating uncertainty or absence of relevant knowledge.

If the player asks a generated resident about an important event, their response must be grounded in what that person is established to know, believe or have observed. Their background generation must not spontaneously create an accidental case-critical witness.

Possible relevant observations and information spread remain controlled by the scenario and the valid event/knowledge mechanisms described in the AI and investigation designs.

Keep distinct:

- Generated or authored objective state.
- The information known or believed by an individual.
- A statement made during a conversation.
- Information actually acquired by the investigation.
- The player's interpretation and the scenario's final assessment.

Do not directly promote a model's invented conversational detail into objective world history. Do not give the local dialogue model authority to modify a protected case fact.

Ordinary generation may produce coincidences and variations that feel realistic. It must not generate unrelated crimes, uncontrolled red herrings or contradictory case-critical observations. Misleading case material is authored or explicitly controlled by the mystery. An ordinary coincidence must not be evaluated as decisive evidence simply because it resembles an authored clue.

The player should not receive a visible indicator of a person's provenance, protected status or true case involvement.

---

## 12. Validation, diagnostics and failure handling

### 12.1 Generation validation

**Proposed:** validate both individual generated objects and the combined world state.

Checks should cover:

- Stable and unique identities and valid references.
- Historical availability and life status.
- Occupancy, capacity, employment and booking conflicts.
- Chronological consistency of consequential events.
- Valid relationships between people, households and locations.
- Required visual and physical asset compatibility.
- Protected facts, relevant observations and location constraints.
- Compatible object ownership, location, clothing and vehicle use.
- Availability of essential scenario information and required areas.
- Preservation of previously established history, acquired records and valid persistent state.

Automated tests can sample generation across multiple seeds and career configurations. They should compare world invariants, not require every generated town to contain identical names and possessions.

The author must review complex mystery logic independently; a finite set of generated samples is not proof of universal solvability.

### 12.2 Recoverable failure

Generation should use bounded attempts and well-defined compatible fallbacks. It must not get stuck in an infinite retry loop when the available assets or data cannot satisfy a constraint.

**Proposed:** prepare and validate changes before committing them to the persistent career. On a failed expansion transition, preserve the previous valid world and provide an actionable diagnostic.

A fallback may simplify a non-critical furnishing or choose a compatible ordinary appearance. It cannot change a fixed clue, required identity, critical location, historical event or case-specific constraint to force success.

Diagnostics should be useful for the creator and developer. Player-facing error messages should avoid revealing hidden scenario facts, future characters and protected locations.

---

## 13. Authoring workflow and extensibility

The long-term authoring workflow should support:

1. Select the location, entity, group or content area to generate.
2. Inspect applicable historical and mystery constraints.
3. Fix or restrict important values.
4. Generate a candidate result using the available catalogue.
5. Review the result, including relationships, placements and relevant dependencies.
6. Edit values and regenerate only eligible portions where necessary.
7. Validate and approve the content.
8. Publish approved definitions with the appropriate compatibility and runtime generation permissions.

The mechanism should allow new names, appearance options, household profiles, ordinary objects, clothing, vehicle types, room templates and similar content to be added without having to rewrite every existing person or location.

**Proposed:** keep generation rules and weighted selection data separate from individual scenario logic where practical. The creator can override or constrain those shared rules for a particular place, period or mystery.

An initial tool may use structured configuration, command-line utilities or editor scripts rather than a complete graphical scenario editor. The eventual player-facing availability of authoring tools, distribution and moderation of user-created mysteries are separate product decisions.

---

## 14. Development priorities and acceptance conditions

The starter specification should translate the following recommended capability order into explicit tasks and milestones. It must coordinate this work with the domain model, save system, world simulation, AI integration and asset pipeline rather than attempting to finish all generation capabilities in isolation.

| Stage | Recommended proof of capability |
| --- | --- |
| Foundation | Stable identities, shared person model, historical validity, author controls and reproducible generation of a small validated dataset. |
| Persistent background population | Generate a few households and residents in eligible dwellings, save and reload their realised state, use their established profiles in dialogue. |
| Visual and ordinary content | Generate compatible appearance, wardrobes, selected furnishings, possessions and vehicles from a small reusable catalogue. |
| Career continuity | Start with compatible preinstalled expansion content; preserve existing people and histories when adding later areas and interiors; handle an authored occupancy conflict. |
| Broader daily life | Constrained temporary visitors, routines, travel, ordinary historical transitions and larger content catalogues. |
| Authoring improvements | Convenient partial regeneration, review, diagnostics and validation for producing multiple mysteries efficiently. |

The milestones above are proposed dependency-oriented capability groupings rather than a final development schedule.

### 14.1 Observable acceptance conditions

| Test | Expected outcome |
| --- | --- |
| Generate the same authoring candidate under the same known constraints and versions. | Its relevant generated results are reproducible. |
| Approve and edit generated people during authoring. | Approved values are treated as authored content during play. |
| Leave a case character's non-critical appearance details eligible for generation. | Those details vary only within constraints; protected facts remain fixed. |
| Generate households in a partly protected apartment building. | Authored residents and observations are preserved; generated dwellings contain coherent ordinary households. |
| Start distinct careers with the same case. | Background variations may occur without changing the authored solution or required information. |
| Change the order of ordinary interviews. | Background identities and established biographies do not change because of query order. |
| Save, reload and retry. | Generated identities, relevant possessions and established case-start conditions are restored. |
| Add a catalogue asset. | Existing people and possessions are not automatically regenerated. |
| Begin an early case with later compatible content installed. | Historically applicable content is generated; future historical arrivals and constructions remain unavailable. |
| Install new expansion content during an active case. | Its established world and permitted generation catalogue remain unchanged. |
| Add an interior to an inhabited exterior-only building in a later case. | The building and household retain their identities; furnishings are compatible with established state. |
| Add authored content requiring an occupied generated dwelling. | Test relocation to a suitable newly added flat and recorded departure when there is no suitable flat. Both preserve prior tenancy, identity and acquired records; reject contradictory required past occupancy. |
| Generate an ordinary hotel guest under room reservations during an active case. | Existing locked rules and assets govern arrival/departure; no protected booking, observation, case fact or evidence is changed. Save/reload preserves realised relevant identity and acquired records survive departure. |
| Change an outfit at a suitable location. | The selection uses available clothes and respects authored requirements; ownership and past observations remain consistent. |
| Encounter an earlier case character in ordinary town life. | The same person remains identifiable, with case involvement independent of current presence. |
| Ask an ordinary resident freely about a protected event. | The answer is grounded in permitted knowledge, without inventing case-critical facts. |
| Fail to satisfy a mandatory constraint. | The system reports or safely handles the conflict; it does not commit an invalid world. |

---

## 15. Open decisions and subsequent specifications

The following decisions should remain open until suitable prototypes or technical specifications are available:

- Exact seed and independent random-stream strategy.
- Representation of fixed, constrained, excluded and generatable properties.
- Detailed demographic and household profiles, weights, naming data and historical ranges.
- Exact population density, active simulation budgets and temporary visitor generation limits.
- Initial wardrobe, body, furniture, vehicle and other asset catalogue coverage.
- Placement metadata, collision checking and furnishing validation techniques.
- Initial set of generated life events and permitted historical transition rules.
- Storage of realised generation results, provenance and content revisions.
- Creator-facing interfaces for candidate review, partial regeneration and conflict diagnosis.
- Machine-readable scenario constraints and the scope of future automatic consistency validation.
- Whether and how a later authored mystery may involve a previously runtime-generated individual.
- Scope of access to scenario creation tools for players.

These choices should be coordinated with the forthcoming content-format, technical architecture and asset-pipeline specifications. They should be designed with early vertical slices and realistic examples rather than requiring the complete future city to exist before the first case can be implemented.

**The essential invariant is that procedural generation makes the town richer and more varied without changing the solution of an authored mystery, erasing a player's established world or undermining the reliability of the investigation.**
