using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DrewOrbit;

// With the screen locked or switched off nobody sees anything. Then nothing is drawn and no clock of the window runs.
// Listening, reminders and a running task go on.
public partial class Popup{
    [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(nint window,int all);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(nint window);
    static readonly Guid screenNews=new("6FE69556-704A-47A0-8F24-C28D936FDA47");
    // Windows says when both are over. This is for the case that its word never arrives.
    readonly DispatcherTimer lightCheck=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(5)};
    TaskCompletionSource? lights;
    bool lockedNow,screenOff;
    uint darkInput;
    /// <summary>The screen is locked or off.</summary>
    bool Dark=>lockedNow || screenOff;
    /// <summary>Done when somebody can see the screen again.</summary>
    Task Lights=>lights?.Task??Task.CompletedTask;

    void WatchLight(){
        WTSRegisterSessionNotification(handle,0);
        nint asked=RegisterPowerSettingNotification(handle,screenNews,0);
        var source=HwndSource.FromHwnd(handle);source?.AddHook(LightMessage);
        lightCheck.Tick+=(_,_)=>{
            // While it is locked, Windows doesn't always say "away", but it never tells where the mouse is.
            bool locked=lockedNow && (OrbSight.Away || !DockArea.GetCursorPos(out _)),off=screenOff && Desktop.LastInputAt()==darkInput;
            if(locked!=lockedNow || off!=screenOff)SetLight(locked,off);
        };
        Closed+=(_,_)=>{lightCheck.Stop();source?.RemoveHook(LightMessage);WTSUnRegisterSessionNotification(handle);if(asked!=0)UnregisterPowerSettingNotification(asked);lights?.TrySetResult();};
        PreviewMouseUp+=(_,_)=>DockSoon();
    }
    nint LightMessage(nint window,int message,nint w,nint l,ref bool handled){
        switch(message){
            case 0x2B1 when w is 7 or 8:SetLight(w==7,screenOff);break;       // WM_WTSSESSION_CHANGE: locked, unlocked.
            case 0x218 when w==0x8013 && l!=0 && Marshal.PtrToStructure<Guid>(l)==screenNews:SetLight(lockedNow,Marshal.ReadInt32(l,20)==0);break;
            case 0x7E:PlacesChanged(true);break;                              // The displays changed.
            case 0x1A:PlacesChanged(false);break;                             // Perhaps the room beside the taskbar.
        }
        return 0;
    }
    void SetLight(bool locked,bool off){
        bool before=Dark;lockedNow=locked;
        if(off && !screenOff)darkInput=Desktop.LastInputAt();
        screenOff=off;
        if(Dark==before)return;
        Orb.Unseen=SmallOrb.Unseen=Dark;
        if(Dark){
            lights=new(TaskCreationOptions.RunContinuationsAsynchronously);
            dockPoll.Stop();if(CanSleep)clock.Stop();lightCheck.Start();return;
        }
        lightCheck.Stop();lights?.TrySetResult();lights=null;
        // A hidden window that already gave the AI's memory back has nothing left to do.
        if(IsVisible || brain.Ready){QuickClock();clock.Start();}
        // Displays often go and come back with the light.
        PlacesChanged(false);
    }
    bool CanSleep=>IsVisible && !Live && session==null && mode==0;

    void QuickClock(){if(clock.Interval.TotalMilliseconds>RestPace.Quick)clock.Interval=TimeSpan.FromMilliseconds(RestPace.Quick);}
    void PaceClock(){
        int pace=RestPace.Clock(Live || session!=null || mode!=0 || numberBoard!=null || heard!="" || PanelOpen || ModelsPane.IsVisible,CaptionPill.IsVisible && setupShown==null || Now<quietUntil);
        if(clock.Interval.TotalMilliseconds!=pace)clock.Interval=TimeSpan.FromMilliseconds(pace);
    }

    System.Drawing.Point dockMouse;long dockMoved;int dockDisplays;
    void DockSoon(){
        dockDisplays=0;dockMoved=Now;
        if(Dark || !IsVisible)return;
        dockPoll.Interval=TimeSpan.FromMilliseconds(60);dockPoll.Start();
    }
    void PaceDock(){
        // Not readable while Windows asks for a password. Then nothing follows it either.
        if(DockArea.GetCursorPos(out var at) && at!=dockMouse){dockMouse=at;dockMoved=Now;}
        bool sure=dockDisplays!=0 && dockLast!=null;
        if(dockDisplays==0)dockDisplays=System.Windows.Forms.SystemInformation.MonitorCount;
        // Right after a change it looks again soon, because Windows can still be moving things.
        double pace=!sure || Mouse.Captured!=null?60:RestPace.Dock(dockDisplays,mini,Now-dockMoved);
        if(dockPoll.Interval.TotalMilliseconds!=pace)dockPoll.Interval=TimeSpan.FromMilliseconds(pace);
    }
}

// Windows' own programs stop the blinking of the text cursor after five seconds without input. Windows Presentation
// Foundation goes on for ever, and draws the whole window up to 30 times a second for it. The cursor stays visible.
// It blinks again with the next key, as Windows Presentation Foundation starts it anew whenever it moves.
internal static class CaretRest{
    const BindingFlags any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(5)};
    static bool ready;
    internal static void Setup(){
        if(ready)return;
        ready=true;timer.Tick+=(_,_)=>{timer.Stop();Stop(Keyboard.FocusedElement);};
        foreach(var box in new[]{typeof(TextBoxBase),typeof(PasswordBox)}){
            void On(RoutedEvent what,Delegate then)=>EventManager.RegisterClassHandler(box,what,then,true);
            On(Keyboard.GotKeyboardFocusEvent,new KeyboardFocusChangedEventHandler((_,_)=>Again()));
            On(Keyboard.PreviewKeyDownEvent,new KeyEventHandler((_,_)=>Again()));
            On(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((_,_)=>Again()));
        }
        EventManager.RegisterClassHandler(typeof(TextBoxBase),TextBoxBase.SelectionChangedEvent,new RoutedEventHandler((_,_)=>Again()),true);
    }
    static void Again(){timer.Stop();timer.Start();}
    // Without these inner parts, in another version of .NET, it simply blinks on.
    internal static AnimationClock? Blink(object? box){
        var editor=Get(box,"TextEditor");var caret=Get(Get(editor,"Selection"),"CaretElement");
        return caret?.GetType().GetField("_blinkAnimationClock",any)?.GetValue(caret) as AnimationClock;
    }
    static object? Get(object? from,string name){
        for(var type=from?.GetType();type!=null;type=type.BaseType)
            if(type.GetProperty(name,any|BindingFlags.DeclaredOnly) is {} part)return part.GetValue(from);
        // Some are only there through an interface.
        foreach(var face in from?.GetType().GetInterfaces()??[])if(face.GetProperty(name,any) is {} part)return part.GetValue(from);
        return null;
    }
    static void Stop(object? box){
        try{if(box is TextBoxBase or PasswordBox)Blink(box)?.Controller?.Stop();}
        catch(Exception e) when(e is TargetInvocationException or InvalidOperationException or AmbiguousMatchException){System.Diagnostics.Trace.WriteLine("Text cursor: "+e.GetType().Name);}
    }
}
