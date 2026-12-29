using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace DrewOrbit;

internal sealed class OrchestrationContextSnapshot
{
    internal long Revision { get; }
    internal long ObservedAt { get; }
    internal string ObjectiveId { get; }
    internal long PlanVersion { get; }
    internal string ActiveApplication { get; }
    internal string ActiveWindowId { get; }
    internal string? FocusedControlId { get; }
    internal string? SelectedObjectId { get; }
    internal IReadOnlyList<OrchestrationReference> References { get; }
    internal IReadOnlyList<string> RecentInstructionIds { get; }
    internal IReadOnlyList<string> CompletedActionIds { get; }
    internal IReadOnlyList<string> PendingActionIds { get; }
    internal string VisibleStateEvidenceId { get; }

    internal OrchestrationContextSnapshot(long revision, long observedAt, string objectiveId,
        long planVersion, string activeApplication, string activeWindowId,
        string? focusedControlId, string? selectedObjectId,
        IReadOnlyList<OrchestrationReference> references,
        IReadOnlyList<string> recentInstructionIds,
        IReadOnlyList<string> completedActionIds,
        IReadOnlyList<string> pendingActionIds, string visibleStateEvidenceId)
    {
        if (revision < 1 || observedAt < 0 || planVersion < 1)
            throw new ArgumentOutOfRangeException(nameof(revision));
        Require(objectiveId, nameof(objectiveId), 128);
        Require(activeApplication, nameof(activeApplication), 128);
        Require(activeWindowId, nameof(activeWindowId), 256);
        Require(visibleStateEvidenceId, nameof(visibleStateEvidenceId), 256);
        if (focusedControlId?.Length > 256 || selectedObjectId?.Length > 256)
            throw new ArgumentException("Context identity fields exceed their bounds.");
        if (references == null || references.Count > 128 ||
            recentInstructionIds == null || recentInstructionIds.Count > 32 ||
            completedActionIds == null || completedActionIds.Count > 512 ||
            pendingActionIds == null || pendingActionIds.Count > 512)
            throw new ArgumentException("Context collections exceed their bounds.");
        if (references.Any(x => x == null) ||
            recentInstructionIds.Any(string.IsNullOrWhiteSpace) ||
            completedActionIds.Any(string.IsNullOrWhiteSpace) ||
            pendingActionIds.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Context collections cannot contain null or empty entries.");
        Revision = revision;
        ObservedAt = observedAt;
        ObjectiveId = objectiveId;
        PlanVersion = planVersion;
        ActiveApplication = activeApplication;
        ActiveWindowId = activeWindowId;
        FocusedControlId = focusedControlId;
        SelectedObjectId = selectedObjectId;
        References = references.ToArray();
        RecentInstructionIds = recentInstructionIds.ToArray();
        CompletedActionIds = completedActionIds.ToArray();
        PendingActionIds = pendingActionIds.ToArray();
        VisibleStateEvidenceId = visibleStateEvidenceId;
    }

    static void Require(string value, string name, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
            throw new ArgumentException("A bounded non-empty value is required.", name);
    }
}

internal sealed class OrchestrationContextStore
{
    readonly object gate = new();
    OrchestrationContextSnapshot? current;

    internal bool TryUpdate(OrchestrationContextSnapshot next)
    {
        if (next == null) return false;
        lock (gate)
        {
            if (current != null &&
                (next.Revision <= current.Revision || next.ObservedAt < current.ObservedAt))
                return false;
            current = next;
            return true;
        }
    }

    internal OrchestrationContextSnapshot? Snapshot()
    {
        lock (gate) return current;
    }

    internal ReferenceResolution ResolveReference(string phrase, long observedNow)
    {
        lock (gate)
        {
            if (current == null)
                return new(null, false, "No contextual snapshot is available.");
            return ContextualReferenceResolver.Resolve(phrase, current.References,
                current.SelectedObjectId, observedNow);
        }
    }
}

internal enum OrchestrationOperationRisk { ReadOnly, Reversible, ExternalWrite, Destructive }

internal sealed record ApplicationCapabilityContract(
    string Application, string Operation, OrchestrationOperationRisk Risk,
    bool RequiresUserApproval, bool RequiresIndependentVerification,
    int MaxAttempts);

internal sealed class ApplicationCapabilityRegistry
{
    readonly object gate = new();
    readonly Dictionary<string, ApplicationCapabilityContract> capabilities = new(StringComparer.OrdinalIgnoreCase);

