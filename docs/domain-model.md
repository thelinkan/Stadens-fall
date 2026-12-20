# Stadens fall — Domain Model

**Status:** Draft for review  
**Scope:** Conceptual domain model, independent of database schemas, programming languages, frameworks and serialization formats.

This document refines [Game Design](game-design.md) and the [Product Steering](../.kiro/steering/product.md) into a common vocabulary and a set of domain boundaries. It defines what the game needs to represent, how the concepts relate, and which invariants must be preserved. It is not a class specification, database design, API specification or implementation plan.

Concept names in this document are English working terms. Kiro may refine their technical names and decomposition during detailed design, provided the agreed semantics are preserved. Specific modeling alternatives identified as **proposed** or **open** require further design or approval.

---

## 1. Fundamental distinction: reality, knowledge, evidence and conclusion

The most important requirement is to keep the following concepts separate:

| Layer | What it represents | Example |
| --- | --- | --- |
| World reality | What actually exists or has happened | A person visited the hotel on a particular evening. |
| Individual knowledge | What a particular person knows, believes or remembers | A receptionist remembers seeing a person but is unsure of the time. |
| Statements and records | What a person says or what a recorded source contains | The receptionist says the visitor arrived at approximately eight. |
| Acquired evidence and information | What the investigation has secured or learned | A recorded interview and a copy of the hotel register. |
| Player reasoning | What the player infers or suspects | The claimed alibi may be inconsistent with other information. |
| Case evaluation | Whether the submitted position is adequately supported under the scenario's rules | The prosecutor requests further corroboration. |

These layers are not interchangeable. An assertion in a transcript does not become an objective fact merely because it was spoken. A fact is not necessarily known to the investigation. A player hypothesis is not evidence. An undetected trace can exist without appearing in the player's records.

The authored truth of a mystery is fixed. World events after the start of an investigation can be dynamic, but they must evolve in accordance with the case's fixed truth and prescribed constraints. Procedural world generation and dialogue AI must not contradict or overwrite that truth.

The player's reasoning must remain meaningful. Internal relationships between evidence and propositions are required for consistency and evaluation; they must not automatically expose deductions or reveal which items are decisive.

---

## 2. Identity, context and time

### 2.1 Stable identity

Persistent domain entities must have stable, unique identifiers that do not depend on names, display order, asset filenames or temporary scene instances. For example, a person remains the same person when moving to another address, changing employment, changing appearance or appearing in a subsequent mystery.

An apartment, person, vehicle, item of clothing or evidence record can be referenced by multiple other domain entities. Identity must not be silently reused for a different entity after a content update.

**Distinguish:**

- A model, definition or template that can be reused.
- An individual world instance with its own identity.
- A representation or asset used to show that instance.
- A record or observation referring to that instance.

Seven buildings created from one building template have seven individual identities. Several people may own identical coat models without owning the same coat. Two photographs of a single item are separate records referring to that same item.

Optional attributes, unknown values and approximate information must be representable. An unknown birth date, for example, must not be confused with a known date or with a person who has no birth date.

### 2.2 Temporal model

The authoritative world time is distinct from real elapsed play time. Mystery dates belong to the same chronological history of the town. Context-dependent time rates determine how much world time passes during different activities.

Domain information may refer to:

- The time an event actually occurred.
- An estimated or claimed time.
- A time interval during which an attribute, relationship, residence, role or condition was valid.
- The time an observation was made or learned.
- The time a statement was recorded or evidence was acquired.
- The historical availability of a content element.
- The installed content revision and the revision used by an active case.

Do not collapse these into one generic timestamp. A witness can give incorrect or approximate times; when the statement was recorded is separate from the time it describes.

A person who changes residence must retain the old and new residence relationships with their applicable periods. A deceased person remains an identifiable historical individual, but is no longer available as a living resident after the applicable date.

The exact time precision, interval semantics, calendar handling and representation of uncertain dates are deferred to technical design. The domain must support both exact and approximate information where the scenario requires them.

