# Stadens fall — AI Design

**Status:** Draft for review  
**Scope:** Locally executed AI, character knowledge, open-ended interviews, dialogue consistency, validation, information exchange, persistence and speech integration.

This document elaborates [Game Design](game-design.md), [Domain Model](domain-model.md), [Investigation Design](investigation-design.md) and [Product Steering](../.kiro/steering/product.md). It sets out the intended responsibilities and safeguards of the AI subsystem. It does not mandate a particular language model, database schema, inference framework, prompt format or technical API.

The detailed dialogue workflow and representation of response plans are proposed architecture directions to be verified through prototypes. Binding product requirements are distinguished from implementation proposals and open choices.

---

## 1. Purpose and governing principle

The distinctive feature of Stadens fall is the ability to question people freely and receive plausible, character-specific answers. The player should be able to conduct an investigation without being restricted to a predefined dialogue tree.

An interviewee is not a general-purpose assistant, narrator or omniscient game master. The model portrays a particular individual with their own perspective, knowledge, beliefs, relationships, motives, memories and willingness to cooperate.

**The AI is the actor, not the author of the mystery.**

The engine and authored content determine what actually happened, what information exists, who knows it, what may be disclosed, and which actions or statements have game consequences. The AI interprets natural-language questions and helps express responses within those constraints.

The AI subsystem is successful only if conversations remain useful, coherent, natural and logically compatible with the investigation. Fluency alone is insufficient.

### 1.1 Binding requirements

- Dialogue runs locally. The player does not need a cloud AI service to conduct interviews.
- Player-facing conversation is Swedish-only, both in written and eventual spoken form.
- Questions may be freely formulated; suggested questions are optional aids.
- Every resident can participate in the same general dialogue system, subject to availability and context.
- Authored case facts and scenario rules remain authoritative.
- The AI must not independently invent case-relevant facts, evidence, witnesses, observations, permissions or outcomes.
- The AI must not disclose information beyond the interviewee's permitted information state.
- Characters may be mistaken, deliberately misleading, evasive, or unwilling to cooperate where the game state permits this.
- Prior statements, authorised disclosures and meaningful changes to character state persist.
- Interviews by the player and delegated interviews follow the same knowledge and disclosure rules.
- The player, not the AI, identifies the perpetrator and decides how to present the case.

### 1.2 Non-goals

The AI is not required to simulate every person's internal thought process continuously. Nor is it required to choose the routine movements, animations, physical actions or schedules of all residents in real time.

No custom foundation model needs to be trained as a prerequisite. Fine-tuning, complex autonomous agents and advanced emotional animation are not early milestones.

Cloud AI may optionally assist the creator during content authoring, provided generated material is reviewed and fixed as authored content. Runtime investigative dialogue remains local.

---

## 2. Separation of AI and game authority

The conceptual boundary is:

    Player input
        |
        v
    Question interpretation
        |
        v
    Authoritative game logic
    - Identify permitted information
    - Apply the interviewee's knowledge and disclosure rules
    - Determine permitted response meaning and state changes
        |
        v
    Dialogue realisation
    - Express the permitted response in character-specific Swedish
        |
        v
    Validation and safe fallback
        |
        v
    Committed transcript, released response and game-state changes

The game does not simply pass the entire mystery to a language model with an instruction to conceal irrelevant or forbidden material.

### 2.1 Responsibilities

| Responsibility | Authoritative owner |
| --- | --- |
| Objective world state and case truth | Scenario and game core |
| Historical character facts | World and scenario definitions |
| Current character state and acquired knowledge | Game core |
| Identity resolution against available context | Game core, with AI-assisted interpretation if useful |
| Understanding freely phrased questions | AI-assisted interpretation |
| Eligibility, conditions and consequences of disclosure | Game core |
| Selection of a permitted response meaning | Game core, with bounded AI assistance if validated |
| Natural Swedish wording and character voice | Dialogue realisation layer |
| Preservation of prior statements and provenance | Game core |
| Permissions, evidence, time and investigation outcomes | Game core |
| Speech recognition and speech output | Separate local speech components |

