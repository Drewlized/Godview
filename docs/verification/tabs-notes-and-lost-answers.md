# Tabs, notes and lost answers: 16 fixes

A code review of `c595eda` found 17 bugs. Sixteen are fixed here. The last one, pages that only
mention YouTube being treated as YouTube, is fixed with the video card work.

| What went wrong | Now | Evidence |
|---|---|---|
| "Close it" closed the whole browser or Explorer window | Only the tab in view closes | `tests/request-rules`, hosted Chrome |
| Editing a note after the PC clock moved back made every note unreadable | Notes stay readable, including files already affected | `tests/saved-data` |
| "Rename this folder" could use the selection in a hidden Explorer tab | Only the tab in view is used. If that is unclear, it stops | `tests/request-rules`, hosted Explorer |
| Scroll, undo, reopen and named tabs failed with vertical tabs | Tabs beside the page are recognized | `tests/request-rules`, synthetic layouts only |
| "Go back" was refused once a saved step was 45 seconds old | It uses the browser's Back. "Undo that" still refuses | Hosted Chrome |
| Learned labels filled the space for taught words | Each has its own limit of 500 | `tests/saved-data` |
| Google searches lost symbols such as C++ and 15% | The words are searched as said | `tests/request-rules` |
| Copying dictated text dropped polite last words | Every word is copied | `tests/request-rules` |
| Searches with "draft" or "fill" were treated as form filling | A single lookup is a lookup | `tests/request-rules` |
| The task journal was damaged after 1,024 tasks | The newest state of each task is kept | `tests/orchestration`, author's run on Linux |
| A local answer was thrown away after 100 seconds, even while arriving | The limit is on silence, with 8 minutes plus one limit as the most | `tests/inference-load` |
| A crash left the model engine holding video memory | Windows ends the engine with Godview | `tests/engine-job`, stand-in processes |
| The third microphone hiccup in a session ended live voice, even hours later | Only failures within 30 seconds of each other count | Code review and build only |
| A broken speech model looked like silence | The message names the model and where to check it | Code review and build only |
| A damaged voice profile blocked every voice without a word | It still blocks, and says to train again | Code review and build only |
| Number labels stayed on screen with the microphone off | They close after a minute | Code review and build only |

`tests/request-rules` had 30 failures on the old program and none on the new one.

## Not proven

- Vertical tabs in a real Edge, Chrome or Firefox window. Switching by tab number still needs a horizontal row.
- A real crash of Godview with a real model loaded.
- A real microphone that disconnects.

The full check set passed on Windows with one exception. In the button-finding check, one of two runs
missed "click Edge" while nine other builds and tests were running. It passed the request on instead of
clicking something wrong, and the second run passed everything.
