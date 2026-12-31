using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>"Open the insert menu and choose special character", "right-click notes and choose rename". Pure code: it only reads the person's own words.</summary>
/// <param name="Steps">What to open, from the outside in, and last what to choose.</param>
/// <param name="Point">What to right-click. Null when no right-click was asked for, empty for the item at the cursor.</param>
/// <param name="Near">What the three dots belong to.</param>
/// <param name="On">Whether the entry must end up on or off.</param>
/// <param name="Guessed">The model picked it. Then it is asked about, whatever it does.</param>
/// <param name="App">The program it is in, filled in by the walk.</param>
/// <param name="Sure">The words say that it is a menu. Otherwise the window has to show one with that name.</param>
internal sealed record MenuRequest(string[] Steps,string? Point=null,string Near="",bool? On=null,bool Sure=false,bool Tab=false,bool Guessed=false,string App="")
{
    /// <summary>The program the person named, when they named one. In another one nothing is chosen.</summary>
    internal string In{get;init;}="";
    /// <summary>The first step when it is a button with dots, or the main menu of the program itself.</summary>
    internal const string More="@more",Main="@main";
    /// <summary>A yes to the whole way through the menus. What lasts at its end is still a question of its own.</summary>
    internal const string Way="@way";
    /// <summary>Before a step that is in the person's own words, so the idea counts and not the name.</summary>
    internal const char Own='\u0002';
    internal bool OwnWords=>Steps[^1].StartsWith(Own);
    /// <summary>The menu wasn't named, so every one of them may hold the entry.</summary>
    internal bool Anywhere=>Steps.Length==1 && Point==null;
    /// <summary>An empty place, for the menu of the folder or desktop itself.</summary>
    internal bool Background=>Point is {} p && Regex.IsMatch(p,@"^(?:an? |the |some )?(?:(?:empty|blank|free) (?:spot|space|area|place|part)|background)(?: .*)?$",Options);
    /// <summary>What has the cursor, such as a text or a drawing. Its menu opens with the menu key and keeps what is marked.</summary>
    internal bool Whole=>Point is {} p && Regex.IsMatch(p,@"^(?:the |my |this |that )?(?:text|words?|selection|selected (?:text|words?)|document|cursor|page|(?:text )?(?:box|field))$",Options);

    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Verb=@"(?:choose|select(?! (?:all|everything)\b)|pick|click(?: on)?|press|hit|tap(?: on)?|open(?! with\b)(?: up)?|go (?:in)?to|get me|pull up|use|hover over|expand|show|pull down|drop down|bring up)";
    const string Known=@"^(?:file|edit|view|insert|format|tools?|help|window|options?|settings|styles?|table|form|sheet|data|slide|slide show|arrange|extras|media|playback|audio|video|subtitles?|search|encoding|language|macro|run|plugins|profile|scene collection|docks|favorites|image|layers?|colou?rs?|filters?|select|draw|design|layout|references|review|mailings|home|history|bookmarks|go|selection|terminal|sort|new|share|more|account|adjustments?|effects?|generate|tracks?|analyze|objects?|paths?|text|extensions?|transport|actions?|play|project|build|debug|navigate|message|folder|record|database|chart|shapes?|model|render|node|add|device|script|sequence|clip|markers?|graphics|type|map|channel|title|mixer|\?)$";
    const string Dots=@"(?:(?:the )?(?:(?:three|3|triple)[- ]?(?:dots?|dotted)|dots|ellipsis|kebab|overflow|more(?: options| actions)?|(?:more )?options)(?: (?:button|icon|menu))*|⋮|⋯|\.\.\.)";

    // What is done to the thing that was right-clicked, or whose dots were opened: "… and mute it".
    const string Act=@"(?:pin|unpin|mute|unmute|delete|remove|save|copy|cut|paste|rename|open|add|move|reply|forward|share|compress|zip|unzip|extract|print|download|play|pause|hide|show|archive|leave|block|report|mark|edit|duplicate|uninstall|install|sort|refresh|inspect|translate|close|reload|like|follow|unfollow|export|star|lock|unlock|group|ungroup|rotate|view|eject|go to)";
    const string Program=@"(?:steam|discord|spotify|vlc|obs|gimp|chrome|edge|firefox|brave|notepad(?:\+\+)?|paint|vs ?code|visual studio code|file explorer|explorer|word|excel|powerpoint|outlook|libreoffice|audacity|inkscape)";

