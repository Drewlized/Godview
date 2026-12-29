# P0-02 engineering backlog

Owner: Worker 02. Existing reservation and PR #4. No changes to Streaming.cs or shared dependencies without coordinator approval.

| ID | Priority | Item | Evidence / acceptance |
|---|---|---|---|
| A01 | P0 | Pause/unmute accuracy | Tiny.en synthetic exact 1/8 and 0/8; compare Parakeet and final route on identical clips; expand human corpus |
| A02 | P0 | Noisy word insertion | Tiny.en noisy WER 180.2%; report excess words and repeated phrases; no unsafe truncation |
| A03 | P0 | Conflicting close verification | Candidate 7b248e2/4822a14; abstain on unrelated controls; verify CI and corpus |
| A04 | P0 | Negation and silence | CI #25 passed; expand contractions, corrections, noise-only and interrupted turns |
| A05 | P0 | Endpoint recovery | Late reindex and malformed packets tested; physical unplug/replug and same-ID recovery outstanding |
| A06 | P1 | Native format negotiation | Current WinMM fixed 16k mono; test 44.1/48/96k, PCM/float, mono/stereo/multichannel, virtual endpoints |
| A07 | P1 | Model switching memory | Bounded cache CI passed; measure native working set, cold reload, failure recovery |
| A08 | P1 | CPU and latency | Repeat baseline/candidate, thread sweep, cold/warm p50/p95, real-time factor |
| A09 | P1 | Streaming partial recognition | P0-04 coordination; revision/turn IDs, cancellation epoch, final-only action dispatch |
| A10 | P1 | Long-running stability | Repeated capture, cancellation, endpoint changes, model switches; handles and memory trend |
| A11 | P1 | Multilingual and accents | Human corpus with consent; per-language WER and control safety |
| A12 | P2 | GPU acceleration | Evaluate ONNX Runtime providers and whisper.cpp backends, license and deployment cost |
| A13 | P1 | Accessibility | Device selection keyboard/screen-reader checks, meaningful recovery messages |
| A14 | P1 | Privacy | No retained audio; inspect diagnostics for transcript leakage; synthetic CI only |

## Research and scope proposals

- Windows Core Audio: https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/low-latency-audio
- WASAPI packet flags: https://learn.microsoft.com/en-us/windows/win32/api/audioclient/ne-audioclient-_audclnt_bufferflags
- Sherpa-ONNX: https://github.com/k2-fsa/sherpa-onnx
- NVIDIA NeMo: https://github.com/NVIDIA/NeMo
- ONNX Runtime threading: https://onnxruntime.ai/docs/performance/tune-performance/threading.html
- Whisper native inference: https://github.com/ggml-org/whisper.cpp
- Silero VAD: https://github.com/snakers4/silero-vad
- OpenAI Skydive: public architecture reference only; do not assume access to proprietary implementation.

Request coordinator approval for shared project dependency changes (src/DrewOrbit.csproj) needed for WASAPI prototype; P0-04 owns Streaming.cs and must implement any partial-transcript transport or action gating changes. P0-02 can prototype isolated recognition tests in tests/p0-02 without changing shared files.

## Verification checkpoint

CI #28 Windows job passed; independent Parakeet and Whisper jobs running at inspection. Latest safety candidate requires fresh CI. No physical validation or production performance improvement claimed.

## CI #28 measured failure
Raw Parakeet: clean WER 16.7%, noisy 29.2%, pause 4/8, unmute 4/8; noiseawb05 unmute -> mute. Raw benchmark must retain safety failure. Candidate 50eb178/e906617 requires mute polarity agreement and abstains on close/pause disagreement. Combined production benchmark e464b5c/670a405 uses small.en verifier; acceptance zero opposite controls, report exact recall and p95 latency, no claim until measured. Raw model failure remains visible. Native WASAPI isolated experiments permitted; production project changes still require approval.