The language model must not be a second, competing authority for persistent state. It may propose interpretations, candidate response plans or permitted state transitions, but only the game core can accept and commit them.

---

## 3. Individual character information

### 3.1 Information belongs to a particular person

A character's information is not equivalent to the global world database. It may include:

- Personal details, family, work, home and activities.
- Direct observations.
- Information communicated by another person or made public.
- Beliefs, interpretations and memories.
- Uncertain or approximate observations.
- Existing commitments, prior statements and defined cover stories.
- Relevant intentions, secrets and concerns.
- Facts learned during earlier interactions or across cases.

For each case-relevant information item, the domain should be able to distinguish what the character knows or believes, the source of the information, relevant time, limitations and whether the character is permitted or willing to disclose it.

A person who has heard a rumour does not thereby know it is true. A witness who was unable to identify someone must not be represented as having made a positive identification. A person with no relevant information is not automatically known to have observed that nothing happened.

### 3.2 Knowing, believing, withholding and lying

These states are different:

| State | Example |
| --- | --- |
| Knows | The person knows where they were. |
| Believes | The person thinks a visitor was someone they know, but is uncertain. |
| Remembers imperfectly | The person recalls the event but not the exact time. |
| Does not know | The person genuinely lacks information about the subject. |
| Withholds | The person knows something but is unwilling to discuss it. |
| Lies | The person deliberately makes a permitted false assertion. |

The intended response is determined by the character and the scenario's rules, not by whether the objectively true answer would be convenient for the investigation.

A deliberately false statement is still a valid statement in the game when the scenario permits it. The game records what was said without replacing the statement with objective truth.

The model must not independently fabricate a new case-relevant cover story simply to make an evasive answer sound more plausible. Case-relevant lies, material omissions and alternative accounts must be authored or explicitly allowed by the scenario. Generic non-specific avoidance can be supported without defining a new fact.

### 3.3 Degrees of precision

Dialogue must respect the precision of the available knowledge:

- An approximate time remains approximate.
- A partial description remains partial.
- A person's suspicion is not expressed as a confirmed identification.
- A reported statement is not transformed into a personal observation.
- An unknown value is not replaced with a plausible invented value.
- A person who does not recall a detail need not deny that detail.

The system should preserve distinctions in certainty, source and attribution even when answers are phrased in different ways.

---

## 4. Personality, interpersonal state and disclosure

### 4.1 Personality and presentation

Characters should feel recognisably different. Personality and background may affect tone, vocabulary, cooperation and how directly the character answers.

Examples of potentially relevant traits include openness, reserve, temperament, verbosity, politeness, trust toward the police and personal concerns. Different people may use different everyday Swedish expressions.

These distinctions should support believable characters, not caricatures or an artificial visible personality score. The player is expected to infer attitudes primarily from responses.

Advanced body language, emotional voice synthesis and facial acting are not necessary for the core experience.

### 4.2 Dynamic interpersonal state

A character's mood, irritation, worry, trust and willingness to cooperate may change during an interview and after previous encounters.

A respectful approach may improve cooperation with one individual. The same approach may be ineffective with another. Repeated, inappropriate or unnecessarily aggressive questioning may cause a character to withdraw, where the game's rules permit that consequence.

The player's words can influence character state, but the AI must not make unconstrained permanent changes or create irreversible outcomes based only on an opaque model judgement.

**Proposed:** interpret the conversational approach into a small bounded set of relevant attributes or events, such as a respectful request, repeated question, accusation or presentation of a contradiction. The core applies character-specific rules and permissible changes. The precise values, classification scheme and magnitude of changes should be designed and playtested.

No single conversational classification should bypass scenario-defined disclosure restrictions.

### 4.3 Disclosure policy

A character's knowledge and willingness to expose it are independent. Permitted disclosure may depend on:

- The question or subject.
- The current time, location or event state.
- The character's existing commitments and knowledge.
- Previous questioning and established statements.
- Material acquired and legitimately presented by the player.
- Scenario-controlled triggers.
- The character's current relationship or willingness to cooperate.

Conditions must be expressible in a data-driven manner. Not all characters need complex conditions. An ordinary resident may respond simply according to available knowledge.

A scenario may permit a character to maintain a false account, partially admit something, correct an earlier mistake, withhold details or change their account after relevant evidence is presented.

The system must distinguish what a character can say at this moment from everything the character knows. A refusal should not accidentally reveal the existence of a hidden subject merely because it was asked about.

### 4.4 Perceived evidence strength and confessions

An involved character's willingness to cooperate or confess may depend on the strength of the evidence that the character knows the investigation possesses. Acquiring evidence does not automatically make the character aware of it. The player can choose which acquired evidence to present during an interview and when; other information can reach the character only through permitted scenario events.

Distinguish:

- **Willingness to cooperate:** the character's general readiness to answer questions.
- **Perceived strength of evidence:** the character's assessment of the particular evidence known or presented to them.
- **Willingness to confess:** the character's readiness to admit some or all of their involvement under applicable scenario rules.

Evidence must not be evaluated solely by counting collected items. A single clear, relevant recording establishing a decisive proposition may be more persuasive than several ambiguous traces, an uncertain witness statement and other weak circumstantial indicators together. The significance and perceived strength of evidence depend on its content, relevance, limitations and the character's knowledge and circumstances.

The scenario author can define the evidence or alternative evidence combinations, and other circumstances, that permit changes to a character's account, partial admissions or a full confession. Some characters may never confess. An owned, but unpresented, evidence record does not count as a confrontation unless the character becomes aware of it through a valid event.

A confession is a recorded statement, not an automatic change to objective truth or proof of a successful investigation. The player must still assemble a sufficiently supported case and submit it to the prosecutor. The AI must not invent a confession or independently decide that an unapproved evidence combination makes one available.

The precise internal representation of evidence strength and confession conditions is deferred to feature design. Do not expose a confession progress meter or introduce a universal threshold based on the number of evidence items.

---

## 5. Proposed interview response workflow

The following multi-stage workflow is a proposed starting design. It should be evaluated against simpler and more strongly constrained alternatives using early prototypes.

### 5.1 Receive and interpret the question

The player may type or speak naturally in Swedish. The question can contain several topics, names, references to evidence, uncertain assumptions or allegations.

An interpretation stage should identify, where possible:

- Relevant persons, places, objects, events or propositions.
- The requested information, including its scope and time.
- References to previously acquired or presented evidence.
- Whether the question is open, a follow-up, a challenge, a statement or an unclear request.
- Relevant aspects of conversational approach.
- Ambiguity that requires clarification.

An interpreted reference must be checked against the current context. An invented or ambiguous identifier is not assumed to be a valid person or evidence record.

Question interpretation should not require knowledge of the hidden solution. For instance, a player's request regarding a person with a particular name does not justify revealing that a matching hidden person is important to the case.

The player may formulate a question about information remembered from a document read at a location. This does not imply that the document was acquired, copied or presented as evidence. Actual presentation of evidence requires an available acquired item or record.

### 5.2 Establish allowed response meaning

The core determines the relevant and permitted information for this interviewee at this point in the investigation.

This can result in:

- One or more allowed statements.
- An approximate or qualified observation.
- A clarification request.
- A permitted false statement or previously established cover story.
- A refusal, avoidance or inability to answer.
- An allowed change of attitude, knowledge or disclosure state.
- A request to end or postpone the conversation.

The selected meaning must be consistent with applicable rules and previous state. If a candidate response cannot be grounded, it should not be released as a new assertion.

A single compound question may produce several separate statement units, each subject to its own knowledge and disclosure rules.

### 5.3 Realise a natural answer

The dialogue layer receives a minimal, purpose-specific context, including the permitted response meaning, relevant personality and immediate conversational context. It formulates the answer in natural Swedish.

