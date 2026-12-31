using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DrewOrbit;

public static partial class Desktop{
    internal static readonly TypingHold Typing=new();
    internal static uint LastInputAt(){
        var sample=new LastInput{Size=(uint)Marshal.SizeOf<LastInput>()};
        return GetLastInputInfo(ref sample)?sample.Time:throw new InputTakeoverException("I couldn’t check for a takeover. I stopped.");
    }
    internal static IntPtr Front()=>GetForegroundWindow();
    internal static bool PointerOver(IntPtr window)=>GetCursorPos(out var p) && GetAncestor(WindowFromPoint(p),2)==window;
    [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int count,[Out] IntPtr[]? list);
    [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code,uint kind,IntPtr layout);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ToUnicodeEx(uint key,uint scan,byte[] state,[Out] char[] text,int size,uint flags,IntPtr layout);
    // AltGr arrives as Ctrl + Alt. A shortcut on a key that writes a letter with
    // AltGr would take that letter away in every app.
    internal static bool WritesWithAltGr(char key){
        int count=GetKeyboardLayoutList(0,null);
        var layouts=new IntPtr[Math.Max(count,0)];
        if(count<=0 || GetKeyboardLayoutList(count,layouts)<=0)return false;
        var state=new byte[256];
        state[0x11]=state[0xA2]=state[0x12]=state[0xA5]=0x80;
        foreach(var layout in layouts){
            uint scan=MapVirtualKeyEx(key,0,layout);
            // 4: leave the keyboard's own state alone. Below zero means an accent key.
            if(ToUnicodeEx(key,scan,state,new char[8],8,4,layout) is var n && n!=0)return true;
        }
        return false;
    }
    [DllImport("user32.dll")] static extern uint GetQueueStatus(uint flags);
    // Keys and mouse buttons that Windows already gave to the calling thread's own windows.
    internal static bool OwnInputUnread()=>GetQueueStatus(0x0005)>>16!=0;
    internal static bool KeyDown(params int[] keys)=>Array.Exists(keys,k=>GetAsyncKeyState(k)<0);
    internal static async Task<bool> ComeBack(IntPtr window){
        if(GetForegroundWindow()!=window && !SetForegroundWindow(window))return false;
        for(int i=0;i<25 && GetForegroundWindow()!=window;i++)await Task.Delay(20);
        return GetForegroundWindow()==window;
    }
}

