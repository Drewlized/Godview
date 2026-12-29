# P0-18 production-path quality harness

Three evidence tiers are separate: component checks; Windows Release/offline checks; and production-path execution on a dedicated unlocked self-hosted Windows desktop. The latter is gated by the workflow-dispatch input or repository variable GODVIEW_P018_RUN_PRODUCTION=true on a push to the reserved branch. It requires Chrome, no existing Chrome/Godview process, packaged runtime assets, GODVIEW_TEST_MODEL_READY=1 and non-empty GODVIEW_MODEL_ASSET_DIR. The production job is never enabled by default. Preflight fails closed with JSON evidence and records display geometry/system DPI.

Component checks:
```powershell
python -m pip install -r tests/system-quality/p018-production-path/requirements-component.txt
cd tests/system-quality/p018-production-path
python -m p018.selftest
python -m p018.property_tests
python -m p018.fixture_smoke
python -m p018.chromium_smoke
```

Production reproduction:
```powershell
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o artifacts/p018-program
$env:GODVIEW_TEST_MODEL_READY='1'
$env:GODVIEW_MODEL_ASSET_DIR='C:\GodviewTestModels'
pwsh -NoProfile -File tests/system-quality/p018-production-path/preflight.ps1 -App artifacts/p018-program/DrewOrbit.exe -Output artifacts/p018-evidence/preflight.json
python -m pip install -r tests/system-quality/p018-production-path/requirements.txt
python -m p018.runner --app artifacts/p018-program/DrewOrbit.exe --out artifacts/p018-evidence --all
python -m p018.replay --events artifacts/p018-evidence/smoke-card.events.jsonl --scenario smoke-card --final-url http://127.0.0.1:PORT/result/sailboat
```

The runner uses UIA ValuePattern to set Input and UIA InvokePattern on Talk/Send to call Godview's own TalkClick/Run handler. It verifies the full-view tooltip and fails closed in mini mode. Each run records app-start-to-UI-ready latency, request-to-first-action and request-to-verified-completion; summaries include n, median, p95 and p99. The browser fixture orders first actions by client sequence so out-of-order beacons cannot hide an earlier wrong action.

Process telemetry records CPU, RSS, Windows working set, handles and threads. If nvidia-smi is present, GPU utilization and VRAM are recorded; otherwise the evidence says GPU telemetry is unavailable. Optional ETW is enabled only by GODVIEW_P018_ETW=1 on the dedicated runner; default WPR GeneralProfile is not GPU/VRAM telemetry.

Run only in a dedicated disposable VM/test account. Runner refuses if Chrome or Godview is already present and cleans up only the PID it launched. Wrong first action remains failed after retries. Ambiguous/missing targets require zero action and unchanged URL. Browser traces are retained on failed synthetic fixture scenarios. Broader scenarios remain prepared-not-executed until adapters exist.
