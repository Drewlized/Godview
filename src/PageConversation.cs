using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop
{
    // Resolve an ellipsis only where a viewing verb supplies the missing role,
    // or where we have just asked the user to choose from specific links.
    const string PositionWord=@"(?:first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|top|bottom|[1-9]\d?(?:st|nd|rd|th)?|one|two|three|four|five)";
    internal static string SupportedTitle(string speech,string proposed){
        if(speech.Length>400 || proposed.Length is <3 or >155 || Intent.IsDiscussion(speech) ||
            Sensitive(speech) || proposed.IndexOfAny(new[]{'/','\\',':','@','\r','\n'})>=0)return "";
        var q=Words(speech);var title=Words(proposed);
        // A title mention alone is never enough. Require user-supplied words
        // identifying the object AND a request to navigate, outside the title.
        if(title.Length<3 || !(" "+q+" ").Contains(" "+title+" ") ||
           Regex.IsMatch(title,@"^(?:(?:a|an|my|this|the|that|first|second|third|last|other|another|visible|current) )*(?:one|video|link|article|clip|page|website|tab|story|headline|listing|thumbnail|result|item|here|there|screen|that|this)$"))return "";
        var context=(" "+q+" ").Replace(" "+title+" "," ");
        if(!Regex.IsMatch(context,@"\b(?:page|screen|article|video|clip|link|thumbnail|headline|story|listing|result|item|here|visible)\b") ||
           !Regex.IsMatch(context,@"\b(?:open|read|watch|view|play|click|follow|take me|check out|show me|pull up|bring up|see|visit|choose|pick|load|go to)\b"))return "";
        if(Regex.IsMatch(q,@"\b(?:no|not|dont|don t|never|without|avoid|stop|wait|cancel|unless|except|instead|rather|if|why|how|should|example|quote|pretend|suppose|imagine|whether|tell|explain|did|already|or|then|and|search|find|type|copy|save|download|share|subscribe|new tab|another tab|other tab|other window)\b"))return "";
        if(!Regex.IsMatch(context,@"\b(?:i (?:want|need|would like|d like|d love|would love) to|let s|(?:can|could|will|would) (?:you|we)|please|would you mind)\b") &&
            !Regex.IsMatch(Words(Actions.CommandText(speech)),@"^(?:open|read|watch|view|play|click|follow|take me|check out|show me|pull up|bring up|visit|choose|pick|load|go to)\b"))return "";
        return title;
    }
    static string PageLanguage(string text){
        if(Regex.IsMatch(text,@"\b(?:dont|stop|wait|unless|twice|repeat|whether|example|quote|tell me|why|explain)\b"))return "";
        // Do not edit names, URLs, quoted dictation or the contents of a search.
        text=Regex.Replace(text,@"^(?:show me|see|look at|take me to|how about|what about playing|i (?:want|d like)|i would like|bring up|pull up|try) (?=(?:(?:the|this|that) )?(?:"+PositionWord+@" )?(?:video|clip|thumbnail|headline|article|link|result)\b)","open ");
        text=Regex.Replace(text,@"^(?:watching|playing|putting on|start playing|start watching|get me|go with|give me) (?=(?:(?:the|this|that) )?(?:"+PositionWord+@" )?(?:video|clip|thumbnail)\b)","play ");
        text=Regex.Replace(text,@"^((?:open|play|watch|click(?: on)?|put on|pick|follow|choose|select|show me)) (?:(?:\1|uh+|um+|like|just) )+","$1 ");
        if(Regex.IsMatch(text,@"^(?:watch|play|put on) (?:this|that) one(?: (?:right )?(?:here|there))?$"))
            return "play this video";
        if(!Regex.IsMatch(text,@"^(?:play|watch|put on|start watching|start playing) (?:the )?one$"))
            text=Regex.Replace(text,@"^(?:play|watch|put on|start watching|start playing) (?:(?:the|that|this) )?(?:number )?("+PositionWord+@")(?: one)?(?: (?:here|on this page|in (?:the|this) list))?$","play video $1");
        text=Regex.Replace(text,@"^(?:play|watch|put on) (?:the |that |this )?one (?=called |titled |named |about |with the title |that says )","play video ");
        text=Regex.Replace(text,@"^((?:play|open|watch|click(?: on)?|follow|select) (?:(?:that|the|this) )?(?:video|clip|thumbnail|link|article) with the (?:title|name)) of ","$1 ");
        text=Regex.Replace(text,@"^((?:play|watch|put on|open|click(?: on)?|pick|choose) (?:this|that|the) )one (?:that s |that is )?("+PositionWord+@") (video|clip|link|thumbnail)$","$1$2 $3");
        text=Regex.Replace(text,@"^(play|open|watch|put on|click(?: on)?|follow|pick|choose) ((?:this|that|the) )?(video|clip|link|thumbnail) (?:that s |that is )?(?:in (?:the )?)?("+PositionWord+@") (?:place|position|from the (?:top|left))$","$1 $2$4 $3");
        return text;
    }

    internal sealed record PageChoice(nint Handle,string Tab,string Page,int[] Document,PageRequest Request,string[] Keys,long At){
        internal bool Expired=>Environment.TickCount64-At is <0 or >30000;
    }
    static string[] ChoiceKeys(WebLink[] links)=>links.Take(101).Select(l=>l.Url+"\n"+Words(l.Title)).ToArray();
    internal static PageRequest? AnswerChoice(string speech,PageChoice choice){
        if(choice.Expired || speech.Length>180 || Intent.IsDiscussion(speech))return null;
        string s=Words(Actions.CommandText(speech));
        if(Regex.IsMatch(s,@"\b(?:no|not|never|avoid|instead of|unless|wait|stop|cancel|without|if|or|and then|rather than)\b"))return null;
        s=Regex.Replace(s,@"^(?:(?:um+|uh+|let s|maybe|please|i (?:meant|mean|want|d like)|go with|make it|give me|pick|choose|select|the|that) )+","");
        s=Regex.Replace(s,@"(?: (?:please|thanks|for me|instead|i think))+$","");
        if(s=="one" && Regex.IsMatch(Words(speech),@"\b(?:that|the|this) one\b"))return null;
        var order=Regex.Match(s,@"^(?:one )?(?:number )?("+PositionWord+@")(?: one| option| choice)?$");
        if(order.Success){
            var n=PageIntent("open video "+order.Groups[1].Value)?.Index;
            if(n is not null && n!=0)return choice.Request with {Index=n.Value};
        }
        // Accept a label only when it came from this question and is unique.
        var title=Regex.Replace(s,@"^(?:one |one that s )?(?:called|titled|named|about|that says|with the title) ","");
        if(title.Length<3 || Regex.IsMatch(title,@"^(?:yes|okay|ok|sure|right|fine|go ahead|thanks|help|nothing|forget it|next|go back)$") ||
           Regex.IsMatch(title,@"^(?:open|launch|copy|search|click|play|watch|visit|follow|send|post|go|press|type|delete|close|refresh|reload|show|turn|start|move|switch|what|who|where|how|why|do|can|could)\b"))return null;
        var matches=choice.Keys.Select(k=>k.Substring(k.IndexOf('\n')+1)).Where(t=>t==title ||
            (title.Contains(' ') && (" "+t+" ").Contains(" "+title+" "))).ToArray();
        return matches.Length==1 ? choice.Request with {Title=matches[0],Index=0} : null;
    }
}

