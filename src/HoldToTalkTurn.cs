using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DrewOrbit;

// Hold Ctrl+Alt+H, speak, release to send. The app being used keeps focus.
public partial class Popup{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    const int HoldKeyId=3;
    readonly HoldToTalk hold=new();
    readonly DispatcherTimer holdTimer=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(25)};
    int holdKey;
    CancellationTokenSource? holdTurn;
    CancellationToken holdToken;

    void SetupHoldToTalk(){
        if(check || fieldMode)return;
        // MOD_NOREPEAT keeps one press from arriving as many.
        string label="";
        foreach(var key in Edition.HoldKeys)
            if(RegisterHotKey(handle,HoldKeyId,0x4003,(uint)key.Code)){holdKey=key.Code;label=key.Label;break;}
        if(holdKey==0)return;
        HwndSource.FromHwnd(handle)?.AddHook(HoldMessage);
        holdTimer.Tick+=(_,_)=>PollHold();
        Closed+=(_,_)=>{holdTimer.Stop();voice.Held=false;UnregisterHotKey(handle,HoldKeyId);};
        tray?.ContextMenuStrip?.Items.Insert(0,new System.Windows.Forms.ToolStripMenuItem($"Hold Ctrl + Alt + {label} to talk"){Enabled=false});
    }

    IntPtr HoldMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled){
        if(message!=0x312 || w!=HoldKeyId)return IntPtr.Zero;
        handled=true;
        if(!loaded)return IntPtr.Zero;
        if(modal){Caption("Close the open GODVIEW window first.");return IntPtr.Zero;}
        // Never replace running work or an open live microphone.
        if(Live){Caption("Live voice is already listening.");return IntPtr.Zero;}
        if(session!=null){Caption("Finish or stop the current task first.");return IntPtr.Zero;}
        if(MissingSpeech()){OfferMissingSpeech();return IntPtr.Zero;}
        if(!hold.Press(Now))return IntPtr.Zero;
        if(!IsVisible){
            bool activate=ShowActivated;
            try{ShowActivated=false;Show();}finally{ShowActivated=activate;}
            MenuArrives(OpeningScore.MenuMoment.Show,true); // Silent: the microphone opens now.
        }
        voice.Held=true;
        Run(null);
        holdTurn=session;holdToken=session?.Token??default;
        if(session!=null && mode==1)Caption("Listening · release to send");
        holdTimer.Start();
        return IntPtr.Zero;
    }

    void PollHold(){
        bool down=GetAsyncKeyState(0x11)<0 && GetAsyncKeyState(0x12)<0 && GetAsyncKeyState(holdKey)<0;
        bool mine=holdTurn!=null && session==holdTurn;
        var action=hold.Poll(Now,down,mine && mode==1);
        if(hold.Active)return;
        holdTimer.Stop();voice.Held=false;
        // Release before this capture has started must close it, not leave it listening.
        // Ending without a release, for example at the length limit, closes it as well.
        if(mine && (action==HoldAction.Discard || !voice.FinishFor(holdToken) && action==HoldAction.Send))Cancel(this,new());
        holdTurn=null;holdToken=default;
    }
}
