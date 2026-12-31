using System;

namespace DrewOrbit;

// Says once that the model made room for another program, and when it must not move.
public partial class Popup
{
    long expectedAt=-60_000;
    // While somebody speaks or types, the AI model gets ready for what they will ask.
    void ExpectRequest(){
        if(check || Now-expectedAt<20_000)return;
        expectedAt=Now;brain.Expect();
    }
    void WatchCard(){
        // Someone is speaking, or an answer started before the end of the sentence.
        brain.Hearing=()=>heard.Length>0 && Now-seenAt<4000 || mode is 1 && !Live;
        brain.Listening=()=>Live && !standby;
        brain.SteppedAside+=()=>Dispatcher.BeginInvoke(()=>{
            if(mode is not (3 or 4))Caption(CardWatch.Notice);
            if(mode==0)UpdateIdle();
        });
        // The words stay on screen, and the answer comes by itself.
        brain.Kept+=seconds=>Dispatcher.BeginInvoke(()=>{if(session!=null)Caption("My AI model is restarting. I’ll answer "+Soon(TimeSpan.FromSeconds(seconds))+".");});
        brain.AskedAt=()=>moment.At(session!=null,heard.Length>0);
        brain.MayShare=(all,token)=>Desktop.MayLeave(Desktop.Target(previous),all,token);
        brain.Front=()=>Desktop.Front() is var front && Desktop.OwnFront()?0:front;
        brain.Rules=()=>OnBattery?[]:[(EngineSlots.Router,Intent.Instructions),(EngineSlots.WindowsRouter,WindowsIntent.Instructions)];
    }
}