## CI #35 / isolated native capture checkpoint
PR mergeable=true at dc7cfbf, Windows job passed, speech jobs pending. 423afaa adds transcript-level correct/rejected/wrong counts and p99; actual action metrics require P0-04 disposable integration. e0fd7f4/e307c97/f8cb4ff isolated WASAPI probe, explicit endpoint only, enumeration default, no audio storage. Acceptance: compile on Windows, test native formats 44.1/48/96 kHz, PCM/float, capture callback p95/p99, no fallback on disconnect, compare expected frames vs received, 30-minute and 8-hour runs with memory/handle trends. Current probe measures max callback gap only, not packet loss or end-to-end latency. Model hashes must be independently verified before pinning. Correlated recognizer errors, corrections, rapid commands, Spanish and human accents remain outstanding.

## CI #35 combined regression
Raw/combined clean WER 16.7/22.9%, noisy 29.2/32.3%, mute/unmute exact 10/16 -> 0/16, safety 1 -> 0. CPU 126414 -> 303327 ms, peak RSS 816652288 -> 1603723264 bytes. Do not accept zero recall. Independent small.en verifier mode 9ee6fc2/d0e09bf diagnoses acoustic vs context failures without weakening assertions. Observed hashes (not independently authenticated): Parakeet archive 32138e576b4f074155bb3c51f3a7c242c741948b5fce2c6e670cfbf43ccd4775; small.en c6138d6d58ecc8322097e0f987c32f1be8bb0a18532a3f88f734d1bbf9c41e5d. Probe bd47fa5 supports explicit up to 8h and Ctrl+C, received frames and final resource snapshot; device position/flags and periodic trend still needed. CI #41 running at inspection. Coordinate intent corrections with Worker 03 and partial/action handoff with Worker 04; no shared file edits.

## Full-context and bounded buffering experiments
fb6e842/a07a4fc compare production shortened small.en context with 1500 frames, same synthetic corpus/runner; no production change. Acceptance: report correct/rejected/wrong, WER, cold and warm median/p95/p99, CPU and peak memory; recover mute/unmute recall without new safety violations, independent holdout before adoption. 73d05ed/beab91d/7b222b7 isolated fixed-capacity frame ring and hardware-free CI self-test; verify concurrent stress, allocation counters and overflow accounting before capture integration. Native device positions, timestamp flags, resampling, actual clock drift still outstanding. CI #41 Windows passed; #45 pending at inspection. No hardware opened.

## CI #45/#50 diagnostic and concurrency checkpoint
Coordinator CI #41 raw correct/rejected/wrong 43/20/1; combined 34/30/0, mute/unmute 0/16. CI #45 Windows and Whisper passed, recognition pending; #50 running. 1b539d4 synthetic-only PCM peak/frame, primary latency/transcript and polarity agreement traces; no production logging. baea2c1 concurrent 100000-frame ordering test, 127-frame capacity, 15s deadline; retry overflow count is not actual packet loss. Before capture integration require discontinuity epoch, invalidation of incomplete utterances, contention/allocation measurements. Worker 03 correction/negation lifecycle, Worker 04 stale partial/final dispatch and Worker 06 acceleration/model memory coordination requested; no shared edits. Holdout corpus, native position flags and independent model integrity remain outstanding.

## Continuity and research checkpoint
f3c9596/60968f0 isolated generation and sequence validator, nonretryable loss fixture; native integration and action invalidation pending. RESEARCH.md documents Microsoft packet semantics, Moonshine licensing and Sherpa streaming candidates. holdout.json freezes independent English/Spanish text and intent expectations; audio generation and scoring pending. PR mergeable=true at 5dfb058; earlier conflict not reproducible. CI #45/#50 recognition jobs running at inspection.

## Utterance identity and acoustic padding
Isolated UtteranceGate d88818c/5cacd29 rejects stale session/generation/utterance/revision and duplicate final tickets; serialized owner only. Wire invalidation to continuity and cancellation before integration. Synthetic padding experiment GODVIEW_PADDING_MS=0/200/500 preserves original PCM samples, compare raw hypotheses and latency; not executed yet. CI #50 Parakeet running, #59 queued at inspection. No production decoder changes.

