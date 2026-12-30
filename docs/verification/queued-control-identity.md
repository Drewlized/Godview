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

## Full accessibility name before activation

At [faebef0d8655bd1d7d4d1af582a314cd75a223a4](https://github.com/Drewlized/Godview/commit/faebef0d8655bd1d7d4d1af582a314cd75a223a4), Desktop.InspectCore and the dynamic ItemAt path retain Item.ObservedName for the final Desktop.Unchanged check. The report still uses bounded excerpts. The original 72 and 300 character comparisons could both agree when only the suffix changed. Exact comparison also declines whitespace-only name changes. A long provider string can now live as long as the inspected item.

VirtualPointerTest changes just the accessible name on an existing button at the last pointer feedback step. Both names share “Activate test ” and 320 identical characters before the distinct suffix. The visible button text and rectangle stay fixed. The test checks that UI Automation actually exposes both names, that Desktop.Execute refuses, that neither the button nor the decoy fires and that the cursor stays put. It restores the control and checks that normal activation works once.

[Independent Windows pointer 9](https://github.com/Drewlized/Godview/actions/runs/52850158113/job/163605503192) reported suffix-refused=1, moved=1, covered=1, canceled=1, decoy=0 and one stable button and toggle activation in **each** of WinForms and WPF. Neither moved the OS cursor. Both also refused stale crops and accepted fresh labels. At the 10 fps setting the two three-second capture loops reported 9.65 and 9.47 fps with p95 frame ages of 62 and 47 ms respectively. These small-window observations excluded active listening. [Chrome](https://github.com/Drewlized/Godview/actions/runs/52850158144/job/163605503474) passed navigation, close-one-tab and focus-loss checks. [Windows 253](https://github.com/Drewlized/Godview/actions/runs/52850158147) passed 448 offline checks, startup and restart. [Explorer](https://github.com/Drewlized/Godview/actions/runs/52850158144/job/163605504350) distinguished Reports and Reports 2024 but skipped full selection because the hosted process was elevated.

These are independent button invocations on hosted WinForms and WPF windows. A provider can reuse an identical name, role and bounds. This does not measure queued speech, physical takeover or the final native race. Next replace an actual button and hyperlink while a spoken action waits, including a replacement with identical text and bounds but a new runtime ID. Check that refusal preserves the physical pointer and that a fresh command works.
