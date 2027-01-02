# Stadens fall — Content Contracts

**Status:** Contracts recorded at task 2.1 (M01-W02), 2026-12-22. They implement the Owner decisions OD-05, OD-15 and OD-21a ([OD-05](decisions/OD-05-content-format.md), [OD-15](decisions/OD-15-temporal-policy.md), [OD-21a](decisions/OD-21a-campaign-sequence.md)). The Owner resolved the technical questions Q1 to Q8 and gave clarifications A to C on 2026-12-22 (section 12). Approved dependencies and their licences are listed in [Dependency Register](dependency-register.md).
**Amendment (Owner decision, 2026-12-22):** the Owner decided the JSON Schema library direction (section 6), the historical Stockholm time-zone defect and the historical date range (section 7), the campaign adoption fallback (section 8.7) and old time-zone database handling (section 7.3.1). Section 12 records them. Documentation only, no dependency added.
**Scope:** The detailed syntax and validation contracts that tasks 2.2 to 2.19 implement and test: package layout, manifest, identifiers, versions and locks, canonical JSON, schema dialect, time, campaign sequence and diagnostics. Documentation only. No production code, schema file, content or test exists yet.

## 0. How to read this document

- **Decided** means that it follows directly from an Owner decision (OD-05, OD-15, OD-21a). It changes only with Owner approval.
- **Proposed** means that the Owner decisions leave room and this document proposes a concrete rule so that tasks 2.2 to 2.19 can be implemented and tested. A rule marked **[Q n]** was a technical question that the Owner has since resolved (section 12, 2026-12-22). Such a rule is now decided. Implementing tasks may build on a proposed rule, and must raise a deviation instead of silently changing it.
- **Provisional** is a numeric limit or range. It is an initial value that the implementing task confirms or corrects by tests, and the correction is recorded here.
- This document refines [Content Format](content-format.md) (CF). Where the illustrative examples of CF (for example the manifest in CF §4.2) differ, this document governs (section 13).
- Examples use illustrative identifiers and dates. They establish no canonical scenario content (OD-16 is open).
- JSON property names and enumerated values are lowercase `snake_case`. Everything in this document is English. Player-facing text inside content is Swedish.

---

## 1. Package layout on disk (development)

**Decided (OD-05):** logically organised directories with separate files during development. The final distribution container and compression are deferred until distribution requirements justify the decision (OD-05). Nothing in the loader may depend on the container: it reads a package through an abstraction (a `IPackageSource`-like read-only view of relative paths and bytes), and the directory is the first implementation.

**Proposed layout** (matches `content/README.md` and CF §13.1, without creating empty directories):

```text
content/
  README.md                       (exists; the only file allowed until task 2.9, see below)
  campaign/                       package type campaign (section 8)
    manifest.json
    sequence.json
  town/
    base/                         package type town_base
      manifest.json
      definitions/                structured definitions (any sub-directories)
      resources/                  referenced long texts and other resources
    extensions/<dir>/             package type town_extension
  mysteries/<dir>/                package type mystery
    manifest.json
    definitions/                  player-facing and world definitions
    protected/                    protected truth and solution explanation (separate access path, design D14)
    resources/
  catalogues/<dir>/               package type catalogue
  assets/<dir>/                   package type asset_bundle
schemas/
  content/v1/*.schema.json        JSON Schema documents for schema_version 1 (section 6)
tests/fixtures/content/           validator and loader fixtures (never under content/)
```

Rules:

1. **Package root.** A package root is a directory that contains a file named exactly `manifest.json`. Discovery scans `content/` recursively for `manifest.json`. Directory names carry no meaning and are never an identity (R17.7). Convention: lowercase kebab-case.
2. **No nesting.** A `manifest.json` below another package root is an error (`SFC-FILE-010`). Two package roots with the same `package_id` and `revision` are an error (`SFC-DEP-007` if digests differ, `SFC-REF-004` otherwise).
3. **Discovery order is irrelevant.** Results never depend on directory enumeration order. Diagnostics are sorted (section 9.3).
4. **Symbolic links and reparse points** inside a package are never followed and are rejected (`SFC-FILE-011`).
5. **Where schemas live.** `schemas/content/v<schema_version>/` at the repository root is the source of truth. The engine embeds the schemas of the schema versions it supports as assembly resources at build time, so the loader never reads schemas from the content directory or from the repository. A package never carries its own schema.
6. **Definition files.** Each file listed under `entry_points.definitions` (a file, or a directory containing `*.json` files recursively) is a UTF-8 JSON document of the form `{ "definitions": [ <definition>, ... ] }`. A definition is an object with the members `kind` (a definition kind, section 3.5) and `id` (section 3.1) plus kind-specific members. One file may contain several definitions, and moving a definition between files never changes its identity (R17.7). The schema version of every document in a package is the `schema_version` of the manifest. Documents carry no version of their own.
7. **Long texts and other resources.** Longer Swedish texts, documents and other resources are stored as separate files under the paths listed in `entry_points.resources` (convention: `resources/`). A definition refers to a text by a **text reference**: either an inline string (at most 64 KiB, provisional) or the object `{ "resource": "<package-relative path>" }`. A resource file is not a domain entity and has no identity. The path is a location inside the package, never a domain key (section 3.6). Resource path rules:
   - Package-relative, `/` as separator, no leading `/`, no `\`, no drive letter or UNC prefix, no `.` or `..` segment, no empty segment, no segment ending in `.` or space, no control characters, no Windows reserved device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1` to `COM9`, `LPT1` to `LPT9`, with or without extension), NFC-normalised.
   - Segment length at most 64 and whole path length at most 240 characters (provisional, keeps Windows paths short).
   - Two paths in one package that differ only by case are an error, so a package behaves identically on Windows and Linux.
   - The resolved path must stay inside the package root after normalisation. A reference to a missing file is `SFC-FILE-009`.
   - Allowed extensions at M01: `.json` (definitions) and `.txt` (plain UTF-8 Swedish text, no markup meaning). Other extensions (images, audio, models) are added by explicit decision together with the asset pipeline (`docs/asset-pipeline.md`).
   - A text resource is UTF-8 without BOM, NFC, and LF line endings (CRLF is accepted on input and reported by the format check, section 5.3).
8. **Placeholder interaction (resolved at task 2.9).** `tools/verify.ps1` no longer has the placeholder: its content step runs `StadensFall.ContentTool validate content`, the layered validator. The sentence that follows is the history of the placeholder: it failed if `content/` held any file except `README.md` and `.gitkeep`, and therefore no package could be added under `content/` before task 2.9. All fixtures for tasks 2.2 to 2.19 live under `tests/fixtures/content/`. Task 2.9 must also run the real validator over `content/campaign/` as soon as it exists.

---

## 2. Package manifest

**Decided:** a manifest with package ID, type, revision, schema version, engine compatibility, required capabilities, dependencies, entry points and integrity information (R17.2). Package types are `town_base`, `town_extension`, `mystery`, `catalogue` and `asset_bundle` (design section 13).
**Decided [Q6], Owner 2026-12-22:** `campaign` is a sixth package type, separately versioned, that holds the official campaign sequence (section 8). It has the same manifest, revision, integrity and Content_Lock mechanism as every other package type. There is no second versioning or locking path for the sequence.

### 2.1 Fields

| Member | Type | Required | Meaning |
| --- | --- | --- | --- |
| `package_id` | package identifier (section 3.1) | yes | Stable identity of the package. |
| `package_type` | enum | yes | `town_base`, `town_extension`, `mystery`, `catalogue`, `asset_bundle`, `campaign`. Selects the ownership and validation rules. |
| `revision` | integer 1 to 2147483647 | yes | Package revision (section 4.1). |
| `backward_compatible_since` | integer 1 to `revision` | yes | Lowest revision of this package that this revision is declared compatible with (section 4.3). Equal to `revision` means "compatible with nothing earlier". |
| `schema_version` | integer ≥ 1 | yes | Content schema version used by every document in the package (section 4.2). |
| `engine` | object | yes | `min_version` (engine version string, required) and `max_version_exclusive` (optional). |
| `required_capabilities` | array of `{ "id", "version" }` | yes (may be empty) | Engine capabilities needed. `id` is a lowercase dotted name (`investigation.interview`), `version` an integer. Sorted by `id`, no duplicate `id`. |
| `required_generator_version` | reserved | no | Reserved name for the generator version that the generation permissions need (R23.6, R54). Syntax is defined by the generator task. |
| `dependencies` | array of dependency objects | yes (may be empty) | Section 2.2. Sorted by `package`. |
| `entry_points` | object | yes | `definitions`: array of package-relative file or directory paths. `resources`: array of package-relative directory paths (may be empty). |
| `integrity` | object | yes | Section 4.5. |
| `public_metadata` | object | no | `title` and `description`, Swedish, without hidden case information (CF §4.2, design D14). |

Unknown members are rejected (`additionalProperties: false`). A `campaign` package must have `dependencies: []`.

### 2.2 Dependency object

`{ "package": <package id>, "min_revision": <int>, "max_revision": <int, optional>, "optional": <bool, default false> }`

The acceptance rule is in section 4.3. Required dependencies must resolve, closed and acyclic (R17.4). An optional dependency enhances ambience only, and a package must stay valid without it. An optional dependency that no installed revision satisfies is ignored completely: it establishes no dependency order and no merge precedence (section 4.3).

### 2.3 Example (illustrative, canonical member order, placeholder digests)

```json
{
  "backward_compatible_since": 1,
  "dependencies": [
    {
      "min_revision": 3,
      "package": "stadensfall:pkg/town-base"
    }
  ],
  "engine": {
    "max_version_exclusive": "1.0.0",
    "min_version": "0.2.0"
  },
  "entry_points": {
    "definitions": [
      "definitions/",
      "protected/"
    ],
    "resources": [
      "resources/"
    ]
  },
  "integrity": {
    "algorithm": "sha256",
    "files": [
      {
        "bytes": 1834,
        "path": "definitions/mystery.json",
        "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
      },
      {
        "bytes": 2210,
        "path": "resources/intro.txt",
        "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
      }
    ],
    "package_digest": "0000000000000000000000000000000000000000000000000000000000000000"
  },
  "package_id": "stadensfall:pkg/case-001",
  "package_type": "mystery",
  "public_metadata": {
    "description": "Platshållartext på svenska.",
    "title": "Fall 1"
  },
  "required_capabilities": [
    {
      "id": "investigation.evidence_collection",
      "version": 1
    },
    {
      "id": "investigation.interview",
      "version": 1
    }
  ],
  "revision": 1,
  "schema_version": 1
}
```

### 2.4 Manifest-level validation (layers file/package, schema, dependency)

- Schema valid, `schema_version` in the engine's explicit supported set (`SFC-SCHEMA-002`).
- `package_id` kind package, not reserved-namespace misuse (section 3.3).
- Every required capability supported by the engine at exactly that version (section 4.4). Otherwise loading or progression fails with `SFC-DEP-005`. The mechanic is never omitted (R17.3).
- Engine version within `[min_version, max_version_exclusive)` (`SFC-DEP-006`).
- Dependencies resolved by the rule in section 4.3 and cycle-checked (`SFC-DEP-001` to `SFC-DEP-004`). Competing definitions are merged only by resolved (applied) dependencies, as defined in section 4.3, and typed merge rules, never by file order or last-file-wins (R17.5). Two definitions with one `id` and no declared typed merge rule are `SFC-REF-004`.
- Integrity: every listed file exists with the stated size and SHA-256, and no file under an entry point is unlisted (`SFC-FILE-008`, `SFC-FILE-009`).
- A `mystery` package defines exactly one definition of kind `mystery`, and a `campaign` package exactly one of kind `campaign_sequence`.

---

## 3. Identifiers and references

**Decided (OD-05):** stable, namespaced authored identifiers. Collision-safe persisted identities for generated entities. Identifiers do not depend on display names, file paths or presentation assets.

### 3.1 Authored identifier grammar (proposed)

```text
id         = namespace ":" local
namespace  = label *( "." label )
label      = lc-alnum *( [ "-" ] lc-alnum )          ; e.g. stadensfall, acme-studio
local      = segment *( "/" segment )
segment    = lc-alnum *( [ "-" ] lc-alnum )
lc-alnum   = %x61-7A / %x30-39                        ; a-z 0-9 only
```

- **ASCII lowercase only.** Uppercase is rejected, never folded. Swedish letters are transliterated (`å` `ä` → `a`, `ö` → `o`) because an identifier is not a display name. Comparison is ordinal.
- **Separators.** `:` once, between namespace and local part. `.` between namespace labels. `/` between local segments (optional grouping with no meaning to the engine). `-` inside labels and segments (no leading, trailing or doubled hyphen). No `_`, no whitespace, no other punctuation.
- **Length** (provisional): whole identifier at most 128 characters, each label and segment at most 48.
- **Namespace** is the **content authority** (who owns the identifier space), not the package. An entity can move from a mystery package to a town extension without changing its ID. A package manifest does not restrict namespaces at this stage (third-party content is future scope, CF §13.3). Package IDs use the same grammar, by convention `<namespace>:pkg/<name>`.
- **Entity kind is not part of the string.** The kind is bound by the defining document (section 3.5). Authors may group by convention (`stadensfall:person/...`) but the engine never parses the local part.
- **Reserved namespaces.** `stadensfall` and `stadensfall.*` (official content), `engine`, `core`, `system`, `gen` (generated identities, section 3.4) and `test` / `test.*` (fixtures only). The validator profile `Release` rejects `test`, `engine`, `core`, `system` and `gen`. Only official packages may use `stadensfall`. Until package signing or an equivalent exists (OD-29 provides no tamper protection) this is a convention enforced by the release profile, not a security boundary. Violation is `SFC-REF-005`.
- **Uniqueness.** An identifier names exactly one definition in a resolved content set, across all kinds. Reuse for a different entity is `SFC-REF-004` (R10.5), reported once where the identifier is defined; every reference to the reused identifier is `SFC-REF-003` (section 3.2). This is stricter than "unique per kind" in the design sketch and implies it.
- **Stability.** An identifier never changes when a name, address, role, file or package changes. Changing an identifier creates a new entity. A retired identifier is never reused. At release validation, an identifier that exists in the previous published revision of the same package must keep its kind (`SFC-REF-008`).

### 3.2 References in JSON (proposed)

- A reference to an entity is a **plain string** holding an identifier when the schema field names its allowed kind(s) (`"x-sf-ref": ["person"]`). The validator checks that the target exists and has an allowed kind (R18.1, R18.2).
- A field that may point to several kinds uses a **typed reference object** `{ "kind": "person", "id": "stadensfall:..." }`. The object's `kind` must equal the target's defining kind.
- **Required versus optional (R18.3).** A required reference that is missing in the data or does not resolve (`SFC-REF-001`), resolves to several definitions (`SFC-REF-003`) or has the wrong kind (`SFC-REF-002`) is an error. An optional reference that is simply omitted is information only (`SFC-REF-007`). An optional reference that is present must still resolve.
- **Ambiguous reference (`SFC-REF-003`, Owner decision, 2026-12-28).** An identifier that is defined more than once without a merge that resolves it (`SFC-REF-004`, section 3.1), in one package or across packages of the resolved content set, matches more than one definition. A reference to it is `SFC-REF-003`, **once per reference**, reported at the reference, never as `SFC-REF-001` (the identifier is not missing). The diagnostic names the identifier and relates every conflicting definition (role `conflicting_definition`). The duplicate definitions themselves stay `SFC-REF-004`, reported once where they are defined. The validator keeps a contested identifier (`ResolvedContentSet.Contested`) although it has no authoritative definition, so a rule that needs the target (kind, body) is skipped for an ambiguous reference and causes no secondary `SFC-SCEN` finding. A reference is ambiguous when at least one of the conflicting definitions is in its dependency closure (section 3.3); when none is, it is `SFC-REF-001` as for any target outside the closure. A duplicate inside one package is `SFC-REF-004` and keeps that package from loading (section 6, **Owner decision, 2026-12-28, task 2.10, option (a)**): such a package stays invalid, is not loaded and does not take part in normal reference resolution. Nothing in it is reference-checked, and no `SFC-REF-003` is reported for a reference into it. **An ambiguous reference (`SFC-REF-003`) exists only across successfully loaded packages in the closure of the referencing package.** A reference that does not resolve because a dependency was rejected (it failed to load, or it is not installed: `SFC-DEP-001`) may be the reason, though the validator cannot prove it. It stays `SFC-REF-001` (no new code), and where the validator can attribute it, the diagnostic says so: when the referencing package requires (directly or through resolved packages) a dependency that is not part of the resolution, the message ends with "Dependency '<package>' was rejected (see SFC-DEP-001 and the load errors of that package), which may be why the reference cannot be resolved. Fix the dependency and run validation again." ("Dependency '<package>' is not installed (see SFC-DEP-001), which may be why … Install or fix the dependency and run validation again." for a package that is not installed, "Dependencies 'a', 'b' were rejected …" for several), and each such dependency is a related location, role `rejected_dependency` (`missing_dependency` when not installed), at the dependency entry of the referencing package's manifest (the subject of the `SFC-DEP-001` finding). Attribution is by package, because the definitions of a package that did not load are not available: a reference that is unresolved in a package with a rejected dependency is reported this way even if it would be unresolved anyway, so the relation is a possible cause, not a proven one. The Owner accepted this limitation (2026-12-28, task 2.10). Without a rejected dependency the ordinary wording and no related location are kept. A reference whose target is defined in the installed set but outside the closure keeps its own wording (section 3.3). A published dependent that a newer compatible revision makes ambiguous is `SFC-DEP-009` (section 4.3), like a reference that stops resolving.
- **`null` is never a value in content.** Missing, explicit absence, unknown and "may generate" are four distinct meanings (R23.2). They are expressed by an omitted member, and by the explicit tagged forms that task 2.3 (`Known<T>`) and task 2.9 (generation controls) define. A JSON `null` anywhere is rejected (`SFC-SCHEMA-003`).
- References never use names, addresses, array positions, node paths, file paths or asset names (section 3.6).
- Resolution takes a `ContentLock` or a resolved content set, never global state (design section 1).

### 3.3 Reference resolution scope

References resolve against the **resolved content set**: the package itself plus its dependency closure at the exact revisions chosen by section 4.3. A reference into a package that is not in the closure is `SFC-REF-001` even if that package is installed (so resolution never depends on installation order). The closure follows applied dependencies only (section 4.3): an unavailable optional dependency adds nothing to it. A reference to an identifier that stays contested because its definitions could not be ordered by applied dependencies is `SFC-REF-003`.

### 3.4 Generated identities (decided [Q4], Owner 2026-12-22)

Career-specific instances (generated people, households, garments, vehicles, records, visitors) get a separate scheme:

```text
generated-id = "gen:" career-id ":" counter
career-id    = 32 lowercase hexadecimal digits   ; a random UUID (version 4) created once when the career is created
counter      = decimal integer 1 to 9223372036854775807, no leading zeros
```

- The `career-id` makes identities globally unique across careers, logs and bug reports. The `counter` comes from one allocator that is part of the career state, monotonic within a save branch, **never reused within a branch** (a departed or deleted entity keeps its number retired) and **persisted and restored with the career state**: it is stored in every save and in the Case_Start_Backup, and a restore returns the allocator to the value stored in the restored state.
- **Deterministic allocation order.** The generator allocates in a deterministic order. Reproducibility applies to **equivalent generation sequences**: restoring a state and replaying the same generation inputs in the same order reproduces the same identity strings. This is why a time-ordered random scheme (UUID v7, ULID) is not used: it embeds wall-clock time and entropy, which makes replay, tests and the case-start retry non-reproducible.
- The kind is stored on the persisted entity, not in the string. A generated identity is never derived from a display name, path or asset identifier, and never reassigned to an authored character to satisfy a reservation (CF §5.1).
- `gen:` identifiers are **never valid in authored content** (`SFC-REF-006`). When an author approves generated material it is stored as authored content with a new authored identifier and optional provenance (R23.4).

#### 3.4.1 Branch rule (decided in principle, details provisional until M03-W01)

**Rule (decided):** a generated identity is valid only within the save branch (career timeline) that allocated it. Loading or merging state from another branch whose counter ranges conflict with the current branch is **detected and rejected**. It is never silently merged, and a reference from a discarded or divergent branch is never matched to an entity of the current branch by its string.

Why a rule is needed: restoring an earlier save or the Case_Start_Backup and playing on reuses the counter values that the discarded branch had used (this is what makes equivalent generation sequences reproducible). Two entities in two divergent branches can therefore have the same `gen:` string. The string alone is unique only inside one branch.

**Concrete proposal (provisional, confirmed at M03-W01 with the save schema, OD-23):**

- **Branch identity.** A branch is identified by `(career_id, branch_id)`. `branch_id` is a random UUID (version 4, 32 lowercase hexadecimal digits). The identity string is unchanged. The branch is carried next to it.
- **Allocator state recorded in every save and backup:**

```json
"id_allocator": {
  "branch_id": "<32 hex>",
  "next_counter": 1043,
  "lineage": [
    { "branch_id": "<32 hex>", "parent_branch_id": null,        "fork_counter": 0 },
    { "branch_id": "<32 hex>", "parent_branch_id": "<32 hex>",  "fork_counter": 812 }
  ]
}
```

  `lineage` lists the current branch and all its ancestors. `fork_counter` is the highest counter that the parent branch had allocated at the fork point (0 for the root).
- **Creating a career:** a fresh `branch_id`, lineage of one entry with `fork_counter` 0, `next_counter` 1.
- **Allocating:** the entity receives `counter = next_counter`, then `next_counter` increases by one. The entity stores its `branch_id` (the allocating branch) next to its `gen:` identity. The persisted unique key is `(career_id, branch_id, counter)`.
- **Restoring** a manual save, a Case_Start_Backup or any rewind **starts a new branch**: a fresh `branch_id`, and a new lineage entry whose parent is the restored state's branch and whose `fork_counter` is `restored.next_counter − 1`. `next_counter` continues from the restored value. The restored state's own entities keep their allocating branch ids and remain valid.
- **Validity of an identity in a state S.** An entity allocated in branch `b` with counter `n` is valid in S if and only if `b` is in `S.lineage` and either `b` is `S.branch_id`, or `n ≤ fork_counter` of the lineage entry that is the child of `b` on the path to S.
- **Load, merge or import** of any material (a save, a save fragment, an exported note, a log referencing identities, a test fixture) into a state S from a source X:
  1. A different `career_id` is rejected.
  2. If every identity of X is valid in S by the rule above (X's lineage is a prefix of S's lineage up to the fork counters, or X is S), the operation is allowed. Restoring an older state of the same branch is a restore, not a merge, and creates the new branch above.
  3. Otherwise some counter `n` is claimed in X by a branch that is not valid in S, and S also holds counter `n` from another branch (conflicting ranges): the whole operation is rejected with `SFC-SAVE-001`, naming both branch ids and the conflicting counter range. Nothing is partly applied.
  4. A reference to an identity that is not valid in S is reported as unresolved (`SFC-SAVE-001`). It is never resolved by comparing strings.
- **Retention.** A lineage entry may be dropped only when no supported save, backup or retained record still carries entities allocated by that branch (retention policy: OD-19, OD-23). Until then lineage only grows. Its size is small (two UUIDs and a counter per fork).
- **Not part of this rule:** authored identities (section 3.1) are global and never branch-dependent.

**Alternative considered:** UUID v7 per entity. Rejected for the reproducibility reason above. It would remove the need for the branch rule, at the cost of non-reproducible identities.

### 3.5 Entity kind binding

The defining document binds the kind: `{ "kind": "person", "id": "..." }`. The kinds at M01 follow the design sketch (`person`, `location`, `building`, `premises`, `object`, `vehicle`, `garment`, `record`, `household`, `business`, `mystery`, `package`, `asset`) and are extended by later schema tasks (for example events, propositions, evidence sources, archive files). Two non-entity definition kinds exist at M01: `campaign_sequence` (section 8) and generation controls (task 2.9). A kind is a closed enumeration in the schema. An unknown kind is `SFC-SCHEMA-001`. The exact C# names (for example `Premise` versus `premises`) are decided at task 2.2.

**C# names (decided at task 2.2).** `EntityKind` members are `Person`, `Location`, `Building`, `Premises`, `Object`, `Vehicle`, `Garment`, `Record`, `Household`, `Business`, `Mystery`, `Package`, `Asset`, mapped to the snake_case content names above by one explicit table in `EntityKindNames` (no reflection). `Premises` replaces the design sketch's `Premise` so that it cannot be confused with a logical premise or proposition.

### 3.6 Forbidden keys

A display name, street address, file path, resource path, asset or model name, scene or node path, array index or alphabetical position is **never** a domain key or a reference. File paths may appear only where the schema explicitly types a field as a package resource (section 1, rule 7) or as an asset binding target. The validator tests this by renaming files and reordering definitions: the resolved content must not change (R17.7, Property 5).

### 3.7 Identity versus provenance (Owner decision, 2026-12-22)

Identity says which entity something is. Provenance says how something came to exist. The two are recorded separately and never inferred from each other. Four categories are distinguished:

| # | Category | Identity | Rule |
|---|---|---|---|
| 1 | Fixed authored entity | Authored identifier (section 3.1) | Entity provenance `Authored`. |
| 2 | Reviewed and fixed generated content (authoring-time generation, reviewed by the creator, then fixed as authored content) | A **new** authored identifier assigned when fixed (section 3.4, R23.4) | Entity provenance `ReviewedGenerated`. It is authored content from then on. |
| 3 | Authored template | Authored `TemplateId` | A template is not an entity and is never used where an `EntityId` is required. An instance created from a template has its **own** identity (R10.2) and records the template as `EntityInstance.Template`. |
| 4 | Career-specific generated instance (runtime generation) | `gen:` identity (section 3.4) | Entity provenance `RuntimeGenerated`. Valid only within its save branch (3.4.1). |

**Entity-level versus attribute-level provenance.** `PersonProvenance` on `PersonProfile` describes how the entity itself came to exist. A fixed authored character must have a stable authored identity, but may have procedurally generated attributes, possessions or residence. Such provenance is recorded per attribute or relationship and never changes or implies the entity's identity category. `ValueSource` on `Dated<T>` (Owner-approved provisional provenance of dated values, 2026-12-22) is attribute-level provenance and stays separate from entity-level `PersonProvenance`: neither is derived from the other. The generator tasks (4.9) replace or extend it with the full generation provenance (R22.1, R54.8).

**Attribute vocabularies are content, not engine code.** `SemanticAttributes` stores colours and hairstyle as `Known<string>` and sizes as `Known<int>` or `Known<decimal>`, with no enumeration or range in Core. The allowed values of colours and sizes, and the attachment of the attributes to person profiles, are scheduled at tasks 2.9 (validation against content-defined vocabularies) and 4.9 (vocabularies in the appearance catalogue, attributes on every generated person).

**Consistency rules checked at task 2.9** (semantic validation; task 2.2 only provides the types):

| Rule | Diagnostic |
|---|---|
| A `gen:` identity is valid only for runtime-generated instances and never appears in authored content. | `SFC-REF-006` |
| An entity with an authored identity has entity provenance `Authored` or `ReviewedGenerated`, never `RuntimeGenerated`. | `SFC-REF-009` (assigned at 2.9) |
| An entity with a `gen:` identity has entity provenance `RuntimeGenerated`. **Confirmed (Owner decision, 2026-12-22).** | `SFC-REF-010` (assigned at 2.9) |
| A template identifier is never used where an entity identifier is required. | `SFC-REF-011` (assigned at 2.9) |
| Generated attributes, possessions or residence on an authored entity are allowed and do not change its identity or provenance. | none (must not be reported) |
| A generated instance never takes over an authored identity (CF §5.1). | to be assigned at 2.9 |

**Physical attributes and unknown values (Owner clarification, 2026-12-22).** Requiring a person to carry physical attributes (tasks 2.9 and 4.9) does not require every attribute to have a known value. `Known.Unknown` remains valid wherever content contracts permit it. The validator checks that the attribute set and its slots are present and that **known** values conform to the content vocabulary. It does not report an `Unknown` value as missing or out of vocabulary.

Diagnostic codes were assigned at task 2.9 (table in section 9.2). `SFC-REF-006` is reused where it fits. **Status at task 2.9 (updated 2026-12-28):** the rules are pure functions over the domain types (`StadensFall.Content.Validation.Semantics`: `IdentityProvenanceRules`, `PersonAttributeRules`) and are wired to JSON definitions by the scenario layer (`ScenarioChecker`) through the content forms of section 3.10: the `person` kind (identity, entity provenance, `SemanticAttributes`, explicit unknown, attribute-level provenance) and the `attribute_vocabulary` kind (the content-defined vocabulary). A `gen:` identity never loads (it is `SFC-REF-006` at the loader), so `SFC-REF-010` is reachable only through the pure rule. The fixtures under `tests/fixtures/content/scenario-valid` exercise every rule through `ContentValidator`.

### 3.8 Permitted narrative information: lies, cover stories and withholding (Owner decision, 2026-12-22)

Applies to `PniEntry` (task 2.3, commit e9ecfd4). The Owner approved these semantics. Validation is task 2.9, dialogue use is task 3.6, and the player-projection test is task 2.20.

- **`ContraryTo`** expresses an explicitly authored contradiction of the character's established knowledge or belief. A mistaken belief is never automatically a lie. A mistaken belief is a `BeliefState` entry that contradicts objective truth, asserted in mode `Belief`. Only an entry authored in mode `IntentionallyContraryToBelief` with `ContraryTo` is a lie.
- **`KnowledgeExemption`** is scoped to the particular permitted assertion or authored cover story: the specific entry and the propositions it lists in `Asserts`. It never adds to `KnowledgeState` or `BeliefState`, never bypasses protected-information rules, and never allows unrestricted AI invention. Dialogue may assert only what the entry lists.
- **Withholding is not lying.** An entry with mode `Omission` and permission `Withhold` is not a lie and needs no `ContraryTo`.
- **Both fields are internal validation metadata.** They must not expose deception or hidden facts through any player-facing projection. `PniEntry` carries `NotForPlayerProjection`. The projection test lands at task 2.20.
- **PNI and acquisition (Owner clarification, 2026-12-22, Property 2).** A `PniEntry` never grants knowledge. Characters acquire new knowledge during play only through authorised mechanisms (defined transfer events, recorded observations, permitted conversations; tasks 3.6, 6.4, 15.6). Learning that another person made a statement yields at most knowledge or belief that the statement was made, per the character's own belief rules, and never establishes its meaning as an objective fact.

