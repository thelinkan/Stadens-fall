# Code and test conventions

Status: initial conventions installed at M00-W01 (task 1.1). Toolchain-specific rules (formatter, analyser settings) are added once the toolchain is verified at task 1.4.

## Language

- Source code, identifiers, comments, test names, commit messages and development documents are English (starter-spec §3).
- All player-facing text (interface, dialogue, documents, user documentation) is Swedish. There is no localisation or translation system and none must be introduced.
- Swedish player-facing strings belong in content or presentation resources, not in domain logic identifiers.
- Domain terms use the English term of the design documents. Where a Swedish domain word is needed, it is kept as data, not as an identifier.

## Code

- Core domain code has no dependency on Godot or on any real model or network service (design.md, "Proposed project layout").
- One language (C#) for core systems. Small isolated presentation scripts are allowed (R13.5).
- Time, randomness and I/O are injected so tests are deterministic.
- Do not commit generated files, local saves, model weights or user settings (see `.gitignore`).

## Tests

- Test projects mirror source projects: `tests/<Area>.Tests`.
- Test names describe behaviour in English.
- Fast tests are deterministic and need no Godot and no real model. Real-model evaluation lives in a separate project.
- Property-based tests use an existing .NET property-testing library and print failing seeds. The library and framework are chosen at task 1.4.
- Do not report benchmark or model-quality results that were not actually run (R67.5).

## Git

- Follow the binding Git workflow in `.kiro/steering/product.md` and `docs/development-roadmap.md` §2.5: no commit, push or tag without explicit Owner instruction.