### 2.3 Scope of state

The following conceptual scopes have different responsibilities:

| Scope | Examples |
| --- | --- |
| Content definitions | Town definitions, permanent people, building templates, mystery definitions, authored historical police archive records, models, authored historical events. |
| Persistent playing world | The player's career, generated residents, individual households, vehicle ownership, recurring personal relationships, previous case outcomes and actual archived investigation records. |
| Active investigation | Current date/time, assignments, acquired evidence, conversations, current simulation state and case-specific changes. |
| Case-start snapshot | The preserved initial state and content of a particular investigation, used for a reproducible retry. |

A new world expansion is integrated **only between investigations**. An active investigation and its start snapshot retain their established content. Ordinary activity, travel, changes in weather, evidence deterioration and other valid in-case events may continue to change the active world.

Changes in installed content are not themselves events in the historical town. A newly modelled old building may exist in an earlier mystery, but a building or resident whose authored historical availability begins later must not be introduced before that date.

---

## 3. Town and spatial domain

### 3.1 Location

A location represents an identifiable place in the world. Locations may exist without a rendered or accessible interior.

Examples of location types include:

- Town, district, street, square, park and riverbank.
- Plot, building and entrance.
- Floor, stairwell, dwelling, office, shop, hotel room and other interior space.
- Room, storage area or relevant position within a space.
- Off-map or external destination when a person travels outside the modelled town.

Locations can contain or be related to other locations. For example, a flat belongs to a building and contains rooms, while a hotel room belongs to a hotel building. Addresses, geographical relationships and historical availability are separate from the current rendering state.

The final spatial model must avoid assuming that every location is physically accessible, continuously rendered or fully modelled. Navigation and visual geometry are representations of spatial entities, not the entities' sole identity.

### 3.2 Building and interior

A building is an individual physical structure with an identifiable position, history and one or more building uses or spaces. A building template is reusable geometry or configuration; it is not the individual building.

An interior may have:

- Fixed structural elements and layout.
- Fixed fixtures or authored furnishings.
- Individual movable furnishings and personal belongings.
- Relevant visibility and access conditions.
- Scenario-specific evidence or temporary changes.

A location with no modelled interior can still be a valid residence, workplace or scenario-history location. Physical exploration requires an available interior representation.

### 3.3 Premises, businesses and institutions

A business or institution is distinct from its building. Examples include the police station, town hall, hotel, restaurant, pub, shop, office-based company and laboratory.

A business can occupy premises during an applicable period, move, change ownership or cease operating while the building continues to exist. It may have employees, visitors, opening hours, relevant records and scenario-defined activities.

A hotel is a business and a set of occupiable spaces. A hotel room is a location; a guest's stay is a temporary occupancy relationship, not a new identity for the room.

### 3.4 Occupancy and access

Occupancy describes who uses a location, in what capacity and for what period. Residence, employment, hotel stays and temporary visits are examples. They must not be conflated.

Access is a separate concern. A person may occupy or own a property, and the player may or may not have permission to enter it. A modelled location is not automatically publicly accessible. Case-relevant permissions and authorisations can change access during an investigation.

---

## 4. Person and social domain

### 4.1 Person

A person is a persistent identity, independent of whether the person was authored, generated, currently visible, present in the town, or alive at the current historical date.

Potential person attributes include:

- Name and birth information.
- Life status and relevant historical events.
- Height, weight, eye colour, hair colour, hairstyle, shoe size and other physical characteristics.
- Occupation, interests, preferences and background.
- Personality and relevant personal circumstances.
- Residence, workplace and other affiliations.
- The items the person owns or uses.
- Knowledge, memories and interpersonal relationships.

Not every person needs every attribute to be explicitly defined in the early releases. Any derived or generated attribute must remain consistent with fixed case requirements.

### 4.2 Appearance, clothing and equipment

Distinguish the person's semantic physical attributes from their rendered appearance. Relevant attributes may be used in witness descriptions even where a simplified model is only an approximate representation.

