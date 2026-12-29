# P0-18 persistent engineering backlog

| Priority | Work item | State | Exit evidence |
|---|---|---|---|
| P0 | Independent verifier: desktop/process/window identity, authenticated receipt, replay guard, late actions, external effects and abstention | COMPONENT-IMPLEMENTED; native collector NOT WIRED | 42 evidence tests; semantic cardinality contracts; collector key must be external; desktop/process/browser coverage attested |
| P0 | Runner model usability probe | INVOKED-BEFORE-SCENARIOS; CI #57 PASSED | Fresh heading answer, unchanged URL, zero fixture actions |
| P0 | Runner process-tree containment | IMPLEMENTED; Windows Job Object smoke PASSED | Suspended CreateProcess, assign to kill-on-close Job Object, then resume |
| P0 | Crash-resistant evidence | IMPLEMENTED; component CI RETEST PENDING | fsync + atomic replace; stale RUNNING manifests marked for review |
| P0 | Executable production path | BLOCKED-ENVIRONMENT | Four definitions; 0 production-path verified |
| P1 | Browser action ledger first-action ordering and accessibility click handling | IMPLEMENTED; LATEST CI PENDING | Matching adjacent pointerdown/click coalesced; standalone click retained; mismatched/wrong first action rejected |
| P1 | Worker 01 independent regression | PINNED WINDOWS TEST ADAPTER PASSED — 1,681 checks | Exact PR #1 head tests run in disposable staging copy; no shared worker file edits |
| P1 | Worker 02 packet/capture regression | LATEST HEAD PINNED FOR NO-MIC PROBE AND OWNERSHIP/RETIREMENT JOBS | Frozen synthetic corpus locked and verified 192/192 WAVs; separate 16-case held-out artifact generated (192 WAVs); compile blocker remains |
| P1 | Worker 03 durable orchestration | LATEST HEAD PINNED FOR P0-18 WINDOWS ORCHESTRATION/JOURNAL SUITE | Matched Windows Server 2025 baseline/candidate differential passed; baseline lacks Paint catalog, synthetic candidate passes |
| P1 | Worker 05 native navigation and scroll | RUN #62 DELAYED-UIA PASSED; NATIVE SCROLL IN PROGRESS; LATEST HEAD PINNED FOR RETEST | Native WPF/UIA and duplicate-tab/redirect/provider-stall cases pending |
| P1 | Worker 06 whole-system performance | HARNESS IMPLEMENTED; SYNTHETIC SMOKE PASSED RUN #59; RE-RUN STEP ADDED | Concurrent capture/OCR/ASR/inference/reasoning/native/playback run, n>=20 per condition, p50/p95/p99 |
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


## Latest completed non-production CI

- Run #57 on head a6be5703a798089716a28419072ddbf597c73748: all jobs passed — 77 component tests, Chromium fixture, Windows Release/offline with 1,660 pinned Worker 01 checks and Job Object descendant cleanup, exact frozen Worker 02 corpus verification plus separately generated 16-case/192-WAV held-out set. Production path skipped.
- Run #58 on head 7876228675f221eb7a590bb10e1ad2e1f9693bf0: all non-production jobs passed, including the first eight-stage performance harness smoke. Production path skipped.
- Matched Paint differential artifact: run #56 artifact 18145396016; baseline EXPECTED_MISSING_PAINT_CATALOG, candidate PASS with 1,660 checks on Windows Server 2025 / .NET 11.0.101.
- Corrected Worker 02 held-out artifact: run #57 artifact 18144314611; 16 cases, 192 WAVs; archive SHA-256 31ab217cac5a8d398ec27b74f03fb49d0304424ae94645e1976e1d333176f51d; manifest SHA-256 0bb31819b0e2514090c6c52b74a2b260fd94ddac67e7b44b84ecc176692a869c.
- Performance harness: eight-stage pipeline adapters (desktop capture, perception, audio processing, speech recognition, inference, orchestration, native execution, playback), separate sequential_pipeline and concurrent_contention modes, counterbalanced baseline/candidate order, at least 20 paired samples per condition outside smoke, queue/spawn/stage latency, p50/p95/p99/max, process-tree CPU/RSS/thread/handle sampling and GPU/VRAM peaks where available. Only synthetic harness smoke and isolated W05 native measurements are available; no GODVIEW whole-system performance measurements.


