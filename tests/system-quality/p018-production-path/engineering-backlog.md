# P0-18 persistent engineering backlog

| Priority | Work item | Owner interface | State | Exit evidence |
|---|---|---|---|---|
| P0 | Publish harness and dedicated CI | Worker 04 | DONE-PUBLISHED | head commit + PR #11 |
| P0 | First-action and independent completion scoring | Worker 04 | DONE-COMPONENT | 8 local deterministic tests + CI component |
| P0 | Windows Release + isolated Offline.ps1 | Worker 04 | DONE-CI | CI run 52505482558, Windows Release and offline passed |
| P0 | Property-based invariants + disposable Chromium | Worker 04 | IN-CI | run 52506310671 pending |
| P0 | Production UIA path on isolated desktop with approved model | Worker 04/coordinator | BLOCKED-ENVIRONMENT | preflight + real run evidence |
| P0 | Stale screenshot/OCR/mixed DPI | Worker 01 | PREPARED | injected race + visual ground truth |
| P0 | Speech endpoint/silence/negation | Worker 02 | PREPARED | synthetic audio corpus + endpoint logs |
| P0 | Corrections/interruption/task lifecycle | Worker 03 | PREPARED | lifecycle trace + no late dispatch |
| P0 | Mouse/keyboard/scroll/takeover | Worker 05 | PREPARED | input trace + independent UI state |
| P1 | Cold/warm model and CPU/RAM/GPU soak | Worker 06 | PREPARED | telemetry + n>=20 latency samples |
| P1 | Multi-app checkpoints and recovery | Worker 04/all | PREPARED | per-step postconditions |

## Confirmed P0-18 harness issue
The first Windows offline run compiled Release successfully but the existing Offline.ps1 suite failed at the Paint target assertion because the hosted runner had no Paint catalog entry. This was a CI fixture/environment issue, not a confirmed product defect. Reproduction: run 52505081415, Windows job 162436523769, head 301f1197951d7a59c0bb317ed8eae873a2652150; dotnet publish passed, then Offline.ps1 failed with "Paint target and negative request". Fix: stage source/tests in RUNNER_TEMP and inject the synthetic Paint entry only into staged Apps.cs, following P0-11. Subsequent Windows Release/offline passed in run 52505482558.

No Windows production-path scenario has been executed. Hosted Windows is build/offline only; live UIA requires an unlocked self-hosted desktop with label godview-interactive. Model readiness needs GODVIEW_TEST_MODEL_READY=1 and non-empty GODVIEW_MODEL_ASSET_DIR. GPU/VRAM, microphones, physical displays and overnight soak require separate hardware. Optional WPR GeneralProfile capture is opt-in and is not GPU telemetry.

Confirmed production defects against other workers: none. Worker regression scenarios and read-only commit review are in worker-regression-interfaces.md.
