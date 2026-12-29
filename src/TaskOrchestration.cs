using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace DrewOrbit;

internal enum OrchestrationTaskStatus { Active, Paused, Cancelled, Completed, Failed }
internal enum OrchestrationActionStatus { Pending, Ready, Running, Succeeded, Failed, Cancelled, Superseded, Blocked }
internal enum ConversationDirectiveKind { None, Pause, Resume, Stop, ClarifyStop, StopSpeechPlayback, CancelAction, GoBack, ReplaceInstruction }

internal sealed record ConversationDirective(ConversationDirectiveKind Kind, string Replacement = "")
{
    internal static ConversationDirective Parse(string text)
    {
        if (text is null || text.Length > 4000) return new(ConversationDirectiveKind.None);
        string q = Normalize(text);
        if (q.Length == 0) return new(ConversationDirectiveKind.None);
        if (Is(q, "stop talking", "stop speaking", "stop audio", "mute audio", "quiet audio", "silence playback"))
            return new(ConversationDirectiveKind.StopSpeechPlayback);
        if (Is(q, "cancel current action", "cancel this action", "stop current action", "stop this action"))
            return new(ConversationDirectiveKind.CancelAction);
        if (Is(q, "stop task", "cancel task", "abort task", "halt task",
            "cancelar tarea", "parar tarea", "annuler la tâche", "arrêter la tâche"))
            return new(ConversationDirectiveKind.Stop);
        if (Is(q, "stop", "cancel", "abort", "halt", "para", "detente", "detén",
            "cancelar", "arrête", "arrêtez", "parar", "pare"))
            return new(ConversationDirectiveKind.ClarifyStop);
        if (Is(q, "pause", "hold on", "wait", "pausa", "espera", "attends"))
            return new(ConversationDirectiveKind.Pause);
        if (Is(q, "keep going", "continue", "resume", "carry on", "sigue", "continua", "continúa", "reanuda", "retomar", "retoma", "volta"))
            return new(ConversationDirectiveKind.Resume);
        if (Is(q, "go back", "back", "go back one", "vuelve", "regresa", "atrás", "atras", "retourne", "volver"))
            return new(ConversationDirectiveKind.GoBack);
        foreach (string prefix in new[] { "actually do this instead:", "instead do:", "change that to:", "actually, do this instead:", "en realidad haz esto:", "mejor haz:", "en fait fais plutôt:", "na verdade faça:" })
            if (q.StartsWith(prefix, StringComparison.Ordinal))
                return new(ConversationDirectiveKind.ReplaceInstruction, text.Trim()[prefix.Length..].Trim());
        return new(ConversationDirectiveKind.None);
    }

    static string Normalize(string text) =>
        string.Join(" ", (text ?? "").Trim().TrimEnd('.', ',', '?', '!', '¿', '¡').ToLowerInvariant().Replace('’', '\'')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    static bool Is(string q, params string[] options) => options.Contains(q, StringComparer.Ordinal);
}

internal sealed record OrchestrationReference(
    string Id, string Label, string Application, long ObservedAt,
    bool IsFocused = false, bool IsSelected = false);

internal sealed record ReferenceResolution(string? ReferenceId, bool Ambiguous, string Reason)
{
    internal bool Resolved => ReferenceId != null && !Ambiguous;
}

internal static class ContextualReferenceResolver
{
    internal static ReferenceResolution Resolve(string phrase,
        IReadOnlyList<OrchestrationReference> candidates, string? previousId,
        long observedNow, long maxAgeMilliseconds = 3000)
    {
        if (candidates.Count > 256) return new(null, true, "Too many candidates to resolve safely.");
        string q = string.Join(" ", (phrase ?? "").Trim().ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (maxAgeMilliseconds < 0) throw new ArgumentOutOfRangeException(nameof(maxAgeMilliseconds));
        var fresh = candidates.Where(x => !string.IsNullOrWhiteSpace(x.Id) &&
            !string.IsNullOrWhiteSpace(x.Application) && x.ObservedAt >= 0 &&
            x.ObservedAt <= observedNow && observedNow - x.ObservedAt <= maxAgeMilliseconds).ToArray();
        if (fresh.Length == 0) return new(null, false, "No fresh grounded candidates.");
        if (fresh.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != fresh.Length)
            return new(null, true, "Candidate identity is duplicated in the observation.");
        if (q is "the other one" or "other one" or "the other")
        {
            if (string.IsNullOrWhiteSpace(previousId) || !fresh.Any(x => x.Id == previousId))
                return new(null, false, "A previous grounded reference is required to identify the alternative.");
            var pool = fresh.Where(x => x.Id != previousId).ToArray();
            return pool.Length == 1
                ? new(pool[0].Id, false, "Unique alternative to the previous reference.")
                : new(null, pool.Length > 1, "The alternative reference is not unique.");
        }
        if (q is "that one" or "this one" or "that" or "this" or "it")
        {
            var selected = fresh.Where(x => x.IsSelected || x.IsFocused).ToArray();
            if (selected.Length == 1) return new(selected[0].Id, false, "One currently selected or focused reference.");
            if (selected.Length > 1) return new(null, true, "Several references are selected or focused.");
            return fresh.Length == 1
                ? new(fresh[0].Id, false, "Only one grounded candidate exists.")
                : new(null, true, "Several candidates exist and no unique selection is grounded.");
        }
        return new(null, false, "Phrase is not a supported contextual reference.");
    }
}

internal sealed record OrchestrationActionSpec(
    string Id, string Application, string Description,
    IReadOnlyList<string> DependsOn, string IdempotencyKey,
    string Preconditions, string CompletionCriteria);

internal sealed record OrchestrationActionResult(
    string ActionId, long PlanVersion, bool Success, string Summary,
    string Evidence, string IdempotencyKey)
{
    internal string AttemptId { get; init; } = "";
    internal OrchestrationEvidenceClaim? EvidenceClaim { get; init; }
}

internal sealed record OrchestrationReceipt(
    string ActionId, long PlanVersion, string IdempotencyKey,
    bool Success, string Summary, string Evidence, long CompletedAt)
{
    internal string AttemptId { get; init; } = "";
}

internal sealed record OrchestrationEvent(long Sequence, long PlanVersion, string Kind, string Detail);

internal sealed class ConversationOrchestrator
{
    const int MaxActionsPerTask = 512;
    const int MaxDependenciesPerAction = 64;
    const int MaxInstructionLength = 4000;
    const int MaxDispatchAdmissionAttempts = MaxActionsPerTask * 8;
    readonly object gate = new();
    readonly Dictionary<string, OrchestrationActionSpec> actions = new(StringComparer.Ordinal);
    readonly HashSet<string> currentPlan = new(StringComparer.Ordinal);
    readonly Dictionary<string, OrchestrationActionStatus> statuses = new(StringComparer.Ordinal);
    readonly Dictionary<string, CancellationTokenSource> running = new(StringComparer.Ordinal);
    readonly Dictionary<string, OrchestrationReceipt> receipts = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> attemptIds = new(StringComparer.Ordinal);
    readonly HashSet<string> dispatchAdmissionAttempts = new(StringComparer.Ordinal);
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, OrchestrationDispatchGrant> dispatchAdmissionGrants = new(StringComparer.Ordinal);
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, OrchestrationPossibleEffectReceipt> possibleEffectReceipts = new(StringComparer.Ordinal);
    readonly Dictionary<string, (string Operation, string TargetIdentity, string ParameterSha256, long ContextRevision)> approvalRequirements = new(StringComparer.Ordinal);
    readonly Dictionary<string, OrchestrationApprovalGrant> approvalGrants = new(StringComparer.Ordinal);
    readonly IOrchestrationApprovalVerifier? approvalVerifier;
    readonly OrchestrationDispatchAdmissionGate? dispatchAdmission;
    readonly Queue<OrchestrationEvent> events = new();
    readonly int eventLimit;
    readonly OrchestrationJournal? journal;
    long sequence;

    internal string TaskId { get; }
    internal long PlanVersion { get; private set; }
    internal OrchestrationTaskStatus Status { get; private set; } = OrchestrationTaskStatus.Active;
    internal string Instruction { get; private set; }
    internal IReadOnlyList<OrchestrationEvent> Events { get { lock (gate) return events.ToArray(); } }
    internal IReadOnlyDictionary<string, OrchestrationActionStatus> ActionStatuses
    { get { lock (gate) return new Dictionary<string, OrchestrationActionStatus>(statuses); } }