Structured cross-worker findings and retest evidence are maintained in defect-ledger.json. Entries distinguish confirmed harness/test-project failures from environment mismatches, integration gaps and measurement gaps; no architectural concern is promoted to a confirmed product defect without reproduction.


Latest verifier hardening: commit 27aefbe2bc05feeb8c0152c6c6f6391ffe908de0 makes source/gap metadata type checks explicit and orders timestamp validation by event sequence. Commit 3c968cdd3b411905f9a78e5a7eecb589b070e4da adds malformed sequence/source/gap tests and a safe action sort key. The component suite now contains 77 tests (35 independent-evidence contracts); CI retest pending.


## Latest verifier continuation

- Independent review finding from comment 8184003254 is now addressed in the current branch: the verifier preserves event sequence across pointerdown and click observations, coalesces only adjacent matching target pairs, and counts standalone accessibility clicks.
- Exact URL validation compares scheme, authority and path rather than suffix matching. Clarification/abstention still requires a complete audit ledger, unchanged URL, no action, and a new Godview response in the runner.
- Malformed event IDs and sequence values now fail closed without set/sort exceptions; malformed event kinds are rejected explicitly.
- Regression tests cover standalone click acceptance, wrong click before later correct action, mismatched pointer/click targets, malformed identifiers and malformed event kinds.
- Latest branch head requires fresh CI. Run #67 on prior head e437296b646f7966c6f161712b0d2235c957fadd was cancelled; CI #57/#58 passed before these latest verifier changes and are not evidence for them.


Run #62: component, Chromium, Windows Release/offline and Worker 02 held-out jobs passed; Worker 01 latest pinned head passed 1,681 checks; Job Object smoke passed; Worker 05 delayed-UIA-provider step passed while NativeScroll remained in progress. Worker 02 latest microphone, packet-regressions, freeze-holdout and speech-benchmark jobs passed; Parakeet remained in progress. Latest W06 Windows workflow passed. P0-18 tab-navigation smoke and malformed-metadata verifier hardening require fresh CI.


Latest run #62: component, Chromium, Windows Release/offline, Worker 02 frozen corpus generation passed; Worker 05 delayed UIA provider passed and native scroll remains in progress. Production path skipped. Paint differential artifact 18145767434 shows matched hosted baseline missing Paint catalog and disposable synthetic-catalog candidate passing 1,681 checks. Worker 02 held-out job generated audio but did not execute an ASR decoder or score action polarity. Runs #69–#80 were superseded/queued as subsequent evidence and commits arrived; check job-level status before treating them as acceptance.


Worker 05 timing note: run #62's older UIA delay probe emitted MSVC C4477 (unsigned long long supplied to %.3f) and reported elapsed_ms=0.000 for delayed calls. This invalidates that elapsed_ms telemetry, not the provider HRESULT/entry-exit classification. Latest PR #8 head 01bfd uses QPC-derived double duration plus coarse clock validation; next P0-18 run retests this exact head.


## Semantic acceptance contracts — W04 continuation

