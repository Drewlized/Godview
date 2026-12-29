using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace DrewOrbit;

internal sealed record OrchestrationSnapshotAction(
    string Id, string Application, string[] DependsOn, string IdempotencyKey,
    string SpecSha256, string State, bool IsCurrent, string EvidenceSha256);

internal sealed record OrchestrationTaskSnapshot(
    int SchemaVersion, string TaskId, long PlanVersion, string Status,
    string InstructionSha256, long SavedAtUtcMilliseconds,
    OrchestrationSnapshotAction[] Actions);

internal sealed record OrchestrationSnapshotDocument(
    OrchestrationTaskSnapshot Snapshot, string ChecksumSha256);

/// <summary>
/// Atomic, versioned task metadata snapshot. It deliberately stores hashes and
/// action identity, not raw user instructions, transcript text or screen content.
/// </summary>
internal sealed class OrchestrationSnapshotStore
{
    const int CurrentSchemaVersion = 1;
    const long MaxSnapshotBytes = 1024 * 1024;
    readonly object gate = new();
    readonly string path;
    readonly Action<string>? faultInjector;

    internal OrchestrationSnapshotStore(string path, Action<string>? faultInjector = null)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A local snapshot path is required.");
        this.path = Path.GetFullPath(path);
        this.faultInjector = faultInjector;
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
    }

    internal void Save(OrchestrationTaskSnapshot snapshot)
    {
        Validate(snapshot);
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(snapshot);
        string checksum = Convert.ToHexString(SHA256.HashData(payload));
        byte[] document = JsonSerializer.SerializeToUtf8Bytes(new OrchestrationSnapshotDocument(snapshot, checksum));
        if (document.Length > MaxSnapshotBytes)
            throw new InvalidDataException("The orchestration snapshot exceeds its 1 MiB limit.");

        lock (gate)
        {
            using var lease = new FileStream(path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Fault("before-temp-write");
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    if (faultInjector == null)
                        stream.Write(document);
                    else
                    {
                        int split = Math.Max(1, document.Length / 2);
                        stream.Write(document, 0, split);
                        stream.Flush(true);
                        Fault("during-temp-write");
                        stream.Write(document, split, document.Length - split);
                    }
                    stream.Flush(true);
                    Fault("after-temp-flush");
                }
                if (File.Exists(path))
                {
                    Fault("before-replace");
                    File.Replace(temporary, path, null);
                    Fault("after-replace");
                }
                else
                {
                    Fault("before-first-move");
                    File.Move(temporary, path);
                    Fault("after-first-move");
                }
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }

    internal OrchestrationTaskSnapshot? Load()
    {
        lock (gate)
        {
            using var lease = new FileStream(path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            if (!File.Exists(path)) return null;
            Fault("before-load-read");
            var info = new FileInfo(path);
            if (info.Length < 1 || info.Length > MaxSnapshotBytes)
                throw new InvalidDataException("The orchestration snapshot size is invalid.");
            OrchestrationSnapshotDocument document;
            try
            {
                document = JsonSerializer.Deserialize<OrchestrationSnapshotDocument>(File.ReadAllBytes(path))
                    ?? throw new InvalidDataException("The orchestration snapshot is empty.");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("The orchestration snapshot is corrupt; reconcile before continuing.", ex);
            }
            Fault("after-load-read");
            Validate(document.Snapshot);
            if (!IsDigest(document.ChecksumSha256))
                throw new InvalidDataException("The orchestration snapshot checksum is invalid.");
            string actual = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(document.Snapshot)));
            if (!CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(actual), Convert.FromHexString(document.ChecksumSha256)))
                throw new InvalidDataException("The orchestration snapshot checksum does not match.");
            return document.Snapshot;
        }
    }

    static void Validate(OrchestrationTaskSnapshot snapshot)
    {
        if (snapshot == null || snapshot.SchemaVersion != CurrentSchemaVersion ||
            string.IsNullOrWhiteSpace(snapshot.TaskId) || snapshot.TaskId.Length > 128 ||
            snapshot.PlanVersion < 1 || snapshot.SavedAtUtcMilliseconds < 1 ||
            snapshot.Actions == null || snapshot.Actions.Length > 512 ||
            !IsDigest(snapshot.InstructionSha256) ||
            snapshot.Status is not ("Active" or "Paused" or "Cancelled" or "Completed" or "Failed"))
            throw new InvalidDataException("The orchestration snapshot schema or task metadata is invalid.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var action in snapshot.Actions)
        {
            if (action == null || !Bounded(action.Id, 128) || !Bounded(action.Application, 128) ||
                !Bounded(action.IdempotencyKey, 256) || !IsDigest(action.SpecSha256) ||
                (!string.IsNullOrEmpty(action.EvidenceSha256) && !IsDigest(action.EvidenceSha256)) ||
                action.DependsOn == null || action.DependsOn.Length > 64 ||
                action.DependsOn.Any(x => !Bounded(x, 128)) ||
                action.State is not ("Pending" or "Ready" or "Running" or "Succeeded" or "Failed" or "Cancelled" or "Superseded" or "Blocked") ||
                (action.State == "Succeeded" && !IsDigest(action.EvidenceSha256)) ||
                !ids.Add(action.Id) || !keys.Add(action.IdempotencyKey))
                throw new InvalidDataException("The orchestration snapshot contains an invalid action.");
        }
        foreach (var action in snapshot.Actions)
            if (action.DependsOn.Any(dependency => !ids.Contains(dependency)))
                throw new InvalidDataException("The orchestration snapshot contains an unknown dependency.");
    }

    void Fault(string boundary) => faultInjector?.Invoke(boundary);

    static bool Bounded(string value, int max) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max;

    static bool IsDigest(string value) =>
        value != null && value.Length == 64 && value.All(Uri.IsHexDigit);
}
