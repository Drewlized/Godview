# P0-18 persistent engineering backlog

| Priority | Work item | State | Exit evidence |
|---|---|---|---|
| P0 | Independent verifier: desktop/process/window identity, authenticated receipt, replay guard, late actions, external effects and abstention | COMPONENT-IMPLEMENTED; native collector NOT WIRED | 21 evidence tests; collector key must be external; desktop/process/browser coverage attested |
| P0 | Runner model usability probe | INVOKED-BEFORE-SCENARIOS; CI RETEST PENDING | Fresh heading answer, unchanged URL, zero fixture actions |
| P0 | Runner process-tree containment | IMPLEMENTED; Windows Job Object smoke PENDING | Suspended CreateProcess, assign to kill-on-close Job Object, then resume |
| P0 | Crash-resistant evidence | IMPLEMENTED; component CI RETEST PENDING | fsync + atomic replace; stale RUNNING manifests marked for review |
| P0 | Executable production path | BLOCKED-ENVIRONMENT | Four definitions; 0 production-path verified |
| P1 | Worker 01 independent regression | PINNED WINDOWS TEST ADAPTER ADDED | Exact PR #1 head tests run in disposable staging copy; no shared worker file edits |
| P1 | Worker 02 packet/capture regression | REVIEWED; TEST BUILD BLOCKER REPORTED | Frozen synthetic corpus locked by artifact and manifest SHA; independent held-out cases pending |
| P1 | Worker 03 durable orchestration / Paint differential | REVIEWED; CI CANCELLED | Matched baseline/candidate Windows runner comparison pending |
| P1 | Worker 05 native navigation and scroll | REVIEWED; CI QUEUED | Native WPF/UIA and duplicate-tab/redirect/provider-stall cases pending |
| P1 | Worker 06 whole-system performance | COMPONENT METRICS ONLY | Concurrent capture/OCR/ASR/inference/reasoning/native/playback run, n>=20 per condition, p50/p95/p99 |
| P1 | Whole-desktop independent collector | CONTRACT ONLY | ETW process lifecycle + UIA focus/structure + low-level input capture in disposable session; source completeness attestation |
| P1 | Native multi-app checkpoints | BLOCKED-ADAPTER | Disposable Windows VM + per-process independent state verifier |

## Confirmed failures and corrections

1. P0-18 component syntax regression: initial independent-evidence tests had a literal escaped newline before a method definition. CI run #45 failed with SyntaxError. Corrected in commit 6dafd03972b794494af0181dd937d14e047bab58; latest retest is pending.
2. Worker 02 probe compile failure: at 3619b37c9bcb8ef4f3216963fa4d5831d853ec9e, Program.cs fails CS0136 due local names cancelled and total. Same declarations remain in latest inspected head 1f0f10fa7ab57751e95403818c8e5de321fab447. Reported on PR #4; Worker 02 owns correction. This is a test-project build blocker, not a confirmed product runtime defect.
3. P0-18 runner readiness bug: static inspection found readiness used in result metadata without invoking probe_model. Corrected by invoking the bounded no-action probe before scenario execution; component retest pending.
4. Windows Job Object containment: suspended launch and kill-on-close containment added; hosted Windows smoke test is pending.

## Current P0-18 CI evidence

- Run #42 on coordinator head ea44db2910e05182a67b23d5bf3a594add4c7d59: component, Windows Release/offline and Chromium fixture all passed; production path skipped.
- Run #45 on 30a039ef7bef647cc0de266ba9f8bc3c07b805aa: component failed on the syntax regression above; Windows Release and Chromium fixture passed; production path skipped.
- Runs #46 and later contain subsequent fixes and are queued/pending; do not claim pass until job logs complete.
- Worker 02 frozen artifact: run 52517046873, artifact 18142683189, 192 synthetic WAVs, archive SHA-256 490743d3a7b2bd36e226d0e73025b61a1ea76857e82bb6fec7776b60f901f3c4, manifest SHA-256 645f1c15780ebb8950b27cb8e67d3ec9c6fa7213d27844bb08dacd2e89c2cf91. Exact source JSON remains unchanged.
- No production-path UIA, native multi-app, microphone, real inference/GPU performance, or overnight soak run has executed.
- No production source or other worker reservation files have been changed.