// The shortcuts, the text box and the timer behind steering a running task.
public partial class Popup{
    const int TypeKeyId=4,MicKeyId=5;
    readonly DispatcherTimer steerTimer=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(40)};
    string stage="",typeCombo="",micCombo="",workingText="";
    bool thinking,returning,reachedBox,wasMini;
    long typeAsked;
    int typeKey,micKey;
    bool boxOpen;
    CancellationTokenSource? typingFor;

    void SetupSteering(){
        if(check || fieldMode)return;
        string Claim(int id,params char[] keys){
            foreach(char key in Steering.FreeKeys(keys,Desktop.WritesWithAltGr))
                if(RegisterHotKey(handle,id,0x4003,key)){if(id==TypeKeyId)typeKey=key;else micKey=key;return "Ctrl + Alt + "+key;}
            return "";
        }
        typeCombo=Claim(TypeKeyId,'I','N','K','B');
        micCombo=Claim(MicKeyId,'M','U','G','V');
        HwndSource.FromHwnd(handle)?.AddHook(SteerMessage);
        steerTimer.Tick+=(_,_)=>WatchTyping();
        Input.PreviewKeyDown+=TypingKey;
        // Enter is already taken by the window itself when it comes here, and still counts as a key for it.
        AddHandler(PreviewKeyDownEvent,new KeyEventHandler((_,e)=>Desktop.Typing.Key(KeyTime(e))),true);
        AddHandler(PreviewKeyUpEvent,new KeyEventHandler((_,e)=>Desktop.Typing.Key(KeyTime(e))),true);
        // The send button and the box may be used with the mouse as well.
        MouseButtonEventHandler clicked=(_,e)=>Desktop.Typing.Key(unchecked((uint)e.Timestamp));
        PreviewMouseDown+=clicked;PreviewMouseUp+=clicked;
        PreviewMouseWheel+=(_,e)=>Desktop.Typing.Key(unchecked((uint)e.Timestamp));
        Closed+=(_,_)=>{steerTimer.Stop();UnregisterHotKey(handle,TypeKeyId);UnregisterHotKey(handle,MicKeyId);};
        var menu=tray?.ContextMenuStrip?.Items;
        if(typeCombo!="")menu?.Insert(0,new System.Windows.Forms.ToolStripMenuItem(typeCombo+" to type during a task"){Enabled=false});
        if(micCombo!="")menu?.Insert(0,new System.Windows.Forms.ToolStripMenuItem(micCombo+" to switch the microphone"){Enabled=false});
    }
    // The time that comes with a key can lie far before the moment that Windows itself keeps for the last input: by as long
    // as nobody touched anything before it. With this window in front, no mouse button down and nothing left to read,
    // the last input is this very key.
    uint KeyTime(KeyEventArgs e){
        uint key=unchecked((uint)e.Timestamp);
        if(!Desktop.Typing.Holding && session==null || Desktop.Front()!=handle || Desktop.KeyDown(1,2,4,5,6) || Desktop.OwnInputUnread())return key;
        try{uint last=Desktop.LastInputAt();return unchecked((int)(last-key))>0?last:key;}
        catch(InputTakeoverException){return key;}
    }
    IntPtr SteerMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled){
        if(message!=0x312 || w!=TypeKeyId && w!=MicKeyId)return IntPtr.Zero;
        handled=true;
        if(modal || !loaded || Options.IsVisible)return IntPtr.Zero;
        if(w==TypeKeyId){AskToType();return IntPtr.Zero;}
        bool own=HoldForMicKey();
        if(Live){if(!MuteMic())Cancel(this,new());}
        else if(!UnmuteMic() && session==null)TaskAction("--talk");
        if(own)_=MicKeyDone();
        return IntPtr.Zero;
    }

    // The microphone's own shortcut is not a key for the program that is being worked in.
    // The task holds still until the keys are up. Any other input still stops it.
    bool HoldForMicKey(){
        if(session==null || mode!=2)return false;
        if(Desktop.Typing.Open){Desktop.Typing.Key(Desktop.LastInputAt());return false;}
        if(!Desktop.Typing.Request(Desktop.Front(),Desktop.LastInputAt()))return false;
        typingFor=null;typeAsked=Now;
        return true;
    }
    async Task MicKeyDone(){
        var hold=Desktop.Typing;var owner=session;
        bool Mine()=>owner!=null && owner==session && hold.Requested && typingFor==null;
        try{
            var release=new ShortcutRelease(micKey);
            for(long limit=Now+2000;Mine() && Desktop.InputHeld() && Now<limit;await Task.Delay(20)){
                if(Desktop.KeyDown(1,2,4,5,6)){Caption(hold.Stop("You used the mouse. I stopped."));return;}
                // The keys before the time, so that a key that comes up in between is explained by the next look.
                var held=Desktop.HeldKeys();var spot=System.Windows.Forms.Cursor.Position;
                if(release.Foreign(held,Desktop.LastInputAt(),spot.X,spot.Y)){Caption(hold.Stop("You pressed something else. I stopped."));return;}
            }
            // The shortcut for typing may follow while Ctrl and Alt are still down. It takes over then.
            if(!Mine())return;
            if(Desktop.InputHeld()){Caption(hold.Stop("A key stayed down, so I stopped."));return;}
            // The keys may have come up since the timer last looked.
            uint at=Desktop.LastInputAt();var cursor=System.Windows.Forms.Cursor.Position;
            hold.Watch(at,cursor.X,cursor.Y,false,false,false,true,true,Now);
            if(!hold.Release(at,cursor.X,cursor.Y) && hold.Holding)Caption(hold.Stop("New input stopped the task."));
        }catch(InputTakeoverException ex){Caption(hold.Stop(ex.Message));}
    }

    // Run calls this for every task. Nothing from an earlier task is kept.
    void SteerableTask(string? text){
        Desktop.Typing.Clear();typingFor=null;thinking=false;workingText=text??"";
        if(!check && !fieldMode)steerTimer.Start();
    }
    void AskToType(){
        // A review waits for an answer anyway and checks the input again after it.
        if(session==null || mode!=2){OpenBox();return;}
        // Pressed again, it closes the box and the task goes on.
        if(Desktop.Typing.Open){_=FinishTyping();return;}
        bool afterMic=Desktop.Typing.Requested && typingFor==null;
        if(!afterMic && !Desktop.Typing.Request(Desktop.Front(),Desktop.LastInputAt()))return;
        typingFor=session;typeAsked=Now;
        Caption("Holding the task so you can type…");
        if(thinking)OpenTyping();
    }
    // A small text box under the bar. The full menu keeps its own place.
    void ShowBox(bool on){
        if(on==boxOpen)return;
        boxOpen=on;
        if(on){
            Controls.Children.Remove(Composer);CardStack.Children.Add(Composer);
            Composer.Height=52;Composer.Margin=new(0,8,4,0);
        }else{
            CardStack.Children.Remove(Composer);Controls.Children.Insert(0,Composer);
            Composer.Height=double.NaN;Composer.Margin=new(0);
        }
        SyncCard();
    }
    void OpenBox(){
        if(modal)return;
        previous=Desktop.Target(previous);
        if(mini)ShowBox(true);
        if(!IsVisible)Show();
        Activate();Input.Focus();
    }
    // Between a check and the click or key it allows, the box must stay closed.
    // A checkpoint, a planning model or a stage without desktop input is safe.
    void OpenTyping(){
        if(!Desktop.Typing.Requested || typingFor!=session)return;
        wasMini=mini;reachedBox=returning=false;
        if(!Desktop.Typing.Begin(System.Windows.Forms.Cursor.Position.X,System.Windows.Forms.Cursor.Position.Y,Desktop.LastInputAt()))return;
        if(mini)ShowBox(true);
        if(!IsVisible)Show();
        Activate();Input.Focus();
        typeAsked=Now;
        Caption("Holding the task · Enter adds what you type · Esc stops");
    }
    void Thinking(bool on){thinking=on;if(on)OpenTyping();}
    void TypingKey(object sender,KeyEventArgs e){
        if(session==null || mode!=2)return;
        var hold=Desktop.Typing;
        // Keys in Popup.cs takes Enter: it sends, or lets the task go on when the box is empty.
        if(e.Key is Key.Enter or Key.Escape or Key.System || hold.Holding)return;
        // The box already had the keyboard, for example right after a typed request.
        uint at=KeyTime(e);
        if(!hold.Request(handle,at))return;
        typingFor=session;hold.Begin(System.Windows.Forms.Cursor.Position.X,System.Windows.Forms.Cursor.Position.Y,at);
        wasMini=returning=false;reachedBox=true;typeAsked=Now;
        Caption("Holding the task · Enter adds what you type · Esc stops");
    }
    void WatchTyping(){
        var hold=Desktop.Typing;
        if(session==null){
            bool asked=hold.Requested;
            hold.Clear();typingFor=null;steerTimer.Stop();
            if(asked)OpenBox();
            return;
        }
        try{
            uint at=Desktop.LastInputAt();
            if(mode==4 && (hold.Requested || hold.Open)){hold.Clear();return;}
            if(!hold.Requested && !hold.Open){hold.Quiet(at,Desktop.InputHeld());return;}
            bool ours=Desktop.Front()==handle;
            reachedBox|=ours;
            // Only stages that send nothing to the desktop may open the box early.
            bool waits=stage is "Thinking" or "Understanding appearance" && Now-typeAsked>1200 || pausedTask!=null;
            var cursor=System.Windows.Forms.Cursor.Position;
            if(hold.Open && !reachedBox && Now-typeAsked>600){
                hold.Stop("I couldn’t open the text box, so I stopped.");
                Caption("I couldn’t open the text box, so I stopped.");return;
            }
            string? stopped=hold.Watch(at,cursor.X,cursor.Y,Desktop.KeyDown(1,2,4,5,6),Desktop.PointerOver(handle),Desktop.KeyDown(16,17,18,typeKey),
                ours || !reachedBox || returning,!waits && !thinking,Now,Desktop.OwnInputUnread());
            if(stopped!=null){Caption(stopped);return;}
            if(hold.Requested && (waits || thinking))OpenTyping();
            // An emptied box that was not opened on purpose lets the task go on.
            else if(hold.Open && !returning && hold.Home==handle && Input.Text.Length==0 && Now-typeAsked>600)_=FinishTyping();
        }catch(InputTakeoverException ex){Caption(hold.Stop(ex.Message));}
    }
    // Wait for the keys to come up, give the app its window back, then go on.
    async Task FinishTyping(){
        var hold=Desktop.Typing;var owner=typingFor;
        if(!hold.Open || returning)return;
        returning=true;
        try{
            for(long limit=Now+2000;Desktop.InputHeld() && Now<limit;)await Task.Delay(20);
            if(!hold.Open || owner!=session)return;
            if(Desktop.InputHeld()){Caption(hold.Stop("A key stayed down, so I stopped."));return;}
            // Let the last key reach this window before it is counted.
            await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            for(long limit=Now+500;Desktop.OwnInputUnread() && Now<limit;)await Task.Delay(20);
            if(!hold.Open || owner!=session)return;
            if(wasMini)ShowBox(false);
            if(hold.Home!=handle && !await Desktop.ComeBack(hold.Home)){
                Caption(hold.Stop("I couldn’t return to the window I was working in, so I stopped."));return;
            }
            if(owner==session && !hold.Release(Desktop.LastInputAt(),System.Windows.Forms.Cursor.Position.X,System.Windows.Forms.Cursor.Position.Y) && hold.Holding)
                Caption(hold.Stop("New input stopped the task."));
        }catch(InputTakeoverException ex){Caption(hold.Stop(ex.Message));}
        finally{returning=false;}
    }
}
