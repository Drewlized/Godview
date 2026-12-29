# P1-05 orchestration core

This folder contains deterministic regression coverage for the isolated conversation orchestrator, durable action journal, bounded contextual snapshot store, application capability registry and conservative recovery policy.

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

- Stable task IDs and current plan versions can both be explicitly restored; plan versions then increase monotonically.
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
- Ambiguous or expired contextual references are held rather than guessed; `ObservedAt` and `observedNow` must use the same monotonic millisecond clock (3-second default freshness window).
- Bounded event history, 512-action task cap, bounded context snapshots and field lengths, immutable reference copies, and deterministic English, Spanish and French control-phrase seeds.
- Application capability contracts gate external writes on explicit approval and fresh preconditions.
- Recovery policy distinguishes definitely-not-executed, possibly-executed, verified, failed and cancelled outcomes; uncertain writes reconcile instead of retrying. The journal permits a retry with the same idempotency key only after explicit independent evidence records the prior attempt as definitely not executed.
- Cancellation callback exceptions cannot strand a correction, stop or takeover transition.
- 2,048 generated concurrent start/complete/cancel sequences check one-dispatch and terminal-state invariants.
- Optional journal binding on the orchestrator: flush intent before dispatch, append verification before issuing an in-memory receipt, restore verified checkpoints from earlier plan versions after restart, block duplicate keys across restart, hash readback evidence, and require reconciliation for unresolved intents.

## Deliberate limits

This is an isolated state and planning core, not an NLP model, UI executor,
application capability registry, durable database, or live cancellation adapter.
Phrase parsing is intentionally narrow and deterministic. Multilingual coverage
must be expanded using tested language-specific fixtures. "Go back" is exposed as
a directive only; no undo or reverse action is dispatched. Task state and orchestration receipts are in-memory; when supplied, the separate journal durably persists action intent and evidence digests for recovery. No existing live pipeline is wired to this code.

## Architecture research translated into design

- [OpenAI Skydive](https://openai.com/index/meet-skydive/) uses continuous desktop video/audio and gives user input priority. This core contributes versioned cancellation and a takeover fence, but the real input-arbitration and continuous-observation adapter remains outside this isolated assignment.
- [OpenAI Realtime interruption guidance](https://developers.openai.com/api/docs/guides/realtime-conversations) cancels/truncates generated audio when VAD detects an interruption. Audio-response cancellation is not equivalent to cancelling a desktop side effect; this component therefore has its own executor cancellation token and stale-result fence.
- [Microsoft UFO² HostAgent](https://github.com/microsoft/UFO/blob/main/documents/docs/ufo2/host_agent/overview.md) decomposes goals into dependency-ordered subtasks and coordinates app-specific AppAgents through shared state and an FSM. The DAG and explicit task lifecycle here are the first isolated substrate; per-app executors and a shared runtime blackboard are future integration work.
- [Microsoft UFO³ Constellation Agent](https://github.com/microsoft/UFO/blob/main/documents/docs/galaxy/constellation_agent/overview.md) treats planning and replanning as a feedback loop over a task constellation. The current `Revise` operation invalidates the old version but intentionally leaves semantic replanning to an approved adapter.
- [Agent S4](https://github.com/simular-ai/Agent-S/blob/main/agent_s4/README.md) evolves the agent-computer interface from task experience. Godview should first instrument stable action contracts and end-to-end fixtures; interface evolution can be evaluated later against held-out tasks.
- [OpenAdapt](https://github.com/OpenAdaptAI/OpenAdapt/blob/main/packages/agent/README.md) checks record identity before typing, reads back after save, persists write-ahead intent, and distinguishes verified, stopped, uncertain and not-run outcomes. The journal here flushes intent before dispatch, stores evidence digests, and refuses automatic replay of unresolved writes; signed receipts and app-specific readback remain future work.
- [WindowsWorld](https://aclanthology.org/2026.findings-acl.750/) emphasizes professional multi-app workflows and reports that leading agents still struggle on cross-application tasks. The regression suite starts with Word → Excel → PowerPoint dependency chains; it is not a substitute for WindowsWorld-style end-to-end evaluation.
- [OSWorld](https://arxiv.org/abs/2404.07972) is an execution-based benchmark. Godview acceptance must measure actual task outcomes and wrong-action rates, not merely orchestration state transitions.

These references inform the design; no benchmark score or competitor performance is claimed for Godview.

## Living follow-up backlog

| Priority | Item | Why it remains open |
|---|---|---|
| P0 | Windows Release compile and execute all dedicated checks | Dedicated workflow is now active; validate its first run and fix any compile/runtime failures. |
| P0 | Coordinator-approved live-pipeline adapter | The isolated core is not wired into `Live.cs`, `Streaming.cs` or other reserved paths. |
| P1 | Persist the complete task/plan snapshot | The journal persists action intents and evidence digests, not the full instruction history or DAG. |
| P1 | Independent application readback contracts | The core accepts evidence supplied by an adapter; it cannot inspect the actual app itself. |
| P1 | OS-level takeover detection and guaranteed input release | `YieldToUser` is ready for an adapter but is not connected to mouse/keyboard events. |
| P1 | Per-app capability discovery and specialized executors | An isolated capability contract and dispatch gate now exist; no live app discovery or AppAgent exists here yet. |
| P1 | Broader multilingual ellipsis, negation and correction fixtures | Current phrase seeds are deliberately narrow and do not replace a conversational language model. |
| P1 | Signed receipts, journal integrity policy and compaction | The local journal uses a hash digest and write-through flush, has a 16 MiB hard limit and fails closed on malformed/truncated records; it is not a signed/tamper-evident receipt format and has no compaction policy. |
| P2 | Deterministic replay for validated workflows | Repeatable workflows should bypass unnecessary model calls only after held-out validation. |
| P2 | WindowsWorld/OSWorld-style end-to-end evaluation | Unit state-machine checks do not measure cross-app task success, latency or wrong-side-effect rates. |

The coordinator approved the exclusive `.github/workflows/p1-05-orchestration.yml` workflow. Other workflow changes and all shared integration remain separately approval-gated. Do not merge or deploy this branch.

## Integration contracts

See [INTEGRATION.md](INTEGRATION.md) for the proposed visual, speech, action, verification and inference adapter boundaries. These are proposals, not live integration.

## Validation workflow

The exclusive Windows workflow is `.github/workflows/p1-05-orchestration.yml`. It runs on subsequent P1-05 branch pushes, relevant pull-request changes and manual dispatch. It publishes Windows Release, runs this harness against the published assembly, runs the existing offline regression suite, writes JSON summaries and uploads logs/toolchain evidence. The harness now contains 86 deterministic assertions and includes 2,048 concurrent start/complete/cancel sequences and checks one-dispatch and terminal-state invariants, plus contextual freshness, capability approval, retry-state classification, journal writer exclusion, explicit not-executed reconciliation before retry, bounded context candidate sets, untrusted transcript-origin rejection, stale-evidence retry blocking and fail-closed behavior for a truncated record.
