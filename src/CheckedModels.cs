using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal sealed class VerifiedModelFiles:IDisposable
{
    // Several owners can hold the same open files. The last one closes them.
    sealed class Hold(FileStream[] files){
        internal readonly FileStream[] Files=files;
        int owners=1;
        internal bool Join(){int now;do{now=Volatile.Read(ref owners);if(now==0)return false;}while(Interlocked.CompareExchange(ref owners,now+1,now)!=now);return true;}
        internal void Leave(){if(Interlocked.Decrement(ref owners)==0)foreach(var file in Files)file.Dispose();}
    }
    Hold? owned;
    internal VerifiedModelFiles(FileStream[] handles):this(new Hold(handles)){}
    VerifiedModelFiles(Hold hold)=>owned=hold;
    Hold Held=>Volatile.Read(ref owned)??throw new ObjectDisposedException(nameof(VerifiedModelFiles));
    FileStream[] Files=>Held.Files;
    internal string ModelPath=>Files[0].Name;
    internal string ProjectorPath=>Files[^1].Name;
    internal long TotalBytes=>Files.Sum(file=>file.Length);
    // llama.cpp discovers split siblings next to the first shard.
    internal bool ShardsTogether{
        get{
            var files=Files;
            var directory=Path.GetDirectoryName(files[0].Name);
            return files.Skip(1).Take(files.Length-2).All(file=>
                string.Equals(directory,Path.GetDirectoryName(file.Name),StringComparison.Ordinal));
        }
    }
    internal VerifiedModelFiles Transfer()=>new(Interlocked.Exchange(ref owned,null)??throw new ObjectDisposedException(nameof(VerifiedModelFiles)));
    /// <summary>The same open files for one more owner. Null when they are already closed.</summary>
    internal VerifiedModelFiles? Share()=>Volatile.Read(ref owned) is {} hold && hold.Join()?new(hold):null;
    internal bool Are(IEnumerable<string> paths)=>Volatile.Read(ref owned) is {} hold && hold.Files.Select(file=>file.Name).SequenceEqual(paths.Select(Path.GetFullPath),StringComparer.OrdinalIgnoreCase);
    public void Dispose()=>Interlocked.Exchange(ref owned,null)?.Leave();
}

// Reading a model of several gigabytes to check it took as long as loading it, at every start of the engine.
// The checked files stay open instead, without the right to write for anybody. So they are still the same
// files when the engine starts again, and only a new start of Godview has to read them again.
internal static class CheckedModels
{
    sealed class Check{
        internal required Task<VerifiedModelFiles?> Work;
        internal readonly CancellationTokenSource Stop=new();
        internal Action<long>? Progress;
        internal int Waiting;internal bool Keep;
    }
    static readonly object gate=new();
    static readonly Dictionary<string,Check> all=new(StringComparer.Ordinal);
    internal static Func<string,CancellationToken,Action<long>?,Task<VerifiedModelFiles?>> Verify=ModelSafety.VerifyAndPin;
    internal static Func<string,string[]> Paths=suffix=>[..ModelSafety.Required(suffix).Select(ModelStore.EngineFile)];

    /// <summary>The checked files for one more owner, or null when the check failed.</summary>
    internal static async Task<VerifiedModelFiles?> Take(string suffix,CancellationToken token,Action<long>? progress=null,bool ahead=false){
        while(true){
            Check check;
            lock(gate){
                // Another copy may have been installed since then.
                if(all.TryGetValue(suffix,out check!) && check.Work.IsCompleted && !(check.Work.IsCompletedSuccessfully && check.Work.Result?.Are(Paths(suffix))==true)){Drop(suffix,check);check=null!;}
                if(check==null){
                    var made=new Check{Work=null!};
                    made.Work=Task.Run(()=>Verify(suffix,made.Stop.Token,bytes=>made.Progress?.Invoke(bytes)));
                    all[suffix]=check=made;
                }
                check.Waiting++;check.Keep|=ahead;check.Progress+=progress;
            }
            try{
                var files=await check.Work.WaitAsync(token).ConfigureAwait(false);
                if(files==null){lock(gate)Drop(suffix,check);return null;}
                if(files.Share() is {} mine)return mine;
                token.ThrowIfCancellationRequested(); // Forgotten in between. Check again.
            }
            catch(OperationCanceledException)when(!token.IsCancellationRequested){} // The same.
            catch(Exception e)when(e is not OperationCanceledException){lock(gate)Drop(suffix,check);throw;}
            finally{
                lock(gate){
                    check.Waiting--;check.Progress-=progress;
                    // Nobody wants a model of many gigabytes any more.
                    if(check.Waiting==0 && !check.Keep && !check.Work.IsCompleted)Drop(suffix,check);
                }
            }
        }
    }
    /// <summary>Before files are replaced, or when an engine could not use them.</summary>
    /// <returns>Done when this list holds none of them open any more. An engine that runs keeps its own.</returns>
    internal static Task Forget(string? suffix=null){
        lock(gate)return Task.WhenAll([..all.ToArray().Where(one=>suffix==null || one.Key==suffix).Select(one=>Drop(one.Key,one.Value))]);
    }
    static Task Drop(string suffix,Check check){
        if(all.TryGetValue(suffix,out var now) && now==check)all.Remove(suffix);
        check.Stop.Cancel();
        return check.Work.ContinueWith(work=>{if(work.IsCompletedSuccessfully)work.Result?.Dispose();else _=work.Exception;},default,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
    }
}
