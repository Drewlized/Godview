# P0-07 isolated hardware verification

**Do not use the everyday Windows session or close any active workers' Chrome windows.** The launcher intentionally refuses that session. Its temporary standard-user Chrome profile is not a separate desktop. Neither a new Chrome profile, Incognito, Windows virtual desktops, Run as different user nor a flag bypass is sufficient isolation.

## Read-only preflight on the current PC

From the existing P0-07 checkout (ordinary PowerShell 7, not elevated), update it without overwriting local changes and run:

~~~powershell
git status --short
git pull --ff-only
pwsh -NoProfile -File tests/BrowserTargeting-Preflight.ps1
~~~

If there are local changes, stop before pulling and use a separate checkout instead. The preflight only queries prerequisites, display geometry and current-session process counts. It does not start browsers, change display settings, create accounts, build, capture screenshots or send input. Exit 2 means blocked (a non-admin shell is intentionally also reported as unable to launch). It can run while workers are active. Share only PREFLIGHT lines, not personal process listings. Logical bounds may be DPI-virtualized; a passed preflight is not proof of isolation or an unlocked desktop.

## Choose isolation

- **Recommended during active work:** a dedicated Windows 11 x64 VM, with no host folder/drive, clipboard, camera or microphone passthrough, no personal accounts, and separate guest-only dependencies. A VM on this host can be used in its own window; allow sufficient resources and do not change host monitor arrangement or close host Chrome. Provision Git, PowerShell 7, .NET 10 SDK, Chrome, English Windows OCR language and the public source inside the guest. Restrict network access after provisioning if practical; the fixture itself uses loopback. Windows Sandbox is an alternative for disposable one-display smoke testing if already installed; it needs its own dependencies and may not expose multiple displays. Do not enable virtualization features or reboot the host during active work solely for this test.
- **Physical hardware acceptance:** a separate Windows test machine with actual extended displays, or a scheduled exclusive disposable interactive test session on this PC once active workers no longer depend on its normal desktop. A different local login can interrupt the visible console session; do not switch/lock/log out a still-active worker desktop. A VM/RDP multi-display result is guest/virtual display evidence, not native host physical monitor coverage. If none is available, keep the hardware requirement blocked.

Use an unlocked disposable interactive session. No Godview installation, real accounts, voice or model assets are needed. Run PowerShell 7 elevated **inside the isolated guest/test session only**. The launcher does not terminate existing Chrome or Godview. It rechecks the session after builds and between benchmark blocks. The compiled fixture also checks window PID and Chrome token SID, rejects other Chrome/Godview processes in its session before launching, at action boundaries and during dispatch guards, and cleans only its own fixture process/profile. These checks are additional defenses, not a substitute for isolation; they cannot guarantee other applications will never appear.

~~~powershell
Set-Location $HOME
git clone --branch browser/p0-07-codex-targeting https://github.com/Drewlized/Godview.git Godview-p007-test
cd Godview-p007-test
pwsh -NoProfile -File tests/BrowserTargeting-Preflight.ps1
pwsh -NoProfile -File tests/BrowserTargeting.ps1 -DisposableSession
~~~

The default command requires at least two extended displays. In a dedicated single-display VM or hosted CI only, add `-AllowSingleDisplay` to both commands for smoke coverage. Never use that flag to claim physical multi-monitor verification or to bypass a Chrome/Godview refusal.

Optional `-Benchmark` runs a stable paired latency comparison (20 samples per variant per display, baseline/candidate/candidate/baseline, ten per block). Baseline is the prior verified guarded commit f8d8d3b in a disposable build copy, not a production installation. The previous revision's accessible ambiguity is reproduced by observation only; no click is sent from that probe. The normal matrix always runs the candidate. Artifacts stay locally in artifacts/browser-target-*.

## Physical matrix and evidence

Use at least two active extended displays, ideally a negative origin left/above primary and different scale factors. Repeat in a clean test session after switching primary and after disconnect/reconnect between runs, not while automation is active. Do not move the cursor or interact with the test desktop during a run. Do not alter live-worker displays to test.

Record exact test head, actual vs virtual environment, Windows build, display count, bounds/work area, DPI, synthetic case outcomes and SUMMARY. Every display must have six correct activations, zero wrong/unverified and all negative cases abstain (17 on one screen; 18 per screen when cross-display case is enabled). Cross-display relocation moves only the fixture window during the checkpoint and requires zero clicks. Browser startup may retry once before any action; no actual action is retried. If window cannot fit a screen, report geometry and failure. Report guest results as virtual only. Do not share screenshots, passwords, personal process or account info; synthetic case names and summary lines are sufficient.

