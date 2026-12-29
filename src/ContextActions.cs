using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;
public static partial class Desktop {
    internal static string? ZoomGoal(string speech){
        if(Intent.IsDiscussion(speech))return null;
        string q=Words(Actions.CommandText(speech));
        q=Regex.Replace(q,@"^(?:(?:can we|could we|let s|just|please|go ahead and|help me|i want to|i need to) )+","");
        q=Regex.Replace(q,@"(?: (?:a little|a bit|for me|please|some more|a little bit|once|one step))+$","");
        if(Regex.IsMatch(q,@"^(?:reset (?:the )?(?:page |browser )?zoom|zoom (?:back )?to 100(?: percent)?|return to normal zoom)$"))return "zoom reset";
        var m=Regex.Match(q,@"^(?:zoom (?:this |it |the page |this page )?(in|out)(?: a little| a bit)?(?: on (?:this|it|the page|this page|the screen|that))?|make (?:this|that|it|the text|the page|this page|everything)(?: a little| a bit)? (larger|bigger|smaller)|(?:increase|decrease) (?:the )?(?:page |browser )?zoom)$");
        if(!m.Success)return null;
        return m.Groups[1].Value=="out" || m.Groups[2].Value=="smaller" || q.StartsWith("decrease ")?"zoom out":"zoom in";
    }
    internal static VideoGoal? ListedVideo(string speech,VideoQueue? list){
        if(list==null || list.Entries.Length==0 || Intent.IsDiscussion(speech))return null;
        string q=VideoGoal.Clean(Actions.CommandText(speech));
        if(Regex.IsMatch(q,@"\b(?:never|not|don t|dont|cancel|stop|why|how|instead of|then|don|without)\b"))return null;
        var parsed=VideoGoal.Read(speech,true);
        if(parsed?.Mode=="index")return parsed;
        if(parsed?.Mode is "search" or "pause" or "resume" or "next" or "previous")return null;
        q=Regex.Replace(q,@"^(?:(?:please|just|actually|i meant|i mean|i want|let s go with|let s watch|how about|pick|choose|watch|click on|click|play|open|put on|give me|go with|the one called|the one with|the one about|the video titled|the video called) )+","");
        q=Regex.Replace(q,@" (?:for me|please|instead)$","");
        if(Regex.IsMatch(q,@"^(?:one|two|three|four|five|six|seven|eight|nine|ten|[1-9]|10)$"))
            return VideoGoal.Read("play number "+q,true);
        var clips=list.Entries.Select(e=>new Clip(e.Id,e.Title,default,true,null)).ToList();
        if(q.Length<3 || q.Split(' ').Length<2 && !clips.Any(c=>VideoGoal.Clean(c.Title)==q))return null;
        var match=MatchTitle(clips,q);
        if(match==null || Similarity(q,match.Title)<1.0)return null;
        return new("listed",match.Title,clips.IndexOf(match)+1);
    }
}
