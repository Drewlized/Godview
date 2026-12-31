using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// A stand-in for the window. src/SlowLine.cs runs on it unchanged.
public partial class Popup{
    Task<bool> InCallNow()=>Task.FromResult(false); // Quiet calls have their own test.
    internal bool Playing;QuietTime.State Occasion=>new(Full:Playing); // A game fills the screen.
    internal sealed class Box{public string Text="";public bool? IsChecked=true;}
    internal sealed class Mouth{
        readonly SemaphoreSlim audio=new(1);
        internal string Language="en";internal bool RecentOutput;
        internal int Prepare=60,PerLetter=45;internal bool Broken;
        internal readonly List<(string What,long At,string Text)> Log=[];
        void Note(string what,string text){lock(Log)Log.Add((what,Environment.TickCount64,text));}
        internal async Task SpeakAsync(string text,Action<float> level,CancellationToken token){
            Note("asked",text);
            await audio.WaitAsync(token).ConfigureAwait(false);
            try{
                await Task.Delay(Prepare,token).ConfigureAwait(false);
                if(Broken)throw new System.IO.IOException("no voice");
                Note("sounds",text);
                for(int i=0;i<text.Length;i++){level(.3f);await Task.Delay(PerLetter,token).ConfigureAwait(false);}
                Note("ended",text);
            }catch(OperationCanceledException){Note("cut",text);throw;}
            finally{level(0);audio.Release();}
        }
        internal bool Did(string what,string text)=>Log.Any(l=>l.What==what && l.Text==text);
        internal long When(string what,string text)=>Log.First(l=>l.What==what && l.Text==text).At;
    }
    static class Desktop{internal static class Typing{internal static bool Holding;}}
    static class LivePlanner{internal static string Key(string s)=>s.Trim().ToLowerInvariant();}
    internal readonly Box Answer=new(),Speak=new();
    internal readonly Mouth voice=new();
    internal CancellationTokenSource? session;
    internal int mode;internal string stage="",heard="";
    internal TaskCompletionSource? pausedTask,possibleStop;
    internal bool modal,windowsPrivate;
    internal int speakerPending;internal readonly Queue<string> pendingTurns=new();
    internal readonly List<(string Text,long At)> Captions=[];
    internal int Stops,Heard;internal string Decoded="";
    static long Now=>Environment.TickCount64;
    static bool Sensitive(string q)=>Regex.IsMatch(q,@"(?i)@|\b(password|bank)\b|\d{6,}");
    void Flow(int id,string what){}
    void Caption(string text)=>Captions.Add((text,Now));
    void Hearing(string words,bool final)=>Heard++;
    bool CurrentStream(CancellationToken token)=>!token.IsCancellationRequested;
    Task<string> Refine(float[] samples,CancellationToken token)=>Task.FromResult(Decoded);
    void Cancel(object? s,object e){Stops++;EndTurn();}
    internal void EndTurn(){var old=session;session=null;old?.Cancel();mode=0;}
    internal void State(int next,string label=""){mode=next;stage=label;}
    internal bool Own(string words,bool final=true,int samples=8000)=>OwnLine(words,final,new float[samples],default);

    partial void DropOwnLine(string words,bool final,float[] samples,CancellationToken token,ref bool taken);

    // One request, the way Popup.Run handles it.
    internal async Task Job(string request,Func<CancellationToken,Task<string>> work,bool read=true,string note="Thinking…"){
        using var job=new CancellationTokenSource();session=job;var token=job.Token;
        State(2,"Thinking");_=SlowLineFor(job,request,1);
        if(note!="")Answer.Text=note;
        try{
            string answer=await work(token);
            token.ThrowIfCancellationRequested();
            Answer.Text=answer;Captions.Add((answer,Now));
            if(read && Speak.IsChecked==true){
                State(3,"Speaking");
                string aloud=StillToSay(answer);
                if(aloud!="")await voice.SpeakAsync(aloud,_=>{},token);
            }
        }catch(OperationCanceledException){}
        finally{if(session==job){session=null;mode=0;}}
    }
}
// Everything runs on one thread, as in the app's window.
sealed class OneThread:SynchronizationContext{
    readonly BlockingCollection<(SendOrPostCallback,object?)> work=[];
    public override void Post(SendOrPostCallback d,object? s){try{work.Add((d,s));}catch(InvalidOperationException){}}
    internal static void Run(Func<Task> main){
        var here=new OneThread();SetSynchronizationContext(here);
        var task=main();task.ContinueWith(_=>here.work.CompleteAdding(),TaskScheduler.Default);
        foreach(var (d,s) in here.work.GetConsumingEnumerable())d(s);
        task.GetAwaiter().GetResult();
    }
}
