# src

Source code for the game. Planned layout (proposal, see `.kiro/specs/stadens-fall/design.md`, "Proposed project layout"):

| Project | Purpose |
| --- | --- |
| `StadensFall.Core` | Domain model and rules, no engine dependency |
| `StadensFall.Application` | Commands, projections, orchestrators, interfaces |
| `StadensFall.Content` | Schemas, loader, validator, package model |
| `StadensFall.Generation` | Generator, constraint model, authoring support |
| `StadensFall.Persistence` | Snapshot, save repository, migration |
| `StadensFall.Dialogue` | Provider adapters, interpretation, validation |
| `StadensFall.Speech` | Speech adapters (introduced at M10) |
| `StadensFall.Godot` | Godot host project, scenes, bindings |

No projects exist yet. They are created at M00-W01/W02 (tasks 1.3 and 1.4) after the toolchain is verified. The project count is a proposal and may be split or merged when dependency isolation justifies it.
