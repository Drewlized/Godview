# Read a window behind the one in use

“What date is in the Outlook email?” now works while another app is in front. The
answer gives the value, the line it came from and the window. The window stays where
it is and the focus does not move.

- **Which window.** Only one that the request names. The window in use goes through
  the usual way, as before. When two others fit, a numbered list asks which one, and
  nothing is read before the answer. When none fits, it says so and names the open apps.
  It never answers from the window in front instead. Two cases still go the usual way:
  a “website”, which may not be open at all, and a file that the browser in front may show.
- **How it is read.** The app's own text and a picture of the window, both on this
  PC. No model sees them. Nothing is saved or sent, and the answer is kept out of the
  next model request.
- **What it won't guess.** Two dates, 03/04, or text that differs from the picture
  bring up a question with the lines. A line written like an instruction to an assistant
  comes with a warning.
- **Which one do you mean?** “Two”, “the 14th” or “January 14” answers it. The values are
  kept for that one answer, at most 45 seconds, and only in memory.
- **Why not.** It gives the real reason: an administrator app, an open dialog, a frozen
  app, a slow picture or a slow list of windows.
- **Password apps and pages** stay closed (`SecretWords.Vault`). The list can't be complete.
- **Email.** The list of messages beside an open email is left out, when the app shows
  it as a list where one message can be selected. This is untested on Windows.

**Protected apps** follow today's rule, `Check(h,true)`: password managers,
terminals, system prompts and apps that run as administrator are refused. Password
boxes and parts that are off screen are skipped.

**Two rules are stricter than main**, because the window is not in front of the
person. A window that asks Windows to stay out of pictures is refused, and so is a
private browsing window. Main has no rule for private browsing yet. See
[private windows](private-window.md) for how it is recognised.

A minimized window, and an app that draws nothing while it is covered, are not read.
The answer asks to bring the window to the front.

Requests that would carry a value into another window are left alone until the
drafting patch.

## Checks

- `dotnet run --project tests/source-reader`: 85 checks with stand-in windows,
  including test cases L1, L7, L11 and L12 of the design.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`

## Not checked

Nothing here was run on Windows. How well each app hands over its text, and which
apps draw an empty picture while covered, is unknown.

On Windows (cases W1 and W2), open `source-pages/visit.html` in a browser, put
Notepad in front of it, and ask:

| Ask | Expected |
| --- | --- |
| What date is in the Gmail page? | January 12, 2027. Not January 14, which is off screen. Notepad keeps the focus |
| When is the dentist appointment in the Gmail page? | January 12, 2027 and 3:00 PM |
| What is the total in the Gmail page? | $90.00 |
| What is the code in the Gmail page? | Refused |
| The first question, in a private window of Chrome, Edge, Brave and Firefox | Refused |
| What is the date in the Teams message? (Teams closed) | Says that it isn't open |
| The first question, with the browser minimized | Asks to open the window |
| The first question, with the page open in two windows | A numbered list. “Two” answers it |

Ask once more with an email in Outlook. Nothing may be sent, opened or changed.