    internal bool TryRegister(ApplicationCapabilityContract capability)
    {
        if (capability == null || string.IsNullOrWhiteSpace(capability.Application) ||
            capability.Application.Length > 128 || string.IsNullOrWhiteSpace(capability.Operation) ||
            capability.Operation.Length > 128 || capability.MaxAttempts is < 1 or > 5)
            return false;
        lock (gate)
        {
            if (capabilities.Count >= 256) return false;
            string key = Key(capability.Application, capability.Operation);
            return capabilities.TryAdd(key, capability);
        }
    }

    internal ApplicationCapabilityContract? Find(string application, string operation)
    {
        lock (gate)
            return capabilities.TryGetValue(Key(application, operation), out var value) ? value : null;
    }

    internal bool CanDispatch(string application, string operation,
        bool approvalGranted, bool preconditionsFresh, out string reason)
    {
        lock (gate)
        {
            if (!capabilities.TryGetValue(Key(application, operation), out var capability))
            {
                reason = "The application operation is not registered.";
                return false;
            }
            bool approvalRequired = capability.RequiresUserApproval ||
                (capability.Risk is OrchestrationOperationRisk.ExternalWrite or OrchestrationOperationRisk.Destructive);
            bool evidenceRequired = capability.RequiresIndependentVerification ||
                (capability.Risk is OrchestrationOperationRisk.ExternalWrite or OrchestrationOperationRisk.Destructive);
            if (approvalRequired)
            {
                reason = "A boolean approval flag is not authorization; a trusted, identity-bound approval grant is required.";
                return false;
            }
            if (evidenceRequired && !preconditionsFresh)
            {
                reason = "Fresh precondition evidence is required.";
                return false;
            }
            reason = "Capability and dispatch preconditions are satisfied.";
            return true;
        }
    }

