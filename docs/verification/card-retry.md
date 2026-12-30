# P0-08 • Duration evidence and cancellation

At 004f8f1dd0bd67a8b8f805e186bbcbd0d52de209, Desktop.PrintedDuration uses CardDurationEvidence.ReadCrop to preserve the blank-only fallback added at ac6e7a0d004855f39b77846c95fd1698b3a0d53b. Cancellation is checked before reading, between scales and after the last read. A nonblank malformed clock, conflicting clocks or unrelated text never triggers a second reading. The caller still requires positive, compatible evidence on every card.

## Distinct checks

- `dotnet run --project tests/card-consensus -c Release` passed eight crop cases and three cancellation boundaries. In the existing 625 synthetic consensus combinations, 16 were accepted and zero were unsafe under the fixture rules.
- [Windows OCR at 9c83ec0](https://github.com/Drewlized/Godview/actions/runs/52744010134/job/163244064032) returned zero exact decisions in 60 attempts and zero wrong selections. [Size and polarity trials](https://github.com/Drewlized/Godview/actions/runs/52744362564/job/163245261099) returned empty text for 32-pixel Arial Bold “7:12” on both backgrounds. All other 14 probes parsed correctly. Changing the font size changes source pixels and cannot establish an effective resampling scale.
- [Windows at 004f8f1](https://github.com/Drewlized/Godview/actions/runs/52744862595/job/163246937019) still failed the initial synthetic duration decision. Cached timing on failed decisions is not a measure of successful task speed.
- [Disposable Chrome at f2a267b](https://github.com/Drewlized/Godview/actions/runs/52744362564/job/163245261677) verified one click to the intended lake video. Movement, late movement, renaming and duration swaps each produced zero clicks. This covers a separate page and earlier revision.

Next use the [fixed-size resampling probes](https://github.com/Drewlized/Godview/actions/runs/52744983481) to compare scale and interpolation. Keep the original two-card benchmark and require 30 exact uncached and 30 exact cached decisions, no wrong selections and continued abstention on conflicting or missing evidence. UI latency and physical multi-display acceptance remain open.

## Native-size recovery • ada03b57437594c2905d84c0cbaa039de46f63b4

[Windows probes](https://github.com/Drewlized/Godview/actions/runs/52744983481/job/163247352062) read 7:12 correctly at 1×. Bicubic 2× and 3× returned no text. Nearest-neighbor 2×, 2.75× and 3× incorrectly reported 7:42. CardDurationEvidence.ReadCrop therefore uses the original resolution only after a blank 3× read. It never retries nonblank conflicting evidence. The Release consensus fixture passed the same 625 combinations, eight retry decisions and three cancellation cases.

[Windows card timing](https://github.com/Drewlized/Godview/actions/runs/52745259740/job/163248301615) passed the original synthetic two-card duration benchmark and the instrumented suite reported 225 offline checks. The two-card test uses fixed PNG pixels, Arial Bold and a negative horizontal origin. Times include crop processing, recognition and selection. They exclude live screen capture, speech, inference and desktop input.

| Cache | Exact decisions | Median ms | p95 ms | Cache hits | Native OCR bitmap allocations |
|---|---:|---:|---:|---:|---:|
| Cleared each iteration | 30/30 | 202.628 | 223.338 | 0 | 90 |
| Warm | 30/30 | 13.750 | 18.899 | 90 | 0 |

Swapping durations selected the second card. Duplicate durations and a blank competitor both yielded abstention. This recovers the prior 0/60 exact result on the same labels. It does not measure performance across other fonts, DPI settings or layouts.

[Chrome on the same revision](https://github.com/Drewlized/Godview/actions/runs/52745259740/job/163248302042) recorded one verified lake navigation in 4262 ms. Movement, late movement, renaming and swapped durations produced zero clicks in 792, 1058, 820 and 1121 ms respectively. These are individual trials. Next test an unfamiliar card grid with varying fonts, small duration badges, missing metadata and adjacent ads. Include cases where only the competing card changes.
