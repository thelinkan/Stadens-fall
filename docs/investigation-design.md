# Stadens fall — Investigation Design

**Status:** Draft for review  
**Scope:** Player-facing investigation mechanics, information acquisition, colleague assignments, investigative decisions and case resolution.

Read this document together with [Game Design](game-design.md), [Domain Model](domain-model.md) and [Product Steering](../.kiro/steering/product.md). It elaborates the approved game concept rather than defining a real-world police procedure, an implementation specification or a database schema.

All action types, legal abstractions and examples described here concern the fictional game. Exact Swedish real-world procedures are not implied. **Proposed** and **open** items are identified explicitly. Examples do not prescribe the plot of the first case.

---

## 1. Design objective

The player must experience the satisfaction of solving a mystery personally. Investigation is the central activity; graphical exploration, conversation, specialist work, records and the persistent town are means of supporting it.

The player is responsible for:

- Deciding where to go and whom to question.
- Identifying possible leads and inconsistencies.
- Choosing which objects, records and information to examine or acquire.
- Formulating useful questions and requesting relevant investigative work.
- Prioritising limited resources and time.
- Forming, testing and revising hypotheses.
- Identifying the perpetrator and selecting sufficient supporting evidence for the prosecutor.

The game is responsible for presenting a coherent world, allowing legitimate investigative actions, recording acquired information, applying consequences, and evaluating the submitted case. It must not automatically perform the decisive reasoning for the player.

There is no required linear sequence of clues. Where justified by the case, several credible routes may lead to sufficient evidence. The player can pursue an irrelevant lead, return to a previous location, reinterview a person, or reconsider a hypothesis as information becomes available.

---

## 2. Starting an investigation

Each mystery is a separately authored case with an explicit historical date, objective truth, initial circumstances and available resources.

A case may start with a discovered murder or a disappearance. The initial information reflects what the police know at that time, not the information available to the scenario author.

The case definition may provide:

- An initial briefing, report or notification.
- Known persons, locations, times and reported circumstances.
- Available colleagues and specialist resources.
- Initial permissions and any case-specific constraints.
- World events or scheduled developments relevant to the investigation.
- Contextual guidance for unfamiliar mechanics.

The full solution, unknown identities and undiscovered evidence must not appear in the initial briefing or other player-visible material.

When starting a case, the game establishes the applicable world content and historical state and preserves the initial case-start backup. New content is integrated only between cases. An ongoing investigation always retains the world content with which it began.

The introductory case should introduce basic investigative activity naturally. Its guidance explains what the player can do, not what the player must conclude.

---

## 3. Investigating locations

### 3.1 Access and exploration

The player may move through accessible parts of the town, inspect the surroundings and talk to residents. A building or room must have a modelled interior to be physically explored.

Access depends on the type of place and the circumstances. Ordinary public places may be entered if accessible. Private spaces ordinarily require appropriate permission or voluntary cooperation. A request to enter may succeed or fail depending on the situation and the person's response.

The scenario may provide additional permitted actions or restrict access where required for logical consistency.

### 3.2 Inspecting objects

Objects should be meaningfully inspectable without requiring that every object lead to evidence.

Possible interactions depend on the object's type, state and context:

| Interaction | Game purpose |
| --- | --- |
| Inspect | View an object's appearance and available details. |
| Read | Examine text or visible records at the source without automatically acquiring a copy. |
| Photograph or document | Preserve available visible information. |
| Collect or secure | Register and preserve an appropriate object or material. |
| Request an examination | Assign relevant specialist work. |

These options do not constitute a compulsory universal sequence. Some information is available from inspection alone; other information is only available after a permitted examination.

The availability of an action should follow the object's characteristics and applicable rules, not an internal label identifying it as a decisive clue. A player should be able to inspect both relevant and ordinary objects without automatically learning which is important.

**Proposed:** use a shared interaction framework for ordinary and evidential objects, with scenario-controlled additional actions where necessary.

### 3.3 On-site reading versus acquired material

Reading a document, note or other record in a location does not automatically add its contents to the investigation computer. The player may read material while it is accessible at its source, but must deliberately photograph it, obtain an authorised copy or secure the original if they want to review the source again away from that location. A photograph preserves only the information actually captured.

