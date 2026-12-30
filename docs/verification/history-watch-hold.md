# Task history, screen watches and hold to talk

Three additions people ask of similar assistants. Each is separate and can be tested alone.

| Say or press | Result |
|---|---|
| "Turn on task history" | Saves requests and step kinds for 7 days, encrypted for this Windows user. Off by default. |
| "Resume my last task" | Starts an unfinished task again from the current screen if every recorded step is safe to repeat. Otherwise lists the steps and asks what is left. |
| "Show", "clear" or "turn off task history" | Lists, empties or deletes the file. |
| "Tell me when “Done” appears" or "watch my screen for “Done”" | Checks all displays every 30 seconds with local text recognition and reports. |
| "Every five minutes check my screen for “Ready”" | Same, from 15 seconds to 1 hour. "Stop watching", or Stop in the tray, ends it. |
| Hold Ctrl+Alt+H (or Y if H is taken) | The microphone is open only while held. |

"Check my screen for errors" without an interval is still one look now, not a watch.

## Rules kept

- History keeps the request, the apps opened and the names of common buttons pressed, from a fixed list. Any other label is saved only as “a Button”. It says so when it is turned on.
- Entries leave the file at startup and whenever the list is read, once they are 7 days old.
- Words to search for, type, write or send are cut from the saved request, as is anything in quotation marks. Such a request is shown but never run again. This works on wording, so an unusual phrasing can still be saved. Typed text, page titles and window names are never saved from the steps.
- What was clicked or chosen, files and pages asked for by description, and anything called "my" are cut the same way.
- Requests that mention passwords, bank details, email addresses, health, law, money or relationships are skipped.
- Only opening an app, switching windows or tabs, and scrolling count as safe to repeat. Any typing, key press, link, button or point click does not.
- Turning history off deletes the file, its lock and any partly written copy.
- A watch only reports. It waits during tasks, reviews and standby, keeps running with the microphone off, and ends after four hours.
- During a reading every GODVIEW window is hidden from capture, then restored. No reading happens for 12 seconds after its own notification.
- Hold to talk does nothing while a task or live voice is running.

Spoken approval already exists as "approve this step", so nothing was added for it.

## Run on Windows 11

`pwsh -NoProfile -File tests/history-watch-hold/FeatureTrial.ps1` runs the real Popup, its normal startup and its window procedure on a private desktop with a temporary profile. Each phase is its own process. The first run, on the source as first written, failed 20 checks. Those and one more found while fixing them are fixed. The final run passed all 123.

| Area | Real | Replaced |
|---|---|---|
| History | Windows encryption, files, process ended abruptly, restart, request handling and the task loop | Planner, window actions, input samples |
| Watch | Scheduling, replies, tray text, hiding this window from capture and restoring it | Screen reading, notifications, waiting time (100 times faster), clock |
| Hold | Message handling, polling, capture control flow, the end of speech rule and the 30 second limit | Microphone, key state, shortcut registration, speech detection, recognition |

Problems found by the trial and fixed:

- After cancelling a recording that was still being recognized, a new press and release could open the microphone after the key was up. The release ended the older recording instead of the new one.
- The words to type were saved in the request, and a request ended before typing was typed again on resume.
- Arrow keys, Tab and links were treated as safe to repeat.
- Stop, takeover and errors were all shown as "Interrupted". A finished single click was offered again.
- Turning history off could leave a partly written copy and the lock file.
- Guides and tips could show the watched words during a reading. So could GODVIEW when it opened after a reading began.
- A reading that began before a task could report during it.
- "Stop watching" and "check my screen for errors" were taken from their existing meanings.

Also run: `tests/Offline.ps1` (394 passed), `tests/spoken-intent/SpokenIntent.ps1 -Set All` (90 passed, 3 wrong, 9 left to the model, unchanged, now with the new phrases competing), its guard phrases (37 of 37), the task history (67), screen watch (40) and hold to talk (9) checks, and the Release build with no warnings.

## Not run

- No microphone, speaker, real shortcut, real key state, screen capture, text recognition or notification was used. Windows reported that the window was hidden from capture. No captured image was inspected.
- Real speech detection during a long pause was replaced by a loudness rule.
- The lock screen, several displays, and a notification kept open in the notification center were not tested. An open notification center can show the watched words.
- Windows can hide key state from GODVIEW when an administrator window is in front. The recording would then close early.
- GODVIEW has no "stop everything" control in this revision. If one is added it must call `StopWatches()`.

## Check with a person

1. Turn history on, start a two-app task, end Godview in Task Manager during it, restart and say "resume my last task".
2. Ask to be told when a phrase appears while Godview shows that phrase. It must not report its own window. Then show the phrase in Notepad on each display.
3. Lock the PC during a watch, unlock it and confirm the watch still reports.
4. Hold the key over Notepad, pause for two seconds mid-sentence, continue and release. Notepad must keep focus and the whole sentence must arrive. Tap the key quickly and confirm the Windows microphone indicator goes away.
