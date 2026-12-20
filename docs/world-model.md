# Stadens fall — World Model

**Status:** Draft for review  
**Scope:** Persistent town, historical continuity, spatial organisation, population, daily life, environmental conditions and world expansion.

This document refines [Game Design](game-design.md), [Domain Model](domain-model.md) and [Product Steering](../.kiro/steering/product.md). It describes the intended world model throughout the lifetime of *Stadens fall*, not the minimum feature set of the first release.

The world provides the setting in which investigations take place. It must support the controlled truth of authored mysteries while giving the player the impression of visiting a town that exists independently of those mysteries.

Requirements in this document follow the established game design. Items marked **proposed** describe recommended design directions rather than approved technical decisions. **Open** items are reserved for later specification. Examples are illustrative, not canonical town history or case content.

The detailed generation algorithms belong in `procedural-generation.md`. Content package formats, technical architecture, asset production, city planning and development milestones will be addressed separately.

---

## 1. World design principles

1. **A small living world is preferable to a large empty world.** Expand the town at a rate at which its inhabitants, businesses, traffic, interiors and daily activities can remain credible.
2. **The town is persistent.** Buildings, addresses, persons, businesses and possessions can recur across investigations. The player should recognise places and people from earlier cases.
3. **The town has a history.** People age, move, change employment, travel and die. Buildings and businesses can change over historical time.
4. **Authored mystery truth takes priority.** Simulation, background generation and presentation must preserve the facts and constraints of an investigation.
5. **Appearance is not importance.** An ordinary flat, pedestrian or parked vehicle must not reveal whether it is relevant to the case merely by looking more or less detailed than other world content.
6. **Expansion does not invalidate continuity.** New content is integrated only between cases, and must preserve valid existing identities, histories and player-acquired records.
7. **Simulate what matters.** The world needs believable activities and consistent investigative information, not a fully simulated society or economy.
8. **World data is separate from the engine.** The executable provides capabilities for loading and simulating separately defined town and mystery content.
9. **The world is semi-open.** Exploration is free within the available and accessible area during an active investigation. There is no general free-roam career mode between completed cases.

The setting is a fictional Swedish town in modern times. Its geographical location within Sweden is unspecified. Player-facing locations, signs, businesses, administrative terminology and ordinary dialogue should be Swedish and appropriate to the historical period.

---

## 2. World state and chronology

### 2.1 Distinct dimensions of time and availability

The game must not conflate content publication with fictional history.

| Concept | Meaning |
| --- | --- |
| Historical date | When an event takes place in the fictional town. |
| Historical validity | When a building, business, residence, object, person or relationship exists or is applicable. |
| Installed content | The town definitions, mystery definitions and assets currently available to the installation. |
| Integrated world content | The compatible content incorporated into this particular career. |
| Active case revision | The content and definitions established when the current case began. |
| World simulation time | The current date and time during an active investigation. |
| Real time | The elapsed time experienced by the player. |

For example, the developer may add a hotel interior with the third mystery. If the hotel already existed at the time of the first mystery, a new career started with the third release installed may include that interior during the first mystery. A hotel employee who is defined to be hired after the first mystery must not appear prematurely.

Conversely, an extension that represents a building historically constructed after the first case cannot be present in an early case merely because its model is installed.

The first case's precise date and location remain part of future content design. The years used in the examples below do not establish canonical dates.

### 2.2 Chronological career progression

A career begins with the first mystery and progresses through the defined chronological sequence. Arbitrary case ordering, skipping cases and isolated selection of a later mystery are not supported.

A completed investigation may end successfully or in accepted failure. The player may then progress when the next mystery is available. If no further mystery is available, the career waits for new content rather than continuing as an unrelated life simulator.

Every mystery occupies a non-overlapping authored investigation window (Game Design §12; Content Format §7.1). On progression, advance to the next mystery's historical start date after the previous deadline, never backwards in fictional time. Apply relevant changes during the interval without requiring playable or continuously simulated intervening days.

The chronological sequence establishes a common authored history. It does not imply that every player achieves identical investigation outcomes or has identical generated background residents.

### 2.3 World scope

| State layer | Examples | Persistence |
| --- | --- | --- |
| Town definition | Streets, addresses, buildings, premises, historical events, capacity and authored inhabitants. | Separately distributed content. |
| Mystery definition | Historical events, case-critical facts, restrictions, characters and conditions. | Separately distributed content. |
| Career world | Generated residents, individual households, vehicle identities, possessions and previous outcomes. | Preserved in the career. |
| Active world | Date/time, current activities, travel, weather, access state and case-specific changes. | Preserved in investigation saves. |
| Case-start snapshot | Established content and initial career, simulation and investigation state. | Preserved independently for a reproducible retry. |
| Runtime presentation | Loaded scene instances, animation state and other transient representations. | Reconstructible where not consequential. |

