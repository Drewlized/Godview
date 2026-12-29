using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DrewOrbit;

internal sealed record OrchestrationJournalEntry(
    long Sequence, string TaskId, long PlanVersion, string ActionId,
    string IdempotencyKey, string Phase, string EvidenceSha256, long UtcMilliseconds);

internal sealed record OrchestrationJournalSnapshot(
    int IntentCount, int VerifiedCount, IReadOnlyList<string> NeedsReconciliation);

/// <summary>
/// Local write-ahead ledger. An intent is flushed before dispatch; an unresolved
/// intent is never silently retried after restart. Evidence is stored as a digest.
/// </summary>
internal sealed class OrchestrationJournal : IDisposable
{
    const long MaxJournalBytes = 16L * 1024 * 1024;
    readonly object gate = new();
    readonly FileStream stream;
    readonly Dictionary<string, OrchestrationJournalEntry> latest = new(StringComparer.Ordinal);
    long sequence;
    bool disposed;

    internal OrchestrationJournal(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A local journal path is required.");
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        if (File.Exists(full))
        {
            if (new FileInfo(full).Length > MaxJournalBytes)
                throw new InvalidDataException("The orchestration journal exceeds its bounded size; compact or reconcile it before continuing.");
            foreach (string line in File.ReadLines(full))
            {
                if (string.IsNullOrWhiteSpace(line)) throw new InvalidDataException("The orchestration journal contains an empty record.");
                OrchestrationJournalEntry entry;
                try { entry = JsonSerializer.Deserialize<OrchestrationJournalEntry>(line) ?? throw new InvalidDataException("Empty journal record."); }
                catch (JsonException ex) { throw new InvalidDataException("The orchestration journal is corrupt; reconcile it before continuing.", ex); }
                Apply(entry);
            }
        }
        stream = new FileStream(full, FileMode.Append, FileAccess.Write, FileShare.Read,
            4096, FileOptions.WriteThrough);
    }

