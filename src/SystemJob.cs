using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// One everyday job in Windows itself: sound output, microphone, night light, displays, Do Not Disturb, snapping, desktops,
/// clipboard history, screenshots. Pure code: it reads words and changes nothing. The whole request has to be one of these.
/// </summary>
/// <param name="What">A name the person said: a device, a network, an app, a corner.</param>
internal sealed record SystemJob(SystemJob.Do Kind,string Action,string What="",int Amount=0,int Second=0)
{
    internal enum Do{Sound,Mic,Night,Displays,Mode,Default,Quiet,Snap,Pair,Desktops,Clipboard,Shot,Look,Files,Taskbar,Awake,Wifi,Bluetooth,Panel,Scale,Power}
    /// <summary>For a picture of the screen: where it goes, and under which name.</summary>
    internal ShotKeep? Keep{get;init;}
    /// <summary>Only an answer. Nothing changes.</summary>
    internal bool Reads=>Action is "read" or "list";

    const string Phones="(?:headphones?|head ?set|ear ?(?:buds?|phones?)|air ?pods?)";
    const string Speakers="(?:(?:laptop |pc |computer |other |desk |bluetooth )?speakers?|sound ?bar)";
    const string Mic="(?:microphone|mic)";
    const string This="(?:it|this|that|(?:the|this|that|my|current|active) (?:(?:current|active) )?(?:window|app|application|program|browser)|(?:the|my|this) browser window)";

    static SystemJob? Match(string q,string pattern,Func<Match,SystemJob?> read)=>
        Patterns.GetOrAdd(pattern,p=>new("^(?:"+p+")$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).Match(q) is {Success:true} m?read(m):null;
    // .NET keeps only fifteen patterns, and these are asked several times for each sentence.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Regex> Patterns=new();

    internal static SystemJob? Read(string text)
    {
        // The name of a picture and its folder make a longer sentence than any other job here.
        if(text.Length>180 || text.IndexOfAny(['"','“','”','\n','\r'])>=0)return null;
        bool longer=text.Length>110;
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:(?:can|could|would|will) (?:you|we)|go ahead and|ok|okay|now|hey|orbit|godview|i want you to|id like you to) (?:please |just )?)+","");
        q=Regex.Replace(q,"(?: (?:right now|if you can|real quick|quickly|on windows|in windows))+$","");
        q=Regex.Replace(q,"\\bdo not disturb\\b|\\bdont disturb\\b(?! me\\b)|\\bdnd\\b","dnd");
        q=Regex.Replace(Regex.Replace(q,"\\bscreen shot\\b","screenshot"),"\\bfull screen shot\\b","screenshot");
        q=Regex.Replace(q,"\\b(\\d{3,4}) ?x ?(\\d{3,4})\\b","$1 by $2");
        q=Regex.Replace(q," (?:and )?then (?=(?:(?:also )?(?:copy|save|put|store|keep|call|name|place)) (?:it|that|the)\\b)"," and ");
        if(Regex.IsMatch(q,"\\b(?:never|not|instead|unless|if|then|when|why|tutorial|article|video about|(?<!quick )settings?)\\b") || Regex.IsMatch(q,"\\b(?:dont|do not)\\b") && !Regex.IsMatch(q,"^dont (?:disturb me|let )") ||
           Regex.IsMatch(q,"^how (?:do|can|to|does|should)\\b"))return null;
        var found=longer?PictureWords.Read(q,text):Sound(q)??Night(q)??Display(q)??Quiet(q)??Snap(q)??Desktops(q)??Clip(q)??Shot(q)??Look(q)??Net(q)??Default(q)??Power(q)??PictureWords.Read(q,text);
        // "Night light on?" asks. "Can you turn it on?" is a request.
        return found!=null && !found.Reads && WindowsControl.OnlyAsks(text)?null:found;
    }

