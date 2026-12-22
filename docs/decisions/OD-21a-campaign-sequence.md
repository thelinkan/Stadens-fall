# OD-21a: Official campaign sequence ownership (resolves C-07)

**Status:** Closed. Approved by Owner (2026-12-22), with the technical question Q6 and clarification A resolved by the Owner on 2026-12-22 (below). Task 2.1 [M01-W02]. Requirements: R20.1 to R20.7, R22.1, R22.2; OD-21a, C-07.
**Detailed contracts:** [`docs/content-contracts.md`](../content-contracts.md) section 8.

## Decision (Owner, approved)

1. A **single, separately versioned official campaign definition** is the authoritative owner of case ordering, for example `content/campaign/sequence.json`.
2. **Individual mystery definitions own their authored start times, deadlines and scenario-specific conditions.** Chronological consistency is validated against the official sequence.
3. **Campaign order is never inferred** from file names, installation order or package discovery. There are **no independently editable duplicate campaign-order definitions**.
4. **New official releases may extend the sequence**, subject to the approved chronology, compatibility and save-preservation rules.

## Technical contract proposed within the decision (see contracts section 8)

- The sequence is the package `content/campaign/` (package type `campaign`, Q6, approved) with `manifest.json` and `sequence.json`. The package revision is the sequence revision.
- `sequence.json` holds one `campaign_sequence` definition whose ordered `entries` give the case order by array position. Each entry names the mystery, its package and the explicit list of supported package revisions. There is no margin member (R20.4: no global minimum margin).
- A mystery definition has no order member. Any order, position, predecessor or successor member is a schema error.
- Validation: references resolve, no duplicates, every supported revision has a valid exact start and a later deadline, and for consecutive entries every supported successor revision starts strictly after every supported predecessor revision's deadline. Order is read only from the sequence.
- Extension: a new sequence revision is append-only relative to earlier supported revisions, and supported revisions only grow until the retention policy (OD-19) says otherwise.
- Saves: the Content_Lock records the campaign package revision and digest. A restored case resolves its order under the locked sequence. Completed cases record the mystery and the exact revision played.

## Rationale and alternatives

- One owner removes the conflict C-07 between CF §7.1 (sequence only proposed) and WM §2.2 (canonical sequence binding).
- A `sequence` member in each mystery, or order from file names or dates, was rejected: it would create several editable order definitions or make order depend on installation.
- The Owner decision fixes the file location. Giving it a package manifest reuses the ordinary revision, integrity and lock mechanism instead of a second one.

## Consequences

- C-07 is resolved. CF §7.1 and design section 13 listed "canonical order" among mystery fields. Both were corrected on 2026-12-22 (clarification C): order is derived from the position in the campaign sequence and is not a mystery field.
- The official sequence file is created with Case 1 content (M07, OD-16) and not before. Until task 2.9 no file may exist under `content/`.

## Depends on this decision

2.9 (chronology validation), 2.14 (Property 7), 2.18 and 2.19 (ContentLock, Property 8); later 4.2 (durable lock storage), 4.17 (Transition_Service, case boundary selection), M07 (the first sequence entry), M13 (extension of the sequence by a later release).

## Owner resolution of open questions (2026-12-22)

| Q | Owner resolution (recorded as given) | Specified in |
| --- | --- | --- |
| Q6 | Approve `campaign` as a separate versioned package type. | contracts 2, 8 |

**Clarification A (campaign revision locking), recorded as given.** An active case retains its exact locked campaign revision. An existing career must nevertheless be able to adopt a compatible append-only campaign revision during a case transition, including when the career is waiting for the next published case. Previous case order, history and save semantics must be preserved.

**How the contract specifies it (section 8.7):**

- Adoption only inside the atomic transition, or at the `WaitingForNextCase` state at such a transition. Never during an active case, its saves or any Case_Start_Backup.
- The candidate revision must be installed, newer, compatible by the declared `backward_compatible_since`, and append-only relative to the career's locked revision: the same prefix of entries in the same order, and the supported revisions of every played entry still contain the revision that was played.
- The transition records the adopted revision in the new case's Content_Lock. Earlier case records keep their original lock.
- An incompatible revision is rejected as a whole with `SFC-HIST-009` naming the cause. The career keeps its locked revision and a waiting career stays waiting.
- Aligned with R20 (chronology across supported revisions), R22 (lock and retention), R50 to R52 (transition and active-case isolation) and the `WaitingForNextCase` state of design section 11.

**Decided (Owner decision, 2026-12-22).** Approved: if a candidate campaign revision is incompatible, the career continues under the currently supported (locked) revision when that revision contains a valid next case. A case is never skipped and previous case history is never modified. This was previously a proposal beyond the Owner's wording (waiting career only). Contracts 8.7 rule 5.

### Dependencies and verification

No new dependency. Verification is by the tests of tasks 2.9 and 2.14 (chronology and sequence extension rules, Property 7), and 2.18 and 2.19 (Content_Lock, Property 8) plus 4.17 (Transition_Service adoption tests listed in contracts section 8.7).

## Open items

None. The adoption fallback was decided by the Owner on 2026-12-22 (above and contracts section 12).