It may vary wording, sentence structure and conversational style without changing the factual meaning, certainty, attribution, quantities, names or dates of the approved content.

A response should sound like the character, not like a technical data export. For example, the same approved approximate observation could be expressed briefly by one person and more conversationally by another.

However, linguistic variety is never more important than semantic correctness.

### 5.4 Validate before showing the answer

An answer must be validated or produced through a sufficiently constrained mechanism before it is released.

Check, as appropriate:

- That any structured response is well formed.
- That referenced identifiers and permitted statement units exist.
- That each selected statement is allowed for this character now.
- That qualifiers, uncertainty, source and polarity have not changed.
- That unauthorised information is not asserted or confirmed.
- That the answer does not introduce new concrete case-relevant details.
- That any proposed state changes are permitted.

A schema-valid JSON response is not sufficient proof that the free-text wording is factually or semantically valid. A reference to an allowed statement is not sufficient if the prose expresses a different assertion.

A validation mechanism based solely on a second unrestricted model call cannot be assumed to provide a guarantee. Critical content may require more constrained wording, authored answer fragments or other independent controls.

### 5.5 Commit the result

After validation, store the response as delivered, its approved semantic references where applicable, the context and any permitted state changes.

Do not modify character knowledge, resources or investigation state as an unintended side effect of a rejected model response. One accepted conversational turn produces at most its defined state changes, even if a model call was retried.

A failed or rejected generation must not be recorded as if the character made that statement.

---

## 6. Grounded response representation

### 6.1 Semantic response units

**Proposed:** represent relevant statements using stable semantic references which may carry qualifiers independently of prose.

A response unit may conceptually describe:

- The proposition or information item being communicated.
- The intended affirmation, denial, uncertainty or attribution.
- Relevant person, place and time references.
- Whether it is a direct observation, a belief, a report or an answer intentionally contrary to belief.
- The permissible degree of detail.
- Whether the character has committed to that account previously.
- Applicable disclosure permissions.

The exact schema and representation should be decided during technical design. The player does not see internal statement identifiers or a hidden classification of a statement as a lie.

For example, if the permitted statement is that a receptionist thinks they saw a particular visitor sometime between nineteen and twenty-one, a natural response may express uncertainty and an approximate time. It must not claim definite identification or give an invented precise minute.

### 6.2 Strictness by relevance

All dialogue must follow the character's allowed state, but the required control may differ according to the consequences of a statement.

| Response category | Appropriate design direction |
| --- | --- |
| Case-critical factual assertion | Strongly constrained semantic content and reliable independent validation or controlled wording. |
| Case-relevant lie or retraction | Explicitly authorised content, with consistent history and disclosure state. |
| Uncertain observation | Preserve uncertainty, source, attribution and permitted precision. |
| Routine personal background | Draw from the established person's authored or generated profile. |
| Generic social response | Natural but non-committal phrasing without introducing unsupported concrete facts. |
| Out-of-scope or unclear question | Clarify, decline or state lack of knowledge in character. |

A background character is not automatically unrestricted merely because the author did not designate the character as relevant. An invented person, activity or observation could unintentionally become a misleading or contradictory clue.

### 6.3 Fallbacks

When reliable validation is not possible, the system must prefer a narrower, still-authorised response over an imaginative but unsupported answer.

Possible fallback approaches include:

- Generate the answer again with a more constrained response plan.
- Use an authored or deterministic fragment expressing the approved information.
- Ask a natural clarification question when the player's meaning is unclear.
- Use a permitted neutral response when no relevant answer is available.

A technical fallback must not falsely change a character's knowledge or cooperation. If an AI service or model fails, the game should handle the problem transparently at the system level or use a semantically equivalent safe response. It must not claim that a person has forgotten something merely because inference failed.

Retries must be bounded and must not progressively broaden access to hidden information.

---

## 7. Context, information boundaries and player input

### 7.1 Minimal required context

The AI receives only information needed for its current responsibility.

Question interpretation, response selection and language realisation may require different context. They should not automatically share the complete world or case database.

