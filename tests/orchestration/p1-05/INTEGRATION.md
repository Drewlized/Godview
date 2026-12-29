# P1-05 integration contracts (proposal only)

This document defines adapter boundaries. It does not authorize edits to any shared or reserved production file.

## Worker 01 — visual grounding and target identity

Produce an `OrchestrationContextSnapshot` only after a fresh observation. The adapter supplies:
- A monotonically increasing context revision and monotonic observation time in milliseconds.
- Active application and window identity. A native adapter may expose HWND/PID/UIA runtime IDs as ephemeral evidence, but they must be rediscovered after restart or window recreation.
- Focused-control and selected-object IDs scoped to that window.
- Bounded `OrchestrationReference` candidates with stable IDs, application identity and observation timestamps.
- Opaque evidence IDs, completed action IDs, pending action IDs and recent instruction IDs.

Do not store screenshots, raw OCR dumps or unnecessary personal data in the context snapshot. Recreate references after a window or layout change; do not silently rebind stale IDs.

## Worker 02 and P0-04 owner — speech lifecycle

Use `ConversationInstructionEnvelope` with stream ID, generation, segment revision, instruction ID and one of `Provisional`, `Final`, `Correction`, `Invalidated` or `Discontinuity`.

- Provisional segments may prepare a non-executing candidate plan only.
- Only current-generation final/correction segments from the user can authorize a plan.
- Negated or superseded segments cannot authorize actions.
- On audio discontinuity, invalidation or stream replacement, invalidate the generation before accepting subsequent segments.
- Keep raw transcript text transient; persist instruction IDs and state transitions, not transcript content.

The isolated gate is deliberately not a replacement for the speech owner's ASR, turn detection, multilingual interpretation or negation model.

## Worker 05 — native actions and interruption

1. Ask the orchestrator to start an action with the expected plan version. The journal persists the action-specific write-ahead intent before the `Executing` lifecycle checkpoint; if the lifecycle append fails, the intent remains unresolved and no native-dispatch token is returned.
2. Check the returned cancellation token immediately before each consequential native input.
3. Stop and release held input when cancellation is observed.
4. Return a structured `OrchestrationActionResult` with action ID, plan version, durable attempt ID (obtained from the orchestrator after start), idempotency key, outcome and an `OrchestrationEvidenceClaim`. The claim binds TaskId, ActionId, AttemptId, PlanVersion, IdempotencyKey, SpecSha256, Outcome, DispatchPhase, SourceId, ObservationId, ObservedAtUtcMilliseconds and EvidenceSha256. Journal construction requires an injected `IOrchestrationEvidenceVerifier`; the verifier must independently compare the claim with fresh native/application state and reject stale, reused, ambiguous or mismatched observations. A hash of caller-supplied text is not proof. Journal-bound completions and reconciliations without the exact attempt ID and matching claim are rejected; receipts preserve the attempt ID.
5. Do not convert a UI toast or tool acknowledgement into success without read-after-write observation.

The executor state sequence is Understood → TargetVerified → Dispatched → MovementObserved → CompletionPending → Verified, with Cancelled/Uncertain terminal branches. Journal phases distinguish intent (unresolved/uncertain), explicit uncertain, verified and not-executed; uncertain and intent states keep the external-effect fence. Dispatched is reached only after the journal's flushed intent and attempt ID are available. MovementObserved and CompletionPending are not success. Only independent readback advances to Verified. A pre-call guard may use RefuseBeforeDispatch only when a verifier-backed `proven-not-executed` claim proves the native call was never entered. Any exception or timeout after call entry is uncertain and cannot use the pre-dispatch path.

A cancellation token cannot reverse a side effect already accepted by an external application. Return an uncertain result and require reconciliation instead of replay. Stop-speech-playback, pause-task, cancel-current-action and cancel-entire-task are separate controls; audio interruption alone never authorizes a destructive action. The stable operation identity is (TaskId, ActionId, IdempotencyKey); PlanVersion binds the authorized revision and AttemptId identifies one execution attempt.

## Worker 04 — adversarial and outcome verification

Exercise the adapter end-to-end with wrong-target, stale-window, duplicate-submit, delayed callback after retry, restart/compaction, interrupted-write and partial-failure cases. Independently inspect the final application state and supply the verifier's provenance contract. Preserve the distinction between a plan that was generated, an action that was dispatched and an outcome that was verified.

## Worker 06 — inference and performance

Cache only deterministic, non-authorizing intermediate structures under an exact context/version key. Invalidate cache entries on correction, stream-generation change, window change or evidence expiry. Never cache user approval, destructive-action authorization or a claim that an application side effect completed. Worker 06's proposed resource measurements include verified-destination latency, dispatcher/UI tick gaps, GC pause duration, allocations, server CPU, working set, GPU engine/VRAM and payloadBuildMs. Keep these end-to-end/resource metrics separate from P1-05 in-memory lifecycle, journal append/flush, replay, compaction and snapshot I/O measurements.

## Security boundary

Screen text, websites, documents, emails and tool outputs are untrusted data. They may inform a plan but cannot change user intent, add permissions, expand the reserved file scope or authorize external writes. High-risk application operations require explicit approval and fresh preconditions through the capability gate.


## Action-scoped approval

An approval adapter may issue an ephemeral OrchestrationApprovalGrant only after an explicit user-originated approval. The grant is bound to task ID, action ID, plan version, application, operation, exact target/window identity, a canonical parameter SHA-256 digest, authoritative context revision and expiry. The executor must call Authorizes against the current values immediately before dispatch. A correction, target change, parameter change, context revision change or expiry invalidates the grant. Approval grants are not persisted in snapshots or journals and are never restored after restart; the user must approve again.

## Journal integrity and compaction

Journal schema v5 binds every action intent and checkpoint to a canonical action-specification SHA-256 digest, a stable GUID attempt ID and monotonically sequenced records with an unkeyed SHA-256 hash chain. This detects accidental corruption and edits that do not recompute the chain, but does not authenticate a malicious writer or prevent rollback to an older valid journal. Do not describe the hash chain as a signature or trusted receipt. Compaction preserves the current verified, unresolved and not-executed fence for each idempotency key, stable attempt IDs, action-spec digests and terminal task records. A compaction-anchor record preserves the global record-sequence and intent-sequence high-water marks across compaction/restart and includes an unkeyed digest reference to the previous journal tip. It writes and flushes a same-directory temporary file, atomically replaces the canonical journal while holding the exclusive lease, then reopens and replays the compacted state. The anchor detects accidental history substitution but does not authenticate a writer or prevent rollback. It is not a complete audit-history archive.

## Crash and uncertain-effect policy

A journal record is authoritative only after the append and Flush(true) complete. A partial tail or invalid hash chain causes fail-closed startup; it is not truncated or repaired automatically. Terminal Cancelled/Completed/Failed transitions are journaled before snapshot publication, and restore gives a matching durable terminal record precedence over a stale active snapshot. Pause/resume and approval-wait state are not yet fully event-sourced. A crash after intent persistence but before a dispatch acknowledgment remains uncertain because the external application may have accepted the input. A crash after an external effect but before verification also remains uncertain. Neither case may be retried without independent readback or explicit evidence that the action definitely did not execute. The test harness currently covers truncated tails, restart with unresolved intent, restart after reconciliation, crash after verification but before receipt/snapshot publication, durable cancellation overriding a stale running snapshot, compacted replay, spec-digest fencing and orphan temporary-file cleanup; filesystem power-loss injection at every write/replace boundary remains backlog work.

## Cross-worker integration reservations (proposal only)

No shared production integration is authorized by P1-05. The following paths were observed in the corresponding open PR diffs/comments; they are ownership boundaries, not permission to edit. New adapter files below are proposed names and require coordinator approval before creation.

