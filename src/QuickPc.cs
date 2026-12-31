using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Facts about this PC, dark mode, Windows' own tools, and a coin, dice or a number. The whole request has to be one of these.</summary>
/// <param name="Kind">fact, look, tool or chance</param>
/// <param name="Trash">Said as "trash". In a browser or a mail program that is the trash of the page or the mail.</param>
internal sealed record QuickPc(string Kind,string Value,int Low=0,int High=0,bool Trash=false)
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    const string Pc="(?:computer|pc|laptop|machine|system|device|desktop)";
    // The file is always one of these, never a word from the person.
    internal static readonly (string Name,string Words,string File,string Args)[] Tools=[
        ("Task Manager","task ?manager","taskmgr.exe",""),("Control Panel","control panel","control.exe",""),("Device Manager","device manager","mmc.exe","devmgmt.msc"),
        ("the Recycle Bin","(?:recycle|recycling) bin","explorer.exe","shell:RecycleBinFolder"),("System Information","system information","msinfo32.exe",""),
        ("the on-screen keyboard","(?:on[- ]?screen|virtual) keyboard","osk.exe",""),("Magnifier","magnifier|screen magnifier","magnify.exe",""),("Resource Monitor","resource monitor","resmon.exe",""),
        ("Snipping Tool","snipping tool","explorer.exe",@"shell:AppsFolder\Microsoft.ScreenSketch_8wekyb3d8bbwe!App")];

    /// <param name="cmd">The person's own words after Actions.CommandText. Never model output or screen text.</param>
    internal static QuickPc? Read(string cmd)
    {
        if(cmd.Length is 0 or >100 || cmd.IndexOfAny(['\n','\r','"','“','”'])>=0 || Told.Only(cmd))return null;
        string s=Regex.Replace(QuickAnswer.Tidy(cmd).Replace("-"," "),@"\s+"," ");
        s=Regex.Replace(s,@"^(?:(?:hey|ok|okay|please|now|so|and|just|godview|let's)[, ]+|(?:can|could|would|will) you (?:please )?(?:just )?|i (?:want|need|would like) (?:you )?to (?=open|roll|flip|toss|switch|turn|know|see)|do you know |(?:tell|show) me (?=what|how|which|if|my))+|(?: (?:please|for me|right now|at the moment|again|now))+$","",Opt);
        s=Regex.Replace(s,"^(?:know|see) (?=what|how|which|if|my)","",Opt);
        return Half(s)??(Fact(s) is {} fact?new QuickPc("fact",fact):null)??Look(s)??Tool(Regex.IsMatch(cmd,"(?i)\\b(?:show|get|give) me ")?"show "+s:s)??Chance(s);
    }
    static string? Fact(string s)
    {
        const string what="(?:what(?:'s| is| are)?|which|check|show me|show|tell me|read|find) ",my=$"(?:the |my |this |our )?(?:{Pc}(?:'s)? )?";
        bool Is(string p)=>Regex.IsMatch(s,"^(?:"+p+")$",Opt);
        if(Is($"(?:{what})?{my}(?:local |private )?ip(?: address)?(?: (?:of|for|on) (?:this|my) {Pc})?"))return "ip";
        if(Is($"{what}(?:the |my |this |our )?{Pc}(?:'s)? (?:name|called|host ?name)|{what}(?:the )?name of (?:this|my) {Pc}|what is (?:this|my) {Pc} called"))return "name";
        if(Is($"{what}(?:the |my )?(?:version|edition) of windows(?: (?:is this|do i have|am i (?:on|using|running)|is (?:this|on this {Pc}|installed)|does (?:this|my) {Pc} (?:have|run)))?|{what}(?:the |my )?windows (?:version|edition)?(?: ?(?:is this|do i have|am i (?:on|using|running)|is installed|does (?:this|my) {Pc} (?:have|run)))?|am i (?:on|using|running) windows (?:10|11|ten|eleven)"))return s is "check windows" or "show windows" or "show me windows" or "what windows" or "which windows" or "find windows" or "read windows"?null:"windows";
        if(Is($"how much (?:ram|memory) (?:do i have|i have|does (?:this|my) {Pc} have|have i got|is (?:in|installed (?:in|on)) (?:this|my) {Pc})(?: installed)?|{what}{my}(?:total )?(?:ram|memory) size"))return "ram";
        if(Is($"how much (?:ram|memory) (?:is|am i|is being|is (?:my|this) {Pc}) (?:being )?(?:used|using|in use|left|free|available)(?: (?:on|by) (?:this|my) {Pc})?|{what}{my}(?:ram|memory) (?:usage|use)|how (?:full|busy) is (?:the |my )?(?:ram|memory)|how much free (?:ram|memory) do i have"))return "ram used";
        if(Is($"{what}{my}(?:cpu|processor) (?:usage|use|load)|how (?:busy|much) is (?:the |my )?(?:cpu|processor)(?: (?:busy|used|in use))?|how much (?:cpu|processor) (?:is|am i) (?:being )?(?:used|using|in use)|how busy is (?:this|my) {Pc}"))return "cpu used";
        if(Is($"{what}(?:cpu|processor)(?: (?:do i have|is this|is in (?:this|my) {Pc}|does (?:this|my) {Pc} have))|{what}(?:my|this {Pc}'s|the) (?:cpu|processor)"))return "cpu";
        if(Is($"{what}(?:gpu|graphics ?card|video ?card|graphics)(?: (?:do i have|is this|is in (?:this|my) {Pc}|does (?:this|my) {Pc} have))|{what}(?:my|this {Pc}'s|the) (?:gpu|graphics ?card|video ?card)"))return "gpu";
        if(Is($"how long (?:has|is) (?:this|my|the) {Pc} been (?:on|running|up)|{what}(?:the |my )?{my}up ?time|when did (?:i|(?:this|my|the) {Pc}) last (?:restart|reboot|start|boot)(?: (?:it|(?:this|my|the) {Pc}))?|when was (?:the last (?:restart|reboot)|(?:this|my|the) {Pc} last (?:restarted|rebooted|started))"))return "uptime";
        if(Is($"{what}{my}(?:screen |display |monitor )?resolution(?: (?:is (?:this|my)|of (?:this|my)) (?:screen|display|monitor))?|{what}(?:size|resolution) is (?:my|this) (?:screen|display|monitor) (?:set to|at|using)"))return "resolution";
        if(Is($"{what}(?:the )?(?:wi ?fi|network|internet)(?: network)? (?:am i (?:connected to|on|using)|is (?:this|my) {Pc} (?:connected to|on))|{what}(?:is )?(?:the |my )?(?:name of (?:the |my )?)?(?:wi ?fi|network)(?: network)?(?:'s)? name|what network is this|what(?:'s| is) the name of (?:my|this|the) (?:wi ?fi|network)"))return "network";
        if(Is($"(?:am i|is (?:this|my|the) {Pc}|are we|check if i'm|check if i am) (?:connected to the internet|online|connected|connected to (?:the )?wi ?fi)|do i have (?:an )?internet(?: (?:connection|access))?|is (?:my|the) (?:internet|internet connection|connection) (?:on|up|working|connected|ok|okay)"))return "online";
        if(Is($"{what}{my}(?:sound )?volume(?: level)?(?: (?:at|set to|set at|on))?|how loud is (?:the|my) (?:sound|volume|{Pc})|{what}(?:the )?volume (?:is (?:it|my {Pc}) (?:at|on))"))return "volume";
        return null;
    }
    static QuickPc? Look(string s)
    {
        const string where="(?: (?:on|in|for) (?:windows|(?:my |this |the )?(?:computer|pc|laptop|system)))?";
        var m=Regex.Match(s,$"^(?:(?:turn|switch) on|enable|activate|use|(?:switch|change|go|turn|set)(?: (?:it|windows|(?:my |the |this )?(?:computer|pc|laptop|system)))? (?:in)?to|put (?:windows|(?:my |the |this )?(?:computer|pc|laptop)) in(?:to)?) (?:the )?(?:windows )?(?<l>dark|light|night) (?:mode|theme){where}$|^(?:(?:turn|switch) (?:windows )?)?(?<l>dark|light) (?:mode|theme) on{where}$|^(?<l>dark|light) (?:mode|theme)$|^make windows (?<l>dark|light)$",Opt);
        // "Night mode" may be the warmer screen, so only the two themes count.
        if(m.Success)return m.Groups["l"].Value=="night"?null:new("look",m.Groups["l"].Value);
        m=Regex.Match(s,$"^(?:(?:turn|switch) off|disable|deactivate|leave|exit|stop) (?:the )?(?:windows )?(?<l>dark|light) (?:mode|theme){where}$|^(?:(?:turn|switch) )?(?<l>dark|light) (?:mode|theme) off{where}$",Opt);
        if(m.Success)return new("look",m.Groups["l"].Value=="dark"?"light":"dark");
        return Regex.IsMatch(s,$"^is (?:the )?(?:windows )?dark (?:mode|theme) (?:on|enabled|turned on){where}$",Opt)?new("look","read"):null;
    }
    // "Move this window to the left" may mean the display on the left. "Snap" and "half" mean this.
    static QuickPc? Half(string s)
    {
        const string screen="(?: of (?:the |my |this )?(?:screen|display|monitor))?",window="(?:(?:this|the|my|the current|current) )?(?:window|app)";
        var m=Regex.Match(s,$"^(?:snap|dock)(?: (?:{window}|this))? (?:(?:to|on|onto|in) )?(?:the )?(?<s>left|right)(?: half| side| edge)?{screen}$|^(?:put|move|place|set|resize) (?:{window}|it|this) (?:to|on|onto|in|into) (?:the )?(?<s>left|right) half{screen}$|^(?:put|move|place) {window} (?:to|on|onto) (?:the )?(?<s>left|right)(?:[- ]hand)? side of (?:the |my |this )?(?:screen|display|monitor)$",Opt);
        return m.Success?new("half",m.Groups["s"].Value):null;
    }
    static QuickPc? Tool(string s)
    {
        // Emptying can't be undone, so the person does it. Recording starts there with the camera button.
        if(Regex.IsMatch(s,"^(?:empty|clear|clean out|clean) (?:the |my )?(?:(?:recycle|recycling) bin|(?<t>trash(?: can)?))$",Opt))return new("tool","the Recycle Bin",1,Trash:s.Contains("trash",StringComparison.Ordinal));
        if(Regex.IsMatch(s,"^(?:(?:start|begin) (?:recording|a recording of|a) |record |make a recording of |take a video of )(?:the |my |this )?(?:computer )?screen(?: recording)?$|^(?:start |make |take |do )(?:a )?screen recording$",Opt))return new("tool","Snipping Tool",1);
        if(Regex.IsMatch(s,"^(?:(?:run|do|start|open) (?:a |an |the |my )?(?:internet |wi ?fi |network )?speed ?test|(?:test|check|measure) (?:my |the )?(?:internet|wi ?fi|connection|internet connection|download) speed|(?:what's|what is|how fast is) my (?:internet|wi ?fi|connection|internet connection|download)(?: speed)?)$",Opt) && s.Contains("speed",StringComparison.Ordinal) | s.Contains("fast",StringComparison.Ordinal))return new("speed","");
        var m=Regex.Match(s,"^(?:open|launch|start|show(?: me)?|bring up|pull up|go to|run|turn on|get)(?: up)? (?:the |my |windows )?(?<t>.+?)(?: up| app)?$",Opt);
        if(!m.Success)return null;
        if(m.Groups["t"].Value is "trash" or "trash can")return new("tool","the Recycle Bin",Trash:true);
        foreach(var t in Tools)if(Regex.IsMatch(m.Groups["t"].Value,"^(?:"+t.Words+")$",Opt))return new("tool",t.Name);
        return null;
    }
    static QuickPc? Chance(string s)
    {
        if(QuickFree.Joke(s))return new("chance","joke",0,QuickFree.Jokes.Length-1);
        if(Regex.IsMatch(s,"^(?:flip|toss|throw) (?:a|the|me a) coin$|^heads or tails$|^coin (?:flip|toss)$|^do a coin (?:flip|toss)$",Opt))return new("chance","coin");
        var m=Regex.Match(s,@"^(?:roll|throw|toss)(?: me)? (?:(?<n>a|an|the|one|two|three|four|five|six|\d)(?: pair of)? )?(?:(?<side>d ?(?:4|6|8|10|12|20|100))|(?:(?<sides>\d{1,3}|six|ten|twelve|twenty)[- ]sided )?(?:dice|die|dices))$",Opt);
        if(m.Success){
            int n=m.Groups["n"].Value switch{"two"=>2,"three"=>3,"four"=>4,"five"=>5,"six"=>6,"" or "a" or "an" or "the" or "one"=>s.Contains("pair of")?2:1,var x=>int.Parse(x,CultureInfo.InvariantCulture)};
            int sides=m.Groups["side"].Success?int.Parse(m.Groups["side"].Value[1..].Trim(),CultureInfo.InvariantCulture):m.Groups["sides"].Value switch{""=>6,"six"=>6,"ten"=>10,"twelve"=>12,"twenty"=>20,var x=>int.Parse(x,CultureInfo.InvariantCulture)};
            return n is <1 or >6 || sides<2?null:new("chance","dice",n,sides);
        }
        m=Regex.Match(s,@"^(?:(?:pick|choose|give me|generate|tell me|get me|say|think of) )?(?:a |any )?(?:random )?number (?:between|from) (?<a>.+?) (?:and|to|through) (?<b>.+)$",Opt);
        if(m.Success){
            int? N(string w)=>int.TryParse(w.Replace(",",""),out int v)?v:Whole(w);
            return N(m.Groups["a"].Value) is int a && N(m.Groups["b"].Value) is int b && a<b?new("chance","number",a,b):null;
        }
        return Regex.IsMatch(s,"^(?:(?:pick|choose|give me|generate|tell me|get me) )?(?:a |any )random number$|^(?:pick|generate) a number$",Opt)?new("chance","number",1,100):null;
    }
    static int? Whole(string w){var words=w.Split([' ','-'],StringSplitOptions.RemoveEmptyEntries);int i=0;return QuickNumbers.Number(words,ref i) is decimal d && i==words.Length && d==Math.Truncate(d) && Math.Abs(d)<=1_000_000_000?(int)d:null;}

    /// <param name="next">A number from the first up to, not including, the second.</param>
    internal string Roll(Func<int,int,int> next)
    {
        if(Value=="coin")return next(0,2)==0?"Heads.":"Tails.";
        if(Value=="joke")return QuickFree.Jokes[next(Low,High+1)];
        if(Value=="number")return $"{next(Low,High+1).ToString("N0",CultureInfo.InvariantCulture)}.";
        var dice=Enumerable.Range(0,Low).Select(_=>next(1,High+1)).ToArray();
        return dice.Length==1?$"You rolled {(dice[0] is 8 or 11 or 18 or >=80 and <90?"an":"a")} {dice[0]}.":$"You rolled {string.Join(", ",dice[..^1])} and {dice[^1]}. That’s {dice.Sum()}.";
    }
    internal static string Time(TimeSpan t)
    {
        static string C(int n,string one)=>n+" "+one+(n==1?"":"s");
        return t.TotalHours<1?C(Math.Max(1,t.Minutes),"minute"):t.TotalDays<1?C(t.Hours,"hour")+(t.Minutes==0?"":" and "+C(t.Minutes,"minute")):C((int)t.TotalDays,"day")+(t.Hours==0?"":" and "+C(t.Hours,"hour"));
    }
    internal static string Size(double bytes)=>(bytes/(1L<<30)) is var g && g>=10?Math.Round(g)+" GB":g.ToString("0.#",CultureInfo.InvariantCulture)+" GB";
    /// <summary>"13th Gen Intel(R) Core(TM) i7-13700K" without the marks, for the voice too.</summary>
    internal static string Chip(string name)=>Regex.Replace(Regex.Replace(name,@"\((?:R|TM|C)\)|\bCPU\b|@.*$","",RegexOptions.IgnoreCase),@"\s+"," ").Trim();
    /// <summary>Registry values as Windows gives them. Windows 11 still calls itself 10 there.</summary>
    internal static string Edition(string product,string shown,int build)=>$"This is {Regex.Replace(build>=22000?product.Replace("Windows 10","Windows 11"):product,"^(?!Windows)","Windows ")}{(shown==""?"":", version "+shown)}.";
}
