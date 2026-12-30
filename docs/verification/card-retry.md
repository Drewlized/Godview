# P0-08 • Duration evidence and cancellation

At 004f8f1dd0bd67a8b8f805e186bbcbd0d52de209, Desktop.PrintedDuration uses CardDurationEvidence.ReadCrop to preserve the blank-only fallback added at ac6e7a0d004855f39b77846c95fd1698b3a0d53b. Cancellation is checked before reading, between scales and after the last read. A nonblank malformed clock, conflicting clocks or unrelated text never triggers a second reading. The caller still requires positive, compatible evidence on every card.

## Distinct checks

- `dotnet run --project tests/card-consensus -c Release` passed eight crop cases and three cancellation boundaries. In the existing 625 synthetic consensus combinations, 16 were accepted and zero were unsafe under the fixture rules.
- [Windows OCR at 9c83ec0](https://github.com/Drewlized/Godview/actions/runs/52744010134/job/163244064032) returned zero exact decisions in 60 attempts and zero wrong selections. [Size and polarity trials](https://github.com/Drewlized/Godview/actions/runs/52744362564/job/163245261099) returned empty text for 32-pixel Arial Bold “7:12” on both backgrounds. All other 14 probes parsed correctly. Changing the font size changes source pixels and cannot establish an effective resampling scale.
- [Windows at 004f8f1](https://github.com/Drewlized/Godview/actions/runs/52744862595/job/163246937019) still failed the initial synthetic duration decision. Cached timing on failed decisions is not a measure of successful task speed.
- [Disposable Chrome at f2a267b](https://github.com/Drewlized/Godview/actions/runs/52744362564/job/163245261677) verified one click to the intended lake video. Movement, late movement, renaming and duration swaps each produced zero clicks. This covers a separate page and earlier revision.

Next use the [fixed-size resampling probes](https://github.com/Drewlized/Godview/actions/runs/52744983481) to compare scale and interpolation. Keep the original two-card benchmark and require 30 exact uncached and 30 exact cached decisions, no wrong selections and continued abstention on conflicting or missing evidence. UI latency and physical multi-display acceptance remain open.