Appearance can change through dated events, age or scenario-controlled changes. Adding more visual assets must not silently change existing persons.

A garment, shoe or accessory can be an individual object with a model, colour, attributes, owner, location and wearer. A person's wardrobe consists of owned or available garments. The current outfit depends on context, weather, activity and established history.

Case-relevant historical clothing must be representable separately from the person's current outfit. New assets do not replace the identity of an existing garment.

### 4.3 Relationships, households and affiliation

Represent relationships independently of the individuals' current roles in a mystery. Relationships may be directed, mutual, asymmetric, historical or uncertain in the information known to particular characters.

Relevant examples:

- Family, household and partnership relationships.
- Friendship, professional association, acquaintance or conflict.
- Employment and organisational membership.
- Ownership, tenancy and temporary occupancy.
- Trust and attitudes toward other known people or the police.

A household is a dwelling-related social unit, not necessarily a group with one surname or a single family relationship. Its belongings and occupancy may change.

An employment relationship is distinct from a person's occupation. A person can be unemployed, change employers or hold more than one relevant role without losing their identity.

### 4.4 Roles and case involvement

Witness, suspect, victim, investigative colleague and perpetrator describe a person's role in relation to a specific context or case. These are not immutable person types.

Keep actual involvement, publicly known role and the player's current suspicions separate. A person can be suspected without being guilty, and one person may be relevant in several capacities. A person who is irrelevant to one case may be important in a later case.

Not every resident is a witness to an event. The system should not assign observations simply because a player chooses to interview someone.

### 4.5 Activity, routine and current state

A person may have regular activities, goals, appointments, locations, destinations and availability. Their actions may be affected by case rules and prior interactions.

Current mood, tiredness, irritation, cooperation and trust are dynamic state rather than permanent identity. Personality represents more stable characteristics; it should not be confused with a temporary emotional response.

Represent physical presence, travel and meaningful off-site activities at the fidelity required by the game. A resident may be working in a building with no accessible interior or travelling outside the town.

**Proposed:** use a common activity/event interface so that a person may have both a regular schedule and case-specific changes without creating separate person types.

---

## 5. Time-dependent events

An event represents something that happens or happened, with relevant participants, locations, time and effects.

Examples include:

- A birth, death, move, relationship change, employment change or journey.
- An authored event before the start of the investigation.
- A scheduled meeting or visit.
- An interview, request, evidence collection or completed analysis.
- A change in weather or a case-controlled loss of an opportunity.
- Information being communicated to another person or published.

Separate objective events from claimed events. A person saying that they attended an appointment is an assertion about a possible event; the statement itself is also an actual communication event. These must not be merged.

Historical events may be referenced by future cases, and state updates between investigations must respect the chronology. The world does not require continuous simulation of every intervening moment.

An event may be authored, scheduled, generated within safe constraints, or caused by the player's actions. The event's provenance and scope must be distinguishable when relevant. Authored case facts must not be overwritten by conflicting generated events.

---

## 6. Facts, propositions, observations and knowledge

### 6.1 Semantic concepts

The system needs a representation of propositions that can be referred to independently of the exact Swedish sentences used by a witness or report.

A **proposition** is a claim that can be supported, contradicted or considered, for example: "Person A was at the hotel on the evening in question."

An **objective fact** represents what actually holds in the world within the relevant scope. The proposition layer is close to, but not identical to, the objective fact layer: the same proposition can be true, false, not established or not relevant to the author's defined facts.

An **observation** represents what an individual or recording source perceives or captures. It may be limited, ambiguous or incorrect as an interpretation of reality.

A **knowledge or belief entry** represents information available to an individual. It may arise from direct observation, communication, prior experience, an inference or another defined information source. It may be wrong.

A **statement** is what a person communicates on a specific occasion. A statement may be consistent with their belief, deliberately contrary to it, incomplete or evasive.

