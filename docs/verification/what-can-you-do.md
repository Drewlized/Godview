# What can Godview do?

"What can you do?" and "what can I say here?" show four examples in the small card under
the bar. The first ones fit the app in front: YouTube, another web page, File Explorer or a
place to write. "What else?" shows the next four.

`src/Abilities.cs` holds the one list. Each entry has the words to say and the app's own rule
for them. The rule runs before an entry is shown, so words that the app no longer accepts
disappear from the card. Entries that need automatic actions are left out while those are off.

A request that nothing understood gets the closest entry as words. It is never started. A yes
gets the words again. The suggestion also stays out of the last exchange that the model reads.

| Not understood | Suggestion |
| --- | --- |
| The model calls it conversation, but it starts like a request and names something on the PC | Instead of a made-up answer |
| A control step stops without finding a way | After the reason |
| The model gives no usable step | After the message |

## Checks

- `dotnet run --project tests/what-can-you-do <app folder>`: every example against its own rule,
  every card for each place, the questions that open it, suggestions, and conversation that must
  stay conversation. Three examples can only be read on Windows. Elsewhere they are reported as skipped.

## Still to run on Windows

1. Run the check above. Nothing may be skipped.
2. Ask "what can I say here?" over YouTube, another page, File Explorer, Word and the desktop.
3. Say each example on the first card of each place.
4. Say "crank the audio way up to eleven", then "yes". The volume must not change.
5. Ask from the open menu. The menu folds away and the card shows.
