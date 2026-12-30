# Watch for something

"Tell me when the download is done", "when Smith answers, show me", "when the render finishes, open the folder". "Stop watching" ends it, "what are you watching?" lists it.

It works only while "Watch for something" is on (Settings, More). When it is off, a clear request is answered with where to turn it on, and nothing else reacts. While other sound plays, a watch begins only with a click on "Start watching". "Stop", "wait", "never mind" and "stop watching" end it, after an open question got its answer.

## What it looks at
- A download: names, sizes and file numbers directly in the Downloads folder. No file is opened for reading.
- An answer: the newest rows of the message list in one window, and the number in its title. Words become salted numbers at once. Nothing it sees is stored, logged, said or sent to a model.
- A render or another progress: one progress bar in one window, its title, and short labels such as "Render complete".

It never looks at private browser windows, protected or administrator apps, or sign-in and payment pages.

## The sign
Every watch is a row in the small list at the bottom right, with what is watched, the time left and a cross. Without that list in sight there is no look. A running task hides it for a moment, and the watch rests with it. A watch ends after one hour, or after the time that was said, four hours at most. That time is kept by the time of day and by the computer's own count, so a clock that is set back makes no watch longer, and a look that hangs doesn't hold up the end. Five run at once at most.

## What counts as proof
- Download: the file got its real name and its size stays the same. A part file that disappears "stopped before it was done".
- Answer: new rows after the old ones, or a higher number in the title. If no row carries the name, it says "Something new arrived".
- Progress: the bar is at its end in three looks, or a word such as "Done" is new. While the window says that more follows ("File 1 of 3"), a full bar proves nothing. A full bar that is then gone in two looks counts as done. A bar that only disappears is told as "I didn't see it reach the end", and nothing is opened.

## What it may do
Tell, bring the watched window forward, or open a folder, file, app or site by the existing fixed rules. Never a program that was downloaded. Any other ending is refused. Showing and opening wait until mouse and keyboard were still for two seconds, for five minutes at most. If Windows doesn't let the app hand over the keyboard, the window is only laid above the others, and what the person types stays where it was. With automatic actions off it asks first.

## Limits
- Downloads can't be told apart by name. If several run, it waits for all of them. Only the Downloads folder counts.
- Not every chat app gives Windows a readable message list. On another tab, or minimized, only the title helps.
- A message that arrives in the same seconds in which the person uses that chat can be missed.
- A bar that stays at its end between two parts of a job can be told too early, unless the window says that more parts follow.
- The folder of a render is that of the newest new picture, video or sound in the person's own folders. If there is none, nothing opens.

## Automatic checks
- `dotnet run --project tests/watch-for -c Release`: the rules.
- `dotnet run --project tests/watch-for-turn -c Release`: the real `WatchForTurn.cs` with stand-ins for Windows and the windows around it.
- `tests/watch-for-windows`: 13 parts with a made-up download, chat page and progress window. It runs on a hosted Windows desktop from the branch `windows-tests/watch-for`.

`WatchForEyes.cs` needs Windows. It only builds here. No result on Windows is recorded yet.