A definition is not an individual instance. A scene instance is not the authoritative identity of a person or location. Rendering or unloading an area must not create, destroy or alter its logical occupants.

Historic records remain meaningful even when the objects, premises or persons to which they refer no longer exist in the present.

---

## 3. Content integration and expansion

### 3.1 Separate engine and world content

The executable must not require the city and its complete future set of mysteries to be hardcoded into engine logic.

The town definition describes spatial organisation, historical availability, authored residents and other world content. Each mystery has its own definition referring to the shared town and to the game capabilities it needs.

Content may require a particular engine capability or minimum compatible executable version. A compatible engine should be able to load newly authored town content without requiring every added building and person to be implemented as special-purpose engine code.

**Proposed:** use a versioned content manifest and explicit dependencies for town data, case definitions and associated asset catalogues. Compatibility checks should happen before a new case or career is initialised. Incompatible required content must produce an explicit error or prevent progression rather than silently substitute missing facts or regenerate important entities.

The exact package boundaries, data format, compatibility strategy and content retention mechanism are open for technical design.

### 3.2 Starting a new career

When a player starts the first mystery, the career should incorporate all installed, compatible city content that is applicable to the first mystery's historical date and does not violate its constraints.

This includes suitable later-added neighbourhoods, previously existing buildings, roads, interiors, businesses and people, even if they are unrelated to the first investigation.

The player should not be required to use an obsolete or artificially restricted version of the town merely because an earlier mystery is being played.

The game must not introduce people earlier than their authored arrival, display anachronistic buildings or vehicles, or expose knowledge and events from future mysteries.

### 3.3 Integrating a subsequent expansion

New areas, roads, interiors, people and other expansion content may be installed while an investigation is in progress, but must not be incorporated into that investigation.

The active case and its saved states continue to use their established content. An ordinary arrival of a visitor, a scheduled move or a case-controlled weather change is not an expansion update; such events may occur within a case according to its established rules.

**Proposed transition process** when the next case begins:

1. Verify that the previous case was completed or its failure accepted, and that the next chronological case is available.
2. Determine the next case's historical date and compatible installed content.
3. Evaluate authored historical transitions and required constraints in chronological order across the intervening period.
4. Retain the existing world identities and realised state wherever they remain historically valid.
5. Identify newly available places, interiors, businesses, authored characters and other missing content.
6. Resolve conflicts between existing generated state and authored reservations or historical events without silently replacing established identities.
7. Generate only missing eligible background content under the new constraints.
8. Apply permitted consequences of previous investigations and initialise the new case's required conditions.
9. Validate the resulting world and case consistency.
10. Establish the active content revision and preserve the case-start backup before interactive play begins.

These steps describe the required semantics, not an implementation sequence of particular database operations. Chronological event dependencies take precedence over the order of the list.

**Proposed:** transition preparation should be atomic or otherwise recoverable. A failed validation or interrupted transition should leave the last valid career state recoverable.

### 3.4 Example: expansion during a career

Assume the following illustrative releases:

| Release | New content | Historical applicability |
| --- | --- | --- |
| Case 1 | Original square, police station, shops and several residential buildings. | Exists at the start of Case 1. |
| Case 2 | Hotel interior and adjoining street. | Hotel and street already existed before Case 1. |
| Case 3 | New blocks, a resident who moves into town later, and a newly constructed office building. | Blocks existed before Case 1; the move and office construction occur later. |
| Case 4 | Further streets and additional interiors. | Determined individually by historical definitions. |

A new player with Cases 1–3 installed starts Case 1 with the historically compatible blocks, hotel interior and adjoining street available. The resident who moves in later and the office building whose construction is in the future are not present at this earlier date.

When Case 4 is released during Case 3, nothing is added to the active Case 3 world. Once Case 3 is concluded, starting Case 4 incorporates eligible missing content. Residents already generated for the original blocks keep their identities; their households and belongings are not regenerated because the world has grown.

A different player who started Case 1 with only its original content can acquire the same town areas progressively at subsequent case boundaries. Their generated background population can legitimately differ from that of the first player.

### 3.5 Existing content revisions

Additive content should be the normal expansion strategy. Supporting revisions to existing buildings and data is also important, but must not reinterpret established gameplay history.

Historical renovation, demolition, change of use or relocation can be represented as dated world events. A harmless asset improvement is not necessarily a change in fictional history; it must nevertheless respect active-case content isolation and the meaning of recorded observations.

The meaning of an address, object or historical observation must not change accidentally when an asset is replaced.

