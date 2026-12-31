using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Live mode is off unless GODVIEW is started with ORBIT_LIVE_MODE=1.
public partial class Popup
{
    static readonly bool LiveModeOn=Environment.GetEnvironmentVariable("ORBIT_LIVE_MODE")=="1";
    /// <summary>Only the slow scrolling of live mode: "keep scrolling slowly", until "stop". It presses nothing. Off unless ORBIT_SLOW_SCROLL=1.</summary>
    static readonly bool SlowScrollOn=LiveModeOn || Environment.GetEnvironmentVariable("ORBIT_SLOW_SCROLL")=="1";


    /// <summary>One plan, one click to agree, and then it watches, listens and acts until the job is done or something stops it.
    /// Null when the request isn't one of its jobs, so that it goes the usual way.</summary>
    async Task<string?> LiveModeTurn(string q,IntPtr target,CancellationToken token,Action<string> trace){
        if(target==0)return null;
        State(2,"Planning");Thread(q,"Planning…");
        LivePlan? plan;
        Thinking(true);
        try{plan=LivePlan.Read(await brain.Shaped(LivePlan.Instructions,q,LivePlan.Format,token),q);}
        catch(NotSupportedException e){return LivePlan.Asked(q)?e.Message:null;}
        finally{Thinking(false);}
        token.ThrowIfCancellationRequested();
        trace("live mode "+(plan?.Do??"none"));
        if(plan==null)return null;
        foreach(string name in plan.Names())
            if(Desktop.LiveRisk(name))return $"“{name}” is something I ask about every time, so I can’t press it in live mode.";
        string speech=Path.GetDirectoryName(ModelStore.VoiceAsset(Path.Combine("stream","tokens.txt")))!;
        if(plan.Listens && !ModelInstaller.ComponentPresent("zipformer-en"))return "I need the live speech model for that. Install it in Audio settings first.";
        // Without the stop key it doesn't start.
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        if(!cancelKey)return "Another app is using the Esc key right now, so you couldn’t stop me with it. I didn’t start.";
        string? page=await Task.Run(()=>Desktop.LivePage(target),token);uint program=Desktop.ProcessNumber(target);
        if(page==null && Desktop.Browser(target))return "I can’t read this page right now, so I couldn’t tell when it changes. I didn’t start.";
        if(!await Agreed(q,plan.Question(Desktop.Name(target)),token))return "I didn’t get a click within a minute, so I didn’t start.";
        await TaskCheckpoint(token);
        using var view=await ClearView.Begin(this,target,token);
        Desktop.Focus(target);
        if(program!=Desktop.ProcessNumber(target) || page!=await Task.Run(()=>Desktop.LivePage(target),token))return "The page changed while I was asking, so I didn’t start.";
        var idle=await Desktop.ReadyForRequest(token);
        State(2,"Live · Esc stops me");
        using var sign=new LiveSign();sign.Present(target);
        LiveEnd end;int presses;
        liveModeRuns=true;
        try{
            (end,presses)=await Task.Run(async()=>{
                using var eyes=Desktop.WatchWindow(target);
                using var sound=plan.Listens?new ProgramSound(program):null;
                using var hearing=plan.Listens?new LiveHearing(speech):null;
                var loop=new LiveLoop(plan,eyes,(ILiveEars?)sound??new NoSound(),hearing,Desktop.LiveMouse(),Desktop.LiveRisk,
                    hold:MaybeStopping,keys:Desktop.LiveKeys(),lastInput:Desktop.LastInputAt){Lasting=Desktop.LastingEffect};
                watching=loop;
                // Getting ready takes a moment. What the person did meanwhile counts too.
                idle.RequireUnchanged();
                return (await loop.Run(token),loop.Presses);
            },CancellationToken.None);
        }catch(Exception e) when(e is COMException or DllNotFoundException or EntryPointNotFoundException){
            trace("live mode sound "+e.GetType().Name);
            return "I couldn’t listen to that program’s sound, so I didn’t start. This needs Windows 11.";
        }finally{liveModeRuns=false;watching=null;}
        token.ThrowIfCancellationRequested();
        trace($"live mode ended after {presses}");
        string text=end.Text+(presses==0?" I didn’t press anything.":$" I pressed {presses} {(presses==1?"time":"times")}.");
        // The person took over. That also clears what was waiting to run next.
        if(end.Takeover is {} taken)throw new InputTakeoverException(text,taken.Cause);
        return text;
    }
    // Always a real click, because a voice from the PC could say yes too. The question doesn't stay open for longer than a minute.
    async Task<bool> Agreed(string q,string question,CancellationToken token){
        using var wait=CancellationTokenSource.CreateLinkedTokenSource(token);
        wait.CancelAfter(60_000);
        try{await Review(q,question,"Start",wait.Token,click:true);return true;}
        catch(OperationCanceledException) when(!token.IsCancellationRequested){
            consent=null;reviewCode=0;CodeHint.Text="";ClearTarget();ConfirmRow.Visibility=System.Windows.Visibility.Collapsed;
            return false;
        }
    }
    /// <summary>A stop in many more words than elsewhere. With loudspeakers the microphone also hears the window. A longer sentence that the
    /// window itself has just said is no word of the person's. A plain "stop" or "wait" always counts.</summary>
    bool EndsLiveMode(string words)=>glide==null && LiveStop.Said(words) && (StopWords(words) || watching?.JustSaid(words)!=true) && (!IsEcho(words) || StopWords(words));
    // While GODVIEW checks whether the person just said stop, live mode presses nothing.
    volatile LiveLoop? watching;
    bool MaybeStopping()=>Now-Volatile.Read(ref liveHeldAt)<1500 || checkingEndpoint is {IsCompleted:false} || Volatile.Read(ref possibleStop)!=null || Volatile.Read(ref pausedTask)!=null || Desktop.Typing.Holding;
    sealed class NoSound:ILiveEars{public int Hear(float[] into,out long at){at=0;return 0;}}
}
/// <summary>A small sign at the top of the window for as long as live mode watches it. Clicks go through it, and it isn't in the pictures.</summary>
internal sealed class LiveSign:LabelSurface
{
    internal bool InSight {get;private set;}
    internal void Present(nint window,string text="Live · Esc stops me"){
        try{
            var area=Rectangle.Intersect(Desktop.LiveArea(window),System.Windows.Forms.Screen.FromHandle(window).WorkingArea);
            double scale=ScaleAt(area);
            using var image=Render(text,(int)Math.Round(14*scale),Color.White,false,Math.Min((int)(320*scale),area.Width-20),2);
            ShowLayer(image,new(area.Left+(area.Width-image.Width)/2,area.Top+(int)(4*scale)),int.MaxValue/2,true,area);InSight=true;
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception or ExternalException){}
    }
}