A **record** is a preserved source such as a guest register, report, image, message, receipt or interview transcript. It can contain several statements, observations or other pieces of information.

### 6.2 Individual information state

A person's information state must be independent of the global world truth and of other persons' information states.

Relevant properties include:

- The subject matter or referenced proposition.
- What the person observed, was told, believes or remembers.
- When and from whom that information was obtained, if known.
- Whether the person's information is certain, approximate, incomplete or mistaken.
- Any scenario-defined reason to conceal it.
- Circumstances under which the person may disclose it.
- Prior statements made to others.

Knowledge, willingness to disclose, and what was actually said are separate. A person may know a fact and refuse to discuss it; another may willingly give an incorrect account. Both cases are distinct from a person having no knowledge at all.

Information may spread through defined contacts, public communication or other permitted events. A later witness may have heard a newspaper report rather than personally observed something; the source distinction should remain available where relevant. Information spread must respect the scenario's allowed scope.

### 6.3 Uncertainty and contradiction

Do not assume that every piece of information is a precise boolean value. Some observations have uncertain identities, approximate time intervals, partial descriptions or limited confidence.

A contradiction is a semantic relationship between propositions or pieces of information in context. Two accounts using different words may express the same proposition; two similar-looking statements can differ in meaning. A witness's uncertainty is not automatically a lie.

**Proposed:** model an explicit relation between an information item and a proposition, such as supports, contradicts or qualifies. Multiple relationships in either direction must be possible. Technical representation and inference rules are deferred.

In particular, the absence of a stored fact is not evidence that the proposition is false. Use explicit authored truth or defined simulation state when the distinction matters.

### 6.4 Illustrative relationship

Consider an entirely fictional example:

| Layer | Information |
| --- | --- |
| Actual event | Person A visited the hotel at a defined time. |
| Observation | A receptionist saw someone who resembled Person A, at an approximate time. |
| Belief | The receptionist believes the visitor was Person A. |
| Statement | The receptionist says that A was there at around eight. |
| Preserved record | A recorded transcript contains this statement. |
| Additional source | The acquired hotel register provides another relevant piece of information. |
| Player hypothesis | The player's interpretation of the claimed visit and other acquired evidence. |

The interview statement does not itself establish that the visitor was Person A. The game must preserve this chain without automatically telling the player which conclusion to draw.

---

## 7. Physical objects, evidence and records

### 7.1 World object

A world object is an individual identifiable item or fixture. It may have owner, holder, location, attributes, model, condition and history.

The same basic model can represent clothing, furnishings, documents, household items and other objects. Not all objects are evidence. Objects can exist without having been inspected or registered.

Asset identifiers do not substitute for the identity of an individual object. The item's semantics, for example colour, size or other characteristics, are not solely determined by a visual mesh.

### 7.2 Observation and evidence source

A source from which information may be obtained can be a visible trace, object, document, person, recording, registry or another authored source. An available source is not equivalent to evidence already acquired by the investigation.

A source can change condition, be moved, become inaccessible or disappear. The author defines relevant consequences and uncertainties when necessary. A previously acquired record or sample may remain available after the original source disappears.

### 7.3 Acquired evidence

Evidence acquired by the investigation is its documented material, record or result. Acquiring evidence may create a reference to a source, a photograph, a secured item, a copy of a document, an interview transcript or another appropriate record.

Relevant data includes:

- Source and original location or context, where known.
- Collection or receipt time.
- Responsible person or completed action.
- Current custody, location or access status where relevant.
- Integrity, quality or limitations defined by the case.
- Acquired records and results derived from the source.

Distinguish the original object, any acquired or preserved material, and the later results of analysis. Several analyses can refer to the same secured object or source.

### 7.4 Analysis and report

An analysis is a defined examination or comparison, usually performed by a suitable specialist. The resulting report may contain multiple information items, observations, limitations and conclusions.

Potential examinations, prerequisites and results should follow the scenario or applicable domain rules. Scenario-relevant uncertainty is authored rather than independently invented by an AI or arbitrary random process.

