using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// "Scroll slowly while I read", "keep zooming until I say stop". A part of live mode, so it is off unless ORBIT_LIVE_MODE=1. ORBIT_SLOW_SCROLL=1 switches on the scrolling alone.
public partial class Popup
{
    volatile LiveLoop? glide;GlideWords glideWords=new("");GlideRequest? glided;IntPtr glidedIn;long glidedAt,glideSentence;long glideTail;
    // A small correction right after it stopped belongs to the same slider or page.
    const long GlideMemory=20_000;

    /// <summary>Keeps something moving until the person says stop. No question first, because one step of each of these needs none either.</summary>
    async Task<string?> GlideTurn(string q,IntPtr target,CancellationToken token,Action<string> trace){
        var want=GlideRequest.Read(q);bool again=false;
        if(want==null && glided is {} last && glidedIn==target && Now-glidedAt<GlideMemory && GlideSteer.Read(q,true,last.Kind) is {Nudge:not 0,Stop:false,Done:false}){want=last;again=true;}
        if(want==null || !LiveModeOn && want.Kind!="scroll")return null;
        if(target==0 && want.Kind!="volume")return "Which window? Click it first, then ask again.";
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        if(!cancelKey)return "Another app is using the Esc key right now, so you couldn’t stop me with it. I didn’t start.";
        await TaskCheckpoint(token);
        // The volume belongs to no window. It still stops when the person turns to something else.
        IntPtr window=target!=0?target:Desktop.Front();
        using var view=await ClearView.Begin(this,window,token);
        Desktop.Focus(window);
        var idle=await Desktop.ReadyForRequest(token);
        trace("live mode "+want.Kind);
        State(2,"Live · say stop");Thread(q,want.Kind switch{"scroll"=>"Scrolling","zoom"=>"Zooming","slider"=>"Moving the slider",_=>"Changing the volume"}+". Say “faster”, “slower”, “back a little” or “stop”.");
        using var sign=new LiveSign();sign.Present(window,"Moving · say stop before anything else");
        liveModeRuns=true;
        try{
            var end=await Task.Run(async()=>{
                using var hand=Desktop.GlideHand(window,want,token);
                using var eyes=Desktop.WatchWindow(window);
                var loop=new LiveLoop(LivePlan.For(want),eyes,new NoSound(),null,Desktop.LiveMouse(),Desktop.LiveRisk,hold:MaybeStopping,lastInput:Desktop.LastInputAt){Hand=hand};
                if(again)loop.Tell(new(q,true,-1,Environment.TickCount64));
                idle.RequireUnchanged();
                glideWords=new(want.Kind);glide=loop;
                return await loop.Run(token);
            },CancellationToken.None);
            token.ThrowIfCancellationRequested();
            if(end.Takeover is {} taken)throw new InputTakeoverException(end.Text,taken.Cause);
            return end.Text;
        }catch(Exception e) when(e is COMException or System.Windows.Automation.ElementNotAvailableException){
            trace("live mode "+e.GetType().Name);return "The window changed, so I stopped.";
        }finally{glide=null;liveModeRuns=false;glided=want;glidedIn=target;glidedAt=Now;}
    }
    /// <summary>What the microphone hears while something moves, word by word. True when nobody else needs to look at it.</summary>
    bool GlideHears(string words,bool final,bool quick=false){
        if(glide is {} moving){
            if(IsEcho(words) && !StopWords(words))return true;
            // Any other way to say stop goes to the ordinary stop as well.
            if(!StopWords(words)){if(glideWords.Take(words,final,quick) is not {} said){if(final)Ended();return true;}words=said;}
            glideTail=Now;
            if(StopWords(words))words="stop";
            moving.Tell(new(words,final,glideSentence,Environment.TickCount64));
            if(final)Ended();
            return true;
            void Ended(){glideSentence++;glideTail=0;heard="";}
        }
        // The rest of the word that ended it is no new request.
        if(glideTail==0 || Now-glideTail>2500){glideTail=0;return false;}
        if(final)glideTail=0;
        return true;
    }
}
