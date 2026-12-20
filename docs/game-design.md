# Stadens fall — Game Design

**Document status:** Revised design baseline; proposed and open items remain deferred.  
**Project and game title:** *Stadens fall*  
**GitHub repository name:** `stadens-fall`  
**Document purpose:** Define the intended player experience, gameplay principles, world design and long-term product scope.  
**Language:** English development documentation; Swedish player-facing game.

This document describes the intended game, including its long-term design. It does not imply that every feature described here must be implemented in the first version. The development roadmap must specify when each capability is introduced. Technical interfaces, storage schemas and implementation details belong in the relevant architecture and domain documents.

Statements in the main sections describe the agreed design direction. Where a design choice still requires confirmation, it is explicitly identified as **proposed** or **open**. Illustrative examples are not scenario requirements.

---

## 1. Game vision

The game is a single-player, third-person, semi-open-world police investigation game set in a fictional Swedish town in modern times. The player takes the role of a police investigation leader responsible for solving cases and presenting sufficient evidence against the perpetrator to a prosecutor.

The game combines:

- A freely explorable three-dimensional town.
- Handcrafted, logically consistent mysteries with fixed underlying solutions.
- Conversations with characters using locally executed AI.
- Physical evidence, interviews, records, specialist analyses and other investigative information.
- Meaningful investigative choices, including resource allocation and consequences that develop over time.
- A persistent town and a career that can continue through successive, chronologically ordered mysteries.

The central experience is that **the player solves the mystery through observation, questioning, deduction and judgement**. The game must provide the information and tools necessary to investigate, but must not solve the mystery on the player's behalf.

The intended experience is comparable to investigating a mystery in a living community rather than reading a predetermined sequence of clues. The player may take different routes to the same underlying solution.

### 1.1 Core design principles

1. **The player is the investigator.** Success depends on the player's interpretation of information, decisions and presentation of evidence.
2. **Fixed mysteries, dynamic investigations.** The underlying solution is authored; the course and outcome of the investigation depend on play.
3. **A living town rather than a large empty world.** Environmental detail, consistency, population and meaningful interaction take precedence over geographical size.
4. **Consequences without unnecessary routine.** Decisions can matter, while routine professional procedures are abstracted where they do not contribute to the challenge.
5. **Continuity without dependency traps.** Earlier investigations can affect later circumstances, but failure in one mystery must not make a subsequent mystery impossible to solve.
6. **Authorial control over the mystery.** Neither dialogue AI nor procedural generation may override the authored truth or accidentally destroy the logical validity of a case.
7. **Gradual production and expansion.** Existing locations and assets should be reused and enriched; new content is introduced incrementally.
8. **Swedish context and language.** The fictional setting is recognisably Swedish, and the game is intended for Swedish-speaking players.
9. **World expansion only between cases.** New content, including areas, interiors and residents, must not be integrated into an active investigation.
10. **Strict chronological progression.** Mysteries are played in their defined order, with no case skipping or out-of-order selection within a career.

### 1.2 Scope and non-goals

The game is not a general life simulator, a city-building game or an open-ended crime simulator. There is no need to provide unrelated crimes, randomly generated side quests or a playable private life between investigations. Scenario-related misleading leads may involve other offences or private matters if the author includes them.

The game neither aims for a fully realistic simulation of police procedure nor for photorealistic graphics. It should represent more investigative work than a conventional paper-based murder mystery, while avoiding the full administrative and procedural complexity of real police work.

Single-player is the initial target. The long-term architecture should not unnecessarily prevent cooperative or networked play, but multiplayer mechanics are not requirements for the first playable release.

The game is Swedish-only. Its interface, player-facing documents, spoken and written dialogue, and user documentation are in Swedish. There is no planned translation or localisation system. Development documentation, program code and communication with development tools are in English. The editor interface language remains open.

---

## 2. Player role and game flow

### 2.1 The investigation leader