No claim of native multi-monitor verification without a run on two or more actual extended screens. Independent pointer while a real user actively works, live microphone, model output and integrated build are separate acceptance tests.


## Maintained P0-07 engineering backlog

Status: published candidates are not verified until Windows CI passes.

| Priority | Item | Status / acceptance |
| --- | --- | --- |
| P0 | Explicit duration cannot fall back to model title/index | Published; verify selection and dispatch rejection |
| P0 | Cross-method ambiguity and unavailable OCR | Published unit assertions; add end-to-end fixtures |
| P0 | Fractional negative-origin crop truncation | Published floor/ceil correction; add fractional geometry regression |
| P0 | Late duration changes, overlays, duplicate controls | Existing fixtures; rerun after every guard change |
| P0 | Native mixed-DPI multi-monitor acceptance | Blocked pending isolated hardware |
| P1 | OCR repeated on identical frames | Evaluate request-local exact pixel cache; no stale reuse; benchmark |
| P1 | UIA cross-process property overhead | Evaluate CacheRequest for observation only; retain live dispatch checks |
| P1 | Cancellation and OCR failure handling | Inject unavailable engine, cancellation and malformed crop tests |
| P1 | Long-running resource stability | Measure private bytes, CPU, handles and latency over repeated fixture runs |
| P2 | High-resolution region grounding and icon semantics | Evaluate OmniParser, UI-TARS and ScreenSpot-Pro; no new dependency without measured benefit |

Research references: https://github.com/microsoft/UFO ; https://arxiv.org/abs/2504.14603 ; https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/caching-in-ui-automation-clients ; https://github.com/microsoft/OmniParser ; https://github.com/bytedance/UI-TARS .

Coordinator proposal (not an ownership claim): identify the existing owners of shared capture and UIA infrastructure before changing those files. Request permission for a narrowly scoped interface providing immutable frame identity, dirty-region metadata and observation invalidation; exact file list must be agreed after owner review. Keep final live verification mandatory. No additional worker requested.


## Worker interface proposals — pending coordinator acceptance

These are design proposals, not shared production contracts or ownership changes.

| Worker | Proposed interface / dependency | Acceptance |
| --- | --- | --- |
| 03 | ObservationId, monotonic capture timestamp, window/process identity, tab/document identity, coordinate-space ID, bounds, ambiguity, invalidation generation | Conversational references resolve to candidates only; changed generation or uncertain identity requires fresh observation; never dispatch from history |
| 04 | Independent fixture manifest with expected target or abstention, workload seed, actual display metadata, stage timing, cache metrics and wrong-target count | Compare identical inputs and engine; zero wrong or unverified actions; report hosted and physical results separately |
| 05 | Physical desktop pixel bounds, window/client transforms, DPI, scroll generation, hit-test evidence and user-activity generation | Revalidate immediately before dispatch; movement, overlays, scroll and manual input invalidate prior observations |
| 06 | Frame lease with explicit disposal, adapter/output identity, format, timestamp, CPU/GPU ownership and cancellation; bounded inference queue | Measure readback, queue delay, GPU/CPU time, memory and contention; drop obsolete observations rather than queue indefinitely |

## Updated engineering queue

- P0: Validate three-way production OCR benchmark and synchronized cache commits 4602fde / 2fc1ba6. Require zero incorrect recognition, bounded retained bytes, cancellation rejection and consistent concurrent accounting. Counters include warm-up; duplicate concurrent misses are permitted.
- P0: Add sustained unique frames and outside-ROI changes; distinguish exact repeated pixels from repeated semantic labels. No cached action decisions.
- P1: Measure capture, decoding, crop/scale, extraction, comparison, OCR, UIA, reconciliation, live verification and dispatch independently. Add GDI-specific counts and cold-start measurements.
- P1: Audit shared capture callers and ownership before any infrastructure edits. Existing verified local path: VisualCards.ObserveCards -> CaptureMoment -> Snapshot.Image/Area -> PrintedDuration -> base64 decode -> Bitmap -> Graphics.DrawImage -> DurationOcrCache.Read -> PanelReader.Read. ActivateCard obtains a fresh observation and rechecks evidence before dispatch.
- P1: Evaluate UIA CacheRequest for observation only; compare property calls and traversal latency; live checks remain mandatory.
- P2: Prototype adaptive observation scheduling and dirty-region hints; full invalidation on window identity, display topology, focus or coordinate transform changes. Hints never substitute for fresh target verification.
- P2: Physical mixed-DPI and native application tests remain blocked until a disposable isolated session is available.

