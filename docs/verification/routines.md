# Named routines

"When I say streaming time, open OBS and Discord, put OBS on the left screen, and set the volume to 30." GODVIEW repeats the list and saves it after one yes. Later the name alone runs it.

It is off until the person turns on "Routines with a name" in Settings, under More. Until then a sentence that makes a routine gets one line that says where the switch is, and nothing else reacts. It works while shown jobs are off, except for steps that are shown jobs.

## What a routine is
- A saved job whose steps are plain requests, up to 20. Each step must be one that a fixed rule already handles, or a job that was shown. A step that no rule knows is named and is not saved.
- It is kept in the same encrypted file as shown jobs, on this PC only, and listed in "My jobs".
- A name that already means something is refused, also when a routine is renamed by voice: answers ("one", "fine"), words that end something ("hold on", "enough"), requests and questions.
- No step can start a routine, this one or another. That is checked when it is made and again when it runs.
- "Don't save it", "scrap that", "not yet", "wait" and the like drop it. By voice, "no, set the volume to 20" changes the routine and is not carried out.
- It holds no permission. Each step goes through the normal way in, so closing, sending, deleting and other lasting steps ask every time.

## Running
- Only the name said or typed on its own starts it. The words then need to pass the same voice checks as any other request. While another app plays sound, every way to start it needs a click.
- Steps run in order. A question in a step waits for its answer, yes or no. When its time runs out, or it closes without an answer, the routine ends and says so.
- A step that fails is named at the end, and the others go on, except those that need what failed. Only answers that are known to mean success count as done. For any other answer it says that it couldn't confirm the step.
- "Stop", "cancel the routine", "stop" and its name, "wait", "hold on", "that's wrong" or any other request ends the whole routine. So does the person's own mouse or keyboard, in a step, between two steps or inside a shown job. Moving the mouse while a question waits is fine.
- "Continue" and the name goes on for 30 minutes with what is left. While it runs, "continue" only says that it runs. After a change, a new name or deleting it there is nothing to go on with.

## Automatic checks
- `dotnet run --project tests/routines -c Release`: the words, the list, changes to it and the order of steps.
- `dotnet run --project tests/routine-turn -c Release`: the real `RoutineTurn.cs`, `JobTurn.cs` and `SpeechCompletion.cs` with stand-ins around them. Everything a person can say or do while a routine is made or runs, through the real speech entry `SubmitSpeech`. It takes about a minute.
- `dotnet run --project tests/show-once-turn -c Release`: the real `RoutineTurn.cs` and `JobTurn.cs` with stand-ins around them.
- Part 22 of `tests/show-once-windows` makes and runs a routine on a hosted Windows desktop.

## Limits
- A rename in the "My jobs" window does not check the name. A name that already means something then keeps its first meaning.
- A reminder or timer action that comes due between two steps ends the routine, like any other request.
- No start at a time of day, and no steps with "if".
- With automatic actions off, each step asks.
- OBS, Discord and Spotify are not on the hosted computers. Opening them, and a second screen, need a check on a real PC.