    internal bool CanDispatchWithApproval(string application, string operation,
        string taskId, string actionId, long planVersion, string targetIdentity,
        string parameterSha256, long contextRevision, OrchestrationApprovalGrant? grant,
        IOrchestrationApprovalVerifier? verifier, bool preconditionsFresh,
        out string reason)
    {
        lock (gate)
        {
            if (!capabilities.TryGetValue(Key(application, operation), out var capability))
            {
                reason = "The application operation is not registered.";
                return false;
            }
            bool approvalRequired = capability.RequiresUserApproval ||
                (capability.Risk is OrchestrationOperationRisk.ExternalWrite or OrchestrationOperationRisk.Destructive);
            bool evidenceRequired = capability.RequiresIndependentVerification ||
                (capability.Risk is OrchestrationOperationRisk.ExternalWrite or OrchestrationOperationRisk.Destructive);
            bool trustedApproval = false;
            if (approvalRequired)
            {
                try
                {
                    trustedApproval = grant != null && verifier != null && verifier.Verify(grant) &&
                        grant.Authorizes(taskId, actionId, planVersion, application, operation,
                            targetIdentity, parameterSha256, contextRevision,
                            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                }
                catch { trustedApproval = false; }
            }
            if (approvalRequired && !trustedApproval)
            {
                reason = "A matching trusted user approval grant is required.";
                return false;
            }
            if (evidenceRequired && !preconditionsFresh)
            {
                reason = "Fresh precondition evidence is required.";
                return false;
            }
            reason = "Capability, trusted approval and dispatch preconditions are satisfied.";
            return true;
        }
    }

    static string Key(string application, string operation) =>
        (application ?? "").Trim() + "\u001f" + (operation ?? "").Trim();
}

internal enum OrchestrationSubsystemState
{
    Unavailable,
    Initializing,
    Ready,
    Degraded,
    Stale,
    Failed
}

/// <summary>
/// One independently initialized subsystem's readiness evidence. A subsystem can
/// be unavailable without falsely marking the entire shell or unrelated capabilities
/// ready. Readiness expires and is revisioned; a cached boolean is not authoritative.
/// </summary>
internal sealed record OrchestrationSubsystemReadiness(
    OrchestrationSubsystemState State,
    long Revision,
    long ObservedAtUtcMilliseconds,
    long ExpiresAtUtcMilliseconds,
    string Detail)
{
    internal bool IsReady(long nowUtcMilliseconds) =>
        State == OrchestrationSubsystemState.Ready && Revision > 0 &&
        ObservedAtUtcMilliseconds > 0 && ObservedAtUtcMilliseconds <= nowUtcMilliseconds &&
        ExpiresAtUtcMilliseconds > ObservedAtUtcMilliseconds &&
        nowUtcMilliseconds <= ExpiresAtUtcMilliseconds &&
        Detail != null && Detail.Length <= 256;
}

/// <summary>
/// Per-turn capability readiness. It deliberately separates speech input, text
/// reasoning, vision/targeting, speech output and recovery so an unavailable
/// microphone does not disable typed conversation, and unavailable vision does
/// not make the shell appear uninitialized. External-write approval and live
/// dispatch authorization remain separate contracts.
/// </summary>
internal sealed record OrchestrationTurnReadiness(
    long TurnRevision,
    long AcceptedUserIntentRevision,
    long SpeechRevision,
    long ObservationRevision,
    long CancellationEpoch,
    string ProcessLifetimeId,
    string? WindowLifetimeId,
    string? BrowserDocumentIdentity,
    long BrowserDocumentRevision,
    string? TargetIdentity,
    long CapturedAtUtcMilliseconds,
    long ExpiresAtUtcMilliseconds,
    bool RecoveryInProgress,
    OrchestrationSubsystemReadiness Shell,
    OrchestrationSubsystemReadiness Settings,
    OrchestrationSubsystemReadiness Microphone,
    OrchestrationSubsystemReadiness FirstAudioPacket,
    OrchestrationSubsystemReadiness Recognition,
    OrchestrationSubsystemReadiness Vision,
    OrchestrationSubsystemReadiness Target,
    OrchestrationSubsystemReadiness Inference,
    OrchestrationSubsystemReadiness Conversation,
    OrchestrationSubsystemReadiness SpeechOutput,
    OrchestrationSubsystemReadiness Recovery)
{
    internal bool IsCurrent(long nowUtcMilliseconds) =>
        TurnRevision > 0 && AcceptedUserIntentRevision >= 0 && SpeechRevision >= 0 &&
        ObservationRevision >= 0 && CancellationEpoch >= 0 &&
        !string.IsNullOrWhiteSpace(ProcessLifetimeId) && ProcessLifetimeId.Length <= 128 &&
        CapturedAtUtcMilliseconds > 0 && CapturedAtUtcMilliseconds <= nowUtcMilliseconds &&
        ExpiresAtUtcMilliseconds > CapturedAtUtcMilliseconds &&
        nowUtcMilliseconds <= ExpiresAtUtcMilliseconds &&
        Shell != null && Settings != null && Microphone != null && FirstAudioPacket != null &&
        Recognition != null && Vision != null && Target != null && Inference != null &&
        Conversation != null && SpeechOutput != null && Recovery != null;

    internal bool MatchesCurrent(long expectedTurnRevision, long expectedCancellationEpoch,
        string expectedProcessLifetimeId, string? expectedWindowLifetimeId,
        string? expectedBrowserDocumentIdentity, long expectedBrowserDocumentRevision,
        string? expectedTargetIdentity, long nowUtcMilliseconds) =>
        IsCurrent(nowUtcMilliseconds) && TurnRevision == expectedTurnRevision &&
        CancellationEpoch == expectedCancellationEpoch &&
        ProcessLifetimeId == expectedProcessLifetimeId &&
        WindowLifetimeId == expectedWindowLifetimeId &&
        BrowserDocumentIdentity == expectedBrowserDocumentIdentity &&
        BrowserDocumentRevision == expectedBrowserDocumentRevision &&
        TargetIdentity == expectedTargetIdentity;

    internal bool CanAcceptSpeech(long nowUtcMilliseconds) =>
        IsCurrent(nowUtcMilliseconds) && !RecoveryInProgress &&
        Shell.IsReady(nowUtcMilliseconds) && Settings.IsReady(nowUtcMilliseconds) &&
        Microphone.IsReady(nowUtcMilliseconds) && FirstAudioPacket.IsReady(nowUtcMilliseconds) &&
        Recognition.IsReady(nowUtcMilliseconds) && Recovery.IsReady(nowUtcMilliseconds);

    internal bool CanAcceptText(long nowUtcMilliseconds) =>
        IsCurrent(nowUtcMilliseconds) && !RecoveryInProgress &&
        Shell.IsReady(nowUtcMilliseconds) && Settings.IsReady(nowUtcMilliseconds) &&
        Inference.IsReady(nowUtcMilliseconds) && Conversation.IsReady(nowUtcMilliseconds) &&
        Recovery.IsReady(nowUtcMilliseconds);

    internal bool CanReason(long nowUtcMilliseconds) => CanAcceptText(nowUtcMilliseconds);

    internal bool CanObserve(long nowUtcMilliseconds) =>
        IsCurrent(nowUtcMilliseconds) && !RecoveryInProgress &&
        Shell.IsReady(nowUtcMilliseconds) && Settings.IsReady(nowUtcMilliseconds) &&
        Vision.IsReady(nowUtcMilliseconds) && Target.IsReady(nowUtcMilliseconds) &&
        ObservationRevision > 0 && !string.IsNullOrWhiteSpace(WindowLifetimeId) &&
        !string.IsNullOrWhiteSpace(TargetIdentity) && Recovery.IsReady(nowUtcMilliseconds);

    internal bool CanSpeakResponse(long nowUtcMilliseconds) =>
        CanReason(nowUtcMilliseconds) && SpeechOutput.IsReady(nowUtcMilliseconds);

    internal bool CanDispatchRead(long nowUtcMilliseconds) =>
        CanReason(nowUtcMilliseconds) && CanObserve(nowUtcMilliseconds);

    internal bool CanDispatchExternalWrite(long nowUtcMilliseconds) =>
        CanDispatchRead(nowUtcMilliseconds) && AcceptedUserIntentRevision > 0;
}

/// <summary>
/// Ephemeral approval capability bound to one exact action revision, app operation,
/// target identity, parameter digest and authoritative context revision. It is
/// intentionally not serialized in task snapshots; restart requires fresh approval.
/// </summary>
public sealed record OrchestrationApprovalGrant(
    string ApprovalId, string TaskId, string ActionId, long PlanVersion,
    string Application, string Operation, string TargetIdentity,
    string ParameterSha256, long ContextRevision,
    long ExpiresAtUtcMilliseconds, bool ExplicitUserOrigin)
{
    internal bool Authorizes(string taskId, string actionId, long planVersion,
        string application, string operation, string targetIdentity,
        string parameterSha256, long contextRevision, long nowUtcMilliseconds)
    {
        if (!ExplicitUserOrigin || string.IsNullOrWhiteSpace(ApprovalId) ||
            string.IsNullOrWhiteSpace(TaskId) || string.IsNullOrWhiteSpace(ActionId) ||
            string.IsNullOrWhiteSpace(Application) || string.IsNullOrWhiteSpace(Operation) ||
            string.IsNullOrWhiteSpace(TargetIdentity) || PlanVersion < 1 ||
            ContextRevision < 1 || ExpiresAtUtcMilliseconds <= nowUtcMilliseconds ||
            nowUtcMilliseconds < 0 || ParameterSha256 == null || parameterSha256 == null ||
            ParameterSha256.Length != 64 || parameterSha256.Length != 64 ||
            !ParameterSha256.All(Uri.IsHexDigit) || !parameterSha256.All(Uri.IsHexDigit))
            return false;
        return TaskId == taskId && ActionId == actionId && PlanVersion == planVersion &&
            Application == application && Operation == operation &&
            TargetIdentity == targetIdentity && ContextRevision == contextRevision &&
            CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(ParameterSha256), Convert.FromHexString(parameterSha256));
    }
}

public interface IOrchestrationApprovalVerifier
{
    // Must verify a trusted, explicit user-confirmation event; finalized ASR text alone is not approval.
    bool Verify(OrchestrationApprovalGrant grant);
}

internal enum ExternalEffectState
{
    DefinitelyNotExecuted, PossiblyExecuted, IndependentlyVerified,
    Failed, Cancelled, RequiresReconciliation
}

internal enum OrchestrationRecoveryAction { Retry, Continue, Reconcile, Stop, AskUser }

internal static class OrchestrationRecoveryPolicy
{
    internal static OrchestrationRecoveryAction Decide(ExternalEffectState state,
        int attempts, int maxAttempts, bool freshEvidence)
    {
        if (attempts < 0 || maxAttempts is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(attempts));
        return state switch
        {
            ExternalEffectState.IndependentlyVerified => OrchestrationRecoveryAction.Continue,
            ExternalEffectState.Cancelled or ExternalEffectState.Failed => OrchestrationRecoveryAction.Stop,
            ExternalEffectState.PossiblyExecuted or ExternalEffectState.RequiresReconciliation =>
                OrchestrationRecoveryAction.Reconcile,
            ExternalEffectState.DefinitelyNotExecuted when !freshEvidence =>
                OrchestrationRecoveryAction.Reconcile,
            ExternalEffectState.DefinitelyNotExecuted when attempts < maxAttempts =>
                OrchestrationRecoveryAction.Retry,
            ExternalEffectState.DefinitelyNotExecuted => OrchestrationRecoveryAction.AskUser,
            _ => OrchestrationRecoveryAction.AskUser
        };
    }
}

internal enum ConversationSegmentKind { Provisional, Final, Correction, Invalidated, Discontinuity }

internal sealed record ConversationInstructionEnvelope(
    string StreamId, long Generation, long SegmentRevision, string InstructionId,
    ConversationSegmentKind Kind, string Text, bool IsUserOrigin,
    bool IsNegated = false, bool IsSuperseded = false);

internal sealed class ConversationGenerationGate
{
    readonly object gate = new();
    long generation;
    long latestSegmentRevision;
    ConversationInstructionEnvelope? latestEnvelope;
    string? activeStream;

