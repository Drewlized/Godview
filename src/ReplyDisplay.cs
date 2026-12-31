using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Go to monitor 1", "answer on the other screen", "show me what this is over
// there". Only decides what was asked. Desktop.SelectMonitor picks the display.
internal static class ReplyDisplay{
    // Display: words that name one, or empty. Rest: what to do there, or empty.
    internal sealed record Wish(string Display,string Rest,bool Back=false,bool Unclear=false);
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Number=@"(?:(?:number|\#) ?)?(?:[1-9]\d?|one|two|three|four|five|six|seven|eight)";
    const string Side=@"(?:left(?:most)?|right(?:most)?|other|middle|center|centre|main|primary|secondary|laptop|portrait|vertical|top|upper|bottom|lower|first|second|third|fourth)(?:[- ]hand)?";
    const string Screen=@"(?:screen|monitor|display)";
    const string Name=@"(?:(?:the |my |your )?(?<side>"+Side+@")(?: (?:"+Screen+@"|one|side))|(?:the |my )?"+Screen+@" (?<number>"+Number+@")|(?:the |my )?(?<bare>laptop|other))";
    static readonly Regex Named=new(@"^(?:"+Name+@")$",Options);
    // "Move to the other monitor" can mean the window, so "move" needs more words.
    static readonly Regex Go=new(@"^(?:(?:go|come|jump|hop|fly)(?: yourself| over| back)*|(?:move|slide|switch|shift)(?: yourself| over| back)+)(?: (?:to|onto|on))(?: (?<to>.+?))(?:,? (?:and|then)(?: then)? (?<rest>.+))?$",Options);
    static readonly Regex Say=new(@"^(?:(?:i(?:'d| would) (?:like|want)|i want|i need) you to )?(?:always )?(?:answer|respond|reply|talk|speak|write|show|put|give)(?: (?:to )?me| back)?(?: (?:the |your |my |all )*(?:answers?|repl(?:y|ies)|responses?))?(?: over)?(?: (?:on|onto|in|at)(?= )|(?= (?:over )?there\b)) (?<to>.+?)(?: (?:from now on|instead|now))?(?:,? (?:and|then)(?: then)? (?<rest>.+))?$",Options);
    static readonly Regex Follow=new(@"^(?:come back(?: (?:here|to me|to normal))?|go back to me|follow me(?: again)?|come here|(?:answer|respond|reply)(?: to me)? (?:here|where i(?:'m| am)(?: working)?|near me|next to me)(?: again)?)$",Options);
    static readonly Regex Looking=new(@"^(?:(?:show|tell|explain to) me |explain |describe )?(?:what(?:'s| is)?) (?:(?:this|that|it)(?: is)?|is (?:this|that|it)|(?:is )?there|on (?:there|it)|you see(?: there)?)(?: (?:here|there|over there|over here))?$",Options);