public partial class Popup
{
    // Some speech decoders loop a whole sentence on short clips. Never issue
    // multiple actions or extract a command from quoted or dictated material.
    internal static string? SingleBrowserTurn(string transcript,bool answering){
        int stop=transcript.IndexOfAny(new[]{'.','?','!'});
        if(stop<2 || stop>=transcript.Length-2 || transcript.Length>8192)return transcript;
        var parts=Regex.Split(transcript.Trim(),@"(?<=[.!?])\s+");
        if(parts.Length<2 || !parts[0].Equals(parts[1],StringComparison.OrdinalIgnoreCase))return transcript;
        string unit=parts[0];
        if(unit.IndexOfAny(new[]{'"','“','”'})>=0 || Intent.IsDiscussion(unit) ||
           Regex.IsMatch(unit,@"(?i)\b(?:copy|paste|type|say|write|repeat|dictate|enter|search|send|quote|twice|again|another|times)\b"))return transcript;
        // Restrict deduplication to a single, non-repeating navigation intent.
        bool eligible=Desktop.ToolbarIntent(unit)=="reload" ||
            Desktop.PageIntent(unit) is {Operation:"open",Kind:"video",Point:false,Index:>0,Title:""} ||
            answering && Regex.IsMatch(VideoGoal.Clean(unit),@"^(?:the )?(?:first|second|third|fourth|fifth|last)(?: one)?(?: please)?$");
        if(!eligible)return transcript;
        return parts.All(s=>unit.Equals(s,StringComparison.OrdinalIgnoreCase))?unit:null;
    }
    Desktop.PageChoice? pendingChoice;
    async Task ForgetChoice(Desktop.PageChoice choice){
        await Task.Delay(TimeSpan.FromSeconds(30));
        if(ReferenceEquals(choice,pendingChoice))pendingChoice=null;
    }
}