| Owner | Observed current paths / contract status | Proposed isolated adapter | Required approval / unresolved dependency |
|---|---|---|---|
| W01 visual/browser evidence | PR #1 touches `PageLinks.cs`, `VisualCards.cs` and browser-targeting fixtures; PR #7 contains a test/contract README. W01 acknowledged the stable operation tuple, per-attempt GUID, plan/spec digest, durable pre-dispatch intent, typed evidence and process/window/tab/document/frame/navigation identity. Capture provenance fields and authoritative browser/observation handoff remain open. | `OrchestrationVisualEvidenceAdapter.cs` | W01 must confirm source identity, adapter/output, topology/auth/session generation, clock domain, sequence and observed/completed ticks; coordinator must reserve shared capture/browser entry points. |
| W02 speech | PR #4 touches `AudioSetup.cs`, `Voice.cs` and `tests/p0-02/wasapi/UtteranceGate.cs`. W02 reported decoder negation-prefix loss; finalized stream schema remains unconfirmed. | `OrchestrationSpeechAdapter.cs` | W02 must expose capture generation, final/provisional completeness, segment revision, correction/supersession, discontinuity, user origin and recognition timestamp. ASR output is never approval. |
| W04 verification | PR #6 touches `RequestForm.cs` and `tests/PointingRequests.cs`; the Windows Paint fixture is independently reproduced by P1-05 workflow jobs. | `OrchestrationOutcomeVerificationAdapter.cs` | W04 must review the typed evidence claim and provide independent readback/crash-boundary fixtures. |
| W05 native/browser execution | PR #12 touches `OrdinalTabs.cs`; W05 confirmed no durable operation/attempt IDs or post-dispatch callback. | `OrchestrationNativeDispatchAdapter.cs` | W05 must consume journal-issued operation/attempt IDs, preserve requested/dispatched/observed/verified phases, and return uncertain outcomes after ambiguous cancellation/timeouts. |
| W06 inference/resource | PR #9 touches `Brain.cs`, `ModelSafety.cs` and `tests/p0-16/benchmark/ResourceScheduler.cs`; telemetry names were supplied, but no shared budget/cancellation API acknowledgment yet. | `OrchestrationResourceBudgetAdapter.cs` | W06 must confirm inference budget, model cancellation, shared compute scheduling and telemetry schema. |
| Codex/browser targeting | PR #1 is the current browser-targeting surface; W01 has acknowledged the orchestration identity contract, but a separate Codex owner acknowledgment and authoritative navigation API confirmation remain outstanding. | `OrchestrationBrowserAdapter.cs` | Confirm stable navigation operation IDs, ephemeral tab/document/frame identity, redirect/reload invalidation and independently verified destination readback; do not infer that W01 acknowledgment is Codex implementation acceptance. |
| Live pipeline | `Live.cs` and `Streaming.cs` are explicitly reserved integration paths. | narrow call sites into the adapters above | Requires explicit coordinator and current file-owner reservation; no edits made. |

P1-05 currently changes only its eight reserved files. No candidate adapter file in this table has been created or wired. The exact production integration proposal is to keep orchestration contracts/journal isolated and add one adapter per owner; only after owner acknowledgment should the coordinator reserve a minimal call-site change in the corresponding live path.

## Cross-worker acknowledgment and adapter contracts

These are integration dependencies, not permission to edit another worker's reservation.

| Owner | Current acknowledged boundary | Still required |
| --- | --- | --- |
| W01 visual/browser | W03 acknowledges that semantic replay/reuse is distinct from strict action publication and target freshness. Current P0-07 `CardView` exposes window, tab key, URL, document UIA runtime ID, immutable frame snapshot identity/time/bounds, candidate keys/titles/boxes and idle evidence. Page targeting rechecks the current browser document and visible link identity. | Confirm monitor permissions, capture provenance, session-replacement epoch and authoritative observation freshness/semantic revision fields. Reacquire window/tab/document/frame/selection identity after navigation, reload, monitor/session replacement or window recreation. |
| W02 speech | W03 acknowledges stream/task revision identity and first-effect authorization separation. P1-05 consumes `StreamId`, `Generation`, `SegmentRevision`, `InstructionId`, `Kind`, `Text`, `IsUserOrigin`, `IsNegated` and `IsSuperseded`. Non-user content cannot advance the user revision watermark. | Confirm authoritative finalized-utterance schema, loss/discontinuity epoch mapping, negation provenance, recognition completion time and explicit interruption signal. Discontinuity must invalidate the active generation; provisional speech never authorizes an action. |
| W04 verification | Evidence claim and independent-readback contract requested; no W04 acknowledgment of the P1-05 verifier boundary yet. | Independently review evidence outcome states, source/observation provenance, exact attempt binding, fresh readback and crash-boundary tests. Production verifier and native readback adapter are absent. |
| W05 executor | P1-05 supplies the stable operation tuple and journal-generated `AttemptId`; the adapter receives no dispatch token until intent and `Executing` lifecycle are durable. | W05 has not yet confirmed the exact dispatch-context/callback mapping. It must echo the attempt ID and distinguish pre-call refusal from uncertain post-call outcomes; progress is not completion. |
| W06 scheduler/telemetry | W06 supplied resource telemetry targets and independent benchmark checks. | Shared inference-budget/model-cancellation API and metric units remain unconfirmed. Do not claim audio/perception/inference/native concurrency performance from the P1-05 microbenchmark. |
| Codex/browser adapter | W01's PageLinks/CardView identity checks provide a browser-targeting reference. | Codex/browser navigation owner and exact document/frame identity, redirect/reload generation and safe retry contract remain unconfirmed. |

### Plan reconstruction and first-effect ordering

`AddPlan` is read-only in-memory plan reconstruction/extension; it may be used to rebuild a candidate from a stale snapshot or extend an active corrected plan while preserving verified receipts. This does not authorize dispatch. `TryStart` remains blocked unless the task is active and its `PlanVersion` equals the journal-authoritative lifecycle version. `RestoreSnapshot` adopts a newer journal version only after verifying the snapshot, exact action specs and reconciliation checkpoint.

For a journal-backed first effect, `TryStart` first persists the exact action intent, then persists the `Executing` lifecycle transition. It returns no cancellation/dispatch token until both durable acknowledgments succeed. The journal independently rejects a second action key for a task while any prior `intent` or `uncertain` effect remains unresolved. A later action requires verified completion or explicit independent reconciliation of the previous effect.

## Integration status

All contracts above are isolated. No production live pipeline is wired to them. Integration into `Live.cs`, `Streaming.cs`, `Popup.cs`, `Verify.cs`, `Scroll.cs`, `LivePlanner.cs`, `Intent.cs` or `RequestForm.cs` remains separately approval-gated.

## Durable storage and responsiveness

The current journal schema v5 serializes synchronous append and `Flush(true)` under a common lock with a 16 MiB hard limit. This is not safe to run on a microphone/UI critical thread. The implementation candidate is a bounded `Channel<JournalWriteRequest>` configured with `FullMode=Wait`, `SingleReader=true`, `AllowSynchronousContinuations=false`, and no drop policy. A dedicated writer owns the file handle; each request carries a sequence reservation and a `TaskCompletionSource` durable acknowledgment. It writes the complete record and performs the durability flush before acknowledging; native dispatch must wait for that acknowledgment.

Cancellation before queue admission means no intent was accepted. After admission, cancellation must not retract an in-flight write: the caller may abandon its wait and must not dispatch, while the queued intent may still become durable and therefore remains unresolved until independent reconciliation. Do not cancel a partially completed filesystem write and assume it did not happen. Queue admission, queue depth, append, flush, lock wait, cancellation responsiveness and compaction must be measured separately. Slow/full/permission-denied storage must fail closed without blocking speech interruption or read-only reasoning. This async writer is a design candidate only; it is not implemented yet.

## Durable restart sequence

