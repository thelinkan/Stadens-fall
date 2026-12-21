# OD-07 (direction): dialogue provider interface

Task 1.5 [M00-W03]. Status: **direction recorded; OD-07 (model and runtime choice) stays OPEN** until M02 (task 3.1, M02-GATE). This follows the technology proposal (Ollama candidate behind `IDialogueProvider`, alternatives llama.cpp server or an embedded runtime). There is no deviation, so no extra Owner approval is needed (Owner may review).

## Direction

- The game talks to a local model only through `IDialogueProvider` in `StadensFall.Application` (`Dialogue/`). The runtime adapter lives in the infrastructure project `StadensFall.Dialogue`.
- **Interface shape (spike level).** `GenerateAsync(GenerateRequest, CancellationToken)` returning `ProviderResult<GenerateResponse>`, and `ProviderInfo Info` (endpoint and model id). Requests and responses are immutable records holding values only: no game-state reference, no command execution (R36.4). Task 3.1 replaces `GenerateAsync` with `InterpretAsync` and `RealiseAsync` and extends `ProviderInfo` and the structured outputs (design.md section 9). `ProviderResult<T>`, `ProviderFailureKind` and the allow-list are intended to carry over.
- **Failure categories.** Expected failures are results, not exceptions: `Unavailable` (connection refused, HTTP 404, 429, 5xx), `Timeout`, `Cancelled`, `Malformed` (not JSON or no `response` string), `Rejected` (non-local endpoint, invalid configuration, other HTTP 4xx). Player-facing Swedish messages are built above this layer (R41.3).
- **Allow-list (R36.2).** `LocalEndpointPolicy` accepts only `http`/`https` URLs whose host is the literal name `localhost` or a literal loopback IP (127.0.0.0/8, `::1`). It does no name resolution and rejects user-info, LAN addresses, public hosts, non-loopback IPv6 and other schemes. Validation runs in `OllamaDialogueProvider.Create`, before any connection exists. The default HttpClient additionally connects to loopback addresses only, so a hosts-file entry for `localhost` cannot redirect traffic.
- **No cloud fallback (R36.3).** There is no secondary endpoint and no retry on another host. If the local provider fails, the caller gets a failure result and must not fabricate an answer.
- **Replaceability (R36.6).** Another runtime (llama.cpp server, embedded runtime) implements `IDialogueProvider` in its own adapter. Swapping model or runtime changes `ProviderInfo` and configuration only. The adapter uses the BCL `HttpClient` and `System.Text.Json`, so no provider SDK is pinned.
- **Layering (R16.1).** Core and Application reference no HTTP client or provider SDK. Architecture tests in `StadensFall.Dialogue.Tests` assert this, and the existing forbidden list in `ArchitectureTests` covers provider SDK names.

## What was tested

- Fast suite (no network beyond a refused loopback connection): allow-list accepts/rejects (21 cases); adapter against a fake handler for success, request body containing only passed values, connection failure, timeout, caller cancellation, pre-cancelled token, malformed bodies, HTTP status mapping, rejection before any client use; architecture checks.
- Real endpoint (gated by `STADENSFALL_RUN_LOCAL_INFERENCE=1`, skipped by default so `dotnet test` stays fast, R15.2): `qwen2.5:0.5b` on Ollama 0.40.25 returned a non-empty answer. Recorded in `docs/milestone-tracker.md`.

## Limitations

- Connectivity only. No streaming, no structured output, no interpret/realise split, no prompt design, no quality or latency evaluation (the model is far too small to say anything about dialogue quality).
- Only the Ollama `/api/generate` shape is covered. Only one machine and OS were used.
- The loopback-only connect callback is checked by one real refused-connection test, not by a test with a hostile hosts file.
- The test that no outbound non-local connection happens in ordinary play (R74.5) belongs to later work.

## Still open

OD-07 (which model and runtime ship) and OD-30 are decided at M02 against the evaluation in task 3.1 and M02-GATE. Model licences must be re-verified then (`docs/model-register.md`).