The player creates a character with a limited set of customisation options, including appearance and age. The character is a police investigation leader, not a private detective with unrestricted authority. The emphasis is on police work, not the character's social or domestic life.

The character ages between mysteries in a chronological career. The player is able to:

- Explore locations, observe the environment and question people.
- Examine and collect evidence where appropriate.
- Request specialist examinations and other investigative actions.
- Delegate work to available colleagues.
- Assess potential suspects, motives, alibis and contradictions.
- Request relevant authorisations and decide on appropriate investigative steps.
- Manage priorities, time and the use of available resources.
- Assemble an evidence-based case for submission to a prosecutor.

### 2.2 Investigation loop

A typical mystery involves receiving an assignment, examining initial information, exploring relevant locations, interviewing people, requesting and reviewing further information, deciding what to investigate next, and ultimately presenting the case.

This is not a linear quest sequence. The player may pursue leads in different orders, overlook information, revisit earlier conclusions, ask further questions and change strategy. Some actions depend on permissions, circumstances, available information or completed tasks rather than on a predetermined sequence of story steps.

Investigations may begin with a discovered murder or a reported disappearance. A disappearance may subsequently develop into a murder investigation.

### 2.3 The semi-open world

The town can be explored within its available geographical areas during an active case. Residents can be approached even when they are unrelated to the investigation. Ordinary businesses and environmental details help the world feel independent of the case.

There is no requirement for continuous playable activity between cases. Once an investigation ends, the career is saved. If no further mystery is available, the player waits for new content. The world can be advanced to the next mystery's date when that mystery is started; it does not need to be continuously simulated between investigations.

---

## 3. Mystery design

### 3.1 Authored truth

Each mystery is a separately authored scenario with its own date, initial circumstances, underlying events, relevant individuals, evidence, possible investigative actions and solution conditions.

The perpetrator, relevant motives and underlying events are not randomly reassigned to improve replayability. The author defines the objective facts and the information that can be acquired about them.

The investigation itself is dynamic: the player may discover different evidence, interview different people, make different choices, lose opportunities or reach the conclusion through different routes. Where feasible, a mystery should admit more than one credible route to sufficient evidence. The player should not normally need to collect every possible clue.

Irrelevant background details may vary between players. Procedural population and decoration must not alter the underlying case.

### 3.2 Misleading information

A distinction is made between:

- Authored red herrings designed to support plausible alternative hypotheses.
- Ordinary unrelated circumstances that players may interpret as significant.
- Deliberate lies and withheld information.
- Honest mistakes, incomplete memories and second-hand information.

People may have unrelated secrets, disputes, financial difficulties, relationship problems or changes in employment. These can be reasons to withhold information without making the individual guilty. The existence of such a circumstance is not itself a statement about its relevance to the case.

A witness being absent, unhelpful or uncertain must not automatically indicate involvement.

### 3.3 Mystery-specific rules

Every mystery must define its historical start date/time and latest completion deadline as specified in §12. The scenario author may additionally define:
- Available personnel, priorities and other resources.
- Relevant weather conditions or weather changes.
- Shorter time limits and consequences of lost opportunities.
- Whether and when particular information can spread.
- Specialist results and any relevant uncertainty.
- Permissions, investigative options and consequences relevant to the specific case.
- Conditions for reaching an acceptable conclusion.
- Contextual guidance for the player.

There is one intended difficulty level rather than separate easy, medium and hard rule sets. Mysteries may differ naturally in complexity, time pressure and resources.

Support for multiple perpetrators should not be excluded from the underlying design, but the rules for successfully concluding such a case are **open**. Early mysteries may use a single perpetrator.

---

## 4. Investigative information and evidence

### 4.1 Objective truth, knowledge and conclusions

The game must distinguish objective events from observations, memories, statements, beliefs, analysis results and conclusions.

An objective fact is not automatically known by the player or by all characters. Characters can have incomplete or incorrect information. A statement may be sincere, misleading, mistaken or deliberately false.

