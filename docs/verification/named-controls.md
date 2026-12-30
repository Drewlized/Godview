# Named controls on unfamiliar windows

Windows 11 build 26300, .NET SDK 10.0.405, win-x64, 2026-12-30.
Before: `0bc1931`. The same 100 trials ran before and after the change.

`tests/Grounding.ps1` opens synthetic WinForms and WPF windows on a private
desktop. The trial table fixes the expected receiver, or a decline, before the
run. The target process reports what it received. No model was used.

| Outcome | Before | After |
|---|---|---|
| Right | 59 | 96 |
| Wrong click | 8 | 2 |
| Miss, left to the planner | 26 | 1 |
| Needless refusal | 6 | 1 |
| Raw provider error, no click | 1 | 0 |

Nine field trials stop at the chosen control, because focus needs a foreground
window. The fixture then names the field at that place.

## Still open

- Two wrong clicks: a plain WPF Border over a button has no automation element.
  WPF reports the button at that point, so the cover is invisible to this check.
- "Don't keep" is not clicked by name. A negation in a request always stops.
- A WinForms grid cell offers no selection to automation. The request is refused.

## Supporting checks

- `CardLabels` missed a length printed inside a link when only the raw view held
  it (-1 before, 195 seconds after). The link was synthetic, not Chromium.
- Screen capture was refused for any overlap. It now allows covers up to a
  quarter of the area, blacks them out, and requires them to stay unchanged.
  Window detection and masking were tested. A real screen copy was not.

## Not proven

Real pointer and foreground behavior, window pictures, browsers, mixed display
scaling, a planner's choices, and typing into the chosen field. The trials were
used to develop the change, so they do not estimate success on other apps.
