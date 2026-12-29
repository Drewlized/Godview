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
- Optional journal binding on the orchestrator: flush intent before dispatch, append verification before issuing an in-memory receipt, restore verified checkpoints from earlier plan versions only after a fresh matching readback, block duplicate keys across restart, hash readback evidence, and require reconciliation for unresolved intents.
- Reconciliation is a durable one-way state transition: same-version and older-version retries are rejected after a not-executed record; only a strictly newer plan may retry. Journal replay enforces the same invariant.
- Restart tests cover crash after unresolved intent and crash immediately after not-executed reconciliation. Cancellation after intent persistence preserves the unresolved fence; independent readback is required before retry.
- Concurrent reconciliation races are serialized by the journal lock; exactly one reconciliation transition can win for a given intent. Journal replay independently rejects a same-version retry record even if a malformed or externally edited ledger attempts to introduce one.
- A possibly-executed write can be reconciled as verified against its original intent version after the plan advances; the resulting checkpoint remains restartable only with matching fresh independent readback.
- Explicit cancellation remains terminal across restart even if the journal contains an unresolved write intent; recovery never turns a cancelled task into a resumable paused task.
- Successful not-executed reconciliation advances the restored plan version before retry; stale-version dispatches and late results remain fenced.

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
| P0 | Re-run Windows Release and all dedicated checks after strict-version fix | Run #106 compiled successfully but exposed a stale-plan retry guard defect and a downstream unmatched-verification exception; new regressions cover the corrected lifecycle. Validate the full suite and offline run on the updated branch. |
| P0 | Coordinator-approved live-pipeline adapter | The isolated core is not wired into `Live.cs`, `Streaming.cs` or other reserved paths. |
| P1 | Persist the complete task/plan snapshot | The atomic snapshot store persists task identity/version, action DAG metadata, statuses and spec/evidence digests without raw instructions; adapters must rebuild the plan and compare spec hashes before recovery. |
| P1 | Independent application readback contracts | The core accepts evidence supplied by an adapter; it cannot inspect the actual app itself. |
| P1 | OS-level takeover detection and guaranteed input release | `YieldToUser` is ready for an adapter but is not connected to mouse/keyboard events. |
| P1 | Per-app capability discovery and specialized executors | An isolated capability contract and dispatch gate now exist; no live app discovery or AppAgent exists here yet. |
| P1 | Broader multilingual ellipsis, negation and correction fixtures | Current phrase seeds are deliberately narrow and do not replace a conversational language model. |
| P1 | Signed receipts, journal integrity policy and compaction | The local journal uses a hash digest and write-through flush, has a 16 MiB hard limit and fails closed on malformed/truncated records; it is not a signed/tamper-evident receipt format and has no compaction policy. Task snapshots use schema version 1, a checksum, atomic same-directory replacement, a 1 MiB limit and an exclusive cross-process lock. |
| P2 | Deterministic replay for validated workflows | Repeatable workflows should bypass unnecessary model calls only after held-out validation. |
| P2 | WindowsWorld/OSWorld-style end-to-end evaluation | Unit state-machine checks do not measure cross-app task success, latency or wrong-side-effect rates. |

The coordinator approved the exclusive `.github/workflows/p1-05-orchestration.yml` workflow. Other workflow changes and all shared integration remain separately approval-gated. Do not merge or deploy this branch.

## Integration contracts

See [INTEGRATION.md](INTEGRATION.md) for the proposed visual, speech, action, verification and inference adapter boundaries. These are proposals, not live integration.

## Validation workflow

The exclusive Windows workflow is `.github/workflows/p1-05-orchestration.yml`. It runs on subsequent P1-05 branch pushes, relevant pull-request changes and manual dispatch. It publishes Windows Release, runs this harness against the published assembly, runs the existing offline regression suite, writes JSON summaries and uploads logs/toolchain evidence. The harness now contains 129 deterministic assertions (103 prior checks plus 26 new journal lifecycle checks), includes 2,048 concurrent start/complete/cancel/correction/manual-takeover sequences, and reports p50/p95/p99 for a 1,024-sample reflection-harness lifecycle microbenchmark. New checks cover stale-plan retry rejection, strictly newer-version retry, post-verification duplicate fencing, verification without a matching intent, crash recovery immediately after reconciliation, cancellation/interrupted external writes, and concurrent reconciliation serialization. Existing checks cover one-dispatch and terminal-state invariants, contextual freshness, capability approval, retry-state classification, journal writer exclusion, atomic snapshot replacement/checksum/schema/privacy/lock and restart recovery, bounded context candidate sets, untrusted transcript-origin rejection, stale-evidence retry blocking and fail-closed behavior for a truncated record. The updated count is authored but awaits CI confirmation.

## Architecture research refresh