One interview can contain many separate statements or pieces of information. An evidence source, statement or analysis may support several propositions, contradict several propositions, or do both at the same time. The system must not force a one-to-one relationship between a clue and a single conclusion.

Uncertain witness information and imperfect specialist results must be represented meaningfully. Specialist results are incomplete or uncertain when the scenario defines such limitations, rather than because the game arbitrarily introduces doubt into a definitive authored result.

### 4.2 Physical exploration

The player explores the town in third person and may inspect objects and documents in accessible locations. Relevant objects are mixed with ordinary objects.

The player may examine visible details, photograph items, read material, secure suitable items as evidence, or ask specialists to perform appropriate examinations. The available interaction depends on the type of object and circumstances, not merely on its importance to the solution.

Visual styling and interface affordances should not automatically identify relevant evidence. Comparable irrelevant objects should not look conspicuously cheaper or less detailed than relevant ones.

### 4.3 Evidence handling

The player is responsible for deciding what to investigate, collect and submit for examination. Routine professional handling can be automated so that the game does not require the player to master real-world forensic techniques.

Simple evidence may be handled by the player; more specialised work can be assigned to appropriately qualified colleagues. Photography, documentation, specialist examination and laboratory work should be distinguishable actions where their differences matter.

Author-defined circumstances may cause evidence to deteriorate, become unavailable or lose value. Incorrect decisions or inappropriate handling can have consequences when specified by the scenario. The goal is meaningful investigative judgement, not arbitrary failure for unfamiliarity with specialist procedures.

An original source may cease to exist while an earlier secured photograph, record or analysis survives. Evidence collection and subsequent analysis may yield separate pieces of information.

### 4.4 Investigation records

Interview records, secured evidence descriptions, specialist reports, requests and other acquired records should be accessible from the investigation computer at the police station. The player can also research historical police investigations included in mystery packages and the actual records of earlier played investigations. These records may supply valuable leads, contradictions or misleading information; details of access, acquisition and search are defined in [Investigation Design](investigation-design.md) §9.4.

A physical item should remain available for examination in an appropriate location when required. Not all information needs to be accessible through the same interface.

Records of routine collection and interviews should be produced automatically. The player should decide what information matters, how apparently contradictory details fit together and which evidence supports a proposed conclusion.

A complete automatic system for ranking relevance, revealing contradictions or selecting the perpetrator would undermine the core experience and is not desired. Colleagues can provide qualitative guidance without revealing the solution.

The precise balance between automatically assembled timelines, manually recorded observations, document summaries and field access is **open**. These tools should assist organisation rather than replace reasoning.

### 4.5 Time-sensitive evidence

Physical traces, witness availability and other relevant information may change over time. A player may miss an opportunity and, in an authored scenario, such losses can contribute to the investigation becoming unsolvable or being closed.

The author should define consequential changes and, where appropriate, alternative viable investigative routes. Failure should result from the case's circumstances and the player's decisions rather than an unexplained random loss of information.

---

## 5. Interviews and social interaction

### 5.1 Free conversation

Any resident may be approached and questioned, subject to availability and ordinary contextual restrictions. The player should not be able to identify all relevant witnesses simply by observing who has a conversation interface.

Characters can be questioned through:

- Freely typed questions.
- Spoken questions using local speech recognition.
- Suggested questions when the player needs inspiration.

The player can refer to acquired evidence and prior statements. An interview involves one interviewed character at a time. Questions and responses are recorded and transcribed for later review.

The player may conduct interviews personally or ask colleagues to conduct them. Delegated interviews must produce records suitable for review. The information available through an interview must follow the same scenario and knowledge rules irrespective of who conducted it.

### 5.2 Character-specific responses

Answers depend on what the character knows, believes, remembers, wants to conceal and is permitted by the case logic to disclose.

Responses should also reflect personality, current mood, trust and how the character has been treated. An approach that works with one individual may make another less cooperative. Earlier interactions can affect later responses.

