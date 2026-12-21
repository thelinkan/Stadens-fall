# OD-08: Provisional performance criteria, hardware candidates and profiling approach

Task 1.8 [M00-W04]. Requirements: R15.3, R67.2, R67.5, R67.6, R67.7. Decisions: OD-08, C-01.

## 1. Status

**Provisional (M00). Nothing in this document is a target.** It records candidate hardware, the dimensions that will be measured, the profiling approach and the decision points. No benchmark results are invented (R67.5), and no hardware target or numeric threshold is fixed before the stage that measures it (R67.7).

Owner-approved staging (C-01, OD-08, resolved; R67.6):

| Stage | Output | Owner approval |
|---|---|---|
| M00-W04 (this document) | Provisional criteria, hardware candidates, profiling approach | Not a target, recorded for review |
| M02-GATE (task 3.18, with task 3.3) | Initial local-AI benchmark (naturalness, response time, hardware) | Required at task 3.3 |
| M04-W06 (tasks 5.8, 5.9) | Final combined rendering and local-AI targets from measured results | Required at task 5.9 |

Later re-measurement against the approved targets happens at M06, M08, M10 and M12 with representative resident counts (R67.3).

## 2. Hardware candidates

### 2.1 Candidate (a): development machine, one candidate

Read with read-only queries. No load test was run. Serial numbers and personal identifiers are not recorded.

| Item | Value | Source |
|---|---|---|
| CPU | AMD Ryzen 7 5825U with Radeon Graphics | `Win32_Processor` |
| Cores / threads | 8 / 16 | `Win32_Processor` |
| RAM | 16,487,870,464 bytes (about 15.4 GiB usable, 2 x 8 GiB modules, DDR4 type code 26, 3200 MT/s) | `Win32_ComputerSystem`, `Win32_PhysicalMemory` |
| GPU | AMD Radeon (TM) Graphics (integrated, Ryzen APU), driver 31.0.21924.7001 | `Win32_VideoController` |
| Dedicated GPU memory | 536,870,912 bytes (512 MiB) | `Win32_VideoController.AdapterRAM` and registry `HardwareInformation.qwMemorySize`, both agree. This is the integrated GPU's reserved carve-out. The GPU also uses shared system RAM, the amount available to it was not measured. |
| Discrete NVIDIA GPU | None detected. `nvidia-smi` is not installed or not on the path. | `nvidia-smi` lookup |
| OS | Microsoft Windows 11 Home, version 10.0.26300 | `Win32_OperatingSystem` |
| Disk | One physical disk, SSD on NVMe, about 1 TB | `Get-PhysicalDisk` |

Consequences recorded as facts about this candidate: it has no discrete GPU, so rendering and local inference share one integrated GPU's memory path and system RAM. Whether Ollama uses the GPU on this machine was not checked and is part of the M02 measurement.

### 2.2 Candidate (b): minimum candidate (class only)

A lower-end machine that the Owner may decide to support. **No model, specification or number is chosen here.** To be selected at M02/M04 from measured results.

### 2.3 Candidate (c): recommended candidate (class only)

A mid-to-higher-end machine on which the intended experience (rendering plus local dialogue) is comfortable. **No model, specification or number is chosen here.** To be selected at M02/M04 from measured results.

### 2.4 Open questions (decided at M02 and M04)

1. Is CPU-only inference viable for player-facing interview answers, or is a GPU a requirement?
2. How is VRAM (or shared memory on integrated GPUs) divided between rendering and the local model?
3. What RAM budget remains for the game once the model and runtime are loaded?
4. Does the speech work of M10 add a third consumer of the same resources?
5. Which model size and quantisation fit the supported hardware at acceptable Swedish quality (M02, OD-07)?
6. Is the model kept loaded while the game runs, and what does that cost in idle memory?
7. Which operating systems are supported at release (M12, task 13.6)? Only Windows has been exercised so far.

## 3. Provisional criteria (dimensions, no numeric targets)

Each dimension is measured from actual runs only (R67.5). Thresholds are set at the stage in section 6, from those measurements, with Owner approval.

| Dimension | What is measured | Notes |
|---|---|---|
| Interview answer latency | Time from submitted question to a complete, validated answer. Report p50 and p95, cold (model not loaded) and warm (model loaded) separately. | Primary player-facing AI criterion. Includes semantic validation cost once it exists (M02). |
| Time to first output | Time to first token, if streaming is used | Only if streaming is adopted. |
| Generation speed | Tokens per second (prompt evaluation and generation separately) | From provider timing fields. |
| Model load time | Time to load the model into memory from cold | Also reported as the cost of the first interview. |
| Memory during inference | RAM and VRAM or shared GPU memory, idle versus during generation, peak | Model plus game together at M04. |
| Frame time | p95 and p99 frame time while inference runs, and while it is idle | Compared against the same scene without inference. |
| Hitches | Count and duration of frames well above the median, during inference, loading and saving | Threshold defined at M04. |
| CPU and GPU utilisation | Per process, during rendering only, inference only, and both | Shows contention. |
| Save and load time | Snapshot save and restore, with representative content and resident counts | Storage direction from OD-04 and OD-05. |
| Startup time | Process start to interactive main menu | Cold and warm. |
| Export size | Size of the exported build (excluding models) | See section 5 for the current size. |
| Model disk footprint | Size of model weights and runtime on disk | Distribution policy is decided at task 13.6. |
| Asset budgets | Draw calls, triangles, texture memory in the reference scene | Proposed at task 5.8, approved at 5.9. |

