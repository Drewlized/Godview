using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Questions that the model on this PC gets while the person still speaks, and their answers. An answer is only ever given to a request
// that asks the very same question, byte for byte: the same words, the same controls and the same picture down to the last pixel. So it
// is the answer that the request would have got, only sooner. Anything else goes to the model as always. One question at a time, and a
// request that needs the model for something else ends it at once. In memory only, as a hash of the question and a short answer.
internal sealed class AheadAnswers
{
    internal const int Most=24,LifeMs=30_000,Tries=3;
    sealed class Entry(string key)
    {
        internal readonly string Key=key;
        internal readonly CancellationTokenSource Cancel=new(); // Not disposed, because a request may end it at that very moment.
        internal readonly Stopwatch Clock=Stopwatch.StartNew();
        internal Task<string?> Work=null!;
        internal bool Wanted,Yielded;
        internal long Done;
    }
    readonly object gate=new();
    readonly SemaphoreSlim turn=new(1,1);
    readonly List<Entry> kept=[];
    Entry? running;
    // What requests asked themselves. Whoever thinks ahead is then behind, and asking the same again would only be in the way.
    readonly Queue<string> late=new();
    int forgotten;long asking=long.MinValue/2;
    /// <summary>Numbers only, for the measurement on a PC: asked ahead, used by a request, and the model time that those requests didn't wait.</summary>
    internal long Asked,Used,SavedMs;
    static string Key(byte[] question)=>Convert.ToHexString(SHA256.HashData(question));

    /// <summary>Asks ahead, once no request needs the model. Null when it was stopped, failed or a request came in between too often.</summary>
    /// <param name="busy">A request is with the model now.</param>
    internal async Task<string?> Ask(byte[] question,Func<CancellationToken,Task<string>> send,Func<bool> busy,CancellationToken token)
    {
        Volatile.Write(ref asking,Environment.TickCount64);
        string key=Key(question);int since=Volatile.Read(ref forgotten);
        for(int i=0;i<Tries;i++){
            await turn.WaitAsync(token).ConfigureAwait(false);
            Entry mine;Entry? known;
            try{
                while(busy())await Task.Delay(15,token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                lock(gate){
                    if(since!=forgotten || late.Contains(key))return null;
                    Tidy();
                    known=kept.Find(e=>e.Key==key);
                    if(known==null){running=new(key);Asked++;running.Work=Send(running);}
                    mine=known??running!;
                }
                if(known!=null)return await known.Work.ConfigureAwait(false);
                // Whoever stops it doesn't stop an answer that a request waits for by now.
                using(token.Register(()=>{lock(gate)if(!mine.Wanted)End(mine);}))
                    await mine.Work.ConfigureAwait(false);
            }finally{
                lock(gate)running=null;
                turn.Release();
            }
            string? answer=mine.Work.Result;
            if(answer!=null)return answer;
            if(!mine.Yielded || token.IsCancellationRequested)return null;
        }
        return null;
        async Task<string?> Send(Entry mine)
        {
            await Task.Yield();
            string? answer=null;
            try{answer=await send(mine.Cancel.Token).ConfigureAwait(false);}
            catch(Exception e)when(e is not OutOfMemoryException){if(!mine.Cancel.IsCancellationRequested)Debug.WriteLine("Asked ahead: "+e.GetType().Name);}
            lock(gate){
                mine.Clock.Stop();mine.Done=Environment.TickCount64;
                if(answer!=null && since==forgotten && !mine.Cancel.IsCancellationRequested){
                    if(kept.Count>=Most)kept.RemoveAt(0);
                    kept.Add(mine);
                }
            }
            return answer;
        }
    }

    /// <summary>For a request, right before it asks the model. The answer when this very question was asked ahead, also when it is still
    /// on its way. Null: the request asks itself, and what ran ahead has ended.</summary>
    internal async Task<string?> Take(byte[] question,CancellationToken token)
    {
        Entry? found;var wait=Stopwatch.StartNew();
        lock(gate){
            if(Environment.TickCount64-asking>LifeMs)return null; // Nothing was asked ahead lately, so nothing is counted or hashed.
            string key=Key(question);
            Tidy();
            found=running?.Key==key && !running.Cancel.IsCancellationRequested?running:kept.Find(e=>e.Key==key);
            if(running!=null && running!=found){running.Yielded=true;End(running);}
            if(found!=null)found.Wanted=true;else{if(late.Count>=Most)late.Dequeue();late.Enqueue(key);}
        }
        if(found==null)return null;
        try{
            string? answer=await found.Work.WaitAsync(token).ConfigureAwait(false);
            if(answer!=null)lock(gate){Used++;SavedMs+=Math.Max(0,found.Clock.ElapsedMilliseconds-wait.ElapsedMilliseconds);}
            return answer;
        }catch(OperationCanceledException){End(found);throw;}
    }
    /// <summary>A new sentence. It may ask the same as the one before.</summary>
    internal void Fresh(){lock(gate)late.Clear();}
    /// <summary>"Stop", "look away", the microphone goes off, or the model does: nothing goes on, and nothing is kept.</summary>
    internal void Forget(){lock(gate){forgotten++;if(running!=null)End(running);kept.Clear();late.Clear();}}
    // What waits for the end of a question runs elsewhere, never under the lock of whoever ends it.
    static void End(Entry e)=>_=e.Cancel.CancelAsync();
    void Tidy(){long now=Environment.TickCount64;kept.RemoveAll(e=>now-e.Done>LifeMs);}
}
