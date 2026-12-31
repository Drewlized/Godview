# Steer a running task

**Typing.** Text sent during a task no longer ends it. A new request waits and
runs next, in order, up to three. A correction such as “no, the third” or
“actually, open Notepad” replaces the task, by the same rules as speech. Typed
requests wait up to ten minutes. Spoken ones still expire after 15 seconds.

**Typing while GODVIEW controls an app.** Press Ctrl + Alt + I. The task holds
at its next safe point, a small text box opens under the bar, Enter or the arrow adds
the text, the app gets its window back and the task goes on. Pressing it again,
or Enter in an empty box, goes on without adding anything. Typing in a box that
already has the keyboard holds the task the same way. Nothing is sent to an app
while the box is open.

**What still counts as a takeover.** A click outside GODVIEW, another window, and
any key that did not reach the box stop the task, also while the box is open.
While it is open the mouse may be moved, and used on GODVIEW itself. Before it
opens, only the shortcut's own keys are explained: any other input is seen by the
task's own checks, as without the box. Afterwards the task sees the pointer where
it was, until the pointer moves again.

**Shortcut keys.** Ctrl + Alt is also AltGr. A key that writes a character with
AltGr on any keyboard layout installed in Windows is skipped. Typing takes the
first free key of I, N, K and B, the microphone the first of M, U, G and V. The
tray menu shows the one in use. With none free there is no shortcut. A layout added
while GODVIEW runs is checked at the next start.

**Microphone.** The microphone button in the full window, Ctrl + Alt + M, and “turn off the
microphone” switch it off and keep the task and its accepted follow-ups. The
same ways switch it back on, except by voice. With no task running they end live
voice as before. The mini bar's button is not one of them: it stops everything on
the first press, as before.
If the last words are still being heard or checked, the task holds still and the
microphone goes off when they are done, after 2.6 seconds at most. A stop among
them stops everything. If they could not be checked in time, the task is paused
until “resume” or “stop” is typed. A second press meanwhile stops everything.

**Stop.** “Stop the task”, “abort”, “cancel everything” and similar end the
task, typed or spoken, when every word is about the task. “Stop the music”, “end the
call”, “quit Chrome” and “cancel my order” stay requests. “Stop that and open
Notepad” ends the task and then runs as a new request. “Stop”, “stop listening”, Esc, the Stop button, the mini bar's button, the orb and
Ctrl + Alt + O are unchanged and end the task, the queue and live voice.

**Approval.** A typed message never approves a step. “Yes” or “approve this
step” in the box points to the button. The button and the spoken phrase are the
only ways to approve. Each follow-up gets its own checks and reviews.

## Checks

- `dotnet run --project tests/steering` compiles the real decision, queue and
  hold code against a stand-in window: 427 checks, including the real button handler from
  Popup.cs.
- `dotnet run --project tests/small-bar` and `tests/speech-completion` still pass.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`
- `Verify.cs` has six new checks for `tests/Offline.ps1`, which needs Windows.

## Not checked

The shortcuts, focus changes and key times were compiled but never run. On
Windows, run a two-step task and confirm: Ctrl + Alt + I, text and Enter add a
request without stopping it; the arrow does the same with the mouse;
a click elsewhere with the box open stops it; with a Polish or German keyboard
layout installed, AltGr letters still type in Notepad; the
shortcut pressed at the instant of a click stops it rather than clicking twice;
the microphone shortcut keeps it running; Esc stops it.
Key times in the box are matched to the Windows input time within 50 ms. If a
keyboard driver reports them further apart, typing stops the task.
