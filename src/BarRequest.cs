using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A press on the Windows taskbar, in the tray beside the clock, or on a window's own title bar. The words have to name
/// that place. Pure code: it reads words and picks from names. BarTurn reads the real bars and presses.</summary>
/// <param name="What">What was asked for, by name, by what it does or by its look. Empty for the whole place.</param>
/// <param name="Opens">"Open" and "switch to" only want the program. It may be opened in another way.</param>
/// <param name="Order">The second one is 2, the last one is -1. 0: no order was said.</param>
internal sealed record BarRequest(BarRequest.Do Act,BarRequest.At Place,string What="",int Order=0,bool Opens=false)
{
    internal enum Do{Click,Right,Double,List,Show,Window}
    internal enum At{Taskbar,Tray,Title}
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string TrayWords=@"(?:(?:the |my )?(?:system |windows |hidden |icon )?tray|(?:the |my )?notification area|(?:the |my )?hidden icons)";
    const string BarWords=@"(?:(?:the |my )?(?:windows )?task ?bar(?: at the bottom)?)";
    const string TitleWords=@"(?:(?:the |this |its )?(?:title ?bar(?: of (?:the|this) window)?|window controls|(?:top right|upper right)(?: hand)?(?: corner)? of (?:the|this|my) window))";
    const string Click=@"(?:click|press|tap|hit|select|choose|push)(?: on)?",Right=@"right ?click(?: on)?|(?:open|show)(?: me)? the (?:right ?click |context )?menu (?:of|for|on)",Double=@"double ?click(?: on)?";
    static readonly Regex Request=new(@"^(?:(?<r>"+Right+@")|(?<d>"+Double+@")|(?<c>"+Click+@")|(?<o>open|show|show me|bring up|switch to|go to)) (?:the |my |that )?(?<w>.{1,60}?) (?:(?:icon|button|app|program) )?(?:(?:that(?: i|')?s |which is )?(?:in|on|from|inside|down in|down on|at) (?<p>(?<tray>"+TrayWords+@")|(?<bar>"+BarWords+@")|(?<title>"+TitleWords+@"))|(?<clock>(?:next to|beside|by|near) the clock))$",Options);
    static readonly Regex Named=new(@"^(?:(?<r>"+Right+@")|(?<d>"+Double+@")|(?<c>"+Click+@")) (?:the |my )?(?:(?<bar>task ?bar)|(?<tray>(?:system )?tray)) (?:icon|button) (?:of|for) (?:the |my )?(?<w>.{2,40}?)$|^(?:(?<r>"+Right+@")|(?<d>"+Double+@")|(?<c>"+Click+@")|(?<o>open|show|show me|bring up)) (?:the |my )?(?:(?<bar>task ?bar)|(?<tray>(?:system )?tray)) (?<w>.{2,40}?)(?: icon| button)?$|^(?:(?<r>"+Right+@")|(?<d>"+Double+@")|(?<c>"+Click+@")|(?<o>open|show|show me|bring up)) (?:the |my )?(?<w>.{2,40}?) (?<tray>(?:system )?tray) (?:icon|button)$",Options);
    static readonly Regex Hidden=new(@"^(?:(?:open|show|show me|expand|bring up|pull up|"+Click+@") "+TrayWords+@"(?: (?:in|on|from) "+BarWords+@")?|(?:open|show|show me|"+Click+@") (?:the )?(?:little |small |up )*(?:arrow|chevron|caret) (?:(?:in|on) (?:"+TrayWords+"|"+BarWords+@")|(?:next to|beside|by|near) the clock))$",Options);
    static readonly Regex Asks=new(@"^(?:(?:what|which)(?:s| is| are)?(?: (?:icons|apps|programs|things|buttons))?(?: (?:are|is|do i have))?|(?:list|tell me|read)(?: me)?(?: (?:all|everything|what is|whats))?(?: the)?(?: (?:icons|apps|programs|things|buttons))?) (?:(?:thats |that are )?(?:in|on|pinned to|running in|hiding in) )(?:(?<tray>"+TrayWords+@")|(?<bar>"+BarWords+@"))$",Options);
    static readonly string[] Orders=["","first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth"];

