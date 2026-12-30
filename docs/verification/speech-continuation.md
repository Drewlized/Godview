# P0-04 · Interruption at the end of a task

At [e75b8643d2a7c8a4b31b949ec2d85041c82742b6](https://github.com/Drewlized/Godview/commit/e75b8643d2a7c8a4b31b949ec2d85041c82742b6)
`Popup.FinishWithSpeech` keeps the active owner while its interruption
is unresolved. A partial “cancel that” or “stop it” already blocked
input at `TaskCheckpoint`. Completion could still call `EndTurn` and
start the next queued request. In that case `AcceptDelivery` would
discard a final stamped with the previous owner. On 7cf8c07 the new
simulated queue test failed its first owner-retention assertion.

The completion loop now awaits the existing stop signal with the owner's
cancellation token. It rechecks for a replacement hold, later speaker
checks and pauses before advancing the queue. `ExpireStopHold` keeps
its original 1.8 s transient hold and 4 s unresolved Stop deadline.
An explicit final can cancel the task while the dispatcher remains free.
The callback identity checks and 15 s queue expiry remain in force.

## Windows checks on 2026-12-30

Windows build 26300.10253, .NET SDK 10.0.405, Release, win-x64.

| Command | Observed result |
|---|---|
| `dotnet run --project tests/speech-completion -c Release` | 117 assertions passed. Simulated cancellation, release, second hold, late final, replacement and expiry yielded zero unexpected dispatches. |
| `dotnet build src/DrewOrbit.csproj -c Release` | Build passed with zero warnings and errors. |
| `pwsh -NoProfile -File tests/Offline.ps1` | 266 checks passed on the private desktop. Eight new assertions exercised `StampDelivery`, `DeliverWords`, `OnWords` and completion. All four finals (“cancel that”, “stop it”, “stop”, “cancel”) reached the original owner and cleared the pending follow-up. |

The dispatcher cases injected text and used synthetic task owners.
These tests do not measure microphone recognition or interruption delay.
Next replay consented speech at a real endpoint during the last action
of a disposable task. Include a benign revision, a missing final and an
unresponsive provider. Count false stops, missed stops and late dispatches,
and time speech onset through the last input.

The [speech tutorial](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/engineering/tutorials/speech/README.md)
and [page 217](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/archive/expanded-2026-12-29/pages/217.md)
separate provisional speech and final interruption handling.
[WPF dispatcher guidance](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/threading-model)
via Context7 and [.NET Task.WaitAsync](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.waitasync?view=net-10.0)
informed the cancellable wait.