    internal static Wish? Read(string request){
        string q=Regex.Replace(request.Trim().Replace('\u2019','\''),@"\s+"," ").TrimEnd('.','?','!',' ');
        q=Regex.Replace(q,@"^(?:(?:hey|ok|okay|oh|yeah|yes|and|now|please|so|just)[, ]+|(?:can|could|would|will) you (?:please |also |just )?|(?:god ?view|orbit)[, ]+)+","",Options);
        q=Regex.Replace(q,@",? (?:please|for me)$","",Options);
        if(q.Length is 0 or >300 || Regex.IsMatch(q,@"\b(?:don't|dont|do not|never|how (?:do|can|to)|what if|if i)\b",Options))return null;
        if(Follow.IsMatch(q))return new("","",Back:true);
        foreach(var form in new[]{Go,Say}){
            var m=form.Match(q);
            if(!m.Success)continue;
            string to=m.Groups["to"].Value.Trim(' ',','),rest=m.Groups["rest"].Value.Trim();
            // "Over there" names no display.
            if(Regex.IsMatch(to,@"^(?:over )?(?:there|(?:that|a different|another|one of the) (?:one|"+Screen+@")s?)$",Options))return new("",rest,Unclear:true);
            // Anything else belongs to the app or the page: "go to YouTube", "write on line 2".
            if(Display(to) is not {} display)return null;
            // "Go to the second one" is a tab or a link. Only a named screen counts here.
            if(form==Go && !Regex.IsMatch(to,@"\b(?:"+Screen+@"|laptop)\b",Options))return null;
            return new(display,rest);
        }
        // "Show me what this is on monitor 2" and "what is this over there".
        var place=Regex.Match(q,@"^(?<rest>.+?),? (?:over )?(?:on|in|at) (?<to>"+Name+@")$",Options);
        if(place.Success && Looking.IsMatch(place.Groups["rest"].Value))return new(Display(place.Groups["to"].Value)!,place.Groups["rest"].Value);
        if(Regex.IsMatch(q,@"\bover there$",Options) && Looking.IsMatch(q))return new("",q,Unclear:true);
        return null;
    }
    // A question or something to look at. It changes nothing.
    internal static bool OnlyLooks(string rest)=>Regex.IsMatch(rest,@"^(?:(?:please|can you|could you) )*(?:show me|tell me|what|which|where|who|when|why|how|is|are|read|describe|explain|summari[sz]e|look)\b",Options) &&
        !Regex.IsMatch(rest,@"\b(?:and|then)\b|[,;]",Options);
    // The next words after the question below.
    internal static string? Answer(string words){
        string q=Regex.Replace(words.Trim().TrimEnd('.','?','!'),@"^(?:(?:on|the one on|i mean|i meant|it's|it’s|use|go to|please) )+|,? please$","",Options).Trim();
        if(Regex.Match(q,@"^(?:the )?(?<n>"+Number+@")(?: one)?$",Options) is {Success:true} m)q="display "+m.Groups["n"].Value;
        else if(Regex.IsMatch(q,"^(?:the |my )?"+Side+"$",Options))q+=" screen";
        return Display(q);
    }
    // Every display with its Windows number and where it stands.
    internal static string Ask((int Number,System.Drawing.Rectangle Bounds)[] displays){
        string Where(System.Drawing.Rectangle b){
            bool Only(Func<System.Drawing.Rectangle,int> edge)=>System.Linq.Enumerable.Count(displays,d=>edge(d.Bounds)<=edge(b))==1;
            return Only(d=>d.Left)?"left":Only(d=>-d.Right)?"right":Only(d=>d.Top)?"top":Only(d=>-d.Bottom)?"bottom":"middle";
        }
        return "Which screen do you mean? "+string.Join(", ",System.Linq.Enumerable.Select(displays,d=>d.Number+" is "+(Where(d.Bounds) is "middle"?"in the middle":Where(d.Bounds) is "top" or "bottom"?"at the "+Where(d.Bounds):"on the "+Where(d.Bounds))))+".";
    }
    // The words that Desktop.SelectMonitor knows.
    internal static string? Display(string words){
        var m=Named.Match(words.Trim());
        if(!m.Success)return null;
        if(m.Groups["number"].Success)return "display "+Regex.Replace(m.Groups["number"].Value,@"^(?:number|\#) ?","",Options).ToLowerInvariant();
        string side=(m.Groups["side"].Success?m.Groups["side"].Value:m.Groups["bare"].Value).ToLowerInvariant();
        return Regex.Replace(side,@"[- ]hand$","")+" display";
    }
    // "What this is" has no thing in it, so it means everything on that display.
    internal static string Question(string rest,int display)=>rest.Length==0?"":
        Looking.IsMatch(Regex.Replace(rest.Trim().Replace('\u2019','\'').TrimEnd('.','?','!'),@"^(?:(?:please|can you) )+","",Options))?"What is on display "+display+"?":
        Regex.IsMatch(rest,@"\b"+Screen+@"\b",Options)?rest:rest.TrimEnd('.','?','!')+(Regex.IsMatch(rest,@"^(?:show|tell|what|which|where|read|describe|explain|find|look|circle|point|draw|summari[sz]e)\b",Options)?" on display "+display:"");
}
