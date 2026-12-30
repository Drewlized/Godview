# P0-06 • Capture lifetime and display sampling

## Implementation

At e238998558db40d0ea7b97bacf0d89c2fb9d7444, Popup.CaptureLive uses LiveCapture.Read. Leaving a wait on timeout or cancellation does not stop a running capture. The dispatcher skips further automatic window captures until that worker exits. It observes late faults and discards results invalidated by standby transitions, session end, approval mode or a numbered board. CurrentCapture checks ownership, window and UI state before publishing errors or images. Understand samples the clock once so current-frame lookup uses the intended 450 ms age threshold even across a millisecond boundary.

At 0243145f09b7440e8afc5bdf2af2f8d6bedc8f63, Desktop.SamplePanels records only published nonempty display sets. Desktop.FrameStatus shows the configured target, PanelCadence.Rate over the last five seconds, counts and frame age. A fresh sampling period starts on the first publication after DropPanels. Until a full window elapses, the rate reads “measuring”. The existing set and skip counts span sampling periods. This measures display sets, separately from active-window snapshots, rendering and model inference.

## Evidence and limits

`dotnet run --project tests/live-capture` passed 13 checks. Synthetic blocking workers covered timeout, cancellation, invalidation, fault and recovery. Synthetic timestamps exercised 5 Hz, a decaying rate, a full stall and reset. [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52743624555) covers the combined application. These fixtures do not establish a physical frame rate.

Context7 surfaced the [.NET wait-only timeout example](https://github.com/dotnet/docs/blob/main/docs/standard/asynchronous-programming-patterns/snippets/coalescing-cancellation-tokens-from-timeouts/csharp/Program.cs). [Microsoft's frame pool guidance](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture) describes discarding frames on recreation. GODVIEW retains its existing capture backend. A permanently blocked native call stalls automatic window captures until that worker exits. Cancellation cannot interrupt the native call. Manual capture paths are separate.

Next, on Windows compare the tooltip with counted publications across display hotplug, mixed DPI, standby and a slow capture. Record frame age, skipped sets, processor and memory use and whether any overlay survives the transition. Verify no stale image appears after wake.
