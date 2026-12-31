# Watch for something

"Tell me when the download is done", "when Smith answers, show me", "when the render finishes, open the folder". "Stop watching" ends it, "what are you watching?" lists it.

It works only while "Watch for something" is on (a checkbox in Settings, below “Keep timers and reminders after a restart”). When it is off, a clear request is answered with where to turn it on, and nothing else reacts. While other sound plays, a watch begins only with a click on "Start watching". "Stop", "wait", "never mind" and "stop watching" end it, after an open question got its answer.

## What it looks at
- A download: names, sizes and file numbers directly in the Downloads folder. No file is opened for reading.
- An answer: the newest rows of the message list in one window, and the number in its title. Words become salted numbers at once. Nothing it sees is stored, logged, said or sent to a model.
- A render or another progress: one progress bar in one window, its title, and short labels such as "Render complete".

It never looks at private browser windows, protected or administrator apps, or sign-in and payment pages.

- A price or another number ("tell me when the price drops below 50 dollars"): the texts in sight in the window in front, to find that one number again. Only the number is kept, in memory, and it is said when it changed. The one under the mouse is meant first, then the one beside its own word, then the clearly biggest price. If two could be meant, it asks for the mouse and doesn't watch.
- "Tell me when it's finished": whatever shows in the window in front that it is working (a bar, "Rendering… 45%", "2 minutes left", a button "Stop generating"), otherwise a running download.
- "Tell me when somebody writes": the chat in front, if there is one, and the number of new messages in the titles of the other open windows.

These three only tell. "When the price drops, buy it" is refused. They never reload a page, and they say so.

## The sign
Every watch is a row in the small list at the bottom right, with what is watched, the time left and a cross. Without that list in sight there is no look. A running task hides it for a moment, and the watch rests with it. A watch ends after one hour, or after the time that was said, four hours at most. That time is kept by the time of day and by the computer's own count, so a clock that is set back makes no watch longer, and a look that hangs doesn't hold up the end. Five run at once at most.

## What counts as proof
- Download: the file got its real name and its size stays the same. A part file that disappears "stopped before it was done".
- Answer: new rows after the old ones, or a higher number in the title. If no row carries the name, it says "Something new arrived".
- Progress: the bar is at its end in three looks, or a word such as "Done" is new. While the window says that more follows ("File 1 of 3"), a full bar proves nothing. A full bar that is then gone in two looks counts as done. A bar that only disappears is told as "I didn't see it reach the end", and nothing is opened.

## What it may do
Tell, bring the watched window forward, or open a folder, file, app or site by the existing fixed rules. Never a program that was downloaded. Any other ending is refused. Showing and opening wait until mouse and keyboard were still for two seconds, for five minutes at most. If Windows doesn't let the app hand over the keyboard, the window is only laid above the others, and what the person types stays where it was. With automatic actions off it asks first.

## Limits
- A page that doesn't change by itself shows no new price until somebody reloads it.
- When a sign such as "Rendering…" only disappears, it says that the work has most likely finished, not that it has.
- A program that shows no number of new messages in its title, and a chat in a tab that isn't in front, can't tell that somebody wrote. Windows' own notifications aren't read.
- Numbers that are only painted, such as in most games, can't be read.
- Downloads can't be told apart by name. If several run, it waits for all of them. Only the Downloads folder counts.
- Not every chat app gives Windows a readable message list. On another tab, or minimized, only the title helps.
- A message that arrives in the same seconds in which the person uses that chat can be missed.
- A bar that stays at its end between two parts of a job can be told too early, unless the window says that more parts follow.
- The folder of a render is that of the newest new picture, video or sound in the person's own folders. If there is none, nothing opens.

## Automatic checks
- `dotnet run --project tests/watch-for -c Release`: the rules.
- `dotnet run --project tests/watch-for-turn -c Release`: the real `WatchForTurn.cs` with stand-ins for Windows and the windows around it.
- `tests/watch-for-windows`: parts 16 to 19 are the prices, "it" and "somebody writes" and have not run on Windows yet. Before them 13 parts with a made-up download, chat page and progress window. It runs on a hosted Windows desktop from the branch `windows-tests/watch-for`.

`WatchForEyes.cs` and `SteadyClock.cs` need Windows. Here they only build.

## On real Windows
These runs were of the joined version for the third series. This version for main has the same rules, eyes and trial. New here is the checkbox. The refusals, file numbers and folder windows are those of the taught jobs and of File Explorer again.

Hosted Windows (10.0.26100), the real app with real windows, once in an ordinary account that signs in by itself (OwnSession, 1600 x 900) and once in the runner's account (ThisAccount, 1024 x 768). ThisAccount switches off one protection in the test build: the check for administrator programs. OwnSession changes no protection. All windows, files and messages were made up.

| Run | OwnSession | ThisAccount |
| --- | --- | --- |
| 52825660474 | 73 passed, 8 failed | 73 passed, 8 failed |
| 52828207436 | 77 passed, 4 failed | 80 passed, 1 failed |
| 52831695698 | 81 passed, 0 failed | 81 passed, 0 failed |

What the failures were:
- A browser that nobody had asked anything yet gave no address at the first question, so the chat was refused. It is asked again for up to two seconds, and refused as before when no address comes.
- Windows didn't let the app bring the chat to the front. It is now laid above the other windows, and the keyboard stays where it was. The folder of a render was most likely open behind the others for the same reason. The app now looks for the folder's window before it says that it is there. The trial therefore checks what is in sight, no longer which window has the keyboard.
- Twice a watch of one minute was still there after 75 seconds. The usual window timer had stopped coming. In the last run it did so again in ThisAccount: 3 ticks in 62 seconds, while the window's thread was never away for more than 47 ms. The watch has a clock of its own now and ended on time beside it. Why the usual timer stops is not known.
- Once the keyboard check began while a closed window was still handing the keyboard on. The trial now waits until that is over.

Times in the last run: a finished download was told after 2.4 to 4.4 seconds, a full bar after 8.9, a closed window after 3.9, the end of one minute after 59.9. An answer in a chat that another window covers was named in ThisAccount. In OwnSession it was noticed only by the number in the title, as "Something new arrived".

Not tried on Windows: a real chat app or a real render program, the click that is needed over other sound, automatic actions switched off, a clock that is set back, and a look that hangs. The rules for these have automatic checks only.
