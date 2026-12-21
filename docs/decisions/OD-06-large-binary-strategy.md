# OD-06: Large binary asset strategy

Status: **Approved by Owner**
Task: 1.2 [M00-W01]. Requirements: R1.4, R1.5, R12.3, R12.4.
Review point: M04-W02 (task 5.3), before significant asset production begins. Final application is checked again at 5.3.

## Context

The project will contain large authored binaries (Blender source files, large textures, audio, 3D models) and will use locally run AI models with large weight files. Large binaries in plain Git inflate the repository and slow every clone. Model weights are large, change independently of the game and carry their own licences. A decision is needed before significant binary production starts.

## Alternatives considered

| Option | Advantages | Disadvantages |
| --- | --- | --- |
| Plain Git for everything | No extra tooling. | Repository history grows permanently with each binary revision. Slow clones. |
| Git LFS for large binaries | Keeps history small. Works with the existing Git host and workflow. Binaries remain versioned with the code. | Requires Git LFS on every machine. Host storage and bandwidth quotas apply. |
| External asset store | No repository size or LFS quota concerns. | Assets are versioned separately from the code. Needs extra tooling and a separate synchronisation step. |

## Decision

- **Git LFS** is used for large version-controlled binary assets, particularly Blender source files (`.blend`), large textures, audio files and 3D models.
- **Ordinary Git** is used for source code, specifications, structured content (JSON and similar) and small assets.
- **Excluded from the repository:** generated caches, build artefacts, local settings, save files and AI model weights. The current `.gitignore` already excludes these (build output, Godot generated data, saves and databases, `/models/`, `/model-cache/`, `*.gguf`, `*.ggml`, `*.safetensors`, `*.pt`, `*.pth`, `*.ckpt`, user and editor settings, `.env` files).
- **AI models** are obtained separately, using documented versions, sources and licence information. These are recorded in a model register when models are selected at M02 (linked to OD-30).
- **Detailed tracking rules** (which extensions and size thresholds go to LFS, and the `.gitattributes` patterns) are reviewed at M04-W02 (task 5.3) before significant asset production begins.
- Git LFS storage and bandwidth usage are monitored.

## Consequences

- No `filter=lfs` lines are added to `.gitattributes` now, and Git LFS is not installed or enabled by this decision. They are added at task 5.3 after review.
- Contributors will need Git LFS installed once tracking is activated (noted in `docs/development-setup.md`).
- Model weights never enter source control. Reproducibility depends on the model register.
- LFS quota use must be watched. If it becomes a constraint, the external asset store alternative is reconsidered.
