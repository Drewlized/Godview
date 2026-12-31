# What did you do this morning?

Needs task history, which is off until the person says "turn on task history".

| Said or typed | Answer |
|---|---|
| "What did you do this morning?", "what did I ask you yesterday afternoon?" | The requests from that time, oldest first, at most the last 8 |
| "What did I ask you at 3?", "between 2 and 4", "since noon", "in the last hour", "two days ago", "on Monday" | The same for that time. A time alone means the last one that has passed, half an hour around it |
| "What was the last thing you did?" | The last request and its steps |
| "When did you last open Spotify?", "did you open Spotify this morning?" | Day and time, or that nothing is saved |

- It reads the saved history only. No model, no picture, and nothing new is saved about a request.
- The history now holds 200 requests, before 30. It still keeps 7 days, encrypted.
- Searches, songs and written words are not saved, so it says it can't look those up.
- "What did you do?" without a time is left alone.

Test: `dotnet run --project tests/task-recall`. The clocks changing in spring and autumn are in it.
