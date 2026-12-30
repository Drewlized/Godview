# Named routines

"When I say streaming time, open OBS and Discord, put OBS on the left screen, and set the volume to 30." GODVIEW repeats the list and saves it after one yes. Later the name alone runs it.

## What a routine is
- A saved job whose steps are plain requests, up to 20. Each step must be one that a fixed rule already handles, or a job that was shown. A step that no rule knows is named and is not saved.
- It is kept in the same encrypted file as shown jobs, on this PC only, and listed in "My jobs".
- It holds no permission. Each step goes through the normal way in, so closing, sending, deleting and other lasting steps ask every time.

## Running
- Only the name said or typed on its own starts it. The words then need to pass the same voice checks as any other request. While another app plays sound, the start needs a click.
- Steps run in order. A question in a step waits for its answer. A step that fails is named at the end, and the others go on, except those that need what failed.
- "Stop" or the person's own mouse or keyboard ends the whole routine. "Continue" and the name goes on for 30 minutes.

## Automatic checks
- `dotnet run --project tests/routines -c Release`: the words, the list, changes to it and the order of steps.
- `dotnet run --project tests/show-once-turn -c Release`: the real `RoutineTurn.cs` and `JobTurn.cs` with stand-ins around them.
- Part 22 of `tests/show-once-windows` makes and runs a routine on a hosted Windows desktop.

## Limits
- No start at a time of day, and no steps with "if".
- With automatic actions off, each step asks.
- OBS, Discord and Spotify are not on the hosted computers. Opening them, and a second screen, need a check on a real PC.
