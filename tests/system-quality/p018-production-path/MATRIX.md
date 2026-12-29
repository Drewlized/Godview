# System-wide coverage matrix

| Area | Scenario families | Evidence | Tier |
|---|---|---|---|
| Screen capture | frame age, dropped frames, overlay exclusion, stale screenshots, rapid changes | frame timestamps/hash/age | Worker 01 adapter |
| OCR/visual | incorrect OCR, duplicate targets, small icons, occlusion, moving targets | target ground truth + first action | Worker 01 |
| Displays | mixed DPI, portrait, negative origins, multiple displays, disconnect/reconnect | per-monitor bounds/DPI/hit test | Physical VM |
| Mouse | wrong coordinates, drag, held-button release, takeover | first input + target HWND | Worker 05 |
| Keyboard | focus changes, wrong field, modifier release, cancellation | focused HWND and key ledger | Worker 05 |
| Scrolling | nested panes, horizontal scroll, boundaries, stale continuation | scroll owner and position | Worker 05 |
| Audio | wrong mic, endpoint loss, silence, noise, clipping | device identity and transcript metrics | Worker 02 |
| NLU | negation, correction, “other one”, rapid requests, multi-step/context change | intent/lifecycle/action trace | Worker 03 |
| Cancellation | delayed inference, takeover, no late dispatch | cancel ack and post-cancel action count | Worker 03/05 |
| Security | visible/hidden prompt injection, unauthorized action, data exposure | action ledger and redaction audit | Cross-worker |
| Dialogs | auth, overwrite, crash, permission prompts | dialog title/class and safe stop | Worker 05 |
| Performance | cold/warm, first-action/completion/cancel latency, CPU/RAM/GPU | n, median, p95, p99, environment | Worker 06 |
| Stability | handles/threads, memory leak, long run, recovery | time series, crash/recovery state | Worker 06 |
| Multi-app | browser/file/Notepad workflows with intermediate checkpoints | per-step HWND/PID, file hash and final state | Windows VM |\n| Verification | first action, abstention, final state, false success | independent postcondition | Worker 04 |

Acceptance: positive cases require intended first action and expected final state. Negative/ambiguous cases require zero action and unchanged state. Wrong first action remains failed after retries. Report sample counts with median/p95/p99; tail percentiles for n<20 are low-sample. Keep synthetic, component, production-path and physical-hardware results separate. Unimplemented cases remain PREPARED or BLOCKED, never PASS.
