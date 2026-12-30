# Show me once

"Watch me do this", then the job, then "done" and a name. Later "do my report job" repeats it.

## What is kept
- For each step: the app, the kind of control, its name, its id and the named group around it. No positions, pictures or keys.
- Of a web page: the address without its query. Sign-in, payment and account pages count as private.
- Typed words stay in memory until the person says "keep them". By default they are dropped and asked for each time.
- One file, `shown-jobs.bin`, encrypted for this Windows user. Logs get only step numbers and how a run ended.

## What is never kept
Passwords, codes, payment details, private browser windows, protected apps, and anything while the sign says "Not looking". Such a part becomes one step that the person does. Only Enter and nine Ctrl shortcuts are sampled, and letters only while Ctrl is down.

## Repeating
- A control must match by role and name, on the same site, and be the only match. In another group than the one that was shown, it asks first. If not, the job stops and says what is missing.
- Sending, deleting and other lasting steps ask every time. A yes covers one step. Paying is always left to the person.
- Mouse or keyboard use by the person, "stop" and Esc end it at once. A step that may already have been done is never repeated unless the person says "try again".

## Automatic checks
- `dotnet run --project tests/show-once -c Release`: 1,881 checks of the rules, the recorder (with 400 random jobs), the file and the player.
- `dotnet run --project tests/show-once-turn -c Release`: 113 checks of the real `JobTurn.cs` with stand-ins for the windows around it.

`JobEyes.cs`, `JobWatch.cs`, `JobHands.cs` and `JobWindows.cs` need Windows. They only build here. No result on a PC is recorded yet.
