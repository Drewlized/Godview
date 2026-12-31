using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal interface ISpeechReader : IDisposable { string Read(float[] pcm,CancellationToken ct); }

// Reads a finished sentence with the most accurate model that is installed. Until that one is
// loaded, and whenever it fails or finds nothing, the usual reader does it, so no request is lost
// or waits for a model.
internal sealed class FinalWords(Func<bool> installed,Func<ISpeechReader> load,Func<float[],CancellationToken,string> usual,Func<string,bool> suspicious,Func<string,bool> stops)
{
    // A model that keeps failing is left alone until the app starts again.
    const int Tries=3;
    // A short "stop" can come out as "Stub.". Stopping is a safety word, so the usual reader has a look
    // at a short sound that was read as one or two words with an S. Only its "stop" counts.
    const int Short=16000*5/2;
    bool NearStop(float[] pcm,string words)=>pcm.Length<=Short && words[0] is ('S' or 's') && words.Split(' ').Length<=2 && !stops(words);
    // This model writes the "um" down and the usual one doesn't. "Um, stop." has to be a plain "stop".
    static readonly Regex um=new(@"^(?:\W*\b(?:u+m+|u+h+m*|erm*|h+m+|m+h*m+)\b[\s,.\u2026-]*)+",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string WithoutUm(string text){
        text=text.Trim();
        string rest=um.Replace(text,"");
        return rest.Length==text.Length || rest.Length==0?rest:char.ToUpperInvariant(rest[0])+rest[1..];
    }
    readonly object gate=new(),reading=new();
    ISpeechReader? reader;
    volatile string own="";
    /// <summary>These words come from the accurate reader itself. Then the usual reader hasn't seen them and can be a witness.</summary>
    internal bool Wrote(string text)=>text.Length!=0 && text==own;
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
            lock(reading){
                ct.ThrowIfCancellationRequested();
                // Another request may just have given up on this reader and closed it.
                bool open;lock(gate)open=reader==best;
                words=open?WithoutUm(best.Read(pcm,ct)):"";
            }
            ct.ThrowIfCancellationRequested();
            if(words.Length!=0 && !suspicious(words)){
                lock(gate)if(reader==best)failures=0; // A reader that was given up stays given up.
                if(!NearStop(pcm,words))return own=words;
                string second="";
                try{second=usual(pcm,ct);}
                catch(Exception)when(!ct.IsCancellationRequested){} // Without a second look the first one stays.
                return stops(second)?second:words;
            }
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