    static SystemJob? Sound(string q)
    {
        // The microphone first: "headset microphone" is no pair of headphones.
        const string call="(?:what|which) "+Mic+" (?:am i|are you|is my (?:pc|computer)|is windows) using|(?:what|which) "+Mic+" is (?:on|active|in use|selected|my default)|(?:whats|what is) my (?:default |current )?"+Mic;
        return Match(q,call,_=>new(Do.Mic,"read"))
            ?? Match(q,"(?:list|show|show me|what|which)(?: all)?(?: (?:the|my))? "+Mic+"s(?: (?:do i have|are (?:there|connected|available)))?",_=>new(Do.Mic,"list"))
            ?? Match(q,"is my "+Mic+" (?:on|off|muted|working)",_=>new(Do.Mic,"read"))
            ?? Match(q,"mute (?:my|the) "+Mic+"|(?:turn|switch) (?:my|the) "+Mic+" off|(?:turn|switch) off (?:my|the) "+Mic+"|(?:completely |fully )?disable (?:my|the) "+Mic,_=>new(Do.Mic,"mute"))
            ?? Match(q,"unmute (?:my|the) "+Mic+"|(?:turn|switch) (?:my|the) "+Mic+" (?:back )?on|(?:turn|switch) (?:back )?on (?:my|the) "+Mic,_=>new(Do.Mic,"unmute"))
            ?? Match(q,"(?:set|turn|change|put) (?:(?:my|the) )?"+Mic+" (?:(?:volume|level|input|sensitivity) )?(?:to|at) (?<n>[a-z0-9 ]+?)(?: percent)?|(?:set|turn|change) the (?:volume|level) of (?:my|the) "+Mic+" to (?<n>[a-z0-9 ]+?)(?: percent)?",
                m=>Actions.Volume.Percent(m.Groups["n"].Value) is >=0 and <=100 and int n?n==0?new(Do.Mic,"mute"):new(Do.Mic,"level","",n):null)
            ?? Match(q,"(?:make (?:my|the) "+Mic+" louder|turn (?:my|the) "+Mic+" up|turn up (?:my|the) "+Mic+")",_=>new(Do.Mic,"change","",15))
            ?? Match(q,"(?:make (?:my|the) "+Mic+" quieter|turn (?:my|the) "+Mic+" down|turn down (?:my|the) "+Mic+")",_=>new(Do.Mic,"change","",-15))
            ?? Match(q,"(?:use|switch to|change to) (?:the |my )?(?<x>.{2,40}?) (?:"+Mic+"|as (?:my |the )?"+Mic+")|(?:switch|change|set) (?:my |the )?(?:default )?"+Mic+" (?:over )?to (?:the |my )?(?<x>.{2,40}?)(?: "+Mic+")?|use (?:the )?"+Mic+" (?:on|of|in) (?:the |my )?(?<x>.{2,40})",
                m=>Device(m.Groups["x"].Value) is {} x?new(Do.Mic,"use",x):null)
            // Where the sound comes out.
            ?? Match(q,"(?:what|which) (?:speakers?|headphones|sound (?:output|device)|audio (?:output|device)|output(?: device)?) (?:am i|is my (?:pc|computer)|is windows|are you) using|(?:what|which) (?:sound|audio|output)(?: output)?(?: device)? is (?:on|active|selected|in use)|where (?:is|does) (?:the |my )?(?:sound|audio) (?:coming from|come from|going|playing|go)|(?:whats|what is) my (?:current |default )?(?:sound|audio)(?: output)?(?: device)?",_=>new(Do.Sound,"read"))
            ?? Match(q,"(?:list|show me|show|what|which)(?: all)?(?: (?:the|my))? (?:sound|audio|output) (?:devices|outputs)(?: (?:do i have|are (?:there|connected|available)))?|(?:what|which) (?:speakers|sound devices) do i have",_=>new(Do.Sound,"list"))
            ?? Match(q,"(?:switch|change|swap) (?:over )?(?:to )?(?:the |my )?(?:(?:other|next) (?:speakers?|sound (?:output|device)|audio (?:output|device)|output(?: device)?)|(?:sound|audio) (?:output|device)(?: over)?)|(?:use|try) the other (?:speakers?|headphones|sound (?:output|device)|audio (?:output|device))|switch (?:between )?(?:speakers and headphones|headphones and speakers)",_=>new(Do.Sound,"next"))
            ?? Match(q,"(?:(?:switch|change|move|send|put|set|route|redirect) (?:the |my |all )?(?:default )?(?:sound|audio|music)(?: (?:output|device|back|over))*|(?:switch|change|set) (?:the |my )?(?:default )?(?:output|speakers?)(?: (?:device|back|over))*) (?:to|through|on|onto|out of|over) (?:the |my )?(?<x>.{2,40})",m=>Device(m.Groups["x"].Value) is {} x?new(Do.Sound,"use",x):null)
            ?? Match(q,"(?:play|hear) (?:the |my |all )?(?:sound|audio|everything)(?: back)? (?:through|on|over|out of|from) (?:the |my )?(?<x>.{2,40})|(?:use|make) (?:the |my )?(?<x>.{2,40}?) (?:for (?:the )?(?:sound|audio|music)|(?:as )?(?:the |my )?(?:default )?(?:sound|audio) (?:output|device)|as (?:my |the )?(?:default )?(?:speakers?|output))",m=>Device(m.Groups["x"].Value) is {} x?new(Do.Sound,"use",x):null)
            ?? Match(q,"(?:(?:switch|change|go)(?: back)?(?: over)? to|open) (?:the |my )(?<x>"+Phones+"|"+Speakers+")|use (?:the |my )?(?<x>"+Phones+"|"+Speakers+")",m=>new(Do.Sound,"use",m.Groups["x"].Value));
    }
    // A name can be anything, but not another place or a page.
    static string? Device(string x)=>Regex.IsMatch(x,@"\b(?:and|or|percent|volume|spotify|youtube|chrome|playlist|song|louder|quieter|up|down|max|mute|zero|beginning|start|end|stick|usb|drive|folder|file|phone|hold|pause|repeat|loop|shuffle|later|\d+)\b")?null:x.Trim();