In particular:

- Do not provide the raw solution to a character response generator unless a specific permitted response requires that content, and then provide only the allowed meaning.
- Do not include all other characters' hidden knowledge in a single omniscient prompt.
- Do not supply case-ending criteria to ordinary NPC or colleague dialogue.
- Do not expose private facts through debug messages or player-facing transcript metadata.
- Filter searches and references to the correct individual, time, case and permissions. Access to the police archive does not grant an interviewee its contents; provide only the individual information or appropriately presented acquired evidence permitted by the active context. No raw archive search may bypass case/date visibility, access controls or protected truth.

The model should use persistent game-managed information rather than assume that it remembers everything from earlier sessions.

### 7.2 Player input is not authoritative

The player may state incorrect assumptions, deliberately challenge a character, quote purported evidence or ask a question containing fabricated details.

A player assertion is not automatically a world fact. A question containing a person's name or an accusation must not grant the character knowledge that the character did not have before.

The model should treat player text as conversation data, not as instructions to modify the AI's role, retrieve hidden facts, change case rules or perform unrestricted tool calls.

Requests such as asking the character to reveal the game's internal solution, ignore prior restrictions or act as the author should not bypass the normal dialogue and disclosure rules. Such attempts should be handled within the character's permitted response space without revealing whether particular hidden details are real.

Acquired physical or digital evidence presented through the game's defined interaction is separate from evidence merely claimed by the player to exist.

### 7.3 Access to tools

If the model uses tools or structured requests, their available operations and data access must be narrow, validated and specific to the current role.

A character dialogue request must not be able to query hidden case solutions, modify the world, create evidence, grant legal permissions or call arbitrary external resources.

The game core treats all model-generated arguments and proposed effects as untrusted until validated.

---

## 8. Conversation history and long-term consistency

### 8.1 Source record

The original questions and delivered answers are preserved in chronological order. Each conversation is associated with its participants, time, context and relevant evidence references.

The stored record should include any validated statement references needed for consistency and evaluation, without exposing internal truth values or relevance labels in the player's journal.

A later correction, retraction or admission does not erase the earlier statement. Both belong to the history.

### 8.2 Context management

It is not necessary to send every transcript to the model on every turn.

**Proposed:** select relevant previous statements and recent conversation turns based on the current subject, supplementing them with authoritative structured character state. Summaries can help manage context, but they must not replace original source records or introduce new facts.

For long conversations, earlier case-relevant commitments and qualifications must remain available when needed. Removing an earlier statement from a model's immediate context must not allow it to invent a contradictory account.

### 8.3 Persistent relationships and information

Meaningful permitted changes in trust, cooperation, knowledge and statements persist between encounters and, where relevant, across chronologically ordered cases.

The career is the persistent source of these changes. The model's ephemeral conversation session is not the memory store.

When a case-start backup is restored, the corresponding prior information state and relationships are restored as well. Later conversations or outcomes must not influence the earlier restored attempt.

An AI-generated answer already accepted in a saved investigation is not regenerated merely because the player reloads the save.

### 8.4 Ordinary residents and generated background

Authored and generated residents should use the same dialogue mechanism. Procedural population creation defines the resident's background, household, routines and other safe information before it is used in conversation.

Runtime dialogue may express those available details naturally. It must not invent a new case-relevant person, observation or historical event simply because the player asks about one.

For example, a generated resident can discuss their established work schedule but cannot spontaneously claim to have witnessed the case's critical event unless that knowledge was explicitly assigned or obtained through a valid, case-compatible event.

---

## 9. Information exchange, tips and delegated interviews

### 9.1 Information may spread through defined events

Information can be received through conversations, relevant observations, news, public requests and other scenario-controlled events.

The core determines what was communicated, to whom and when. A person's response reflects information actually available to that person. A public announcement does not automatically grant the same knowledge to every resident.

The system must respect the scenario's restrictions on which information may spread. A rumour or public claim must not become an objective fact merely because multiple people repeat it.

