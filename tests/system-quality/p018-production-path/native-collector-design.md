# P0-18 independent Windows evidence collector — implementation contract

Status: **DESIGN + SYNTHETIC CORE; NATIVE ADAPTERS NOT IMPLEMENTED**. A pure, synthetic-testable collector core now models run-scoped process/window identity, HWND generations, QPC/UTC uncertainty, source coverage/loss, cancellation fencing, bounded metadata and canonical digests. It does not subscribe to Windows APIs or produce trusted OS evidence. Synthetic fixtures are not evidence of OS execution.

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
- A repeated observation of one effect uses the same stable external_effect_id, collector-derived effect_instance_id and identical semantic identity (effect_type, effect_key, task_generation, action_id). Different external effect IDs are different effects even if the final URL is identical. Reusing one external_effect_id for distinct effect_instance_id values, or reusing one instance ID under different external IDs, fails closed. Every scenario explicitly declares expected_effects; zero-effect scenarios use an explicit empty list.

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


## Incremental implementation boundary — 2026-12-29

Implemented in `p018/collector_core.py` (synthetic fixtures only):

- Immutable process identity binds run ID, PID, process-creation QPC, executable path and SHA-256. PID reuse creates a different identity.
- Window identity binds HWND to the process identity and a per-run HWND generation. Destroy/recreate with the same handle increments the generation; stale destroy calls are rejected.
- QPC-to-UTC calibration uses a bracketed QPC sample, preserves base uncertainty and requires an explicit caller-supplied holdover drift bound. Event order is not inferred when uncertainty intervals overlap.
- Source coverage tracks start/end, event count, monotonic source-local timestamps, loss count and explicit gaps. Any loss invalidates completeness.
- Cancellation and final-sequence fences reject post-cancel actions and post-receipt events.
- Bounded metadata rejects common personal-content fields, nested/binary payloads and oversized strings. No key values, typed text or clipboard content are captured.
- Canonical event digest is deterministic. external_effect_id and effect_instance_id are validated before event canonicalization/digesting and before deduplication. This is an integrity primitive, not authentication or a signature.

Eight synthetic core regressions are included in the component suite. The core is not an ETW, WinEvent, UIA/MSAA, Chromium CDP or input-hook collector; it has no signing service and does not establish independent source completeness. Those remain explicit blockers.

## API research and adapter choices

- **ETW:** use the Windows kernel process provider for process start/stop and retain ETW session loss counters. ETW has separate controller/provider/consumer roles; WPR/WPA are useful for performance traces, not substitutes for a purpose-built evidence collector. Candidate .NET consumer: Microsoft.Diagnostics.Tracing.TraceEvent (pin exact NuGet version and source commit before integration). References: https://learn.microsoft.com/en-us/windows/win32/ETW/about-event-tracing ; https://learn.microsoft.com/en-us/windows/win32/ETW/event-trace-properties ; https://github.com/microsoft/perfview/blob/main/documentation/TraceEvent/TraceEventLibrary.md
- **Foreground/focus:** SetWinEventHook for EVENT_SYSTEM_FOREGROUND and EVENT_OBJECT_FOCUS, scoped to the disposable test session; resolve HWND to PID/thread and process creation identity. Reference: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook
- **Accessibility:** prefer UI Automation event subscriptions with narrow TreeScope and cached properties; retain MSAA as a fallback only for providers that lack adequate UIA coverage. References: https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-eventsforclients ; https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-msaa
- **Time:** use QPC for local ordering and GetSystemTimePreciseAsFileTime for UTC correlation; preserve calibration uncertainty and a measured/declared holdover bound. Do not sort events by UTC alone. Reference: https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps
- **Input:** do not enable global low-level keyboard/mouse hooks until the dedicated authorized runner exists. If needed, run on a dedicated message-loop thread, record only event kind/injected flag/coarse target metadata, never text or clipboard. Windows documents callback timeout and hook-removal hazards; evaluate Raw Input before using low-level hooks. Reference: https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc
- **Containment:** per-run Job Object with KILL_ON_JOB_CLOSE and exact process identity; never terminate by process name. Reference: https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects

## Benchmark framework shortlist