    /// <param name="cmd">The words after Actions.CommandText. Never words of a model or of the screen.</param>
    internal static MenuRequest? Read(string cmd)
    {
        // "The file menu is too long" only tells something.
        if(Asked.Of(cmd)==Asked.Kind.Told)return null;
        // "Go to view, then downloads, in Steam".
        var where=Regex.Match(cmd,$@"^(?<rest>.+?),? in (?<app>{Program})[.! ]*$",Options);
        return where.Success && ReadHere(where.Groups["rest"].Value) is {} here?here with{In=where.Groups["app"].Value}:ReadHere(cmd);
    }
    static MenuRequest? ReadHere(string cmd)
    {
        if(cmd.Length>160 || cmd.IndexOfAny(['\n','\r','?'])>=0 && !cmd.Contains("? menu"))return null;
        string q=Regex.Replace(cmd.Trim().TrimEnd('.','!'),@"\s+"," ").Replace('’','\'');
        q=Regex.Replace(q,@"^(?:please |can you |could you |would you |will you |just |now )+|[, ]+(?:please|for me|now|thanks|thank you)$","",Options);
        q=Regex.Replace(Regex.Replace(q,@"\bquestion mark menu\b","? menu",Options),@"\bselect everything\b","select all",Options);
        q=Regex.Replace(Regex.Replace(q,@" slash ","/",Options),@"(?<=\b(?:menu|dots|dot menu|button|icon)) (?:at|in|on) the (?:very )?(?:top|bottom|upper|lower)(?: (?:left|right))?(?: corner)?\b","",Options);
        q=Regex.Replace(q,@"\bthe menu with the (?:(?:three|3) )?dots\b","the three dots menu",Options);
        q=Regex.Replace(q,@"(?<=\S)(?: thing)(?= (?:under|in|from) )|(?<=(?:then|and) .+) again$","",Options);
        // "Take a snapshot, that's in the video menu" and "under tools there's a wizard, start that" are said the other way round.
        var behind=Regex.Match(q,@"^(?<leaf>[^,]+), (?:it's|it is|that's|that is|which is|should be) (?:in|under|on) (?:the )?(?<a>[^,]+?)(?<m> menu)?(?:, (?<b>[^,]+))?$",Options);
        // "Soup, that's on the lunch menu" is no program's menu.
        if(behind.Success && Regex.IsMatch(behind.Groups["a"].Value,Known,Options) && !Regex.IsMatch(behind.Groups["leaf"].Value,@"^(?:i|we|he|she|they|it|there|that|this|my|the)\b|\b(?:is|are|was|were)\b",Options))
            q="in the "+behind.Groups["a"].Value+" menu"+(behind.Groups["b"].Success?", under "+behind.Groups["b"].Value:"")+", choose "+Regex.Replace(behind.Groups["leaf"].Value,$"^(?:{Verb}|grab|get|bring me) ","",Options);
        var there=Regex.Match(q,@"^(?:in|under) (?:the )?(?<a>[^,]+?)(?<m> menu)?,? there(?:'s| is| should be) (?:an? |the )?(?<leaf>[^,]+?)(?:,| and) (?:start|open|click|choose|pick|press|run|select|launch|show|use)(?: on)? (?:that|it|this)(?: one)?$",Options);
        // "In the file there's a mistake, open it" speaks of a file.
        if(there.Success && there.Groups["m"].Success && Regex.IsMatch(there.Groups["a"].Value,Known,Options))q="in the "+there.Groups["a"].Value+" menu, choose "+there.Groups["leaf"].Value;
        if(Regex.IsMatch(q,@"\b(?:don't|do not|never|without|instead of|except|unless|if|when|how (?:do|to|can|would)|what|why|which|where|or)\b",Options) || Regex.IsMatch(q,@"^(?:type|write(?![- ]?click)|say|search|tell me|send)\b",Options))return null;
        // "More options, hide the rest" and "the dots, move them left" are talk. With "open", "menu" or "button" they are a request.
        if(Regex.IsMatch(q,@"^(?:the )?(?:more )?options\b(?! (?:menu|button|icon)\b)",Options) || Regex.IsMatch(q,$@"^{Dots}.*\b(?:them|these|those)\b",Options))return null;
        // Two menus, or something else after the entry, are several requests.
        // "Right-click the message and delete it": what follows is the entry, in the words of a command.
        var act=Regex.Match(q,$@"^(?<at>(?:right|write)[- ]?(?:click|tap)(?: on)? [^,]+?|(?:(?:click|open|press|hit|use|tap)(?: on)? )?{Dots}(?: (?:next to|for|of|on|beside|by) [^,]+?)?)(?:,? and then|,? and|,? then|,) (?<do>{Act}\b(?! (?:me|us|him|them)\b)[^,]*?)$",Options);
        if(act.Success && !Regex.IsMatch(act.Groups["at"].Value,@" (?:and|then) |(?:click|tap) (?:is|was|does|doesn't|did|has|isn't|works?)\b",Options)){
            string what=Doing(act.Groups["do"].Value);
            q=act.Groups["at"].Value+", then "+what;
        }
        else if(Regex.IsMatch(q,@"\bmenu\b.*\b(?:then|and) .*(?<!sub)menu\b|\b(?:and|then) (?:then )?(?:type|write|name it|call it|paste|copy it|close|play|scroll|search|send|tell|read|say|press (?:enter|escape|ok|save|control|ctrl|alt|tab)|hit enter|wait)\b",Options) && !Regex.IsMatch(q,@"\bin the menus$",Options))return null;
        bool? on=null;
        string State(string leaf){
            var m=Regex.Match(leaf,@"^(?:turn|switch) (?<w>on|off) (?:the )?(?<n>.+)$|^(?:turn|switch) (?:the )?(?<n>.+?) (?<w>on|off)$|^(?<w>enable|disable|check|tick|untick|uncheck) (?:the )?(?<n>.+)$",Options);
            if(!m.Success)return leaf;
            on=m.Groups["w"].Value.ToLowerInvariant() is "on" or "enable" or "check" or "tick";
            return m.Groups["n"].Value;
        }

        // "Right-click notes and choose properties".
        var right=Regex.Match(q,@"^(?:right|write)[- ]?(?:click|tap)(?: on)?(?: (?<rest>.+))?$",Options);
        if(right.Success){
            var parts=Split(right.Groups["rest"].Value).ToList();
            if(parts.Count<2 || Regex.IsMatch(parts[0],@"^(?:is|was|does|doesn't|did|has|isn't|works?)\b",Options))return null;
            string at=Regex.Replace(parts[0],@"^(?:the|my|on|in) ","",Options);
            if(Regex.IsMatch(at,@"^(?:it|here|there|this|that)(?: (?:one|item|file|folder|icon|picture|image|song|row))?$",Options))at="";
            var after=parts.Skip(1).Select(Plain).ToArray();after[^1]=Leaf(State(parts[^1]));
            return after.All(Good)?new(after,at,On:on,Sure:true):null;
        }
        // "Under view, …" and "in the view menu, under show, choose file name extensions".
        var plainIn=Regex.Match(q,$@"^(?:in|from|under|inside) (?:the )?(?<a>\S+(?: \S+)?) menu,? (?!{Verb}\b|(?:under|in|inside|there|i|we|he|she|they|it|you|is|are|was|the|a|an|my|what|and|turn|switch|enable|disable|tick|untick|please|read|tell|say|find|look|nothing|something|everything)\b)(?<leaf>\S+(?: \S+){{0,5}})$",Options);
        if(plainIn.Success && Regex.IsMatch(plainIn.Groups["a"].Value,Known,Options))return Make([plainIn.Groups["a"].Value,Regex.Replace(plainIn.Groups["leaf"].Value,"^(?:start|launch|run) (?=(?:an?|the|my) )","",Options)],"menu");
        var useTo=Regex.Match(q,$@"^use the (?:(?<a>\S+(?: \S+)?) )?menu to (?<leaf>(?:{Act}|{Verb}|clear|change|turn|check|zoom|find|reset|create|start) \S+(?: \S+){{0,4}})$",Options);
        if(useTo.Success)return Make([useTo.Groups["a"].Success?useTo.Groups["a"].Value:"menu",useTo.Groups["leaf"].Value],"menu");
        // "Sort by date using the sort menu".
        var sort=Regex.Match(q,@"^sort (?:this |these |them |everything )?by (?<leaf>\S+(?: \S+)?) (?:using|with|in|from) the sort(?: by)? menu$",Options);
        if(sort.Success)return Make(["sort",sort.Groups["leaf"].Value],"menu");
        var beneath=Regex.Match(q,$@"^{Verb} (?:the )?(?<leaf>\S+(?: \S+){{0,5}}) under (?:the )?(?<a>\S+(?: \S+)?)$",Options);
        if(beneath.Success && Regex.IsMatch(beneath.Groups["a"].Value,Known,Options) && !Regex.IsMatch(beneath.Groups["leaf"].Value,$@",|\b(?:then|menu)\b|\band {Verb}\b",Options))return Make([beneath.Groups["a"].Value,beneath.Groups["leaf"].Value],"");
        var into=Regex.Match(q,$@"^(?:in|on|from|under|inside|using|with) (?:the )?(?<a>.+?) (?<k>submenu|menu|tab|ribbon)(?:,? (?:then )?(?:under|in|inside) (?:the )?(?<b>.+?)(?: (?:submenu|menu|group|section))?)?,? (?:and )?(?<v>{Verb}|turn on|turn off|switch on|switch off|enable|disable|tick|untick) (?<leaf>.+)$",Options);
        if(into.Success){
            string first=into.Groups["a"].Value,leaf=into.Groups["leaf"].Value,verb=into.Groups["v"].Value;
            if(!Regex.IsMatch(verb,"^"+Verb+"$",Options))leaf=verb+" "+leaf;
            leaf=Regex.Replace(leaf,"^the ","",Options);
            var all=new List<string>{first};
            if(into.Groups["b"].Success)all.Add(into.Groups["b"].Value);
            all.AddRange(Split(leaf));
            return Make(all,into.Groups["k"].Value);
        }
        // "Zoom in in the zoom submenu of the view menu", "word count in the menus".
        var from=Regex.Match(q,$@"^(?:(?:{Verb}|find) )?(?<leaf>.+?) (?:in|from|on|under|inside) (?:the )?(?:(?<any>menus|menu bar)|(?<a>(?!(?:in|on|from|under|the) )(?:(?! (?:in|on|from|of|under|inside) (?:the|my) ).)+?) (?<k>submenu|menu|tab|ribbon)(?: (?:of|in|on|under|inside|from) (?:the )?(?<b>.+?) (?:menu|tab|ribbon))?)$",Options);
        if(from.Success && !Regex.IsMatch(from.Groups["leaf"].Value,$@",| (?:then|and) (?:{Verb})\b",Options) && Regex.IsMatch(q,"^"+Verb+@"\b|^(?:select|turn|switch|enable|disable|tick|untick|find)\b",Options)){
            string leaf=Regex.Replace(from.Groups["leaf"].Value,"^the ","",Options);
            if(from.Groups["any"].Success){leaf=State(leaf);return Good(leaf)?new([Plain(leaf)],On:on,Sure:true):null;}
            var all=new List<string>();
            if(from.Groups["b"].Success)all.Add(from.Groups["b"].Value);
            all.Add(from.Groups["a"].Value);all.Add(leaf);
            return Make(all,from.Groups["k"].Value);
        }
        var named=Regex.Match(q,@"^the (?<leaf>\S+(?: \S+){0,3}) (?:option|entry|command|item) (?:in|from|under|inside) (?:the )?(?<a>\S+(?: \S+)?) menu$",Options);
        if(named.Success)return Make([named.Groups["a"].Value,named.Groups["leaf"].Value],"menu");
        var under=Regex.Match(q,$@"^(?:under|in|from|inside) (?:the )?(?<a>.+?),? (?:(?:choose|pick|select(?! all\b)|click(?: on)?) (?<leaf>.+)|(?<leaf>(?:turn|switch) (?:on|off) .+|(?:enable|disable|tick|untick) .+))$",Options);
        if(under.Success && Regex.IsMatch(under.Groups["a"].Value,Known,Options))return Make([under.Groups["a"].Value,..Split(Regex.Replace(under.Groups["leaf"].Value,"^the ","",Options))],"");
        var bare=Regex.Match(q,@"^(?<leaf>\S+(?: \S+){0,3}) (?:in|from) the (?<a>\S+(?: \S+)?) menu$",Options);
        if(bare.Success && !Regex.IsMatch(bare.Groups["leaf"].Value,@"\b(?:is|are|was|were|has|have|there|i|you|we|he|she|they|my|it|see|like|want|need|nothing|something|anything|problem|bug|error|read|explain|find|look|show|list|and|then)\b",Options))
            return Make([bare.Groups["a"].Value,bare.Groups["leaf"].Value],"menu");
        var plainly=Regex.Match(q,@"^(?:the )?(?<a>\S+(?: \S+)?) menu, (?:then )?(?!then |please|read|what|and|is|it)(?<rest>.+)$",Options);
        if(plainly.Success)return Make([plainly.Groups["a"].Value+" menu",..Split(plainly.Groups["rest"].Value)],"");
        // "Open format, then align text, then centered", "File > Export > PDF".
        q=Regex.Replace(q,@"(?<=, |then |and )there (?:should be|must be|is) (?:an? |the )?(?<n>[^,]+?)(?: in there| there)?$","${n}",Options);
        q=Regex.Replace(q,$@"^(?<m>{Verb} (?:the )?\S+(?: \S+)? menu),? and (?:then )?(?={Act}\b|reset\b|clear\b|start\b|check for\b)","${m}, then ",Options);
        if(Regex.IsMatch(q,$"^{Dots}(?: |,)",Options))q="open "+q;
        if(!Regex.IsMatch(q,$@"^(?:{Verb}) |[>→»]",Options))return null;
        var chain=Split(Regex.Replace(q,$@"^(?:{Verb}) ","",Options)).ToList();
        return chain.Count<2?null:Make(chain,"");

        MenuRequest? Make(List<string> all,string kind){
            all=all.SelectMany((p,i)=>i==0?[p]:Split(p)).ToList();
            string first=Regex.Replace(Regex.Replace(all[0],@"^(?:the|my) ","",Options),@"(?<=^(?:chrome|edge|browser|firefox|brave|program))'s$","",Options),near="";
            bool sure=kind!="",tab=kind.ToLowerInvariant() is "tab" or "ribbon";
            var dots=Regex.Match(first,$@"^(?<d>{Dots})(?: (?:next to|for|of|on|beside|by|at the top of|in|from) (?<n>.+))?$",Options);
            var owned=Regex.Match(first,$@"^(?<n>.+?)(?:'s)? (?<d>(?:three|3)[- ]dots?|(?:more )?options|overflow)(?: (?:button|menu))?$",Options);
            string? head=null;
            // Windows' own Start menu and "the second video" have their own routes.
            if(Regex.IsMatch(first,@"^(?:windows )?start(?: menu)?$",Options) || Regex.IsMatch(near=dots.Success?dots.Groups["n"].Value:"",@"\b(?:first|second|third|fourth|fifth|last|top|bottom|left|right|\d+(?:st|nd|rd|th)) (?:video|clip|thumbnail|one|result)\b",Options))return null;
            if(Regex.IsMatch(first,"^menu$",Options)){head=More;sure=true;}
            if(dots.Success && !(kind=="" && first.ToLowerInvariant() is "options" or "more")){head=More;near=dots.Groups["n"].Value;sure=true;}
            else if(owned.Success && (kind!="" || Regex.IsMatch(owned.Groups["d"].Value,"dot",Options))){head=More;near=owned.Groups["n"].Value;}
            else if(Regex.IsMatch(first,@"^(?:settings and more|(?:the )?(?:chrome|edge|browser|firefox|brave|hamburger|main|app(?:lication)?|program)(?: menu)?|hamburger icon)$",Options) && (kind!="" || !Regex.IsMatch(first,@"^(?:the )?(?:chrome|edge|browser|firefox|brave|main|app(?:lication)?|program)$",Options))){head=Main;sure=true;}
            near=Regex.Replace(Regex.Replace(near,@"^(?:the|my) ","",Options),@" (?:menu|button)$","",Options);
            if(head==More && Regex.IsMatch(near,@"^(?:chrome|edge|browser|firefox|brave|window|the browser)$",Options)){head=Main;near="";}
            sure|=head!=null;
            if(head==null){
                bool said=Regex.IsMatch(first,@" (?:menu|submenu|drop ?down|list)$",Options);
                sure|=said;tab|=Regex.IsMatch(first," tab$",Options);sure|=tab;
                // Tabs of a browser are opened, closed and switched between elsewhere.
                if(tab && (Regex.IsMatch(first,@"\b(?:an?|new|another|next|previous|other|first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|last|this|that|these|all|left|right|current|same|old|open|close|private|incognito|browser|\d+(?:st|nd|rd|th)?)\b",Options) ||
                    Regex.IsMatch(q,@"^(?:close|get rid|press \S+ close|duplicate|mute|pin|unpin|reopen|move)\b",Options)))return null;
                head=Plain(first);
                if(head.Split(' ').Length>5)return null;
                if(!sure && !Regex.IsMatch(head,Known,Options) && !Regex.IsMatch(q,@"^(?:click|open|press|expand) .+\b(?:choose|pick|select)\b",Options))return null;
            }
            var steps=all.Skip(1).Select(Plain).Prepend(head).ToArray();
            if(steps.Length<2)return null;
            steps[^1]=Leaf(State(Regex.Replace(all[^1],"^make (?:it|this|that) (?:go )?(?=(?:much |a bit |a little )?\\S+$)","",Options)));
            return steps.Length<=6 && steps.All(Good) && (sure || steps.All(p=>p.Split(' ').Length<=7))?new(steps,Near:near,On:on,Sure:sure,Tab:tab):null;
        }
    }
    // "Mute it" is Mute, "add it to my gym playlist" is Add to playlist and then Gym.
    static string Doing(string said)
    {
        string q=Regex.Replace(Regex.Replace(said,$@"^(?<v>{Act}) (?:it|this|that|them)\b","${v}",Options),@"\b(?:an?|my|its|his|her|their) ","",Options);
        q=Regex.Replace(q,@"^add to (?:the )?(?!playlist)(?<n>.+) playlist$","add to playlist, then ${n}",Options);
        return Regex.Replace(q,@"^(?:compress|zip)(?: up)?(?: (?:to|into|as)(?: the)? zip(?: file)?)?$","compress to, then zip file",Options);
    }
    static bool Good(string s)=>s=="?" || s.Length is >0 and <=70 && !Regex.IsMatch(s,"^(?:not|just|it|it's|i|i'm|we|you|please) |^(?:it|this|that|one|something|anything|everything|them|here)$",Options);
    // "New tab" is an entry, and "the view tab" a place. Only the last step can be an entry.
    static string Leaf(string s)=>Regex.Replace(Plain(s+"\u0001").Replace("\u0001",""),@"(?<=\S) (?:menu item|option|entry|item|button)$","",Options);
    static string Plain(string s)
    {
        s=Regex.Replace(s.Trim(' ',',','"','“','”'),@"^(?:in |on |under |to |from |the )*(?:(?:an?|its|his|her|their) (?=\S+ \S|\S{4}))?","",Options);
        return Regex.Replace(s,@"(?<=\S) (?:menu item|submenu|menu|option|entry|item|tab|drop ?down|button)$","",Options);
    }
    static IEnumerable<string> Split(string text)=>
        Regex.Split(text,$@"\s*[>→»]\s*|,?\s+(?:and\s+)?then\s+(?:{Verb}\s+)?|,?\s+and\s+(?:{Verb}\s+|(?=(?:turn|switch|enable|disable|tick|untick|create)\s))|,\s*(?:{Verb}\s+)?",Options).Select(p=>p.Trim()).Where(p=>p.Length>0);