    /// <summary>Night light on or off, for a time that was said with it. There "night light" alone turns it on.</summary>
    internal static SystemJob? NightLight(string q)
    {
        if(Regex.IsMatch(WindowsSettings.RequestWords(q),"^(?:the |my )?(?:night ?light|night mode|blue light filter)$"))q="turn on night light";
        return Read(q) is {Kind:Do.Night,Action:"on" or "off"} job?job:null;
    }
    static SystemJob? Night(string q)
    {
        const string light="(?:(?:the |my )?(?:night ?light|night mode|blue light filter))";
        return Match(q,"(?:is|check if|see if) "+light+"(?: is)?(?: turned)? (?:on|off)",_=>new(Do.Night,"read"))
            ?? Match(q,"(?:turn|switch|put) (?:back )?on "+light+"|(?:turn|switch|put) "+light+" (?:back )?on|enable "+light+"|"+light+" on|make (?:the |my )(?:screen|display)(?: colou?rs)? (?:warmer|warm|less blue)|(?:turn off|remove|block|filter|reduce|less) (?:the )?blue light",_=>new(Do.Night,"on"))
            ?? Match(q,"(?:turn|switch) (?:back )?off "+light+"|(?:turn|switch) "+light+" (?:back )?off|disable "+light+"|"+light+" off|make (?:the |my )(?:screen|display)(?: colou?rs)? (?:colder|cooler|normal again|blue again)",_=>new(Do.Night,"off"));
    }

    static SystemJob? Display(string q)
    {
        const string both="(?:both|all|all my|all the|my two|the two|every) (?:screens?|monitors?|displays?)",one="(?:screens?|displays?|monitors?|desktop)",screen="(?:screen|display|monitor)";
        return Match(q,"(?:extend|expand) (?:the |my |these |this )?"+one+"(?: (?:to|onto|across) (?:the |my )?(?:.{3,30}))?|use both (?:screens|monitors|displays)|(?:show|put) different things on "+both,_=>new(Do.Displays,"extend"))
            ?? Match(q,"(?:duplicate|mirror|clone) (?:the |my |these |this |both )?"+one+"|(?:show|put) the same (?:thing|picture|screen|image)? ?on "+both,_=>new(Do.Displays,"duplicate"))
            ?? Match(q,"(?:only use|use only|only show|show only|just use) (?:the |my )?(?:(?:second|other|external|tv) "+screen+"|tv)|(?:second|other|external) screen only",_=>new(Do.Displays,"second"))
            ?? Match(q,"(?:only use|use only|only show|show only|just use) (?:the |my )?(?:main|first|primary|laptop|pc|computer) "+screen+"|(?:pc|computer|main|first|laptop) screen only",_=>new(Do.Displays,"first"))
            ?? Match(q,"how many (?:screens|monitors|displays) (?:do i have|are (?:there|connected))|(?:what|which) (?:screens|monitors|displays) (?:do i have|are connected)",_=>new(Do.Displays,"list"))
            ?? Match(q,"(?:what|whats|what is|check|tell me)(?: (?:the|my))? (?:screen |display |monitor )?(?:resolution|refresh rate|hertz)(?: (?:is|of) (?:the |my |this )?(?:screen|monitor|display))?(?: (?:set to|running at|on))?",_=>new(Do.Mode,"read"))
            ?? Match(q,"(?:change|set|switch|put|make) (?:the |my )?(?:screens? |displays? |monitors? |computers? |pcs? |laptops? )?(?:resolution )?(?:to )?(?<w>\\d{3,4}|1080p|1440p|4k|720p)(?: ?(?:by|x|times) ?(?<h>\\d{3,4}))?(?: resolution)?",m=>SaysScreen(q) || q.Contains("resolution",StringComparison.Ordinal)?Size(m.Groups["w"].Value,m.Groups["h"].Value):null)
            ?? Match(q,"(?:change|set|switch|put|make) (?:the |my )?(?:screen |display |monitor )?(?:refresh rate )?(?:to )?(?<n>\\d{2,3}) ?(?:hertz|hz)?",m=>Regex.IsMatch(q,"refresh rate|hertz|hz")?new(Do.Mode,"rate","",int.Parse(m.Groups["n"].Value)):null);
    }
    static SystemJob? Power(string q)
    {
        const string pc="(?:(?:the|my|this) )?(?:pc|computer|laptop|machine)",screen="(?:(?:the|my|this) )?(?:screens?|displays?|monitors?)";
        const string where=" (?:on|in) (?:"+screen+"|"+pc+"|windows)",all="(?:everything|all the text|the text and icons|text and icons|the text|icons|the icons|things)";
        return Match(q,"(?:turn|switch) off "+screen+"|(?:turn|switch) "+screen+" off",_=>new(Do.Power,"screen off"))
            ?? Match(q,"make "+all+where+" (?<x>bigger|larger|smaller)|make "+all+" (?<x>bigger|larger|smaller)"+where+"|make (?<bare>everything) (?<x>bigger|larger|smaller)",m=>new(Do.Scale,m.Groups["x"].Value=="smaller"?"down":"up",m.Groups["bare"].Success?"bare":""))
            ?? Match(q,"(?:set|change|put) (?:the |my )?(?:(?:screen|display|windows) )?(?:scale|scaling)(?: of (?:the |my )?(?:screen|display))? to (?<n>\\d{3})(?: percent| ?%)?",m=>new(Do.Scale,"set","",int.Parse(m.Groups["n"].Value)))
            ?? Match(q,"(?:what|whats|what is|check|read)(?: (?:the|my))? (?:(?:screen|display|windows) )?(?:scale|scaling)(?: (?:is|of) (?:the |my )?(?:screen|display))?",_=>new(Do.Scale,"read"));
    }
    internal static bool SaysScreen(string q)=>Regex.IsMatch(q,"\\b(?:screen|display|monitor)\\b",RegexOptions.IgnoreCase);
    static SystemJob? Size(string w,string h)=>(w,h) switch{
        ("720p",_)=>new(Do.Mode,"size","",1280,720),("1080p",_)=>new(Do.Mode,"size","",1920,1080),("1440p",_)=>new(Do.Mode,"size","",2560,1440),("4k",_)=>new(Do.Mode,"size","",3840,2160),
        _=>int.TryParse(w,out int a) && int.TryParse(h,out int b) && a>=640 && b>=480?new(Do.Mode,"size","",a,b):null};

