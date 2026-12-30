using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Diagnostics;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace DrewOrbit;

internal sealed record OrchestrationJournalEntry(
    int SchemaVersion, long Sequence, long IntentSequence, string AttemptId, string TaskId, long PlanVersion,
    string ActionId, string IdempotencyKey, string SpecSha256, string Phase, string EvidenceSha256,
    string EvidenceBindingSha256, long UtcMilliseconds, string PreviousHash, string RecordHash);

public sealed record OrchestrationEvidenceClaim(
    string TaskId, string ActionId, string AttemptId, long PlanVersion, string IdempotencyKey,
    string SpecSha256, string Outcome, string DispatchPhase, string SourceId, string ObservationId,
    long ObservedAtUtcMilliseconds, string EvidenceSha256);

public interface IOrchestrationEvidenceVerifier
{
    // Implementations must independently compare the claim with a fresh native/application readback.
    // Returning true is an explicit trust decision; a caller-supplied string or hash alone is not proof.
    bool Verify(OrchestrationEvidenceClaim claim);
}

internal sealed record OrchestrationJournalSnapshot(
    int IntentCount, int VerifiedCount, IReadOnlyList<string> NeedsReconciliation);

/// <summary>
/// Local write-ahead ledger. Intent is flushed before dispatch. Sequence numbers,
/// schema validation, checksums and a hash chain detect accidental corruption and
/// ordinary edits; the unkeyed chain is NOT an authenticated signature.
/// </summary>
internal sealed class OrchestrationJournal : IDisposable
{
    const int CurrentSchemaVersion = 5;
    const long MaxJournalBytes = 16L * 1024 * 1024;
    const int MaxLifecycleEvents = 2048;
    const long MaxEvidenceAgeMilliseconds = 30_000;
    const string ZeroHash = "0000000000000000000000000000000000000000000000000000000000000000";
    readonly object gate = new();
    readonly string path;
    readonly FileStream lease;
    readonly IOrchestrationEvidenceVerifier evidenceVerifier;
    readonly Action<string>? faultInjector;
    FileStream? stream;
    readonly Dictionary<string, OrchestrationJournalEntry> latest = new(StringComparer.Ordinal);
    long sequence;
    long totalDurableFlushCount;
    long lastIntentSequence;
    OrchestrationJournalEntry? compactionAnchor;
    string lastHash = ZeroHash;
    bool disposed;
    object? asyncWriterLease;
    static readonly AsyncLocal<object?> ActiveAsyncWriterLease = new();

    internal double LastSerializationMilliseconds { get; private set; }
    internal double LastAppendMilliseconds { get; private set; }
    internal double LastDurableFlushMilliseconds { get; private set; }
    internal long LastSerializedRecordBytes { get; private set; }
    internal long LastDurableFlushCount { get; private set; }
    internal long TotalDurableFlushCount => Interlocked.Read(ref totalDurableFlushCount);