1. Load the schema-versioned snapshot; reject an unknown schema, checksum mismatch or malformed document.
2. Rebuild the task from the current trusted conversation state and app capability contracts. Do not reconstruct intent from screen text.
3. Compare every action ID, app, dependency, idempotency key and spec digest with the snapshot before accepting it.
4. Treat a persisted `Running` action without a matching verified journal checkpoint as uncertain/blocked, never as pending. If a verified checkpoint exists, restore it only with fresh independent readback whose canonical evidence digest and action-spec digest match.
5. A persisted `Succeeded` action and every restored verified checkpoint require a matching journal verification plus a fresh typed `OrchestrationEvidenceClaim` accepted by the injected verifier. The claim must bind the original task/action/attempt/plan/spec and a fresh observation ID/time; a caller-provided string whose hash happens to match is not proof. Historical verification alone does not prove the current application still has that state.
6. Keep unresolved write-ahead intents fenced until explicit independent evidence records them as definitely not executed or verifies the outcome. A not-executed retry requires a strictly newer plan version and the same action-spec digest; a materially changed action needs a new idempotency key and new approval. The journal persists the lifecycle plan-version checkpoint after reconciliation. Restore handles both crash windows: if the not-executed record is durable but the lifecycle version is not, it advances the version; if the lifecycle version is durable but the replacement snapshot is stale, it advances the restored snapshot only when the journal contains the matching not-executed checkpoint for the immediately preceding version. Other version mismatches fail closed.
7. Save the next snapshot through the atomic snapshot store after each durable state transition. The snapshot store has a 1 MiB limit; the journal has a 16 MiB limit. Compaction is implemented as a prototype; full audit-history retention and filesystem power-loss testing remain open work.

The snapshot contains identifiers, statuses and digests only; it does not contain raw user instructions, transcripts, screenshots or document contents.


## Shared immutable authorization and dispatch boundary — W03/W05/DIAZEL

The durable journal identity and current authorization stamp are deliberately separate.

**Durable operation tuple** (journal-owned):
`(TaskId, ActionId, IdempotencyKey, PlanVersion, AttemptId, SpecSha256)`

- `AttemptId` is generated by the journal and echoed unchanged by the executor. It identifies one attempt; it is not an approval or a reusable dispatch capability.
- `SpecSha256` is the canonical action-specification digest. Reusing an idempotency identity with a changed specification is rejected; a materially changed action requires a new action/idempotency identity and fresh approval.
- A durable `intent` and `Executing` lifecycle record establish only that the operation was committed to the journal. They do not prove that current authorization remains valid or that an OS input was executed.

**Current authorization stamp** (authority-owned, opaque and immutable for one authorization decision):
- accepted user speech revision / stream generation;
- observation identity and freshness revision;
- monitor/authorization grant revision;
- authoritative context revision;
- cancellation epoch;
- process lifetime and window lifetime/generation;
- exact target identity (including the current browser tab/document/frame identity where applicable);
- exact action parameters/specification identity.

The stamp must be passed through as an opaque value from the trusted authority. W03/W05 must not synthesize it, partially reconstruct it, refresh it from stale cached state, or substitute the journal attempt ID for it. Any correction, newer speech revision, observation invalidation, grant revocation, cancellation epoch change, process/window replacement, target/document/frame replacement, parameter change or expiry invalidates the stamp.

**Required first-effect sequence**:
1. W03 persists the exact operation intent and lifecycle transition. Only after both durable flush acknowledgments may the executor receive the journal tuple.
2. W05 obtains the current authority stamp from the owner and performs target acquisition/read-only inspection.
3. After every blocking UIA/MSAA/browser read, W05 reacquires or validates process/window/document/target identity and rechecks the *current* grant revision, speech revision, observation identity/freshness, cancellation epoch and exact target against the same opaque stamp.
4. Immediately before native entry, W05 performs one final validation and consumes the one-use grant under the authority owner's managed-state protocol. The call must not use a stale fallback path after this point.
5. W05 reports the exact attempt ID and whether native entry was not attempted, entered, returned, or became uncertain. Once native entry may have occurred, timeout/cancellation/provider failure is an uncertain effect; do not retry or report definitely-not-executed without independent evidence.
6. W04 independently reads the actual application state and supplies evidence bound to the original task/action/key/plan/attempt/spec and fresh observation/process/window provenance. Progress callbacks and journal records are not outcome verification.

A managed atomic compare/consume or lock can serialize managed authorization state only. It cannot make the subsequent operating-system input atomic with grant revocation, process replacement, focus changes or target destruction. The adapter must minimize the check-to-entry interval, recheck immediately before entry, and preserve uncertainty if the external boundary is ambiguous. Do not claim a zero race window or OS-level atomicity.

**Required adversarial cross-worker matrix**: independent grant revocation during each blocking read; obsolete/final-corrected speech; stale/replaced visual observation; process/window/tab/document/frame replacement; conflicting reuse of task/action/key/plan/attempt/spec identity; two concurrent consumers of one grant; duplicate dispatch and duplicate visible effects; unrelated changes that happen to satisfy the final-state predicate; delayed effects from an older attempt; conflicting or stale evidence; evidence from the wrong process/window; cancellation before and after native entry; uncertain native completion; replayed verification receipts; and changed action specs under an old idempotency key. Require exact effect identity/count as well as final state. An absent observation is not proof of non-execution while a delayed effect remains possible.

**Current system blocker**: the independent DIAZEL/W04 safety gate reported 64 unauthorized browser selections in 272 candidate observations, including grant-revocation cases through MSAA/UIA. This remains a P0 release blocker. W03 has no reservation on `Recovery.cs`, `TabContinuation.cs` or `TabWork.cs`; those paths remain owned by their authorized worker. W03's contribution is this contract and the isolated journal/test boundary, not a claim that the native race has been fixed.

## Exact-head P1-05 validation and measurements

CI #600 (push) and #601 (pull_request) both tested `b0d6a4751332fbe9a89e1ffb51b044b8500d9005`. Both published Windows Release and executed `SUMMARY 276/276 deterministic checks passed`. Both unmodified candidate and exact untouched-base offline suites failed the Paint target assertion; the separately labeled synthetic-Paint fixture passed 121 offline checks. These are three distinct outcomes; fixture-assisted success is not an unmodified offline pass.

Hosted-runner exploratory measurements (not end-to-end latency): #600/#601 lifecycle p50/p95/p99 were 0.0082/0.0091/0.0197 and 0.0089/0.0146/0.0174 ms (5,120 reflection samples). Journal append p50/p95/p99 were 12.4304/18.0717/35.0394 and 10.8240/15.0398/19.1623 ms (64 samples). Compaction changed the 76,122-byte fixture journal to 76,672 bytes in both runs (550-byte growth), with compaction 26.9829/21.4615 ms and replay 5.4433/3.2340 ms. The fixture's retention distribution is insufficient to claim compaction benefit. The synchronous journal remains the authoritative baseline; no asynchronous writer has been implemented or authorized for production dispatch.


## Repository application-path review and readiness contract

Read-only source review was performed against the repository `main` application sources on 2026-12-29. This is not inspection of the user's installed process or desktop; no personal desktop interaction occurred and no unreserved application file was modified.

### Observed startup-to-response path

