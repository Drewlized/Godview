using System;
using System.Threading;
using System.Windows.Threading;

namespace DrewOrbit;

public static partial class Desktop
{
    internal static short EscapeState()=>GetAsyncKeyState(27);
}
public partial class Popup
{
    DispatcherTimer? escapeReturn;
    // Runs in one piece on the window's thread, so nothing else can change the stop key meanwhile.
    void PressEscape(Action send,CancellationToken token)
    {
        Dispatcher.Invoke(()=>{
            token.ThrowIfCancellationRequested();
            if(!cancelKey){send();return;}
            bool go=true;
            try{go=OwnEscape.Press(()=>{UnregisterHotKey(handle,2);cancelKey=false;},send,TakeEscape,Desktop.EscapeState,System.Threading.Thread.Sleep);}
            finally{if(!cancelKey)KeepTakingEscape();}
            if(!go)Cancel(this,new());
        });
        token.ThrowIfCancellationRequested();
    }
    internal void JobEscape(Action send,CancellationToken token)=>PressEscape(send,token);
    bool TakeEscape()=>cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
    // Another app took the key in that moment. Keep asking for it as long as there is something to stop.
    void KeepTakingEscape()
    {
        Caption("Esc can’t stop me right now. Say or type “stop”.");
        if(escapeReturn==null){
            escapeReturn=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(100)};
            escapeReturn.Tick+=(_,_)=>{if(!Live && session==null || TakeEscape())escapeReturn!.Stop();};
            Closed+=(_,_)=>escapeReturn!.Stop();
        }
        escapeReturn.Start();
    }
}