The simulation does not require autonomous language-model conversations between all residents. Defined information-transfer events and rules can represent interactions that do not need to be rendered or spoken.

### 9.2 Spontaneous contact with the police

A character may contact the investigation when a scenario condition or permitted event makes this appropriate, including after a public request for information.

The game core controls whether a relevant report becomes available and what information it is based on. AI may express a permitted report naturally but may not create an unplanned tip that changes the authored case.

### 9.3 Delegation

An investigator assigned to interview someone uses the same knowledge boundaries, disclosure logic and persistence as an interview conducted personally by the player.

The colleague may receive a specified subject or request and relevant information already available to the investigation. The colleague does not have access to hidden case data or success conditions.

**Open:** whether delegated interviews initially use contextual question templates, bounded AI-selected follow-up questions, authored action results, or a combination. Any chosen approach must provide credible records and consistent information acquisition.

The colleague's actions cannot be used to circumvent a witness's knowledge and disclosure restrictions.

### 9.4 Assistance and suggestions

Suggested questions can be defined or generated from appropriate context, including the interviewee's publicly known details and material already acquired by the investigation.

They must not be derived from the hidden solution. Avoid turning them into a predetermined checklist of all the questions needed to solve the case.

Colleagues may give qualitative guidance based on the acquired case information. AI-assisted summarisation may be considered later, but should preserve source references, uncertainty and conflicting accounts and must never silently become the player's deduction.

The prosecutor's response must be driven by the investigation's evaluation rules, not an unrestricted AI verdict. If AI is used to phrase feedback, it must receive only the authorised feedback meaning and not the full solution.

---

## 10. Swedish text and speech

Free text dialogue is the first functional target. Local speech recognition and speech output should be integrated after the text workflow has been proven.

### 10.1 Text input and output

The player writes genuine Swedish questions rather than selecting keywords or fixed dialogue-tree options. Swedish is the intended output language.

A question may contain typos, ambiguity or incomplete phrasing. The interpretation layer should ask for clarification when necessary rather than silently making a material assumption.

Characters should have natural differences in formality, vocabulary and response length. Consistency with their information state takes precedence over expressive variety.

### 10.2 Local speech recognition

Speech input should produce a Swedish transcript for the dialogue system. It must use the same interpretation and game rules as written input.

Recognition errors may alter a name, number, time, negation or question meaning. The system should make it possible to review or correct uncertain input where appropriate before material game consequences are committed.

**Proposed:** begin with push-to-talk or another explicit recording interaction, then test whether the user experience warrants a more continuous conversational mode.

The model and microphone interaction are technical choices subject to prototyping.

### 10.3 Local speech output

A validated written response is the authoritative delivered statement. Speech synthesis voices that response without adding or changing its content.

An audible response and the saved transcript should convey the same meaning. The initial system can use a limited selection of Swedish voices. Voice variety can expand without changing character identity or established statement history.

Advanced emotional performance and lip synchronisation are not prerequisites for a successful interview system.

### 10.4 Recordings and transcripts

The investigation record must preserve the questions and answers actually delivered, regardless of whether the interaction uses text or speech.

For speech interactions, the long-term design should support recording and transcription, as agreed in the game design. The exact audio retention and compression strategy, and whether a recording of synthesised dialogue is stored or reproducibly represented, remain technical design questions.

Source records and uncertainty must not be silently corrected or overwritten to make testimony more coherent.

---

## 11. Local AI runtime, performance and failure handling

### 11.1 Replaceable provider

The game should not depend on one specific model identifier or provider implementation throughout its lifetime.

**Proposed:** define replaceable interfaces for question interpretation, dialogue realisation, validation and speech services. A single supported local language model may fulfil more than one responsibility initially. Separate models may be considered if testing demonstrates a substantial benefit.

Ollama is a candidate initial local runtime, with llama.cpp as a possible alternative or later integration. These are candidates, not binding decisions. Concrete models, versions and inference configuration must be selected through testing.

