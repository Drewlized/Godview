# P0-18 persistent engineering backlog

| Priority | Work item | Owner interface | State | Exit evidence |
|---|---|---|---|---|
| P0 | Publish harness and dedicated CI | Worker 04 | DONE-PUBLISHED | PR #11 head commit |
| P0 | First-action, abstention, replay and beacon ordering | Worker 04 | DONE-COMPONENT | 10 deterministic local tests |
| P0 | Windows Release + isolated Offline.ps1 | Worker 04 | DONE-CI | run 52505864768 Windows Release/offline passed |
| P0 | Disposable Chromium fixture | Worker 04 | DONE-CI | run 52505864768 Chromium fixture passed |
| P0 | Hypothesis property invariants | Worker 04 | IN-CI | pin 6.179.0 after unavailable 6.183.0 |
| P0 | Production UIA path on isolated desktop with approved model | Worker 04/coordinator | BLOCKED-ENVIRONMENT | preflight + real run evidence |
| P0 | Stale screenshot/OCR/mixed DPI | Worker 01 | PREPARED | injected race + visual ground truth |
| P0 | Speech endpoint/silence/negation | Worker 02 | PREPARED | synthetic audio corpus + endpoint logs |
| P0 | Corrections/interruption/task lifecycle | Worker 03 | PREPARED | lifecycle trace + no late dispatch |
| P0 | Mouse/keyboard/scroll/takeover | Worker 05 | PREPARED | input trace + independent UI state |
| P1 | Cold/warm model and CPU/RAM/GPU soak | Worker 06 | PREPARED | telemetry + n>=20 latency samples |
| P1 | Multi-app checkpoints and recovery | Worker 04/all | PREPARED | 4 scenarios added; per-step postconditions pending Windows VM adapter |

## Confirmed P0-18 CI issues
1. Initial Windows offline run lacked Paint catalog entry; fixed via temporary staged source copy only. Subsequent Windows Release/offline passed.
2. Component dependency pin 6.183.0 was unavailable; package index reported 6.179.0. Pin corrected; latest CI pending.

No Windows production-path scenario has been executed. Hosted Windows is build/offline and Chromium-fixture only; live UIA needs an unlocked self-hosted desktop with label godview-interactive. Model readiness needs GODVIEW_TEST_MODEL_READY=1 and non-empty GODVIEW_MODEL_ASSET_DIR. GPU/VRAM is collected only when nvidia-smi is available; otherwise marked unavailable. Microphones, physical displays and overnight soak require separate hardware. Optional WPR GeneralProfile capture is opt-in.

Confirmed production defects against other workers: none. Worker regression scenarios and read-only commit review are in worker-regression-interfaces.md.
