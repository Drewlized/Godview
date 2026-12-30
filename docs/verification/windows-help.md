# Windows help verification

Ideas from the GODVIEW Knowledge guides, checked on Windows 11 build 26300 on 2026-12-30. Fixture windows ran on a private desktop.

## Why a window can't be used

`Desktop.Check` refuses exactly what it refused before. [WindowReason.cs](../../src/WindowReason.cs) only explains the refusal.

| State | Before | Now |
|---|---|---|
| No window | Choose an available app window first. | No app window is selected. |
| Hidden | same | That window is hidden. |
| Cloaked | same | It may be on another desktop. |
| Disabled | same | A dialog may be waiting for you. |
| Frozen | same | That app isn't responding. |
| Closed | same | That window has closed. |
| Godview's own | same | That's my own window. |
| Administrator | Godview cannot control elevated or protected apps. | That app is running as administrator. |
| Windows won't say | same | Windows won't let me check that app. |

Each message ends with a next step. `pwsh -NoProfile -File tests/window-reasons/WindowReasons.ps1` puts one real window into each state except the last two. Add `-Source <old src> -Report` to see the earlier messages. For 374 running processes, read only, the explanation agreed with the existing elevation check every time: 3 elevated and 106 that Windows would not let it inspect.

A minimized window is not refused by `Check`, because restoring it needs that. Reading it already says "Restore the target app before inspecting it." The minimized reason is used only when Windows also cloaks the window.

**Unproven:** a real administrator window, and a window really on another virtual desktop. Windows also cloaks suspended apps, so the message says "may". `Target` and `Windows` skip hidden and cloaked windows, so those reasons appear only for a window chosen earlier.

## Settings pages, direct controls and fixes

Another author wrote these three parts without running any Windows call. They were reviewed as untrusted code: nothing harmful was found, but several rules were too loose. What changed:

- Questions such as "where do I change my default browser" and names that belong to an app or a website no longer open a Settings page.
- A request that names two pages asks which one to open first.
- "Okay" repeats a question and no longer approves it. A plain "yes" counts only for the very next turn, and only when it was spoken after the question.
- With automatic actions off, the button is always needed, also after a spoken yes.
- A restart turns the radio back on after Stop, a takeover, an error or a refused request. It retries "on" up to five times and says so if the radio is still off.
- Every other change is sent once. If Windows can't confirm it, Godview says that and doesn't try again.
- With several players in the same state, Godview asks. Titles and process names are not passed to the next model request.
- Brightness changes the display that holds the window. It no longer falls back to the laptop screen.
- The settings list and the problem list follow the corrected GODVIEW Knowledge versions: 97 pages, and 15 problems with 73 steps. 58 steps ask first by the list. Reporting a problem never opens a page or changes anything by itself.

[WindowsHardware.cs](../../src/WindowsHardware.cs) holds every call that changes Windows. The tests replace it with a recorder.

| Check | Result |
|---|---|
| `tests/windows-flow/WindowsFlow.ps1`: whole conversations through the real window | 68 pass |
| `dotnet run --project tests/windows-settings` | 183 pass |
| `dotnet run --project tests/windows-controls` | 80 pass |
| `dotnet run --project tests/windows-problems` | 418 pass |
| `dotnet run --project tests/speech-completion` | pass |
| `tests/spoken-intent/SpokenIntent.ps1 -Set All` | 90 pass, 3 wrong, 9 model, the same as before |
| `tests/Offline.ps1` | 397 pass, three more than the 394 measured one base revision earlier |
| Release build | 0 warnings, 0 errors |

### Phrase table

`tests/spoken-intent/SpokenIntent.ps1 -Set All -Phrases tests/windows-flow/phrases.tsv` runs 140 requests. The rows that want nothing are negated, quoted, questions, ordinary sentences and requests that must ask first. "Model" there means that the request passed through to the usual route untouched.

| Version | Pass | Wrong | Missed | Model |
|---|---|---|---|---|
| Before | 46 | 0 | 0 | 94 |
| Now | 95 | 0 | 0 | 45 |

Every third row was held out. Its first run showed 27 pass, 2 wrong and 17 model. The 2 wrong rows were mistakes in the table: the program before these changes gave the same result, and the table now expects it. The run also showed that "open display and sound settings" over a browser didn't ask, which was then fixed. The held-out rows are therefore no longer unseen.

One row still differs from what it wants: "Open a new tab." goes to the model, as it did before.

### Read on this PC, without changing anything

Radio states, brightness of the built-in screen and two external monitors, and one paused media session could all be read. No titles were recorded.

**Unproven:** every real change. No radio, screen, player, sound setting or Settings page was touched. If the PC loses power or the program is killed in the middle of a restart, the radio can stay off. Closing Godview in the middle should wait for the radio, but only Stop and a takeover were tested.

## Pinned model addresses

The three speech models and four additional models used `resolve/main`, which can change. Each address now names one commit. The Hugging Face file listing for that commit shows the recorded SHA-256, and the recorded size for the speech models. No file was downloaded. `Verify.cs` checks every built-in list and `tests/Offline.ps1` checks the lists that are not built in. The new check failed on the old addresses.
