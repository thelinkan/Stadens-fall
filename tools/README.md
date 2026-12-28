# tools

Development and authoring tools, for example `Authoring` (validate, generate, package content). No authoring tools exist yet.

- `verify.ps1` is the one fast build, test and validation command (task 1.7, see `docs/development-setup.md`).
- `StadensFall.Traceability` is the traceability validator (task 1.10). It checks `.kiro/specs/stadens-fall/tasks.md` (task list, tracker table, Task Prerequisites, Task Dependency Graph) against `docs/development-roadmap.md` and `docs/milestone-tracker.md`. Run it with `dotnet run --project tools/StadensFall.Traceability`. Its tests, `tests/StadensFall.Traceability.Tests`, run in `verify.ps1` and CI and include a run against the real files. The rules are listed in `docs/development-setup.md` ("Traceability validator"). The project has no package reference.
- `build-tzdb.ps1` rebuilds and verifies the pinned time-zone data file of `StadensFall.Time` (task 2.4). Without a switch it compares a fresh build with the committed file, with `-Update` it rewrites the file. It needs git, the .NET SDK, tar and internet access and installs nothing system-wide (see `docs/development-setup.md`, `docs/dependency-register.md` section 2.3).
- `StadensFall.ContentTool validate <content-directory>` (task 2.9) runs the layered content validator over every package below the directory and exits 1 when an error is reported. `verify.ps1` runs it on `content/`.
