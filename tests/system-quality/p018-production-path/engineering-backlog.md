# P0-18 persistent engineering backlog

| Priority | Work item | Owner interface | State | Exit evidence |
|---|---|---|---|---|
| P0 | Publish harness and dedicated CI | Worker 04 | DONE-PUBLISHED | head commit + PR #11 |
| P0 | First-action, abstention and replay scoring | Worker 04 | DONE-COMPONENT | 9 deterministic local tests |
| P0 | Windows Release + isolated Offline.ps1 | Worker 04 | DONE-CI | CI run 52505864768, Windows Release and offline passed |
| P0 | Disposable Chromium fixture | Worker 04 | DONE-CI | CI run 52505864768 Chromium fixture passed |
| P0 | Hypothesis property invariants | Worker 04 | IN-CI | prior component install failed on unavailable Hypothesis 6.183.0; pin corrected to 6.179.0 |
| P0 | Production UIA path on isolated desktop with approved model | Worker 04/coordinator | BLOCKED-ENVIRONMENT | preflight + real run evidence |
| P0 | Stale screenshot/OCR/mixed DPI | Worker 01 | PREPARED | injected race + visual ground truth |
| P0 | Speech endpoint/silence/negation | Worker 02 | PREPARED | synthetic audio corpus + endpoint logs |
| P0 | Corrections/interruption/task lifecycle | Worker 03 | PREPARED | lifecycle trace + no late dispatch |
| P0 | Mouse/keyboard/scroll/takeover | Worker 05 | PREPARED | input trace + independent UI state |
| P1 | Cold/warm model and CPU/RAM/GPU soak | Worker 06 | PREPARED | telemetry + n>=20 latency samples |
| P1 | Multi-app checkpoints and recovery | Worker 04/all | PREPARED | per-step postconditions |

## Confirmed P0-18 CI issues
1. Initial Windows offline run failed at Paint target because hosted runner lacked a Paint catalog entry. Release compiled. Fixed by staging a temporary source copy and injecting the synthetic Paint catalog entry only there, following P0-11. Run 52505482558 then passed Windows Release/offline.
2. Component install failed in run 52505864768 because Hypothesis 6.183.0 was not published to the runner's package index; the index reported 6.179.0 as its newest version. Windows Release/offline and Chromium fixture passed in that run. Pin corrected to 6.179.0; this was a dependency pin defect, not a product defect.

No Windows production-path scenario has been executed. Hosted Windows is build/offline and Chromium-fixture only; live UIA needs an unlocked self-hosted desktop with label godview-interactive. Model readiness needs GODVIEW_TEST_MODEL_READY=1 and non-empty GODVIEW_MODEL_ASSET_DIR. GPU/VRAM, microphones, physical displays and overnight soak require separate hardware. Optional WPR GeneralProfile capture is opt-in and is not GPU telemetry.

Confirmed production defects against other workers: none. Worker regression scenarios and read-only commit review are in worker-regression-interfaces.md.
