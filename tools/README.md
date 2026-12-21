# tools

Development and authoring tools, for example `Authoring` (validate, generate, package content). No authoring tools exist yet.

- `verify.ps1` is the one fast build, test and validation command (task 1.7, see `docs/development-setup.md`).
- `StadensFall.Traceability` is the traceability validator (task 1.10). It checks `.kiro/specs/stadens-fall/tasks.md` (task list, tracker table, Task Prerequisites, Task Dependency Graph) against `docs/development-roadmap.md` and `docs/milestone-tracker.md`. Run it with `dotnet run --project tools/StadensFall.Traceability`. Its tests, `tests/StadensFall.Traceability.Tests`, run in `verify.ps1` and CI and include a run against the real files. The rules are listed in `docs/development-setup.md` ("Traceability validator"). The project has no package reference.