An analysis report is an information source, not a proof of guilt. Acquired evidence may support some propositions and contradict others.

### 7.5 Evidence assessment and player notes

The investigation record contains acquired material and the player's annotations, selected associations and hypotheses.

A player's interpretation must be stored separately from source content so that the original records remain available. A mistaken note must not alter reality or rewrite an interview.

The player-facing record must not automatically expose internal relevance labels, solution conditions or facts not acquired during the investigation. Detailed interface assistance and evidence-linking mechanics remain to be designed.

### 7.6 Police archive

An archived investigation is a historical record of police work, not an active investigation or a playable mystery definition. It has a stable archive identity, a historical case date or period, a recorded case number and status where applicable, associated people/places or recorded identifiers, and zero or more accessible source records. Reports, interview statements, historical notes, photographic records, specialist findings and closure decisions can use the existing record/source concepts.

Distinguish two origins: authored historical files supplied by content and the actual preserved records and outcome of a completed or accepted-failure playable case in this career. Use a distinct archive identity or reference to the played case identity; do not generate a canonical archive record for a played outcome that never occurred. Partial archives are valid; recorded conclusions can be mistaken or uncertain and do not establish objective truth. References to people, addresses, vehicles and other entities preserve the historical context, even when their current state has changed.

Recorded archive metadata and documents are separate from visibility, permission and acquisition in the active investigation. An accessible result may be explicitly cited or preserved as evidence, retaining its original archive identity, source/revision, historical date and current acquisition or reference context. Merely finding or reading a record does not make it an acquired source in the current case. Archives must not contain hidden solution-only material as ordinary police records. See Investigation Design §9.4.

---

## 8. Interviews and communication

An interview is a recorded interaction involving an interviewer and one interviewee. The interviewer may be the player or an assigned colleague. Other kinds of communication can represent spontaneous reports, telephone contact, news publication or messages.

An interview may include:

- Participants, time and relevant context.
- Questions in sequence.
- Evidence or previous statements referenced during the interview.
- Responses, expressed in Swedish text and optionally speech.
- A transcript or recording reference.
- Individual statements or information items derived from the interaction.
- Changes to the interviewee's attitude and relevant knowledge.

The transcript represents what was said. Structured references support retrieval, consistency and later evaluation but must not silently rewrite the spoken or typed account.

The AI dialogue layer has access to the relevant person's permitted information and interaction context, not indiscriminately to all hidden facts. A generated response must be consistent with the character's allowed information and case constraints. The architecture must provide an independent way to validate or restrict assertions; a prompt alone is not sufficient as the final source of truth.

**Proposed:** preserve structured references to allowed statement content alongside natural text, while preserving the original transcript even when interpretation is ambiguous. The precise protocol and validation strategy belong in the AI-design document.

---

## 9. Investigation operations and resources

### 9.1 Investigation and assignment

An investigation is the active police case, distinct from its reusable mystery definition. It has a case identity, start date, assigned personnel, acquired information, tasks and an eventual outcome.

An investigative action can be performed personally or delegated where appropriate. Potential aspects include:

- Action type, target and purpose.
- Requesting and responsible person.
- Required permissions, personnel or other prerequisites.
- Requested, started, expected and actual completion time.
- Current status, result or reason it cannot proceed.
- Evidence, reports, communications or world changes resulting from it.

Examples include interview requests, specialist examinations and other record requests. The domain must support pending, completed and failed or unavailable actions without assuming that every operation is instantaneous.

Exact task states, cancellation rules and prioritisation belong in feature design.

### 9.2 Resources and permissions

Available colleagues, specialist time and other investigative resources can differ between mysteries. A resource may have limited availability, already assigned work or other scenario-defined constraints.

A request or authorisation is separate from the operation it permits. The authorisation may depend on the acquired case information and scenario rules. The player may submit an inappropriate or unsuccessful request; this must not automatically result in a failed investigation.

