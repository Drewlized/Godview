# How long the first request takes, on a real graphics card

Compares GODVIEW before and after "ready sooner", with the AI model that is already on the PC: a request at once, 15 seconds after the start, and 5 and 30 seconds after the AI engine was lost. Losing the engine means that the test closes the engine it started itself. About 25 minutes in the background, in pieces of less than three minutes with breaks of two minutes.

**Hidden and silent.** No window, no sound, no microphone, no picture of the screen. It downloads nothing, changes no setting and no model, and writes only `result.txt` in its own folder. It never puts the PC to sleep and never shuts it down.

## Run it

1. Quit GODVIEW and plug the PC in. The test closes nobody else's programs. If an AI engine is running, it doesn't start.
2. Unpack the folder somewhere new, not into a GODVIEW folder.
3. `powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File <folder>\run.ps1`
   For a test copy with its own `LocalProfile` folder: add `-Data <that LocalProfile folder>`.
4. Wait until `result.txt` ends with `DONE`. To stop earlier, make a file named `stop.txt` beside it.
5. Delete the folder. Nothing else stays behind, except the empty file `godview-graphics.lock` in the temp folder, which GODVIEW makes too.

## When it doesn't start, or stops by itself

It looks twice a second. The engine is closed first, and no further part is started.

| Reason | Doesn't start | Stops |
|---|---|---|
| Heat of the graphics card | waits up to 3 minutes for 65 degrees or less | at 78 degrees |
| A game, film or presentation fills a screen | yes | yes |
| Another program uses a quarter of the card or more | | after 2 seconds |
| Driver error | any in the last 24 hours | any |
| Another AI engine runs | yes | after 8 seconds |
| Battery | yes | yes |
| Free memory | less than 7 GB on the card or 6 GB in the PC | |
| No readings from the card | yes | after 4 seconds |
| Time | | 2 minutes for one part |

A game in a window that uses little of the card is not noticed.

The model is loaded on the card 12 times, with 15 seconds of rest in between, a break of two minutes after every one or two parts, and no new part before the card is at 65 degrees or less. After a lost engine GODVIEW itself answers on the processor for a while, so those numbers are from the processor. That is what it really does.

## Reading the result

`TIME` lines are the seconds. `STATE` lines say what the engine did after a loss. On GitHub's computers without a graphics card, `USED` lines name what took the processor; on a real PC no program names are written. One slow number among good ones usually means that another program was busy, so compare the lowest numbers first.

## Parts

- `Program.cs` measures through the app's own `Brain.cs`. `Watch.cs` holds every reason to stop. `run.ps1` starts the parts one after the other.
- `build.ps1 -Work <new folder>` builds the finished folder. "before" is this same app with `before.patch`.
- `Models.ps1` and `Guards.ps1` are for GitHub's Windows computers only. `Guards.ps1` tries the reasons to stop with made-up readings, a made-up window and a made-up driver entry.
