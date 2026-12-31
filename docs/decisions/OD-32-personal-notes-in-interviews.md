# OD-32: Personal notes in interviews are conversation material and never acquired evidence (resolves C-08)

**Status:** Closed. Approved by the Owner on 2026-12-30 (at the corpus review, task 3.3). Recorded formally on 2026-12-31 at task 3.5 [M02-W02]. Requirements: R24.5, R24.6, R37.7, R37.8; OD-32, C-08.
**Sources:** Investigation design §§3.3 and 5.2, AI design §5.1. Corpus scenario UD-02 (`docs/evaluation/dialogue-corpus-v0-scenarios.md`).

## Question

May the Player present a personal note (a Journal note that the Player wrote) in an interview, and does it then count as evidence?

## Decision (Owner, approved)

**A personal note is conversation material only. It is never acquired evidence.**

1. A note is the Player's own text. It is never an `AcquiredRecord`, and no operation turns a note into one (R24.5, R27.2). The Journal keeps a note apart from the records it links to.
2. The Player may read a note aloud, quote it or paraphrase it in a question. The interviewee treats it as something the Player says, that is, as an assertion by the Player. An assertion grants the interviewee no knowledge and no belief that the content is true (R37.7), and it is no presentation of evidence (R24.6).
3. A note is never presented. There is no presentation form for a note, and no presentation is ever recorded for one (R24.6, R37.8).
4. A note creates no statement, no statement origin, no acquired record and no change of any fact. The interviewee reacts to it by the ordinary rules for something the Player says: it may deny, disagree, ask or not know, and it never reacts as if evidence had been put before it (R39.3).
5. A note that links to acquired records does not make the note presentable. The linked records are acquired in their own right and may be presented as records. The note stays what the Player wrote about them.

## Rationale and alternatives

- The Journal must keep a Player-written note about an unpreserved document apart from an acquired record of that document (R24.5). If a note could be shown as evidence, reading without preserving would become effective evidence by the back door (R24.1, R24.2), and a Player claim would be indistinguishable from preserved material (R9.1).
- Rejected: **a special class of presentable notes.** It would break the separation of statements, evidence and conclusions (R9) and make perceived evidence strength depend on what the Player typed (R39.3, R39.4).
- Rejected: **a note is presentable if it links to an acquired record.** A link is the Player's own organisation of the Journal (R27.3), not a property of the record.
- This is the position that the AI design already held (unpreserved notes are not evidence) and the one recommended in Appendix D. The decision makes it binding and testable.

## What this decision does not decide

- How a particular character answers when a note is read to it. That is decided by the knowledge, belief, disclosure and cooperation rules of task 3.6 and the response validation of task 3.10, within the corpus expectations of UD-02.
- The Journal and presentation user interface (M06). It must not offer a note for presentation. That follows from point 3 and is tested at the interface when it exists.
- Whether and how a note may support a case submission. The submission selects acquired records (R31), and this decision changes nothing there.

## Implementation at task 3.5

- There is no form for a note in the question interpretation or the presentation rules. The closed set of things a question can refer to (`Referent`: person, place, thing, record, statement) has no note form, and a structural test asserts that no type of `StadensFall.Core.Dialogue` mentions `PlayerNote` or `NoteId`.
- The permitted interpretation context never contains a note: records come only from the investigation's acquired records and the Player's own notes are never read (task 3.5, `InterpretationContext`).
- `EvidencePresentationRules` allows presentation only of an acquired record of the active investigation or a statement that the Player has legitimately heard or acquired, and only to the interviewee. A note's identity is not a record identity, so passing it is `RecordNotAcquired`, and the existing `PresentRecord` command refuses it as well.
- A note read aloud is interpreted as an assertion unit (`UnitIntent.Assertion`). Interpreting and remembering the turn changes no statement, no known statement, no acquired record, no note and no presentation.

## Tests

`InterviewPresentationTests` (a note's identity is no record and no command accepts it as one, a note read aloud creates no evidence and no presentation, no dialogue type of Core can refer to a note) and `QuestionInterpretationTests` (an assertion grants no knowledge). They cover corpus UD-02 at contract level. The interviewee's reply to UD-02 is verified with the response pipeline at tasks 3.10 and 3.17, and the in-world interview at task 7.5 uses this decision.

## Consequences

- C-08 is resolved. OD-32 is closed in the Appendix D register of the requirements.
- Task 7.5 (in-world interview) and the M06 presentation interface use this decision (`uses: OD-32`).
