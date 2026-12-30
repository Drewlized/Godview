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

## Repeated "go back"

"Oh, go, go back, back" was already read as one reversal, without a test.
Restarted forms such as "back, go back" and "go ba, go back" were not, and
went to the model. At 8a0fdb955bf0b83db77a4ae9db46f1f8f41f03f1 Desktop.RecoveryRequest
accepts them. Offline.ps1 passes 297 checks, including six restarted requests
and eight phrases that must not count, such as "oh, don't go back". These are
text checks. Speech recognition may split the phrase into two requests, which
was not tested. "Go, uh, back" still needs a recent page change to act on.

## Real mouse and keyboard

On 2026-12-30 a consenting person ran `tests/TakeoverTrial.ps1 -Person` at
d13d47a. A test copy of the real request loop tried to press a button in a
separate window that responded slowly, while a second request waited.

| What the person did | Trials | Result |
|---|---:|---|
| Moved the mouse after the task began | 8 | Stopped every time. No press, no queued request |
| Typed after the task began | 8 | Stopped every time. No press, no queued request |
| Kept hands off | 4 | Pressed once and ran the queued request each time |
| Was moving as the request arrived | 4 | 1 stopped. 3 unclear |

The script counted the 3 unclear trials as failures, so that run ended with 21
passed and 3 failed. Each had 5 or 6 input changes and a press within about
half a second. GODVIEW may start once input has been quiet for 150 ms, so a
short pause explains them, but the script did not record the pause. It does
now, and a rehearsed pause behaves the same way. Repeat those trials before
counting them. Six attempts were repeated because input came too late or
during a hands-off trial. An earlier run was discarded: the person had not
been told what the window was.

Rehearsal also found that a request failing on a slow app after a takeover
still started the queued request. 326d779 fixes it. Rehearsals use synthetic
input on a private desktop: 9 of 9 pass at 18f520a750916f5fa34c4b0e0213ed602e24f68a,
and the source before d1752df fails all 6 takeover cases.

The task used an accessibility press, not a physical click, in one window on
one PC. Stop times were not measured because the window was deliberately slow.

P0-14 remains open. Repeat the unclear trials, interrupt a physical click or
drag, and test a correction split across two phrases.
