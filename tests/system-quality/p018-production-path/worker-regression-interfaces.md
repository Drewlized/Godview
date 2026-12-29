# Worker regression coordination — read-only

P0-18 consumes published worker behavior and adds isolated regression execution only. It does not edit any worker-reserved source or test files. The exact PR heads below were reviewed read-only on 2026-12-29.

| Worker / PR | Reviewed head | Independent findings | Current acceptance boundary |
|---|---|---|---|
| 01 / PR #1 | `39f8e1bb5672f10f0e1278bc4a8855ea35760fb1` | Production Desktop/FullDisplays still uses Windows monitor topology, query/current-display scope and layout recheck. VisualCards re-observes card/tab/document identity, URL, duration and image samples before activation. The extensive MonitorScope, CaptureAuthority, FrameSlots, LatestFrames, FrameBudget and RecognitionFlights code is in `tests/PrintedDurationChecks.cs`; PR #1 does not wire these helpers into production capture/recognition. | Run #62 passed 1,681 offline checks on older pin `8d021b6`, not this reviewed head. P0-18 next run pins 39f8. Physical mixed-DPI/negative-origin, hotplug, and authenticated live capture provenance remain unverified. |
| 02 / PR #4 | `90fff4b191759cb2688ba60d039b23a47633606a` | Production AudioSetup/Voice re-resolve the selected endpoint identity around capture; Streaming still uses WaveInEvent. PacketOwnership, OwnedPacketRing, CaptureRetirement and PacketClock remain test-side helpers, not wired into the live Voice capture path. The frozen corpus JSON is unchanged; 192 source WAV hashes are locked. P0-18 held-out generation does not run ASR or score intended-action polarity. | Worker 02 run #103 on prior head daa4 passed microphone, packet-regressions, freeze-holdout and speech-benchmark; Parakeet remained in progress at retrieval. P0-18 now pins 90fff for no-microphone Probe and packet ownership/retirement jobs. |
| 03 / PR #10 | `2568ca4767ac4794afcf6ff13440fb34cdd3681e` | Versioned task plans, action-scoped approvals, durable attempts, journal reconciliation and crash recovery contracts are present. INTEGRATION.md still says no live UI/voice/browser/scroll pipeline is wired. Journal SHA-256 chain is unkeyed: corruption detection, not authentication or rollback protection. Synchronous Flush(true) and power-loss boundaries remain performance/reliability risks. | P0-18 pins this exact head for a Windows orchestration/journal regression job. It remains isolated contract testing, not production orchestration acceptance. |
| 05 / PR #8 | `2a610263015a14a9b9fb808790146ace1e4eb0e8` | Scroll.cs includes owner/axis leases, generation-bound ScrollMonitorPermit, cancellation checkpoints and settlement checks. NativeScroll uses a disposable account and independent WPF/DOM/cursor observations. NativeUiaDelay now measures QPC duration as a double, checks it against coarse elapsed time and rejects invalid clocks. | Run #62 passed NativeUiaDelay and NativeScroll on older pin `2e46034`; the old probe emitted C4477 and its `elapsed_ms=0.000` values for delayed calls were invalid telemetry, though provider HRESULT/counters remained. Latest head 2a610 is pinned for retest. NativeScroll is now scheduled baseline-first and candidate-first to reduce order bias. No user desktop used. |
| 05 / tab routing PR #12 | `d6035b7fde241c40d17b9de6fc2599a17911a198` | OrdinalTabs tests bind tab identity, selection, visibility, enabled state and tab-strip/document rechecks rather than relying on title alone. P0-18's separate Chromium fixture covers duplicate titles, insertion/removal/reordering, redirect/stale document, cancellation before dispatch and fast-vs-slow state verification. | P0-18 now executes `tab_navigation_smoke.py` in the Windows Chromium job. This is browser-fixture simulation, not native UIA or full Godview production routing. |
| 06 / PR #9 | `8a5a7bd4555d77027660b5a133f1ce3539278aff` | Brain adds inference time-to-first-content, stream/total timing and CPU/working-set deltas. ResourceBudgetScheduler remains a test-side planning prototype, not connected to production model/backend scheduling. GPU snapshots are system-wide. | Prior Worker 06 Windows workflow passed, but no real model inference or whole-system concurrent performance run is established. P0-18's eight-stage performance smoke is synthetic only. |

## P0-18 independent verifier and runner

- The independent evidence contract requires a signed receipt, trusted collector ID, one-use receipt ID, gap-free sequence, signed desktop-input/process-focus/browser coverage, source-kind matching, per-source event time bounds, process PID + start identity, window handle + generation, foreground target, quiescence and independent initial/final state.
- HMAC receipt authentication is distinct from the event digest. Collector key must be external to the app under test. No native desktop collector is wired yet; full desktop completeness and unobserved native action detection remain unverified.
- Runner performs a bounded no-action model usability probe, launches Godview suspended into a kill-on-close Windows Job Object and publishes evidence via fsync + same-directory atomic replace. Stale RUNNING manifests are marked INTERRUPTED_REQUIRES_REVIEW.
- Hosted Job Object cleanup passed; it does not establish production-path acceptance.

## Coverage classification

| Tier | Count | Meaning |
|---|---:|---|
| Specification only | 55 | Prepared scenarios, not executed |
| Component executable | 85 | Deterministic tests, including 43 independent evidence tests |
| Simulated workflow | 4 | Localhost/temporary-file multi-app workflows |
| Native Windows executable | 0 end-to-end scenarios | Worker 01 offline suite and Worker 05 native suite are regression suites, not full Godview scenarios |
| Production-path executable | 4 definitions | All environment blocked and unexecuted |
| Independently verified production result | 0 | No production execution |
| Environment blocked | 4 | Production definitions await authorized isolated runner/model evidence |

No confirmed product defect is attributed to Workers 01–06. The Worker 05 elapsed-time issue is a confirmed test-harness telemetry defect, not a product defect. Integration and measurement gaps remain separately tracked.