The game does not require sophisticated facial animation, body-language interpretation or emotional voice acting. These are not core investigative systems. Text and spoken dialogue are intended, but conversation depth must come from the character's knowledge and behaviour rather than from advanced animation.

### 5.3 Information exchange

Information may spread between characters and through public communication over time, where appropriate and permitted by the scenario. Witnesses may influence each other to a limited extent.

Characters may contact the police spontaneously, including in response to public requests for information. The player need not always initiate contact.

Locally executed AI is used to interpret questions and produce natural Swedish dialogue. It must not invent objective facts, unplanned relevant evidence or knowledge outside the individual's available information. The AI is a means of expressing characters, not the source of the mystery's solution.

An individual need not know facts about the case merely because they are present elsewhere in the game data.

---

## 6. Police work and resource management

### 6.1 Colleagues and specialists

The investigation leader may have access to investigators, forensic technicians, medical specialists, laboratory personnel and other relevant colleagues. The available resources are defined by the particular mystery and may reflect its significance and the operational circumstances.

The player can assign work such as interviews, examinations and requests for information. A task may take time, require particular personnel or permissions, and return a report or other acquired information.

Broad and focused requests may have different time and resource costs. The player must balance personally pursuing a lead against delegating work.

Colleagues provide advice when appropriate, but they must not automatically solve the mystery for the player.

### 6.2 Authority and permissions

The game supports investigation-related decisions such as arrests, searches and requests for records, including telephone and financial information.

Appropriate authorisation is required for relevant actions. Obtaining telephone records or information about financial transactions specifically requires a prosecutor's approval in the game's simplified investigative model (see [Investigation Design](investigation-design.md) §7). Neither access nor authority is unlimited. Residents may voluntarily allow entry or answer questions; access to private property can otherwise depend on appropriate permission.

Incorrect arrests and other incorrect decisions are possible. Such a decision may have consequences without automatically ending the case.

The simulation is not an authoritative description of Swedish criminal procedure. Legal mechanisms are represented at a level appropriate for gameplay; their exact conditions should be established when designing the relevant features.

### 6.3 Public communication

The player may choose whether and when to seek information from the public, publish a description or use media channels.

These actions can produce relevant tips, irrelevant tips and changes in public knowledge. Witnesses may be influenced by information made public, and the investigation may need to devote resources to incoming material.

The effects of public communication must remain consistent with the scenario. Publication must not introduce contradictory facts into the fixed mystery.

---

## 7. Time, weather and transport

### 7.1 Continuous, context-sensitive time

Time advances continuously during the active investigation. The rate is not uniform across activities.

Travel and searching may advance game time faster than close examination of an object or an interview. The latter should allow sufficient real time for reading, examining details and composing questions without unnecessary pressure caused by reading or typing speed.

The exact time multipliers, treatment of menus and explicit duration rules for individual actions remain **open** for balancing.

### 7.2 Sleep and availability

Some sleep is required. The player decides when to sleep and may choose to remain active during the night when an investigation requires it.

Residents and colleagues have availability and activities that can change over the day. In addition to the mandatory case deadline, the case may define earlier deadlines or time-sensitive events. There is no requirement to simulate unrelated private-life needs such as hunger or a complete domestic routine for the player.

### 7.3 Weather and seasons

Weather and season may affect the world, relevant observations, traces and availability. The scenario can dictate weather conditions when needed for consistency.

Seasonal state and weather are distinct: a winter scenario does not necessarily require snow. Vegetation, clothing and other appropriate assets can vary with season and weather. If an environmental state affects authored evidence, visibility or witness observations, the scenario must be able to control it.

### 7.4 Travel

The player may walk or drive. The player may also choose to be driven by a colleague when personal control of the journey is unnecessary. Driving personally allows observation of the surroundings and decisions along the route.