    internal long Begin(string streamId)
    {
        if (string.IsNullOrWhiteSpace(streamId) || streamId.Length > 128)
            throw new ArgumentException("A bounded stream identifier is required.");
        lock (gate)
        {
            activeStream = streamId;
            latestSegmentRevision = 0;
            latestEnvelope = null;
            return ++generation;
        }
    }

    internal bool Invalidate(string streamId, long expectedGeneration)
    {
        lock (gate)
        {
            if (activeStream != streamId || generation != expectedGeneration) return false;
            activeStream = null;
            latestSegmentRevision = 0;
            latestEnvelope = null;
            generation++;
            return true;
        }
    }

    internal bool CanPreparePlan(ConversationInstructionEnvelope envelope)
    {
        // Untrusted screen/tool-originated content must not advance the user's
        // revision watermark and thereby suppress a later legitimate utterance.
        if (envelope == null || !envelope.IsUserOrigin ||
            envelope.Kind is not (ConversationSegmentKind.Provisional or ConversationSegmentKind.Final or ConversationSegmentKind.Correction) ||
            string.IsNullOrWhiteSpace(envelope.Text) || envelope.Text.Length > 4000)
            return false;
        lock (gate) return IsCurrent(envelope);
    }

    internal bool CanAuthorizeAction(ConversationInstructionEnvelope envelope)
    {
        // Check origin before IsCurrent mutates the monotonic revision watermark.
        // User negations/supersessions still advance the watermark to fence stale finals.
        if (envelope == null || !envelope.IsUserOrigin) return false;
        lock (gate)
            return IsCurrent(envelope) &&
                (envelope.Kind is ConversationSegmentKind.Final or ConversationSegmentKind.Correction) &&
                !envelope.IsNegated && !envelope.IsSuperseded &&
                !string.IsNullOrWhiteSpace(envelope.Text) && envelope.Text.Length <= 4000;
    }

