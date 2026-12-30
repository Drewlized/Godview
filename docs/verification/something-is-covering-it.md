# "Something is covering it" when nothing is

Reported by the person on Chrome with nothing visibly on top.

| Cause | Evidence | Result |
|---|---|---|
| Godview's own bar or panel was counted. Marking a control checked with it still on top, and it came back after 4 seconds while a slow page was being read | `tests/Obstruction.ps1`, "own bar over the control reproduces the refusal" | Fixed. It steps aside for each check and returns by itself |
| A see-through page layer over a thumbnail | `tests/HitTest.ps1`, "Layered video", refused 12 of 12 times in Chrome with an empty profile | Open. A layer can also be a real pop-up, so it needs its own rule |
| An invisible click-through overlay from another program stopped a window picture | "an invisible overlay does not stop a picture" | Fixed for windows with zero opacity |
| Browsers may guess their first answer | Not reproduced: 0 of 264 reads of ordinary links and buttons were wrong | Read up to 3 times anyway. A real cover is still refused |
| A link over two lines was checked in the middle of its box | Code reading | Uses the clickable point |

A refusal now names the program in front, never its window title. When no other window
is there, it says that something on the page is in the way. "Hidden video", which has
a real notice over it, is still refused every time.

Both tests use a private desktop. Not measured: the person's own pages.
