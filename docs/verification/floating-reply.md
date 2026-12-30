# Floating reply

GODVIEW's answer writes itself beside a small circle, on the display being used or on one the person names. It does so with the small bar and with the open window. The open window also keeps the full text, and an approval is only shown there. Words the window opens over are taken away.

Settings has two looks and a speed slider from a quarter to double speed. **Trail** is the default: dark letters with a light edge and no background. **Ink** has white letters on solid black that is only as big as the words need. Its circle runs beside the words, and when the writing ends it slides out, swings once and closes.

## What it does

- The circle glides from the small bar or its last place, and the text fades in behind it. The circle rests, shrinks away, and the text is wiped after there was time to read it.
- "Go to monitor 1" keeps answers there until "come back". "Go to monitor 1 and show me what this is" counts for that one answer. When no single display fits, GODVIEW asks and lists each number with its place. The answer can be "2" or "the left one", within 45 seconds.
- After "what is this" with the pointer on something, a ring marks the spot and an arrow leads to it. They are drawn only while that window is there, and removed when it scrolls, moves or closes. After "where is the Export button", the reply sits beside the marked control.
- "Stop", an interruption or a new request ends the writing at once and fades it in 0.1 seconds.
- With the pointer on the text it stays up, and an X appears. The X is the only part that takes a click. It is hidden while GODVIEW works.
- With Windows' animation effects off, the text appears and leaves without movement.

## Changing it by voice or typing

| Say or type | What happens |
|---|---|
| "Make it bigger", "smaller", "normal size" | Five sizes. When it doesn't fit, it takes the biggest that does and says so |
| "Change the style", "use Ink" | Switches between Trail and Ink |
| "Make it red", "change the color of the text" | Twelve colors. Without a color it asks which one |
| "Move it there", "to the top left", "to the other screen" | "There" is the mouse pointer. Only this answer moves |
| "Write faster", "write slower" | The same speed as the slider |
| "Take it away" | Wipes it |

Size, style, color and speed are remembered. "It", "that" and "the text" mean the answer only while one is showing or was in the last 30 seconds. After GODVIEW opened or clicked something in that turn, "it" means the app again. "Your text" always means the answer. No model is used for this.

## Everything else

Reviews and questions keep their card. Nothing here approves, sends or clicks anything.

Trail has no background, so it looks for a calm place. For that, one small gray picture of the display is taken for each reply. It stays in memory for that one choice and is never saved or sent. Private windows are never covered.

Nothing is drawn, and no timer, picture or window is active, while no reply is showing.

## Where to change it

Every speed, size, color and fade time is in `src/ReplyStyle.cs`.

`Desktop.ReplyPrivate` in `src/ReplyTurn.cs` is the only place that decides whether a window is private. It reads the title and the answer of the shared check for private windows, which is asked once for each browser window in the background. Until that check answers, or when it is unsure, only the title counts, because otherwise no reply could stand over a normal Chrome window.

If no place is free of private windows, protected apps and full-screen games, the reply uses the earlier caption or card. The same happens when Windows does not confirm that the reply is left out of screen pictures and lets clicks through.

## Checked

- `dotnet run --project tests/floating-reply`: movement, line breaks, placement, wording and display choice.
- The real drawing and window code ran under Wine: glide, growing text, repeated text, changed text, the X, and stopping. Wine does not report whether a window is left out of screen pictures, so that check was replaced there.
- Not run on Windows. The connection to voice, streamed answers, two real displays and the ring have only been compiled.

## To try on Windows

1. Ask a short question by voice. The text follows the circle, and a click on the text reaches the window under it.
2. Ask for something long. Interrupt halfway by speaking, then ask again and say "stop".
3. Say "go to monitor 2", ask something, then "come back". Repeat with two scale settings.
4. Say "show me what this is over there" and answer "the left one".
5. Point at a button and ask "what is this". Scroll. The ring and arrow must go.
6. Switch between Trail and Ink in Settings and move the speed slider. A sample appears each time. Restart and check that both were kept.
7. Read a Trail reply over a photo, a white page and a dark page.
8. Ask for a screen description while a reply is up. The reply must not be mentioned.
9. Put a private window or a full-screen game on the named display. The reply must not cover it.
10. Turn off animation effects in Windows and ask again.
11. Say "make it bigger" twice, "make it red", "move it there" and "move it to the other screen" while a reply is up. Then ask something new: size and color stay, the place does not.
12. With no reply showing, say "make it bigger" in Word. GODVIEW must treat it as a normal request.
13. Open the big window and ask by typing and by voice. The answer writes itself beside the window and stands in it too. Open the window while an answer is being written: the words stay, unless the window covers them.
