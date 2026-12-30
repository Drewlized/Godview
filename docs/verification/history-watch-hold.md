# Task history, screen watches and hold to talk

Three additions people ask of similar assistants. Each is separate and can be tested alone.

| Say or press | Result |
|---|---|
| "Turn on task history" | Saves requests and step kinds for 7 days, encrypted for this Windows user. Off by default. |
| "Resume my last task" | Starts an unfinished task again from the current screen if every recorded step is safe to repeat. Otherwise lists the steps and asks what is left. |
| "Show", "clear" or "turn off task history" | Lists, empties or deletes the file. |
| "Tell me when “Done” appears" | Checks all displays every 30 seconds with local text recognition and reports. |
| "Every five minutes check my screen for “Ready”" | Same, from 15 seconds to 1 hour. "Stop watching" ends it. |
| Hold Ctrl+Alt+H (or Y if H is taken) | The microphone is open only while held. |

## Rules kept

- History never stores typed text, page titles or window names. Requests with private details are skipped.
- A resumed request passes every normal check. Nothing that may have changed something is repeated.
- A watch only reports. It waits during tasks, reviews and standby, keeps running with the microphone off, and ends after four hours.
- Hold to talk does nothing while a task or live voice is running.

Spoken approval already exists as "approve this step", so nothing was added for it.

## Checks run

On Linux with .NET SDK 10.0.116, on source based on 67e0a9f:

- `dotnet run --project tests/task-history -c Release`: 54 checks, including restart, damage, expiry and turning off during a task. Encryption was substituted.
- `dotnet run --project tests/screen-watch -c Release`: 40 checks on wording and on when a watch reports.
- `dotnet run --project tests/hold-to-talk -c Release`: 9 checks on press, release and slips.
- The Windows Release application cross-built with no warnings or errors.

None of this was run on Windows. No microphone, screen capture, hotkey or Windows encryption was exercised.

## Check on Windows

1. Run `pwsh -NoProfile -File tests/Offline.ps1`.
2. Turn history on, start a two-app task, end Godview in Task Manager during it, restart and say "resume my last task". Repeat with a task that types. The second must not type again.
3. Ask to be told when a phrase appears while Godview shows that phrase. It must not report its own window. Then show the phrase in Notepad on each display.
4. Lock the PC during a watch, unlock it and confirm the watch still reports.
5. Hold the key over Notepad, pause for two seconds mid-sentence, continue and release. Notepad must keep focus and the whole sentence must arrive. Tap the key quickly and confirm the microphone closes.
