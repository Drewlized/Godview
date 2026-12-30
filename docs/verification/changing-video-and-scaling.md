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

## Passing Windows matrix

[Run 52748674149](https://github.com/Drewlized/Godview/actions/runs/52748674149) on `d3515d6fea3ddd0def9bf38065d633bef0495cc5` passed all three jobs.

- [Offline](https://github.com/Drewlized/Godview/actions/runs/52748674149/job/163259812435) reported 243 checks and passed the separate motion, mixed-scale, grid, progress and mutation assertions. All four motion blocks had 24 exact decisions and zero cache hits. Serial block medians were 151.975 and 152.236 ms, compared with 88.599 and 81.690 ms paired. Serial p95 values were 176.890 and 163.580 ms, compared with 167.846 and 153.181 ms paired.
- [Standard Chrome](https://github.com/Drewlized/Godview/actions/runs/52748674149/job/163259812259) verified two destinations and eight abstentions, including movement, changed titles, competing links, duration swaps and independent captions.
- [Scaled Chrome](https://github.com/Drewlized/Godview/actions/runs/52748674149/job/163259811653) verified four destinations and four abstentions. Neither browser job reported a wrong or unverified action.

| Effective content scale | Browser scale | Page transform | Measured width in physical pixels | Stable clicks | Moving peer clicks |
|---|---|---|---:|---:|---:|
| 125% | 125% | 1.0 | 301 | 1 | 0 |
| 150% | 125% | 1.2 | 361 | 1 | 0 |
| 175% | 125% | 1.4 | 421 | 1 | 0 |
| 200% | 125% | 1.6 | 481 | 1 | 0 |

Both links reported the same width at each setting. The test permits two physical pixels of rounding on a 240 CSS-pixel link. Each stable case opened /videos/lake. Moving the unselected link blocked every dispatch.

Earlier launches with a fully scaled browser could not fit the 1024 × 720 work area or returned covered or blank windows. The final fixture isolates standard and scaled cases on separate runners, keeps the browser at 125% on small hosts and scales only local test content for the remaining factor. It keeps the production visibility guards intact. The Windows window DPI was 96 throughout. No physical monitor setting changed.

## Partial playback clocks

[Parser revision](https://github.com/Drewlized/Godview/commit/183e4323e6a9950d46c1cf6d674484a9bde0fe70) updates CardDurationEvidence.Read to reject an adjacent playback separator even if OCR loses the other clock. Previously the sole readable clock in 3:15 / --:-- could count as the total. Separated countdown signs at the start of a label and incomplete numeric or placeholder totals after “of” are also rejected. A slash directly beside a clock can now cause a conservative abstention even if intended as a title delimiter. This cannot recover clues that disappear entirely.

At `3a34376cd3a6eb137ea692e60b8f7685c468edc4`, [the offline job](https://github.com/Drewlized/Godview/actions/runs/52749496726/job/163262592728) reported 243 checks. CardTiming.ProgressLabels additionally rejected 17 progress strings and accepted six controls. The same warm OCR crop alternated between valid, remaining time, valid, incomplete playback fraction and valid. Results in seconds were 195, abstain, 195, abstain, 195.

All 96 changing-frame decisions were exact without cache hits. Serial block medians were 113.549 and 108.216 ms, paired medians 107.076 and 88.608 ms. Serial p95 values were 129.081 and 117.096 ms, paired p95 values 124.672 and 111.266 ms. The size of the median improvement varies between runs.

[Scaled Chrome](https://github.com/Drewlized/Godview/actions/runs/52749496726/job/163262593273) started the partial-clock case at 125% with 195 and 462 seconds and selected the first card. After the first visual check, the second canvas changed to 7:42 / --:-- with unchanged link identity and bounds. The final duration check stopped the action with zero clicks. Together with [standard Chrome](https://github.com/Drewlized/Godview/actions/runs/52749496726/job/163262593138), six destinations and 13 abstentions were verified across 19 cases, with zero wrong or unverified actions. [Integrated Windows verification](https://github.com/Drewlized/Godview/actions/runs/52749496742) passed on the same revision. The display remained at 96 DPI.

## Next physical check

Use a dedicated test machine with two already configured displays and no personal sessions. Record device bounds, orientation and actual window DPI before and after each transition. Use only disposable local video links and synthetic imagery. Keep the CI harness restricted to hosted machines. On the hardware build, place the local page on a negative-origin portrait screen, move it across the display seam while a selection is pending, and then repeat after a fresh observation on the second screen. Compare actual link rectangles to native capture pixels. Require no dispatch on stale geometry, no input on a clipped competitor and one verified destination on each stable screen. Record each resolution and scale with the hit log. Do not change monitor settings to simulate coverage.

## Multiple previews for one destination

[Desktop.CardBoxes](https://github.com/Drewlized/Godview/commit/f8a40c22f50a44051e71e62469c9b5c7c6a487db) previously chose the largest thumbnail for each grouped destination. Smaller previews could carry different duration evidence. ObserveCards now stops before capture on distinct thumbnail bounds for the same video. SameCardLayout repeats the check at dispatch. Exact duplicate rectangles may share a crop. Separate caption links that do not qualify as thumbnails continue to work.

At revision `71b4b1dc45d915ebf0e39d2432aa03496a774330` the [scaled Chrome job](https://github.com/Drewlized/Godview/actions/runs/52750600633/job/163266288301) observed 195 and 462 seconds and chose index zero. After the initial visual check a smaller preview appeared below the first link with the same destination but a 7:42 badge. At 125% content scale the application reported multiple previews and recorded zero clicks. Together with [standard Chrome](https://github.com/Drewlized/Godview/actions/runs/52750600633/job/163266288396), six destinations and 14 abstentions passed across 20 cases. No wrong or unverified actions were observed.

[Offline verification](https://github.com/Drewlized/Godview/actions/runs/52750600633/job/163266287542) passed 253 checks, including identical rectangles, both enumeration orders of a separate preview and missing crop evidence. All 96 motion decisions were exact. Serial block medians were 190.276 and 176.027 ms, paired medians 98.284 and 98.121 ms. [Integrated Windows validation](https://github.com/Drewlized/Godview/actions/runs/52750600589) passed.

The check conservatively rejects two genuine placements of the same video even if both badges agree. A tall linked caption may also qualify as a thumbnail under the existing size rule. Next measure false abstentions on multiline captions and repeated recommendations before considering a less conservative policy. Windows remained at 96 DPI.
