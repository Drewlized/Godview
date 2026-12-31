# Controls, speech retries and Windows verification

Evidence collected December 31, 2026. All roadmap items here remain in progress.

## Windows settings and startup

[Windows 274](https://github.com/Drewlized/Godview/actions/runs/52907459773) at [213653ce01e9ae6661c7509b6ed95c0386113685](https://github.com/Drewlized/Godview/commit/213653ce01e9ae6661c7509b6ed95c0386113685) passed 476 offline checks and failed three integration checks. The audio extraction still looked for a SettingsFile field. The published WPF test looked for a PrefFile field. The pinned baseline built DrewOrbit.exe while the test required Godview.exe.

[32f1058a8e4f821bc5601e383f17f36a6aaafead](https://github.com/Drewlized/Godview/commit/32f1058a8e4f821bc5601e383f17f36a6aaafead) uses the production SettingsFile property, AppPaths and OldName in tests/p0-02/check.py. Fixture.Main selects a unique temporary profile before resolving either path. PlaybackFixture now exercises the real Loudness property and Metered.Read. The first PCM sample retains its amplitude. The next queued sample changes from −12000 to −6000 at 50 percent. The UI Automation test uses GetProperty and still checks both paths before writing. StartupPreview.ps1 reads the source revision and accepts DrewOrbit.exe only for [a20618e17af29a633843891186ec13dbfaa568f2](https://github.com/Drewlized/Godview/commit/a20618e17af29a633843891186ec13dbfaa568f2). Every other candidate requires Godview.exe.

[Windows 275](https://github.com/Drewlized/Godview/actions/runs/52933005998) passed all three jobs. The candidate and baseline each completed three tray starts, idle samples and clean exits. The Windows job passed the audio checks, 21 preference persistence checks, 40 update discovery checks, and published WPF tests for device selectors, malformed settings, locks, voice selection and motion preferences. Playback and input use substitutes. The WPF check does not listen to a voice or record a physical device.

## Paired controls

[Comparison 4](https://github.com/Drewlized/Godview/actions/runs/52893783505) ran at [98b471236d8c02e4a42d2d4cdff6dda166b5225a](https://github.com/Drewlized/Godview/commit/98b471236d8c02e4a42d2d4cdff6dda166b5225a). Extract stream-compare.json from the [artifact](https://github.com/Drewlized/Godview/actions/runs/52893783505/artifacts/18304306641). Run `node tools/paired-speech.cjs --self-test` and `node tools/paired-speech.cjs stream-compare.json`. Independent Python checks agreed on both models' 84 control rows, pair indices, shared final text, exact, empty and joint miss counts. Each prompt has six clean and six babble clips. The table gives exact word sequences out of twelve.

| Prompt | Zipformer | Nemotron | Shared Parakeet final |
|---|---:|---:|---:|
| stop | 10 | 0 | 8 |
| wait stop | 4 | 6 | 8 |
| cancel that | 4 | 12 | 11 |
| mute | 9 | 2 | 8 |
| unmute | 2 | 6 | 11 |
| actually make it the fourth one | 11 | 12 | 12 |
| hold on I meant the last one | 10 | 9 | 11 |

Zipformer produced “mute” on eight “unmute” references. Nemotron did so on three. The independent final restored “unmute” on all eleven model observations. On isolated “stop”, Nemotron returned empty twelve times. Clip 301 produced “STOP” live with Zipformer and “Start” on the independent final. Exactness alone cannot measure task interruption.

On 240 babble clips, Zipformer had 28.83% word error and one empty result. Nemotron had 16.28% and 25 empty results. Decode wall seconds per fed second were 0.134 and 0.951 respectively. The last text change p95 was 612 ms relative to clip end for each model on exact successes only. These timings include neither the verified dispatch path nor native action cessation. No default model changed.

## Empty final retries

[813912464db013d32fa714383111ab9be127c6b5](https://github.com/Drewlized/Godview/commit/813912464db013d32fa714383111ab9be127c6b5) adds Popup.FallbackAgrees to FinalizeWords. A nonempty verified final can still correct a rough live transcript. When verification yields no text, the primary retry lacks that authority. The old spelling similarity threshold admitted “mute” versus “unmute”. Raw standalone audio changes now need AudioControlAgreement.Resolve to agree. Fuzzy matching also rejects negated live commands and recognized selector conflicts. This may drop a valid command when the raw readers disagree.

[Windows 276](https://github.com/Drewlized/Godview/actions/runs/52933172395) and [targeting 90](https://github.com/Drewlized/Godview/actions/runs/52933172452) passed. The 482 offline checks include three rejected raw pairs and two accepted controls through the busy queue, plus the existing verified corrections. The three Chrome fixtures reported eight correct, 19 abstentions and zero wrong or unverified selections. Tests use supplied transcripts. They do not establish live recognition accuracy.

## Revised stop commands

[b503e9903199f294b98ab57a8e3a0420629e5469](https://github.com/Drewlized/Godview/commit/b503e9903199f294b98ab57a8e3a0420629e5469) changes Popup.OnWords so “wait stop”, “cancel that” and “stop it” retain the input hold when the next partial changes. Only a recognized stop enters this branch. A revised partial cannot restart the deadline. The existing final decision and four-second unresolved deadline remain in effect.

[Targeting 91 offline](https://github.com/Drewlized/Godview/actions/runs/52933731534/job/163882613245) passed 492 checks. Popup.Verify injected “counsel that” or “weighed stop” between the initial interruption and its stamped final in six sequences. All six blocked dispatch through the revision, canceled the owner and cleared queued work. Stopwatch measurements from posting the final to completion of FinishWithSpeech ranged from 0.642 to 2.594 ms. They exclude recognition, native input already sent and audio hardware. These synthetic sequences do not measure stop-cue latency.

## Wide controls and pixels

[fc95b45fcba24af07c9237199ac7b4ac31df383e](https://github.com/Drewlized/Godview/commit/fc95b45fcba24af07c9237199ac7b4ac31df383e) separates label reading from glyph matching in Symbols.Describe. The old 200-pixel icon limit suppressed names on wide commands. Wider labels require a matching reference image, a supported role, ownership in the requested window, stable geometry, and a nonblank name. The upper limits are 1024 by 200 pixels and 100000 square pixels. The result is untrusted context and cannot authorize a click.

[Pointer 16](https://github.com/Drewlized/Godview/actions/runs/52933444526) passed a 330-pixel button in WinForms and WPF. Both returned the old label while stable, refused to attribute new text to old pixels and recovered on a fresh frame. Both refused canceled reads. The three same-label replacements were refused, the OS cursor stayed fixed and no decoy fired. At the 10 fps setting the small-window loops delivered 9.61 and 9.47 fps respectively with a 47 ms p95 frame age. Capture ran serially without a microphone.

[5504bfb248446f21d510d8843f30797ffb8b000d](https://github.com/Drewlized/Godview/commit/5504bfb248446f21d510d8843f30797ffb8b000d) compares matching 24-bit RGB and 32-bit ARGB crops row by row using Bitmap.LockBits and ReadOnlySpan.SequenceEqual. Row padding is excluded. The [stride](https://learn.microsoft.com/en-us/dotnet/api/system.drawing.imaging.bitmapdata.stride) of each bitmap controls its own traversal. Other formats retain the pixel comparison. Wide labels skip the icon bitmap allocation.

[Pointer 17](https://github.com/Drewlized/Godview/actions/runs/52934021194/job/163883568789) passed both windows. VirtualPointerTest.MeasureCrop alternated the warmed implementations for 31 samples per method on identical offset 330 × 45 crops. Times in microseconds include locking and unlocking.

| Fixture | Format | Scalar p50 | Scalar p95 | Rows p50 | Rows p95 |
|---|---|---:|---:|---:|---:|
| WinForms | RGB24 | 8848.00 | 11965.00 | 8.00 | 28.20 |
| WinForms | ARGB32 | 4154.60 | 4306.70 | 4.60 | 7.80 |
| WPF | RGB24 | 10412.50 | 16785.20 | 8.00 | 44.40 |
| WPF | ARGB32 | 5550.90 | 7876.30 | 5.00 | 9.10 |

The checks cover cancellation, invalid bounds, an outside change, a channel change at the last pixel, alpha alone on ARGB and recovery. Timings exclude capture, UI Automation and dispatch. They are samples from one Windows runner. [Windows 279](https://github.com/Drewlized/Godview/actions/runs/52934021074) passed all three jobs including 492 offline checks.


## Next checks

Run `pwsh -NoProfile -File tests/Offline.ps1` and `python tests/p0-02/check.py` on the Windows Release build. In a disposable Windows session, use a selected physical microphone and VB-Cable separately. Interrupt a queued action while a button changes in place. Measure cue to last input and audio, wrong activations, abstentions and fresh-request recovery. Include a confirmed “stop the music”, separate “cancel that” revisions, a missed stop, and “unmute” after a rejected request. Repeat on mixed-DPI displays. No scorecard credit until integrated trials meet the protocol.