    static SystemJob? Quiet(string q)
    {
        const string notes="(?:(?:the |my |all |all my |windows )?(?:notifications?|notification sounds?|alerts|pop ?ups from windows))";
        return Match(q,"(?:is|check if|see if) dnd(?: mode)?(?: is)?(?: turned)? (?:on|off)|are "+notes+" (?:on|off)",_=>new(Do.Quiet,"read"))
            ?? Match(q,"(?:turn|switch|put) (?:back )?on dnd(?: mode)?|(?:turn|switch|put) dnd(?: mode)? (?:back )?on|enable dnd(?: mode)?|dnd(?: on)?|(?:turn|switch) off "+notes+"|(?:turn|switch) "+notes+" off|(?:silence|mute|pause|stop|disable|block|hide) "+notes+"|dont disturb me|no "+notes,_=>new(Do.Quiet,"on"))
            ?? Match(q,"(?:turn|switch) (?:back )?off dnd(?: mode)?|(?:turn|switch) dnd(?: mode)? (?:back )?off|disable dnd(?: mode)?|dnd off|(?:turn|switch) (?:back )?on "+notes+"|(?:turn|switch) "+notes+" (?:back )?on|(?:unmute|enable|allow|resume) "+notes,_=>new(Do.Quiet,"off"))
            ?? Match(q,"(?:show|open|show me|check|see|bring up|what are) (?:the |my |all my )?(?:notifications|notification (?:center|centre|panel))",_=>new(Do.Panel,"notifications"))
            ?? Match(q,"(?:clear|dismiss|delete|remove|get rid of|wipe)(?: all)?(?: (?:the|my|of my))? (?:windows )?notifications",_=>new(Do.Panel,"clear notifications"))
            ?? Match(q,"(?:show|open|show me|bring up) (?:the |my )?(?:quick settings|quick actions|action cent(?:er|re))",_=>new(Do.Panel,"quick"))
            ?? Match(q,"(?:open|show|show me|bring up|pull up|click|click on|press|hit) (?:the |my )?(?:windows )?start (?:menu|button)|(?:press|hit) the windows key",_=>new(Do.Panel,"start"));
    }