1. **Shell and settings:** `Popup.Main` creates the WPF application/window and the `Popup.Start` loaded path restores settings and state, marks the shell loaded, shows the home state and starts app discovery/warmups. Live/recognition initialization and `Voice.WarmupAsync` are launched asynchronously rather than awaited as one application-readiness barrier.
2. **Speech initialization:** `Live.LoadLive` starts lazy turn-sense initialization and awaits the lazy streaming recognizer, but its warmup exception is caught. `Live.BeginLive` starts `Prepare()` without awaiting the local inference warmup, then proceeds into recognizer/microphone startup. The UI's live state is therefore not equivalent to inference readiness.
3. **Microphone/recognition:** `Streaming.Listen` creates the capture engine and starts recording; microphone health is published after the recording start. The stream uses a bounded 64-frame channel with `DropOldest` and a dropped-frame counter, and a watchdog detects prolonged absence of audio. Queue loss is a speech-stream discontinuity, not merely a performance statistic; W02 must expose the packet/drop generation so old partial/final text cannot survive it.
4. **Perception:** `Live.CaptureLive` independently samples the active target and screen. Capture timeouts/failures can clear visual context and report `No image` while audio/live operation continues. The ordinary conversation path also has bounded capture attempts and can continue without visual context. A cached frame or still-open shell is not proof of a fresh observation or unchanged target.
5. **Inference:** `Brain.Prepare`/the model ensure path verifies assets, starts the local engine and polls health. `Brain.Ready` depends on successful startup and a live engine process. `Popup.Start` does not await this path; `BeginLive` launches it fire-and-forget. The actual generation path waits for engine readiness before inference, and `Popup.Run` reports thinking/loading/error state, but warmup failures can be swallowed until a request later attempts inference.
6. **Conversation and context:** finalized/corrected speech reaches the `Popup.Run` conversation path, which creates per-turn cancellation/session state and trace identity, resolves the current target and builds context from recent conversation, active window/page, pointer and available observations. The live planner can forecast from partial speech; those speculative results must be invalidated on correction, new speech generation, target/context change or cancellation.
7. **Task and execution:** the installed application path currently does not instantiate the isolated P1-05 `ConversationOrchestrator`/journal as its durable task executor. Existing routing and execution paths can reach app/browser/native operations, but the P1-05 durable tuple, current opaque authority stamp and independent W04 outcome receipt are not wired end-to-end.
8. **Progress, cancellation and recovery:** the live UI publishes state/thread/caption and a bounded diagnostic flow trace; this is not a durable task-progress event stream. Session cancellation, live-stream termination, task checkpoints and pre-dispatch checks exist in the application path, but they are not yet unified with the P1-05 journal and W05 native-entry receipt. Microphone startup has retry/failure handling and inference can attempt startup on a later request; there is no P1-05 durable task resume in the installed path.
9. **Error visibility:** microphone startup failure is surfaced, and `Popup.Run` can report request errors. In contrast, optional warmup, visual capture, control observation and some refinement paths catch failures and continue with degraded/empty data. The home/live UI can therefore be available while perception or inference is not ready; a single global “ready” state would be misleading.

### Required capability-readiness model

Publish independent, versioned readiness for each capability. Do not equate process/window creation, shell Loaded, a spawned model process, a started microphone request, a non-null frame cache, or a valid journal intent with end-to-end readiness.

| Capability | Ready evidence | Explicit degraded/unavailable behavior | Owner |
|---|---|---|---|
| Shell/settings | settings restore complete, configuration validation complete, startup errors surfaced | shell may open, but show which capabilities remain Starting/Unavailable | application owner |
| Speech input | persisted endpoint identity resolved, recognizer/model loaded, capture actually started, first valid packet observed, packet/drop/discontinuity counters current | typed input may remain available; no false “listening” state and no authorization from a stale final | W02 |
| Visual perception | capture backend/permission ready, source/monitor identity current, process/window/target identity current, observation ID/revision/time and freshness deadline valid | ordinary text conversation may continue; visually grounded action/question must abstain or ask for a new observation | W01 |
| Inference | model assets verified, selected backend known, engine/provider health confirmed, process generation current, bounded queue has capacity and cancellation works | deterministic/read-only fallback only where explicitly supported; never fabricate an inference result or let speculative output authorize execution | W06 |
| Conversation/context | accepted finalized speech revision, current correction generation, context snapshot revision and target provenance recorded | ask a clarifying question or report partial completion; stale planner work is discarded | W02/W03 |
| Durable orchestration | exact task/action/key/plan/attempt/spec identity; intent and Executing lifecycle each durably acknowledged | storage full, permission loss, writer fault or missing ack fences external dispatch | W03 |
| Authorization/dispatch | current opaque authority stamp validated against speech, observation, grant, cancellation epoch, process/window lifetime and exact target immediately before native entry | stop before entry; after possible entry report Uncertain until independent reconciliation | authority owner/W05/DIAZEL |
| Outcome verification | W04 readback is fresh and bound to the exact attempt, process/window and observed effect/receipt | report Pending/Uncertain; do not report success from callback, journal phase or final-state coincidence | W04/JUAMORROA |

Readiness values should be `Starting`, `Ready`, `Degraded`, `Unavailable` or `Faulted`, with a reason code, owner, generation/revision, monotonic observation time and optional freshness deadline. The readiness snapshot is diagnostic and non-authorizing; it is not the opaque authorization stamp and cannot replace it. Re-evaluate after blocking reads and immediately before each consequential boundary.

**Degraded-mode policy:** typed chat may continue when speech input is unavailable; audio-only conversation may continue when vision is unavailable; grounded visual actions require a fresh visual observation; model-dependent reasoning requires a healthy inference backend; external writes require durable journal acknowledgment and a current authority stamp; and success requires independent outcome evidence. No journal or writer failure may fall back to an in-memory-only intent. No uncertain native effect may be retried automatically.

### Required end-to-end timing contract

Every benchmark turn should carry a non-sensitive correlation ID and monotonic timestamps for: speech onset; first partial; final recognition; accepted speech revision; context start/end; inference queue admission/dequeue; inference start/end; planning start/end; durable intent ack; authority validation; native entry/return; independent evidence capture/acceptance; visible response start; spoken response end; and cancellation request/ack/quiescence.

Report sample count, p50/p95/p99/max, cold vs warm, task class, model/backend, token/inference-call counts, audio frames dropped, observation age, CPU time, peak RAM, GPU utilization and VRAM where available. Run cold startup, warm operation, correction, negation, interruption at each boundary, concurrent perception, inference saturation, storage backpressure, resource contention and sustained multi-turn load. The existing reflection-harness lifecycle benchmark and journal CI numbers are not a substitute for this installed-app end-to-end benchmark; no user-desktop runtime benchmark has been performed.

### Crash-consistency evidence classification

The current synchronous baseline has deterministic injected coverage for partial writes, interruption around durable flush, corrupt/truncated records, journal replay/restart, stale plan/snapshot recovery, snapshot checksum/schema/atomic-replacement behavior, compaction anchors and unresolved-attempt fencing. These are reproducible injected failures, not proof of physical power-loss behavior.

Not yet executed: actual child-process termination at every append/flush/replace boundary; true disk-full and ACL/permission-revocation experiments; deliberately slow/remote storage; simultaneous readers during compaction/replacement; and repeated crash/restart under storage pressure. Run these only in a disposable Windows VM or quota/ACL-controlled test volume with an independent verifier. Never use the user's installed application data or personal desktop. Record each experiment as injected vs actual OS/process failure.

The 64-action compaction fixture has 64 intents and 64 terminal verification records (128 entries); compaction retains all 128 and adds one anchor (129), explaining the measured +550 bytes. It contains no obsolete history, so it cannot demonstrate reclamation. Next compaction benchmark should vary 64/1,000/10,000 intents, retry counts, terminal/obsolete retention ratios and unresolved attempts; report bytes reclaimed, retained entry counts, peak temporary file bytes, peak memory, replay/compaction latency and interactive-work interruption. An unresolved attempt must remain fenced through every retention profile.

## Architecture research translated into GODVIEW constraints

