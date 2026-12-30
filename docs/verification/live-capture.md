# P0-06 • Capture lifetime and display sampling

## Implementation

At e238998558db40d0ea7b97bacf0d89c2fb9d7444, Popup.CaptureLive uses LiveCapture.Read. Leaving a wait on timeout or cancellation does not stop a running capture. The dispatcher skips further automatic window captures until that worker exits. It observes late faults and discards results invalidated by standby transitions, session end, approval mode or a numbered board. CurrentCapture checks ownership, window and UI state before publishing errors or images. Understand samples the clock once so current-frame lookup uses the intended 450 ms age threshold even across a millisecond boundary.

At 0243145f09b7440e8afc5bdf2af2f8d6bedc8f63, Desktop.SamplePanels records only published nonempty display sets. Desktop.FrameStatus shows the configured target, PanelCadence.Rate over the last five seconds, counts and frame age. A fresh sampling period starts on the first publication after DropPanels. Until a full window elapses, the rate reads “measuring”. The existing set and skip counts span sampling periods. This measures display sets, separately from active-window snapshots, rendering and model inference.

## Evidence and limits

`dotnet run --project tests/live-capture` passed 13 checks. Synthetic blocking workers covered timeout, cancellation, invalidation, fault and recovery. Synthetic timestamps exercised 5 Hz, a decaying rate, a full stall and reset. [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52743624555) covers the combined application. These fixtures do not establish a physical frame rate.

Context7 surfaced the [.NET wait-only timeout example](https://github.com/dotnet/docs/blob/main/docs/standard/asynchronous-programming-patterns/snippets/coalescing-cancellation-tokens-from-timeouts/csharp/Program.cs). [Microsoft's frame pool guidance](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture) describes discarding frames on recreation. GODVIEW retains its existing capture backend. A permanently blocked native call stalls automatic window captures until that worker exits. Cancellation cannot interrupt the native call. Manual capture paths are separate.

Next, on Windows compare the tooltip with counted publications across display hotplug, mixed DPI, standby and a slow capture. Record frame age, skipped sets, processor and memory use and whether any overlay survives the transition. Verify no stale image appears after wake.

## Pointer questions • 9c83ec056491b2ebc2ffa2b8c5f954d9ac9c3584

Popup.Understand now uses VisualMemory.PointFrame for a local live pointer reference. It no longer marks a newly captured image using an old position when the historical frame is missing. Both this route and Popup.Run recheck session generation and VisualMemory.PointCurrent after marking. The provider route also checks that vision sharing is still enabled before requesting an answer.

Eight assertions passed in a temporary Linux .NET harness containing the application VisualMemory class, snapshot and point data and the related Verify.cs assertions. They cover a negative display origin, permission checks, a 350 ms match versus a 351 ms miss, expiration, window and cursor mismatch, drift and clearing. The harness excludes Windows native methods. The application assertions also run in [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52744010068).

Next, point at a transient overlay on a left-hand display and replace the overlay before recognition finishes. Verify the correct historical mark or an explicit request to point again. Disable provider sharing while the mark is being generated and confirm no image is sent. Neither the isolated fixture nor the build proves those UI outcomes.

[Hosted validation at 0243145](https://github.com/Drewlized/Godview/actions/runs/52743624555) passed 213 original offline checks. This run predates the pointer change. Frame rate and hardware utilization still require measurement.
## Capture duration and failure categories

At 6a470d0e35c37871843f23e8697988f90930966a, PanelTimings retains up to 60 published capture durations. FrameStatus reports their nearest-rank p95 and separates busy, expired and failed sampling attempts. A capture exception invalidates the current frames only if its generation still owns them. DropPanels resets the timing window and per-session reason counters. Existing cadence and lifetime totals remain available.

`dotnet run --project tests/live-capture -c Release` passed the existing checks and four timing assertions, including bounded history and reset. `pwsh -NoProfile -File tests/Offline.ps1` built the Windows Release application and passed 222 offline checks on this machine. These checks do not measure actual display throughput, CPU or memory under load. Next, compare the tooltip against a physical multi-display capture and measure resource use during hotplug and standby.

## Fresh OCR matches • 69a3a2221af3fe94c2ce2a603ced0db98ceae790

Desktop.LocateScreen uses DetailReader.Result.MatchBounds and DisplayPatch.Rows to compare the visible BGR bytes of the unique phrase after all monitors finish. The Windows test found a stable corner label and suppressed an arrow for a disappearing label. 223 offline checks passed in [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52744560722/job/163245920086). The separate [card job](https://github.com/Drewlized/Godview/actions/runs/52744560680/job/163245920151) failed the first duration decision after both display tests passed.

Exact comparisons may reject animated backgrounds. They cannot detect a new competitor elsewhere or movement after capture. Next scroll or replace a label while another physical display is still processing.

## Display search deadline • ca36e2a4d6c15091d635f1ea3fd07437974be46c

Popup.RunDisplaySearch now bounds the asynchronous UI wait at eight seconds, covering the 80 ms hide delay, queued displays and decoding. This replaces the 7.8 s per-display cooperative timer. On expiry the owner requests cancellation, restores opacity and abandons the result. RetireDisplaySearch observes late completion. [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52744922335/job/163247140937) passed 225 offline checks including a zero-timeout stalled worker and successful retry. [Card timing](https://github.com/Drewlized/Godview/actions/runs/52744922345/job/163247140958) still failed on the initial clock. The 3x probe returned empty text for 7:12 at 32 px.

A dispatcher stall can delay recovery. This is a UI wait limit, not a guarantee of provider shutdown. Next time a real stall and cancellation with multiple monitors.

## Bounded display capture • 29c3261343674a464292d547dd8bf38ec790ef17

DetailReader.ReadDisplay acquires one of two OcrSlots before allocating a full display bitmap. Other DetailReader calls share the same capacity. Four new assertions simulated eight requests, two admitted captures, six cancellations before entry, a stalled decoder, a fresh request and fault recovery. All 29 live-capture checks passed. The card-consensus suite also passed 625 synthetic combinations plus eight crop and three cancellation cases.

The limit applies to full display search buffers, not all application memory. No measured RAM or latency gain. Next measure peak private bytes and frame age on three physical displays with cancellation and hotplug.

Windows Release cross-builds used .NET 10 on Linux. See roadmap-evidence.json for commands. The fresh crop uses the existing [bitmap lock](https://learn.microsoft.com/windows/win32/api/gdiplusheaders/nf-gdiplusheaders-bitmap-lockbits) and capture path. It requires no new capture session. [Task.WaitAsync](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.waitasync?view=net-10.0) bounds waiting independently of OCR provider cancellation.