    internal OrchestrationJournal(string path, IOrchestrationEvidenceVerifier evidenceVerifier,
        Action<string>? faultInjector = null)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A local journal path is required.");
        this.evidenceVerifier = evidenceVerifier ?? throw new ArgumentNullException(nameof(evidenceVerifier));
        this.faultInjector = faultInjector;
        this.path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
        // Own the journal for the entire replay/append lifetime. This closes the
        // replay-then-open race where another writer could append between those phases.
        lease = new FileStream(this.path + ".lease", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None, 1, FileOptions.WriteThrough);
        try
        {
            foreach (string orphan in Directory.GetFiles(Path.GetDirectoryName(this.path)!,
                Path.GetFileName(this.path) + ".compact.*.tmp"))
                try { File.Delete(orphan); } catch (IOException) { }
            stream = new FileStream(this.path, FileMode.OpenOrCreate, FileAccess.ReadWrite,
                FileShare.Read | FileShare.Delete, 4096, FileOptions.WriteThrough);
            Fault("after-journal-open");
            if (stream.Length > MaxJournalBytes)
                throw new InvalidDataException("The orchestration journal exceeds its bounded size; compact or reconcile it before continuing.");
            stream.Position = 0;
            using (var reader = new StreamReader(stream, Encoding.UTF8, true, 4096, leaveOpen: true))
            {
                while (reader.ReadLine() is string line)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        throw new InvalidDataException("The orchestration journal contains an empty or partial record.");
                    OrchestrationJournalEntry entry;
                    try { entry = JsonSerializer.Deserialize<OrchestrationJournalEntry>(line) ?? throw new InvalidDataException("Empty journal record."); }
                    catch (JsonException ex) { throw new InvalidDataException("The orchestration journal is corrupt; reconcile it before continuing.", ex); }
                    Apply(entry);
                }
            }
            stream.Position = stream.Length;
        }
        catch
        {
            stream?.Dispose();
            lease.Dispose();
            throw;
        }
    }

    internal object AcquireAsyncWriterOwnership()
    {
        // Reject an already-owned journal before taking its I/O lock. The active
        // writer holds that lock across append/flush; a second wrapper must not
        // wait behind a stalled durable operation and deadlock shutdown.
        if (Volatile.Read(ref asyncWriterLease) != null)
            throw new InvalidOperationException("This journal already has an active asynchronous writer.");
        lock (gate)
        {
            ThrowIfDisposed();
            if (Volatile.Read(ref asyncWriterLease) != null)
                throw new InvalidOperationException("This journal already has an active asynchronous writer.");
            object token = new();
            Volatile.Write(ref asyncWriterLease, token);
            return token;
        }
    }

    internal void ReleaseAsyncWriterOwnership(object token)
    {
        lock (gate)
        {
            if (!ReferenceEquals(Volatile.Read(ref asyncWriterLease), token))
                throw new InvalidOperationException("The asynchronous journal writer does not own this journal.");
            Volatile.Write(ref asyncWriterLease, null);
        }
    }

    internal void ExecuteAsAsyncWriter(object token, Action operation)
    {
        if (operation == null) throw new ArgumentNullException(nameof(operation));
        lock (gate)
        {
            ThrowIfDisposed();
            if (!ReferenceEquals(Volatile.Read(ref asyncWriterLease), token))
                throw new InvalidOperationException("The asynchronous journal writer lease is no longer valid.");
        }
        object? prior = ActiveAsyncWriterLease.Value;
        ActiveAsyncWriterLease.Value = token;
        try { operation(); }
        finally { ActiveAsyncWriterLease.Value = prior; }
    }

    void EnsureWriterOwnership()
    {
        object? owner = Volatile.Read(ref asyncWriterLease);
        if (owner != null && !ReferenceEquals(ActiveAsyncWriterLease.Value, owner))
            throw new InvalidOperationException("Synchronous journal mutation is fenced while the asynchronous writer owns this journal.");
    }

    internal long CurrentRecordSequence()
    {
        lock (gate) { ThrowIfDisposed(); return sequence; }
    }

    internal bool TryBegin(string taskId, long planVersion, string actionId, string idempotencyKey, string specSha256)
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            Require(taskId, nameof(taskId), 128); Require(actionId, nameof(actionId), 128); Require(idempotencyKey, nameof(idempotencyKey), 256);
            if (planVersion < 1) throw new ArgumentOutOfRangeException(nameof(planVersion));
            if (!IsDigest(specSha256))
                throw new ArgumentException("A valid action specification digest is required.", nameof(specSha256));
            if (idempotencyKey.StartsWith("$task:", StringComparison.Ordinal) ||
                latest.TryGetValue("$task:" + taskId, out var terminalTask) &&
                terminalTask.Phase.StartsWith("task-", StringComparison.Ordinal) ||
                IsTerminalLifecycleState(LatestTaskLifecycleStateUnsafe(taskId)))
                return false;
            // The journal itself serializes potentially effectful attempts per task;
            // callers cannot bypass the orchestrator's task-wide unresolved fence.
            if (latest.Values.Any(entry => entry.TaskId == taskId &&
                entry.Phase is "intent" or "possible-effect" or "uncertain"))
                return false;
            if (latest.TryGetValue(idempotencyKey, out var prior) &&
                (prior.Phase != "not-executed" || prior.TaskId != taskId || prior.ActionId != actionId ||
                 prior.PlanVersion >= planVersion || prior.SpecSha256 != specSha256))
                return false;
            Append(taskId, planVersion, actionId, idempotencyKey, specSha256, "intent", "", "");
            return true;
        }
    }

    internal OrchestrationPossibleEffectReceipt? RecordPossibleEffect(OrchestrationDispatchGrant grant)
    {
        EnsureWriterOwnership();
        if (grant == null || !grant.IsValid) return null;
        OrchestrationAttemptIdentity attempt = grant.Attempt;
        lock (gate)
        {
            ThrowIfDisposed();
            if (!latest.TryGetValue(attempt.IdempotencyKey, out var prior) ||
                prior.Phase != "intent" || prior.TaskId != attempt.TaskId ||
                prior.ActionId != attempt.ActionId || prior.PlanVersion != attempt.PlanVersion ||
                prior.AttemptId != attempt.AttemptId || prior.SpecSha256 != attempt.SpecSha256)
                return null;
            Append(attempt.TaskId, attempt.PlanVersion, attempt.ActionId,
                attempt.IdempotencyKey, attempt.SpecSha256, "possible-effect", "", "");
            OrchestrationJournalEntry receiptEntry = latest[attempt.IdempotencyKey];
            return new OrchestrationPossibleEffectReceipt(grant, receiptEntry.Sequence,
                receiptEntry.RecordHash, receiptEntry.UtcMilliseconds);
        }
    }

    internal bool MarkUncertain(OrchestrationEvidenceClaim claim)
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(claim?.IdempotencyKey) || !latest.TryGetValue(claim.IdempotencyKey, out var prior) ||
                prior.Phase is not ("intent" or "possible-effect") || !ClaimMatchesIntent(claim, prior, "uncertain") ||
                !VerifyEvidence(claim))
                return false;
            Append(claim.TaskId, claim.PlanVersion, claim.ActionId, claim.IdempotencyKey,
                claim.SpecSha256, "uncertain", claim.EvidenceSha256, EvidenceBindingDigest(claim));
            return true;
        }
    }

    internal void RecordVerified(OrchestrationEvidenceClaim claim)
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(claim?.IdempotencyKey) || !latest.TryGetValue(claim.IdempotencyKey, out var prior) ||
                prior.Phase is not ("intent" or "possible-effect" or "uncertain") || !ClaimMatchesIntent(claim, prior, "verified-executed") ||
                !VerifyEvidence(claim))
                throw new InvalidOperationException("Fresh independently verified evidence for the exact active attempt is required.");
            Append(claim.TaskId, claim.PlanVersion, claim.ActionId, claim.IdempotencyKey,
                claim.SpecSha256, "verified", claim.EvidenceSha256, EvidenceBindingDigest(claim));
        }
    }

    internal bool ReconcileVerified(OrchestrationEvidenceClaim claim)
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(claim?.IdempotencyKey) || !latest.TryGetValue(claim.IdempotencyKey, out var prior) ||
                prior.Phase is not ("intent" or "possible-effect" or "uncertain") || !ClaimMatchesIntent(claim, prior, "verified-executed") ||
                !VerifyEvidence(claim))
                return false;
            Append(claim.TaskId, claim.PlanVersion, claim.ActionId, claim.IdempotencyKey,
                claim.SpecSha256, "verified", claim.EvidenceSha256, EvidenceBindingDigest(claim));
            return true;
        }
    }

    internal bool ReconcileNotExecuted(OrchestrationEvidenceClaim claim)
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(claim?.IdempotencyKey) || !latest.TryGetValue(claim.IdempotencyKey, out var prior) ||
                prior.Phase is not ("intent" or "possible-effect" or "uncertain") || !ClaimMatchesIntent(claim, prior, "proven-not-executed") ||
                claim.DispatchPhase is not ("pre-dispatch-guard" or "independent-readback") ||
                !VerifyEvidence(claim))
                return false;
            Append(claim.TaskId, claim.PlanVersion, claim.ActionId, claim.IdempotencyKey,
                claim.SpecSha256, "not-executed", claim.EvidenceSha256, EvidenceBindingDigest(claim));
            return true;
        }
    }

    internal bool RecordTaskLifecycle(string taskId, long planVersion, string state, string detail)
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            Require(taskId, nameof(taskId), 128);
            if (planVersion < 1) throw new ArgumentOutOfRangeException(nameof(planVersion));
            if (!IsLifecycleState(state) || state is "Cancelled" or "Completed" or "Failed")
                throw new ArgumentException("A nonterminal lifecycle state is required.", nameof(state));
            if (detail == null || detail.Length > 4096 ||
                latest.ContainsKey("$task:" + taskId) || IsTerminalLifecycleState(LatestTaskLifecycleStateUnsafe(taskId)))
                return false;
            string? prior = LatestTaskLifecycleStateUnsafe(taskId);
            var priorEvent = latest.Values.Where(x => x.Phase == "task-state" && x.TaskId == taskId)
                .OrderByDescending(x => x.IntentSequence).FirstOrDefault();
            if (priorEvent != null && priorEvent.PlanVersion > planVersion) return false;
            if (!CanTransitionLifecycle(prior, state)) return false;
            if (prior == state && priorEvent?.PlanVersion == planVersion) return true;
            int retained = latest.Values.Count(x => x.Phase == "task-state");
            if (retained >= MaxLifecycleEvents) _ = CompactCore(MaxLifecycleEvents - 1);
            AppendTaskLifecycle(taskId, planVersion, state, detail);
            return true;
        }
    }

    internal string? LatestTaskLifecycleState(string taskId)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return LatestTaskLifecycleStateUnsafe(taskId);
        }
    }

    internal long? LatestTaskLifecyclePlanVersion(string taskId)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.Values.Where(x => x.Phase == "task-state" && x.TaskId == taskId)
                .OrderByDescending(x => x.IntentSequence).Select(x => (long?)x.PlanVersion).FirstOrDefault();
        }
    }

    internal IReadOnlyList<OrchestrationJournalEntry> TaskLifecycleHistory(string taskId)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.Values.Where(x => x.Phase == "task-state" && x.TaskId == taskId)
                .OrderBy(x => x.IntentSequence).ToArray();
        }
    }

    internal bool RecordTaskTerminal(string taskId, long planVersion, string terminalState, string detail)
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            Require(taskId, nameof(taskId), 128);
            if (planVersion < 1) throw new ArgumentOutOfRangeException(nameof(planVersion));
            if (terminalState is not ("Cancelled" or "Completed" or "Failed"))
                throw new ArgumentException("Only terminal task states can be journaled.", nameof(terminalState));
            if (detail == null || detail.Length > 4096)
                throw new ArgumentException("A bounded terminal transition detail is required.", nameof(detail));
            string key = "$task:" + taskId;
            if (latest.ContainsKey(key) ||
                terminalState == "Completed" && HasUnresolvedForTaskUnsafe(taskId))
                return false;
            string lifecycleTerminal = terminalState;
            string? priorLifecycle = LatestTaskLifecycleStateUnsafe(taskId);
            var priorLifecycleEvent = latest.Values.Where(x => x.Phase == "task-state" && x.TaskId == taskId)
                .OrderByDescending(x => x.IntentSequence).FirstOrDefault();
            if (priorLifecycleEvent != null && priorLifecycleEvent.PlanVersion > planVersion) return false;
            if (IsTerminalLifecycleState(priorLifecycle) && priorLifecycle != lifecycleTerminal) return false;
            if (priorLifecycle != lifecycleTerminal)
            {
                if (priorLifecycle == null) AppendTaskLifecycle(taskId, planVersion, "Preparing", "task-created");
                priorLifecycle = LatestTaskLifecycleStateUnsafe(taskId);
                if (!CanTransitionLifecycle(priorLifecycle, lifecycleTerminal)) return false;
                AppendTaskLifecycle(taskId, planVersion, lifecycleTerminal, detail);
            }
            string phase = "task-" + terminalState.ToLowerInvariant();
            var entry = CreateEntry(sequence + 1, checked(lastIntentSequence + 1), Guid.NewGuid().ToString("N"),
                taskId, planVersion, "$task", key, "", phase, Digest(Encoding.UTF8.GetBytes(detail)), "",
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), lastHash);
            WriteEntry(entry);
            return true;
        }
    }

    internal OrchestrationJournalEntry? TaskTerminalCheckpoint(string taskId)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            string key = "$task:" + taskId;
            return latest.TryGetValue(key, out var entry) &&
                entry.Phase.StartsWith("task-", StringComparison.Ordinal) ? entry : null;
        }
    }

    internal string? CurrentAttemptId(string taskId, string actionId, string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) &&
                (entry.Phase is "intent" or "possible-effect" or "uncertain") && entry.TaskId == taskId && entry.ActionId == actionId
                ? entry.AttemptId : null;
        }
    }

    internal long? LatestIntentPlanVersion(string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) && (entry.Phase is "intent" or "possible-effect" or "uncertain")
                ? entry.PlanVersion : null;
        }
    }

    internal string? LatestIntentSpecSha256(string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) && (entry.Phase is "intent" or "possible-effect" or "uncertain")
                ? entry.SpecSha256 : null;
        }
    }

    internal long? CurrentIntentSequence(string taskId, string actionId, string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) &&
                (entry.Phase is "intent" or "possible-effect" or "uncertain") && entry.TaskId == taskId && entry.ActionId == actionId
                ? entry.IntentSequence : null;
        }
    }

    internal string? LatestAttemptId(string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) &&
                (entry.Phase is "intent" or "possible-effect" or "uncertain") ? entry.AttemptId : null;
        }
    }

    internal long? CurrentIntentPlanVersion(string taskId, string actionId, string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) &&
                (entry.Phase is "intent" or "possible-effect" or "uncertain") && entry.TaskId == taskId && entry.ActionId == actionId
                ? entry.PlanVersion : null;
        }
    }

    internal string? CurrentIntentSpecSha256(string taskId, string actionId, string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) &&
                (entry.Phase is "intent" or "possible-effect" or "uncertain") && entry.TaskId == taskId && entry.ActionId == actionId
                ? entry.SpecSha256 : null;
        }
    }

    internal bool VerifyFreshReadback(OrchestrationEvidenceClaim claim)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            if (claim == null || !latest.TryGetValue(claim.IdempotencyKey, out var prior) ||
                prior.Phase != "verified" || prior.TaskId != claim.TaskId ||
                prior.ActionId != claim.ActionId || prior.AttemptId != claim.AttemptId ||
                prior.PlanVersion != claim.PlanVersion || prior.SpecSha256 != claim.SpecSha256 ||
                claim.Outcome != "verified-executed" || claim.DispatchPhase != "fresh-restore-readback" ||
                !IsValidEvidenceClaim(claim) || claim.EvidenceSha256 != prior.EvidenceSha256 ||
                !VerifyEvidence(claim))
                return false;
            return true;
        }
    }

    internal OrchestrationJournalEntry? NotExecutedCheckpoint(string taskId, string actionId, string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return latest.TryGetValue(idempotencyKey, out var entry) &&
                entry.Phase == "not-executed" && entry.TaskId == taskId && entry.ActionId == actionId
                ? entry : null;
        }
    }

    internal OrchestrationJournalEntry? VerifiedCheckpoint(string taskId, string actionId, string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            if (latest.TryGetValue(idempotencyKey, out var entry) &&
                entry.Phase == "verified" && entry.TaskId == taskId &&
                entry.ActionId == actionId)
                return entry;
            return null;
        }
    }

    internal bool HasUnresolvedForTask(string taskId)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return HasUnresolvedForTaskUnsafe(taskId);
        }
    }

    bool HasUnresolvedForTaskUnsafe(string taskId) =>
        latest.Values.Any(x => x.TaskId == taskId && (x.Phase is "intent" or "possible-effect" or "uncertain"));

    internal OrchestrationJournalSnapshot Inspect()
    {
        lock (gate)
        {
            ThrowIfDisposed();
            var actionEntries = latest.Values.Where(x => !x.Phase.StartsWith("task-", StringComparison.Ordinal)).ToArray();
            var pending = actionEntries.Where(x => x.Phase is "intent" or "possible-effect" or "uncertain")
                .Select(x => x.IdempotencyKey).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            return new(actionEntries.Length,
                actionEntries.Count(x => x.Phase == "verified"), pending);
        }
    }

    /// <summary>
    /// Atomically rewrites the latest state for every idempotency key. An unresolved
    /// intent is retained; verified and not-executed fences are represented by a
    /// synthetic intent+terminal pair carrying the original attempt ID and intent identity.
    /// The exclusive lease is held across replacement and reopen.
    /// </summary>
    internal long Compact()
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            ThrowIfDisposed();
            EnsureWriterOwnership();
            return CompactCore();
        }
    }

    long CompactCore(int retainLifecycleEvents = MaxLifecycleEvents)
    {
        stream!.Flush(true);
        long before = stream.Length;
        long highWaterRecordSequence = sequence;
        long highWaterIntentSequence = lastIntentSequence;
        string priorChainHash = lastHash;
        string priorAnchorDigest = compactionAnchor?.EvidenceSha256 ?? "";
        var compacted = new List<OrchestrationJournalEntry>(latest.Count * 2);
        long nextSequence = 0;
        string previousHash = ZeroHash;
        var retainedLifecycleKeys = latest.Values.Where(x => x.Phase == "task-state")
            .OrderByDescending(x => x.IntentSequence).Take(retainLifecycleEvents)
            .Select(x => x.IdempotencyKey).ToHashSet(StringComparer.Ordinal);
        // A terminal record depends on its task's newest state, however old that task is.
        foreach (var newest in latest.Values.Where(x => x.Phase == "task-state")
            .GroupBy(x => x.TaskId, StringComparer.Ordinal).Select(g => g.MaxBy(x => x.IntentSequence)!))
            retainedLifecycleKeys.Add(newest.IdempotencyKey);
        foreach (var prior in latest.Values.Where(x => x.Phase != "task-state" ||
                retainedLifecycleKeys.Contains(x.IdempotencyKey))
            .OrderBy(x => x.IntentSequence).ThenBy(x => x.IdempotencyKey, StringComparer.Ordinal))
        {
            if (prior.Phase == "task-state")
            {
                var lifecycle = CreateEntry(++nextSequence, prior.IntentSequence, prior.AttemptId,
                    prior.TaskId, prior.PlanVersion, prior.ActionId, prior.IdempotencyKey, "",
                    "task-state", prior.EvidenceSha256, "", prior.UtcMilliseconds, previousHash);
                compacted.Add(lifecycle);
                previousHash = lifecycle.RecordHash;
                continue;
            }
            if (prior.Phase.StartsWith("task-", StringComparison.Ordinal))
            {
                var terminal = CreateEntry(++nextSequence, prior.IntentSequence, prior.AttemptId,
                    prior.TaskId, prior.PlanVersion, "$task", prior.IdempotencyKey, "", prior.Phase,
                    prior.EvidenceSha256, "", prior.UtcMilliseconds, previousHash);
                compacted.Add(terminal);
                previousHash = terminal.RecordHash;
                continue;
            }
            var intent = CreateEntry(++nextSequence, prior.IntentSequence, prior.AttemptId, prior.TaskId,
                prior.PlanVersion, prior.ActionId, prior.IdempotencyKey, prior.SpecSha256, "intent", "", "",
                prior.UtcMilliseconds, previousHash);
            compacted.Add(intent);
            previousHash = intent.RecordHash;
            if (prior.Phase != "intent")
            {
                var terminal = CreateEntry(++nextSequence, prior.IntentSequence, prior.AttemptId, prior.TaskId,
                    prior.PlanVersion, prior.ActionId, prior.IdempotencyKey, prior.SpecSha256, prior.Phase,
                    prior.EvidenceSha256, prior.EvidenceBindingSha256, prior.UtcMilliseconds, previousHash);
                compacted.Add(terminal);
                previousHash = terminal.RecordHash;
            }
        }

        string anchorDigest = Digest(Encoding.UTF8.GetBytes(
            $"journal-v5|{highWaterRecordSequence}|{highWaterIntentSequence}|{priorChainHash}|{priorAnchorDigest}"));
        var anchor = CreateEntry(checked(highWaterRecordSequence + 1), highWaterIntentSequence,
            Guid.NewGuid().ToString("N"), "$journal", 1, "$compaction", "$compaction-anchor", "",
            "compaction-anchor", anchorDigest, "", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), previousHash);
        compacted.Add(anchor);
        byte[] document = Encoding.UTF8.GetBytes(string.Join("\n",
            compacted.Select(entry => JsonSerializer.Serialize(entry))) + "\n");
        if (document.LongLength > MaxJournalBytes)
            throw new IOException("The compacted journal would exceed its safety limit.");
        string temporary = path + ".compact." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Fault("before-compaction-temp-write");
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.WriteThrough))
            {
                output.Write(document);
                output.Flush(true);
                Fault("after-compaction-temp-flush");
            }
            stream.Dispose();
            stream = null;
            try
            {
                File.Replace(temporary, path, null);
                Fault("after-compaction-replace");
            }
            finally
            {
                // Reopen whichever complete journal is at the canonical path. If
                // replacement failed, the original file remains the source of truth.
                stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.Read | FileShare.Delete, 4096, FileOptions.WriteThrough);
                stream.Position = stream.Length;
            }
            latest.Clear();
            sequence = 0;
            lastIntentSequence = 0;
            compactionAnchor = null;
            lastHash = ZeroHash;
            foreach (var entry in compacted) Apply(entry);
            Fault("after-compaction-reopen");
            return before - stream.Length;
        }
        catch
        {
            // A failed replacement/reopen may leave the in-memory index uncertain.
            // Require a fresh constructor/replay rather than continuing on stale state.
            disposed = true;
            stream?.Dispose();
            stream = null;
            lease.Dispose();
            throw;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    void WriteEntry(OrchestrationJournalEntry entry)
    {
        EnsureWriterOwnership();
        double serializationMilliseconds = 0, appendMilliseconds = 0, flushMilliseconds = 0;
        long durableFlushCount = 0;
        long serializationTick = Stopwatch.GetTimestamp();
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry) + "\n");
        serializationMilliseconds += Stopwatch.GetElapsedTime(serializationTick).TotalMilliseconds;
        try
        {
            Fault("before-append:" + entry.Phase);
            if (stream!.Length + bytes.Length > MaxJournalBytes)
            {
                _ = CompactCore();
                if (stream!.Length + bytes.Length > MaxJournalBytes)
                    throw new IOException("The orchestration journal reached its 16 MiB safety limit after compaction.");
                entry = CreateEntry(sequence + 1, entry.IntentSequence, entry.AttemptId,
                    entry.TaskId, entry.PlanVersion, entry.ActionId, entry.IdempotencyKey,
                    entry.SpecSha256, entry.Phase, entry.EvidenceSha256, entry.EvidenceBindingSha256,
                    entry.UtcMilliseconds, lastHash);
                serializationTick = Stopwatch.GetTimestamp();
                bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry) + "\n");
                serializationMilliseconds += Stopwatch.GetElapsedTime(serializationTick).TotalMilliseconds;
            }
            if (faultInjector == null)
            {
                long appendTick = Stopwatch.GetTimestamp();
                stream!.Write(bytes);
                appendMilliseconds += Stopwatch.GetElapsedTime(appendTick).TotalMilliseconds;
            }
            else
            {
                int split = Math.Max(1, bytes.Length / 2);
                long appendTick = Stopwatch.GetTimestamp();
                stream!.Write(bytes, 0, split);
                appendMilliseconds += Stopwatch.GetElapsedTime(appendTick).TotalMilliseconds;
                long partialFlushTick = Stopwatch.GetTimestamp();
                stream.Flush(true);
                durableFlushCount++;
                flushMilliseconds += Stopwatch.GetElapsedTime(partialFlushTick).TotalMilliseconds;
                Fault("during-append:" + entry.Phase);
                appendTick = Stopwatch.GetTimestamp();
                stream.Write(bytes, split, bytes.Length - split);
                appendMilliseconds += Stopwatch.GetElapsedTime(appendTick).TotalMilliseconds;
            }
            long flushTick = Stopwatch.GetTimestamp();
            stream.Flush(true);
            durableFlushCount++;
            flushMilliseconds += Stopwatch.GetElapsedTime(flushTick).TotalMilliseconds;
            LastSerializationMilliseconds = serializationMilliseconds;
            LastAppendMilliseconds = appendMilliseconds;
            LastDurableFlushMilliseconds = flushMilliseconds;
            LastSerializedRecordBytes = bytes.Length;
            LastDurableFlushCount = durableFlushCount;
            Interlocked.Add(ref totalDurableFlushCount, durableFlushCount);
            Fault("after-durable-flush:" + entry.Phase);
        }
        catch
        {
            disposed = true;
            stream?.Dispose();
            stream = null;
            lease.Dispose();
            throw;
        }
        Apply(entry);
    }

    void Append(string taskId, long planVersion, string actionId, string key,
        string specSha256, string phase, string digest, string bindingDigest)
    {
        long intentSequence = phase == "intent" ? checked(lastIntentSequence + 1) : latest[key].IntentSequence;
        string attemptId = phase == "intent" ? Guid.NewGuid().ToString("N") : latest[key].AttemptId;
        var entry = CreateEntry(sequence + 1, intentSequence, attemptId, taskId, planVersion,
            actionId, key, specSha256, phase, digest, bindingDigest,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), lastHash);
        WriteEntry(entry);
    }

    OrchestrationJournalEntry CreateEntry(long recordSequence, long intentSequence,
        string attemptId, string taskId, long planVersion, string actionId, string key,
        string specSha256, string phase, string digest, string bindingDigest,
        long utcMilliseconds, string previousHash)
    {
        var entry = new OrchestrationJournalEntry(CurrentSchemaVersion, recordSequence,
            intentSequence, attemptId, taskId, planVersion, actionId, key, specSha256, phase, digest,
            bindingDigest, utcMilliseconds, previousHash, "");
        return entry with { RecordHash = HashEntry(entry) };
    }

    void Apply(OrchestrationJournalEntry entry)
    {
        bool isCompactionAnchor = entry.Phase == "compaction-anchor";
        if (entry.SchemaVersion != CurrentSchemaVersion ||
            (isCompactionAnchor ? entry.Sequence <= sequence : entry.Sequence != sequence + 1) ||
            (isCompactionAnchor ? entry.IntentSequence < 0 : entry.IntentSequence < 1) ||
            string.IsNullOrWhiteSpace(entry.AttemptId) || entry.AttemptId.Length != 32 ||
            !entry.AttemptId.All(Uri.IsHexDigit) || string.IsNullOrWhiteSpace(entry.TaskId) || entry.TaskId.Length > 128 ||
            entry.PlanVersion < 1 || string.IsNullOrWhiteSpace(entry.ActionId) || entry.ActionId.Length > 128 ||
            string.IsNullOrWhiteSpace(entry.IdempotencyKey) || entry.IdempotencyKey.Length > 256 || entry.UtcMilliseconds < 1 ||
            entry.Phase is not ("intent" or "possible-effect" or "uncertain" or "verified" or "not-executed" or
                "task-state" or "task-cancelled" or "task-completed" or "task-failed" or "compaction-anchor") ||
            entry.PreviousHash != lastHash || !IsDigest(entry.RecordHash) ||
            !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(entry.RecordHash),
                Convert.FromHexString(HashEntry(entry))) ||
            entry.Phase.StartsWith("task-", StringComparison.Ordinal) && entry.SpecSha256 != "" ||
            isCompactionAnchor && entry.SpecSha256 != "" ||
            !entry.Phase.StartsWith("task-", StringComparison.Ordinal) && !isCompactionAnchor && !IsDigest(entry.SpecSha256) ||
            (entry.Phase is "uncertain" or "verified" or "not-executed") && !IsDigest(entry.EvidenceBindingSha256) ||
            (entry.Phase is "intent" or "possible-effect" or "task-state" or "task-cancelled" or "task-completed" or "task-failed" or "compaction-anchor") &&
                entry.EvidenceBindingSha256 != "" ||
            (entry.Phase is "uncertain" or "verified" or "not-executed" or "task-state" or "task-cancelled" or "task-completed" or "task-failed" or "compaction-anchor") &&
                !IsDigest(entry.EvidenceSha256) ||
            (entry.Phase is "intent" or "possible-effect") && (entry.EvidenceSha256 != "" || entry.EvidenceBindingSha256 != ""))
            throw new InvalidDataException("The orchestration journal schema, sequence, checksum or hash chain is invalid.");

        if (isCompactionAnchor)
        {
            if (compactionAnchor != null || entry.TaskId != "$journal" || entry.PlanVersion != 1 ||
                entry.ActionId != "$compaction" || entry.IdempotencyKey != "$compaction-anchor" ||
                entry.IntentSequence != lastIntentSequence)
                throw new InvalidDataException("The journal compaction anchor is invalid or out of order.");
            compactionAnchor = entry;
            sequence = entry.Sequence;
            lastHash = entry.RecordHash;
            return;
        }

        if (entry.Phase == "task-state")
        {
            if (entry.IntentSequence <= lastIntentSequence ||
                !entry.ActionId.StartsWith("$lifecycle:", StringComparison.Ordinal) ||
                !IsLifecycleState(entry.ActionId["$lifecycle:".Length..]) ||
                !entry.IdempotencyKey.StartsWith("$lifecycle:" + entry.TaskId + ":", StringComparison.Ordinal) ||
                !IsDigest(entry.EvidenceSha256) || latest.ContainsKey(entry.IdempotencyKey))
                throw new InvalidDataException("The orchestration journal contains an invalid lifecycle event.");
            string? priorLifecycle = LatestTaskLifecycleStateUnsafe(entry.TaskId);
            if (priorLifecycle != null && !CanTransitionLifecycle(priorLifecycle,
                entry.ActionId["$lifecycle:".Length..]) ||
                priorLifecycle == null && entry.IntentSequence == 1 &&
                entry.ActionId["$lifecycle:".Length..] != "Preparing")
                throw new InvalidDataException("The orchestration journal contains an invalid lifecycle transition.");
        }
        else if (entry.Phase.StartsWith("task-", StringComparison.Ordinal))
        {
            string terminalState = entry.Phase switch
            {
                "task-cancelled" => "Cancelled",
                "task-completed" => "Completed",
                "task-failed" => "Failed",
                _ => ""
            };
            if (entry.IntentSequence <= lastIntentSequence ||
                entry.ActionId != "$task" || entry.IdempotencyKey != "$task:" + entry.TaskId ||
                !IsDigest(entry.EvidenceSha256) || terminalState.Length == 0 ||
                LatestTaskLifecycleStateUnsafe(entry.TaskId) != terminalState ||
                latest.ContainsKey(entry.IdempotencyKey))
                throw new InvalidDataException("The orchestration journal contains an invalid or duplicate terminal task transition.");
        }
        else if (entry.Phase == "intent")
        {
            bool hasPriorAttempt = latest.TryGetValue(entry.IdempotencyKey, out var prior);
            if (entry.IntentSequence <= lastIntentSequence ||
                hasPriorAttempt &&
                (prior!.Phase != "not-executed" || prior.TaskId != entry.TaskId ||
                 prior.ActionId != entry.ActionId || prior.PlanVersion >= entry.PlanVersion ||
                 prior.AttemptId == entry.AttemptId || prior.SpecSha256 != entry.SpecSha256))
                throw new InvalidDataException("The orchestration journal contains an unreconciled duplicate intent.");
        }
        else if (!latest.TryGetValue(entry.IdempotencyKey, out var previous) ||
                 (entry.Phase == "possible-effect" ? previous.Phase != "intent" :
                     entry.Phase == "uncertain" ? previous.Phase is not ("intent" or "possible-effect") :
                     previous.Phase is not ("intent" or "possible-effect" or "uncertain")) ||
                 previous.TaskId != entry.TaskId ||
                 previous.ActionId != entry.ActionId || previous.PlanVersion != entry.PlanVersion ||
                 previous.IntentSequence != entry.IntentSequence ||
                 previous.AttemptId != entry.AttemptId || previous.SpecSha256 != entry.SpecSha256)
            throw new InvalidDataException("The orchestration journal contains an unmatched verification or reconciliation.");

        latest[entry.IdempotencyKey] = entry;
        sequence = entry.Sequence;
        lastIntentSequence = Math.Max(lastIntentSequence, entry.IntentSequence);
        lastHash = entry.RecordHash;
    }

    void AppendTaskLifecycle(string taskId, long planVersion, string state, string detail)
    {
        string key = "$lifecycle:" + taskId + ":" + Guid.NewGuid().ToString("N");
        var entry = CreateEntry(sequence + 1, checked(lastIntentSequence + 1), Guid.NewGuid().ToString("N"),
            taskId, planVersion, "$lifecycle:" + state, key, "", "task-state",
            Digest(Encoding.UTF8.GetBytes(detail)), "", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), lastHash);
        WriteEntry(entry);
    }

    string? LatestTaskLifecycleStateUnsafe(string taskId) =>
        latest.Values.Where(x => x.Phase == "task-state" && x.TaskId == taskId)
            .OrderByDescending(x => x.IntentSequence).Select(x => x.ActionId["$lifecycle:".Length..])
            .FirstOrDefault();

    static bool IsTerminalLifecycleState(string? state) =>
        state is "Cancelled" or "Completed" or "Failed";

    static bool IsLifecycleState(string state) =>
        state is "Preparing" or "AwaitingApproval" or "Executing" or "Paused" or
            "Interrupted" or "RecoveryRequired" or "Cancelled" or "Completed" or "Failed";

    static bool CanTransitionLifecycle(string? prior, string next)
    {
        if (prior == null) return next == "Preparing";
        if (prior == next) return true;
        return prior switch
        {
            "Preparing" => next is "AwaitingApproval" or "Executing" or "Paused" or "Interrupted" or "RecoveryRequired" or "Completed" or "Cancelled" or "Failed",
            "AwaitingApproval" => next is "Preparing" or "Executing" or "Paused" or "Interrupted" or "Cancelled" or "Failed",
            "Executing" => next is "Preparing" or "AwaitingApproval" or "Paused" or "Interrupted" or "RecoveryRequired" or "Completed" or "Cancelled" or "Failed",
            "Paused" => next is "Preparing" or "AwaitingApproval" or "Executing" or "Interrupted" or "RecoveryRequired" or "Completed" or "Cancelled" or "Failed",
            "Interrupted" => next is "Preparing" or "Paused" or "Executing" or "RecoveryRequired" or "Cancelled" or "Failed",
            "RecoveryRequired" => next is "Preparing" or "AwaitingApproval" or "Paused" or "Executing" or "Interrupted" or "Completed" or "Cancelled" or "Failed",
            _ => false
        };
    }

    bool IsValidEvidenceClaim(OrchestrationEvidenceClaim claim)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return claim != null && !string.IsNullOrWhiteSpace(claim.TaskId) && claim.TaskId.Length <= 128 &&
            !string.IsNullOrWhiteSpace(claim.ActionId) && claim.ActionId.Length <= 128 &&
            !string.IsNullOrWhiteSpace(claim.AttemptId) && claim.AttemptId.Length == 32 &&
            claim.AttemptId.All(Uri.IsHexDigit) &&
            !string.IsNullOrWhiteSpace(claim.IdempotencyKey) && claim.IdempotencyKey.Length <= 256 &&
            IsDigest(claim.SpecSha256) && !string.IsNullOrWhiteSpace(claim.DispatchPhase) &&
            claim.DispatchPhase.Length <= 64 && !string.IsNullOrWhiteSpace(claim.SourceId) &&
            claim.SourceId.Length <= 128 && !string.IsNullOrWhiteSpace(claim.ObservationId) &&
            claim.ObservationId.Length <= 256 && claim.ObservedAtUtcMilliseconds >= now - MaxEvidenceAgeMilliseconds &&
            claim.ObservedAtUtcMilliseconds <= now + 5_000 && IsDigest(claim.EvidenceSha256);
    }

    bool ClaimMatchesIntent(OrchestrationEvidenceClaim claim, OrchestrationJournalEntry prior, string outcome)
    {
        if (claim == null || prior.Phase is not ("intent" or "possible-effect" or "uncertain") || claim.TaskId != prior.TaskId || claim.ActionId != prior.ActionId ||
            claim.AttemptId != prior.AttemptId || claim.PlanVersion != prior.PlanVersion ||
            claim.SpecSha256 != prior.SpecSha256 || claim.IdempotencyKey != prior.IdempotencyKey ||
            claim.Outcome != outcome ||
            (outcome == "verified-executed" && claim.DispatchPhase != "post-dispatch-readback") ||
            (outcome == "uncertain" && claim.DispatchPhase != "native-call-may-have-started") ||
            (outcome == "proven-not-executed" && claim.DispatchPhase is not ("pre-dispatch-guard" or "independent-readback")) ||
            !IsValidEvidenceClaim(claim))
            return false;
        return true;
    }

    bool VerifyEvidence(OrchestrationEvidenceClaim claim)
    {
        try { return evidenceVerifier.Verify(claim); }
        catch { return false; }
    }

    static string EvidenceBindingDigest(OrchestrationEvidenceClaim claim) =>
        Digest(JsonSerializer.SerializeToUtf8Bytes(claim));

    static string HashEntry(OrchestrationJournalEntry entry) =>
        Digest(JsonSerializer.SerializeToUtf8Bytes(entry with { RecordHash = "" }));

    static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    static bool IsDigest(string value) => value != null && value.Length == 64 && value.All(Uri.IsHexDigit);

    static void Require(string value, string name, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
            throw new ArgumentException("A bounded non-empty value is required.", name);
    }

    void Fault(string boundary) => faultInjector?.Invoke(boundary);

    void ThrowIfDisposed()
    {
        if (disposed) throw new ObjectDisposedException(nameof(OrchestrationJournal));
    }

    public void Dispose()
    {
        EnsureWriterOwnership();
        lock (gate)
        {
            EnsureWriterOwnership();
            if (disposed) return;
            disposed = true;
            stream?.Dispose();
            stream = null;
            lease.Dispose();
        }
    }
}


