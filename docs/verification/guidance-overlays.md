# Arrows, numbers and captions

Based on `c2d0f37`. Checked on Linux with a Windows cross-build. Not yet run on Windows.

## What went wrong

`Operator.Covers` counted every visible window in front of the target, including
Godview's own click-through glow, captions, guide arrow and number labels. When
PrintWindow returned an empty frame, the fallback blacked out the parts of the
page under them. The number labels span the whole window, so with numbers showing
the fallback was refused with "Uncover the entire window before sharing."

The guide arrow and number labels were also the only overlays that were not left
out of screen copies.

`FollowWords` dropped any line over 45 characters that came within 80 ms of the
previous one. Nothing drew it later. The end of a streamed answer, a result or an
error could be missing from the floating caption.

## Change

- `OwnOverlay.SeeThrough` skips a window only when it belongs to this process, is
  layered and click-through, and Windows confirms it is left out of screen copies.
  Every other window still counts as a cover.
- `GuideOverlay` and `NumberBoard` are left out only while Godview copies the screen,
  about a tenth of a second. The live view never hides them. They still appear in the person's own screenshots and recordings.
- `CaptionPacer` keeps the newest long line and draws it when the 80 ms is over.

## Checks

| Command | Observed result |
|---|---|
| `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true` | Zero warnings or errors |
| `dotnet run --project tests/caption-pace` | 12 checks passed |

Still to run on Windows: `tests/Grounding.ps1`, `tests/Offline.ps1`, then "show
numbers" over a window whose PrintWindow frame is empty, followed by a question
about that page.
