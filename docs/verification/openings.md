# Openings and menu styles

While GODVIEW starts, a short film plays over all displays and ends as the circle of the small bar. The menu and the small bar open and close with light and a soft sound.

## What it does

- Seven openings: The threads (the normal one), The eclipse, Two streams, Your voice, Two galaxies, The rings and The eye. They last about six and a half seconds. The logo unravels, becomes the circle again and flies to the real place of the small bar.
- The picture fills every display. The middle is on the main one, and the others show how it goes on, at the same visible size.
- It plays on its own thread while everything loads. Nothing waits for it. The small bar stays clear until the picture arrives, or appears at once when the opening ends early.
- A click or Esc ends it: before the logo appears it is gone at once, later it flies straight to the bar. A new request, the hotkey or the menu ends it at once. Esc also reaches the app in front, because the opening never takes the keyboard.
- Three menu styles: Light line (the normal one), The circle and Threads. The menu opens in 0.2 and closes in 0.12 seconds as before. What stays a little longer is light, and clicks go through it.
- It doesn't play: when GODVIEW starts hidden to the tray, over a game, a presentation or another full-screen app, on a locked screen, over a remote connection, without a graphics driver, while the graphics card is resting, and with less motion in GODVIEW or Windows. Any problem only means that there is no opening.
- A short trial before the first picture decides how many threads and how much sharpness the card draws well. If it still can't keep up, there are fewer and brighter threads. A computer that is far too slow gives up.
- Afterwards its windows, pictures and thread are gone.

## Choosing

Settings has "Opening", "Play", "Menu style" and "Opening and menu sounds". By voice or typing, without a model:

| Say or type | What happens |
|---|---|
| "Change the opening to the rings", "use the threads opening" | Chooses one |
| "No opening", "no menu style" | Without |
| "Surprise me with openings", "a different menu style each time" | Another one each time, never the same twice in a row |
| "Play the opening", "play the rings opening" | Plays it now, without changing the choice |
| "Change the menu style to light line" | Chooses one |
| "Turn off the opening sounds", "menu sounds on" | One switch for both |
| "What openings are there" | Lists them |

The choice is saved in `preferences.json` as `Opening`: `Start` (threads, eclipse, streams, voice, galaxies, rings, eye, mix or none), `Menu` (line, circle, weave, mix or none), `Sound` and `Last` (the one that played last).

## Sound

All sounds are calculated, there are no files. The hearing part gets them like GODVIEW's own voice, so it can take them out of the microphone. Menu sounds stay silent while the microphone is open or an answer is read. During the start the sound uses Windows' normal speaker, because the chosen one is not known yet.

## Adding one

- An opening: a row in `Openings.All`, its threads in `place` in `Openings.hlsl` (or an own picture), its sounds in `OpeningScore.Own`. `Ready:false` keeps it out of every list.
- A menu style: a row in `Openings.Menus`, its look and light in `MenuDrawing.cs`, its sounds in `OpeningScore.Render`.

Finished shaders are kept in GODVIEW's folder under `Openings` and are made again when their source changes.

## Checked

- `dotnet run --project tests/openings` (any system): choices, wording, landing, side displays and sounds.
- `dotnet run --project tests/opening-pictures -- --save <folder>` (Windows, no graphics card needed): draws every opening and menu style and measures the pictures. `--stage` also plays three openings on the real screen and looks for anything left behind. The workflow "Openings and menu styles" runs both on GitHub's Windows machines and keeps the pictures.
- Every shader was compiled with Microsoft's own compiler (d3dcompiler_47).
- The pictures were made under Wine. The whole program ran there too: opening, landing on the bar, the Settings buttons, typed changes, "play the opening", and the menu in the styles Light line and The circle. Wine has no DirectComposition, so for that run only, the window of the opening was connected in another way.
- Not run on Windows: DirectComposition itself, clicks through the picture while it flies, real speed, three real displays, sound from a speaker, and voice.

## To try on Windows

1. Start GODVIEW with all displays on. The picture must run on across the edges and end exactly on the small bar.
2. Start again and click after one second, then again after four seconds. The click must not reach anything behind the picture.
3. Open a full-screen game or video and start GODVIEW. Nothing may play.
4. Say "change the opening to the rings" and "play the opening". The microphone must not hear the sound as words.
5. Open and close the menu in each style, also quickly several times. It must react as fast as before.
6. Choose "Different each time" for both and restart twice.
7. Turn off animation effects in Windows and start again. Nothing may play, and the menu opens without light.
