# P0-07 · Cancellation and slow control providers

The click path in Desktop.Execute delegates to SelectOnce and ToggleOnce.
ControlTransition.Toggle at 8f1be450bc042bc4e5a506a36f8049cb05f482c0 checks cancellation
after each preflight read. A stop during the first skips validation. A stop
during the second takes precedence over reporting a changed switch.

At 8dc8eab91539e7d1d9e791aeafa6ac63441d1b4f ControlTransition.DispatchAndVerify
limits further selection and toggle observations to 1,250 ms after the dispatch
callback and input bookkeeping. This allows 250 ms scheduling slack over the
existing 25 waits of 40 ms. The original count limit still applies.
[TimeProvider](https://learn.microsoft.com/en-us/dotnet/standard/datetime/timeprovider-overview)
supplies elapsed time. A synchronous read can overrun this budget. Its result
still counts and the command is never resent.

Run `dotnet run --project tests/control-transition -c Release` on .NET 10.
18 PASS lines on Linux including two cancelled preflight reads with no sends,
two simulated 1,300 ms reads with one send and one observation each (confirmed
and unconfirmed), delayed changes, lost providers and image link guards.

Still open. Measure real stop-to-return times with a delayed Windows UIA
provider and verify selection, toggle and cancellation through Desktop.Execute.
No physical targeting results or Skydive score change.

Windows cross-build on Linux passed with zero warnings and errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`
after restore. Windows Offline.ps1 remains unrun.