Physical access and police authority are contextual. The game applies its own simplified investigative rules and should not be presented as an authoritative model of real-world procedure.

### 9.3 Public communication

A public request for information is an investigative action. It can have a defined audience, release time and information disclosed. Resulting tips are acquired sources rather than automatically verified facts.

Publication, spontaneous reports and communication between persons may affect character knowledge and later statements under scenario-defined rules.

---

## 10. Mystery definition, active case and outcome

### 10.1 Mystery definition

A mystery definition contains or references:

- Its stable identity, authored historical start, mandatory latest completion deadline and compatible world context (Content Format §7.1).
- The objective underlying case facts and events.
- Relevant persons, objects, locations and initial information.
- Case-specific knowledge, disclosure rules and misleading circumstances.
- Defined evidence sources, examination results and time-dependent conditions.
- Available resources, permissions and permitted operations.
- Conditions governing successful resolution and failure.
- Any first-case or scenario-specific guidance.

Case truth and solution-only content must be distinguished from material accessible through normal play. The definition does not contain the player-specific generated town or the player's acquired investigation record.

### 10.2 Active case

An active case is an instance of investigation using a particular mystery definition and an established world state. It contains current simulation time, acquired information, visits, interviews, actions, open tasks, annotations, resource state and any valid in-case world changes.

Two attempts at the same mystery share the authored truth but can have different investigative outcomes.

### 10.3 Hypothesis and submission

A hypothesis is the player's interpretation or accusation, not an objective event. A submission to the prosecutor includes the selected suspect and supporting evidence. The player remains responsible for the conclusion rather than receiving an automatically selected solution.

The game must allow qualitative evaluation, including success, a request for supplementation, rejection or closure under appropriate conditions. Suspecting the wrong individual need not instantly terminate the investigation.

Do not encode a single compulsory list of collected items when a case legitimately supports alternative sufficient paths. The detailed representation of sufficiency, competing evidence and evaluation rules must be defined in the investigation-design document.

Multiple perpetrator support must not be structurally precluded. Exact submission and completion rules for such mysteries remain open.

### 10.4 Outcome and solution access

A case outcome records whether the investigation was successfully concluded, failed or otherwise remains in progress under the applicable rules. It is distinct from the hidden objective solution.

The complete authored solution is available for voluntary viewing only after a successful investigation. Rejection, failure, a request for supplementation and restoring a backup must not disclose it.

---

## 11. Career and continuity

A career associates the persistent player character, world instances, established content and chronological history of played cases. The player character has an age and appearance independent of current role or clothing.

Career progression must follow the mysteries' defined chronological order, beginning with the first case. The next case becomes eligible after the current case is successfully concluded or its failure accepted. The domain must not permit skipped or out-of-order cases, or allow later case outcomes to be merged into an earlier restored career state.

Case outcomes, actual preserved investigation records and selected consequences may be carried forward. Archive records from a player's earlier case belong to that career, not the authored mystery definition; restoring an earlier save must not merge archive entries from the later timeline. The scenario and continuity rules control consequential effects. They must not create a situation in which a later case cannot be solved solely because of an earlier outcome.

The world can advance across the interval between consecutive mysteries, applying authored historical changes and permissible generation. The next case's start must be strictly later than the previous case's latest completion deadline; chronological progression must not reverse time. Closure at the deadline is governed by Investigation Design §10. There is no requirement to simulate a playable private life or every intervening day.

A preserved case-start snapshot must reference enough state and content to recreate its original starting circumstances. Retrying a failed investigation must not replace its initial generated residents or furnishings, apply newly installed expansion content or revise the authored solution.

---

## 12. Content provenance and generation

The model must distinguish authored data, reviewed generation at authoring time, generated background state persisted in a career, and changes produced by legitimate game events.

For relevant generated properties, the author can provide a fixed value, a restriction or permission to generate within safe bounds. Nearby residents whose activities or absence matter to the logic of a mystery must be authored or reviewed and fixed accordingly.