If the player leaves without preserving the material, its original contents cannot be retrieved from the investigation journal. The player may return to the location and read the material again if it is still present, accessible and unchanged. Otherwise, the player must rely on their recollection, any notes they made, or another independently acquired source.

The player may remember and act on information encountered at the scene, including by asking questions about it. However, the game must distinguish the player's recollection or manually written note from an acquired photograph, copy or original document. The mere act of reading does not satisfy a requirement to secure that document as evidence.

This rule creates a meaningful choice about which information to preserve during an examination of a location. It also applies to ordinary material that may initially appear irrelevant. It must not be possible to recover unpreserved material by selecting a previously visited location in the investigation computer.

### 3.4 Preserving discovery context

When an item or source is documented or secured, the game should preserve its relevant discovery context, including location, time, responsible person and the relationship to any original source.

A player's character already possesses ordinary professional competence. The player should not have to perform irrelevant administrative steps or master real-world specialist techniques to collect a suitable item correctly.

Exact interaction controls, inspect mode, camera and examination interface are reserved for later feature design.

---

## 4. Evidence lifecycle and availability

### 4.1 Distinct evidence concepts

The underlying domain model distinguishes the physical source, acquired material, information items and the player's conclusions.

For example, an item may exist in a room; a photograph of it may be acquired; a later specialist report may contain additional observations. These are related but distinct records.

A single evidence source can support multiple propositions, undermine other propositions, or have no meaningful bearing on the current theory.

### 4.2 Acquiring and registering material

When appropriate, the player or assigned colleague can obtain:

- Photographs and scene documentation.
- Physical evidence and preserved material.
- Documents, copies and other recorded sources.
- Interview transcripts.
- Specialist reports.
- Information received through approved requests.
- Tips and voluntary communications.

The game automatically records the relevant acquisition details when material is actually obtained. It must distinguish collected material from an uncollected source, requested information from information actually received, and material merely seen or read on site from a preserved copy. Automatic registration does not mean automatic collection or copying of everything the player sees.

A photograph or report can remain accessible even if its original source is no longer available.

### 4.3 Specialist examinations

The player can direct colleagues to examine a location or object, carry out a defined analysis or respond to a more specific investigative question.

Depending on the case, examination requests may be broad or focused. A request concerning a whole location can take more resources or time than a narrower request. The player is responsible for choosing appropriate priorities.

An examination may return several observations, findings and limitations. A scenario-defined incomplete or uncertain result must remain incomplete or uncertain. The game must not arbitrarily randomise a definitive authored result.

An irrelevant object can still produce a plausible appropriate result without introducing new case-relevant facts.

The precise examination types, available procedures and gameplay abstractions will be defined with the individual features and scenario requirements. The system should not attempt to simulate every possible real-world examination.

### 4.4 Deterioration and missed evidence

Some sources may deteriorate or become unavailable due to scenario-defined circumstances, time or weather. The player may fail to acquire them before this happens.

An item's condition, the quality of its documentation and the limitations of an acquired result are related but not identical concepts.

Incorrect decisions can have consequences where the case explicitly defines them. Avoid unexplained random penalties, and avoid requiring knowledge of real-world specialist methods as a hidden prerequisite for solving the case.

Where feasible, authors should provide alternate credible paths to sufficient evidence rather than making an easily missed minor clue the sole route to success. It is still possible for a case to become unsolvable when important opportunities are lost.

---

## 5. Interviews and witness contact

### 5.1 Approaching people

The player can approach any resident, including individuals unrelated to the case, subject to availability and ordinary contextual restrictions.

A resident may agree to talk, be unable or unwilling to provide useful information, or have no knowledge of the subject. The mere ability to interview a person must not reveal that person's significance.

Interviews with authored and generated residents use the same general interaction model.

### 5.2 Questioning

Each interview has a single interviewee (see [Domain Model](domain-model.md) §8). The player can formulate questions freely in Swedish, by text and ultimately by speech. Suggested questions are also available for players who need assistance starting or continuing a conversation.