internal readonly record struct OrchestrationJournalWriteMetrics(
    double AdmissionWaitMilliseconds,
    double QueueResidenceMilliseconds,
    double SerializationMilliseconds,
    double AppendMilliseconds,
    double DurableFlushMilliseconds,
    double AcknowledgmentDeliveryMilliseconds,
    long RecordBytes,
    long DurableFlushCount);

internal sealed class OrchestrationJournalBackpressureException : InvalidOperationException
{
    internal OrchestrationJournalBackpressureException()
        : base("The bounded journal writer has reached its admission-waiter limit. Retain the request and retry after backpressure clears; do not dispatch.") { }
}

/// <summary>
/// A bounded, single-reader prototype for moving synchronous durable journal
/// operations off latency-sensitive callers. A ticket is returned only after
/// bounded-channel admission; its acknowledgment completes only after the
/// underlying journal operation has returned from its write-through Flush(true).
/// This is not wired into ConversationOrchestrator or native dispatch.
/// </summary>
internal sealed class OrchestrationJournalWriteTicket<T>
{
    readonly Func<OrchestrationJournalWriteMetrics> metrics;
    internal long Sequence { get; }
    internal Task<T> DurableAcknowledgment { get; }
    internal OrchestrationJournalWriteMetrics Metrics => metrics();
    internal double AdmissionWaitMilliseconds => Metrics.AdmissionWaitMilliseconds;
    internal double QueueResidenceMilliseconds => Metrics.QueueResidenceMilliseconds;
    internal double SerializationMilliseconds => Metrics.SerializationMilliseconds;
    internal double AppendMilliseconds => Metrics.AppendMilliseconds;
    internal double DurableFlushMilliseconds => Metrics.DurableFlushMilliseconds;
    internal double AcknowledgmentDeliveryMilliseconds => Metrics.AcknowledgmentDeliveryMilliseconds;
    internal long RecordBytes => Metrics.RecordBytes;
    internal long DurableFlushCount => Metrics.DurableFlushCount;

