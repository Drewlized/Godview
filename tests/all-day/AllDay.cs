using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using AllDay;
using DayAnswer=AllDay.Answer;

namespace DrewOrbit;

// Compiled only into the temporary copy made by AllDay.ps1. One round is one thing that a person does.
public partial class Popup{
    const int SampleEvery=50;
    // The most growth in 1,000 rounds. First guesses, to be set again from the first good runs on Windows.
    static readonly Limit[] DayLimits=[new("handles",60),new("threads",5),new("gdi",15),new("user",15),new("heap",5," MB"),new("private",25," MB"),new("children",.5)];
    static StreamWriter? dayLog;
    static void DayLine(string text){lock(dayLog!)dayLog.WriteLine(text);}
    readonly List<DayAnswer> dayAnswers=[];
    readonly Dictionary<string,List<double>> daySeconds=[];
    readonly SortedDictionary<string,(int Good,int Bad)> dayKinds=new(StringComparer.Ordinal);
    volatile int dayRound;
    volatile string dayStep="start",dayAsked="";
    Random dayRandom=new();

    async Task DayStart(){
        dayLog=new(new FileStream("all-day.txt",FileMode.Append,FileAccess.Write,FileShare.ReadWrite)){AutoFlush=true};
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>DayLine("FAIL unhandled in round "+dayRound+" ("+dayStep+"): "+e.ExceptionObject);
        int code=3;
        try{code=await (Day.Part switch{9=>IdleRun(),3=>WorkRun(),_=>DayRun()});}
        catch(Exception e){DayLine("FAIL the test itself: "+e);}
        DayLine("END OF THE DAY");
        // The normal way out, so a close that hangs is seen too. The exit code is set after it.
        Closed+=(_,_)=>Environment.ExitCode=code;
        Close();
    }
    // The window that is read and clicked, and everything that has to be ready before the first round.
    async Task<Process> DayPrepare(){
        dayRandom=new(Day.Seed);
        Speak.IsChecked=false;Follow.IsChecked=false;Navigate.IsChecked=true;ListeningCue.Enabled=false;
        voice.ResolveDevice=null;voice.Language="en";voice.WhisperModel="default";
        brain.SetProfile("Manual","4B");Brain.ReturnAfterMs=0;
        var window=Day.OpenWindow();
        await DayUntil(()=>Day.WindowHandle!=0,20000);previous=Day.WindowHandle;
        await DayUntil(()=>Apps.CatalogReady,60000);
        DayLine($"START part {Day.Part} seed {Day.Seed} minutes {Day.Minutes} desktop {(Day.Hidden?"hidden":"shown")} | test window found {Desktop.Target(previous)==Day.WindowHandle}, readable {Desktop.Viewable(Day.WindowHandle)} | apps listed {Apps.CatalogReady} | processors {Environment.ProcessorCount}");
        return window;
    }
    System.Threading.Timer DayWatchdog(){
        int watched=0;long since=Now;
        return new(_=>{
            if(dayRound!=watched){watched=dayRound;since=Now;return;}
            if(Now-since<90000)return;
            since=Now;
            DayLine($"FAIL nothing moved for 90 seconds in round {dayRound} ({dayStep}), mode {mode}"+DayTrace());
        },null,5000,5000);
    }
    async Task DayRound((string Name,Func<Task> Do) one){
        var (name,run)=one;dayRound++;dayStep=name;var took=Stopwatch.StartNew();
        try{await run();}
        catch(Exception e){DayResult(name,false,e.GetType().Name+": "+e.Message);}
        if(!await DayUntil(DayIdle,8000)){DayResult(name,false,$"did not end, mode {mode}");TaskAction("--stop");await DayUntil(DayIdle,8000);}
        if(!daySeconds.TryGetValue(name,out var list))daySeconds[name]=list=[];
        list.Add(took.Elapsed.TotalSeconds);
    }
    async Task<int> DaySample(List<Sample> samples,double minutes,int shown){
        dayStep="sample";
        await DaySettle();
        var sample=new Sample(dayRound,await Task.Run(Meter.Read));samples.Add(sample);
        dayAnswers.Add(new(dayRound,Verdict.Yardstick,await Task.Run(Meter.Yardstick)));
        DayLine(Verdict.Line(sample,minutes,dayAnswers.Skip(shown)));
        return dayAnswers.Count;
    }
    async Task<int> DayRun(){
        using var window=await DayPrepare();
        using var watchdog=DayWatchdog();
        var total=Stopwatch.StartNew();var samples=new List<Sample>();int shown=0;
        var deck=new Queue<(string Name,Func<Task> Do)>();
        while(total.Elapsed.TotalMinutes<Day.Minutes){
            if(deck.Count==0)deck=new(DayDeck().SelectMany(x=>Enumerable.Repeat((x.Name,x.Do),x.Times)).OrderBy(_=>dayRandom.Next()));
            await DayRound(deck.Dequeue());
            if(dayRound%SampleEvery==0)shown=await DaySample(samples,total.Elapsed.TotalMinutes,shown);
        }
        var found=DayJudge(samples);
        if(Live)TaskAction("--stop");
        await DayUntil(()=>DayMic.Open==0,5000);
        if(DayMic.Open!=0)found.Add(new("microphone",Judged.Fail,"a microphone stayed open after live voice ended"));
        int code=DayEnd(found,total);
        try{window.Kill();}catch(InvalidOperationException){}
        return code;
    }
    List<Finding> DayJudge(List<Sample> samples){
        foreach(var (kind,(good,bad)) in dayKinds)DayLine($"KIND {kind}: {good} worked, {bad} did not"+(daySeconds.TryGetValue(kind,out var list)?$", {Verdict.Median([..list]):0.0} s a round":""));
        // Rare kinds have to work, but a handful of times says nothing about a trend.
        var often=dayAnswers.GroupBy(a=>a.Kind).Where(g=>g.Count()>=90 || g.Key==Verdict.Yardstick).SelectMany(g=>g).OrderBy(a=>a.Round).ToList();
        var found=Verdict.Judge(samples,often,DayLimits);
        foreach(var (kind,(good,bad)) in dayKinds){
            if(good==0)found.Add(new(kind,Judged.TooShort,$"{kind}: never worked, so nothing is known about it"));
            else if(bad>Math.Max(2,(good+bad)*.1))found.Add(new(kind,Judged.Fail,$"{kind}: {bad} of {good+bad} did not work"));
        }
        return found;
    }
    int DayEnd(List<Finding> found,Stopwatch total){
        var (lines,code)=Verdict.Report(found);
        foreach(string line in lines)DayLine(line);
        DayLine($"{dayRound} rounds in {total.Elapsed.TotalMinutes:0.0} minutes, microphone opened {DayMic.Starts} times");
        return code;
    }