The player can refer to previously acquired evidence, documents and statements, or ask questions in their own words based on information encountered at a location. Attaching or showing a preserved evidence record requires that it was actually acquired and is available in the active investigation. Mentioning an unpreserved note is not equivalent to presenting the note or a copy as evidence.

The response, including uncertainty, mistakes, concealment, cooperation and possible confession, follows the individual information and disclosure rules in [AI Design](ai-design.md) §§2–4. Confidence in speech is not proof of truth.

The player chooses when to confront a character with acquired evidence. Apply AI Design §4.4's perceived qualitative evidence strength and authored disclosure conditions. Record any confession as testimony; it does not automatically conclude the case.

### 5.3 Suggested questions and assistance

Suggested questions exist to support the player's ability to interact with the system. They must not become a checklist of the only valid questions, nor disclose hidden clues.

**Proposed:** begin with ordinary context-appropriate suggestions such as asking what a person observed, when an event occurred or whether they know another identified person. More specific suggestions may use information already known to the player, without identifying which question would solve the case.

A player may ignore suggestions and pursue a different line of questioning.

### 5.4 Records and follow-up

Interview records preserve questions and responses in order, together with the person interviewed, interviewer and relevant context.

A single interview may provide multiple distinct statements. The transcript remains the source record. Later clarification, contradiction or retraction must not erase the earlier recorded statement.

A follow-up interview can revisit previous answers or introduce newly acquired information. Changes in willingness to cooperate and relevant knowledge may affect the outcome.

The exact balance between automatic structured extraction of statements, manual selection of important excerpts and player annotations remains **open**. Any extracted information used for case evaluation must be consistent with the preserved source, and extraction must not be presented as an automatic solution.

---

## 6. Investigation team and delegated work

### 6.1 Available resources

Personnel and other resources differ between mysteries. A case may have relatively few available colleagues or a larger team with access to more specialists.

Potential roles include investigators, forensic technicians, medical specialists and laboratory personnel. Some roles may be represented through requests and reports rather than physically present colleagues in the first release.

The game does not require the player to perform every task personally. Delegation creates meaningful parallel activity and a choice between observing an investigation personally and assigning it to someone else.

### 6.2 Assignment model

An investigative assignment expresses a request for a particular action, with a target and, where useful, an investigative question.

An assignment may require:

- An available colleague or suitable specialist.
- An accessible person, location, object or record.
- Required authorisation.
- Sufficient time or other case-defined prerequisites.

An assignment can be pending, in progress or completed, or may be unable to proceed under the current circumstances. Results should explain what was actually done and provide information acquired through the action.

**Proposed:** provide a common assignment mechanism for interviews, examinations and requests. The detailed action-specific workflows, task cancellation rules and queue management can be introduced incrementally.

### 6.3 Delegated interviews

Colleagues may conduct interviews on the player's instruction. A delegated interview should yield a transcript or equivalent record containing the information acquired through that interview.

The same knowledge and disclosure restrictions apply whether the player or a colleague asks the questions. Delegation must not grant an AI colleague access to the hidden solution.

The precise level of control over a colleague's line of questioning is **open**. A minimal version may allow a subject and purpose to be selected, while richer instructions can be introduced if useful.

### 6.4 Advice from colleagues

The player may seek qualitative input from colleagues about the case, the available information or possible investigative approaches.

Advice must be based on information available to the colleague or investigation. It may raise a general concern about an unsupported claim, suggest an available type of action, or discuss the limitations of evidence.

It must not automatically reveal the correct suspect, an undiscovered clue or the case's exact hidden success conditions.

---

## 7. Permissions and investigative decisions

The game uses a simplified, scenario-appropriate representation of police authority. It is not a legal training simulation.

Investigative actions may include voluntary interviews, requests for access, searches, arrests and requests for records. In the game's simplified authority model, access to telephone records and financial transaction information requires the prosecutor's approval for the relevant request. Requesting authorisation is separate from requesting the records: the actual records retrieval request cannot be made before the relevant prosecutor decision. Receiving approval does not itself constitute acquisition of the requested records.