**Open:** compatibility policy for corrections to previously released authored facts, retention of old package versions for active saves and retries, and support for engine upgrades affecting already initiated mysteries.

---

## 4. Spatial organisation

### 4.1 Locations and spatial hierarchy

The town needs an addressable logical spatial structure that can exist independently of the visible 3D geometry.

Potential levels include:

- Town and off-map destinations.
- Districts, streets, public spaces and plots.
- Buildings, entrances and stairwells.
- Floors, dwellings, business premises and other separately accessible spaces.
- Rooms, storage areas and relevant positions within those spaces.

A building can have several entrances and multiple independent premises. A mixed-use building may contain street-level shops, offices and apartments.

Addresses, spatial containment, connections and navigation geometry serve distinct purposes. A witness may refer to a particular address even when that location has no accessible interior. References must continue to resolve when a street receives an expansion or the building's visual representation is updated.

Stable identifiers are required for individual places and buildings. A repeated building template does not make two addresses the same place.

### 4.2 Physical accessibility

The town includes both publicly accessible outdoor areas and buildings that have only external representations.

A location is physically enterable only when an appropriate interior is available and the player has the necessary access. The existence of a residence, hotel room or workplace does not imply a rendered or traversable interior. Nor does an available interior imply unrestricted police access.

Access conditions may depend on opening hours, the occupant's consent, applicable authorisation, locks or scenario-controlled restrictions. Investigation-specific authority and permission rules belong in [Investigation Design](investigation-design.md).

Residents may occupy or visit locations without modelled interiors. Their logical activity and availability must remain consistent with the world even if that activity is not rendered.

Never place essential evidence behind an unmodelled boundary unless the scenario provides an intended alternative means of acquiring it, such as a colleague's report or a delivered record.

### 4.3 World boundaries

The accessible area should use believable boundaries where possible: a river, a natural edge, a street continuing toward an unmodelled district, or another spatial transition.

**Proposed:** distinguish an accessible route from a connection leading to an abstract outside destination. Residents may arrive from or leave through a logical connection without requiring the surrounding region to be rendered.

The visual treatment of the edge, streaming strategy, map scale and presentation of inaccessible streets remain open. The game must avoid communicating that an inaccessible area is necessarily suspicious or unrelated to the investigation.

### 4.4 Places and organisations

Businesses and institutions are separate from physical premises. A restaurant can close, change owner or move while its former building remains. A resident's occupation, employer and workplace location are not interchangeable.

Properties needed for believable world activity include opening hours, staff, location, ordinary visitors and relevant services. Important records may refer to a premises, business, employee, visitor or booking at a particular historical time.

The first version need not model accounting, supply chains, product inventories or commercial competition. Such details are introduced when needed for a particular investigation or credible presentation.

---

## 5. Interiors and physical objects

### 5.1 Layers of an interior

| Layer | Examples | Intended ownership |
| --- | --- | --- |
| Structural layout | Walls, doors, windows, stairs, rooms. | Building/interior definition. |
| Fixtures | Kitchen cabinets, fixed lighting, built-in storage. | Authored or fixed building state. |
| Standard furnishings | Office desks, hotel beds, pub tables. | Premises definition or persistent instance. |
| Household-specific furnishings | Sofas, children's furniture, bookshelves, decorations. | Persistent household or dwelling state. |
| Personal possessions | Shoes, photographs, bags, clothing, papers. | Individual or household possessions. |
| Case-controlled details | Relevant documents, damaged objects, traces or defined object positions. | Authored mystery and resulting investigation state. |

These layers are conceptual. A given piece of furniture may be individually authored, generated or later modified depending on its role.

A residential interior should retain its realised furnishings in the saved world. An older couple, a student and a family with children may use the same floor plan but have different possessions and decorating choices. Changes of occupancy may produce a legitimate change in furnishings.

An office or public institution can use largely fixed interiors with persistent individual objects where required. Not every interior needs unique geometry and furnishings.

### 5.2 Reuse

Building components and interior templates should be reusable. A future residential development could contain six or seven almost identical multi-storey apartment buildings based on one architectural template, with individual addresses, occupants and furnishings.

Reuse should reduce production cost without making the town mechanically repetitive. Moderate variation in colours, condition, signs, balconies, vegetation, ordinary vehicles and furniture can give otherwise similar buildings distinct identities.

A later mystery can add a modelled interior to a building that was previously represented only by its exterior, without creating a new building identity or losing its existing history.

### 5.3 Information encountered in the world

Physical items may contain information relevant to an investigation, but their existence does not automatically make that information part of the player's records.

