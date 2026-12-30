using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Check decides whether a window may be used. This only explains a refusal it already made.
public static partial class Desktop
{
    internal enum Refusal { Changed, None, Closed, Hidden, Minimized, Elsewhere, Shell, Own, Part, Administrator, Uninspected, Waiting, Frozen }

    internal static string Explain(Refusal reason)=>reason switch
    {
        Refusal.None=>"No app window is selected. Click the window you want, then ask again.",
        Refusal.Closed=>"That window has closed. Open it, then ask again.",
        Refusal.Hidden=>"That window is hidden. Bring it back on screen, then ask again.",
        Refusal.Minimized=>"That window is minimized. Restore it, then ask again.",
        Refusal.Elsewhere=>"Windows isn’t showing that window here. It may be on another desktop. Switch to it, then ask again.",
        Refusal.Shell=>"That’s the desktop or taskbar. Click the app window you want, then ask again.",
        Refusal.Own=>"That’s my own window. Click the app window you want, then ask again.",
        Refusal.Part=>"That’s only part of a window. Click the app window you want, then ask again.",
        Refusal.Administrator=>"That app is running as administrator, so I can’t control it. Do this step yourself, or reopen the app normally.",
        Refusal.Uninspected=>"Windows won’t let me check that app, so I can’t control it. Please do this step yourself.",
        Refusal.Waiting=>"That window isn’t accepting input. A dialog may be waiting for you. Answer it, then ask again.",
        Refusal.Frozen=>"That app isn’t responding. Wait for it to recover or restart it, then ask again.",
        _=>"That window just changed. Please ask again."
    };

    static InvalidOperationException Refused(IntPtr h){
        var reason=Reason(h);
        return Error(WhyRefused(h,reason),CauseOf(reason));
    }
    internal static StopReason CauseOf(Refusal reason)=>reason switch
    {
        Refusal.Administrator=>StopReason.Administrator,
        Refusal.Uninspected=>StopReason.Protected,
        Refusal.Waiting or Refusal.Frozen=>StopReason.AppBusy,
        Refusal.Changed or Refusal.Closed=>StopReason.TargetChanged,
        _=>StopReason.NotInFront
    };

    static string WhyRefused(IntPtr h)=>WhyRefused(h,Reason(h));
    static string WhyRefused(IntPtr h,Refusal reason)
    {
        return reason==Refusal.Waiting && DialogTitle(h) is {} title?$"“{title}” is waiting for you. Answer it, then ask again.":Explain(reason);
    }

    // The dialog in front of a window that takes no input. Null when Windows names none.
    static string? DialogTitle(IntPtr h)
    {
        var dialog=GetWindow(h,6);
        if(dialog==IntPtr.Zero || dialog==h)dialog=GetLastActivePopup(h);
        if(dialog==IntPtr.Zero || dialog==h || !IsWindowVisible(dialog) || !IsWindowEnabled(dialog))return null;
        GetWindowThreadProcessId(h,out uint pid);
        GetWindowThreadProcessId(dialog,out uint owner);
        if(pid==0 || owner!=pid)return null;
        var text=new StringBuilder(200);
        GetWindowText(dialog,text,text.Capacity);
        string title=Regex.Replace(text.ToString(),@"[\p{C}\s]+"," ").Trim();
        return title.Length==0?null:title.Length>60?title[..59].TrimEnd()+"…":title;
    }

    // The cause that must be fixed first comes first. Closing a dialog does not help with an administrator app.
    static Refusal Reason(IntPtr h)
    {
        if(h==IntPtr.Zero)return Refusal.None;
        if(!IsWindow(h))return Refusal.Closed;
        GetWindowThreadProcessId(h,out uint pid);
        if(pid==Environment.ProcessId)return Refusal.Own;
        var name=new StringBuilder(200);
        GetClassName(h,name,name.Capacity);
        if(h==GetShellWindow() || name.ToString() is "WorkerW" or "Progman" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return Refusal.Shell;
        if(!IsWindowVisible(h))return Refusal.Hidden;
        if(h!=GetAncestor(h,2) || name.ToString()=="tooltips_class32")return Refusal.Part;
        if(DwmGetWindowAttribute(h,14,out int cloaked,4)==0 && cloaked!=0)return IsIconic(h)?Refusal.Minimized:Refusal.Elsewhere;
        if(Protection(pid) is {} guarded)return guarded;
        if(!IsWindowEnabled(h))return Refusal.Waiting;
        return IsHungAppWindow(h)?Refusal.Frozen:Refusal.Changed;
    }

    // Null means a standard program. Windows refusing to answer is not evidence of administrator rights.
    static Refusal? Protection(uint pid)
    {
        var handle=OpenProcess(0x1000,false,pid);
        if(handle==IntPtr.Zero)return Refusal.Uninspected;
        try
        {
            if(!OpenProcessToken(handle,8,out var token))return Refusal.Uninspected;
            try{return !GetTokenInformation(token,20,out int elevated,4,out _)?Refusal.Uninspected:elevated!=0?Refusal.Administrator:null;}
            finally{CloseHandle(token);}
        }
        finally{CloseHandle(handle);}
    }

    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint which);
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
}