    internal static BarRequest? Read(string text)
    {
        if(text.Length>120 || text.IndexOfAny(['\n','\r'])>=0)return null;
        // Nothing here is about a bar, so nothing more is looked at.
        if(!Regex.IsMatch(text,@"\btask ?bar\b|\btray\b|notification area|hidden icons|the clock\b|title ?bar|window controls|of (?:the|this|my) window",Options))return null;
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:(?:can|could|would|will) (?:you|we)|go ahead and|ok|okay|now|hey|orbit|godview|i want you to|id like you to) (?:please |just )?)+","");
        if(Regex.IsMatch(q,@"\b(?:dont|do not|never|not|instead|unless|if|then|when|why|how|and|or|except|without|drag|pin|unpin|move|remove|add|hide|settings?|wallpaper|video about|article)\b",Options))return null;
        if(Hidden.IsMatch(q))return new(Do.Show,At.Tray);
        if(Asks.Match(q) is {Success:true} asks)return new(Do.List,asks.Groups["tray"].Success?At.Tray:At.Taskbar);
        var m=Request.Match(q);if(!m.Success)m=Named.Match(q);
        if(!m.Success)return null;
        var act=m.Groups["r"].Success?Do.Right:m.Groups["d"].Success?Do.Double:Do.Click;
        string what=Regex.Replace(m.Groups["w"].Value.Trim(),@"^(?:the|my|that|an?) | (?:icon|button|app|program|thing)$","",Options).Trim();
        if(m.Groups["title"].Success)return act==Do.Click && !m.Groups["o"].Success && TitleButton(what) is {} button?new(Do.Window,At.Title,button):null;
        var place=m.Groups["tray"].Success || m.Groups["clock"].Success?At.Tray:At.Taskbar;
        // "Open the report on the taskbar" may be anything. What only opens has to be there by its own name, which BarTurn sees.
        if(Regex.Match(what,@"^(?<n>first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|\d(?:st|nd|rd|th))(?: (?:one|icon|app|program|button|thing))?(?: from the left)?$",Options) is {Success:true} order){
            string n=order.Groups["n"].Value.ToLowerInvariant();
            return new(act,place,"",n=="last"?-1:char.IsDigit(n[0])?n[0]-'0':Array.IndexOf(Orders,n));
        }
        return what.Length<2 && what is not ("x" or "e")?null:new(act,place,what,Opens:m.Groups["o"].Success);
    }
    // The three buttons that every window has, by their names and their pictures.
    static string? TitleButton(string what)=>
        Regex.IsMatch(what,@"^(?:close|x|cross|red x|red cross|red one|exit)$",Options)?"close":
        Regex.IsMatch(what,@"^(?:minimi[sz]e|minus|dash|line|little line|underscore|small line)$",Options)?"minimize":
        Regex.IsMatch(what,@"^(?:maximi[sz]e|square|box|little square|rectangle|middle one)$",Options)?"maximize":
        Regex.IsMatch(what,@"^(?:restore|restore down|two squares)$",Options)?"restore":null;

    // ---- Which of the buttons that are really there ----
    /// <param name="Name">All that the program or Windows says about it, such as "Google Chrome - 2 running windows".</param>
    internal sealed record Button(string Name,string Id="",bool Tray=false)
    {
        /// <summary>Only the name: no count, no state, no account behind it.</summary>
        internal string Short
        {
            get{
                string s=Name.Split('\n','\r')[0].Trim();
                s=Regex.Replace(s,@"(?: - \d+ running windows?)?(?: pinned)?$","",Options);
                // "Clock 10:32 AM  12/31/2026" is the clock.
                s=Regex.Replace(s,@"^(clock|date|time)\b.*\d.*$","$1",Options);
                if(Tray)s=Regex.Split(s,@"\s[-–—|]\s|: | \(")[0];
                return s.Trim().TrimEnd('.',':') is {Length:>0} name?name.Length>40?name[..39]+"…":name:"";
            }
        }
    }
    // What people call the parts of Windows itself, and how Windows names them.
    static readonly (Regex Said,Regex Called)[] Parts=[..new (string,string)[]{
        ("(?:sound|volume|speakers?|audio)","^(?:volume|speakers?|headphones?|headset|sound|audio)\\b|\\b(?:speakers?|headphones)\\b.*\\d+ ?%"),
        ("(?:wi ?fi|network|internet|connection|globe)","^(?:network|wi-?fi|internet access|no internet|ethernet)\\b|internet access"),
        ("(?:battery|charge|charging|power)","^battery\\b|\\bbattery (?:status|charg)|\\d+ ?% (?:remaining|available)"),
        ("(?:clock|time|date|calendar|date and time)","^(?:clock|date|time)\\b|^\\d{1,2}:\\d\\d\\b"),
        ("(?:bell|notifications?|notification center)","notification(?:s| cent(?:er|re))|^no new notifications"),
        ("(?:start|windows|windows logo|start menu)","^start$"),
        ("(?:search|magnifying glass|search box|search bar|magnifier)","^search\\b"),
        ("(?:task view|overlapping squares|virtual desktops?)","^task view$"),
        ("(?:widgets?|weather)","^widgets\\b"),
        ("(?:show desktop|desktop)","^show desktop$"),
        ("(?:arrow|little arrow|up arrow|chevron|show hidden|hidden)","^(?:show|hide) hidden icons$|^notification chevron$"),
        ("(?:mic|microphone)","^microphone\\b"),
        ("(?:language|keyboard|input|keyboard layout)","^(?:tray input indicator|input indicator|language)\\b|keyboard layout|input switch"),
        ("(?:usb|safely remove|eject|usb stick)","^safely remove"),
        ("(?:files?|file explorer|explorer|folder|yellow folder)","^file explorer\\b"),
        ("(?:security|defender|antivirus|windows security)","^windows (?:security|defender)"),
        ("(?:one ?drive|cloud)","^onedrive\\b"),
    }.Select(p=>(new Regex("^(?:"+p.Item1+")$",Options),new Regex(p.Item2,Options)))];

    /// <summary>A part of Windows itself, not a program.</summary>
    internal static bool OfWindows(Button b)=>Parts[..WindowsOwn].Any(p=>p.Called.IsMatch(b.Name.Trim()));
    /// <summary>Windows' own names for what only opens a window or a small panel, such as Windows Security.</summary>
    internal static bool OnlyOpens(Button b)=>!Ejects(b) && Parts.Any(p=>p.Called.IsMatch(b.Name.Trim()));
    /// <summary>All of the name on one line. What a program says about itself can matter more than what it is called.</summary>
    internal static string Whole(Button b){string s=Regex.Replace(b.Name,@"\s+"," ").Trim();return s.Length>120?s[..119]+"…":s;}
    /// <summary>Does pressing it need a yes? The name alone, all of it and every part of it count.</summary>
    internal static bool NeedsYes(Button b,Func<string,bool> lasting)=>!OnlyOpens(b) &&
        (lasting(b.Short) || lasting(Whole(b)) || Regex.Split(b.Name,@"\s+[-–—|•·]\s+|[\r\n:;,.()]+").Any(p=>p.Trim().Length>0 && lasting(p.Trim())));
    /// <summary>Is it still what was read? Windows' own parts change their numbers all the time. A program's whole name has to be the same.</summary>
    internal static bool Still(Button b,string now)=>OnlyOpens(b) || Ejects(b)?new Button(now,"",b.Tray).Short==b.Short:now==b.Name;
    internal static bool OpensHidden(Button b)=>Parts[10].Called.IsMatch(b.Name.Trim());
    internal static bool Ejects(Button b)=>Parts[13].Called.IsMatch(b.Name.Trim());
    const int WindowsOwn=14; // Files, Windows Security and OneDrive are programs.
    /// <summary>The words that a title bar button stands for, or the words as they were.</summary>
    internal static string Said(string q)=>Read(q) is {Act:Do.Window} r?$"{(r.What=="restore"?"restore down":r.What)} this window":q;

    /// <summary>The numbers of the buttons that the words can mean, best kind of match only. More than one: it isn't clear.</summary>
    internal static int[] Pick(string what,IReadOnlyList<Button> all)
    {
        string said=Plain(what);
        if(said=="")return [];
        int[] Where(Func<Button,bool> fits)=>Enumerable.Range(0,all.Count).Where(i=>all[i].Name.Trim().Length>0 && fits(all[i])).ToArray();
        // A name first, then what Windows calls its own parts, then a part of a name.
        var exact=Where(b=>Plain(b.Short)==said);
        if(exact.Length>0)return exact;
        if(Parts.FirstOrDefault(p=>p.Said.IsMatch(said)).Called is {} called && Where(b=>called.IsMatch(b.Name.Trim())) is {Length:>0} part)return part;
        var words=said.Split(' ');
        var holds=Where(b=>(" "+Plain(b.Short)+" ").Contains(" "+said+" ",StringComparison.Ordinal));
        if(holds.Length>0)return holds;
        // "Visual Code" is Visual Studio Code.
        if(words.Length>1 && Where(b=>words.All((" "+Plain(b.Short)+" ").Split(' ').Contains)) is {Length:>0} spread)return spread;
        // Joined or split in another way: "One Drive", "G Helper", "Capcut".
        string tight=said.Replace(" ","");
        return tight.Length<4?[]:Where(b=>Plain(b.Short).Replace(" ","") is var name && (name==tight || name.StartsWith(tight,StringComparison.Ordinal)));
    }
    internal static string Plain(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim(),@"^(?:the|my) | (?:icon|button)$","").Trim();
    /// <summary>"The second one" counts the programs, not Start and Search.</summary>
    internal static int Ordered(int order,IReadOnlyList<Button> all)=>order==-1?all.Count-1:order<=all.Count?order-1:-1;
    /// <summary>The answer to "what is in the tray". Nothing twice, no accounts, no window titles.</summary>
    internal static string Listing(IEnumerable<Button> all,string where)
    {
        // With labels switched on, Windows puts the window's title before the program's name: "Inbox - Google Chrome".
        var names=all.Select(b=>b.Tray?b.Short:Regex.Split(b.Short,@"\s[-–—]\s")[^1]).Where(n=>n.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return names.Length==0?$"I can’t read any icons in the {where}.":$"In the {where}: "+string.Join(", ",names.Take(14))+(names.Length>14?$" and {names.Length-14} more":"")+".";
    }

    // ---- Icons in a bar of the window itself ----
    static readonly Regex Within=new(@" (?:in|on|from|at) the (?<b>(?:main |top )?tool ?bar|ribbon|menu ?bar|title ?bar|status ?bar|bottom bar|side ?bar)(?<rest>(?: please| for me)?[.!?]*)$",Options);
    /// <summary>"Click the gear in the toolbar" is "click the gear", and the bar it has to be in.</summary>
    internal static (string Goal,string Bar) InWindow(string goal)=>Within.Match(goal) is {Success:true} m?(goal[..m.Index]+m.Groups["rest"].Value,m.Groups["b"].Value.ToLowerInvariant().Replace(" ","")):(goal,"");
    /// <summary>Can this spot belong to that bar? From 0 to 1000 across the window. A wide guess: it only keeps the other side of the window out.</summary>
    internal static bool Inside(string bar,int x,int y)=>bar switch{
        ""=>true,"statusbar" or "bottombar"=>y>=850,"sidebar"=>x<=250 || x>=750,"titlebar" or "menubar"=>y<=120,_=>y<=300};
}
