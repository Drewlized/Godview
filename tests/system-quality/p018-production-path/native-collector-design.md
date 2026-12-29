# P0-18 independent Windows evidence collector — implementation contract

Status: **DESIGN / INTERFACE CONTRACT ONLY**. No native collector is implemented or wired into the production runner. Synthetic signed events are contract fixtures, not evidence of OS execution.

## Trust boundary

The collector is a separately launched process/service in the disposable interactive test session. It must not import, call, or receive action-planning decisions from Godview. Godview may not write collector receipts, choose collector IDs, supply source-completeness claims, or access the signing key.

The coordinator/runner creates a fresh run nonce and expected application identity. The collector independently discovers process/window identities and subscribes to OS/browser observation sources. A separate verifier consumes the collector's signed receipt. Key material is provisioned outside the application-under-test process (prefer a dedicated certificate/private-key ACL or DPAPI-protected per-run secret held only by the collector account). The test-only HMAC key in unit fixtures is never a production trust root.

## Required independent streams

| Stream | Proposed Windows source | Required facts | Important limitation |
|---|---|---|---|
| Process lifecycle | Kernel ETW process provider / TraceLogging session owned by collector | PID, process creation time, image path, parent identity, start/exit, image hash where available | PID alone is not identity; bind PID + creation time + image |
| Foreground/window | WinEvent hooks (EVENT_SYSTEM_FOREGROUND, object create/destroy/focus/name change) plus GetWindowThreadProcessId | HWND, PID/process creation identity, thread, foreground transitions, window generation | HWND can be reused; maintain create/destroy generation |
| Accessibility | UIA event handlers and MSAA/IAccessible fallback in the disposable session | runtime ID, control type, automation ID, name/value hash where permitted, focus and structure events | Providers can stall, omit events or return stale elements; record timeout and provider identity |
| Physical input | Dedicated message-loop thread with WH_MOUSE_LL / WH_KEYBOARD_LL hooks | input kind, QPC timestamp, injected flags, target window identity, coarse coordinates; never capture arbitrary typed content | Hook callbacks can be delayed/dropped; record callback QPC and uncertainty, monitor hook health |
| Browser | Isolated Chromium CDP connection owned by harness, not the Godview action code | frame/document identity, navigation request/commit, URL origin/path, download lifecycle, DOM event metadata | DOM click is not proof of physical input; correlate with low-level input and window focus |
| Final state | Independent CDP readback plus UIA/process/file fixture readback as applicable | initial and final state value/hash, observation time, document/process identity | A final state alone does not prove how it was reached |

No stream may be marked complete merely because its subscription call succeeded. Each source must report start/end QPC, source-local sequence high-water, dropped/lost event counters, provider errors, stop reason and an explicit complete flag. Any ETW lost-event count, hook restart, UIA provider timeout or CDP disconnect invalidates the relevant coverage interval.

## Identity and time model

- Use QueryPerformanceCounter as the monotonic clock for local ordering; store raw QPC ticks and frequency.
- Correlate QPC to UTC at collector start and end, preserving the measured conversion uncertainty. Do not sort cross-source events by wall-clock timestamps alone.
- Preserve each source's local sequence. The merger assigns a global sequence only where ordering is provable; if timestamp uncertainty intervals overlap, retain a partial-order/ambiguous relation rather than inventing a total order.
- Bind every event to run_id, session_id, collector ID, source, source sequence, process creation identity and window generation where applicable.
- Distinguish physical_input, logical_action, dispatch_attempt, external_effect_observation, cancellation and state_observation. A DOM click, a low-level mouse event, a dispatch attempt and a navigation are not interchangeable.
- A repeated observation of one effect uses the same stable external_effect_id and identical semantic identity (effect_type, effect_key, task_generation). Different effect IDs are different effects even if the final URL is identical.

## Cancellation, delayed work and quiescence

The runner sends a run-scoped cancellation marker to the collector; it does not stop the collector immediately. The collector continues observing through the scenario's post-completion quiescence interval and records all late input, dispatch, navigation, download and speech/playback effects. Any action or dispatch after cancellation/final receipt is a failure, even if the requested final state was reached earlier. A task restart increments task_generation; repeated final speech is a second external effect, not an idempotent duplicate observation.

## Receipt and replay contract

The receipt binds the run/session, collector identity, source coverage intervals and loss counters, event count/high-water, canonical event digest, initial/final independent readbacks, execution window, quiescence end and issuance time. It is signed by the collector's external trust key. The verifier checks the signature, trusted collector identity, all required source coverage, event/source compatibility, semantic cardinality, exact effect identity and post-completion quiescence.

Receipt IDs are one-use and durably consumed before acceptance. Replay storage must use exclusive creation or a transactional database with durable commit; the same receipt must fail across process restarts. Receipt issuance follows the quiescence window, not the app's self-reported completion.

## Isolation and cleanup

- Dedicated unlocked disposable Windows VM/session; never attach hooks or ETW to the user's active desktop.
- Disposable browser profile and fixture-only applications; no external accounts, personal files, real microphone or user data.
- Exact process identity is PID + creation time + image path/hash; do not kill by process name.
- Launch fixture processes suspended, assign them to a per-run kill-on-close Job Object, then resume. Record assignment and termination results.
- ETW session and hook handles are per-run owned resources; stop only sessions created by this collector. Cleanup is idempotent and must not terminate unrelated processes or traces.
- Runtime/model readiness is a preflight gate. Missing model, stale package, locked desktop, wrong session, untrusted collector key or incomplete source coverage blocks production scenarios.
- Production execution remains disabled unless an authorized workflow dispatch explicitly enables it on the dedicated runner.

## Current validation boundary

The verifier now tests semantic event roles, exact transition cardinality, zero-effect abstention/no-op, same-effect multi-collector observations, different-ID duplicate effects, missing attribution, cancellation, late actions and repeated speech across task generations. These are synthetic verifier contract tests only. Native ETW/UIA/Win32/CDP collection, source-loss measurement, trust-key custody, clock-uncertainty calibration and real OS end-to-end validation remain outstanding.
