# P0-18 persistent engineering backlog

| Priority | Work item | Owner interface | State | Exit evidence |
|---|---|---|---|---|
| P0 | Publish harness and dedicated CI | Worker 04 | DONE-PUBLISHED | PR #11; exact head SHA recorded on PR |
| P0 | Harden verifier against false passes | Worker 04 | DONE-COMPONENT-LOCAL | 23 adversarial verifier tests; run-boundary audit required |
| P0 | Deterministic fault injection | Worker 04 | DONE-SIMULATED | 6 seeded tests; OS faults are signals only |
| P0 | Multi-app checkpoint simulation | Worker 04 / all | DONE-SIMULATED | 4 localhost/temp-file workflows; not native Windows UIA |
| P0 | Executable production-path scenarios | Worker 04 | BLOCKED-ENVIRONMENT | 4 definitions; 0 production-path verified |
| P0 | Real model usability | Worker 04 / coordinator | IMPLEMENTED-BOUNDED-PROBE-NOT-RUN | Actual UIA read-only page-grounding probe; isolated runner and approved model required |
| P0 | Dedicated runner safety | Worker 04 / coordinator | BLOCKED-VERIFICATION | Manual workflow_dispatch only; runner inventory/isolation still unverified |
| P1 | Worker 01 visual freshness/coordinate regression | Worker 01 adapter | SPECIFIED | Stale frame, generation fencing, negative origins, mixed DPI, OCR ambiguity, occlusion and dispatch-time invalidation |
| P1 | Worker 02 audio/conversation regression | Worker 02 adapter | SPECIFIED | Synthetic PCM/packet clock tests; no physical microphone |
| P1 | Worker 03 journal/recovery regression | Worker 03 adapter | SPECIFIED | Write-ahead journal, plan version, idempotency, restart and reconciliation |
| P1 | Worker 05 native scroll regression | Worker 05 adapter | SPECIFIED | Nested owner, axis, focus, takeover, lease and settlement |
| P1 | Worker 06 model/resource soak | Worker 06 adapter | SPECIFIED | Missing/corrupt assets, cancellation, memory/handle/thread growth and actual inference latency |
| P1 | Native Windows multi-app checkpoints | Worker 04 / coordinator | BLOCKED-ADAPTER | Disposable VM + per-process file-state verifier |
| P1 | Cold/warm and long-duration performance | Worker 04 / Worker 06 | NOT-MEASURED | n>=20 per condition, environment metadata, median/p95/p99 and resource growth |

## Confirmed harness defects and corrections

1. Initial Windows offline run lacked a Paint catalog entry; corrected using a temporary staged source copy only. Subsequent Windows Release/offline CI passed.
2. Component dependency pin 6.183.0 was unavailable in the Actions package index; corrected to 6.179.0 and CI #28 property tests passed.
3. The original first-action verifier lacked run-boundary evidence and could accept a pre-existing final URL or incomplete/stale event ledger. Hardened with per-run nonce, browser audit receipt, exact URL transition, complete sequence/count checks and timestamp validation. This was a quality-harness false-pass risk, not a confirmed Godview product defect.

## Evidence status

- CI #28 on previous P0-18 head `641098205f87e24956f707ad40a2fddbcee9e917`: component, Windows Release/offline and Chromium fixture jobs succeeded; production-path job skipped. https://github.com/Drewlized/Godview/actions/runs/52508212797
- New verifier/fault/multi-app/replay changes require fresh CI. Local deterministic selftest: 40 passed; localhost fixture smoke: 1 passed; compileall passed. Local Hypothesis package and Chromium browser binary are unavailable; do not claim those local checks passed.
- No production-path UIA, native Windows multi-app, microphone, GPU/inference performance, or overnight soak run has executed.
- GPU/VRAM unavailable is not zero.
- Confirmed production defects against Workers 01/02/03/05/06: none. Keep suspected interface gaps separate from confirmed defects.
