using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text.RegularExpressions;
namespace DrewOrbit;
public static partial class Desktop{
    [DllImport("user32.dll",EntryPoint="PostMessageW")]static extern bool RequestClose(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
    internal static string? CloseGoal(string cmd){
        if(CloseRequest.Unclear(cmd))return null;
        var m=Regex.Match(Words(cmd),@"^(?:(?:please|just|now|okay|ok|so|can you|could you|would you|go ahead and|orbit) )*(?:close|exit|shut) (?:out of )?(?:(?:the|this|that|my|current|active|windows) )*(settings(?: app| window)?|it|window|app|this|that|tab|browser tab|folder tab|calculator|paint|notepad|file explorer)(?: down| please| for me| now)?$");
        return !m.Success?null:m.Groups[1].Value;
    }
    // In a tabbed app "close it" means the tab in view, not every other open tab.
    internal static bool ClosesTab(string goal,bool tabbed)=>goal.EndsWith("tab") || tabbed && goal is "it" or "this" or "that";
    [DllImport("user32.dll")] static extern nint GetLastActivePopup(nint hwnd);
    [DllImport("user32.dll",EntryPoint="GetWindow")] static extern nint RelatedWindow(nint hwnd,uint relation);
    internal const string TabAsks="The browser is asking you something first, perhaps about unsaved text. I pressed nothing more. Choose there.";
    /// <summary>
    /// The browser shows a box such as "Leave site?". Asked to close once more, it would close the tab without an answer,
    /// and what the person typed there is gone. A small bubble closes by itself when the window comes forward. Such a box stays.
    /// </summary>
    static bool BrowserAsks(nint h)
    {
        if(RelatedWindow(h,4)!=0 || !IsWindowEnabled(h))return true;
        nint box=GetLastActivePopup(h);
        return box!=h && box!=0 && IsWindowVisible(box);
    }
    // A bubble gets a moment to go away.
    static bool StillAsks(nint h,CancellationToken ct)
    {
        if(!BrowserAsks(h))return false;
        Focus(h);
        bool gone=SpinWait.SpinUntil(()=>ct.IsCancellationRequested || !BrowserAsks(h),300);
        ct.ThrowIfCancellationRequested();
        return !gone;
    }
    internal static bool IsSettings(string proc,string title)=>proc=="systemsettings" || proc=="applicationframehost" && title.Equals("Settings",StringComparison.OrdinalIgnoreCase);
    internal static string CloseRequested(IntPtr target,string goal,CancellationToken ct){
        if(goal.StartsWith("settings")){
            var hits=Windows().Where(w=>{try{return IsSettings(ProcessName(Check(w)),Name(w));}catch{return false;}}).ToArray();
            if(hits.Length!=1)return "I couldn’t identify a single Windows Settings window.";
            target=hits[0];
        }
        if(target==0 || !Candidate(target))return "I couldn’t identify a target window.";
        var pid=Check(target);string proc=ProcessName(pid),title=Name(target);
        bool settings=IsSettings(proc,title);
        bool browser=proc is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi";
        bool explorer=proc=="explorer" && AutomationClass(target)=="CabinetWClass";
        bool match=goal switch{
            "settings" or "settings app" or "settings window"=>settings,
            "file explorer"=>explorer,"calculator"=>proc is "calculatorapp" or "calculator",
            "paint"=>proc=="mspaint","notepad"=>proc=="notepad",
            "browser tab"=>browser,"folder tab"=>explorer,"tab"=>browser || explorer || proc=="notepad",
            _=>settings || explorer || browser || proc is "notepad" or "mspaint" or "calculatorapp" or "calculator" or "microsoft.photos" or "spotify" or "steam" or "vlc"
        };
        if(!match)return "I couldn’t verify that window. I left it open.";
        if(!goal.StartsWith("settings") && Target(target)!=target)return "The active app changed.";
        ct.ThrowIfCancellationRequested();
        if(browser && StillAsks(target,ct))return TabAsks;
        if(ClosesTab(goal,browser || explorer)){
            Focus(target);RequireFocus(target);ct.ThrowIfCancellationRequested();
            if(Name(target)!=title || Check(target)!=pid)return "The tab changed.";
            Send(Key(17,0),Key(87,0),Key(87,2),Key(17,2));
            if(browser){
                bool asks=false;
                SpinWait.SpinUntil(()=>ct.IsCancellationRequested || !IsWindow(target) || (asks=BrowserAsks(target)) || Name(target)!=title,500);
                if(asks && IsWindow(target))return TabAsks;
            }
            return "Requested tab close.";
        }
        if(Check(target)!=pid || Name(target)!=title || !RequestClose(target,0x10,0,0))return "The window changed or blocked closing.";
        bool closed=SpinWait.SpinUntil(()=>ct.IsCancellationRequested || !IsWindowVisible(target) || !Candidate(target),1000);
        ct.ThrowIfCancellationRequested();
        return closed?(settings?"Closed Settings.":"Window closed."):"I requested a normal close. The app may be waiting for you.";
    }
    static string AutomationClass(IntPtr h){var b=new System.Text.StringBuilder(200);GetClassName(h,b,b.Capacity);return b.ToString();}
}
