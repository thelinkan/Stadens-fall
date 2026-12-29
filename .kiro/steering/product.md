---
inclusion: always
---

# Stadens fall — Product Steering

## Product overview

**Stadens fall** (`stadens-fall`) is a Swedish-language, single-player, third-person, semi-open-world police investigation game. It takes place in a fictional Swedish town in modern times. The player is a police investigation leader responsible for solving murders and other mysteries, including investigations that begin with a disappearance.

The game combines authored mysteries, freely explorable 3D environments, locally executed AI-driven conversations, evidence analysis, investigative decisions and a persistent world that develops across chronologically ordered cases.

The detailed approved design direction is maintained in [Game Design](../../docs/game-design.md). Consult the relevant sections when specifying a feature. Explicitly open or proposed items in the design documentation must not be treated as approved requirements.

## Core player experience

**The player must feel that they personally solved the mystery.** The game supplies investigative tools and information; the player interprets evidence, forms hypotheses, decides how to pursue leads and determines when to submit a case.

- The player can investigate locations, freely question residents, refer to evidence, examine objects, request analyses and delegate work to colleagues.
- Mysteries have authored facts, perpetrators and solutions. Investigations may follow different paths and produce different outcomes without changing the underlying truth.
- Relevant information is mixed with inconsequential details, ordinary objects, unrelated people and plausible misleading information. The interface must not identify clues solely because they are important to the solution.
- Routine professional work can be abstracted or automated. Meaningful priorities, decisions and conclusions remain the player's responsibility. Police archive research may use authored historical investigations supplied with mysteries and actual records from earlier played cases; the archive is not an authoritative solution or a source of automatically acquired evidence.
- Time progresses during an investigation at activity-dependent rates. Players must have adequate time to inspect objects, read information and formulate interview questions. Time-sensitive opportunities and scenario-defined consequences still matter.
- Cases are concluded by presenting a suspected perpetrator and relevant supporting evidence to a prosecutor, not by simulating an entire trial.
- Success depends on identifying the perpetrator and providing adequate evidence. Requests for supplementation, rejected submissions and failed investigations are possible.
- The full solution may be viewed voluntarily **only after a successful investigation**. Failed investigations do not reveal it. Free saving and a preserved case-start backup allow the player to retry.

## Characters and dialogue

- Residents have individual identities, knowledge, beliefs, personalities, relationships, routines and relevant personal circumstances.
- Free questions in text and speech are intended, complemented by suggested questions. Interviews are recorded and transcribed.
- Characters may be mistaken, withhold information or lie. Their willingness to cooperate may depend on their personality, mood and treatment by the player.
- Dialogue AI operates locally and expresses character-specific information. It must not invent objective case facts, create unintended relevant evidence or disclose information the character does not know or may not reveal.
- Authored scenario facts constrain generated content, but new content must not rewrite a career's established history.

## The town and career

**World density over world size.** A compact, populated and interactive town is preferable to a large, empty environment.

- The town is persistent and expands through successive mysteries. Primarily reuse existing locations and enrich them with additional interiors, people and businesses before extending the geographical area.
- The town has a history independent of the cases. People age, move, change employment and may die. Respect historical dates, identities and authored events.
- Use procedurally generated and authored content together. Authoring-time generation is reviewed by the creator; play-time generation fills safe background details and remains consistent within the player's saved world.
- Preserve previously generated characters, personal possessions and interiors as the content catalogue expands.
- Integrate newly installed areas, interiors and residents **only between investigations**. Active cases and their preserved start backups retain their established content. Normal arrivals/departures, including bounded temporary visitor generation under the active case's established rules, are not expansion installation.
- Play mysteries in their defined chronological order, beginning with the first case. Each mystery has an authored start and mandatory latest completion deadline; an unresolved case is closed by the police chief at that deadline. The next mystery starts strictly later, with an authored margin. Do not allow overlapping case windows, skipping or arbitrary out-of-order selection. Retries restore the earlier career state rather than merging later outcomes into it.
- Earlier career outcomes may influence later investigations but must never render a later case impossible to solve.
- World content and mysteries are separate from the general game engine. New content should normally be distributable without hardcoding it into the executable.

## Scope and creative direction

- Swedish is the only supported player-facing language: interface, dialogue, documents and user documentation. No translation or localisation system is planned. Source code and development documentation are in English.
- Use stylised realism rather than photorealism: believable Swedish environments, realistic proportions, simplified and consistent visual assets, and appropriate seasonal variation.
- Create a small graphical reference environment before undertaking large-scale world production. Expand the catalogue of reusable models and materials as mysteries require them.
- There is one intended difficulty level. The first complete mystery introduces investigative mechanics naturally through a genuine case, rather than a conspicuous tutorial.
- The game is semi-open-world during active investigations. Unrelated crimes, random side quests, playable private life and continuous gameplay between cases are outside scope.
- Network play is a possible future expansion, not initial release functionality.
- Detailed facial acting and body-language interpretation are not required core features.

## Development priorities

Prove the core investigation experience before investing heavily in graphical content or a large town. Develop incrementally through measurable, independently verifiable milestones. Plan for long-term capabilities without prematurely implementing them.

Every feature must serve the product vision and respect the approved design. Refer to the applicable project documentation instead of inventing new gameplay assumptions. Record unresolved product decisions and obtain approval before changing established design principles.

## Binding Git workflow and Kiro attribution

These rules apply immediately to all Kiro work, including specifications, documentation, implementation, testing and maintenance, across all sessions.

- **Never create a Git commit without explicit project-owner instruction to commit the relevant changes.** Leave work uncommitted otherwise. Completing a task, test, milestone or release preparation is not authorisation. No automatic, fixup or amended commits may bypass the rule.
- Report changes, test results and limitations; propose a commit message if appropriate. Scope any authorised commit to the relevant work and confirm unclear scope. Do not include unrelated pre-existing owner changes.
- Every authorised commit containing Kiro-assisted work must credit Kiro as a co-author using the Owner-approved Git commit-message trailer `Co-authored-by: Kiro <kiro@example.invalid>` (OD-01, see docs/decisions/OD-01-kiro-attribution.md). The domain is reserved and non-routable, so GitHub shows no linked profile; change the identity only with Owner approval. Preserve the human author and existing attribution. Provide the trailer for owner-created commits and do not credit Kiro on unrelated commits.
- Commit authorisation does not authorise a push, tag or publication. Treat these as separate actions.

[Development Roadmap](../../docs/development-roadmap.md) §2.5 details the reporting and milestone workflow. Keep this steering rule in force throughout the project.

## Working conventions for terminal commands and tools

Goal: keep routine development and verification moving with as few interactive permission prompts as possible, without weakening any safety or approval rule.

- Prefer simple, individual terminal commands over complex compound commands (long chains with `;`, `&&`, pipes or nested shells).
- Reuse the established project commands and verification scripts consistently (for example `tools/verify.ps1` and `dotnet run --project tools/StadensFall.Traceability`), with the same arguments each time.
- Avoid unnecessary PowerShell wrappers, dynamically constructed commands (string-built command lines, `Invoke-Expression`) and temporary scripts.
- Use the existing file-reading, search and editing tools instead of shell commands for reading, searching, creating and editing files.
- Where possible, divide a complex operation into independently safe, straightforward commands.
- Never bypass security restrictions, and never hide an operation that needs approval inside an already approved script or command.
- These conventions change no approval requirement. Commits, pushes, tags, architectural decisions, changes to requirements and the other Owner approvals above remain exactly as stated.