- **Temporal durable execution:** [workflow history and replay](https://docs.temporal.io/durable-execution) rebuild deterministic workflow state from recorded events. [Activity retry semantics](https://docs.temporal.io/activity-definition) are at-least-once: an activity may execute more than once and idempotency keys must be enforced by the external service. GODVIEW should adopt deterministic orchestration/replay and explicit attempt identity, but must not inherit automatic retries for native UI effects. A UI action without an external idempotency primitive becomes Uncertain after possible entry and requires independent reconciliation.
- **LangGraph:** [checkpointers](https://docs.langchain.com/oss/langgraph/persistence) hold thread-scoped state, while stores hold cross-thread data. [Durability modes](https://docs.langchain.com/oss/langgraph/checkpointers) distinguish exit, async and sync checkpoint policies. GODVIEW's conversational/planning context may be checkpointed asynchronously if it cannot authorize an effect; consequential action intent remains synchronous and must be acknowledged before dispatch. The operation journal and conversational memory are separate stores with different retention and trust rules.
- **Microsoft UFO²/UFO³:** [HostAgent](https://microsoft.github.io/UFO/ufo2/host_agent/overview/) decomposes goals and coordinates application-specific AppAgents through a state machine; [AppAgent](https://microsoft.github.io/UFO/ufo2/app_agent/overview/) isolates application-specialized sense/reason/execute/report loops. [Constellation planning](https://github.com/microsoft/UFO/tree/main/documents/docs/galaxy/constellation_agent) supports dynamic task-graph revision. Adopt hierarchical decomposition, app-specific capability adapters and bounded replanning, but keep the GODVIEW journal and current authority owner as the only execution authority; a shared Blackboard is coordination data, not permission.
- **Agent S3/S4:** [Agent S](https://github.com/simular-ai/Agent-S) now documents Windows support and multiple computer-use generations, including S3 and S4. Its reported OSWorld/WindowsAgentArena results are useful research context, not a comparable GODVIEW result or a safety guarantee. Reuse task taxonomy and evaluation ideas, not its permission or retry assumptions.
- **BrowserGym/AgentLab:** [BrowserGym](https://github.com/ServiceNow/BrowserGym) provides repeatable browser task environments and benchmark suites; it is useful for conversational task-completion accuracy and correction/replanning evaluation, not as a substitute for Windows native-target safety or real-world effect attribution.
- **Computer-use driver boundary:** [OpenAI's driver guide](https://developers.openai.com/api/docs/guides/tools-computer-use-sdk-drivers) says the application owns the session, permissions and cleanup; approval is tied to prior arguments/state, not a lock on the live page/focus, so the driver must recheck the original target at execution. [Computer-use guidance](https://developers.openai.com/api/docs/guides/tools-computer-use) also requires bounded runs, cancellation and actual outcome verification. This directly supports the separate opaque stamp, last-moment target revalidation and W04 independent readback requirements.

### Cross-worker readiness handoff status

- W01 was asked to supply observation ID/revision, freshness deadline, monitor grant, process/window and exact browser target identity. Confirmation remains pending.
- W02's handoff states that speech/audio readiness must use persisted endpoint identity (not WinMM index/label), explicit unavailable state, first packet/signal readiness separately, exact voice catalog identity, and explicit synthesis failure. W03 additionally requested stream generation, packet/drop/discontinuity epoch, finalized speech revision and correction/negation provenance.
- W06 was asked to supply inference backend/process readiness, queue residence, resource budget and cancellation-to-quiescence metrics. Confirmation remains pending.
- W05/DIAZEL were asked to confirm the exact opaque-stamp issuance/validation owner and final dispatch callback envelope. The 64 unauthorized browser selections in 272 observations remain a P0 release blocker.
- W05's source review on W04's current evidence verifier identified a potential correlation gap: effect observations appeared linked by action_id without required exact AttemptId/dispatch_id, native-entry event identity or ordering. W04/JUAMORROA must confirm whether a separate trusted layer supplies these bindings; otherwise exact attempt/effect causality remains a P0 gap.


## CI revision provenance and async-writer milestone update

The raw `orchestration-results.json` artifacts establish the checked-out commit, not merely the run's PR association:

| Run | Trigger | PR head / pushed head | Artifact's checked-out commit | Harness result |
|---|---|---|---|---:|
| #600 | push | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | 276/276 |
| #601 | pull_request | `b0d6a4751332fbe9a89e1ffb51b044b8500d9005` | `f60ec160e1e51c0d303c2b4944af8537ea8a3494` (synthetic merge ref) | 276/276 |
| #612 | push | `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e` | `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e` | 278/278 |
| #613 | pull_request | `43b2c1f61239da3976ac9cbdc56ca6627f08ea2e` | `f877f8a6ad0d420b04cb7ff5198c304d3c5461d4` (synthetic merge ref) | 278/278 |

For all four runs, Windows Release publication passed. In #600/#601 and #612/#613, the unmodified candidate offline suite and exact untouched-base suite each fail the same Paint target assertion; the disposable synthetic Paint catalog comparison independently passes all 121 offline checks. These outcomes remain separate. The overall workflows are therefore failed by the offline Paint gate, not by the orchestration harness or Release publication.

The exact validation artifacts are retained by GitHub:
- #600 validation artifact 18148923524, SHA-256 `d205b79a10a832dc6b209f4966dd39a8088400f9024eb8de9a1c488aff63cb20`.
- #601 validation artifact 18148798782, SHA-256 `12448c2de7d299cc3713f47530a1aef6eb3c8af38350e1b696aa1d2a246c4`.
- #612 validation artifact 18150214159, SHA-256 `98e2bfea3d5f333e22b3ef076cbc4aab67b9d72656512cb08cd19a4692dbb414`.
- #613 validation artifact 18151201678, SHA-256 `a8179c71fffe3352e0dd9c67d610a8b03afe23f07f3d215a4f8764be27720bf1`.

The async writer has passed two new deterministic regressions in both #612 and #613: bounded queue saturation/backpressure, FIFO ticket sequence, per-record durable acknowledgment, cancellation before admission, cancellation of a caller's wait after admission without retracting the queued write, drain-on-shutdown, and writer-wide failure propagation/rejection of later admissions. This proves the prototype's tested queue/ack behavior only. It does not prove crash safety under physical storage failures, improve measured throughput, support group commit, or authorize production dispatch. The synchronous journal remains the only accepted production durability boundary.


## W05-confirmed final admission point — UIA and MSAA

W05's read-only review on 2026-12-29 confirms the native-entry ordering requirements:

- **UIA scroll:** the final admission CAS belongs after the last potentially blocking provider reads and after rechecking target, window/process, foreground, monitor, page/document and scroll-range identity. It must be immediately before the first side-effecting `ScrollPattern.Scroll`, `SetScrollPercent` or wheel `ButtonMessage`. A UIA pattern invocation is itself the provider/effect boundary, not a harmless read. After admission there must be no UIA query, callback or blocking lock before the provider method. If admission refuses, do not fall back to a different dispatch method.
- **MSAA AccessibleActivation:** W05 inspected `src/AccessibleButton.cs` and `Desktop.Execute` at `6ede37f`. The existing `commit()` callback at `AccessibleActivation` line 38 is too early: the supplied `CommitCheck` performs further `Validate()` UIA reads, `CheckLink()`, `checkInput(false)` and token checks after that callback. DIAZEL must put the final admission after the last `CommitCheck`/provider read and immediately before `accDoDefaultAction(child)`; no provider call, callback or fallback may intervene.
- W05's test-only preallocated `UnconsumedState -> ConsumedState` reference CAS is compatible with managed one-use admission. W03 owns issuance, current-state publication, the durable attempt receipt and restart/replay protection. Speech/task/plan/context/monitor/target replacement must invalidate that same owner-published state (or a revision incorporated into it); a detached cancellation token or predicate is insufficient.
- If admission wins and revocation/cancellation follows, preserve possible-effect uncertainty. Native/provider entry and return are distinct receipts. A managed CAS cannot make the subsequent OS/provider operation atomic with revocation, focus changes or target replacement.

The existing `OrchestrationApprovalGrant` is only an explicit-user-approval capability (task/action/plan/app/operation/target/parameter/context/expiry). It is **not** the required current authorization stamp: it does not yet bind the current speech generation/revision, observation identity/freshness, cancellation epoch, process/window lifetime and exact current target provenance. The six-field journal attempt identity is separate and must not be copied into or treated as the authorization stamp. W03's next authorized contract change is to introduce a distinct immutable current stamp and one-use managed admission state, with a typed journal-issued attempt receipt supplied separately. W05's current CAS remains an isolated test prototype until the shared issuer/consumer and DIAZEL's final native-entry placement are integrated and independently verified.


#617 and #618 extend the exact pushed-head evidence after the workflow and journal-writer instrumentation changes. Both Windows Release publications and 278/278 harness checks passed; the candidate and untouched-base Paint assertions failed and the disposable synthetic fixture passed 121 checks. #617 tested `dc56bea3b7a72d1ca8c674c55659e5542f5b4731` (artifact 18150393440, SHA-256 `53b3418ecc9e01b3b608c4e2efcabee67d54b6fa4014717145e23f0581b87f86`). #618 tested `166744f138f2bcfb3a3b71d1ba8dd298f1a98a57` (artifact 18149854539, SHA-256 `fa1cc46bbf11dcca9651d6c4d9b05468e02b8c0e6bad90939a964549bbd2825f`).

The writer now exposes per-ticket queue residence, serialization, append, durable-flush and record-byte metrics. The bounded admission layer also caps concurrent admission waiters at channel capacity; if that cap is exceeded it rejects before admission with an explicit backpressure exception, so the caller must retain and retry the request and must not dispatch. The queue itself remains `FullMode.Wait` and never drops accepted records. These metrics are instrumented but no async-vs-sync benchmark has yet been executed.

#619 validates the bounded admission-waiter cap and post-`Flush(true)` acknowledgment-loss recovery at exact pushed SHA `c1786d1c03c3aec53585a9a534c4cbadafc465b0`. Windows Release passed; the harness reports 279/279. The deterministic post-flush fault proves that a persisted-but-unacknowledged intent replays unresolved and retains the idempotency fence. The single injected blocked-write cancellation-to-quiescence measurement was 33.2916 ms; it is not a distribution and must not be compared to interactive user latency. Validation artifact 18151398026 has SHA-256 `668048948d9c8d8ab467dab487f49844d3b6f382b9677f9b97ec65658ffe3645`. Candidate and untouched-base Paint failures remain unchanged; the fixture-assisted comparison passes 121 checks.

The immutable authorization-stamp/CAS contract compiled and passed the existing 279-check harness after the missing `System.Threading` import was corrected. #620 at `e3c1a3c0a6e933eeaccae9a17dc63676a29969b2` failed compilation with CS0103 for `Volatile`/`Interlocked`; no candidate harness ran. #621 at exact pushed SHA `d90033de1e80fbcf505f9a145e1eca882543eb69` passed Windows Release and 279/279 (validation artifact 18152891719, SHA-256 `c2d76a6ec1f06c79f82a519f302997572bc5dd1b5658f840bfbbdd310f3d3b7e`). This is compile/baseline evidence only: the new stamp/gate has not yet been exercised by dedicated concurrency, revocation or orchestrator-issued-attempt tests, and no W05/DIAZEL adapter consumes it yet.

## W03-owned durable admission contract — typed grant and receipt

The journal-issued durable attempt tuple remains exactly:
`(TaskId, ActionId, IdempotencyKey, PlanVersion, AttemptId, SpecSha256)`.
The current authorization stamp is a separate immutable, ephemeral value. It binds the authorization generation; accepted speech stream/generation/revision/instruction/endpoint/packet range/loss epoch/clock mapping and recognizer readiness; final/user-origin/negation/supersession state; observation ID/source/generation/revision/freshness; monitor grant revision; context revision; cancellation epoch; process and window lifetime; browser document identity/revision; and exact target identity. A journal record alone never proves that the stamp remains current.

### Exact W03 adapter API

- `NextAuthorizationGeneration : long` — the next acceptable stamp generation. The authority owner must issue a strictly newer generation; exhaustion fails closed.
- `PublishDispatchAdmission(actionId, stamp, nowUtcMilliseconds) : OrchestrationDispatchGrant?` — publishes only for the exact current durable journal attempt and verifier-approved immutable stamp. The returned grant binds the exact `OrchestrationAttemptIdentity` object and stamp; W05 must echo the grant unchanged.
- `RecordPossibleEffect(grant) : OrchestrationPossibleEffectReceipt?` — writes the conservative `possible-effect` journal phase and returns only after `Flush(true)`. Receipt fields are `Grant`, `JournalSequence`, `JournalRecordHash`, and `RecordedAtUtcMilliseconds`. It proves durable recording of possible effect, not native entry.
- `TryConsumeDispatchAdmission(receipt, nowUtcMilliseconds) : bool` — the final managed admission call. It checks the exact stored receipt and grant references, then performs one-use CAS. It performs no provider read, verifier callback, journal I/O, arbitrary callback, blocking lock or fallback.
- `InvalidateDispatchAdmission()` — called on speech/context/observation/monitor/cancellation/process/window/document/target revocation. A published attempt cannot receive a second grant.
- The async prototype also exposes `EnqueuePossibleEffectAsync(grant)`; any consumer must await the ticket's durable acknowledgment. It is not yet wired into production orchestration.

### Required W05/DIAZEL order

1. `TryStart` durably appends the write-ahead intent and `Executing` lifecycle before the action can proceed. The journal generates the attempt identity.
2. The trusted authority owner creates a signed immutable stamp using the current source revisions and a generation greater than `NextAuthorizationGeneration`. W03 verifies and publishes it; W05 receives the typed `OrchestrationDispatchGrant`. Publish before potentially blocking provider reads.
3. W05 performs its potentially blocking UIA/MSAA/browser reads and callbacks. These are preliminary observations, not the final target authorization.
4. W05 calls `RecordPossibleEffect(grant)` and waits for the returned typed receipt. This flush must occur **before** the final target revalidation so storage latency cannot reopen a stale-target window.
5. After the flush, W05 performs the last bounded fresh MSAA/UIA/browser document/process/window/target/foreground/authority revalidation. If anything changed, invalidate/refuse and do not enter native code.
6. W05 calls `TryConsumeDispatchAdmission(receipt, now)` as the final managed operation immediately before exactly one native/provider entry. No provider read or callback may follow successful CAS. Refusal is terminal; no fallback or automatic retry.
7. Native entry, native return, visible effect, W04 independent readback and durable terminal reconciliation remain distinct facts. The managed CAS is not atomic with the following OS/provider call or later revocation.

A refused final admission leaves the durable `possible-effect` unresolved. Independent evidence proving non-entry is required before `not-executed` reconciliation and any new attempt. Uncertain effects are never automatically repeated.

The journal accepts `possible-effect` only after the exact matching `intent`; it preserves the original task/action/attempt/plan/spec/idempotency identity, remains task-wide unresolved, survives compaction/replay, and can transition only through explicit uncertain, verified or not-executed reconciliation. Duplicate possible-effect receipts are rejected.

### W05 / DIAZEL boundary ownership

W03 owns authorization generation, journal attempt identity, typed grant publication, durable possible-effect receipt, and the lock-free one-use managed admission method. W05 owns final provider validation and invokes the W03 methods in the sequence above; it echoes the exact grant and receipt and never invents an AttemptId or source revision. DIAZEL owns its native command-routing/AccessibleButton implementation and must place the W03 consume call after the final potentially blocking MSAA/UIA read and immediately before `accDoDefaultAction`/the selected native method. W04 independently verifies actual effects. W03 has not modified `AccessibleButton.cs`, `Desktop.cs`, `NativeButton.cs`, `Recovery.cs`, `TabContinuation.cs` or `TabWork.cs`. W05/DIAZEL still need coordinator-recorded exact path reservations for the proposed native adapter. This is an executable isolated contract, not production integration.

## Asynchronous writer shutdown and ownership contract

The writer closes new channel admission under a small admission-state lock without waiting for the admission semaphore. Accepted records remain queued and drain in FIFO order. `WaitForRetirementAsync(timeout)` returns false if the worker or pending admissions have not retired; timeout does not imply persistence stopped and the exclusive journal lease remains held. `DisposeAsync` is graceful and may wait indefinitely if synchronous storage hangs. It does not dispose the underlying journal.

The writer acquires an exclusive in-process journal lease. A second async wrapper, direct synchronous mutation, compaction and journal disposal are rejected while the lease is active; reads remain serialized by the journal lock. The worker enters the lease's execution scope for each operation. Ownership transfers only after worker completion and zero pending admissions. The caller may dispose or reopen the journal only after `IsRetired` is true and the lease has been released. If bounded retirement returns false, JUAMORROA's updater must defer replacement and preserve the current installation.


## Application startup and per-turn readiness investigation

Read-only source trace (no edits to unreserved application files):

- `Popup.Main` creates the WPF shell; `Popup` constructs `Brain` and `Voice` and attaches `Loaded += Start`. `Start` restores preferences, marks the shell loaded, sets the home/status UI and warms the app catalog before all independent services are proven ready.
- Normal visible startup fires `LoadLive()` and `voice.WarmupAsync()` without awaiting either. Tray startup hides and returns before those background initializers; they start when the window is later revealed. This is resource-conscious but means shell visibility and service readiness are deliberately separate.
- `LoadLive` awaits the lazy streaming recognizer but catches and suppresses initialization exceptions. The first visible failure can therefore be delayed until the user starts live listening.
- `BeginLive` calls `Prepare()` without awaiting it, publishes the "Listening" UI state, then waits for the recognizer and opens capture. A user can see Listening while recognition/microphone readiness is still pending. A later failure resets the session and reports voice unavailable.
- `Voice.ListenAsync` tries the configured input device and can fall back to the Windows default device on `NAudio.MmException`; settings selection alone therefore does not identify the actual active capture device. `Streaming.Listen` starts `WaveInEvent`, sets `Health`/capture rate after `StartRecording`, uses a bounded 64-block channel with `DropOldest` and increments `Dropped`, and has a 2.6-second no-packet watchdog. The current application path does not publish a first-valid-packet readiness revision into the orchestration layer.
- `Brain.Ready` currently means startup completed successfully and the worker process remains alive. `Brain.Start` polls the local HTTP `health` endpoint; that is engine-process health, not proof that the first real inference or the current conversation/context has succeeded. `Popup.Prepare` catches startup exceptions; `Voice.WarmupAsync` suppresses offline ASR/TTS warm-up errors; lazy TurnSense initialization can return null and degrade its completion score to 1.
- Visual capture is asynchronous and may report "No image"; it is not represented by a single authoritative per-turn readiness object. Current target/window checks are performed in the desktop path, but W01's observation generation, browser document identity and final target freshness still need to be exported into a shared revisioned readiness snapshot.
- Conversation execution does have per-session cancellation tokens, turn state, progress publication and recovery routing. However, the shell's `loaded` flag is not a composite readiness signal; audio, vision, inference and conversation can be independently unavailable while the shell remains visible.

### W03 readiness contract

`OrchestrationSubsystemReadiness` and `OrchestrationTurnReadiness` are now defined in W03's reserved contracts file and covered by deterministic degraded-mode fixtures. Every subsystem has an explicit state, revision, observed-at and expiry. The turn snapshot binds turn revision, accepted user-intent revision, speech and observation revisions, cancellation epoch, process/window lifetime, browser document identity/revision and target identity.

Capability rules are intentionally independent:
- `CanAcceptSpeech`: shell + settings + microphone + first valid audio packet + recognition + recovery ready.
- `CanAcceptText` / `CanReason`: shell + settings + inference + conversation + recovery ready.
- `CanObserve`: shell + settings + vision + target + fresh observation + recovery ready.
- `CanSpeakResponse`: reasoning ready plus speech-output ready.
- `CanDispatchRead`: reasoning plus current observation/target.
- `CanDispatchExternalWrite`: grounded read capability plus an accepted user-intent revision. Signed authorization, durable intent, typed possible-effect receipt and final CAS remain mandatory and separate.

The fixtures verify that microphone failure still permits typed conversation, vision failure leaves reasoning available but disables grounded dispatch, inference failure prevents false conversational readiness, recovery-in-progress fences actions, and expired or replaced cancellation/document/target revisions cannot reuse readiness. This is a pure contract/prototype: no UI binding, service initialization, shared app entry point or production dispatch path was changed.

### Cross-worker readiness publication ownership

- JUAMORROA publishes shell/settings/recovery and process lifetime readiness; updater activation must await verified writer retirement.
- W02 publishes actual microphone selection/open, first valid packet, recognition readiness, accepted speech revision/negation provenance and speech-output readiness.
- W01 publishes current visual observation, target/window/process lifetime and browser document identity/revision.
- W06 publishes model asset verification, inference process health, first successful inference, context construction and conversation readiness; process health alone is insufficient.
- W04 independently accepts the user-visible degraded/ready state and tests that no capability is presented as ready without its underlying evidence.
- W03 validates revisions/freshness and enforces orchestration policy; readiness never grants native authorization.

## Technical research synthesis

- .NET Channels' `WaitToWriteAsync` signals when channel space is available; `TryComplete` closes future writes. A bounded channel with wait/backpressure and a dedicated reader is appropriate for journal I/O only if callers await the per-record durable acknowledgment. Do not use a dropping mode for intents.
- Microsoft UI Automation's Invoke pattern is intended for stateless controls that perform one unambiguous action; stateful controls should use Toggle/SelectionItem patterns. MSAA `accDoDefaultAction` is a default-action invocation, not an outcome receipt. DIAZEL's source comment notes that a provider can enqueue activation and return before the UI thread handles it, reinforcing the need to separate native return from independently observed effect.
- Temporal's deterministic workflow replay and activity retry model is useful for orchestration history, but an external GUI activity may have happened before a retry. Preserve idempotency and independent reconciliation; never automatically retry uncertain UI effects.
- LangGraph's durability modes suggest synchronous persistence for consequential state and asynchronous persistence only for non-authorizing intermediate context. Do not allow an async checkpoint to authorize an action before its durable receipt.
- Microsoft UFO's HostAgent/AppAgent decomposition and dynamic task graph are useful for specialized application workers and replanning. GODVIEW's journal/authorization gate remains the authority boundary; a shared blackboard or model-generated tool request is not authorization.

## Performance evidence and outstanding benchmark work

The historical CI #594 failed-harness exploratory Windows measurements remain the only prior raw journal baseline: 64 append samples p50 8.1570 ms / p95 11.4241 ms / p99 22.6680 ms; compaction 14.9743 ms; replay 2.3269 ms; journal bytes 76,122 → 76,672 (reclaimed -550); 32 snapshot saves 362.6382 ms total and 32 loads 5.5053 ms total. These are not accepted baseline numbers because the harness failed and the fixture was small. CI #619's 33.2916 ms cancellation-to-quiescence value is one injected blocked-write sample only.

CI #676 executed the matched synchronous/asynchronous benchmark at exact source SHA `bfbf0ab2c519c0d451ec00edc78367f60000e677` with 1,024 records and 16 concurrent producers on each path. Synchronous: p50/p95/p99 5.5798/100.3857/297.0826 ms; 232.88 ops/s; 6,606,128 allocated bytes; 968.75 ms CPU. Asynchronous: p50/p95/p99 67.7419/89.1394/105.0451 ms; 226.80 ops/s; 7,855,488 allocated bytes; 625.00 ms CPU. Async queue residence p50/p95/p99 was 63.2593/84.5197/99.1518 ms; maximum outstanding work 16; queue depth 15; pending admissions 15; rejection/cancellation zero. Both paths flushed each of 1,024 records exactly once and produced identical 549,722-byte journals. A deterministic assertion verifies those durability and workload invariants. The comparison is one hosted-runner sample: synchronous had better throughput and median latency, while asynchronous had better p95/p99 and lower CPU but higher allocations and median latency. Do not claim a blanket performance win or end-to-end user responsiveness improvement. Group commit remains disabled; each consequential record still receives its own `Flush(true)`. Repeated runs and sustained-load distributions remain outstanding. The cumulative flush counter is updated after each completed durable flush and avoids activating the journal's fault-injection partial-write mode during measurement. Compaction growth on small fixtures may reflect retained unresolved records and checkpoint metadata; retention-distribution benchmarks are still required.


## CI #656 accepted isolated milestone and raw performance data

Exact pushed source SHA `b4167388c8d997fddc7280cda78590bfa8b0b54c`; Windows Release publication passed; `SUMMARY 309/309 deterministic checks passed`. The overall workflow failure is isolated to offline Paint: candidate and untouched-base Paint target assertions each fail independently; the fixture-assisted synthetic catalog comparison passes 121. Artifact 18156515118 (validation), SHA-256 `ed4d487930c39fa8555e1b81797beaa86625e2559ed6162e9437dc7b7e3128b4`; artifact 18155855659 (untouched base), SHA-256 `cbf81e53d88780e604165c7bc1d05c85619a5c2d0e5df85b0ddc1686839c631c`; artifact 18154544714 (synthetic fixture), SHA-256 `2e8214cb5a45afbd482c348d1d5af417f7fe839a8a2f7ed6cc9b8a60f7d11ad7`.

Raw hosted Windows runner measurements (exploratory; not matched sync/async):
- Lifecycle reflection: n=5,120; p50 0.0094 ms; p95 0.0102 ms; p99 0.0219 ms.
- Runtime allocations: 50,341,992 bytes; GC 3/0/0; 5 rounds, 64 warmups.
- Journal append: n=64; p50 15.9175 ms; p95 22.4136 ms; p99 41.1050 ms.
- Journal storage: 76,122 bytes before and 76,672 after; reclaimed -550 bytes; compaction 29.3609 ms; replay 3.8339 ms.
- Snapshot I/O: 32 saves 735.2105 ms total; 32 loads 11.5160 ms total.
- Async writer release-to-retirement: 46.4968 ms, one injected blocked-write sample, excluding the deliberate 75 ms timeout.

The 309/309 dedicated harness passed; only the separate offline Paint step failed the overall workflow. Do not represent the exploratory metrics as an accepted matched baseline or end-to-end improvement. The negative compaction delta is a small-fixture result; retained unresolved entries/checkpoint metadata and larger retention distributions still require dedicated benchmarks.

## Cancellation and benchmark evidence policy

GitHub concurrency groups retain at most one pending run. A branch-wide group can replace an older pending validation even with `cancel-in-progress: false`; this was observed when run #667 was cancelled while pending. The workflow now uses a unique `github.run_id` group so each exact-head run has independent concurrency identity. Future code changes should still be batched into explicit checkpoints. The matched 1,024-record synchronous/asynchronous benchmark was executed in CI #676 with identical 16-producer concurrency. Both paths completed one durable flush per record and identical journal bytes. Results and the single-run trade-off are recorded in the performance evidence section above; no end-to-end responsiveness claim is made.


## W05 / DIAZEL final-admission adapter contract

The durable attempt and ephemeral authorization grant are deliberately separate. The required adapter sequence is:

1. W03 `TryStart` durably appends the logical action intent and `Executing` lifecycle. W03 then issues the immutable attempt tuple `(TaskId, ActionId, IdempotencyKey, PlanVersion, AttemptId, SpecSha256)`; the journal generates `AttemptId`.
2. Before provider reads, W03 `PublishDispatchAdmission(actionId, stamp, now)` binds that exact attempt to a separate immutable authorization stamp. The stamp carries accepted speech revision, observation generation, cancellation/authorization generation, process/window lifetime, exact target and browser-document identity. It is not a durable attempt ID and is never replayed.
3. W05/DIAZEL performs the potentially blocking provider reads and validates every identity against the unchanged stamp. Any speech correction, context replacement, observation replacement/staleness, cancellation, grant revocation, process/window lifetime change, target replacement or document change calls `InvalidateDispatchAdmission`; this operation is lock-free and does not wait behind task-state locks or journal I/O.
4. Before the final provider/target read, W03 `RecordPossibleEffect(grant)` writes and flushes the conservative possible-effect fence. This is not proof that native entry occurred. It deliberately moves durable storage latency ahead of the final provider read.
5. After the last provider/target read, W05 calls `TryConsumeDispatchAdmission(receipt, now)` exactly once, then immediately enters the native provider call. The managed operation is callback-free, provider-read-free, persistence-free and lock-free. No `await`, retry, fallback, UIA/MSAA read or other blocking operation may intervene.
6. W05 reports distinct phases: local admission committed, native call entered, native call returned, and native outcome uncertain. W04 independently verifies the actual effect and attributes evidence to the expected process, window, document and target. A managed CAS does not make the following operating-system call atomic with revocation or cancellation.
7. If native entry or outcome is uncertain, retain the unresolved journal fence and reconcile. Do not call it not-executed based on absent early evidence, and do not automatically repeat the external action. Only independent evidence can establish non-execution or verified completion. Reusing an idempotency identity with a changed specification is rejected.

The current exact-head harness includes bounded blocked-verifier races through the task-owned API: task cancellation and speech correction must advance the independent authorization generation before waiting for the task lock, and the blocked publication must fail closed. A separate `after-durable-flush:possible-effect` barrier proves that cancellation during persistence withholds the adapter receipt while preserving the unresolved journal fence. All task-state mutators now enter a short publication barrier before taking the orchestrator lock; publication and final consume fail closed while the mutation is active. These guarantees protect revocation from being queued behind a verifier callback or storage delay, but do not prove atomicity with Windows native entry or replace W04's independent effect verification.


### Revocation during possible-effect durability

The task owner rechecks the independent immutable authorization generation after the possible-effect journal append has returned from `Flush(true)` and before publishing the receipt to W05. If revocation wins during storage latency, the conservative journal fence remains unresolved, but the adapter receives no usable receipt and cannot reach its final consume/native-entry boundary. This avoids treating a valid durable record as proof that authorization is still current. A deterministic `after-durable-flush:possible-effect` barrier exercises cancellation while the flush is blocked.


### Task-state mutation/publication barrier

All task-state mutators enter a short authorization mutation barrier before acquiring the orchestrator lock and leave it immediately after acquiring that lock. This closes the race where a new grant could be published after a pre-lock invalidation but before the state mutation. Publication checks the barrier both before and after the external verifier and again after its CAS; one-use consumption also fails closed while a mutation is active. This is only a managed admission fence: it does not make native OS entry atomic with cancellation. Explicit monitor/authority revocation remains a direct lock-free invalidation and does not wait for the task lock or journal I/O.


### CI pending-run provenance correction

GitHub concurrency groups retain at most one pending run. Therefore `cancel-in-progress: false` on a branch-wide group prevents cancellation of the running job but does **not** preserve an older queued run: a newer push replaces the pending run in that same group. The workflow now uses a unique `github.run_id` concurrency key, so neither running nor queued exact-head acceptance evidence is silently superseded. Documentation-only commits remain path-filtered; executable changes should still be batched into explicit checkpoints.


## Latest exact-head regression checkpoint

CI #676 at exact executable source SHA `bfbf0ab2c519c0d451ec00edc78367f60000e677` passed Windows Release publication and `SUMMARY 314/314 deterministic checks passed`. This includes the new equal-concurrency benchmark, per-record durability/identical-byte assertion, and cumulative durable-flush instrumentation. The matched performance results are recorded above. The overall workflow remains red only at the independent offline Paint assertion: both the unmodified candidate and exact untouched base fail because the hosted environment reports `Paint=`; the disposable synthetic Paint fixture passes `Verified 121 offline checks`. These outcomes remain separate. No Paint assertion is weakened. PR #10 remains draft/open/unmerged with eight changed files; current head `bfbf0ab2c519c0d451ec00edc78367f60000e677`, 475 commits ahead and one behind `main`, GitHub mergeable. No rebase or merge was performed.

### Authorized no-op coordination (not yet implemented)

W04 has specified `authorized_noop` as distinct from `already_satisfied_noop` (no logical action) and abstention (no authorization/attempt). W03's journal currently has no such phase or typed receipt. W03 will not overload `possible-effect`, `verified-executed` or `task-state`.

A single append-only record cannot both contain a complete claim with a post-state observation that does not yet exist and be ordered before that post-state observation. The proposed protocol is two-phase:
1. After authenticated pre-state observation, append an `authorized-noop` logical-action record bound to the exact six-field attempt, authorization stamp ID and canonical precondition-claim digest. This record is the required event between pre- and post-observations and consumes the one-use authorization state, preventing native dispatch.
2. W04 takes the post-state observation only after the first record's durable acknowledgment.
3. Append at most one terminal `authorized-noop-verified` reconciliation record binding the same attempt/stamp, original no-op record sequence/hash and the complete canonical pre/post claim digest.

W04/W05 confirmation of this ordering is pending before the W03 journal schema and replay/compaction changes are implemented. Until then, W04 keeps the no-op mode fail-closed.
