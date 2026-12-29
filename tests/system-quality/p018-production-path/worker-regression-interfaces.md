# Worker regression coordination — read-only

P0-18 consumes published worker behavior and adds isolated regression execution only. It does not edit any worker-reserved source or test files. All commits below were fetched from current PR heads on 2026-12-29. Test-only abstractions are not described as live production integration.

| Worker | Latest inspected head | Implementation review and independent test boundary | CI / retest |
|---|---|---|---|
| 01 | PR #1 168d211c4d6ef05d238b2de750c11bb9a58ab88a | Production VisualCards/PageLinks still do not reference CaptureAuthority, FrameSlots, LatestFrames, FrameBudget or RecognitionFlights; these remain test-side contracts. Production FullDisplays.Compose snapshots display layout and checks it after live capture; Operator.Capture captures one selected top-level window with PrintWindow and a foreground/uncovered fallback. Test-side helpers cover single/multiple/all monitor scope, spanning authorization, topology revocation, cross-authority stamp rejection, frame lease ownership, latest-frame drops, global memory budgets and single-flight OCR. | P0-18 Windows job now checks out this exact Worker 01 commit and runs its own PrintedDurationChecks.cs through its own isolated Offline.ps1 in a throwaway source stage. Latest Worker 01 Windows CI is queued. Physical mixed-DPI/negative-origin displays and true capture provenance remain unverified on hosted CI. |
| 02 | PR #4 1f0f10fa7ab57751e95403818c8e5de321fab447 | Production AudioSetup/Voice use stable selected endpoint IDs and re-resolve before and after capture. New CaptureRetirement, PacketOwnership and OwnedPacketRing components remain test/harness-side; production Voice.Capture still uses WaveInEvent directly. Exact frozen corpus lock: holdout.json Git blob 93f2db649a78915e1c8058eadea05ed23dab46e1; generated artifact run #52517046873 / artifact 18142683189; 192 synthetic WAVs, archive SHA-256 490743d3a7b2bd36e226d0e73025b61a1ea76857e82bb6fec7776b60f901f3c4, manifest SHA-256 645f1c15780ebb8950b27cb8e67d3ec9c6fa7213d27844bb08dacd2e89c2cf91. It is synthetic eSpeak audio, not recorded speech. | Confirmed microphone job compile failure at head 3619b37... (run #52517046873): CS0136 for local names cancelled and total in Program.cs. Same conflicting declarations remain in latest head 1f0f10... at inspection. Reported to Worker 02 on PR #4; latest CI queued. Corpus content has not been changed by P0-18. |
| 03 | PR #10 0f42e0098f71797e4834e0a0793b5e41952af7d2 | Versioned orchestration context, capability/approval, idempotency journal and reconciliation tests are present. Integration doc states these contracts are not wired into the live UI/voice/browser/scroll pipeline. SHA-256 journal chain is unkeyed and detects corruption, not malicious tampering or rollback. | Latest Windows/offline and fixture-assisted checks were cancelled before completion. No confirmed product defect. Paint catalog mismatch still needs a matched baseline/candidate differential on the same hosted runner. |
| 05 | PR #8 94b971259cb350e40f050302f29e44150431f4b1 | Scroll.cs production leases and settlement checks are present; WPF NativeScroll fixture covers nested owner, axes, boundaries, cancellation and stale continuation. Duplicate tab titles, tab reordering, redirect and UIA provider stall remain additional whole-system adapter cases. | Latest native-scroll, Chromium and Windows jobs queued; allocation profile skipped. Native UIA acceptance remains unverified. |
| 06 | PR #9 c8028ce142fa9f67ea560d956e4551e32d4bc81b | ModelSafety validates asset presence/header/hash and Brain records startup/inference windows, time-to-first-content, stream timing and working set. No real engine/model assets or whole-system concurrent workload were available. | Latest Windows verifier/offline CI passed. Real cold/warm model and GPU/VRAM performance remain unmeasured. |

## Independent verifier and runner status

- p018/independent_evidence.py requires an authenticated collector receipt, a persistent one-use receipt store, gap-free event sequence, full desktop-input/process-focus/browser source coverage, process PID + start identity, window handle + generation, foreground target, quiescence interval and independent initial/final state.
- HMAC receipt authentication is distinct from an unkeyed SHA-256 event digest. The collector key must be external to the application under test. No native desktop collector is wired yet; therefore the contract is component-executable only and no whole-desktop or production acceptance is claimed.
- Runner invokes the bounded read-only model usability probe before scenario execution. It launches Godview suspended into a kill-on-close Windows Job Object, then resumes only after assignment succeeds. Evidence writes use fsync + same-directory atomic replace. Stale RUNNING manifests are marked INTERRUPTED_REQUIRES_REVIEW and never auto-resumed.
- Windows Job Object smoke is pending CI. It is not a production-path run.

## Coverage classification

| Tier | Count | Meaning |
|---|---:|---|
| Specification only | 55 | Prepared scenarios, not executed |
| Component executable | 63 | Deterministic self-tests, including 21 independent evidence tests |
| Simulated workflow | 4 | Localhost/temporary-file multi-app tests |
| Native Windows executable | 0 | No native adapter run accepted yet |
| Production-path executable | 0 | Four definitions exist but production adapter remains environment blocked |
| Independently verified production result | 0 | No production execution |
| Environment blocked | 4 | Defined production scenarios lack authorized isolated runner/model evidence |

No confirmed product defects are currently attributed to Workers 01, 03, 05 or 06. Worker 02 has a confirmed test-project build blocker only. Suspected integration gaps remain separate from defects.
