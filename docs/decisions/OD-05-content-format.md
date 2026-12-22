# OD-05: Canonical content format, container, identifier and revision syntax

**Status:** Closed. Approved by Owner (2026-12-22), with the technical questions Q4 to Q7 resolved by the Owner on 2026-12-22 (below). Task 2.1 [M01-W02]. Requirements: R17.1, R17.2, R18.5, R21.7, R22.1; OD-05. Confirms finally the direction recorded in `docs/decisions/OD-04-OD-05-direction.md`.
**Detailed contracts:** [`docs/content-contracts.md`](../content-contracts.md) sections 1 to 6.

## Decision (Owner, approved)

1. **UTF-8 JSON** is the canonical structured content format, with **JSON Schema plus additional semantic validation**.
2. Content is kept in **logically organised directories and separate files** during development. Longer Swedish texts, documents and other resources may be stored separately and referenced by structured definitions.
3. **Stable namespaced authored identifiers.** **Collision-safe persisted identities** for generated entities. Identifiers do not depend on display names, file paths or presentation assets.
4. **Independently versioned content packages and schema versions, explicit compatibility rules and exact revision locking.** Not every newer revision is assumed to be compatible.
5. The **final distribution container and compression format are deferred** until distribution requirements justify the decision.

## Rationale and alternatives

- JSON is readable and diffable in Git, parseable with the base library (`System.Text.Json`), editable by tools and assistants, and avoids a scripting language in content (R21.1). The round-trip spike (task 1.6) showed exact handling of Swedish text and escapes.
- Alternatives considered at the direction stage: YAML or another human-friendly format (rejected: a second canonical representation of the same facts is forbidden, CF §3.1), a binary or database format (rejected: not reviewable in Git), scripting in content (rejected by R21.2).
- Deferring the container keeps the loader independent of it: packages are read through a read-only abstraction and the directory is the first implementation.

## Consequences

- Every content file is canonical JSON (contracts section 5). Properties and enumerated values use `snake_case`. `null` is not a content value. Numbers are integers at M01. Bounded parsing limits are provisional and confirmed by tests.
- Each package has `manifest.json` at its root and no nesting. Schemas live in `schemas/content/v<n>/` and are embedded in the engine.
- No package may be added under `content/` before the validator of task 2.9 (the `tools/verify.ps1` placeholder enforces it). Fixtures live under `tests/fixtures/content/`.
- The technical rules inside the Owner decision were settled by the Owner's resolutions below (contracts section 12): package revision as an integer with explicit `backward_compatible_since` (Q5), generated identity scheme (Q4), the sixth package type `campaign` (Q6) and the schema validation library (Q7). Fractional numbers are decided per schema field (clarification B).

## Depends on this decision

2.2 (identity and references), 2.8 (manifests, loader, canonical printer), 2.9 (validator), 2.10, 2.11, 2.12, 2.17, 2.18 (ContentLock), 2.19; later 4.2 (durable lock), the case content of M07 and the distribution decision at M12 (container, compression).

## Owner resolution of open questions (2026-12-22)

| Q | Owner resolution (recorded as given) | Specified in |
| --- | --- | --- |
| Q4 | Approve `gen:<career-id>:<counter>`. Persist the counter and restore it with the career state. Reproducibility applies to equivalent generation sequences. References from discarded or divergent save branches must not be silently merged. | contracts 3.4, 3.4.1 |
| Q5 | Approve monotonically increasing integer revisions. Compatibility must be explicitly declared and verified rather than inferred from revision numbers. Preserve exact revision locking for active cases and supported saves. | contracts 4.1, 4.3, 4.6 |
| Q6 | Approve `campaign` as a separate versioned package type. | contracts 2, 8 |
| Q7 | Use an established .NET JSON Schema library supporting Draft 2020-12, such as JsonSchema.Net. Pin its version and verify its licence and required behaviour. Keep domain-specific semantic validation separate. Do not implement a general-purpose JSON Schema validator ourselves. | contracts 6 |

**Clarification B (numbers).** Fractional JSON numbers are not prohibited globally. Individual schemas decide whether integers or decimal values are permitted. Authoritative clock values, counters and revision numbers remain integers. The contract (section 5.1) parses and compares decimals as `System.Decimal`, prints them without exponent or trailing zeros and never as `-0`, requires `x-sf-scale` per decimal field, and keeps the 2^53 − 1 integer limit.

**Provisional details the Owner left to the contract.** The generated-identity branch rule (branch id, lineage, `fork_counter`, rejection code `SFC-SAVE-001`) is provisional until the save schema work at M03-W01. The numeric parsing limits stay provisional until tasks 2.8 and 2.15.

### Dependencies and verification

