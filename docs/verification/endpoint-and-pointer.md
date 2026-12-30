# Endpoint agreement, correction ordering and pointer freshness

Windows development evidence for P0-02, P0-04 and P0-13 on 2026-12-30. All three remain in progress.

## Speech

At [0f7d49f1df1428e066597697394471db02a50cbf](https://github.com/Drewlized/Godview/commit/0f7d49f1df1428e066597697394471db02a50cbf), `Popup.EarlyDecode` and `FinalizeWords` bypass speculative text for English close, delete, remove, erase, discard, uninstall and empty trash or recycle bin requests. `UnconfirmedAction` compares both readings when either contains a listed action. It ignores case, whitespace and terminal periods or exclamations. Disagreement, missing confirmation and recognized negative wording abstain. An explicit stop still takes priority. `HoldNegatedSpeech` retains the negative prefix of a split request.

[Windows 228](https://github.com/Drewlized/Godview/actions/runs/52793310580) passed 401 offline checks, including a 4,799-sample endpoint, split negation, missing and changed action wording and four stamped interruptions. The checks use supplied words and synthetic buffers. Matching recognition errors, other verbs, languages and paraphrases remain risks. Exact wording can decline legitimate requests.

This wording rule was later replaced. `HeardRequest.Same` ignores politeness, articles, punctuation, spacing and number words, so a clearly heard close or delete runs as before with its existing review. When the readings still differ, one question such as “Close Chrome?” takes a yes, a no or a click. A refusal such as “don’t close this” heard in either reading still does nothing. The offline checks above now cover this rule.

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

## Next evidence

Read the PAIRED lines from comparison run 2 when complete and report shared losses separately from exact wording recovery. Compare the repeated CPU policy on a single host in [replay 4](https://github.com/Drewlized/Godview/actions/runs/52797364214) at [e3930cea94d98c31ed4597e3c6c5ea626f6fb3e2](https://github.com/Drewlized/Godview/commit/e3930cea94d98c31ed4597e3c6c5ea626f6fb3e2). Then exercise a real selected microphone and VB-Cable separately with competing audio, stop, correction, task replacement and queue pressure. Record cue to last input, recognition misses, false stops and stale dispatches. Repeat pointer movement under mixed DPI with physical takeover, drag and release. No scorecard dimension meets the integrated trial threshold here.