## Native PCM conversion checkpoint
52943d6/538e71d isolated PCM16/24/32 and float conversion with caller-owned buffers, equal-weight mono downmix, finite sample and alignment checks. CI pending. Output may be partially written on nonfinite input; caller must discard failed packet and invalidate utterance. No resampling or channel-mask support yet. CI #50 independent default recognizer step failed; job log endpoint returned 404 BlobNotFound while running. #59 Windows passed, recognition running; #64 queued. Benchmark cost: propose consolidated commits and separately scheduled acoustic jobs only after coordinator confirms required checks; no coverage removed. Padding experiment and holdout execution remain pending.

## Acoustic execution and diagnostic retention
 af27377 adds 200/500ms symmetric padding verifier runs, preserves nonzero exit, captures stderr in all four existing reports, retains both padding reports; recognition timeout 60min. CI #50/#59 recognition logs 404 BlobNotFound, only speech-comparison artifacts listed. #59 Windows and Whisper passed. No exact raw failure established. Cost tradeoff: additional inference; coordinator-approved investigation of fast/expensive split still requires required-check verification before changing triggers. PCM and lifecycle candidates await Windows CI.

## CI50 full context and streaming resampling
CI50 completed: raw safety assertion 1 violation, combined/short/full 0. Unmute 4/0/0/1 of 8; noisy median 403/1510.5/1182.5/5859ms. Full context not suitable default. 0ac425f/f4a7b1f stateful rational box-filter downsampling prototype 44.1/48/88.2/96kHz to 16kHz; chunk equivalence, clipping, silence, cancellation, NaN fixtures. Not production quality anti-aliasing; measure frequency response and allocations, compare bandlimited alternative. Reset on discontinuity, discard partial output on cancellation. CI pending. #59/#64 Windows/Whisper passed, recognition running. PR mergeable true at abe878b; no history changes.

## CI72 and independent acoustic corpus
CI72 52509250792 Windows all steps and Whisper passed, raw recognizer step failed, remaining acoustic steps pending. 6a8cd1f adds independent pre/post padding and original PCM SHA256. 968c5bf/94056de generate 192 synthetic English/Spanish evaluation WAVs with manifest, regional voices, two speeds and clean/10/20 dB nominal noise. First successful artifact must be retained and reused; generator versions recorded but not pinned, no human claims. Silence variants remain silent. Additional polarity, clipping, packet loss and background conversation cases outstanding. No holdout tuning. PR mergeable true at 83729a4; no history changes. Native FIR, timestamps, streaming model comparisons and dispatch integration outstanding.

## FIR and independent context checkpoint
ca6d496/b4db02a isolated 129-tap Blackman FIR plus rational conversion, 1kHz/12kHz RMS and packet equivalence tests. Not polyphase; extra scratch, output capacity conservatively input-sized; frequency sweep, CPU, allocations, impulse and drift pending. All seven padding configurations scheduled, timeout 90min cost tradeoff, safety exits retained. CI72 recognition running raw failed; CI76 queued, holdout not yet frozen. PR mergeable true at 7bf6874 base 50d31b2; no history changes.

## Native packet clock checkpoint
9c742ff/ee7ac94 synthetic native device position/QPC100ns/flags validator, generation invalidation, nominal drift and -100ppm regression; premature capture stop now fails. Native GetBuffer integration, silent payload zeroing, rate-change invalidation and hardware tests pending. CI72 recognition still running, CI76 queued, no frozen corpus artifact. PR mergeable false at 0d907bc base 50d31b2; no history changes. FIR and context tests pending. Worker01/03 use monotonic frame/QPC mapping only after continuity validation.

## Format and cancellation correction
4f5c399/9bd1c31 bind rate to generation, reject equal timestamps/unknown flags, require successful duration and no cancellation. Dedicated race tests and timestamp quality degradation pending. CI76 Windows/Whisper/holdout passed; freeze artifact 18140068832 SHA256 3bb5c73c0c333492ee88e78d2e13151f8e8b2371d4e45dd9b77c068e2a29db8b; reuse this artifact, contents not independently inspected. CI72 recognition running; CI82 52510741870 queued. Native integration and alternate models pending.