BrowserGym is the preferred adapter candidate for unifying browser task execution and benchmark reporting; its ecosystem includes WebArena and VisualWebArena. OSWorld remains the complementary real-computer benchmark reference, including current Windows guest task assets. Use their evaluation ideas and task formats, not unpinned code or datasets; review each exact commit, dataset and dependency license before copying. References: https://github.com/ServiceNow/BrowserGym ; https://github.com/web-arena-x/webarena ; https://github.com/web-arena-x/visualwebarena ; https://github.com/xlang-ai/OSWorld


## Cross-collector occurrence correlation — explicit fail-closed boundary

The current receipt schema authenticates exactly one `collector_id` with one HMAC trust key. An `observer_id` on every external-effect observation must equal that authenticated collector identity. An event claiming a second observer is rejected as `UNSUPPORTED_MULTI_OBSERVER_CORRELATION`; identical `external_effect_id` or `effect_instance_id` values do not authorize deduplication across collectors. This avoids treating a matching opaque token as proof that two physical observations describe one occurrence.

A future multi-collector design must use separately provisioned per-collector keys and signed, source-local observation envelopes; bind each observation to run/process lifetime, HWND generation, document/navigation identity, monotonic QPC interval and uncertainty, and causal input/dispatch identity; reconcile source-specific native IDs through a bounded correlation record; and reject any one-to-many or overlapping ambiguous match. Simultaneous identical transitions must remain separate occurrences unless a unique causal mapping exists. The current implementation does not provide this protocol, collector restart recovery or per-source authenticated envelopes. No multi-collector acceptance claim is made.


## Collector restart contract

A synthetic `CollectorSessionRegistry` now assigns monotonically increasing per-run/per-collector session generations, rejects nonce reuse and overlapping active sessions, requires QPC start time to advance, and chains the next session to the prior final receipt digest. The regression checks restart generation, digest continuity, nonce replay and stale-stop rejection. This is a pure state-machine contract only; it does not detect an actual Windows process crash, persist the registry durably, or authenticate a native collector restart. Those remain adapter/service work.


## Refined adapter requirements from current Microsoft and Chromium documentation