A player may read a note during a visit to a dwelling. If the note is neither photographed nor taken into police custody, the original must remain the source for reading it again. The player may remember it or make an authorised player note, but the game must not silently preserve a complete copy.

Ordinary world changes can alter the location or current state of an item, subject to scenario constraints. Acquired photographs, transcripts and other preserved records must continue to refer to the original object and historical state even if the physical source later becomes unavailable.

Background objects should provide credible ordinary clutter and context. They must not be visually distinguished as irrelevant, and their generation must not introduce contradictory case evidence.

---

## 6. Population and identity

### 6.1 Person provenance, presence and case involvement

All inhabitants and visitors use the same underlying person model, regardless of origin, duration of presence, narrative importance or role in the current case. These are independent dimensions, not mutually exclusive person types.

| Dimension | Examples | Continuity |
| --- | --- | --- |
| Provenance | Manually authored, reviewed authoring-time generation, runtime generation. | Preserve the person's identity and any relevant provenance. Reviewed generation becomes authored content once approved. |
| Historical presence and availability | Permanent resident, temporary visitor, temporarily absent, moved away, deceased. | Changes according to applicable dates and life events. Preserve the person's historical identity and records. |
| Narrative recurrence | Newly introduced character, previously established character, recurring authored character. | A character may recur in later mysteries without remaining relevant to the investigation. |
| Case involvement | No involvement, witness, suspect, victim, perpetrator, colleague or another applicable role. | Defined separately for each mystery and context. A person may have multiple roles, and the player's suspicions must remain distinct from authored truth. |

The terms *authored recurring person* and *authored case character* describe overlapping narrative uses of the same kind of persistent person. They must not be implemented as mutually exclusive or permanent character classes.

An existing authored resident can become a case character in a subsequent mystery, and a character introduced for a particular case may become a recurring resident or visitor after that case concludes. Case completion does not remove a person from the town or reset their identity, history, relationships, appearance, possessions or relevant memories. Their subsequent presence and availability must follow authored historical events, legitimate life events and permitted case consequences.

For example, an established restaurant owner may have no connection to Case 1, become an important witness in Case 3, return to ordinary daily activities in Case 4 and become the victim of a later mystery. Similarly, a person introduced as a suspect in Case 2 may continue living in the town after the investigation concludes, provided their circumstances allow it. Neither transition creates a new person identity.

Runtime-generated residents remain subject to the background generation constraints. A randomly generated identity must not be assumed to satisfy a fixed authored case role across different careers. Any future mechanism for involving existing generated people in an authored case must preserve scenario consistency and stable identity.

All persons may be approached for dialogue when their current presence, availability and the interaction rules permit it, irrespective of their importance to the current case.

Persons whose possible observations, absence or relationship to a victim are material to an authored mystery must be authored or explicitly reviewed and fixed. This includes the victim's neighbours as appropriate, even when they saw nothing or were away.

For example, an eight-flat stairwell might contain four explicitly defined residences with fixed people and four generated background households, provided the latter cannot alter the required mystery logic. A randomly generated tenant cannot be allowed to contradict a fixed claim that depends on knowing who was present in that stairwell.

### 6.2 Individual and household state

Each resident has an identity independent of current address, job, age, physical presentation or role in a case.

The persistent person model supports relevant physical and social attributes, such as:

- Name, life status and birth information.
- Height, weight, eye colour, hair colour, hairstyle and shoe size.
- Residence, household, occupation, workplace and relevant relationships.
- Personality, preferences, agenda and regular activities.
- Possessions and access to vehicles.
- Knowledge, memories and significant past events.

A household can contain an individual, partners, relatives, unrelated adults or children. Household membership, personal relationships and tenancy are related but separate concepts. Residents do not all need to be employed, and jobs are not synonymous with occupations.

Residents should be assigned credible fixed homes and workplaces where applicable, including locations with no accessible interiors. Temporary locations arise through travel and daily activities, rather than replacing permanent home and employment information.

Population density should reflect the available housing, premises, daily activities and technical budgets. The goal is not to generate the statistical population of a full Swedish municipality.

### 6.3 Appearance and wardrobe

A person's semantic attributes are distinct from the mesh, texture, clothing and other assets currently used to render that person.

Appearance needs to support gradual addition of body types, hair colours, hairstyles, facial characteristics, clothes, shoes and accessories. Existing people must not acquire a different appearance merely because a catalogue expands. A rendered approximation must not contradict a case-critical authored description.

A person owns or has access to a wardrobe. Their current outfit is a selection of garments worn in the current situation. The same person may wear outdoor clothing while walking to work, remove a coat at work or home, and keep it on during a short visit to a shop.

Context includes weather, season, activity, occupation, indoor/outdoor conditions, personal preferences and case restrictions.

