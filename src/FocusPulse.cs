using System;
using System.Drawing;
using System.Threading;

namespace DrewOrbit;

public static partial class Desktop{
    sealed record PulseStamp(uint Sent,uint Prior,Point Cursor,long At);
    static volatile PulseStamp? focusStamp;
    static int pulsing;
    // Match only this exact input sample. Never excuse a range of times, a
    // different pointer position, or a repeated timestamp after tick rollover.
    static uint CoverFocusPulse(uint at,Point cursor)=>
        focusStamp is {} pulse && pulse.Sent==at && pulse.Cursor==cursor &&
        Environment.TickCount64-pulse.At<TimeSpan.FromDays(1).TotalMilliseconds?pulse.Prior:at;

    internal static bool TryFocusPulse(nint front,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(front==0 || Interlocked.CompareExchange(ref pulsing,1,0)!=0)return false;
        try{
            if(GetForegroundWindow()!=front || Typing.Holding || InputHeld() ||
               !GetCursorPos(out var cursor) || !StandardUser((uint)Environment.ProcessId))return false;
            uint prior=LastInputAt();
            long now=Environment.TickCount64;
            if(unchecked((uint)now-prior)<250)return false;
            uint owner=Check(front,true);
            bool Safe(uint expected)=>owner!=0 && Check(front,true)==owner && !IsIconic(front) &&
                InteractiveForeground(front) && SHQueryUserNotificationState(out int state)==0 &&
                state is 1 or 2 or 5 && !OccupiedForeground(front,state) && !Typing.Holding &&
                !InputHeld() && GetCursorPos(out var point) && point==cursor &&
                GetForegroundWindow()==front && LastInputAt()==expected;
            // Pick a distinct timestamp inside the already observed quiet period.
            // A fresh hardware event cannot have this time. KEYBDINPUT.time and
            // MOUSEINPUT.mouseData share offset 16 in the existing INPUT union.
            uint stamp=unchecked((uint)now-100);
            if(stamp==0 || !Safe(prior))return false;
            var down=Key(0x87);
            var up=Key(0x87,2);
            down.Wheel=up.Wheel=unchecked((int)stamp);
            var pair=new[]{down,up};
            var release=new[]{up};
            var marker=new PulseStamp(stamp,CoverFocusPulse(prior,cursor),cursor,now);
            token.ThrowIfCancellationRequested();
            if(!Safe(prior) || token.IsCancellationRequested)return false;
            uint count=SendInput(2,pair,40);
            if(count==1)SendInput(1,release,40);
            if(count!=2)return false;
            token.ThrowIfCancellationRequested();
            if(!Safe(stamp))return false;
            focusStamp=marker;
            return true;
        }catch(Exception ex)when(ex is InvalidOperationException or InputTakeoverException){return false;}
        finally{Volatile.Write(ref pulsing,0);}
    }
}
