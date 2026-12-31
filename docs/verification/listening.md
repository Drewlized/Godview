# When GODVIEW did not listen

Checked on 2026-12-30 on Windows 11 with the real speech models and recorded speech.

| What happened | Before | Now |
|---|---|---|
| A request while Settings is open | Ignored without a word | Settings close and the request runs. A running setup carries on |
| Words said right after the microphone is pressed | Lost for 2 to 3 seconds while the bar said Listening | The microphone opens at once, the words wait for the model, and the bar says Getting ready |
| “Open YouTube”, heard live as “you tube” | Thrown away as stray speech | Runs |
| “Minimize Chrome”, heard live as “minimise crown” | Thrown away as stray speech | Runs, because most letters agree |
| “Stop” with no live words | Sometimes dropped: the sentence closed after 320 ms of quiet, and the second reading needs 400 ms | Both wait 400 ms. 22 of 22 in two runs of `-Set short` |
| Other speech thrown away as stray | Nothing on screen | The bar says what was heard |
| The large 27B model in Balanced | Part of setup, a 14 GB download, and loaded by itself | Only when Maximum or 27B is chosen |

`Drew Orbit\voice-steps.log` in GODVIEW's local folder keeps the steps after it closes: times, states, reasons and
loudness. When a task stops, the program that was in the way is named, such as Chrome. It never holds sound, words or window titles. It stops at about 400 KB and keeps one older file.

`tests/spoken-run/SpokenRun.ps1 -Models <voice model folder>` plays Windows voices into the real app at normal speed.
It records what the app would do. It opens nothing, and the PC's volume, brightness, Wi-Fi and Bluetooth are replaced.

Not solved here: a word that both readings mishear, such as “Spotify” as “spatify”, and “New tab”, which is
sometimes not heard live at all.