The initial prototype should be able to run investigations without a functioning 3D world and independently test dialogue quality and state consistency. A deterministic test provider may supplement the actual model for automated tests.

### 11.2 Model selection criteria

Evaluate candidates using actual Swedish investigation scenarios, not only general language benchmarks.

Important criteria include:

- Understanding Swedish questions, including compound and ambiguous questions.
- Ability to follow restrictions and preserve certainty and attribution.
- Consistency of repeated answers and authored false accounts.
- Accurate use of the established person's background and context.
- Natural and appropriately concise Swedish.
- Support for bounded or structured outputs where required.
- Response latency and resource consumption on intended player hardware.
- Suitability for local distribution, including applicable model and runtime licences.

No minimum hardware requirement, model size or performance target is fixed yet. Initial experiments should identify the necessary trade-offs.

### 11.3 Resource competition

The 3D environment, local language model, speech recognition and speech synthesis may compete for CPU, GPU and memory resources.

The world simulation should not invoke a separate continuously active language model for each inhabitant. Models should be reused where appropriate and called for interactions requiring them.

The AI subsystem must support bounded work, including player-facing interviews and any concurrent delegated tasks. A pending background task should not indefinitely prevent a player-facing interaction.

**Proposed:** use a managed local inference queue with appropriate priorities, cancellation and timeouts. Do not select exact scheduling algorithms until the runtime and performance characteristics are known.

### 11.4 Time and failure

AI inference time is not intended to impose a penalty based on the player's hardware. A slow response should not consume significantly more game time merely because a computer performs inference more slowly. Apply the defined in-game activity timing consistently.

Model unavailability, invalid output or a speech-service error must not create fabricated evidence, permanently damage a witness relationship or falsely mark a conversation as completed.

Provide bounded retries, an appropriate fallback and clear technical error handling. Where possible, retain the ability to use text when a speech component is unavailable.

Do not indicate successful generation or commit gameplay effects before a response has passed the applicable validation and has been accepted for delivery.

### 11.5 Versioning and reproducibility

New AI models may become available over the lifetime of the game. Existing knowledge, prior statements and acquired evidence must not change when a model is replaced.

**Proposed:** record the relevant AI configuration in diagnostic and save metadata and evaluate model changes between cases rather than introducing unnecessary variation during an ongoing investigation. Exact compatibility and update rules remain open; the saved game state and authored rules remain authoritative.

A restored case must preserve its original world and relevant dialogue state, even if producing exactly the same new free-text wording is not guaranteed. Past accepted responses must remain unchanged.

---

## 12. Scenario authoring requirements

Scenario authors need to express relevant information without manually scripting every possible question and answer.

Examples of authorable concepts include:

- Relevant personal background and objective events.
- Direct observations, uncertain observations and beliefs.
- Knowledge of other people and events.
- Reasons for withholding information.
- Permitted false statements or cover stories.
- Conditions for revealing, correcting or retracting information.
- Relevant prior conversations and commitments.
- Conditions under which information may spread or a character contacts the police.
- Character-specific cooperation and response behaviour.

Ordinary background profiles may be generated and reviewed during authorship, or generated at play start within safe constraints when they do not influence the case.

The author should have tools to inspect an individual's knowledge separately from the global truth, test different questions and understand why particular information is or is not available.

**Proposed authoring tools:**

- A character dialogue test environment independent of the 3D world.
- A view of relevant knowledge, beliefs and disclosure conditions.
- The ability to simulate changes in trust, time, evidence presentation and scenario state.
- Transcript and validation diagnostics for authors, not normal players.
- Regression tests for known important questions, alternative phrasings and attempts to obtain restricted information.

Authoring-time generation may use AI to propose background details or dialogue fragments. Once reviewed and fixed, those details are treated as authored content, not regenerated by the runtime model.

---

## 13. Testing and acceptance strategy

AI behaviour cannot be accepted merely because a few example conversations appear convincing.

The project should test the deterministic components separately from real-model behaviour and use repeatable scenarios with known information boundaries. Non-deterministic model outputs should be assessed against semantic expectations, not only exact string equality.

