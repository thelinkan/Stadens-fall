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

`StadensFall.Core`, `StadensFall.Application`, `StadensFall.Dialogue`, `StadensFall.Persistence`, `StadensFall.Time`, `StadensFall.Godot` and (task 2.8) `StadensFall.Content` exist. `StadensFall.Content` holds the package model, loader, schema layer (the JSON Schema library, only here and only behind `ISchemaValidator`), canonical printer, dependency resolver and typed behaviour registry, and references Core only. `Generation` and `Speech` are not created yet. The project count is a proposal and may be split or merged when dependency isolation justifies it.
