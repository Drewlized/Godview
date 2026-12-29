# P0-18 production-path test package

Worker 04 · session `w04-prodqe-20261229-a7c91e`
Baseline: `5d2f75aa18db041e1229ec9a78c4a2d372a29542`

This directory is reserved for a system-wide production-path harness. The transferable implementation package is currently delivered as an external patch/ZIP pending coordinator application and review.

The harness drives the published Godview UI through its named UI Automation input control and observes Godview's real browser action against a disposable local gallery. It does not replace intent parsing, visual recognition, target selection, or action dispatch. It separately records the earliest physical pointer action and the eventual browser URL. Wrong first actions remain failures even if later navigation succeeds.

Package contents:
- `scenarios.json`: four synthetic positive, ambiguous, missing and injection scenarios.
- `p018/runner.py`: Windows UIA runner and disposable browser orchestration.
- `p018/fixture.py`: localhost-only synthetic gallery and append-only action event ledger.
- `p018/recorder.py`: first-action recorder.
- `p018/verifier.py`: independent first-action/final-state scoring.
- `p018/resources.py`: process RSS/CPU/thread sampler (prepared module; not yet integrated into runner).
- `FAILURE-TAXONOMY.md`, `MATRIX.md`, `requirements.txt`.

Run from the repository root after installing Python dependencies and publishing the app:
```powershell
python -m p018.runner --app artifacts/program/DrewOrbit.exe --out artifacts/p018 --scenario smoke-card
```

Status: package prepared; Python syntax and manifest smoke checks passed in the authoring environment. Windows UI Automation, Chromium/Chrome and Godview model-backed execution have not been run here. Those cases must be reported BLOCKED until executed in an isolated Windows VM. No production source, shared test, Popup.cs, Verify.cs, P0-08 or P0-09 file was changed.
