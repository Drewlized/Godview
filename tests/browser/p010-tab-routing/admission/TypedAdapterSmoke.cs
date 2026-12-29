using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;
internal static class TypedAdapterSmoke
{
    // Fixture trust root, not a replacement dispatch gate.
    sealed class Verifier : IOrchestrationAuthorizationVerifier
    {
        internal OrchestrationAuthorizationStamp? Current;
        public bool Verify(OrchestrationAuthorizationStamp stamp) =>
            ReferenceEquals(Volatile.Read(ref Current), stamp);
    }
    sealed class RejectEvidence : IOrchestrationEvidenceVerifier
    {
        public bool Verify(OrchestrationEvidenceClaim claim) => false;
    }
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }
    static void Main()
    {
        var empty = new P010TypedAdapter(new ConversationOrchestrator("refusal"));
        Check(empty.Publish("missing", null!, 1) == null &&
            empty.Record(null!) == null && !empty.Consume(null!, 1) &&
            !empty.Invalidate(), "unconfigured refusal");
        int storageFailures = 0;
        foreach (string mode in new[] { "positive", "revoked", "expired", "concurrent", "blocked-before-append", "blocked-during-append", "blocked-after-durable-flush" })
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid()+".jsonl");
            try
            {
                string attempt;
                using var entered = new ManualResetEventSlim();
                using var release = new ManualResetEventSlim();
                bool blocked = mode.StartsWith("blocked-", StringComparison.Ordinal);
                using (var journal = new OrchestrationJournal(path, new RejectEvidence(), phase => {
                    if (blocked && phase == mode.Substring(8)+":possible-effect") {
                        entered.Set();
                        if (!release.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("persistence barrier");
                    }
                }))
                {
                var verifier = new Verifier();
                var owner = new ConversationOrchestrator("select fixture tab",128,journal,
                    "task-"+mode,1,null,verifier);
                owner.AddPlan(new[] { new OrchestrationActionSpec("select","Browser",
                    "select fixture tab",Array.Empty<string>(),"key-"+mode,"ready","verified") });
                Check(owner.TryStart("select",1,1,out _),mode+" durable start");
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var stamp = new OrchestrationAuthorizationStamp("stamp-"+mode,"fixture",
                    "stream",1,1,"instruction","endpoint",1,12,0,1,true,now-2,
                    true,true,false,false,"observation","source",1,1,now-2,now+30000,
                    1,1,0,owner.NextAuthorizationGeneration,"process","window","document",1,
                    "target",now+10000,new string('A',64));
                verifier.Current = stamp;
                var adapter = new P010TypedAdapter(owner);
                var grant = adapter.Publish("select",stamp,now) ?? throw new Exception("grant refused");
                OrchestrationPossibleEffectReceipt receipt;
                if (blocked)
                {
                    var recording = Task.Run(() => adapter.Record(grant));
                    Task<bool>? revocation = null;
                    bool independent = false;
                    try
                    {
                        Check(entered.Wait(TimeSpan.FromSeconds(10)),mode+" persistence entered");
                        using var requested = new ManualResetEventSlim();
                        revocation = Task.Factory.StartNew(() => {
                            requested.Set();
                            return adapter.Invalidate();
                        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                        Check(requested.Wait(TimeSpan.FromSeconds(5)),mode+" revocation requested");
                        independent = revocation.Wait(TimeSpan.FromSeconds(1));
                    }
                    finally { release.Set(); }
                    Check(recording.Wait(TimeSpan.FromSeconds(10)),mode+" persistence retired");
                    Check(revocation != null && revocation.Wait(TimeSpan.FromSeconds(10)),mode+" revocation retired");
                    receipt = recording.Result ?? throw new Exception("receipt refused");
                    Check(!adapter.Consume(receipt,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),mode+" revoked receipt refused");
                    if (!independent) {
                        storageFailures++;
                        Console.Error.WriteLine("FAIL "+mode+" invalidation blocked by persistence");
                    } else Console.WriteLine("PASS "+mode+" storage-independent invalidation");
                }
                else receipt = adapter.Record(grant) ?? throw new Exception("receipt refused");
                attempt = grant.Attempt.AttemptId;
                Check(ReferenceEquals(receipt.Grant,grant),mode+" original grant");
                Check(adapter.Record(grant)==null,mode+" duplicate receipt refused");
                if(mode=="revoked") Check(adapter.Invalidate(),"revocation");
                if(mode=="concurrent")
                {
                    using var barrier = new Barrier(2);
                    int count=0;
                    void Consume() {
                        if(!barrier.SignalAndWait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
                        if(adapter.Consume(receipt,now)) Interlocked.Increment(ref count);
                    }
                    var a=Task.Run(Consume); var b=Task.Run(Consume);
                    Check(Task.WaitAll(new[]{a,b},TimeSpan.FromSeconds(20)) && count==1,
                        "concurrent single managed admission");
                }
                else Check(adapter.Consume(receipt,mode=="expired"?now+10001:now)==(mode=="positive"),
                    mode+" final admission");
                Check(!adapter.Consume(receipt,now+10001),mode+" duplicate or expired admission refused");
                }
                using var reopened = new OrchestrationJournal(path, new RejectEvidence());
                Check(reopened.CurrentAttemptId("task-"+mode,"select","key-"+mode)==attempt,mode+" durable attempt replay");
                Check(reopened.HasUnresolvedForTask("task-"+mode),mode+" unresolved possible effect replay");
                var restarted = new ConversationOrchestrator("select fixture tab",128,reopened,"task-"+mode,1);
                restarted.AddPlan(new[]{new OrchestrationActionSpec("select","Browser","select fixture tab",Array.Empty<string>(),"key-"+mode,"ready","verified")});
                Check(!restarted.TryStart("select",1,1,out _),mode+" restart refuses duplicate attempt");
            }
            finally { foreach(var f in new[]{path,path+".lease"}) if(File.Exists(f)) File.Delete(f); }
        }
        Check(storageFailures == 0, "all three storage-independent invalidation boundaries");
    }
}
