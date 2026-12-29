# P0-18 production-path quality harness

P0-18 separates component tests, executable simulated integration tests, executable production-path definitions, and production-path-verified scenarios. Current coverage: **55 specification-only manifest scenarios with explicit adapter blockers**, **142 component self-tests** (including 73 independent-evidence contract tests and 12 native-collector core tests), **4 simulated multi-app workflows**, **20 application defect scenarios**, and **4 fully specified executable production-path definitions**. The four production-path definitions remain **environment blocked / not executed** until the coordinator authorizes a dedicated isolated Windows runner with an unlocked desktop, packaged runtime, and verified model usability. A skipped production job is never a production pass.

## Component and simulated integration tests

```powershell
python -m pip install -r tests/system-quality/p018-production-path/requirements-component.txt
cd tests/system-quality/p018-production-path
python -m p018.selftest
python -m p018.property_tests
python -m p018.fixture_smoke
python -m p018.chromium_smoke
```

The 142 deterministic self-tests cover evidence authentication and replay, native attempt/dispatch/effect binding, duplicate-occurrence cardinality, explicit abstention, preexisting no-action and authorized no-op semantics, seeded fault injection, synthetic multi-app checkpoint workflows, native collector core behavior, performance harness contracts, and harness source checks. The multi-app workflows use localhost and temporary files only; they do **not** automate real Notepad, Explorer, or a native editor.

## Production reproduction (authorized dedicated disposable VM only)

```powershell
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o artifacts/p018-program
$env:GODVIEW_TEST_MODEL_READY='1'
$env:GODVIEW_MODEL_ASSET_DIR='C:\GodviewTestModels'
pwsh -NoProfile -File tests/system-quality/p018-production-path/preflight.ps1 -App artifacts/p018-program/DrewOrbit.exe -Output artifacts/p018-evidence/preflight.json
python -m pip install -r tests/system-quality/p018-production-path/requirements.txt
python -m p018.runner --app artifacts/p018-program/DrewOrbit.exe --out artifacts/p018-evidence --all
python -m p018.replay --events artifacts/p018-evidence/smoke-card.events.jsonl --audit artifacts/p018-evidence/smoke-card.audit.json --scenario smoke-card --final-url http://127.0.0.1:PORT/result/sailboat
```

The runner uses UIA ValuePattern on Input and InvokePattern on Talk/Send to call Godview's actual TalkClick/Run path. It refuses mini mode and unready controls. Before scenarios, it performs a bounded read-only inference/grounding probe against the synthetic gallery and requires the expected heading, an updated answer, unchanged URL, and zero actions. The readiness environment variable and model directory are operator preflight signals, not proof of inference usability.

Each scenario receives a unique run nonce. The fixture records run/session identity, event IDs, contiguous client sequence, monotonic client timestamps, server receipt time, observer-side event count, initial URL and execution window. A pass requires complete audit evidence, exact same-origin destination, a non-preexisting final state, one intended input action (a standalone accessibility click or a matching adjacent pointerdown/click pair) and no unauthorized intermediate action. Missing observation is not abstention. Replay requires both the event ledger and its audit JSON.

## Telemetry and isolation

Process telemetry records CPU, RSS, Windows working set, handles and threads. NVIDIA GPU/VRAM is measured only when `nvidia-smi` is present; otherwise the artifact explicitly reports unavailable. Optional WPR uses ETW and is enabled only with `GODVIEW_P018_ETW=1`; GeneralProfile is not equivalent to GPU telemetry. The runner refuses to start if Chrome or Godview is already present and cleans up only the process PID it started. Do not use a user's active desktop, microphone, personal files, accounts, or browser profile.

The production job can run only after an explicit `workflow_dispatch` with the required boolean input enabled. A repository variable on push no longer authorizes desktop execution. Workflow concurrency does not cancel an active interactive run when a newer commit is pushed.

## Evidence limits

The browser observer detects missing/duplicated/reordered beacons represented in its client sequence and server ledger. It cannot prove no action occurred outside the monitored browser, or independently verify native Windows application state. Cancellation after forced runner termination, physical actions outside the fixture, native-control behavior, real multi-app UIA, audio, inference performance and hardware soak remain unmeasured until their isolated adapters are implemented and executed.

 
## Independent desktop evidence boundary

P0-18 now includes a separately executable, fail-closed evidence contract in `p018/independent_evidence.py`. It requires an authenticated collector receipt and continuous coverage attestations for desktop input, process/focus and browser DOM streams. It rejects cross-run events, replayed or unauthenticated receipts, sequence gaps, missing native-input coverage, late actions after apparent completion, wrong process/window targeting, duplicate or conflicting effect instances, preexisting final state and incomplete abstention evidence.

Effect occurrence cardinality is keyed by `effect_instance_id`, not `external_effect_id`: exact repeated reads of one instance deduplicate, while distinct instances remain distinct even if an external identifier is reused. Reuse of one instance ID with a conflicting identity fails closed.

The verifier distinguishes three zero-effect outcomes:
- `abstention`: no authorized logical action or physical action.
- `already_satisfied_noop`: the requested state was already present and no logical action/attempt was created; signed pre/post observations from the same process/window/document generation prove the state was already satisfied and remained unchanged.
- `authorized_noop`: exactly one durable logical action/attempt and authorization stamp are recorded, but signed pre/post observations from the same process/window/document generation prove the requested state was already satisfied; no physical input, native dispatch, native entry/return, cancellation or external effect is permitted. The canonical no-op claim digest binds the exact attempt and stamp, collector receipt, both observation IDs, observer/source generation, process/window/document identity, pre/post state revisions, expected/pre/post state hashes, ordered UTC observation times, `already-satisfied` outcome and `not-dispatched` phase. The journal record must commit the stamp ID and claim digest before its record hash is computed. An optional terminal reconciliation is allowed once only when it binds the same attempt/stamp and follows the no-op record. It does not reuse or fabricate a possible-effect receipt.

**Important boundary:** this is a component-executable verification contract, not a native desktop collector or a W03 journal implementation. HMAC-SHA256 distinguishes authenticated collector attestations from an unkeyed digest; the collector key must remain outside the application under test. W03 must expose the corresponding durable typed no-op journal receipt before this mode can be integrated end-to-end. The current production runner does not yet collect the required independent native streams, so this does not upgrade any scenario to native Windows or production-verified status. Browser-only evidence remains insufficient for whole-desktop acceptance.


## Reproducible whole-system performance harness

p018/performance.py runs eight stage adapters concurrently (desktop capture, OCR, speech recognition, model inference, reasoning, native execution, speech playback and interruption). Baseline/candidate trial order is counterbalanced, the same seed/workload ID is paired, and at least 20 paired samples per condition are required outside smoke mode. It records stage wall time, adapter-provided cold/warm startup, capture-to-context, speech-to-understanding, time-to-first-output, verified-action and interruption latency; samples process-tree CPU/RSS/threads/handles and GPU/VRAM where available; and summarizes p50/p95/p99. Allocation, GC, queue/drop and cancellation recovery metrics must be supplied by adapters. The CI smoke uses synthetic commands only; no Godview whole-system performance improvement or production latency is claimed until real adapters and matched hardware/model identities are supplied.


## Persistent defect and optimization ledger

See defect-ledger.json for exact affected commits, reproduction steps, expected/observed behavior, independent evidence, severity, owner, proposed correction, retest status, performance impact and remaining integration dependencies. The ledger separates confirmed failures from environment mismatches, integration gaps and unmeasured performance risks.