    internal ConversationOrchestrator(string instruction, int eventLimit = 128)
        : this(instruction, eventLimit, null, null, 1) { }

    internal ConversationOrchestrator(string instruction, int eventLimit, OrchestrationJournal? journal)
        : this(instruction, eventLimit, journal, null, 1) { }

    internal ConversationOrchestrator(string instruction, int eventLimit, OrchestrationJournal? journal, string? taskId)
        : this(instruction, eventLimit, journal, taskId, 1) { }

    internal ConversationOrchestrator(string instruction, int eventLimit, OrchestrationJournal? journal,
        string? taskId, long initialPlanVersion)
        : this(instruction, eventLimit, journal, taskId, initialPlanVersion, null) { }

    internal ConversationOrchestrator(string instruction, int eventLimit, OrchestrationJournal? journal,
        string? taskId, long initialPlanVersion, IOrchestrationApprovalVerifier? approvalVerifier)
        : this(instruction, eventLimit, journal, taskId, initialPlanVersion, approvalVerifier, null) { }

    internal ConversationOrchestrator(string instruction, int eventLimit, OrchestrationJournal? journal,
        string? taskId, long initialPlanVersion, IOrchestrationApprovalVerifier? approvalVerifier,
        IOrchestrationAuthorizationVerifier? authorizationVerifier)
    {
        if (string.IsNullOrWhiteSpace(instruction) || instruction.Length > MaxInstructionLength) throw new ArgumentException("An instruction must contain 1–4000 characters.");
        if (initialPlanVersion < 1) throw new ArgumentOutOfRangeException(nameof(initialPlanVersion));
        Instruction = instruction.Trim();
        TaskId = string.IsNullOrWhiteSpace(taskId) ? Guid.NewGuid().ToString("N") : taskId.Trim();
        PlanVersion = initialPlanVersion;
        this.eventLimit = Math.Clamp(eventLimit, 8, 4096);
        this.journal = journal;
        this.approvalVerifier = approvalVerifier;
        dispatchAdmission = authorizationVerifier == null ? null : new OrchestrationDispatchAdmissionGate(authorizationVerifier);
        AddEvent("created", TaskId);
        if (this.journal != null && this.journal.LatestTaskLifecycleState(TaskId) == null &&
            !this.journal.RecordTaskLifecycle(TaskId, PlanVersion, "Preparing", "task-created"))
            throw new InvalidOperationException("The initial durable task lifecycle state could not be recorded.");
    }

    internal void AddPlan(IEnumerable<OrchestrationActionSpec> plan)
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            // Plan reconstruction is read-only preparation. Permit rebuilding a
            // candidate plan against a stale snapshot even when the journal has
            // advanced; TryStart remains fenced by HasDurablePlanVersion until
            // RestoreSnapshot validates and adopts the journal-authoritative version.
            if (Status != OrchestrationTaskStatus.Active || running.Count != 0)
                throw new InvalidOperationException("A plan can only be built while the task is active and no action is running.");
            var incoming = plan.ToArray();
            if (incoming.Length == 0) throw new ArgumentException("A plan must contain at least one action.");
            if (actions.Count + incoming.Length > MaxActionsPerTask) throw new InvalidOperationException("The task action history limit has been reached.");
            var added = new List<string>();
            try
            {
                var duplicateKeys = actions.Values.Select(x => x.IdempotencyKey).ToHashSet(StringComparer.Ordinal);
                foreach (var action in incoming)
                {
                    if (action is null) throw new ArgumentException("A plan cannot contain a null action.");
                    if (string.IsNullOrWhiteSpace(action.Id) || action.Id.Length > 128 ||
                        string.IsNullOrWhiteSpace(action.Application) || action.Application.Length > 128 ||
                        string.IsNullOrWhiteSpace(action.IdempotencyKey) || action.IdempotencyKey.Length > 256 ||
                        string.IsNullOrWhiteSpace(action.Description) || action.Description.Length > 512 ||
                        string.IsNullOrWhiteSpace(action.Preconditions) || action.Preconditions.Length > 1024 ||
                        string.IsNullOrWhiteSpace(action.CompletionCriteria) || action.CompletionCriteria.Length > 1024 ||
                        action.DependsOn is null ||
                        action.DependsOn.Count > MaxDependenciesPerAction)
                        throw new ArgumentException("Every action needs an ID, application and idempotency key.");
                    if (actions.ContainsKey(action.Id)) throw new InvalidOperationException("Duplicate action ID: " + action.Id);
                    if (!duplicateKeys.Add(action.IdempotencyKey)) throw new InvalidOperationException("Duplicate idempotency key: " + action.IdempotencyKey);
                    actions.Add(action.Id, action);
                    statuses.Add(action.Id, OrchestrationActionStatus.Pending);
                    currentPlan.Add(action.Id);
                    added.Add(action.Id);
                }
                ValidateGraph();
                RefreshReady();
                AddEvent("plan-added", incoming.Length.ToString());
            }
            catch
            {
                foreach (string id in added)
                {
                    actions.Remove(id);
                    statuses.Remove(id);
                    currentPlan.Remove(id);
                }
                throw;
            }
        }
    }