Only relevant traffic needs to be simulated. The world does not require a complete metropolitan traffic simulation. Vehicles and public transport can expand as future mysteries require them.

---

## 8. The persistent town

### 8.1 Setting and scale

The town is fictional and located in an unspecified part of Sweden. Mysteries take place during modern times and have explicit dates, in chronological order. The precise starting year is not yet fixed; 2010 has been used as an illustrative starting year.

The town has a history independent of the crimes. Permanent buildings, residents, workplaces and businesses can recur in multiple mysteries. People can age, move, change employment, travel and die. A character who has died in an earlier authored event cannot reappear alive in a later case.

Residents have homes and workplaces as appropriate. People may travel to and from the town. They need not be fully simulated throughout their absence.

### 8.2 A compact living world

The geographical size of the town should increase only as justified by content and the ability to make the new areas feel populated and alive.

Living-world ambience comes from residents, daily activities, shops, workplaces, transportation, vehicles, time of day, seasonal changes and ordinary objects. The world should not consist only of places and people relevant to the current investigation.

The world may expand in three ways:

1. New neighbouring streets, blocks or districts.
2. New interiors in existing buildings.
3. New people, businesses and social relations within existing areas.

Only locations with modelled interiors can be entered. A building may be represented by its exterior until an interior is relevant to future content.

### 8.3 World content and historical availability

Installed world content is distinct from the chosen mystery's historical date. Starting an early mystery with later content installed should normally provide the full available physical world, including expansions that are compatible with the earlier date.

Historical restrictions still apply. A future resident who is defined to move in later must not be present prematurely. Likewise, a building or business that historically opens at a later date must not appear earlier merely because the corresponding assets are installed.

A building that already existed but receives a modelled interior in a later content release may become accessible in earlier mysteries when compatible with their conditions. New areas normally do not affect the solution of an older mystery.

When the player begins a later mystery, newly installed compatible content should supplement the existing world rather than regenerate it. Existing generated inhabitants, appearance and personal belongings should be preserved where possible.

**World content is integrated only between investigations.** Newly installed areas, roads, buildings, interiors, people and other expansion content must not change an active case or an in-progress saved investigation. The current case continues using the world content established at its start. Compatible new content can be integrated when starting the next case, respecting that case’s historical date and preserving the existing world. A new career begins with the first mystery and can use all compatible content available when it starts.

This restriction applies to content updates, not to ordinary in-case events. Established characters may travel, arrive, depart or change state, and ordinary temporary visitors may be generated under the already locked case rules without affecting protected case facts or installing new content. See [World Model](world-model.md) §6.4 and [Procedural Generation](procedural-generation.md) §9.2.

### 8.4 The initial area

The first world area is intended to feel like a small Swedish town centre. Its planned ambience includes:

- A town square.
- A town hall.
- A police station.
- Several apartment buildings, including ground-floor shops.
- One or more office buildings.
- A town hotel.
- A restaurant and a pub, potentially with the restaurant located at the hotel.
- A river by the square, forming a natural boundary.
- A railway station if appropriate for the initial content plan, or as a later expansion.

These places do not all need to be relevant to the first mystery or have complete interiors. The first release establishes a believable base for future mysteries. The precise street layout, building footprints and first-case locations are to be designed separately.

---

## 9. Population, identity and appearance

### 9.1 Authored and generated residents

The town contains permanent residents, case-specific characters, generated residents and temporary visitors.

Persons in the immediate vicinity of an important authored event, including the victim's neighbours where appropriate, are authored or explicitly reviewed and fixed even if they have no useful observations or were absent. This reduces contradictions and avoids accidental gaps in the mystery.

Less relevant background population can be generated. All characters use a shared underlying person model and can be approached for dialogue.

Generated residents generally remain part of the player's world between mysteries. Hotel guests and similar visitors may have short stays. A temporary visitor who has given evidence must remain identifiable in the obtained records after departure.

