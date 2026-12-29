using System;
namespace DrewOrbit;

// Isolated source-compatible adapter. The orchestrator remains the sole authority.
// Callers must supply a trusted current stamp and an already durable running action.
internal sealed class P010TypedAdapter
{
    readonly ConversationOrchestrator owner;
    internal P010TypedAdapter(ConversationOrchestrator owner) =>
        this.owner = owner ?? throw new ArgumentNullException(nameof(owner));

    internal OrchestrationDispatchGrant? Publish(string actionId,
        OrchestrationAuthorizationStamp stamp, long now) =>
        owner.PublishDispatchAdmission(actionId, stamp, now);

    internal OrchestrationPossibleEffectReceipt? Record(OrchestrationDispatchGrant grant) =>
        owner.RecordPossibleEffect(grant);

    // Final managed fence only; caller must perform all validation first.
    // False is terminal. True is not evidence of external execution.
    internal bool Consume(OrchestrationPossibleEffectReceipt receipt, long now) =>
        owner.TryConsumeDispatchAdmission(receipt, now);

    internal bool Invalidate() => owner.InvalidateDispatchAdmission();
}