    internal bool TryBegin(string taskId, long planVersion, string actionId, string idempotencyKey)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            Require(taskId, nameof(taskId), 128); Require(actionId, nameof(actionId), 128); Require(idempotencyKey, nameof(idempotencyKey), 256);
            if (planVersion < 1) throw new ArgumentOutOfRangeException(nameof(planVersion));
            if (latest.TryGetValue(idempotencyKey, out var prior) &&
                (prior.Phase != "not-executed" || prior.TaskId != taskId || prior.ActionId != actionId ||
                 prior.PlanVersion >= planVersion))
                return false;
            Append(taskId, planVersion, actionId, idempotencyKey, "intent", "");
            return true;
        }
    }

    internal void RecordVerified(string taskId, long planVersion, string actionId, string idempotencyKey, string evidence)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            Require(taskId, nameof(taskId), 128); Require(actionId, nameof(actionId), 128);
            Require(idempotencyKey, nameof(idempotencyKey), 256); Require(evidence, nameof(evidence), 4096);
            if (planVersion < 1) throw new ArgumentOutOfRangeException(nameof(planVersion));
            if (!latest.TryGetValue(idempotencyKey, out var prior) ||
                prior.Phase != "intent" || prior.TaskId != taskId ||
                prior.ActionId != actionId || prior.PlanVersion != planVersion)
                throw new InvalidOperationException("A matching write-ahead intent is required before recording verification.");
            string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(evidence)));
            Append(taskId, planVersion, actionId, idempotencyKey, "verified", digest);
        }
    }

    internal bool ReconcileVerified(string taskId, string actionId, string idempotencyKey, string independentEvidence)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            Require(taskId, nameof(taskId), 128); Require(actionId, nameof(actionId), 128);
            Require(idempotencyKey, nameof(idempotencyKey), 256); Require(independentEvidence, nameof(independentEvidence), 4096);
            if (!latest.TryGetValue(idempotencyKey, out var prior) || prior.Phase != "intent" ||
                prior.TaskId != taskId || prior.ActionId != actionId)
                return false;
            string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(independentEvidence)));
            // Preserve the original intent version: the current plan may have advanced while
            // the external effect was in flight or while the process was unavailable.
            Append(taskId, prior.PlanVersion, actionId, idempotencyKey, "verified", digest);
            return true;
        }
    }

    internal bool ReconcileNotExecuted(string taskId, string actionId, string idempotencyKey, string independentEvidence)
    {
        lock (gate)
        {
            ThrowIfDisposed();
            Require(taskId, nameof(taskId), 128); Require(actionId, nameof(actionId), 128);
            Require(idempotencyKey, nameof(idempotencyKey), 256); Require(independentEvidence, nameof(independentEvidence), 4096);
            if (!latest.TryGetValue(idempotencyKey, out var prior) || prior.Phase != "intent" ||
                prior.TaskId != taskId || prior.ActionId != actionId)
                return false;
            string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(independentEvidence)));
            Append(taskId, prior.PlanVersion, actionId, idempotencyKey, "not-executed", digest);
            return true;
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

    internal OrchestrationJournalSnapshot Inspect()
    {
        lock (gate)
        {
            ThrowIfDisposed();
            var pending = latest.Values.Where(x => x.Phase == "intent")
                .Select(x => x.IdempotencyKey).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            return new(latest.Count,
                latest.Values.Count(x => x.Phase == "verified"), pending);
        }
    }

    void Append(string taskId, long planVersion, string actionId, string key, string phase, string digest)
    {
        var entry = new OrchestrationJournalEntry(sequence + 1, taskId, planVersion, actionId,
            key, phase, digest, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry) + "\n");
        try
        {
            if (stream.Length + bytes.Length > MaxJournalBytes)
                throw new IOException("The orchestration journal reached its 16 MiB safety limit.");
            stream.Write(bytes);
            stream.Flush(true);
        }
        catch
        {
            disposed = true;
            stream.Dispose();
            throw;
        }
        Apply(entry);
    }

    void Apply(OrchestrationJournalEntry entry)
    {
        if (entry.Sequence != sequence + 1 || string.IsNullOrWhiteSpace(entry.TaskId) || entry.TaskId.Length > 128 ||
            entry.PlanVersion < 1 || string.IsNullOrWhiteSpace(entry.ActionId) || entry.ActionId.Length > 128 ||
            string.IsNullOrWhiteSpace(entry.IdempotencyKey) || entry.IdempotencyKey.Length > 256 || entry.UtcMilliseconds < 1 ||
            entry.Phase is not ("intent" or "verified" or "not-executed") ||
            (entry.Phase is "verified" or "not-executed") &&
                (string.IsNullOrEmpty(entry.EvidenceSha256) || entry.EvidenceSha256.Length != 64 ||
                 !entry.EvidenceSha256.All(Uri.IsHexDigit)))
            throw new InvalidDataException("The orchestration journal sequence or record is invalid.");
        if (entry.Phase == "intent")
        {
            if (latest.TryGetValue(entry.IdempotencyKey, out var prior) &&
                (prior.Phase != "not-executed" || prior.TaskId != entry.TaskId ||
                 prior.ActionId != entry.ActionId || prior.PlanVersion >= entry.PlanVersion))
                throw new InvalidDataException("The orchestration journal contains an unreconciled duplicate intent.");
        }
        else if (!latest.TryGetValue(entry.IdempotencyKey, out var prior) ||
                 prior.Phase != "intent" || prior.TaskId != entry.TaskId ||
                 prior.ActionId != entry.ActionId || prior.PlanVersion != entry.PlanVersion)
            throw new InvalidDataException("The orchestration journal contains an unmatched verification or reconciliation.");
        latest[entry.IdempotencyKey] = entry;
        sequence = entry.Sequence;
    }

    static void Require(string value, string name, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
            throw new ArgumentException("A bounded non-empty value is required.", name);
    }

    void ThrowIfDisposed()
    {
        if (disposed) throw new ObjectDisposedException(nameof(OrchestrationJournal));
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            stream.Dispose();
        }
    }
}
