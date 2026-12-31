# Everyday requests in Spotify, Discord, Steam, OBS and VLC, without Windows

`pwsh tests/app-requests/AppRequests.ps1` sends every line of a list through the real Popup while a pretend copy of the named program is
in front. No program, key, sound or AI model is touched. A line is `app | request | wanted`; `?` means that a question is wanted, `-` that
nothing may be done, and several right answers are separated by ` / `.

- RIGHT did it. ASKED asked first where that was wanted. NOT DONE did nothing wrong and nothing useful. MODEL waited for the AI model.
  WRONG did something else.
- `screens.txt` holds the controls. OBS and VLC come from a recording on Windows. Spotify, Discord and Steam come from their makers' help
  pages and from memory, so a name there proves nothing about the real program.
- A press or a key counts as done when it is sent. Whether the real program obeys is only known on Windows.
- Without a player that Windows knows, "skip two songs" could not count. Spotify is one here.
- `own.txt` holds our own sentences for what must stay right, `open.txt` the open half of other people's words. Only the second is a measurement.
- `-Source <src folder>` measures another revision.
