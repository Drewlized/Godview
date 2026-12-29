# P0-11 typed interaction proposal (review only)

Owners: Worker 05 Scroll.cs; Workers 02/03 own cancellation/conversation and orchestration; Worker 01 owns visual grounding. No shared files changed.

Proposed types, not a production interface yet:

```csharp
enum ScrollPhase { Understood, TargetVerified, DispatchStarted, Dispatched,
    MovementObserved, CompletionPending, Verified, Cancelled, Uncertain }
record ScrollProgress(long InstructionGeneration, long MonotonicTick,
    ScrollPhase Phase, bool InputMayHaveBeenDelivered);
record GroundedScrollTarget(nint Window, uint ProcessId, long ObservationGeneration,
    string EphemeralRuntimeIdentity, int PageIdentity);
record ScrollBudget(int MaxActions, TimeSpan MaxElapsed);
```

Coordinator must approve integration contracts. State reporting is nonblocking, bounded, ordered, scoped to the instruction generation; no document text, persistent UIA references or raw screenshots in status. User-facing receipt may say “Scrolling…” or “Checking the result” only, never past-tense success until Verified. MovementObserved is not a final result. Dispatched means acknowledgement only; uncertain outcome cannot auto-retry. A cancellation invalidates generation immediately, clears continuation, and does not claim already delivered native motion was undone. No overlapping action; the existing scroll lease and guards remain authoritative. Observer callbacks cannot issue input or block the guard. Worker 01 invalidates stale frames as soon as movement is dispatched; require a fresh generation for target decisions. Worker 02 owns response rendering/cancellation; Worker 03 owns generation/routing and budget enforcement. Worker 04 independently tests exact offsets, response phase, cancellation and false success.

Future bounded semantic search: unique grounded window/pane and requested item descriptor, approved maximum action count and elapsed deadline, fresh observation and identity each step, require verified displacement in intended direction and unchanged other axes, re-ground item on every step, stop on exact grounded visible item, ambiguity, range mutation, repeated state, no progress, cancellation, budget exhaustion or focus/input takeover. No speculative virtualized realization or click. Return not-found/uncertain rather than claim success. Current typed RevealScrollItem remains unwired; no natural language routing enabled here.

Research: https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-propertiesoverview ; https://developer.mozilla.org/en-US/docs/Web/API/Element/scrollend_event ; https://arxiv.org/abs/2404.07972 ; https://openai.com/index/meet-skydive/ . Apply independent outcome proof, not proprietary implementation guesses.

## Lifetime and publication constraints

Extend GroundedScrollTarget with process start UTC ticks, HWND plus live window/root runtime id, observed generation and an expiry bound. HWND and PID alone can be recycled; process start does not prove window lifetime. Re-resolve the current root and target and compare identity before every action; fail closed on unavailable lifetime or observation data. Treat runtime IDs as ephemeral, not durable IDs. A progress sink is a bounded per-generation mailbox of immutable phase records, not a callback allowed to run on UIA/input threads; discard old generation before publication and again at consumption. Coalesce nonterminal progress; preserve terminal Cancelled/Uncertain/Verified state in the owning orchestrator. No claim of acknowledgement or shared routing approval.
