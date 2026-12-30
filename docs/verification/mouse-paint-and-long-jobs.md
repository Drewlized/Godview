# Long jobs, the mouse and Paint

## What changed

**Jobs.** A job used to end at eight steps. It now goes on while its steps visibly change something
(`src/LongTask.cs`). It ends by itself:

| When | Limit |
| --- | --- |
| Steps | 40 |
| Working time, without waiting for approval | 10 minutes |
| Steps in a row with no visible result | 3 |
| Back at the same screen, about to do the same thing | at once |
| Past eight steps | at least half of the last eight changed something |

Typing, Enter and every button except Next, Previous, Show more and Zoom still never run twice in a
row. Before a long job says it is done, the whole request is checked once more against the window.
If that stays in doubt, it says so. Approvals are the same as before.

**Mouse.** "Double-click report", "right-click this" and "drag photo to Trip" (`src/MouseWords.cs`,
`src/MouseActions.cs`, `src/MouseGesture.cs`). These borrow the real mouse and put it back. One guard
owns the button. It lets go at the end, on stop, when the person moves the mouse or presses anything,
when another window comes forward, when a program hangs, and when Godview closes or fails.
An unfinished drag is let go where it began.

| Step | Runs at once | Asks for a click | Never |
| --- | --- | --- | --- |
| Double-click | A named folder, or a file that only shows something | Anything that may start a program, or whose kind isn't clear | A button |
| Right-click | A named item, or the one pointed at | An item that wasn't named | |
| Drag | Both names are clear | The place is a bin, sent, shared or similar, two places have that name, or the item wasn't named | A place that the person didn't name |

**Paint.** "Draw a red star in Paint" (`src/PaintSketch.cs`, `src/PaintDraw.cs`). 27 shapes are built in.
The local model plans anything else, and every number is checked. It draws on a new canvas. The open
picture is used only after "here" or "in this picture", and then only its empty white part. The first
line is checked before the second one starts. Nothing is saved. The blue circle and the other shapes
that `PaintGoal` knows keep their own way.

## Checked without Windows

- `dotnet run --project tests/long-task`: whole jobs against a made-up window.
- `dotnet run --project tests/mouse-actions`: every gesture against a made-up mouse. Six kinds of
  interruption are tried at every single moment of a drag.
- `dotnet run --project tests/paint-sketch`: words, shapes, placement and bad plans.
- `tests/skydive-behaviors`: the built app's own words and rules.

None of these touch a real mouse, a real window or Paint.

## Still to run on Windows

Use a test folder. For each stop check, look at the mouse button afterwards: moving the mouse must not
drag or select anything.

1. In File Explorer, with a folder Trip and files a.txt and b.txt: "drag a.txt to Trip". It moves, and the mouse is back where it was.
2. The same in the details view and with large icons.
3. "Drag b.txt to Trip". Say "stop" on the way. The file stays where it was.
4. Again, and move the mouse on the way. Again, and press Esc. Again, and press Win+L. The file stays, and the button is up after unlocking.
5. "Drag b.txt to the Recycle Bin", with the bin visible in the window. It asks for a click first.
6. "Double-click Trip" opens it at once. "Double-click setup.exe" asks for a click.
7. "Right-click a.txt". The menu stays open and its entries are listed in the next step. Check Windows 11's short menu, "Show more options", Chrome and Notepad.
8. Point at a file and say "double-click this" and "right-click this".
9. Repeat 1 on a second display with another scale, on a display left of the main one, and with the mouse buttons swapped.
10. A job of about 15 steps, such as opening ten items of a list one by one. The step count shows, and "stop" ends it at once.
11. A job that can't work, such as pressing a button that does nothing. It ends after three steps.
12. "Open Paint and draw a red star", "draw a house and a tree in Paint", "draw a dragon in Paint". Note whether the color was found.
13. With a picture of your own open in Paint: "draw a heart in this picture" and, pointing at an empty spot, "draw a star here". Nothing that was there changes. Then choose the fill tool first and repeat.
14. Move the mouse in the middle of a drawing. It stops, and the line ends there.