The relevant case information and permissions determine whether an action is available or authorised. A permission request, its outcome and the later investigative action are distinct events.

A request can be refused, a person may decline voluntary cooperation and the player can make incorrect decisions. In particular, successfully carrying out an arrest does not establish that the arrested person is guilty.

Incorrect decisions may have authored consequences, including lost time, cooperation or investigative opportunities. They do not automatically end the investigation simply because they are incorrect.

**Open:** the precise legal thresholds, forms of authorisation, interface and escalation steps. These should be developed as simplified game rules, informed by the intended setting where appropriate, and evaluated for their contribution to playability.

---

## 8. Public information and incoming tips

The player may decide whether and when to seek assistance from the public, publish a description or request information through media.

These actions are optional investigative decisions, not automatic triggers required by every case.

Publication may lead to:

- Useful responses from individuals who possess relevant information.
- Irrelevant or incorrect tips.
- Changes in public knowledge and, within scenario-defined limits, later witness accounts.
- Additional work for the investigation team.

The game must distinguish an incoming tip from a verified fact. The player may decide whether to pursue or corroborate it.

The scenario defines what information can spread, how public communication may influence the case, and which meaningful responses become available. Public communication must not cause the language model to invent previously undefined evidence or alter the authored solution.

Spontaneous reports may also arrive without a prior public request when the scenario permits them.

---

## 9. Investigation computer and information management

### 9.1 Central record

The investigation computer at the police station is the main interface for reviewing the accumulated case record. It should provide access to interviews, acquired documents, evidence descriptions, specialist reports, requests and related information.

Physical evidence must remain available for suitable direct examination when its custody, condition and access permit it, at the appropriate physical location (for example an evidence storage or examination area for secured objects). The investigation computer provides the acquired record, descriptions, photographs and reports rather than unrestricted access to the physical object itself. Some information may be accessed in the field, but the complete investigation journal is associated with the station.

The exact field-access feature set and device interface remain **open**.

### 9.2 Source preservation and player reasoning

The record must preserve the information actually acquired and make its source clear. It must not silently import the text of documents merely read at a location. The player may attach notes, compare records and develop hypotheses without changing the original information. A manually written note about an unpreserved document remains the player's own record, not a copy of that document.

The game should distinguish:

- A source document or transcript.
- An individual recorded statement or finding.
- A player's note or interpretation.
- A connection or proposition selected by the player.
- Material chosen for the final submission.

**Proposed:** include search, filtering, references between records and manually created annotations as organisational tools. Visual timelines or relationship views may be introduced over time, provided they do not automatically disclose hidden deductions.

The amount of automated summarisation, automatic timeline construction and explicit evidence-linking remains **open**. A summary should preserve important qualifications and source references.

### 9.3 Avoiding unintended guidance

The investigation record must not present hidden metadata in ways that expose the solution, such as:

- A flag identifying an item as crucial before the player has interpreted it.
- A list of only the relevant witnesses when the player is conducting a door-to-door investigation.
- An automatically generated correct suspect list derived from the hidden solution.
- A completion percentage estimating proximity to conviction.
- Automatic disclosure of the exact evidence the scenario needs for success.

Tools may help navigate and organise available information, but they must not replace the investigative reasoning that the player is supposed to perform.

### 9.4 Police archive research

The investigation computer should provide controlled access to historical police files authored for scenario use and to the player's actual preserved records from earlier concluded cases. An authored file may concern a murder, disappearance or another relevant past incident; it may contain only selected documents, such as interviews, incident/closure reports, photographs, specialist findings and investigator notes. It need not be a playable mystery or require simulation of that past crime.

The player searches or requests available archive material and determines whether it is useful. **Proposed:** begin with simple case-number, name, address or date/period lookup, extending to recorded vehicle registration, incident type and other meaningful fields when needed. The exact searchable fields, matching interface, paper-file retrieval, permission and time-cost policies remain feature-design decisions. Archive access may require an appropriate request or authorisation where the scenario defines it; do not assume every archived file is universally accessible. Relevant and irrelevant matches may appear without hidden relevance flags.