Benchmark reproduction: run the existing Windows offline suite on the candidate branch; collect OCR_BENCH, OCR_BENCH_RESOURCE and OCR_CACHE records. Historical browser benchmark remains separate. Current 100 samples per mode/workload are preliminary for p99. No architecture winner until measurements are available.


## Worker 02 synchronization proposal (coordinator review)

Audio utterance ID, stream generation, monotonic start/end timestamps and cancellation/supersession generation should accompany intent. Worker 01 provides observation ID, monotonic capture timestamp, window identity, coordinate space and invalidation generation. Worker 03 resolves contextual references against these identities; a correction or stop invalidates pending intent, and a stale observation requires reacquisition. No audio or screenshot history alone authorizes dispatch. Use a shared monotonic clock domain or explicit clock mapping; test delayed audio, out-of-order observations, interruption, focus changes and cancellation at the final action boundary. No shared contract changes authorized.

## Allocation investigation

CI 33 passed 600 OCR observations and concurrent/cancellation assertions. Static median ms none/PNG/pixels: 15.082/23.641/12.835; alternating frames: 14.801/23.345/15.132. CI 30 showed roughly 2.33 MB managed allocations per pixel-cache observation. Candidate 1822d9e compares locked rows using exact spans, allocates owned storage on miss only; 325b9fa retains legacy comparator for four-way benchmark. Acceptance: zero recognition regressions, lower hit allocations, no unacceptable miss/lock contention regression. Pending Windows verification. Coalescing remains separate: bound in-flight bytes/count, own immutable image lifetime, independent waiter cancellation, never hold metadata lock across OCR, reject failed/cancelled evidence, test all-waiter cancellation and exceptions before adoption.


## Capture audit and synchronized context experiment

Verified source paths (read-only inspection):
- src/Operator.cs: Capture(h,native) creates 24bpp bitmap, PrintWindow(h,dc,2), visible-region CopyFromScreen fallback, optional resize, JPEG encode and Base64. Model path in src/Brain.cs constructs data:image/jpeg;base64 URL.
- src/Panorama.cs: panels/spare bitmap dictionaries, frameGate, epoch, sampling guard, CopyFromScreen, disposal on invalidation. Investigate reuse before adding capture loop.
- src/FullDisplays.cs: EncodeView, composed display sheet, Scan, per-display 32bpp bitmap; JPEG output.
- src/SearchDisplays.cs: per-display 24bpp bitmap and CopyFromScreen.
- src/ScreenText.cs: Base64 decode, Bitmap, Operator.Capture(h,true), timeout wrapper.
- src/PanelReader.cs: Read, per-call OcrEngine creation, padded BGRA SoftwareBitmap, RecognizeAsync.
- src/Desktop.cs: accessibility document and descendant enumeration.
- src/VisualCards.cs: fresh observation, crop/scale, exact recognition cache, independent verification.
These are inspected paths, not exhaustive caller or ownership graph. No shared edits. Candidate experiment: compare existing Panorama reuse against on-demand capture with identical synthetic window content; measure freshness, CPU, allocations, copy/encode times, and display topology recovery. Do not migrate without owner approval.

Context prototype a5f3b4a: nine isolated assertions for monotonic time, stream/window/focus/movement/topology/revision generations. No native action authority. Pending CI. Extend with explicit utterance/observation IDs, current authoritative generation, cancellation, manual takeover and out-of-order publication tests.

P0: retrieve four-way and concurrency results from CI 34–38; compare snapshot candidate ab2ef32 and 7f510cf. P1: measure transient retained bytes, lock timings and concurrent misses; implement bounded single-flight with immutable owned input and independent cancellation. P1: finish capture ownership audit and stage instrumentation. P2: adaptive perception prototype and held-out visual recognition. Physical mixed-DPI remains blocked.


## Verified allocation results and capture research

CI 40 (fe87acc, run 52510353834): 800 OCR observations, 100 per mode/workload. Static median/p95/p99 ms: none 15.320/20.790/23.456; PNG 23.728/34.640/35.165; legacy 13.027/20.266/20.511; locked rows 12.528/13.607/20.181. Changing: none 15.162/17.197/19.383; PNG 23.565/26.234/26.689; legacy 15.422/19.625/185.494; locked rows 15.480/16.649/21.582. Static locked-row managed allocation approximately 3353 bytes/observation. Historical 2.33 MB comparison is cross-run, not matched resource evidence. No whole-system speedup claimed. CI 38 and 40 passed 1260 exact hits; elapsed timing highly variable; add synchronized starts and longer repeated windows. Browser correctness 6 correct, 17 abstentions, zero wrong/unverified.

