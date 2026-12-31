using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// "Click it as soon as it appears", "skip the ad when you can", "press jump when the cactus comes", "keep scrolling until you see shoes".
// Off unless GODVIEW is started with ORBIT_QUICK_REACTIONS=1 (or with the whole live mode). The rules are in React.cs and LiveReact.cs.
public partial class Popup
{
    static readonly bool QuickReactionsOn=Environment.GetEnvironmentVariable("ORBIT_LIVE_MODE")=="1" || Environment.GetEnvironmentVariable("ORBIT_QUICK_REACTIONS")=="1";
    /// <summary>Null when the words are about something else. No question first: the person named the one press, the sign shows it is watching, and everything that lasts is refused.</summary>
    async Task<string?> ReactTurn(string q,IntPtr target,bool byClick,CancellationToken token,Action<string> trace){
        if(ReactAsk.Read(Actions.CommandText(q)) is not {} ask || Intent.IsDiscussion(q))return null;
        if(target==0)return "Which window? Click it first, then ask again.";
        trace("quick reaction "+ask.Kind);
        if(ask.Kind==ReactKind.Click && ask.Name!="" && ReactRules.Never(ask.Name,Desktop.LastingEffect))
            return $"“{ask.Name}” needs your own click, so I don’t wait for it and press it. I can tell you when it’s there: say “tell me when {ask.Name} appears”.";
        if(await Task.Run(()=>Desktop.ReactRefusal(target,token),token).WaitAsync(TimeSpan.FromSeconds(12),token) is {} no)return no;
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        if(!cancelKey)return "Another app is using the Esc key right now, so you couldn’t stop me with it. I didn’t start.";
        // A video or another voice in the room can say such words.
        if(byClick)await Review(q,ask.Promise.Split(". Say")[0]+"?","Start",token,true);
        await TaskCheckpoint(token);
        using var view=await ClearView.Begin(this,target,token);
        Desktop.Focus(target);
        var idle=await Desktop.ReadyForRequest(token);
        using var sign=new LiveSign();
        liveModeRuns=true;
        try{
            var end=await Task.Run(async()=>{
                using var eyes=new Desktop.LiveWindowEyes(target){Roams=ask.Kind is ReactKind.Click or ReactKind.SkipAd,Game=ask.Kind is ReactKind.Key or ReactKind.Color};
                var mouse=Desktop.LiveMouse();
                if(ask is {Kind:ReactKind.Click,Name:""}){
                    // "Click it when it lights up": the button under the mouse, if there is one.
                    string? here=mouse.Where() is {} p && eyes.Reaches(p) && eyes.Under(p) is {} there?System.Linq.Enumerable.FirstOrDefault(there,c=>c.Pressable && c.Name.Trim()!="" && c.Name.Length<=60)?.Name.Trim():null;
                    if(here==null)return new LiveEnd("What should I press? Say its name, such as “click Next as soon as it appears”.",false);
                    if(ReactRules.Never(here,Desktop.LastingEffect))return new LiveEnd($"“{here}” is under your mouse, and that needs your own click.",false);
                    ask=ask with{Name=here};
                }
                // Before the first look, and not only beside it.
                for(int i=0;;i++){
                    if(eyes.Private() is {} why)return new LiveEnd(why.Replace(", so I stopped."," now, so I didn’t start."),false);
                    if(eyes.Cleared())break;
                    if(i>=5)return new LiveEnd("I can’t read this page right now, so I didn’t start.",false);
                    token.WaitHandle.WaitOne(300);token.ThrowIfCancellationRequested();
                }
                using var hand=ask.Kind==ReactKind.Find?Desktop.GlideHand(target,new("scroll",ask.Way,"",1),token):null;
                var loop=new LiveLoop(LivePlan.For(ask),eyes,new NoSound(),null,mouse,name=>ReactRules.Never(name,Desktop.LastingEffect),
                    hold:MaybeStopping,keys:Desktop.LiveKeys(),lastInput:Desktop.LastInputAt){Hand=hand,Lasting=name=>ReactRules.Other(name,Desktop.LastingEffect),Doubt=ask.Kind==ReactKind.Click?eyes.Doubt:null};
                await Dispatcher.InvokeAsync(()=>{State(2,"Watching · Esc stops me");Thread(q,ask.Promise);sign.Present(target,ask.Sign);});
                // No sign, no watching.
                if(!sign.InSight)return new LiveEnd("I can’t show the sign that says I’m watching, so I didn’t start.",false);
                watching=loop;idle.RequireUnchanged();
                return await loop.Run(token);
            },CancellationToken.None);
            token.ThrowIfCancellationRequested();
            trace("quick reaction ended");
            if(end.Takeover is {} taken)throw new InputTakeoverException(end.Text,taken.Cause);
            return end.Text;
        }catch(Exception e) when(e is COMException or System.Windows.Automation.ElementNotAvailableException){
            trace("quick reaction "+e.GetType().Name);return "The window changed, so I stopped.";
        }finally{liveModeRuns=false;watching=null;}
    }
}
