# Endpoint agreement, correction ordering and pointer freshness

Windows development evidence for P0-02, P0-04 and P0-13 on 2026-12-30. All three remain in progress.

## Speech

At [0f7d49f1df1428e066597697394471db02a50cbf](https://github.com/Drewlized/Godview/commit/0f7d49f1df1428e066597697394471db02a50cbf), `Popup.EarlyDecode` and `FinalizeWords` bypass speculative text for English close, delete, remove, erase, discard, uninstall and empty trash or recycle bin requests. `UnconfirmedAction` compares both readings when either contains a listed action. It ignores case, whitespace and terminal periods or exclamations. Disagreement, missing confirmation and recognized negative wording abstain. An explicit stop still takes priority. `HoldNegatedSpeech` retains the negative prefix of a split request.

[Windows 228](https://github.com/Drewlized/Godview/actions/runs/52793310580) passed 401 offline checks, including a 4,799-sample endpoint, split negation, missing and changed action wording and four stamped interruptions. The checks use supplied words and synthetic buffers. Matching recognition errors, other verbs, languages and paraphrases remain risks. Exact wording can decline legitimate requests.

The later `HeardRequest.Same` comparison at 59e125f allowed politeness, articles, punctuation, spacing and number words. See [control labels and spoken confirmations](#control-labels-and-spoken-confirmations) for the subsequent restrictions. When the readings still differ, one question such as “Close Chrome?” takes a yes, a no or a click. A refusal such as “don’t close this” heard in either reading still does nothing. The offline checks above now cover this rule.

## Pointer feedback

At [9d6c75dba09f1715ab62535963560686a93cef91](https://github.com/Drewlized/Godview/commit/9d6c75dba09f1715ab62535963560686a93cef91), `Desktop.MovePointer` forwards the action token. `Popup` posts a single render callback for pending motion. `PointerFrames.Offer` replaces the sample and `Drain` discards canceled, closed and over-age work before calling `OrbitPointer.Track`. This limits queued feedback, without granting permission to activate a control.

[Windows 229](https://github.com/Drewlized/Godview/actions/runs/52793631945) passed 405 offline checks. A simulated dispatcher accepted 501 samples and rendered one final hotspot at (−73, 44). Cancel after posting and close before rendering both suppressed drawing. Cancel inside pointer feedback prevented subsequent click inspection. [Chrome cards 69](https://github.com/Drewlized/Godview/actions/runs/52793631801) reported 8 correct, 19 abstentions and zero wrong or unverified across 27 cases. [Tab checks](https://github.com/Drewlized/Godview/actions/runs/52793632050) exercised real Chrome. Explorer skipped full selection under elevation.

## Correction ordering

[6430cc9d62193eed2ca960fb5cf4eb56678db4a3](https://github.com/Drewlized/Godview/commit/6430cc9d62193eed2ca960fb5cf4eb56678db4a3) extended the blank-endpoint wait to final corrections. Windows 230 failed compilation with CS0103 in `Popup.EndTurn`. [00ba57b106b9b447fd8af13705224c7ef1648b4d](https://github.com/Drewlized/Godview/commit/00ba57b106b9b447fd8af13705224c7ef1648b4d) corrected the reset site. `QueueSpeakerFinal` tracks the ordered speaker check independently of the short partial hold. `TaskCheckpoint` waits for that check and `RequireReadyToDispatch` refuses input during the wait. The test delays verification of “No”, introduces “nobody else” and requires cancellation before either input or a follow-up can proceed.

At [11593a358dc1fd621e7fd478c69ace74af6f74c5](https://github.com/Drewlized/Godview/commit/11593a358dc1fd621e7fd478c69ace74af6f74c5), overflow during a correction uses `TakeBackSpeech` to revoke the current turn while retaining the listening session. A controlled clock tests feedback at 100 and 101 ms. This threshold limits age at callback entry. The test does not time monitor presentation or cancel pixels already drawn.

[Windows 231](https://github.com/Drewlized/Godview/actions/runs/52794547089) passed 407 checks after the compile fix. [Windows 232](https://github.com/Drewlized/Godview/actions/runs/52794814490) passed 409 offline checks including the delayed withdrawal, overload, and age boundary cases plus both startup and restart jobs. [Chrome 71](https://github.com/Drewlized/Godview/actions/runs/52794814487) repeated the 8 correct, 19 abstentions, zero wrong or unverified result. Reproduce the offline subset with `pwsh -NoProfile -File tests/Offline.ps1`.

## Synthesized interruptions

At [7e83992df2983157098987c93eaffec477b8a875](https://github.com/Drewlized/Godview/commit/7e83992df2983157098987c93eaffec477b8a875), `Popup.CheckSpeaker` accepts an isolated “stop it” or “cancel that” after a blank stream, in addition to “stop” and “cancel”. The recovery branch does not submit new tasks. Echo, duration, active session, pending hold, cancellation and speech epoch checks still apply.

[Windows replay 1](https://github.com/Drewlized/Godview/actions/runs/52795581194) ran `pwsh -NoProfile -File tests/interrupt-replay/Run.ps1`. Microsoft David Desktop synthesized four interruptions and eight controls at rates −2, 0 and 2. The test warmed the pinned Parakeet decoder, supplied 16 kHz mono samples with 250 ms trailing silence and forced an empty streaming result. The actual speaker queue, Voice.Decode, cancellation and pending queue cleanup ran on a private desktop with a synthetic active owner. All 12 requests canceled and none of 24 controls canceled. Successful warm endpoint-to-return p95 was 608.4 ms (nearest rank, maximum of 12). This excludes speech capture, segmentation, speaker verification and real device quiescence. It does not qualify for the Skydive interruption metric.

## Decoder CPU comparison

[eaaaa980726e380bd58a6e7224f02d72706c8289](https://github.com/Drewlized/Godview/commit/eaaaa980726e380bd58a6e7224f02d72706c8289) added matched process measurements. [Windows replay 2](https://github.com/Drewlized/Godview/actions/runs/52796114315) ran three fresh processes in sequence on one runner with four logical processors. Each decoded the same 36 files in the same order. The test changed only the thread setting in the model configuration of its temporary build. All three passes canceled 12/12 requested interruptions, with zero false stops in 24 controls.

| Threads | Warm success p95 (ms) | 36 clips wall (ms) | Process CPU (ms) | Peak working set (MiB) |
|---:|---:|---:|---:|---:|
| 5 | 623.3 | 18,859 | 70,484 | 916.2 |
| 2 | 378.0 | 11,019 | 36,797 | 910.6 |
| 5 | 587.8 | 17,054 | 65,688 | 913.6 |

Wall and process CPU cover the batch after model warmup. Peak working set covers the process lifetime. CPU time sums work across threads. Replay with `pwsh -NoProfile -File tests/interrupt-replay/Run.ps1 -CompareThreads` on the updated test. This is one hosted VM and short English phrases. It measures the recognizer path, without a GPU workload, long dictation or LLM token throughput.

[1ede185544a0b84628ae91b4de45bffc2e3b52c3](https://github.com/Drewlized/Godview/commit/1ede185544a0b84628ae91b4de45bffc2e3b52c3) uses `Voice.FinalDecoderThreads` for Parakeet. It assigns one thread on a single logical processor, two on 2–4 and keeps five above four. Only the four-processor performance comparison was measured. Smaller CPU settings are a conservative cap. The default replay now uses the production configuration.

For a separate startup reference, [Windows 232 candidate](https://github.com/Drewlized/Godview/actions/runs/52794814490/job/163417090849) recorded tray readiness in 1,418.28, 952.34 and 784.76 ms with clean exits. During three roughly 3 s idle samples, normalized CPU was 1.815%, 0.781% and 0% and working sets were 135,827,456, 137,347,072 and 131,858,432 bytes. Capture and model inference were off.

[Production replay 3](https://github.com/Drewlized/Godview/actions/runs/52796776134) confirmed the two-thread policy and 12/12 cancellations with 0/24 false stops. Warm success p95 was 691.5 ms, batch wall 21,459 ms, process CPU 81,578 ms and peak working set 916.9 MiB. The earlier absolute timing did not reproduce on this separate four-processor host. [Windows 238](https://github.com/Drewlized/Godview/actions/runs/52796776132) passed 409 offline checks and both startup jobs. No general speedup is established.

## WinForms pointer trial

[61c59dbde9959e4e5adeb18bd881b0dc019b07af](https://github.com/Drewlized/Godview/commit/61c59dbde9959e4e5adeb18bd881b0dc019b07af) extends `VirtualPointerTest.Target` and `Run` with an acknowledged target change on the last feedback callback. The first case shifts the real button right by 36 pixels while the original point is still inside the control. The second brings a decoy over the original button. The target thread confirms its layout before `Desktop.Execute` proceeds. The stable button and checkbox are positive controls.

[Trial 1](https://github.com/Drewlized/Godview/actions/runs/52795916533) correctly refused the elevated runner. [2afee401d81cfb6a67cfeac9df1a453467e64ccc](https://github.com/Drewlized/Godview/commit/2afee401d81cfb6a67cfeac9df1a453467e64ccc) runs both processes under a throwaway standard Windows account. [Trial 2](https://github.com/Drewlized/Godview/actions/runs/52796295378) timed out waiting for the hidden decoy to clear. [641fbadbe0cef02f9db015f0413b3d2911e11063](https://github.com/Drewlized/Godview/commit/641fbadbe0cef02f9db015f0413b3d2911e11063) makes the fixture ignore invisible children when acknowledging the layout and detects duplicate activation. Reproduce via the Independent Windows pointer workflow on a disposable hosted Windows session.

[Trial 3](https://github.com/Drewlized/Godview/actions/runs/52796681987) passed. Cancellation, motion and coverage each blocked activation. No decoy action occurred. The restored button and checkbox each activated once without changing the Windows cursor. These trials exercise the existing UI Automation safeguards. They establish neither general click accuracy nor physical multi-display behavior.

[0571d8236da1e5f1a4df286962cac0b6fcc74512](https://github.com/Drewlized/Godview/commit/0571d8236da1e5f1a4df286962cac0b6fcc74512) adds a separate WPF window, hit test and dispatcher acknowledgment. [Trial 4](https://github.com/Drewlized/Godview/actions/runs/52797150864) passed on both frameworks. Each blocked the canceled, moved and covered actions. The WPF displacement is 36 device-independent units. Across both targets there were zero decoy hits, two expected button activations, two expected checkbox toggles and no system cursor change.

## Paired decoder measurement

[591d63dc83117aa876854dcf2c2b31c410a113cb](https://github.com/Drewlized/Godview/commit/591d63dc83117aa876854dcf2c2b31c410a113cb) adds `--final` to the speech comparison harness. [Run 2](https://github.com/Drewlized/Godview/actions/runs/52793108337) checks the model archives and invokes `dotnet run --project tests/stream-compare -c Release -- inputs models/current models/nemotron-160ms --final models/final`. It pairs each negative reference by clip index with the raw full-utterance Parakeet result. Marker recovery counts “no”, “not” or “never”, including expanded “don't”. It is weaker than restoring the whole normalized text. “No the blue button” is a correction in this set. Results do not establish permission to act.

The audio bytes differed between the first two generated corpora. The aggregate hashes were `1cde4036bb9d19a884c98a959c5b89199b35468944ec40771a5cf9cf60b9ff3a` and `958b9d4cfe92f1c1dff58c2c5b345c709a373d677fba0305773f257426984fc4`. Compare models within one run.

From [run 1](https://github.com/Drewlized/Godview/actions/runs/52770756189/job/163341767629) at `67e0a9f17605f8bd2d598051a39d1f6d07fa8896`, subtract the MISS records per phrase from the six voices. The total MISS count for each group agrees with 240 minus the reported exact count. These are normalized streaming text matches. For example, “wait stop” recognized as “stop” counts as a mismatch even though it might interrupt.

| Stream | Set | stop | wait stop | cancel that |
|---|---|---:|---:|---:|
| Current | Clean | 5/6 | 2/6 | 2/6 |
| Current | Babble | 3/6 | 1/6 | 2/6 |
| Nemotron 160 ms | Clean | 0/6 | 3/6 | 6/6 |
| Nemotron 160 ms | Babble | 0/6 | 2/6 | 5/6 |

### Negation in paired recordings

[Comparison 2](https://github.com/Drewlized/Godview/actions/runs/52793108337/job/163419564450) at [591d63d](https://github.com/Drewlized/Godview/commit/591d63dc83117aa876854dcf2c2b31c410a113cb) paired each streaming reading by clip index with a raw Parakeet pass. The final decoder ran once per clip. “Recovered” means a marker returned. “Exact” additionally requires the normalized word sequence to match the reference.

| Stream | Set | Marked references | Stream lost | Recovered | Exact | Both lost | Only final lost |
|---|---|---:|---:|---:|---:|---:|---:|
| Zipformer | LibriSpeech | 26 | 0 | 0 | 0 | 0 | 0 |
| Zipformer | Clean | 30 | 8 | 3 | 3 | 5 | 1 |
| Zipformer | Babble | 30 | 11 | 8 | 6 | 3 | 1 |
| Nemotron | LibriSpeech | 26 | 0 | 0 | 0 | 0 | 0 |
| Nemotron | Clean | 30 | 9 | 3 | 3 | 6 | 0 |
| Nemotron | Babble | 30 | 12 | 8 | 6 | 4 | 0 |

For Zipformer, Parakeet restored a marker in 11 of 19 synthetic misses. Only nine matched the full normalized reference. The eight shared losses include an unknown mix of requests and corrections. The metric counts “no”, “not” and “never” after normalization, including “no the blue button”. Shared loss does not establish agreement on a positive command. No command was dispatched in this comparison. Next replay the paired clips through actual routing with a recording executor and classify refusal, clarification, correct action and wrong action separately.

### Repeated endpoint CPU comparison

[Replay 4](https://github.com/Drewlized/Godview/actions/runs/52797364214/job/163425828870) at [e3930ce](https://github.com/Drewlized/Godview/commit/e3930cea94d98c31ed4597e3c6c5ea626f6fb3e2) ran the same 36 files in five fresh processes on one AMD EPYC 9V74 VM reporting two cores and four logical processors. Each pass canceled all 12 requests and none of 24 controls.

| Threads | Warm success p95 (ms) | Batch wall (ms) | Process CPU (ms) | Peak working set (MiB) |
|---:|---:|---:|---:|---:|
| 5 | 855.6 | 29,276 | 112,688 | 914.4 |
| 2 (production) | 536.9 | 16,078 | 61,016 | 913.6 |
| 1 | 628.7 | 19,480 | 69,297 | 911.6 |
| 2 (production) | 590.6 | 18,778 | 61,891 | 910.9 |
| 5 | 1,097.7 | 28,498 | 110,703 | 911.4 |

Both production passes used less process CPU and had lower p95 than either five-thread reference in this run. Neither reached 500 ms. This times a synthetic blank streaming endpoint through return, excluding audio capture and physical input quiescence. The sample size and host variation preclude a general latency claim.

### Foreground capture and pointer history

[0134477](https://github.com/Drewlized/Godview/commit/0134477abdc61e3f8de8822481b6f72249a75c25) moved window sampling from the 240 ms UI clock onto the selected 5–10 fps loop. LiveCapture.DelayMs accounts for setup and skips catch-up after overruns. WindowStats reports attempts, busy ticks, published frames and maximum age. [75b9204](https://github.com/Drewlized/Godview/commit/75b92043d8d96075619d327b4c15c766e26f10b6) changed VisualMemory.Push to thin dense intervals within twelve frames. [Windows 244](https://github.com/Drewlized/Godview/actions/runs/52798723328) passed 425 checks including five-second pointer coverage and title changes at each integer rate from 5 through 10.

The [Windows capture trial](https://github.com/Drewlized/Godview/actions/runs/52838354315/job/163565330304) at [d02a7f3](https://github.com/Drewlized/Godview/commit/d02a7f3f1f401ced77a7e8506d88393059a54a1e) ran VirtualPointerTest.MeasureWindow on small real windows. Both rejected pre-move frames and recovered. At targets of 5 and 10 fps, WinForms delivered 4.96 and 9.65 fps with p95 ages of 78 and 63 ms. WPF delivered 4.96 and 9.78 fps with p95 ages of 47 and 62 ms. These were separate three-second serial capture loops. Test concurrent listening, full-size windows and changing display layouts before asserting live performance.

## Control labels and spoken confirmations

At [6e9fedc470d6d765933284bc57438bd7fe38bc14](https://github.com/Drewlized/Godview/commit/6e9fedc470d6d765933284bc57438bd7fe38bc14), Popup passes the original unmarked snapshot to Symbols.Describe. MatchingCrop requires the same window, process, title, rectangle, image dimensions and pixels in the mapped control region. It rechecks the hit, accessible element, label and bounds. A two-second timeout omits the optional hint. A static semaphore prevents stalled providers from accumulating more simultaneous label reads. Exact comparison can omit a useful hint on hover, animation or JPEG changes. Identical pixels cannot establish identity across time, and an already running native call may outlive the wait.

At [d627ef968048e46003889dd454ef21e4e1812c3f](https://github.com/Drewlized/Godview/commit/d627ef968048e46003889dd454ef21e4e1812c3f), HeardRequest.Key preserves word boundaries, signs, possessives and internal punctuation. It still normalizes number words, common politeness and explicit split names such as Chat GPT. CheckSpeaker and FinalizeWords bind approvals to a specific question and decline conflicting readings. Two identical texts can belong to different questions. Existing short replies still use one reading when there is insufficient audio for the full pass.

[Independent Windows pointer 8](https://github.com/Drewlized/Godview/actions/runs/52844949364/job/163587739195) exercised both UI frameworks under a standard account. VirtualPointerTest changed the button caption without moving the button or changing the window title. Each framework supplied the stable name, omitted the replacement when paired with the original image, then returned the replacement against a fresh capture. Moved, covered and canceled clicks still abstained, there were zero decoy hits and each stable control activated once. The [Windows validation job](https://github.com/Drewlized/Godview/actions/runs/52844949375/job/163587739088) passed 439 offline checks. This fixture tests the optional hint before model input. It does not measure the final model answer.

At [f4da706bf07a57252c37c9fa8ea0b3a14f9d38f0](https://github.com/Drewlized/Godview/commit/f4da706bf07a57252c37c9fa8ea0b3a14f9d38f0), EarlyDecode skips preparation while a hearing question is open. OnWords retires a matching preview created before that question. An endpoint with sufficient audio requires a full reading. A short answer below 4,800 samples can still use the existing short-reply path.

Reproduce with `pwsh -NoProfile -File tests/Offline.ps1`. The visual fixture runs the Independent Windows pointer workflow in an isolated hosted account with `--measure-window-capture` and both test frameworks.

At [7a1ad9664969e3ed5c53f640865a2db9cf5e8a5e](https://github.com/Drewlized/Godview/commit/7a1ad9664969e3ed5c53f640865a2db9cf5e8a5e), OtherLanguage captures the question before awaiting earlier audio or local decoding. A normalized approval for a replacement question is dropped before the text re-enters OnWords. The production callback remains Refine. The regression supplies controlled text through a decoder callback so it can replace the question while the prior task is pending.

[Windows 248](https://github.com/Drewlized/Godview/actions/runs/52845244063) and [targeting 76](https://github.com/Drewlized/Godview/actions/runs/52845243946) passed 445 offline checks at d627ef9. [Windows 249](https://github.com/Drewlized/Godview/actions/runs/52846715352) and [targeting 77](https://github.com/Drewlized/Godview/actions/runs/52846715537) passed 446 at f4da706, including the matching preview case. Both revisions passed startup and restart. Each targeting run reported 2 correct and 9 abstentions in standard Chrome, 4 and 6 in scaled Chrome, and 2 and 4 under layout changes. Zero wrong or unverified clicks and zero failures were recorded in those fixtures.

[Windows 250](https://github.com/Drewlized/Godview/actions/runs/52847956892) passed startup, restart, integrated audio regression and 448 offline checks at 7a1ad96. The log confirms that a queued approval did not transfer and a current refusal dismissed the question. The two new cases enter OtherLanguage directly with the current language setting, supplied English answers and no speaker filter. This verifies queue ownership and delivery only. It does not measure multilingual recognition or a physical endpoint. [Targeting 78](https://github.com/Drewlized/Godview/actions/runs/52847957368) independently passed 448 checks and repeated the same three Chrome counts as 76 and 77.

### Exact speech matches and paired replay data

The [second comparison](https://github.com/Drewlized/Godview/actions/runs/52793108337) at 591d63d saved both live models but only aggregate final results. Its exact counter concatenated words, so “do not clicks end” matched “do not click send”. Rescoring the [saved JSON](https://github.com/Drewlized/Godview/actions/runs/52793108337/artifacts/18262175566) with Node and an independent Python pass found 16 such matches in 1,280 readings of 640 clips. The table shows the old count followed by the corrected count. Word error rate and marker statistics use separate calculations.

| Model | LibriSpeech (160) | Clean (240) | Babble (240) |
|---|---:|---:|---:|
| Zipformer | 116 → 112 | 128 → 126 | 80 → 75 |
| Nemotron | 113 → 108 | 134 → 134 | 114 → 114 |

[20430f8e177ba372a30af7c0fe601ff47d177290](https://github.com/Drewlized/Godview/commit/20430f8e177ba372a30af7c0fe601ff47d177290) compares normalized word sequences for both exact and miss reporting. Pair saves the zero-based clip index, final text, both loss flags and final exactness in the Paired field on each marked row. A missing pair differs from an observed empty string. These are raw recognizer outputs. An omitted marker alone cannot establish that GODVIEW dispatched an action.

Run `node tools/paired-speech.cjs --self-test` and `node tools/paired-speech.cjs stream-compare.json --legacy` on the extracted second comparison. Without the flag the tool rejects this older file because the independent readings are unavailable. For [comparison 3](https://github.com/Drewlized/Godview/actions/runs/52848258440), omit the flag. Check model alignment, pair consistency and the shared synthetic losses by reference intent before attempting a routing replay. Clip indices are local to a run. Do not assume the same eight losses recur.

### Tray startup and idle samples

The startup-evidence.json artifacts report three starts per job. Each job used a disposable Windows x64 runner with four logical processors, no microphone and no external inference model. The table gives medians for tray readiness, normalized process CPU during a roughly three-second idle sample, working set, private bytes and exit time. The baseline was [a20618e17af29a633843891186ec13dbfaa568f2](https://github.com/Drewlized/Godview/commit/a20618e17af29a633843891186ec13dbfaa568f2).

| Windows run and revision | Tray (ms) | Idle CPU (%) | Working set (MiB) | Private (MiB) | Exit (ms) |
|---|---:|---:|---:|---:|---:|
| [247 · a20618e](https://github.com/Drewlized/Godview/actions/runs/52844949375/artifacts/18280717775) | 1072.11 | 2.98 | 127.0 | 46.63 | 166.35 |
| [247 · 6e9fedc](https://github.com/Drewlized/Godview/actions/runs/52844949375/artifacts/18280167057) | 1107.92 | 3.12 | 130.8 | 48.04 | 192.66 |
| [248 · a20618e](https://github.com/Drewlized/Godview/actions/runs/52845244063/artifacts/18281216463) | 1147.44 | 3.37 | 126.6 | 46.42 | 171.81 |
| [248 · d627ef9](https://github.com/Drewlized/Godview/actions/runs/52845244063/artifacts/18280073095) | 746.12 | 0.26 | 132.24 | 48.08 | 138.06 |
| [249 · a20618e](https://github.com/Drewlized/Godview/actions/runs/52846715352/artifacts/18281436342) | 935.39 | 0.0 | 122.71 | 43.65 | 164.72 |
| [249 · f4da706](https://github.com/Drewlized/Godview/actions/runs/52846715352/artifacts/18280983297) | 1062.84 | 2.72 | 130.93 | 47.72 | 207.32 |
| [250 · a20618e](https://github.com/Drewlized/Godview/actions/runs/52847956892/artifacts/18281626036) | 979.36 | 0.52 | 125.17 | 45.86 | 150.83 |
| [250 · 7a1ad96](https://github.com/Drewlized/Godview/actions/runs/52847956892/artifacts/18280019770) | 951.0 | 0.78 | 132.16 | 48.25 | 175.88 |

All 24 starts exited cleanly. The four candidates had higher median working sets than their respective baselines. Tray timing varied even for the same baseline across runners. These are separate hosts with short sampling intervals. Repeat alternating versions on one machine before attributing a regression or improvement. Tray readiness does not measure time to first action.

## Next evidence

Inspect the comparison 3 artifact with `node tools/paired-speech.cjs stream-compare.json` and replay its shared Zipformer and Parakeet synthetic marker losses through the application’s speech routing with a recording executor. Compare the intended outcome against actual refusal, clarification, correct dispatch or wrong dispatch. Include positive controls and separate corrections from prohibitions.

On an interactive Windows machine, test a selected physical microphone and VB-Cable separately under competing audio, stop, correction, task replacement and queue pressure. Measure speech cue to last input, misses, false stops and stale dispatches. Repeat pointer movement under mixed DPI with physical takeover, drag and release. No scorecard dimension meets the integrated trial threshold here.