| Item | Version | Licence | Added by | Verification |
| --- | --- | --- | --- | --- |
| JsonSchema.Net | 9.7.3 verified (latest stable); 8.0.5 is the last release with an MIT licence expression | 9.7.3: Open Source Maintenance Fee Agreement (`OSMFEULA.txt`), source MIT. 8.0.5: MIT | Task 2.8 | Probe at task 2.1 (below). Behaviour tests for the portable subset at task 2.8 |
| JsonPointer.Net | 7.1.1 (with 9.7.3), 6.0.1 (with 8.0.5) | 7.1.1: OSMFEULA. 6.0.1: MIT | Task 2.8 | Transitive |
| Json.More.Net | 3.1.1 (with 9.7.3), 2.2.0 (with 8.0.5) | 3.1.1: OSMFEULA. 2.2.0: MIT | Task 2.8 | Transitive |
| Humanizer.Core | 3.0.10 (with 9.7.3) | MIT | Task 2.8 | Transitive |

Full details: [Dependency Register](../dependency-register.md). Nothing was added to `Directory.Packages.props` or any lock file at task 2.1.

**Owner decision, 2026-12-22: schema library.** Option C is the preferred direction. Task 2.8 first evaluates `Corvus.Text.Json.Validator` (appears to support Draft 2020-12 runtime validation under Apache-2.0; version, licence and dependencies unverified until then) for functionality against the portable subset of contracts section 6, diagnostics (instance location, keyword), .NET 10 compatibility, offline schema resolution (embedded schemas, no network fetch of `$ref` or `$schema`), security (bounded evaluation, regular-expression timeouts and ReDoS, no remote references) and direct and transitive dependency licences. If it satisfies these, it is used behind the schema-validation abstraction. If not, option B, JsonSchema.Net 8.0.5 (with JsonPointer.Net 6.0.1, Json.More.Net 2.2.0 and Humanizer.Core, including transitive dependencies), is evaluated as fallback. The maintenance-fee-licensed releases (JsonSchema.Net 9.x, JsonPointer.Net 7.x, Json.More.Net 3.x) are **not adopted** without a separate Owner decision. The evaluation is a prerequisite of task 2.8 and is recorded in the dependency register before the dependency is added. Semantic validation stays separate (Q7). The version table above and the 9.7.3 probe below are the task 2.1 evidence and are historical.

**Licence finding (task 2.1 finding, historical; the decision is the paragraph above).** The Owner expected MIT for JsonSchema.Net. The NuGet binaries of the 9.x line carry the Open Source Maintenance Fee Agreement instead of an MIT expression: a maintenance fee applies only to users with revenue-generating activity and at least US$10,000 annual gross revenue, the agreement says it is not a licence fee, and the MIT source and self-compiled binaries stay free. The Owner chooses between accepting 9.7.3, pinning 8.0.5 or choosing another library. Task 2.8 does not start the package work until the Owner has chosen.

**Probe at task 2.1** (temporary console project on net10.0 under `%TEMP%`, JsonSchema.Net 9.7.3, Windows, deleted afterwards). A draft 2020-12 schema with `additionalProperties: false`, `required`, `enum`, `pattern`, `$ref` into `$defs`, `uniqueItems`, `prefixItems`, `oneOf`, `minimum`, `maximum` and the unknown keywords `x-sf-ref` and `x-sf-array`:

| Instance | Result |
| --- | --- |
| Valid instance | valid |
| Valid instance with the `x-sf-ref` keyword present in the schema | valid (unknown keyword tolerated) |
| Extra member `extra` | invalid, `additionalProperties` at the root and at `/extra` |
| Missing `rooms` | invalid, `required` at root |
| `kind` outside the enum | invalid, `enum` at `/kind` |
| `id` with upper case (pattern through `$ref`) | invalid, `pattern` at `/id`, evaluation path `/properties/id/$ref` |
| Bad array item | invalid, `pattern` at `/rooms/1` |
| Duplicate array items | invalid, `uniqueItems` at `/rooms` |
| `revision` 2147483648 | invalid, `maximum` at `/revision` |
| `oneOf` with no matching branch | invalid, `oneOf` at `/shape` with per-branch causes |
| `prefixItems` type mismatch | invalid, `type` at `/pair/1` |
| `revision` written `1.0` | valid for `type: integer` (so the reader must enforce number tokens) |

**Verification plan.** Task 2.8 adds automated tests that evaluate the portable subset of contracts section 6 through the project's own wrapper, including the cases above, deterministic diagnostic order, no external `$ref` resolution, and the mapping of failures to `SFC-SCHEMA-001` with a JSON Pointer. The semantic validation stays outside the library. Task 2.11 covers the canonical round trip including decimals.

## Open items

None. The library choice is assigned to the task 2.8 evaluation (Owner decision, 2026-12-22, above). The provisional parsing limits are confirmed by the tests of tasks 2.8 and 2.15.