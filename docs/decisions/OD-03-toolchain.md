# OD-03: Engine and language toolchain

Status: **Verified; follows the Technical Architecture proposals. No deviation, so no extra Owner approval is required** (Owner may review).
Task: 1.4 [M00-W02]. Requirements: R13.2 to R13.7, OD-03.

## Context

The engine direction (Godot) is selected. The version series (Godot 4), the .NET-enabled editor and C# are proposals that task 1.4 had to test. The test builds a minimal scene that calls the engine-independent Core, runs it, and produces and runs a Windows desktop export.

## Tested versions (pinned)

| Item | Version |
| --- | --- |
| Godot editor | **4.8 stable, .NET (mono) edition**, build string `4.8.stable.mono.official.6b1d9928d`, installed at `C:\Program Files\Godot_v4.8\` |
| Godot.NET.Sdk (project SDK) | 4.8.0 (`Sdk="Godot.NET.Sdk/4.8.0"`, restored from nuget.org) |
| GodotSharp / Godot.SourceGenerators | 4.8.0 (only `net10.0` in `lib/`) |
| Export templates | `4.8.stable.mono` (`windows_debug_x86_64.exe`, `windows_release_x86_64.exe`) |
| .NET SDK | 10.0.405 (`global.json`, `rollForward: latestFeature`) |
| .NET runtime | Microsoft.NETCore.App 10.0.16 (exported build bundles its own runtime, `coreclr.dll` 10.0.16xx) |
| Target framework | **net10.0** for all projects, including the Godot project |
| C# language | `LangVersion latest` |
| Test framework | xunit.v3 4.0.4 (Microsoft.Testing.Platform runner) |
| Property-testing library | CsCheck 5.0.2 |
| SQLite provider (task 1.6, not used by the Godot project) | Microsoft.Data.Sqlite 10.0.16 |
| Primary platform | Windows x86_64 desktop (the proposal in the Technical Architecture, tested as such) |

Godot 4.6.3 (standard, non-.NET) is also installed on the machine and was **not** used.

## What was verified

1. **Build.** `src/StadensFall.Godot/StadensFall.Godot.csproj` (Godot.NET.Sdk 4.8.0, net10.0, ProjectReference to `StadensFall.Core`) builds with the plain `dotnet` CLI: 0 warnings, 0 errors, with the repository-wide `TreatWarningsAsErrors`. It is part of `StadensFall.slnx`, so `dotnet build` at the repository root builds it.
2. **Run.** `Godot_v4.8-stable_mono_win64_console.exe --headless --path src/StadensFall.Godot -- --quit-after-ready` loads `Main.tscn` (a `Label` with "Stadens fall"), runs `Main.cs`, which reads `CoreMarker.AssemblyName` from Core, and exits with code 0. Output: `StadensFall.Godot: Core assembly = StadensFall.Core`.
3. **Export.** `--headless --path src/StadensFall.Godot --export-release "Windows Desktop" ../../exports/windows/StadensFall.exe` (preset in `export_presets.cfg`) succeeds, running `dotnet publish` and writing the exe, pck and a `data_StadensFall.Godot_windows_x86_64/` folder with the bundled .NET runtime and `StadensFall.Core.dll`.
4. **Exported run.** `exports/windows/StadensFall.exe --headless -- --quit-after-ready` printed the same Core line and exited with code 0.

Sizes: `StadensFall.exe` 104,797,696 bytes (about 100 MB, Godot mono release template), `.pck` 2,256 bytes, whole export folder about 182.5 MB (mostly the self-contained .NET runtime).

## Findings and trade-offs

- **net10.0 works.** Godot 4.8 ships GodotSharp for net10.0 only, and its tooling targets .NET 10. No retargeting of Core, Application or Persistence is needed, and `Directory.Build.props` stays as is. The comment in that file about possible retargeting no longer applies.
- **Godot needs its own `.sln`.** The export plugin refuses a project with C# files unless `StadensFall.Godot.sln` exists next to `project.godot`. The repository therefore keeps a small `src/StadensFall.Godot/StadensFall.Godot.sln` (Godot project plus Core) for the editor and export. The root `StadensFall.slnx` remains the solution for `dotnet build` and `dotnet test`. Both are intentional.
- **Namespace.** The host namespace is `StadensFall.Presentation`, not `StadensFall.Godot`: a namespace named `StadensFall.Godot` shadows the `Godot` namespace in generated code.
- **Export folder must exist** before a headless export, otherwise Godot reports that the export path does not exist.
- **Export template naming.** Only non-console Windows templates are installed, so the exported exe has no console wrapper. Output still reaches a redirected stdout when run headless.
- **Rendering.** `gl_compatibility` is set in `project.godot` for the minimal scene. The renderer decision belongs to later graphics tasks.
- **Godot may add `<TargetFramework>` to the csproj** when it first opens it (it did: `net10.0`, equal to the shared value). This is kept.
- **Package source.** Godot.NET.Sdk 4.8.0 restored from nuget.org. The editor also ships the same packages in `GodotSharp\Tools\nupkgs` for offline use.

## Not covered

- Native SQLite library inside a Godot export (task 1.6 follow-up; the Godot project does not reference Persistence yet).
- Linux/macOS targets, GPU rendering on a display (headless only), audio, input, performance budgets, editor-driven workflows beyond command line.
- A real window run of the exported build was not performed in this task.

## Decision

Confirm **Godot 4.8 stable (.NET edition), C#, .NET SDK 10.0.405, net10.0** as the pinned toolchain, with Windows x86_64 desktop as the primary initial target. This follows the proposals, so nothing is marked PENDING OWNER APPROVAL. No better alternative was evaluated or needed, and no binding requirement was found that Godot cannot meet in this scope. Changing the Godot version later requires re-running the build, run and export checks above and updating this record and `docs/development-setup.md`.
