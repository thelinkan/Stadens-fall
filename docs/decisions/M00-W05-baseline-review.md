# M00-W05: Baseline review record

Task: 1.9 [M00-W05]. Requirements: R2.1, R2.2, R2.5, R2.6, R4.2, R6.7; OD-02, C-05.
Date: 2026-12-21 (system date).
Source of the Owner confirmation: the Owner statement given in the Kiro conversation for task 1.9 (quoted in section 6).

## 1. Baseline definition

The project baseline is the content of Git commit `4f1fd15` ("Add master specification for Stadens fall"), verified with `git log` and `git diff 4f1fd15`. The commit includes two edits to design documents that the Owner approved: `docs/procedural-generation.md` (generator-version recording, C-19) and `docs/technical-architecture.md` (same-instant event ordering and chain protection). At the time of this review, the working copies of `docs/*` design documents, `starter-spec.md`, `.kiro/steering/product.md` and `README.md` are identical to that commit.

| Document | Header status as stated in the document | Baseline status |
| --- | --- | --- |
| `.kiro/steering/product.md` | Product steering (stated as approved) | Binding |
| `starter-spec.md` | Starting brief | Binding as the brief for the master specification |
| `docs/game-design.md` | "Revised design baseline; proposed and open items remain deferred" | Binding statements are binding; proposed, open and deferred items are not approved |
| `docs/domain-model.md` | Draft for review | Binding statements are binding; proposals remain proposals |
| `docs/investigation-design.md` | Draft for review | Same |
| `docs/ai-design.md` | Draft for review | Same |
| `docs/world-model.md` | Draft for review | Same |
| `docs/procedural-generation.md` | Draft for review | Same (includes Owner-approved C-19 edit) |
| `docs/content-format.md` | Draft for review | Same |
| `docs/asset-pipeline.md` | Draft for review | Same |
| `docs/technical-architecture.md` | Draft for review | Same (includes Owner-approved same-instant ordering edit). Godot is the selected engine direction; version, .NET and C# are proposals. |
| `docs/development-roadmap.md` | Proposed development baseline for review | Binding statements are binding; proposals remain proposals |
| `.kiro/specs/stadens-fall/requirements.md` | Master requirements | Baseline |
| `.kiro/specs/stadens-fall/design.md` | Master design | Baseline |
| `.kiro/specs/stadens-fall/tasks.md` | Master task plan | Baseline |

Not part of the baseline (created or changed after `4f1fd15` as M00 work, still uncommitted): `docs/code-conventions.md`, `docs/development-setup.md`, `docs/milestone-tracker.md`, `docs/decisions/*`, `.gitignore`, the `src/`, `tests/`, `tools/`, `content/` READMEs, `.kiro/specs/stadens-fall/tasks.meta.json`, and the task-status checkbox changes in `tasks.md` (tasks 1.1, 1.2, 1.3, 1.9). The checkbox changes record progress and do not change task content.

Resolutions recorded here:

- **OD-02: RESOLVED by Owner decision.** Wording: "The previously approved requirements, design documents and master task plan constitute the project baseline. Binding decisions remain binding, proposed technologies remain proposals, and unresolved decisions remain open until their scheduled decision points."
- **C-05: RESOLVED.** The Draft or Proposed headers are interpreted as in the OD-02 decision. Each document's own statements decide what is binding and what is a proposal. No document header was edited.

## 2. Milestone dependency summary

Authoritative sources: `docs/development-roadmap.md` §3 and the tracker in `tasks.md` ("Milestone tracker (R5)"). Appendix A of requirements.md lists the achieved-when conditions. The table below only repeats predecessor gates.

| Milestone | Predecessors | Milestone | Predecessors |
| --- | --- | --- | --- |
| M00 | none | M08 | M03, M04, M05, M07 |
| M01 | M00 | M09 | M06, M07, M08 |
| M02 | M01 | M10 | M02, M06 |
| M03 | M01 | M11 | M04, M05, M06 |
| M04 | M00, M01, M02 | M12 | M09; M10 and M11 by default |
| M05 | M01, M03 | M13 | M12, M03 |
| M06 | M02, M03, M04, M05 | M14 | M09 (features pulled forward when Case 1 needs them) |
| M07 | M04, M06 | M15 | M13, M14 (may be narrowed only with Owner approval) |
| M16 | separate Owner approval (not approved, not executable) | | |