**Requirements that are already fixed and apply regardless of measurements:**

- Technical waiting time (local inference, speech processing, loading and saving latency, hardware speed) never costs game time as such (R57.6). Background processing the player is not awaiting does not pause the world automatically (R57.7). Measurements of latency are therefore reported in wall-clock time, separate from simulated time.
- Timings are reported from actual runs only, and no fabricated or unperformed result is referenced (R67.5).
- Optimisation that reduces simulation or visual fidelity must preserve authored observations and world invariants (R67.4).
- An empty reference street is not sufficient evidence for combined performance (R67.1).

## 4. Profiling approach

### 4.1 Tools

| Area | Tool |
|---|---|
| Godot rendering and scripts | Godot built-in profiler, visual profiler and monitors, the `Performance` singleton (frame time, draw calls, memory), and `--print-fps` |
| .NET code | `dotnet-counters` (GC, allocation, thread pool) and `dotnet-trace` for CPU hot spots |
| Local model (Ollama) | Timing fields in the `/api/generate` response: `total_duration`, `load_duration`, `prompt_eval_count`, `prompt_eval_duration`, `eval_count`, `eval_duration` (durations in nanoseconds). Tokens per second is derived as `eval_count / eval_duration`. |
| System | Windows Task Manager or Performance Monitor (PerfMon) for CPU, RAM and GPU engine/memory. `nvidia-smi` on machines with an NVIDIA GPU. For AMD or integrated GPUs, Task Manager GPU counters. |
| Wall-clock | `Stopwatch` around the provider call, so the adapter-level latency can be compared with the model's own fields |

These tools are not installed by this task. Installing or choosing them is part of the M02 and M04 work.

### 4.2 Recording each measurement

Every recorded result states: the machine (candidate label and the specification as in section 2), OS version, Godot, .NET, Ollama and driver versions, model name and digest, quantisation, prompt and corpus identifier, cold or warm, number of runs, and the statistic reported (median, p95, p99, maximum). A single run is labelled as one run and never presented as a percentile.

### 4.3 Where results go

Measured results go in `docs/benchmarks/`, one file per benchmark run set, referenced from `docs/milestone-tracker.md`. The folder does not exist yet and is created when the first benchmark is run (M02). Raw logs that are large are kept out of version control (OD-06).

### 4.4 Separation from the fast run

Benchmarks run in a separate evaluation harness and never in the fast deterministic command or in CI (R15.2). The existing real-model suite is already excluded by the `Category=LocalInference` trait and the `STADENSFALL_RUN_LOCAL_INFERENCE` environment variable (task 1.7).

## 5. Measured facts already available

These are indicative values recorded earlier. They are **not benchmarks**.

| Fact | Value | Source |
|---|---|---|
| Cold first-call latency, `qwen2.5:0.5b` on Ollama 0.40.25 | 4,535 ms, one run, includes model load. The model is a small connectivity-spike model and is not representative of the intended dialogue model. Machine: the development machine, hardware as in section 2.1. | `docs/milestone-tracker.md` task 1.5 entry, `docs/decisions/OD-07-provider-interface-direction.md` |
| Exported Windows build | `StadensFall.exe` 104,797,696 bytes, export folder about 182.5 MB (a minimal scene, .NET runtime included) | `docs/milestone-tracker.md` task 1.4 entry, `docs/decisions/OD-03-toolchain.md` |
| Native SQLite library size | 2,008,576 bytes | Task 1.6 record, `docs/decisions/OD-04-OD-05-direction.md` |

Nothing else has been measured. In particular there are no frame-time, memory, save/load, startup or warm-latency measurements.

## 6. Decision points and verification plan

| Decision point | Tasks | What is produced | Owner approval |
|---|---|---|---|
| M02-GATE | 3.3 (Owner reviews the Swedish corpus and approves the initial benchmark criteria), 3.18 (gate: an actual local model, naturalness and response time meeting the approved benchmark; a mock provider alone cannot satisfy it) | First measured AI latency, memory and hardware observations on at least the development machine, and the approved initial local-AI benchmark | Required at 3.3 |
| M04-W06 | 5.8 (measure combined rendering and real-model performance with representative residents and the M02 model, report measured values only, propose initial supported hardware, responsiveness and asset-budget targets), 5.9 (Owner reviews the reference scene and approves the combined performance targets), 5.10 (gate requires a measured combined-performance report) | Final combined targets derived from measurements | Required at 5.9 |
| Re-measurement | M06, M08, M10, M12 (R67.3) | Results against the approved targets | Deviations reported to the Owner |
| M12 release hardware decision | 13.6 (supported hardware, distribution channel and update policy, using the measured results from 5.8, 9.5, 11.7 and 12.8) | Supported hardware list | Required at 13.6 |

Verification: at each stage the report must show the recorded machine, versions and run counts (section 4.2). A stage is not accepted if it contains a figure with no corresponding run.