    bool DayIdle()=>session==null && pendingTurns.Count==0 && speakerPending==0 && Volatile.Read(ref Day.Decoding)==0;
    async Task<bool> DayUntil(Func<bool> done,int limit=12000){
        for(long end=Now+limit;Now<end;await Task.Delay(8))if(done())return true;
        return done();
    }
    // What the app wrote down about its last steps.
    string DayTrace(){lock(turnLog)return string.Concat(turnLog.TakeLast(16).Select(x=>"\n  "+x));}
    void DayResult(string kind,bool good,string? detail=null){
        var (g,b)=dayKinds.GetValueOrDefault(kind);
        dayKinds[kind]=good?(g+1,b):(g,b+1);
        if(good || b>2)return;
        DayLine($"WRONG round {dayRound} {kind}: {detail??$"asked «{dayAsked}» answer «{Answer.Text}» caption «{PillText.Text}» mode {mode}"}"+(b==0?DayTrace():""));
    }
    // The same state before every sample: microphone off, no floating answer, one loaded engine, nothing running.
    async Task DaySettle(){
        if(Live)TaskAction("--stop");
        await DayUntil(()=>DayIdle() && DayMic.Open==0);
        if(!IsVisible)ShowBar();
        CloseOptions();SetMini(true);ClearNumbers();
        await DayTyped("",DayQuestion(),DayAnswered);
        floating?.Drop();
        for(int i=0;i<2;i++){await Task.Run(Meter.Settle);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);}
        await Task.Delay(300);
    }

    static readonly string[] who=["foxes","owls","rivers","trains","painters","bridges","bakers","sailors","mountains","violins","gardeners","robots","beavers","candles"],
        what=["winter","music","the sea","long walks","fresh bread","old maps","quiet mornings","warm rain","tall trees","slow boats","clear nights","good stories"];
    string DayQuestion(bool detail=false)=>$"why do {who[dayRandom.Next(who.Length)]} like {string.Join(" and ",what.OrderBy(_=>dayRandom.Next()).Take(2))}{(detail?" explain in detail":"")}";
    // Not the last words again. Godview takes the same sentence twice in a row for an echo.
    string DayOther(params string[] all){var other=all.Where(x=>x!=dayAsked).ToArray();return other[dayRandom.Next(other.Length)];}
    bool DayAnswered()=>Answer.Text.StartsWith("Here is") || Answer.Text.StartsWith("Sentence 1 ");

    // An empty kind is done but not counted.
    async Task<bool> DayTyped(string kind,string text,Func<bool> good){
        if(Live)TaskAction("--stop");
        await DayUntil(DayIdle);
        dayAsked=text;Answer.Text="";long start=Stopwatch.GetTimestamp();
        Run(text);
        bool ok=await DayUntil(()=>session==null && good());
        return DayDone(kind,start,ok);
    }
    async Task<bool> DaySpoken(string kind,string text,Func<bool> good){
        if(!await DayLive()){DayResult(kind,false,"live voice did not start");return false;}
        await DayUntil(DayIdle);
        dayAsked=text;Answer.Text="";int endings=Volatile.Read(ref Day.Endings);
        Day.Say(text);
        await DayUntil(()=>Volatile.Read(ref Day.Endings)!=endings || !Live,6000);
        bool ok=await DayUntil(()=>session==null && good());
        return DayDone(kind,Interlocked.Read(ref Day.EndedAt),ok);
    }
    bool DayDone(string kind,long start,bool ok){
        if(kind=="")return ok;
        if(ok)dayAnswers.Add(new(dayRound,kind,Stopwatch.GetElapsedTime(start).TotalMilliseconds));
        DayResult(kind,ok);
        return ok;
    }
    async Task<bool> DayLive(){
        if(Live && !standby)return true;
        if(standby){Park(false);return true;}
        int starts=DayMic.Starts;TaskAction("--talk");
        // Until sound arrives. Words said before that are lost, as with a real microphone.
        return await DayUntil(()=>Live && DayMic.Starts!=starts && recognizer is {IsCompletedSuccessfully:true} r && r.Result.Health?.State(Now)=="Listening");
    }

    IEnumerable<(string Name,int Times,Func<Task> Do)> DayDeck(){
        bool voicePart=Day.Part!=2,workPart=Day.Part!=1;
        yield return ("typed question",workPart?24:10,()=>DayTyped("typed question",DayQuestion(),DayAnswered));
        yield return ("typed long question",5,()=>DayTyped("typed long question",DayQuestion(true),DayAnswered));
        if(voicePart){
            yield return ("spoken question",30,()=>DaySpoken("spoken question",DayQuestion(),DayAnswered));
            yield return ("spoken long question",5,()=>DaySpoken("spoken long question",DayQuestion(true),DayAnswered));
            yield return ("spoken request",5,()=>DayActs("spoken request",spoken:true));
            yield return ("live voice on",5,async()=>{
                if(Live)TaskAction("--stop");await DayUntil(()=>DayIdle() && DayMic.Open==0);
                long start=Stopwatch.GetTimestamp();DayDone("live voice on",start,await DayLive());
            });
            yield return ("stop by voice",3,()=>DayStop("stop by voice",true));
            yield return ("standby",3,async()=>{
                await DaySpoken("",DayQuestion(),DayAnswered);
                bool slept=await DaySpoken("","go on standby",()=>standby);
                DayResult("standby",slept && await DayWake());
            });
            yield return ("microphone lost",2,async()=>{
                if(!await DayLive()){DayResult("microphone lost",false,"live voice did not start");return;}
                int starts=DayMic.Starts;Day.Unplug=true;
                bool back=await DayUntil(()=>DayMic.Starts!=starts,9000) && await DayUntil(()=>recognizer?.Result.Health?.State(Now)=="Listening");
                DayResult("microphone lost",back && await DaySpoken("",DayQuestion(),DayAnswered));
            });
            yield return ("talk button",3,async()=>{
                if(Live)TaskAction("--stop");await DayUntil(()=>DayIdle() && DayMic.Open==0);
                int starts=DayMic.Starts;Answer.Text="";Run(null);
                await DayUntil(()=>DayMic.Starts!=starts);Day.Say(DayQuestion());
                DayResult("talk button",await DayUntil(()=>session==null && DayAnswered()));
            });
        }
        if(!workPart)yield break;
        yield return ("read the window",8,()=>{previous=Day.WindowHandle;return DayTyped("read the window","what do you see",DayAnswered);});
        yield return ("read while live",3,()=>{previous=Day.WindowHandle;return DaySpoken("read while live",DayOther("what do you see","what can you see"),DayAnswered);});
        yield return ("click a control",8,async()=>{
            previous=Day.WindowHandle;int before=Volatile.Read(ref Day.Clicks);bool Clicked()=>Volatile.Read(ref Day.Clicks)!=before;
            // A name that Godview doesn't know as harmless gets a question first.
            bool fine=await DayTyped("","click the "+new[]{"blue","green","orange"}[dayRandom.Next(3)]+" button",()=>Clicked() || PickOpen);
            if(!Clicked())fine=await DayTyped("","yes",Clicked) && fine;
            DayResult("click a control",fine);
        });
        yield return ("numbers",3,async()=>{
            previous=Day.WindowHandle;bool shown=await DayTyped("","show numbers",()=>numberBoard!=null);
            DayResult("numbers",await DayTyped("","hide numbers",()=>numberBoard==null) && shown);
        });
        yield return ("request",8,()=>DayActs("request",spoken:false));
        yield return ("timer",4,async()=>{
            bool set=await DayTyped("","set a timer for twenty minutes",()=>waiting.Any);
            DayResult("timer",await DayTyped("","cancel all timers",()=>!waiting.Any) && set);
        });
        yield return ("timer rings",1,async()=>{
            bool set=await DayTyped("","set a timer for one second",()=>waiting.Any);
            bool rang=await DayUntil(()=>waiting.Items.Any(i=>i.State==WaitingState.Ringing),8000);
            await DayTyped("","stop",()=>!waiting.Any);
            DayResult("timer rings",set && rang && !waiting.Any);
        });
        yield return ("floating answer",3,async()=>{
            bool said=await DayTyped("",DayQuestion(),DayAnswered);
            bool seen=await DayUntil(()=>floating?.Visible==true,1500);
            // It writes for a while. Then the next request wipes it away, or it is left to finish.
            await Task.Delay(dayRandom.Next(200,1500));
            DayResult("floating answer",said && seen,said?$"the answer did not float, small bar {mini}, allowed {FloatAllowed}, room on a screen {Scene()!=null}":null);
        });
        yield return ("stop with the button",3,()=>DayStop("stop with the button",false));
        yield return ("settings",2,async()=>{
            // The panel, page by page, and then the full menu behind it.
            TaskAction("--settings");bool open=await DayUntil(()=>PanelOpen,3000);
            if(open)foreach(var page in PanelPages()){panel?.Go(page.Name);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);}
            panel?.Leave();bool left=await DayUntil(()=>panel==null,3000);
            FullMenu(1);bool full=Options.IsVisible;
            foreach(int page in new[]{2,3,0}){Switch(page);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);}
            CloseOptions();SetMini(true);
            bool good=open && left && full && !Options.IsVisible && mini;
            DayResult("settings",good,good?null:$"panel opened {open}, closed {left}, full menu {full}, closed {!Options.IsVisible}, small bar {mini}");
        });
        yield return ("the PC slept",2,async()=>{
            // It sleeps after the words and before anything is done. Setting the volume needs no model.
            long night=0;var real=EngineRest.AsleepMs;EngineRest.AsleepMs=()=>Interlocked.Read(ref night);
            try{
                string ask=DayOther("set the volume to 15 percent","set the volume to 25 percent");
                await DayUntil(DayIdle);dayAsked=ask;Answer.Text="";Run(ask);bool started=session!=null;
                Interlocked.Add(ref night,3_600_000);
                bool asks=await DayUntil(()=>session==null && Answer.Text.Contains("Should I still do it?"),4000);
                int acts=Day.Acts;bool answered=await DayTyped("","no",()=>!Answer.Text.Contains("Should I still"));
                DayResult("the PC slept",!started || asks && answered && Day.Acts==acts,$"asked {asks}, answered {answered}: «{Answer.Text}»");
            }finally{EngineRest.AsleepMs=real;}
        });
        yield return ("engine after a rest",2,async()=>{
            StandIn.Behave("resting");Brain.RestAfterMs=0;
            try{await DayTyped("engine after a rest",DayQuestion(),DayAnswered);}finally{Brain.RestAfterMs=170_000;StandIn.Behave("ok");}
        });
        yield return ("engine lost",1,async()=>{
            await DayTyped("",DayQuestion(),DayAnswered);
            StandIn.Behave(dayRandom.Next(2)==0?"die":"compute error");
            // Nobody asks again: the same question is answered on the processor.
            bool itself;try{itself=await DayTyped("",DayQuestion(),DayAnswered) && GraphicsGuard.Paused;}finally{StandIn.Behave("ok");}
            bool processor=await DayTyped("",DayQuestion(),DayAnswered) && GraphicsGuard.Paused;
            Day.Later(TimeSpan.FromHours(30));
            DayResult("engine lost",await DayTyped("",DayQuestion(),DayAnswered) && !GraphicsGuard.Paused && itself && processor);
        });
        yield return ("hidden and unloaded",2,async()=>{
            if(Live)TaskAction("--stop");await DayUntil(DayIdle);
            Dismiss(this,new());hidden=DateTime.UtcNow.AddSeconds(-80);
            bool unloaded=await DayUntil(()=>!brain.Ready && !clock.IsEnabled,4000);
            ShowBar();
            DayResult("hidden and unloaded",await DayTyped("",DayQuestion(),DayAnswered) && unloaded);
        });
        yield return ("another model",1,async()=>{
            brain.SetProfile("Manual","2B");bool small=await DayTyped("",DayQuestion(),DayAnswered) && brain.ActiveModel=="2B";
            brain.SetProfile("Manual","4B");DayResult("another model",await DayTyped("",DayQuestion(),DayAnswered) && small && brain.ActiveModel=="4B");
        });
    }
    Task DayActs(string kind,bool spoken){
        int before=Volatile.Read(ref Day.Acts);
        string text=DayOther(["open calculator","open notepad",..Enumerable.Range(4,8).Select(i=>$"set the volume to {i*5} percent")]);
        bool Acted()=>Volatile.Read(ref Day.Acts)!=before;
        return spoken?DaySpoken(kind,text,Acted):DayTyped(kind,text,Acted);
    }
    async Task<bool> DayWake(){
        int endings=Volatile.Read(ref Day.Endings);Day.Say("wake up");
        await DayUntil(()=>Volatile.Read(ref Day.Endings)!=endings,6000);
        return await DayUntil(()=>!standby && Live,4000);
    }
    async Task DayStop(string kind,bool byVoice){
        if(byVoice && !await DayLive()){DayResult(kind,false,"live voice did not start");return;}
        if(!byVoice && Live)TaskAction("--stop");
        await DayUntil(DayIdle);
        StandIn.Behave("slow");
        try{
            Answer.Text="";string q=dayAsked=DayQuestion(true);
            if(byVoice)Day.Say(q);else Run(q);
            bool writing=await DayUntil(()=>session!=null && Answer.Text.StartsWith("Sentence 1 "));
            long start=Stopwatch.GetTimestamp();
            if(byVoice){Day.Say("stop");}else TaskAction("--stop");
            DayDone(kind,start,writing && await DayUntil(()=>session==null && !Live,5000));
        }finally{StandIn.Behave("ok");}
    }
}