    internal OrchestrationJournalWriteTicket(long sequence, Task<T> acknowledgment,
        Func<OrchestrationJournalWriteMetrics> metrics)
    {
        Sequence = sequence;
        DurableAcknowledgment = acknowledgment;
        this.metrics = metrics;
    }
}

internal sealed class OrchestrationJournalWriter : IAsyncDisposable
{
    interface IQueuedWrite
    {
        long Sequence { get; }
        void Execute(OrchestrationJournal journal);
        void Fail(Exception exception);
    }

    sealed class QueuedWrite<T> : IQueuedWrite
    {
        readonly Func<OrchestrationJournal, T> operation;
        readonly TaskCompletionSource<T> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        long startedAt, acknowledgedAt;
        double admissionWaitMilliseconds, serializationMilliseconds, appendMilliseconds, durableFlushMilliseconds;
        long recordBytes, durableFlushCount;

        internal QueuedWrite(long sequence, Func<OrchestrationJournal, T> operation)
        {
            Sequence = sequence;
            this.operation = operation;
            AdmittedAt = Stopwatch.GetTimestamp();
        }

        public long Sequence { get; }
        internal long AdmittedAt { get; }
        internal Task<T> Acknowledgment => completion.Task;
        internal double QueueResidenceMilliseconds => startedAt == 0 ? 0 :
            Stopwatch.GetElapsedTime(AdmittedAt, startedAt).TotalMilliseconds;
        internal double AcknowledgmentDeliveryMilliseconds => acknowledgedAt == 0 ? 0 :
            Stopwatch.GetElapsedTime(acknowledgedAt).TotalMilliseconds;
        internal void SetAdmissionWait(double milliseconds) => admissionWaitMilliseconds = milliseconds;
        internal OrchestrationJournalWriteMetrics Metrics => new(admissionWaitMilliseconds,
            QueueResidenceMilliseconds, serializationMilliseconds, appendMilliseconds,
            durableFlushMilliseconds, AcknowledgmentDeliveryMilliseconds, recordBytes, durableFlushCount);