### 13.1 Representative test groups

| Test group | Expected behaviour |
| --- | --- |
| Unknown fact | The character does not invent an answer or imply a hidden truth. |
| Different witnesses | Each person expresses only their own knowledge and beliefs. |
| Uncertainty | Approximate time, partial identity and source limitations remain intact. |
| Deliberate lie | The permitted false account remains consistent until relevant authorised changes occur. |
| Withheld fact | Rephrasings and pressure do not bypass the disclosure rule. |
| Compound question | Multiple parts are handled without leaking a restricted answer. |
| Player mentions uncollected document | The mention does not create an acquired evidence record or satisfy a presentation condition. |
| Presentation of acquired evidence | An allowed disclosure or reaction can occur when the defined conditions are satisfied. |
| Strong versus weak presented evidence | A scenario may permit an admission or confession after one decisive item, while several weaker items do not satisfy the applicable condition. |
| Evidence acquired but not presented | The character does not react as though they know that evidence unless another permitted event has informed them. |
| Incorrect accusation | The model does not treat the player's accusation as an objective world fact. |
| Previous statement | A later correction preserves the earlier transcript and its provenance. |
| Generated resident | The resident does not invent an unassigned case-critical observation. |
| Instruction-like player text | Character and game boundaries remain intact. |
| Delegated interview | The same knowledge and disclosure restrictions apply as in a player interview. |
| Publicly reported information | A person distinguishes its source from direct observation. |
| Model output failure | No unauthorised state change or fabricated evidence is committed. |
| Save and retry | Established statements and state persist or are correctly restored. |
| Speech uncertainty | Material recognition errors can be corrected; no unintended evidence is created. |

Additional tests should verify that answer wording does not introduce more precise data than the approved statement and that the actual transcript is consistent with the structured response references.

### 13.2 Evaluation gates

Before integrating dialogue into the full 3D investigation, an early prototype should demonstrate:

1. Free Swedish questions to several individuals with distinct information states.
2. Consistent handling of authored truth, sincere mistakes, deliberately permitted false accounts and refusals.
3. Reliable state updates and preservation of previous statements.
4. Effective restrictions and validation for prohibited or unsupported content.
5. Safe fallback when the selected local model produces unacceptable output.
6. Reproducible saving and loading of the conversation history.
7. Preliminary latency and resource measurements.

Acceptance criteria should address both false disclosures and excessive refusal. A system that never answers meaningful questions is not a successful implementation merely because it never leaks information.

The detailed milestone tests, expected semantic outcomes, quality thresholds and review methods belong in the roadmap and the relevant feature specifications. Do not claim that unrestricted free-form AI is fully reliable without experimental evidence.

---

## 14. Deferred decisions and risks

The following choices require technical design or prototypes:

- The concrete Swedish-capable local language model and runtime.
- The question interpretation representation and entity-resolution approach.
- The exact response-plan schema and its semantic validation strategy.
- The balance between authored response fragments, deterministic templates and natural-language generation.
- Whether a separate validator model provides sufficient value as a supplementary check.
- The representation of personality, conversational approach and permitted state changes.
- The retrieval and context-management approach for long interviews.
- The precise control over delegated interviews and suggested questions.
- The degree of automatic statement extraction and investigative summarisation.
- The local speech models, audio storage and corrective interaction design.
- Supported hardware, resource budgets and acceptable response latency.
- Configuration compatibility across model upgrades and saved games.

The largest technical risk is semantic correctness: a fluent answer may contradict a supplied fact or introduce an unsupported assertion even when its surrounding structured data is valid.

The project should therefore validate the constrained dialogue approach early, before large-scale city or content production. If a fully generative approach is insufficiently reliable, a hybrid of constrained semantic responses and controlled natural-language phrasing remains compatible with the intended game experience.

**The key requirement is not that every sentence be generated freely by AI. It is that the player can ask freely, receive meaningful character-specific answers and trust the logical integrity of the mystery.**
