# P0-06 · Live window capture retirement and handoff

At 26db0d25180b35b6b6c9c9cd0211b8966fdb37a9, LiveCapture.Read
links a task admission token to session cancellation. Invalidate cancels
queued work and advancing the generation suppresses obsolete results.
Leaving [WaitAsync](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.waitasync)
also cancels admission. The dispatcher can be delayed before handling
a timeout. Native work already running can finish and retains the busy
slot until it exits.

At fe973753fe46f7a27a5e959ac183ab2faae94654, Popup.CaptureLive calls
Desktop.CurrentLiveFrame after the existing target and session checks.
Snapshot.CanPublish compares handle, PID, normalized title, rectangle,
minimization and the existing two-second memory age limit. Rejection
clears memory and permits immediate retry on the next timer tick.
Matching metadata cannot detect arbitrary pixel changes.

On Linux with .NET 10 after restore, run
`dotnet run --project tests/live-capture -c Release --no-restore`.
87 checks passed after cancellation work and 92 after handoff validation.
The paused scheduler recorded zero native callbacks for queued timeout,
stop and reset, with successful retries. Synthetic cases include changed
identity, movement, resize, minimization, future timestamps and the
1,999/2,000 ms boundary. The combined Windows cross-build passed with
zero warnings and errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`.

Next run Windows Offline.ps1 and delay the dispatcher while moving
a disposable window between displays. Verify rejection, label recovery,
actual stop latency and no stale screenshot shared. No physical claims.

After merging the visibility checks at 2b21ea4593f12cf7a77f556595dfe4a6c0774251,
the same suite passed 102 checks and the Windows cross-build passed again.
