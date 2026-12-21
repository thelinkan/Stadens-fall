# OD-01: Kiro attribution identity

Status: **Approved by Owner** (option A)
Task: 1.2 [M00-W01]. Requirements: R1.4, R1.5.

## Context

The binding Git workflow requires every authorised commit containing Kiro-assisted work to carry a `Co-authored-by: Kiro <email>` trailer. The steering file and starter spec originally contained the placeholder `OWNER_APPROVED_KIRO_EMAIL`; it was replaced with the approved identity on 2026-12-21 (see Follow-up). Kiro must not invent an address. The Owner supplies the identity.

## Research result

- Kiro's [GitHub documentation for Kiro Web](https://kiro.dev/docs/web/github/) (section on branches and commits) states that the Kiro Web agent includes both the user and itself as co-authors in commits it makes.
- Neither that page nor the [IDE source-control page](https://kiro.dev/docs/ide/editor/source-control/) publishes an official co-author name or email for IDE-assisted commits.
- No officially documented Kiro email associated with a GitHub account was found.
- GitHub counts a co-author only if the email is associated with a GitHub account (GitHub docs, "Creating a commit with multiple authors").

## Options for the Owner

| Option | Trailer | Notes |
| --- | --- | --- |
| A | `Co-authored-by: Kiro <kiro@example.invalid>` | Already used in commit 4f1fd15. The domain is reserved and non-routable. The message records attribution, but GitHub shows no profile link. |
| B | Exact trailer copied from a real commit made by the Kiro Web agent or the Kiro Agent GitHub app in this repository | Only if the Owner uses Kiro Web. Copy it from the real commit and verify it. Do not guess the bot's noreply address. |
| C | Another Owner-supplied identity | Owner provides name and email. |

## Recommendation

Option A until a verified official identity exists.

## Follow-up

On Owner approval (2026-12-21), the placeholder `OWNER_APPROVED_KIRO_EMAIL` in `.kiro/steering/product.md` and `starter-spec.md` §9 was replaced with `Co-authored-by: Kiro <kiro@example.invalid>`.

On Owner approval (2026-12-21), `docs/development-roadmap.md` §2.5, `.kiro/specs/stadens-fall/requirements.md` R1.4 (and the OD-01 row in Appendix D) and `tasks.md` (Binding Git workflow section) were aligned with the approved identity.

## Decision

Approved by the Owner: option A. Owner statement: "use the template mail you used for your first commit".

Trailer: `Co-authored-by: Kiro <kiro@example.invalid>`

- `example.invalid` is a reserved non-routable domain. Attribution is recorded in the commit message, but GitHub shows no linked profile.
- Revisit if a verified official Kiro identity becomes available.
- Commit `4f1fd15` already used this trailer, so it is now retroactively confirmed.