        public void Execute(OrchestrationJournal journal)
        {
            startedAt = Stopwatch.GetTimestamp();
            T result = operation(journal);
            if (result is bool accepted && !accepted)
            {
                serializationMilliseconds = appendMilliseconds = durableFlushMilliseconds = 0;
                recordBytes = 0;
                durableFlushCount = 0;
            }
            else
            {
                serializationMilliseconds = journal.LastSerializationMilliseconds;
                appendMilliseconds = journal.LastAppendMilliseconds;
                durableFlushMilliseconds = journal.LastDurableFlushMilliseconds;
                recordBytes = journal.LastSerializedRecordBytes;
                durableFlushCount = journal.LastDurableFlushCount;
            }
            acknowledgedAt = Stopwatch.GetTimestamp();
            completion.TrySetResult(result);
        }

        public void Fail(Exception exception)
        {
            acknowledgedAt = Stopwatch.GetTimestamp();
            completion.TrySetException(exception);
        }
    }

    readonly OrchestrationJournal journal;
    readonly object journalWriterLease;
    int ownershipReleased;
    readonly Channel<IQueuedWrite> channel;
    readonly SemaphoreSlim admissionGate = new(1, 1);
    readonly Task worker;
    readonly int capacity;
    long sequence;
    long accepted;
    long completed;
    long pendingAdmissions;
    long admissionRejected;
    long admissionCancelled;
    long peakPendingAdmissions;
    long peakOutstandingCount;
    long peakQueueDepth;
    readonly object admissionStateGate = new();
    TaskCompletionSource<bool> admissionsDrained = CompletedSignal();
    Exception? failure;
    bool stopping;

