using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Tells the update step (packaging/update) whether this version starts and hears.
/// It listens for a moment and reads a sentence it brings along. Only numbers leave it: no sound, no words, no device names.</summary>
internal static class StartCheck
{
    /// <summary>Before anything is replaced: only the check, no window, and nothing of the person's is written.</summary>
    internal const string Before="--hears";
    /// <summary>After it: the normal app, which also reports once it is up.</summary>
    internal const string After="--after-update";
    const float Nothing=3.5f/32768;
    const int Old=15; // About half a second.
    internal const string Sentence="please open the calculator and the weather";
    /// <summary>Why is empty, or one of files, microphone, silent, speech, time.</summary>
    internal sealed record Report(string Version,bool Window,bool Hears,int Packets,bool Sound,int Words,int Of,string Why);

    internal static string? File(string[] args,string option){
        int at=Array.IndexOf(args,option);
        return at>=0 && at+1<args.Length && Path.IsPathFullyQualified(args[at+1])?args[at+1]:null;
    }
    internal static int Run(string file){
        Report report;
        try{
            using var voice=new Voice();AudioSetup.Restore(voice);
            report=Task.Run(()=>Hear(voice,false)).GetAwaiter().GetResult();
        }catch(Exception e){report=new(AppUpdates.InstalledVersion,false,false,0,false,0,0,"speech "+e.GetType().Name);}
        Write(file,report);
        return report.Hears?0:1;
    }
    /// <summary>Uses the microphone, the language and the models that the person chose.</summary>
    internal static async Task<Report> Hear(Voice voice,bool window){
        int packets=0,heard=0,sound=0,words=0,of=0;
        Report Say(string why)=>new(AppUpdates.InstalledVersion,window,why=="",packets,Volatile.Read(ref sound)!=0,words,of,why);
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(100));
        Streaming engine;
        try{engine=new Streaming();}
        catch(FileNotFoundException){return Say("files");}
        using(engine){
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
            engine.Observe=block=>{
                int n=Interlocked.Increment(ref packets);
                // A microphone in a quiet room always sends a little. One that is switched off sends nothing, but Windows adds
                // the smallest step or two by itself, and the first packets can still hold sound from before. Those don't count.
                // What comes here is already made louder or softer by the person's own setting, so the limit follows it.
                float nothing=Nothing*Math.Clamp(voice.Gain,.25f,4f);
                if(n>Old && block.Any(x=>Math.Abs(x)>nothing) && Interlocked.Increment(ref heard)==3)Interlocked.Exchange(ref sound,1);
                if(n>=30 && Volatile.Read(ref sound)!=0)stop.CancelAfter(1);
            };
            stop.CancelAfter(TimeSpan.FromSeconds(12));
            try{await engine.Listen(voice,(_,_,_)=>{},_=>{},stop.Token).ConfigureAwait(false);}
            catch(OperationCanceledException){}
            catch(Exception e) when(e is IOException or NAudio.MmException or InvalidOperationException){return Say("microphone");}
        }
        if(limit.IsCancellationRequested)return Say("time");
        if(packets<30)return Say("microphone");
        // After the update nobody may be talking, and a microphone with noise removal sends real silence then. This same version
        // already heard sound before anything was replaced, so it is only noted. Reading the sentence still counts.
        if(sound==0 && !window)return Say("silent");
        string read;
        try{read=await voice.Decode(Sample(),limit.Token).ConfigureAwait(false);}
        catch(OperationCanceledException){return Say("time");}
        catch(Exception e) when(e is FileNotFoundException || e.InnerException is FileNotFoundException){return Say("files");}
        catch(Exception){return Say("speech");}
        (words,of)=Same(read);
        // Another language than English makes other words of it, so there any words will do.
        return Say((voice.Language=="en"?words*4>=of*3:Regex.IsMatch(read,@"\p{L}"))?"":"speech");
    }
    internal static (int Words,int Of) Same(string read){
        string[] want=Sentence.Split(' '),got=Regex.Matches(read.ToLowerInvariant(),@"\p{L}+").Select(m=>m.Value).ToArray();
        return (want.Length-AudioSetup.WordEdits(Sentence,string.Join(' ',got)) is var n && n>0?n:0,want.Length);
    }
    internal static float[] Sample(){
        using var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("start-check.wav")!;
        using var all=new MemoryStream();file.CopyTo(all);
        var pcm=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,short>(all.ToArray().AsSpan(44)); // 16 kHz, mono, 16 bit, made by a computer voice.
        var data=new float[pcm.Length];for(int i=0;i<data.Length;i++)data[i]=pcm[i]/32768f;
        return data;
    }
    internal static void Write(string file,Report report){
        try{
            string part=file+".part";
            System.IO.File.WriteAllText(part,JsonSerializer.Serialize(report));System.IO.File.Move(part,file,true);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){} // The update step goes back when no report comes.
    }
}
public partial class Popup
{
    async void ReportStart(){
        if(StartCheck.File(Environment.GetCommandLineArgs(),StartCheck.After) is not {} file)return;
        try{
            await Task.Delay(1000);
            var report=await Task.Run(()=>StartCheck.Hear(voice,true));
            // Back on the window's own thread: it still answers.
            await Dispatcher.InvokeAsync(()=>StartCheck.Write(file,report),System.Windows.Threading.DispatcherPriority.Background);
        }catch(Exception e){StartCheck.Write(file,new(AppUpdates.InstalledVersion,true,false,0,false,0,0,"speech "+e.GetType().Name));}
    }
}
