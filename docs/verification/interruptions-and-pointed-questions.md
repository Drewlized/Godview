# Interruption replay and pointed questions

December 31, 2026. These checks cover separate parts of the application. Keep physical acceptance and the Skydive scorecard open.

## Matched audio

[0e488253744283134ee131ab16df0c41aeb5a6b7](https://github.com/Drewlized/Godview/commit/0e488253744283134ee131ab16df0c41aeb5a6b7) added a [focused Windows replay](https://github.com/Drewlized/Godview/actions/runs/52940814047/job/163906279648). The original [comparison corpus](https://github.com/Drewlized/Godview/actions/runs/52893783505) contained 640 clips. The replay checked the SHA-256 of the ordered WAV bytes against tests/stop-replay/source.json. A second check on the downloaded inputs matched that checksum, all 36 requested indices and their sample counts. The live and unpadded final readings each reproduced 36 of 36 previous transcripts exactly.

The 36 requests cover stop, wait stop and cancel that, each in six synthetic voices with and without babble. The 32 negative controls use 16 separate phrases with Microsoft David Desktop at rates −2 and +2. They include negation, media and timer requests, dictation, questions and possible sound-alikes. All three columns use StopRequest.Is. The times cover warmed decoding per positive clip on one hosted Windows CPU. Zipformer receives 512-sample blocks and one second of flush silence. Parakeet receives one waveform. Padding adds 160 ms before and 320 ms after the same waveform. The two final passes alternate order.

| Decoder | Clean stops / 18 | Babble stops / 18 | False stops / 32 | Median ms | p95 ms |
|---|---:|---:|---:|---:|---:|
| Zipformer | 12 | 9 | 0 | 747.29 | 937.30 |
| Parakeet | 17 | 11 | 0 | 713.46 | 960.68 |
| Parakeet with padding | 18 | 12 | 0 | 1001.23 | 1320.77 |

Padding gained clips 302, 311, 313 and 315 and lost 295 and 303. Of the [five previous misses](controls-and-retries.md#task-verbs-and-blank-endpoints), Zipformer recognized 301, 302 and 307. Padded Parakeet recognized 302 and 315. All missed 293. Across all 36 requests, the two unmodified decoders both missed 293, 315 and 319. This comparison omits endpoint decisions, speaker filtering, task dispatch and physical cessation. No decoder policy changed. A second pass would add work, and the single negative-control voice cannot establish a safe false-stop rate.

### Reproduction

Extract stop-replay.json from [the replay artifact](https://github.com/Drewlized/Godview/actions/runs/52940814047/artifacts/18320625486) and stream-compare.json from [comparison 4](https://github.com/Drewlized/Godview/actions/runs/52893783505/artifacts/18304306641). Run `node tools/stop-replay.cjs stop-replay.json stream-compare.json --check`. The seven fault checks cover omissions, index and duration mismatches, invalid timing and decision fields, a changed negative prompt and a bad corpus checksum. Timings use the arithmetic median and nearest-rank p95.

The source input artifact has a short lifetime. For a new replay, regenerate the matched corpus using tests/stream-compare/corpus.py and the pinned dependencies in the comparison workflow. Use an available source run and its verified checksum, and keep differing corpora separate. The focused workflow runs only on changes to tests/stop-replay/source.json. Never replace an active run.

## Revised stop commands

[0fc60cd073ee86dae12ccfc3e18be9c6013d74f0](https://github.com/Drewlized/Godview/commit/0fc60cd073ee86dae12ccfc3e18be9c6013d74f0) replaced the first matching partial in Streaming.Feed.LoudStop with ForegroundWords. The previous code allowed a stop to arrive half a second after the acoustic cut but ignored a qualification in that same interval. The new check uses the last reading in the interval and the whole stop grammar. If removing the background would turn a scoped phrase into a standalone interruption, the empty result leaves verification to the careful reader.

Popup.CheckSpeaker retains the dispatch hold during verification. WithdrawsStop allows a matching explicit withdrawal such as “don't stop” only after both normalized readings agree on the held verb. A question, an extra instruction, a different verb or a confirmed stop cannot use this exception.

[Targeting 94](https://github.com/Drewlized/Godview/actions/runs/52982595254/job/164045157959) and [Windows 286](https://github.com/Drewlized/Godview/actions/runs/52982601179) passed 550 offline checks. Seven revisions, a group of background and clipping cases, and seven delayed paired decisions exercised the production methods with supplied text. Three withdrawals retained the existing queued turn. The other four ended the task and cleared the queue. These cases do not establish microphone recognition accuracy.

## Pointed questions

[3b0828800aec34b4a0e1a2aad3a8c0bea97ff6b9](https://github.com/Drewlized/Godview/commit/3b0828800aec34b4a0e1a2aad3a8c0bea97ff6b9) routes both the spoken pointer branch in Popup and the alternate path in Understand through Symbols.PreparePoint. It checks the window, process, title and area against the point. Local marking and label lookup run concurrently with a 350 ms label budget. A slow provider can outlive the wait and retains the single Describe slot until it exits. The application can continue with the marked image alone. A remote request skips label lookup. Both callers still validate the live session and frame after preparation.

[Pointer 19](https://github.com/Drewlized/Godview/actions/runs/52982921827/job/164046241131) used two separate processes per fixture. WinForms and WPF each produced the current wide-button label, withheld a changed label for the old frame, omitted UI Automation metadata on the provider path and rejected cancellation and mismatched titles. One local preparation per framework took 39.40 and 50.51 ms respectively. At the 10 fps setting the three-second small-window loops delivered 9.60 and 9.69 fps, each with 47 ms p95 frame age. No model or audio ran concurrently. The moved target, decoy, replacement and redirected-keyboard tests also passed.

## Provider changes

[d6dc8bb627d75bdbdfbea7b943f0b8f3d75b8f0c](https://github.com/Drewlized/Godview/commit/d6dc8bb627d75bdbdfbea7b943f0b8f3d75b8f0c) captures Brain.Selection before model admission. Every Use creates a new choice, even for the same provider instance. Generate and GenerateCore check that choice around waits, dispatch and result delivery. Popup captures it across marked and full-display reads. Understand checks it after review and capture, rejects an invalidated live view and names a remote recipient in the window review. An already submitted request cannot be retracted by this check.

[Inference 62](https://github.com/Drewlized/Godview/actions/runs/52983230037) passed 34 checks. [Windows 288](https://github.com/Drewlized/Godview/actions/runs/52983229816) passed the existing offline subset. Its script stopped at the first Remote fixture and omitted the new switch checks. The next revision moves that cutoff to a unique marker after the mock providers.

[e748621bd5fe7e14579942e532c62cba7b7d39fd](https://github.com/Drewlized/Godview/commit/e748621bd5fe7e14579942e532c62cba7b7d39fd) also quotes local control names as JSON data. Line breaks and quotes remain inside the field. Excerpts stop before a split surrogate pair and indicate truncation. The actual Desktop.PointerHint text and label are removed by Brain.UserWords when saving history for a picture.

[Targeting 96 offline](https://github.com/Drewlized/Godview/actions/runs/52983658719/job/164048701568) passed 563 checks. With the real Balanced model semaphore held, a local question containing fixture pixels was queued twice. Both a provider change and a change back to local canceled the waiter's request after admission. Neither produced output. The gate was released, and a separate test rejected the same remote instance after an intervening selection. The provider stream checks use mock HTTP responses. These tests do not measure live provider behavior or model resistance to prompt injection.

[Windows 289](https://github.com/Drewlized/Godview/actions/runs/52983658839) passed all three jobs including 563 offline checks, 21 preference checks and 40 updater checks. [Pointer 20](https://github.com/Drewlized/Godview/actions/runs/52983658805) passed both fixtures after label encoding. Local preparation samples were 38.08 ms on WinForms and 38.00 ms on WPF. [Targeting 96](https://github.com/Drewlized/Godview/actions/runs/52983658719) recorded eight correct Chrome selections, 19 abstentions and zero wrong or unverified selections.

## Cancel pending provider work

[006f15b481173bbcb11662692e038661c879bfd9](https://github.com/Drewlized/Godview/commit/006f15b481173bbcb11662692e038661c879bfd9) closes a gap in the earlier provider checks. Waiting for admission before rejecting an obsolete request could leave a question blocked behind a model load. Brain.Generate now binds the caller and provider tokens before admission. Brain.Use exchanges the selection, closes the old choice to new requests and starts [asynchronous cancellation](https://learn.microsoft.com/en-us/dotnet/api/system.threading.cancellationtokensource.cancelasync?view=net-10.0). ProviderChoice.Retire waits for cancellation callbacks before disposing its source. Identity checks still protect late results. The request releases the model semaphore only after successful admission. Shared engine startup has its own lifetime.

Popup.ShowTimeout distinguishes ProviderChangedException from a deadline. The provider change asks for a fresh turn. No automatic retry is made by this path.

[Targeting 97](https://github.com/Drewlized/Godview/actions/runs/52984988804/job/164053177024) and [Windows 291](https://github.com/Drewlized/Godview/actions/runs/52984988841/job/164053177265) each passed 569 offline checks. [Inference 63](https://github.com/Drewlized/Godview/actions/runs/52984988752/job/164053176390) reported 43 P0-16 checks, 46 message and timing checks, three percentile checks and 34 passing load tests.

For the provider switch and the switch back to the original choice, client cancellation took 0.86 and 0.19 ms in Targeting, then 1.42 and 0.30 ms in Windows validation. The simulated HTTP request stalled before headers canceled in 5.69 and 15.79 ms respectively. Each value is one elapsed time from the first switch to observation of cancellation on the test dispatcher.

For reproduction use `pwsh -NoProfile -File tests/Offline.ps1` and `pwsh -NoProfile -File tests/inference-load/Run.ps1`. The two model-gate cases call Brain.Ask with fixture pixels. They require cancellation before the test releases the semaphore. The HTTP case runs Brain.Complete with a token from ProviderChoice.Bind and a handler stalled before headers. Another case cancels only the caller and verifies that the current choice still accepts a request.

These are isolated client waits with a three-second failure limit. They do not measure a real provider, recall submitted pixels or demonstrate that the server stopped computing. Repeat while a local model is actually loading and during streamed playback. Check the last audible and displayed output and the first usable reply from the new choice.

## Speech output interrupted during a read

[b56c62c6dedc6f45f6c87922863ba75c592effcc](https://github.com/Drewlized/Godview/commit/b56c62c6dedc6f45f6c87922863ba75c592effcc) rechecks the current playback in Voice.Metered.Read after the level callback. Previously the callback could overlap a stop after the last check. The read could still return the block and had already advanced the playback reference. A retired block is cleared and returns zero bytes. Only retained audio advances SpokenReply.Played and the outgoing echo reference.

Popup.Verify uses Voice.SpeakAsync with Windows system speech, an open continuation channel and SilentPlayer instead of WaveOut. It requires a previous nonzero read and cancels during the second block with a positive meter reading. It inspects the returned byte count and the backing buffer, then synthesizes and drains a fresh reply on the same Voice instance. Reproduce with `pwsh -NoProfile -File tests/Offline.ps1`.

[Targeting 98](https://github.com/Drewlized/Godview/actions/runs/52985625108/job/164055299170) and [Windows 292](https://github.com/Drewlized/Godview/actions/runs/52985625110/job/164055299952) each passed 572 offline checks including all three playback assertions. The Chrome jobs recorded eight correct selections, 19 abstentions and zero wrong or unverified selections.

The two cancellation-to-completion samples were 2.54 ms and 2.09 ms respectively. Both interrupted reads returned zero bytes with no remaining nonzero samples. Both subsequent replies played to completion in the silent sink.

The timer begins in the meter callback immediately before cancellation. It stops when the test observes both the end of the task and the interrupted read. The test does not include spoken command recognition, an output driver or physical speaker latency. A block already handed to the driver is outside this check. See [NAudio playback completion](https://github.com/naudio/NAudio/blob/main/Docs/PlaybackStopped.md).

## Startup and shutdown observations

Each row reports the median of three launches of the actual self-contained Release executable on one four-logical-processor hosted Windows x64 runner. The CPU sample is normalized over approximately three seconds of idle time. All twelve processes exited cleanly.

| Run and revision | Tray ready ms | CPU % | Working set MiB | Shutdown ms |
|---|---:|---:|---:|---:|
| [291 · 006f15b4](https://github.com/Drewlized/Godview/actions/runs/52984988841/job/164053176878) | 1111.48 | 3.385 | 138.68 | 277.71 |
| [291 · a20618e1](https://github.com/Drewlized/Godview/actions/runs/52984988841/job/164053177222) | 848.79 | 0 | 122.93 | 141.87 |
| [292 · b56c62c6](https://github.com/Drewlized/Godview/actions/runs/52985625110/job/164055299494) | 1506.26 | 7.537 | 139.07 | 335.75 |
| [292 · a20618e1](https://github.com/Drewlized/Godview/actions/runs/52985625110/job/164055299975) | 953.25 | 0 | 122.93 | 144.23 |

The fixed comparison revision was `a20618e17af29a633843891186ec13dbfaa568f2`. Run `pwsh -NoProfile -File tests/lead/StartupPreview.ps1 -AppDirectory artifacts/preview -Evidence artifacts/startup-evidence.json` in the disposable CI job after publication. Outside CI, only run in an isolated Windows test account and add `-DisposableWindowsAccount`. Each job used a separate runner. This comparison cannot isolate the effect of the changes. Repeat in alternating order on the same machine. No microphone, local inference model or GPU workload was active. There is no tokens-per-second measurement here.

The next version of StartupPreview.ps1 retains the first interval and adds `nextIdle` for the following three seconds. Compare both observations within each launch before aggregating them. Shutdown now starts about seven seconds after readiness instead of four. Keep shutdown timings from the two protocols separate.

## Next checks

Run `pwsh -NoProfile -File tests/Offline.ps1` on Windows. Run the Release executable on a disposable desktop with `--verify-virtual-pointer --measure-window-capture` and again with `--wpf-fixture`. Inspect POINT_QUESTION, KEYBOARD and CAPTURE in virtual-pointer-test.txt before closing out a result.

Next use held-out speech with actual output playing. Include negative controls and variants of clips 293 and 319. Measure false stops, missed stops, and elapsed time from cue to last input and audio separately for the selected physical microphone and VB-Cable. During cold startup, move a pointed control between mixed-DPI displays and verify its on-screen referent and fresh-question recovery. No physical acceptance or scorecard credit claimed.