An archive entry is a source, not a verified fact or a solved mystery. Distinguish finding a possible match, reading material, obtaining an authorised copy or explicitly adding a reference to the current investigation. The player may revisit accessible archive sources; only actually preserved or appropriately referenced material belongs to the current case's acquired evidence. Maintain source provenance and recorded uncertainty. A character may be questioned about acquired historical material under the ordinary AI knowledge and disclosure rules.

Earlier played cases contribute only their actual records and recorded outcome, including unsuccessful investigations. Do not copy their hidden case truth, missing clues, unacquired documents or optional solution explanation into the archive. New mysteries must remain solvable in every permitted prior-career state, including failure or a different evidence route; require a guaranteed source or supported alternative if prior acquired material may be missing. Historical authored files remain subject to case/date visibility and locked content rules (Content Format §7.6).

The initial implementation needs only a small representative archive fixture and retrieval path; richer search and request workflows can be introduced with later mysteries. Case 1 need not use the archive.

---

## 10. Time and consequences

Travel, searching, interviews, object inspection, report reading and other activities use the game-design principle of context-sensitive time.

Time advances sufficiently to create consequences, while slower time during reading and conversation gives the player a reasonable opportunity to understand information and formulate questions.

The player may choose when to sleep and can conduct night-time investigation when necessary. The exact fatigue, waiting and time-multiplier mechanics remain open.

Investigation resources and assigned actions continue according to world time. Time-sensitive opportunities may be lost, witnesses may cease to be available, and incoming reports may become available when work is completed.

The author must define the investigation's latest completion deadline as part of the non-overlapping case window (Content Format §7.1). If the investigation has not already concluded when the authoritative game clock reaches that deadline, the police chief closes it as a failed investigation; no further investigative work or submission can change that closed outcome. This applies also to an outstanding supplementation request, unresolved rejected submission or unfinished colleague work. The player may accept failure or restore a save from before closure, without seeing the solution. A case may also define earlier closure conditions. Losing one lead does not necessarily cause failure; a scenario can permit alternative routes before the deadline.

The system should make player-observable consequences understandable without exposing hidden knowledge. For example, an unavailable requested source can be reported as unavailable; the game should not explain that it contained a crucial clue if the player never acquired it.

---

## 11. Preparing the case for the prosecutor

### 11.1 Player submission

At an appropriate point, the player decides to submit the case to the prosecutor. The player selects the suspected perpetrator and the evidence, findings, document extracts and witness statements relied on.

This is not a demand to reconstruct the complete underlying sequence of events. The goal is to identify the perpetrator and establish a sufficiently supported case.

The amount of written or structured explanation required is **open**. The intended interface should avoid requiring a long composition exercise solely to complete the game.

The outcome must depend on both identification and evidential support. Knowing or guessing the correct person without sufficient evidence is not enough.

### 11.2 Qualitative sufficiency

A case may be sufficient through more than one combination of acquired evidence. The evaluator should not treat every clue as a generic point towards a fixed score. The quality, relevance, relationship and limitations of evidence matter. A single clear and directly relevant recording may substantiate a particular proposition more strongly than several ambiguous traces or uncertain observations. The significance of each item depends on what it actually establishes, not its category or the number of other items collected.

**Proposed conceptual evaluation model:**

- Represent the case's relevant propositions and the relationships between evidence and those propositions.
- Allow the author to define acceptable combinations of support, alternative routes and significant unresolved contradictions.
- Assess the selected submission against available evidence and the author-defined case requirements.
- Distinguish the quality of the submitted case from the hidden objective fact of whether the named suspect is the perpetrator.
- Use qualitative outcomes and feedback rather than a player-visible score.

For example, a case can have two independent ways to establish an important connection. Either may be sufficient in combination with the remainder of the evidence. Neither should be a compulsory collectible if the other provides adequate support.

This is a conceptual proposal, not a mandated inference engine or a specific legal standard. The precise sufficiency representation, the treatment of conflicting material, and evaluation of multiple perpetrators require feature design and validation.

### 11.3 Contradictory evidence

Material that undermines a hypothesis remains part of the acquired record even if the player does not select it for submission.