| System / primary source | Publicly documented technique and limits | Godview comparison and concrete follow-up |
|---|---|---|
| [OpenAI Skydive](https://openai.com/index/meet-skydive/) and [Help Center](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) | Continuous live audio/video interaction, mid-task user steering and input priority; high-risk actions can pause for review. Public product claims are not a reproducible Godview benchmark. | P1-05 now has transcript-generation fencing, correction versions and a takeover contract. Still missing: real input arbitration, continuous observation adapter and independent risk monitor. Measure interruption-to-input-release and wrong-side-effect rate. |
| [OpenAI Realtime conversations](https://developers.openai.com/api/docs/guides/realtime-conversations) | VAD can cancel a response and truncate unplayed audio; speech-response cancellation is separate from desktop side-effect cancellation. | P1-05 separates speech generations from task/action versions. Worker 05 must independently stop native input and report uncertain side effects. Test interruption at every dispatch boundary. |
| [OpenAI computer-use guide](https://developers.openai.com/api/docs/guides/tools-computer-use) and [integration recipes](https://developers.openai.com/api/docs/guides/tools-computer-use-integration) | The application supplies the driver and owns session permissions/cleanup; screen/document content is untrusted, consequential actions need confirmation, and runs need bounds and actual outcome checks. | P1-05 capability gate enforces approval/fresh preconditions for external-write/destructive risk. Still missing: allow-listed driver adapter, action-level policy enforcement and live readback. |
| [UFO² HostAgent](https://github.com/microsoft/UFO/blob/main/documents/docs/ufo2/host_agent/overview.md) and [AppAgent](https://github.com/microsoft/UFO/blob/main/documents/docs/ufo2/app_agent/overview.md) | Desktop-level orchestrator decomposes goals and dispatches isolated app-specialized agents; shared state and a state machine coordinate work; AppAgents can combine GUI and APIs. | P1-05 has a DAG and capability registry, but no AppAgent processes, shared runtime blackboard or app-specific executor contracts. Next: add adapter-owned capability discovery without sharing execution files. |
| [UFO³ Constellation Agent](https://github.com/microsoft/UFO/blob/main/documents/docs/galaxy/constellation_agent/overview.md) | A planner/replanner edits a task constellation as distributed agents report feedback. | P1-05 versions and invalidates plans, but replanning remains an adapter responsibility. Add structured subtask result/branch outcomes and bounded replan budgets. |
| [Agent S4 paper](https://arxiv.org/abs/2610.28601) and [repository](https://github.com/simular-ai/agent-s) | Evolves agent-computer interfaces from trajectories and selects changes on held-out tasks; the paper reports a 21.3% OSWorld V2 binary score and 3.8× over the same model with fixed interfaces. This is a paper-reported result, not a guarantee for Godview. | Godview has no trajectory-derived interface evolution. First build reproducible held-out Windows tasks and structured receipts; only then evaluate learned shortcuts against fixed baselines and regression gates. |
| [Windows Agent Arena paper](https://proceedings.mlr.press/v267/bonatti25a.html) and [repository](https://github.com/microsoft/WindowsAgentArena) | 150+ Windows tasks; paper reports 19.5% agent success versus 74.5% unassisted human and a parallelizable evaluation environment. | The P1-05 unit harness tests state invariants, not Windows task success. Add a small isolated Word/Excel/PowerPoint/Explorer matrix before attempting full benchmark integration. |
| [BrowserGym / WorkArena paper](https://arxiv.org/abs/2403.07718) and [WorkArena repository](https://github.com/ServiceNow/WorkArena) | BrowserGym provides multimodal browser environments; WorkArena focuses on knowledge-work tasks in ServiceNow, with compositional follow-up tasks in WorkArena++. | Use browser tasks to validate cross-app plan decomposition and conditional branches; do not treat browser-only success as Windows desktop reliability. |
| [UI-TARS Desktop repository](https://github.com/bytedance/UI-TARS-desktop) | Native GUI agent stack with local/remote computer and browser operators; repository is archived (read-only since Nov 9, 2026) and identifies Apache-2.0 licensing. | Useful reference implementation, but not a maintained upstream dependency. Reuse concepts only after auditing code, dependencies and license notices; do not add it as a runtime dependency. |
| [Temporal durable execution](https://docs.temporal.io/durable-execution) and [retry policies](https://docs.temporal.io/encyclopedia/retry-policies) | Event history supports recovery after worker crashes; Activities can retry under explicit policies, and retrying an entire workflow is discouraged when replay would repeat unchanged logic. | Godview's journal is intentionally narrower: it persists external-action intent and verification, and it does not assume a timeout means non-execution. Future work: separate safe transient reads from side-effecting writes, define adapter-owned idempotency scope, and persist typed failure/reconciliation outcomes. |
| [LangGraph persistence](https://docs.langchain.com/oss/langgraph/persistence) and [interrupts](https://docs.langchain.com/oss/langgraph/interrupts) | Checkpointers persist thread-scoped graph state for conversation continuity and recovery; interrupts pause execution for external input and resume from the saved state. Durability mode determines whether intermediate updates survive a crash. | P1-05 has plan snapshots and a write-ahead action journal, but not a complete durable event-sourced task runtime. Next: test checkpoint ordering around each side-effect boundary and make approval waits first-class persisted states. |

### Research-derived engineering priorities

1. Evaluate real end-to-end task success and first-action correctness, not just parser or action acknowledgement.
2. Keep semantic UIA references and visual references window-scoped and freshness-bounded.
3. Split desktop orchestration from app-specific execution; use a capability contract as the boundary.
4. Treat provisional speech as speculative planning only; final current-generation user intent is required before action authorization.
5. Reconcile uncertain writes; do not retry based only on a timeout or missing success toast.
6. Optimize only after recording p50/p95/p99 for intent, planning, dispatch, cancellation and recovery on the same fixture set.
7. Treat all screen/document/browser content as untrusted input and require explicit approval at the point of external or destructive effect.