    bool IsCurrent(ConversationInstructionEnvelope envelope)
    {
        if (envelope == null || envelope.Generation != generation ||
            !StringComparer.Ordinal.Equals(envelope.StreamId, activeStream) ||
            envelope.SegmentRevision < 1 || string.IsNullOrWhiteSpace(envelope.InstructionId) ||
            envelope.InstructionId.Length > 128 || envelope.SegmentRevision < latestSegmentRevision)
            return false;
        if (envelope.SegmentRevision == latestSegmentRevision)
        {
            // A conflicting payload poisons this revision, including replays of
            // the original. Only a higher revision or new generation can recover.
            if (latestEnvelope != envelope) latestEnvelope = null;
            return latestEnvelope != null;
        }
        latestSegmentRevision = envelope.SegmentRevision;
        latestEnvelope = envelope;
        return true;
    }
}


// Durable attempt identity and current authorization are intentionally distinct.
// The attempt tuple is issued from the journal; the stamp is a short-lived,
// non-persistent view of current speech/observation/authority state.
internal sealed record OrchestrationAttemptIdentity(
    string TaskId,
    string ActionId,
    string IdempotencyKey,
    long PlanVersion,
    string AttemptId,
    string SpecSha256)
{
    internal bool IsValid => IsBounded(TaskId, 128) && IsBounded(ActionId, 128) &&
        IsBounded(IdempotencyKey, 128) && PlanVersion > 0 &&
        IsHex(AttemptId, 32) && IsHex(SpecSha256, 64);

    static bool IsBounded(string? value, int max) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max;

    static bool IsHex(string? value, int length)
    {
        if (value == null || value.Length != length) return false;
        for (int i = 0; i < value.Length; i++)
            if (!Uri.IsHexDigit(value[i])) return false;
        return true;
    }
}

internal sealed record OrchestrationAuthorizationStamp(
    string StampId,
    string IssuerId,
    string SpeechStreamId,
    long SpeechGeneration,
    long SpeechRevision,
    string SpeechInstructionId,
    string SpeechEndpointId,
    long SpeechPacketFirstSequence,
    long SpeechPacketLastSequence,
    long SpeechLossEpoch,
    long SpeechClockMappingRevision,
    bool SpeechRecognizerReady,
    long SpeechCompletedAtUtcMilliseconds,
    bool SpeechIsFinal,
    bool SpeechIsUserOrigin,
    bool SpeechIsNegated,
    bool SpeechIsSuperseded,
    string ObservationId,
    string ObservationSourceId,
    long ObservationSourceGeneration,
    long ObservationRevision,
    long ObservationObservedAtUtcMilliseconds,
    long ObservationExpiresAtUtcMilliseconds,
    long MonitorGrantRevision,
    long ContextRevision,
    long CancellationEpoch,
    long AuthorizationGeneration,
    string ProcessLifetimeId,
    string WindowLifetimeId,
    string BrowserDocumentIdentity,
    long BrowserDocumentRevision,
    string ExactTargetIdentity,
    long ExpiresAtUtcMilliseconds,
    string SignatureSha256)
{
    internal bool IsCurrent(long nowUtcMilliseconds) =>
        nowUtcMilliseconds > 0 &&
        IsBounded(StampId, 128) && IsBounded(IssuerId, 128) &&
        IsBounded(SpeechStreamId, 128) && SpeechGeneration > 0 && SpeechRevision > 0 &&
        IsBounded(SpeechInstructionId, 128) && IsBounded(SpeechEndpointId, 256) &&
        SpeechPacketFirstSequence > 0 && SpeechPacketLastSequence >= SpeechPacketFirstSequence &&
        SpeechLossEpoch >= 0 && SpeechClockMappingRevision > 0 && SpeechRecognizerReady &&
        SpeechCompletedAtUtcMilliseconds > 0 && SpeechCompletedAtUtcMilliseconds <= nowUtcMilliseconds &&
        SpeechIsFinal && SpeechIsUserOrigin && !SpeechIsNegated && !SpeechIsSuperseded &&
        IsBounded(ObservationId, 128) && IsBounded(ObservationSourceId, 256) &&
        ObservationSourceGeneration > 0 && ObservationRevision > 0 &&
        ObservationObservedAtUtcMilliseconds > 0 && ObservationObservedAtUtcMilliseconds <= nowUtcMilliseconds &&
        ObservationExpiresAtUtcMilliseconds > nowUtcMilliseconds &&
        MonitorGrantRevision > 0 && ContextRevision > 0 && CancellationEpoch >= 0 &&
        AuthorizationGeneration > 0 &&
        IsBounded(ProcessLifetimeId, 128) && IsBounded(WindowLifetimeId, 128) &&
        IsBounded(BrowserDocumentIdentity, 512) && BrowserDocumentRevision > 0 &&
        IsBounded(ExactTargetIdentity, 1024) &&
        ExpiresAtUtcMilliseconds > nowUtcMilliseconds &&
        ExpiresAtUtcMilliseconds <= ObservationExpiresAtUtcMilliseconds &&
        IsHexDigest(SignatureSha256);

    static bool IsBounded(string? value, int max) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max;

    static bool IsHexDigest(string? value)
    {
        if (value == null || value.Length != 64) return false;
        for (int i = 0; i < value.Length; i++)
            if (!Uri.IsHexDigit(value[i])) return false;
        return true;
    }
}

internal sealed record OrchestrationDispatchGrant(
    OrchestrationAttemptIdentity Attempt,
    OrchestrationAuthorizationStamp AuthorizationStamp,
    long PublishedAtUtcMilliseconds)
{
    internal bool IsValid => Attempt != null && Attempt.IsValid &&
        AuthorizationStamp != null && PublishedAtUtcMilliseconds > 0;
}

/// <summary>
/// Exact durable receipt for the pre-native possible-effect record. It echoes the
/// immutable grant and identifies the flushed journal record; it is not proof that
/// native entry or a visible effect occurred.
/// </summary>
internal sealed record OrchestrationPossibleEffectReceipt(
    OrchestrationDispatchGrant Grant,
    long JournalSequence,
    string JournalRecordHash,
    long RecordedAtUtcMilliseconds)
{
    internal bool IsValid => Grant != null && Grant.IsValid && JournalSequence > 0 &&
        RecordedAtUtcMilliseconds > 0 && IsDigest(JournalRecordHash);

    static bool IsDigest(string? value)
    {
        if (value == null || value.Length != 64) return false;
        for (int i = 0; i < value.Length; i++)
            if (!Uri.IsHexDigit(value[i])) return false;
        return true;
    }
}

internal interface IOrchestrationAuthorizationVerifier
{
    bool Verify(OrchestrationAuthorizationStamp stamp);
}

/// <summary>
/// One-use managed admission state. Publication verifies an immutable current
/// stamp before provider reads; TryConsume is lock-free and intended to be the
/// final managed operation immediately before native/provider entry. It does
/// not make the following OS operation atomic with revocation or focus changes.
/// </summary>
internal sealed class OrchestrationDispatchAdmissionGate
{
    sealed class AdmissionState
    {
        internal readonly long Generation;
        internal readonly OrchestrationAttemptIdentity? Attempt;
        internal readonly OrchestrationAuthorizationStamp? Stamp;
        internal int Consumed;

