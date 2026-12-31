# From process launch to speech

Code revision `183ec0628ac2e169b8eafcbcd2b45b0c4aa3225c` against `213653ce01e9ae6661c7509b6ed95c0386113685`. All paths below are in `src/`. This follows normal interactive startup. Diagnostic command lines return separately. “Required” means needed for that path or for safe dispatch. Independent background work can finish later.

| Order and source | What happens and what it waits for | Required before first request? |
|---|---|---|
| 1. Popup.cs 57–83 | Select mode, acquire edition mutex and inspect operation. Another process signals the existing instance and exits. | Yes, one instance owns input. |
| 2. Popup.cs 84–86, OldName.cs 31–45, OldShortcuts.cs 12–24 | Carry over settings and resolve storage before use. Shortcut repair starts on a separate STA thread. | Storage yes, shortcut completion no. |
| 3. Popup.cs 87–96, 38–41, 106–144 | Create WPF application, select opening, construct brain, voice, memory, XAML, feedback, placement and lifecycle handlers. Tray starts hidden. | Window and handlers yes. Existing opening unchanged. |
| 4. Popup.cs 97–104, Live.cs 87–103 | Register show and task events, apply jump list, attach initial command after Start, enter WPF loop. | Events yes. Jump list publication could wait. |
| 5. Popup.cs 139–141, 162–190 | Dock at source creation, obtain HWND, install message hook, hotkeys, tray, hold/steering, playback reference and waiting handlers. | Input, stop and echo controls yes. Tray UI only for tray entry. |
| 6. Popup.cs 191–193, Preferences.cs 28–101, AudioSetup.cs 135–137 | Load speaker filter, set recognition policies, restore profile, language, voice, device resolver, preferences and shortcuts. | Yes for routing and preferences. Hidden Models pane inventory now waits for Switch(3) at Preferences.cs 233–241, 250–297. |
| 7. Popup.cs 194–201, Apps.cs 66–69 | Prune history, mark loaded, set home state, start app discovery in a shared task, attach model notifications. | State yes. Discovery completion and pruning are independent of listening. |
| 8. Popup.cs 202, Preferences.cs 404–424, SpeechStartup.cs 8–27 | Check speech files, start one eligible shared decoder load on the dispatcher via Live.cs 29–34. Streaming.cs 31–50 loads local files on a worker. | Status yes. Decoder completion only for reading audio. No microphone access here. |
| 9. Popup.cs 203–218, Dock.cs 46–53 | Initialize mini bar, dock, settings panel, appearance and opening controls, show notices or hide and signal tray idle. Runs alongside decoder creation. | Visible controls yes. Tray skips speculative startup. |
| 10. Popup.cs 219–222, Live.cs 35–46 | Start clock, prepare menu, schedule existing 1.5 s fallback warmup and opening. Fallback shares the decoder, then conditionally loads the command model. | No wait for timer, opening or command model. |
| 11. Live.cs 71–79, Popup.cs 373–382, 590–598 | Explicit talk enters live mode. Ordinary mic entry checks pending questions, model availability, follow-up and hold state. | Yes. No auto-listening. |
| 12a. Popup.cs 618–625, Voice.cs 205–242, 317–331, 396 | Single-turn or held input checks ownership, acquires audio lock, resolves endpoint and starts recording. Decoding follows capture. | Yes for this path, no live decoder dependency. |
| 12b. Live.cs 337–368, Popup.cs 224–228, Brain.cs 220–221, 238–250 | Check ownership, launch skill and brain preparation, register cancellation, share decoder task, start observations and command model. | Ownership, session and cancellation yes. Preparation completion no. |
| 13. Live.cs 388–410, Streaming.cs 244–278, 312–357 | Serialize streams, bind selected route and cancellation, allocate packet queue, start recording before awaiting decoder. | Yes. Capture can already buffer speech. |
| 14. Streaming.cs 359–401, Live.cs 369–386, 398–408 | Race model against device failure, verify current route, attach feed, signal ready, consume queued audio in order. Delivery rechecks attempt and session. | Yes for recognition. Stop and stale-attempt guards unchanged. |

## First request and remaining boundaries

An early click joins the existing task. There is no second decoder, extra wait, microphone pre-open or queued command replay. Failed speculative loads can retry on demand. Verify.cs 1186–1208 exercises overlapping waits, failure, cancellation and retry. SpeechBacklog.cs 14–76 still bounds overload and detects gaps. Arbitrary stalls beyond the buffer, disconnected devices and speech before the device opens cannot be guaranteed. Changing the drop policy could delay stop.

Two reserved-file follow-ups remain. In Popup.cs 80–103 and Live.cs 87–101, create named command events immediately after winning the mutex, separate registration from jump-list creation, and attach the handlers after Restore. Secondary launchers should retry opening missing handles only while the same owner lives. Stop, hide and quit must invalidate pending talk before dispatch. This closes the existing second-process race during migration. Move jump-list application to dispatcher idle after registration, keeping the menu and event handlers ready synchronously. In Live.cs 351–354 and Popup.cs 622–624, show “Opening microphone” until actual recording starts. Signal that point from Streaming.cs 357 and Voice.cs 396 with current-session checks before inviting speech.

## Verification

Eight source checks covered deferred inventory, navigation, startup order, status order, warmup guards, absence of capture calls in warmup, decoder reuse and recording before decoder wait. The first check for capture calls originally matched a comment and was narrowed to invocations. No timing or hardware claim follows from these checks.

For physical comparison use the same installed voice profile and endpoint on each revision. Compare cold and warm starts from process creation to capture and the existing “can hear after” event. Exercise immediate talk, stop during load, retry, tray, held key, missing models and low memory. Confirm the first complete utterance arrives once, stopped turns never dispatch, and opening the Models pane refreshes inventory.

[Windows startup job](https://github.com/Drewlized/Godview/actions/runs/52923154795/job/163847855892) at bae143f4c76e7a48b0ad65f82b6ce943d09785b3 with identical src. dotnet build src -p:EnableWindowsTargeting=true passed with zero warnings in 76.74 s. pwsh -NoProfile -File tests/Offline.ps1 passed 476 offline checks.
