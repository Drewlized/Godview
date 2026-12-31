# Local memory dispatcher check

On Windows with .NET 10, run `dotnet run --project tests/memory-window` in an interactive session. The fixture opens the production memory dialog with a synthetic store. It holds the read until the first frame, checks the worker thread and edit gate, then supplies 500 notes. It checks that the last container has not been created and that selecting the last data item populates the editor. A failed check exits with code 1. No user memory is accessed.

For integrated follow-up, use a disposable Windows profile. Save a private note and a chat preference, update one, decline deletion and clearing, and confirm both survive reopening. Then approve a deletion. During a refresh, hold the memory lock from the test harness and verify that retrying the read after release does not repeat a committed edit. Compare cold and warm dispatcher stalls with the same 500 notes on the base and candidate builds. Check closing during a slow read and during a confirmed write. A dispatched write may finish after closing.

The same fixture simulates a stale update and a delayed save followed by two failed reads. It sends additional routed save events while the write is pending and after the failed refresh. It expects one write, an intact commit receipt, and a successful read-only retry that restores editing.

Four additional cases close a second dialog while a read or write is blocked. Each worker then succeeds or throws a synthetic I/O error. The fixture waits for the dispatcher continuation and verifies the closed controls stay unchanged, committed writes occur once and no extra read is requested.
