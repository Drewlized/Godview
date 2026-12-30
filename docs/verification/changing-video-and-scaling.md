# Changing video cards and display scaling

## What changed

[Desktop.ReadDurationBatch](https://github.com/Drewlized/Godview/commit/f440410149d9d9db2e82228323afca5cdb4edc3f) uses two OCR lanes for adjacent crops of at most 120,000 source pixels each. Larger inputs remain sequential. GDI+ access to the decoded frame is serialized. Each task owns its output bitmap and writes its original array slot. Task.WhenAll drains both reads before cancellation, failure or disposal can release the frame. A failed first crop can therefore cost one additional read. No cache lifetime or selection threshold changed.

The production entry point enables overlap. The serial comparison uses the same method, frame bytes, engine, zoom, parsing and selection. [The timing fixture](https://github.com/Drewlized/Godview/commit/c4ea392301503fb4f72e9f0aa2a254b0ce988c35) alternates 3:15 and 7:42 across two synthetic cards on a 480 × 100 frame. Moving bars and a luminance ramp change both crops on every sample. The same 24 PNGs are replayed in four blocks with reversed ordering, clearing the cache and warming once before each block.

The clock covers PNG decoding through final selection. It excludes fixture generation, UI Automation, model work and dispatch. CPU and managed allocations cover the whole process over the block, including other threads. CPU time can exceed wall time. The median averages ranks 12 and 13. P95 uses rank 23 of 24.

## Same-host Windows measurements

[Offline job at a2ad3887cd1cfc384cda5424daac65daacd772ea](https://github.com/Drewlized/Godview/actions/runs/52746644791/job/163252916612). Chrome was a separate job and failed during early scale-fixture development.

| Block | Schedule | Median ms | p95 ms | CPU ms | Allocated bytes |
|---|---|---:|---:|---:|---:|
| 1 | Serial | 150.913 | 161.092 | 12453.1 | 612824 |
| 2 | Paired | 79.693 | 151.166 | 8234.4 | 548232 |
| 3 | Paired | 78.679 | 151.470 | 7578.1 | 564912 |
| 4 | Serial | 141.004 | 152.389 | 11484.4 | 565160 |

All 96 decisions matched both durations and the intended index, with zero cache hits and 48 native bitmaps per block. The repeated frames are controlled comparisons, not 96 independent video scenes. On [a second runner](https://github.com/Drewlized/Godview/actions/runs/52746945510/job/163253946301) the paired medians ranged from 71.121 to 105.662 ms and serial medians from 106.120 to 114.733 ms. Tail latency remained variable. No universal speedup or accuracy percentage is inferred.

## Coordinates

[MixedScale](https://github.com/Drewlized/Godview/commit/a2ad3887cd1cfc384cda5424daac65daacd772ea) passed four generated layouts with the right side at 100% and the left at 125%, 150%, 175% and 200%. Each included negative origins, fractional edges, an unchanged layout, a stale scale and a clipped competitor. Both durations and the selected index were exact at each scale.

The browser fixture scales only a disposable Chrome process. It checks the measured UI Automation width of a 240 CSS-pixel card before using it. [Windows UI Automation coordinates](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-screenscaling) are already physical. [GetDpiForWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getdpiforwindow) records the operating system value separately. Browser scaling does not establish per-monitor Windows DPI transitions.

## Progress overlays

[CardDurationEvidence.Read](https://github.com/Drewlized/Godview/commit/e99bd49479a36ce0da3fec6131e8cd7e4d2649f1) rejects signed countdowns and adjacent English elapsed or remaining labels. The previous numeric parser could treat 3:15 left as a total of 195 seconds. The [Windows offline job](https://github.com/Drewlized/Godview/actions/runs/52747171009/job/163254701580) at `a422a62e9c40d42227a6780917e2e9f921866855` passed 235 offline checks. The additional fixture rejected eight progress strings and accepted four valid controls. With the cache enabled it read 195, abstained, then read 195 again on the same crop as the bitmap text changed from 3:15 to 3:15 left and back.

This rule only works when the sign or qualifier is recognized. A dropped minus sign or an unqualified timestamp is still ambiguous. Other languages and natural footage remain unmeasured.

## Next physical check

Use a dedicated test machine with two already configured displays and no personal sessions. Record device bounds, orientation and actual window DPI before and after each transition. Use only disposable local video links and synthetic imagery. Keep the CI harness restricted to hosted machines. On the hardware build, place the local page on a negative-origin portrait screen, move it across the display seam while a selection is pending, and then repeat after a fresh observation on the second screen. Compare actual link rectangles to native capture pixels. Require no dispatch on stale geometry, no input on a clipped competitor and one verified destination on each stable screen. Record each resolution and scale with the hit log. Do not change monitor settings to simulate coverage.