    static string? Spot(string s)
    {
        s=Regex.Replace(s,"\\b(?:the|my|of|screen|monitor|display|half|side|corner|hand|to|on|in|onto|quarter|part)\\b"," ");
        s=Regex.Replace(s,"\\s+"," ").Trim();
        return s switch{"left"=>"left","right"=>"right","top" or "upper"=>"top","bottom" or "lower"=>"bottom",
            "top left" or "upper left" or "left top"=>"top left","top right" or "upper right" or "right top"=>"top right",
            "bottom left" or "lower left" or "left bottom"=>"bottom left","bottom right" or "lower right" or "right bottom"=>"bottom right",_=>null};
    }
    // "Center this" in a text means the words, and "put it in the corner" in a drawing means the drawing. Only "snap it" is always a window.
    static bool Loose(string q)=>Regex.IsMatch(q,"^(?:cent(?:er|re)|put|move|place|send|make|resize) (?:it|this|that)(?: |$)(?!(?:current |active )?(?:window|app|application|program|browser)\\b)");
    static SystemJob? Snap(string q)
    {
        const string place="(?<at>(?:to |on |in |onto )?(?:the )?(?:(?:top|upper|bottom|lower|left|right)(?: (?:hand|left|right))?)(?: (?:half|side|corner|quarter|part))?(?: of (?:the |my )?(?:screen|monitor|display))?)";
        var named=Match(q,"(?:put|snap|place|move|dock) (?<a>[a-z0-9 ]{2,30}?) (?:to|on|in|onto) the (?<x>left|right)(?: (?:half|side))? and (?<b>[a-z0-9 ]{2,30}?) (?:to|on|in|onto) the (?<y>left|right)(?: (?:half|side))?",
            m=>m.Groups["x"].Value==m.Groups["y"].Value || Vague(m.Groups["a"].Value) || Vague(m.Groups["b"].Value)?null:
                m.Groups["x"].Value=="left"?new(Do.Pair,"named",App(m.Groups["a"].Value)+"|"+App(m.Groups["b"].Value)):new(Do.Pair,"named",App(m.Groups["b"].Value)+"|"+App(m.Groups["a"].Value)));
        if(named!=null)return named;
        return Match(q,"(?:put|place|snap|show|arrange|open) (?<a>[a-z0-9 ]{2,30}?) and (?<b>[a-z0-9 ]{2,30}?) (?:side by side|next to each other)",m=>Vague(m.Groups["a"].Value) || Vague(m.Groups["b"].Value)?null:new(Do.Pair,"named",App(m.Groups["a"].Value)+"|"+App(m.Groups["b"].Value)))
            ?? Match(q,"(?:put|place|snap|show|arrange) (?:these|the|my|both|the last|these two|the two|my two|two|both my)(?: last| two)? (?:windows|apps) (?:side by side|next to each other)|split (?:the|my) screen|side by side",_=>new(Do.Pair,"last"))
            // "Move this to the left" may mean the display on the left, so without a half or a corner only "snap" and "dock" count.
            ?? Match(q,"(?:snap|dock|tile) (?:"+This+" )?"+place,m=>Spot(m.Groups["at"].Value) is {} at?new(Do.Snap,at):null)
            ?? Match(q,"(?:put|move|place|send|make|resize) "+This+" (?:fill )?"+place,m=>Regex.IsMatch(m.Groups["at"].Value,"half|corner|quarter|part|side of|(?:top|upper|bottom|lower) (?:left|right)") && !Loose(q) && Spot(m.Groups["at"].Value) is {} at?new(Do.Snap,at):null)
            ?? Match(q,"(?:cent(?:er|re) "+This+"|(?:put|move|place) "+This+" (?:in|to|into) the (?:middle|center|centre)(?: of (?:the |my )?(?:screen|monitor|display))?)",_=>Loose(q)?null:new(Do.Snap,"center"))
            ?? Match(q,"(?:snap|dock) (?<a>[a-z0-9 ]{2,30}?) (?<at>(?:to|on) the (?:left|right)(?: (?:half|side))?)",m=>Vague(m.Groups["a"].Value)?null:new(Do.Snap,Spot(m.Groups["at"].Value)!,App(m.Groups["a"].Value)));
    }
    static string App(string s)=>Regex.Replace(Regex.Replace(s.Trim(),"^(?:the|my) ",""),"(?: (?:window|app))$","");
    static bool Vague(string s)=>Regex.IsMatch(s,"\\b(?:it|this|that|these|those|them|everything|all|text|words?|picture|image|file|folder|cursor|mouse|button)\\b") && !Regex.IsMatch(s,"^(?:microsoft )?word$");

    static SystemJob? Desktops(string q)
    {
        const string d="(?:virtual )?desktop";
        int Number(string s)=>Actions.Volume.Percent(s) ?? Array.IndexOf(["","first","second","third","fourth","fifth","sixth","seventh","eighth"],s);
        return Match(q,"(?:make|create|open|add|start|give me|new)(?: me)?(?: up)? ?(?:a |another )?(?:new |another |blank |empty )?"+d,_=>Regex.IsMatch(q,"\\b(?:new|another|virtual)\\b") || Regex.IsMatch(q,"^(?:make|create|add) ")?new(Do.Desktops,"new"):null)
            ?? Match(q,"(?:go|switch|move|change|take me|swipe|jump)(?: over)? (?:to )?(?:the |my )?next "+d+"|next "+d,_=>new(Do.Desktops,"next"))
            ?? Match(q,"(?:go|switch|move|change|take me|swipe|jump)(?: back| over)* (?:to )?(?:the |my )?(?:previous|last|other) "+d+"|previous "+d,_=>new(Do.Desktops,"previous"))
            ?? Match(q,"(?:go|switch|change|take me|jump)(?: back| over)* to (?:the )?(?:"+d+" (?:number )?(?<n>[a-z0-9]+)|(?<n>first|second|third|fourth|fifth) "+d+")",m=>Number(m.Groups["n"].Value) is >=1 and <=20 and int n?new(Do.Desktops,"go","",n):null)
            ?? Match(q,"(?:close|remove|delete|get rid of) (?:this|the current|my current|that) "+d+"|(?:close|remove|delete) the virtual desktop",_=>new(Do.Desktops,"close"))
            ?? Match(q,"(?:show|show me|see|open|view) (?:all )?(?:my |the )?(?:virtual )?desktops|(?:open |show )?task view|(?:show|show me|see|view) (?:me )?all (?:of )?(?:my |the )?(?:open )?(?:windows|apps)|(?:what|which) (?:windows|apps) (?:are|do i have) open",_=>new(Do.Desktops,"view"))
            ?? Match(q,"(?:which|what) "+d+" (?:am i on|is this|are we on)|how many (?:virtual )?desktops (?:do i have|are (?:there|open))",_=>new(Do.Desktops,"read"))
            ?? Match(q,"(?:move|send|put) "+This+" (?:to|on|onto) (?:the |my |a |another )?(?:next |other |new |previous |second |first )*"+d+"(?: [a-z0-9]+)?",_=>new(Do.Desktops,"carry"));
    }

