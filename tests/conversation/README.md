# Conversation tests

`pwsh tests/conversation/Conversation.ps1` runs every line of `conversations.txt` and `fresh.txt` through the real Popup on a
pretend PC with several windows and two screens. No window, sound, key or AI model is touched. Each talk runs twice, with a
pause of 6 and of 20 seconds before each request, because corrections work differently in the first 12 seconds.

- `-Source <src folder>` scores another revision. `-List <file>` runs another list. `-All` also shows the talks that work.
- A line is `said > wanted | said > wanted`. The top of `conversations.txt` explains the rest.
- "Wrong actions" counts turns where something was done that was not wanted. That number should stay 0.
- `World.cs` is the pretend PC, `World.ps1` puts it in place of the Windows calls.

## Long sessions

`long.txt` holds ten sessions of about 30 turns, `long-fresh.txt` eleven more that were written after the fixes. `== name` starts a session and one line is one turn. Every turn counts, also after one that went wrong. A turn is RIGHT, ACTED (something else was done), ASKED (GODVIEW asked for more words), LOST (nothing happened) or MODEL (only the AI model could have helped).

`pwsh tests/conversation/Conversation.ps1 -List tests/conversation/long.txt`
