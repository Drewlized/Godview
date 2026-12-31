# All-day test

Runs a made-up day through Godview over and over, and watches whether the program grows or gets slower. The idle time between requests is left out, so half an hour holds the work of a long day.

## How to run

On GitHub's Windows computers: push to `windows-tests/all-day`. Two computers run at once. One tests voice, the other tests windows, clicks, timers, settings and lost engines. The branch also needs `tests/windows-trial/AsUser.ps1` from `windows-tests/series-1`, because Godview refuses to run as administrator.

`AllDay.ps1` takes:

- `-Minutes`: how long the day runs, 40 if you leave it out. It needs about 1,300 rounds for a verdict.
- `-Seed`: another number gives another order of the same work.
- `-Part`: 1 is voice, 2 is work with windows, 0 is both.
- `-Shown`: use the normal desktop instead of a hidden one. Clicks may need this.

On Linux, without Windows parts:

    dotnet run -c Release --project tests/all-day/verdict            # the rules of the verdict
    dotnet run -c Release --project tests/all-day/brain-day 3000 1   # 3,000 requests through the real Brain.cs, under a minute
    dotnet run -c Release --project tests/all-day/patch              # do the replacements still fit the app?

Add `plant handles`, `plant memory`, `plant threads` or `plant slowdown` to the second one to see a leak being found.

## What the numbers mean

A `SAMPLE` line comes after every 50 rounds, once everything is quiet and unused memory is collected.

- `heap`: memory held by the program's own objects, in MB.
- `private`: all memory that only this program uses, in MB. On Linux this is the part in real memory.
- `handles`: open files, connections, events and other things Windows lends out.
- `threads`: pieces of work that can run at the same time.
- `gdi`, `user`: drawings, fonts, windows and menus. Windows stops a program at 10,000 of each.
- `children`: programs it started that are still open. The normal number is 2, the made-up engine and the test window. On Linux it is 1.
- `typed-question 105/140`: half of the answers came within 105 ms, 95% within 140 ms. The engine is made up, so this is Godview's own share of the time.
- `yardstick`: a fixed piece of work. When it gets slower, the computer got slower, and the verdict allows for that.

Other lines:

- `WRONG`: a request that did not do what it should, with Godview's last steps. All words in it are made up.
- `KIND`: how often each kind of request worked, and how long a round took.
- `OK`, `FAIL`, `SHORT`: the verdict for one number. `SHORT` means too little was measured to judge it.

The program ends with 0 for passed, 1 for failed, 2 for not enough measured and 3 when the app got stuck or closed early.

## How it judges

- The first fifth of the run is ignored. Caches fill then.
- Growth fails when it is above the limit for 1,000 rounds and also goes on through the whole run. One step up, noise, or going up and down does not fail.
- Answers fail when the last third is clearly slower than the first third.
- The limits for the Windows app are at the top of `AllDay.cs`. They are guesses until a few real runs show what is normal.

## What is made up

The microphone, the hearing models, the engine and its model files are stand-ins. Sound runs eight times faster than real time. Opening apps and changing the volume are only written down, not done. The settings go to a temporary folder. No online model is used. Some waits are shorter, and the clock of the graphics pause is moved ahead. `patch/Program.cs` lists every change. It stops when one no longer fits the app.

Clicks and window reading use a real test window. Everything else is the real app.

## What it cannot show

- A real graphics card, its driver and its memory.
- A real microphone, speaker or headset, and Windows' own sound parts.
- Real models: their memory, speed and mistakes.
- Spoken answers. Godview stays silent here.
- Sleep and wake, a locked screen, changed displays or a new user session.
- 24 real hours. Anything that grows with time instead of work can be missed.
- Browsers, web pages and reading text from pictures.