    static SystemJob? Clip(string q)
    {
        const string old="(?:clipboard history|copy history|(?:things|everything|stuff) (?:that )?i(?:ve)? copied)";
        return Match(q,"(?:show|open|show me|bring up|see|view|pull up)(?: me)? (?:the |my |all (?:the )?)?"+old+"|what (?:have i|did i) cop(?:y|ied)(?: (?:earlier|before|today|recently))?",_=>new(Do.Clipboard,"show"))
            ?? Match(q,"(?:clear|empty|delete|wipe|erase) (?:the |my |all my )?(?:"+old+")",_=>new(Do.Clipboard,"clear all"))
            ?? Match(q,"(?:clear|empty|wipe) (?:the |my )?clipboard",_=>new(Do.Clipboard,"clear"))
            ?? Match(q,"(?:whats|what is|read|check|tell me whats|tell me what is) (?:on |in )?(?:the |my )?clipboard|read (?:me )?what i copied|what did i (?:just |last )copy",_=>new(Do.Clipboard,"read"))
            ?? Match(q,"(?:turn|switch) on (?:the |my )?clipboard history|(?:turn|switch) (?:the |my )?clipboard history on|enable (?:the |my )?clipboard history",_=>new(Do.Clipboard,"on"))
            ?? Match(q,"(?:turn|switch) off (?:the |my )?clipboard history|(?:turn|switch) (?:the |my )?clipboard history off|disable (?:the |my )?clipboard history",_=>new(Do.Clipboard,"off"))
            ?? Match(q,"paste (?:the |my )?(?:(?<n>second|2nd|third|3rd|fourth|4th|fifth|5th)(?: to)?(?: last| latest| most recent)?|previous) (?:thing|one|item|text|copy|clipboard item)(?: (?:that )?i (?:copied|cut))?|paste (?:what|the (?:thing|one|text)) (?:that )?i (?:copied|had) before (?:that|this|it)|paste (?:the one|what i copied) before",
                m=>new(Do.Clipboard,"paste","",m.Groups["n"].Value is {Length:>0} n?n[0] switch{'s' or '2'=>2,'t' or '3'=>3,'4'=>4,_=>n.StartsWith("fo",StringComparison.Ordinal)?4:5}:2));
    }

    static SystemJob? Shot(string q)
    {
        const string shot="(?:screenshot|screen capture|snapshot)",take="(?:take|grab|make|get|capture|save)(?: me)? (?:a |another |one )?(?:quick |new )?"+shot;
        const string window="(?:(?:of |the |just |only )*(?:this|the|my|current|active|front) (?:(?:current|active|front) )?(?:window|app|program|browser))";
        const string copy="(?: (?:and|to) (?:then )?(?:copy it|copy(?: it)? to (?:the |my )?clipboard|(?:the |my )?clipboard|put it (?:on|in) (?:the |my )?clipboard))";
        return Match(q,"(?:"+take+" "+window+"|"+shot+" "+window+"|capture "+window+")(?<c>"+copy+")?",m=>new(Do.Shot,"window",m.Groups["c"].Success?"copy":""))
            ?? Match(q,"(?:"+take+"|"+shot+"(?: (?:this|it|that|(?:the|my) screen))?)"+copy+"|copy (?:a |the )?"+shot+"(?: of (?:the|my) screen)?|copy (?:the |my )(?:whole )?screen",_=>new(Do.Shot,"screen","copy"))
            ?? Match(q,shot+"(?: (?:this|it|that|(?:the|my)(?: whole| entire| full)? screen))?",_=>new(Do.Shot,"screen"))
            ?? Match(q,shot+" (?:the |my )?(?<x>(?:left|right|main|primary|second|other|middle|laptop|top|bottom) (?:screen|monitor|display)|(?:screen|monitor|display) [a-z0-9]+)",m=>new(Do.Shot,"screen","on "+m.Groups["x"].Value))
            ?? Match(q,take+" (?:of )?(?:just )?(?:a )?(?:part|piece|area|section|region|corner)(?: of (?:the |my )?(?:screen|window|page))?|(?:snip|crop) (?:the |my |a (?:part|piece) of (?:the |my ))?screen|let me (?:pick|select|choose) (?:what|an area) to (?:capture|screenshot)|(?:take|make) a snip",_=>new(Do.Shot,"area"))
            ?? Match(q,"(?:record|start recording) (?:the |my )?screen|(?:make|take|start) a (?:screen ?recording|video of (?:the |my )screen)",_=>new(Do.Shot,"record"))
            ?? Match(q,"(?:show|open|show me)(?: me)? (?:the |my )?(?:last|latest|newest) "+shot+"|(?:show|open) (?:me )?(?:the |that )?"+shot+"(?: (?:i|you) just took)?|where (?:is|did you (?:save|put)) (?:the |my |that )?"+shot,_=>new(Do.Shot,"last"))
            ?? Match(q,"(?:show|open|show me)(?: me)? (?:all )?(?:the |my )?(?:screenshots|screenshots? folder)|where are my screenshots",_=>new(Do.Shot,"folder"));
    }