Case-relevant clothes require distinct ownership, physical location and relevant historical use. Current clothes must not retroactively alter what a witness saw yesterday. The system need not simulate washing or detailed dressing animations to maintain this distinction.

The procedural-generation and asset-pipeline designs will specify how semantic attributes map to supported combinations of visual assets.

### 6.4 Temporary visitors

The town hotel is an important source of ambience, temporary population and future potential investigative locations. Individual rooms, bookings, actual stays and visitor identities must be distinguishable.

Hotel guests unrelated to the current case may be generated for temporary stays. Their arrival and departure should be compatible with room capacity, established schedules and authored restrictions. Authored guests with important alibis or observations are controlled content.

Leaving town does not erase a guest from evidence already collected. If a departed guest must be contacted again, the scenario and supported investigative mechanics determine how that is possible.

Ordinary temporary visitor generation, arrival and departure may take place during an active case under its established rules, assets and constraints. This is normal world activity, not expansion integration. Generated visitors must never alter authored case truth, protected observations or evidence opportunities. Preserve realised identities and recorded stays/observations across saves and departure; exact generation timing, retention of unobserved inconsequential visitors and generation bounds are deferred (Procedural Generation §9.2).

---

## 7. Historical changes and conflict resolution

People can age, lose or change jobs, move into or away from the town, change household composition and die. A change of employment may be an authored motive in a particular mystery or merely ordinary history for someone unrelated to the case.

The player character also ages as the career advances. This does not require playable domestic or social life between mysteries.

Life events may originate in the town definition, a mystery definition, permitted background generation or a scenario-authorised consequence of an investigation. Authored future requirements take priority over generated events that would invalidate them.

A person may remain a historical identity after death. A deceased person cannot be available for a later conversation as a living resident. Prior statements and records remain valid historical records rather than being removed when the person's life status changes.

### 7.1 Authored reservations

New authored content may require a dwelling, workplace role or resource occupied by an established generated person. Reserve known future requirements without disclosing future mystery information. If an authored person needs a dwelling occupied by a generated family, the family can be relocated to a suitable newly added dwelling when one is available, or record that the family has moved away from town at a compatible date. Preserve prior tenancy, identity, possessions/history as applicable and acquired records. The incoming resident's occupancy must be a historically valid dated change, not a replacement of earlier observed residents.

[Procedural Generation](procedural-generation.md) §10.2 owns the proposed resolution hierarchy and example; [Content Format](content-format.md) §§6.3 and 11.3 define validation and content-integration requirements. Unresolved conflicts must be detected rather than left to random selection. The two housing fallbacks above are approved; the allocation algorithm and other resource conflict policies remain subject to subsequent specifications. Authors must ensure new case requirements can be satisfied for both existing supported careers and careers started with later content installed, without contradictory prior tenancy.

### 7.2 Case outcomes and continuity

Investigation outcomes can affect later circumstances within authored constraints. An earlier failed case might make a later investigation more difficult, but must not make any subsequent case logically impossible.

Fixed historical events required by later cases remain compatible with every permitted outcome of earlier cases. Where outcomes affect particular people or resources, future content needs explicit alternatives or restrictions.

Avoid unrestricted branching of the entire town's history. A later author should not need to account for every minor action in every prior investigation. Define which consequential facts must be carried forward and which active-case state becomes historical.

**Open:** the list of persistent consequential variables, their limits, and how subsequent mysteries declare or validate compatibility with those outcomes.

---

## 8. Daily activity and simulation

### 8.1 Credible activity rather than full life simulation

Residents should appear to have reasons to be where they are. People can be at home, at work, shopping, visiting someone, travelling, staying at the hotel or absent from town. They may follow ordinary routines and have personal agendas.

Opening hours, working hours, household circumstances and relevant appointments affect when and where a person is available. A person should not wait in a fixed position all day merely because the player might want to ask a question.

A case may prescribe an activity, location, absence or change of agenda. This may be required to preserve testimony, availability, an alibi, evidence or a time-sensitive opportunity.

**Proposed:** a common logical activity model combines routines, scheduled events, current travel, case-controlled overrides and constrained changes of plan. It should not require an individually authored behaviour tree for every ordinary resident.

Dialogue AI may influence permitted social reactions, but does not independently create authoritative events or alter fixed mystery truth. Cooperation, mood, knowledge and conversation rules are covered by [AI Design](ai-design.md).

### 8.2 Simulation fidelity

**Proposed:** use different simulation fidelity levels with a shared authoritative world state.

