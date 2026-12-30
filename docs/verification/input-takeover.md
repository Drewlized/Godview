# P0-14 · Queued requests after a takeover

At d1752dfd1a2791d3168c68b6ad8d889b9173aa07, competing mouse or keyboard
input ends the running task and clears requests waiting behind it. Before
this revision each guard threw a general error. Popup.Run reported that the
task had stopped, then ContinueSpeech started the next queued request.

InspectionGuard, QuietInput, Presence, Desktop, BrowserToolbar, LivePlanner
and WindowControl now throw InputTakeoverException. It does not derive from
InvalidOperationException, so retry loops cannot absorb it. Popup.Run calls
EndForTakeover, which acts only for the task that still owns the turn. The
reply says when queued requests were cleared. An ordinary failure still
continues to the next queued request.

On Windows x64 with .NET SDK 10.0.405:

- `dotnet build src/DrewOrbit.csproj -c Release` had no warnings or errors.
- `pwsh -NoProfile -File tests/Offline.ps1` passed 283 checks on a private
  desktop at 86701c7. One case drives the real Popup.Run with a queued
  request. It failed on the unmodified 2d97ca7 because that request started.
- `dotnet run --project tests/speech-completion -c Release` passed 121
  checks, including four for takeover ownership.
- `dotnet run --project tests/guide-match -c Release` passed.

The end-to-end case reaches the guard's unreadable-pointer branch, because a
private desktop has no pointer state. Focus, held button and pointer changes
were simulated at helper level. No physical mouse, keyboard or microphone was
used, and the live application was not run. Any detected takeover clears the
whole queue, including movement while a newly opened window is being placed.

P0-14 remains open. Next inject physical input before and during a delayed
action on a disposable desktop, and test the repeated "go back" correction.
