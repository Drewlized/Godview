# Teaching by drawing

Ask GODVIEW to draw over the current window, for example “circle the export
button”, “draw an arrow from the inbox to the archive folder” or “show me how to
export this with arrows”. The model can place up to five marks at once: circles,
boxes, underlines, arrows, lines, freehand curves and text. Several marks are
numbered in order. “Also circle …” adds to a drawing, up to twelve marks.

- Say “clear the drawings” or “stop drawing” to remove them. They also go away after ten
  minutes, or when the window moves, closes, changes its title or display, or a
  marked control moves. They hide while another app is in front.
- Marks attach to inspected controls when possible. Otherwise they use a point in
  the picture. A mark with an unknown control or bad point is dropped, and
  GODVIEW says how many it could place.
- If the app under a drawing fails or stops answering, the drawing is removed. A
  UI Automation timeout no longer reaches the timer handler, where it would have
  closed GODVIEW. This was found by reading and has not been reproduced.
- “Delete the lines” and “remove the boxes” are left to the app in front.
- Drawing sends no input. The overlay is click-through, never takes focus and is
  left out of captures. After showing it, GODVIEW checks that Windows does not
  find the overlay at 25 points, and closes it if it does.
- Drawings do not count as covering a window when GODVIEW takes a picture of it.
- The picture and controls go to the selected model like any other screen
  question. Nothing is saved.
- “Underline the title”, “draw a circle in Paint” and similar requests still
  belong to the app. Existing arrows and set phrases are unchanged.

## Checks

On Linux with .NET SDK 10.0.116:

- `dotnet run --project tests/teach-drawing -c Release` passed 567 checks of the
  requests, the model’s reply format and 60 layouts at three scales, including
  a display left of the main one and a maximized window.
- `dotnet run --project tests/guide-match -c Release` passed.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`
  had no warnings or errors.

Not run: the application, `tests/Offline.ps1`, a real model or any Windows
overlay. Click-through, focus and capture exclusion were compiled and read only.
How accurately the local models place marks is not known.

On Windows, draw over a button and click it through the drawing. Drag, scroll and
type under a drawing. Repeat on a second display with another scale. Then scroll
the page, switch apps and return. P1-02 remains open. If a page has no inspected
controls, scrolling it is not detected and the drawing must be cleared by voice.
