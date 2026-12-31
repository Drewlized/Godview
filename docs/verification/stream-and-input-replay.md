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

[Targeting 83](https://github.com/Drewlized/Godview/actions/runs/52891348434) and [Windows 264](https://github.com/Drewlized/Godview/actions/runs/52891348466) are pending after the clip 363 fix. No successful full replay claimed.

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

## Next checks

Inspect any pending Windows jobs by revision before running new work. Then exercise queued control replacement with an actual microphone turn in a disposable Windows session. Record wrong activations, refusals, delay and fresh-command recovery. Repeat the audio cases through selected physical and virtual devices with new speakers, including positive mute and unmute, a correction during active input and a stop during initialization. Compare the last input time against the cue and check that a rejected turn cannot affect a later question.