    internal IReadOnlyList<string> ReadyActions()
    {
        lock (gate) return currentPlan.Where(id => statuses[id] == OrchestrationActionStatus.Ready).OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    internal bool RequireUserApproval(string actionId, string operation, string targetIdentity,
        string parameterSha256, long contextRevision, string reason = "Explicit user approval required.")
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (!HasDurablePlanVersion() ||
                Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) || running.Count != 0 ||
                !currentPlan.Contains(actionId) || !actions.TryGetValue(actionId, out var spec) ||
                statuses[actionId] is not (OrchestrationActionStatus.Ready or OrchestrationActionStatus.Pending) ||
                string.IsNullOrWhiteSpace(operation) || operation.Length > 128 ||
                string.IsNullOrWhiteSpace(targetIdentity) || targetIdentity.Length > 256 ||
                string.IsNullOrWhiteSpace(parameterSha256) || parameterSha256.Length != 64 ||
                !parameterSha256.All(Uri.IsHexDigit) || contextRevision < 1)
                return false;
            if (journal != null && !journal.RecordTaskLifecycle(TaskId, PlanVersion,
                "AwaitingApproval", "approval-required:" + actionId))
                return false;
            approvalRequirements[actionId] = (operation, targetIdentity, parameterSha256, contextRevision);
            approvalGrants.Remove(actionId);
            Status = OrchestrationTaskStatus.Paused;
            AddEvent("awaiting-user-approval", reason);
            return true;
        }
    }

    internal bool ApprovePendingAction(OrchestrationApprovalGrant grant, long currentContextRevision)
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            bool trustedApproval;
            try { trustedApproval = grant != null && approvalVerifier != null && approvalVerifier.Verify(grant); }
            catch { return false; }
            if (!trustedApproval || grant == null || !HasDurablePlanVersion() ||
                Status != OrchestrationTaskStatus.Paused ||
                !approvalRequirements.TryGetValue(grant.ActionId, out var requirement) ||
                !actions.TryGetValue(grant.ActionId, out var spec) ||
                !currentPlan.Contains(grant.ActionId) ||
                journal?.LatestTaskLifecycleState(TaskId) is string lifecycle && lifecycle != "AwaitingApproval" ||
                currentContextRevision != requirement.ContextRevision ||
                !grant.Authorizes(TaskId, grant.ActionId, PlanVersion, spec.Application,
                    requirement.Operation, requirement.TargetIdentity, requirement.ParameterSha256,
                    currentContextRevision, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
                return false;
            if (journal != null && !journal.RecordTaskLifecycle(TaskId, PlanVersion,
                "Executing", "explicit-user-approval:" + Digest(grant.ApprovalId)))
                return false;
            approvalGrants[grant.ActionId] = grant;
            Status = OrchestrationTaskStatus.Active;
            AddEvent("user-approval-accepted", grant.ActionId);
            return true;
        }
    }

    internal bool TryStart(string actionId, long expectedVersion, long currentContextRevision, out CancellationToken token)
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            token = new CancellationToken(true);
            string? lifecycle = journal?.LatestTaskLifecycleState(TaskId);
            if (Status != OrchestrationTaskStatus.Active || expectedVersion != PlanVersion ||
                journal?.HasUnresolvedForTask(TaskId) == true ||
                journal != null && journal.LatestTaskLifecyclePlanVersion(TaskId) != PlanVersion ||
                lifecycle is "AwaitingApproval" or "Paused" or "Interrupted" or "RecoveryRequired" or "Cancelled" or "Completed" or "Failed" ||
                !currentPlan.Contains(actionId) || !statuses.TryGetValue(actionId, out var state) || state != OrchestrationActionStatus.Ready)
                return false;
            if (receipts.Values.Any(r => r.IdempotencyKey == actions[actionId].IdempotencyKey))
                return false;
            if (approvalRequirements.TryGetValue(actionId, out var approvalRequirement))
            {
                if (!approvalGrants.TryGetValue(actionId, out var grant))
                {
                    approvalGrants.Remove(actionId);
                    return false;
                }
                bool trustedApproval;
                try { trustedApproval = approvalVerifier != null && approvalVerifier.Verify(grant); }
                catch { trustedApproval = false; }
                if (!trustedApproval || currentContextRevision != approvalRequirement.ContextRevision ||
                    !grant.Authorizes(TaskId, actionId, PlanVersion, actions[actionId].Application,
                        approvalRequirement.Operation, approvalRequirement.TargetIdentity,
                        approvalRequirement.ParameterSha256, currentContextRevision,
                        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
                {
                    approvalGrants.Remove(actionId);
                    return false;
                }
            }
            if (journal != null)
            {
                // Persist the action-specific write-ahead intent first. If the
                // following lifecycle checkpoint fails, the unresolved intent
                // fences dispatch and no adapter receives a cancellation token.
                if (!journal.TryBegin(TaskId, PlanVersion, actionId,
                    actions[actionId].IdempotencyKey, SpecDigest(actions[actionId])))
                    return false;
                if (!journal.RecordTaskLifecycle(TaskId, PlanVersion, "Executing", "action-dispatch:" + actionId))
                {
                    statuses[actionId] = OrchestrationActionStatus.Blocked;
                    Status = OrchestrationTaskStatus.Paused;
                    AddEvent("intent-persisted-lifecycle-failed", actionId);
                    return false;
                }
            }
            string? attemptId = journal == null
                ? Guid.NewGuid().ToString("N")
                : journal.CurrentAttemptId(TaskId, actionId, actions[actionId].IdempotencyKey);
            if (string.IsNullOrWhiteSpace(attemptId)) return false;
            attemptIds[actionId] = attemptId;
            var cts = new CancellationTokenSource();
            running[actionId] = cts;
            approvalGrants.Remove(actionId);
            statuses[actionId] = OrchestrationActionStatus.Running;
            token = cts.Token;
            AddEvent("action-started", actionId);
            return true;
        }
    }

    /// <summary>
    /// Publishes a one-use current authorization stamp only for the exact journal
    /// attempt whose intent and Executing lifecycle have already been durably acknowledged.
    /// Call before potentially blocking provider reads. The returned typed grant binds
    /// the exact durable attempt to the immutable authority stamp; W05 must echo it unchanged.
    /// </summary>
    internal OrchestrationDispatchGrant? PublishDispatchAdmission(string actionId,
        OrchestrationAuthorizationStamp stamp, long nowUtcMilliseconds)
    {
        if (dispatchAdmission == null || stamp == null) return null;
        lock (gate)
        {
            if (journal == null || Status != OrchestrationTaskStatus.Active ||
                !HasDurablePlanVersion() || !running.ContainsKey(actionId) ||
                !currentPlan.Contains(actionId) ||
                !actions.TryGetValue(actionId, out var spec) ||
                !statuses.TryGetValue(actionId, out var actionState) ||
                actionState != OrchestrationActionStatus.Running ||
                !attemptIds.TryGetValue(actionId, out var attemptId) ||
                string.IsNullOrWhiteSpace(attemptId) ||
                dispatchAdmissionAttempts.Contains(attemptId) ||
                dispatchAdmissionAttempts.Count >= MaxDispatchAdmissionAttempts)
                return null;

            string specDigest = SpecDigest(spec);
            if (journal.LatestTaskLifecycleState(TaskId) != "Executing" ||
                journal.LatestTaskLifecyclePlanVersion(TaskId) != PlanVersion ||
                journal.CurrentAttemptId(TaskId, actionId, spec.IdempotencyKey) != attemptId ||
                journal.CurrentIntentPlanVersion(TaskId, actionId, spec.IdempotencyKey) != PlanVersion ||
                journal.CurrentIntentSpecSha256(TaskId, actionId, spec.IdempotencyKey) != specDigest)
                return null;

            var attempt = new OrchestrationAttemptIdentity(TaskId, actionId,
                spec.IdempotencyKey, PlanVersion, attemptId, specDigest);
            if (!attempt.IsValid) return null;
            dispatchAdmissionAttempts.Add(attemptId);
            if (!dispatchAdmission.PublishCurrent(attempt, stamp, nowUtcMilliseconds))
            {
                dispatchAdmissionAttempts.Remove(attemptId);
                return null;
            }
            var grant = new OrchestrationDispatchGrant(attempt, stamp, nowUtcMilliseconds);
            if (!dispatchAdmissionGrants.TryAdd(attemptId, grant))
            {
                _ = dispatchAdmission.Invalidate(attempt, stamp);
                dispatchAdmissionAttempts.Remove(attemptId);
                return null;
            }
            return grant;
        }
    }

    /// <summary>
    /// Durably records the conservative possible-effect boundary after current-stamp
    /// publication but before W05 performs its final provider/target revalidation.
    /// This flush must not be placed after the last target read: storage latency would
    /// reopen a stale-target window. A successful record means the effect may have
    /// occurred, not that native entry is proven. If final admission is refused,
    /// independent proof of non-entry is still required before not-executed reconciliation.
    /// </summary>
    internal OrchestrationPossibleEffectReceipt? RecordPossibleEffect(OrchestrationDispatchGrant grant)
    {
        if (grant == null || !grant.IsValid) return null;
        OrchestrationAttemptIdentity attempt = grant.Attempt;
        lock (gate)
        {
            if (journal == null || attempt.TaskId != TaskId ||
                dispatchAdmission?.IsCurrent(attempt, grant.AuthorizationStamp) != true ||
                !dispatchAdmissionGrants.TryGetValue(attempt.AttemptId, out var currentGrant) ||
                !ReferenceEquals(currentGrant, grant) ||
                Status != OrchestrationTaskStatus.Active || !HasDurablePlanVersion() ||
                !running.ContainsKey(attempt.ActionId) || !currentPlan.Contains(attempt.ActionId) ||
                !actions.TryGetValue(attempt.ActionId, out var spec) ||
                !statuses.TryGetValue(attempt.ActionId, out var actionState) ||
                actionState != OrchestrationActionStatus.Running ||
                !attemptIds.TryGetValue(attempt.ActionId, out var currentAttempt) ||
                currentAttempt != attempt.AttemptId || attempt.PlanVersion != PlanVersion ||
                attempt.IdempotencyKey != spec.IdempotencyKey ||
                attempt.SpecSha256 != SpecDigest(spec))
                return null;
            OrchestrationPossibleEffectReceipt? receipt = journal.RecordPossibleEffect(grant);
            if (receipt == null || !receipt.IsValid)
                return null;
            // The journal record is deliberately conservative and remains durable
            // if cancellation wins during Flush(true). Never publish its receipt to
            // an adapter after the independent authorization generation changed.
            if (dispatchAdmission?.IsCurrent(attempt, grant.AuthorizationStamp) != true)
                return null;
            if (!possibleEffectReceipts.TryAdd(attempt.AttemptId, receipt))
                return null;
            return receipt;
        }
    }

    /// <summary>
    /// Lock-free final managed admission. W05 must call this after its last
    /// provider/target read and immediately before native entry; no callback,
    /// provider read, lock or fallback may intervene. This does not make the
    /// following operating-system call atomic with revocation or cancellation.
    /// </summary>
    internal long NextAuthorizationGeneration =>
        dispatchAdmission?.NextAuthorizationGeneration ?? 0;

    internal bool TryConsumeDispatchAdmission(OrchestrationPossibleEffectReceipt receipt,
        long nowUtcMilliseconds)
    {
        if (receipt == null || !receipt.IsValid ||
            !possibleEffectReceipts.TryGetValue(receipt.Grant.Attempt.AttemptId, out var currentReceipt) ||
            !ReferenceEquals(currentReceipt, receipt) ||
            !dispatchAdmissionGrants.TryGetValue(receipt.Grant.Attempt.AttemptId, out var currentGrant) ||
            !ReferenceEquals(currentGrant, receipt.Grant))
            return false;
        return dispatchAdmission?.TryConsume(receipt.Grant.Attempt,
            receipt.Grant.AuthorizationStamp, nowUtcMilliseconds) ?? false;
    }

    /// <summary>
    /// Authority owners call this on speech correction/discontinuity, observation
    /// replacement/staleness, monitor revocation, cancellation or target/process
    /// lifetime change. A published attempt is retired and cannot be republished.
    /// </summary>
    internal bool InvalidateDispatchAdmission()
    {
        // The gate is an independent atomic authority fence. Do not wait behind
        // task-state locks or journal I/O when a monitor revokes a grant.
        return dispatchAdmission?.Invalidate() ?? false;
    }

    /// <summary>
    /// Records a refusal only when the adapter proves its native call was never entered.
    /// A guard exception or unknown dispatch phase must remain uncertain instead.
    /// </summary>
    internal bool RefuseBeforeDispatch(string actionId, long expectedVersion,
        string attemptId, OrchestrationEvidenceClaim evidenceClaim)
    {
        if (string.IsNullOrWhiteSpace(attemptId) || attemptId.Length > 64 || evidenceClaim == null)
            return false;
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (journal == null || PlanVersion == long.MaxValue || expectedVersion != PlanVersion ||
                Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) ||
                !currentPlan.Contains(actionId) || !actions.TryGetValue(actionId, out var spec) ||
                statuses[actionId] != OrchestrationActionStatus.Running ||
                !running.TryGetValue(actionId, out var cts) ||
                !attemptIds.TryGetValue(actionId, out string? currentAttempt) ||
                !StringComparer.Ordinal.Equals(attemptId, currentAttempt) ||
                journal.CurrentIntentSpecSha256(TaskId, actionId, spec.IdempotencyKey) != SpecDigest(spec))
                return false;
            if (journal.CurrentIntentSpecSha256(TaskId, actionId, spec.IdempotencyKey) != SpecDigest(spec) ||
                evidenceClaim.TaskId != TaskId || evidenceClaim.ActionId != actionId ||
                evidenceClaim.AttemptId != attemptId || evidenceClaim.PlanVersion != expectedVersion ||
                evidenceClaim.IdempotencyKey != spec.IdempotencyKey || evidenceClaim.SpecSha256 != SpecDigest(spec) ||
                evidenceClaim.DispatchPhase != "pre-dispatch-guard" ||
                !journal.ReconcileNotExecuted(evidenceClaim))
                return false;
            running.Remove(actionId);
            CancelAndDispose(cts);
            PlanVersion++;
            attemptIds.Remove(actionId);
            approvalGrants.Remove(actionId);
            statuses[actionId] = OrchestrationActionStatus.Pending;
            RefreshReady();
            string? lifecycle = journal.LatestTaskLifecycleState(TaskId);
            if (lifecycle == null || !journal.RecordTaskLifecycle(TaskId, PlanVersion, lifecycle,
                "plan-version-advanced-after-pre-dispatch-refusal:" + actionId))
            {
                Status = OrchestrationTaskStatus.Paused;
                return false;
            }
            AddEvent("refused-before-dispatch", actionId + ":version:" + PlanVersion);
            return true;
        }
    }

    internal bool Complete(OrchestrationActionResult result)
    {
        if (result == null || string.IsNullOrWhiteSpace(result.ActionId) ||
            string.IsNullOrWhiteSpace(result.Summary) || result.Summary.Length > 512 ||
            result.Evidence?.Length > 4096 || string.IsNullOrWhiteSpace(result.IdempotencyKey) ||
            result.IdempotencyKey.Length > 256 || (result.Success && string.IsNullOrWhiteSpace(result.Evidence)))
            return false;
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (!HasDurablePlanVersion() || result.PlanVersion != PlanVersion || Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) ||
                !currentPlan.Contains(result.ActionId) || !actions.TryGetValue(result.ActionId, out var spec) ||
                !running.TryGetValue(result.ActionId, out var cts) || cts.IsCancellationRequested ||
                statuses[result.ActionId] != OrchestrationActionStatus.Running ||
                !StringComparer.Ordinal.Equals(result.IdempotencyKey, spec.IdempotencyKey) ||
                journal != null && (!attemptIds.TryGetValue(result.ActionId, out string? expectedAttempt) ||
                    string.IsNullOrWhiteSpace(result.AttemptId) || !StringComparer.Ordinal.Equals(result.AttemptId, expectedAttempt)))
            {
                AddEvent("late-or-invalid-result-rejected", result.ActionId);
                return false;
            }
            if (!result.Success || string.IsNullOrWhiteSpace(result.Evidence))
            {
                running.Remove(result.ActionId);
                cts.Dispose();
                if (journal != null)
                {
                    // A failed callback after write-ahead intent is not proof that the
                    // external effect did not happen. Keep the fence and require readback.
                    if (result.EvidenceClaim?.Outcome == "uncertain")
                        _ = journal.MarkUncertain(result.EvidenceClaim);
                    _ = journal.RecordTaskLifecycle(TaskId, PlanVersion, "RecoveryRequired",
                        "external-action-outcome-uncertain:" + result.ActionId);
                    statuses[result.ActionId] = OrchestrationActionStatus.Blocked;
                    Status = OrchestrationTaskStatus.Paused;
                    AddEvent("action-outcome-uncertain", result.ActionId + ": " + result.Summary);
                }
                else
                {
                    statuses[result.ActionId] = OrchestrationActionStatus.Failed;
                    AddEvent("action-failed", result.ActionId + ": " + result.Summary);
                }
                return false;
            }
            try
            {
                if (journal != null)
                {
                    if (result.EvidenceClaim == null || result.EvidenceClaim.TaskId != TaskId ||
                        result.EvidenceClaim.ActionId != result.ActionId ||
                        result.EvidenceClaim.AttemptId != result.AttemptId ||
                        result.EvidenceClaim.PlanVersion != PlanVersion ||
                        result.EvidenceClaim.IdempotencyKey != spec.IdempotencyKey ||
                        result.EvidenceClaim.SpecSha256 != SpecDigest(spec))
                        throw new InvalidOperationException("A task-, action-, attempt-, version- and spec-bound independent evidence claim is required.");
                    journal.RecordVerified(result.EvidenceClaim);
                }
            }
            catch (Exception ex)
            {
                running.Remove(result.ActionId);
                CancelAndDispose(cts);
                statuses[result.ActionId] = OrchestrationActionStatus.Blocked;
                try { _ = journal?.RecordTaskLifecycle(TaskId, PlanVersion, "RecoveryRequired",
                    "verified-receipt-persistence-failed:" + result.ActionId); } catch { /* The journal already failed closed. */ }
                Status = OrchestrationTaskStatus.Paused;
                AddEvent("receipt-persistence-failed", ex.GetType().Name);
                return false;
            }
            running.Remove(result.ActionId);
            cts.Dispose();
            string receiptEvidence = result.EvidenceClaim is { } verifiedClaim
                ? "sha256:" + verifiedClaim.EvidenceSha256
                : result.Evidence;
            var receipt = new OrchestrationReceipt(result.ActionId, PlanVersion, spec.IdempotencyKey,
                true, result.Summary, receiptEvidence, Environment.TickCount64)
            { AttemptId = attemptIds.GetValueOrDefault(result.ActionId) ?? "" };
            receipts.Add(result.ActionId, receipt);
            statuses[result.ActionId] = OrchestrationActionStatus.Succeeded;
            approvalRequirements.Remove(result.ActionId);
            approvalGrants.Remove(result.ActionId);
            AddEvent("action-verified", result.ActionId);
            RefreshReady();
            if (currentPlan.Count > 0 && currentPlan.All(id => statuses[id] == OrchestrationActionStatus.Succeeded))
            {
                if (!PersistTerminal("Completed", "all current-plan actions independently verified"))
                {
                    Status = OrchestrationTaskStatus.Paused;
                    AddEvent("task-completion-persistence-failed", TaskId);
                    return false;
                }
                Status = OrchestrationTaskStatus.Completed;
            }
            return true;
        }
    }

    internal bool Revise(string instruction)
    {
        if (string.IsNullOrWhiteSpace(instruction) || instruction.Length > MaxInstructionLength) return false;
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (!HasDurablePlanVersion() ||
                Status is OrchestrationTaskStatus.Cancelled or OrchestrationTaskStatus.Completed or OrchestrationTaskStatus.Failed ||
                journal?.TaskTerminalCheckpoint(TaskId) != null)
                return false;
            if (PlanVersion == long.MaxValue) return false;
            long revisedVersion = PlanVersion + 1;
            if (journal != null && !journal.RecordTaskLifecycle(TaskId, revisedVersion, "Preparing",
                "instruction-correction:" + Digest(instruction)))
                return false;
            PlanVersion = revisedVersion;
            approvalGrants.Clear();
            approvalRequirements.Clear();
            foreach (var pair in running.ToArray())
            {
                CancelAndDispose(pair.Value);
                running.Remove(pair.Key);
            }
            foreach (string id in currentPlan.ToArray())
                if (statuses[id] is OrchestrationActionStatus.Pending or OrchestrationActionStatus.Ready or OrchestrationActionStatus.Running)
                    statuses[id] = OrchestrationActionStatus.Superseded;
            currentPlan.Clear();
            Instruction = instruction.Trim();
            Status = OrchestrationTaskStatus.Active;
            AddEvent("instruction-revised", "version:" + PlanVersion);
            return true;
        }
    }

    internal bool CancelAction(string actionId, long expectedVersion, string attemptId,
        string reason = "User cancelled the current action.")
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (!HasDurablePlanVersion() || expectedVersion != PlanVersion || Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) ||
                !currentPlan.Contains(actionId) || !running.TryGetValue(actionId, out var cts) ||
                !attemptIds.TryGetValue(actionId, out string? currentAttempt) ||
                !StringComparer.Ordinal.Equals(attemptId, currentAttempt))
                return false;
            if (journal != null && !journal.RecordTaskLifecycle(TaskId, PlanVersion,
                "RecoveryRequired", "action-cancel-requested:" + actionId))
                return false;
            running.Remove(actionId);
            approvalGrants.Remove(actionId);
            CancelAndDispose(cts);
            statuses[actionId] = OrchestrationActionStatus.Blocked;
            Status = OrchestrationTaskStatus.Paused;
            AddEvent("action-cancel-requested-outcome-uncertain", reason);
            return true;
        }
    }

    internal bool Pause()
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (Status != OrchestrationTaskStatus.Active || !HasDurablePlanVersion() ||
                journal != null && !journal.RecordTaskLifecycle(TaskId, PlanVersion, "Paused", "user-paused"))
                return false;
            approvalGrants.Clear();
            foreach (var pair in running.ToArray())
            {
                CancelAndDispose(pair.Value);
                running.Remove(pair.Key);
                statuses[pair.Key] = OrchestrationActionStatus.Blocked;
            }
            Status = OrchestrationTaskStatus.Paused;
            AddEvent("paused", TaskId);
            return true;
        }
    }

    internal bool Resume()
    {
        lock (gate)
        {
            if (Status != OrchestrationTaskStatus.Paused || journal?.TaskTerminalCheckpoint(TaskId) != null ||
                journal?.HasUnresolvedForTask(TaskId) == true ||
                journal != null && journal.LatestTaskLifecyclePlanVersion(TaskId) != PlanVersion ||
                journal?.LatestTaskLifecycleState(TaskId) == "AwaitingApproval" ||
                currentPlan.Any(id => statuses[id] == OrchestrationActionStatus.Blocked) ||
                journal != null && !journal.RecordTaskLifecycle(TaskId, PlanVersion, "Executing", "task-resumed"))
                return false;
            Status = OrchestrationTaskStatus.Active;
            AddEvent("resumed", TaskId);
            RefreshReady();
            return true;
        }
    }


    internal bool YieldToUser(string reason = "User took control.")
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) ||
                !HasDurablePlanVersion() ||
                journal != null && !journal.RecordTaskLifecycle(TaskId, PlanVersion, "Interrupted", "user-takeover:" + reason))
                return false;
            approvalGrants.Clear();
            foreach (var pair in running.ToArray())
            {
                CancelAndDispose(pair.Value);
                running.Remove(pair.Key);
                statuses[pair.Key] = OrchestrationActionStatus.Blocked;
            }
            Status = OrchestrationTaskStatus.Paused;
            AddEvent("user-takeover", reason);
            return true;
        }
    }

    internal bool Cancel(string reason = "User stopped the task.")
    {
        // Revoke native admission before waiting for the task lock or durable
        // terminal checkpoint. The OS call itself cannot be made atomic here.
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (Status is OrchestrationTaskStatus.Cancelled or OrchestrationTaskStatus.Completed or OrchestrationTaskStatus.Failed ||
                journal?.TaskTerminalCheckpoint(TaskId) != null)
                return false;
            bool durable = PersistTerminal("Cancelled", reason);
            foreach (var pair in running.ToArray())
            {
                CancelAndDispose(pair.Value);
                running.Remove(pair.Key);
                statuses[pair.Key] = OrchestrationActionStatus.Cancelled;
            }
            foreach (string id in statuses.Keys.ToArray())
                if (statuses[id] is OrchestrationActionStatus.Pending or OrchestrationActionStatus.Ready)
                    statuses[id] = OrchestrationActionStatus.Cancelled;
            Status = OrchestrationTaskStatus.Cancelled;
            AddEvent(durable ? "cancelled" : "cancelled-not-durable", reason);
            return true;
        }
    }

    internal bool RestoreVerifiedCheckpoint(string actionId, long expectedVersion,
        OrchestrationEvidenceClaim freshClaim, string summary = "Restored after independent readback")
    {
        if (freshClaim == null || string.IsNullOrWhiteSpace(summary) || summary.Length > 512) return false;
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            var durableTerminal = journal?.TaskTerminalCheckpoint(TaskId);
            if (journal == null || !HasDurablePlanVersion() ||
                Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) ||
                durableTerminal != null && (durableTerminal.Phase != "task-completed" ||
                    durableTerminal.PlanVersion != expectedVersion ||
                    currentPlan.Any(id => id != actionId && statuses[id] != OrchestrationActionStatus.Succeeded)) ||
                expectedVersion != PlanVersion || !currentPlan.Contains(actionId) ||
                !actions.TryGetValue(actionId, out var spec) ||
                statuses[actionId] is not (OrchestrationActionStatus.Pending or OrchestrationActionStatus.Ready or OrchestrationActionStatus.Blocked) ||
                !spec.DependsOn.All(id => statuses[id] == OrchestrationActionStatus.Succeeded))
                return false;
            var checkpoint = journal.VerifiedCheckpoint(TaskId, actionId, spec.IdempotencyKey);
            if (checkpoint == null || checkpoint.SpecSha256 != SpecDigest(spec) ||
                freshClaim.TaskId != TaskId || freshClaim.ActionId != actionId ||
                freshClaim.IdempotencyKey != spec.IdempotencyKey ||
                freshClaim.SpecSha256 != SpecDigest(spec) ||
                !journal.VerifyFreshReadback(freshClaim))
                return false;
            receipts.Add(actionId, new OrchestrationReceipt(actionId, checkpoint.PlanVersion, spec.IdempotencyKey,
                true, summary, "sha256:" + checkpoint.EvidenceSha256, Environment.TickCount64)
            { AttemptId = checkpoint.AttemptId });
            statuses[actionId] = OrchestrationActionStatus.Succeeded;
            approvalRequirements.Remove(actionId);
            approvalGrants.Remove(actionId);
            AddEvent("checkpoint-restored", actionId);
            RefreshReady();
            if (currentPlan.Count > 0 && currentPlan.All(id => statuses[id] == OrchestrationActionStatus.Succeeded))
            {
                if (!PersistTerminal("Completed", "all restored checkpoints independently verified"))
                {
                    Status = OrchestrationTaskStatus.Paused;
                    AddEvent("task-completion-persistence-failed", TaskId);
                    return false;
                }
                Status = OrchestrationTaskStatus.Completed;
            }
            return true;
        }
    }

    internal OrchestrationTaskSnapshot CreateSnapshot()
    {
        lock (gate)
        {
            var snapshotActions = actions.Values.OrderBy(x => x.Id, StringComparer.Ordinal)
                .Select(spec =>
                {
                    string specDigest = SpecDigest(spec);
                    string evidenceDigest = "";
                    if (receipts.TryGetValue(spec.Id, out var receipt))
                    {
                        evidenceDigest = receipt.Evidence.StartsWith("sha256:", StringComparison.Ordinal) &&
                            receipt.Evidence.Length == 71
                            ? receipt.Evidence[7..]
                            : Digest(receipt.Evidence);
                    }
                    return new OrchestrationSnapshotAction(spec.Id, spec.Application,
                        spec.DependsOn.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                        spec.IdempotencyKey, specDigest, statuses[spec.Id].ToString(),
                        currentPlan.Contains(spec.Id), evidenceDigest);
                }).ToArray();
            return new OrchestrationTaskSnapshot(1, TaskId, PlanVersion, Status.ToString(),
                Digest(Instruction), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), snapshotActions);
        }
    }

    static string Digest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    internal bool RestoreSnapshot(OrchestrationTaskSnapshot snapshot,
        IReadOnlyDictionary<string, OrchestrationEvidenceClaim> freshEvidence)
    {
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            if (snapshot == null || freshEvidence == null || Status != OrchestrationTaskStatus.Active ||
                running.Count != 0 || receipts.Count != 0 || snapshot.SchemaVersion != 1 || snapshot.TaskId != TaskId ||
                snapshot.PlanVersion != PlanVersion || snapshot.InstructionSha256 != Digest(Instruction) ||
                snapshot.Actions == null || snapshot.Actions.Length != actions.Count ||
                snapshot.SavedAtUtcMilliseconds < 1 ||
                snapshot.Status is not ("Active" or "Paused" or "Cancelled" or "Completed" or "Failed"))
                return false;

            var snapshotById = new Dictionary<string, OrchestrationSnapshotAction>(StringComparer.Ordinal);
            foreach (var item in snapshot.Actions)
                if (item == null || string.IsNullOrWhiteSpace(item.Id) ||
                    item.DependsOn == null || !snapshotById.TryAdd(item.Id, item)) return false;

            foreach (var spec in actions.Values)
            {
                if (!snapshotById.TryGetValue(spec.Id, out var saved) ||
                    saved.Application != spec.Application || saved.IdempotencyKey != spec.IdempotencyKey ||
                    !saved.DependsOn.SequenceEqual(spec.DependsOn.OrderBy(x => x, StringComparer.Ordinal)) ||
                    saved.SpecSha256 != SpecDigest(spec))
                    return false;
            }

            var unresolved = journal?.Inspect().NeedsReconciliation.ToHashSet(StringComparer.Ordinal)
                ?? new HashSet<string>(StringComparer.Ordinal);
            var checkpoints = new Dictionary<string, OrchestrationJournalEntry>(StringComparer.Ordinal);
            var notExecutedCheckpoints = new Dictionary<string, OrchestrationJournalEntry>(StringComparer.Ordinal);
            var verifiedNeedsReadback = new HashSet<string>(StringComparer.Ordinal);
            var savedStates = new Dictionary<string, OrchestrationActionStatus>(StringComparer.Ordinal);
            foreach (var saved in snapshot.Actions)
            {
                if (!Enum.TryParse<OrchestrationActionStatus>(saved.State, out var parsed) ||
                    !Enum.IsDefined(typeof(OrchestrationActionStatus), parsed)) return false;
                savedStates.Add(saved.Id, parsed);
                var notExecuted = journal?.NotExecutedCheckpoint(TaskId, saved.Id, saved.IdempotencyKey);
                if (notExecuted != null)
                {
                    if (parsed == OrchestrationActionStatus.Succeeded ||
                        notExecuted.SpecSha256 != saved.SpecSha256 ||
                        notExecuted.PlanVersion > snapshot.PlanVersion ||
                        !saved.IsCurrent && notExecuted.PlanVersion >= snapshot.PlanVersion)
                        return false;
                    notExecutedCheckpoints.Add(saved.Id, notExecuted);
                    continue;
                }
                var checkpoint = journal?.VerifiedCheckpoint(TaskId, saved.Id, saved.IdempotencyKey);
                bool mayRecover = parsed is OrchestrationActionStatus.Pending or OrchestrationActionStatus.Ready or
                    OrchestrationActionStatus.Running or OrchestrationActionStatus.Blocked or OrchestrationActionStatus.Succeeded;
                if (checkpoint != null && mayRecover)
                {
                    bool freshVerified = freshEvidence.TryGetValue(saved.Id, out var evidenceClaim) &&
                        evidenceClaim != null && checkpoint.SpecSha256 == saved.SpecSha256 &&
                        evidenceClaim.TaskId == TaskId && evidenceClaim.ActionId == saved.Id &&
                        evidenceClaim.IdempotencyKey == saved.IdempotencyKey &&
                        evidenceClaim.SpecSha256 == saved.SpecSha256 &&
                        journal != null && journal.VerifyFreshReadback(evidenceClaim);
                    if (!freshVerified)
                    {
                        if (parsed == OrchestrationActionStatus.Succeeded) return false;
                        verifiedNeedsReadback.Add(saved.Id);
                    }
                    else
                    {
                        if (parsed == OrchestrationActionStatus.Succeeded &&
                            checkpoint.EvidenceSha256 != saved.EvidenceSha256)
                            return false;
                        checkpoints.Add(saved.Id, checkpoint);
                    }
                }
                else if (parsed == OrchestrationActionStatus.Succeeded)
                    return false;
                else if (checkpoint != null)
                    return false;
            }

            foreach (var saved in snapshot.Actions)
            {
                var state = savedStates[saved.Id];
                if ((state == OrchestrationActionStatus.Succeeded || checkpoints.ContainsKey(saved.Id)) &&
                    saved.DependsOn.Any(dependency =>
                        !snapshotById.TryGetValue(dependency, out var prior) ||
                        savedStates[dependency] != OrchestrationActionStatus.Succeeded &&
                        !checkpoints.ContainsKey(dependency)))
                    return false;
            }
            if (snapshot.Status == "Completed" &&
                snapshot.Actions.Any(saved => saved.IsCurrent &&
                    savedStates[saved.Id] != OrchestrationActionStatus.Succeeded &&
                    !checkpoints.ContainsKey(saved.Id)))
                return false;

            var restoredStatus = Enum.Parse<OrchestrationTaskStatus>(snapshot.Status);
            long? lifecyclePlanVersion = journal?.LatestTaskLifecyclePlanVersion(TaskId);
            string? lifecycleState = journal?.LatestTaskLifecycleState(TaskId);
            var expectedReconciliationDigests = notExecutedCheckpoints
                .Where(pair => snapshotById[pair.Key].IsCurrent && pair.Value.PlanVersion == snapshot.PlanVersion)
                .SelectMany(pair => new[]
                {
                    Digest("plan-version-advanced-after-not-executed-reconciliation:" + pair.Key),
                    Digest("plan-version-advanced-after-pre-dispatch-refusal:" + pair.Key),
                    Digest("recovered-not-executed-checkpoint-before-plan-version-advance")
                }).ToHashSet(StringComparer.Ordinal);
            bool hasCurrentNotExecutedAtSnapshotVersion = expectedReconciliationDigests.Count > 0;
            bool lifecycleVersionAlreadyAdvanced = journal != null &&
                snapshot.PlanVersion < long.MaxValue &&
                lifecyclePlanVersion == snapshot.PlanVersion + 1 &&
                journal.TaskLifecycleHistory(TaskId).Any(entry =>
                    entry.PlanVersion == snapshot.PlanVersion + 1 && entry.Phase == "task-state" &&
                    expectedReconciliationDigests.Contains(entry.EvidenceSha256));
            if (journal != null && (lifecyclePlanVersion == null ||
                lifecyclePlanVersion != snapshot.PlanVersion && !lifecycleVersionAlreadyAdvanced))
                return false;

            long restoredPlanVersion = lifecycleVersionAlreadyAdvanced
                ? snapshot.PlanVersion + 1 : snapshot.PlanVersion;
            if (lifecycleState == "Completed" &&
                (journal?.HasUnresolvedForTask(TaskId) == true ||
                 snapshot.Actions.Any(saved => saved.IsCurrent && !checkpoints.ContainsKey(saved.Id))))
                return false;
            if (lifecycleState is "Cancelled" or "Completed" or "Failed")
                restoredStatus = Enum.Parse<OrchestrationTaskStatus>(lifecycleState);
            else if (lifecycleState is "Paused" or "Interrupted" or "RecoveryRequired" or "AwaitingApproval")
                restoredStatus = OrchestrationTaskStatus.Paused;
            var durableTerminal = journal?.TaskTerminalCheckpoint(TaskId);
            if (durableTerminal != null)
            {
                if (durableTerminal.PlanVersion != restoredPlanVersion) return false;
                var journalTerminalStatus = durableTerminal.Phase switch
                {
                    "task-cancelled" => OrchestrationTaskStatus.Cancelled,
                    "task-completed" => OrchestrationTaskStatus.Completed,
                    "task-failed" => OrchestrationTaskStatus.Failed,
                    _ => throw new InvalidDataException("Unknown durable task terminal state.")
                };
                if ((restoredStatus is OrchestrationTaskStatus.Cancelled or
                    OrchestrationTaskStatus.Completed or OrchestrationTaskStatus.Failed) &&
                    restoredStatus != journalTerminalStatus)
                    return false;
                if (journalTerminalStatus == OrchestrationTaskStatus.Completed &&
                    snapshot.Actions.Any(saved => saved.IsCurrent && !checkpoints.ContainsKey(saved.Id)))
                    return false;
                restoredStatus = journalTerminalStatus;
            }

            bool recoverPlanVersionAdvance = !lifecycleVersionAlreadyAdvanced &&
                durableTerminal == null &&
                restoredStatus is not (OrchestrationTaskStatus.Cancelled or OrchestrationTaskStatus.Completed or OrchestrationTaskStatus.Failed) &&
                hasCurrentNotExecutedAtSnapshotVersion;
            if (recoverPlanVersionAdvance)
            {
                if (snapshot.PlanVersion == long.MaxValue || journal == null || lifecycleState == null)
                    return false;
                restoredPlanVersion++;
                if (!journal.RecordTaskLifecycle(TaskId, restoredPlanVersion, lifecycleState,
                    "recovered-not-executed-checkpoint-before-plan-version-advance"))
                    return false;
            }

            // The journal checkpoint is authoritative. Apply the recovered version
            // only after its durable lifecycle append succeeds, and before mutating
            // action state or returning a resumable task.
            PlanVersion = restoredPlanVersion;

            bool needsReconciliation = false;
            foreach (var saved in snapshot.Actions)
            {
                currentPlan.Remove(saved.Id);
                if (saved.IsCurrent) currentPlan.Add(saved.Id);
                var state = savedStates[saved.Id];
                if (notExecutedCheckpoints.ContainsKey(saved.Id))
                {
                    statuses[saved.Id] = saved.IsCurrent
                        ? OrchestrationActionStatus.Pending : OrchestrationActionStatus.Superseded;
                }
                else if (checkpoints.TryGetValue(saved.Id, out var checkpoint))
                {
                    receipts[saved.Id] = new OrchestrationReceipt(saved.Id, checkpoint.PlanVersion,
                        saved.IdempotencyKey, true, "Restored after fresh independent readback",
                        "sha256:" + checkpoint.EvidenceSha256, Environment.TickCount64)
                    { AttemptId = checkpoint.AttemptId };
                    statuses[saved.Id] = OrchestrationActionStatus.Succeeded;
                }
                else if (state == OrchestrationActionStatus.Running ||
                    state == OrchestrationActionStatus.Blocked ||
                    unresolved.Contains(saved.IdempotencyKey) ||
                    verifiedNeedsReadback.Contains(saved.Id))
                {
                    statuses[saved.Id] = OrchestrationActionStatus.Blocked;
                    needsReconciliation = true;
                }
                else if (state is OrchestrationActionStatus.Failed or OrchestrationActionStatus.Cancelled or OrchestrationActionStatus.Superseded)
                    statuses[saved.Id] = state;
                else
                    statuses[saved.Id] = OrchestrationActionStatus.Pending;
            }

            // A durable terminal journal transition wins over a stale pre-transition
            // snapshot. Verified journal records can also recover a crash before receipt
            // or snapshot publication, but only with matching fresh independent readback.
            Status = restoredStatus is OrchestrationTaskStatus.Cancelled or
                OrchestrationTaskStatus.Completed or OrchestrationTaskStatus.Failed
                ? restoredStatus
                : needsReconciliation ? OrchestrationTaskStatus.Paused : restoredStatus;
            RefreshReady();
            if ((Status is OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Completed) &&
                currentPlan.Count > 0 && currentPlan.All(id => statuses[id] == OrchestrationActionStatus.Succeeded))
            {
                if (!PersistTerminal("Completed", "all restored actions have verified journal checkpoints"))
                {
                    Status = OrchestrationTaskStatus.Paused;
                    AddEvent("task-completion-persistence-failed", TaskId);
                }
                else Status = OrchestrationTaskStatus.Completed;
            }
            AddEvent(needsReconciliation ? "snapshot-restored-needs-reconciliation" : "snapshot-restored",
                "actions:" + snapshot.Actions.Length);
            return true;
        }
    }

    internal bool ReconcileBlockedAsNotExecuted(string actionId, OrchestrationEvidenceClaim evidenceClaim)
    {
        if (evidenceClaim == null) return false;
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            bool isCurrent = currentPlan.Contains(actionId);
            if (journal == null || !HasDurablePlanVersion() || journal.TaskTerminalCheckpoint(TaskId) != null ||
                Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) ||
                !actions.TryGetValue(actionId, out var spec) ||
                statuses[actionId] is not (OrchestrationActionStatus.Blocked or OrchestrationActionStatus.Superseded) ||
                isCurrent && (statuses[actionId] != OrchestrationActionStatus.Blocked || PlanVersion == long.MaxValue))
                return false;
            string? blockedAttempt = journal.CurrentAttemptId(TaskId, actionId, spec.IdempotencyKey);
            long? intentVersion = journal.CurrentIntentPlanVersion(TaskId, actionId, spec.IdempotencyKey);
            if (string.IsNullOrWhiteSpace(blockedAttempt) || intentVersion == null ||
                evidenceClaim.TaskId != TaskId || evidenceClaim.ActionId != actionId ||
                evidenceClaim.AttemptId != blockedAttempt || evidenceClaim.PlanVersion != intentVersion ||
                evidenceClaim.IdempotencyKey != spec.IdempotencyKey || evidenceClaim.SpecSha256 != SpecDigest(spec) ||
                !journal.ReconcileNotExecuted(evidenceClaim))
                return false;
            if (isCurrent)
            {
                // A current-plan retry is a new execution decision. Historical
                // superseded work is reconciled but is never silently reactivated.
                PlanVersion++;
                statuses[actionId] = OrchestrationActionStatus.Pending;
                RefreshReady();
                string? lifecycle = journal.LatestTaskLifecycleState(TaskId);
                if (lifecycle == null || !journal.RecordTaskLifecycle(TaskId, PlanVersion, lifecycle,
                    "plan-version-advanced-after-not-executed-reconciliation:" + actionId))
                {
                    Status = OrchestrationTaskStatus.Paused;
                    return false;
                }
            }
            else statuses[actionId] = OrchestrationActionStatus.Superseded;
            AddEvent(isCurrent ? "blocked-action-reconciled-not-executed" :
                "superseded-action-reconciled-not-executed", actionId + ":version:" + PlanVersion);
            return CompleteIfCurrentPlanVerified("current plan verified after not-executed reconciliation");
        }
    }

    internal bool ReconcileBlockedAsVerified(string actionId, OrchestrationEvidenceClaim evidenceClaim, string summary)
    {
        if (evidenceClaim == null || string.IsNullOrWhiteSpace(summary) || summary.Length > 512) return false;
        dispatchAdmission?.BeginMutation();
        lock (gate)
        {
            dispatchAdmission?.EndMutation();
            bool isCurrent = currentPlan.Contains(actionId);
            if (journal == null || !HasDurablePlanVersion() || journal.TaskTerminalCheckpoint(TaskId) != null ||
                Status is not (OrchestrationTaskStatus.Active or OrchestrationTaskStatus.Paused) ||
                !actions.TryGetValue(actionId, out var spec) ||
                statuses[actionId] is not (OrchestrationActionStatus.Blocked or OrchestrationActionStatus.Superseded) ||
                !spec.DependsOn.All(id => statuses[id] == OrchestrationActionStatus.Succeeded))
                return false;
            string? blockedAttempt = journal.CurrentAttemptId(TaskId, actionId, spec.IdempotencyKey);
            long? intentVersion = journal.CurrentIntentPlanVersion(TaskId, actionId, spec.IdempotencyKey);
            if (journal.CurrentIntentSpecSha256(TaskId, actionId, spec.IdempotencyKey) != SpecDigest(spec) ||
                string.IsNullOrWhiteSpace(blockedAttempt) || intentVersion == null ||
                evidenceClaim.TaskId != TaskId || evidenceClaim.ActionId != actionId ||
                evidenceClaim.AttemptId != blockedAttempt || evidenceClaim.PlanVersion != intentVersion ||
                evidenceClaim.IdempotencyKey != spec.IdempotencyKey || evidenceClaim.SpecSha256 != SpecDigest(spec) ||
                !journal.ReconcileVerified(evidenceClaim))
                return false;
            var verifiedAttempt = journal.VerifiedCheckpoint(TaskId, actionId, spec.IdempotencyKey);
            if (verifiedAttempt == null) return false;
            receipts[actionId] = new OrchestrationReceipt(actionId, evidenceClaim.PlanVersion, spec.IdempotencyKey,
                true, summary, "sha256:" + evidenceClaim.EvidenceSha256, Environment.TickCount64)
            { AttemptId = verifiedAttempt.AttemptId };
            statuses[actionId] = OrchestrationActionStatus.Succeeded;
            approvalRequirements.Remove(actionId);
            approvalGrants.Remove(actionId);
            AddEvent("blocked-action-reconciled-verified", actionId);
            RefreshReady();
            return CompleteIfCurrentPlanVerified("current plan verified after independent reconciliation");
        }
    }

    internal long CurrentApprovalContextRevision(string actionId)
    {
        lock (gate) return approvalRequirements.TryGetValue(actionId, out var requirement)
            ? requirement.ContextRevision : 0L;
    }

    internal string? CurrentEvidenceSpecDigest(string actionId)
    {
        lock (gate) return actions.TryGetValue(actionId, out var spec) ? SpecDigest(spec) : null;
    }

    internal string? CurrentEvidenceIdempotencyKey(string actionId)
    {
        lock (gate) return actions.TryGetValue(actionId, out var spec) ? spec.IdempotencyKey : null;
    }

    internal long? CurrentEvidenceIntentPlanVersion(string actionId)
    {
        lock (gate)
        {
            if (journal == null || !actions.TryGetValue(actionId, out var spec)) return null;
            return journal.CurrentIntentPlanVersion(TaskId, actionId, spec.IdempotencyKey);
        }
    }

    static string SpecDigest(OrchestrationActionSpec spec)
    {
        string canonical = JsonSerializer.Serialize(new
        {
            id = spec.Id,
            application = spec.Application,
            dependsOn = spec.DependsOn.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            idempotencyKey = spec.IdempotencyKey,
            description = spec.Description,
            preconditions = spec.Preconditions,
            completionCriteria = spec.CompletionCriteria
        });
        return Digest(canonical);
    }

    internal string? CurrentAttemptId(string actionId)
    {
        lock (gate)
            return attemptIds.TryGetValue(actionId, out var attemptId) ? attemptId : null;
    }

    internal IReadOnlyList<OrchestrationReceipt> Receipts()
    {
        lock (gate) return receipts.Values.ToArray();
    }

    internal IReadOnlyList<string> TopologicalOrder()
    {
        lock (gate)
        {
            var result = new List<string>();
            var remaining = new HashSet<string>(currentPlan, StringComparer.Ordinal);
            var completed = new HashSet<string>(actions.Keys.Where(id => !currentPlan.Contains(id) && statuses[id] == OrchestrationActionStatus.Succeeded), StringComparer.Ordinal);
            while (remaining.Count > 0)
            {
                string[] ready = remaining.Where(id => actions[id].DependsOn.All(d => completed.Contains(d)))
                    .OrderBy(id => id, StringComparer.Ordinal).ToArray();
                if (ready.Length == 0) throw new InvalidOperationException("The action dependency graph contains a cycle or missing dependency.");
                result.AddRange(ready);
                foreach (string id in ready) { remaining.Remove(id); completed.Add(id); }
            }
            return result;
        }
    }

    void ValidateGraph()
    {
        foreach (var action in actions.Values)
            foreach (string dependency in action.DependsOn)
                if (!actions.ContainsKey(dependency) || dependency == action.Id)
                    throw new ArgumentException("Unknown or self dependency: " + dependency);
        _ = TopologicalOrder();
    }

    void RefreshReady()
    {
        if (Status != OrchestrationTaskStatus.Active) return;
        foreach (string id in currentPlan)
            if (statuses[id] == OrchestrationActionStatus.Pending &&
                actions[id].DependsOn.All(d => statuses[d] == OrchestrationActionStatus.Succeeded))
                statuses[id] = OrchestrationActionStatus.Ready;
    }

    bool HasDurablePlanVersion() =>
        journal == null || journal.LatestTaskLifecyclePlanVersion(TaskId) == PlanVersion;

    void EnsureActive()
    {
        if (Status != OrchestrationTaskStatus.Active || !HasDurablePlanVersion())
            throw new InvalidOperationException("The task is not active at the journal-authoritative plan version.");
    }

    bool CompleteIfCurrentPlanVerified(string detail)
    {
        if (currentPlan.Count == 0 ||
            !currentPlan.All(id => statuses[id] == OrchestrationActionStatus.Succeeded) ||
            journal?.HasUnresolvedForTask(TaskId) == true)
            return true;
        if (!PersistTerminal("Completed", detail))
        {
            Status = OrchestrationTaskStatus.Paused;
            AddEvent("task-completion-persistence-failed", TaskId);
            return false;
        }
        Status = OrchestrationTaskStatus.Completed;
        return true;
    }

    bool PersistTerminal(string terminalState, string detail)
    {
        if (journal == null) return true;
        try
        {
            var existing = journal.TaskTerminalCheckpoint(TaskId);
            if (existing != null)
                return existing.PlanVersion == PlanVersion &&
                    existing.Phase == "task-" + terminalState.ToLowerInvariant();
            return journal.RecordTaskTerminal(TaskId, PlanVersion, terminalState, detail ?? "");
        }
        catch (Exception ex)
        {
            AddEvent("terminal-state-journal-failed", ex.GetType().Name);
            return false;
        }
    }

    // CancelAsync signals the token synchronously. Never wait under gate for
    // executor callbacks that may themselves need the task lock.
    static void CancelAndDispose(CancellationTokenSource source) => _ = RetireAsync(source);

    static async System.Threading.Tasks.Task RetireAsync(CancellationTokenSource source)
    {
        try { await source.CancelAsync().ConfigureAwait(false); }
        catch (AggregateException) { /* Faulty callbacks cannot abort the transition. */ }
        finally { source.Dispose(); }
    }

    void AddEvent(string kind, string detail)
    {
        events.Enqueue(new(++sequence, PlanVersion, kind, detail.Length <= 240 ? detail : detail[..240]));
        while (events.Count > eventLimit) events.Dequeue();
    }
}
