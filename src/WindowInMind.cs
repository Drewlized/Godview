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
    // Only these go on in a window that nobody chose: reading, scrolling, zooming, playing, moving the window itself, going back,
    // and what is not about a window at all. A request that isn't listed asks first, so a new way to change something can't slip through.
    const string Lead=@"^(?:(?:please|just|now|okay|ok|and|then|so|also|hey|godview|orbit|can you|could you|would you|will you|go ahead and|i want you to|i need you to|i want to|i'd like to|let's|let me) )*";
    const string Window=@"(?:it|this|that|them|everything|all|(?:(?:the|this|that|my|all|every|other|current|these|those) )*(?:windows?|apps?|programs?|one|browser|page|video|player|screen))";
    static readonly Regex light=new(Lead+@"(?:"+
        @"(?:read|look|see|check(?! ?out\b)|find|search|tell|explain|summari[sz]e|sum up|describe|translate|define|count|compare|calculate|show|watch|point|hover|zoom|scroll|page|jump|refresh|reload|play|pause|unpause|resume(?! (?:the |this |my )?(?:record|upload|stream|shar|install))|rewind|fast forward|loop|shuffle|slow|speed up|exit full ?screen|change (?:my |the )?default|skip|mute|unmute|stop(?! (?:the |this |my |all )?(?:record|upload|stream|shar|broadcast|call|job|script|server|install))|wait|repeat|say|listen|help|remind|remember|wake|time|start|open|launch|run|google|guide|teach|walk me|give me|get me|what|which|who|where|when|why|how|is|are|was|do|does|did|has|have|any|next|previous|back|forward|undo|copy|select|highlight|louder|quieter|volume|brightness|screenshot|snip|capture)\b"+
        @"|(?:take|make) (?:a|another|me a) (?:screenshot|screen shot|picture|photo|snip|timer|reminder|alarm)\b|go (?!live\b|through with\b)|(?:switch|change|swap|bring|get) (?:me )?(?:back |over )?(?:to|up|between)\b|bring (?:back )?"+Window+@"\b|focus\b"+
        @"|(?:minimi[sz]e|maximi[sz]e|restore|hide|snap|tile|cascade|center|stack|swap)\b|(?:move|put|drag|throw|send|push|resize|shrink|dock) "+Window+@"(?: (?:over|back|up|down|left|right|away|aside|around|here|there|side by side|next to .+|(?:(?:on|to|onto|over to|in) )?(?:the |my |a )?(?:\w+ )?(?:left|right|top|bottom|middle|center|corner|side|half|third|screen|monitor|display|desktop \w+|next desktop|taskbar|background|front|back)\b.*))*$"+
        @"|(?:make|turn|set|put|bring|keep) "+Window+@" (?:a (?:bit|little) )?(?:bigger|smaller|larger|wider|narrower|taller|full ?screen|louder|quieter|softer|brighter|darker|up|down|on top|half|windowed|faster|slower)\b.*"+
        @"|(?:turn|switch|set|change|lower|raise|increase|decrease|crank|dim|brighten|adjust|enable|disable|start|cancel|add|make)(?: (?:on|off|up|down))? (?:(?:the|my|a|an|some|another|new|system|pc|computer|windows|\d+|\w+ (?:minute|second|hour)) )*(?:volume|sound|music|audio|brightness|screen|display|night ?light|dark mode|light mode|theme|wallpaper|wi-?fi|bluetooth|airplane mode|do not disturb|focus|timers?|alarms?|reminders?|stopwatch|countdown|microphone|mic|speakers?|headphones|captions|subtitles|magnifier|narrator|keyboard|mouse|pointer|cursor|taskbar|resolution|refresh rate|power mode|battery saver|voice|glow|bar|speed|playback speed|quality)\b.*"+
        @")",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // These change something for good, whatever stands behind them, also where the sentence could be talk or a light one: "play it and post it".
    static readonly Regex lasting=new(Lead+@"(?:close|quit|exit(?! full)|delete|remove|erase|discard|empty|clear|wipe|trash|send|submit|post|publish|share|upload|reply|respond|answer (?:it|him|her|them|with|the call)|forward (?:it|this|that|the|to)\b.+|comment|tweet|buy|order|pay|check ?out|purchase|subscribe|unsubscribe|book|save|sign (?:me |us )?(?:in|out|up)|log ?(?:me |us )?(?:in|out)|accept|decline|reject|approve|agree|confirm|allow|block|unblock|report|follow|unfollow|install|uninstall|update|rename|name (?:it|this|that|the)|replace|overwrite|fill|write|type|enter|insert|paste|cut|format|merge|move .*\b(?:trash|bin|folder|documents|downloads|archive|spam|desktop)|call|join|leave|hang up|end|(?:get|have) .+ (?:deleted|removed|erased|cleared|cancell?ed|sent|posted|published|shared|paid|bought|ordered|booked|closed|installed|renamed|replaced|submitted|signed))(?! ?(?:date|time|of)\b)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Settings of the PC are light already. Any other switch or value belongs to the window.
    static readonly Regex changes=new(Lead+@"(?:turn (?:on|off)|switch (?:on|off)|enable|disable|activate|deactivate|set|change|raise|lower|increase|decrease|stop|resume) \w",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // "Open Notepad and type hello" and "go to gmail and write to Sam" bring their own window.
    static readonly Regex brings=new(Lead+@"(?:open|launch|start|switch to|go to|bring up|run) (?!(?:the|this|that|it|them|my|there|here|back)\b)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex harmlessKey=new(@"^(?:page ?(?:up|down)|home|end|up|down|left|right|arrow.*|esc|escape|f5|f11|tab|ctrl\+(?:a|c|f|home|end|plus|minus|0))$",RegexOptions.IgnoreCase);
    /// <summary>May not go to a window that nobody chose without a question. False when the words name the window or its screen.</summary>
    internal static bool NeedsChoice(string q)
    {
        string cmd=Actions.CommandText(q).TrimEnd('.','!','?').ToLowerInvariant();
        if(Desktop.NamesScreen(q) || Intent.IsDiscussion(q))return false;
        if(Desktop.CloseGoal(cmd) is {} goal)return goal is "it" or "this" or "that" or "window" or "app" || goal.EndsWith("tab");
        if(Desktop.NamedWindowGoal(q)!=null || AppWindows.Programs.Keys.Any(app=>Regex.IsMatch(cmd,@"\bin (?:my |the )?"+Regex.Escape(app)+@"\b")))return false;
        if(TypeRequest.Read(q)!=null || Desktop.Dictated(q)!=null)return true;
        if(KeyRequest.Read(q)?.Key is {} key)return !harmlessKey.IsMatch(key.Name);
        if(Desktop.DirectLabel(q) is {Length:>0} label)return Desktop.LastingEffect(label);
        var parts=Regex.Split(cmd,@"(?:,|;|\band\b|\bthen\b|\s)*(?:,|;|\band\b|\bthen\b)\s*").Where(p=>p.Length>0).ToArray();
        if(parts.Length==0 || brings.IsMatch(parts[0]))return false;
        if(parts.Any(p=>lasting.IsMatch(p)))return Asked.Of(q) is not (Asked.Kind.Told or Asked.Kind.Question);
        if(light.IsMatch(parts[0]))return false;
        var kind=Asked.Of(q);
        return kind==Asked.Kind.Order || changes.IsMatch(parts[0]) && kind==Asked.Kind.Open;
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
            previous=target;Desktop.ReturnTo(target);if(harmless)agreedTo=(q,Now,false); // The window was just confirmed.
            return System.Threading.Tasks.Task.FromResult(AfterThisTurn(q,token));
        },Harmless:harmless,Closes:harmless?Desktop.ReadWindow(target)?.Program??"":null)),45);
        return question;
    }
}