Official design references:
- https://learn.microsoft.com/en-us/windows/uwp/audio-video-camera/screen-capture : WGC frame pool, GPU surfaces, system-relative timestamp, frame lifetime. Investigate consent and platform availability before native experiment.
- https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/desktop-dup-api : DXGI desktop duplication, dirty/move rectangles, move-before-dirty reconstruction, rotation, pointer and recovery. Native backend not implemented.
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-printwindow : existing synchronous PrintWindow path; evaluate latency and blank frames.
- https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-cachingforclients : UIA observation caching candidate; never replace live verification.

Context correction 0779b93 and c64ad65: authoritative generation, explicit clock frequency, separate visual stream, finalized complete non-discontinuous nonsuperseded speech, completion timestamp, deterministic pre-dispatch invalidation barriers. No external atomicity guarantee. Worker 02/03/05 proposal: validate explicit timestamp quality and units, publish immutable authoritative generation, re-read at final dispatch boundary, treat external changes as uncertain outcomes; historical evidence has no action authority. Acknowledgments pending.
153038e adds synthetic overlapping move and dirty precedence tests. Next: bounded 2D reconstruction with generation and sequence checks; native WGC/DXGI isolated compile and consent tests; bounded single-flight recognition; full ownership graph; matched allocation/GC and concurrency benchmark. No shared production integration authorized.


## Explicit context and reusable reconstruction candidates
9e7d02f removes permissive metadata defaults; requires explicit visual generation, speech completion/finality/continuity, observation sequence, utterance identity/revision and timestamp reliability. Worker 02/03/05 review requested: supply authoritative identities and clock quality, reject obsolete results, define uncertain post-dispatch outcomes. Worker 04 review requested: independently test stale identities and wrong first actions. Worker 06 review requested: resource budget and frame ownership. Acknowledgments not obtained.
a2bfd75 adds bounded packed 2D reconstruction from immutable previous frame, move-before-dirty, padded rows, pixel stride, validated rectangles, generation/sequence checks, 64 MiB output limit and 200 seeded reference comparisons plus 400 resync assertions. Reject invalid geometry; rotation, desktop transforms and native acquisition remain outstanding. Fixture timing includes reference construction; do not interpret as isolated bandwidth.
Next independent tasks: bounded single-flight scheduler, deterministic dispatch cancellation and duplicate authorization, native WGC/DXGI isolated compilation, adaptive latest-frame scheduling, matched benchmark resources, complete ownership graph. No shared integration authorized.


## Ownership, dispatch and single-flight candidates
1121394: caller-owned ReconstructInto destination, reject source/dirty alias, 1080p/1440p/4K matched allocating/reuse 20 samples per strategy, median/p95/thread allocation/copied bytes. Still full-frame copy; exclusive ownership required; no lease/pool yet. Benchmark empty updates only, fixed order; add counterbalanced sustained dirty workloads.
a64d025: isolated single-use DispatchPermit bound to context/task/target/expiry; 32 concurrent attempts and stale/cancel/target/expiry checks. Does not establish native atomicity, action effect or completion. Exact sequence may starve continuous capture; investigate separate content/target generations and fresh target verification.
7f31358: exact-content RecognitionFlights, generation/window/region/dimensions/format/language/options, four active operations, 1 MiB input cap, independent waiter cancellation, late-generation rejection, failure retry. No persistent result cache. Producer continues after all waiters cancel; add shutdown, bounded waiter count, display identity, validated shape, real OCR, contention and resource measurements before adoption.
Worker 02/03/04/05/06 review proposals: explicit clock quality, single-use action authorization versus verified effects, independent buffer lifetime and stale target tests, external dispatch invalidation, frame leases and OCR resource budgets. Delivery/acknowledgments not verified.
Next: lease pool and multi-update reconstruction, latest-frame scheduler, single-flight producer cancellation, target-specific freshness, native capture prototypes, matched recognition benchmarks. CI 41 success for 0779b93; later candidates pending. No shared integration authorized.

