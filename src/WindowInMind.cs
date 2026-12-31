using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

/// <summary>Which visible window a person means when none is in front: after one was closed, or while a card of GODVIEW's own
/// has the front. Pure, so a test can hand in made-up screens.</summary>
internal static class WindowInMind
{
    /// <param name="Screen">Which monitor most of the window is on. 0 is not known.</param>
    /// <param name="Whole">The size of that monitor.</param>
    internal sealed record Seen(nint Handle,nint Screen,System.Drawing.Rectangle Area,System.Drawing.Rectangle Whole,bool Min=false,bool Helper=false);
    static bool Big(Seen w)=>w.Area.Width>=240 && w.Area.Height>=160;
    // A small player or a note that floats over everything is seldom what is meant while a real window is there too.
    static bool Large(Seen w)=>w.Whole.Width<=0 || (long)w.Area.Width*w.Area.Height*12>=(long)w.Whole.Width*w.Whole.Height;
    /// <summary>0 when nothing is visible.</summary>
    /// <param name="topFirst">All windows, the one used last first. Windows itself lists them in that order.</param>
    internal static nint Choose(IReadOnlyList<Seen> topFirst,nint mouseScreen,nint closedScreen)
    {
        var fit=topFirst.Where(w=>!w.Min && !w.Helper && Big(w)).ToArray();
        nint On(nint screen){
            if(screen==0)return 0;
            var here=fit.Where(w=>w.Screen==screen).ToArray();
            return (here.FirstOrDefault(Large)??here.FirstOrDefault())?.Handle??0;
        }
        if(On(mouseScreen) is var near && near!=0)return near;
        if(On(closedScreen) is var old && old!=0)return old;
        return (fit.FirstOrDefault(Large)??fit.FirstOrDefault())?.Handle??0;
    }
    // What closes, sends, deletes, buys or types goes to a window the person chose. Everything else, such as reading and
    // scrolling, does no harm in the wrong one.
    static readonly Regex lasting=new(@"^(?:(?:please|just|now|okay|ok|and|then|can you|could you) )*(?:close|quit|exit|delete|remove|erase|discard|empty|clear|send|submit|post|publish|share|upload|reply|buy|order|pay|check ?out|purchase|save|sign (?:in|out)|log ?(?:in|out))(?: (?:it|this|that|them|everything|all|now|here|the|my|these|those)\b.*)?$",RegexOptions.IgnoreCase);
    static readonly Regex harmlessKey=new(@"^(?:page ?(?:up|down)|home|end|up|down|left|right|arrow.*|esc|escape|f5|f11|tab)$",RegexOptions.IgnoreCase);
    /// <summary>May not go to a window that nobody chose without a question. False when the words name the window or its screen.</summary>
    internal static bool NeedsChoice(string q)
    {
        string cmd=Actions.CommandText(q).TrimEnd('.','!','?').ToLowerInvariant();
        if(Desktop.NamesScreen(q) || Intent.IsDiscussion(q))return false;
        if(Desktop.CloseGoal(cmd) is {} goal)return goal is "it" or "this" or "that" or "window" or "app" || goal.EndsWith("tab");
        if(Desktop.NamedWindowGoal(q)!=null || AppWindows.Programs.Keys.Any(app=>Regex.IsMatch(cmd,@"\bin (?:my |the )?"+Regex.Escape(app)+@"\b")))return false;
        if(TypeRequest.Read(q)!=null || Desktop.Dictated(q)!=null)return true;
        if(KeyRequest.Read(q)?.Key is {} key)return key.Ctrl || !harmlessKey.IsMatch(key.Name);
        if(Desktop.DirectLabel(q) is {Length:>0} label)return Desktop.LastingEffect(label);
        return lasting.IsMatch(cmd);
    }
}

