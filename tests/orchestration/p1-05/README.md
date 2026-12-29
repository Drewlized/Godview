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
- Journal-backed completion and reconciliation require a typed evidence claim bound to task, action, exact attempt GUID, plan version, idempotency key and action-spec digest. An injected `IOrchestrationEvidenceVerifier` must independently validate source/observation identity, outcome and payload digest; hashing an arbitrary string is not accepted as proof. The adapter owns the actual native readback and verifier trust decision.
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
- Journal schema v5 includes monotonic record sequence numbers, globally monotonic intent identities that survive compaction, stable GUID action-attempt identities, action-specification SHA-256 digests, typed evidence-binding digests, per-record checksums and a SHA-256 hash chain. Completion and reconciliation require the exact attempt ID and an injected independent evidence verifier. Outcomes are distinct: unresolved intent/uncertain, independently verified executed, and independently proven not executed. A materially changed action cannot reuse the previous idempotency key or checkpoint. Replay rejects schema mismatch, gaps, duplicate transitions, truncation, invalid attempt/spec/evidence binding and hash-chain inconsistency.
- The journal owns an exclusive sidecar lease across replay and append, closing the replay-then-open race. Atomic compaction writes and flushes a same-directory temporary ledger, replaces the canonical file, and reopens it while holding the lease.
- Compaction retains every key's current logical state: verified idempotency fences, unresolved intent and uncertain states, not-executed reconciliation fences, stable action-attempt IDs, globally monotonic intent identities, task/action/key/plan/spec identity and evidence binding digests. It also retains the task's terminal cancellation/completion/failure record. It never drops an unresolved intent merely due to age. Startup removes orphaned pre-replacement temp files.
- Terminal task transitions (Cancelled, Completed, Failed) are write-through journal records. A durable terminal record overrides a stale pre-transition snapshot during restore, so cancellation cannot silently become executable when snapshot publication is interrupted.
- Approval grants are short-lived, in-memory capabilities bound to task/action/plan version, app operation, target/window identity, parameter digest and authoritative context revision. They are not restored from snapshots; restart requires fresh approval.

## Journal integrity and compaction policy

The journal's unkeyed SHA-256 chain detects accidental corruption and ordinary record edits when the attacker does not recompute the entire chain. It does **not** authenticate the writer: anyone able to rewrite the file can recompute an unkeyed hash chain. No secret key is stored in the journal, and no claim is made about protection from rollback to an older valid copy. Authenticated integrity would require an OS-protected key, explicit key ownership/rotation and rollback-resistant state; that is not implemented in this isolated prototype.

Compaction is serialized by an exclusive sidecar lease. A complete compacted ledger is flushed to a same-directory temporary file before atomic replacement. If the process exits before replacement, the original journal remains canonical and the orphan temp is removed on next open. If replacement completes, the compacted journal is canonical. The test harness covers pre-replacement orphan recovery and replay after compaction; it does not yet inject power loss inside the filesystem atomic-replace primitive or simulate storage hardware that lies about flush durability. The current schema is v5; older journal schemas fail closed rather than being silently migrated. Compaction writes a terminal high-water anchor that preserves the global record-sequence and intent-sequence identities across repeated compactions/restarts, and chains a digest reference to the prior journal tip; new appends continue strictly after the anchor. The anchor is an unkeyed integrity reference, not authentication or rollback resistance. Compaction rewrites historical records to the latest state per idempotency key, retaining current safety fences and logical action identity, not a full audit history.