    /// <summary>The name of an entry without its shortcut, its letter mark and its dots.</summary>
    internal static string Label(string text)
    {
        text=text.Split('\t')[0].Replace("&&","\u0001").Replace("&","").Replace('\u0001','&');
        text=Regex.Replace(text,@"\s*\(&?[A-Z0-9]\)\s*(?=$|…|\.)","");
        text=Regex.Replace(text,@"\s+(?:(?:Ctrl|Control|Alt|Shift|Win)\s*\+\s*\S.*|F\d{1,2}|Space|Esc|Del|Delete key)$","");
        return Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace('’','\'').Replace("º",""),@"(?:\u2026|\.{2,})\s*$",""),@"[^\p{L}\p{Mn}\p{Mc}\p{N}+?#%]+"," ").Trim();
    }
    static readonly (string Said,string Shown)[] Other=[("centered","center"),("centered","align center"),("centered","centre"),("preferences","options"),("options","preferences"),("dark mode","dark theme"),("copy link address","copy link"),
        ("copy link","copy link address"),("spelling","spelling and grammar"),("about",""),("word count","word count"),("text document","new text document")];
    /// <summary>How well this entry is the one that was named: 3 the same name, 2 the same but for small words, 1 it only begins or ends with it, 0 not at all.</summary>
    internal static int Fits(string said,string shown)
    {
        if(said.StartsWith(Own))return EntryWords.Same(said[1..],shown)?2:0;
        string a=Label(said),b=Label(shown);
        if(a.Length==0 || b.Length==0)return a==b && said.Trim()==shown.Trim() && said.Trim().Length>0?3:0;
        if(a==b)return 3;
        static string Loose(string s)=>Regex.Replace(Regex.Replace(s,@"\b(?:the|a|an|my|of|selected|menu|button)\b"," "),@"\s+"," ").Trim();
        static string Tight(string s)=>s.Replace(" ","");
        if(a.StartsWith("clear ",StringComparison.Ordinal) && Loose(b)=="delete "+Loose(a[6..]))return 2;
        if(Tight(a)==Tight(b) || Loose(a).Length>0 && Loose(a)==Loose(b) || Other.Any(o=>o.Said==a && o.Shown==b))return 2;
        // "Bookmark manager" is "Open bookmarks manager…".
        static string Plain(string s)=>string.Join(' ',Regex.Replace(s,"^(?:open|show) (?=.+ )","").Split(' ').Select(w=>w.Length>4 && w[^1]=='s' && w[^2]!='s'?w[..^1]:w));
        if(a.Contains(' ') && Plain(a)==Plain(b))return 2;
        // The name of the program follows.
        if(a=="about" && b.StartsWith("about ",StringComparison.Ordinal))return 2;
        // Paint calls it only Properties.
        if(b=="properties" && Regex.IsMatch(a,"^(?:image|picture|photo|file|document|page) properties$"))return 2;
        // A plural is the same entry.
        if(a.Length>3 && (a+"s"==b || b+"s"==a))return 2;
        if(a.Length>=4 && (b.StartsWith(a+" ",StringComparison.Ordinal) || b.EndsWith(" "+a,StringComparison.Ordinal)) || a.Length==3 && a is "pin" or "zip" or "cut" && b.StartsWith(a+" ",StringComparison.Ordinal))return 1;
        // "Save as" is "Save image as…", "open in a new tab" is "Open link in new tab". Then "clear my browsing data" for "Delete browsing data".
        string[] few=Loose(a).Split(' '),more=Loose(b).Split(' ');int at=0;
        if(few.Length>1){foreach(string w in more)if(at<few.Length && few[at]==w)at++;if(at==few.Length && more.Length<=few.Length+2 && few[0]==more[0])return 1;}
        return EntryWords.Of(a).Known && more.Except(few).Any() && EntryWords.Same(a,b)?1:0;
    }
    /// <summary>The place of the one entry that was meant. -1 when there is none, -2 when several fit equally.</summary>
    internal static int Choose(string said,IReadOnlyList<string> shown,bool loosely=true)
    {
        for(int need=3;need>=(loosely?1:2);need--){
            var hits=Enumerable.Range(0,shown.Count).Where(i=>Fits(said,shown[i])==need).ToArray();
            if(hits.Length==1)return hits[0];
            if(hits.Length>1)return -2;
        }
        return -1;
    }
}