| Context | Required fidelity |
| --- | --- |
| Nearby visible and interactive area | Spatially consistent movement, presence, interactions and relevant observable actions. |
| Other modelled town areas | Logical activities, travel and scheduled events, with physical simulation only where needed. |
| Locations without interiors | Logical occupancy and availability; suitable entrance/exit representation where useful. |
| Outside the town | Abstract destination, travel interval, availability and relevant authored events. |
| Between mysteries | Historical and persistent-state transitions, without continuous day-by-day simulation. |

The correct level is determined not only by player distance but also by investigative relevance. An authored event or assigned colleague's activity may need to occur and produce information even while off-screen.

Switching fidelity levels must preserve consequential location, time, identity, possessions, relationships and event outcomes. A suspect cannot be repositioned arbitrarily when becoming visible to the player if their route is part of an investigation.

A character can spend a logical workday inside an unmodelled office. When they leave, their arrival at an observable entrance and their onward movement should be consistent with their schedule.

The engine need not run an AI language-model conversation or a full physical simulation for every person simultaneously. Locally executed dialogue is needed when meaningful communication takes place; routine simulation should use predictable, inexpensive mechanisms.

### 8.3 Event ordering and observations

The simulation must apply consequential events even when the player is elsewhere or time advances rapidly. Weather changes, departures, appointments, completed assignments and case-defined evidence loss must not be skipped because the associated scene is unloaded.

Authored event truth, a person's possible observation, their actual knowledge and what they tell the investigation remain distinct.

Ordinary background movement must not create uncontrolled case-critical witnesses. Where a person could materially observe a required event, the scenario must define or constrain the intended information state. The creator may specify whether someone observed nothing, was absent, remembers imperfectly or knows particular facts.

Information can spread over time under case-defined or otherwise permitted rules, but dialogue AI must not invent knowledge because two characters happened to be simulated nearby. Ordinary generated histories and conversations must not create new unrelated crimes, accidental alternative solutions or case-relevant falsehoods outside approved mystery logic.

No unrelated crime simulation is required. Other crime or suspicious activity is introduced only where authored as part of a mystery, including appropriate red herrings.

**Open:** exact routine granularity, path reservation, off-screen event scheduling, simulation budgets, transitions at scene boundaries and performance targets. These require prototypes before committing to detailed implementation.

---

## 9. Time and environmental conditions

### 9.1 Continuous game time

During an active investigation, the world uses continuous authoritative game time. Its rate of progress depends on what the player is doing.

| Activity | Intended time behaviour |
| --- | --- |
| Walking, travelling and general searching | Relatively faster passage of game time. |
| Close examination of a physical object | Slower passage, allowing careful inspection. |
| Interviewing and composing questions | Slower passage, allowing thoughtful communication. |
| Reading and working with investigation material | Sufficient time to reason without undue pressure from interface use. |
| Sleeping and agreed waiting or travel transitions | Time advances in a manner consistent with the duration of the activity. |

All relevant world processes use the same authoritative clock. A colleague's journey, weather transition and departure schedule must not use mutually inconsistent time scales.

The player chooses when to sleep and can remain active at night when needed for the investigation. Some sleep is required; unrelated hunger, social obligations and a complete domestic routine are outside the intended player experience.

The mandatory case deadline closes an unresolved investigation under Investigation Design §10. Earlier case-defined time limits, witness availability and evidence deterioration may also have meaningful consequences. It must be possible for an investigation to fail due to missed opportunities or other case conditions, while preserving the player's ability to save and retry.

**Proposed:** technical delays, including long local AI inference and asset loading, should not impose additional simulated investigation time merely because the player's computer is slower. Determine the world's time cost from the supported activity rather than unpredictable processing latency.

**Open:** time multipliers, treatment of menus and pauses, duration of particular interactions, sleep and fatigue thresholds, waiting and the user interface for time passage. These are balancing and technical decisions.

### 9.2 Calendar, daylight and seasons

The world uses the date supplied by the active mystery and the elapsed game time thereafter. Calendar dates determine seasonal applicability, historical age and availability. Daylight and ordinary daily routines should reflect the time of day and season.

The same town may appear in spring, autumn and winter in successive mysteries. Seasonal changes should apply to existing locations rather than creating unrelated duplicate town definitions.

Trees retain their identity and location across seasons. Their visual representation may change between bare branches, spring foliage, summer foliage and autumn colours, as appropriate to the type of tree. The asset strategy must support additional plant types and seasonal variants over time.

The rendering technique and number of required variants are design and asset-pipeline decisions, not fixed requirements for the first case.

### 9.3 Weather

Weather and season are separate. A winter day may have no snow; rain, wind, temperature, visibility and ground conditions may vary.