**Proposed:** the prosecutor evaluates the selected support in the context of the complete acquired investigation record, rather than allowing significant contradictory information to disappear simply because it was not chosen by the player.

The detailed rules for how contradictions, weak evidence and missing supporting information affect decisions must be authored and designed explicitly.

### 11.4 Role of the prosecutor

The prosecutor functions as a case assessment mechanism within the game. The response can communicate deficiencies in the submitted case.

Feedback must use the information available through the investigation. It should not disclose the objective solution, announce that the player has named the wrong person simply because the hidden definition says so, or provide a precise list of the remaining clues.

The game may internally use the authored truth to distinguish true success from a misdirected investigation, while preventing that private information from leaking into the prosecutor's ordinary feedback.

A trial or full judicial simulation is outside scope.

---

## 12. Case outcomes, feedback and retry

### 12.1 Possible outcomes

| Outcome | Meaning |
| --- | --- |
| Continue investigation | The player may pursue further evidence or adopt a different hypothesis. |
| Supplementation requested | The submitted case is close to sufficient but needs additional work. |
| Submission rejected | The submitted case is too deficient to proceed. Further investigation may remain possible if the case is still open. |
| Investigation closed or failed | Scenario-defined circumstances or consequences prevent continued investigation. A wrong accusation may contribute to this result, but not automatically. |
| Successful investigation | The actual perpetrator has been identified and the case's requirements for adequate evidence have been satisfied. |

The distinction between rejection and terminal failure is important. A rejected submission should not automatically end an otherwise viable investigation.

The scenario author defines relevant closure and failure circumstances. The player receives suitable feedback about the outcome without revealing the solution of an unsuccessful case.

### 12.2 Solution reveal

The complete solution is available for voluntary viewing **only after successful investigation**.

The reveal may explain what actually happened, the central evidence, relevant alternative paths and misleading leads. It must not spoil future cases.

A failed case, a request for supplementation or a rejection must not grant access to this material or identify undiscovered decisive evidence.

### 12.3 Save and restart

The player can use free saving and loading during an investigation. At the start of each case the game preserves a backup that will not be overwritten as the case proceeds.

After failure, the player can restore that backup and make another attempt. The original population, household interiors, world content and initial scenario state must be preserved. The game must not integrate new content released during the failed attempt or randomly replace the initial characters upon restoring it.

The player may accept a failed result and continue the career when the next case in the defined chronological sequence is available. Cases cannot be skipped or selected out of order, and a new career starts with the first case. A retry restores the earlier career state rather than applying later case outcomes to it. A failure may affect future circumstances, but it may not make any later case inherently unsolvable.

---

## 13. Authoring a coherent investigation

A scenario author must define or control the information on which the case depends. This includes objective events, relevant character knowledge and absence, evidence, uncertainty, applicable time-dependent circumstances and the conditions for satisfactory resolution.

Authoring-time generation may assist with creating reviewed characters, interiors and other background content. Unreviewed runtime generation may populate irrelevant details only within safe constraints.

The author should distinguish:

- Fixed case truth from variable investigative outcomes.
- The information available at the beginning from information that becomes available later.
- Objective facts from individual beliefs and statements.
- Relevant laid-out evidence from ordinary background objects.
- Authored misleading leads from incidental irrelevant circumstances.
- Optional guidance from decisive investigative information.

Case-specific instructions for mechanics should be implemented through general contextual guidance rather than hardcoding the first mystery into the engine.

### Proposed authoring validation objectives

Validation should, as far as the defined case model allows:

- Detect invalid references and contradictory authored facts.
- Confirm that intended evidence sources and access paths can be obtained from the permitted starting state.
- Detect contradictions between evidence availability, required actions and defined deadlines.
- Check that alternative intended solutions are supported when the author specifies them.
- Detect unsupported knowledge or inappropriate disclosure.
- Check future-case assumptions against the permitted outcomes of preceding cases.
- Ensure that failed or rejected outcomes cannot unlock the solution.

Automated validation can support, but not replace, human review and playtesting of narrative coherence and investigative difficulty.

---

## 14. Development scope and verification