When future authored content requires a home or role occupied by a generated resident, the authored content has priority at the appropriate time. The generated resident's identity and history should be preserved; relocation or departure is preferable to silently replacing the person.

### 9.2 Two stages of procedural generation

Procedural generation has two distinct uses:

1. **Authoring-time generation:** The creator can generate people, households, interiors and other material, review and adjust the result, and then fix it as authored content.
2. **Play-time generation:** The game generates safe, non-critical background content without individual human review, subject to stricter constraints.

Generation must fill gaps and support ambience without changing authored facts. Important properties can be fixed while irrelevant attributes remain variable, allowing authors to control only what is needed.

Generated identities and belongings must persist in saves. New content must not change previously generated residents simply because the generator or asset catalogue has changed.

### 9.3 Physical appearance and clothing

A character has independent semantic attributes such as age, height, weight, eye colour, hair colour, hairstyle and shoe size. The visual representation may initially be approximate, but those underlying properties remain available for appropriate observations and identification.

The game uses an extensible catalogue of bodies, faces, hair, clothing, shoes and accessories. Existing characters should not automatically change their identity or clothing collection because more assets have been added.

Characters own clothes and have a current outfit, appropriate to activity, location, weather and season. They can remove outerwear indoors, keep it on during a short shop visit, change for work or use other context-appropriate clothing. Detailed clothing-care and dressing animations are not required.

Case-relevant clothes and physical characteristics can be explicitly authored and associated with an individual's ownership, location and historical use. Appearance and clothing must remain logically consistent with relevant observations.

---

## 10. Building interiors, objects and vehicles

### 10.1 Reuse and variation

Buildings may reuse modular components, floor plans, stairwells, room designs and whole building templates. A later housing development may contain several almost identical buildings, with variation in materials and individually furnished dwellings.

A building's fixed structure and ordinary business furnishings may be authored, while household-specific furniture and belongings can be generated and persist in the player's saved world.

Scenario-critical interiors and objects are authored or fixed as required. Ordinary objects can be generated alongside these without visually revealing which are relevant.

### 10.2 Vehicles and transport assets

Vehicle models are separate from individual vehicles. Individual vehicles may have owners and characteristics that persist over time and may be relevant to an investigation.

The catalogue should support period-appropriate vehicles and expand with future content. The first mystery need not have an extensive variety of cars, buses or trains. More complex public transport, lines and timetables can be introduced when required by later content.

---

## 11. Resolution, success and failure

### 11.1 Submission to the prosecutor

The player must identify the suspected perpetrator and select the evidence and statements that support the proposed case. A complete reconstruction of the crime is not required.

The player is responsible for deciding what to rely on. The amount of explicit written or structured explanation required is **open** and should be determined through testing; long free-text essays should not be necessary.

Conflicting acquired information must not become irrelevant merely because the player does not select it. **Proposed:** the prosecutor's evaluation should consider the complete available case record in addition to the evidence specifically relied upon.

The player decides when to submit the case, with possible qualitative input from colleagues. Do not expose a numerical case-completion score or use automatic suspect selection as a replacement for judgement.

### 11.2 Possible outcomes

- If the correct person has been identified and the evidence is sufficient, the investigation can succeed.
- If the case is close to sufficient, the prosecutor can request additional work.
- If the submitted case is seriously deficient, it can be rejected.
- Identifying the wrong person can contribute to a failed scenario, but is not automatically a terminal failure.
- An investigation can be closed if the scenario's circumstances or limits make further work no longer possible, for example through a decision by the police chief.

Feedback should concern the deficiencies of the submitted case, not reveal the hidden solution. The game should distinguish between identifying the correct person and assembling adequate evidence.

The intended end of play is the outcome of submission to the prosecutor or closure of the investigation. Court proceedings and a full trial are not part of the intended game.

### 11.3 Solution reveal

Only after a successful investigation may the player optionally view the solution. A failed investigation must not reveal the perpetrator, missing decisive evidence or the full solution.

