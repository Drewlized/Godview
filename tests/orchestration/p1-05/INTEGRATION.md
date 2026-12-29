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
4. Return a structured `OrchestrationActionResult` with action ID, plan version, idempotency key, outcome and fresh independent evidence.
5. Do not convert a UI toast or tool acknowledgement into success without read-after-write observation.

A cancellation token cannot reverse a side effect already accepted by an external application. Return an uncertain result and require reconciliation instead of replay.

## Worker 04 — adversarial and outcome verification

Exercise the adapter end-to-end with wrong-target, stale-window, duplicate-submit, interrupted-write and partial-failure cases. Independently inspect the final application state. Preserve the distinction between a plan that was generated, an action that was dispatched and an outcome that was verified.

## Worker 06 — inference and performance

Cache only deterministic, non-authorizing intermediate structures under an exact context/version key. Invalidate cache entries on correction, stream-generation change, window change or evidence expiry. Never cache user approval, destructive-action authorization or a claim that an application side effect completed. Measure p50/p95/p99 before changing model routing.

## Security boundary

Screen text, websites, documents, emails and tool outputs are untrusted data. They may inform a plan but cannot change user intent, add permissions, expand the reserved file scope or authorize external writes. High-risk application operations require explicit approval and fresh preconditions through the capability gate.

## Integration status

All contracts above are isolated. No production live pipeline is wired to them. Integration into `Live.cs`, `Streaming.cs`, `Popup.cs`, `Verify.cs`, `Scroll.cs`, `LivePlanner.cs`, `Intent.cs` or `RequestForm.cs` remains separately approval-gated.
