# P0-04 · Pause during task completion

At 90ffebb0172febff63a00e8009db11907bf9d942, Popup.FinishWithSpeech
keeps the current owner while a spoken pause is pending. On resume it
rechecks the speaker queue before EndTurn and ContinueSpeech. Time
waiting for the user is excluded from the 3 s English and 8 s other
decoder budgets. The existing 15 s follow-up expiry still applies.
Fault, cancellation or timeout drops queued work belonging to that
owner. A replacement session keeps its own queue.

Run `dotnet run --project tests/speech-completion -c Release` on .NET 10.
On Linux the production completion and dequeue methods passed 42
assertions with synthetic task state, time, UI and dispatch. In a
temporary copy of the same harness, substituting the original methods
from e10e9441a746b48e8b4dbca298ca116337f25d3b failed at the first
pause during speaker verification. Cases include a second pause, a
new final during the pause, owner replacement, cancellation, a fault,
a timeout, standby, unresolved stop, and queue ages 15,000 and 15,001 ms.

The Windows cross-build passed with zero warnings and errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`
after restore. The new Windows Verify case uses HandleWords to pause
and resume through completion. Run `pwsh -NoProfile -File tests/Offline.ps1`
on Windows next, then replay real interruptions during desktop tasks.
No microphone delay or physical task completion result is inferred.
