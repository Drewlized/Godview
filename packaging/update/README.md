# The safe update step

It replaces the installed Godview with a new version. If that version doesn't start or doesn't hear, it goes back by itself. No administrator rights are needed.

## Putting it together
1. `dotnet publish src -c Release --self-contained -r win-x64 -o <program>` (never with `GodviewLocal=true`, that is the test copy)
2. `powershell -File packaging/update/Make.ps1 -Program <program> -To <update folder>`

The update folder can be copied to the PC as it is.

## Using it
| Command | What it does |
|---|---|
| `Update.ps1 -Check` | Only looks: copies the new version beside the old one, lets it listen for a moment, and removes it again. The installed app may stay open |
| `Update Godview.cmd` | The update |
| `Programs\Godview update\Go back to the old version.cmd` | Goes back later, when the person wants it |

## What happens
1. **Look first.** Every file against its checksum, free space, and the new program with `--hears` from its own folder: the microphone the person chose gives sound, and the speech models read a sentence that the program brings along. If not, nothing is replaced and it says why.
2. **Back up.** Godview is closed the normal way. If it stays busy, the step ends instead of closing it by force. Program, settings, shortcuts and the entry that starts with Windows go to `Programs\Godview update\backup <time>`, compared byte for byte.
3. **Replace.** The new folder moves to `Programs\Godview`. `Programs\Drew Orbit` and its settings folder stay as they are.
4. **Check.** The real app starts, reports that its window is up and that it hears, and must still be there and answer 20 seconds later. If the room is silent just then, that is only noted: some microphones remove all noise, and the same program already heard sound in step 1. All settings and models must have come along, and no shortcut may open the old version.
5. **Go back** if anything in 3 or 4 fails: program, settings, shortcuts, start entry. The old version opens again if it was open. The failed version and its settings are kept in `not kept`.

A power cut: until the step is over, Windows has one entry (RunOnce) that finishes the check or goes back after the next sign-in. It is removed at the end.

## Good to know
- Models are not copied. They get a second name on the disk, also those beside an older program.
- The first update carries the settings to the new folder. Going back later brings the settings from the day of the update; what changed since is in `not kept`.
- Sound, words and device names are never written down. `update.log` has only the lines on the screen and three numbers.
- A pinned icon in the taskbar opens the new version but keeps its old name until it is pinned again.
- If the person's Godview folders are links to another drive, the step ends before it begins.