**Check against the code (task 2.3), discrepancies recorded, no code changed:**

| Statement | Code | Fixed by |
|---|---|---|
| Only a lie is classified as a lie | Conforms: `IsLie` is true only for mode `IntentionallyContraryToBelief`. A `Belief` entry contradicting `WorldFacts` is never a lie, and `PniConsistency` does not read `WorldFacts`. | none |
| `ContraryTo` belongs only to a lie | **Discrepancy.** The constructor accepts `ContraryTo` on any mode, and `Check` ignores it outside a lie, so a non-lie entry with `ContraryTo` raises no finding. | 2.9 (new finding) |
| Withholding needs no `ContraryTo`, and is not a lie | Partly. `Omission` with `Withhold` is not a lie and `Check` does not require `ContraryTo`. A `ContraryTo` on an `Omission` is not reported. | 2.9 |
| `KnowledgeExemption` scoped to the listed assertions of one entry | **Discrepancy.** It is one `AuthoredId?` per entry and `Check` treats it as entry-wide: it waives could-not-know for every assertion of the entry. It cannot be limited to a subset of the propositions, and its target is not resolved or validated as an authored cover story. | 2.9 (resolve the id, require it to cover the entry's assertions); 3.6 (dialogue asserts only `Asserts`) |
| `KnowledgeExemption` never grants knowledge | Conforms: `Check` is pure and writes neither `KnowledgeState` nor `BeliefState`. `Permits` limits a statement to listed assertions. The exemption also waives could-not-know for mode `Observation`, which the validator must restrict. | 2.9 |
| `KnowledgeExemption` never bypasses protected information | **Not covered.** `PniConsistency` has no notion of protected information, so an exempt assertion is not checked against protected-information rules. | 2.9 (validation), 3.6 (dialogue) |
| Fields do not reach player projections | `PniEntry` is marked `NotForPlayerProjection`, so `ContraryTo` and `KnowledgeExemption` inherit the marker. No projection exists yet, so nothing is tested. | 2.20 |

**Resolution at task 2.9 (Owner decision, 2026-12-28).** The three discrepancies above are closed at the content level by the forms of section 3.10 and the rules `NarrativeRules.Check` and `NarrativeRules.CheckExemption` (run by `ScenarioChecker`):

| Rule | Diagnostic |
|---|---|
| `ContraryTo` on an entry that is not an authored lie | `SFC-SCEN-001` |
| `KnowledgeExemption` on an entry of mode Observation | `SFC-SCEN-002` |
| The exemption resolves to an authored `cover_story` (unresolved: `SFC-REF-001`, wrong kind: `SFC-REF-002`, reported once by the reference layer) | REF layer |
| The cover story belongs to the one entry that uses it, and covers nothing that the entry does not list | `SFC-SCEN-007` |
| The cover story covers every listed assertion of the entry (assertion = proposition and polarity) | `SFC-SCEN-004` |
| An entry with an exemption does not assert a protected proposition | `SFC-SCEN-005` |
| A protected proposition lives under a protected entry point of a mystery package, a public one does not (design D14). Since task 2.16 the holding of a protected proposition (`information_entry`) lives there too, with no symmetric rule for a public one (section 3.11) | `SFC-SCEN-006` |

An exemption never grants knowledge and never changes an objective fact because the `narrative_entry` and `cover_story` schemas are closed and have no member that could: there is no knowledge-grant, belief or world-fact member, and the validator reads only the listed assertions. `PniConsistency` (`SFC-SCEN-003`) needs the knowledge and belief states of the character. They have the content form `information_entry` since task 2.16 (section 3.11, Owner-approved), and the check runs on content. Prior statements and the authorised change event still have no content form.

**Why an exemption on an observation is an error (Owner decision, 2026-12-28).** An observation asserts what the character perceived. A lie about an observation is a different thing: an authored statement (mode `IntentionallyContraryToBelief`) that belongs to the statement and narrative layer, not to the observation. If an exemption could waive the could-not-know rule for an observation, "the character claims to have seen X" would become a way to give the character an observation it never made (R9.10). `SFC-SCEN-002` stays an error.

### 3.9 Generation controls (R23, Property 3; Owner decision, 2026-12-28)

Syntax (schema `defs`, `generation_control` and `generation_constraint`). A control is an object with `mode` and, only for `constrained`, a `constraint`. There are six distinct meanings (R23.1):

| `mode` | Meaning (Owner) | Content-level validation (diagnostic) |
|---|---|---|
| `fixed` | An explicitly defined value that must be preserved. | The property needs a value: exact, approximate, or the explicit absence `{"absent": true}`. `Known.Unknown` is not a value (`SFC-SCEN-020`). |
| `constrained` | Generation is permitted within the declared constraint. | The constraint has the shape of the property and lies inside the vocabulary (`SFC-SCEN-021`): text property `allowed` (non-empty, every word in the vocabulary), numeric property `min` and/or `max` (`min` not above `max`, inside the vocabulary range), date property `from` and/or `to` (ordered). An authored value outside the constraint is a conflict (`SFC-SCEN-024`). |
| `generated` | Generation is permitted under the applicable generator and catalogue rules. | The value should be unknown. A known value or an explicit absence together with this permission is a conflict between a fixed fact and a permission (`SFC-SCEN-024`, R23.5). |
| `excluded` | Generation is prohibited for the property. It does not by itself establish a known absence or unknown information. | The property carries no generated value: it is not listed in `generated_attributes` (`SFC-SCEN-022`). An authored value, an explicit absence and an unknown value are all allowed: authored content is not generation, and `excluded` says nothing about which of them the property holds. |
| `intentionally_absent` | The property is known to be absent. The absence is preserved and generation must not fill the value. | The value is the explicit absence `{"absent": true}` (`SFC-SCEN-027`), also not unknown and not a value, and the property is not listed in `generated_attributes` (`SFC-SCEN-022`). |
| `intentionally_unknown` | The value must remain unknown and is neither generated nor inferred. Uncertainty is preserved and no value may be invented. | The value is `Known.Unknown` (`SFC-SCEN-023`), also not an explicit absence, and is not listed in `generated_attributes` (`SFC-SCEN-022`). |

The three prohibitions differ in what they establish: `excluded` only prohibits generation, `intentionally_absent` additionally states that the thing is known not to exist (a person without a hairstyle, a person without a vehicle), and `intentionally_unknown` additionally states that nobody knows (so no value may be invented or inferred). `fixed` with an explicit absence also preserves a known absence, but unlike `intentionally_absent` it does not state the intent that the absence must stay that way when other rules or a later revision would generate.

The four cases of R23.2 stay distinct in the form: a **missing** property is a missing member (the attribute set must still name every slot, so a missing slot is `SFC-SCHEMA-001`); an **explicit absence** is `{"absent": true}` (`Known.Absent`); an **unknown** value is `{"unknown": true}` (`Known.Unknown`); a **permission to generate** is a generation control. A missing property or a missing control is never a permission: where the **effective relevance** of a property (section 3.9a) is `case_relevant` or `protected`, the property needs an explicit control (`SFC-SCEN-025`, R23.3). `attributes_unknown: true` is the statement that the whole attribute set is intentionally unknown. It excludes both an attribute set (`SFC-SCEN-012`) and controls (`SFC-SCEN-024`).

**Absence of a control, and inheritance of a permission (Owner decision, 2026-12-28).** The absence of an explicit generation control never grants unrestricted generation permission. At content level (this task) an uncontrolled slot, including the slot of a `background` person, carries **no permission**: the validator reports no error for it, and the generator must not read the absence as permission to generate. The detailed generation policy is task 4.9. Its one fixed rule: a permission to generate may be **inherited** only from an explicitly authorised source (an authored template, a catalogue, or a category rule, each of which declares the permission as content), and an inherited permission never overrides a `fixed`, `intentionally_absent`, `intentionally_unknown` or `excluded` control, a protected property, or any other restricted value. No inheritance hook exists in the content forms of task 2.9, because no consistency problem needs one: every slot of a person is either controlled explicitly or carries no permission. Task 4.9 defines the inheritance sources, their syntax and the validation that an inherited permission never reaches a restricted slot.

Attribute-level provenance (contracts 3.7). `generated_attributes` lists the attributes of a person whose values were generated and then reviewed. It never changes the identity or the entity provenance of the person. A reviewed generated value is kept as authored content (R23.4) and normally carries a `fixed` control.

Scope. Controls exist now for the attributes of a person (`SemanticAttributes`). They apply to an entity, attribute, location, interval, event or set of relationships in the design (R23, PG 3.1). The further targets are added by the content tasks that define those kinds, using the same `generation_control` form and `GenerationControlRules`, with their own fixtures (see the task list: validation of generation controls for entities, events and categories is scheduled with the tasks that introduce those kinds, and retested under Property 3 at tasks 2.10 and 4.14). Runtime generation is M03 (task 4.9).

**Resolved and remaining conflicts with the other documents.** (1) R23.1 and PG 3.1 named one control "intentionally absent or unknown". **Resolved (Owner decision, 2026-12-28):** `intentionally_absent` and `intentionally_unknown` are two distinct controls (table above), R23.1 is amended in place and design section 13, PG 3.1 and CF 9.2 follow it. (2) PG 3.1 lets a control apply to entities, events and categories, the form covers person attributes only until those kinds exist. This is scheduled, not open: see the scope paragraph. (3) R23.3 says "case-relevant or protected": relevance is declared in the content, as a default of the person that a case-scoped overlay and a per-attribute override refine (section 3.9a). (4) PG 3.1 says that a partially authored person is not an unrestricted generated person. **Resolved:** an uncontrolled slot carries no permission (above).

### 3.9a Generation relevance (Owner decision, 2026-12-28)

The `relevance` member of a person (`case_relevant`, `protected`, `background`) is a **default** only. It never classifies a person across the whole campaign: a background person in one case may be relevant in a later one, and individual properties of the same person may differ in relevance and protection. This is **generation relevance**. It decides where R23.3 requires an explicit control. It is not a disclosure permission (below).

| Level (`RelevanceLevel`) | Where it is declared | Scope |
|---|---|---|
| `PersonDefault` | `relevance` of the `person` definition | The person, in every case |
| `CaseDefault` | `relevance` of a `case_relevance` definition | The person, in one mystery |
| `Property` | `attribute_relevance` of the `person` definition (keys are the attribute slots) | One attribute, in every case |
| `CaseProperty` | `attribute_relevance` of a `case_relevance` definition | One attribute, in one mystery |

A `case_relevance` definition (schema `kind-case_relevance`, not an entity) names the `person` and the `mystery` it is scoped to and lives in the package of that mystery (`SFC-SCEN-028` otherwise). It is an overlay: the person definition is not changed.

**Effective relevance** of a property is the **most restrictive** of every declaration that applies: `protected` over `case_relevant` over `background`; no declaration means `background`. Where the effective relevance is `case_relevant` or `protected`, the property needs an explicit generation control (`SFC-SCEN-025`). For a person, the validator evaluates the person-level declarations at the person and, for each `case_relevance` overlay, the combined declarations at the overlay, so that a requirement that only a mystery creates is reported at the overlay and names the person.

**No downgrade, an explicit rule of scope (Owner decision, 2026-12-28, task 2.10).** A `protected` classification never loses protection through a `background` one. A downgrade exists only when a declaration attempts to lower a `protected` classification that applies within the **same or a more general scope**. It is `SFC-SCEN-026`, reported at the background declaration with the protected one as related location (one finding per background declaration; a finding between two default-level declarations does not depend on the attribute and is reported once). The rule is `RelevanceRules.IsDowngrade` and does not follow from the order of the levels:

| Background declaration | Is a downgrade when it meets a `protected` declaration at |
|---|---|
| `PersonDefault` | never (nothing is more general) |
| `Property` | `PersonDefault` |
| `CaseDefault` | `PersonDefault` (a default never lowers a more specific protected attribute declaration, so a `background` case default beside a `protected` person attribute is valid, Owner decision 2026-12-28, task 2.10 (b); the overlay has to state a default, and the protected attribute keeps its protection) |
| `CaseProperty` | `PersonDefault`, `Property` (the same attribute) and `CaseDefault` |

A person-scope background (the person default or a person attribute override) **together with a `protected` (or `case_relevant`) case-scope declaration is valid**: case scope raises protection within that case, it is not a downgrade. A more specific `protected` declaration on a `background` default is the intended pattern as well. **Owner decision, 2026-12-28 (task 2.10, B): a `background` case default alongside a `protected` person attribute is valid, and the protected attribute retains its protection** (effective relevance is `protected` for that attribute in the case, so it needs its control, `SFC-SCEN-025`); only a case default under a protected person default, or a case attribute under a protected declaration, is a downgrade. The effective relevance is the most restrictive of every declaration in all cases, so such a property needs its explicit control in the case of the overlay (`SFC-SCEN-025`, reported at the overlay and naming the person), and in no other case. The person's own declarations are checked at the person, the overlay's declarations at the overlay against both its own and the person's.

**Relevance is not disclosure.** Generation relevance and information-disclosure permissions are separate concepts. Relevance never grants or withholds disclosure, and the disclosure permission of a narrative entry (`DisclosurePermission`) never changes generation relevance. The code has no link between them: `RelevanceRules` takes neither a narrative entry nor a disclosure type, and `PniEntry` has no relevance member. Tests check both directions.

**Not exposed to the player.** `GenerationRelevance`, `RelevanceLevel` and `RelevanceDeclaration` are marked `NotForPlayerProjection`, like `PniEntry`. The relevance members of content are internal authoring and generation metadata. The player-projection test of task 2.20 covers them.

**Scope of M01.** The content contract, the schema members, the validation of effective relevance for the control requirement and the no-downgrade rule exist now. The runtime evaluation of case-scoped relevance across the campaign (which overlay applies to which case, how earlier cases' relevance affects later generation and expansion) is scheduled at task 4.9 (the generator evaluates effective relevance for the case it generates for), tasks 4.16 and 4.17 (two-case fixtures with an overlay, and evaluation at the Transition_Service: an earlier case's classification is never carried over as a permanent one) and task 14.3 (town enrichment installed between investigations), see the task list.
### 3.10 Content forms added at task 2.9 (Owner decision, 2026-12-28)

All kinds are closed schemas in `schemas/content/v1/` (`kind-<kind>.schema.json`). `x-sf-ref` marks references. A missing required reference is `SFC-REF-001` (once, with no schema violation for the same member, contracts 3.2). Every other schema violation keeps `SFC-SCHEMA-001`.

| Kind | Entity? | Purpose and members |
|---|---|---|
| `person` | yes | Minimal authored person: `provenance` (`authored`, `reviewed_generated`, `runtime_generated`), `presence`, `recurrence` (the `PersonProfile` dimensions), `relevance` (`case_relevant`, `protected`, `background`: the DEFAULT generation relevance, section 3.9a), optional `attribute_relevance` (per-attribute override), optional `display_name` and `template`, optional `initial_state` (the starting mood, trust and cooperation, section 3.13), `vocabulary` (reference, required when `attributes` is present: `SFC-REF-001`), `attributes` (every slot of `SemanticAttributes`: birth, height_cm, weight_kg, eye_colour, hair_colour, hairstyle, shoe_size, each a tagged `Known<T>`), `attributes_unknown: true`, `generated_attributes`, `generation`. `runtime_generated` in authored content is `SFC-REF-009`. |
| `attribute_vocabulary` | no | Content-defined vocabulary: `eye_colours`, `hair_colours`, `hairstyles` (sets of words), `height_cm`, `weight_kg` (`min`, `max`), `shoe_size` (`min`, `max`, `step`). `SFC-SCEN-013` when a range is reversed or the step is not positive. No value is code (a test scans production code for it). |
| `case_relevance` | no | Case-scoped generation relevance overlay (section 3.9a): `person`, `mystery` (references), `relevance` (the person default within that mystery), optional `attribute_relevance`. Lives in the package of its mystery (`SFC-SCEN-028`). Internal, `NotForPlayerProjection`. |
| `template` | no | Authored template, `applies_to` an entity kind. Never an entity: where an entity is required it is `SFC-REF-011`. |
| `proposition` | no | `visibility` (`public`, `protected`), optional `note` (`text_ref`). The propositional content is defined by the scenario tasks. Optional `terms` and `referents` make it a reusable topic (section 3.13, task 3.6). |
| `evidence_item`, `origin_dependency`, `case_evaluation` | no | The minimal protected scenario-rule model of the Case_Evaluator (section 3.12, task 2.28): closed schemas `kind-evidence_item`, `kind-origin_dependency`, `kind-case_evaluation`, always under a protected entry point of a mystery package. Internal, `NotForPlayerProjection`. |
| `narrative_entry` | no | `PniEntry` of Core: `person`, `topic`, `mode`, `permission`, `authorship`, `asserts` and `contrary_to` (propositions), `knowledge_exemption` (a `cover_story`), `condition` (a typed condition `{type, parameters}`, parsed by the engine registry, capability checked: `SFC-DEP-010`). `PniEntry.AuthorisedChange` is not part of the minimal form. Optional `surface` (authored Player-safe Swedish fragments, section 3.13, task 3.6) and optional `stated_certainty` (the certainty that the speaker expresses, section 3.13, Owner 2027-01-01). |
| `cover_story` | no | `entry` (the one `narrative_entry` that uses it), `covers` (assertions), optional `note`. |

`Known<T>` in content: an object with exactly one member: `known`, `around`, `between` (two values, numbers and dates), `described` (text), `unknown: true` or `absent: true`. The shared forms `time_value`, `time_bound`, `interval` and `text_ref` of sections 1 and 7.4 are `$defs` of `defs`. `x-sf-type` `date`, `month`, `year` (`SFC-SCHEMA-005`, `SFC-SCHEMA-006`), `time_bound`, `time_between` and `interval` (`SFC-SCHEMA-009`) are checked by the reference layer, and `x-sf-behaviour` by the behaviour registry. `tests/StadensFall.Content.Tests/TimeFormTests.cs` covers them with a test-only kind.

**Engine version (Owner decision, 2026-12-28).** The provisional internal engine version 0.2.0 is `EngineProfile.DevelopmentVersion` in `StadensFall.Content.Loading`, the single authoritative place. The content tool takes it from there and the tests take it from there (a test fails if a second literal appears in `src` or `tools`). The game host takes it from the same place when it references the Content project. The profile registers no capability by default, so a package that requires one is rejected with `SFC-DEP-005`.

### 3.11 Information held by a person, and the Property 34 fault classes at M01 (task 2.16, Owner-approved 2026-12-30)

**Owner decision (2026-12-30): `information_entry` is approved, with these constraints.** (1) Knowledge or belief (`state`), `polarity`, `source` and provenance stay distinct, and nothing is inferred between them. (2) An information entry never grants a disclosure permission: it changes no `permission` of any `narrative_entry`, a withholding stays a withholding, and holding a proposition never makes a disclosure valid where the entry's own permission and mode forbid it. (3) An information entry never establishes an objective fact: the schema has no truth member, and the validator reads only the person, the proposition, the polarity, the state and the source. (4) Provenance is not a member of the form and is not `source`. `source` is how the person obtained the item (`InformationSourceKind`). Provenance in the sense of section 3.7 (authored, reviewed generated, runtime generated) describes how an entity came to exist, and `information_entry` is not an entity, so, like the other non-entity kinds of 3.10, it is authored content of the package that defines it. Reviewed generated content is fixed as authored content (R23.4), and a runtime-generated holding is runtime state and never content. (5) Where a protected proposition is held, the holding is stored under a protected entry point (below). Tests: `ScenarioSemanticsPropertyTests` (a metamorphic property over generated holdings, a theory over every source, state and polarity, and a theory over members that the closed schema must reject).

**The `information_entry` kind (schema `kind-information_entry`, not an entity).** One item of what a person holds, the minimal content form of `KnowledgeEntry` and `BeliefEntry` of Core (design section 2, R9.1, R9.7, R9.8): `person` (reference to a `person`), `proposition` (reference), `polarity` (`affirms`, `denies`), `state` (`knowledge` or `belief`) and `source` (`direct_observation`, `communication`, `public_report`, `record`, `inference`, `prior_experience`, `authored_assignment`; the `InformationSourceKind` of Core). The schema is closed. A `knowledge` item is an authored assignment: the definition is the assignment (`KnowledgeGrant.ByAuthoredAssignment`), so no fact grants knowledge by existing (R9.7). Not in the form, because the consistency check of R9.10 reads none of them: the time obtained, the certainty of a belief, the limitation text and a grant by a permitted event. Internal validation metadata, `NotForPlayerProjection` like `PniEntry` (the projection test is task 2.20).

**What a person holds, for the check.** For a `narrative_entry`, the scenario layer collects the `information_entry` definitions whose `person` is the entry's person and that are defined in the dependency closure of the package that defines the entry (an entry never sees a holding of a package it does not depend on), builds `KnowledgeState` and `BeliefState`, and runs `NarrativeRules.Check` (the structural rules of 3.8 and `PniConsistency`). A person with no `information_entry` holds nothing: every assertion that no cover story permits is `could not know`.

**`SFC-SCEN-003` (reused, meaning unchanged).** Each finding of `PniConsistency` is one diagnostic at the entry, and its message names the finding: `CouldNotKnow` (the character could not know or hold the asserted proposition in the claimed mode, and no `KnowledgeExemption` permits it; R9.10), `ContradictsHeldInformation` (a belief or report asserts the opposite of a held proposition), `LieHasNoContraryBasis`, `LieContraryToUnheldProposition`, `LieAssertsHeldInformation`, `LieUndeclaredContradiction`, and the structural `OmissionAssertsContent`, `WithholdMustBeOmission`, `DisclosureWithoutContent`. A lie that is consistent with what the person holds, and a cover story that permits invented details, are accepted. A mistaken belief is never a lie (3.8): a `belief` entry is only compared with what the person holds.

**Placement of a holding of protected information (Owner decision, 2026-12-30; design D14; `SFC-SCEN-006`).** An `information_entry` whose `proposition` resolves to a protected proposition must be defined under a protected entry point (`protected/`) of a mystery package. Anywhere else it is `SFC-SCEN-006`, reported at the entry with the pointer `/proposition`. The documented meaning of `SFC-SCEN-006` is extended from "protected proposition outside a protected entry point" to "protected information outside a protected entry point", because the invariant is the same one (design D14: protected mystery truth has its own access path) and the reported fault is the same (content stored on the wrong path). No new code is introduced. The rule concerns only where the holding is stored. It does not decide who may disclose what: the `narrative_entry` and interview path (`permission`, `mode`, exemption rules of 3.8) never reads the placement of a holding, so a narrative entry may still disclose a statement derived from a protected holding, with no new finding on the entry. There is **no symmetric rule** for holdings: the finding for a public proposition inside a protected entry point is stated in 3.8 and 3.10 for propositions only, so a holding of a public proposition is accepted under either path. A holding of a proposition that does not resolve is reported once by the reference layer (`SFC-REF-001`), and this rule is skipped.

**Not covered by this form (blocked, see the task 2.16 report in the milestone tracker).** `ContradictsPriorStatement` needs a content form for statements a person has made. The authorised change event (`PniEntry.AuthorisedChange`) needs an event content kind (task 6.4). Neither form is defined in an approved document, so neither is invented here. Until they exist the check runs with an empty statement log and no occurred event, which only means that these two rules cannot fire on content.

**Scope of the M01 verification (Owner decision, 2026-12-30).** Only the lie and narrative consistency class on content (R9.10) is verified at M01. The other classes below are **not verified**, and each is scheduled with its Property 34 retest in the task that introduces its content kind: unmodelled-boundary evidence (R35.3) and missing required evidence image or interior (R21.5) at 9.2; history contradiction (R19.5) and dated-value overwrite (R11.7, R19.5, D15) at 9.1 and, for persons and relationships, 9.3; later-Mystery solvability (R28.11, with OD-18 at 4.15) at 8.4; prior statements (the statement content form) at 7.2; the authorised change event, through the event kinds of 6.4, at 6.4; ordering and same-instant classes at 6.6. The traceability re-run map lists Property 34 at 2.16, 6.4, 6.6, 7.2, 8.4, 9.1, 9.2 and 9.3.

**The other Property 34 fault classes of M01 are blocked** because the content kinds they act on do not exist and are scheduled later: unmodelled-boundary evidence without an alternative channel (R35.3; needs evidence, location, building and interior kinds, tasks 7.x, 8.x and 9.1 to 9.2), history contradiction (R19.5; needs the dated kinds of 9.1 to 9.3, 14.12), dated-value overwrite (R11.7, R19.5; needs a dated kind and a definition lineage, 9.x), missing required evidence image or interior (R21.5; needs evidence and asset kinds, 7.x and the asset pipeline), later-Mystery solvability (R28.11; needs the required-information content of a mystery, the declared set of permitted earlier outcomes (open decision OD-18, due at M03-W04) and the guaranteed or alternative sources, tasks 4.16, 8.x and 13.x). No code was assigned to them.

### 3.12 Minimal protected scenario-rule content model for evidence sufficiency (task 2.27, OD-09, Owner-approved 2026-12-30)

**Decided (Owner, 2026-12-30; docs/decisions/OD-09-evidence-sufficiency.md, which holds the rationale).** For M01 a minimal protected scenario-rule model is sufficient for the synthetic cases (task 2.31). The correct suspect, the evidence mappings, the sufficient combinations and the counter-evidence rules are **scenario data, not engine logic**. The full protected-truth and Case 1 authoring model remains in M07. Everything below is internal validation and evaluation data, `NotForPlayerProjection` like `PniEntry` and `information_entry`. Schema member names and the C# types were fixed at task 2.28 (2026-12-30), and the **form below is the implemented one**: schemas `kind-evidence_item`, `kind-origin_dependency` and `kind-case_evaluation` (closed, with `$defs` `item_origin` and `local_id` in `defs`), the Core types of `StadensFall.Core.Evaluation` (`ScenarioRules`, `EvidenceItem`, `CaseEvaluator`, `SolutionStore`) and the reader `ScenarioRulesReader` of `StadensFall.Content.Validation`. Where the implementation chose a spelling that the approved text left open, it is marked "(task 2.28)" below, and each such choice preserves the approved meaning. The diagnostic codes `SFC-SCEN-030` to `SFC-SCEN-035` are **approved** (Owner, 2026-12-30; see "Validator checks" and section 9.2).

**Placement (design D14, `SFC-SCEN-006` family).** `evidence_item`, `origin_dependency` and `case_evaluation` are defined under a protected entry point (`protected/`) of a `mystery` package. Anywhere else is `SFC-SCEN-006` (task 2.28: as at 3.11, the documented meaning of `SFC-SCEN-006` is extended instead of adding a code, approved by the Owner 2026-12-30). A mystery has exactly one `case_evaluation`, in the package of that mystery (`SFC-SCEN-030`). The three kinds of one package belong together: the `evidence_item` and `origin_dependency` definitions of the package of a `case_evaluation` are its items and dependencies (task 2.28). All kinds are closed schemas (`additionalProperties: false`) with no numeric member: `weight`, `score`, `count`, `threshold`, `percentage` and `distance` are rejected as unknown members.

| Kind | Entity | Members |
| --- | --- | --- |
| `evidence_item` | no | `origin` (typed origin, below), optional `area` (the authored capture-area identifier of the source, an identifier that no reference resolves because capture areas have no content kind: task 2.28), optional `derived_from` (set of `evidence_item` references), `relations` (an ordered list, one to 32): `{ proposition (reference), polarity (supports, contradicts, qualifies), strength (indication, strong) }`. One item says what one piece of information establishes. It cannot both support and contradict the same proposition, and a polarity is stated once per proposition (`SFC-SCEN-031`). The optional per-relation `note` of the approved text is **not implemented** (task 2.28): nothing reads it, and a qualification is shown through an authored `feedback_notes` entry. |
| `origin_dependency` | no | `origin` (the dependent origin) and `depends_on` (the origin it repeats or summarises). Declares that information of `origin` is not independent of `depends_on` (for example an archive summary of an earlier interview). Acyclic. |
| `case_evaluation` | no | `mystery` (reference), `suspect` (reference to a `person`, the correct suspect, single perpetrator), `combinations` (sufficient combinations), `supplementation` (supplementation combinations), `counter_evidence` (rules), optional `feedback_notes`. |

**Typed origins (Owner decision 6).** An origin is `{ "source": <evidence source entity> }` or `{ "archive_entry": <archive entry> }` at M01 (exactly one member, schema `defs/item_origin`). `source` is a reference to a definition of kind `record`, `object`, `vehicle` or `garment` (task 2.28: the kinds an evidence source can have, a document or a physical item), and its entity kind is the kind of that definition. `archive_entry` is an identifier of the police archive entry (the authored historical file identity, `ArchiveEntryId.Authored`). No content kind exists for archive entries yet, so no reference resolves it (the archive content form is later). The set is closed and extensible: a later acquisition form adds its own typed origin in the task that implements it, preserving captured content and provenance: interview statements (`statement`, tasks 7.2 and 3.10) and examination or analysis results (`examination_result`, M06, tasks 6.20 and later). An origin kind that is not yet defined is rejected. A statement supports a proposition only through an evidence item authored for it (an assertion is not a support relation, and a lie never supports what it asserts unless authored).

**Containment (Owner decision 7).** A submitted `AcquiredRecord` contains an evidence item only if the item is part of what that acquisition captured, copied, received, observed or established: its origin equals the record's archive identity or original source, **and** the item's `area` is within the record's capture area (a partial capture contains only items of its area, an item without an `area` belongs to a whole-source capture). An `examination_result` item is contained only in a record that the examination produced. Securing a physical object contains none of its unproduced examination results. Containment depends only on the record snapshot and the locked content (never on a later revision, never on records outside the submission). One item contained in several submitted records is **one** item.

**Decided at task 2.28 (an ordinary technical decision within this contract): containment is derived, not stored.** `AcquiredRecord` is **not** extended with captured item identities. `ScenarioRules.Contains(record, item)` derives it from the immutable snapshot (the archive identity, else the original source, and the capture area of `RecordPayload`) and the rules built from the locked content. Reasons: a record stays a self-contained snapshot that carries no relevance or evaluation information (R7.1, R9.6) and has no knowledge of scenario rules, the acquisition code does not need the rules, and the derivation satisfies decision 7 for the two acquisition forms that exist (a partial photograph contains only the items of its area, a whole capture contains every item of its origin, an item without an area is contained only by a whole capture, and securing contains no item of a not yet defined examination origin). Where a later acquisition form needs more information than the snapshot holds (the examination that produced an `examination_result`, the statement of a `statement` origin), the task that introduces that origin adds the needed member to the record, as stated above.

**M01 restriction on timing (Owner decision 6, 2026-12-30).** An acquired record represents what was actually acquired at that particular time: a photograph of a telephone's message history never gains items from messages that were added later. Evaluation therefore depends on the immutable acquired content and its corresponding evidence-item membership, never on the current state of the source. An evidence item has no validity in time at M01, so one source whose content changes over time cannot be told apart by items. For M01 the **documented restriction** is that authors give content that changes over time **distinct sources or distinct capture areas** (for example one capture area per state of a message history, or one source per version of a document), so that an item belongs to exactly one captured state and a record's membership is never ambiguous. This restriction is acceptable and safe: with distinct areas or sources, containment is a pure function of the immutable snapshot (the test `A_partial_capture_never_gains_items_of_content_that_was_added_later` demonstrates it by evaluating a record of an earlier area after the later area exists). It is **not** the final design. The complete, version-aware solution (an item or capture that names the version of the source it was captured from, so that one source may change without ambiguity) is scheduled on the tasks that introduce mutable information sources and scheduled source changes (6.4, 6.20, 6.22 with the Property 10 re-run, and the Property 11 retest), and must be implemented before real scenarios rely on changing documents, message histories or similar sources. No new diagnostic code is introduced for the restriction. If a validator check is wanted, it needs a new code and is scheduled instead.

**Root origin and independence (Owner decisions 4 and 5 of OD-09, and Owner decision 3 of the follow-up of 2026-12-30).** Two items are independent only when their **underlying sources do not overlap**. A derived document, an archive summary or a copied statement never becomes independent corroboration merely because it has a different identifier. The root origins of an item are the **union** of (a) the end of the `origin_dependency` chain of the item's own origin (the origin itself when it declares none), and (b) the root origins of every item it is `derived_from`, each computed the same way. Both mechanisms are followed **transitively**, and they mix: a derived-from item whose own origin depends on another origin resolves through that chain too, and an item that has both a derivation and an own dependency chain has both. Reading the union, not only the derived-from roots, is the safe reading: overlap is detected through either path, so an item that summarises another item shares that item's root even when it comes from a different source. Two items corroborate each other only if their root sets are **disjoint** (an item is never independent of itself). Distinct items with one root origin each remain separate items and may each satisfy a requirement, but never corroborate each other. The rule is isolated in `ScenarioRules.RootOrigins` and `AreIndependent`, and is tested on chains that mix both mechanisms. This replaces the earlier reading in which a derived item had only the roots of its derived-from items. There is at most one `origin_dependency` per origin (`SFC-SCEN-031`), and both graphs are acyclic (`SFC-SCEN-032`).

**`case_evaluation` members.**

- `combinations`: each `{ id, requires }`. `requires` is a list of requirements `{ id, proposition, min_strength, independent_of (optional list of requirement ids of the same combination) }`. A requirement is satisfied by a contained, distinct item that `supports` the proposition at `>= min_strength` (order `indication` < `strong`, compared only by order, never summed or counted). A combination is sufficient when all its requirements are satisfied and an assignment of items exists that meets every `independent_of` constraint. There is no count, ratio or threshold member. The number of requirements of one combination is limited to **8** by a **technical input-size limit** (`ScenarioRules.MaxRequirementsPerCombination`, repeated as `maxItems` in the schema, with `independent_of` at one less, and kept equal by a test). It is not an evidence-sufficiency rule and carries no gameplay meaning (Owner decision 7, 2026-12-30): it only bounds the deterministic backtracking search over the requirements, whose worst case is the product of the candidate-item counts per requirement. 8 was chosen so that no meaningful authored route is restricted while the worst case stays small for the handful of items that support one proposition. A larger limit needs a better search first. Exceeding it is reported as an input-size violation of the schema (`maxItems`), not as an evidence rule. Only the existence of an assignment matters, so the result does not depend on the order of the search. One item may serve several requirements unless an `independent_of` pair separates them. Requirement and combination identifiers are local to the evaluation (`defs/local_id`, lowercase words with hyphens).
- `supplementation`: each `{ id, requires, suspects (optional set of person references) }`. It justifies a request for supplementation when satisfied. Absent `suspects` means any submitted suspect. It is never derived from missing items, percentages or distance (Owner decision 2). Supplementation is no correctness oracle (Owner decision 1).
- `counter_evidence`: each `{ id, trigger, applies_to, target, effect }`. `trigger` (task 2.28 spelling) has the members `proposition_pattern` `{ proposition, polarity, min_strength (optional) }` and `origin_pattern` `{ origin, polarity, proposition (optional) }`. At least one is required and, when both are named, **one and the same contained evidence item must satisfy both** (Owner decision 4, 2026-12-30): two unrelated items, each meeting one pattern, never combine to activate a trigger. A rule that would need several distinct items would need an explicit representation, which does not exist and is not planned. Isolated in `CaseEvaluator.Triggered` (also used by `CanBeTriggered`, the validator's dead-rule check 9). They read the distinct items contained in the submitted records only. An origin pattern matches an item whose own origin equals the pattern origin. `polarity` is explicit and is `contradicts` or `qualifies` (the schema allows the three words, and `supports` in a trigger is `SFC-SCEN-031`). `applies_to` is an optional set of person references, and **absent means any submitted suspect** (task 2.28, the same convention as `suspects` of a supplementation combination). `target` has exactly one member: `submission: true`, `combinations` (a set of combination and supplementation ids) or `requirement` `{ combination, requirement }`. `effect` is `weaken` or `defeat`: `weaken` with target `combinations` prevents those combinations from being sufficient or satisfied, `weaken` with target `requirement` lowers the applicable support of that requirement to `indication` (approved by the Owner 2026-12-30, isolated in the `lowered` set of `CaseEvaluator`). Exactly: **strong support is reduced to indication; existing indication remains indication; missing support remains missing; weakening never creates support; defeat remains a separate mechanism.** So a lowered requirement that asks for `strong` is not met, one that asks for `indication` stays met by any supporting item, and a requirement without any supporting submitted item stays unsatisfied, and `defeat` (target `submission`) prevents a successful submission. `defeat` targets only the submission and `weaken` only combinations or a requirement (`SFC-SCEN-031`). A triggered rule applies once however many items or records trigger it. The effects of all triggered rules combine as a set of restrictions, independent of order (Owner decisions 8, 13 and 14). A `qualifies` relation has no effect unless a rule explicitly names it as a trigger (Owner decision 12).
- `feedback_notes`: each `{ id, when, text }` (task 2.28 spelling: the member is `text`, of the shared `text_ref` form), where `when` is a proposition pattern with polarity over the submitted items (what the material establishes, its limitation or its contradiction). A note is shown only when its pattern is met by the submission (Owner decision 11). It contains no perpetrator, correctness, hidden combination, missing-clue location, strength level or score.

**Evaluation outcome (the contract the content feeds).** A valid submission has exactly one suspect. `Successful` requires the suspect to equal `case_evaluation.suspect`, a sufficient combination to survive the triggered rules and no applicable `defeat`. Otherwise `SupplementationRequested` when a supplementation combination applicable to the suspect is satisfied after the triggered rules, otherwise `Rejected`. Zero or several suspects are an invalid command, not an outcome, and change no state (Owner decision 9). `Continue` and `ClosedFailed` are not evaluator results. **Decided at task 2.28:** `OutcomeKind` is reduced to `Rejected`, `SupplementationRequested` and `Successful` (ordered by strength for tests: `Successful > SupplementationRequested > Rejected`). No lifecycle placeholder type was added: `ClosedFailed` and the deadline closure belong to the case lifecycle (R33, a later task), and nothing in this task invents lifecycle semantics. The player-visible feedback is the closed `FeedbackCategory` (`NoCaseEstablished`, `SupportIncomplete`, `CaseSupported`, identical for a correct and an incorrect suspect except that only a successful evaluation is `CaseSupported`) and the authored notes that the submitted items met. The `FeedbackMeaning` names no suspect, rule, combination, requirement or strength.

**Illustrative example (placeholder identifiers; the implemented, validated form is the fixture `tests/fixtures/content/evaluation-valid`).**

```json
{ "definitions": [
  { "kind": "evidence_item", "id": "ex:item/register-line-3",
    "origin": { "source": "ex:source/guest-register" }, "area": "ex:area/register-page-2",
    "relations": [ { "proposition": "ex:prop/a-was-at-hotel", "polarity": "supports", "strength": "strong" } ] },
  { "kind": "origin_dependency", "id": "ex:dependency/summary-of-interview",
    "origin": { "archive_entry": "ex:archive/summary-1" }, "depends_on": { "source": "ex:source/interview-1" } },
  { "kind": "case_evaluation", "id": "ex:evaluation/main", "mystery": "ex:mystery/m", "suspect": "ex:person/a",
    "combinations": [ { "id": "route-a", "requires": [
      { "id": "means", "proposition": "ex:prop/a-had-means", "min_strength": "strong" },
      { "id": "opportunity", "proposition": "ex:prop/a-was-at-hotel", "min_strength": "indication" },
      { "id": "opportunity2", "proposition": "ex:prop/a-was-at-hotel", "min_strength": "indication", "independent_of": ["opportunity"] } ] } ],
    "supplementation": [ { "id": "means-only", "requires": [ { "id": "means", "proposition": "ex:prop/a-had-means", "min_strength": "indication" } ] } ],
    "counter_evidence": [ { "id": "alibi",
      "trigger": { "proposition_pattern": { "proposition": "ex:prop/a-was-at-hotel", "polarity": "contradicts", "min_strength": "strong" } },
      "applies_to": ["ex:person/a"], "target": { "combinations": ["route-a"] }, "effect": "weaken" } ] }
] }
```

**Validator checks and their status (task 2.28; the diagnostic codes `SFC-SCEN-030` to `SFC-SCEN-035` are approved by the Owner, 2026-12-30, with the severities below).** Implemented in `EvaluationChecker`, run by the scenario layer once per package, and a failure of the reference layer suppresses only the checks that need the target.

| Check of the approved text | Status | Code (approved) |
| --- | --- | --- |
| (1) References resolve | Implemented by the reference layer (`x-sf-ref`: propositions, person, mystery, source entities, evidence items). Archive entries and capture areas are plain identifiers (no content kind). Combination and requirement identifiers are checked by (5) | `SFC-REF-001`, `-002` |
| (2) Placement, one `case_evaluation` per mystery, in the mystery's own package | Implemented | `SFC-SCEN-006` (meaning extended), `SFC-SCEN-030` |
| (3) No numeric or score-like member, strength only `indication` or `strong`, only defined origin kinds | Implemented by the closed schemas | `SFC-SCHEMA-001`, `-003` |
| (4) An item does not both support and contradict one proposition (also: a polarity stated twice, a self-derivation, an area on an archive-entry origin, a second dependency for one origin) | Implemented | `SFC-SCEN-031` |
| (5) Identifiers unique in scope (combinations and supplementation share one space), a combination has at least one requirement (schema), `independent_of` names other requirements of the same combination, the technical input-size limit on requirements (schema `maxItems` 8), a counter-evidence rule has a non-empty trigger, a non-supporting trigger polarity, an effect that fits its target and known combination and requirement targets | Implemented | `SFC-SCEN-031` |
| (6) `derived_from` and `origin_dependency` acyclic | Implemented | `SFC-SCEN-032` |
| (7) Every requirement and every combination is attainable from the authored items (including `independent_of` pairs over different root origins) | Implemented as the structural check over **all authored items, ignoring counter-evidence** | `SFC-SCEN-033` |
| (8) A counter-free realisation of every combination (the solvability class of R28.11, Property 34) | **Scheduled to task 8.4** | none |
| (9) A counter-evidence trigger that no single authored item can satisfy (when a trigger names both patterns, one item must meet both) | Implemented, a warning | `SFC-SCEN-034` |
| (10) No correctness oracle (interpretation (c): every supplementation combination applies only to the correct suspect) | Implemented, severity **error** (approved 2026-12-30). A **structural safeguard, not a complete guarantee**: it catches only the case in which every supplementation combination is scoped to the correct suspect. Other ways to reveal the correct suspect through supplementation feedback (for example a note text, or a supplementation combination that only the correct suspect's material can ever satisfy) are not caught by it. The broader spoiler validation remains an explicit acceptance criterion of task 8.4. A supplementation request must not, by itself, establish that the submitted suspect is correct | `SFC-SCEN-035` |
| (11) Feedback notes: `text` resolves as a `text_ref` | The resource path is the reference layer's (`SFC-FILE-009`). The spoiler review of the note text is **scheduled to task 8.4** | none |
| (12) A warning when a requirement has a single supporting item and no alternative route | **Scheduled to task 8.4** (an authoring-quality check on the solvability class) | none |

`ScenarioRulesReader.TryRead(package, kindOfEntity)` builds `ScenarioRules` from a package that validates (`null` for a package without exactly one `case_evaluation` or one that does not read). It reports no diagnostics. The reader needs the entity kind of an evidence source, which is not part of its identifier (section 3.1), so the caller supplies it from the resolved definitions.

### 3.13 Dialogue content extension: topic vocabulary, surface fragments and initial interpersonal state (task 3.6, Owner decision 2026-12-31)

The Owner approved the smallest extension that supports three decisions of task 3.6: topic matching (authored terms, referents, suggested questions), authored Player-safe wording of what a person may assert, and the starting level of mood, trust and cooperation. Three optional members are added to three existing kinds, and a fourth, `narrative_entry.stated_certainty`, was approved on 2027-01-01 (approval of 3.10 and 3.11, below). **No new kind exists.** Every schema stays closed. All three members are internal: they are read only by the dialogue engine, never grant a disclosure permission, state no fact and never reach a Player projection or an interpretation model as a menu. `StadensFall.Content.Loading.DialogueContentReader` reads them (it reads only what validation accepted, skips what does not parse and never repairs it).

| Kind | New optional member | Form | Meaning |
|---|---|---|---|
| `proposition` | `terms` | set of strings (1 to 64 characters each, at most 64) | The Swedish words and aliases that name the topic. Terms and aliases are one set. A term is one or more words. It is matched by the engine's deterministic topic matcher (below). |
| `proposition` | `referents` | set of references (kinds `person`, `location`, `building`, `premises`, `business`, `object`, `vehicle`, `garment`; at most 32) | The entities the topic concerns. They only narrow topics that already matched words. A referent alone never selects a topic. |
| `narrative_entry` | `surface` | ordered list of `{ proposition, polarity, text, optional? }` (at most 100) | The authored Player-safe Swedish surface meaning of an assertion of this entry. `optional` false (default) is what the answer must convey. `optional` true is elaboration that a low cooperation level may drop. |
| `narrative_entry` | `stated_certainty` | one of `low`, `medium`, `high`, `certain` (the Core `Certainty` levels) | **Approved by the Owner 2027-01-01 (option B, decisions on 3.10 and 3.11).** The certainty that the SPEAKER expresses when making the statement of this entry. It describes the certainty expressed by the speaker and never the objective truth of the assertion. It sits on the entry and not on a surface fragment because one entry gives exactly one `Statement`, and a statement has one stated certainty (R9.13). Optional: where it is absent the engine records the provisional default `medium`. |
| `person` | `initial_state` | object with optional integer members `mood`, `trust`, `cooperation`, each 0 to 4 | The starting level of the person towards the Player on the provisional five-level internal scale (0 lowest, neutral 2). A member that is not given is neutral. |

**Validation.** The schema checks shape, ranges and reference kinds (`x-sf-ref`, so a referent of another kind is `SFC-REF-002`). The scenario layer adds two codes, **approved by the Owner on 2027-01-01**: `SFC-SCEN-036` (a term with no word after normalisation, or two terms that are the same after it) and `SFC-SCEN-037` (a fragment that words an assertion that the entry does not list, more than one required fragment for one assertion, a blank text, or a text that is an identifier). An entry without `surface` is valid: the plan then carries its assertions as unworded and task 3.10 uses an authored fallback or a neutral reply. A missing-surface warning is an authoring-quality check scheduled to task 8.4. Both codes are errors in the scenario layer. No other diagnostic code was added.

**The topic matcher (Core `TopicMatcher`, deterministic, engine-side, no model).** (1) The words of the validated question unit are normalised: lower case, canonical composition, diacritics folded except the Swedish letters å, ä and ö, punctuation as separators. (2) A word matches a term word when they are equal, or when one is the other plus an ending of a closed set (`a e n t s en et na ar er or an as es ns ens ets arna erna orna arnas ernas ornas`) on a shared stem of at least three letters, or when a term word in a or e matches on its stem plus an ending. Compounds are not split and irregular stems ("nyckel", "nycklar") are not matched: an author lists such forms as terms. (3) A term is matched when every one of its words is matched by some word of the unit. (4) The score of a topic is the number of distinct unit words that its matched terms cover. A topic has to score at least 1. (5) If at least one scoring topic lists a referent that the unit resolved, only those topics remain. (6) The best score has to beat the second by 1, otherwise the unit is ambiguous. (7) A suggested question may carry its topic explicitly and then needs no matching, but the topic has to be a candidate. The candidates are the interviewee's own topics (narrative entries, knowledge, belief) and the public topics of the vocabulary. A protected topic that the interviewee has nothing for is not a candidate. A failed or ambiguous match gives no selection, and the unit gets the same neutral `TopicNotIdentified` meaning as any unmatched question, so nothing reveals a hidden entity or the existence of a topic. The vocabulary, the candidate set and the diagnostics are never given to the interpretation model (a test checks that no interpretation type refers to them). If the 3.17 corpus run shows that paraphrase coverage needs model help, the model may only propose words copied from the Player's text, validated like the mentions of task 3.5, and only genuinely Player-safe vocabulary (terms of public topics the Player has already met) may be shown to it. That needs a further Owner decision. Task 3.17 measures paraphrase coverage.

**Disclosure conditions (decided: option 2; the language is now defined by task 3.12, see "Disclosure condition language" below, which supersedes the deferral in this paragraph).** The concrete condition language was deferred to task 3.12. `condition` parsed as in section 3.10 and did not reach Core. Until then every condition is **unevaluable**, and an unevaluable condition fails closed, which means the most restrictive outcome (Owner decision: unimplemented or unsupported conditions remain fail-closed; correction of task 3.7): a **disclosing** entry with an unevaluable condition does not apply, and a **withholding** entry (permission `withhold`, or mode `omission`) with an unevaluable condition **does** apply within its own topic, so the topic is avoided. Only a condition that is positively evaluated as not satisfied (possible once task 3.12 exists) lets an entry of either kind not apply. The Core evaluator interface therefore answers `Satisfied`, `NotSatisfied` or `Unevaluable`.

**Owner decisions of 2027-01-01 (approval of tasks 3.6 to 3.9).**

1. **Approved.** The codes `SFC-SCEN-036` and `SFC-SCEN-037` and the members `proposition.terms`, `proposition.referents`, `narrative_entry.surface` and `person.initial_state` are approved. The words "proposed" and "pending" no longer apply to them.
2. **Topic terms and referents grant no permission.** They only help to name a topic. They give no disclosure permission and must not expose protected information to the Player or to the interpretation model.
3. **Surface text rule.** The surface text of a fragment expresses the authorised meaning of its assertion, with its polarity and qualifiers, and introduces no additional assertion. Where authorised wording is missing, no factual answer is invented and a technical or content limitation is never presented as the character's ignorance.
4. **Interpersonal scale.** Mood, trust and cooperation use the five levels 0 to 4 with the neutral default 2. A lower cooperation level may reduce optional elaboration and affect tone, and never removes a required meaning. The approach table stays provisional, and an uncertain classification must not cause an arbitrary state change.
5. **Contradictory accounts (`SFC-SCEN-038`, approved by the Owner 2027-01-01, second round).** Two accounts of one person that can apply simultaneously and contradict each other demonstrably (the same proposition with opposite polarity, or one contrary to what the other asserts), at least one of them an authored lie, are rejected at validation, so that the order of the questions never decides which of two incompatible accounts is authoritative. The first implementation (`ScenarioChecker`, using `EntryCompatibility.AcrossAccounts` of Core) read only **unconditional** entries of **one package**. Task 3.12 completed it (condition-aware, across the dependency closure, with the explicitly authored change of account: see "Disclosure condition language" below). `PniEntry.AuthorisedChange` has no content form yet (it needs the event kinds of task 6.4), so content cannot yet separate two accounts by a change. The runtime planner applies the same rule to the entries that apply at that moment and then fails BOTH topics closed (`NoContent` with `ConflictingEntries` and an internal diagnostic), whatever the order of the questions and whatever is already in the statement log. The cross-topic reading is approved (Owner 2027-01-01, second round): a lie that contradicts, through its declared `contrary_to`, a sincere account of the same person on another topic counts as a contradiction. An explicitly allowed lie and an authored lie use the same mechanism. Future reusable cover-story templates may offer explicitly constrained alternatives, never unrestricted invention.
6. **Statement certainty.** The stated certainty of a statement comes from the authorised meaning. The narrative entry has no authored certainty member, so every authored statement gets one mode-independent default (`Certainty.Medium`, approved by the Owner 2027-01-01, second round, as a placeholder) until task 3.10, and the fact that a character lies neither determines the expressed certainty nor creates a Player-visible indicator. A certainty member needs an Owner-approved contract change and is not added here. **Superseded by the decisions on 3.10 and 3.11 below (Owner 2027-01-01): the optional member `stated_certainty` now exists, and `Medium` is only the default for an entry that authors none.**
7. **Temporal semantic boundary (Core-only in M02, follow-up B of task 3.9).** A statement about the past separates three times: when the described fact or activity **applied**, when the person **acquired** the information and when the person **made** the statement. A historical question resolves against the person's established knowledge and beliefs about the requested period, preserves uncertainty and provenance, and needs no separately authored topic for every date.
   - *Existing types already carried two of the three.* Acquired: `InformationSource.ObtainedAt`. Made: `Statement.TimeMade` (and `Statement.TimeClaimed` for what the statement claims). Observed: `Observation.ObservedAt`. `QuestionUnit.Time` keeps the Player's own unparsed words and selects nothing.
   - *What M02 adds, in Core only.* An optional **applies-during** period (`Known<TimeInterval>`: exact half-open interval with explicit open ends, approximate, unknown or absent, kept distinct) on `InformationEntry` (a holding) and on `PniEntry` (an authored permission). An optional **period** on `TopicSelection` with the same type. `AssertionBasis` carries `AppliesDuring` and `AcquiredAt` next to the existing observation time, so a realiser can never merge them. No new content member, schema, diagnostic code or fixture member exists. `PeriodOfReference.Relate(asked, held)` decides exactly one relation: an **exact** held period that contains the whole exact asked period **covers** it. Disjoint exact periods are **disjoint**. Anything else (partial overlap, an approximate, unknown, absent or missing period on either side) is not decided.
   - *Resolution in the planner.* No period or an unknown period on the question: nothing is filtered and the answer comes from what the person holds, with the period of what is held in its basis. An exact asked period: entries of a disjoint period are not about the question, a withholding entry still applies unless its period is disjoint, and a disclosing entry is used only if its own period and the period of the person's own holding of each asserted proposition both cover the asked period. What is disjoint for every entry and holding gives the ordinary "nothing to tell", never a denial. What cannot be shown to be covered gives `NoContent(PeriodNotResolved)` with an internal diagnostic: nothing is asserted, and no nearest, earlier or latest value is substituted. The planner has no input from the objective as-of store (`History<T>`, `SemanticAttributeHistories`, `WorldFacts`) and a reflection test checks that no type of the boundary reaches it.
   - *Fail closed, not decided (Owner questions).* (a) How an **approximate** period overlaps an asked period. (b) What a person remembers when the asked period only **partly** overlaps the period of what is held. (c) Whether content without a period (every entry written today) should answer a question that names a period. Until decided all three give `PeriodNotResolved`. (d) `EntryCompatibility` still compares the entries of one person without their periods, so two entries on one proposition with opposite polarity about different periods are still reported as conflicting (conservative).
   - *What is not built.* No parser turns the Player's words for a time into an interval (the caller supplies the resolved period), no time-qualified topic matching, no content form, and no persistence path for holdings. Tasks: **7.2** adds the content form of period-qualified holdings, statements and prior statements (needs Owner approval), **3.12** the conditions that refer to a date, **3.10** the wording and the clarification of an unresolved period, **9.1** the historical world model and the period of semantic attributes and relationships, **7.14** the re-run with generated residents.
7a. **Open investigative questions (Core mechanism, no content form).** The topic matcher is unchanged: a question that fits several topics is still ambiguous and reveals nothing. An open question ("Hade din fru några fiender?", "Var det någon hon hade problem med?", "Vilka brukade hon umgås med?", "Är det något annat du tycker att vi borde känna till?") is an ordinary public topic matched by its own terms that is registered with an `OpenQuestionScope` (the topics it spans). `OpenQuestionPlanner.Plan` plans the open topic and every member topic **separately** with the normal planner (own entries, own conditions, own withholds, own consistency check) and keeps the parts that assert something, in the one fixed ordinal order of the identifier. It applies no hidden-relevance filter, computes no score or rank, and synthesises nothing. A member that is withheld, unknown, inconsistent or conflicting contributes nothing and is not mentioned. When no part asserts anything, the meaning is that of the open topic itself (as for any topic), never derived from the members, so a withheld secret can be neither confirmed nor denied by the shape of the reply. A personal suspicion is the person's own belief entry and keeps its held certainty in the basis. **Who decides which topics an open question spans is a new content concept** (an authored grouping or a vocabulary class), so M02 builds the scope only in tests, from `tests/fixtures/dialogue-corpus/corpus-m02-setups.json`. The content form is an Owner question scheduled at tasks 3.17 (paraphrase and coverage of open questions), 7.5 (suggested questions) and 7.2.
8. **Later representations.** The content representation of suggested questions (task 7.5), of explicitly authorised procedural witness roles and exposure constraints (task 9.4) and of relationship-awareness rules (task 9.3) is decided at those tasks and needs Owner approval (open decision OD-38). No content kind is added for them in M02.

**Owner decisions of 2027-01-01 on tasks 3.10 and 3.11 (approval).**

1. **Stated certainty, option B (`narrative_entry.stated_certainty`).** Optional, on the entry (not on a surface fragment: one entry gives one `Statement`, and a statement has one stated certainty), values `low`, `medium`, `high`, `certain` (the Core `Certainty` levels). It is the certainty EXPRESSED BY THE SPEAKER. It is never the objective truth of the assertion and is never derived from the truth or falsity of the assertion or from the assertion mode: a lie, a belief and an observation may each express any level, and the fact that a character lies creates no Player-visible indicator. Where no certainty is authored, `Medium` stays the provisional default. The default is only the recorded stated certainty: it does not override the semantic qualifiers of the authored wording, and the engine neither rewrites the wording nor adds a qualifier to it. The member is internal, grants no permission and is read by no consistency, disclosure or validation rule. An invalid value is refused by the schema (enum, `SFC-SCHEMA-001`), so `SFC-SCEN-037` is not reused and **no new diagnostic code is added**. `DialogueContentReader.ReadStatedCertainty` reads it, `PniEntry.StatedCertainty` carries it, and the session's `AuthoredStatedCertainty` records it (default `Medium`). No approved fixture was changed.
2. **Withholding.** No specialised `Omission` statement is recorded for a withholding. A delivered refusal is recorded verbatim in the ordinary transcript. The stored transcript unit of a unit that asserts nothing has no permitted entry, no topic and no statement, so neither the Player projection nor the internal references name a protected entry.
3. **Provisional choices kept until the real-model assessment (3.17).** The retry limit, strict validation, neutral responses and the duplicate-statement handling.
4. **Transcript and changed accounts.** Every delivered turn stays in the transcript exactly once per `TurnCommitId`. A genuinely changed account (an entry with an authorised change) creates a new statement and never overwrites an earlier one. The change-of-account mechanism is task 3.12.
5. **Clarification.** A clarification reflects a real ambiguity (an unresolved reference or an unclear request that the interpretation reports) and is never the fallback of a technical failure or of refused wording.
6. **Regression and measurement (task 3.17).** The false-rejection rate of valid model wording is measured, and the reviewed corpus includes the semantic regression cases (swapped subject and object, negation, source attribution, changed certainty). A vocabulary match alone never establishes semantic equivalence.

**Disclosure condition language (task 3.12, Owner decision 2027-01-01). Approved by the Owner on 2027-01-01 subject to the corrections recorded below (the tracker, "Owner decisions on 3.12", has the record); the codes `SFC-SCEN-039` and `SFC-SCEN-040` and the removal of `x-sf-behaviour` from `narrative_entry.condition` are approved, `SFC-SCEN-041` is PROPOSED. It supersedes the paragraph "Disclosure conditions (decided: option 2)" above, whose fail-closed rule stays.**

*Form.* The `condition` of a `narrative_entry` is a typed object `{ "type", "parameters" }` of a CLOSED language that the engine defines (`defs.condition`, `StadensFall.Core.Dialogue.DisclosureCondition`). Content cannot define a type, an expression, a script, a regular expression or free text, and the schema refuses every member that is not listed (a schema diagnostic of layer `SFC-SCHEMA`: an unknown type, a missing or extra member, a wrong type, an identifier that is not an identifier, fewer than two or more than eight operands, more than three levels). The closed grammar is validated in full by the schema AND by the scenario layer: every form, every reference kind, every limit and duplicate operands, and the tests name each invalid shape. The earlier open form (`x-sf-behaviour`, free `parameters`) is removed from this member only (`kind-narrative_entry`; no other schema carried it).

```text
condition := leaf | group
leaf      := presented | event | prior | shown
presented := { "type": "presented_evidence",  "parameters": { "origin": origin, "area": identifier (optional) } }
origin    := { "source": <record | object | vehicle | garment> }  |  { "archive_entry": identifier }
event     := { "type": "event_occurred",      "parameters": { "event": identifier } }
prior     := { "type": "prior_statement",     "parameters": { "entry": <narrative_entry> } }
shown     := { "type": "presented_statement", "parameters": { "entry": <narrative_entry> } }
group     := { "type": "all" | "any",         "parameters": { "operands": [ condition, ... ] } }

narrative_entry.replaces := <narrative_entry>   (one reference, optional; see "Replacing an account")
```

*Limits (approved by the Owner 2027-01-01).* At most 3 levels (root = 1), 2 to 8 operands of an `all` or `any`, at most 16 nodes, no operand twice (a duplicate operand is rejected). The schema enforces the levels and the operand count. The scenario layer enforces the rest (`SFC-SCEN-039`, approved). There is no negation, comparison, count, threshold, score, arithmetic, date or time member, and no cooperation, mood or trust input. "Any N of" is not expressible, and an explicit combination is a conjunction of conditions on distinct evidence (`all`). The event identifier names an authorised event and has no content kind before task 6.4 (it is an identifier that no reference resolves, like an archive entry identity): this task only asks whether the event occurred (`IntervieweeHoldings.OccurredEvents`) and produces none.

*Evaluation (`TypedConditionEvaluator`).* Three outcomes as before (`Satisfied`, `NotSatisfied`, `Unevaluable`), with the strong Kleene connectives: `all` is not satisfied as soon as one operand is, otherwise unevaluable if one operand is, otherwise satisfied. `any` is satisfied as soon as one operand is, otherwise unevaluable if one operand is, otherwise not satisfied. `presented_evidence` is satisfied only by an acquired record that was presented to THE PERSON OF THE ENTRY and matches the evidence (below). `event_occurred` is satisfied when the event is among the occurred events of the person's holdings. `prior_statement` is satisfied when the person has made a statement that the identified entry permitted (a statement, whether or not a later one superseded it: an earlier statement stays a historical fact and keeps satisfying it, Owner decision 2027-01-01). `presented_statement` is satisfied only when a RECORDED statement of THAT person that the identified entry permitted was presented to that person through the existing presentation of a statement (`PresentStatement`, which accepts only statements the Player knows). It is a different fact from `prior_statement`, which only establishes that the statement was made. A quotation of the Player in words (a claim or free text) is no presentation of a statement and never counts, and neither does a statement of another person or of another account. A condition is evaluated once per plan. An entry of another person, a leaf that cannot be read and a missing evaluator are `Unevaluable`, so they never grant a disclosure and never lift a withholding (the fail-closed rule of the paragraph above). A satisfied condition opens ONLY the entry that carries it: it authorises no further admission and no reason that the entry does not state, and satisfying a partial admission never opens the separate entry of a full confession.

*Evidence matching (capture coverage, corrected 2027-01-01).* A record satisfies `presented_evidence` only if it was made from the named origin (its original source, or its archive entry) AND actually preserved the named part. What a record preserved is IMMUTABLE DATA of the record, fixed when it was acquired (`RecordPayload.PreservedAreas`): a capture of one area preserves exactly that area, and a whole capture preserves exactly the areas that the source had, with content valid, at the acquisition instant (from the dated source as of that instant, never from the current source). With no `area` the condition names the WHOLE capture, and only a capture without a captured area satisfies it. With an `area`, the record satisfies it only if that area is among the areas it preserved. Text is never compared: identical text in another area satisfies nothing, an area that the source gained after the acquisition is not covered, and an area that the source lost later stays covered. A record without recorded coverage (for example an archive copy) preserves no area that can be shown, and a source or area that cannot be found fails closed. Provenance alone never satisfies. Another capture of the same source that omitted what the condition requires therefore never satisfies it. Presenting the same record or source again changes nothing (there is no count). The coverage is internal: it is not part of any Player projection, and records made before the coverage existed keep their semantics (the payload, the provenance and the Journal are unchanged).

*Presentations belong to the Case.* A presentation is part of the investigation state of the active Case (`InvestigationState.Presentations`), so a presentation in another Case never counts. It remains satisfied across separate encounters of that Case, a repeat never multiplies, and only an actual presentation to THE PERSON OF THE ENTRY counts. `PresentRecord` accepts only a record that exists in the Case's investigation state (nothing else is checked: its recipient is the person named by the Player), and `PresentStatement` accepts only a statement that the Player knows. The persistence of the log is task 4.4.

*What never satisfies a condition.* A record that was acquired but not presented. A presentation to another person. A presented statement (except as a `presented_statement` of that very account). A Player claim (`HeardClaims`), a personal note and a transcript mention. The number of records or presentations. The prosecutor's evidence evaluation: significance is specific to the interviewee and the authored change, and the evaluator has no access to `ScenarioRules` or to the levels `indication` and `strong` (R39.7, OD-09). Mood, trust and cooperation (a reflection test checks that the evaluator's inputs reach none of these types).

*Replacing an account (`narrative_entry.replaces`, `AccountTransitions`, `EntryCompatibility.AcrossAccounts`; Owner decision 2027-01-01).* Because every form is monotone (once true it stays true) and there is no negation, two satisfiable conditions never exclude each other, so the ONLY separation of two accounts is an explicit, authored `replaces`: an entry names the one earlier entry that it replaces. `replaces` is a single reference (one entry changes one account; the minimal form, chosen instead of an array). It serves a change of account, including the authorised lifting of one specific withholding entry. Rules: the reference resolves to a `narrative_entry` (reference layer); it names an entry of the SAME person and the SAME topic (the scope of the replaced entry; a withhold that is lifted is lifted in its own topic); the replacing entry discloses something (a withholding or an omission cannot replace anything); it has a condition of its own (an unconditional replacement would take effect at once and make the replaced entry dead content: rejected with `SFC-SCEN-041`, the most conservative reading, listed as an Owner question); and the replacements form no cycle. A replacement applies only while its OWN condition is satisfied (positively: an unevaluable condition lifts nothing, even where it applies a withholding). It lifts only the entry it names: every other withholding of the topic still applies, and there is no general negation. A `prior_statement` (or a `presented_statement`) of the replaced account is OPTIONAL in the condition and is no longer the mechanism of separation: decisive evidence may permit a changed account although the earlier account was never spoken. An entry and the entry it replaces are not a conflict. At runtime the planner removes every replaced entry before it looks for conflicts, so the change of account and its predecessor never conflict, and the consistency check of the new account does not treat the statements of the replaced account as standing statements to agree with (so a change between two lies is possible). Two applicable replacements of the same entry that contradict each other and have no resolution are in conflict like any two contradicting accounts: the runtime fails closed (`ConflictingEntries`, whatever the order of the entries), and the validator rejects them when demonstrable (`SFC-SCEN-038`, reported once at the entry with the higher identifier). A pair that nothing separates conflicts exactly as before (both topics fail closed, whatever the order of the questions). `SFC-SCEN-038` applies the compatibility rule at validation: a pair of accounts of one person with a demonstrable contradiction (one an authored lie) is rejected when no `replaces` separates it and both can apply at the same time. It decides "cannot apply" only where that is demonstrable (a `prior_statement` or `presented_statement` of an account that can never be stated: a withholding, an entry of another person, itself or a cycle), so it rejects only what is demonstrable and the runtime fails closed for the rest. The check reads the conditional entries and the entries of the dependency closure of the package (a pair with a dependency is reported at the entry of the package being checked; a pair inside the package at the entry with the higher identifier; the result never depends on file or package order). `SFC-SCEN-040` (approved) rejects a `prior_statement` or `presented_statement` that names the entry itself, an entry of another person or an account of which no statement can ever be made. `SFC-SCEN-041` (PROPOSED) rejects an invalid `replaces`: the entry itself, another person, another topic, an entry that asserts nothing, no condition of its own, or a cycle.

*Recording and Supersedes (Owner decision 2027-01-01).* A change of account, a partial admission and a confession are ordinary recorded statements, built by the single commit (`CommitInterviewTurn`) from their own authored entry, exactly like any other (one statement per entry, stated certainty from the entry). When the entry replaces an account and a statement that the replaced entry permitted was actually RECORDED, the new statement supersedes it (`Statement.Supersedes` = the latest such statement that nothing supersedes yet). The earlier statement and its transcript stay unchanged, and the earlier statement stays known to the Player and stays a historical fact (it keeps satisfying `prior_statement`). When the replaced entry was never spoken there is no statement to supersede: nothing is fabricated and no link is set. The link and the replaced entry are internal: no Player projection (the Journal, the transcript) has a member that names them (R9.4). A confession is a recorded statement: it changes no `WorldFacts`, no knowledge or belief of the person, does not conclude the Case, does not unlock the solution and does NOT change cooperation (only the approach of the Player does; R39.6, R32.6). The presentation log, the statement log and the interview state are session state; their persistence is task 4.4 (bullet added).

*Time-period questions (approved as provisional, Owner 2027-01-01; fail closed kept).* The cautious rules stay as the approved-provisional rule. The planner resolves an asked period only against the period of the person's own entries and holdings: exact against exact (covers, disjoint), and everything else (approximate, unknown or absent period, partial overlap) gives `PeriodNotResolved`, with "nothing to tell" only where every entry and holding is disjoint. The authoring consequence is that content that should answer a question about a period states that period (task 7.2 gives the content form). The condition language has no date or time member, so a condition that depends on a date is not expressible. *Future direction (Owner, recorded; scheduled at 7.2 and 7.14, not implemented):* a person should describe the KNOWN portion of a partially overlapping period with its limitations explicitly preserved, and never invent precision or imply that nothing happened outside the known period.

*Answer outcomes when a question has no response (task 3.12, Owner decision 2027-01-01).* Four outcomes are distinct. (a) A genuinely ambiguous question is a clarification request (`ResponseMeaning.Clarify`). (b) A question that the engine could not place on a topic (`TopicNotIdentified`) keeps the neutral request to rephrase (`DeterministicWording.NotUnderstood`), because the question was unclear to the engine. (c) Limited historical knowledge is an ordinary authored answer where an authored entry expresses the limitation; it is never replaced by a generated ignorance. (d) Internal conflict or no valid response available (`ConflictingEntries`, `InconsistentEntry`, `GeneratedResidentRestricted`, `PeriodNotResolved` without an authorised wording, no valid answer, a content limitation) is a NEUTRAL RECOVERABLE FAILURE: the technical state `NoValidResponse` (Swedish engine text, never the character's voice) that does not ask the Player to rephrase, does not imply forgetting, ignorance or an unclear question, delivers nothing and commits nothing. No candidate of the character's voice is valid for it, so a model can never word it. The exact wording of the neutral failure beyond "recoverable, no rephrase request" is provisional (Owner question).

*Force of an authorised run (validator, task 3.12, Owner decision 2027-01-01).* The semantic validator judges function words by their position relative to authorised runs. A word that is not part of the run is refused inside the SENTENCE of an authorised run ("Om …", "Det är så att …", "… om det", "Hon sa att …", "Antag att …"), and a question mark that the authored run does not itself carry turns an authorised assertion into a question and is refused. Function words stay allowed as sentences of their own between complete authorised sentences, as "och" between two authorised runs of one sentence, and the Player's own word or the interviewee's name for a meaning that asserts nothing (the acknowledgement rules of 3.11). This closes the known limit recorded at 3.10.

*Owner questions (non-blocking; the conservative option is implemented).* (1) A whole-capture coverage rule that lists exactly the areas with valid content at the acquisition instant (an area with no valid content then was not preserved). (2) An unconditional `replaces` is rejected (`SFC-SCEN-041`, proposed). (3) A `presented_statement` accepts only a statement of the person's own account and only one that the Player knows (the presentation path). (4) The Swedish wording of the neutral failure `NoValidResponse`, and that one failing unit makes the whole turn a technical state (as for a content limitation). (5) Whether a presentation expires (implemented: never, and a repeat counts once). (6) A replacement is about the topic, not about a period: a replacing entry of another period than the asked one leaves the replaced entry replaced. (7) Date or time conditions (none). (8) Approval of `SFC-SCEN-041`.

*Fixture change (reported).* The condition of `test:pni/anna-alibi` in `tests/fixtures/content/scenario-valid/case/definitions/narrative.json` was the test-only registry type `interview_held`. It is now `event_occurred` with the event `test:event/interview-held`, and the manifest integrity of that package was recomputed with the content tool. The test registry (`FixtureValidation.Behaviours`) registers `event_occurred` in place of `interview_held`. The fixture-level DEP-010 test became a test that a condition of the closed language needs no declared capability (the rule itself stays tested in `SemanticRulesTests`).

**Not changed.** The approved synthetic fixtures (`tests/fixtures/content/synthetic-hamn`, `synthetic-skog`, `scenario-valid`, `evaluation-valid`) carry none of the new members and keep their semantics (task 3.12 changed one condition of `scenario-valid` to the closed language, see the fixture change above; `synthetic-hamn` and `synthetic-skog` carry no condition). Corpus-only profiles (`tests/fixtures/dialogue-corpus/corpus-profiles.json`) stay outside every content package. No authored form exists for suggested questions yet: a suggested question reaches the engine as a topic reference chosen by the interview UI, and a content kind for authored suggested questions is a later schema task.

---

## 4. Versions, compatibility, integrity and the Content_Lock

**Decided (OD-05):** independently versioned content packages and schema versions, explicit compatibility rules and exact revision locking. A newer revision is never assumed to be compatible. The seven version dimensions of CF §10.1 stay distinct (engine, content schema, package revision, asset or catalogue revision, generator, save schema, resolved case content set).

### 4.1 Package revision (decided [Q5], Owner 2026-12-22)

A revision is a **positive integer**, assigned per package, **monotonically increasing** at each publication (gaps are allowed, a lower number never follows a higher one) and **immutable once published**. A published revision never changes bytes. A correction is a new revision (CF §10.3). The integer says only "published later". It carries no compatibility meaning: **compatibility is explicitly declared (section 4.3) and verified, never inferred from revision numbers.** Exact revision locking for active cases and supported saves is preserved (section 4.6). This is why a semantic-version string such as `1.0.0` (the CF §4.2 illustration) is not used for packages: it suggests compatibility semantics that the Owner decision explicitly does not assume. Engine versions remain semantic versions (`MAJOR.MINOR.PATCH`, numeric, no pre-release identifiers in compatibility comparisons) because they identify a code release.

### 4.2 Schema version

`schema_version` is a positive integer for the structured content contract (all documents and the manifest of a package). The engine declares an **explicit set** of supported schema versions (initially `{1}`). A package whose version is not in the set is rejected (`SFC-SCHEMA-002`). There is no "greater or equal" rule. A schema migration of content is an authoring-time tool operation that produces a new package revision. The loader never migrates content silently.

### 4.3 Compatibility declaration and dependency satisfaction

Compatibility is declared by the **publisher of the dependency** and requested by the **dependent**:

- A dependency is `min_revision` m (and optionally `max_revision`).
- An installed revision r of the dependency **satisfies** it if and only if `r ≥ m`, `r ≤ max_revision` when given, and `r.backward_compatible_since ≤ m`.
- So a newer revision is accepted only if its own manifest says that it remains compatible with the revision the dependent was built against.
- **Resolution.** For one resolved content set, each package ID resolves to exactly one revision: the highest installed revision that satisfies every constraint placed on it by all packages in the closure. If none exists the result is `SFC-DEP-002` (single constraint) or `SFC-DEP-003` (constraints that conflict), naming the requiring packages. The choice does not depend on discovery order.
- **Resolved dependencies only (Owner decision 8, task 2.17).** A dependency is **applied** when its target package was actually resolved: a required dependency whose target has a chosen revision, or an optional dependency whose chosen revision satisfies it. Only applied dependencies establish ordering, both for the dependency order of the resolution and for the merge precedence of competing definitions (R17.5), directly or through other applied dependencies. An optional dependency that no installed revision satisfies is ignored (section 2.2): it is no edge, cannot form a cycle and establishes no merge precedence. A required dependency that did not resolve is an error (`SFC-DEP-001` to `-003`) and establishes none either. If the competing definitions of one identifier then cannot be ordered by applied dependencies, the result is `SFC-REF-004` (and `SFC-REF-003` at references to the identifier), never a merge and never last-file-wins.
- **A revision installed more than once.** Two copies with different digests are `SFC-DEP-007`, and neither is used. Two identical copies are `SFC-REF-004`, an error: the installed set is invalid and is never reported as accepted content. The validator uses one of the identical copies only so that the other diagnostics can be computed, and the result always has errors. (Invalid packages may stay available as inert data for diagnostics but are never usable world content, Owner decision 1 for task 2.15.)
- **A choice that does not stabilise.** Because a chosen revision can add or remove constraints (through its own dependencies), the rule above can have no fixed point (for example revision 2 of `p` requires `q` at most revision 1, and revision 2 of `q` requires `p` at most revision 1: each falls to revision 1 when both are at revision 2, and rises again when both are at revision 1). The resolver iterates at most 32 rounds. If the choice has not become stable, the result is the blocking error `SFC-DEP-003` ("did not stabilise", listing the root packages in ordinal order, without a package subject), the resolution contains no packages, and nothing of the set is usable. It does not depend on input order. The contract does not search for another consistent selection.
- Case start then records the exact choice in the Content_Lock. Later resolution of that case never repeats the search (R22.2).
- **Declared compatibility is verified, not trusted.** The `Release` validator checks a declaration `backward_compatible_since = k` (with `k < revision`) against the published revision `k` of the same package: every identifier defined in revision `k` must still exist in this revision with the same kind (`SFC-REF-008`), and every published package that depends on the package at a revision in `[k, revision)` must still validate against this revision. A declaration that fails is `SFC-DEP-009`. **Implemented at task 2.9** (`RevisionCompatibility` and `ContentValidator`, no Content_Lock needed): one `SFC-REF-008` per identifier of revision `k` that is missing or has another kind in this revision (naming both revisions), and one `SFC-DEP-009` for the declaration. When revision `k` is not installed the declaration cannot be verified, which is `SFC-DEP-009` in the `Release` profile only. The second half (`DependentCompatibility`, Owner decision 2026-12-28) does not depend on the resolver's selection. For every installed revision D of a package and every dependency of D on a package P, every installed revision r of P with r above the `min_revision` that satisfies the declared range (within `max_revision`, and `r.backward_compatible_since` not above `min_revision`) is a claim, and D is validated against r: if a reference of D no longer resolves, `SFC-DEP-009` names both packages and revisions. D is checked whether or not the resolver selected it or r (an older dependent revision, a revision shadowed by a still newer one, or a dependent with an unrelated unsatisfiable dependency are all checked; that dependency is left out of the trial closure). Only the pair in which both were selected is skipped, because the reference layer has already checked it. A finding that the dependent already has against the oldest revision its range admits is not blamed on r. A revision that the declared range excludes, or that declares nothing, makes no claim. Lock-dependent checks (`SFC-HIST-007`, `SFC-HIST-009` adoption, resolution under a lock) are task 2.18. Without a declaration (`backward_compatible_since = revision`) nothing older is ever accepted. The declaration is a statement by the publisher and the validator is the evidence. A revision number is never the evidence.

### 4.4 Engine and capability compatibility

- `engine.min_version` is required. `engine.max_version_exclusive` is optional. Version comparison is numeric per component.
- The engine publishes a capability registry: for each capability `id`, the explicit set of supported integer versions. A required capability is supported only if its `version` is in the set. A capability that the engine dropped therefore fails loudly.

### 4.5 Integrity and digest (proposed)

```json
"integrity": {
  "algorithm": "sha256",
  "files": [ { "bytes": 1834, "path": "definitions/x.json", "sha256": "<64 lowercase hex>" } ],
  "package_digest": "<64 lowercase hex>"
}
```

- `files` lists every file under the package root except `manifest.json`, sorted by path (ordinal). `bytes` and `sha256` describe the file exactly as shipped (no newline translation).
- `package_digest` is the SHA-256 of the UTF-8 bytes of the manifest in canonical form (section 5) **with the member `integrity.package_digest` removed**. Because the manifest contains every file hash, the digest covers the whole package. It is computed by the packaging tool and verified by the loader.
- Integrity detects accidental corruption and incomplete installs (R17.2). It is **not** tamper protection (OD-29).
- **Binary resources (Owner decision, 2026-12-30, binding).** The loader reads a binary resource (not `.json` or `.txt`) once, for its digest, and does not interpret or keep it. A consumer of a binary resource must never use unverified or substituted content: it uses only bytes whose digest and length matched the manifest, and never bytes read again from the source without a new verification. Whether the verified bytes are retained for the consumer or the consumer verifies at consumption time is deferred to the first task that consumes a binary resource (task 5.3, asset import). That task decides, implements and tests it with a changing source (`ChangingSource`).

### 4.6 Content_Lock records (R22.1, task 2.18)

For each package of the resolved case content set the lock records `{ package_id, revision, package_digest }`, including the **campaign package** (section 8.6). It also records the generator version, catalogue revisions, generation inputs and the resolved archive set (design section 13), the **temporal policy version and the pinned TZDB version** (section 7.9: `{ "temporal_policy": 2, "tzdb": "2026f" }`), and, for a career, the identifier allocator state of section 3.4.1 (in the save, next to the lock). Resolution under a lock uses only these exact revisions. A missing revision is reported and never replaced (`SFC-DEP-008`, R22.4). The same `package_id` and `revision` with a different digest is `SFC-DEP-007`: a revision is immutable, so this is corruption or an unpublished change.

**Implementation (task 2.18, Owner decisions of 2026-12-30, rounds 1 and 2).** `ContentLock` (`StadensFall.Core.World`) is an immutable value with these fields: the locked packages (one revision each, sorted by package id), the **active mystery** (`LockedMystery`: mystery identifier, package identifier and the exact package revision, which must be one of the locked packages), the **applied dependency edges** (`AppliedDependency`: requiring package, target package, target revision, optional flag; sorted, each edge once), the catalogue and asset-bundle revisions (a subset of the packages), the generator version, the generation inputs, the resolved archive set and the temporal policy and TZDB versions. Until the owning tasks define them, the generator version is `null` (task 4.9), the generation inputs are empty (4.9); their shape is opaque and is replaced there. **The archive set (task 2.23, entry shape approved by the Owner 2026-12-30)** is a list of `LockedArchiveEntry { entry (authored identifier), digest (SHA-256 of the exact file content, 64 lowercase hexadecimal characters), admission (LaterCaseRule or EarlierCasePermission) }`, sorted by entry, one revision per entry, and part of the lock's equality. It lists only authored historical files: played-case records belong to the career timeline (R28.5). The set is resolved by `ArchiveSetResolver` from each file's explicit availability rule, never from the file's fictional date or from the installation of its package (R28.6). The resolver returns a `ResolvedArchiveSet` that names the Case it was resolved for, and `ContentLock.Create` and `ContentLockFactory.Create` accept it only for the lock's own `LockedMystery`, which is the authoritative Case identity (a set for another Case is an `ArgumentException`, no diagnostic code was added; Owner decision 7, 2026-12-30). An explicit earlier-Case permission (`EarlierCasesPermitted`) overrides only the `VisibleFrom` date. It never bypasses the access that the Player holds at each call or any other applicable date restriction, and it admits a file only when the spoiler validation names the file's exact content revision for that Case (`SpoilerValidationRef` holds `ValidatedRevision { case, content digest }`; the validator is task 8.4; Owner decision 1, 2026-12-30). The Police_Archive serves a locked entry only at the recorded digest, so a correction installed later never replaces it (R28.8, R28.9). A locked revision that is no longer installed is reported (`PoliceArchive.MissingEntries`) and never replaced. Archive files are not yet a content definition kind (section 3.5): the fixture and the installed store are in code, and the package kind, schema and the diagnostic for missing locked archive content belong to task 7.6, deferred there with Owner approval (2026-12-30), and need Owner approval of the new kind when they land. Until then a missing locked revision is a `LockedArchiveContentMissingException` from the Core archive, and the command boundary rejects it as `NotAvailable` with the cause in the developer diagnostics. The Case identity and the resolved historical set of the design record are added with the Transition_Service (4.17), and durable storage is task 4.2.

**Owner decision 1 of round 2 (the campaign in a lock, option b).** A case lock does **not** require every future mystery or every supported mystery revision. Global validation (`ContentValidator.Validate`, all or nothing over the installed set) keeps the chronology checks of section 8.4 across all supported revisions unchanged. Validation of a **locked case** applies only the checks of section 8.4a: the campaign package revision, the active mystery's package revision and their required dependencies must be in the lock, and future or other mysteries and revisions named by the sequence but outside the lock never add a finding (no `SFC-DEP-008` for them).

**Owner decision 2 of round 2 (applied dependency edges).** Only required dependencies and the optional dependencies that were actually selected and applied when the lock was created are in the locked closure. Package revisions alone cannot tell an applied optional dependency from one whose target was installed later, so the lock **records** the applied edges. An optional dependency that is not recorded is never applied under the lock, whatever is installed or locked later. Locked validation and the world view use the recorded edges and never re-derive the applicability of an optional dependency from what is installed now. A required dependency is applied without a record. Creation records an edge for every dependency that resolution applied (a required one, and an optional one whose target was installed and satisfied it, section 4.3). A recorded edge whose package or target is not in the lock, or is locked at another revision, is `SFC-WORLD-012` (section 14.6). A lock is **fail closed**: a recorded edge that matches no dependency declared by the locked package (a forged or inconsistent lock), and a recorded optional edge whose locked target does not satisfy the declared range, are each `SFC-DEP-012` (error, approved by the Owner), and the lock is unusable. `SFC-DEP-002` is not used for this: its documented meaning is a resolution finding, no installed revision satisfies a constraint (section 4.3), and `SFC-WORLD-012` covers only a lock that is not closed. **A recorded optional dependency is required for that locked state:** once an optional dependency is recorded in the lock, its target is a locked package like any other, so removing it fails with `SFC-DEP-008` naming the package and its locked revision, with no resolver and no substitute, even when another revision of the target is installed. Only an optional dependency that is not recorded stays outside the locked state.

**Owner decision 3 of round 2 (closure-scoped creation).** `ContentLockFactory.Create(validator, installed, request)` takes the case roots as a `ContentLockRequest`: the active mystery, its package, the campaign package (optionally an exact campaign revision and an exact mystery revision) and any further explicitly selected roots. It selects the campaign revision (the exact one, or the highest installed), the revisions of the mystery package that the campaign entry supports, resolves the closure of the roots by section 4.3 over exactly these candidates, records the exact revisions and the applied edges, and validates **exactly the selected closure** with `ValidateLocked`, so creation and later use apply the same checks with the same isolation. Unrelated installed content never prevents a lock: an invalid package, one that does not load, a revision installed twice with different digests or an oscillating pair that is not part of the closure. Anything relevant does: a closure package that does not load (also a newer revision of a closure package that might have been chosen), a missing root or campaign, a campaign without an entry for the mystery, a resolution error of the closure including one that does not stabilise (`SFC-DEP-003`), a closure package installed twice, and any error of the locked validation, including an invalid active mystery. The factory never reads the candidates of a global validation and never creates a lock from an unsuccessful resolution. Global validation is unchanged.

**Owner decision 4 of round 2 (the active mystery and the temporal policy).** The active mystery is part of the lock and is validated (section 8.4a). Creation records the policy version and the TZDB version of the running implementation. `ValidateLocked` rejects a lock whose `temporal_policy` or `tzdb` differs from the running ones with `SFC-DEP-011` and reads it under no other policy (no silent fallback). Supporting older policies belongs to the save migration (task 4.2).

`ContentValidator.ValidateLocked(lock, installed)` validates **exactly** the installed copies of the locked revisions as the set (all or nothing applies to that set, contracts 6), with the recorded edges and the campaign checks of one locked case: a locked revision that is not installed is `SFC-DEP-008` and is never replaced, an installed copy with another digest is `SFC-DEP-007`, a locked revision that is installed but does not load reports its own errors, and installed content outside the lock never adds a finding. A usable locked set opens as an `IContentResolver` (packages as installed, merged definitions in the order of the recorded edges, archive set and a `WorldView` built by `WorldView.Build` from the lock and its recorded edges, with no second availability path). Installed corrections of a locked mystery are reported as `SFC-HIST-007` in `LockedContentResult.CorrectionNotices` and never change the lock: a newer revision of the same package that declares itself compatible with the locked revision (`backward_compatible_since` not above it) and defines the same mystery with another deadline. `CampaignAdoption.Evaluate` implements the decision rule of section 8.7 (the context check of rule 1, the candidate checks of rule 2, `SFC-HIST-009` with the cause of rule 5 and the highest-first choice of rule 6). The transition that records the result is task 4.17.

---

## 5. Canonical JSON form (R18.5)

**Decided (OD-05):** UTF-8 JSON is the canonical structured format. The round-trip property is semantic equivalence: parsing the canonical print of a valid definition yields an equivalent definition (Property 4). The canonical *byte* form below makes files reviewable and hashable.

### 5.1 Parsing (accepted input)

- UTF-8, **no BOM**. A BOM or invalid UTF-8 is rejected (`SFC-FILE-001`).
- RFC 8259 JSON only. No comments, no trailing commas, no single quotes, no NaN or Infinity.
- **Duplicate object member names are rejected** (`SFC-FILE-003`), also when the parser would otherwise keep one of them.
- **Strings** must be valid Unicode (no lone surrogates, no U+FFFE or U+FFFF) and in **NFC** (`SFC-FILE-006`). Property names follow the same rule. Non-NFC text is rejected and never silently normalised, so a hash never differs from what the author wrote.
- **Numbers (Owner clarification B, 2026-12-22).** Fractional numbers are **not** prohibited globally. **Each schema field decides** whether it holds an integer or a decimal value, and a field is integer-only unless its schema declares it a decimal. The reader enforces the token form itself, because JSON Schema `type: integer` also accepts `1.0` (verified on JsonSchema.Net, section 6).
  - **Integers.** `-?(0|[1-9][0-9]*)`, absolute value at most 2^53 − 1 (9007199254740991), no fraction, no exponent, no `-0`. The 2^53 limit is **kept**: it keeps every value exact in tools that read JSON numbers as IEEE doubles, and no content value needs more (exact times are strings, section 7.4, and the generated-identity counter lives in the save, not in content JSON). **Authoritative values are always integers and can never be declared decimal:** clock values and durations (milliseconds, minutes), counters, revisions, `schema_version`, capability versions, array positions and sizes.
  - **Decimals.** A field is a decimal only if its schema says `"x-sf-type": "decimal"` with `"x-sf-scale": s` (maximum number of fractional digits, integer 1 to 9) and optionally `minimum` and `maximum`. Fixed-point integers (millimetres, basis points) remain the preferred choice where a unit exists. Rules:
    1. **Input grammar:** `-?(0|[1-9][0-9]*)(\.[0-9]+)?`. No exponent (`1e2` is rejected), no `+`, no leading zeros, no `.5`, no `5.`, and no negative zero (`-0`, `-0.0`). The integer part is at most 2^53 − 1. The **effective scale** of a token is the number of its fractional digits after trailing zeros are removed (`1.5`, `1.50` and `1.5000` have effective scale 1, `2.000` and `2` have effective scale 0). A decimal field accepts a token whose effective scale is **at most** `x-sf-scale`, so for scale 1 the tokens `1.5`, `1.50` and `1.5000` are equal and print as `1.5`, while `1.51` and `1.510` are rejected: a value is **never rounded**. Zeros that do not raise the effective scale are accepted (Owner decision, 2026-12-29, resolving the tension between this point and point 2: the zeros do not change the value). The input limits are unchanged: at most 9 fractional digits in any token and the integer part limit above (a longer token is `SFC-SCHEMA-010`), and the size limits of the bounded parsing table. **Integer fields are unchanged and strict:** a fraction of any kind (`1.0`, `1.00`, `2.000`) is rejected for a field that is not declared decimal. Violations are `SFC-SCHEMA-010`.
    2. **Parsing and comparison use `System.Decimal`, never `double` or `float`.** The reader takes the raw token text and converts it with `decimal.Parse` under `CultureInfo.InvariantCulture`. Two decimals are equal if and only if their `System.Decimal` values compare equal (`1.5`, `1.50` and `1.500` are equal). Trailing zeros on input that do not raise the effective scale (point 1) are accepted and reported by the format check (section 5.3), because they do not change the value.
    3. **Canonical print:** the shortest form that preserves the value: invariant culture, `.` as separator, no exponent, no `+`, no trailing zeros, no trailing decimal point, a digit before the point (`0.5`), and **integer values print without a fraction** (`2.0` prints `2`). Zero prints `0`, never `-0`. The printer strips trailing zeros itself, because `System.Decimal` keeps its scale (`1.50m`).
    4. **Round trip (Property 4):** the printed text is a pure function of the decimal's value. So `parse(print(d))` equals `d` exactly, and `print(parse(print(d)))` equals `print(d)` byte for byte. Generators for Property 4 draw a decimal as (integer mantissa, scale 0 to 9), never as a double.
    5. A schema-lint rule rejects a schema that declares `x-sf-type: decimal` together with `integer`-only types such as `revision` or `instant`, and a decimal field without `x-sf-scale`.
- **No `null`** (section 3.2).
- **Bounded parsing (R21.7).** All of these limits are **provisional** and checked before the content is used. Exceeding one is `SFC-FILE-004` and names the limit:

| Limit | Initial value |
| --- | --- |
| JSON document size | 4 MiB |
| Text resource size | 1 MiB |
| Nesting depth | 32 |
| Inline string length | 64 KiB (text field), 4 KiB (any other string) |
| Property name length | 64 |
| Members per object | 1,024 |
| Elements per array | 10,000 |
| Definitions per document | 10,000 |
| Files per package | 20,000 |
| Path length / segment length | 240 / 64 |

### 5.2 Canonical print

1. UTF-8 without BOM, LF line endings, exactly one final LF.
2. Two-space indentation. One member or element per line. Empty `{}` and `[]` stay on one line. `"name": value` with exactly one space after the colon and none before.
3. **Object members sorted by name**, ordinal comparison of the UTF-8 bytes. Member order is never significant to meaning.
4. **Arrays keep their order.** The schema marks each array `"x-sf-array": "ordered"` (order is meaning, for example the campaign `entries`) or `"set"` (order is not meaning). The printer sorts `set` arrays by a key that the schema names (the `id`, `path` or `package` member, or the string itself). A loader never relies on the order of a `set` array (Property 5).
5. **Strings:** escape only `"` as `\"`, `\` as `\\` and U+0000 to U+001F as `\b \t \n \f \r` where a short form exists, otherwise `\u00xx` with lowercase hex. Everything else, including `å ä ö`, U+007F and U+2028, is written literally. Never `\/`.
6. **Numbers** as defined in section 5.1: integers as plain digits, decimals in the canonical decimal form above. Booleans `true` and `false`.
7. **Time values** print in the canonical forms of section 7.4. **Exact times** (every schema-identified exact time value, section 7.4) print as Stockholm local time with its offset, never `Z`. The canonicaliser implements this since task 2.14 (Owner decision, 2026-12-29, section 7.4; implementation notes there). Property 4 compares exact times by instant and, since 2.14, also checks that equivalent spellings print to the same bytes.

### 5.3 Format check

A validator mode reports a file that is valid but not byte-identical to its canonical print (`SFC-FILE-007`): a warning in the `Development` profile, an error in the `Release` profile (the packaging tool canonicalises before hashing). A formatting command (authoring tool, later) rewrites a file to canonical form. `.gitattributes` keeps LF in the repository (`* text=auto`), which is consistent.

### 5.4 Round-trip obligations (Property 4, task 2.11)

For every valid definition d: `parse(print(d))` equals d under semantic equality (member order ignored, `set` arrays compared as sets, time values compared by kind and instant, authored precision preserved). `print(parse(print(d)))` equals `print(d)` byte for byte. The generated inputs include Swedish letters, quotes, backslashes, control characters, empty containers, maximum depth, all time-value kinds, and decimals drawn as (mantissa, scale) including trailing-zero spellings (also zeros beyond `x-sf-scale`, up to nine fractional digits), zero and the largest allowed magnitude. A value of scale at most `x-sf-scale` with any extra trailing zeros is accepted and prints canonically, and a value whose effective scale is above `x-sf-scale` is rejected without rounding.

---

## 6. Schema dialect and layering

- **Dialect (decided [Q7], Owner 2026-12-22):** JSON Schema **draft 2020-12** (`"$schema": "https://json-schema.org/draft/2020-12/schema"`). Schemas use `$id` URNs of the form `urn:stadensfall:content:v1:<name>`. Every object schema sets `"additionalProperties": false` (or `unevaluatedProperties: false` where composition needs it).
- **Portable subset.** Schema documents use only: `type`, `properties`, `required`, `additionalProperties`, `enum`, `const`, `pattern`, `minimum`, `maximum`, `minLength`, `maxLength`, `items`, `prefixItems`, `minItems`, `maxItems`, `uniqueItems`, `oneOf`, `$ref` and `$defs`, plus the custom annotations `x-sf-ref` (allowed target kinds), `x-sf-array` (`ordered` or `set`, with a sort key), `x-sf-type` (`identifier`, `generated_identifier`, `instant`, `time_value`, `time_bound`, `text_ref`, `resource_path`, `revision`, `decimal` with `x-sf-scale`, section 5.1). Custom annotations carry no validation power by themselves. The semantic layers implement them.
- **JSON Schema is the schema layer only.** Identifier existence, kinds, dependencies, time-zone consistency, chronology and history are checked by semantic validators on top, as pure functions over the content graph (design section 13). Schema validation alone never establishes that an investigation is solvable (CF §14.1).
- **Library (decided [Q7], Owner 2026-12-22).** Runtime schema validation uses an **established .NET JSON Schema library that supports draft 2020-12** (the library is selected at task 2.8, see the Owner decision of 2026-12-22 below; JsonSchema.Net was the example named in Q7). The project does **not** write a general-purpose JSON Schema validator. `System.Text.Json` (in the .NET base library) remains the parser and printer, and the reader of section 5 runs first (duplicate members, NFC, limits, number tokens), so the library only ever sees already-checked documents.
  - **Version and licence (historical finding, verified 2026-12-22, task 2.1).** Latest stable on nuget.org is **JsonSchema.Net 9.7.3**, with target frameworks net8.0, net9.0, net10.0, net11.0 and netstandard2.0, so it runs on this project's net10.0. It depends on JsonPointer.Net 7.1.1, which depends on Json.More.Net 3.1.1 and Humanizer.Core 3.0.10. **Licence finding for Owner awareness:** the source code is MIT, but the NuGet binary of 9.x ships under the *Open Source Maintenance Fee Agreement* (file `OSMFEULA.txt`, not an MIT expression). That agreement charges a maintenance fee only to users with revenue-generating activity and annual gross revenue of at least US$10,000, and states that it is not a licence fee and that self-compiled binaries or the MIT source remain free. JsonPointer.Net 7.1.1 and Json.More.Net 3.1.1 carry the same agreement, Humanizer.Core is MIT. The last release with a plain MIT expression is JsonSchema.Net 8.0.5 (JsonPointer.Net 6.0.1, Json.More.Net 2.2.0, all MIT). Details are in [Dependency Register](dependency-register.md). (The text above is the task 2.1 finding, kept as historical evidence. The decision it asked for is made below.)
  - **Owner decision, 2026-12-22: option C is the preferred direction, library selection is evaluated first at task 2.8.**
    1. **Candidate C (preferred): `Corvus.Text.Json.Validator`.** It appears to support Draft 2020-12 runtime validation under Apache-2.0. Version, licence and dependencies are **unverified** and are checked at task 2.8. At task 2.8 the evaluation verifies: (a) functionality against the portable subset above, (b) diagnostics (instance location and failing keyword, mapping to `subject.pointer` and the message of section 9), (c) .NET 10 compatibility, (d) offline schema resolution (embedded schemas, no network fetch of `$ref` or `$schema`), (e) security (bounded evaluation, regular-expression timeouts and ReDoS exposure, no remote references), and (f) the licences of direct and transitive dependencies. If it satisfies these requirements it is used behind the schema-validation abstraction below.
    2. **Fallback B: JsonSchema.Net 8.0.5** with JsonPointer.Net 6.0.1, Json.More.Net 2.2.0 and Humanizer.Core, including transitive dependencies, evaluated by the same checks if C does not satisfy them. Behaviour of 8.0.5 was not probed at task 2.1.
    3. **Not approved:** the maintenance-fee-licensed releases (JsonSchema.Net 9.x, JsonPointer.Net 7.x, Json.More.Net 3.x). They need a separate Owner decision before any use. Option A (accept 9.7.3) is therefore not adopted.
    4. The evaluation and the selected library are recorded in the [Dependency Register](dependency-register.md) **before** the dependency is added. The library evaluation is a prerequisite of task 2.8.
  - **Pinning.** The exact version goes into `Directory.Packages.props` and the lock files, with no floating range, by task 2.8 only. Nothing is added by task 2.1 or by this amendment.
  - **Required behaviour (historical probe result on JsonSchema.Net 9.7.3, a version that is not approved, Windows, task 2.1; it documents the behaviour the selected library must also show).** Draft 2020-12 with `additionalProperties: false`, `required`, `enum`, `pattern`, `$ref` to `$defs`, `uniqueItems`, `prefixItems`, `oneOf` and `maximum` evaluate correctly. An unknown keyword such as `x-sf-ref` is tolerated and does not fail validation. A failing instance yields the instance location (JSON Pointer such as `/rooms/1`), the evaluation path and the failing keyword, which map to `subject.pointer` and the message of section 9. The probe also showed `type: integer` accepting `1.0`, which is why the reader enforces number tokens (section 5.1). Task 2.8 repeats these checks as automated tests against the selected library over the portable subset above and adds the cases that the probe did not cover (embedding the schema as an assembly resource, no network or file `$ref` resolution, deterministic error order, limits).
  - **Selection result (task 2.8, 2026-12-27).** Option C was evaluated and selected: **Corvus.Text.Json.Validator 5.8.18** (Apache-2.0), behind `ISchemaValidator` in `StadensFall.Content`, with run-time code generation disabled and no external resolution. Evidence and findings (the `required` pointer quirk, the global schema cache, `type: integer` accepting `1.0`) are in the [Dependency Register](dependency-register.md) section 2.2. The portable-subset behaviour tests are `tests/StadensFall.Content.Tests/SchemaLayerTests.cs`. Two clarifications recorded at the same time, for Owner confirmation: rule 7 of section 1 also rejects characters that are invalid in Windows file names (`< > : " | ? *`) in every path segment, and the definition-file envelope schema accepts a `gen:` identity so that it is reported as `SFC-REF-006` rather than as a schema error.
  - **Validation boundary.** The schema layer only checks shape. **Semantic validation stays separate** and is implemented by this project: identifier existence and kind (`x-sf-ref`), array order semantics (`x-sf-array`), time values, offsets, chronology, dependency and history checks, and decimal and integer token rules. The library is used behind a small project interface, so a schema failure becomes an `SFC-SCHEMA-001` diagnostic and the dependency can be replaced without touching the semantic validators.
- **Layers (R21.3).** Diagnostic layers, in reporting order: `FILE` (file and package), `SCHEMA`, `REF` (reference), `DEP` (dependency), `HIST` (historical, including chronology), `SCEN` (scenario), `WORLD` (realised world), `SAVE` (save and load compatibility). M01 implements FILE, SCHEMA, REF, DEP, HIST and an initial SCEN (task 2.9). Execution order may differ from the reporting order (manifest-level dependency resolution runs before reference resolution because references resolve inside the dependency closure). A failure in a layer suppresses only the later checks that need its output, so independent problems are still reported.
- **Candidate content and usable content (Owner decision 1 of task 2.15, Property 29).** Reporting and use are different. The validator keeps what the loader parsed as **candidates** (`ContentValidationResult.Candidates`): inert data, never executed, kept so that diagnostics and tools can show it next to the findings. A candidate is not world content, even when the result has no errors. The **usable packages** (`ContentValidationResult.UsablePackages`) are the only content that the game may use or that may take part in content resolution (IContentResolver, world view inputs, Content_Lock creation). The rule is **all or nothing and fails closed**: the usable set is the chosen revision of every installed package, in dependency order, if and only if the validation of the whole installed set produced no diagnostic of severity `Error`, no revision is installed more than once and the chosen set equals the resolution. Otherwise it is empty. So a package with an error, a package whose dependency closure contains one, a revision installed twice (identical copies `SFC-REF-004`, different digests `SFC-DEP-007`), an error that is not attributed to a package, and an error whose siblings were dropped by the per-code cap (section 9.3, a retained error of the code remains) never yield usable content, with no per-package attribution to get wrong. Warnings and information do not block. A finer rule (exclude only the invalid packages and the packages that depend on them) is possible later but needs a decision about whether a partial world is ever acceptable. Ordinary narrative text that merely resembles code is not rejected: it is valid data, in the usable set when the content validates. Content is never executed, in either set.

---

## 7. Time contract (OD-15)

### 7.1 Decided policy

1. **Calendar:** proleptic Gregorian.
2. **Civil time zone:** `Europe/Stockholm` for the whole game, independent of the player's machine settings, region and language.
3. **Internal clock:** integer absolute world time with **millisecond** precision.
4. **Authored precision is separate from clock precision.** Exact timestamps, date-only information, approximate times and uncertain intervals are distinct kinds. Unknown and approximate information is preserved and never turned into an invented exact timestamp.
5. **Exact authored timestamps** use ISO 8601 with unambiguous offset handling: an explicit offset or `Z` is always required (Q3).
6. **Historical conversions are deterministic and identical on every supported platform.** The zone rules are those of one **pinned TZDB version** delivered through **NodaTime** behind an engine-owned port (Q1, section 7.3). Historical daylight saving time of that TZDB version is honoured, not ignored (Q2).
7. **Validity intervals are half-open `[start, end)`.**
8. **Two distinct ranges (Q8):** a *playable* range for the world clock, case windows and `WorldInstant` during play, and a wider *historical* range for dates inside historical information (section 7.3.3).

**Owner resolutions of 2026-12-22 (recorded faithfully):** Q1 NodaTime with a pinned TZDB version behind an appropriate abstraction. Q2 use the historical rules of the selected TZDB version, and remove the fixed UTC+01:00 before 1980 policy. Q3 offsets always required, nonexistent local times rejected, ambiguous local times require disambiguation. Q8 1900 to 2199 as the initial playable world-clock range, without imposing it on historical domain information.

### 7.2 WorldInstant

- `WorldInstant` is a signed 64-bit integer count of **milliseconds** since **1970-01-01T00:00:00.000Z** (Unix epoch, UTC). The design sketch names the member `Milliseconds` (Owner decision OD-15, 2026-12-22, aligned in design section 3). The implementation may choose a longer unit-explicit name (for example `UnixMilliseconds`), but never `Ticks`, so a tick is never mistaken for a .NET tick (100 ns). The unit is fixed at 1 ms.
- Range of the 64-bit value is about ±292 million years. The **playable range** (section 7.3.3) is far smaller. All instant arithmetic is **checked**: overflow is an error and never wraps. Subtraction of two instants and addition of a duration use `long` milliseconds. Fractional clock rates are rational (integer numerator and denominator) with a stated rounding rule defined by the World_Clock task (OD-14), so hardware speed and floating point never influence game time.
- A negative value is valid (instants before 1970).
- The type has no implicit relation to the machine clock. `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now` and `Stopwatch` are not game time sources. The World_Clock takes an injected source (design section 3, rule 1).
- `WorldInstant` is an engine type. **No NodaTime type appears in the public domain model of Core or Application** (section 7.3.1).
- **Minimal types exist since task 2.3.** `StadensFall.Core.Time.WorldInstant(long Milliseconds)` and `TimeKnown(WorldInstant Earliest, WorldInstant Latest)` are in Core exactly as in the design sketch, so the information layers can carry time. They had no civil, zone or arithmetic logic and no interval invariant. **Task 2.4 extended them without changing their shape** (section 7.3.4): `WorldInstant` has the playable-range constants and checked arithmetic methods, `TimeKnown` has the factories `Create` / `TryCreate` / `Exact` and the methods `IsValid()` / `IsExact()` / `Contains` (methods, not properties, so the positional record still has exactly the two properties `Earliest` and `Latest`).

### 7.3 Civil calendar and zone rules

#### 7.3.1 Zone data source and the civil-time port (decided [Q1], Owner 2026-12-22)

- **Library.** **NodaTime 3.3.7** (latest stable on nuget.org at 2026-12-22, licence Apache-2.0 by the package's licence expression, target frameworks net8.0 and netstandard2.0, one dependency on netstandard2.0 only). Its embedded tz database is **TZDB 2026f** (`DateTimeZoneProviders.Tzdb.VersionId` returned `TZDB: 2026f (mapping: 49)`, `TzdbDateTimeZoneSource.Default.TzdbVersion` returned `2026f`). The NodaTime package version fixes the TZDB version, so the pin is the exact package version, a lock file entry, and a test that asserts the TZDB version string. The package is added by task 2.4, not by task 2.1. See [Dependency Register](dependency-register.md).
- **Port.** The engine owns an interface, for example `ICivilTimeRules`, **defined in Core** because Core's time types need civil conversions (a `date` form needs the start of the local day, section 7.5) and Core may not depend on Application. Its signature uses only engine types: `WorldInstant`, `CivilDate` and `CivilDateTime` (year, month, day, hour, minute, second, millisecond, no zone) and a UTC offset in whole seconds. Operations: `OffsetAt(instant)`, `ResolveLocal(civil date-time)` returning Unique, Ambiguous or Nonexistent (section 7.8), `StartOfDay(civil date)`, `PolicyVersion` and `TzdbVersion`. A pure-managed fake or a golden-table implementation can satisfy it in tests.
- **Adapter.** The NodaTime-backed implementation lives in one small infrastructure project, proposed name **`StadensFall.Time`** (design layering rule 2: infrastructure implements interfaces that Core and Application define). It references Core and NodaTime and nothing else of the game. Composition roots (the Godot host, the tools and test projects) reference it and inject it. **Core, Application, Content and Generation never reference NodaTime.** The architecture tests of task 2.4 therefore add `NodaTime` to the forbidden assembly prefixes of Core and Application (`tests/StadensFall.Core.Tests/ArchitectureTests.cs`, same single source of truth) and add a test that no assembly except `StadensFall.Time` references `NodaTime`. The existing rule that Core must not reference Application is unchanged. The project name and the exact interface are confirmed by task 2.4 and recorded here.
- **Only the pinned provider.** The adapter uses `DateTimeZoneProviders.Tzdb` (embedded data). It never uses `DateTimeZoneProviders.Bcl`, `TimeZoneInfo`, `DateTimeZone.Local` or the system clock, and parses and formats with invariant patterns. Core, Application and the content pipeline never call `TimeZoneInfo`, `TimeZoneInfo.Local`, `DateTime.Local` or `CultureInfo.CurrentCulture` (architecture test at 2.4).
- **Cross-platform behaviour (expected, not yet verified).** NodaTime keeps its tz data in an embedded assembly resource (`NodaTime.TimeZones.Tzdb.nzd`, present in the assembly manifest on the Windows probe) and does not read the operating system's zone database when the TZDB provider is used. The results are therefore expected to be identical on Windows and Linux. **This has not been verified on Linux at task 2.1** (no SDK was installed there). Cross-platform verification is an **acceptance criterion of task 2.4**: one golden table of Europe/Stockholm instants and local forms, run by the same tests locally on Windows and in CI on ubuntu-24.04, must produce identical results.
- **Changing the TZDB version.** Updating NodaTime changes the embedded TZDB. A new TZDB version may change the result of the golden table (for example when the EU changes its summer-time rule, which would alter the extrapolated future of the playable range). It is therefore a **new temporal policy version** with Owner approval, and the engine must keep the data of every policy version that a supported save or backup records (the NodaTime source can be built from a stored `.nzd` stream). The retention mechanics are decided at M03-W01 and M12. Until then policy version 1 and TZDB 2026f are the only ones.
- **Retention and unavailable data (Owner decision, 2026-12-22).** The concrete retention and resolution mechanism for old time-zone databases is defined at **M03-W01**, and the release retention policy is finalised **before M12**. The temporal-policy version and the TZDB version are already recorded in the Content_Lock (section 4.6). **An unavailable historical TZDB version is never silently replaced with a different one.** If a save or case records a policy and TZDB version whose data is not available, the loader reports a diagnostic (a `SFC-SAVE-*` or `SFC-DEP-*` code, assigned in section 9 when the mechanism is defined at M03-W01) and the save or case is reported as **not loadable**. It is not reinterpreted under another version.
- **Pinned data source (Owner decision, 2026-12-22).** The IANA release used (data version) is pinned and recorded alongside the NodaTime version in the [Dependency Register](dependency-register.md). If the data source changes (for example from the embedded TZDB to a separately built data file, section 7.3.2), the temporal-policy identity changes (section 7.3.3).

#### 7.3.2 Historical rules (decided [Q2], Owner 2026-12-22)

- **The historical zone rules of the pinned TZDB version are used.** The earlier proposal "fixed UTC+01:00 before 1980" is **removed**. Historical daylight saving time is not ignored.
- **Known IANA fact, confirmed by probe.** From tzdb release 2022b `Europe/Stockholm` is a link to `Europe/Berlin` in the default build. NodaTime's embedded data follows this: `TzdbDateTimeZoneSource.Default.CanonicalIdMap["Europe/Stockholm"]` is `Europe/Berlin`, and Stockholm and Berlin gave identical offsets at every probed instant of 1900 to 1960.
- **History: what the unmodified embedded NodaTime data (TZDB 2026f, NodaTime 3.3.7, Stockholm = Berlin) gave for Europe/Stockholm** (probe on Windows, 2026-12-22, instants at 00:00Z of the date). This is the withdrawn Berlin result, kept as evidence. It is **not** the current Stockholm behaviour: the pinned Stockholm-2 data of section 7.3.4 replaced it (task 2.4, `SwedishHistoryTests`). The last column gives the Stockholm-2 offset at the same instant.

| Instant | Offset (withdrawn Berlin data) | Zone interval name (Berlin data) | Offset under Stockholm-2 (current) |
| --- | --- | --- | --- |
| 1900-01-01 | +01:00 | CET (since 1893-03-31T23:06:32Z) | +01:00 |
| 1916-06-01 | +02:00 | CEST (1916-04-30T22:00:00Z to 1916-09-30T23:00:00Z) | +02:00 (CEST from 1916-05-14T22:00Z to 1916-09-30T23:00Z) |
| 1950-06-01 | +01:00 | CET | +01:00 |
| 1979-06-01 | +01:00 | CET (1949-10-02T01:00:00Z to 1980-04-06T01:00:00Z) | +01:00 |
| 1980-06-01 | +02:00 | CEST (from 1980-04-06T01:00:00Z) | +02:00 (CEST from 1980-04-06T01:00Z) |

  Further probe points of the withdrawn Berlin data: 1917-06-01 and 1943-06-01 gave +02:00, and 1945-06-01 gave **+03:00** (Berlin's Soviet-zone time, never Swedish). Under Stockholm-2 all three give **+01:00**, so `+03:00` is an invalid offset for Stockholm in 1945 (`SFC-SCHEMA-007`, tested in `SwedishHistoryTests.A_summer_offset_in_a_year_without_summer_time_is_rejected`). Before 1893-03-31T23:06:32Z the Berlin zone was local mean time (+00:53:28 in 1850 and 1880); Stockholm-2 has +01:12:12 until 1878-12-31T22:47:48Z (section 7.3.4).
- **Owner decision, 2026-12-22: the Stockholm = Berlin result is a defect to be resolved at task 2.4, not an accepted limitation.** Using Berlin's historical offsets for Sweden between 1916 and 1980 is **not** the intended behaviour. NodaTime stays the library. Task 2.4 resolves the defect as follows:
  1. **Investigate first** a pinned and reproducible TZDB-based solution that uses the historical Swedish zone data of the IANA `backzone` file, for example a NodaTime-compatible time-zone data file built from a pinned IANA release including `backzone` and loaded through the NodaTime TZDB source API. This is **an option to evaluate**. It is not asserted to work, and whether NodaTime's tooling can build such a file and load it deterministically on Windows and Linux is established at task 2.4. A pinned TZDB-based source is preferred over independently maintaining historical rules.
  2. **Fallback**, only if the supplementary data cannot reasonably be integrated: a small, source-verified historical correction for Sweden behind the existing civil-time port, presented to the Owner for review before it is adopted.
  3. **(Resolved by step 1 at task 2.4, section 7.3.4, pending Owner review.) Until task 2.4 resolves it, no content may rely on pre-1980 Stockholm offsets.** Authors use date-level forms for that period (the golden table below pins only what the current data does).
  4. **Swedish historical reference tests** are part of task 2.4: reference instants for 1900 to 1980, including the 1916 summer time and the years without summer time, with values sourced from the pinned IANA `backzone` data and cited, plus the modern golden table (section 7.9), identical on Windows and Linux CI.
  5. The IANA release (data version) used is pinned and recorded with the NodaTime version, and the temporal-policy identity changes if the data source changes (section 7.3.3).
- **Defect description (task 2.1 finding, kept as evidence; the acceptance wording of the original text is withdrawn).** The embedded history of Europe/Stockholm is **Germany's** history. To our knowledge of the IANA `backzone` data, Sweden's actual history from 1900 to 1979 differs: Sweden used summer time only in 1916 (with other start and end dates than Germany), and not in 1917, 1918 or 1940 to 1949, and never the German double summer time of 1945 (+03:00). Sweden's pre-1900 local mean time also differs from Berlin's. So authored exact times in 1900 to 1979 may carry a summer-time offset that Sweden did not have, and 1900-01-01 to 1979-12-31 civil times are only as accurate as Berlin's. From 1980 on, Sweden and the TZDB agree (EU rules). This was not checked against the `backzone` file in this task. Consequences: (a) the result is a defect to resolve at task 2.4, not accepted (decision above), (b) the probe table above pins what the unmodified embedded data does, not what Sweden did, and must not be copied into the task 2.4 golden table for 1900 to 1980, (c) until 2.4 resolves it, authors use date-level forms for that period, and (d) the corrected data is a new temporal-policy version (section 7.3.3).

#### 7.3.3 Ranges (decided [Q8], Owner 2026-12-22; historical details provisional)

- **Playable range (decided):** the initial supported range of the **world clock, case windows and `WorldInstant` during play** is **1900-01-01T00:00:00.000+01:00** (instant −2,208,992,400,000) **to 2199-12-31T23:59:59.999+01:00** (instant 7,258,114,799,999). Both instants were confirmed by the NodaTime probe. A playable `instant` outside the range is `SFC-SCHEMA-006`. The tests at task 2.4 assert these two instants and the offsets on both sides (+01:00 at both edges). The range is initial, and widening it is additive.
- **Historical range (Owner decision, 2026-12-22; exact representation type chosen at task 2.4).** The playable range 1900 to 2199 is unchanged and is **not** imposed on historical domain information. Birth dates, construction dates, historical documents, gravestones and other records must be able to say that something happened before 1900 **without inventing a precise timestamp**:
  - **No general lower bound of 1600.** The earlier proposal of 1600-01-01 is withdrawn. The forms `date`, `month` and `year` (section 7.4) are proleptic Gregorian calendar values and support the **practical range of the selected Gregorian date representation**. The design uses an engine-owned `CivilDate` (section 7.3.1) whose supported range is **proleptic Gregorian years 1 to 9999**, the range of .NET `DateOnly` (NodaTime's `LocalDate` supports a wider range, years -9998 to 9999, and the engine type does not expose it). Exact bounds of the representation: 0001-01-01 to 9999-12-31. The lower bound of authored `date`, `month` and `year` values is that representation's lower bound. The upper bound of authored values stays 2199-12-31 (unchanged, next bullet). A date below the lower bound is `SFC-SCHEMA-006`. The representation type, and with it these exact bounds, is **chosen at task 2.4** and recorded here then. The calendar is always proleptic Gregorian. Dates in sources that used the Julian or the Swedish calendar (Sweden changed to Gregorian in 1753) are converted by the author, or recorded as approximate or date-only with a source note, and the contract carries no calendar tag in syntax version 1.
  - **Exact historical instants before 1900-01-01T00:00:00+01:00 are not required at this stage** and stay disallowed for now (`exact`, `approx` and `between` are rejected there, `SFC-SCHEMA-006`). This is a statement about the current stage, not a permanent rule: it can be revisited when the Swedish historical zone data of section 7.3.2 is integrated and content needs it. Before 1900 the forms are `date`, `month`, `year` and `Unknown` (`Known<T>`).
  - Where a `TimeKnown` range must be computed for such a form (section 7.5), the civil day boundaries before 1900-01-01 use the **fixed offset +01:00 as a stated convention**, not as a claim about history. The ranges stay honest because they are as wide as the authored precision.
  - Dates after 2199-12-31 are not supported (`SFC-SCHEMA-006`).
- **Frozen policy (superseded by Stockholm-2 at task 2.4, see section 7.3.4; the text below is the provisional Stockholm-1 identity that was never implemented).** The temporal policy is named **Stockholm-1**, integer **version 1**, and means: Europe/Stockholm rules of TZDB 2026f via NodaTime 3.3.7 as embedded, with the ranges above. **Owner decision, 2026-12-22:** because the embedded Stockholm = Berlin result is a defect (section 7.3.2), Stockholm-1 is a provisional identity. If task 2.4 changes the data source (supplementary `backzone` data, or a Swedish correction), the temporal-policy identity and version change, and the IANA release used is pinned and recorded with the NodaTime version. A policy version never changes the result for any instant of its supported range once released. A later change (a new TZDB version, a different data source, or the correction of the defect) creates a new policy version with Owner approval, recorded in the Content_Lock and the save (section 4.6). Instants stored in saves are absolute and therefore unaffected by civil rule changes.

#### 7.3.4 Task 2.4 outcome (implemented; Owner review pending)

**Date representation and exact bounds (decided here, section 7.3.3 reserved the choice for 2.4).** `StadensFall.Core.Time.CivilDate` is an engine-owned value type that wraps .NET `DateOnly` (proleptic Gregorian, no time zone, no culture). **Bounds: 0001-01-01 to 9999-12-31** (`CivilDate.MinValue`, `CivilDate.MaxValue`). The default value is 0001-01-01. Day numbers are days since 1970-01-01 (0001-01-01 is -719,162, 9999-12-31 is 2,932,896). `CivilDate` prints as invariant `yyyy-MM-dd`. A year, month or day outside the calendar or the bounds is not representable (`TryCreate` returns false). The **authored** forms are narrower on the upper side only: `date`, `month` and `year` accept 0001-01-01 up to 2199-12-31 (`AuthoredTime.LatestDate`, `LatestYear`), and anything else is `AuthoredTimeError.OutOfDateRange` (diagnostic `SFC-SCHEMA-006`, mapped at tasks 2.8 and 2.9). The lower bound of authored values is therefore the representation's: year 1. `CivilDateTime` (date plus millisecond of day, hour 0 to 23, no leap second, no zone) and `UtcOffset` (whole seconds, strictly between -24 h and +24 h) are the other civil value types.

**Port (confirmed).** `StadensFall.Core.Time.ICivilTimeRules`, engine types only:

| Member | Meaning |
| --- | --- |
| `PolicyName`, `PolicyVersion` | `Stockholm-2`, `2` (section 7.9) |
| `TzdbVersion` | `2026f` (IANA release) |
| `DataIdentity` | text with release, supplementary data, NodaTime version and the SHA-256 of the data file |
| `OffsetAt(WorldInstant)` | offset in force; a transition instant belongs to the new offset |
| `ResolveLocal(CivilDateTime)` | `LocalTimeMapping.Unique`, `.Ambiguous` (earlier instant first, the one with the larger offset) or `.Nonexistent` (transition instant, offset before, offset after) |
| `StartOfDay(CivilDate)` | first instant of the civil day (section 7.5); before 1900-01-01 the fixed +01:00 convention |

Derived in Core without zone logic (`CivilTimeRulesExtensions`): `ToLocal(instant)` and `ResolveExact(local, numericOffset)`, which computes `local - offset`, requires `OffsetAt(result) == offset`, and otherwise returns `NonexistentLocalTime` (`SFC-SCHEMA-008`) or `OffsetMismatch` with the valid offsets (`SFC-SCHEMA-007`); an ambiguous local time is disambiguated by the offset alone. An authored `Z` needs no rules (`CivilDateTime.AsUtcInstant()`): `Z` is never compared with Stockholm's offset, and `+00:00` is an ordinary numeric offset that Stockholm never has. The authored forms are `AuthoredTime` (`ExactTime`, `DayTime`, `MonthTime`, `YearTime`, `ApproximateTime`, `IntervalTime`), each with `Precision` and `ToTimeKnown(rules)` implementing the table of section 7.5. Parsing of the JSON strings is not part of 2.4 (tasks 2.8 and 2.9) and the canonical printing is task 2.14.

**Adapter.** `src/StadensFall.Time` (project `StadensFall.Time`, class `NodaTimeCivilTimeRules`, shared `Instance`), the only project that references NodaTime. It reads the embedded data file with `TzdbDateTimeZoneSource.FromStream` and never uses `DateTimeZoneProviders`, `TimeZoneInfo`, `DateTimeZone.Local`, the system clock or the current culture. It checks the SHA-256 of the data file and the `2026f` version string when it is created and throws instead of using other data. Architecture tests: `NodaTime` is a forbidden prefix for Core and Application (`tests/StadensFall.Core.Tests/ArchitectureTests.cs`), and `tests/StadensFall.Time.Tests/TimeArchitectureTests.cs` checks that only `StadensFall.Time.csproj` has a NodaTime package reference, that NodaTime is pinned to 3.3.7, that no NodaTime type is in Core's public surface, and that the source of Core, Application and the adapter contains no machine-clock, machine-zone or current-culture API (comment lines excluded).

**Data source: the Stockholm defect is resolved with IANA `backzone` (section 7.3.2, step 1 succeeded).** NodaTime 3.3.7's embedded data cannot be changed, but its TZDB compiler (built from the NodaTime source, tag 3.3.7) compiles IANA source files into a `.nzd` that `TzdbDateTimeZoneSource.FromStream` loads. `tools/build-tzdb.ps1` builds one from the pinned release **tzdata2026f**, with the `Zone Europe/Stockholm` block of `backzone` (lines 1561 to 1566, verbatim) in place of the line `Link Europe/Berlin Europe/Stockholm` of `backward` (this is what `make PACKRATDATA=backzone PACKRATLIST=zone.tab` selects for that zone; no other zone changes). The result is committed as `src/StadensFall.Time/Data/tzdb-2026f-stockholm-backzone.nzd` (133,014 bytes, embedded resource). All pins, the SHA-256 values and the licence are in the [Dependency Register](dependency-register.md) section 2.3. The Swedish history it gives, with the `backzone` lines it comes from, is in the tests (`SwedishHistoryTests`): local mean time +01:12:12 to 1878-12-31T22:47:48Z, Swedish Time +01:00:14 to 1899-12-31T22:59:46Z, CET +01:00 from then (+01:00 at the playable start), summer time only from 1916-05-14T22:00Z to 1916-09-30T23:00Z, CET +01:00 until 1980, and the EU rules from 1980 (first summer time 1980-04-06T01:00Z to 1980-09-28T01:00Z). The Berlin results (1917, 1918, 1940 to 1949, +03:00 in 1945) no longer occur. **Content may rely on Swedish offsets from 1900 on, with the one reservation that the Owner has not yet reviewed the result** (the status of this section).

**Temporal policy identity.** The data source changed, so the identity changed (sections 7.3.3 and 7.9): **Stockholm-2, version 2**, data identity `tzdb 2026f + backzone (Europe/Stockholm); NodaTime 3.3.7; nzd sha256 77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266`. The Content_Lock and saves record `{ "temporal_policy": 2, "tzdb": "2026f" }` (section 4.6). The `tzdb` field alone does not identify the data variant: the policy version does, and `DataIdentity` gives the full text. Stockholm-1 was provisional, was never implemented and never recorded in a save.

**Cross-platform identity.** The adapter reads only its embedded resource and runs no operating-system zone code. The same tests run in CI on ubuntu-24.04 and locally on Windows. **At the end of task 2.4 only the Windows run exists.** The identity on Linux is verified when CI runs after an Owner-authorised push, not before.

**Deferred.** ISO 8601 parsing and the authored JSON forms (2.8, 2.9); canonical printing of exact timestamps (task 2.14, section 7.4); diagnostics mapping (2.8, 2.9); `time_bound`/`interval` JSON (schemas and checks at 2.9, section 3.10); World_Clock, rates and rounding (6.1); retention of old data files for supported saves (M03-W01 and before M12).

### 7.4 Authored syntax in JSON (proposed)

Four value types, all plain JSON strings or objects, never numbers (the only integer inside them is `tolerance_minutes`):

| Type | Use | Form |
| --- | --- | --- |
| `instant` | A field that requires an exact time (for example mystery `start`, `deadline`) | String `YYYY-MM-DDThh:mm:ss[.f[f[f]]](Z\|±hh:mm)` |
| `time_bound` | An interval bound | An `instant` string, or a date string `YYYY-MM-DD` meaning the start of that local day |
| `time_value` | A field that may hold any precision | Exactly one tagged member, below |
| `interval` | A validity interval | `{ "from": <time_bound>, "to": <time_bound> }` |

`time_value` tagged forms (exactly one member; any other shape is `SFC-SCHEMA-005`):

| JSON | Meaning |
| --- | --- |
| `{ "exact": "2031-03-14T08:30:00+01:00" }` | One instant. |
| `{ "date": "2031-03-14" }` | Some time on that civil day (Stockholm). Date-only information. |
| `{ "month": "2031-03" }` | Some time in that civil month. |
| `{ "year": "2031" }` | Some time in that civil year. |
| `{ "approx": { "center": "<instant>", "tolerance_minutes": 30 } }` | Approximately at `center`, plus or minus the tolerance. `tolerance_minutes` integer 1 to 1440 (provisional). |
| `{ "between": [ "<instant>", "<instant>" ] }` | An uncertain interval, earliest and latest possible time. Both bounds are inclusive and `earliest < latest` strictly (use `exact` if they are equal). |

Rules:

- **Always an explicit offset (decided [Q3], Owner 2026-12-22).** An exact timestamp must end in `Z` or `±hh:mm`. A timestamp without an offset is rejected (`SFC-SCHEMA-005`), and when its local time is ambiguous or nonexistent the message says so and names the candidate offsets (so the author can disambiguate). The accepted offset is `Z` or the Stockholm offset at that instant according to the pinned rules (for example `+01:00` and `+02:00`; the historical offsets are those of the pinned Stockholm-2 rules of section 7.3.4, and the `+03:00` of 1945 in the earlier Berlin data does not occur). Any other offset is `SFC-SCHEMA-007` ("offset mismatch"). **A local time that does not exist (inside a spring gap) is rejected** as `SFC-SCHEMA-008` ("nonexistent local time"). **An ambiguous local time (inside an autumn overlap) is never accepted without disambiguation**: the explicit offset is the disambiguation, so `2031-10-26T02:30:00+02:00` and `2031-10-26T02:30:00+01:00` are two different valid instants, and the same local time with no offset is rejected. Justification: one syntax, nothing implicit, no author-visible dependence on zone data to read a value, and no silent choice between two instants. The cost is that authors must write the offset, which an authoring tool can offer.
- **Fraction** of a second: 1 to 3 digits on input, anything longer is rejected (no silent rounding). Seconds are required. `24:00`, leap seconds (`:60`) and `-00:00` are rejected. `T` and `Z` are upper case.
- **Dates** are validated against the proleptic Gregorian calendar, including leap years (1900 and 2100 are not leap years, 2000 and 2096 are).
- **Ranges per form (Q8).** `exact`, `approx`, `between` and every `instant` field accept only the playable range (section 7.3.3). `date`, `month` and `year` accept the historical range of section 7.3.3 (lower bound: the selected Gregorian date representation, chosen at task 2.4; upper bound 2199-12-31). A field whose schema says `instant` (case `start` and `deadline`, world-clock values) accepts only the playable range.
- **Canonical print** of an exact time: Stockholm local time with its offset (never `Z`), seconds always present, fraction omitted when zero and otherwise exactly three digits. A value written with `Z` parses and prints back as the same instant in offset form (semantic equivalence).
- **Canonicalisation of exact times (Owner decision, 2026-12-29: scheduled at task 2.11, implemented at task 2.14).** **Implementation (task 2.14, within the criteria below):** `ExactTimeCanonicaliser` (`src/StadensFall.Content/Schema`) walks each definition with its schemas and rewrites a string whose schema has `x-sf-type` `instant`, or `time_bound` in its instant form (a ten-character value is the date form and is left alone), to `ICivilTimeRules.ToLocal(instant)` followed by `OffsetAt(instant)`. `PackageCanonicaliser` takes the civil-time rules as a constructor argument and produces no output for a file with an invalid exact time (the finding carries the `InstantParser` code and the pointer). The loader's format check `SFC-FILE-007` compares with the same canonical form when the rules are supplied (`ContentValidator` supplies them), so a `Z` spelling is a warning in `Development` and an error in `Release`. Tests: `ExactTimeCanonicalisationTests`, the two exact-time properties of `ContentRoundTripPropertyTests` and Property 7 (`CaseChronologyPropertyTests`). The text that follows is the scheduling record. The rule above stays in force and is **scheduled for task 2.14**, which comes before the first production use of exact times in newly authored content. The earliest use found is the Case `start` and `deadline` of the `mystery` kind (task 2.9), whose only fixture is already in offset form. `content/` holds no content yet, and the first kind that carries `time_value` is task 6.4, which depends on this item. Until it is implemented the printer and `PackageCanonicaliser` write exact-time strings as authored, and Property 4 compares them by instant (section 5.4). Acceptance criteria:
  1. Equivalent valid representations of one instant (`Z`, another valid numeric offset form of the same instant, a fraction written with or without trailing zeros) produce **byte-identical canonical output**: Stockholm local time with the offset in force at that instant, seconds always present, a fraction omitted when zero and otherwise exactly three digits. So `2031-03-14T08:30:00.5Z` and `2031-03-14T09:30:00.500+01:00` both print `2031-03-14T09:30:00.500+01:00`, and `2031-03-14T08:30:00.000Z` prints `2031-03-14T09:30:00+01:00`.
  2. **Only schema-identified exact time values are normalised:** a field with `"x-sf-type": "instant"`, the `exact` member, the `center` of `approx` and both elements of `between` of a `time_value`, an instant-form `time_bound`, and the `from` and `to` of an `interval` when they are instants. Ordinary text, the `date`, `month` and `year` forms, a date-form `time_bound`, `tolerance_minutes` and any text that merely looks like a timestamp are **not** changed.
  3. **Offsets follow the pinned civil-time policy (Stockholm-2, section 7.3.4, `ICivilTimeRules`), never invented offsets.** The tests cover winter time (+01:00), summer time (+02:00), both transitions of a year, the historical Swedish offsets that the policy gives (1916 summer time from 1916-05-14T22:00Z to 1916-09-30T23:00Z, +01:00 in the other years until 1980, the EU rules from 1980, as in `SwedishHistoryTests`) and the playable range edges. (Owner-approved, 2026-12-29: the earlier clause about the +03:00 Berlin result of 1945 was removed from this point.)
  4. **Ambiguous local times** (the repeated autumn hour): the offset disambiguates and is **preserved**. `2031-10-26T02:30:00+02:00` and `2031-10-26T02:30:00+01:00` stay two different instants with their own offsets in the canonical output, and an authored `Z` for such an instant prints with the offset that belongs to it.
  5. **Invalid authored offsets are never silently corrected.** An offset that is not the Stockholm offset at that instant is `SFC-SCHEMA-007` (offset mismatch, the valid offsets are named), a local time inside a spring gap is `SFC-SCHEMA-008`, a malformed timestamp or one without an offset is `SFC-SCHEMA-005`, and an instant outside the playable range is `SFC-SCHEMA-006`. These diagnostics exist since task 2.9 and keep their codes. `Z` is accepted as written (it is never compared with the Stockholm offset, section 7.3.4) and is rewritten to the Stockholm offset only after the value was accepted. A value with a diagnostic produces no canonical output.
  6. **Property 4 retest:** `ContentRoundTripPropertyTests` is extended with exact-time generators (random instants over the playable range in `Z` and offset spellings, fractions of 0 to 3 digits, ambiguous and gap-adjacent local times, the six `time_value` forms, `time_bound` and `interval`). Equivalent spellings print to the same bytes, `print(parse(print(d)))` equals `print(d)`, the canonical form passes the `Release` profile (no `SFC-FILE-007`), and the invalid cases of point 5 are rejected without output.
  7. **Approximate times (Owner decision, 2026-12-30).** The exact `center` of an approximate time is normalised according to Stockholm-2 (point 3), like any other exact time. The approximation, its `tolerance_minutes`, its uncertainty and its meaning are preserved: only the `center` string changes, the `approx` form and the tolerance token stay as authored, and the time keeps the precision `Approximate` (never `Exact`) and the same possible range (section 7.5) before and after canonicalisation. A normalised centre never turns an approximate time into an exact observation. Tested by `An_approximate_time_keeps_its_tolerance_form_and_precision_and_only_its_centre_is_normalised` and inside the Property 4 retest of point 6.
  8. **Civil-time rules are mandatory for content loading (Owner decision, 2026-12-30).** `ContentLoader` takes the engine-independent `ICivilTimeRules` (Core) as a required, non-nullable argument (null is `ArgumentNullException`). There is no loading path without the rules and no weaker exact-time validation: the format check `SFC-FILE-007` always expects exact times in the canonical spelling of this section. `StadensFall.Content` still does not reference NodaTime; the adapter is `NodaTimeCivilTimeRules` in `StadensFall.Time`, supplied by the host, the content tool and the tests.
- Open start or open end of an interval is expressed by omitting `from` or `to`. An interval with neither is rejected, and one writes no interval instead. An open bound is never a far-future or far-past sentinel date. The type carries explicit openness (task 2.4).
- Approximate and uncertain bounds of a validity interval are not part of syntax version 1. Task 2.4 may add them as an additive syntax (the existing forms do not change).
- An unknown time is not a time value. It is the `Unknown` case of `Known<T>` (task 2.3), and no timestamp is invented.

### 7.5 Meaning as `TimeKnown` (closed bounds)

`TimeKnown(Earliest, Latest)` holds the earliest and latest possible instant, **both inclusive**, `Earliest ≤ Latest`, exact when equal. This is a *possible-time range* and is distinct from the half-open validity interval of section 7.6. The authored precision kind (`Exact`, `Day`, `Month`, `Year`, `Approximate`, `Interval`) is kept next to it, so printing never turns a `date` into a `between` (R11.5).

| Authored | Earliest | Latest |
| --- | --- | --- |
| exact t | t | t |
| date d | start of day d | start of day d+1 minus 1 ms |
| month m | start of first day | start of next month minus 1 ms |
| year y | start of 1 January | start of next 1 January minus 1 ms |
| approx c ± k min | c − k·60,000 ms | c + k·60,000 ms |
| between a, b | a | b |

"Start of day" is the first instant of that civil day in Stockholm: local 00:00:00.000, and if that local time does not exist (not the case for the pinned Stockholm rules from 1900, required of the implementation for any rule table), the first instant after the gap. A civil day is **23, 24 or 25 hours long** (and, around some historical transitions, other lengths). Code never adds a fixed 24 hours to reach the next day. **Before 1900-01-01T00:00+01:00** (historical `date`, `month` and `year` forms only) the day boundaries use the fixed offset +01:00 by convention (section 7.3.3, provisional).

### 7.6 Intervals

- `TimeInterval(From, ToExclusive)` contains `t` if and only if `From ≤ t < ToExclusive`. `From < ToExclusive` strictly (an empty or reversed interval is `SFC-SCHEMA-009`). An open end or open start is explicit.
- Two intervals **overlap** if and only if `a.From < b.ToExclusive` and `b.From < a.ToExclusive`. Adjacent intervals `[a, b)` and `[b, c)` do not overlap and exactly one of them contains `b`.
- `time_bound` date strings denote the start of that local day for both `from` and `to`, so `{ "from": "2010-01-01", "to": "2011-01-01" }` is exactly calendar year 2010 in local time.
- Appending a dated change closes the previous open interval at the change's `From` (design section 2a). Gaps stay gaps and return `Unknown`.
- An `AsOf` query at the exact instant of a boundary returns the later value (the interval that starts there).
- **Recorded history and scheduled changes (Owner decision, 2026-12-22).** `History<T>.TryAppend` appends in chronological order of start; authored historical data may be sorted and validated before it is loaded. Ordinary gameplay uses `TryRecord(change, now)` and never modifies the past: a start before world time `now` is rejected (`Retroactive`), and so is an open start (no `From`, which reaches back before `now`), whether the history is empty or populated (Owner decision, 2026-12-30). A future-dated entry (for example a scheduled job change) is a *scheduled* change (`Scheduled(now)`) and becomes part of the recorded history (`Recorded(now)`) when world time reaches its start, without being copied or moved. It does not block an earlier legitimate change: a change starting at or after `now` and before the first scheduled entry is inserted ahead of it, the earlier open entry is closed at the change's start, and the scheduled entry closes the change's open end. A change that does not start after the last recorded entry, that starts at or after the first scheduled entry, or whose stated end passes it, is rejected (`OutOfOrder`, `Overlap`) and leaves the history unchanged. The history stores each entry's stated end separately from the end implied by the next entry, so a stated closed end is never confused with an implied one.
- **Unconditional versus conditional future changes (Owner clarification, 2026-12-22).** A `History<T>` *Scheduled* entry is an **unconditional** change: it is certain to happen at its start time. A **conditional** future change depends on something occurring (for example a job change that happens only if an interview is held, or a move that happens only if a sale completes). A conditional change is **not** stored as a scheduled `History<T>` entry and never becomes an effective historical value unless the corresponding event actually occurs; only then is it recorded with `TryRecord` at the time the event occurs. The conditional-event mechanism (declared conditions, trigger evaluation, exactly-once recording) is defined by task 6.4 (Event_Scheduler, triggered events). Until then content must not express conditional changes as scheduled entries.
- **Scheduled values never leak to the player (Owner clarification, 2026-12-22).** `Scheduled(now)` is internal. `AsOf` and `Current` for the present, and every player projection, show recorded values only, so a future scheduled value is never visible before its start. Tests: task 2.7 (history level) and task 2.20 (projection level).
- **No retroactive correction or migration of recorded history is defined.** Any future correction or migration must be specified explicitly first, and must preserve records the Player has acquired and the consistency of active cases and their preserved start backups.

### 7.7 Case windows (R20)

A case window is `[Start, Deadline]` for **chronology checks**. `Start` and `Deadline` are `instant` fields (exact only), `Start < Deadline` strictly, and the successor's `Start` must be **strictly greater than** the predecessor's `Deadline`. Equal boundaries are rejected even though two half-open intervals sharing a boundary would not overlap (R20.5). How the World_Clock treats the instant of the deadline itself is decided at M05 and does not change this check. There is no global minimum margin (R20.4).

### 7.8 Transition and local-time semantics required of the implementation

- `OffsetAt(instant)` returns the offset in force. The transition instant itself belongs to the new offset.
- `ResolveLocal(local date-time)` returns exactly one of: **Unique** (one instant), **Ambiguous** (two instants, the earlier with the summer offset, the later with the winter offset: local times inside the autumn overlap), or **Nonexistent** (local times inside the spring gap, with the instants at the two edges of the gap).
- For Stockholm under Stockholm-2 (the same as Stockholm-1 from 1980) and the current EU rule (1996 and later): the spring gap is local 02:00:00.000 to 02:59:59.999 on the transition day (probe, 2010-03-28: local 02:00:00 and 02:30:00 map to no instant, 01:59:59 and 03:00:00 map to one). The autumn overlap is local 02:00:00.000 to 02:59:59.999 on the transition day, which occurs twice (probe, 2010-10-31: local 02:30:00 maps to two instants, 00:30:00Z with +02:00 and 01:30:00Z with +01:00, while 01:59:59 and 03:00:00 map to one). **Historical transitions use whatever the pinned TZDB says** (for example the 1916 and 1940s transitions, which have other hours and lengths), so the implementation never hard-codes "02:00 to 03:00".
- Parsing an `instant` string computes `local − offset`, then requires `OffsetAt(result) == offset` (or `Z`). If that fails and `ResolveLocal(local)` is Nonexistent, the diagnostic is `SFC-SCHEMA-008`, otherwise `SFC-SCHEMA-007`.

### 7.9 Temporal policy version and tests

The temporal policy is named **Stockholm-2**, has the integer version 2 and means TZDB 2026f with the Swedish `Europe/Stockholm` zone from `backzone`, via NodaTime 3.3.7 (section 7.3.4; the provisional Stockholm-1 of section 7.3.3 changed identity because task 2.4 changed the data source, Owner decision 2026-12-22). The Content_Lock and every save record `{ "temporal_policy": 2, "tzdb": "2026f" }` (section 4.6). Tests required at the implementing tasks (2.4 time types, 2.7 dated values, 2.9 and 2.14 chronology, 2.11 round trip), all deterministic and platform independent, run locally on Windows and in CI on ubuntu-24.04 against the same golden table. **Cross-platform identity is an acceptance criterion of task 2.4** (OD-15 Q1):

| Area | Cases |
| --- | --- |
| Midnight | 00:00:00.000 and 23:59:59.999 of ordinary, transition and year-end days. `date` bounds. |
| Date boundaries | End of month, 28 February to 1 March, 31 December to 1 January, supported range edges, one step outside each edge. |
| Leap years | 1900 (not leap), 2000, 2024, 2100 (not leap), 29 February valid only in leap years. |
| Daylight saving | Both transitions of at least 1980, 1981, 1995, 1996, 2010, 2024, 2031 and the last supported year (2199). 23-hour and 25-hour days. `date` and `month` ranges across a transition. Instants one millisecond before, at and after a transition. |
| Historical validity | `AsOf` at interval start, at last millisecond before end, at end, before the first entry, in a gap. |
| Swedish historical reference (Owner decision, 2026-12-22) | Reference instants for 1900 to 1980, including the 1916 summer time and the years without summer time, with expected values **sourced from the pinned IANA `backzone` data and cited** in the test. The earlier probe values that followed Berlin (1917-06-01 +02:00, 1945-06-01 +03:00) are the withdrawn defect of section 7.3.2 and are **not** expected values; under Stockholm-2 both instants give +01:00, and `+02:00` for 1917-06-01 and `+03:00` for 1945-06-01 are invalid-offset examples (`SFC-SCHEMA-007`). Identical on Windows and Linux CI. |
| Ambiguous local times | Autumn overlap resolved only through an explicit offset, and the same local time without an offset rejected with a message that names both offsets. `ResolveLocal` returns Ambiguous with the two correct instants (2010-10-31 02:30 local). |
| Nonexistent local times | Spring gap rejected with `SFC-SCHEMA-008` (2010-03-28 02:30 local). `ResolveLocal` returns Nonexistent. |
| Offsets | `Z`, correct offset, wrong offset, missing offset, `-00:00`, fractions of 0 to 4 digits. |
| Ordering and arithmetic | Interval overlap and adjacency, strict `Start < Deadline`, equal boundaries, overflow in checked arithmetic. |
| Ranges | Playable range edges (instants -2,208,992,400,000 and 7,258,114,799,999 and one step outside), historical `date`, `month` and `year` at the bounds of the selected date representation (section 7.3.3) and one step outside, exact forms before 1900 rejected, day bounds before 1900 with the +01:00 convention. |
| Determinism | Results identical with every `TimeZoneInfo.Local` and `CurrentCulture` setting (test sets them) and across Windows and Linux. A golden table of instants and local forms generated from TZDB 2026f is compared, and a test asserts the TZDB version string. The architecture test shows that only `StadensFall.Time` references NodaTime. |
| Round trip | Every authored time kind prints and parses back with its authored precision preserved. |

---

## 8. Official campaign sequence (OD-21a, C-07)

### 8.1 Ownership (decided)

One separately versioned **official campaign definition** is the authoritative owner of case order. It lives at `content/campaign/sequence.json` inside the package `content/campaign/` (type `campaign`, decided [Q6]: a separately versioned package type). Individual mystery definitions own their authored start, deadline and scenario-specific conditions. Chronological consistency is validated against the sequence.

- Order is **never inferred** from file names, directory names, installation order, package discovery, mystery identifiers, dates or revision numbers.
- There is **no second, independently editable order definition**. A mystery definition has **no** order, position, predecessor or successor member (the schema forbids it, `SFC-SCHEMA-003`). The "canonical order" in CF §7.1 and the mystery field list in design section 13 is satisfied by the position in the sequence and is not stored in the mystery (section 13).
- Exactly one `campaign_sequence` definition exists in a resolved content set. A second one is `SFC-HIST-005`.
- New official releases may extend the sequence under the rules of section 8.5.

### 8.2 Manifest of the campaign package

`package_type: "campaign"`, `dependencies: []` (the entries below are the dependency edges, derived by the resolver), `entry_points.definitions: ["sequence.json"]`, `entry_points.resources: []`. The **sequence revision** is the `revision` of this manifest. There is no second revision number.

### 8.3 `sequence.json`

```json
{
  "definitions": [
    {
      "entries": [
        {
          "mystery": "stadensfall:mystery/case-001",
          "package": "stadensfall:pkg/case-001",
          "supported_revisions": [1, 2]
        },
        {
          "mystery": "stadensfall:mystery/case-002",
          "package": "stadensfall:pkg/case-002",
          "supported_revisions": [1]
        }
      ],
      "id": "stadensfall:campaign/official",
      "kind": "campaign_sequence"
    }
  ]
}
```

(Canonical print would expand the arrays one element per line.) Illustrative only: the official identifiers and the Case 1 data are decided by OD-16.

| Member | Meaning |
| --- | --- |
| `id` | Identifier of the sequence (kind `campaign_sequence`). The official sequence is `stadensfall:campaign/official`. |
| `entries` | `x-sf-array: ordered`. **Position in this array is the case order** (first element is Case 1). The position is not stored anywhere else. |
| `entries[].mystery` | Reference, kind `mystery`: the mystery definition. |
| `entries[].package` | Reference, kind `package`: the package that defines it (type `mystery`). |
| `entries[].supported_revisions` | Explicit, non-empty, strictly increasing list of revisions of that package that are valid for this slot. These are the **supported predecessor/successor revisions** of R20.3. |

No margin member exists. R20.4 forbids a global minimum margin. A margin is whatever the authored start and deadline values express.

### 8.4 Validation rules (task 2.9, Property 7 at task 2.14)

For a resolved content set with one sequence:

1. **References resolve** (`SFC-HIST-005`): each `mystery` resolves to a definition of kind `mystery` inside the named package, that package is of type `mystery`, and each listed revision of it is available (`SFC-DEP-008` if not).
2. **No duplicates** (`SFC-HIST-004`): a mystery or a package occurs in at most one entry, and a revision at most once per entry.
3. **Every mystery definition has valid `start` and `deadline`**: present, exact `instant`, `start < deadline` (`SFC-HIST-001`, `SFC-HIST-002`). Checked for **every supported revision** of every entry.
4. **Strict successor rule** (`SFC-HIST-003`): for consecutive entries `i` and `i+1`, for **every** supported revision `p` of entry `i` and **every** supported revision `s` of entry `i+1`: `start(s) > deadline(p)`. This implies the rule for non-consecutive pairs, because each window has `start < deadline`. The diagnostic names both mysteries and both revisions and both instants.
5. **Mystery not in sequence** (`SFC-HIST-004`, warning): an installed mystery package that no entry names is reported and is never playable. Order is never guessed.
6. **Order is read only from the sequence.** A test replaces file names, directory names and discovery order and checks that the order is unchanged (Property 5, Property 7).
7. **Locked deadlines.** If a package correction would change a deadline of a mystery revision that an active Case has locked, the loader keeps the locked revision and its deadline (`SFC-HIST-007`, R20.6).

### 8.4a Validation of one locked case (task 2.18, Owner decision 1 of round 2, 2026-12-30)

The rules of section 8.4 describe the **global** validation of the installed set (`ContentValidator.Validate`): they hold across every supported revision of every entry and are unchanged. A **locked case** (`ContentValidator.ValidateLocked`, lock creation) does not hold every future mystery or every supported revision, so it applies instead exactly these checks, which are the minimal set that the active mystery needs:

1. **One campaign.** The locked set holds exactly one campaign package, with exactly one `campaign_sequence` definition (`SFC-HIST-005`).
2. **The active mystery is defined.** Its package is of type `mystery` and defines the active mystery exactly once, and the mystery has none of the forbidden order members of 8.1 (`SFC-HIST-005`, `SFC-SCHEMA-003`).
3. **Its window is valid.** Exact `start` and `deadline` instants with `start < deadline` (`SFC-HIST-001`, `SFC-HIST-002`, rule 3 of 8.4 for this mystery only).
4. **It is an entry.** The active mystery, together with its package, is one entry of the locked sequence and occurs in exactly one entry. That the active mystery of the lock is not an entry of the locked campaign revision is `SFC-HIST-011` (error, approved by the Owner). That the mystery or its package occurs in more than one entry is exactly the duplicate-entry meaning of `SFC-HIST-004` (rule 2 of 8.4), reported as an error. The warning of rule 5 of 8.4 concerns an installed mystery that no entry names and is not applied to a locked case.
5. **Its revision is supported.** The locked package revision is among the `supported_revisions` of that entry, and the list is well formed (strictly increasing, without repetition) (`SFC-HIST-010`, `SFC-HIST-004`, `SFC-HIST-005`).

Not applied to a locked case, and never an error of one: the availability of other entries' packages and revisions (rule 1 of 8.4, `SFC-DEP-008`), the other revisions of the active mystery, the windows of other mysteries, the strict successor rule against other entries (rule 4, `SFC-HIST-003`), the append-only rules against other sequence revisions (8.5) and the unlisted-mystery warning. The order and the chronology **relative to the earlier cases of a career** are a concern of the case transition, not of the lock (section 8.7): the lock of the next case is created after the transition has chosen the campaign revision.

### 8.5 Extension and compatibility with earlier sequence revisions

A new sequence revision B relative to every earlier revision A that a supported save may still lock:

- **Append-only (`SFC-HIST-006`):** for every `i < len(A.entries)`, `B.entries[i].mystery == A.entries[i].mystery`. New entries are appended at the end. Insertion, removal, replacement and reordering of an existing position are rejected.
- **Supported revisions only grow (`SFC-HIST-008`):** `A.entries[i].supported_revisions` is a subset of `B.entries[i].supported_revisions`. Retiring a revision is permitted only after the retention policy (OD-19, M03-W01 and M12-W01) defines it.
- A new mystery revision is published by a new package revision and a new sequence revision that lists it. The chronology rules of section 8.4 apply to the whole new revision, including every combination with the other supported revisions.
- `backward_compatible_since` of the campaign package follows section 4.3 (a sequence revision that satisfies these rules relative to revision k declares `backward_compatible_since ≤ k`).

### 8.6 Relation to saves and the Content_Lock

- The career's Content_Lock (and the Case_Start_Backup) records the **campaign package** `{ package_id, revision, package_digest }` together with the other packages. A restored case therefore resolves its order and its supported revisions under the locked sequence revision, never under the newest installed one (R22.2). The lock names the **active mystery** and holds the campaign package, the active mystery's package revision and their required dependencies. It does not hold the other mysteries of the sequence, and its validation (section 8.4a) does not need them (Owner decision 1 of round 2 of task 2.18).
- A completed case is recorded by the mystery identifier and the **exact revision played**. That revision must be in the `supported_revisions` of its position in the sequence in force at the time. Because sequences are append-only, position `i` names the same mystery in every later sequence revision.
- At a case boundary the loader resolves the then-newest installed sequence revision that satisfies section 4.3 against the career's locked one, takes the entry at the position equal to the number of concluded cases, and chooses the highest installed revision from its `supported_revisions` that satisfies the dependency rules. The chronology rules guarantee that the chosen successor starts strictly after the deadline of the revision actually played (R20.3).
- Restoring an earlier backup restores its earlier lock. Later outcomes are never merged (product rule).
- The sequence cannot make a case unreachable: the loader never skips an entry and never selects a later one while an earlier one is unconcluded (R20 and GD §12).
- **A career may adopt a newer, compatible campaign revision, but only at a case transition** (section 8.7).

### 8.7 Adopting a newer campaign revision at a transition (Owner clarification A, 2026-12-22)

An **active case retains its exact locked campaign revision** (R22.2, R52). An **existing career** must nevertheless be able to move to a newer campaign revision, for example when the career is in the `WaitingForNextCase` state because the locked revision has no further entry and a new official release now publishes one (design section 11, WM §2.2, R50, R74). The rule keeps previous case order, history and save semantics intact:

1. **When.** Adoption happens only inside the atomic Transition_Service operation (prepare, validate, commit) that starts the next case, or when a career that is `WaitingForNextCase` is evaluated against newly installed content at such a transition. **Never** during an active case, never in any save made during an active case, and never in a Case_Start_Backup (a backup keeps and restores its own lock exactly).
2. **What may be adopted.** A candidate campaign revision `N` that is installed, newer than the career's locked revision `L` (`N > L`), and compatible by section 4.3 (`N.backward_compatible_since ≤ L`). `N` must also be **append-only relative to `L`** for this career:
   - `N.entries` has the **same prefix** as `L.entries`: for every `i < len(L.entries)`, `N.entries[i].mystery == L.entries[i].mystery`, in the same order (section 8.5, `SFC-HIST-006`). New entries come after.
   - **Supported revisions are not removed for already played cases:** for every entry `i` that the career has played, the exact revision that was played is still in `N.entries[i].supported_revisions`. (Publication rule section 8.5 is stricter and requires the lists of every entry to only grow, `SFC-HIST-008`. The per-career check is the one that decides adoption, so an installed revision that broke the publication rule cannot damage a career.)
   - The chronology rules of section 8.4 hold for `N` as a whole, and the next entry's every supported revision starts strictly after the deadline of the revision actually played (R20.3).
3. **Recording.** The new case's Content_Lock records `N` as the campaign package `{ package_id, revision, package_digest }` together with the chosen mystery package revisions (section 4.6, task 2.18). The career's current campaign revision changes in the same atomic commit as the new Content_Lock and the new Case_Start_Backup, and in no other way.
4. **History is untouched.** Earlier case records keep their **original lock** and their original played revision. The order of played cases, outcomes and acquired records are not rewritten. Restoring an earlier backup or save restores that state's lock, so the adoption is simply not part of it. A later transition from the restored state evaluates the then-installed revisions again.
5. **Incompatible revision.** If `N` fails any check above, adoption is **rejected as a whole** with a clear diagnostic (`SFC-HIST-009`, naming `L`, `N` and the underlying `SFC-HIST-006`, `SFC-HIST-008`, `SFC-HIST-003` or `SFC-DEP-002` cause). Nothing is partly applied and the career keeps `L`. A career that is `WaitingForNextCase` **stays waiting** (R74: no unrelated activity mode is offered). If `L` itself still has a next entry, the transition proceeds under `L`, so an unusable newer revision never blocks a case that the locked revision can already start. **Decided (Owner decision, 2026-12-22):** if a candidate campaign revision is incompatible, the career continues under the currently supported (locked) revision when that revision contains a valid next case. A case is never skipped and previous case history is never modified.
6. **Choosing among several candidates.** The transition considers the installed revisions of the campaign package from the highest down and adopts the **highest** that passes. The choice does not depend on installation order.
7. **New careers** are not adoptions. A new career starts with the highest installed campaign revision that validates (CF §11.2), at its first entry.
8. **Never silently.** The adoption is part of the transition report (old and new campaign revision). It never happens during load, startup or content installation.

**Transition versus locked case (Owner decision 1 of round 2 of task 2.18).** Because the validation of a locked case (8.4a) does not check the chronology against other entries, the transition is where the applicable chronology and compatibility are validated before the next case starts. `CampaignAdoption.Evaluate` does this for an adopted revision: it runs the whole `CampaignChronology` (rules 1 to 4 of 8.4, with every supported revision of every entry) over the candidate and every installed revision of the mystery packages it names, together with the prefix, the played-revision and the compatibility checks above, and rejects the candidate as a whole otherwise. Its tests include a candidate whose successor starts before a supported predecessor's deadline. **Scheduled explicitly in task 4.17 (not done in 2.18):** when no newer revision is adopted and the career continues under the locked revision `L`, the Transition_Service must run the same chronology and successor check on `L` for the entry that it starts, against the exact revision actually played (R20.3), before it creates the next lock. The next lock is created with `ContentLockFactory.Create` and an exact `CampaignRevision`.

Tests (task 2.19, Property 8, and 4.17): adoption refused during an active case and for a backup restore, adoption at a transition, adoption while waiting, a candidate with a changed prefix, a candidate that dropped a played revision, a candidate that violates chronology, the earlier case records' locks unchanged, and a retry restoring the earlier lock.

---

## 9. Validation diagnostics contract

### 9.1 Shape

Every diagnostic is a value with these members (English, developer facing. Player-facing messages are Swedish and separate, R79.5):

```json
{
  "code": "SFC-HIST-003",
  "severity": "error",
  "layer": "HIST",
  "message": "Mystery 'stadensfall:mystery/case-002' revision 1 starts at 2031-03-01T08:00:00+01:00, which is not strictly after the deadline 2031-03-01T08:00:00+01:00 of predecessor 'stadensfall:mystery/case-001' revision 2.",
  "subject": { "package_id": "stadensfall:pkg/case-002", "revision": 1, "file": "definitions/mystery.json", "pointer": "/definitions/0/start", "entity_id": "stadensfall:mystery/case-002" },
  "related": [
    { "role": "conflicts_with", "package_id": "stadensfall:pkg/case-001", "revision": 2, "file": "definitions/mystery.json", "pointer": "/definitions/0/deadline", "entity_id": "stadensfall:mystery/case-001" }
  ],
  "hint": "Move the start after the predecessor deadline."
}
```

- `severity`: `error` (blocks play or release), `warning`, `info`. `pointer` is an RFC 6901 JSON Pointer. `file` is package-relative.
- A diagnostic about **conflicting or duplicate definitions names every definition involved** in `subject` and `related` (R18.2, R23.5). `message` must be actionable.
- Ordinary diagnostics that can reach a player-visible install screen must not contain protected case facts. Detailed diagnostics are authoring context only (CF §14.3, design D14).

### 9.2 Code table (initial, extended by later tasks without renumbering)

| Code | Severity | Meaning |
| --- | --- | --- |
| `SFC-FILE-001` | error | Not valid UTF-8, or has a BOM |
| `SFC-FILE-002` | error | JSON syntax error (line and column in message) |
| `SFC-FILE-003` | error | Duplicate object member name |
| `SFC-FILE-004` | error | A parsing limit was exceeded (names the limit and value) |
| `SFC-FILE-005` | error | Unsafe or invalid path (section 1, rule 7) |
| `SFC-FILE-006` | error | String is not NFC or has invalid Unicode |
| `SFC-FILE-007` | warning / error | File is not in canonical form (error in `Release`) |
| `SFC-FILE-008` | error | Integrity mismatch (size, hash or digest) |
| `SFC-FILE-009` | error | Referenced or listed file missing, or file not listed in `integrity.files` |
| `SFC-FILE-010` | error | Missing manifest or nested package root |
| `SFC-FILE-011` | error | Symbolic link or reparse point |
| `SFC-SCHEMA-001` | error | Schema violation (names keyword and pointer) |
| `SFC-SCHEMA-002` | error | Unsupported `schema_version` |
| `SFC-SCHEMA-003` | error | `null` value or unknown member (including forbidden order members) |
| `SFC-SCHEMA-004` | error | Invalid identifier syntax |
| `SFC-SCHEMA-005` | error | Invalid time value syntax (including missing offset) |
| `SFC-SCHEMA-006` | error | Time outside the supported range (playable range for exact forms, historical range for `date`, `month`, `year`, section 7.3.3) |
| `SFC-SCHEMA-007` | error | Offset does not match the Stockholm offset at that instant |
| `SFC-SCHEMA-008` | error | Nonexistent local time (spring gap) |
| `SFC-SCHEMA-009` | error | Invalid interval (`from ≥ to`, or no bound) |
| `SFC-SCHEMA-010` | error | Number form not permitted by the schema (fraction or exponent in an integer field, negative zero, more fractional digits than `x-sf-scale`, magnitude above 2^53 − 1) |
| `SFC-REF-001` | error | Missing required reference (or target outside the dependency closure). When the referencing package has a required dependency that was rejected or is not installed (`SFC-DEP-001`), the finding says the dependency may be why the reference cannot be resolved (a possible cause, not proven; per-package attribution accepted by the Owner) and relates the dependency entry (role `rejected_dependency` or `missing_dependency`, section 3.2); the code is unchanged |
| `SFC-REF-002` | error | Reference of the wrong kind |
| `SFC-REF-003` | error | Ambiguous reference: the referenced identifier is defined more than once. One finding per reference, at the reference, relating every conflicting definition (section 3.2); never also `SFC-REF-001` |
| `SFC-REF-004` | error | Identifier reused for a different entity, or duplicate definition without a merge rule. One finding at the definitions, naming each of them; the references to it are `SFC-REF-003` when the identifier is defined in two loaded packages. A duplicate inside one package keeps that package from loading (it is not reference-checked, section 3.2) |
| `SFC-REF-005` | error | Reserved namespace misuse |
| `SFC-REF-006` | error | Generated identifier (`gen:`) in authored content |
| `SFC-REF-007` | info | Optional reference absent |
| `SFC-REF-008` | error | Identifier missing, or changed kind, compared with the declared-compatible earlier revision of the same package (section 4.3, task 2.9) |
| `SFC-DEP-001` | error | Missing required dependency (not installed, or rejected because it failed to load). References that cannot resolve because of it are `SFC-REF-001` with the relation of section 3.2 |
| `SFC-DEP-002` | error | No installed revision satisfies a constraint (section 4.3) |
| `SFC-DEP-003` | error | Conflicting constraints on one package (names every requirer) |
| `SFC-DEP-004` | error | Dependency cycle (names the cycle) |
| `SFC-DEP-005` | error | Unsupported capability or capability version |
| `SFC-DEP-006` | error | Engine version outside the declared range |
| `SFC-DEP-007` | error | Same package ID and revision with different digests |
| `SFC-DEP-008` | error | Locked or supported revision unavailable |
| `SFC-DEP-009` | error | Declared `backward_compatible_since` not verified (section 4.3) |
| `SFC-HIST-001` | error | Mystery start or deadline missing, or not an exact instant |
| `SFC-HIST-002` | error | Deadline not strictly after start |
| `SFC-HIST-003` | error | Successor start not strictly after predecessor deadline (names both revisions) |
| `SFC-HIST-004` | error / warning | Duplicate entry in the sequence (error), mystery not in the sequence (warning) |
| `SFC-HIST-005` | error | Invalid sequence: second sequence definition, unresolved entry |
| `SFC-HIST-006` | error | Sequence revision is not append-only relative to an earlier supported revision |
| `SFC-HIST-007` | error | A correction would change a locked deadline |
| `SFC-HIST-008` | error | Supported revisions of an entry shrank |
| `SFC-HIST-009` | error | Campaign revision cannot be adopted by the career at the transition (section 8.7, names the cause) |
| `SFC-REF-009` | error | Authored identity on an entity with provenance `RuntimeGenerated` (section 3.7, assigned at 2.9) |
| `SFC-REF-010` | error | `gen:` identity on an entity whose provenance is not `RuntimeGenerated` (section 3.7, assigned at 2.9) |
| `SFC-REF-011` | error | Template identifier used where an entity identifier is required (section 3.7, assigned at 2.9) |
| `SFC-DEP-010` | error | A typed behaviour needs a capability that the manifest does not list in `required_capabilities` (assigned at 2.9) |
| `SFC-DEP-011` | error | A Content_Lock records a `temporal_policy` or `tzdb` that the running implementation does not support. The lock is not read under another policy (section 4.6, 7.9, task 2.18, approved by the Owner) |
| `SFC-DEP-012` | error | A Content_Lock records an applied dependency that matches no dependency declared by the locked package, or an optional one whose locked target does not satisfy the declared range. The lock is unusable (section 4.6, task 2.18, approved by the Owner) |
| `SFC-HIST-010` | error | The locked revision of the active mystery's package is not among the supported revisions of its entry in the locked campaign (section 8.4a, task 2.18, approved by the Owner) |
| `SFC-HIST-011` | error | The active mystery of a Content_Lock is not an entry (with its package) of the locked campaign revision (section 8.4a, task 2.18, approved by the Owner) |
| `SFC-SCEN-001` | error | `ContraryTo` on an entry that is not an authored lie (section 3.8, assigned at 2.9) |
| `SFC-SCEN-002` | error | `KnowledgeExemption` on an entry of mode Observation (section 3.8, assigned at 2.9) |
| `SFC-SCEN-003` | error | Finding of the consistency check of R9.10 (`PniConsistency`, assigned at 2.9). Runs on content since task 2.16 over the `information_entry` holdings of the person (section 3.11). Prior statements and the authorised change event are not covered yet |
| `SFC-SCEN-004` | error | `KnowledgeExemption`: the cover story does not cover every listed assertion of its entry (section 3.8, task 2.9) |
| `SFC-SCEN-005` | error | An entry with a `KnowledgeExemption` asserts a protected proposition (section 3.8, design D14, task 2.9) |
| `SFC-SCEN-006` | error | Protected proposition outside a protected entry point of a mystery package, or a public one inside it (design D14, task 2.9). Extended at task 2.16 (Owner decision 2026-12-30) to a holding of a protected proposition (`information_entry`) outside a protected entry point, with no symmetric finding for a public one (section 3.11) |
| `SFC-SCEN-030` | error | **Approved (task 2.28, Owner 2026-12-30).** A `case_evaluation` for a mystery that is not defined in its own package, or a mystery with more than one `case_evaluation` (section 3.12) |
| `SFC-SCEN-031` | error | **Approved (task 2.28, Owner 2026-12-30).** A malformed scenario rule: a polarity stated twice or an item that both supports and contradicts a proposition, a self-derivation, an area on an archive-entry origin, two dependencies for one origin, a reused combination, requirement, rule or note identifier, an `independent_of` that names itself or another combination's requirement, an empty trigger, a supporting trigger polarity, an effect that does not fit its target, an unknown target (section 3.12) |
| `SFC-SCEN-032` | error | **Approved (task 2.28, Owner 2026-12-30).** `derived_from` or `origin_dependency` forms a cycle, or leads into one (section 3.12) |
| `SFC-SCEN-033` | error | **Approved (task 2.28, Owner 2026-12-30).** A requirement or combination that no authored items can satisfy, including an `independent_of` pair that needs different root origins that do not exist (section 3.12, check 7, structural part) |
| `SFC-SCEN-034` | warning | **Approved (task 2.28, Owner 2026-12-30).** A counter-evidence rule that no single authored item can trigger (a dead rule, section 3.12; a trigger with both patterns needs one item that meets both) |
| `SFC-SCEN-035` | error | **Approved (task 2.28, Owner 2026-12-30; severity error, interpretation (c)).** Every supplementation combination applies only to the correct suspect, so a request for supplementation would reveal that the suspect is correct (OD-09 decision 1, section 3.12). A structural safeguard, not a complete guarantee: the broader spoiler validation is an explicit acceptance criterion of task 8.4 |
| `SFC-SCEN-036` | error | **Approved (task 3.6, Owner 2027-01-01).** A topic term of a `proposition` that has no word after Swedish normalisation, or two terms of one proposition that are the same after it (section 3.13) |
| `SFC-SCEN-037` | error | **Approved (task 3.6, Owner 2027-01-01).** A malformed `surface` fragment of a `narrative_entry`: it words an assertion that the entry does not list, more than one required fragment for one assertion, or a text that is blank or an identifier (section 3.13) |
| `SFC-SCEN-038` | error | **Approved (follow-up A to tasks 3.6 to 3.9, Owner 2027-01-01, second round).** Two unconditional `narrative_entry` definitions of one person in one package, at least one an authored lie, that contradict each other demonstrably: the same proposition with opposite polarity, or one entry `contrary_to` a proposition that the other asserts. Reported once per pair, at the entry with the higher identifier, with the other entry as related location (section 3.13). **Completed at task 3.12 (approved by the Owner 2027-01-01):** entries with conditions are compared, a pair separated by an explicit `replaces` (no longer by a prior statement) or with an entry that can demonstrably never apply is not reported, two applicable replacements of the same entry with contradicting content are reported too, and the entries of the dependency closure are compared with those of the package (a pair with a dependency is reported at the entry of the package) |
| `SFC-SCEN-039` | error | **Approved (task 3.12, Owner 2027-01-01).** The `condition` of a `narrative_entry` is outside the limits of the closed condition language: more than 3 levels, 16 nodes or 8 operands, fewer than 2 operands of an `all` or `any`, or an operand twice (section 3.13) |
| `SFC-SCEN-040` | error | **Approved (task 3.12, Owner 2027-01-01).** A `prior_statement` or `presented_statement` condition that names the entry itself, an entry of another person, or an account of which no statement can ever be made (a withholding, a cycle), so that the entry could never apply (section 3.13) |
| `SFC-SCEN-041` | error | **PROPOSED (task 3.12, awaiting Owner approval).** An invalid `replaces` of a `narrative_entry`: it names the entry itself, an entry of another person or of another topic, it is on an entry that asserts nothing or has no condition of its own (an unconditional replacement), or the replacements form a cycle (section 3.13). An unresolved or wrong-kind reference is `SFC-REF-*` |
| `SFC-SCEN-007` | error | Cover story not scoped to the one entry that uses it, or covering assertions that the entry does not list (section 3.8, task 2.9) |
| `SFC-SCEN-012` | error | Person with an attribute set and also `attributes_unknown` (section 3.7, task 2.9) |
| `SFC-SCEN-013` | error | Attribute vocabulary invalid: range with `min` above `max`, step not positive (section 3.7, task 2.9) |
| `SFC-SCEN-020` | error | `fixed` control on a property without a value (section 3.9) |
| `SFC-SCEN-021` | error | `constrained` control with an invalid constraint (section 3.9) |
| `SFC-SCEN-022` | error | `excluded`, `intentionally_absent` or `intentionally_unknown` property that carries a generated value (section 3.9) |
| `SFC-SCEN-023` | error | `intentionally_unknown` property whose value is not `Known.Unknown` (section 3.9) |
| `SFC-SCEN-024` | error | A fixed fact and a generation permission conflict (R23.5, section 3.9); also `attributes_unknown` together with controls |
| `SFC-SCEN-025` | error | Property of effective relevance case-relevant or protected (section 3.9a) without an explicit generation control (R23.3, section 3.9) |
| `SFC-SCEN-026` | error | A `background` classification would lower a `protected` one that applies within the same or a more general scope (explicit rule of scope, section 3.9a). A person-scope background with a protected case-scope declaration is valid |
| `SFC-SCEN-027` | error | `intentionally_absent` property whose value is not the explicit absence `Known.Absent` (R23.1, section 3.9) |
| `SFC-SCEN-028` | error | `case_relevance` overlay not in the package of the mystery it is scoped to (section 3.9a) |
| `SFC-SCEN-010` | error | Person without a semantic attribute set that is not explicitly marked Unknown (section 3.7, assigned at 2.9) |
| `SFC-SCEN-011` | error | Known attribute value outside the content-defined vocabulary; names attribute, value and vocabulary (section 3.7, assigned at 2.9) |
| `SFC-WORLD-001` | error | Presence inconsistent with the life record: a person whose authored presence is Deceased has no life record that establishes a death or a deceased status (`DeathForm` At or DateUnknown, or a known-deceased assertion). An exact death date is not required (section 14.3, task 2.13) |
| `SFC-WORLD-002` | error | Inconsistent life record: statements that no birth and death satisfy together, including a death range entirely before the birth range (section 14.3, task 2.13) |
| `SFC-WORLD-003` | error | Two relationships of the same kind, party and place whose effective validity (terminations included) overlaps (section 14.4, task 2.13) |
| `SFC-WORLD-005` | error | Interior binding whose validity is not within the validity of its building (section 14.7, C4, task 2.13) |
| `SFC-WORLD-006` | error | Entity definition without a validity, reported at the content-loading boundary (section 14.2, task 2.13). The content validator emits the same code for the JSON kinds (tasks 9.1 and 9.3) |
| `SFC-WORLD-007` | warning | A residency record extends past the definite death of its resident. The record is kept as authored, the world view is still built and the person is never a living resident from the death (section 14.4, task 2.13) |
| `SFC-WORLD-008` | error | A termination whose effective end is not after the start of its relationship (section 14.4, task 2.13) |
| `SFC-WORLD-009` | error | A termination that does not end its relationship before the stated end (section 14.4, task 2.13) |
| `SFC-WORLD-010` | error | More than one termination of one relationship (section 14.4, task 2.13) |
| `SFC-WORLD-011` | error | A relationship identifier used by more than one relationship (section 14.4, task 2.13) |
| `SFC-WORLD-012` | error | Content_Lock not closed: a locked package depends (required) on a package that is not in the lock, or the lock records an applied dependency whose package or target is not in the lock at the recorded revision (section 14.6, tasks 2.13 and 2.18) |
| `SFC-WORLD-013` | error | Content_Lock lists one package more than once (section 14.6, task 2.13) |
| `SFC-WORLD-014` | error | More than one life record for one person (section 14.3, task 2.13) |
| `SFC-SAVE-001` | error | Generated identity not valid in this save branch, or conflicting branch counter ranges on load or merge (section 3.4.1, provisional until M03-W01) |

`SFC-WORLD-004` is not assigned (Owner decision 2026-12-29). The WORLD codes of section 14 were added at task 2.13. `SFC-WORLD-001`, `-002`, `-003`, `-005`, `-006` and `-007` have the meanings approved with the draft contracts. `SFC-WORLD-008` to `-013` are the additional checks of the 2.13 realignment (Owner decision: new codes from 008, one code per distinct error). No existing DEP or REF code covers a termination or lock error exactly (`SFC-DEP-001` to `-009` concern dependencies, revisions and digests of the loaded packages), so none of these reuses one. Further SCEN and WORLD codes and the remaining SAVE codes are added by tasks 2.9 (initial scenario checks), 2.16 and later. Generation-control and historical-contradiction codes (R19.5, R23) are added by tasks 2.9 and 2.16 in the same `SFC-<LAYER>-<nnn>` form.

### 9.3 Determinism of reporting

Diagnostics are sorted by `(package_id, revision, file, pointer, code)`, ordinal, so the output is independent of discovery and file order. The validator never stops at the first error within a layer, but caps the number reported per code at a configurable limit (default 100, provisional) to stay bounded. When a code reaches the cap, the diagnostics kept are the first ones in the sort order above, not the first ones that were found, so which diagnostics are reported never depends on discovery or file order The total and the omitted counts stay accurate: for each code the dropped count is the number produced minus the limit. This also holds across the validation layers: a layer that caps with its own collector (loading, dependency resolution, merge) hands its dropped counts on, and the validator adds them to the final `DroppedPerCode` (M01 post-gate review, 2026-12-30). (Owner-approved, 2026-12-29; clarified at task 2.12, `DiagnosticCollector`.)

---

## 10. Which task builds on which contract

| Task | Uses |
| --- | --- |
| 2.2 identity and references | Sections 3.1 to 3.6, section 3.4 and 3.4.1 for generated identities and the branch rule |
| 2.4 time types, 2.7 dated values | Section 7 (all, in particular the civil-time port and NodaTime adapter of 7.3.1 and the cross-platform acceptance criterion), 4.6 temporal policy version |
| 2.8 manifests, loader, canonical printer | Sections 1, 2, 4, 5, 6 (JsonSchema.Net behaviour tests, decimal rule 5.1) |
| 2.9 validator | Sections 2.4, 3, 4, 5, 6, 8.4, 9, and replaces the `verify.ps1` placeholder (section 1, rule 8) |
| 2.10 Property 3 | Sections 3, 9 |
| 2.11 Property 4 | Section 5.4, 7.4 |
| 2.12 Property 5 | Sections 1, 3.3, 3.6, 4.3 |
| 2.13 Property 6 | Sections 4.6, 7.6, 14 (world availability: validity and missing validity, life record and presence consistency, dated relationships and overlap, interior bindings, lock, errors and warnings of the view build) |
| 2.14 Property 7 | Sections 7.7, 8 |
| 2.17 Property 36 | Sections 2.4, 4.2 to 4.4 |
| 2.18 ContentLock, 2.19 Property 8 | Sections 4.5, 4.6, 8.6, 8.7. Lock-dependent diagnostics: `SFC-HIST-007` (locked deadline), `SFC-HIST-009` (adoption at a transition), `SFC-DEP-008` (locked revision unavailable) |
| 4.2 durable lock, 4.17 Transition_Service | Sections 4.6, 8.6 |
| 6.1 World_Clock (M05) | Sections 7.2, 7.7, 7.9 |

---

## 11. Verification of this document

This document is verified by review and by the tests of the implementing tasks only. Nothing here is executable. A contract that a task finds impossible or inconsistent is reported to the Owner, and the correction is recorded here and in the decision records. It is not silently changed in code.

---

## 12. Technical questions Q1 to Q8: Owner resolutions (2026-12-22)

All eight questions are **resolved**. The wording of the Owner's resolutions is recorded here and in the decision records. Details that the Owner left to this document are marked provisional.

| # | Question | Owner resolution (2026-12-22) | Where specified | Status |
| --- | --- | --- | --- | --- |
| Q1 | Time-zone data source for the Stockholm policy. | Use NodaTime with a pinned TZDB version, behind an appropriate abstraction. Core must not depend on NodaTime types in its public domain model if avoidable. Record the library and TZDB versions. Consistent behaviour across Windows and Linux must be verified. | 7.3.1: NodaTime 3.3.7, TZDB 2026f, civil-time port in Core, adapter in `StadensFall.Time`. Verification: task 2.4 acceptance criterion (Windows local, ubuntu-24.04 CI). | Resolved. Port and adapter project name are a proposal that task 2.4 confirms. Linux not verified yet. |
| Q2 | Pre-1980 policy. | Use the historical time-zone rules supplied by the selected TZDB version, and do not ignore historical DST. Remove the "fixed UTC+01:00 before 1980" policy. Record what the pinned version actually does for Europe/Stockholm, and record any difference from Sweden's real history as a known limitation, without working around it. | 7.3.2 (probe results, defect). | Resolved. **Owner decision, 2026-12-22:** the Stockholm = Berlin result is a defect to be resolved at task 2.4 (investigate IANA `backzone` integration first, Owner-reviewed Swedish correction as fallback), not an accepted limitation. |
| Q3 | Offsets in authored exact times. | Approved. Exact authored timestamps must include an explicit offset or `Z`. Reject nonexistent local times and require disambiguation of ambiguous local times. | 7.4, 7.8. | Resolved. |
| Q4 | Generated identity scheme. | Approved: `gen:<career-id>:<counter>`. Persist the counter and restore it with the career state. Reproducibility applies to equivalent generation sequences. References from discarded or divergent save branches must not be silently merged. | 3.4, 3.4.1 (branch rule), `SFC-SAVE-001`. | Resolved. Branch details provisional until M03-W01. |
| Q5 | Package revision syntax. | Approved: monotonically increasing integer revisions. Compatibility must be explicitly declared and verified rather than inferred from revision numbers. Preserve exact revision locking for active cases and supported saves. | 4.1, 4.3, 4.6. | Resolved. |
| Q6 | Sixth package type `campaign`. | Approved: `campaign` is a separate versioned package type. | 2, 8. | Resolved. |
| Q7 | JSON Schema runtime validation. | Use an established .NET JSON Schema library that supports draft 2020-12, such as JsonSchema.Net. Pin its version and verify licence and required behaviour. Keep domain-specific semantic validation separate. Do not implement a general-purpose JSON Schema validator ourselves. **Owner decision, 2026-12-22:** option C is preferred. Evaluate `Corvus.Text.Json.Validator` first at task 2.8, fallback JsonSchema.Net 8.0.5 (option B). The maintenance-fee-licensed 9.x chain is not approved. | 6, [Dependency Register](dependency-register.md). Evaluation and behaviour verification: task 2.8. | Resolved. Library selection assigned to task 2.8 (evaluation is its prerequisite). |
| Q8 | Supported date range. | 1900 to 2199 is the initial supported **playable** world-clock range (world clock, case windows, `WorldInstant` during play). It is not imposed on historical domain information, which must be able to represent earlier dates without inventing precise timestamps. **Owner decision, 2026-12-22:** no general lower bound of 1600. Date-only, month and year forms support the range of the selected Gregorian date representation (chosen at task 2.4). Exact instants before 1900 are not required at this stage. | 7.3.3, 7.4, 7.5. | Resolved. Representation type and exact bounds assigned to task 2.4. |

**Owner clarifications of 2026-12-22.**

- **A. Campaign revision locking.** An active case keeps its exact locked campaign revision. An existing career can adopt a compatible append-only campaign revision at a case transition or while waiting for the next published case. Section 8.7.
- **B. Fractional JSON numbers.** Not prohibited globally. Each schema decides integer or decimal. Authoritative values stay integers. Section 5.1.
- **C. Documentation alignment.** The conflicting "canonical order" mystery field, the semantic-version package revision examples and the `Ticks` name were corrected in `docs/content-format.md` and design.md (section 13).

**Owner decisions of 2026-12-22 on the former attention items 1 to 5 (resolved or assigned, recorded with the Owner's wording).** No item remains on the Owner-attention list. Each item is assigned to the task named.

1. **JSON Schema library (assigned to task 2.8).** Owner decision, 2026-12-22: option C is the preferred direction. Evaluate `Corvus.Text.Json.Validator` (appears to support Draft 2020-12 runtime validation under Apache-2.0) at task 2.8 for functionality against the portable subset of section 6, diagnostics (instance location, keyword), .NET 10 compatibility, offline schema resolution (embedded schemas, no network fetch of `$ref` or `$schema`), security (bounded evaluation, regular-expression timeouts and ReDoS, no remote references) and direct and transitive dependency licences. If it satisfies the requirements, use it behind the schema-validation abstraction. If not, evaluate option B, JsonSchema.Net 8.0.5 (with JsonPointer.Net 6.0.1, Json.More.Net 2.2.0 and Humanizer.Core), including transitive dependencies. The maintenance-fee-licensed releases (JsonSchema.Net 9.x, JsonPointer.Net 7.x, Json.More.Net 3.x) are not adopted without a separate Owner decision. Section 6, [Dependency Register](dependency-register.md).
2. **Stockholm history before 1980 (assigned to task 2.4).** Owner decision, 2026-12-22: keep NodaTime, but investigate the historical Swedish zone data of the IANA `backzone` file. Using Berlin's historical offsets for Sweden between 1916 and 1980 is not the intended behaviour, so the Stockholm = Berlin result is a defect to be resolved at task 2.4, not an accepted limitation. Prefer a pinned, reproducible TZDB-based solution over independently maintained rules. If it cannot reasonably be integrated, present a small, source-verified historical correction behind the civil-time abstraction to the Owner. Until resolved, no content relies on pre-1980 Stockholm offsets. Section 7.3.2.
3. **Historical date range and calendar (assigned to task 2.4).** Owner decision, 2026-12-22: no general lower bound of 1600. Date-only, month and year forms support the practical range of the selected Gregorian date representation (chosen at task 2.4). The playable range 1900 to 2199 is unchanged. Exact instants before 1900 are not required at this stage. The Julian-calendar note stays. Section 7.3.3.
4. **Adoption fallback (decided).** Owner decision, 2026-12-22: approved. If a candidate campaign revision is incompatible, continue under the currently supported (locked) revision when it contains a valid next case. Never skip a case or modify previous case history. Section 8.7 rule 5, OD-21a.
5. **Old time-zone databases (assigned to M03-W01 and before M12).** Owner decision, 2026-12-22: approved. The concrete retention and resolution mechanism is defined at M03-W01 and the release retention policy is finalised before M12. The time-policy identity and TZDB version are recorded in the Content_Lock. An unavailable historical version is never silently replaced with a different one, and the save or case is reported as not loadable. Section 7.3.1.

Not an Owner question: the numeric limits of section 5.1 and the length limits of section 3.1 are provisional and are confirmed by the tests of tasks 2.8 and 2.15.

---

## 13. Relationship to other documents and conflicts found

- [Content Format](content-format.md) remains the design reference. This document governs where they differ. The example manifest of CF §4.2 now uses integer revisions and the contract's member names (Owner clarification C), and is still illustrative.
- **Conflict resolved (Owner clarification C, OD-21a, 2026-12-22):** CF §7.1 and design section 13 listed "canonical order" among the mystery definition fields, while OD-21a makes the campaign sequence the only owner of order. Both documents were corrected: order is the position in the campaign sequence and is not a mystery field.
- **Compatible with the design:** "directory in development, package when needed" (CF §3.2, design) matches the OD-05 deferral of the distribution container.
- The design sketch `EntityId(EntityKind Kind, string Value)` fits sections 3.1 and 3.4. The design sketch of `WorldInstant` now uses a millisecond-named member (`Milliseconds`), matching section 7.2.
- [Technical Architecture](technical-architecture.md) §6.1 and [Domain Model](domain-model.md) §2.2 defer the time policy to technical design. Section 7 supplies it.
- The direction record `docs/decisions/OD-04-OD-05-direction.md` is confirmed finally for OD-05 by [OD-05](decisions/OD-05-content-format.md).
- Approved dependencies (existing and not yet added) are listed in [Dependency Register](dependency-register.md).

---

## 14. World availability contract

**Status:** recorded at task 2.13 (M01-W02, Property 6), 2026-12-29. The draft contracts A to F were approved by the Owner on 2026-12-29 with the answers and clarifications of section 14.11, which are part of this section. The first implementation pass was written without the approved draft and assigned other meanings to the WORLD codes. It was realigned to the approved draft and the Owner decisions of the realignment round (14.11a). Code: `StadensFall.Core.World` (pure, no I/O, no clock, no NodaTime). Tests: `WorldAvailabilityPropertyTests`, `WorldAvailabilityTests`. Not in scope at 2.13: JSON schemas, the validator wiring of the dated kinds, and the real `ContentLock` (task 2.18). The `person`, `relationship` and `interior` content kinds are introduced by the content tasks named in 14.12.

### 14.1 What the world view answers

`WorldView.Build(lock, installed, mergeRule?)` builds the content that one Case sees. `AvailabilityAt(entity, date)` answers from two inputs only: the **world date** and the **Content_Lock** (R11.4, R19.2, R22.2). Installed content outside the lock, the content release date of any package (`InstalledPackage.ReleasedAt`, never read), the order of installation and the newest revision never change an answer. A package is not hidden or added because of when it was released: it is in the world when it is in the lock, and an entity is available when it is valid at the world date.

### 14.2 Entity validity

An entity has one validity, written explicitly by the author (Owner decision Q5): `Always` (valid at every world date), `Interval` (a half-open `[From, ToExclusive)` of section 7.6, one end may be open), or `Unknown` (explicitly not known). There is no implicit default. `Unknown` is not `Always`, and an `Unknown` entity is undetermined and never in the available set.

**Missing validity (`SFC-WORLD-006`, error).** Inside the world view a validity is always present (`EntityValidity` has no "absent" form). The build input is the content-loading boundary: `EntityDefinition.Validity` may be absent there, and each locked definition without a validity is reported as `SFC-WORLD-006` with no view. Explicit `Always`, interval and `Unknown` are not errors. The content validator emits the same code for the JSON kinds when they get schemas (tasks 9.1 and 9.3).

**Presence snapshot.** A person definition may carry the authored descriptive `HistoricalPresence` (world-model 6.1). The world view never uses it to evaluate a life status or an availability. It is read only for the consistency check `SFC-WORLD-001` (14.3).

### 14.3 Life record of a person

A person's availability depends on the entity validity (14.2) and on the life record. Three things are distinct and have separate representations:

| Concept | Representation | Meaning |
| --- | --- | --- |
| Unknown birth date | `BirthRecord.Unknown` | There is no statement about the birth. It does not mean "not born" and does not by itself exclude a resident. |
| Unknown death date | `DeathRecord.DateUnknown` | The person is known to have died (within the timeline), the date is not known. |
| Unknown life status | `DeathRecord.StatusUnknown` | It is not known whether a death occurs. A person without any life record is also of unknown life status. |

**A death known only by description.** A death that the content states only in words, with no date and no bounds (the `Described` form of the approved draft), is written as `DeathRecord.DateUnknown`: the person is known to have died and no date is invented. The status is Undetermined at every date (`DeathDateUnknown`, row 9, never Alive and never Deceased), and the person counts as having a death for `SFC-WORLD-001`. The description itself is player-facing text of the content kind that carries it (task 9.3), not a life-record field. It stays distinct from `StatusUnknown` (not known whether the person died, `LifeStatusUnknown`), so no separate form is needed. A person has at most one life record (`SFC-WORLD-014`).

Further forms: `BirthRecord.Between(range)` (a closed possible-time range, exact when both bounds are equal), `DeathRecord.At(range)` (the same for the death), and `DeathRecord.NoDeathInTimeline`. **Absent death means that no death occurs within the applicable modelled timeline, which is the locked content. It does not say that the person is immortal.**

Dated life-status assertions are evidence that does not need the death date (Owner clarification): `KnownAlive(range)` (alive at every instant of the closed range, an instant when the bounds are equal) and `KnownDeceasedBy(instant)` (dead at that instant and later, so the death is at or before it). A person may be known alive at a date although the death date is unknown, and known deceased although the death date is unknown.

**Derived bounds.** `KnownAlive` gives: birth ≤ its earliest instant and death > its latest instant (so alive at every date from birth up to its latest instant). `KnownDeceasedBy(t)` gives: death ≤ t, and the death occurs. The effective birth range and death range are the stated ranges narrowed by these bounds.

**Evaluation at world date d (first matching row wins, Owner decisions Q1 and Q3):**

| # | Condition (using the effective ranges) | Status | Reason |
| --- | --- | --- | --- |
| 1 | A death occurs and its latest possible instant ≤ d. At the exact instant of death the person is no longer living (Q1, half-open, 7.6). | Dead | `Deceased` |
| 2 | The earliest possible birth > d | NotYetBorn | `NotYetBorn` |
| 3 | Death certainly after d (no death in the timeline, or the death is known to be later than d: a `KnownAlive` reaching d or later, or an earliest death > d) and the birth is certainly at or before d (latest possible birth ≤ d, including through a `KnownAlive`) | Alive | none |
| 4 | As row 3 but the birth is unknown and no death occurs in the timeline (unknown birth does not exclude an otherwise established living resident) | Alive | none |
| 5 | As row 3 but the birth is a known range that contains d (earliest ≤ d < latest), and no alive assertion covers d | Undetermined | `BirthRangeStraddlesDate` (never Alive) |
| 6 | As row 3 but the birth is unknown and a death may still occur | Undetermined | `BirthDateUnknown` |
| 7 | Death not certainly after d, birth range straddles d | Undetermined | `BirthRangeStraddlesDate` |
| 8 | Death not certainly after d: the death range contains d | Undetermined | `DeathRangeStraddlesDate` |
| 9 | Death not certainly after d: `DateUnknown`, or a known-deceased instant after d | Undetermined | `DeathDateUnknown` |
| 10 | Death not certainly after d: `StatusUnknown` without any known-deceased instant | Undetermined | `LifeStatusUnknown` |
| 11 | No life record exists for the person | Undetermined | `NoLifeRecord` (Q3, decided at the entity level) |

When several undetermined reasons hold the order of the rows is the order of preference. The reason is a diagnostic aid. The status is what the property tests compare against an independent possible-worlds oracle.

**Consistency (`SFC-WORLD-002`).** A record is inconsistent when no birth and death can satisfy all statements together with birth ≤ death: an alive assertion at or after the latest possible death, a known-deceased instant before the earliest possible death, a known-deceased instant for a person with no death in the timeline, an alive assertion before the earliest possible birth, a death range entirely before the birth range (the broader meaning, accepted by the Owner). A world view is never built from an inconsistent record.

**Presence consistency (`SFC-WORLD-001`, error).** A person whose authored presence is `Deceased` must have a life record that establishes a death or a deceased status: `DeathRecord.At` (exact or a range), `DeathRecord.DateUnknown`, or a `KnownDeceasedBy` assertion. An exact death date is not required. A `Deceased` presence with `NoDeathInTimeline`, with `StatusUnknown` and no `KnownDeceasedBy`, or without any life record is `SFC-WORLD-001`. The presence is read only for this check: whether a presence is authored, and which, never changes a status or an availability answer.

**Not included at 2.13.** Disappearance, emigration or relocation out of town are not life-status mechanisms here. See 14.12.

### 14.4 Dated relationships and their end

Ownership, tenancy and residency are three independent kinds of dated relationship (Owner clarification). None implies another: an owner is not a resident, a tenant is not an owner. A relationship (`DatedRelationship`: id, kind, party, place, validity, source) has a stable identifier (an authored identifier of 3.1, not an `EntityKind`, needed for explicit termination), a party, a place and a half-open validity. The party of a residency is a person. The party of an ownership or tenancy is a person, a household or a business (the entities must exist, their semantics come at 9.3). The place is a building or premises. Any other kind is `SFC-REF-002`. A relationship is active at d exactly when its effective validity contains d.

- **Adding a party never ends another party's relationship.** Shared ownership and several tenants are allowed. Only an explicit termination ends a relationship.
- **Ending a relationship is a separate dated record**, a `RelationshipTermination(relationship id, effective end instant)`. The original record is never edited, so every query before the effective end returns what it returned before the termination. The relationship is valid in `[start, effective end)`.
- A termination must end the relationship strictly after its start (`SFC-WORLD-008`) and strictly before a stated end (`SFC-WORLD-009`, it must shorten). A relationship has at most one termination (`SFC-WORLD-010`). A termination of a relationship that does not exist, or that is not in the dependency closure of the package that contributes the termination, is `SFC-REF-001` (14.7). A relationship identifier used twice is `SFC-WORLD-011`.
- **No overlap of one kind, party and place (`SFC-WORLD-003`, error).** Any number of parties may hold relationships to the same place at the same time. Two records with the same kind, party and place must not overlap. The check uses the **effective** validity, terminations included: a termination that ends the first record at or before the start of the second removes the overlap. Half-open neighbours (`[a, b)` and `[b, c)`) do not overlap.
- **Residency after death (`SFC-WORLD-007`, warning).** A residency whose effective validity extends past the definite death of its resident (the latest possible death instant) is kept as authored and reported as a warning. The warning does not prevent the view. The person is never a living resident at or after the death. Death never rewrites a record: ownership and tenancy of a dead person stay as authored and give no warning.
- A package that depends on the package of a relationship may contribute its termination (a later extension ends an earlier relationship) without replacing it.
- `ResidentsOf(building, date)` lists persons with a residency valid at the date who are also `Available` (so a deceased person is never a living resident, R11.3).

### 14.5 Unavailable versus undetermined

Every entity of the lock has exactly one `AvailabilityState` per date: **Available** (definitely valid), **Unavailable** (definitely not valid: not yet valid, no longer valid, deceased, not yet born, or outside the lock) and **Undetermined** (the definition does not decide: unknown validity, unknown or straddling life status, no life record). Only Available entities are in `AvailableAt(date)`. Both other states are queryable with their reason (`UnavailableAt`, `UndeterminedAt`, `AvailabilityAt`). A definite unavailability wins over an undetermined one (validity before life), and an undetermined answer wins over available. An identity that is defined only in installed content outside the lock answers `Unavailable` with `OutsideLock`. A deceased person stays an identifiable entity (R11.3).

### 14.6 The lock and the build (Owner decision Q7)

**Errors and warnings (Owner decision of the realignment round).** Every validation error that affects the locked world model prevents a successful `WorldView`: `Build` returns the diagnostics and **no view** (never a partial one). Warnings (`SFC-WORLD-007`) do not prevent construction: a successful `WorldViewResult` carries them next to the view (`Warnings`, and `Errors` is empty). Explicitly unknown values that comply with the contracts are not errors.

The errors are: a locked package or revision that is not installed (`SFC-DEP-008`, nothing else is substituted); an installed package of that revision with another digest than the lock (`SFC-DEP-007`); a locked package with a **required** dependency on a package not in the lock, and a **recorded applied dependency** (section 4.6) whose package or target is not in the lock, or whose target is locked at another revision than the recorded one (`SFC-WORLD-012`); a lock that lists a package twice (`SFC-WORLD-013`); an identifier defined more than once without a merge (`SFC-REF-004`); a definition without a validity (`SFC-WORLD-006`); and every invalid dated record of this section. The record kinds that are validated in the lock's context are life records, relationships and terminations, and interior bindings. The lock codes are new because no documented DEP code covers them exactly (`SFC-DEP-001` to `-009` concern the dependencies, revisions and digests of loaded packages, section 9.2).

**Recorded applied dependencies (Owner decision 2 of round 2 of task 2.18, 2026-12-30).** `WorldView.Build` takes the lock's recorded applied edges (`AppliedDependency`) next to the locked packages and the installed packages. Only an applied dependency establishes merge precedence (section 4.3): a required dependency whose target is in the lock, and an optional dependency **only when the lock records it**. What is installed now never decides whether an optional dependency is applied, so an optional dependency that the lock does not record is ignored whether or not its target is installed or even locked, and installing it later changes nothing. An earlier round narrowed `SFC-WORLD-012` to required dependencies for lack of a record. With the record the rule is: a required dependency that is not in the lock is `SFC-WORLD-012`, and so is a recorded applied dependency whose package or target is not in the lock (or whose target is locked at another revision). A caller that passes no recorded edges (the minimal lock of Property 6) records no optional dependency, so none is applied.

**Merged definitions.** A definition that was merged under a typed merge rule is one entity and is not a duplicate. In the build, definitions of one identity are merged only when a typed merge rule is supplied, every kind agrees, each comes from a different package, the packages form a dependency chain, and the rule accepts every step in dependency order. File order, install order and package id order never decide. Otherwise the duplicate is unresolved: `SFC-REF-004` at the definitions and `SFC-REF-003` at each reference to them (section 3.2). This is the typed counterpart of `DefinitionMerger` (task 2.8), not a second merge.

### 14.7 Interior bindings (minimal form until task 9.2, Owner decision Q4)

An `InteriorBinding(building, premises, validity, source)` attaches an interior to an **existing building identity** by its stable `EntityId`. No new `EntityKind` is introduced. **Until task 9.2 the interior is of kind `Premises` only (Owner decision of the realignment round). A `Location` is not an interior: a binding to a location is `SFC-REF-002`.** A building without an interior is valid. Interior availability is not player access (tasks 7.3 and 7.7, Property 28 at 7.4). A binding may start later than its building. The binding is contributed by a package. It never replaces or edits the building, so the building has the same identity, the same history and the same availability with or without the binding. A binding contributed by a later extension package to a building of an earlier package is legitimate when the extension declares the dependency, and no last-file-wins rule applies.

- **C4:** the binding's validity must lie within the building's validity: a binding with `Always` or an open end cannot exceed a bounded building, and a start before the building's start is outside it (`SFC-WORLD-005`, error). An unknown validity on either side cannot be compared at build time and is decided at query time, because the interior is listed only while the building is available (`InteriorsOf`).
- **Reference diagnostics stay distinct (contracts 3.2, 3.3):** an identifier that no installed package defines is `SFC-REF-001` (scope `Undefined`); one that is defined in a locked package outside the dependency closure of the referencing package is `SFC-REF-001` (scope `OutsideClosure`); one defined only in installed content outside the lock is `SFC-REF-001` (scope `OutsideLock`); a target of the wrong kind is `SFC-REF-002`; an identifier defined more than once is `SFC-REF-003` at the reference (with `SFC-REF-004` at the definitions). The same distinctions apply to the references of life records, relationships and terminations.
- Generic availability of an interior entity is its own validity. The interior is offered to a Case through `InteriorsOf(building, date)`: binding valid, building available, interior available.

### 14.8 Diagnostics

| Code | Severity | Meaning |
| --- | --- | --- |
| `SFC-WORLD-001` | error | A person presented as Deceased whose life record does not establish a death or a deceased status (14.3). No exact date is required |
| `SFC-WORLD-002` | error | Inconsistent life record (14.3) |
| `SFC-WORLD-003` | error | Two relationships of one kind, party and place whose effective validity overlaps (14.4) |
| `SFC-WORLD-005` | error | Interior binding whose validity is not within the validity of its building (C4, 14.7) |
| `SFC-WORLD-006` | error | Entity definition without a validity, at the content-loading boundary (14.2) |
| `SFC-WORLD-007` | warning | Residency extending past the definite death of its resident. The view is still built (14.4) |
| `SFC-WORLD-008` | error | A termination whose effective end is not after the start of its relationship (14.4) |
| `SFC-WORLD-009` | error | A termination that does not end its relationship before the stated end (14.4) |
| `SFC-WORLD-010` | error | More than one termination of one relationship (14.4) |
| `SFC-WORLD-011` | error | A relationship identifier used by more than one relationship (14.4) |
| `SFC-WORLD-012` | error | Content_Lock not closed over the required dependencies of its packages and over its recorded applied dependencies (14.6) |
| `SFC-WORLD-013` | error | Content_Lock listing one package more than once (14.6) |
| `SFC-WORLD-014` | error | More than one life record for one person (14.3) |

`SFC-WORLD-004` is not assigned. Reused: `SFC-REF-001` (missing person, party, place, building, premises or relationship reference, with scope `Undefined`, `OutsideClosure` or `OutsideLock`), `SFC-REF-002` (wrong kind, including a location as interior and a non-person residency party), `SFC-REF-003` (ambiguous reference), `SFC-REF-004` (unresolved duplicate identifier, an identifier defined more than once without a merge, section 3.1; a second life record of one person is not that error and is `SFC-WORLD-014`), `SFC-DEP-007` (an installed package with the locked id and revision but another digest, section 3.1 item 2 and 9.2), `SFC-DEP-008` (a locked revision that is not installed, never substituted). `SFC-REF-003` is used for a reference to a defined-more-than-once identifier, which includes a termination of a relationship identifier that is used twice (the duplicate itself is `SFC-WORLD-011`). The WORLD codes are produced by `WorldView.Build` (`WorldDiagnosticCodes`, `WorldSeverity`). They are wired to the content validator when the dated kinds get schemas (14.12).

### 14.9 Temporal meaning of records outside the entity set (D6)

`AvailableAt` lists entities only. Packages, assets, mysteries and records are not excluded from the world because they are missing from it, and a dated relationship or life record does not lack temporal meaning: each is a dated record evaluated by its own validity (the interval of a relationship, its termination, the status of a life record at the date). A record is "valid at a date" by its own rule, independent of whether its holder or target is in the entity set. The Police_Archive availability (R22.2, task 2.23) and the asset and package rules are separate and use the same lock.

### 14.10 Dated change preserves the preceding state

A dated change to a building, premises, ownership or tenancy preserves the preceding dated state (R19.7). In this contract: a termination never edits its relationship, an interior binding never edits its building, and a history (`History<T>`, 7.6) never overwrites. The "earlier state stays retrievable" claim is tested for relationships (queries before the end are unchanged) and interiors (the building is unchanged). Renovation, demolition and change of use of a building are `History<T>` values of later content kinds (task 9.1).

### 14.11 Owner decisions of 2026-12-29 (Q1 to Q8) and clarifications

| # | Decision |
| --- | --- |
| Q1 | At the exact instant of death the person is no longer living (half-open, 7.6). |
| Q2 | One-sided dates (`before X`, `after X`) stay unsupported now and must never be replaced by invented dates. Their consideration is scheduled in task 8.2 (14.12). |
| Q3 | A missing life record gives Undetermined. |
| Q4 | The minimal `InteriorBinding` is approved until task 9.2. |
| Q5 | `EntityValidity.Always` is approved as an explicitly authored form, never an implicit default. |
| Q6 | The Property 6 retests at 2.19 and 9.6 and the dependency changes are approved (14.12). |
| Q7 | Missing or mismatched locked content fails with no partial `WorldView`. |
| Q8 | `SFC-WORLD-001`, `-002`, `-003`, `-005`, `-006`, `-007` are approved with the meanings of 14.8 (presence consistency, inconsistent life record, overlap, C4, missing validity, residency after death as a warning). |

Clarifications: unknown birth, unknown death date and unknown life status are three distinct concepts; dated life-status assertions exist as minimal evidence with the precedence of 14.3; an absent death is no death within the modelled timeline, not immortality; an uncertain birth range is never a definite birth before it is known to have occurred; an unknown birth does not exclude an otherwise established living resident; ownership, tenancy and residency are independent; a separate termination record ends a relationship without rewriting history; a new owner or tenant never ends another party's relationship; C4 holds; the reference diagnostics stay distinct; interior bindings follow the content-extension rules; unavailable and undetermined are distinct and both queryable; merged definitions are not duplicates and unresolved duplicates are rejected; and 14.9 applies.

### 14.11a Owner decisions of the realignment round (2026-12-29)

The first implementation pass of 2.13 lacked the approved draft and gave the WORLD codes other meanings (001 termination start, 003 C4, 005 lock, 006 duplicate relationship id, 007 termination conflicts), and two approved rules were missing (presence consistency and the overlap check). It was realigned:

| # | Decision |
| --- | --- |
| R1 | New codes from `SFC-WORLD-008` for the additional checks: 008 termination end not after the start, 009 termination not shortening a stated end, 010 more than one termination, 011 relationship identifier used twice, 012 lock not closed, 013 lock listing a package twice, 014 more than one life record for one person (added by the Owner rule after review: the first pass reported it as `SFC-REF-004`, whose meaning is a reused definition identifier). One code per distinct error. An existing DEP or REF code is reused only when its documented meaning covers the exact error (a termination of a relationship that does not exist stays `SFC-REF-001`). `SFC-WORLD-004` stays unassigned. |
| R2 | `SFC-WORLD-001` is presence consistency (14.3). |
| R3 | Any error affecting the locked world model prevents a successful `WorldView`. Warnings (`SFC-WORLD-007`) do not and are returned with the view. Explicitly unknown values are not errors. |
| R4 | An interior is `Premises` only until task 9.2. |
| R5 | The seed-dependent coverage check of Property 5 is made independent of the seed (fixed scenarios next to the random sample), without weakening it. |
| R6 | The overlap check (`SFC-WORLD-003`) uses the effective validity, terminations included. |
| R7 | `SFC-WORLD-006` is kept at the content-loading boundary: the build input can carry an absent validity, the internal validity stays required. |

### 14.12 Scheduled follow-ups

- **One-sided dates (Q2): task 8.2** (Case 1 protected truth and its chronology, the earliest task that authors historical people and records). Before 8.2 authors a record that needs "before X" or "after X", the task decides the representation with the Owner. Until then the dated forms are exact, approximate or an interval, and no date is invented.
- **Further life-status mechanisms** (disappearance, emigration or relocation out of the town, the status of missing persons): task 8.2 for the missing-person truth, task 9.3 for residents and relationships (emigration, moves), and the transition semantics at 4.17. Nothing here depends on them.
- **Retests.** Property 6 is re-run at task 2.19 (the real `ContentLock` and `IContentResolver`) and at task 9.6 (the real town, interior and relationship content across generated careers). Task 2.19 therefore follows 2.13 and moves to wave 10.
- **The `person`, `relationship` and `interior` content kinds, their schemas and the validator wiring of the WORLD diagnostics:** 9.1 (locations and buildings), 9.2 (interiors, replacing the minimal binding), 9.3 (persons, households, relationships).
