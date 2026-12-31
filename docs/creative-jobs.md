# Whole jobs on a picture, a video or a Blender file

One sentence does one whole job on the file that is chosen in File Explorer.

| Program | Jobs |
|---|---|
| GIMP 3, Krita, Inkscape | remove an even background, crop to a square or 16:9, resize, rotate, flip, brighter, darker, contrast, black and white, blur, sharpen, title, save as PNG, JPG or WebP, SVG to PDF, SVG text to shapes |
| Shotcut's own tools | cut the start or end, keep a part, square, upright, remove or change the sound, speed, title, brightness, MP4, one picture, join two videos, or a Shotcut project |
| Blender | picture, turntable video, export to GLB, STL or OBJ, 3D title |

## Rules

- The original is only read. The result is a new file beside it. It is checked against the original before GODVIEW says it is done.
- The programs, their arguments and the scripts are fixed. Words from the request arrive as data. Nothing from a page or a file can become a command.
- The file must be on this PC. Scripts inside Blender files stay off, and a Blender file that links to another computer is not opened.
- When File Explorer is not in front, "this picture" can be anything, so today's route goes on. Only the 3D title needs no file. It goes to Pictures.
- When the wrong thing or nothing is chosen, GODVIEW says what to click. It never guesses a file.

## Where

`src/CreativePlan.cs` decides from the words and the chosen files. `src/CreativeTurn.cs` finds the chosen files and starts the job. `src/ImageJobs.cs`, `src/VideoJobs.cs` and `src/BlenderJobs.cs` do it.

`docs/video-edit.md` is about editing with pauses, captions, titles and music.

Tests: `tests/creative-turn` for the choice, `tests/creative-image` and `tests/creative-video` for the jobs. Each has a `Trial.ps1` for a throwaway Windows computer with the real programs.

Nothing is installed by itself. When a program is missing, GODVIEW says so in one sentence. `ORBIT_CREATIVE=0` switches all of it off.
