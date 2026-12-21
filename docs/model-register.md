# Model and runtime register

Register of local models and runtimes used by the project (OD-06). Weights are never stored in the repository (already covered by `.gitignore`). The game's dialogue model is **not chosen yet**: OD-07 stays open until M02 (task 3.1, M02-GATE). Entries below are for development spikes only.

## Models

| Field | `qwen2.5:0.5b` |
| --- | --- |
| Use | Task 1.5 connectivity spike only. Not the game's dialogue model. |
| Runtime tag | `qwen2.5:0.5b` (Ollama) |
| Ollama digest (ID) | `a8b0c51577010a279d933d14c2a8ab4b268079d44c5c8830c0a93900f1827c67` (`ollama list` shows `a8b0c5157701`) |
| Size | 397,821,319 bytes (397 MB) |
| Architecture | qwen2, 494.03M parameters, Q4_K_M, context length 32768 |
| Source | Ollama library, <https://ollama.com/library/qwen2.5>. Pulled with `ollama pull qwen2.5:0.5b`. |
| Licence | Apache License 2.0. **Verified** on this machine: `ollama show qwen2.5:0.5b --license` prints the Apache 2.0 text bundled with the model. |
| Repository | Not in the repository. Stored in the local Ollama model store. |
| Verified on | Development machine (Windows x86_64), Ollama 0.40.25 |

Note: licence terms for larger Qwen2.5 sizes differ (for example 3B uses a different licence). Re-verify the licence of any model considered at M02.

## Runtimes

| Runtime | Version | Licence | Source | Use |
| --- | --- | --- | --- | --- |
| Ollama | 0.40.25 (`/api/version`) | MIT, verified from <https://github.com/ollama/ollama/blob/main/LICENSE> ("Copyright (c) Ollama"). The installation also ships third-party notices (llama.cpp, cpp-httplib, Go). | <https://ollama.com> | Candidate runtime behind `IDialogueProvider` (OD-07, open). Installed per user, not redistributed with the game. |
