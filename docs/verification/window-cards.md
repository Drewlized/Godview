# Window cards and the numbered choice

A window card records which window is meant: its handle, process, process start
time, class, app, title and display. Windows reuses handles and process IDs, so a
window counts as the same one only when all of them match. When the start time
can't be read, it never counts as the same.

**When a title fits several windows.** “Switch to Outlook” with two Outlook windows
used to stop with “Choose a single open window by title”. It now lists up to six,
with app, title and display, and asks which one. “Two”, “the second one”, “the
Gmail one” or “none” answers it. Any other request drops the list, and so do Stop
and 45 seconds. The window is checked again right before the switch. In ask mode
the switch still needs a yes.

The answer covers the switch only. A longer request does not go on by itself: the
reply says to ask for the rest.

**What counts as a match.** A site or file name has to fill its own part of the title,
as in “Trip - Gmail - Google Chrome”. “How to clear your inbox fast” is no email, and
Outlook's calendar is no email either. When one ordinary word in the title of a web page
is all that fits, it asks “Do you mean this one?”, and “yes” answers.

**Codes in titles.** “482913 is your code” is often the title of an email. The digits
are left out of every list and answer (`SecretWords`).

**Answers.** A misheard “to” counts as two. “The bottom one”, “the left one” and “the
Gmail page” work too. “Both” asks for one number and keeps the list.

**A new unread count** doesn't make it another window. A number in a file name does.

**Titles are untrusted.** They are compared with the person's words, shown on one
line in quotes, and kept out of the next model request. The model never picks.

## Checks

- `dotnet run --project tests/window-cards`: 107 checks with stand-in windows.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`

## Not checked

Nothing here was run on Windows. There, open two Notepad windows with titles that
share a word, say “switch to” and that word, then “two”. Repeat, and close window
two before answering: it must say that the window changed or closed.
