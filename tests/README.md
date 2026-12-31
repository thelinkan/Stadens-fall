# tests

Automated tests. Planned layout (proposal, see design.md "Proposed project layout"):

- `Core.Tests`, `Application.Tests`, `Content.Tests`, `Persistence.Tests`: fast deterministic tests.
- `Dialogue.Tests`: deterministic, no real model.
- `StadensFall.DialogueEvaluation` (task 3.4): the separate real-model evaluation harness (an executable, not a test project, never run by `tools/verify.ps1`), with `StadensFall.DialogueEvaluation.Tests` for its fast unit tests. See `docs/development-setup.md`.

Conventions are in [docs/code-conventions.md](../docs/code-conventions.md). The test framework and property-testing library are selected at task 1.4/M00-W04 and are not chosen here.
