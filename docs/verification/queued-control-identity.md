# P0-07 · Control changes under a stationary pointer

Application revision 464867c74a1e61cfb52f374bc9071af12466725d.

Popup.QueueSpeech starts a Desktop.Pointing.ObserveControl read for
explicit AtPointer actions. Desktop.ReadControl checks the original
pointer before and after resolving ActionUnder. IdentifyControl records
runtime ID, provider PID, role, name, automation ID, bounds and the
destination exposed by a hyperlink. It does not read edit values.
Popup.FinishWithSpeech waits for pending observations before retiring the
owner, then rechecks speech and pause state. Missing identity blocks queue
release. Popup.Run compares a fresh observation before routing. The
AccessibleClick path repeats that comparison at each hit test.

[Microsoft UI Automation threading guidance](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-threading-issues)
informs the worker-thread reads. Two slots and a 500 ms wait per new
observation are provisional limits. Abandoning a wait does not interrupt
a synchronous provider. The worker holds its slot until exit.

On Linux with .NET 10 after restore, run
`dotnet run --project tests/speech-completion -c Release --no-restore`.
103 assertions passed with synthetic automation and dispatcher state.
The checks include changed runtime ID, role, process, name, automation ID,
position, width and link destination, missing controls, faults, timeout,
recovery, pause and cancellation while the initial read is pending.
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`
passed with zero warnings and errors.

The baseline begins at queue admission, after speech decoding. A control
that changes before that observation, or reuses all compared properties,
can evade detection. Queued AtPointer requests without accessible controls
may now require a repeat. Other pointed paths retain their existing checks.
Next run Windows Offline.ps1 and replace a button and hyperlink under a
stationary pointer in a disposable window. Measure wrong activations,
false refusals and delay before tuning the limits.