    static SystemJob? Look(string q)
    {
        return Match(q,"(?:is|am i (?:in|using)) (?:the |my pc in |windows in )?(?:dark|light) mode(?: on)?",_=>new(Do.Look,"read"))
            ?? Match(q,"(?:(?:turn|switch) (?:back )?on|enable|activate|use|(?:switch|change|go|turn|put)(?: (?:windows|my pc|the pc|my computer|everything|it))?(?: back)? (?:in)?to|go|open|give me) (?:the )?(?<m>dark|light) (?:mode|theme)|(?:turn|switch) (?<m>dark|light) mode (?:back )?on|(?<m>dark|light) mode(?: on)?|make (?:windows|my pc|everything) (?<m>dark|light)",m=>new(Do.Look,m.Groups["m"].Value))
            ?? Match(q,"(?:turn|switch) off (?:the )?(?<m>dark|light) mode|(?:turn|switch) (?<m>dark|light) mode off|disable (?:the )?(?<m>dark|light) mode",m=>new(Do.Look,m.Groups["m"].Value=="dark"?"light":"dark"))
            ?? Match(q,"(?:turn|switch) off (?:the )?transparency(?: effects)?|disable (?:the )?transparency(?: effects)?",_=>new(Do.Look,"solid"))
            ?? Match(q,"(?:turn|switch) (?:back )?on (?:the )?transparency(?: effects)?|enable (?:the )?transparency(?: effects)?",_=>new(Do.Look,"clear"))
            ?? Match(q,"(?:show|show me|unhide|see) (?:the |my |all )?(?:hidden|invisible) (?:files|folders|items)(?: and folders)?",_=>new(Do.Files,"show hidden"))
            ?? Match(q,"(?:hide|stop showing) (?:the |my |all )?(?:hidden|invisible) (?:files|folders|items)(?: (?:and folders|again))*",_=>new(Do.Files,"hide hidden"))
            ?? Match(q,"(?:show|show me|turn on|see) (?:the |my |all )?file (?:extensions|name extensions|endings|types)",_=>new(Do.Files,"show endings"))
            ?? Match(q,"(?:hide|turn off|stop showing) (?:the |my |all )?file (?:extensions|name extensions|endings|types)(?: again)?",_=>new(Do.Files,"hide endings"))
            ?? Match(q,"(?:auto ?hide|hide)(?: automatically)? (?:the |my )?task ?bar(?: automatically)?|make (?:the |my )?task ?bar (?:disappear|hide(?: automatically)?)",_=>new(Do.Taskbar,"hide"))
            ?? Match(q,"(?:always show|show|bring back|keep|unhide|stop hiding|show me) (?:the |my )?task ?bar(?: (?:back|again|always|visible|all the time))*",_=>new(Do.Taskbar,"show"))
            ?? Match(q,"(?:keep|leave) (?:the |my )?(?:screens?|display|pc|computer|laptop|monitors?) (?:on|awake)(?: (?:for now|until i say))?|dont let (?:the |my )?(?:screen|pc|computer|laptop) (?:sleep|turn off|go (?:to sleep|off|dark))|stay awake",_=>new(Do.Awake,"on"))
            ?? Match(q,"let (?:the |my )?(?:screen|pc|computer|laptop) (?:sleep|turn off|go (?:to sleep|off))(?: again)?|stop keeping (?:the |my )?(?:screen|pc|computer|laptop) (?:on|awake)",_=>new(Do.Awake,"off"));
    }

    static SystemJob? Net(string q)
    {
        const string net="(?:wifi|internet|network|wireless)";
        return Match(q,"(?:what|which) (?:wifi|network|wifi network|internet) (?:am i|is my (?:pc|computer)|are we) (?:on|using|connected to)|(?:whats|what is) (?:the name of )?my (?:wifi|network)(?: (?:name|called))?|am i (?:connected to|on) (?:the )?"+net+"|(?:is|check if) (?:the |my )?(?:internet|connection)(?: is)? (?:working|connected|on|up)|am i online|do i have internet|check my (?:internet )?connection",_=>new(Do.Wifi,"read"))
            ?? Match(q,"(?:show|list|what|which|see|find)(?: me)?(?: (?:the|all|my|all the))? (?:available |nearby )?(?:wifi|wireless)(?: networks?| connections?)(?: (?:are (?:there|available|near me|nearby)|around here|nearby))?|(?:what|which) networks are (?:there|available|nearby)",_=>new(Do.Panel,"networks"))
            ?? Match(q,"(?:connect|join|switch|change|reconnect)(?: me| my pc| my computer)?(?: back)?(?: to)? (?:the |my )?(?:(?:wifi|network|wifi network) (?:called |named )?(?<x>[a-z0-9 ]{2,32})|(?<x>[a-z0-9 ]{2,32}?) (?:wifi|network|wifi network))",m=>Regex.IsMatch(m.Groups["x"].Value,"^(?:a|another|different|new|the|other|back|again|off|on|to)\\b|\\b(?:tab|page|password|name|channel|key|of|driver|adapter|card)\\b")?null:new(Do.Wifi,"join",m.Groups["x"].Value.Trim()))
            ?? Match(q,"disconnect(?: me)? from (?:the |this |my )?(?:wifi|network|wifi network)|disconnect (?:the |my )?wifi",_=>new(Do.Wifi,"leave"))
            ?? Match(q,"(?:what|which) (?:bluetooth )?devices (?:are|is) (?:connected|paired|on bluetooth)|(?:whats|what is) connected (?:to|over|by|with|via) (?:my )?bluetooth|(?:what|which|list|show me)(?: my| the)? bluetooth devices(?: (?:are connected|do i have|are on))?|(?:are|is) my (?:"+Phones+"|mouse|keyboard|controller) connected",_=>new(Do.Bluetooth,"list"))
            ?? Match(q,"(?:connect|pair|reconnect|disconnect|unpair)(?: to| from)? (?:the |my )?(?<x>"+Phones+"|"+Speakers+"|(?:bluetooth )?(?:controller|mouse|keyboard))(?: (?:by|with|over|via|to|through) (?:bluetooth|my pc|my computer|this pc))?",_=>new(Do.Panel,"bluetooth"));
    }

