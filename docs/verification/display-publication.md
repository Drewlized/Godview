# P0-06 · Display capture age and session accounting

At 64319aebfe7d71c9d3aba0d9aea0e60f3ed13ed5, Desktop.SamplePanels
calls PanelTimings.TryPublish before rotating the bitmap dictionaries.
It uses Desktop.FreshPanel, the same age test as CanReusePanels.
A set aged 375–450 ms previously counted toward delivery rate even
though Latest would never reuse it. The age includes thread pool delay.
FrameStatus reads counters and cadence under frameGate. DropPanels
resets published, skipped and timing totals together.

At 6a822815a4c16d9b40a3dfe9e427772f73479533, PanelTimings.CanCopy
checks session, cancellation and age before buffer allocation and again
before [CopyFromScreen](https://learn.microsoft.com/en-us/dotnet/api/system.drawing.graphics.copyfromscreen).
A retired worker leaves the new session's counters alone. A transfer
already in progress can finish. The frame lock stays free during transfer.

Run `dotnet run --project tests/live-capture -c Release --no-restore`
with .NET 10 after restore. The first revision passed 69 Linux fixture
checks. The second passed 80 including merged display scope tests.
Injected ages accepted 374 ms and rejected 375, 400, 450, 451 and
negative ages. Simulated monitor starts at 0, 210 and 375 ms admitted
two copies, counted one expiration and admitted a new set afterward.

No physical FPS, resource savings or latency claims. Next run Windows
Offline.ps1 and instrument actual copies under GPU load, including
disable during transfer. Compare delivered Hz, expiration counts,
capture age and CPU at 5 and 10 Hz. Check overlay exclusion independently.

Both Windows cross-builds on Linux passed with zero warnings and errors
using `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`.