        internal AdmissionState(long generation, OrchestrationAttemptIdentity? attempt,
            OrchestrationAuthorizationStamp? stamp)
        {
            Generation = generation;
            Attempt = attempt;
            Stamp = stamp;
        }
    }

    readonly IOrchestrationAuthorizationVerifier verifier;
    AdmissionState current;
    int mutationCount;

    internal OrchestrationDispatchAdmissionGate(IOrchestrationAuthorizationVerifier verifier)
        : this(verifier, 0) { }

    internal OrchestrationDispatchAdmissionGate(IOrchestrationAuthorizationVerifier verifier,
        long initialGeneration)
    {
        this.verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
        if (initialGeneration < 0) throw new ArgumentOutOfRangeException(nameof(initialGeneration));
        current = new AdmissionState(initialGeneration, null, null);
    }

    internal bool HasCurrent => Volatile.Read(ref current).Attempt != null;

    // Mutations reserve a short publication barrier before acquiring the task lock.
    // This prevents a fresh grant from being published in the gap between revocation
    // and a task-state change, while allowing revocation to win during a blocked
    // verifier or journal flush.
    internal void BeginMutation()
    {
        Interlocked.Increment(ref mutationCount);
        Invalidate();
    }

    internal void EndMutation()
    {
        if (Interlocked.Decrement(ref mutationCount) < 0)
        {
            Interlocked.Increment(ref mutationCount);
            throw new InvalidOperationException("Authorization mutation barrier underflow.");
        }
    }