- Verifier now distinguishes role-tagged physical input, logical authorized action, dispatch attempt, external-effect observation and cancellation records.
- Transition scenarios require exact physical-input, logical-action, dispatch-attempt and external-effect cardinality, plus exact semantic effect identities. Different dispatch/effect IDs are not collapsed as retries.
- The current HMAC receipt authenticates one collector identity only. Every effect observation must identify that same observer. A second observer is rejected as UNSUPPORTED_MULTI_OBSERVER_CORRELATION; matching IDs alone do not establish physical equivalence. Multi-collector deduplication remains unsupported until separate per-collector keys, source-local envelopes and causal/time/process/window/document correlation exist.
- Abstention and already-satisfied no-op are explicit zero-effect modes. Their pre-existing state is allowed only when the scenario declares the no-op contract; state must remain unchanged. FINAL_STATE_PREEXISTED is reserved for transition scenarios.
- Cancellation followed by repeated dispatch, delayed input after final receipt, and repeated final speech across task generations have dedicated regression tests. An earlier unauthorized action remains a failure even when final state later matches.
- Four executable browser scenarios now carry explicit scenario-specific acceptance contracts and expected navigation effect identities. The independent native collector remains NOT IMPLEMENTED; production-path verified count remains zero.
- Component suite now contains 86 tests, including 44 independent-evidence contract tests. CI workflow and coverage report assert these counts and require acceptance contracts on all four executable scenarios. Latest retest pending.


Latest worker snapshot: W01 PR #1 head 39f8; W02 PR #4 head 90fff; W03 PR #10 head 2568; W05 scroll PR #8 head 2a610; W05 tab-routing PR #12 head d6035; W06 PR #9 head 8a5a. P0-18 workflow pins these exact heads. Worker 02 held-out job is corpus/audio generation, not ASR action-polarity evaluation. Run #62's Worker 05 native tests passed on old pin; the old UIA elapsed_ms telemetry was invalid due C4477, and the latest source corrects the type/clock check. Counterbalanced NativeScroll runs and latest-pin retest are pending.


## W04 continuation — 2026-12-29, latest engineering checkpoint

- Latest branch head at this note: `c96d9236ff3c86407423e7310aff829042e51fdc`; PR #11 remains draft/open. Production-path verified count: **0**.
- CI #148 (run ID 52529641754) was cancelled with no job records/artifacts; it cannot validate the 107-test suite. CI #203 (run ID 52534089154) is pending at SHA `3a661c256fd13bdebe6763e205b9158c9d6874db`, with no jobs/artifacts yet. CI run #162 (run ID 52531520151) tested SHA `763c3cac61a0ca95fd9b5a412cc87b0a19431483`. It exposed two missing observer_id fields in hand-built effect fixtures, and also revealed that NativeCollectorCoreTests were not included in the unittest suite. Both issues were corrected: the test runner now includes the native core class, and all effect fixtures bind observer_id to the authenticated collector. Two additional tests reject null/non-list and malformed expected_effects contracts. Latest authored count is 120 tests (66 independent-evidence, 11 collector core); current-head CI execution pending.
- The collector core now bounds metadata field count/key alphabet, source-loss ledger length, source event count, event count and canonical byte size. Effect IDs and occurrence IDs use canonical ASCII protocol tokens, rejecting Unicode confusables and format controls before digesting.
- Cross-collector effect equivalence is explicitly unsupported in the current single-key receipt schema. Events claiming another observer fail closed even when effect/instance IDs match. Simultaneous identical effects with distinct IDs are separately counted. No physical equivalence is inferred from matching IDs.
- Added 12 application-level acceptance specifications for the four user-reported defect areas (update delivery, microphone settings/capture, voice selection/synthesis). They are specification-only, have no assigned production owner, and are not executed. PR #4 coordination asks W02 to identify its reserved AudioSetup/Voice paths; updater/settings ownership remains unassigned. No user re-test requested.
- Worker 05 run #126 (tested P0-18 SHA `0b92b0cea0087e4168324c41e92aa6c7fa26d123`, W05 pin `2a610263015a14a9b9fb808790146ace1e4eb0e8`) eventually completed both counterbalanced native scroll orders and uploaded raw artifact `18149480632` (SHA-256 `09401771e9a06ccecc07f59cbd20a0a2764298df34593a5f6a9948ca916545de`). Baseline-first: baseline/candidate warm p50 865.6/872.0 ms and p95 932.3/939.2 ms. Candidate-first: baseline/candidate p50 862.0/861.0 ms and p95 996.3/904.9 ms. Both conditions had 20 paired samples; event/poll coverage 12/12; late movement was observed after wrapper return and stale continuation refused; WPF vertical/horizontal checks passed. Differences are small/order-dependent; no robust speedup claim. This is isolated W05 native measurement, not GODVIEW production-path performance.
- Worker 03 exact PR #10 head `0267cabd1ddc611cef508593a9088cbf39a0feb0` compiled successfully in run #589 but its dedicated harness failed two assertions (fresh independent readback restore and possibly-executed write reconciliation), followed by NullReferenceException. The untouched-base offline suite failed the same Paint target/negative-request assertion; fixture-assisted synthetic Paint catalog passed. Current P0-18 W03 pin `657aa46347161e8dc5f15f35b23d11f874b8d225` run in P0-18 #162 failed at the same two assertions. W03 owner was notified; W04 did not edit W03 files.
- DIAZEL PR #12 exact revision `36ffe7b4a3eeb043107bf55d68fff6d10ad0aed9` run #11 passed publish, routing corpus, offline tests, timing build and Chrome test but failed mandatory safety gate: 272 candidate observations, 0 missing, 64 failures. Raw artifact `18148716318`, SHA-256 `9fdcbf0014e8f74a764460fdd5965bb810936602b9254fd5e0c32ead2de7e490`. W04 posted the independent findings and added a read-only pinned source regression job; no DIAZEL production files changed.
- Native Windows ETW/WinEvent/UIA/MSAA/CDP adapters, independent signing custody, multi-collector envelopes and collector restart recovery remain unimplemented. No personal desktop, microphone, model or production runner was activated.