1. **ETW completeness gate.** A controller must query the active session with `ControlTrace(EVENT_TRACE_CONTROL_QUERY)` and retain `EventsLost`, `LogBuffersLost` and `RealTimeBuffersLost`. The consumer must also retain buffer callback loss information. Any nonzero loss counter, missing consumer interval or callback queue overflow marks the corresponding source interval incomplete and invalidates acceptance. Configure explicit `MaximumBuffers`, buffer size and disk cap; do not silently treat a bounded/circular trace as complete. Keep one real-time consumer thread per session and drain into a bounded queue. References: https://learn.microsoft.com/en-us/windows/win32/ETW/about-event-tracing ; https://learn.microsoft.com/en-us/windows/desktop/ETW/event-trace-properties ; https://learn.microsoft.com/en-us/windows/desktop/ETW/consuming-events
2. **WinEvent callback discipline.** Scope `SetWinEventHook` to the test process/thread where possible, use `WINEVENT_OUTOFCONTEXT` on a dedicated message-loop thread, and capture only foreground/focus/window identity metadata. Callbacks can be re-entered; they must enqueue immutable bounded records and avoid blocking COM/UIA work. Detect callback queue overflow and mark source loss. References: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook ; https://learn.microsoft.com/en-us/windows/win32/winauto/event-constants
3. **UIA thread and event lifecycle.** Use one dedicated COM MTA thread for UIA element access and event registration/removal; do not register/unregister from multiple threads. Prefer event-handler groups where supported, narrowly scope TreeScope, and use cache requests for required properties. Treat COM apartment shutdown, provider exceptions, stale elements and failed unsubscription as coverage gaps. MSAA remains a fallback only with explicit provider/coverage classification. References: https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-threading ; https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-eventsforclients ; https://learn.microsoft.com/en-us/windows/win32/api/uiautomationclient/nf-uiautomationclient-iuiautomationeventhandlergroup-addautomationeventhandler
4. **CDP occurrence mapping.** Persist requestId, loaderId, frameId, monotonic timestamp and wallTime from `Network.requestWillBeSent`, plus redirectResponse and initiator metadata. Correlate with Page frame navigation events, but do not count requestWillBeSent as committed navigation: redirects can produce multiple events, same-document navigation may retain the previous loaderId, the started URL may differ from final URL, and navigation can be cancelled. Require final frame/document identity plus independent final URL readback. References: https://chromedevtools.github.io/devtools-protocol/tot/Network/ ; https://chromedevtools.github.io/devtools-protocol/tot/Page/
5. **Clock discipline.** QPC/Stopwatch is the ordering clock and is not synchronized to UTC. Bracket UTC samples with QPC before/after, retain half-bracket plus calibration residual as uncertainty, and avoid ordering claims where intervals overlap. Use GetSystemTimePreciseAsFileTime only for UTC correlation, not duration. References: https://learn.microsoft.com/en-us/windows/desktop/sysinfo/acquiring-high-resolution-time-stamps ; https://learn.microsoft.com/en-us/windows/desktop/api/sysinfoapi/nf-sysinfoapi-getsystemtimepreciseasfiletime
6. **Containment.** Assign every disposable process at creation to a per-run Job Object configured with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`; record process creation identity, not PID alone. Close the last job handle only after evidence publication and cancellation fencing. Reference: https://learn.microsoft.com/en-us/windows/desktop/ProcThread/job-objects

These constraints are design/implementation requirements, not claims that any native adapter has been delivered.


## First native adapter boundary: ETW process lifecycle (compile-only)

A separate Windows-only adapter project now uses Microsoft.Diagnostics.Tracing.TraceEvent 4.0.2 to subscribe to kernel ProcessStart/ProcessStop. The adapter requires explicit construction through Start, an elevated isolated test process, and a caller-supplied allowlist of 1–64 PIDs. It copies only PID, parent PID, process name, QPC and local sequence; command lines and arguments are deliberately excluded. Events flow through a bounded Channel; failed TryWrite increments an explicit collector-drop counter. SnapshotLoss reports TraceEventSession.EventsLost and queue drops; an unavailable loss query returns unknown and cannot yield complete coverage. Dispose stops the ETW session and waits a bounded interval for quiescence.

The Windows workflow compiles this project only. It does not activate a machine-wide ETW session. Runtime authorization, ETW privileges, process-lifecycle delivery, buffer-loss behavior, session cleanup and end-to-end collector integration remain unverified. This adapter is not a complete desktop observer and does not replace WinEvent/UIA/MSAA/CDP sources.

References:
- Microsoft ETW overview: https://learn.microsoft.com/en-us/windows/desktop/ETW/about-event-tracing
- PerfView TraceEvent real-time kernel process example: https://github.com/microsoft/perfview/blob/main/documentation/TraceEvent/TraceEventProgrammersGuide.md
- TraceEventSession EventsLost and StopOnDispose implementation: https://github.com/microsoft/perfview/blob/main/src/TraceEvent/TraceEventSession.cs
- NuGet package version: https://www.nuget.org/packages/Microsoft.Diagnostics.Tracing.TraceEvent/4.0.2


## ETW runtime adapter and isolated process-lifecycle smoke

Run #239 successfully compiled the ETW collector and smoke project, but the first runtime activation failed because the adapter accessed `TraceEventSession.Source` before `EnableKernelProvider`. TraceEvent starts a normal session when Source is accessed; kernel-provider activation must happen first and only once. The constructor now enables the kernel Process provider before creating/subscribing to the source. This correction is pending exact-head Windows execution.

The observer now supports explicit `StartPaused` / `StartProcessing` so the ETW session can buffer events while a test registers the exact PID allowlist before event consumption. `AllowProcessId` is synchronized and bounded to 64 identities. Constructor/provider failure disposes the partially created session. A new isolated smoke project creates suspended child instances of its own test executable, registers their PIDs, then resumes them. It checks:
- one matching process-start and process-stop event for the same PID;
- monotonic QPC and local sequence ordering;
- zero kernel/collector loss in a clean cycle;
- deliberately induced bounded-channel overflow produces a nonzero queue-drop ledger and incomplete coverage;
- a fresh ETW session after disposal can deliver another lifecycle pair.

The smoke is configured to run only in the dedicated hosted Windows Release job. It does not activate GODVIEW, read command lines, record the desktop, open a microphone or inspect unrelated processes; the callback stores only allowlisted process lifecycle metadata. ETW kernel provider startup remains system-wide at the OS provider boundary, while the collector filters and persists only explicitly enrolled PIDs.

Run #239 is not runtime acceptance: the provider-order defect caused the smoke to fail before any lifecycle assertion. The reordered activation and new smoke await the next exact-head Windows run. PID reuse, provider interruption, missing start/stop correlation across restart, system suspend/resume and long-duration ETW buffer-loss behavior remain open. Process lifecycle evidence does not prove clicks, scrolling, navigation or other application effects.
