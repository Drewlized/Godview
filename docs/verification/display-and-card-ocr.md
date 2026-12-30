# Display cancellation and card OCR

## Window recovery

[c97b67f323c294d1b2341cc395981712cf99a947](https://github.com/Drewlized/Godview/commit/c97b67f323c294d1b2341cc395981712cf99a947) updates Popup.RunDisplaySearch to end the UI wait on cancellation. Popup.RetireDisplaySearch observes late failure and disposes the source only after worker completion. In the Windows test an uncooperative OCR task remains pending while opacity returns to 0.75. The test then injects a late failure. [Run 123](https://github.com/Drewlized/Godview/actions/runs/52744292751) passed all three jobs with 222 offline checks. The three-second assertion is a timeout, not a latency measurement. Provider work can still continue after cancellation.

## OCR and targeting

[923e7e27bdbedda253cf6f2411dd3f4b31b9593b](https://github.com/Drewlized/Godview/commit/923e7e27bdbedda253cf6f2411dd3f4b31b9593b) defers native SoftwareBitmap creation in PanelReader.Read until after the language and pixel key misses. CardTiming.Run records allocation counts for cached and uncached loops. The hash and pixel copy are still required. Counts refer only to this bitmap allocation site.

[Run 7](https://github.com/Drewlized/Godview/actions/runs/52744292684) failed before this change with 0/60 exact and zero wrong selections. [Run 9](https://github.com/Drewlized/Godview/actions/runs/52744446963) reproduced a blank 7:12 at 32-pixel Arial Bold enlarged 3× on both polarities. The 26-pixel sample parsed as 432 seconds. [Concurrent fix ac6e7a0d004855f39b77846c95fd1698b3a0d53b](https://github.com/Drewlized/Godview/commit/ac6e7a0d004855f39b77846c95fd1698b3a0d53b) retries a blank crop once at 2×. Existing conflict and duplicate checks remain required.

[Chrome job](https://github.com/Drewlized/Godview/actions/runs/52744292684/job/163245029575) opened /videos/lake with exactly one click. Move, late move, rename and duration swap each reported a changed fixture and zero clicks. This evidence covers a disposable page only.

[.NET cancellation guidance](https://learn.microsoft.com/en-us/dotnet/standard/asynchronous-programming-patterns/cancel-non-cancelable-async-operations) via Context7 · [Windows SoftwareBitmap](https://learn.microsoft.com/en-us/uwp/api/windows.graphics.imaging.softwarebitmap) · [OcrEngine.RecognizeAsync](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr.ocrengine.recognizeasync)

[Windows run 127](https://github.com/Drewlized/Godview/actions/runs/52744447132) passed all three jobs and 222 offline checks at 923e7e2. Its [Chrome job](https://github.com/Drewlized/Godview/actions/runs/52744446963/job/163245539846) repeated the same one correct navigation and four abstentions. The separate duration gate still failed at that revision. [Run 11](https://github.com/Drewlized/Godview/actions/runs/52744703816) also failed the initial decision after the 2× retry. No allocation or latency improvement is established by those failed runs.

[The native-scale rerun](card-retry.md) resolved this fixture failure and recorded the bitmap counts. See [the original scale probe](https://github.com/Drewlized/Godview/actions/runs/52744983481/job/163247352062) for the risk of substituting nearest-neighbor scaling. It misread 7:12 as 7:42 at 2× and 3×. Keep testing other fonts and adjacent cards before expanding acceptance.
