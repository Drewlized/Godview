using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Live mode is off unless GODVIEW is started with ORBIT_LIVE_MODE=1.
public partial class Popup
{
    static readonly bool LiveModeOn=Environment.GetEnvironmentVariable("ORBIT_LIVE_MODE")=="1";

    /// <summary>One plan, one click to agree, and then it watches, listens and acts until the job is done or something stops it.
    /// Null when the request isn't one of its jobs, so that it goes the usual way.</summary>
    async Task<string?> LiveModeTurn(string q,IntPtr target,CancellationToken token,Action<string> trace){
        if(target==0)return null;
        State(2,"Planning");Thread(q,"Planning…");
        LivePlan? plan;
        Thinking(true);
        try{plan=LivePlan.Read(await brain.Shaped(LivePlan.Instructions,q,LivePlan.Format,token),q);}
        finally{Thinking(false);}
        token.ThrowIfCancellationRequested();
        trace("live mode "+(plan?.Do??"none"));
        if(plan==null)return null;
        foreach(string name in plan.Names())
            if(Desktop.LastingEffect(name))return $"“{name}” is something I ask about every time, so I can’t press it in live mode.";
        string speech=Path.GetDirectoryName(ModelStore.VoiceAsset(Path.Combine("stream","tokens.txt")))!;
        if(plan.Listens && !ModelInstaller.ComponentPresent("zipformer-en"))return "I need the live speech model for that. Install it in Audio settings first.";
        // Without the stop key it doesn't start.
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        if(!cancelKey)return "Another app is using the Esc key right now, so you couldn’t stop me with it. I didn’t start.";
        // Always a real click. A voice from the PC could say yes too.
        await Review(q,plan.Question(Desktop.Name(target)),"Start",token,click:true);
        await TaskCheckpoint(token);
        using var view=await ClearView.Begin(this,target,token);
        Desktop.Focus(target);
        await Desktop.ReadyForRequest(token);
        State(2,"Live · Esc stops me");
        LiveEnd end;int presses=0;
        try{
            (end,presses)=await Task.Run(async()=>{
                using var eyes=new Desktop.LiveWindowEyes(target);
                using var sound=plan.Listens?new ProgramSound(Desktop.ProcessNumber(target)):null;
                using var hearing=plan.Listens?new LiveHearing(speech):null;
                var loop=new LiveLoop(plan,eyes,(ILiveEars?)sound??new NoSound(),hearing,Desktop.LiveMouse(),Desktop.LastingEffect,note:null,hold:MaybeStopping);
                return (await loop.Run(token),loop.Presses);
            },CancellationToken.None);
        }catch(Exception e) when(e is COMException or DllNotFoundException or EntryPointNotFoundException){
            trace("live mode sound "+e.GetType().Name);
            return "I couldn’t listen to that program’s sound, so I didn’t start. This needs Windows 11.";
        }
        token.ThrowIfCancellationRequested();
        trace($"live mode ended after {presses}");
        return end.Text+(presses==0?" I didn’t click anything.":$" I clicked {presses} {(presses==1?"time":"times")}.");
    }
    // While GODVIEW checks whether the person just said stop, live mode presses nothing.
    bool MaybeStopping()=>checkingEndpoint is {IsCompleted:false} || Volatile.Read(ref possibleStop)!=null || Volatile.Read(ref pausedTask)!=null || Desktop.Typing.Holding;
    sealed class NoSound:ILiveEars{public int Hear(float[] into,out long at){at=0;return 0;}}
}