## Benchmark harness execution semantics

The eight-stage harness now exposes two non-interchangeable modes:
- `sequential_pipeline`: executes desktop desktop capture → perception → audio processing → speech recognition → inference → orchestration → native execution → playback adapters serially. Its elapsed time is sequential adapter pipeline wall time.
- `concurrent_contention`: launches all eight adapters concurrently to measure contention and process-tree resource peaks; its elapsed time is not presented as sequential task-completion latency.

Each stage reports scheduler queue delay, process spawn time and execution wall time. Percentile summaries include p50/p95/p99 and max (worst observed). Missing adapter metrics (cold/warm startup, capture-to-context, speech-to-understanding, first model output, verified task completion, cancellation-to-quiescence, allocations/GC, queue depth, dropped observations, resource recovery and instrumentation overhead) are listed explicitly rather than fabricated. CI smoke exercises both modes with synthetic adapters only; production adapters and real hardware measurements remain absent.

- P0-18 adds a thread-safe bounded metadata event queue: overflow is counted as source loss and invalidates complete-coverage claims. A multilingual window-label verifier regression confirms printable Unicode display metadata remains valid while opaque protocol IDs stay canonical ASCII. Latest authored suite: 120 tests (66 independent-evidence, 11 collector-core); execution awaits the exact-head CI run.

- Added a read-only Windows QPC/UTC adapter using QueryPerformanceCounter bracketed around GetSystemTimePreciseAsFileTime; the Windows CI job runs its clock self-test without desktop capture. This is a native clock adapter only, not an ETW/WinEvent/UIA collector.
- Expanded application acceptance specifications to 20 cases, including interrupted/resumed downloads, wrong version/channel/architecture, insufficient storage, locked-file activation, failed restart health-check rollback, and side-by-side portable preview/profile/removal isolation. Updater and preview implementation remain unassigned pending coordinator transfer and reservation clearance; no competing updater was implemented.