## Authority and resource checkpoint
CI 48 (1121394, run 52514652595) passed: 20 samples each, allocating/reuse lower-middle ms 1080p 2.499/0.627, 1440p 4.204/1.039, 4K 8.226/2.394; p95 2.810/0.891, 8.328/1.488, 10.949/3.850. Reuse timed thread allocation zero; identical copy volumes; fixed order, not sustained. Browser 6 correct, 17 abstentions, zero wrong/unverified; 40 benchmark correct. e19815c corrects median and adds p99; separates authorization from latest sequence. a6c8ceb private issuer and timestamp rollback checks; 85d25db synthetic global CPU/GPU reservation accounting, not integrated with physical allocation. PR API at 27f2405 mergeable true/unstable; compare endpoint rejected, historical conflict unknown. CI 47,48,51 passed; 49,50,52–55 running at inspection.
Worker review requests: W02 clock identity/uncertainty; W03 distinguish authorization from semantic freshness; W04 cross-authority, revocation and retained-reader tests; W05 final monitor-bound verification; W06 physical reservation retirement and measured bandwidth; Codex browser grounding reuse without weakening verification. Published proposal only, delivery and acknowledgment unverified. Next: bind source session to frame lease, actual pool budget integration, bounded recognition ownership, native capture experiment, counterbalanced dirty workloads. Shared production scope expansion requires coordinator approval.

## Physical ownership and source admission checkpoint
b3553f6: FrameSlots optional shared CPU budget reserved before allocation, rollback on allocation exception, retired pool rejects writers and retains reservation until final reader/writer release; clear/drop arrays at retirement. Managed heap reclamation remains GC-dependent. 56f55bd: synthetic AuthorizedSource binds display and authority to observation lease, checks before acquisition and publication, rejects revoked reads; provider identity and native capture races remain unresolved. Tests cover excluded callback suppression, revocation during acquisition, retained readers and budget recovery. No native capture or GPU resource enforcement yet. CI 48–52 individually successful; 53–55 running, 56–59 queued at inspection. PR head 949a030 mergeable true/unstable at inspection; historical conflict not reproduced. W02 clock mapping, W03 semantic freshness, W04 independent privacy/ownership tests, W05 dispatch boundary, W06 mandatory budget and retirement measurements remain proposed, not acknowledged. Next: authenticated native source identity, revocation session retirement, fair bounded recognition, counterbalanced dirty workloads, native WGC/DXGI experiments. No shared edits authorized.

## Direct capture ownership checkpoint
30d8216: authorize before lazy pool allocation, release source lock during callback, reject concurrent capture and late publication after retirement. cac6586: synchronous Span<byte> provider writes into reserved storage, no mandatory temporary full-frame array or copy; retain initialization for partial writes. 3c472dc: failed provider, exception recovery and reentrant disposal regressions. Six new assertions, Windows verification pending. Native provider provenance, atomic publication/read boundaries, automatic revocation retirement, actual GPU accounting, metadata overhead, delayed GC reclamation and permanently stalled producer recovery remain outstanding. CI 53/54 passed; 55–59 running; 60–62 queued at inspection. PR 4b2da3c mergeable true/unstable, historical conflict not reproduced. W02 clock identity, W03 publication fencing, W04 privacy/retirement tests, W05 final monitor dispatch, W06 resource admission remain proposals, acknowledgment unverified. Next: native source binding, bounded fair recognition, full overwrite benchmark, WGC/DXGI experiments. No shared production changes authorized.

## NVIDIA GPU perception investigation
1a17d74 adds synthetic adapter-aware transfer policy and region byte accounting; not native GPU execution. NVIDIA official Capture SDK https://developer.nvidia.com/capture-sdk states Windows NVFBC last supported Windows 10 1803; do not use ShadowPlay private interfaces. Video Codec SDK https://developer.nvidia.com/video-codec-sdk provides NVENC/NVDEC, not acquisition. CUDA guide https://docs.nvidia.com/cuda/cuda-programming-guide/04-special-topics/graphics-interop.html documents D3D11 mapping and external memory/synchronization; reuse registration, never access concurrently while mapped. Candidate: authorized WGC/DXGI output -> owned D3D11 texture -> GPU crop/resize/change detection -> compatible inference or bounded region readback. Verify adapter LUID and actual format/share/fence support; hybrid fallback region readback; no automatic recording. Compare OBS/Sunshine/Moonlight and Microsoft samples in next source audit; review licenses before reuse. W06 request GPU adapter/EP and tensor ownership contract; W04 independent privacy and transfer measurements; W03 capture generations; W05 monitor-bound dispatch. Delivery/acknowledgment unverified. No GPU hardware benchmark or native capture executed. Shared production changes require coordinator authorization.

