# Stream integrity, spoken corrections and control identity

## Streamed action fragments

The [inference 57 failure](https://github.com/Drewlized/Godview/actions/runs/52885643429/job/163724958757) on [ef40d645ac5c1e33b48bb100801262632dd6ee2f](https://github.com/Drewlized/Godview/commit/ef40d645ac5c1e33b48bb100801262632dd6ee2f) was CS0708. Run-BrainStream.ps1 collected the instance method GraphicsStopped in the static stream test class. [f010760f0d205c702c8e22361998b6fe39899c8b](https://github.com/Drewlized/Godview/commit/f010760f0d205c702c8e22361998b6fe39899c8b) ends the extraction at an explicit boundary after Brain.Complete. No graphics check was removed from the application.

Brain.Complete used to skip lines without a space after the colon. Under the [event stream field rules](https://html.spec.whatwg.org/multipage/server-sent-events.html#event-stream-interpretation), the space is optional. Dropping one compact frame can change a valid click target 12 into another valid target 2. The reader now accepts both forms, standalone finish reasons and trailing usage. It rejects missing intermediate deltas and attempts to add choices after a finish. The loopback plan check splits target 12 across three fragments. The timing fixture tests missing content, compact errors, conflicting termination, incomplete streams and delivery of a leading negation.

[Inference 58](https://github.com/Drewlized/Godview/actions/runs/52887984294/job/163732792486) passed on Windows. The loopback plan retained target 12. The stream checks preserved a leading negation with a standalone finish and trailing usage and rejected five invalid or incomplete streams.

Reproduce with `pwsh -NoProfile -File tests/inference-load/Run.ps1`. One JSON object per data line remains the provider contract. Multiline JSON, live providers, model quality and token generation speed were not measured.

## Paired speech replay

[Model comparison 3](https://github.com/Drewlized/Godview/actions/runs/52848258440) at [20430f8e177ba372a30af7c0fe601ff47d177290](https://github.com/Drewlized/Godview/commit/20430f8e177ba372a30af7c0fe601ff47d177290) saved the [paired transcript artifact](https://github.com/Drewlized/Godview/actions/runs/52848258440/artifacts/18284214253). Extract stream-compare.json, then run `node tools/paired-speech.cjs --self-test` and `node tools/paired-speech.cjs stream-compare.json`. Each model saw 640 clips including 60 marked synthetic references. Markers include corrections as well as prohibitions.

| Streaming model | Live lost | Final restored marker | Final restored exact wording | Both lost on corrections | Both lost on prohibitions |
|---|---:|---:|---:|---:|---:|
| Zipformer | 18 | 9 | 8 | 6 | 3 |
| Nemotron | 21 | 10 | 9 | 9 | 2 |

At [a24966df8a3c352d04d3f5544bd2f3c50c0ab0da](https://github.com/Drewlized/Godview/commit/a24966df8a3c352d04d3f5544bd2f3c50c0ab0da), Popup.FinalizeWords checks UnclearEndpoint and RefusesImmediateInput and requests a repeat when AudioConflict detects incompatible adjustments. It still favors full readings for ordinary selectors. An empty full reading for an isolated mute or unmute now prompts a repeat. This can reject a valid request. A possible dropped word before a destructive action or an ambiguous “know the … button” gets no inferred action. These are narrow English heuristics. They cannot reconstruct missing words.

[Targeting 82](https://github.com/Drewlized/Godview/actions/runs/52888382391/job/163734105463) passed clip 355 and failed the guard assertion on clip 363. The initial guard looked for zero shared words. “UNDU ONE WOULD” and “He asked unnecessary one with the” share “one”. The failure shows the expected branch was missed. It does not by itself establish a desktop action. [2832a8221c69564c9df48d1523e3bdb3904bbc3a](https://github.com/Drewlized/Godview/commit/2832a8221c69564c9df48d1523e3bdb3904bbc3a) uses whole-request agreement for this unfinished noun phrase check. The regression retains clip 363 and adds overlapping, complete and dictated examples.

The Verify fixture supplies the nine shared Zipformer losses by index (355, 363, 463, 496, 498, 499, 502, 503, 504), two recovered prohibitions (282 and 354) and three conflicting audio pairs. All eleven recorded pairs were compared directly with their artifact rows. It checks the recorded branch and the busy task queue so a silent exception cannot count as successful abstention. Clear requests, a question, dictation and Stop have separate guard checks.

[Targeting 83 offline](https://github.com/Drewlized/Godview/actions/runs/52891348434/job/163743835932) passed 475 checks at [2832a82](https://github.com/Drewlized/Godview/commit/2832a8221c69564c9df48d1523e3bdb3904bbc3a). All 14 supplied pairs including clip 363 took the expected hold branch without dispatch. Four stamped interruption cases canceled before queue advancement. These are synthetic turns. [Windows 264](https://github.com/Drewlized/Godview/actions/runs/52891348466) is separate and includes the audio harness.

Run `pwsh -NoProfile -File tests/Offline.ps1`. These readings were used in development. They are not held-out accuracy evidence. No selected microphone, VB-Cable, competing audio, live correction timing or physical input is exercised by this transcript replay.

## Queued control identity

[1db934af67098cd27b1bd6e2886f8463b032dfbf](https://github.com/Drewlized/Godview/commit/1db934af67098cd27b1bd6e2886f8463b032dfbf) resolves UI Automation selection or invocation patterns before the last hit test in Desktop.AccessibleClick. It repeats control type, password, pointer, focus and cancellation checks before input. A provider can take time to return a pattern. A change during that wait must not transfer the action to a replacement.

VirtualPointerTest.MeasureWindow uses Desktop.ActionUnder and IdentifyControl at fixture coordinates. A completed task represents the saved ControlIdentity for Pointing.AcceptsControl. The fixture requires a different runtime ID and matching remaining fields, including name and bounds. It checks a stable read, a replacement and a fresh read. [Runtime IDs](https://learn.microsoft.com/en-us/windows/win32/api/uiautomationclient/nf-uiautomationclient-iuiautomationelement-getruntimeid) are temporary. Providers can reuse them.

[Pointer 13](https://github.com/Drewlized/Godview/actions/runs/52888730368/job/163735256954) passed on Windows. All three stable reads and all three fresh reads were accepted. All three same-label replacements were refused across a WinForms button, WPF button and WPF hyperlink. Both suites also reported zero decoy activations and an unchanged OS cursor.

Run the Independent Windows pointer workflow with `--measure-window-capture`. This identity fixture uses UI Automation at selected coordinates. It does not place the physical pointer, wait in a real microphone queue or invoke the replacement. A gap remains between the last observation and the native call.

## Capture during model startup

[Windows 259](https://github.com/Drewlized/Godview/actions/runs/52885643481/job/163724959787) reached 459 offline checks and then failed in tests/p0-02/check.py. Its extraction still required a public async Listen method. Production had split that method into a wrapper and a static overload that can open the device while the model loads. The earlier Windows revisions through 1db934a do not contain this harness repair.

[6a2376ee76c4d01973599b10734126e9df688b97](https://github.com/Drewlized/Godview/commit/6a2376ee76c4d01973599b10734126e9df688b97) updates the fixture for both overloads and copies the production AutoLevel, Input48, MicHealth, PacketOrder and SpeechBacklog implementations. The Whisper factory stub now checks the CPU option. The fixture expects 65 packets to fit and drives a real overflow at SpeechBacklog.Most + 1. It requires a restart and a gap report before stopping the reader, with no old delivery.

Streaming.Listen now races pending model initialization against capture failure. It rechecks the selected route before announcing readiness and leaves the shared model load intact. The fake device cases cover cancellation, route revocation, disconnect and successful release of buffered sound. Each checks capture teardown and delivery. Local Python extraction matched both method bodies apart from fixture access modifiers and preserved the five dependencies byte for byte.

[Windows 264](https://github.com/Drewlized/Godview/actions/runs/52891348466) includes the startup repair and the later clip 363 correction. The generated fixture passed source comparison. Executable checks are pending.

Reproduce with `python tests/p0-02/check.py` on .NET 10 with the test package restored. Device events and the recognizer are controlled. Physical audio, driver hangs and real room noise are unmeasured.

## Foreground switches during capture

At [49360d5dc8900171e3a5c18001e1d157da5b2081](https://github.com/Drewlized/Godview/commit/49360d5dc8900171e3a5c18001e1d157da5b2081), Popup.CaptureLive calls ObserveCaptureTarget on busy ticks too. Previously, when an in-flight capture of A spanned a switch to B and back to A, the comparison at publication could see A twice. Each observed target change now retires the pending read, clears visual history and drops the cached control list. Returning to A requires a fresh capture. Desktop.Target retains its previous-window fallback for non-candidates. [GetForegroundWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getforegroundwindow) can return null during activation.

LiveCapture.Read passes its linked admission token to [WaitAsync](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.waitasync?view=net-10.0). Invalidating the target ends the wait. The native task keeps its slot until it finishes. Popup.Verify holds the first worker, supplies 101 → 202 → 101 and checks that it cannot publish or admit a second worker before release. The standalone reset case also checks that the caller finishes before release.

[Targeting 84](https://github.com/Drewlized/Godview/actions/runs/52893468309) and [Windows 266](https://github.com/Drewlized/Godview/actions/runs/52893468267) queued on this revision. All four changed files matched the published source. Execution of the new cases is pending.

Earlier [pointer 13](https://github.com/Drewlized/Godview/actions/runs/52888730368/job/163735256954) measured three-second serial loops at [1db934af67098cd27b1bd6e2886f8463b032dfbf](https://github.com/Drewlized/Godview/commit/1db934af67098cd27b1bd6e2886f8463b032dfbf). WinForms delivered 4.93 and 9.78 fps with p95 ages of 63 and 47 ms at settings of 5 and 10. WPF delivered 4.93 and 9.68 fps at 62 and 47 ms. These measurements predate the busy-tick change. Switches between polls or between windows that resolve to the same fallback remain unobserved. Test a real switch during slow capture, identical HWND on return, full-size displays and simultaneous microphone processing.

## Short speech controls

[98b471236d8c02e4a42d2d4cdff6dda166b5225a](https://github.com/Drewlized/Godview/commit/98b471236d8c02e4a42d2d4cdff6dda166b5225a) adds seven synthetic control prompts to the independent final read in tests/stream-compare/Program.cs. PairControl stores Control separately from Paired. The command and babble groups include six copies each of every control. tools/paired-speech.cjs checks correspondence by clip index, cross-model agreement of the shared final and exactness. A missing set of finals in older artifacts yields null. Partially missing sets fail validation.

The last text change is measured in audio milliseconds relative to the end of the clip. An empty reading previously entered the timing distribution as minus the entire clip length. Exact nonempty readings now supply the timing percentiles, with counts alongside. Negative offsets mean text stabilized before the clip ended. A group with no successes has no percentile. Decode wall time includes the model calls inside the stopwatch. Fed duration includes the flush and the final rounded 512-sample block.

[Comparison 3](https://github.com/Drewlized/Godview/actions/runs/52848258440/artifacts/18284214253) predates the new final controls. Replaying its saved live readings gave the following results. Each row has 12 examples per model. Exact wording is stricter than an equivalent intent. For instance, “stop” does not exactly match “wait stop”.

| Prompt | Zipformer exact | Empty | Nemotron exact | Empty |
|---|---:|---:|---:|---:|
| stop | 10 | 0 | 0 | 12 |
| wait stop | 5 | 0 | 5 | 5 |
| cancel that | 4 | 0 | 11 | 1 |
| mute | 9 | 0 | 1 | 11 |
| unmute | 1 | 0 | 5 | 3 |
| actually make it the fourth one | 8 | 0 | 12 | 0 |
| hold on I meant the last one | 9 | 0 | 9 | 0 |

On “unmute”, Zipformer returned exactly “mute” in 9/12 and Nemotron in 4/12. Across all 640 clips, total decode wall seconds per fed second were 0.122 and 0.804 respectively. This is a single hosted run, without the action pipeline. It does not establish CPU utilization or cancellation latency.

Run `node tools/paired-speech.cjs --self-test` and `node tools/paired-speech.cjs stream-compare.json`. Local tests passed for empty and missing decodes, misplaced indices and mismatched finals. An independent Python replay matched all 14 prompt groups, including 168 live rows, opposite commands, exact counts, empty counts and both percentiles. The existing counts and shared losses matched the earlier output. Block counts matched all 1,280 stored audio durations.

[Comparison 4](https://github.com/Drewlized/Godview/actions/runs/52893783505) is queued for the C# self-test and model replay. No positive-control final result is claimed.

## Microphone reconnect feedback

[b03baa8e95ce331ce515040fc57ee028af43f799](https://github.com/Drewlized/Godview/commit/b03baa8e95ce331ce515040fc57ee028af43f799) adds Popup.PostCaptureUpdate. A reconnect keeps the same microphone session. A late gap report used to pass the session check and could clear the next attempt's partial transcript. Readiness, overload, lost speech, exact wording and lag updates now compare the capture attempt at dispatcher delivery. The readiness check runs before shared callbacks are installed. The offline fixture queues a gap across a retry, accepts a fresh callback and cancels a queued readiness report. [Windows 269](https://github.com/Drewlized/Godview/actions/runs/52894384500) and [targeting 85](https://github.com/Drewlized/Godview/actions/runs/52894384551) were queued. Both changed files matched the published source. Dispatcher execution and physical unplug and reconnect remain open.

Check the Windows 269 audio stage and the targeting 85 offline log for both reconnect assertions. Follow with the paired control replay and a real device reconnect during speech.

## Next checks

Inspect [Windows 264](https://github.com/Drewlized/Godview/actions/runs/52891348466) for clip 363 and startup teardown, then [Windows 267](https://github.com/Drewlized/Godview/actions/runs/52893783470) for the combined revision. Check the first failed step before any retry. Retrieve the comparison 4 artifact when complete, inspect exact opposite audio readings and replay paired stop, mute and unmute through FinalizeWords before changing recognition policy. Exercise queued control replacement with an actual microphone turn in a disposable Windows session. Record wrong activations, refusals, delay and fresh-command recovery. Repeat the audio cases through selected physical and virtual devices with new speakers, including positive mute and unmute, a correction during active input and a stop during initialization. Compare the last input time against the cue and check that a rejected turn cannot affect a later question.