- Corrected QPC holdover uncertainty dimensionality: convert elapsed counter ticks to nanoseconds before applying the ppm drift bound, with conservative rounding. Added a deterministic regression proving a roughly one-second interval at 50 ppm adds at least 49 microseconds of uncertainty. Updated suite: 121 tests (66 independent-evidence, 12 collector-core).

- Added an isolated ETW process start/stop adapter using Microsoft.Diagnostics.Tracing.TraceEvent 4.0.2. It requires an explicit Start call, elevation and a bounded caller PID allowlist; it stores no command lines, uses a bounded channel, and reports both kernel EventsLost and collector queue drops. Windows CI compiles only; it does not start an ETW session or claim runtime coverage.

- W02 explicitly acknowledged W04's exclusive UI reservation for `src/Preferences.cs` and `src/Popup.xaml` (PR #11 comment 8188017839); JUAMORROA also acknowledged no competing UI reservation (comment 8188121520). W04 implemented non-mutating voice search, immediate atomic preference persistence, explicit unavailable-saved-voice status and accessible audio/voice UI status. Three static source-contract checks were added; actual Windows UI/runtime and voice output validation remain pending. `AudioSetup.cs` and `Voice.cs` remain untouched and W02-owned.
- Read-only W02 backend review found two contract mismatches to resolve: a missing persisted endpoint can resolve to WinMM `-1` and be treated as Windows default capture; `Voice.SpeakAsync` may silently fall back to Windows system synthesis after a pre-playback neural failure. Both findings were reported to W02 on PR #4 comment 8188470907. No microphone or synthesis was activated.
- Exact latest component execution: run #213, SHA `c1d4d85952bb07831e9d72980519f3868db518c1`, 121/121 tests passed. Five additional UI/evidence-equivalence tests bring authored count to 126 and await exact-head execution.
- CI scheduling now uses latest-commit-wins per branch for ordinary push validation, a protected unique run group for explicit cross-worker acceptance, and a one-at-a-time Windows job queue. A full tracked-tree evidence-equivalence proof is added; it allows only the non-executable integration revision manifest and reports any source/dependency/fixture/test/acceptance/workflow difference as requiring fresh validation.
- W01 exact-head run #112 on `c3055aeca00bad0cc11ad9dfd9d3690e72b2530c` passed its Windows/Chrome matrix (0 wrong/unverified, 17 abstentions, 6 correct). Independent source review found an untested readable-match plus unreadable-competitor ambiguity; W01 was notified on PR #1 comment 8188435129. No W01 source or test files were changed.
- JUAMORROA acknowledged proposed updater/packaging paths `src/AppUpdates.cs`, `src/AppVersion.cs`, `packaging/windows/`, `tests/app-updater/`, and `.github/workflows/app-package.yml` at base `be44d150c1b5945b178f6fccf1c240ef05e9a05e`. Branch/claim still awaits coordinator approval; no competing updater or preview package has been created.

- ETW adapter: Run #239 compiled the library and runtime-smoke executable but exposed a TraceEvent activation-order error. The kernel provider is now enabled before `Source` is accessed. Added paused session startup, bounded synchronized PID enrollment and a hosted-Windows runtime smoke for process start/stop, QPC order, queue overflow and session restart; exact runtime result pending.
- Performance harness expanded from 8 to 12 stages and now supports sequential end-to-end, full contention, bounded concurrent and adaptive DAG scheduling. Resource telemetry includes process/system CPU, RAM, GPU/VRAM, queue depth and measurement overhead. The new end-to-end workload contract defines matched cold/warm, perception, virtual audio, recognition, inference, native effect, speech interruption and sustained workloads. All current harness outputs remain explicitly synthetic/adapter-level; no GODVIEW whole-system measurement is claimed.
- Added a coordinator-controlled Windows x64 portable-preview acceptance procedure. It requires side-by-side isolation, signature/hash validation, stable-install preservation, profile isolation, rollback and clean removal. No candidate package or updater implementation exists; JUAMORROA's branch/reservation still awaits coordinator approval.