When an author reviews and approves generated material, that material becomes authored content for the purposes of consistency. It should not be regenerated at play start simply because its origin was procedural.

Background persons and their items must have stable instance identities in the career. New catalogue assets may be used for future generation; they do not justify silently changing existing entities.

When new authored residents require a dwelling or role that an existing generated resident occupies, the historical transition should preserve the existing person's identity and records. An authored reservation can take precedence, with a compatible relocation or departure at the appropriate time.

The detailed generation algorithms, stable seed strategy and collision handling are defined separately in the procedural-generation and world-model documents.

---

## 13. Transport, vegetation and environment

### 13.1 Transport

A vehicle model is distinct from an individual vehicle. Relevant instance data can include owner, registration, colour, characteristics, location, status and current use.

Transport may include personal vehicles, police vehicles and later public transport. A journey may associate a person, mode, origin, destination and applicable time; it need not always include a continuously rendered route.

Public transport lines, stops, timetables and passenger behavior are future domain extensions. Their details need not be implemented to provide a credible initial world.

### 13.2 Environment

Weather, historical date, season, vegetation state and visibility may influence current conditions, scripted observations and evidence availability.

Some environmental characteristics are fixed to a place or object, while others vary over time. A tree can retain its individual identity while changing its seasonal foliage. An author may prescribe a particular state if it matters to an event or witness observation.

The domain describes the relevant condition independently of whether that condition is visualised with a separate mesh, a shader or another technique.

---

## 14. Cross-domain invariants and test implications

The following rules should guide future feature design and validation:

1. Objective facts, individual beliefs, statements, acquired evidence and player deductions remain distinguishable.
2. An individual's identity survives changes of name, role, employment, residence or appearance.
3. Historical validity is evaluated against the current world date rather than the content release date alone.
4. Unknown information is not equivalent to false information.
5. The same source can contain several information items; several sources can relate to the same proposition.
6. Existing generated people and individual objects are not arbitrarily regenerated when more content is installed.
7. Authored case requirements take precedence over generated background content.
8. Dialogue cannot grant a character knowledge merely because the hidden fact exists in the case definition.
9. Acquiring a document does not automatically give the player a correct interpretation of it.
10. Degradation of an original source does not necessarily invalidate separately preserved material.
11. Active case content and case-start backups are stable across installed content expansions.
12. Earlier case outcomes cannot make a later case inherently unsolvable.
13. A failed investigation cannot reveal the full solution.
14. Rendering, scene hierarchy and model catalogue identifiers cannot be the sole representation of game-domain identity or truth.
15. Career progression follows the defined chronological case order without skipping; restored saves retain their own historical state.

Early tests should use a small artificial scenario and verify these distinctions without requiring the full 3D town. Examples include two witnesses with different accounts, an evidence source that supports several propositions, a dated move of a resident, acquired information remaining available after loss of its source, and restoration of a case-start snapshot. Exact implementation and milestone acceptance criteria belong in the relevant specifications.

---

## 15. Decisions reserved for subsequent specifications

This document intentionally does not settle the following:

- The concrete database schema or object/class hierarchy.
- The formal syntax for facts, propositions, uncertain times or information-source relationships.
- The scope and implementation of automated inference, and the exact mechanisms for validating AI-generated dialogue.
- The details of simulation scheduling, current state transitions and time resolution.
- The data format and merge protocol for city and mystery packages.
- The precise evidence-sufficiency model, prosecution evaluation algorithm and rules for multiple perpetrators.
- Detailed tracking of permissions, custody and task lifecycle.
- The generation algorithms, deterministic seed strategy and model-fitting techniques.
- UI layouts, degree of automatic information extraction and field-access rules.

These are not invitations to change the approved game design. They are implementation and product-design questions to be resolved in the appropriate documents and milestones. In particular, evidence evaluation must not introduce a visible point-collecting game, and automation must not take over the player's central task of reasoning about the mystery.

