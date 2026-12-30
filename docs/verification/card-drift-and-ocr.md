# Video card verification on Windows

## Why CI appeared absent

The targeting workflow was active. For revision `d6c1f8e0bbe303106485e0079a05833dcbc8d6d5`, omitting the event returned no workflow runs through the connector. Specifying `push` returned both Windows runs. [The original offline job](https://github.com/Drewlized/Godview/actions/runs/52743236922/job/163241453416) passed 207 checks. The workflow now watches the reader, offline scripts, fixtures and page activation files as well as the card implementation. See [run discovery](../ROADMAP-GUIDE.md#find-windows-targeting-evidence).

## Integrated Chrome test

[First passing Chrome job](https://github.com/Drewlized/Godview/actions/runs/52744172634/job/163244621819) at `eb7e0113eee048339af11bc46f746d7ad14ddf80`. The independent timing job failed on this revision.

The hosted Windows fixture creates a temporary standard user and fresh Chrome profiles. It refuses an occupied session. A loopback page records click events and acknowledges changes. Desktop.ObserveCards, PrintedDuration, CardDurationEvidence.Select and ActivateCard run against Chrome. The test calls the card path directly, bypassing speech and planner routing. The initial OCR result must be 195 and 462 seconds in order. All five initial decisions selected index zero.

| Scenario | Clicks | Observed result |
|---|---:|---|
| Stable | 1 | Destination /videos/lake confirmed |
| Link moved 40 pixels before activation | 0 | Choices changed |
| Link moved after the first visual check | 0 | Choices changed |
| Accessible title changed | 0 | Choices changed |
| Durations exchanged after the first visual check | 0 | Visible durations changed |

These are individual fixture observations. The one-pixel checks are synthetic layout assertions. Physical mixed-DPI display boundaries, late changes after the last callback and real websites remain unverified.

## OCR failure and scale selection

[Before retry](https://github.com/Drewlized/Godview/actions/runs/52743986197) the two-card test abstained 60 times. The first unreadable crop ended each request early. Those timings are unsuitable as a two-crop baseline. [Diagnostics](https://github.com/Drewlized/Godview/actions/runs/52744362564/job/163245261099) showed blank text for 32-pixel Arial Bold 7:12 at 3× on both background polarities. The same text at 26 pixels worked. Three other labels worked at both sizes.

[Production revision](https://github.com/Drewlized/Godview/commit/ac6e7a0d004855f39b77846c95fd1698b3a0d53b) retries a blank 3× crop at 2× on the same captured frame. Nonblank conflicts never trigger the retry. Cancellation, accessible label checks, uniqueness, fresh observation and final dispatch guards still apply.

The [2× trial](https://github.com/Drewlized/Godview/actions/runs/52744703816) still abstained. The [scale sweep](https://github.com/Drewlized/Godview/actions/runs/52744983481/job/163247352062) tested the same failing text at eight magnifications. Native pixels returned 7:12. Nearest-neighbor sampling at 2×, 2.75× and 3× incorrectly returned 7:42, so avoid using those as alternate votes. This single fixture does not determine recognition accuracy for other fonts or displays.

The shared [native retry change](https://github.com/Drewlized/Godview/commit/ada03b57437594c2905d84c0cbaa039de46f63b4) uses CardDurationEvidence.ReadCrop to request native resolution only after an empty 3× read. An unreadable competitor still prevents dispatch.

## Measurement protocol

[CardTiming.Run](../../tests/CardTiming.cs) creates a black 480 × 100 PNG with white 32-pixel Arial Bold durations 7:12 and 8:35. Two adjacent 240 × 100 crops occupy negative desktop coordinates. One untimed request warms the runtime. Each timed sample begins before Desktop.PrintedDuration decodes the PNG and ends after CardDurationEvidence.Select. The interval includes resizing, cache lookup, any required Windows OCR and selection. It excludes fixture rendering, cache clearing, screen capture, UI Automation and click dispatch.

Thirty requests clear PanelReader before each sample. Thirty more immediately reuse the same frame without clearing it. The median averages sorted positions 15 and 16. The nearest-rank p95 uses position 29. The exact result requires both durations in order and index zero. These are sequential observations of one synthetic frame on a hosted runner. Cache-cleared is not cold process startup.

## Observations

| Windows job | Cache | Exact | Hits | Median ms | p95 ms | Max ms |
|---|---|---:|---:|---:|---:|---:|
| [ada03b5](https://github.com/Drewlized/Godview/actions/runs/52745259740/job/163248301615) | Cleared | 30/30 | 0 | 202.628 | 223.338 | 225.366 |
| [ada03b5](https://github.com/Drewlized/Godview/actions/runs/52745259740/job/163248301615) | Repeated | 30/30 | 90 | 13.750 | 18.899 | 20.219 |
| [86a3610](https://github.com/Drewlized/Godview/actions/runs/52745325374/job/163248531651) | Cleared | 30/30 | 0 | 202.903 | 218.469 | 220.240 |
| [86a3610](https://github.com/Drewlized/Godview/actions/runs/52745325374/job/163248531651) | Repeated | 30/30 | 90 | 13.238 | 44.580 | 45.730 |

Both jobs passed 225 offline checks each. Every request read two crops plus one native retry. Per job the cleared block allocated 90 native OCR bitmaps and the repeated block allocated zero. Warm-cache mutations selected the second card after swapping durations and abstained on a duplicate and on a blank competitor. The repeated p95 varied considerably between runners. Do not extrapolate this measurement to changing video or voice-to-action latency.

The [five-case Chrome rerun](https://github.com/Drewlized/Godview/actions/runs/52745259740) also passed after the retry change.

## Competing card movement

[Six-case Chrome job](https://github.com/Drewlized/Godview/actions/runs/52745325374/job/163248532181) at `86a3610abc84092242aa49b49718fa1a13eba100` repeated all five cases and added a sixth. CardDrift moves the second link down 40 CSS pixels on the fourth guard call and acknowledges the mutation only after checking both vertical positions. The selected first card remained stationary. The application reported that the selected video changed and dispatched no click. Across six cases there was one verified destination, five abstentions and zero wrong or unverified actions.

Next run the same decision matrix on mixed-DPI physical displays, including a crop that crosses the display boundary. Compare natural text and changing frames against the synthetic timings before setting a latency threshold.