    static readonly Dictionary<string,string> Browsers=new(){["chrome"]="Google Chrome",["google chrome"]="Google Chrome",["edge"]="Microsoft Edge",["microsoft edge"]="Microsoft Edge",["firefox"]="Firefox",["brave"]="Brave",["opera"]="Opera",["vivaldi"]="Vivaldi"};
    static SystemJob? Default(string q)
    {
        const string kind="(?<k>(?:web )?browser|(?:pdf|video|music|media|photo|picture|image|mail|email)(?: (?:player|viewer|reader|app|program|editor))?)";
        return Match(q,"(?:whats|what is|which is|which|what)(?: app| browser)?(?: is)? (?:my |the )?default "+kind+"|(?:what|which) (?:browser|app) opens (?:my )?(?<k>links|pdfs?)",m=>new(Do.Default,"read",Sort(m.Groups["k"].Value)))
            ?? Match(q,"(?:make|set|use) (?<a>[a-z0-9 ]{2,30}?) (?:as |to be |be )?(?:my |the )?default(?: "+kind+")?|(?:change|set|switch) (?:my |the )?default "+kind+" to (?<a>[a-z0-9 ]{2,30})|(?:always )?open (?:my |all |all my )?(?<k>pdfs?|links|videos|photos|pictures) (?:with|in) (?<a>[a-z0-9 ]{2,30}?)(?: (?:from now on|by default|always))?",
                m=>Regex.IsMatch(m.Groups["a"].Value,"^(?:it|this|that|the)\\b") || !Regex.IsMatch(q,"default|always|from now on") && !Regex.IsMatch(m.Groups["k"].Value,"^(?:pdfs|links)$") || !m.Groups["k"].Success && !Browsers.ContainsKey(m.Groups["a"].Value.Trim())?null:new(Do.Default,"set",(Browsers.TryGetValue(m.Groups["a"].Value.Trim(),out var full)?full:m.Groups["a"].Value.Trim())+"|"+Sort(m.Groups["k"].Value)));
    }
    static string Sort(string k)=>k.StartsWith("pdf",StringComparison.Ordinal)?"pdf":k.StartsWith("video",StringComparison.Ordinal) || k.StartsWith("media",StringComparison.Ordinal)?"video":k.StartsWith("music",StringComparison.Ordinal)?"music":
        Regex.IsMatch(k,"^(?:photo|picture|image)")?"picture":k.Contains("mail")?"mail":"browser";

    /// <summary>What it is as one of several things. Null when it leaves something open that waits for the person,
    /// such as a screen on trial, the notifications or the frame of a picture: then nothing can follow it.</summary>
    internal PartKind? InList=>(Kind,Action) switch{
        // It may not be one of these after all: only a look at the open windows, the devices or the networks can tell.
        (Do.Sound,"use") when !SystemPick.NamesDevice(What)=>null,
        (Do.Pair,"named") or (Do.Wifi,"join")=>null,(Do.Snap,_) when What!=""=>null,(Do.Displays,"second")=>null,
        // The panel closes again by itself, and a dark screen wakes with the next key.
        (Do.Panel,"clear notifications")=>PartKind.Windows,(Do.Power,"screen off")=>PartKind.Control,
        (Do.Mode or Do.Panel or Do.Power,_) or (Do.Desktops,"view" or "carry") or (Do.Clipboard,"show") or (Do.Shot,"record" or "last" or "folder")=>null,
        (Do.Snap,_) when What==""=>PartKind.Front,
        // Another window can be in front after these.
        (Do.Snap or Do.Pair or Do.Desktops or Do.Displays or Do.Default or Do.Scale,_)=>PartKind.Windows,
        (Do.Clipboard,"paste")=>PartKind.Key,(Do.Shot,_)=>PartKind.Picture,_=>PartKind.Control};

    /// <summary>What to ask first, or null. Only what cuts the person off, takes a picture away or can't be taken back.</summary>
    internal string? Question=>(Kind,Action) switch{
        (Do.Mic,"mute")=>"Mute the microphone for every app? Then I can’t hear you either, until you type “unmute my microphone”.",
        (Do.Displays,"duplicate")=>"Show the same picture on all screens? Windows can move your open windows.",
        (Do.Displays,"first")=>"Use only the main screen and turn the others off?",
        (Do.Panel,"clear notifications")=>"Clear all your notifications? They can’t be brought back.",
        (Do.Clipboard,"clear all")=>"Clear the clipboard history? Pinned items stay. The rest can’t be brought back.",
        (Do.Wifi,"leave")=>"Disconnect from this Wi-Fi? Online AI stops until you are connected again.",
        _=>null};
    internal string Summary=>Question??(Kind+": "+(Action+" "+What.Replace("|"," and ")).Trim()+"?");
}
