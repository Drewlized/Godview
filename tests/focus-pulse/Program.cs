using System.Drawing;

namespace DrewOrbit;

// No user32 references. The production pulse can call only the recorder below.
sealed class InputTakeoverException:Exception;
public static partial class Desktop{
    static readonly Point home=new(32,17);
    static Point cursor;
    static uint raw,owner,written;
    static int state,calls,passed;
    static nint foreground;
    static bool active,held,standard,busy,readable;
    static Action? during,checkedFront;
    static class Typing{internal static bool Holding;}
    record struct Input(int Vk,int KeyFlags,int Wheel);
    static Input Key(int vk,int flags=0)=>new(vk,flags,0);
    static bool StandardUser(uint pid)=>standard;
    static bool IsIconic(nint h)=>false;
    static uint Check(nint h,bool reading){
        checkedFront?.Invoke();
        return owner==0?throw new InvalidOperationException():owner;
    }
    static bool InteractiveForeground(nint h)=>active;
    static int SHQueryUserNotificationState(out int value){value=state;return state==0?-1:0;}
    static bool OccupiedForeground(nint h,int value)=>busy;
    static bool InputHeld()=>held;
    static uint LastInputAt()=>raw;
    static bool GetCursorPos(out Point p){p=cursor;return readable;}
    static nint GetForegroundWindow()=>foreground;
    static uint SendInput(uint count,Input[] inputs,int size){
        if(size!=40 || count!=inputs.Length || inputs.Any(i=>i.Vk!=0x87 || i.Wheel==0 || i.Wheel!=inputs[0].Wheel))
            throw new Exception("Unexpected key or timestamp");
        if(++calls==1){
            if(count!=2 || inputs[0].KeyFlags!=0 || inputs[1].KeyFlags!=2)throw new Exception("Expected F24 pair");
            if(written>0)raw=unchecked((uint)inputs[0].Wheel);
            during?.Invoke();
            return written;
        }
        if(calls!=2 || count!=1 || inputs[0].KeyFlags!=2 || written!=1)throw new Exception("Unexpected retry");
        return 1;
    }
    static void Reset(){
        raw=unchecked((uint)Environment.TickCount64-900);
        owner=9;foreground=11;cursor=home;state=5;calls=0;written=2;
        active=standard=readable=true;
        Typing.Holding=busy=held=false;
        during=checkedFront=null;focusStamp=null;
    }
    static void Assert(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("PASS "+label);passed++;
    }
    static void Reject(string label,Action alter,int sends=0){
        Reset();alter();
        Assert(!TryFocusPulse(11,default) && calls==sends && focusStamp==null,label);
    }
    static void Main(){
        Reset();uint start=raw;
        Assert(TryFocusPulse(11,default) && calls==1 && start!=raw && CoverFocusPulse(raw,home)==start,"single F24 down/up maps exactly to prior input");
        Assert(CoverFocusPulse(raw+1,home)==raw+1 && CoverFocusPulse(raw-1,home)==raw-1,"adjacent timestamps stay visible");
        Assert(CoverFocusPulse(raw,new(33,17))==raw,"one pixel movement stays visible");
        Reject("elevated foreground",()=>owner=0);
        Reject("elevated caller",()=>standard=false);
        Reject("held key",()=>held=true);
        Reject("typing",()=>Typing.Holding=true);
        Reject("presentation",()=>state=4);
        Reject("game",()=>state=3);
        Reject("unknown notification state",()=>state=0);
        Reject("full screen",()=>busy=true);
        Reject("inactive desktop",()=>active=false);
        Reject("unavailable pointer",()=>readable=false);
        Reject("foreground changed",()=>foreground=12);
        Reject("recent activity",()=>raw=(uint)Environment.TickCount64);
        Reject("input during validation",()=>checkedFront=()=>raw++);
        Reject("owner changed during validation",()=>checkedFront=()=>owner++);
        Reject("blocked send",()=>written=0,1);
        Reject("partial send releases only F24",()=>written=1,2);
        Reject("unverified timestamp",()=>during=()=>raw++,1);
        Reject("cursor moved",()=>during=()=>cursor=new(33,17),1);
        Reject("desktop changed",()=>during=()=>active=false,1);
        Reject("front changed",()=>during=()=>foreground=15,1);
        Reset();
        try{TryFocusPulse(11,new CancellationToken(true));throw new Exception("missed cancellation");}
        catch(OperationCanceledException){Assert(calls==0,"cancellation");}
        Console.WriteLine($"{passed} passed");
    }
}
