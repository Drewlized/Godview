# Worker regression coordination — read-only

P0-18 consumes published worker behavior and adds isolated regression execution only. It does not edit any worker-reserved source or test files. Latest inspected PR heads are listed below; test-only contracts are not described as live integration.

| Worker / PR | Latest inspected head | Independent review | CI / remaining boundary |
|---|---|---|---|
| 01 / PR #1 | 85d1fa5724a4ad32fa44f4b0a9823cfd66cff642 | Production VisualCards/PageLinks still do not reference test-side CaptureAuthority, FrameSlots, LatestFrames, FrameBudget or RecognitionFlights. Production FullDisplays.DisplayScope/Monitors selects displays and checks layout equality after live capture; VisualCards re-observes card identity, URL, document, boxes and image samples before activation. Test contract suite expanded to 1,238 lines. | P0-18 Windows job is now pinned to this exact head and runs PrintedDurationChecks through its own Offline.ps1 in a disposable stage. P0-18 run #62 passed 1,681 checks against this exact head in a disposable stage. Physical mixed-DPI/negative-origin displays and actual monitor provenance remain unverified. Physical mixed-DPI/negative-origin displays and actual monitor provenance remain unverified. |
| 02 / PR #4 | daa4a56928c7dbaf63af552f655fe41a9ed4e450 | Production AudioSetup/Voice resolve selected endpoint IDs and re-check selection around capture. CaptureRetirement, PacketOwnership, OwnedPacketRing and PacketClock remain separate test-side helpers; Voice.Capture still uses WaveInEvent and does not reference those helpers. Latest Program.cs no longer contains the prior CS0136 local-name collisions. | Earlier run #52519957301 at b702... failed CS0136; the exact two names are now separated in source. Latest microphone workflow #52523155370 passed; packet-regressions, freeze-holdout and speech-benchmark passed. Parakeet benchmark was still in progress at inspection. Frozen source JSON and 192-file synthetic corpus are unchanged. P0-18 verifies the same holdout blob at the latest head. |
| 03 / PR #10 | bfe83d46fea7d4ad78ef7abd14e522d6e9f03593 | Versioned context, capability/approval contracts, journal and snapshot recovery are implemented in isolated source files. INTEGRATION.md explicitly states no live UI/voice/browser/scroll pipeline is wired. Journal uses unkeyed SHA-256 chain: corruption detection, not authentication or rollback protection. Synchronous Flush(true) on critical paths and filesystem power-loss testing remain concerns. | Latest orchestration validation runs #52523385260/#52523373298 queued; earlier runs cancelled. No confirmed production defect. Paint mismatch is separately resolved as a hosted test-fixture issue by P0-18's matched baseline/candidate test. |
| 05 scroll / PR #8 | 01bfd88c67cc857e3e80004d55411b7921a4a885 | Scroll.cs includes leases, target/owner checks, cancellation, ScrollMonitorPermit and typed RevealScrollItem. NativeScroll fixture drives production Desktop.ScrollRequest/NavigateScroll against a WPF fixture and independently records DOM offsets/cursor. NativeUiaDelay creates a disposable local account to exercise delayed UIA provider behavior. WORKER04-REPRO explicitly says no active user desktop and no full speech-to-Popup routing. | P0-18 run #62 runs NativeUiaDelay.ps1 and NativeScroll.ps1 with DisposableSession guards. The delayed UIA provider step passed; NativeScroll remains in progress. No user desktop was used. |
| 05 / Codex tab routing PR #12 | 8d59d55c7af3cc49989d4caad4392b2f8d8bdc38 | OrdinalTabs binds tab runtime IDs, title, geometry, visibility, enabled/selected state and rechecks the tab strip/document before activation. Tests cover duplicate titles, insertion, removal, reordering, disabled/hidden tabs, selection change and same-name/same-geometry replacement. | Latest PR #12 Windows tab-routing run #52516514121 passed. P0-18 adds a Chromium fixture for redirects/stale document readback, cancellation immediately before dispatch, and fast-vs-slow verification of a delayed document update; latest CI run is pending. This remains simulated browser coverage, not native UIA acceptance. |
| 06 / PR #9 | b7883dfc96237e8ea364dced542a0dfacd3ed6d8 | ModelSafety verifies local model assets; Brain records inference timing. New benchmark verifies existing model assets and can opt-in to local llama-server execution only after explicit idle confirmation. ResourceBudgetScheduler is a planning prototype and is not wired into production or actual backend scheduling. GPU snapshots are system-wide. | Latest Worker 06 Windows workflow #52523286866 passed; no real model inference or whole-system concurrent performance result is claimed. No real model inference or whole-system concurrent performance result is claimed. |

## P0-18 independent verifier and runner

- independent_evidence.py requires an authenticated collector receipt, persistent one-use receipt ID, gap-free sequence, full desktop-input/process-focus/browser source coverage, process PID + start identity, window handle + generation, foreground target, quiescence and independent initial/final state.
- HMAC receipt authentication is separate from an unkeyed event digest. Collector key must be external to the application under test. No native desktop collector is wired; whole-desktop completeness remains unverified.
- Runner invokes the bounded read-only model usability probe before scenarios, launches Godview suspended into a kill-on-close Windows Job Object, and publishes evidence through fsync + same-directory atomic replace. Stale RUNNING manifests are marked INTERRUPTED_REQUIRES_REVIEW and never resumed.
- Job Object descendant cleanup smoke passed on hosted Windows. It does not constitute production-path execution.

## Coverage classification

| Tier | Count | Meaning |
|---|---:|---|
| Specification only | 55 | Prepared scenarios, not executed |
| Component executable | 77 | Deterministic tests, including 35 independent evidence tests |
| Simulated workflow | 4 | Localhost/temporary-file multi-app tests |
| Native Windows executable | 0 scenario workflows | Separate Worker 01 helper suite (1,681 checks) and Worker 05 native job are test suites, not end-to-end Godview scenarios |
| Production-path executable | 0 | Four definitions exist but production adapter remains environment blocked |
| Independently verified production result | 0 | No production execution |
| Environment blocked | 4 | Four defined production scenarios await authorized isolated runner/model evidence |

No confirmed production defect is currently attributed to Workers 01, 03, 05 or 06. Worker 02's prior test-project compile failure appears corrected in latest source but awaits latest CI. Integration gaps and unmeasured performance remain distinct from defects.


The independent evidence verifier was further hardened to sort malformed sequence values safely, require string event-source identities, reject boolean gap counts, and validate event-time monotonicity in sequence order. Three additional malformed-metadata tests were added; latest suite count is 77 total / 35 independent-evidence tests.


P0-18 Chromium tab/navigation smoke now covers duplicate titles, insertion/removal/reordering, same-title replacement, HTTP redirect with stale document invalidation, cancellation immediately before dispatch, and a fast-verifier rejection followed by a slower fresh-state acceptance. This is a local fixture test and awaits CI.