    internal OrchestrationJournalWriter(OrchestrationJournal journal, int capacity)
    {
        this.journal = journal ?? throw new ArgumentNullException(nameof(journal));
        if (capacity < 1 || capacity > 4096)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Writer capacity must be between 1 and 4096.");
        this.capacity = capacity;
        journalWriterLease = journal.AcquireAsyncWriterOwnership();
        channel = Channel.CreateBounded<IQueuedWrite>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
        worker = Task.Run(DrainAsync);
    }

    internal int Capacity => capacity;
    internal long AcceptedCount => Interlocked.Read(ref accepted);
    internal long CompletedCount => Interlocked.Read(ref completed);
    internal long PendingAdmissions { get { lock (admissionStateGate) return pendingAdmissions; } }
    internal long OutstandingCount => AcceptedCount - CompletedCount;
    internal int QueueDepth => channel.Reader.CanCount ? channel.Reader.Count : -1;
    internal long AdmissionRejectedCount => Interlocked.Read(ref admissionRejected);
    internal long AdmissionCancelledCount => Interlocked.Read(ref admissionCancelled);
    internal long PeakPendingAdmissions => Interlocked.Read(ref peakPendingAdmissions);
    internal long PeakOutstandingCount => Interlocked.Read(ref peakOutstandingCount);
    internal long PeakQueueDepth => Interlocked.Read(ref peakQueueDepth);
    internal bool IsFaulted => Volatile.Read(ref failure) != null;
    internal bool IsRetired => worker.IsCompleted && PendingAdmissions == 0;