This is an isolated state and planning core, not an NLP model, UI executor, complete durable event-sourced task database, or live cancellation adapter. The task snapshot is durable metadata, while the journal durably fences external action attempts and terminal Cancelled/Completed/Failed transitions; preparing, executing, paused, interrupted, recovery-required, correction and terminal transitions are now journaled in a bounded 2,048-event task lifecycle stream. AwaitingApproval now requires a one-use `OrchestrationApprovalGrant` bound to task, action, plan version, app operation, target, parameter digest, explicit user origin, expiry and current context revision; an injected trusted `IOrchestrationApprovalVerifier` must validate the confirmation provenance, and dispatch rechecks the live revision. Finalized ASR text, a caller-set user-origin flag or the capability registry's legacy boolean cannot authorize an external write. The lifecycle stream is not yet a complete replacement for a fully event-sourced task database. Orchestration receipts remain in-memory and are reconstructed only from verified journal checkpoints plus matching fresh readback. Approval grants are deliberately ephemeral and require reapproval after restart. Phrase parsing is intentionally narrow and deterministic. Multilingual coverage
must be expanded using tested language-specific fixtures. "Go back" is exposed as
a directive only; no undo or reverse action is dispatched. Pause/resume, approval-wait, interruption, recovery-required and terminal states are journaled; approval grants themselves are ephemeral and require fresh trusted confirmation after restart. Speech playback remains an adapter directive. No existing live pipeline is wired to this code.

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
| P0 | Preserve hosted-runner offline catalog limitation evidence | Run #566 checked out exact PR base `be44d150` and reproduced `Paint=` / `Steam=` / `Photoshop installed=False` at unchanged `Verify.cs:197`. The unmodified candidate failed the same Paint assertion; the separately labeled disposable-fixture job reported `Paint=Paint` and `Verified 121 offline checks.` Preserve these as three distinct results; never call fixture-assisted validation an unmodified pass. |
| P0 | Complete durable task lifecycle event replay | Journal now records Preparing, Executing, Paused, Interrupted, RecoveryRequired, correction and terminal lifecycle events with a 2,048-event retention bound. AwaitingApproval is a durable lifecycle state. The one-use grant and injected trusted approval verifier are implemented as contracts/test seams, but no production UI confirmation verifier or adapter is wired yet. Superseded action intents continue to block new dispatch and task completion until independently reconciled. Plan-version/snapshot ordering and full audit history remain open. |
| P0 | Exercise remaining crash boundaries and compaction under fault injection | Current tests inject failures before intent append, during a durable partial append, after durable intent flush but before the Executing lifecycle checkpoint or dispatch token, during and after verification-record persistence, after terminal cancellation flush, before compaction replacement, after atomic compaction replacement and during journal reopen. Snapshot tests inject failures after temporary-file flush but before replacement and after atomic replacement. These cases prove fail-closed partial tails, preservation of the old canonical file before replacement, and replay of the new complete file after replacement. Still add deterministic full-disk/permission-denied/slow-storage tests, cancellation-resistant I/O, and an external-execution crash fixture with a real native adapter. |
| P0 | Re-run the expanded current-head suite | Accepted isolated regression milestone: CI #600 push validation at exact head `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` reports `SUMMARY 276/276`; CI #601 PR validation reports the same 276/276 on merge ref `f60ec160e1e51c0d303c2b4944af8537ea8a3494` (PR head `b0d6a4751332fbe9a89e1ffb51b044b8500d9005`). Both Windows Release publications succeeded. Both runs independently reproduce the unchanged offline Paint assertion in the unmodified candidate and exact untouched base; the separately labeled disposable synthetic-Paint fixture passes 121 offline checks. Production integration remains withheld. |
| P0 | Coordinator-approved live-pipeline adapter | The isolated core is not wired into `Live.cs`, `Streaming.cs` or other reserved paths. |
| P1 | Persist the complete task/plan snapshot | The atomic snapshot store persists task identity/version, action DAG metadata, statuses and spec/evidence digests without raw instructions; adapters must rebuild the plan and compare spec hashes before recovery. |
| P1 | Independent application readback contracts | The core now requires an injected verifier and typed identity-bound evidence claim, but no production verifier/native adapter exists; the test harness uses a test-only proxy authority. No production approval verifier is wired yet. |
| P1 | Hierarchical decomposition, bounded parallel preparation and conflict scheduling | The DAG is deterministic but flat. Add bounded hierarchical subtask expansion, confidence-aware clarification, dynamic replanning budgets, verified-progress reuse and failed-action loop guards. Read-only preparation remains serialized until explicit risk classes and resource conflict keys are part of the plan schema; external writes stay serialized and approval-gated. |
| P1 | Bounded asynchronous journal writer and storage backpressure | An isolated bounded single-reader Channel prototype now provides FIFO admission, per-record durable-ack tickets, cancellation-aware admission, non-retractable admitted records, drain-on-shutdown and fail-closed writer errors. Two new deterministic tests pass in 278/278 CI. It is not connected to ConversationOrchestrator or production dispatch; synchronous Flush(true) remains authoritative. Remaining: append/flush/queue/CPU/allocation benchmark, full-disk/ACL/slow-storage experiments, pending-write fault matrix, and any production integration review. |
| P1 | OS-level takeover detection and guaranteed input release | `YieldToUser` is ready for an adapter but is not connected to mouse/keyboard events. |
| P1 | Per-app capability discovery and specialized executors | An isolated capability contract and dispatch gate now exist; no live app discovery or AppAgent exists here yet. |
| P1 | Broader multilingual ellipsis, negation and correction fixtures | Current phrase seeds are deliberately narrow and do not replace a conversational language model. |
| P1 | Authenticated receipts, key custody and rollback resistance | Journal schema v5 still has an unkeyed hash chain and compaction anchor; evidence binding is validated by the injected verifier but is not a journal signature. Windows CNG/TPM can protect a signing key, but anti-rollback still needs an external monotonic anchor or trusted remote state. No protected key ownership/rotation, rollback-resistant state or full audit-history retention. Task snapshots use schema v1, checksum, atomic same-directory replacement, a 1 MiB limit and an exclusive cross-process lock. |
| P2 | Deterministic replay for validated workflows | Repeatable workflows should bypass unnecessary model calls only after held-out validation. |
| P2 | WindowsWorld/OSWorld-style end-to-end evaluation | Unit state-machine checks do not measure cross-app task success, latency or wrong-side-effect rates. |