Note: C-04 (M10 hardware targets are satisfied transitively through M06) and C-02 (pull-forward of M14 capabilities that Case 1 needs, decided at task 8.7) are recorded in Appendix E.

## 3. First-release profile

- Recommended profile: first public release includes M10 (local Swedish speech) and M11 (personal driving and colleague-assisted transport).
- Status: **unchanged and open (OD-17)**. The Owner has not changed it in this review. It is decided at M07-W05 (task 8.7) and verified at M07-GATE and M12-W01. Until then, `tasks.md` keeps the default that M12 depends on M09, M10 and M11.
- Not decided here: OD-34 (player character creation scope, M07-W05) and OD-16 (Case 1 story, M07-W01).

## 4. Open-decision register summary (requirements.md Appendix D)

Status values: resolved, partly resolved, open. "Task" is the decision task in `tasks.md` (work package in brackets). "Open" means not approved until the decision point.

| OD | Subject | Status | Decision point |
| --- | --- | --- | --- |
| OD-01 | Kiro co-author identity | **Resolved** (Owner approved option A, `Co-authored-by: Kiro <kiro@example.invalid>`; see `OD-01-kiro-attribution.md`) | Task 1.2 (M00-W01) |
| OD-02 | Baseline status of Draft/Proposed documents | **Resolved now** (Owner decision, section 1) | Task 1.9 (M00-W05) |
| OD-03 | Godot version, .NET, C#, primary platform | Open (engine direction Godot is selected) | Task 1.4 (M00-W02) |
| OD-04 | Save and media storage | Open | Task 1.6 (M00-W03) |
| OD-05 | Content format, container, identifiers | Open | Task 2.1 (M01-W02) |
| OD-06 | Large binary strategy | **Resolved** (approved at task 1.2: Git LFS direction, see `OD-06-large-binary-strategy.md`); application reviewed at task 5.3 (M04-W02) | Task 1.2 |
| OD-07 | Local model, runtime, structured output | Open | Task 3.1 (M02-W01); final at M02-GATE (3.18) |
| OD-08 | Hardware targets and latency benchmark | Staging resolved (C-01); thresholds open | Provisional at task 1.8 (M00-W04); M02-GATE (3.18); task 5.8/5.9 (M04-W06) |
| OD-09 | Evidence-sufficiency representation | Open | Task 2.27 (M01-W04) |
| OD-10 | Submission interface | Partly resolved (C-17 resolved); interface open | Task 7.9 (M06-W06) |
| OD-11 | Journal, timeline and field access automation | Open | Task 7.6 (M06-W04) |
| OD-12 | Permission and authority rules | Open | Tasks 7.3 (M06-W02) and 15.1 (M14-W01) |
| OD-13 | Delegated interview control and suggested questions | Open | Task 7.7 (M06-W05) |
| OD-14 | Time multipliers, pause, durations, sleep, fatigue, waiting | Open (concepts agreed, values open) | Tasks 6.3 (M05-W01) and 6.15 (M05-W05) |
| OD-14a | World time while awaiting an AI response (alternatives A to E) | Open, no alternative chosen | Task 6.3 (M05-W01); real-model confirmation at 7.10 (M06) |
| OD-15 | Time precision, calendar, time zone | Open | Task 2.1 (M01-W02) |
| OD-16 | Case 1 story, date, deadline, geography | Open (Owner-authored) | Task 8.2 (M07-W01) |
| OD-17 | Speech and driving required for first release | Open (recommended: required) | Task 8.7 (M07-W05) |
| OD-18 | Persistent consequence variables | Open | Task 4.15 (M03-W04) |
| OD-19 | Revision retention, severe-defect recovery, migration range | Open; initial policy at M03-W01, final at M12-W01 (timing accepted by Owner) | Tasks 4.1 and 13.1 |
| OD-20 | Colleague-assisted travel presentation | Open | Task 12.6 (M11-W04) |
| OD-21 | Split into OD-21a and OD-21b | Not applicable (split) | n/a |
| OD-21a | Campaign sequence ownership | Open | Task 2.1 (M01-W02) |
| OD-21b | Speech engines and audio retention | Open | Task 11.2 (M10-W01) |
| OD-22 | Visitor generation bounds and retention | Open | Task 6.10 (M05-W03) |
| OD-23 | Recovery saves, slot UX, backups | Open (unapproved, C-06) | Task 4.4 (M03-W02); status at 13.4 |
| OD-24 | Editor and tool language, player tools | Open | Task 16.6 (M15-W05) |
| OD-25 | Runtime-generated persons in authored Mysteries | Open | Task 14.1 (M13-W01) |
| OD-26 | Character rig, body variation, texture workflow | Open | Tasks 5.3 (M04-W02) and 5.5 (M04-W04) |
| OD-27 | Archive search fields, workflow, permissions | Open | Tasks 7.6 (M06-W04) and 15.2 (M14-W02) |
| OD-28 | Multiple-perpetrator submission rules | Open | Task 15.11 (M14-W06) |
| OD-29 | Tamper protection of local content | Open | Task 13.4 (M12-W06) |
| OD-30 | Model and runtime licences | Open | Task 3.17 (M02-W07); 13.6 (M12-W04) |
| OD-31 | Initial life-event categories | Open | Tasks 4.15 (M03-W04) and 16.4 (M15-W03) |
| OD-32 | Player notes in interviews | Open (recommended: conversation only) | Task 3.5 (M02-W02) |
| OD-33 | Interior and street edge presentation, streaming, boundary | Open | Task 5.4 (M04-W03) |
| OD-34 | Player character creation options | Open (approved for inclusion) | Task 8.7 (M07-W05); public scope at 13.2 |
| OD-35 | Public communication and Tip rules | Open (approved for inclusion) | Task 15.5 (M14-W03) |
| OD-36 | Interiors beyond Case 1 and railway station | Open (approved for inclusion) | Task 8.6 (M07-W04) |
| OD-37 | Same-instant event-chain limit | Partly resolved (configurable safety limit, not gameplay); numeric value open | Task 6.5 (M05-W02) |

