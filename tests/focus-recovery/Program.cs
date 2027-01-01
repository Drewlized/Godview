using System.Drawing;
using System.Text;
namespace DrewOrbit;

// No Windows API, processes or physical input. Drive the production lease with fake windows.
enum StopReason{NotInFront,TargetChanged,WindowsRefused,Other}
static class StopReasons{
    internal static StopReason Of(Exception e)=>StopReason.WindowsRefused;
}
sealed class InputTakeoverException(string reason,StopReason cause):Exception(reason){
    internal StopReason Cause=>cause;
}
public static partial class Desktop{
    const string OtherWindow="other",TitleChanged="changed";
    static uint pid,at;
    static nint front;
    static int calls,state,count;
    static Action? onFocus,onMeasure;
    static bool held,minimized,blocked,browser,fullscreen,offscreen;
    static string title="",tab="";
    internal record struct Activity(uint At,nint Window){
        internal void RequireInput(Activity other,bool sent){
            if(other.At!=At || held)throw new InputTakeoverException("input",StopReason.TargetChanged);
        }
    }
    static Activity Measure(){onMeasure?.Invoke();return new(at,front);}
    static uint Check(nint h)=>h==1?pid:throw new Exception("wrong target");
    static int GetWindowText(nint h,StringBuilder b,int size)=>b.Append(title).Length;
    static bool Browser(nint h)=>browser;
    static nint TabPage(nint h)=>h;
    static string CurrentTabKey(nint h,nint page)=>tab;
    static nint GetForegroundWindow()=>front;
    static bool IsIconic(nint h)=>minimized;
    static Rectangle Bounds(nint h)=>new(offscreen?-6000:-900,50,600,400);
    record Monitor(Rectangle Bounds);
    static Monitor[] Monitors()=>[new(new(-1280,0,1280,1024)),new(new(0,0,1920,1080))];
    static int SHQueryUserNotificationState(out int value){value=state;return 0;}
    static bool OccupiedForeground(nint h,int value)=>fullscreen || value is 1 or 3 or 4;
    static void RequireFocus(nint h){if(front!=h)throw new Exception("not in front");}
    static void Focus(nint h){calls++;if(!blocked){front=h;minimized=false;onFocus?.Invoke();}}
    static Action<string>? FocusTrace=>null;
    static bool ActivateForeground(nint h,uint process,Action guard,CancellationToken token,Action<string>? log){
        guard();Focus(h);return front==h;
    }
    static void Assert(bool yes){if(!yes)throw new Exception($"Failed check {count+1}");count++;}
    static void Refuse(Action act){
        try{act();}catch(InputTakeoverException){count++;return;}
        throw new Exception($"Expected refusal at {count+1}");
    }
    static FocusLease Start(bool web=false,CancellationToken ct=default){
        onFocus=onMeasure=null;
        browser=web;pid=42;title="Window";tab="one";calls=0;front=2;state=5;
        held=blocked=minimized=fullscreen=offscreen=false;
        at=unchecked((uint)Environment.TickCount64-1000);
        return new FocusLease(1,ct);
    }
    static void Main(){
        var l=Start();Assert(calls==0 && !l.Ready);Refuse(l.BeforeInput);
        minimized=true;l.BringForward();Assert(calls==1 && l.Ready && !minimized);
        front=2;l.BeforeInput();Assert(calls==2 && front==1);Refuse(l.BeforeInput);
        l=Start();l.BringForward();blocked=true;front=2;Refuse(l.BeforeInput);Refuse(l.BeforeInput);Assert(calls==2);
        l=Start();title="other";l.BringForward();title="song changed";l.BeforeInput();Assert(calls==1);
        l=Start();state=2;l.BringForward();l.BeforeInput();Assert(calls==1);
        l=Start();state=4;Refuse(l.BringForward);Assert(calls==0);
        l=Start();state=1;Refuse(l.BringForward);Assert(calls==0);
        foreach(Action interfere in new Action[]{()=>held=true,()=>at++,()=>pid++,()=>front=0,()=>state=3,()=>fullscreen=true,()=>offscreen=true}){
            l=Start();interfere();Refuse(l.BringForward);Assert(calls==0);
        }
        l=Start();l.BringForward();front=2;at++;Refuse(l.BeforeInput);Assert(calls==1);
        l=Start(true);tab="two";Refuse(l.BringForward);Assert(calls==0);
        l=Start();l.BringForward();state=3;Refuse(l.BeforeInput);
        l=Start(true);l.BringForward();tab="two";Refuse(l.BeforeInput);
        l=Start(true);l.BringForward();title="Next";tab="two";l.RetargetAfterTab();l.BeforeInput();Assert(calls==1);
        l=Start(true);l.BringForward();title="Next";tab="two";held=true;Refuse(l.RetargetAfterTab);
        l=Start();minimized=true;onFocus=()=>{if(calls==1)front=3;};
        l.BringForward();Assert(l.Ready && calls==2 && !minimized);
        front=3;Refuse(l.BeforeInput);Assert(calls==2);
        l=Start();onFocus=()=>front=3;Refuse(l.BringForward);Assert(calls==2);
        l=Start();onFocus=()=>{front=3;at++;};Refuse(l.BringForward);Assert(calls==1);
        l=Start();onFocus=()=>{front=3;fullscreen=true;};Refuse(l.BringForward);Assert(calls==1);
        l=Start();l.BringForward();front=2;fullscreen=true;Refuse(l.BeforeInput);Assert(calls==1);
        Start();at=unchecked((uint)Environment.TickCount64);
        l=new FocusLease(1,default);l.BringForward();Assert(l.Ready && unchecked((uint)Environment.TickCount64-at)>=250);
        Start();at=unchecked((uint)Environment.TickCount64);
        l=new FocusLease(1,default);int reads=0;onMeasure=()=>{if(++reads==2)at++;};
        Refuse(l.BringForward);Assert(calls==0);
        Start();front=0;l=new FocusLease(1,default);l.BringForward();l.BeforeInput();Assert(front==1 && calls==1);
        using var cancel=new CancellationTokenSource();
        l=Start(false,cancel.Token);l.BringForward();front=2;cancel.Cancel();
        try{l.BeforeInput();throw new Exception("missed cancellation");}catch(OperationCanceledException){Assert(calls==1);}
        Console.WriteLine($"{count} checks passed.");
    }
}
