# Typing without a question and opening apps early

The person chose both on 2026-12-30. Sending, buying, deleting, passwords and unclear
buttons still ask first. Nothing is clicked while the person is still talking.

## Typing

Words the person said go into an ordinary focused box without a question. It still asks when:

- the words did not come from the request, or are only a piece of a longer word
- the box is about a password, code, card, bank, identity document, address bar or command,
  by its name, help text or identifier, in the languages listed in `src/OrdinaryField.cs`
- the box has no name, unless it is a word processor page
- the app is a terminal, Explorer, the registry editor, a password manager or a remote desktop
- text is selected in the box, because typing would replace it
- the words hold nine or more digits, a line break or an invisible character

Enter is never pressed as part of typing.

## Opening early

`open`, `launch`, `start`, `bring up` or `pull up` with the exact name of one installed app opens
it at "and" or "then", or after the words stay the same for 650 ms. The finished sentence does not
open it again. If the person changes their mind, the app is left open, the earlier window comes
back to the front, and GODVIEW says so. It is not closed again, because that could lose work in a
window that was already open. Live words such as "NOTE PAD PLUS PLUS" match Notepad++.

It never happens with a negation, condition, time, question or correction in the words, while
asleep, during a task or a waiting question, with the voice filter on, or with control off.

| Check | Result |
|---|---|
| `tests/early-launch` | Every typing case passes |
| `tests/early-open` with `Adapter.cs`, 76 cases with real live-model words and times | All pass. Opens early in all 44 cases that allow it, typically 1.3 s before the sentence ends when no 650 ms wait is added |
| `tests/history-watch-hold/FeatureTrial.ps1 -Only early` | 15 passed. The app is opened once, before the final words |

## Limits

- Launching is replaced by a recorder in the trial. Real microphones and real app start times were not measured.
- Windows can refuse to bring the earlier window back.
- The word lists for private boxes were not checked by native speakers.

## Separate test copy

A build with `-p:GodviewLocal=true` is named Godview Test. It uses Ctrl+Alt+F6 to open, holds
Ctrl+Alt+F7 to talk and Ctrl+Alt+F8 for the camera, keeps settings, history and models in its own
folder, does not update itself, and leaves the microphone alone while an installed Godview is open.
Started on a hidden desktop, it changed no file in the installed app's data folder.