Where weather, daylight or ground state affects an authored event, observation, trace or investigative opportunity, the mystery must be able to define or constrain those conditions. For example, an authored rain period may cause a particular outdoor trace to deteriorate. An unconstrained weather generator must not independently erase essential information.

Ordinary non-critical weather variation is acceptable within established historical and scenario constraints. Conditions should be reflected consistently in visible surroundings, clothing choices and relevant activities.

Environmental conditions should be represented semantically in addition to rendering. If snow or rain affects an authored observation, the logic should not depend solely on whether a visual particle effect was active.

---

## 10. Journeys, vehicles and public transport

### 10.1 Journeys

The player can walk, drive personally or choose to be driven by a colleague. Personal driving preserves the opportunity to observe surroundings and stop or investigate along the way. Being driven provides a convenient alternative when the player simply needs to reach a destination.

A journey associates its participants, origin, destination, transport mode and travel interval. Relevant intermediate locations may be represented where needed. Outside-town travel may remain abstract.

**Open:** how travelling with a colleague is presented, including real-time passenger travel, accelerated travel or a transition to arrival. Any design must preserve case-sensitive travel timing and must not silently bypass relevant observations that depend on the chosen travel method.

### 10.2 Individual vehicles

Vehicle models are reusable assets. Individual vehicles have their own identities and potentially relevant attributes: model, colour, registration, ownership, location and use.

A generated vehicle assigned to a resident should persist where applicable. A new asset catalogue must not automatically replace that person's vehicle or alter its registration. Vehicle sales, replacement or removal can be legitimate dated events.

Generation should respect plausible ownership and historical availability. Not every resident needs a car. An investigation may require a particular vehicle, period-appropriate model, identifiable characteristics or historical journey, which the scenario must be able to define.

A small selection of civilian and police vehicles can suffice for the first case. Add further varieties as production capacity and future mysteries require.

### 10.3 Relevant traffic

The town should feel sufficiently active for its size and time of day. It does not require a fully simulated transport network with every vehicle, traffic flow or driver outside the modelled area.

Relevant vehicles, including ordinary ambience vehicles that can be observed or questioned about, must not contradict authored traffic conditions. A vehicle seen passing a corner should not simultaneously be parked at an incompatible location.

Road connections and logical travel routes should be expandable as the town grows.

Public transport is a supported long-term direction. Buses, trains, stops, lines, journeys and schedules can be added as required for future cases and town development. Public transport is not a prerequisite for the first playable mystery unless that mystery's design requires it.

---

## 11. Initial town and gradual geographical growth

### 11.1 Initial town centre

The initial content should establish a credible compact Swedish town centre with the following planned elements:

- A town square and town hall.
- A police station.
- Several apartment buildings, including ground-floor shops.
- One or more office buildings.
- A town hotel.
- A restaurant and pub; the restaurant may be part of the hotel.
- A river adjoining the square, reducing the need to model buildings on that side and providing a natural boundary.
- A railway station if appropriate for the first case and production scope, otherwise added later.

Not all these places need to contain case-relevant information. Their presence provides ordinary urban context and potential future locations. Interior scope is determined by the first mystery's needs and the ability to present the area convincingly.

The introductory mystery should naturally teach investigative mechanics without feeling like an explicit tutorial. A compact but believable town centre supports this introduction and establishes recurring landmarks.

The street plan, exact names, dimensions, building footprints, access points and historical development of this area are not yet fixed.

### 11.2 Expand from existing content

World development should consider several future mysteries when planning new areas.

- Prefer cases that reuse established places and people when possible.
- Add neighbouring streets and blocks when suitable, rather than disconnected large areas.
- Deepen existing locations by adding interiors, businesses and social context.
- Introduce future locations as ambience when production capacity allows, even before a mystery relies on them.
- Build toward expensive future locations gradually where appropriate.

For example, a future investigation requiring an industrial district could be scheduled after several cases have expanded the town in that direction. A case that mostly reuses existing interiors may leave capacity to add one or two nearby blocks for later use.

The world should not indicate that every newly added building is connected to the mystery released alongside it.

**Proposed:** maintain a multi-case spatial and content roadmap describing planned areas, shared assets, likely future interior needs, historical applicability and dependencies. Keep exact case facts in the corresponding mystery definitions rather than embedding them in the city plan.

---

## 12. Persistence, retry and historical integrity

The world must restore its established history and realised people, occupancy, belongings, activity and observations at the selected save point. [Game Design](game-design.md) §12 owns the player-facing free-save and independent case-start backup rules; [Content Format](content-format.md) §12 defines the content/state preservation contract and [Technical Architecture](technical-architecture.md) §10 defines the proposed recovery architecture. Do not regenerate the town from a seed, integrate newly installed content on retry or merge later outcomes into earlier history.

