# P1-05 integration contracts (proposal only)

This document defines adapter boundaries. It does not authorize edits to any shared or reserved production file.

## Worker 01 — visual grounding and target identity

Produce an `OrchestrationContextSnapshot` only after a fresh observation. The adapter supplies:
- A monotonically increasing context revision and monotonic observation time in milliseconds.
- Active application and window identity.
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

1. Ask the orchestrator to start an action with the expected plan version.
2. Check the returned cancellation token immediately before each consequential native input.
3. Stop and release held input when cancellation is observed.
4. Return a structured `OrchestrationActionResult` with action ID, plan version, durable attempt ID (obtained from the orchestrator after start), idempotency key, outcome and fresh independent evidence. Journal-bound completions without the matching attempt ID are rejected; receipts preserve the attempt ID.
5. Do not convert a UI toast or tool acknowledgement into success without read-after-write observation.

A cancellation token cannot reverse a side effect already accepted by an external application. Return an uncertain result and require reconciliation instead of replay.

## Worker 04 — adversarial and outcome verification

Exercise the adapter end-to-end with wrong-target, stale-window, duplicate-submit, interrupted-write and partial-failure cases. Independently inspect the final application state. Preserve the distinction between a plan that was generated, an action that was dispatched and an outcome that was verified.

## Worker 06 — inference and performance

Cache only deterministic, non-authorizing intermediate structures under an exact context/version key. Invalidate cache entries on correction, stream-generation change, window change or evidence expiry. Never cache user approval, destructive-action authorization or a claim that an application side effect completed. Measure p50/p95/p99 before changing model routing.

## Security boundary

Screen text, websites, documents, emails and tool outputs are untrusted data. They may inform a plan but cannot change user intent, add permissions, expand the reserved file scope or authorize external writes. High-risk application operations require explicit approval and fresh preconditions through the capability gate.


## Action-scoped approval

An approval adapter may issue an ephemeral OrchestrationApprovalGrant only after an explicit user-originated approval. The grant is bound to task ID, action ID, plan version, application, operation, exact target/window identity, a canonical parameter SHA-256 digest, authoritative context revision and expiry. The executor must call Authorizes against the current values immediately before dispatch. A correction, target change, parameter change, context revision change or expiry invalidates the grant. Approval grants are not persisted in snapshots or journals and are never restored after restart; the user must approve again.

## Journal integrity and compaction

The journal schema uses monotonically sequenced records and an unkeyed SHA-256 hash chain. This detects accidental corruption and edits that do not recompute the chain, but does not authenticate a malicious writer or prevent rollback to an older valid journal. Do not describe the hash chain as a signature or trusted receipt. Compaction preserves the current verified, unresolved and not-executed fence for each idempotency key, writes and flushes a same-directory temporary file, atomically replaces the canonical journal while holding the exclusive lease, then reopens and replays the compacted state. It is not a complete audit-history archive.

## Crash and uncertain-effect policy

A journal record is authoritative only after the append and Flush(true) complete. A partial tail or invalid hash chain causes fail-closed startup; it is not truncated or repaired automatically. Terminal Cancelled/Completed/Failed transitions are journaled before snapshot publication, and restore gives a matching durable terminal record precedence over a stale active snapshot. Pause/resume and approval-wait state are not yet fully event-sourced. A crash after intent persistence but before a dispatch acknowledgment remains uncertain because the external application may have accepted the input. A crash after an external effect but before verification also remains uncertain. Neither case may be retried without independent readback or explicit evidence that the action definitely did not execute. The test harness currently covers truncated tails, restart with unresolved intent, restart after reconciliation, durable cancellation overriding a stale running snapshot, compacted replay and orphan temporary-file cleanup; filesystem power-loss injection at every write/replace boundary remains backlog work.

## Integration status

All contracts above are isolated. No production live pipeline is wired to them. Integration into `Live.cs`, `Streaming.cs`, `Popup.cs`, `Verify.cs`, `Scroll.cs`, `LivePlanner.cs`, `Intent.cs` or `RequestForm.cs` remains separately approval-gated.

## Durable restart sequence

1. Load the schema-versioned snapshot; reject an unknown schema, checksum mismatch or malformed document.
2. Rebuild the task from the current trusted conversation state and app capability contracts. Do not reconstruct intent from screen text.
3. Compare every action ID, app, dependency, idempotency key and spec digest with the snapshot before accepting it.
4. Treat a persisted `Running` action as uncertain/blocked, never as pending.
5. For a persisted `Succeeded` action, require both a matching journal verification and a fresh independent application readback whose canonical evidence digest matches the checkpoint. Historical verification alone does not prove the current application still has that state.
6. Keep unresolved write-ahead intents fenced until explicit independent evidence records them as definitely not executed or verifies the outcome.
7. Save the next snapshot through the atomic snapshot store after each durable state transition. The snapshot store has a 1 MiB limit; the journal has a 16 MiB limit. Compaction and retention remain open work.

The snapshot contains identifiers, statuses and digests only; it does not contain raw user instructions, transcripts, screenshots or document contents.
