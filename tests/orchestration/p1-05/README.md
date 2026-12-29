# P1-05 orchestration core

This folder contains a deterministic regression harness for the new isolated
`DrewOrbit.ConversationOrchestrator` domain component.

## Run

From a Windows development machine with the .NET 10 SDK:

```powershell
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o artifacts/program
dotnet run --file tests/orchestration/p1-05/Orchestration.cs -- artifacts/program/DrewOrbit.dll
```

The harness loads the published assembly and exercises the internal orchestration
contracts without starting WPF, opening applications, sending input, or using live
accounts. It reports each deterministic check and exits nonzero on failure.

## Current guarantees

- Stable task IDs and monotonically increasing plan versions.
- Explicit active, paused, cancelled and completed lifecycle transitions.
- New-plan replacement supersedes pending work and cancels in-flight tokens.
- Manual takeover cancels running work and blocks resume until the plan is reconciled.
- Results from old plan versions and non-running actions are rejected.
- Dependency-ordered actions become ready only after predecessor evidence is
  supplied and accepted.
- Action IDs and idempotency keys are unique within the task history.
- A successful action requires a non-empty evidence payload before a receipt is
  issued. The integration adapter must provide evidence from a fresh independent
  observation; this core does not itself inspect an application.
- Ambiguous contextual references are held rather than guessed.
- Bounded event history and deterministic English/Spanish control-phrase seeds.
- Local write-ahead journal: flush intent before dispatch, block duplicate keys across restart, hash readback evidence, and require reconciliation for unresolved intents.

## Deliberate limits

This is an isolated state and planning core, not an NLP model, UI executor,
application capability registry, durable database, or live cancellation adapter.
Phrase parsing is intentionally narrow and deterministic. Multilingual coverage
must be expanded using tested language-specific fixtures. "Go back" is exposed as
a directive only; no undo or reverse action is dispatched. Task state and receipts are in-memory; the separate journal persists action intent and evidence digests for recovery. No existing live pipeline is wired to this code.
