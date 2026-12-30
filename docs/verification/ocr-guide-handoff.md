# P0-06 and P0-07 · Display search handoff

At e07c67fac554adcd3ac226c5189993781271aa5d, Desktop.LocateScreen
timestamps the final phrase recapture. Popup.FindOnDisplays checks
SearchSnapshot.IsCurrent against the numbered layout after dispatcher
handoff. It withholds the arrow at 375 ms or later, on changed layout,
or when placement fails. The existing panel age threshold is a design
choice. It does not measure the age of the initial OCR frame.

At 73c073bd73a8f835d69f5e96c3f8cb66036712e3, ScreenLookup.Parse accepts
middle, center and centre scopes. Desktop.SelectMonitor uses MiddleMonitor
for the physical horizontal median. Ties at the median and even layouts
require clarification before capture. This also affects window targeting.

Linux with .NET 10. Run `dotnet run --project tests/live-capture -c Release`.
54 checks passed after the handoff guard and 61 after center selection.
Cases cover dispatcher age 374/375 ms, rotation, replacement, negative
origins, a stacked pair and all three aliases. Both Windows cross-builds
passed with zero warnings and errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`
after restore.

These fixtures exercise predicates and parsing. They do not run Windows
OCR, WPF or Offline.ps1. Next delay the dispatcher after phrase recapture,
rotate a monitor and verify no stale guide appears. Measure frame age and
false abstentions. Pixels can still change within the age window.