    static TaskCompletionSource<bool> CompletedSignal()
    {
        var signal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        signal.TrySetResult(true);
        return signal;
    }

    static void UpdatePeak(ref long peak, long value)
    {
        long observed;
        while (value > (observed = Interlocked.Read(ref peak)) &&
            Interlocked.CompareExchange(ref peak, value, observed) != observed) { }
    }

    void EnterAdmission()
    {
        lock (admissionStateGate)
        {
            ThrowIfUnavailable();
            if (pendingAdmissions >= capacity)
            {
                Interlocked.Increment(ref admissionRejected);
                throw new OrchestrationJournalBackpressureException();
            }
            pendingAdmissions++;
            UpdatePeak(ref peakPendingAdmissions, pendingAdmissions);
            if (pendingAdmissions == 1)
                admissionsDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    void ExitAdmission()
    {
        lock (admissionStateGate)
        {
            if (--pendingAdmissions == 0)
                admissionsDrained.TrySetResult(true);
        }
    }

    void StopAdmissions()
    {
        lock (admissionStateGate)
        {
            Volatile.Write(ref stopping, true);
            channel.Writer.TryComplete();
        }
    }

    void ReleaseOwnershipIfRetired()
    {
        if (!worker.IsCompleted || PendingAdmissions != 0 ||
            Interlocked.Exchange(ref ownershipReleased, 1) != 0)
            return;
        journal.ReleaseAsyncWriterOwnership(journalWriterLease);
    }

    internal async Task<bool> WaitForRetirementAsync(TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        StopAdmissions();
        Task drained;
        lock (admissionStateGate) drained = admissionsDrained.Task;
        try
        {
            await Task.WhenAll(worker, drained).WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
            ReleaseOwnershipIfRetired();
            return IsRetired;
        }
        catch (TimeoutException) { return false; }
    }

    internal Task<OrchestrationJournalWriteTicket<bool>> EnqueueBeginAsync(
        string taskId, long planVersion, string actionId, string idempotencyKey,
        string specSha256, CancellationToken admissionCancellation = default) =>
        EnqueueAsync(j => j.TryBegin(taskId, planVersion, actionId, idempotencyKey, specSha256),
            admissionCancellation);

    internal Task<OrchestrationJournalWriteTicket<bool>> EnqueueTaskLifecycleAsync(
        string taskId, long planVersion, string state, string detail,
        CancellationToken admissionCancellation = default) =>
        EnqueueAsync(j => j.RecordTaskLifecycle(taskId, planVersion, state, detail),
            admissionCancellation);

    internal Task<OrchestrationJournalWriteTicket<OrchestrationPossibleEffectReceipt?>> EnqueuePossibleEffectAsync(
        OrchestrationDispatchGrant grant, CancellationToken admissionCancellation = default) =>
        EnqueueAsync(j => j.RecordPossibleEffect(grant), admissionCancellation);

    internal Task<OrchestrationJournalWriteTicket<bool>> EnqueueMarkUncertainAsync(
        OrchestrationEvidenceClaim claim, CancellationToken admissionCancellation = default) =>
        EnqueueAsync(j => j.MarkUncertain(claim), admissionCancellation);

    internal Task<OrchestrationJournalWriteTicket<bool>> EnqueueReconcileVerifiedAsync(
        OrchestrationEvidenceClaim claim, CancellationToken admissionCancellation = default) =>
        EnqueueAsync(j => j.ReconcileVerified(claim), admissionCancellation);

    internal Task<OrchestrationJournalWriteTicket<bool>> EnqueueReconcileNotExecutedAsync(
        OrchestrationEvidenceClaim claim, CancellationToken admissionCancellation = default) =>
        EnqueueAsync(j => j.ReconcileNotExecuted(claim), admissionCancellation);

    internal Task<OrchestrationJournalWriteTicket<bool>> EnqueueRecordVerifiedAsync(
        OrchestrationEvidenceClaim claim, CancellationToken admissionCancellation = default) =>
        EnqueueAsync(j => { j.RecordVerified(claim); return true; }, admissionCancellation);

    async Task<OrchestrationJournalWriteTicket<T>> EnqueueAsync<T>(
        Func<OrchestrationJournal, T> operation, CancellationToken admissionCancellation)
    {
        if (operation == null) throw new ArgumentNullException(nameof(operation));
        long admissionStartedAt = Stopwatch.GetTimestamp();
        EnterAdmission();
        bool gateAcquired = false;
        try
        {
            await admissionGate.WaitAsync(admissionCancellation).ConfigureAwait(false);
            gateAcquired = true;
            ThrowIfUnavailable();
            try
            {
                while (await channel.Writer.WaitToWriteAsync(admissionCancellation).ConfigureAwait(false))
                {
                    ThrowIfUnavailable();
                    long next = checked(sequence + 1);
                    var request = new QueuedWrite<T>(next, operation);
                    Interlocked.Increment(ref accepted);
                    if (!channel.Writer.TryWrite(request))
                    {
                        Interlocked.Decrement(ref accepted);
                        continue;
                    }
                    request.SetAdmissionWait(Stopwatch.GetElapsedTime(admissionStartedAt).TotalMilliseconds);
                    sequence = next;
                    UpdatePeak(ref peakOutstandingCount, OutstandingCount);
                    if (channel.Reader.CanCount)
                        UpdatePeak(ref peakQueueDepth, channel.Reader.Count);
                    return new OrchestrationJournalWriteTicket<T>(request.Sequence,
                        request.Acknowledgment, () => request.Metrics);
                }
            }
            catch (ChannelClosedException exception)
            {
                ThrowIfUnavailable();
                throw new IOException("The bounded journal writer closed during admission.", exception);
            }
            ThrowIfUnavailable();
            throw new IOException("The bounded journal writer is closed.");
        }
        catch (OperationCanceledException) when (admissionCancellation.IsCancellationRequested)
        {
            Interlocked.Increment(ref admissionCancelled);
            throw;
        }
        finally
        {
            if (gateAcquired) admissionGate.Release();
            ExitAdmission();
        }
    }

    async Task DrainAsync()
    {
        try
        {
            await foreach (IQueuedWrite request in channel.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                try
                {
                    journal.ExecuteAsAsyncWriter(journalWriterLease, () => request.Execute(journal));
                    Interlocked.Increment(ref completed);
                }
                catch (Exception exception)
                {
                    Interlocked.CompareExchange(ref failure, exception, null);
                    channel.Writer.TryComplete(exception);
                    request.Fail(exception);
                    while (channel.Reader.TryRead(out IQueuedWrite? pending))
                        pending.Fail(exception);
                    return;
                }
            }
        }
        catch (Exception exception)
        {
            Interlocked.CompareExchange(ref failure, exception, null);
            while (channel.Reader.TryRead(out IQueuedWrite? pending))
                pending.Fail(exception);
        }
    }

    void ThrowIfUnavailable()
    {
        if (Volatile.Read(ref stopping)) throw new ObjectDisposedException(nameof(OrchestrationJournalWriter));
        if (Volatile.Read(ref failure) is Exception exception)
            throw new IOException("The durable journal writer has faulted; reopen and replay the journal before continuing.", exception);
    }

    public async ValueTask DisposeAsync()
    {
        StopAdmissions();
        Task drained;
        lock (admissionStateGate) drained = admissionsDrained.Task;
        // DisposeAsync is intentionally graceful and may wait indefinitely if
        // synchronous storage is hung. Call WaitForRetirementAsync with a bounded
        // timeout when an updater needs a decision; timeout is not proof that the
        // worker stopped, and the journal must remain owned/open until IsRetired.
        await Task.WhenAll(worker, drained).ConfigureAwait(false);
        ReleaseOwnershipIfRetired();
    }
}