The successful-case reveal can explain the actual events, important evidence, missed information and misleading leads. It must not reveal the solutions of future mysteries.

---

## 12. Saving, retries and career continuity

The game supports unrestricted manual saving during an investigation. The player's decisions can have delayed consequences, so saving must not be restricted to predetermined checkpoints.

The player must also have access to an automatically preserved backup from the beginning of each investigation. On failure, the player can choose to restore this backup and attempt the same mystery again. The initial backup must not be overwritten as the investigation progresses.

Restoration must reproduce the relevant initial world, content and generated details rather than regenerate them into an unfamiliar investigation. Content installed after that case began must not be integrated when restoring its case-start backup. The underlying authored solution is unchanged.

**Proposed:** maintain separate automatic recovery saves in addition to manual saves and the case-start backup.

A career progresses strictly through the mysteries in their defined chronological order, starting with the first mystery. The player cannot skip a case or select an earlier or later mystery out of order. An investigation must be concluded successfully or its failure accepted before starting the next mystery. Every mystery has an authored latest completion deadline later than its start; if unresolved when it is reached, the police chief closes it as a failed investigation (see Investigation Design §10). The next mystery's authored starting date/time must be strictly after the previous mystery's latest deadline, leaving a credible margin between cases; authors determine the margin, not a global fixed duration. Earlier success permits progression to that next date without waiting through unused time. See Content Format §7.1 for validation. Prior outcomes may affect later circumstances and difficulty, but no later mystery may depend on the success of an earlier investigation in a way that makes it impossible after failure.

Retrying a case by restoring its preserved starting backup is not out-of-order play: the player's world and career state return to that point. Later outcomes must not be merged into the restored history. A new career starts from the beginning rather than selecting an arbitrary case.

Permitted longer-term consequences should be controlled by scenario and career rules rather than allowing unrestricted branching of the world's history. How individual past outcomes influence subsequent cases remains **open**. Arbitrary standalone case selection, case skipping and out-of-order progression are outside scope.

---

## 13. Graphic and audio direction

### 13.1 Stylised realism

The agreed visual direction is stylised realism rather than photorealism or highly exaggerated low-poly cartoon graphics.

- Recognisable Swedish architecture and believable proportions.
- Simplified geometry, textures and character detail.
- A coherent, restrained palette and natural lighting.
- Appropriate visual variation between seasons, weather and times of day.
- Sufficient detail to examine objects, photographs and documents.
- A consistent level of detail for comparable objects irrespective of investigative relevance.

An early reference environment should establish the style using a small street corner with an apartment building, ground-floor shop, street tree, parked car, pavement, street furniture and inhabitants. The existing concept image is a composition and atmosphere reference; actual game assets should be less photorealistic and simpler in detail.

The reference environment should be evaluated before large-scale city production. Asset quality and graphical demands must take into account the simultaneous execution of local AI.

### 13.2 Expandable asset library

Clothing, hairstyles, bodies, vegetation, vehicles, furniture, building components, materials and other assets are expected to expand over the lifetime of the project.

The initial release needs only the catalogue required to produce a credible initial environment and the first case. It does not require a comprehensive collection of all Swedish building types, vehicles, outfits or trees.

### 13.3 Sound and speech

Free text and speech are intended ways of conducting interviews. Local Swedish speech recognition and speech output are long-term requirements. They need not be implemented before text-based interviews have been proven.

Natural conversational content is more important than emotional voice modelling, detailed lip synchronisation or sophisticated body language.

---

## 14. Introductory mystery and content progression

### 14.1 First case as implicit onboarding

The first mystery should be a complete, genuine investigation that also teaches the player the basic game mechanics. It should not feel like a conspicuous tutorial, a sequence of artificial training tasks or a scripted explanation of the solution.

Colleagues can introduce the police station, the investigation computer, evidence handling, interviews, assignments and other procedures when those features become relevant. Situational guidance should help the player understand how to use the tools without revealing the deduction that solves the mystery.

