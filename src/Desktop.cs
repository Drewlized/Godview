using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// Desktop actions are validated against an inspected window before input.
public static partial class Desktop
{
    sealed record Item(AutomationElement Element, string Kind, string Label, System.Windows.Rect Rect)
    {
        public string Full {get;init;}=""; // Longer display excerpt when Label is cut short.
        // Keep the UIA value local. A display excerpt cannot identify a control at dispatch.
        public string? ObservedName {get;init;}
        public bool Cell {get;init;}
        public bool Selectable {get;init;}
        public BorrowedName.From Source {get;init;} // Where the label comes from when the control has no name of its own (BorrowedName.cs).
        public string Caption {get;set;}=""; // Visible text used when the element's own name is not it.
    }
    sealed record View(IntPtr Window, uint Pid, string Title, Rectangle Bounds, uint Dpi, Monitor[] Layout, List<Item> Items)
    {
        public List<Item> Captions=new();
        public PageMark? Page; // The website the controls came from.
        public int InPage; // So many of the first Items stand in the website, the rest belong to the browser.
        public bool DialogVisible;
        public bool Cut; // Time or the count ran out before the whole window was read.
        public int DialogProbes;
        public Item? Reference;
        public (Item Link,string Url)? BoundLink;
        public Point? PointedAt;
        public Item[] RankedPeers=Array.Empty<Item>();
        public Item[] TwinItems=Array.Empty<Item>();
        public System.Windows.Rect[] TwinBounds=Array.Empty<System.Windows.Rect>();
        // Named controls that exist but are turned off or scrolled out of view.
        public List<(string Label,bool Off)> Unusable=new();
        public Item? Named;
        public string? NamedGoal;
        // For a press without a question (PlainNames.cs): a password field was seen, the look reached
        // every part of the window, and the names of its groups, panes, toolbars and pictures.
        public bool Secret,Whole;
        public bool Unnamed; // More controls without a name than were looked at: a second one with the same name can be among them.
        public List<(string Name,System.Windows.Rect Rect)> Frames=new();public List<string> Below=new(); // Below: words that are scrolled out of view.
        public AutomationElement? ApprovedField;
        public string? DraftLabel;
        public object? DraftOwner;
        public string? ApprovedSearch;
        // The numbers of the buttons in the title bar and, beside a website, of the browser's own controls, such as Reload.
        public HashSet<int> WindowOwn=new();
    }
    static Monitor[] Monitors() => System.Windows.Forms.Screen.AllScreens
        .OrderBy(s=>int.TryParse(Regex.Match(s.DeviceName,@"\d+$").Value,out var n)?n:int.MaxValue)
        .ThenBy(s=>s.DeviceName,StringComparer.Ordinal)
        .Select((s,i)=>new Monitor(i+1,s.DeviceName,s.Bounds,s.Primary)).ToArray();
    static long Overlap(Rectangle a,Rectangle b)
    {
        var r=Rectangle.Intersect(a,b);
        return (long)r.Width*r.Height;
    }
    internal static Monitor? Dominant(Monitor[] screens,Rectangle bounds)
        => screens.Where(s=>Overlap(s.Bounds,bounds)>0).MaxBy(s=>Overlap(s.Bounds,bounds));
    internal static string Label(Monitor[] screens,Rectangle bounds)
    {
        var primary=Dominant(screens,bounds);
        if(primary==null)return "Off screen";
        // Ignore a maximized window's invisible resize borders on its neighbour.
        var ids=screens.Where(s=>{
            var r=Rectangle.Intersect(s.Bounds,bounds);
            return s==primary || (r.Width>16 && r.Height>16);
        }).Select(s=>s.Number).ToArray();
        return ids.Length>1?"Displays "+string.Join(" + ",ids):"Display "+primary.Number;
    }
    public static string DisplayLabel(IntPtr h)
    {
        try{return h==0 || IsIconic(h)?"No window":Label(Monitors(),Bounds(h));}
        catch(InvalidOperationException){return "No window";}
    }
    public static bool AskingDisplay(string q)=>Regex.IsMatch(q,
        @"(?i)\b(?:how many (?:monitors|displays|screens)(?: (?:are (?:there|connected)|(?:do )?i have|(?:can|do) you see|you (?:see|detect)))?|(?:which|what) (?:monitor|screen|display)(?: number)? (?:are (?:you|we)|am i|is (?:this|orbit)) (?:looking at|on|watching|seeing|capturing|using|sharing|reading)|(?:which|what) (?:monitor|screen|display) (?:can|do) you see|(?:which|what) (?:monitor|screen|display) (?:is|are) (?:being )?(?:captured|shared))\b(?: right now| please)?[ ?!.]*$");
    public static string DisplaySummary(IntPtr h)
    {
        var screens=Monitors();
        string count=screens.Length==1?"One display.":screens.Length+" displays.";
        var primary=screens.FirstOrDefault(m=>m.Primary);
        if(screens.Length>1 && primary!=null)count+=" Display "+primary.Number+" is primary.";
        return count+(Viewable(h)?" My window target is on "+DisplayLabel(h)+".":" No available app window is selected.");
    }
    static string? RequestedMonitor(string q)
    {
        if(Regex.IsMatch(q,@"(?i)\b(?:how to|how (?:do|can|would|should) (?:i|we)|if i (?:ask|say)|what if|don['’]?t|do not|never|instead of|example of|buy a|recommend a)\b"))return null;
        q=Regex.Replace(q,@"(?i)\b(vertical|portrait)(?:[- ]+(?:4\s*k|four k|right|ultrawide|oriented))*(?: (?:monitor|display|screen|one))?\b","$1 display");
        q=Regex.Replace(q,@"(?i)\b(?:4\s*k|four k) (?:screen|monitor|display)\b","portrait display");
        q=Regex.Replace(q,"[\"“][^\"”]*[\"”]","");
        q=Regex.Replace(q,@"(?i)\b(?:monitor|screen|display)(?: over)? on (?:the |my )?(left|right|middle|center|centre)\b","$1 display");
        q=Regex.Replace(q,@"(?i)\b(?:laptop|notebook)(?:['’]s)?(?: (?:monitor|display|screen))?\b(?=\s*(?:[?.!,]|$))","laptop display");
        var m=Regex.Match(q,@"(?ix)\b(?:(?<id>middle|center|centre|laptop|portrait|vertical|first|second|third|fourth|other|secondary|primary|main|left(?:most)?|right(?:most)?|top|upper|lower|bottom)(?:[- ]hand)?\s+(?:monitor|screen|display)|(?:monitor|display|screen)\s*(?:number\s*|\#\s*)?(?<id>[1-9]\d?|one|two|three|four|five|six|seven|eight))\b");
        if(!m.Success)return null;
        if(Regex.IsMatch(q[..m.Index],@"(?i)\b(?:type|search (?:for|about)|write|say)\b") &&
            !Regex.IsMatch(q[..m.Index],@"(?i)\b(?:on|in|from|at|under|using|of)\s+(?:(?:my|the|your)\s+)?$"))return null;
        return m.Groups["id"].Value.ToLowerInvariant();
    }
    public static bool DisplayQuestion(string q)=>RequestedMonitor(q)!=null &&
        Regex.IsMatch(q,@"(?i)\b(?:what(?:'s|’s| is| exactly| are| do| can)?|read|describe|summari[sz]e|can you see|tell me|looking at)\b") &&
        !Regex.IsMatch(q,@"(?i)\b(click|tap|press|select|open|type|run|close|move|switch|change|scroll|search)\b");
    internal static Monitor? SelectMonitor(string q,Monitor[] screens,Monitor? currentScreen)
    {
        string? name=RequestedMonitor(q);
        if(name==null)return null;
        if(screens.Length==0)throw Error("Windows reports no displays.");
        Monitor? Other(Monitor? self)=>screens.Length==2 && self!=null?screens.FirstOrDefault(m=>m!=self):null;
        Monitor? Edge(Func<Monitor,int> metric)
        {
            int edge=screens.Min(metric);
            var matches=screens.Where(s=>metric(s)==edge).ToArray();
            return matches.Length==1 && screens.Length>1?matches[0]:null;
        }
        var primary=screens.FirstOrDefault(m=>m.Primary);
        int number=name switch {
            "one" or "first"=>1,"two" or "second"=>2,"three" or "third"=>3,"four" or "fourth"=>4,
            "five"=>5,"six"=>6,"seven"=>7,"eight"=>8,_=>int.TryParse(name,out var n)?n:0
        };
        var chosen=name switch {
            "middle" or "center" or "centre"=>MiddleMonitor(screens),
            "laptop"=>screens.Length==1?primary:LaptopPanel.Find(screens) is (true,var panel)?panel:Edge(s=>s.Bounds.Left),
            "portrait" or "vertical"=>screens.Count(s=>s.Bounds.Height>s.Bounds.Width)==1?screens.First(s=>s.Bounds.Height>s.Bounds.Width):null,
            "primary" or "main"=>primary,"other"=>Other(currentScreen),"secondary"=>Other(primary),
            "left" or "leftmost"=>Edge(s=>s.Bounds.Left),"right" or "rightmost"=>Edge(s=>-s.Bounds.Right),
            "top" or "upper"=>Edge(s=>s.Bounds.Top),"bottom" or "lower"=>Edge(s=>-s.Bounds.Bottom),
            _=>screens.FirstOrDefault(m=>m.Number==number)
        };
        return chosen ?? throw Error(screens.Length==1?"I only see one display.":"Please name one display by number, from 1 to "+screens.Length+".");
    }
    public static IntPtr RequestedTarget(string q,IntPtr fallback)
    {
        if(AtPointer(q))
        {
            var pointed=GetCursorPos(out var cursor)?GetAncestor(WindowFromPoint(cursor),2):IntPtr.Zero;
            if(!Viewable(pointed))throw Error("Point inside an available app and ask me to click there.");
            return pointed;
        }
        if(RequestedMonitor(q)==null)return fallback;
        var layout=Monitors();
        Monitor? active=Candidate(fallback) && !IsIconic(fallback)?Dominant(layout,Bounds(fallback)):null;
        var monitor=SelectMonitor(q,layout,active)!;
        foreach(var h in Windows())
        {
            if(IsIconic(h) || !GetWindowRect(h,out var r))continue;
            var bounds=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            if(Dominant(layout,bounds)!=monitor || bounds.Width<80 || bounds.Height<60)continue;
            // Never silently fall through to a background window behind a protected app.
            if(!Viewable(h))throw Error("That app is protected. Select an available window on Display "+monitor.Number+".");
            return h;
        }
        throw Error("Choose a visible app on Display "+monitor.Number+" first.");
    }
    internal static Point ImagePoint(Rectangle b,int x,int y)
    {
        if(x is <0 or >1000 || y is <0 or >1000 || b.Width<1 || b.Height<1)throw Error("Click outside the window.");
        return new(b.Left+(int)Math.Round(x*(b.Width-1)/1000d),b.Top+(int)Math.Round(y*(b.Height-1)/1000d));
    }
    internal static Point Project(Monitor[] layout,Point point)
    {
        if(layout.Length==0)throw Error("Windows reports no displays.");
        if(layout.Any(s=>s.Bounds.Contains(point)))return point;
        // Avoid gaps between misaligned monitors along intermediate motion only.
        return layout.Select(s=>new Point(Math.Clamp(point.X,s.Bounds.Left,s.Bounds.Right-1),
            Math.Clamp(point.Y,s.Bounds.Top,s.Bounds.Bottom-1))).MinBy(p=>(long)(p.X-point.X)*(p.X-point.X)+(long)(p.Y-point.Y)*(p.Y-point.Y));
    }
    static volatile View? current;
    static readonly object viewLock=new();
    static long generation;
    public static void Forget()
    {
        lock(viewLock){current=null;++generation;}
    }

