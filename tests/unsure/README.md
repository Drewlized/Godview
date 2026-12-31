# What may an unclear sentence start?

`Asked.Of` calls a sentence `Open` when its form doesn't say whether it asks for anything: "come here for a second", "the last sentence should be bold", "half of London, maybe". The model has to answer something, and with no better idea the 4B model answers "refresh".

`src/Unsure.cs` holds two things for such a sentence, and only for such a sentence:

- a few lines more for the model (`Hint`), which say when it is talk and when it is a request
- what is left of its answer (`Settle`): no reload that nobody asked for, and nothing for things in the room ("put the bottle by the sink") unless the window shows a control with that name. "The volume should be at four" goes to the planner even when the model calls it talk

Presses need no rule there. The first check and `SecondCheck` already ask before each one that lasts. The end of `tests/everyday-requests` checks that with both.

    dotnet run -c Release
