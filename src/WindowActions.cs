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
        var m=Regex.Match(Words(cmd),@"^(?:(?:please|just|now|okay|ok|so|can you|could you|would you|go ahead and|orbit) )*(?:close|exit|shut) (?:out of )?(?:(?:the|this|that|my|current|active|windows) )*((?:(?:window|pc|computer|system) )*settings?(?: app| window)?|it|window|app|this|that|tab|browser tab|folder tab|calculator|paint|notepad|file explorer)(?: down| please| for me| now)?$");
        if(!m.Success)return null;
        // "Close window settings" and "close the setting" are the same window. "Close the window tab" stays a tab.
        return m.Groups[1].Value.Contains("setting")?"settings":m.Groups[1].Value;
    }
    // In a tabbed app "close it" means the tab in view, not every other open tab.
    internal static bool ClosesTab(string goal,bool tabbed)=>goal.EndsWith("tab") || tabbed && goal is "it" or "this" or "that";
    [DllImport("user32.dll",EntryPoint="GetWindow")] static extern nint RelatedWindow(nint hwnd,uint relation);
    internal const string TabAsks="The browser is asking you something first, perhaps about unsaved text. I pressed nothing more. Choose there.";
    internal const string BubbleInFront="Say close this tab, or choose in the small window.";
    /// <summary>
    /// A question such as "Leave site?" locks the browser window until it is answered. A bubble, such as "wants to know your
    /// location", takes the front and locks nothing, so the page can still be closed.
    /// </summary>
    static bool BrowserAsks(nint h)=>!IsWindowEnabled(BrowserWindow(h));
    // A bubble in front belongs to the browser window behind it.
    static nint BrowserWindow(nint h)
    {
        for(int i=0;i<4 && RelatedWindow(h,4) is var owner && owner!=0;i++){
            GetWindowThreadProcessId(h,out uint own);GetWindowThreadProcessId(owner,out uint pid);
            if(own!=pid || !IsWindowVisible(owner))break;
            h=owner;
        }
        return h;
    }
    internal static bool IsSettings(string proc,string title)=>proc=="systemsettings" || proc=="applicationframehost" && title.Equals("Settings",StringComparison.OrdinalIgnoreCase);
    internal static string CloseRequested(IntPtr target,string goal,CancellationToken ct){
        if(goal.StartsWith("settings")){
            var hits=Windows().Where(w=>{try{return IsSettings(ProcessName(Check(w)),Name(w));}catch{return false;}}).ToArray();
            if(hits.Length!=1)return "I couldn’t identify a single Windows Settings window.";
            target=hits[0];
        }
        if(target==0 || !Candidate(target))return "I couldn’t identify a target window.";
        // In front may be a bubble, or the question itself.
        nint front=target;
        if(Browser(target)){
            target=BrowserWindow(target);
            if(BrowserAsks(target))return TabAsks;
        }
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
        nint active=goal.StartsWith("settings")?target:Target(front);
        if(active!=target && !(browser && BrowserWindow(active)==target))return "The active app changed.";
        // "Close this" may mean the bubble, not the page behind it.
        if(browser && (front!=target || active!=target) && goal is "it" or "this" or "that" or "window")return BubbleInFront;
        ct.ThrowIfCancellationRequested();
        if(browser && BrowserAsks(target))return TabAsks;
        if(ClosesTab(goal,browser || explorer)){
            Focus(target);
            // A bubble gives the front back a moment later.
            if(GetForegroundWindow()!=target)SpinWait.SpinUntil(()=>ct.IsCancellationRequested || GetForegroundWindow()==target,300);
            RequireFocus(target);ct.ThrowIfCancellationRequested();
            string? page=browser?PageId(target):null,tab=browser && page==null?FrontTab(target):null;
            RequireFocus(target);ct.ThrowIfCancellationRequested();
            if(Name(target)!=title || Check(target)!=pid)return "The tab changed.";
            Send(Key(17,0),Key(87,0),Key(87,2),Key(17,2));
            bool asks=false;
            // A page can change its own name, as in "(1) Inbox". The name counts only when the page can't be told apart.
            bool Gone()=>!IsWindow(target) || (page!=null?PageId(target) is {} now && now!=page:Name(target)!=title || tab!=null && FrontTab(target) is {} next && next!=tab);
            bool closed=Until(()=>browser && IsWindow(target) && (asks=BrowserAsks(target)) || Gone(),700,ct);
            return asks && IsWindow(target)?TabAsks:Outcome.TabClosed(closed || Name(target)!=title && PageId(target)==null);
        }
        if(Check(target)!=pid || Name(target)!=title || !RequestClose(target,0x10,0,0))return "The window changed or blocked closing.";
        bool shut=SpinWait.SpinUntil(()=>ct.IsCancellationRequested || !IsWindowVisible(target) || !Candidate(target),1000);
        ct.ThrowIfCancellationRequested();
        return shut?(settings?"Closed Settings.":"Window closed."):"I requested a normal close. The app may be waiting for you.";
    }
    internal static string AutomationClass(IntPtr h){var b=new System.Text.StringBuilder(200);GetClassName(h,b,b.Capacity);return b.ToString();}
}