## Intel AI Boost NPU experiment proposal (W01/W02/W04/W06)
Official references: https://docs.openvino.ai/2026/openvino-workflow/running-inference/inference-devices-and-modes/npu-device.html ; https://github.com/onnxruntime/onnxruntime-ep-openvino/blob/main/docs/QuickStart.md ; https://onnxruntime.ai/docs/execution-providers/OpenVINO-ExecutionProvider.html . Prefer explicit NPU device compilation and fixed shapes; enumerate plugin devices and match ov_device=NPU. Disable CPU EP fallback for strict ORT trials, inspect partition/profiling evidence and corroborate with device activity; AUTO and mixed execution are separate trials. W01 candidates: fixed-size text detector and recognizer (DB/CRNN or PP-OCR export), lightweight UI detector, MobileNet classification, compact image embeddings. W02 proposed candidates: fixed-window VAD, wake word, audio classification, streaming encoder and TTS subgraphs; W02 owns audio implementation. W06 requested ownership of runtime/plugin versions, model loading, shared accelerator admission and physical retirement; W04 requested independent verification. Compare same model/weights/input across CPU, NPU, Intel GPU and NVIDIA CUDA/TensorRT where supported; record precision separately, accuracy CER/WER/mAP/classification and embedding retrieval, cold compile and warm p50/p95/p99, preprocessing/transfers, power/energy, RAM/device memory, cancellation-to-physical-retirement, concurrent audio/vision workloads. No driver installation or physical capture; use synthetic or licensed offline fixtures. No production replacement. Hardware execution not verified. Coordination proposal recorded; direct delivery and acknowledgment pending.


## Native DXGI / D3D11 checkpoint — 2026-12-29

CI 72 (419fbb5, run 52519973919) and CI 73 (27d5c01, run 52520001935) passed. Raw native logs: CI 72 Microsoft vendor 1414 device 008C, LUIDs 00000000:00005CBC flags 0 and 00000000:00005D4D flags 2. CI 73 same vendor/device, LUIDs 00000000:000069B8 flags 0 and 00000000:00006A49 flags 2; ABI assertion passed in the win-x64 private desktop build. Successful enumeration implies IsCurrent returned nonzero in the #73 code; release calls present in finally but earlier logs did not count them. Flag 0 does not prove physical hardware; flag 2 is software. No physical GPU or NPU execution established.

c6c3c6b adds native metadata-only IDXGIAdapter::EnumOutputs and IDXGIOutput::GetDesc, explicit x86/x64 output ABI, per-adapter output indices, dimensions/rotation/attachment, factory freshness telemetry, balanced COM acquired/released counters; no raw monitor handles, device names, coordinates, pixel access or capture authorization in logs. Snapshot-only identity checks reject wrong adapter, monitor replacement, rotation, disconnect, stale topology and absent consent. It does not yet bind persistent selected monitor IDs to live output identities; next use active QueryDisplayConfig paths + DisplayConfigGetDeviceInfo source/target identity, check ambiguity/clone mode, topology generation and authorization independently. Refuse unstable topology; enumeration alone never grants permission.

0646993 and ae90de4 add and enable a native WARP D3D11 synthetic texture experiment in hosted CI; 2388c6e adds optional explicit adapter LUID and cumulative memory admission estimates across all three texture/device replacements. Synthetic seeded RGBA8 input, one native texture + region staging, 320x180 crops, exact byte equality, 40 paired and alternating CPU/native trials per 1080p/1440p/4K size, p50/p95/p99 crop, native copy+readback, command submit, map wait and row read/unmap. Upload/setup separate; timings do not include per-frame upload and WARP is software, not actual GPU acceleration. Mapping validates pitch and device health; completion uncertainty quarantines refs and estimated reservation until isolated process exit. Blocking Map is not interruptible; cancellation only checked between iterations and outer CI timeout is the process bound. Admission estimates are conservative payload/overhead estimates, not measured VRAM/RAM, and COM release is not proof of physical reclamation. No capture API, desktop pixels, swap chain or recording. No resize/color conversion or multi-display GPU benchmark yet.

