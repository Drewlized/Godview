# Thinking ahead (off unless ORBIT_THINK_AHEAD=1)

While the person still speaks, GODVIEW already prepares what the request will need, so that less is left to do after the last word.

- **While speaking** (`ThinkAhead.Read`): the controls of the window in front are read beside the requests (`Desktop.LookAhead`). The model on this PC reads the first part of that list and, from three words on, the rules of the planner with the newest picture of the window. It answers nothing yet.
- **At the pause** (`ThinkAhead.Ask`): when the careful reader has the sentence, the model gets the questions that the request is about to ask, in the same order: the form for everyday kinds, the search for the right control, the comparison of names, the next step with its picture.
- **What a request gets** (`AheadAnswers`): an answer only when it asks the very same question, byte for byte: the same words, controls and picture. So it is the answer it would have got, only sooner. Everything else goes to the model as always. Pressing, checking and asking for a yes are unchanged.
- **Nothing is done ahead**: this part has no way to press, open or type. (Opening an app early, `EarlyLaunch`, is older and unchanged.)
- **Thrown away**: when the person speaks on, when the final words are others, on "stop" (also in the quick reading), "look away", standby, the microphone off, a finished request. The model is told to stop at once. The engine may still finish the piece it is reading.
- **A request comes first**: thinking ahead waits while a request uses the model. A request with another question ends it, and after three times it gives up. When a request already asked the same itself, thinking ahead stops.
- **Never read ahead**: private browser windows, windows with a password box or a box named like one, windows that give no clear answer, protected apps. Asked before and after the look, and again before and after the picture. No window, no full-screen program, game or presentation, no battery, no Gaming profile, no voice profile (it needs the whole sentence first).
- **The graphics card**: with another program at 35% or more, or when Windows doesn't say, nothing is prepared. While a video plays or records, only the short questions at the pause.
- **Kept**: at most 24 short answers for 30 seconds, under a SHA-256 of the question. The picture is in memory only while it is sent to the model on this PC.
- **Only for** plain requests about the window in front, in English, with a model that is loaded and on the card (2B, 4B, 8B). Talk, questions, several steps, dragging, typing and what is done without the model are left out.

## Checked
`dotnet run --project tests/think-ahead` (Linux, made-up window and model): 51 checks, among them "stop" at each of 12 points with nothing sent afterwards.

## What the trial on the PC has to check
Each prepared sentence writes one line with numbers only, "early thinking asked … used … saved … ms", to `voice-steps.log`.
1. Used is above 0 for "make this page dark" or "show the older releases" on a page without that name. If it stays 0, a request asks something slightly different and there is no gain.
2. The same twenty requests with and without the switch: the same button each time, and the time from the last word to the press.
3. "Make the page…" and then silence, or "…no, never mind": nothing is pressed.
4. A private window, a sign-in page and a password manager in front: no "early thinking" line.
5. "Stop" and "look away" in the middle of a sentence: the graphics card is quiet again within half a second.
6. A game in a window and a video: frames don't drop while somebody speaks.
7. The first ten minutes of ordinary talk in the room: how often it prepares something for nothing.