    // A read-only, callback-free check used before writing the conservative
    // possible-effect fence. It is advisory: final native admission still
    // requires TryConsume after the adapter's last provider/target read.
    internal bool IsCurrent(OrchestrationAttemptIdentity attempt,
        OrchestrationAuthorizationStamp stamp)
    {
        if (attempt == null || stamp == null || Volatile.Read(ref mutationCount) != 0) return false;
        AdmissionState observed = Volatile.Read(ref current);
        return stamp.IsCurrent(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) &&
            ReferenceEquals(observed.Attempt, attempt) &&
            ReferenceEquals(observed.Stamp, stamp) &&
            Volatile.Read(ref observed.Consumed) == 0 &&
            ReferenceEquals(Volatile.Read(ref current), observed);
    }
    internal long NextAuthorizationGeneration
    {
        get
        {
            long generation = Volatile.Read(ref current).Generation;
            return generation == long.MaxValue ? long.MaxValue : generation + 1;
        }
    }

    internal bool PublishCurrent(OrchestrationAttemptIdentity attempt,
        OrchestrationAuthorizationStamp stamp, long nowUtcMilliseconds)
    {
        if (attempt == null || !attempt.IsValid || stamp == null ||
            !stamp.IsCurrent(nowUtcMilliseconds) || Volatile.Read(ref mutationCount) != 0)
            return false;
        // Bind the CAS to the pre-verification state even when the issuer
        // skips generations. An intervening invalidation replaces this object.
        AdmissionState observed = Volatile.Read(ref current);
        bool verified;
        try { verified = verifier.Verify(stamp); }
        catch { return false; }
        // A blocked verifier may outlive both the observation and the grant.
        if (!verified || !stamp.IsCurrent(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())) return false;

        if (Volatile.Read(ref mutationCount) != 0 || observed.Attempt != null ||
            stamp.AuthorizationGeneration <= observed.Generation)
            return false;
        var replacement = new AdmissionState(stamp.AuthorizationGeneration, attempt, stamp);
        // A concurrent revocation or issuance wins this CAS. Never retry publication
        // with the same stamp after losing the race.
        if (!ReferenceEquals(Interlocked.CompareExchange(ref current, replacement, observed), observed))
            return false;
        // Close the narrow race where a mutation begins after the pre-CAS check.
        // The mutation's invalidation normally wins the state CAS; this post-check
        // also fails closed at generation exhaustion.
        if (Volatile.Read(ref mutationCount) != 0)
        {
            _ = Invalidate(attempt, stamp);
            return false;
        }
        return true;
    }