CI WARP uses GODVIEW_P007_SYNTHETIC_D3D11=1, with no explicit adapter. A future **authorized isolated Windows hardware session** may set GODVIEW_P007_DXGI_DISCOVERY=1, run tests/Offline.ps1, select the exact fresh adapter LUID (concatenate the two eight-digit halves, no colon), then set GODVIEW_P007_D3D11_ADAPTER_LUID and GODVIEW_P007_SYNTHETIC_D3D11=1 and run the same private test harness. Reject absent, stale, malformed, software/Microsoft basic adapter; no automatic fallback. Device selection is not proof of physical GPU execution; corroborate actual adapter with GPU engine counters and independent review. Do not run on an occupied desktop without coordinator's isolation authorization; no drivers/settings changes.

References: https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nf-dxgi-idxgiadapter-enumoutputs ; https://learn.microsoft.com/en-us/windows/win32/api/dxgi/ns-dxgi-dxgi_output_desc ; https://learn.microsoft.com/en-us/windows/win32/api/wingdi/ns-wingdi-displayconfig_target_device_name ; https://learn.microsoft.com/en-us/windows/desktop/api/D3D11/nf-d3d11-d3d11createdevice ; https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-map ; https://learn.microsoft.com/en-us/windows/win32/direct3darticles/directx-warp .

Pending: CI 74–76 complete logs and new head run; native output ABI and actual cleanup; native WARP pixel correctness and latency; explicit adapter hardware execution; GPU compute crop/resize/color conversion with exact CPU reference and matched workload; nonblocking query/fence + cancellation and quarantine; actual driver budget/usage, topology lifetime, physical resource telemetry; display config mapping; WGC and DXGI native acquisition only in explicitly authorized isolated desktop; per-display fair OCR scheduling and native authority fencing; NPU strict execution and matched accuracy; maintained sample/licensing audit. No production integration. W02–W06 acknowledgment request recorded in PR comment 8185803304, previous NPU comment 8185332246; acknowledgments not yet verified. P0-18 correctly identified test-only contracts; coordinator must authorize integration scope before shared production wiring.


## Native benchmark verification and completion audit — 2026-12-29

CI 74–78 full Windows logs independently retrieved. All five native DXGI snapshots show x64, two Microsoft adapters (1414:008C flags 0 and 2), one attached 1024x768 output and successful IsCurrent, four acquired/four released COM references. No consent granted. CI 74 verified 1680 offline checks; CI 75 1681; CI 76–78 1682 each. CI 76–78 genuinely executed WARP feature level 11.0, 40 matched exact 320x180 RGBA8 crop comparisons per 1080p/1440p/4K, row pitch 1280, 230400 logical bytes. CI 76 CPU p50/p95/p99 ms: 1080p .0318/.0423/.0481; 1440p .0297/.0391/.0866; 4K .0496/.0540/.0828. WARP crop+readback .1784/.2180/.2353; .1819/.2577/.3111; .2368/.2556/.2644. CI77 medians CPU .0277/.0204/.0303 vs WARP .1031/.1139/.1249; CI78 CPU .0258/.0279/.0445 vs WARP .1520/.1546/.1805. WARP slower under matched CPU comparison; between-run variability substantial. No physical hardware or acceleration claim. CI77/78 cumulative logical CPU estimates held 34,193,408 -> 87,740,416 -> 196,583,424 before final logical release, physical reclamation unverified. CI79 raw logs pending when reviewed.

75fd242: native owner tracks partial factory/adapter/device/context/source/staging/query outputs from creation, reverse release, no retry after ambiguous release, retain reservations on pending upload/copy/map/unmap or unknown cleanup; preserve primary exception and attach secondary cleanup evidence. Deterministic fake-pointer state tests, not injected native faults. Event query (D3D11_QUERY_EVENT, End, GetData flags 0, require S_OK and TRUE, 2s cooperative timeout, 1ms sleeps, DO_NOT_WAIT Map after completion) compared against blocking Map with matched crops, poll counts and p50/p95/p99. A single native call can still hang; process containment required. No actual native device removal or failure injection yet. Microsoft docs: https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-getdata ; https://learn.microsoft.com/en-us/windows/win32/api/d3d11/ne-d3d11-d3d11_query ; https://learn.microsoft.com/en-us/windows/win32/api/d3d11/ne-d3d11-d3d11_async_getdata_flag . Avoid polling exclusively with DONOTFLUSH before submission is confirmed.

7a03b25: bounded <=64KiB linear byte-region copy into caller-owned storage, zero on denied valid-sized destination, current sequence/expiry/cancellation check, session disposal fencing, separate late OCR/result acceptance. No authority lock over native/provider callbacks. Synthetic same-clock contract, not production authenticated clock or image format/geometry. Strict latest sequence can starve real recognition under continuous capture; semantic useful generations and fair scheduler remain required. Actual multi-display contention unmeasured.