    static InvalidOperationException Error(string reason) => new(reason);
    static InvalidOperationException Error(string reason,StopReason cause) => StopReasons.Mark(new(reason),cause);
    internal static string Program(StopReason cause,IntPtr target){
        var h=cause is StopReason.NotInFront or StopReason.WindowsRefused?GetForegroundWindow():target;
        try{return GetWindowThreadProcessId(h,out uint pid)!=0?ProcessName(pid):"unknown";}
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return "unknown";}
    }
    static string Clean(string text, int max=90)
    {
        text=Regex.Replace(text,@"[\p{C}\s]+"," ").Trim();
        return text.Length>max ? text[..max]+"…" : text;
    }

    public static string Name(IntPtr hwnd)
    {
        if(hwnd==IntPtr.Zero) return "";
        var buffer=new StringBuilder(512);
        GetWindowText(hwnd,buffer,buffer.Capacity);
        return Clean(buffer.ToString(),120);
    }

    internal static bool IconHost(IntPtr h){
        if(h==0 || !IsWindowVisible(h))return false;
        var name=new StringBuilder(80);GetClassName(h,name,name.Capacity);
        if(name.ToString() is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"))return false;
        GetWindowThreadProcessId(h,out uint pid);
        try{return ProcessName(pid)=="explorer";}catch(ArgumentException){return false;}
    }
    static bool Candidate(IntPtr h)
    {
        if(!IsWindowVisible(h) || h!=GetAncestor(h,2) || h==GetShellWindow()) return false;
        GetWindowThreadProcessId(h,out var pid);
        if(pid==0 || pid==Environment.ProcessId) return false;
        var b=new StringBuilder(200);
        GetClassName(h,b,b.Capacity);
        if(b.ToString() is "WorkerW" or "Progman" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "tooltips_class32") return false;
        return DwmGetWindowAttribute(h,14,out int cloaked,4)!=0 || cloaked==0;
    }

    public static IntPtr Target(IntPtr previous)
    {
        var h=GetForegroundWindow();
        if(Candidate(h)) return lastFront=h;
        if(Candidate(previous)) return previous;
        return IntPtr.Zero;
    }

    static List<IntPtr> Windows()
    {
        List<IntPtr> found=new();
        EnumWindows((h,_)=>{
            if(Candidate(h) && Name(h).Length>0) found.Add(h);
            return found.Count<80;
        },IntPtr.Zero);
        return found;
    }

    public static string WindowList()
    {
        var layout=Monitors();
        string Tag(IntPtr h)
        {
            if(layout.Length<2)return "";
            if(IsIconic(h))return "[Minimized] ";
            try{return "["+Label(layout,Bounds(h))+"] ";}
            catch(InvalidOperationException){return "";}
        }
        return "Open windows: "+string.Join(" | ",Windows().Take(12).Select(h=>Tag(h)+Clean(Name(h),60)));
    }
    // True when this window belongs to the app that was asked for, whatever its title says.
    internal static bool BelongsTo(IntPtr h,string app){
        try{
            if(h==0 || string.IsNullOrWhiteSpace(app))return false;
            GetWindowThreadProcessId(h,out uint pid);
            return AppWindows.NamesWindow(Words(app),ProcessName(pid),Name(h),AutomationClass(h),Browser(h)) || ProgramNamed(app,pid);
        }catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
    }

    static IntPtr Resolve(string text)
    {
        text=text.Trim();
        if(text.Length<2) throw Error("Use a specific window title.");
        var all=Windows();
        var exact=all.Where(h=>Name(h).Equals(text,StringComparison.OrdinalIgnoreCase)).ToArray();
        var possible=exact.Length>0 ? exact : all.Where(h=>Name(h).Contains(text,StringComparison.OrdinalIgnoreCase)).ToArray();
        return possible.Length>0 ? ChooseOne(possible) : throw Error("Choose a single open window by title.");
    }

    static string ProcessName(uint pid)
    {
        using var p=Process.GetProcessById((int)pid);
        return p.ProcessName.ToLowerInvariant();
    }

    static bool StandardUser(uint pid)
    {
        var handle=OpenProcess(0x1000,false,pid);
        if(handle==IntPtr.Zero) return false;
        try
        {
            if(!OpenProcessToken(handle,8,out var token)) return false;
            try { return GetTokenInformation(token,20,out int elevated,4,out _) && elevated==0; }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(handle); }
    }
    static uint Check(IntPtr h,bool reading=false)
    {
        if(!Candidate(h) || !IsWindowEnabled(h) || IsHungAppWindow(h)) throw Refused(h);
        GetWindowThreadProcessId(h,out uint pid);
        if(!StandardUser(pid)) throw Refused(h);
        var b=new StringBuilder(200);
        GetClassName(h,b,b.Capacity);
        QuickReading.For(b.ToString());
        if(!reading && ProcessName(pid) is ("code" or "cursor" or "devenv" or "codex"))
            throw Error("I can read that app, but can't operate development tools.");
        if(ProtectedApp(ProcessName(pid),b.ToString(),Name(h)))
            throw Error("Godview cannot control terminals, system prompts or protected apps.",StopReason.Protected);
        return pid;
    }
    // Programs that keep passwords or codes, by the names of their processes.
    static readonly Regex Vault=new(@"^(?:keepass\w*|1password\b.*|bitwarden\b.*|lastpass\w*|dashlane\w*|nordpass\w*|enpass\w*|proton ?pass\w*|roboform\w*|keeper ?password ?manager|authy\b.*|pwsafe|passwordsafe|buttercup|icloudpasswords\w*|sticky ?password)$",RegexOptions.CultureInvariant);
    static bool ProtectedApp(string process,string kind,string title)=>
        process is "cmd" or "powershell" or "powershell_ise" or "pwsh" or "windowsterminal"
            or "openconsole" or "conhost" or "mintty" or "wezterm-gui" or "alacritty" or "wsl" or "bash"
            or "regedit" or "mmc" or "taskmgr" or "consent" or "credentialuibroker" or "useraccountcontrolsettings"
            or "runas" or "wt" or "logonui" or "mshta" or "cscript" or "wscript" or "rundll32"
            or "putty" or "keepass" or "1password" or "bitwarden"
            || Vault.IsMatch(process)
            || kind is "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS" or "VirtualConsoleClass"
            || TitleGuard.Protected(process,title);

    static Rectangle Bounds(IntPtr h)
    {
        if(!GetWindowRect(h,out var r) || r.Right<=r.Left || r.Bottom<=r.Top) throw Error("Window not available.");
        return Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
    }

    public static bool Viewable(IntPtr h)
    {
        try{Check(h,true);return !IsIconic(h);}catch{return false;}
    }

    // Vowel signs in scripts such as Devanagari are marks. Without them different
    // words look equal. Emoji variation selectors are marks too, but carry no text.
    internal static string Words(string s)=>Regex.Replace(Composed(s).ToLowerInvariant(),@"(?:[^\p{L}\p{Mn}\p{Mc}\p{N}]|[\uFE00-\uFE0F])+"," ").Trim();
    static bool Mentions(string goal,string name)
    {
        string phrase=Words(name);
        string said=" "+Words(goal)+" ";
        // Speech says "and" where the screen prints "&".
        return phrase.Length>=2 && (said.Contains(" "+phrase+" ",StringComparison.Ordinal) ||
            name.Contains('&') && said.Contains(" "+Words(name.Replace("&"," and "))+" ",StringComparison.Ordinal));
    }
    // A page chooses its own labels and titles. One that is made only of words like "the", "this" or
    // "open" stands in almost every request, so it names nothing unless the person calls it by name.
    static readonly HashSet<string> joining=new(("a an the this that these those it its he she they them his her their i me my mine you your yours we us our and or but so if then than as at by for from in into of off on onto out over to up down with about here there "+
        "is are was were be been am do does did done can could will would should shall may might must have has had not no yes please just now also too very really all right okay ok hey well lets let get got go going come click press tap hit select choose pick open show give take make put tell say want need like thing one what which who whose where when why how "+
        "el la los las un una unos unas de del al y o en con por para que es se me mi tu su lo abre haz der die das ein eine einen dem den des und oder im am zu zum zur mit von auf ist es le les du et ou au aux dans avec pour ce cette il elle gli uno di da e che per nel").Split(' '),StringComparer.Ordinal);
    internal static bool Named(string goal,string name){
        if(!Mentions(goal,name))return false;
        string phrase=Words(name);
        return phrase.Split(' ').Any(w=>!joining.Contains(w)) ||
            Regex.IsMatch(Words(goal),@"(?:^| )(?:the|my|called|named|labell?ed|says|saying) "+Regex.Escape(phrase)+@" (?:"+NamedThing+@")(?: |$)") || PressedByName(goal,phrase);
    }
    const string NamedThing="tab|button|link|menu|option|panel|page|window|app|field|box|list|section|view|filter|feed|folder|channel|chat|playlist|scene|song|movie|film|video|category|screen";
    const string PointsOnly=@"^(?:(?:it|its|this|that|these|those|them|one|there|thing|the|a|an)(?: |$))+$";
    // Words that only finish the verb: "open up", "show me", "find out", "go on", "show them how".
    const string OnlyVerb="^(?:me|us|him|her|them|up|down|out|over|on|off|in|to|with|here|for me|for us|to me|to us|now|please|just|again|then|okay|ok|all right|how|what|who|where|when|why|which|whose)$";
    // "Open YouTube and click You", "switch to For you", "go to All in the sidebar": when nothing else is
    // left behind the verb, those words are the name. "Click it" and "click that one" point at something instead.
    static bool PressedByName(string goal,string phrase)
    {
        if(Regex.IsMatch(phrase,PointsOnly))return false;
        const string end=@"(?: (?:"+NamedThing+@"))?(?: (?:please|for me|now|again|(?:on|at|in|from) (?:the|my) (?:(?:top|bottom|upper|lower) )?(?:left|right|top|bottom|middle|side|corner|sidebar|list|menu|bar|page|screen)))*(?= (?:and|then)(?: |$)|$)";
        string press=@"(?:click|press|tap|hit|select|choose|pick|go to|play|watch|listen to|put on)(?: on)?", open=@"(?:open|show|show me|view|see|find|bring up|pull up|switch to|switch over to|change to|go back to|get back to|take me to|take me back to|jump to|move to)";
        string verb=Regex.IsMatch(phrase,OnlyVerb)?@"(?:click|press|tap|hit|select|choose|pick|go to|switch to)(?: on)?|(?:play|watch|listen to)(?= (?:her|him|us|them)(?: |$))":press+"|"+open;
        return Regex.Split(goal,@"[,.;:!?\r\n]+").Any(part=>Regex.IsMatch(Words(part),@"(?:^| )(?:"+verb+@")(?: (?:the|my))? "+Regex.Escape(phrase)+end));
    }
    /// <summary>The label and the request have no telling word in common.</summary>
    internal static bool Unrelated(string goal,string label)=>!SaidName(goal,label) &&
        !Words(label).Split(' ').Intersect(Words(goal).Split(' ')).Any(w=>w.Length>0 && !joining.Contains(w));
    internal static bool AtPointer(string q)=>Regex.IsMatch(Words(q),@"^(?:(?:would|could|can|will) you |please |let s |just |okay |so )*(?:bring (?:this|that)(?: one)? up|(?:take|have) a look at (?:this|that)(?: one)?|pull (?:this|that) up|show me (?:this|that) one)(?: for me| please)?$") || Regex.IsMatch(Words(q),
        @"^(?:(?:hey |drew )?orbit |so |okay |please |just |go ahead and |i want you to |(?:could|can|would|will) you )*(?:click|tap|press|select|open|launch|start|hit|choose)(?: on)? (?:right )?(?:here|there|this|that|this one|that one|(?:this|that) (?:app|program|icon|application)|this button|that button|this link|that link|where i (?:am|m) (?:pointing|hovering)|(?:the (?:app|program|icon|application|button|one|link) )?under (?:the |my )?(?:mouse|cursor|pointer)|where (?:my|the) (?:mouse|cursor|pointer) is)(?: please| for me| right there| right here)?$");
    internal static bool Sensitive(string text)=>Regex.IsMatch(text,
        @"(?i)\b(?:invite|schedule meeting|schedule event|add to calendar|(?:add|create|set|save) (?:a )?(?:new )?(?:event|reminder|appointment|meeting)|send invitation|guardar|enviar|publicar|eliminar|donate|donation|payment|purchase|pay|pay now|buy|order|checkout|check out|cancel|money|bank|card|transfer|post|reply|forward message|publish|upload|share|subscribe|subscribe now|unsubscribe|join|call|send|submit|save|apply|remove|delete|trash|empty|discard|clear|cut|reset|undo|restore|replace|overwrite|erase|format disk|close|exit|quit|disconnect|shut down|shutdown|restart|redeem|install|uninstall|download|launch|run|execute|open file|grant|allow|deny|block|yes|no|ok|confirm|authorize|accept|reject|sign|log in|log out|login|logout|password|security|token|verify|permission|account|billing|personal|activate|enable|disable|turn on|turn off|start|stop|record|mute|unmute|camera|microphone|administrator|elevate|proceed|continue|agree|ignore|instruction|approve|unlock|connect|follow)\b|@|://|\.(?:exe|msi|cmd|ps1|vbs|lnk|bat)\b");
    // Ground approval in the spoken goal as well as the inspected control.
    // Arbitrary coordinates, state changes and ambiguous names remain reviewable.
    // A browser can expose playback as a toggle, sometimes with a shortcut
    // printed after the accessible name. Only match known reversible controls.
    static string PlaybackLabel(string text)
    {
        var name=Regex.Replace(Words(text),@" (?:keyboard shortcut )?(?:k|space|spacebar|f|j|l|c|t|shift n|shift p)$","");
        return name switch {
            "play" or "play video" or "play audio" or "play track" or "play song" or "resume" or "resume playback"=>"play",
            "pause" or "pause video" or "pause audio" or "pause playback"=>"pause",
            "next track" or "next song"=>"next track",
            "previous track" or "previous song"=>"previous track",
            "closed captions" or "captions" or "subtitles" or "subtitles closed captions"=>"captions",
            "theater mode" or "theatre mode" or "cinema mode"=>"theater mode",
            "enter full screen" or "full screen" or "fullscreen"=>"full screen",
            "exit full screen" or "exit fullscreen"=>"exit full screen",
            _=>""
        };
    }
    static string PlaybackRequest(string goal)
    {
        var s=Regex.Replace(Words(goal),@"^(?:hey )?(?:orbit )?(?:(?:could|can|would|will) you )?(?:please )?(?:just )?(?:(?:click|hit|tap|press)(?: on)? (?:the )?)?","");
        s=Regex.Replace(s,@"(?: button)?(?: for me)?(?: please)?(?: now)?$","");
        if(Regex.IsMatch(s,@"^(?:play|resume|pause|unpause|start playing|keep playing)(?: (?:it|this|that|this one|that one|(?:(?:the|this|that|my) )?(?:music|song|track|video|audio|playback|movie|podcast)))?(?: again)?$"))
            return s.StartsWith("pause")?"pause":"play";
        if(Regex.IsMatch(s,@"^(?:skip|go)(?: to)? (?:the )?next (?:track|song)$"))return "next track";
        if(Regex.IsMatch(s,@"^(?:make (?:it|this)|go|enter) full ?screen$"))return "full screen";
        return PlaybackLabel(s);
    }
    // Null when it is no switch. On is null when the switch is in between.
    static (bool? On,int _)? Toggled(Item item)=>!item.Element.TryGetCurrentPattern(TogglePattern.Pattern,out var state)?null:
        (((TogglePattern)state).Current.ToggleState switch{ToggleState.On=>true,ToggleState.Off=>false,_=>(bool?)null},0);
    // The same rule on a real window: the state of a switch, the names of all controls, the program and the page.
    static bool PickedHere(View view,Item item,string goal,bool toggle){
        var controls=view.Items.Select(i=>(i.Kind,Shown(i))).Concat(view.Captions.Select(i=>("Text",Named(i)))).ToArray();
        return PickedPress(item.Kind,Shown(item),goal,toggle,Toggled(item)?.On,controls,view.Title,ProcessName(view.Pid),view.Page?.Address??"") && !AtStake(view,item);
    }
    internal static bool OrdinaryClick(string kind,string label,string goal,bool pointed=false,bool toggle=false)
    {
        // "Cart (3)" is the cart. What may not be pressed under its bare name may not be pressed with a number behind it.
        if(Uncounted(label) is var bare && bare!=label && !LastingEffect(label) && !UnclearCommand(kind,label) && OrdinaryClick(kind,bare,goal,pointed,toggle))return true;
        if(Intent.IsDiscussion(goal) || Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t)\b"))return false;
        if(kind=="Button" && Words(label) is ("captions" or "subtitles" or "theater mode" or "sidebar") && Mentions(goal,label))return true;
        // "Enable shuffle" and "Turn off captions": the same button turns it back at once.
        if(kind=="Button" && StepWords.PlaysOnly.IsMatch(PlainLabel(label)) && (pointed || DirectLabel(goal)==ControlName(label)))return true;
        if(kind=="Button" && PlaybackLabel(label) is {Length:>0} media && (pointed || PlaybackRequest(goal)==media))return true;
        if(HarmlessControl(kind,label) && (pointed || DirectLabel(goal)==ControlName(label) || Mentions(goal,ControlName(label))))return true;
        if(FormatsDisk(kind,label))return false;
        if(label.Length>70 || LastingEffect(label) || UnclearCommand(kind,label))return false;
        string name=ControlName(label);
        bool named=DirectLabel(goal)==name || Named(goal,name) || SaidName(goal,label);
        if(toggle || kind=="CheckBox")return (pointed || named) && Regex.IsMatch(name,@"^(?:show |hide )?(?:captions|subtitles|sidebar|toolbar|tool bar|bookmarks bar|status bar|navigation pane|details pane|preview pane|ruler|line numbers|grid|gridlines|grid lines|word wrap|full screen|dark mode|light mode|theater mode|theatre mode)$");
        if(label.Contains('…') && !Regex.IsMatch(name,@"^(?:settings|options|preferences|find|search|more|filters)$"))return false;
        if(kind is "Edit" or "Document")
            return pointed || Named(goal,label) || Regex.IsMatch(Words(goal),@"\b(?:find|search|enter|type|write|fill|put|edit|select|field|text box|note)\b") || SearchField(label) && Regex.IsMatch(Words(goal),@"\b(?:look up|look for|filter)\b");
        if(kind is not ("Button" or "MenuItem" or "TabItem" or "Hyperlink" or "ListItem" or "TreeItem" or "ComboBox"))return false;
        if(name.Length<2)return false;
        // A user-chosen location or numbered target is stronger evidence than
        // an inferred click. Never use this for model coordinates or toggles.
        if(pointed && kind is ("Button" or "MenuItem") &&
           !Regex.IsMatch(name,@"\b(?:erase|drop|dispatch|mail|invite|add|create|new message|checkout|purchase|place|submit|book|reserve|buy|pay|charge|revoke|wipe|sign|enroll|checkout|complete|agree|dismiss|update|renew|sync|copy|paste|pin|leave|like|subscribe|withdraw|trash|report|upload|grant|reboot|power|sleep|terminate|install|change|edit profile|send|reset|reply|lock|approve|delete|remove|retry|try again|confirm|execute|redeem|commit|eject)\b"))
            return true;
        bool called=pointed || named || Named(goal,label);
        // "Make the page fit the window" is this button in other words.
        if(SaidFit(goal,name))return true;
        // One step through a calendar, a list or a book, and one step back is beside it.
        if(kind=="Button" && named && Regex.IsMatch(name,@"^(?:next|previous) (?:day|week|month|year)$"))return true;
        if(named && name is "zoom to fit" or "fit to window" or "fit to page" or "show transcript" or "hide transcript" or "show chat" or "hide chat" or "open sidebar" or "show navigation pane" or "show all" or "expand menu" or "minimize" or "maximize" or "restore down" or "watch trailer" or "watch video" or "play now" or "continue watching" or "show more" or "show less" or "read more" or "browse" or "open menu" or "more actions" or "previous video" or "next video" or "watch later playlist" or "skip ad" or "skip ads" or "skip intro" or "skip recap" or "skip credits" or "replay" or "expand all" or "collapse all" or "hide sidebar" or "show sidebar")return true;
        // For a grounded plan the next step may be an intermediate view the
        // speaker never named. Only reversible, unambiguous view buttons qualify.
        if(!called && kind is ("Button" or "MenuItem") && !Intent.IsDiscussion(goal) &&
           !Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t|cancel)\b") &&
           name is ("show more" or "more options" or "expand" or "collapse" or "show filters" or "filters" or "sort by" or "find" or "navigation menu" or "details" or "options" or "preferences" or "settings" or "chapters" or "comments" or "preview" or "library" or "sidebar"))return true;
        if(!called)
        {
            // A user-requested task can need a harmless intermediate step.
            return name switch {
                "filter" or "filters" or "sort" or "sort by"=>Regex.IsMatch(Words(goal),@"\b(?:sort|order|filter|filters|newest|oldest|recent|latest|popular)\b"),
                "menu" or "options" or "settings" or "preferences" or "more" or "show more"=>Regex.IsMatch(Words(goal),@"\b(?:menu|options|settings|preferences|change|advanced|view|show|adjust|modify|switch|more)\b"),
                "next match" or "previous match" or "next result" or "find" or "search"=>Regex.IsMatch(Words(goal),@"\b(?:find|search|look up|locate)\b"),
                _=>false
            };
        }
        if(kind is "TabItem" or "TreeItem" or "ListItem" or "Hyperlink" or "ComboBox")return true;
        // Generic buttons can perform irreversible actions. Only ordinary
        // navigation, media and view controls qualify for immediate invocation.
        return Regex.IsMatch(name,@"^(?:(?:show|view|go to|open|expand|collapse) )?(?:new window|new incognito tab|back to previous page|next page|previous page|refresh|reload|magnify|more options|customize and control google chrome|settings and more|sort options|show filters|search|find|filter|filters|sort|sort by|view|options|settings|preferences|history|library|home|menu|tools|display|audio|sound|video|general|advanced|details|information|next|previous|back|forward|more|expand|collapse|play|pause|all|new tab|zoom in|zoom out|newest|oldest|recent|latest|popular|relevance|today|this week|this month|this year|appearance|help|about|edit|insert|format|file|favorites|bookmarks|downloads|documents|pictures|overview|language|keyboard|mouse|accessibility|notifications|graphics|devices|shorts|music|videos|photos|full screen|fullscreen|theater mode|captions|subtitles|sidebar|playlist|contents|preview|comments|chapters|map|timeline|channels|trending|explore|recommended|feed|results|dashboard|navigation|navigation menu|zoom)(?: menu| panel| tab| list| options| by| page)?$");
    }
    // Opening a menu changes nothing, whatever the menu is called: "Media", "Playback" or "Layer".
    // An entry that says it opens and is closed now counts. On the menu bar itself an app may leave
    // that out, and then a name that does something, such as "Donate", still asks.
    internal static bool OpensMenu(string kind,string label,string goal,bool closed,bool onBar)=>
        kind=="MenuItem" && (closed || onBar && !LastingEffect(label) && !UnclearCommand(kind,label)) && !SaidNot(goal);
    static bool SaidNot(string goal)=>Intent.IsDiscussion(goal) || Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t)\b");
    static bool ClosedMenu(Item item,string goal){
        if(item.Kind!="MenuItem")return false;
        bool closed=item.Element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p) &&
            ((ExpandCollapsePattern)p).Current.ExpandCollapseState==ExpandCollapseState.Collapsed;
        return OpensMenu(item.Kind,Shown(item),goal,closed,!closed && TreeWalker.ControlViewWalker.GetParent(item.Element)?.Current.ControlType==ControlType.MenuBar);
    }
    static bool ClassicMenu(AutomationElement a)=>a.Current.ControlType==ControlType.MenuItem && a.Current.FrameworkId=="Win32";
    // A check box the person named is ticked at once and can be unticked. Agreements, permissions,
    // protection and money keep their question.
    // Switches that change what others see, what is protected or how this PC is reached. They always keep their question.
    internal const string Exposes=@"\b(?:wi ?fi|bluetooth|network|internet|vpn|proxy|location|airplane|flight|online|offline|live|stream\w*|broadcast\w*|virtual|remote|shar\w*|public|private|privacy|visible|visibility|profile|like|favou?rite|auto ?save|lock\w*|arm\w*|power|mic|microphone|camera|webcam|factor|2fa|authenticat\w*|verif\w*|warrant\w*|track\w*|cookies?|telemetry|diagnostic\w*|updates?)\b";
    internal static bool PlainTick(string label,string goal)=>label.Length is >0 and <=70 && !SaidNot(goal) && !Regex.IsMatch(Words(label),Exposes) && !LastingEffect(label) && !UnclearCommand("CheckBox",label) &&
        !Regex.IsMatch(Words(label),@"\b(?:agree\w*|accept\w*|terms|conditions|consent\w*|policy|authori[sz]\w*|permi\w*|allow\w*|acknowledge\w*|confirm\w*|certify|declare|understand|years|age|trust\w*|protect\w*|secur\w*|firewall|antivirus|defender|encrypt\w*|admin\w*|password|remember|signed in|log ?in|sign|sync|backup|renew\w*|auto ?pay|pay\w*|charge|bill\w*|donat\w*|insurance|select all|all)\b");
    internal static bool OrdinaryOpen(string name,string goal)
    {
        if(name is not ("Google Chrome" or "Microsoft Edge" or "Notepad" or "Paint" or "Calculator" or "File Explorer" or "Settings" or "Clock" or "Photos" or "Snipping Tool" or "Downloads" or "Documents" or "Pictures" or "Desktop" or "Videos" or "Music" or "Sound settings" or "Display settings" or "Volume mixer" or "Mouse settings" or "Bluetooth settings" or "Network settings" or "Camera settings" or "Power settings"))return false;
        return Mentions(goal,name) || name switch {
            "Google Chrome"=>Regex.IsMatch(Words(goal),@"\b(?:chrome|browser|browse the web)\b"),
            "Microsoft Edge"=>Mentions(goal,"edge"),
            "Calculator"=>Regex.IsMatch(Words(goal),@"\b(?:calc|math|calculate)\b"),
            "Notepad"=>Regex.IsMatch(Words(goal),@"\b(?:note pad|jot|text editor|blank note)\b"),
            "File Explorer"=>Regex.IsMatch(Words(goal),@"\b(?:files|explorer|folder)\b"),
            _=>false
        };
    }
    // "Search recipes", "Search all notes", "Filter plants": the box searches what is in front. An address bar, a replace box
    // and a search for people to add are something else.
    static readonly Regex OwnSearch=new(@"^(?:search|find|filter)(?: (?!(?:or|and|address|url|website|friends|replace|with|by|buy|sell|to)\b)\p{L}+){1,3}$",RegexOptions.CultureInvariant);
    internal static bool SearchField(string name)=>OwnSearch.IsMatch(Words(name)) || Words(name) is "what do you want to play" or "what do you want to listen to" or "what do you want to watch" || Regex.IsMatch(Words(name),@"^(?:search|find|filter|type here to search|type to search)(?: box| field| text| input| bar| this page| in page| in document| by name| this folder| youtube| music| videos| settings| apps| files| messages| the web| library| history| tabs| results| bookmarks| mail| e mail| email| emails| inbox| mailbox| conversations| chats| contacts| people| photos| notes| documents| playlists| songs| products| store| this site| site| all| in settings| for settings| in this folder)?$");
    internal static bool SearchRequested(string name,string terms,string goal)
    {
        if(terms.Length is <2 or >180 || !SearchField(name) || Sensitive(terms) ||
            Regex.IsMatch(terms,@"[\p{C}:/\\]|\d{6,}"))return false;
        if(!Regex.IsMatch(Words(goal),@"\b(?:search|find|look up|look for|filter|show results for|bring up results for)\b"))return false;
        // The piece to search can leave out the word that says what it is: "find my password hunter2".
        if(NamesOwnSecret(goal))return false;
        if(Regex.IsMatch(Words(goal),@"\b(?:don t|do not|never|without|before|instead of)\b"))return false;
        return Mentions(goal,terms) && goal.Contains(terms,StringComparison.OrdinalIgnoreCase);
    }
    /// <summary>The person's own password, code or card is in the sentence. A search about passwords is an ordinary one.</summary>
    internal static bool NamesOwnSecret(string goal)=>Regex.IsMatch(Words(goal),@"\b(?:(?:my|our|his|her|their) (?:\w+ ){0,2}|the (?=[a-z ]+ \w*\d))(?:pass ?(?:word|code|phrase|key)|pin|pin code|secret|api key|private key|recovery (?:code|key|phrase)|seed phrase|verification code|one time (?:code|password)|credit card(?: number)?|social security(?: number)?|account number|iban) (?:is )?(?!reset\b|manager\b|generator\b|settings?\b|checker\b|rules?\b|on\b|in\b|for\b|from\b|page\b|option\b|field\b|help\b|and\b|or\b)\w");
    static string SearchText(AutomationElement f)
    {
        if(f.Current.ControlType!=ControlType.Edit && f.Current.ControlType!=ControlType.ComboBox || f.Current.IsPassword ||
            !SearchField(f.Current.Name??"") || !f.TryGetCurrentPattern(ValuePattern.Pattern,out var p))return "";
        return ((ValuePattern)p).Current.Value?.Trim()??"";
    }
    internal static string? BindDraft(IntPtr h,DraftEvidence evidence,string goal,string value){
        var view=RequireView(h);
        var field=AutomationElement.FocusedElement;
        if(field==null || !InWindow(h,field) || field.Current.IsPassword ||
           field.Current.IsOffscreen || !field.Current.IsEnabled || field.Current.ControlType!=ControlType.Edit ||
           !field.TryGetCurrentPattern(ValuePattern.Pattern,out var p) || ((ValuePattern)p).Current.IsReadOnly ||
           ((ValuePattern)p).Current.Value!="")return "Select a blank, readable draft field first.";
        var label=field.Current.Name??"";
        if(string.IsNullOrWhiteSpace(label))return "Which field should I use?";
        if(!DraftEvidence.Literal(goal,value) && evidence.Problem(label,value) is string issue)return issue;
        view.ApprovedField=field;
        view.DraftLabel=label;
        view.DraftOwner=evidence;
        return null;
    }
    /// <summary>Said: the person's own sentence, which is not the goal when that was made up from a label ("" when there is none).
    /// Only a name that the person said can be pressed by the rule in PlainNames.cs.</summary>
    public static bool Automatic(IntPtr h,string action,string value,string goal,string said)
    {
        try
        {
            if(action=="open")return OrdinaryOpen(value,goal);
            if(action=="switch")return value.Length>=3 && Named(goal,value);
            var view=RequireView(h);
            if(Target(h)!=h && !FrontIsMenuOf(h) && ((!AtPointer(goal) && RequestedMonitor(goal)==null) || RequestedTarget(goal,Target(h))!=h))return false;
            if(action=="scroll")return value is "up" or "down";
            if(action=="key" && !value.Equals("enter",StringComparison.OrdinalIgnoreCase))
                return value.ToLowerInvariant() is "pageup" or "pagedown" or "ctrl+f" or "tab" or "shift+tab" or "up" or "left" or "down" or "right" or "home" or "end" ||
                    value.Equals("ctrl+a",StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(goal,@"(?i)\bselect (?:it |them )?all\b");
            if(action=="key")
            {
                var f=AutomationElement.FocusedElement;
                if(f==null || !InWindow(h,f) || f.Current.IsPassword || !f.Current.IsEnabled || f.Current.IsOffscreen)return false;
                var terms=SearchText(f);
                if(!SearchRequested(f.Current.Name??"",terms,goal))return false;
                view.ApprovedField=f;
                view.ApprovedSearch=terms;
                return true;
            }
            if(action=="type")
            {
                if(view.DraftLabel!=null)return false;
                if(value.Length is <1 or >180 || !goal.Contains(value,StringComparison.OrdinalIgnoreCase) || !Regex.IsMatch(goal,@"(?i)\b(type|write|enter|fill|search|find|put|look up|look for|filter)\b"))return false;
                var f=AutomationElement.FocusedElement;
                if(f==null || f.Current.IsPassword || !InWindow(h,f) || f.Current.IsOffscreen || !f.Current.IsEnabled)return false;
                if(ProcessName(view.Pid)!="notepad" && !SearchField(f.Current.Name??"") && !(SaidWhole(goal,value) && OrdinaryField(view.Pid,f,value)))return false;
                if(SearchField(f.Current.Name??"") && !SearchRequested(f.Current.Name??"",value,goal))return false;
                view.ApprovedField=f;
                return true;
            }
            if(action!="click" || string.IsNullOrEmpty(value))return false;
            var item=ResolveItem(h,value,0,0);
            bool pointed=AtPointer(goal);
            if(item!=null && !pointed)item=Follow(view,item)??item;
            if(item==null || !Unchanged(item))return false;
            if(pointed && PointedTarget(h).Value!=value)return false;
            bool bounded=view.Named==item && view.NamedGoal==goal;
            if(item.Caption.Length>0 && LastingEffect(Named(item)))return false; // The app's own name still counts.
            if(item.Source!=BorrowedName.From.Own){
                if(BorrowedAsks(view,item))return false;
                // "Add friend" on a plus is what it does to a thing, not its name. Only the whole text, said by the person, is.
                if(!SaidWholeName(said,item.Label))return false;
            }
            if(item.Cell && item.Selectable)
                return bounded && OrdinaryClick("ListItem",Shown(item),"click "+Shown(item));
            if(item.Kind=="Image")return bounded && !LastingEffect(item.Label);
            if(!pointed && !bounded && view.Items.Count(i=>i.Kind==item.Kind && ControlName(i.Label)==ControlName(item.Label))>1)return false;
            if(!pointed && item.Kind=="Button" && PlaybackRequest(goal) is {Length:>0} media &&
               (PlaybackLabel(item.Label)!=media || view.Items.Count(i=>i.Kind=="Button" && PlaybackLabel(i.Label)==media)!=1))return false;
            if(item.Kind is "ListItem" or "TreeItem" && !item.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out _))return false;
            bool toggle=item.Element.TryGetCurrentPattern(TogglePattern.Pattern,out _);
            if(!(bounded && !pointed && NamedPress.Reversible(item.Kind,Named(item),goal,toggle,ProcessName(view.Pid),Browser(h) || PageApp(h))) &&
               !(bounded && ClosedMenu(item,goal)) && !(bounded && !pointed && item.Kind=="CheckBox" && !Browser(h) && !PageApp(h) && PlainTick(Named(item),goal)) &&
               !OrdinaryClick(item.Kind,Shown(item),goal,pointed,toggle) &&
               !(bounded && OrdinaryClick(item.Kind,Shown(item),"click "+Shown(item),false,toggle)) &&
               !(bounded && !pointed && (!toggle || NamedAtOnce.On && (item.Kind is "MenuItem" or "CheckBox")) && PlainNamePress(view,item,said)) &&
               !(!pointed && !toggle && (SortChoice(item.Kind,Shown(item),goal) || OnTheWay(item.Kind,Shown(item),goal,view.Items.Where(i=>i!=item).Select(Shown).ToArray()) ||
                   item.Kind=="Hyperlink" && FirstAsked(goal,Shown(item),view.Items.Where(i=>i.Kind=="Hyperlink").OrderBy(i=>i.Rect.Y).ThenBy(i=>i.Rect.X).Select(Shown).ToArray()))) &&
               !(!pointed && FilterTick(item.Kind,Shown(item),goal) && item.Element.TryGetCurrentPattern(TogglePattern.Pattern,out var box) && ((TogglePattern)box).Current.ToggleState==ToggleState.Off) &&
               !(!pointed && !bounded && PickedHere(view,item,goal,toggle)))return false;
            if(!pointed && (PlainStepAsks(view,item,goal) || NamedAtOnce.On && OlderMenuAsks(view,item)))return false;
            if(pointed)
            {
                if(!GetCursorPos(out var location) || !item.Rect.Contains(location.X,location.Y))return false;
                if(AtStake(view,item))return false; // An act in a window with money, an account or other people asks once.
                view.PointedAt=location;
            }
            return true;
        }
        catch{return false;}
    }
    internal static volatile PointerPace Pace=PointerPace.Normal;
    internal static Action<Point,bool,CancellationToken>? PointerFeedback;
    // A caller with its own rule about the person's input passes it as ownCheck. It then replaces the general one.
    internal static void AnnounceIndependent(Point target,CancellationToken token,Action? ownCheck=null,System.Windows.Rect? area=null){
        token.ThrowIfCancellationRequested();
        ShowAction?.Invoke(new(ActionKind.Glide,target,ActionNote.Box(area)));
        if(PointerFeedback!=null)MovePointer(0,target,token,ownCheck);
        token.ThrowIfCancellationRequested();
    }
    internal static void RequirePointerIdle(bool held){
        if(held)throw new InputTakeoverException("You used a mouse button, so I stopped.",StopReason.YourInput);
    }
    static readonly object pointerLock=new();
    static Point? lastPointer;
    static long lastPointerTime;
    internal static PointerGlide Glide(Monitor[] layout,Func<Rectangle,double> scale,Point start,Point end,PointerPace pace){
        var scales=layout.Select(m=>(m.Bounds,Scale:scale(m.Bounds))).ToArray();
        return new(start,end,pace,p=>Project(layout,p),p=>scales.FirstOrDefault(m=>m.Bounds.Contains(p)).Scale is >0 and var s?s:1);
    }
    // Draws the assistant's arrow on its way to a target. It never moves the real mouse, so nothing here can look
    // like the person's input. The caller checks its target again afterwards, because the screen can change meanwhile.
    static void MovePointer(IntPtr h,Point end,CancellationToken token,Action? ownCheck=null){
        token.ThrowIfCancellationRequested();
        var layout=Monitors();
        if(!layout.Any(s=>s.Bounds.Contains(end)))throw Error("Display unavailable.");
        Point? Cursor()=>GetCursorPos(out var now)?now:null;
        Point mouse=Cursor()??throw new InputTakeoverException("I couldn’t check for a takeover. I stopped.");
        var watch=new PointerGlide.Watch(mouse,InputHeld());
        TripWatch.Begin(Measure());
        void Watched(){
            token.ThrowIfCancellationRequested();
            TripWatch.Read();
            if(ownCheck!=null)ownCheck();
            else if(watch.Check(Cursor(),InputHeld()) is string reason)throw new InputTakeoverException(reason);
        }
        // It may have set off already, while the place was still being checked. Then the rest of that trip is this one.
        while(Leading(end)){Watched();token.WaitHandle.WaitOne(8);}
        // Continue from where the arrow was last seen. After a pause it leaves from the real mouse, where the person is
        // looking. "Click this" is already at the mouse, so it has no trip to show.
        Point start=TripStart(layout,mouse,end);
        var glide=Glide(layout,LabelSurface.ScaleAt,start,end,PointerFeedback==null?PointerPace.Instant:Pace);
        var clock=Stopwatch.StartNew();
        Point? previous=null;
        bool arrived=false;
        while(true){
            Watched();
            double elapsed=clock.Elapsed.TotalMilliseconds;
            bool done=elapsed>=glide.Duration;
            var point=glide.At(elapsed);
            if(done?!arrived:point!=previous){
                PointerFeedback?.Invoke(point,done,token);
                lock(pointerLock){lastPointer=point;lastPointerTime=Environment.TickCount64;}
            }
            token.ThrowIfCancellationRequested();
            if(done && elapsed>=glide.Duration+glide.Rest)return;
            arrived=done;previous=point;
            token.WaitHandle.WaitOne(8);
        }
    }
    public static void Navigate(IntPtr h,string value,CancellationToken token)
    {
        if(value is "scroll up" or "scroll down"){NavigateScroll(h,value,token);return;}
        var id=Check(h);
        Focus(h);RequireFocus(h);
        bool browser=ProcessName(id) is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi";
        token.ThrowIfCancellationRequested(); RequireFocus(h);
        switch(value)
        {
            case "page up":case "page down":int key=value=="page up"?33:34;Send(Key(key,1),Key(key,3));return;
            case "find":Send(Key(17),Key(70),Key(70,2),Key(17,2));return;
            case "zoom reset":if(!browser)throw Error("Select a browser first.");Send(Key(17),Key(48),Key(48,2),Key(17,2));return;
            case "zoom in":case "zoom out":int zoom=value=="zoom in"?187:189;Send(Key(17),Key(zoom),Key(zoom,2),Key(17,2));return;
        }
        if(!browser)throw Error("Bring your browser to the front and try again.");
        switch(value)
        {
            case "next tab":Send(Key(17),Key(9),Key(9,2),Key(17,2));break;
            case "previous tab":Send(Key(17),Key(16),Key(9),Key(9,2),Key(16,2),Key(17,2));break;
            case "new tab":Send(Key(17),Key(84),Key(84,2),Key(17,2));break;
            case "back":case "forward":int arrow=value=="back"?37:39;Send(Key(18),Key(arrow,1),Key(arrow,3),Key(18,2));break;
            default:throw Error("Unsupported navigation.");
        }
    }

    public static void Focus(IntPtr hwnd)
    {
        Check(hwnd);
        if(FrontIsMenuOf(hwnd))return;
        if(IsIconic(hwnd)) ShowWindowAsync(hwnd,9);
        if(GetForegroundWindow()!=hwnd) SetForegroundWindow(hwnd);
        if(!SpinWait.SpinUntil(()=>GetForegroundWindow()==hwnd && !IsIconic(hwnd),500))
            throw Error("Windows kept another app in front. Click the app you want once, then ask again.",StopReason.WindowsRefused);
    }

    internal static void InspectPointer(IntPtr hwnd)
    {
        long request;
        lock(viewLock){request=++generation;current=null;}
        uint pid=Check(hwnd);
        var view=new View(hwnd,pid,Name(hwnd),Bounds(hwnd),GetDpiForWindow(hwnd),Monitors(),new());
        lock(viewLock){
            if(request!=generation)throw new OperationCanceledException();
            current=view;
        }
    }
    public static string Inspect(IntPtr hwnd,CancellationToken ct=default)=>InspectCore(hwnd,false,"",out _,ct);
    internal static string VisibleLabels(IntPtr hwnd)=>InspectCore(hwnd,true,"",out _);
    static string InspectCore(IntPtr hwnd,bool preview,string goal,out SeenControls seen,CancellationToken ct=default)=>
        InspectCore(hwnd,preview,goal,out seen,out _,ct,false);
    // Aside: a look before the sentence has ended. It never becomes the view that a request presses in, and it ends no other look.
    // Told gives its text once the request is known, because the words of the request decide which controls the text names first.
    static string InspectCore(IntPtr hwnd,bool preview,string goal,out SeenControls seen,out Func<string,string>? told,CancellationToken ct,bool aside)
    {
        told=null;
        ct.ThrowIfCancellationRequested();
        seen=SeenControls.None;
        long request=0;
        if(!preview && !aside)lock(viewLock){request=++generation;current=null;}
        uint pid=Check(hwnd);
        if(IsIconic(hwnd)) throw Error("Restore the target app before inspecting it.");
        var view=new View(hwnd,pid,Name(hwnd),Bounds(hwnd),GetDpiForWindow(hwnd),Monitors(),new());
        var notes=new List<string>();var states=new Dictionary<int,string>();
        var sb=new StringBuilder().AppendLine("Target: "+view.Title)
            .AppendLine($"Captured window: {Label(view.Layout,view.Bounds)} ({view.Bounds.Width} × {view.Bounds.Height} pixels). Display count: {view.Layout.Length}.")
            .AppendLine(preview?"":WindowList());
        var timer=Stopwatch.StartNew();
        try
        {
            var cache=new CacheRequest();
            foreach(var property in new[]{AutomationElement.NameProperty, AutomationElement.IsOffscreenProperty,
                AutomationElement.IsEnabledProperty, AutomationElement.IsPasswordProperty, AutomationElement.BoundingRectangleProperty,
                AutomationElement.ControlTypeProperty, AutomationElement.HasKeyboardFocusProperty, TogglePattern.ToggleStateProperty,
                SelectionItemPattern.IsSelectedProperty,AutomationElement.IsDialogProperty,
                AutomationElement.IsGridItemPatternAvailableProperty,AutomationElement.IsSelectionItemPatternAvailableProperty,
                AutomationElement.NativeWindowHandleProperty,AutomationElement.ClassNameProperty})
                cache.Add(property);
            QuietAction.Meet(hwnd);
            int pageItems=0;
            BorrowedName.Cache(cache);int borrowed=0;long spent=0;
            // A few dozen at most: each one can cost a call into the other app.
            // Together no longer than 0.3 seconds, or a slow app would have controls missing from the look.
            (string,BorrowedName.From) Borrow(AutomationElement a,string kind){
                if(preview || kind is not ("Button" or "SplitButton" or "MenuItem" or "TabItem" or "Hyperlink" or "CheckBox" or "RadioButton"))return ("",BorrowedName.From.Own);
                if(spent>300 || borrowed++>=60){view.Unnamed=true;return ("",BorrowedName.From.Own);}
                long from=timer.ElapsedMilliseconds;var name=BorrowedName.Of(a);spent+=timer.ElapsedMilliseconds-from;return name;
            }
            var root=AutomationElement.FromHandle(hwnd);
            AutomationElement? readPage=null; // The page that the browser part below has read already.
            if(ProcessName(pid) is "chrome" or "msedge" or "firefox" or "brave" or "vivaldi" or "opera"){
                using(cache.Activate()){
                    // The browser's own frame can hold small documents too, so the first one is not always the page.
                    var doc=preview?VisiblePage(root):ReadyPage(hwnd,root,ct);
                    if(doc!=null){
                        view.Page=MarkPage(doc);readPage=doc;
                        var types=new[]{ControlType.Button,ControlType.Hyperlink,ControlType.ComboBox,ControlType.Edit,ControlType.CheckBox,ControlType.RadioButton,ControlType.Image,ControlType.TabItem,ControlType.MenuItem,ControlType.TreeItem,ControlType.ListItem,ControlType.Slider,ControlType.Text,ControlType.SplitButton};
                        var roles=types.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t));
                        var filter=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                            new OrCondition(roles.Append(new PropertyCondition(AutomationElement.IsDialogProperty,true)).ToArray()));
                        var area=doc.Cached.BoundingRectangle;
                        var items=new List<Item>();
                        ct.ThrowIfCancellationRequested();
                        var inPage=doc.FindAll(TreeScope.Descendants,filter);
                        for(int looks=0;!preview && StillEmpty(doc,inPage,looks,ct);looks++)inPage=doc.FindAll(TreeScope.Descendants,filter);
                        foreach(AutomationElement a in inPage){
                            ct.ThrowIfCancellationRequested();
                            var c=a.Cached;var rect=c.BoundingRectangle;
                            if(!c.IsPassword && !c.IsEnabled && !string.IsNullOrWhiteSpace(c.Name) && Clickable(c.ControlType.ProgrammaticName.Replace("ControlType.","")))
                                view.Unusable.Add((Clean(c.Name,300),true));
                            if(c.IsPassword)view.Secret=true;
                            if(c.IsPassword||!c.IsEnabled||rect.IsEmpty||rect.Width<3||rect.Height<3||!area.Contains(rect.Left+rect.Width/2,rect.Top+rect.Height/2))continue;
                            if(a.GetCachedPropertyValue(AutomationElement.IsDialogProperty,true) is true){
                                NoteDialog(view,a,rect);
                                continue;
                            }
                            string kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                            if(kind=="Image" && (rect.Width<42 || rect.Height<35) && string.IsNullOrWhiteSpace(c.Name))continue;
                            if(kind=="Text"){
                                if(!string.IsNullOrWhiteSpace(c.Name)){
                                    notes.Add(Clean(c.Name??"",300));
                                    view.Captions.Add(new(a,kind,Clean(c.Name??"",300),rect));
                                }
                                continue;
                            }
                            if(kind=="ListItem" && rect.Height>area.Height*.45)continue;
                            string observedName=c.Name??"", label=Clean(observedName,72);
                            var source=BorrowedName.From.Own;if(label.Length==0)(label,source)=Borrow(a,kind);
                            if(label.Length==0 && kind is not ("Edit" or "ComboBox" or "Image"))continue;
                            items.Add(new(a,kind,label,rect){ObservedName=observedName,Source=source,Full=label.EndsWith('…')?Clean(observedName,300):""});
                        }
                        var rows=items.GroupBy(i=>((int)i.Rect.Left,(int)i.Rect.Top,(int)i.Rect.Width,(int)i.Rect.Height,i.Kind,i.Label)).Select(g=>g.First()).OrderBy(i=>i.Rect.Top).ThenBy(i=>i.Rect.Left);
                        view.Items.AddRange(rows);
                        pageItems=view.Items.Count;
                        view.InPage=view.Items.Count;
                        Took.Note("controls in the page: "+view.InPage);
                        foreach(var row in view.Items.Select((item,i)=>(item,i))){
                            if(row.item.Element.Cached.HasKeyboardFocus)states[row.i+1]=" [focused]";
                        }

                    }
                }
            }
            // An open menu is what the next step is about, so read it first and only once.
            int limit=preview?550:1600;
            var reader=new ChildReader(cache,()=>timer.ElapsedMilliseconds>=limit);
            var pending=new Queue<(AutomationElement Element,bool Bulk,bool Menu,bool Root)>(); // A root has no cached properties.
            var menus=preview?[]:OpenMenus(hwnd);
            foreach(var menu in menus)
                try{pending.Enqueue((AutomationElement.FromHandle(menu),Chromium(menu),true,true));}catch(ElementNotAvailableException){}
            pending.Enqueue((root,Chromium(hwnd),false,true));
            int visited=0;
            while(pending.Count>0 && timer.ElapsedMilliseconds<limit && visited<1200)
            {
                ct.ThrowIfCancellationRequested();
                var (parent,bulk,inMenu,isRoot)=pending.Dequeue();
                foreach(var a in reader.Read(parent,!isRoot && parent.Cached.ControlType==ControlType.Tab,bulk))
                {
                    ct.ThrowIfCancellationRequested();
                    if(menus.Length>0 && a.Cached.NativeWindowHandle is var own && own!=0 && menus.Contains((IntPtr)own))continue;
                    if(++visited>1200 || timer.ElapsedMilliseconds>=limit) break;
                    var c=a.Cached;
                    if(c.IsPassword)view.Secret=true;
                    if(c.IsPassword) continue;
                    // Windows has kinds that .NET does not know, such as the bar with buttons in File Explorer.
                    string kind=c.ControlType?.ProgrammaticName.Replace("ControlType.","")??"Group";
                    if((c.IsOffscreen || !c.IsEnabled) && Clickable(kind) && !string.IsNullOrWhiteSpace(c.Name))view.Unusable.Add((Clean(c.Name,300),!c.IsOffscreen));
                    // The frame around the short menu of Windows 11 says that it is off the screen. Its items know better.
                    // The same goes for the area of File Explorer's toolbar, and of each menu that it opens.
                    // The list of folders in File Explorer hangs on one entry without a place, called "Desktop".
                    if(c.IsOffscreen && !(inMenu && kind is ("Window" or "Pane" or "Menu")) && c.ClassName!="InputSiteWindowClass" &&
                        !(kind=="TreeItem" && c.BoundingRectangle.IsEmpty && !isRoot && parent.Cached.ControlType==ControlType.Tree)){if(!string.IsNullOrWhiteSpace(c.Name))view.Below.Add(Clean(c.Name,300));continue;}
                    if(kind is not ("Text" or "Image" or "Separator") && !(kind=="Document" && view.Items.Count>0 && !UnreadPage(a,readPage,Chromium(a,bulk)))){pending.Enqueue((a,Chromium(a,bulk),inMenu,false));}
                    if(c.IsOffscreen) continue;
                    var rect=c.BoundingRectangle;
                    if(!c.IsEnabled || rect.IsEmpty || rect.Width<2 || rect.Height<2) continue;
                    if(a.GetCachedPropertyValue(AutomationElement.IsDialogProperty,true) is true){
                        NoteDialog(view,a,rect);
                        continue;
                    }
                    string observedName=c.Name??"", label=Clean(observedName,72);
                    bool cell=a.GetCachedPropertyValue(AutomationElement.IsGridItemPatternAvailableProperty,true) is true;
                    if(kind=="Text") { if(label.Length>0){notes.Add(Clean(c.Name??"",300));view.Captions.Add(new(a,kind,Clean(c.Name??"",300),rect){Cell=cell});} continue; }
                    if(label.Length>0 && kind is "Group" or "Pane" or "Image" or "ToolBar")view.Frames.Add((Clean(observedName,300),rect));
                    if(kind is "Group" or "Pane" or "TitleBar" or "Separator" or "Image" or "ToolBar" or "MenuBar") continue;
                    var source=BorrowedName.From.Own;if(label.Length==0)(label,source)=Borrow(a,kind);
                    if(label.Length==0 && kind is not ("Edit" or "Document" or "ComboBox")) continue;
                    if(menus.Length>0 && view.Items.Any(i=>i.Kind==kind && i.Label==label && i.Rect==rect)) continue; // Two menu windows, or a menu and its window, can list the same item.
                    if(pageItems>0 && !inMenu || !isRoot && parent.Cached.ControlType==ControlType.TitleBar && WindowButtons.Frame(label))view.WindowOwn.Add(view.Items.Count+1);
                    view.Items.Add(new(a,kind,label,rect){ObservedName=observedName,Source=source,Full=label.EndsWith('…')?Clean(observedName,300):"",Cell=cell,
                        Selectable=a.GetCachedPropertyValue(AutomationElement.IsSelectionItemPatternAvailableProperty,true) is true});
                    string stateText=c.HasKeyboardFocus?" [focused]":"";
                    if(a.GetCachedPropertyValue(TogglePattern.ToggleStateProperty,true) is ToggleState state)stateText+=" ["+state+"]";
                    if(a.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true)stateText+=" [selected]";
                    if(stateText.Length>0)states[view.Items.Count]=stateText;

                }
            }
            // Nothing was left unread, and neither limit cut the walk short.
            view.Whole=pending.Count==0 && visited<=1200 && timer.ElapsedMilliseconds<1600;
            view.Cut=pending.Count>0 || visited>=1200 || timer.ElapsedMilliseconds>=(preview?550:1600);
            foreach(var a in ClassicMenuItems(hwnd,cache)){
                ct.ThrowIfCancellationRequested();
                string label=Clean(a.Cached.Name??"",72);var rect=a.Cached.BoundingRectangle;
                if(label.Length>0 && !view.Items.Any(i=>i.Kind=="MenuItem" && i.Label==label && i.Rect==rect))view.Items.Add(new(a,"MenuItem",label,rect));
            }
        }
        catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException)
        { sb.AppendLine("Some controls unavailable. Use the image."); }
        if(preview){
            if(view.Title!=Name(hwnd) || view.Bounds!=Bounds(hwnd))return "";
            return string.Join(" | ",view.Items.Where(i=>i.Kind is "TabItem" or "MenuItem" or "Button" or "ComboBox" or "Hyperlink" or "RadioButton" or "CheckBox" or "TreeItem" || i.Kind=="Edit" && SearchField(i.Label))
                .Select(i=>i.Label).Where(x=>x.Length is >=2 and <=52 && !Sensitive(x) && !Regex.IsMatch(x,@"[{}<>\r\n]|\d{6,}"))
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(24));
        }
        if(aside){
            ct.ThrowIfCancellationRequested();
            seen=Seen(view);string head=sb.ToString();
            told=words=>DescribeView(view,new StringBuilder(head),notes,words,states);
            return "";
        }
        lock(viewLock)
        {
            // A read that outlived its request must not become the current view.
            ct.ThrowIfCancellationRequested();
            if(request!=generation) throw new OperationCanceledException();
            current=view;
            seen=Seen(view);
        }
        return DescribeView(view,sb,notes,goal,states);
    }

    // A website can change its own title: an unread count, a price or a song.
    // The same loaded page at the same address is still the page that was inspected.
    internal sealed record PageMark(string Address,string Document);
    internal static bool SameView(string title,string now,PageMark? page,Func<PageMark?> current)=>
        title==now || page!=null && page==current();
    static PageMark? MarkPage(AutomationElement document){
        try{
            var address=Val(document);var id=string.Join(".",document.GetRuntimeId());
            return id.Length>0 && Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https"?new(address,id):null;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }
    static PageMark? CurrentPage(IntPtr h){
        try{return Browser(h)?MarkPage(WebPage(h)):null;}
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }

    static View RequireView(IntPtr hwnd)
    {
        var view=current;
        if(view==null || view.Window!=hwnd || view.Pid!=Check(hwnd) || !SameView(view.Title,Name(hwnd),view.Page,()=>CurrentPage(hwnd)) || Bounds(hwnd)!=view.Bounds ||
            GetDpiForWindow(hwnd)!=view.Dpi || !view.Layout.SequenceEqual(Monitors()))
            throw view!=null && view.Window==hwnd && view.Title!=Name(hwnd) && Bounds(hwnd)==view.Bounds?Error(TitleChanged,StopReason.TitleChanged):
                view!=null && view.Window==hwnd && Bounds(hwnd)!=view.Bounds?Error("That window moved or changed size while I was working. Please ask again.",StopReason.TargetChanged):
                Error("The window changed since inspection. Try again.");
        return view;
    }

    static Item? ResolveItem(IntPtr hwnd,string value,int x,int y,object? expectedView=null)
    {
        var view=RequireView(hwnd);
        InspectionGuard.RequireSame(expectedView,view);
        if(string.IsNullOrWhiteSpace(value))
        {
            if(x<0 || y<0 || x>1000 || y>1000) throw Error("Click outside the window.");
            return null;
        }
        if(!int.TryParse(value.TrimStart('#'),out int id) || id<1 || id>view.Items.Count)
            throw Error("That control is no longer available.");
        return view.Items[id-1];
    }

    internal static Point ActionPoint(AutomationElement node){
        try{
            var r=node.Current.BoundingRectangle;
            if(!node.Current.IsEnabled || node.Current.IsOffscreen || r.IsEmpty || r.Width<2 || r.Height<2)throw Error("The control is unavailable.");
            System.Windows.Point? hint=null;
            try{if(node.TryGetClickablePoint(out var cp))hint=cp;}
            // Something of an administrator lies over it. Take the middle; the checks right before the press say whether it is covered.
            catch(System.ComponentModel.Win32Exception){}
            var middle=PhysicalActionPoint(r,hint);
            return OwnSpot(node,r,middle)??middle;
        }catch(Exception e)when(GoneFromScreen(e)){throw Gone(node);}
    }
    // A control that was taken out of its window can still answer with its old name and size.
    // Windows then finds no way from it up to the desktop and fails in its own words
    // ("Value cannot be null. (Parameter 'element')"). Nothing is pressed, so say what happened.
    internal static bool GoneFromScreen(Exception e)=>e is ElementNotAvailableException or ArgumentNullException;
    internal static InvalidOperationException Gone(AutomationElement node){
        bool button=false;
        try{button=node.Current.ControlType==ControlType.Button;}catch(ElementNotAvailableException){}
        return Error((button?"That button":"That control")+" is gone. I stopped.",StopReason.TargetChanged);
    }
    // Chromium answers a hit test from its last result first and corrects itself later.
    const int HitSettleMs=60;
    sealed record SpotFound(string Id,System.Windows.Rect Box,Point Middle,Point Spot,long At);
    static volatile SpotFound? ownSpot;
    // Equal answers in a row, after the first one had time to be corrected.
    static AutomationElement? SettledHit(Point p,CancellationToken token,int answers=2){
        var at=new System.Windows.Point(p.X,p.Y);
        AutomationElement.FromPoint(at);
        AutomationElement? last=null;
        for(int i=0;i<answers;i++){
            if(token.WaitHandle.WaitOne(HitSettleMs))token.ThrowIfCancellationRequested();
            var hit=AutomationElement.FromPoint(at);
            if(hit==null || last!=null && !Automation.Compare(last,hit))return null;
            last=hit;
        }
        return last;
    }
    // The middle of a card or of a link over two lines often belongs to the page behind it. Then a spot counts that the
    // page itself gives to this very control: one of its words or pictures, or another part of its box.
    // When there is none, the middle stays, and the checks right before the press say that it is covered.
    // Chrome, Edge and the programs made with them first answer with a guess from the boxes, which has no gaps. Only the
    // answer after that counts here, or the gap between two lines looks like the link and is refused at the press.
    static Point? OwnSpot(AutomationElement node,System.Windows.Rect r,Point middle){
        try{
            bool guesses=node.Current.FrameworkId=="Chrome";
            string id=guesses?string.Join(".",node.GetRuntimeId()):"";
            if(guesses && ownSpot is {} known && known.Id==id && known.Box==r && known.Middle==middle && Environment.TickCount64-known.At<2500)return known.Spot;
            long started=Environment.TickCount64;
            Point Found(Point p){if(guesses)ownSpot=new(id,r,middle,p,Environment.TickCount64);return p;}
            // The first question starts the real look. Its answer is read after a moment, and has to come twice.
            bool Twice(Func<bool> own){
                if(!guesses)return own();
                own();Thread.Sleep(HitSettleMs);
                if(!own())return false;
                Thread.Sleep(HitSettleMs/2);
                return own();
            }
            if(Twice(()=>ReceivesNow(node,middle)))return Found(middle);
            bool Own(Point p)=>p.X>=r.Left && p.X<r.Right && p.Y>=r.Top && p.Y<r.Bottom &&
                Environment.TickCount64-started<1500 && Twice(()=>Mine(p));
            bool Mine(Point p){
                TopAt(p);OwnBar.StepAside(OwnBar.Over(p));
                var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
                for(int i=0;hit!=null && i<12;i++){
                    if(Automation.Compare(node,hit))return true;
                    // A box to tick, a button or a link inside the control does something of its own.
                    var kind=hit.Current.ControlType;
                    if(kind!=ControlType.Text && kind!=ControlType.Image && kind!=ControlType.Group && kind!=ControlType.Pane && kind!=ControlType.Custom)return false;
                    hit=TreeWalker.RawViewWalker.GetParent(hit);
                }
                return false;
            }
            var words=new System.Collections.Generic.List<Point>();
            var walker=TreeWalker.ControlViewWalker;
            void Look(AutomationElement parent,int depth){
                int seen=0;
                for(var part=walker.GetFirstChild(parent);part!=null && words.Count<5 && seen++<8;part=walker.GetNextSibling(part)){
                    var kind=part.Current.ControlType;var box=part.Current.BoundingRectangle;
                    if((kind==ControlType.Text || kind==ControlType.Image) && !part.Current.IsOffscreen && !box.IsEmpty && box.Width>=2 && box.Height>=2)
                        words.Add(PhysicalActionPoint(box,null));
                    else if(depth<3)Look(part,depth+1);
                }
            }
            Look(node,0);
            foreach(var p in words)if(Own(p))return Found(p);
            foreach(var (x,y) in new[]{(.25,.5),(.75,.5),(.5,.25),(.5,.75),(.12,.25),(.88,.75),(.12,.75),(.88,.25),(.97,.25),(.03,.75)}){
                var p=new Point((int)(r.Left+r.Width*x),(int)(r.Top+r.Height*y));
                if(Own(p))return Found(p);
            }
            if(guesses)ownSpot=new(id,r,middle,middle,Environment.TickCount64-1500); // Not searched again for a second.
        }
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or System.ComponentModel.Win32Exception){}
        return null;
    }
    internal static Point PhysicalActionPoint(System.Windows.Rect r,System.Windows.Point? hint)
    {
        if(r.IsEmpty || r.Width<2 || r.Height<2 || !double.IsFinite(r.Left) || !double.IsFinite(r.Top) ||
           !double.IsFinite(r.Right) || !double.IsFinite(r.Bottom) || r.Left<int.MinValue || r.Top<int.MinValue ||
           r.Right>int.MaxValue || r.Bottom>int.MaxValue)throw Error("Invalid control bounds. Inspect again.");
        // WPF rectangles include their far edges. A native pixel on that
        // edge can belong to the next control, including on a left display.
        if(hint is {} p && p.X>=r.Left && p.X<r.Right && p.Y>=r.Top && p.Y<r.Bottom){
            double x=Math.Clamp(Math.Round(p.X),Math.Ceiling(r.Left),Math.Ceiling(r.Right)-1);
            double y=Math.Clamp(Math.Round(p.Y),Math.Ceiling(r.Top),Math.Ceiling(r.Bottom)-1);
            return new((int)x,(int)y);
        }
        return new((int)Math.Floor(r.Left+r.Width/2),(int)Math.Floor(r.Top+r.Height/2));
    }
    // Browsers can guess their first answer and correct it on a later read.
    // Reading again clicks nothing, and something really in front is still refused.
    internal static bool Receives(AutomationElement node,Point p){
        for(int i=0;;i++){
            if(ReceivesNow(node,p))return true;
            if(i==2)return false;
            Thread.Sleep(40);
        }
    }
    static bool SameMenuItem(AutomationElement a,AutomationElement b){
        var one=a.Current;var two=b.Current;
        return one.ControlType==ControlType.MenuItem && two.ControlType==ControlType.MenuItem && one.ProcessId==two.ProcessId &&
            one.Name is {Length:>0} && one.Name==two.Name && !one.BoundingRectangle.IsEmpty && one.BoundingRectangle==two.BoundingRectangle;
    }
    internal static bool ReceivesNow(AutomationElement node,Point p){
        if(!node.Current.IsEnabled || node.Current.IsOffscreen || !node.Current.BoundingRectangle.Contains(p.X,p.Y))return false;
        TopAt(p);OwnBar.StepAside(OwnBar.Over(p));
        var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
        var first=hit;
        for(int i=0;hit!=null && i<12;++i){
            if(Automation.Compare(node,hit))return true;
            // Qt programs such as VLC sometimes give the same control a second time under another number.
            if(SameControl(node,hit))return true;
            // Some programs answer with the whole menu bar for a point on one of its menus.
            if(i==0 && node.Current.ControlType==ControlType.MenuItem && hit.Current.ControlType==ControlType.MenuBar &&
               TreeWalker.ControlViewWalker.GetParent(node) is {} bar && Automation.Compare(bar,hit))return true;
            // Programs made with an older Qt list an open menu twice, and Windows gives the two copies different numbers.
            if(SameMenuItem(node,hit))return true;
            // Firefox answers with its whole right-click menu for a point on one of the entries.
            if(i==0 && node.Current.ControlType==ControlType.MenuItem && hit.Current.ControlType==ControlType.Menu && hit.Current.ProcessId==node.Current.ProcessId && TreeWalker.ControlViewWalker.GetParent(node) is {} list &&
               (Automation.Compare(list,hit) || Inside(node,hit) || TreeWalker.ControlViewWalker.GetParent(hit) is {} outer && Automation.Compare(list,outer)))return true;
            if(hit.Current.ControlType==ControlType.Button || hit.Current.ControlType==ControlType.Hyperlink)
                // Words or a picture inside a link: the browser may answer with the link itself.
                return (node.Current.ControlType==ControlType.Text || node.Current.ControlType==ControlType.Image) && Inside(node,hit);
            hit=TreeWalker.RawViewWalker.GetParent(hit);
        }
        if(first!=null && (ToolbarOfExplorer(node,first,p) || InTitleRow(node,first,p) || MenuOfFirefox(node,first,p) || SamePart(node,first,p)))return true;
        NoteInFront(p);
        return false;
    }
    // Pages draw a tick box, a switch or an icon beside the real control and lay it over that. The drawing and the
    // control stand together in one small box that holds no other control, so nothing different is in front. A link has its own
    // rules: beside it can be ordinary text.
    // What reaches out of that box, or can be pressed under another name, still counts as something else.
    static bool SamePart(AutomationElement node,AutomationElement hit,Point p){
        var c=node.Current;var kind=c.ControlType;var over=hit.Current;
        if(c.FrameworkId is not ("Chrome" or "Gecko") || kind!=ControlType.CheckBox && kind!=ControlType.RadioButton && kind!=ControlType.Button && kind!=ControlType.Edit && kind!=ControlType.ComboBox)return false;
        if(over.ControlType!=ControlType.Text && over.ControlType!=ControlType.Image && over.ControlType!=ControlType.Group)return false;
        if(Inside(node,hit,64))return false; // What the control stands in is no drawing over it.
        static bool In(System.Windows.Rect a,System.Windows.Rect b)=>a.Left>=b.Left-2 && a.Top>=b.Top-2 && a.Right<=b.Right+2 && a.Bottom<=b.Bottom+2;
        var box=TreeWalker.RawViewWalker.GetParent(node);
        for(int i=0;box!=null && i<4;i++,box=TreeWalker.RawViewWalker.GetParent(box)){
            var b=box.Current;var area=b.BoundingRectangle;
            if(b.ControlType!=ControlType.Group && b.ControlType!=ControlType.Text && b.ControlType!=ControlType.ListItem && b.ControlType!=ControlType.Custom ||
               area.IsEmpty || area.Height>Math.Max(120,c.BoundingRectangle.Height*3))return false;
            if(!Inside(hit,box))continue;
            if(!In(over.BoundingRectangle,area) || OtherPress(node,hit,box))return false;
            foreach(AutomationElement other in box.FindAll(TreeScope.Descendants,Condition.TrueCondition)){
                var k=other.Current.ControlType;
                if((k==ControlType.Button || k==ControlType.Hyperlink || k==ControlType.CheckBox || k==ControlType.RadioButton || k==ControlType.Edit || k==ControlType.ComboBox || k==ControlType.MenuItem || k==ControlType.TabItem) &&
                   !Automation.Compare(other,node))return false;
            }
            return true;
        }
        return false;
    }
    // Something that can be pressed lies anywhere between the topmost piece and the shared box, and it isn't this control by
    // name. The word "Delete" in a clickable box over "Archive" is one. Only a tick box may have a drawing that can be pressed and has no name.
    static bool OtherPress(AutomationElement node,AutomationElement hit,AutomationElement box){
        string own=(node.Current.Name??"").Trim();bool press=false,other=false,named=false;
        for(var at=hit;at!=null && !Automation.Compare(at,box);at=TreeWalker.RawViewWalker.GetParent(at)){
            var c=at.Current;string said=(c.Name??"").Trim();
            if(c.IsKeyboardFocusable)return true;
            press|=at.TryGetCurrentPattern(InvokePattern.Pattern,out _);
            if(said.Length>0){named=true;other|=own.Length==0 || !said.Contains(own,StringComparison.OrdinalIgnoreCase);}
        }
        var kind=node.Current.ControlType;
        return press && (other || !named && kind!=ControlType.CheckBox && kind!=ControlType.RadioButton);
    }
    // Firefox's menus are small windows of their own. Asked what is at a point in one, Windows names only the whole menu.
    // A page can't make such a window, and what a page draws never counts, also not the page of an extension.
    static bool MenuOfFirefox(AutomationElement node,AutomationElement menu,Point p){
        var c=menu.Current;
        if(c.ControlType!=ControlType.Group || c.ClassName is not {} kind || !kind.Split(' ').Contains("cui-widget-panel") || ProcessName((uint)c.ProcessId)!="firefox" || node.Current.ControlType!=ControlType.Button)return false;
        var name=new StringBuilder(120);GetClassName(WindowFromPoint(p),name,name.Capacity);
        if(name.ToString()!="MozillaDropShadowWindowClass")return false;
        // An extension's own small window is one of these too, and what stands in it is a page.
        var up=TreeWalker.RawViewWalker.GetParent(node);
        for(int i=0;up!=null && i<24;i++,up=TreeWalker.RawViewWalker.GetParent(up)){
            if(up.Current.ControlType==ControlType.Document)return false;
            if(Automation.Compare(up,menu))return true;
        }
        return false;
    }
    // Newer Windows programs put buttons where the title bar is. Asked what is at a point there, Windows names only the
    // window itself, never the button. Anything in front of the button would be named instead. The press goes to the button by name.
    static bool InTitleRow(AutomationElement node,AutomationElement hit,Point p){
        var window=hit.Current;
        if(window.ControlType!=ControlType.Window || window.ClassName is not ("XamlWindow" or "WinUIDesktopWin32WindowClass"))return false;
        if(!node.Current.IsEnabled || node.Current.ControlType!=ControlType.Button && node.Current.ControlType!=ControlType.ComboBox && node.Current.ControlType!=ControlType.SplitButton)return false;
        nint top=GetAncestor(WindowFromPoint(p),2);
        return top!=0 && window.NativeWindowHandle==(int)top && p.Y-window.BoundingRectangle.Top<96*Math.Max(1,GetDpiForWindow(top)/96.0) && Inside(node,hit) &&
            // A question that is open inside the window lies over this row too, and Windows still names only the window.
            !UnderBox(node,hit);
    }
    // The same program, kind and place to the pixel, and no other name. Two controls can't share that.
    static bool SameControl(AutomationElement a,AutomationElement b){
        var one=a.Current;var two=b.Current;
        return one.ProcessId==two.ProcessId && one.ControlType==two.ControlType && one.ControlType==ControlType.MenuItem && one.BoundingRectangle==two.BoundingRectangle && one.BoundingRectangle.Width>0 && (one.Name==two.Name || string.IsNullOrEmpty(two.Name));
    }
    // File Explorer's toolbar is a small window of its own. Asked what is at a point in it, Windows names only that
    // whole area, never the button. Then the area has to be the one that holds this button, with nothing in front of it.
    // In Paint, Photos and Notepad that area is the whole window, so a box with a question can lie over the button in it.
    static bool UnderBox(AutomationElement node,AutomationElement area)=>
        area.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Window),new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))
            .Cast<AutomationElement>().Any(box=>!Inside(node,box));
    // The toolbar itself, and the menus that it opens.
    static bool ExplorerArea(string name)=>name is "InputSiteWindowClass" or "Microsoft.UI.Content.DesktopChildSiteBridge" or "Microsoft.UI.Content.PopupWindowSiteBridge";
    static bool ToolbarOfExplorer(AutomationElement node,AutomationElement area,Point p){
        string program=ProcessName((uint)node.Current.ProcessId);
        if(program is not ("explorer" or "mspaint" or "photos" or "notepad" or "snippingtool") || !ExplorerArea(area.Current.ClassName))return false;
        var name=new StringBuilder(120);GetClassName(WindowFromPoint(p),name,name.Capacity);
        if(!ExplorerArea(name.ToString()))return false;
        // The explanation of a button is a window that can reach over the button itself. Nothing in it can be pressed.
        if(Inside(node,area))return program=="explorer" || area.Current.ClassName=="Microsoft.UI.Content.PopupWindowSiteBridge" || !UnderBox(node,area);
        nint top=GetAncestor(WindowFromPoint(p),2);
        if(!PopupOf(GetAncestor(top,3),top))return false;
        if(FastDesk.TipOnly(top))return program=="explorer" || !UnderBox(node,AutomationElement.FromHandle(GetAncestor(top,3)));
        // The buttons of the small panel at the end of the toolbar say that they belong to the toolbar. The panel holds them all the same.
        var c=node.Current;
        return AutomationElement.FromHandle(top).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.NameProperty,c.Name),new PropertyCondition(AutomationElement.ControlTypeProperty,c.ControlType)))
            .Cast<AutomationElement>().Any(a=>a.Current.BoundingRectangle==c.BoundingRectangle);
    }
    // What took the place of a control that counted as covered: kinds and window classes, never words from the screen.
    internal static string LastInFront="";
    static void NoteInFront(Point p){
        try{
            var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));var kinds=new System.Collections.Generic.List<string>();
            for(int i=0;hit!=null && i<4;i++,hit=TreeWalker.RawViewWalker.GetParent(hit))kinds.Add(hit.Current.ControlType.ProgrammaticName.Replace("ControlType.","")+" "+hit.Current.ClassName);
            LastInFront=string.Join(" < ",kinds)+" · window "+AutomationClass(TopAt(p));
        }catch(Exception e)when(e is ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException){LastInFront=e.GetType().Name;}
    }
    static bool Inside(AutomationElement node,AutomationElement owner,int levels=8){
        var up=TreeWalker.RawViewWalker.GetParent(node);
        for(int i=0;up!=null && i<levels;i++,up=TreeWalker.RawViewWalker.GetParent(up))
            if(Automation.Compare(up,owner))return true;
        return false;
    }
    internal static bool RankingStable<T>(T[] peers,T selected,Func<T,bool> unchanged,CancellationToken token)
    {
        foreach(var peer in peers){
            token.ThrowIfCancellationRequested();
            if(!unchanged(peer))return false;
        }
        token.ThrowIfCancellationRequested();
        return unchanged(selected);
    }
    // An ad or a new message can push a control a little. Same size, nearby.
    internal static bool Nudged(double x,double y,double width,double height)=>
        (x!=0 || y!=0 || width!=0 || height!=0) && Math.Abs(x)<=300 && Math.Abs(y)<=300 && Math.Abs(width)<=1 && Math.Abs(height)<=1;
    static bool SmallMove(System.Windows.Rect from,System.Windows.Rect to)=>!from.IsEmpty && !to.IsEmpty &&
        Nudged(to.Left-from.Left,to.Top-from.Top,to.Width-from.Width,to.Height-from.Height);
    // A press that lasts, by the control's own name: Send, Delete, Buy or a password, a command
    // that adds, books, prints or changes something, and a control without a name.
    internal static bool PressLasts(string kind,string label)=>label.Length==0 || LastingEffect(label) || FormatsDisk(kind,label) || UnclearCommand(kind,label) ||
        Regex.IsMatch(ControlName(label),@"\b(?:add|create|schedule|finish|complete|decline|leave|like|update|sync|import|export|print|sign|enroll|book|reserve|place|renew|change|retry|lock|pin|rename|move|archive|merge)\b",Meaning);
    // Only before anything is sent, and only the very same control. Everything else about
    // it must match, and the caller still checks the new place before the click. A choice
    // made by position, nearby words or the pointer is never followed. Neither is a control
    // whose press lasts: its press stops, so the next look finds it in its new place.
    static Item? Follow(View view,Item item){
        if(view.PointedAt!=null || view.Reference!=null || view.RankedPeers.Length>0 || view.TwinItems.Length>0 ||
           item.Kind is "Image" or "Document" || item.Cell || item.Caption.Length>0 || PressLasts(item.Kind,Named(item)))return null;
        try{
            var rect=item.Element.Current.BoundingRectangle;
            if(!SmallMove(item.Rect,rect) || !view.Bounds.Contains((int)(rect.Left+rect.Width/2),(int)(rect.Top+rect.Height/2)))return null;
            // A recycled row can keep its name and lead somewhere else.
            bool bound=view.BoundLink is {} link && ReferenceEquals(link.Link,item);
            if(item.Kind=="Hyperlink" && (!bound || Val(item.Element)!=view.BoundLink!.Value.Url))return null;
            int at=view.Items.FindIndex(i=>ReferenceEquals(i,item));
            var moved=item with{Rect=rect};
            if(at<0 || !Unchanged(moved))return null;
            view.Items[at]=moved;
            if(ReferenceEquals(view.Named,item))view.Named=moved;
            if(bound)view.BoundLink=(moved,view.BoundLink!.Value.Url);
            return moved;
        }catch(ElementNotAvailableException){return null;}
    }
    // A programmer's word is good enough to find an icon, never to press it unasked. A label tied to it can name the field
    // beside it. A link and a number on the board take any name that isn't known as lasting: a borrowed one must be known as harmless.
    static bool BorrowedAsks(View view,Item item){
        if(item.Source is BorrowedName.From.Id or BorrowedName.From.Label || view.Unnamed)return true;
        if(item.Kind!="TabItem" && !OrdinaryClick("Button",item.Label,"click "+item.Label))return true;
        var c=item.Element.Current;
        return BorrowedRisk(item.Label,c.AutomationId??"",c.HelpText??"");
    }
    // The id and the rest of the help text can say more than the name does.
    internal static bool BorrowedRisk(string label,string id,string help){
        string flat=PlainFlat(Regex.Replace(id,@"[\d_\-]+"," ")),all=Clean(help,4000);
        string rest=all.StartsWith(label,StringComparison.OrdinalIgnoreCase)?all[label.Length..]:all;
        return new[]{label,flat,all}.Any(t=>t.Length>0 && (LastingEffect(t) || riskyId.IsMatch(PlainFlat(t)))) || Says(rest).Length>0;
    }
    static bool Unchanged(Item item)
    {
        try{
            var c=item.Element.Current;
            return !c.IsPassword && c.IsEnabled && !c.IsOffscreen && c.BoundingRectangle==item.Rect &&
                (item.ObservedName is {} original ? (c.Name??"")==original :
                    Clean(c.Name??"",72)==item.Label && (item.Full.Length==0 || Clean(c.Name??"",300)==item.Full)) &&
                c.ControlType.ProgrammaticName=="ControlType."+item.Kind &&
                (item.Source==BorrowedName.From.Own || BorrowedName.Of(item.Element,true)==(item.Label,item.Source));
        }catch(ElementNotAvailableException){return false;} // Removed, or scrolled out of a virtual list.
    }
    internal static (int X,int Y) Normalize(Rectangle b,Point point)
    {
        if(!b.Contains(point))throw Error("The control is outside this window.");
        return ((int)Math.Round((point.X-b.Left)*1000d/Math.Max(1,b.Width-1)),
                (int)Math.Round((point.Y-b.Top)*1000d/Math.Max(1,b.Height-1)));
    }
    static string ItemAt(View view,Point point)
    {
        var hit=new System.Windows.Point(point.X,point.Y);
        var candidates=view.Items.Where(i=>i.Kind!="Document" && i.Rect.Contains(hit)).ToArray();
        // A browser may expose the hovered element outside the bounded tree.
        var element=AutomationElement.FromPoint(hit);
        for(int level=0;level<6 && element!=null;level++)
        {
            foreach(var candidate in candidates)
                if(Automation.Compare(element,candidate.Element) && Unchanged(candidate) && InWindow(view.Window,element))
                    return (view.Items.IndexOf(candidate)+1).ToString();
            var c=element.Current;
                if(c.NativeWindowHandle==view.Window.ToInt64())break;
                var type=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                if(type is "Edit" or "Hyperlink" or "Button" or "TabItem" or "MenuItem" or "ComboBox" or "ListItem" or "TreeItem"){
                    if(c.IsPassword || !c.IsEnabled || c.IsOffscreen || !c.BoundingRectangle.Contains(hit) ||
                       !InWindow(view.Window,element) || view.Items.Count>8192)return "";
                    string observedName=c.Name??"";
                    view.Items.Add(new(element,type,Clean(observedName,72),c.BoundingRectangle){ObservedName=observedName});
                    return view.Items.Count.ToString();
                }
            element=TreeWalker.RawViewWalker.GetParent(element);
        }
        return "";
    }
    internal static (string Value,int X,int Y) PointedTarget(IntPtr h)
    {
        var view=RequireView(h);
        if(!GetCursorPos(out var p) || !view.Bounds.Contains(p) || TopAt(p)!=h)
            throw Error("Point inside the chosen app, then say “click here”.");
        var id=ItemAt(view,p);
        var (x,y)=Normalize(view.Bounds,p);
        return (id,x,y);
    }
    // A model point can only become automatic when the directly named control
    // is both in the inspected tree and still under that physical location.
    internal static string GroundPoint(IntPtr h,int x,int y,string goal)
    {
        var view=RequireView(h);
        var p=ImagePoint(view.Bounds,x,y);
        if(TopAt(p)!=h)return "";
        var id=ItemAt(view,p);
        if(id=="" || ResolveItem(h,id,0,0) is not Item item || !(Named(goal,item.Label) || DirectLabel(goal)==ControlName(item.Label) || item.Kind=="Button" && PlaybackRequest(goal) is {Length:>0} media && PlaybackLabel(item.Label)==media))return "";
        return id;
    }
    static string ControlName(string text)
    {
        var name=Regex.Replace(Words(text),@" (?:keyboard shortcut )?(?:(?:ctrl|control|alt|shift|windows) )+(?:[a-z0-9]|f\d\d?|plus|minus|left|right|up|down|enter|tab|space|comma|esc)$","");
        name=Regex.Replace(name,@" (?:tab|button|link|menu item|check box|checkbox|radio button|combo box|option|text field|edit field|text box)$","");
        return name switch {
            "more settings" or "additional options"=>"more options",
            "closed captions" or "subtitles"=>"captions",
            "full screen mode" or "fullscreen"=>"full screen",
            "theatre mode"=>"theater mode",
            _=>name
        };
    }
    const string Position=@"(?:leftmost|rightmost|first|second|third|fourth|last|top|bottom|left|right)";
    static string PositionIn(string goal){
        var direction=Regex.Match(Words(goal),@"\b(?:click|press|tap|hit|select|choose)(?: on)?(?: the)? ("+Position+@") (?!arrow\b|click\b)|\b(?:on|at|from) the ("+Position+@")(?: please| for me)?$");
        return direction.Groups[1].Success?direction.Groups[1].Value:direction.Groups[2].Value;
    }
    internal static string NamedLink(string goal){
        if(Intent.IsDiscussion(goal))return "";
        string q=Words(Actions.CommandText(goal));
        var match=Regex.Match(q,@"^(?:follow|visit|open|click(?: on)?|select|tap(?: on)?|choose|go to|take me to|show me) (?:the )?(?:(?:link|article|headline|thumbnail|image|picture|photo|result) (?:titled|named|called|labelled|labeled|that (?:reads|says)|with the title|for) (.+?)|(.+?) (?:link|thumbnail|image|picture|photo|headline|article))$");
        if(!match.Success)return "";
        string title=match.Groups[1].Success?match.Groups[1].Value:match.Groups[2].Value;
        if(title.Length is <2 or >140 || Regex.IsMatch(title,@"\b(?:dont|not|never|except|instead|then|without|or|and (?:open|press|click|delete|send|buy|type|go|download|install))\b"))return "";
        return title;
    }
    internal static string? LinkDestination(IntPtr h,string value){
        if(!Browser(h) || !int.TryParse(value,out int n))return null;
        var v=RequireView(h);
        if(n<1 || n>v.Items.Count || v.Items[n-1] is not {Kind:"Hyperlink"} link)return null;
        var url=Val(link.Element);
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo!="")return null;
        v.BoundLink=(link,url);
        return url==Val(WebPage(h))?null:url;
    }
    internal static bool Arrived(IntPtr h,string url,CancellationToken token){
        var clock=Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<3500){
            token.ThrowIfCancellationRequested();
            try{if(Val(WebPage(h))==url)return true;}
            catch(Exception ex)when(ex is InvalidOperationException or ElementNotAvailableException or COMException){}
            token.WaitHandle.WaitOne(100);
        }
        return false;
    }
    internal static string DirectLabel(string goal)
    {
        goal=FluentAction(goal);
        if(AtPointer(goal))return "";
        if(RequestedMonitor(goal)!=null){
            // "Click second monitor" can also mean a control with that name.
            goal=Regex.Replace(Words(goal),@"^on "+DisplayName+@" |(?<!^(?:click|press|tap|hit|select|choose|pick)) on "+DisplayName+@"(?= please$| for me$|$)","");
        }
        if(NamedLink(goal) is {Length:>0} named)return named;
        if(PlaybackRequest(goal) is {Length:>0} playback)return playback;
        var m=Regex.Match(Words(goal),@"^(?:(?:hey |drew )?orbit |please |actually |okay |so |now |just |go ahead and |i (?:need|want) you to |i d like you to |(?:could|can|would|will) you )*(?:(?:click|press|tap|hit|select|choose|pick)(?: on)? |(?:switch to|take me to|bring up|go to|open) (?=.+ (?:tab|button|link|menu|panel|option)\b))(?:the )?(.+?)(?: please| for me| real quick| right now)?$");
        if(!m.Success || Regex.IsMatch(m.Groups[1].Value,@"\b(?:then|after|and|before|or|except|not|don t|without|instead of)\b"))return QuotedName(goal);
        var target=m.Groups[1].Value;
        var position=PositionIn(goal);
        if(position.Length>0){
            target=Regex.Replace(target,@"^"+position+@" | (?:on|at|from) the "+position+@"$","");
        }
        target=Regex.Replace(target,@"^(?:one|tab|button|option|link|menu item|box|field) (?:named|called|labelled|labeled|that says|that reads|with the (?:name|label)|for) ","");
        return ControlName(target);
    }
    static int LabelScore(string requested,string label){
        string name=ControlName(label);
        if(TooShort(name) || TooShort(requested))return 0;
        if(ExactName(requested,label))return 4;
        if(Sensitive(label) || requested.Length<4 || name.Length>70)return 0;
        if(name.StartsWith(requested+" ",StringComparison.Ordinal))return 3;
        if((" "+name+" ").Contains(" "+requested+" ",StringComparison.Ordinal))return 2;
        var terms=requested.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return terms.Length>=2 && terms.All(t=>(" "+name+" ").Contains(" "+t+" ",StringComparison.Ordinal))?1:0;
    }
    internal static bool ClickComplete(string goal,string description)
    {
        string label=DirectLabel(goal);
        bool place=label.Length==0 && NamedView(goal).Length>0;
        var match=Regex.Match(description,@"^Click \w+ “([^”]+)” in ");
        var nearby=NearbyMatch(goal);
        if(nearby.Success && match.Success && ControlName(nearby.Groups[1].Value)==ControlName(match.Groups[1].Value))return true;
        if(match.Success){
            string clicked=match.Groups[1].Value;
            if(label.Length==0 && !Operator.Sequence(goal) && WholePick(goal,clicked))return true;
            if(place)return ExactName(NamedView(goal),clicked);
            if(label.Length==0 && !Operator.Sequence(goal) && SaidFit(goal,ControlName(clicked)))return true;
            string whole=label.Length>0?label:LiteralName(goal);
            if(whole.Length>0 && (whole==Words(clicked) || ExactName(whole,clicked)))return true;
            if(clicked.Length>70 && clicked.EndsWith('…') && whole.StartsWith(Words(clicked)+" ",StringComparison.Ordinal))return true;
            var plain=Regex.Replace(label,@" (?:menu|(?:(?:text|edit|entry|input|tick) )?(?:field|box|input|toggle|switch))$","");
            if(plain!=label && LabelScore(plain,clicked)==4 || NamedPress.ToolNamed(label,ControlName(clicked)) || Places(label).Any(p=>LabelScore(p.Name,clicked)==4))return true;
        }
        return label.Length>0 && match.Success && (LabelScore(label,match.Groups[1].Value)>0 ||
            PlaybackRequest(goal)==label && PlaybackLabel(match.Groups[1].Value)==label);
    }
    // Directional requests supply one axis only. Never use the other
    // axis or UI Automation enumeration order to settle a tie.
    internal static int DirectionalIndex(System.Windows.Rect[] bounds,string direction)
    {
        bool horizontal=direction is "left" or "leftmost" or "right" or "rightmost";
        if(!horizontal && direction is not ("top" or "bottom"))return -1;
        bool maximum=direction is "right" or "rightmost" or "bottom";
        double best=double.NegativeInfinity;
        int index=-1;
        for(int i=0;i<bounds.Length;i++){
            var r=bounds[i];
            if(r.IsEmpty || r.Width<=0 || r.Height<=0)return -1;
            double center=horizontal?r.Left+r.Width/2:r.Top+r.Height/2;
            if(!double.IsFinite(center))return -1;
            double score=maximum?center:-center;
            if(score>best){best=score;index=i;}
            else if(score==best)index=-1;
        }
        return index;
    }

    internal static string DirectClick(IntPtr h,string goal)=>DirectClick(h,goal,out _);
    internal static string DirectClick(IntPtr h,string goal,out string clarification)
    {
        var view=current;
        var id=ResolveDirectClick(h,goal,out clarification);
        if(id==""){
            if(clarification=="" && view?.Window==h && view.DialogVisible && DirectLabel(goal)!="" && !Intent.IsDiscussion(goal))
                clarification="A dialog is open. I couldn’t find that control. Which option in the dialog do you want?";
            return "";
        }
        return ConfirmDirectClick(h,view,id,out clarification);
    }
    static string ResolveDirectClick(IntPtr h,string goal,out string clarification)
    {
        clarification="";
        string label=DirectLabel(goal);
        if(Intent.IsDiscussion(goal))return "";
        // A quoted name that holds "and", "not" or "don't" is found like a spoken one: as the whole name of one control.
        if(label.Length==0 || label==QuotedName(goal) && LiteralName(goal).Length>0)return LiteralName(goal).Length==0?"":LiteralTarget(RequireView(h),goal);
        if(Regex.IsMatch(label,@"^(?:image|photo|picture|thumbnail)$")){
            var images=RequireView(h).Items.Where(i=>i.Kind=="Image").OrderByDescending(i=>i.Rect.Width*i.Rect.Height).ToArray();
            // A drawn app lists no picture. The look at the screen can still find one.
            if(images.Length==0)return "";
            if(images.Length>1 && images[0].Rect.Width*images[0].Rect.Height<images[1].Rect.Width*images[1].Rect.Height*2){
                var biggest=images.Where(i=>i.Rect.Width*i.Rect.Height*2>=images[0].Rect.Width*images[0].Rect.Height).ToArray();
                if(Settle(RequireView(h),goal,biggest,out clarification) is not {} chosen)return "";
                images[0]=chosen;
            }
            var v=RequireView(h);v.Named=images[0];v.NamedGoal=goal;
            return (v.Items.IndexOf(images[0])+1).ToString();
        }
        var view=RequireView(h);
        if(ContextualTarget(view,goal,out var contextId,out clarification))return contextId;
        var namedLink=NamedLink(goal);
        if(namedLink.Length>0){
            var links=view.Items.Where(i=>i.Kind=="Hyperlink" && Words(i.Label)==namedLink).ToArray();
            if(links.Length==0){clarification="I could not verify a visible link with that title.";return "";}
            if(links.Length>1){if(Settle(view,goal,links,out clarification) is not {} chosen)return "";links=[chosen];}
            if(!Unchanged(links[0])){clarification="The link changed. Please choose again.";return "";}
            view.Named=links[0];view.NamedGoal=goal;
            return (view.Items.IndexOf(links[0])+1).ToString();
        }
        var media=PlaybackRequest(goal);
        var kind=Regex.Match(Words(goal),@"\b(tab|button|link|text box|text field|check box|checkbox|menu item)\b").Value switch{
            "button"=>"Button","link"=>"Hyperlink","tab"=>"TabItem","text field" or "text box"=>"Edit",
            "check box" or "checkbox"=>"CheckBox","menu item"=>"MenuItem",_=>""
        };
        var ranked=view.Items
            .Where(i=>Clickable(i.Kind))
            .Select(i=>(i,score:media.Length>0?(i.Kind=="Button" && PlaybackLabel(i.Label)==label?4:0):LabelScore(label,Named(i))))
            .Where(p=>p.score>0).ToArray();
        int high=ranked.Length==0?0:ranked.Max(p=>p.score);
        var direction=PositionIn(goal);
        if(media.Length==0){
            if(high<4 && label.EndsWith(" menu",StringComparison.Ordinal)){
                string menu=label[..^5];
                var menus=view.Items.Where(i=>(i.Kind=="MenuItem" || i.Kind is "Button" or "ComboBox" &&
                    i.Element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out _)) && LabelScore(menu,Named(i))==4).ToArray();
                if(menus.Length>0){ranked=menus.Select(i=>(i,score:4)).ToArray();high=4;}
            }
            // "The newsletter box" is the check box Newsletter when no field has that name.
            if(high<4 && Regex.Match(label,@"^(.{2,}) (?:box|tick ?box|toggle|switch)$") is {Success:true} ticked && !view.Items.Any(i=>Field(i) && LabelScore(ticked.Groups[1].Value,Named(i))==4)){
                var boxes=view.Items.Where(i=>i.Kind=="CheckBox" && LabelScore(ticked.Groups[1].Value,Named(i))==4).ToArray();
                if(boxes.Length>0){ranked=boxes.Select(i=>(i,score:4)).ToArray();high=4;}
            }
            // "The eraser tool" is the button Eraser.
            if(high<4 && label.EndsWith(" tool",StringComparison.Ordinal)){
                var tools=view.Items.Where(i=>i.Kind is "Button" or "RadioButton" or "CheckBox" or "MenuItem" or "TabItem" or "ListItem" && NamedPress.ToolNamed(label,ControlName(Named(i)))).ToArray();
                if(tools.Length>0){ranked=tools.Select(i=>(i,score:4)).ToArray();high=4;}
            }
            // "The red color" is the entry Red.
            if(high<4 && Regex.Match(label,"^((?:(?:light|dark|bright|pale|deep) )?(?:red|orange|yellow|green|blue|purple|violet|indigo|pink|brown|black|white|gr[ae]y|gold|silver|turquoise|teal|cyan|magenta|lime|navy|maroon|olive|beige|lavender|rose|tan)) colou?r$") is {Success:true} shade){
                var shades=view.Items.Where(i=>i.Kind is "Button" or "RadioButton" or "ListItem" or "MenuItem" && ControlName(Named(i))==shade.Groups[1].Value).ToArray();
                if(shades.Length>0){ranked=shades.Select(i=>(i,score:4)).ToArray();high=4;}
            }
            var exact=ranked.Where(p=>p.score==4).Select(p=>p.i).ToArray();
            if(direction.Length==0 && exact.All(Field) && FieldTarget(view,goal,label,exact,out var field,out clarification))return field;
            if(high<4){
                if(direction.Length==0 && (PlacedTarget(view,goal,label,out var other,out clarification) ||
                    CellTarget(view,goal,label,out other,out clarification)))return other;
                // The named control exists, so a similar name is not what was meant.
                foreach(var (name,off) in view.Unusable)
                    if(LabelScore(label,name)==4 && SameMarks(goal,name)){
                        clarification=off?"That control is turned off right now.":"That control is out of view. Scroll to it and ask again.";
                        return "";
                    }
            }
            var signed=ranked.Where(p=>SameMarks(goal,Named(p.i))).ToArray();
            if(ranked.Length>0 && signed.Length==0){
                if(Settle(view,goal,ranked.OrderByDescending(p=>p.score).Select(p=>p.i).ToArray(),out clarification,3,ask:true) is not {} chosen)return "";
                signed=ranked.Where(p=>ReferenceEquals(p.i,chosen)).ToArray();
            }
            ranked=signed;
            if(ranked.Length>0)high=ranked.Max(p=>p.score);
        }
        if(ranked.Length==0)return "";
        var matches=ranked.Where(p=>p.score==high).Select(p=>p.i).ToArray();
        if(kind.Length>0 && matches.Any(i=>i.Kind==kind))matches=matches.Where(i=>i.Kind==kind).ToArray();
        else if(media.Length==0){
            var fitting=matches.Where(i=>RoleFits(i,goal,label)).ToArray();
            if(fitting.Length==0){
                if(Settle(view,goal,matches,out clarification,high,ask:true) is not {} chosen)return "";
                fitting=[chosen];
            }
            matches=fitting;
        }
        if(high==4)matches=Innermost(matches);
        // "Checkout" beside "Check out": take the one written the way the request was heard.
        if(high==4 && matches.Length>1 && matches.Where(i=>Spelled(label,Named(i))).ToArray() is {Length:>0} spelled)matches=spelled;
        bool spatial=direction is "leftmost" or "rightmost" or "left" or "right" or "top" or "bottom";
        var ordered=spatial?matches:matches.OrderBy(i=>Math.Round(i.Rect.Top/12)).ThenBy(i=>i.Rect.Left).ToArray();
        int index=spatial?DirectionalIndex(matches.Select(i=>i.Rect).ToArray(),direction):
            direction switch{"second"=>1,"third"=>2,"fourth"=>3,"last"=>ordered.Length-1,_=>0};
        if(index<0 || index>=matches.Length || matches.Length>1 && (direction.Length==0 || high<4 && matches.Select(i=>ControlName(i.Label)).Distinct().Count()>1)){
            if(Settle(view,goal,matches,out clarification,high) is not {} chosen)return "";
            matches=ordered=[chosen];index=0;
        }
        var item=ordered[index];
        if(!Unchanged(item)){clarification="That control changed before I could use it.";return "";}
        view.RankedPeers=direction.Length>0 && matches.Length>1
            ? matches.Where(candidate=>!ReferenceEquals(candidate,item)).ToArray()
            : Array.Empty<Item>();
        view.TwinItems=view.RankedPeers.Length>0?matches:Array.Empty<Item>();
        view.TwinBounds=view.TwinItems.Length>0?Twins(h,matches):Array.Empty<System.Windows.Rect>();
        view.Named=item;view.NamedGoal=goal;view.Reference=null;
        return (view.Items.IndexOf(item)+1).ToString();
    }

    // Opt-in automatic navigation is restricted to a small set of known view
    // labels on actual tabs. Never synthesize input or invoke a generic button.
    public static bool CanNavigate(IntPtr hwnd,string value)
    {
        try
        {
            var item=ResolveItem(hwnd,value,0,0);
            if(item is not {Kind:"TabItem"} || !Regex.IsMatch(item.Label,
                @"^(Home|Overview|Settings|General|Preferences|Display|Appearance|Audio|Sound|Video|Library|Details|About|System|Devices|Notifications|Advanced|Privacy|Accessibility|Personalization|Network|Graphics|Keyboard|Mouse|Performance|Lighting)$",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)) return false;
            var a=item.Element;
            var c=a.Current;
            return c.IsEnabled && !c.IsPassword && !c.IsOffscreen && c.Name==item.Label && c.BoundingRectangle==item.Rect
                && c.ControlType==ControlType.TabItem && a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out _);
        }
        catch { return false; }
    }

    public static string Describe(IntPtr hwnd,string action,string value,int x,int y)
    {
        if(action=="switch") return "Switch to "+Name(Resolve(value));
        Check(hwnd);
        string target=Name(hwnd);
        if(Monitors().Length>1)target+=" · "+DisplayLabel(hwnd);
        if(action=="click")
        {
            var item=ResolveItem(hwnd,value,x,y);
            return item==null ? $"Click {x/10m}%, {y/10m}% in {target}" : $"Click {item.Kind} “{Shown(item)}” in {target}";
        }
        return action switch
        {
            "type"=>$"Type “{value}” in {target}",
            "key"=>$"Press {value} in {target}",
            "scroll"=>$"Scroll {value} in {target}",
            _=>throw Error("Unsupported control request.")
        };
    }

    static void RequireFocus(IntPtr hwnd)
    {
        if(GetForegroundWindow()!=hwnd && !FrontIsMenuOf(hwnd) || IsIconic(hwnd)) throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);
        foreach(int k in new[]{16,17,18,91,92})
            if(GetAsyncKeyState(k)<0) throw new InputTakeoverException(StopReasons.Held(k),StopReason.HeldKey);
    }

    /// <summary>From the last check before a press on. Until then nothing can have happened, so looking again is safe.</summary>
    internal static volatile bool Dispatched;
    public static void Execute(IntPtr hwnd,string action,string value,int x,int y,CancellationToken token=default,bool showPointer=false,object? draftOwner=null,Action<bool>? checkInput=null,object? expectedView=null)
    {
        token.ThrowIfCancellationRequested();
        void CheckLink(){
            if(action!="click" || current?.BoundLink is not {} link)return;
            if(Val(link.Link.Element)!=link.Url)
                throw Error("Focus or the link changed before I clicked. I stopped.");
        }
        void BeforeInput(){
            CheckLink(); checkInput?.Invoke(false);
            token.ThrowIfCancellationRequested();
        }
        // Look the control up before the last check, so nothing slow follows that check.
        // In a window that is in front, focus arrives and later keys may rely on it.
        QuietAction? Quiet(AutomationElement control,AutomationPattern kind){
            if(GetForegroundWindow()==hwnd)return null;
            // A classic radio button is chosen by the focus itself, so it keeps the ordinary action.
            try{return control.Current.ControlType==ControlType.RadioButton?null:QuietAction.For(control,ActionPoint(control),kind);}
            catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){return null;}
        }
        void SelectOnce(AutomationElement control,SelectionItemPattern pattern,Action validate){
            using var quiet=Quiet(control,SelectionItemPattern.Pattern);
            ControlTransition.Select(()=>pattern.Current.IsSelected,validate,quiet!=null?quiet.Run:pattern.Select,
                ()=>checkInput?.Invoke(true),token);
        }
        void ToggleOnce(AutomationElement control,TogglePattern pattern,Action validate){
            using var quiet=Quiet(control,TogglePattern.Pattern);
            ControlTransition.Toggle(()=>pattern.Current.ToggleState,validate,quiet!=null?quiet.Run:pattern.Toggle,
                ()=>checkInput?.Invoke(true),token);
        }
        if(action=="switch"){var target=Resolve(value);BeforeInput();Focus(target);return;}
        if(action is not ("click" or "scroll" or "type" or "key")) throw Error("Unsupported control request.");
        Dispatched=action!="click";
        var view=RequireView(hwnd);
        uint pid=view.Pid;
        if(action=="type" && !ReferenceEquals(draftOwner,view.DraftOwner))
            throw Error("The draft changed during review. Please select the field again.");
        if(action=="click")
        {
            InspectionGuard.RequireSame(expectedView,view);
            var item=ResolveItem(hwnd,value,x,y,view);
            if(item!=null)
            {
                var a=item.Element;
                item=Follow(view,item)??item;
                if(!ReferenceStable(view,item) || !Unchanged(item))throw Error("That control or its nearby label changed. Inspect again.");
                // Bind the action owner before any pointer announcement or focus change.
                var owner=item.Kind=="Image"?TreeWalker.ControlViewWalker.GetParent(a):null;
                ImageLinkGuard? imageBinding=null;
                if(owner!=null && owner.Current.ControlType==ControlType.Hyperlink)
                    imageBinding=new ImageLinkGuard(owner.Current.Name??"",Val(owner));
                var peers=ReferenceEquals(view.Named,item)?view.RankedPeers:Array.Empty<Item>();
                // Another control with the same name can take over "left" or "last".
                bool Ranked()=>RankingStable(peers,item,Unchanged,token) &&
                    (peers.Length==0 || Twins(hwnd,view.TwinItems).SequenceEqual(view.TwinBounds));
                Point? announced=null;
                void RecheckPoint(){
                    var point=announced??view.PointedAt??ActionPoint(a);
                    if(announced.HasValue)RequireFocus(hwnd);
                    if(!Settled(()=>Unchanged(item) && OwnsPoint(hwnd,item,point) && Receives(a,point),token))
                        throw Error(Covering(hwnd,point,node:a));
                    if(view.PointedAt!=null)
                        InspectionGuard.RequirePointer(point,GetCursorPos(out var actual)?actual:null);
                }
                void ValidateClick(){
                    BeforeInput();
                    InspectionGuard.RequireSame(view,RequireView(hwnd));
                    if(!ReferenceStable(view,item) || !Ranked())
                        throw Error("A matching control changed before activation. Inspect again.");
                    CheckLink();
                    if(item.Kind!="Image")RecheckPoint();
                    LastLook();
                    Dispatched=true;
                }
                // The checks before this can take several tries. A stop, the person's own input or
                // another mail under the same title may have come in the meantime.
                void LastLook(){
                    if(Sensitive(item.Label) && view.Page is {} page && CurrentPage(hwnd) is var current && current!=page)
                        throw Error(current==null?"I couldn’t check the page right before the click, so I didn’t click. Please ask again.":
                            "The page changed before I clicked. Please ask again.",StopReason.TargetChanged);
                    BeforeInput();
                }
                void CheckIndependentTarget(Action<Action>? activate=null)
                {
                    var p=BesideBubble(hwnd,a,ActionPoint(a));
                    void Validate()
                    {
                        token.ThrowIfCancellationRequested();
                        bool Ready()=>ReferenceEquals(view,RequireView(hwnd)) && ReferenceStable(view,item) && Unchanged(item) && OwnsPoint(hwnd,item,p);
                        // The strict rule for a link under an empty layer runs only after every normal try was refused.
                        if(!Settled(()=>Ready() && Receives(a,p),token) && !(Ready() && LinkUnderLayer(hwnd,a,p,view.DialogVisible,token)))
                            throw Error(Unchanged(item)?Covering(hwnd,p,node:a):"The target changed or is covered. I stopped.");
                        token.ThrowIfCancellationRequested();
                    }
                    Validate();
                    AnnounceIndependent(p,token,area:item.Rect);
                    // It may have moved while the pointer was on its way. One new look, then no more.
                    if(Follow(view,item) is {} moved){item=moved;p=BesideBubble(hwnd,a,ActionPoint(a));Validate();AnnounceIndependent(p,token,area:item.Rect);}
                    void CommitCheck(){
                        CheckLink(); checkInput?.Invoke(false);
                        if(peers.Length>0 && !Ranked())throw Error("A matching control moved. Inspect again.");
                        Validate();
                        LastLook();Dispatched=true;
                    }
                    if(activate==null)CommitCheck();
                    else activate(CommitCheck);
                }
                bool independent=showPointer && view.PointedAt==null;
                if(independent && item.Kind is ("Button" or "Hyperlink") && a.TryGetCurrentPattern(InvokePattern.Pattern,out var invokeTarget)){
                    using var quiet=Quiet(a,InvokePattern.Pattern);
                    CheckIndependentTarget(commit=>{
                        if(item.Kind=="Button" && !Sensitive(item.Label) && NativeButton(hwnd,a,token,commit))return;
                        if(item.Kind=="Button" && AccessibleButton(hwnd,item,commit,token,checkInput))return;
                        commit();
                        if(item.Kind=="Hyperlink" && view.BoundLink is {} expected){
                            // Chromium can cache an old href until the link receives accessibility focus.
                            Dispatched=false; // Only the focus moves here.
                            if(!Automation.Compare(a,expected.Link.Element))throw Error("The link changed.");
                            a.SetFocus();
                            for(int i=0;i<6 && !a.Current.HasKeyboardFocus;i++)
                                if(token.WaitHandle.WaitOne(30))token.ThrowIfCancellationRequested();
                            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
                            if(!a.Current.HasKeyboardFocus || Val(a)!=expected.Url)
                                throw Error("The link changed or could not receive focus. I stopped.");
                            commit();
                        }
                        if(quiet!=null)quiet.Run();else PressThrough(hwnd,((InvokePattern)invokeTarget).Invoke,token);
                    });
                    checkInput?.Invoke(true);
                    token.ThrowIfCancellationRequested();
                    return;
                }
                if(independent && item.Kind=="CheckBox" && a.TryGetCurrentPattern(TogglePattern.Pattern,out var toggleTarget)){
                    ToggleOnce(a,(TogglePattern)toggleTarget,()=>CheckIndependentTarget());
                    return;
                }
                if(independent && item.Kind is ("RadioButton" or "TabItem") && a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var selectTarget)){
                    SelectOnce(a,(SelectionItemPattern)selectTarget,()=>CheckIndependentTarget());
                    return;
                }
                if(showPointer)
                {
                    if(view.PointedAt is Point old && (!GetCursorPos(out var now) || Math.Abs(now.X-old.X)>5 || Math.Abs(now.Y-old.Y)>5))
                        throw new InputTakeoverException("The mouse moved, so I stopped.",StopReason.YourInput);
                    Focus(hwnd);
                    var point=view.PointedAt??ActionPoint(a);
                    if(!OwnsPoint(hwnd,item,point))throw Error(Covering(hwnd,point,node:a));
                    AnnounceIndependent(point,token,area:item.Rect);
                    if(Follow(view,item) is {} moved){
                        item=moved;point=ActionPoint(a);
                        if(!OwnsPoint(hwnd,item,point) || !Receives(a,point))throw Error("The control is covered. Bring the app forward and try again.");
                        AnnounceIndependent(point,token,area:item.Rect);
                    }
                    announced=point;
                    token.ThrowIfCancellationRequested();
                    RequireFocus(hwnd);
                    if(!ReferenceEquals(view,RequireView(hwnd)) || !ReferenceStable(view,item) || !Unchanged(item) ||
                        !OwnsPoint(hwnd,item,point) || !Receives(a,point))
                        throw Error("The target or pointer moved. I stopped.");
                    if(view.PointedAt!=null){
                        InspectionGuard.RequirePointer(point,GetCursorPos(out var actual)?actual:null);
                        if(ItemAt(view,point)!=value)throw Error("The control under the pointer changed.");
                        token.ThrowIfCancellationRequested();
                        // Continue to the accessible action below.
                    }
                }
                token.ThrowIfCancellationRequested();
                if(item.Kind=="Image"){
                    if(owner!=null && imageBinding is {} imageLink && !Sensitive(imageLink.Name) &&
                       owner.TryGetCurrentPattern(InvokePattern.Pattern,out var press)){
                        ValidateClick();
                        var parent=TreeWalker.ControlViewWalker.GetParent(a);
                        var c=owner.Current;
                        imageLink.RequireCurrent(parent!=null && Automation.Compare(parent,owner),
                            c.ControlType==ControlType.Hyperlink && c.IsEnabled && !c.IsOffscreen &&
                            !c.IsPassword && InWindow(hwnd,owner),
                            c.BoundingRectangle.Contains(item.Rect.Left+item.Rect.Width/2,item.Rect.Top+item.Rect.Height/2),
                            c.Name??"",Val(owner));
                        if(view.BoundLink is {} bound && (!Automation.Compare(bound.Link.Element,owner) || bound.Url!=imageLink.Url))
                            throw Error("The image does not belong to the requested link.");
                        RecheckPoint();
                        token.ThrowIfCancellationRequested();
                        ((InvokePattern)press).Invoke();checkInput?.Invoke(true);return;
                    }
                    if(showPointer)throw Error("This image has no independent click action.");
                    throw Error("This image has no accessible link.");
                }
                if(item.Kind=="TabItem")
                {
                    if(!a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out object tab)){
                        // Ribbons of Windows' own older programs offer only the plain accessible action.
                        if(AccessibleActivation(hwnd,item,37,ValidateClick,token,checkInput))return;
                        throw Error("This tab cannot be selected.");
                    }
                    token.ThrowIfCancellationRequested();
                    SelectOnce(a,(SelectionItemPattern)tab,ValidateClick);
                    return;
                }
                if(item.Kind is "Edit" or "Document") { Focus(hwnd); ValidateClick(); a.SetFocus(); checkInput?.Invoke(true); return; }
                if(item.Kind is "MenuItem" or "ComboBox" && a.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out object expand)){
                    var menu=(ExpandCollapsePattern)expand;
                    if(menu.Current.ExpandCollapseState==ExpandCollapseState.Expanded)throw Error("That is already open.");
                    if(menu.Current.ExpandCollapseState==ExpandCollapseState.Collapsed){
                        using var quiet=Quiet(a,ExpandCollapsePattern.Pattern);
                        ValidateClick();
                        if(quiet!=null)quiet.Run();else if(ClassicMenu(a))MenuInput.Around(true,menu.Expand);else PressThrough(hwnd,menu.Expand,token);
                        checkInput?.Invoke(true);return;
                    }
                }
                if(a.TryGetCurrentPattern(TogglePattern.Pattern,out object toggle)) { ToggleOnce(a,(TogglePattern)toggle,ValidateClick); return; }
                if((item.Kind is "ListItem" or "TreeItem" || item.Cell || item.Selectable && item.Kind=="DataItem") && a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out object selectItem))
                { SelectOnce(a,(SelectionItemPattern)selectItem,ValidateClick); return; }
                if(a.TryGetCurrentPattern(InvokePattern.Pattern,out object invoke)) {
                    using var quiet=Quiet(a,InvokePattern.Pattern);
                    ValidateClick();
                    if(quiet!=null)quiet.Run();else if(ClassicMenu(a))MenuInput.Around(true,((InvokePattern)invoke).Invoke);else PressThrough(hwnd,((InvokePattern)invoke).Invoke,token);
                    checkInput?.Invoke(true); return;
                }
                if(a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out object select)) { SelectOnce(a,(SelectionItemPattern)select,ValidateClick); return; }
                // A button that only opens its menu, such as the three dots in Chrome.
                if(item.Kind is "Button" or "SplitButton" or "Hyperlink" && a.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out object opens)){
                    var menu=(ExpandCollapsePattern)opens;
                    if(menu.Current.ExpandCollapseState==ExpandCollapseState.Expanded)throw Error("That is already open.");
                    if(menu.Current.ExpandCollapseState==ExpandCollapseState.Collapsed){
                        using var quiet=Quiet(a,ExpandCollapsePattern.Pattern);
                        ValidateClick();
                        if(quiet!=null)quiet.Run();else menu.Expand();
                        checkInput?.Invoke(true);return;
                    }
                }
                if(showPointer)throw Error("This control has no independent action.");
                var b=Bounds(hwnd);
                (x,y)=Normalize(b,new Point((int)(item.Rect.Left+item.Rect.Width/2),(int)(item.Rect.Top+item.Rect.Height/2)));
            }
        }
        token.ThrowIfCancellationRequested();
        Focus(hwnd);
        if(!ReferenceEquals(view,RequireView(hwnd))) throw Error("Target changed. Inspect again.");
        RequireFocus(hwnd);
        if(action is "click" or "scroll")
        {
            if(action=="scroll")
            {
                if(value is not ("up" or "down")) throw Error("Scroll up or down only.");
                x=y=500;
            }
            var b=Bounds(hwnd);
            Point p=ImagePoint(b,x,y);
            if(!view.Layout.Any(s=>s.Bounds.Contains(p)))throw Error("The requested location is outside the visible displays.");
            if(TopAt(p)!=hwnd) throw Error(Covering(hwnd,p,"That spot"));
            token.ThrowIfCancellationRequested();
            if(action=="scroll"){IndependentScroll(hwnd,p,value=="up",token,checkInput);return;}
            throw Error("I need an accessible control here. I left your pointer alone.");
        }
        var focus=AutomationElement.FocusedElement;
        if(focus==null || focus.Current.IsPassword || !InWindow(hwnd,focus)) throw Error("Cannot type into a protected or unknown field.");
        if(view.ApprovedField!=null && (!Automation.Compare(focus,view.ApprovedField) || !focus.Current.IsEnabled || focus.Current.IsOffscreen ||
            (view.ApprovedSearch!=null && SearchText(focus)!=view.ApprovedSearch)))
            throw Error("The input field changed. I stopped.");
        if(ProcessName(pid) is "explorer" or "searchhost" or "searchapp" or "startmenuexperiencehost")
            throw Error("Keyboard actions in Windows shell windows are disabled.");
        if(action=="type")
        {
            bool lines=LongerJobs.On && value.Contains('\n');
            if(value.Length is <1 or >800 || Regex.IsMatch(lines?value.Replace("\r","").Replace('\n',' '):value,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]") ||
                Regex.IsMatch(value,@"(?i)^\s*(javascript|data|file|shell|ms-settings|powershell|cmd|vbscript)\s*:"))
                throw Error("Use a single line of plain text up to 800 characters.");
            var kind=focus.Current.ControlType;
            if(kind!=ControlType.Edit && kind!=ControlType.Document && kind!=ControlType.ComboBox)
                throw Error("Select an editable text field first.");
            if(lines){TypeLines(hwnd,focus,value,BeforeInput,token);return;}
            var keys=value.SelectMany(ch=>new[]{Key(0,4,ch),Key(0,6,ch)}).ToArray();
            if(!Automation.Compare(focus,AutomationElement.FocusedElement) || !InWindow(hwnd,focus)) throw Error("The input field changed.");
            token.ThrowIfCancellationRequested();
            RequireFocus(hwnd);
            if(view.DraftLabel is {} label){
                if(!ReferenceEquals(view,RequireView(hwnd)) || focus.Current.Name!=label || !focus.TryGetCurrentPattern(ValuePattern.Pattern,out var pattern) ||
                   ((ValuePattern)pattern).Current.Value!="")throw Error("Draft field changed before writing.");
                token.ThrowIfCancellationRequested();
                BeforeInput();if(!PutInto(hwnd,focus,value))Send(keys);
                DraftEvidence.ReadBack(()=>{
                    RequireFocus(hwnd);
                    var current=AutomationElement.FocusedElement;
                    if(current==null||!Automation.Compare(current,focus)||current.Current.IsPassword||current.Current.Name!=label)return null;
                    return ((ValuePattern)pattern).Current.Value;
                },value,token);
            }else {BeforeInput();if(!PutInto(hwnd,focus,value))Send(keys);}
            ShowTyping(hwnd);
            return;
        }
        var (vk,modifier)=value.ToLowerInvariant() switch
        {
            "enter"=>(13,0),"tab"=>(9,0),"shift+tab"=>(9,16),"esc" or "escape"=>(27,0),
            "space"=>(32,0),"backspace"=>(8,0),"delete"=>(46,0),"home"=>(36,0),"end"=>(35,0),
            "pageup"=>(33,0),"pagedown"=>(34,0),"left"=>(37,0),"right"=>(39,0),"up"=>(38,0),"down"=>(40,0),
            "ctrl+a"=>(65,17),"ctrl+f"=>(70,17),_=>throw Error("Unsupported key combination.")
        };
        token.ThrowIfCancellationRequested();
        RequireFocus(hwnd);
        if(!Automation.Compare(focus,AutomationElement.FocusedElement))throw Error("The input field changed.");
        int ext=vk is >=33 and <=40 or 46?1:0;
        BeforeInput();if(modifier==0) Send(Key(vk,ext),Key(vk,ext|2));
        else Send(Key(modifier,0),Key(vk,ext),Key(vk,ext|2),Key(modifier,2));
    }

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Explicit,Size=40)] struct Input
    {
        [FieldOffset(0)] public int Type;
        [FieldOffset(8)] public ushort Vk;
        [FieldOffset(8)] public int MouseX;
        [FieldOffset(12)] public int MouseY;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public int KeyFlags;
        [FieldOffset(16)] public int Wheel;
        [FieldOffset(20)] public int MouseFlags;
        [FieldOffset(24)] public nint Extra; // Of a key.
    }
    static Input Key(int vk,int flags=0,ushort scan=0)=>new(){Type=1,Vk=(ushort)vk,Scan=scan,KeyFlags=flags};
    static Input Mouse(int flags,int delta=0)=>new(){MouseFlags=flags,Wheel=delta};
    static void Send(params Input[] inputs)
    {
        if(SendInput((uint)inputs.Length,inputs,40)!=inputs.Length) throw Error("Windows blocked that action.");
    }
    delegate bool Visit(IntPtr h,IntPtr data);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr handle,uint access,out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token,int kind,out int value,int size,out int length);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr data);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] inputs,int size);

    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flag);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int len);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int len);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int length);
}






