The coordinator approved the exclusive `.github/workflows/p1-05-orchestration.yml` workflow. Other workflow changes and all shared integration remain separately approval-gated. Do not merge or deploy this branch.

## Integration contracts

See [INTEGRATION.md](INTEGRATION.md) for the proposed visual, speech, action, verification and inference adapter boundaries. These are proposals, not live integration.

## Validation workflow

The exclusive Windows workflow is `.github/workflows/p1-05-orchestration.yml`. It publishes Windows Release, runs this harness against the published assembly, runs the unchanged offline regression suite, and separates exact-base and disposable-fixture offline comparisons into distinct jobs/artifacts. It writes JSON summaries and uploads logs/toolchain evidence. The current harness contains 314 executable deterministic checks; exact-head CI #676 passed all 314. CI #676 also executed the matched synchronous/asynchronous durable journal benchmark. CI #600 executed 276/276 at exact pushed head `b0d6a4751332fbe9a89e1ffb51b044b8500d9005`; CI #601 executed 276/276 on PR merge ref `f60ec160e1e51c0d303c2b4944af8537ea8a3494` while the PR head was `b0d6a4751332fbe9a89e1ffb51b044b8500d9005`. The two new async-writer checks then executed in CI #612 at exact pushed head `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e` and in CI #613 on merge ref `f877f8a6ad0d420b04cb7ff5198c304d3c5461d4` (PR head `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e`); both runs report 278/278 and zero harness failures. The current workflow is push-only on the claimed branch, checks out and records `github.sha`, avoids the duplicate PR merge-ref run, and uses push-diff path filters so README/INTEGRATION-only commits skip the Windows matrix. The harness includes 2,048 concurrent start/complete/cancel/correction/manual-takeover sequences, and reports p50/p95/p99 for lifecycle and storage operations. New journal checks cover exact attempt identity, evidence-verifier rejection, empty-spec refusal, journal-level task-wide unresolved fencing, uncertain outcome reconciliation, delayed callback fencing across retry/compaction/restart, deterministic partial/durable-write crash injection, globally monotonic intent identity across compaction, durable lifecycle transitions, ambiguous-stop clarification, idempotent lifecycle writes, approval renewal after refusal, explicit approval wait/grant binding, stale-context reapproval, fresh-readback checkpoint restore, crash before and after durable plan-version advancement, including stale snapshot recovery without rolling back newer corrections, correction history, historical side-effect reconciliation and lifecycle replay after compaction. New checks cover stale-plan retry rejection, strictly newer-version retry, post-verification duplicate fencing, verification without a matching intent, crash recovery immediately after reconciliation, cancellation/interrupted external writes, and concurrent reconciliation serialization. Existing checks cover one-dispatch and terminal-state invariants, contextual freshness, capability approval, retry-state classification, journal writer exclusion, atomic snapshot replacement/checksum/schema/privacy/lock and restart recovery, bounded context candidate sets, untrusted transcript-origin rejection including high-revision watermark poisoning, stale-evidence retry blocking and fail-closed behavior for a truncated record. Compaction tests verify monotonic record IDs, chained anchors across two compactions and replay after restart. The isolated orchestration harness is verified at 278/278 on both CI #612 and #613. Workflow-level failures in those runs remain confined to the separately reported offline Paint assertion.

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
| [Microsoft Semantic Kernel agent orchestration](https://learn.microsoft.com/en-us/semantic-kernel/frameworks/agent/agent-orchestration/) | Supports sequential, concurrent, handoff, group-chat and Magentic patterns; docs explicitly mark orchestration experimental. | Use DAG dependencies for deterministic consequential work; only parallelize independent read-only preparation. Keep approval and verified side effects outside agent-to-agent handoff. |
| [OpenAI Agents SDK](https://openai.github.io/openai-agents-python/) and [human review](https://developers.openai.com/api/docs/guides/agents/guardrails-approvals) | SDK exposes agents, tools/handoffs, guardrails, sessions and tracing; human review pauses runs for approval before sensitive actions. | Add action-scoped approval grants, structured trace IDs and durable pause/resume; don't treat a handoff or guardrail pass as authorization for a desktop side effect. |
| [OpenAI Skydive](https://openai.com/index/meet-skydive/) and [Help Center guidance](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) | Public product guidance describes live desktop operation, user interruption and ability to stop tasks; user should watch consequential actions. | Design explicit stop/takeover precedence and immediate authorization checks; preserve user control separately from audio playback cancellation. |
| [.NET Channels](https://learn.microsoft.com/dotnet/core/extensions/channels), [FileStream async I/O](https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.writeasync), and [Flush(Boolean)](https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.flush) | Bounded `Wait` channels provide asynchronous backpressure. `FileStream.WriteAsync` can move file writes off the UI thread, but `FlushAsync` does not flush intermediate OS buffers; the durability barrier remains `Flush(true)`. | Candidate writer: bounded single-reader channel, no drop mode, async admission, explicit durable-ack TCS, and dedicated writer thread performs `WriteAsync` followed by `Flush(true)` before acknowledgment. Cancellation before admission only; after admission callers may abandon the wait but cannot retract the write or dispatch without the ack. Measure queue admission, write, durable flush, and caller cancellation separately. |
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


## Exact-head CI evidence — 2026-12-29

| Run | Event | Tested SHA | Windows Release | Orchestration harness | Unmodified offline suite | Untouched-base Paint comparison | Synthetic Paint fixture |
|---|---|---|---|---|---|---|---|
| #600 | push | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | passed | 276/276 passed | Paint target assertion failed | Paint target assertion failed | 121 checks passed |
| #601 | pull_request | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | passed | 276/276 passed | Paint target assertion failed | Paint target assertion failed | 121 checks passed |

The workflow conclusion is failure because the unmodified offline Paint assertion fails in both the candidate and the exact untouched base. This is separate from the accepted isolated orchestration milestone. The fixture-assisted result adds a synthetic Paint catalog only in a disposable temporary copy; it is not an unmodified candidate/base pass and does not clear the environment/catalog defect.

### Raw hosted-runner measurements

These are exploratory Windows-hosted-runner harness measurements, not production or end-to-end responsiveness results. Each run used 5,120 reflection-harness lifecycle samples and 64 journal append samples.

| Metric | CI #600 | CI #601 |
|---|---:|---:|
| Lifecycle p50 / p95 / p99 (ms) | 0.0082 / 0.0091 / 0.0197 | 0.0089 / 0.0146 / 0.0174 |
| Journal append p50 / p95 / p99 (ms) | 12.4304 / 18.0717 / 35.0394 | 10.8240 / 15.0398 / 19.1623 |
| Runtime allocated bytes | 43,788,392 | 43,784,352 |
| GC collections (0 / 1 / 2) | 3 / 1 / 0 | 3 / 1 / 0 |
| Compaction duration (ms) | 26.9829 | 21.4615 |
| Replay duration (ms) | 5.4433 | 3.2340 |
| Journal bytes before → after | 76,122 → 76,672 | 76,122 → 76,672 |
| Bytes reclaimed | -550 | -550 |
| Snapshot save total (32 saves, ms) | 601.6133 | 511.2327 |
| Snapshot load total (32 loads, ms) | 12.2808 | 6.4903 |

The negative reclaimed value means the compacted fixture ledger grew by 550 bytes. The fixture contains 64 intents and 64 terminal verification records; compaction retains all 128 records and adds one anchor (129 total), so there is no obsolete history to reclaim and the extra anchor accounts for the growth. This is not evidence that compaction is beneficial for this workload. Append percentiles vary between hosted runs and should not be compared as a controlled before/after optimization. The next benchmark must vary journal size and retention distribution and report serialized record bytes, retained-state counts and peak temporary storage.


## Additional exact-head prototype validation — 2026-12-29

| Run | Event | PR head / pushed SHA | Checked-out/tested SHA in validation artifact | Windows Release | Harness | Candidate offline | Untouched base | Synthetic fixture |
|---|---|---|---|---|---:|---|---|---|
| [#600](https://github.com/Drewlized/Godview/actions/runs/52533621551) | push | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | passed | 276/276 | Paint assertion failed | Paint assertion failed | 121 passed |
| [#601](https://github.com/Drewlized/Godview/actions/runs/52533629749) | pull_request | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | `f60ec160e1e51c0d303c2b4944af8537ea8a3494` (merge ref) | passed | 276/276 | Paint assertion failed | Paint assertion failed | 121 passed |
| [#612](https://github.com/Drewlized/Godview/actions/runs/52535861769) | push | `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e` | `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e` | passed | 278/278 | Paint assertion failed | Paint assertion failed | 121 passed |
| [#613](https://github.com/Drewlized/Godview/actions/runs/52535869442) | pull_request | `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e` | `f877f8a6ad0d420b04cb7ff5198c304d3c5461d4` (merge ref) | passed | 278/278 | Paint assertion failed | Paint assertion failed | 121 passed |

**Revision provenance correction:** PR-event runs before the workflow change checked out GitHub's synthetic merge ref by default. Therefore #601 and #613 validate their respective merge refs, not the branch-head SHAs shown in the PR column. Push runs #600 and #612 validate the exact branch heads. The final workflow strategy (commit `dc56bea3b7a72d1ca8c674c55659e5542f5b4731`) uses one canonical push-triggered validation for `work/P1-05/**`, records `github.sha` as the exact checked-out head, keeps `workflow_dispatch` for manual validation, removes the redundant PR-event workflow, and filters by the current push's changed paths so documentation-only commits do not run the Windows matrix. Run #617 is the validation of this workflow change.

### Retained validation artifact identities

| Run | Artifact | Artifact ID | SHA-256 |
|---|---|---:|---|
| #600 | validation | 18148923524 | `d205b79a10a832dc6b209f4966dd39a8088400f9024eb8de9a1c488aff63cb20` |
| #601 | validation | 18148798782 | `12448c2de7d299cc3713f47530a1aef6eb3c8af38350e1b696858aa1d2a246c4` |
| #612 | validation | 18150214159 | `98e2bfea3d5f333e22b3ef076cbc4aab67b9d72656512cb08cd19a4692dbb414` |
| #613 | validation | 18151201678 | `a8179c71fffe3352e0dd9c67d610a8b03afe23f07f3d215a4f8764be27720bf1` |

### #612/#613 synchronous storage measurements

| Metric | #612 push | #613 PR merge-ref |
|---|---:|---:|
| Lifecycle p50 / p95 / p99 (ms; 5,120 samples) | 0.0053 / 0.0065 / 0.0082 | 0.0055 / 0.0077 / 0.0082 |
| Journal append pair p50 / p95 / p99 (ms; 64 samples) | 12.0349 / 17.5145 / 36.0550 | 12.4006 / 23.1119 / 27.6782 |
| Runtime allocated bytes | 43,792,432 | 43,784,352 |
| GC collections (0 / 1 / 2) | 3 / 1 / 0 | 3 / 1 / 0 |
| Compaction (ms) | 20.6938 | 28.5063 |
| Replay (ms) | 2.8808 | 2.9524 |
| Journal bytes before → after | 76,122 → 76,672 | 76,122 → 76,672 |
| Bytes reclaimed | -550 | -550 |
| Snapshot save total (32 saves, ms) | 529.3817 | 533.3835 |
| Snapshot load total (32 loads, ms) | 3.2254 | 6.6754 |

These remain exploratory hosted-runner synchronous measurements. The async prototype has not yet been benchmarked against them; no throughput or latency improvement is claimed.

### #617/#618 follow-up validation

| Run | Exact pushed SHA | Windows Release | Harness | Candidate offline | Untouched base | Synthetic fixture | Validation artifact |
|---|---|---|---:|---|---|---|---|
| [#617](https://github.com/Drewlized/Godview/actions/runs/52537121233) | `dc56bea3b7a72d1ca8c674c55659e5542f5b4731` | passed | 278/278 | Paint assertion failed | Paint assertion failed | 121 passed | 18150393440 / `53b3418ecc9e01b3b608c4e2efcabee67d54b6fa4014717145e23f0581b87f86` |
| [#618](https://github.com/Drewlized/Godview/actions/runs/52537630938) | `166744f138f2bcfb3a3b71d1ba8dd298f1a98a57` | passed | 278/278 | Paint assertion failed | Paint assertion failed | 121 passed | 18149854539 / `fa1cc46bbf11dcca9651d6c4d9b05468e02b8c0e6bad90939a964549bbd2825f` |

#617 validates the canonical push-only workflow. #618 validates the per-record writer metric instrumentation and admission-waiter bound. Both retain the same three-way Paint distinction and the overall workflow remains failed by the unmodified offline Paint assertion.

#617 raw synchronous measurements: lifecycle p50/p95/p99 0.0058/0.0081/0.0094 ms (5,120 samples); journal append pair 12.7327/23.0731/26.1894 ms (64 samples); 43,792,432 allocated bytes; GC 3/1/0; compaction 26.1112 ms; replay 3.1051 ms; snapshot save/load totals 561.4839/6.7518 ms; compaction remained 76,122 → 76,672 bytes (-550 reclaimed).

#618 raw synchronous measurements: lifecycle p50/p95/p99 0.0114/0.0258/0.0356 ms (5,120 samples); journal append pair 7.8937/12.3863/29.6650 ms (64 samples); 43,792,432 allocated bytes; GC 3/1/0; compaction 17.8094 ms; replay 3.0266 ms; snapshot save/load totals 423.6060/11.7299 ms; compaction remained 76,122 → 76,672 bytes (-550 reclaimed). These are noisy hosted-runner samples, not a controlled optimization result. The async writer still needs its dedicated comparison benchmark.


### #619 post-flush failure validation

| Run | Exact pushed SHA | Windows Release | Harness | Candidate offline | Untouched base | Synthetic fixture | Validation artifact |
|---|---|---|---:|---|---|---|---|
| [#619](https://github.com/Drewlized/Godview/actions/runs/52538368097) | `c1786d1c03c3aec53585a9a534c4cbadafc465b0` | passed | 279/279 | Paint assertion failed | Paint assertion failed | 121 passed | 18151398026 / `668048948d9c8d8ab467dab487f49844d3b6f382b9677f9b97ec65658ffe3645` |

The new deterministic post-flush acknowledgment-loss test blocks after `Flush(true)`, confirms no durable acknowledgment is delivered while the operation is unresolved, injects acknowledgment loss, reopens the journal, and verifies the intent is recovered unresolved with its idempotency fence intact. The expanded bounded-writer test also checks cancellation while a write is in progress, cancellation before admission, cancellation after durable acknowledgment, bounded admission waiters, and shutdown drain. One injected blocked-write sample measured caller-cancellation-to-writer-quiescence at **33.2916 ms**; this is a single test measurement, not a percentile or production responsiveness result.

### #620/#621 authorization-contract compile correction

| Run | Exact pushed SHA | Windows Release | Harness | Candidate offline | Untouched base | Synthetic fixture | Validation artifact |
|---|---|---|---|---|---|---|---|
| [#620](https://github.com/Drewlized/Godview/actions/runs/52539331328) | `e3c1a3c0a6e933eeaccae9a17dc63676a29969b2` | compile failed | not run | compile failed | Paint assertion failed | compile failed | 18152401458 / `88ad75d8de11fe2efab3542aa1672c664df63422b9defcb388e56c5a0989613e` |
| [#621](https://github.com/Drewlized/Godview/actions/runs/52539806469) | `d90033de1e80fbcf505f9a145e1eca882543eb69` | passed | 279/279 | Paint assertion failed | Paint assertion failed | 121 passed | 18152891719 / `c2d76a6ec1f06c79f82a519f302997572bc5dd1b5658f840bfbbdd310f3d3b7e` |

#620 caught the missing `System.Threading` import for the new CAS gate (`Volatile`/`Interlocked` CS0103). The untouched-base Paint assertion remains independently reproducible. The import correction in #621 restores Windows Release publication and all 279 deterministic harness checks; the offline Paint distinction is unchanged.

### Current recovery checkpoint — accepted isolated milestone and exact CI evidence

CI #619 passed Windows Release and 279/279 at `c1786d1c03c3aec53585a9a534c4cbadafc465b0`; its post-`Flush(true)` acknowledgment-loss fixture reopened an unresolved intent with the idempotency fence intact. Its 33.2916 ms blocked-write cancellation-to-quiescence sample was one injected measurement, not a percentile.

CI #620 at `e3c1a3c0a6e933eeaccae9a17dc63676a29969b2` failed compilation on missing `System.Threading` imports for `Volatile`/`Interlocked`; no harness ran. CI #621 at exact pushed SHA `d90033de1e80fbcf505f9a145e1eca882543eb69` corrected the import, passed Windows Release and reported 279/279. Candidate offline Paint failed; exact untouched-base Paint failed independently; the disposable synthetic Paint catalog comparison passed 121.

CI #642 exposed a small-journal compaction assertion that incorrectly treated negative reclaimed bytes as failure, plus a blocked-writer fixture ordering defect. CI #650 compiled and published Release but its harness terminated on an outdated cancellation-fixture reflection call after the API moved to typed grant/receipt. CI #655 passed Release publication but exposed a second-writer acquisition deadlock: acquiring a second writer waited on the journal I/O lock held by the stalled first append. The current implementation rejects an existing lease before taking that lock.

**CI #656 — exact tested SHA `b4167388c8d997fddc7280cda78590bfa8b0b54c` — passed Windows Release publication and `SUMMARY 309/309 deterministic checks passed`.** This includes typed grant/receipt admission, durable possible-effect replay, authorization concurrency/generation tests, per-turn readiness/degraded-mode tests, bounded shutdown, exclusive writer ownership, and post-flush acknowledgment recovery. The overall workflow remains failed solely at the offline Paint gate: candidate and exact untouched base independently fail the Paint target assertion; the separately labeled synthetic fixture passes all 121 offline checks. Artifact 18156515118, SHA-256 `ed4d487930c39fa8555e1b81797beaa86625e2559ed6162e9437dc7b7e3128b4`.

The 309/309 result is the accepted isolated orchestration regression milestone; it does not clear the application Paint failure or authorize production integration. The 64/272 mandatory and 60 extended DIAZEL unauthorized-selection matrices remain separate critical release blockers.

The canonical push workflow checks exact pushed heads, keeps manual dispatch, and filters documentation-only commits. GitHub concurrency groups retain at most one pending run: even with `cancel-in-progress: false`, a newer push can replace an older pending run in the same branch-wide group. Run #667 was observed cancelled while pending. The workflow now keys concurrency by unique `github.run_id`, preserving distinct exact-head runs; executable changes should still be batched into explicit checkpoints. Documentation-only commits remain path-filtered and may reuse prior executable evidence only when source equivalence is established.



## Latest exact-head validation — 2026-12-29

**Current tested source revision:** `bfbf0ab2c519c0d451ec00edc78367f60000e677`  
**CI #670:** [Windows exact-head validation](https://github.com/Drewlized/Godview/actions/runs/52555587613)  
**Result:** Windows Release publication passed; `SUMMARY 313/313 deterministic checks passed`.

The 313-check run includes:
- Immutable six-field durable attempt identity kept separate from the authorization stamp.
- One-use CAS admission and ABA/generation-exhaustion protections.
- Task-state mutation barriers that revoke before lock acquisition and block grant publication until the mutation completes.
- Blocked-verifier races proving task cancellation and speech correction revoke before waiting for the task-state lock.
- A fault-injected `after-durable-flush:possible-effect` barrier: cancellation during storage latency advances the authorization generation, withholds the adapter receipt, and preserves the unresolved journal fence.
- Recheck of the authorization stamp after durable possible-effect persistence; a durable record alone does not establish current authorization.
- Bounded async-writer backpressure, ordered acknowledgments, exclusive journal ownership, failure propagation and retirement tests.

CI #670's overall workflow is still red only at the separate offline Paint gate. The three offline outcomes remain distinct:
- Unmodified candidate: `Paint=` and `FAIL System.Exception: Paint target and negative request`.
- Exact untouched base: the same missing Paint target and assertion failure.
- Disposable synthetic-catalog fixture: `Paint=Paint` and `Verified 121 offline checks.`

No offline assertion was weakened. The fixture-assisted run is not an unmodified candidate/base pass and does not resolve the environment/catalog defect.

### Raw CI #670 hosted-runner measurements

Exploratory values from the Windows runner; not a production or end-to-end responsiveness claim:

| Measurement | Result |
|---|---:|
| Lifecycle reflection samples | 5,120 |
| Lifecycle p50 / p95 / p99 | 0.0087 / 0.0127 / 0.0155 ms |
| Runtime allocated bytes | 50,341,992 |
| GC collections (0 / 1 / 2) | 3 / 0 / 0 |
| Journal append samples | 64 |
| Journal append p50 / p95 / p99 | 6.8467 / 120.4424 / 239.1804 ms |
| Compaction / replay | 13.9105 / 1.8215 ms |
| Journal bytes before → after | 76,122 → 76,672 |
| Bytes reclaimed | -550 |
| Snapshot save total (32 saves) | 1,499.6922 ms |
| Snapshot load total (32 loads) | 4.8775 ms |

The high append tail and snapshot-save total show substantial hosted-runner noise/contention; these values are not a controlled before/after optimization. The compacted fixture retains all current records and adds an anchor, so its 550-byte growth is expected for this retention distribution rather than evidence of reclaimed history.

### Matched synchronous/asynchronous journal benchmark

The harness runs a matched benchmark checkpoint (`--benchmark-checkpoint`) with 1,024 synchronous and asynchronous writes, identical 16-producer concurrency and one `Flush(true)` per record. CI #676 at exact source SHA `bfbf0ab2c519c0d451ec00edc78367f60000e677` measured synchronous p50/p95/p99 5.5798/100.3857/297.0826 ms at 232.88 ops/s (6,606,128 allocated bytes; 968.75 ms CPU) and asynchronous p50/p95/p99 67.7419/89.1394/105.0451 ms at 226.80 ops/s (7,855,488 allocated bytes; 625.00 ms CPU). Both paths completed 1,024 durable flushes and wrote identical 549,722-byte journals; asynchronous rejection/cancellation were zero. This single hosted-runner sample shows a trade-off: synchronous retains better throughput and median latency; asynchronous has better p95/p99 and lower CPU, at higher median latency and allocations. It does not enable group commit or establish an end-to-end responsiveness improvement. The journal's thread-safe cumulative flush counter measures normal writes without enabling the fault-injection partial-write path; the harness asserts equal per-record durability and byte counts.

### Authorization revocation contract update

All task-state mutation paths use an independent mutation counter/generation barrier before taking the orchestrator lock. A publication that is already inside the external verifier loses its final CAS when a correction/cancellation begins; a publication that starts during a mutation is rejected. The barrier is released only after the task-state lock is acquired, preventing a new grant from slipping between revocation and the state update. One-use consumption also fails closed while a mutation is active. This remains a managed-state admission guarantee only; Windows native entry is not atomic with cancellation/revocation.

A durable `possible-effect` record means the external effect may have occurred; it does not prove native entry. If cancellation wins during the flush, the record remains unresolved, the adapter receives no usable receipt, and W04 must independently reconcile. No automatic retry is authorized.

### Current branch and integration boundary

PR #10 remains draft/open/unmerged with eight changed files. At this checkpoint the PR head is `bfbf0ab2c519c0d451ec00edc78367f60000e677`, 475 commits ahead and one behind `main`; GitHub reports mergeable. No rebase or merge was performed. The eight-file reservation is unchanged. W05/DIAZEL own provider reads/native entry; W04 owns independent effect verification. The historical DIAZEL safety matrices (64/272 mandatory and 60 extended) remain critical unresolved release blockers. Production integration remains withheld.