f9ac222: explicit hardware mode now additionally requires GODVIEW_P007_D3D11_HARDWARE_ISOLATED=1 and GODVIEW_P007_D3D11_OUTPUT_INDEX (0..63), fresh LUID selection, attached output descriptor before/after device creation, factory freshness and RGBA8 texture-format support; no WARP fallback. Earlier hardware procedure is superseded by these requirements. Opt-in flags are not proof of user consent or physical isolation; run only in coordinator-authorized isolated actual hardware environment. Snapshot identity does not establish persistent monitor authorization; no desktop capture. Physical Intel/NVIDIA execution remains pending; require GPU engine and adapter/device telemetry, RAM/VRAM, independent W04 verification, W06 inference adapter compatibility.

Outstanding next: retrieve CI79 and event candidate logs, prove per-resolution actual release counters; add measured CPU polling overhead and device-loss/cancellation recovery, dedicated contained native process with explicit timeout and externally observed termination; bounded recognition fairness with per-display producer admission and stale generation quarantine; QueryDisplayConfig persistent identity; incremental OCR, D3D compute resize/color and region processing; strict NPU execution with W06. No production integration authorized.


## Event query verification and explicit ownership phases — 2026-12-29

CI 80–84 full Windows logs retrieved. All ran WARP feature 11.0, exact byte equality of 40 pairs per resolution (120 matched region pairs/run), pitch 1280, 230400 bytes, five D3D11 reference releases/resolution, cumulative 196583424 CPU estimate before logical release; no physical RAM/VRAM reclamation proof. Counts: 80 1692, 81–84 1699 offline checks. CI80 Map p50/p95/p99 ms 1080p .1717/.1963/.2199; 1440p .1665/.1953/.1966; 4K .1930/.2373/.2559. Event 1.9271/2.0154/2.0316; 1.6113/2.0121/2.0243; 1.5586/1.9917/2.0124. CI81 1080p event p99 40.0381 ms; 102 polls/40 samples. CI84 Map .0972/.1330/.1421; .0962/.1281/.1350; .1280/.1530/.1625, event 1.7738/2.0158/2.0169; 1.8854/2.0145/2.0213; 1.7403/1.9967/2.0231. Event path slower across all runs; sleep/scheduler confound, not pure GPU execution. CI80 init 2.195/2.341/5.081 ms (texture/query setup, excludes device creation); event polls 80/80/79. No CPU or physical cancellation measurements in prior runs.

325e34c allocates source/staging/query without initial data, then separate UpdateSubresource upload from pinned deterministic source; allocation failure before any command permits COM retirement rather than optimistic quarantine. Track initializing, ready, upload in-flight/pending, copy in-flight/submitted, query in-flight/pending/complete, map in-flight/mapped/unmapped. Retain pin if upload return uncertain; successful UpdateSubresource captures CPU input, but GPU completion still requires proof. Completion observed during cancellation is retained as proof before rejecting result. Fake-pointer transitions and 32 repeated allocation failure/budget tests, not native fault injection. Microsoft refs https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-updatesubresource ; https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11device-createtexture2d .

b872e4c compares blocking Map, End + default GetData, and End + explicit Flush + DONOTFLUSH with six balanced orders, 42 matched crops/mode/resolution; warmups per strategy; record process-wide CPU deltas, poll count and actual wait wall time, separate upload/Flush costs. CPU reference evaluated first (not counterbalanced against native modes). Flush submits but does not prove completion; do not poll DONOTFLUSH before submission. Ref https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-flush ; https://learn.microsoft.com/en-us/windows/win32/api/d3d11/ne-d3d11-d3d11_async_getdata_flag . Exact process-handle containment already in reserved Offline.ps1 (85d1fa5); successful run doesn't prove timeout termination. No busy spin; native calls still potentially blocking. CI85–87 pending complete raw logs.

6ae7444 separates admitted from successfully published sequence, denies older late publication, leaves previous valid result current when newer acquisition fails, and adds round-robin selection over authorized pending displays. Latest successful sequence is not semantic equality; continuous successful capture may still invalidate OCR. Producer fairness, generation-aware cancellation, exact-content identity and end-to-end perception latency still require work. No production wiring. W03 semantic freshness, W04 independent validation, W06 accelerator and admission contracts remain dependencies. Next: verify CI85–88, compare Flush CPU/latency, extend native failure containment tests, actual GPU/NPU isolated authorization, persistent monitor identity, incremental OCR and measured full perception path.