**Proposed first-case design direction:** manageable scale and suspect count, natural opportunities to introduce different forms of investigation, generous rather than punitive time constraints, and meaningful but not overwhelming alternative hypotheses. The specific story and precise required mechanics remain to be designed.

The first release is expected to contain substantial ambience and reusable world content independent of the introductory investigation. The town hall, hotel, shops and other establishments need not all be part of the case.

### 14.2 Gradual introduction of mechanics

Later mysteries can introduce more complex witness statements, time-dependent opportunities, public communication, additional types of requests or more demanding resource decisions as appropriate.

The case author can use general contextual guidance mechanisms to introduce new features without a separate hardcoded tutorial for each case.

### 14.3 Content planning

The city and the mystery catalogue should be planned together across multiple releases.

New mysteries should primarily reuse and enrich existing locations. Geographical expansion should normally be adjacent to the existing area. If a future mystery requires a distant district such as an industrial area, earlier releases may introduce intervening streets and reusable assets gradually.

A mystery that reuses much existing content can be accompanied by additional world development that is not necessary for that mystery but prepares for later cases. Such areas should still feel populated and belong to the town.

The content roadmap should distinguish direct case content, enrichment of existing locations and preparatory future expansion.

---

## 15. Product boundaries and deferred decisions

The design should accommodate the long-term vision without treating it as the initial implementation scope.

| Topic | Current direction |
| --- | --- |
| Local AI | Required for the intended product; selection of a concrete language and speech model awaits testing. |
| Title | Stadens fall; GitHub repository: `stadens-fall`. Confirmed. |
| First mystery | An implicit tutorial and a complete investigation; exact story, date and locations remain open. |
| Multiple perpetrators | Do not exclude support; gameplay and completion rules remain open. |
| Networking | Future possibility; not required for initial gameplay. |
| Scenario editor distribution | Internal authoring tools are intended; the form of public availability remains open. |
| Career case selection | Strict chronological order, no case skipping or arbitrary standalone case selection. Retry through restoration of the case-start backup; a new career starts with the first mystery. Confirmed. |
| World content updates | New areas and people are integrated only between investigations. An active case and its backups retain their established content. This decision is binding. |
| Field interface | Limited access away from the station; exact features remain open. |
| Information organisation | Automatic capture of records is intended; the detailed balance of summaries, timelines and manual work remains open. |
| Prosecutor presentation | Select suspect and supporting evidence; the precise explanation interface and treatment of the full case record require design and testing. |
| Time and sleep balance | Context-sensitive time and required sleep are agreed; exact rates, waiting behaviour and fatigue effects are open. |
| Visual and hardware targets | Stylised realism and reasonable local AI performance; precise graphics settings, supported hardware and model sizes require prototypes. |
| Player/editor interface | Swedish game; editor language and detailed layouts remain open. |
| Player's name and customisation | Player appearance and age are agreed; other options remain limited and are to be specified later. |

Further domain rules, technical architecture and acceptance criteria are defined in the relevant project documents and feature specifications. Open decisions must not silently become binding requirements. Decisions affecting the fixed design direction must be documented and approved.

---

## 16. Design success criteria

The design is successful if:

- Players feel that they personally solved the mystery rather than being guided to a predetermined answer.
- Interviewees provide coherent responses that respect their knowledge, interests and historical statements.
- Different investigative strategies lead to believable consequences without changing the authored truth.
- The player can mistake irrelevant information for a lead, evaluate it and change direction through investigation.
- The evidence required for a successful submission is logically obtainable through the case's permitted routes.
- A failed investigation can be retried without revealing the solution or unexpectedly changing the starting world.
- The town feels populated and recognisable across successive mysteries, including areas unrelated to the current case.
- Additional world content and mysteries increase the value of previously created locations rather than requiring replacement of the existing world.
- The first mystery provides a genuinely playable investigation and introduces its tools without undue instruction or artificial constraints.