The first technical prototype need not include 3D exploration, realistic police infrastructure, full speech or the complete town. A small text-based case should be sufficient to test the essential investigation loop.

A later integrated prototype should demonstrate that the same investigation domain functions in the 3D world, including exploration, acquisition, conversation, assignments and eventual submission.

Feature implementation must be incremental. Exact order, acceptance criteria and verification tasks will be recorded in the project roadmap and feature specifications.

Representative verification scenarios include:

| Scenario | Expected behaviour |
| --- | --- |
| The player separately interviews a relevant person and an unrelated resident. | Each interview has one interviewee and an independently attributed transcript. Both can respond, without the system exposing which person is relevant. |
| The player later wants to inspect a secured physical object. | The journal provides its recorded information; the actual object can be examined at the appropriate accessible custody/examination location, if still available. |
| Telephone or financial transaction records are requested. | Pending or denied prosecutor approval does not provide the records; an approved request can return the authored result through the supported assignment flow. Test both record categories independently. |
| Two witnesses give incompatible accounts. | Both records remain available; the player must assess them. |
| Search an authorised historical file and a restricted or future-case file. | Only permitted metadata and records are returned; an old statement or conclusion retains its uncertainty rather than becoming objective truth. The player must deliberately preserve or cite relevant material. |
| Research an earlier played case after a failed or incomplete evidence route. | Only its actual retained material and recorded outcome are available; no facit or missing clues are supplied and the next mystery has a guaranteed or alternative valid path. Restoring an earlier career removes later archive records from that restored timeline. |
| A source is photographed and later becomes unavailable. | The acquired photograph remains available if preserved under the case rules. |
| The player reads a note at a location but neither photographs nor secures it. | The note's original contents are unavailable through the investigation computer; the player must return to the source if possible or rely on recollection and personal notes. |
| The player photographs a document before leaving. | The captured contents can be reviewed afterwards, independently of access to the original location. |
| A colleague completes an assigned interview. | The record becomes accessible with the actual responses and appropriate provenance. |
| A specialist returns an authored incomplete finding. | The limitation is retained; no unsupported certainty is invented. |
| A player submits the correct suspect with insufficient evidence. | The game does not award success solely for identifying the perpetrator. |
| A player submits an incomplete case. | Appropriate feedback or rejection is provided without exposing the solution. |
| A player accuses an incorrect suspect. | Failure is possible but not automatically imposed for every wrong accusation. |
| A player fails and restores the start backup. | The same initial case and world are restored; no solution is displayed. |
| A player succeeds through an approved alternative route. | The case can be accepted without collecting every available clue or reconstructing the entire crime. The solution becomes available for voluntary viewing, but is not automatically displayed. |
| The mandatory deadline or an authored earlier closure condition is reached while a case remains unresolved. | The police chief closes it, with non-spoiling feedback, a failed outcome and the retry/accepted-failure path. A fixture without the earlier condition remains open until its own mandatory deadline unless otherwise concluded. A successful case is never converted to failure by its deadline. |
| A player attempts to start a later mystery before concluding intervening cases. | The career permits only the next mystery in its defined chronological order. |

---

## 15. Remaining decisions

These questions are intentionally left for more detailed specifications and prototype testing:

- Exact types of permissions, simplified legal rules and timing.
- The controls and interface for inspecting and comparing physical objects.
- The amount of automatic statement extraction and journal organisation.
- The extent to which relevant information is accessible in the field.
- How the player specifies a colleague's questioning or examination task.
- How the player annotates, associates and selects evidence for submission.
- Whether submission requires explicit structured reasoning.
- The final formal representation of evidence sufficiency and counter-evidence.
- Performance and reliability of local dialogue during simultaneous investigation activity.
- Multiple-perpetrator submissions and completion criteria.
- Specific time rates, fatigue, waiting effects and scenario complexity/resource/time-pressure tuning within the single intended difficulty level (see Game Design §3).

These questions must be resolved without changing the approved product principles: the player solves the mystery, authored truth remains fixed, evidence and knowledge remain distinct, scene and content updates preserve continuity, and solutions are withheld after failed cases.

