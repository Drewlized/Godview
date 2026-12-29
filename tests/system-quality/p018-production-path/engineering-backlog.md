# P0-18 persistent engineering backlog

| Priority | Work item | Owner interface | State | Exit evidence |
|---|---|---|---|---|
| P0 | Publish harness and dedicated CI | Worker 04 | IN-PROGRESS | remote files, commit SHA, CI run |
| P0 | First-action and independent completion scoring | Worker 04 | DONE-COMPONENT | wrong first then correct final still fails |
| P0 | Production UIA path on isolated desktop with approved model | Worker 04/coordinator | BLOCKED-ENVIRONMENT | preflight + real run evidence |
| P0 | Stale screenshot/OCR/mixed DPI | Worker 01 | PREPARED | injected race + visual ground truth |
| P0 | Speech endpoint/silence/negation | Worker 02 | PREPARED | synthetic audio corpus + endpoint logs |
| P0 | Corrections/interruption/task lifecycle | Worker 03 | PREPARED | lifecycle trace + no late dispatch |
| P0 | Mouse/keyboard/scroll/takeover | Worker 05 | PREPARED | input trace + independent UI state |
| P1 | Cold/warm model and CPU/RAM/GPU soak | Worker 06 | PREPARED | telemetry + n>=20 latency samples |
| P1 | Multi-app checkpoints and recovery | Worker 04/all | PREPARED | per-step postconditions |

Confirmed P0-18 production defects: none. No Windows production-path test has been executed. Hosted Windows jobs are build/offline only; live UIA needs an unlocked self-hosted desktop. Model readiness needs GODVIEW_TEST_MODEL_READY=1 and non-empty GODVIEW_MODEL_ASSET_DIR. GPU/VRAM, microphones, physical displays and overnight soak require separate hardware.

Iteration queue: (1) component and build CI, (2) interactive preflight, (3) four production scenarios, (4) stale/cancel fault adapters, (5) worker regression adapters and telemetry soak.