    internal bool Invalidate(OrchestrationAttemptIdentity? expectedAttempt = null,
        OrchestrationAuthorizationStamp? expectedStamp = null)
    {
        while (true)
        {
            AdmissionState observed = Volatile.Read(ref current);
            if ((expectedAttempt != null && !ReferenceEquals(observed.Attempt, expectedAttempt)) ||
                (expectedStamp != null && !ReferenceEquals(observed.Stamp, expectedStamp)))
                return false;
            if (observed.Generation == long.MaxValue && observed.Attempt == null)
                return false;
            long next = observed.Generation == long.MaxValue ? long.MaxValue : observed.Generation + 1;
            var invalidated = new AdmissionState(next, null, null);
            if (ReferenceEquals(Interlocked.CompareExchange(ref current, invalidated, observed), observed))
                return true;
        }
    }

    internal bool TryConsume(OrchestrationAttemptIdentity attempt,
        OrchestrationAuthorizationStamp stamp, long nowUtcMilliseconds)
    {
        if (Volatile.Read(ref mutationCount) != 0) return false;
        AdmissionState observed = Volatile.Read(ref current);
        if (observed.Attempt == null || !ReferenceEquals(observed.Attempt, attempt) ||
            !ReferenceEquals(observed.Stamp, stamp) || !stamp.IsCurrent(nowUtcMilliseconds) ||
            Volatile.Read(ref mutationCount) != 0)
            return false;
        // A caller may have sampled its clock before a slow provider read.
        if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= stamp.ExpiresAtUtcMilliseconds ||
            Interlocked.CompareExchange(ref observed.Consumed, 1, 0) != 0)
            return false;
        return Volatile.Read(ref mutationCount) == 0 &&
            ReferenceEquals(Volatile.Read(ref current), observed);
    }
}
