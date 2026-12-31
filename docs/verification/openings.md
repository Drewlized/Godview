# Openings and menu styles

While GODVIEW starts, a short film plays over all displays and ends as the circle of the small bar. GODVIEW's window and the small bar open and close with light and a soft sound, in the colors of the chosen circle.

## What it does

- Nine openings: The glass, The deep, The threads (the normal one), The eclipse, Two streams, Your voice, Two galaxies, The rings and The eye. They last about six seconds. In most of them the logo unravels, becomes the circle again and flies to the real place of the small bar. The eye shrinks to a spark in the middle of the main display, and the spark jumps to the bar.
- The picture fills every display. The middle is on the main one, and the others show how it goes on, at the same visible size.
- The glass breaks a picture of the real screen and puts it together again. The deep is a creature of light in deep water.
- The small bar comes first. The opening begins when the program has nothing else left to do, and makes its shapes, shaders and sounds on its own thread. Nothing waits for it.
- Every opening ends on three values: the middle, the radius and the main color of the bar's circle (`OpeningStage.Circle`).
- A click, a key or the first heard word ends it: before the logo appears it is gone at once, later its last part plays. A new request, the hotkey or the menu ends it at once. The opening never takes the keyboard, so a key also reaches the app in front. Sound and media keys don't count.
- The glass takes one picture of each display just before it begins. The picture is only in the graphics card's memory, is never saved or sent, and is gone at the end. Protected windows look as Windows gives them. With an HDR display, or when Windows gives no picture, The threads play instead. Its windows are left out of every screen copy, so GODVIEW never reads the picture as the screen.
- Eight menu styles: Light line (the normal one), The circle, Threads, Glitch, Liquid, Star gate, Tiles and Lightning. They are for the window in the corner and for the small bar: opened, closed, shrunk to the bar and grown from it. The light comes from the bar when there is one, otherwise from the nearest corner of the display. The window opens in 0.2 and closes in 0.12 seconds as before. It has the keyboard and gets every click from the first moment, also where it can't be seen yet. What stays a little longer is light, and clicks go through it. Glitch moves a picture of the window, taken once each time. A new change first makes the old one whole. If no pictures come, for example while a display sleeps, the window is whole after 1.1 seconds.
- It doesn't play: when GODVIEW starts hidden to the tray or with --talk, on battery (at the start only), over a game, a presentation or another full-screen app, on a locked screen, over a remote connection, without a graphics driver, while the graphics card is resting, and with less motion in GODVIEW or Windows. Any problem only means that there is no opening.
- It is light for the graphics card. The scene is drawn with at most 1920 pixels across on the main display and 1120 on the others, and only its last step has the size of the display. The main display gets at most 75 pictures a second, also at 144 Hz or more, and the others half of that, in turns. They have half the threads, each twice as bright. A short trial before the first picture lowers threads and sharpness until all displays together take about a quarter of the card's time (`OpeningPace.Part`).
- Everything else comes first. The card is asked to put the opening behind all other work. Windows' own counters (the ones in the Task Manager) say how busy it is: just before the first picture and twice a second. While GODVIEW's AI uses the card, the opening draws half as many pictures. When other programs take 40% or more, a game or film fills another display, or the card is far too slow, a short version plays instead: the logo appears on the main display, becomes round and flies to the small bar in about two seconds. Its scene is drawn once. When something else takes 75% for a second, the opening makes room: before the logo it is gone at once, later it lands.
- If the card still can't keep up, there are fewer and brighter threads. A computer that is far too slow gives up.
- Afterwards its windows, pictures and thread are gone.

## Choosing

The settings panel has the pages "Opening" (with "Play it") and "Menu style" under "Look", each with pictures, and "Opening and window sounds". The pictures of the openings are in `src/openings.jpg`, made with `tests/opening-pictures -- --tiles <file.png>`. The menu styles draw themselves and move under the mouse. By voice or typing, without a model:

| Say or type | What happens |
|---|---|
| "Change the opening to the rings", "use the threads opening" | Chooses one |
| "No opening", "no menu style" | Without |
| "Surprise me with openings", "a different menu style each time" | Another one each time, never the same twice in a row |
| "Next opening" | Chooses the one after the current one and plays it |
| "Play the opening", "play the rings opening" | Plays it now, without changing the choice |
| "Change the menu style to light line", "use the lightning menu style" | Chooses one |
| "Next menu style" | The one after it in the list, and the first after the last |
| "Turn off the opening sounds", "menu sounds on" | One switch for both |
| "What openings are there" | Lists them |

The choice is saved in `preferences.json` as `Opening`: `Start` (glass, deep, threads, eclipse, streams, voice, galaxies, rings, eye, mix or none), `Menu` (line, circle, weave, glitch, liquid, star, tiles, bolt, mix or none), `Sound` and `Last` (the one that played last). A name that no longer exists, such as storm or unfold, gives the normal one.

## Sound

All sounds are calculated, there are no files. The hearing part gets them like GODVIEW's own voice, so it can take them out of the microphone. Menu sounds stay silent while the microphone is open or an answer is read. During the start the sound uses Windows' normal speaker, because the chosen one is not known yet.

## Adding one

- An opening: a row in `Openings.All`, its threads in `place` in `Openings.hlsl` (or an own picture), its sounds in `OpeningScore.Own`. `Ready:false` keeps it out of every list.
- A menu style: a row in `Openings.Menus`, its look and light in `MenuDrawing.cs`, its sounds in `OpeningScore.Render`.

Finished shaders are kept in GODVIEW's folder under `Openings` and are made again when their source changes.

## Checked

- `dotnet run --project tests/openings` (any system): choices, wording, landing, side displays and sounds.
- `dotnet run --project tests/opening-pictures -- --save <folder>` (Windows, no graphics card needed): draws every opening, and the window and the bar in every style, and measures the pictures. `--stage` also plays openings on the real screen and looks for anything left behind. The workflow "Openings and menu styles" runs both on GitHub's Windows machines and keeps the pictures.
- `dotnet run --project tests/opening-pictures -- --only none --cost --save <folder>`: compares the light pictures with the full ones on three displays (2560x1440 and two of 1920x1080, 60 Hz), and draws the short version. Drawn on a processor, the light ones look the same and take 58 to 67% of the work, the short version about 10%. That includes work that a graphics card does much faster, and at 144 Hz the difference is twice as large. The share on a real card has not been measured.
- Every shader was compiled with Microsoft's own compiler (d3dcompiler_47).
- The whole program ran under Wine: in each style the window grew from the bar, shrank to it, was hidden and opened from the corner, and the bar was shown and hidden. The box could be clicked and had the keyboard right after the call. 120 rounds of 4 to 11 quick changes, 0 to 210 ms apart, always ended whole and in the right place. The eye played to its end there and its spark landed on the Jellyfish, in its colors. Wine has no DirectComposition, so for that run only, the window of the opening was connected in another way.
- Under Wine the old content sometimes shows for one picture at the new place before the window opens or shrinks, because Windows moves a window before it is painted again. On Windows the window is now out of sight (DWM cloak) for those one or two pictures. `--stage` grows and shrinks a stand-in window with and without that and counts the pictures with old content at the new place. Wine has no cloak, so it only shows on Windows.
- Not run on Windows: the glass's copy of real, HDR or protected screens, battery, DirectComposition itself, clicks through the picture while it flies, real speed, three real displays, sound from a speaker, and voice.

## To try on Windows

1. Start GODVIEW with all displays on. The picture must run on across the edges and end exactly on the small bar.
2. Start again and click after one second, then again after four seconds. The click must not reach anything behind the picture.
3. Open a full-screen game or video and start GODVIEW. Nothing may play.
4. Say "change the opening to the rings" and "play the opening". The microphone must not hear the sound as words.
5. Open and close the window in each style, also quickly several times, and type at once. It must react as fast as before, and nothing may flash at the wrong place.
6. Choose "Different each time" for both and restart twice.
7. Turn off animation effects in Windows and start again. Nothing may play, and the menu opens without light.
8. Choose The glass with a different window on each display. At the start and the end nothing may jump, and an HDR display must give The threads.
9. Unplug a laptop and start GODVIEW. Nothing may play.
