# tests

Automated tests. Planned layout (proposal, see design.md "Proposed project layout"):

- `Core.Tests`, `Application.Tests`, `Content.Tests`, `Persistence.Tests`: fast deterministic tests.
- `Dialogue.Tests`: deterministic, no real model.
- `Dialogue.Evaluation`: real-model evaluation, kept separate from the fast tests.

Conventions are in [docs/code-conventions.md](../docs/code-conventions.md). The test framework and property-testing library are selected at task 1.4/M00-W04 and are not chosen here.
