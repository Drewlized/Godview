using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Jobs belong to the application, never to the window that requested them.
// One transfer at a time limits peak disk pressure. Each job owns its cancellation.
internal static class ModelDownloads
{
    internal sealed record Model(string Id,string Name,bool Required);
    internal static readonly IReadOnlyList<Model> Models = Array.AsReadOnly(new Model[] {
        new("vad","Silero · speech detection",true),
        new("tiny.en","Whisper Tiny · English",true),
        new("zipformer-en","Zipformer · live captions",true),
        new("parakeet","Parakeet · English dictation",true),
        new(ModelInstaller.Cohere,"Cohere Nano · most accurate words",false),
        new(ModelInstaller.Hush,"Hush · hears “stop” over a TV",false),
        new("kokoro-int8","Kokoro · local voices",false),
        new("small.en","Whisper Small · English",false),
        new("large-v3-turbo","Whisper Turbo · multilingual",false)
    });
    internal sealed record Status(string Stage,long Bytes,double Fraction=0,double Speed=0,
        string? Error=null,bool Active=false);
    static readonly object gate=new();
    static readonly Dictionary<string,Status> states=new();
    static readonly Dictionary<string,CancellationTokenSource> jobs=new();
    static readonly SemaphoreSlim slot=new(1,1);
    internal static event Action<string>? Installed;
    internal static bool Busy { get { lock(gate)return jobs.Count!=0; } }
    static string StateFile(string id)=>Path.Combine(ModelStore.Root,"InstallState",id+".json");
    static void CheckId(string id)
    {
        if(!Models.Any(m=>m.Id==id))throw new ArgumentException("Unknown speech component.",nameof(id));
    }

    // Persist only UI state, never download URLs, errors, credentials or trust decisions.
    // A previous run cannot authorize an installation or initiate network traffic.
    static string? SaveState(string id,string stage)
    {
        string path=StateFile(id),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp,JsonSerializer.Serialize(stage));
            File.Move(temp,path,true);
            return null;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
        {return "Could not save download status. Check space and folder permissions.";}
        finally {try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    static Status Restore(string id)
    {
        if(ModelInstaller.ComponentPresent(id))return new("Installed",ModelInstaller.ComponentBytes(id),1);
        long bytes=ModelInstaller.PartialBytes(id);
        string? saved=null;
        try
        {
            string path=StateFile(id);
            if(File.Exists(path)&&new FileInfo(path).Length<=128)
                saved=JsonSerializer.Deserialize<string>(File.ReadAllText(path));
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        string stage=saved switch {
            "Failed"=>"Failed", "Cancelled"=>"Cancelled", "Pending"=>"Interrupted",
            _=>bytes>0?"Interrupted":"Not installed"
        };
        return new(stage,bytes,(double)bytes/ModelInstaller.ComponentBytes(id));
    }
    internal static Status Read(string id)
    {
        CheckId(id);
        lock(gate)if(states.TryGetValue(id,out var current))return current;
        var restored=Restore(id);
        lock(gate)
        {
            states.TryAdd(id,restored);
            return states[id];
        }
    }
    internal static void Refresh()
    {
        lock(gate)foreach(var model in Models)
            if(!jobs.ContainsKey(model.Id) && states.TryGetValue(model.Id,out var s) &&
                s.Error==null)states.Remove(model.Id);
    }

    internal static void InstallSpeech()
    {
        foreach(var model in Models)if(model.Required)Queue(model.Id);
        Queue(ModelInstaller.Hush); // Small and optional. When it fails, everything else works.
    }
    internal static void Queue(string id)
    {
        var initial=Read(id);
        lock(gate)
        {
            if(jobs.ContainsKey(id))return;
            var source=new CancellationTokenSource();
            jobs.Add(id,source);
            states[id]=new("Queued",initial.Bytes,Active:true);
            // The place in the line is taken here, so the files come in the order they were asked for, the small ones first.
            var turn=slot.WaitAsync(source.Token);
            _=Task.Run(()=>Run(id,source,turn));
        }
    }
    internal static void Cancel(string id)
    {
        CancellationTokenSource? source;
        lock(gate)
        {
            if(!jobs.TryGetValue(id,out source))return;
            states[id]=states[id] with { Stage="Cancelling" };
        }
        try{source.Cancel();}
        catch(ObjectDisposedException){ /* Completion won. */ }
        catch(AggregateException){ /* Callback failed, but cancellation is signaled. */ }
    }
    static async Task Run(string id,CancellationTokenSource source,Task turn)
    {
        var token=source.Token;
        long size=ModelInstaller.ComponentBytes(id);
        long bytes=ModelInstaller.PartialBytes(id),last=-1;
        double speed=0;
        var clock=Stopwatch.StartNew();
        bool entered=false;
        Status result;
        void Report(ModelInstaller.Progress p)
        {
            if(token.IsCancellationRequested)return;
            if(p.Stage=="Downloading")
            {
                bytes=Math.Clamp(p.Completed,0,size);
                if(last<0||bytes<last){clock.Restart();speed=0;last=bytes;}
                else if(clock.ElapsedMilliseconds>=400)
                {
                    speed=(bytes-last)/clock.Elapsed.TotalSeconds;
                    clock.Restart();last=bytes;
                }
            }
            else if(p.Stage is "Verifying" or "Extracting" or "Installing" or "Installed")bytes=size;
            double progress=p.Total>0?Math.Clamp((double)p.Completed/p.Total,0,1):-1;
            lock(gate)if(states[id].Stage!="Cancelling")
                states[id]=new(p.Stage=="Installed"?"Finishing":p.Stage,bytes,progress,
                    p.Stage=="Downloading"?speed:0,Active:true);
        }
        try
        {
            SaveState(id,"Pending");
            await turn.ConfigureAwait(false);
            entered=true;
            token.ThrowIfCancellationRequested();
            lock(gate)states[id]=states[id] with {Stage="Checking",Fraction=-1};
            await ModelInstaller.InstallComponentAsync(id,Report,token).ConfigureAwait(false);
            if(!ModelInstaller.ComponentPresent(id))throw new InvalidDataException("Required files are missing after installation.");
            result=new("Installed",size,1);
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested)
        {result=new("Cancelled",ModelInstaller.PartialBytes(id));}
        catch(Exception error)
        {
            var detail=error is OperationCanceledException?"The transfer timed out. Check your connection and retry.":error.GetBaseException().Message;
            int query=detail.IndexOf('?');
            if(query>=0)detail=detail[..query];
            result=new("Failed",ModelInstaller.PartialBytes(id),Error:detail);
        }
        finally {if(entered)slot.Release();}
        if(result.Stage!="Installed")result=result with {Fraction=(double)result.Bytes/size};
        string? warning=SaveState(id,result.Stage);
        lock(gate)
        {
            jobs.Remove(id);
            states[id]=result with {Error=result.Error??warning};
        }
        source.Dispose();
        if(result.Stage=="Installed" && Installed is {} handlers)
            foreach(Action<string> observer in handlers.GetInvocationList())
                try{observer(id);}catch(Exception ex){Debug.WriteLine(ex.GetType().Name);}
    }
}
