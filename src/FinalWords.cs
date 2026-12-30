using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal interface ISpeechReader : IDisposable { string Read(float[] pcm,CancellationToken ct); }

// Reads a finished sentence with the most accurate model that is installed. Until that one is
// loaded, and whenever it fails or finds nothing, the usual reader does it, so no request is lost
// or waits for a model.
internal sealed class FinalWords(Func<bool> installed,Func<ISpeechReader> load,Func<float[],CancellationToken,string> usual,Func<string,bool> suspicious)
{
    // A model that keeps failing is left alone until the app starts again.
    const int Tries=3;
    readonly object gate=new(),reading=new();
    ISpeechReader? reader;
    Task? loading;
    int failures;
    /// <summary>What went wrong last, without any words. For the checks and the log.</summary>
    internal string? Problem {get;private set;}
    internal bool Ready {get{lock(gate)return reader!=null;}}
    /// <summary>Starts loading in the background, once, if the model is there.</summary>
    internal Task Prepare(){
        lock(gate){
            if(reader!=null || failures>=Tries)return Task.CompletedTask;
            if(loading is {IsCompleted:false})return loading;
            if(!installed())return Task.CompletedTask;
            return loading=Task.Run(()=>{
                try{var made=load();lock(gate)reader=made;}
                catch(Exception ex){Failed(ex);}
            });
        }
    }
    void Failed(Exception ex){lock(gate){failures++;Problem=ex.GetType().Name;}}
    internal string Read(float[] pcm,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        ISpeechReader? best;
        lock(gate)best=reader;
        if(best==null){_=Prepare();return usual(pcm,ct);}
        try{
            string words;
            lock(reading){ct.ThrowIfCancellationRequested();words=best.Read(pcm,ct).Trim();}
            ct.ThrowIfCancellationRequested();
            if(words.Length!=0 && !suspicious(words))return words;
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
        catch(Exception ex){
            Failed(ex);
            lock(gate)if(failures>=Tries && reader==best){
                reader=null;
                _=Task.Run(()=>{lock(reading)best.Dispose();});
            }
        }
        return usual(pcm,ct);
    }
}