public static partial class Desktop
{
    static nint lastFront;  // The person's window that had the front last. The live view looks several times a second.
    static nint lastScreen; // Where the window in front was last. After it closes, that is where the person still looks.
    static nint guessed;    // Chosen by WindowInMind, and not in front yet.
    [DllImport("user32.dll",EntryPoint="MonitorFromWindow")] static extern nint ScreenUnder(nint h,uint flags);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int LookStyle(nint h,int index);
    // For tools, for windows that never take the keyboard, and for those that the mouse goes through.
    const int NoWindowOfWork=0x80|0x08000000|0x20;
    /// <summary>The window in front, or the visible one that a person means when there is none. A window of GODVIEW's own is never the one.</summary>
    internal static nint TargetOrSeen(nint before)
    {
        var h=GetForegroundWindow();
        if(Candidate(h)){lastFront=h;lastScreen=ScreenUnder(h,2);guessed=0;return h;}
        // A card of GODVIEW's own has the front, or the desktop was clicked. "Before" can be older than the last window: a
        // settings page may have opened since. When that last one was closed, the older one isn't meant either.
        if(lastFront!=0)before=lastFront;
        if(Candidate(before) && !IsIconic(before)){if(before!=guessed)guessed=0;return before;}
        var screens=Monitors();
        var seen=Windows().Select(w=>{
            var area=Bounds(w);nint on=ScreenUnder(w,2);
            string device=System.Windows.Forms.Screen.FromHandle(w).DeviceName;
            return new WindowInMind.Seen(w,on,area,screens.FirstOrDefault(m=>m.Device==device)?.Bounds??default,IsIconic(w),(LookStyle(w,-20)&NoWindowOfWork)!=0);
        }).ToArray();
        nint mouse=GetCursorPos(out var p)?MonitorOf(p):0;
        guessed=WindowInMind.Choose(seen,mouse,lastScreen);
        return guessed!=0?guessed:Candidate(before)?before:0;
    }
    static nint MonitorOf(System.Drawing.Point p)=>System.Windows.Forms.Screen.FromPoint(p) is {} s?ScreenAtPoint(new System.Drawing.Point(s.Bounds.X+s.Bounds.Width/2,s.Bounds.Y+s.Bounds.Height/2),2):0;
    [DllImport("user32.dll",EntryPoint="MonitorFromPoint")] static extern nint ScreenAtPoint(System.Drawing.Point p,uint flags);
    /// <summary>Nobody clicked this window. It was only the best one in view.</summary>
    internal static bool IsGuess(nint h)=>h!=0 && h==guessed && GetForegroundWindow()!=h;
    /// <summary>"Chrome on your left screen", for the question which window is meant.</summary>
    internal static string GuessName(nint h)=>ReadWindow(h) is {} f?f.App+(f.Screens>1 && Monitors().FirstOrDefault(m=>m.Number==f.Screen) is {} m?" on "+(ScreenName(m.Bounds) is var name && name.EndsWith("screen")?"your "+name:name):""):"the window in view";
}

public partial class Popup
{
    // A card or the bar of GODVIEW's own has the front, or nothing has. The person's window gets it back, so that the next
    // step doesn't stop with "another app in front".
    void GiveBackFront(nint target){
        if(target==0 || check || boxOpen && Input.Text.Trim().Length>0)return;
        if(Desktop.OwnFront() || Desktop.IsGuess(target))Desktop.ReturnTo(target);
    }
    /// <summary>No window was chosen, and this request closes, sends, deletes, buys or types. One question names the window first.</summary>
    string? WhichWindowFirst(string q,nint target)
    {
        if(target==0 || !WindowInMind.NeedsChoice(q))return null;
        string question="No window is selected. Do you mean "+Desktop.GuessName(target)+"?";
        bool harmless=SpokenYes.ClosesWindow(Actions.CommandText(q).TrimEnd('.','!','?').ToLowerInvariant());
        Ask(new(null,target,null,false,Each:new(question,token=>{
            if(!Desktop.Viewable(target))return System.Threading.Tasks.Task.FromResult("That window isn’t there anymore. Nothing was changed.");
            previous=target;Desktop.ReturnTo(target);if(harmless)agreedTo=(q,Now); // The window was just confirmed.
            return System.Threading.Tasks.Task.FromResult(AfterThisTurn(q,token));
        },Harmless:harmless)),45);
        return question;
    }
}