Historical references to departed people, changed jobs, transferred possessions, demolished buildings and unavailable sources remain intelligible independently of the current world representation. A player accepting failure can continue under §7.2; there is no unrelated playable life simulation while waiting for the next case.

---

## 13. World-model acceptance conditions

The overall starter specification should map these capabilities to explicit development tasks and verifiable milestones. This section describes long-term behavioural requirements, not a demand to implement all of them before the initial technical prototype.

| Behaviour to verify | Expected outcome |
| --- | --- |
| Start Case 1 with later compatible content installed | All historically applicable areas and interiors are available; future arrivals and constructions are absent. |
| Install a new expansion during an active case | The current world and its established content do not change. |
| Start the next case after installing an expansion | Only eligible missing content is added; valid existing background identities and belongings persist. |
| Start a case requiring a dwelling occupied by generated residents | Verify relocation to a suitable newly added dwelling and a separate recorded departure from town when appropriate; both preserve earlier tenancy, identity and acquired records. Reject any incompatible authored prior tenancy. |
| Generate an ordinary temporary visitor during a case | Under its locked rules, a visitor can arrive/depart, with persistent relevant identity and records, without changing protected case truth or integrating new content. |
| Load or retry a case after a content update | Its established initial content and generated details are restored without integrating the update. |
| Attempt to begin a later case before concluding the current one | Out-of-order progression is prevented. |
| Encounter a previous witness after an authored move or death | Current presence and availability follow history; earlier records still refer to the same person. |
| Introduce a recurring person into a case or carry a case character forward into everyday town life | The same persistent person retains identity and relevant history; case-specific involvement changes independently of presence and narrative recurrence. |
| Visit two buildings sharing a template | Addresses, instances, occupancy and individual contents are distinct. |
| Add an interior to a previously exterior-only building | Building identity and applicable history remain intact. Access requires the proper conditions. |
| Examine a household item without acquiring a copy | Full source content is not automatically stored in the investigation records. |
| Photograph a source which later disappears | The acquired record remains available and refers to the photographed state. |
| Interview an ordinary generated resident | They respond within their knowledge and history; no fabricated case-critical observation is introduced. |
| Follow a relevant person or vehicle across simulation boundaries | Consequential travel, identity and timing remain consistent. |
| Enter an interview while other events are scheduled | Time advances at the applicable rate and relevant events are not missed or duplicated. |
| Introduce a new clothing or vehicle asset | Previous generated people, garments and vehicles are not randomly replaced. |
| Load a later season | Existing places and tree identities remain the same with appropriate seasonal state. |
| Use a case with prescribed weather and trace deterioration | Authored environmental conditions and evidence consequences remain consistent, even off-screen. |
| Continue after an accepted failure | The next mystery remains solvable in accordance with its defined conditions. |

In addition, representative prototypes should assess whether the town feels occupied and visually coherent at an achievable performance level. A technically correct but empty-feeling world does not meet the intended experience.

---

## 14. Decisions deferred to subsequent specifications

The following decisions should not be fixed prematurely by this document.

| Area | Remaining decisions or design work |
| --- | --- |
| Town plan | Exact geography, district names, scale, street layout, first-case date and expansion roadmap. |
| Procedural generation | Generation inputs, reproducibility, density, household composition, wardrobe selection, visitors, life events and conflict handling. |
| Historical and content data | Schemas, validity intervals, references, package manifests, dependencies and validation tools. |
| State persistence | Save format, content revision retention, migrations, transition recovery and retention of historical records. |
| Simulation | Activity planning, event scheduling, fidelity criteria, route consistency, animation and target population/performance budgets. |
| Time and environment | Clock multipliers, interface treatment, sleep mechanics, daylight/weather models and environmental presentation. |
| Transport | Driving behaviour, colleague-assisted travel, navigation, traffic and future public transport scope. |
| Assets | Modular construction, acceptable variation, semantic appearance mapping, seasonal variants, compatibility and production workflow. |
| Case continuity | Supported long-term consequences, authored reservations and validation across allowed previous outcomes. |
| Future multiplayer | Keep reusable world semantics independent of presentation where practical; do not require networking or distributed simulation in the first version. |
| Scenario creation | Authoring and validation workflows, including which tools may ultimately be exposed to players. |

The next design document, `procedural-generation.md`, should define the boundary between reviewed authoring-time generation and safe runtime generation, and specify how new content is added without destabilising a persistent career.

The starter specification should refer to this document as a design constraint and translate the long-term capabilities into staged, testable milestones. Early implementation should prove persistent identity, compatible historical content selection, case-boundary expansion and the basic world simulation model before attempting large-scale town production.