Contradictions in Appendix E: C-01, C-12 to C-20 are resolved or approved. C-05 is resolved by this record. C-06, C-07, C-08 and C-11 still say "Owner decision: yes" and are decided at their own decision points (OD-23, OD-21a, OD-32, M07-W01), not now. C-02, C-03, C-04, C-09, C-10 need no Owner decision.

## 5. Issues requiring explicit Owner approval now

1. **OD-01: Kiro attribution identity. RESOLVED.** The Owner approved option A, `Co-authored-by: Kiro <kiro@example.invalid>` (`docs/decisions/OD-01-kiro-attribution.md`). Commit `4f1fd15` already used it, so it is retroactively confirmed. Task 1.2 is complete.
2. **Placeholder update after OD-01. RESOLVED (replaced on Owner approval, 2026-12-21).** `OWNER_APPROVED_KIRO_EMAIL` in `.kiro/steering/product.md` and `starter-spec.md` §9 was replaced with `Co-authored-by: Kiro <kiro@example.invalid>`.

No other Appendix D or E item has an M00 decision point that is still open and unassigned. OD-03, OD-04, OD-08 (provisional criteria) and OD-05 are decided at their scheduled tasks (1.4, 1.6, M00-W04, 2.1). The Owner statement keeps them open until then.

## 6. Recorded outcome

- The Owner confirmed the baseline in section 1 and the initial development scope: work proceeds from M00 onward in the order of `tasks.md`, with M16 not approved.
- Owner statement (verbatim intent): "The previously approved requirements, design documents and master task plan constitute the project baseline. Binding decisions remain binding, proposed technologies remain proposals, and unresolved decisions remain open until their scheduled decision points. Prepare the baseline review record and identify any remaining issues that require my explicit approval."
- Date: 2026-12-21. Source: the Kiro conversation for task 1.9.
- Release profile unchanged (OD-17 open). OD-01 is resolved (option A); the placeholder was replaced in product.md and starter-spec.md on Owner approval (section 5).
- No commit, push or tag was made.
