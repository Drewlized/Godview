using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Tell me when “Done” appears." Reports only. A watch never clicks, types or opens.
internal sealed record ScreenWatchRequest(string Label,bool Gone,TimeSpan Every){
    internal static readonly TimeSpan Default=TimeSpan.FromSeconds(30),Shortest=TimeSpan.FromSeconds(15),Longest=TimeSpan.FromHours(1);
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Count=@"(?<n>\d{1,3}|an?|one|two|three|four|five|ten|fifteen|twenty|thirty|forty five|sixty|other)";
    const string Interval=@"(?:every (?:"+Count+@" )?(?<unit>seconds?|minutes?|hours?))";
    const string Lead=@"^(?:please |(?:can|could|would) you (?:please )?)?";
    const string Words=@"(?:the (?:words?|text|message|phrase) )?";
    const string Screen=@"(?:(?:my|the) )?(?:screens?|displays?|monitors?)";
    static readonly Regex Tell=new(Lead+@"(?:tell me|let me know|alert me|notify me) (?:when|once|as soon as) "+Words+
        @"(?<label>.+?) (?:(?<seen>appears?|shows? up|pops? up|is visible|is on "+Screen+@")|(?<gone>disappears?|goes away|is gone))(?: (?:on|from) "+Screen+@")?(?:,? (?:check|checking) "+Interval+@")?$",Options);
    static readonly Regex Every1=new(Lead+Interval+@",? (?:check|look at|watch) "+Screen+@" for "+Words+@"(?<label>.+)$",Options);
    static readonly Regex Every2=new(Lead+@"(?:check|watch) "+Screen+@" for "+Words+@"(?<label>.+?)(?: "+Interval+@")?$",Options);
    static readonly Regex Acting=new(@"\b(?:and|then) (?:then )?(?:click|press|open|type|send|close|run|start|play|reply|buy|submit|delete|download|install)\b",Options);

    static TimeSpan? Read(Match m){
        if(!m.Groups["unit"].Success)return Default;
        int n=m.Groups["n"].Value.ToLowerInvariant() switch{
            "" or "a" or "an" or "one"=>1,"other" or "two"=>2,"three"=>3,"four"=>4,"five"=>5,"ten"=>10,"fifteen"=>15,
            "twenty"=>20,"thirty"=>30,"forty five"=>45,"sixty"=>60,var digits=>int.Parse(digits)};
        var every=char.ToLowerInvariant(m.Groups["unit"].Value[0]) switch{'s'=>TimeSpan.FromSeconds(n),'m'=>TimeSpan.FromMinutes(n),_=>TimeSpan.FromHours(n)};
        return every>=Shortest && every<=Longest?every:null;
    }

    // Problem is a reply for a watch request that cannot be honored as spoken.
    // "Check my screen for errors" is one look now. Without an interval it stays with the other screen requests.
    internal static (ScreenWatchRequest? Request,string? Problem) Parse(string text){
        string q=text.Trim().TrimEnd('.','!','?');
        if(q.Length>200)return (null,null);
        var m=Tell.Match(q);
        if(!m.Success)m=Every1.Match(q);
        if(!m.Success)m=Every2.Match(q);
        if(!m.Success || !m.Groups["unit"].Success && Regex.IsMatch(q,Lead+"check ",Options))return (null,null);
        if(Acting.IsMatch(q))return (null,"I can watch the screen and tell you, but I won’t act on it by myself. Ask only for the alert.");
        string label=m.Groups["label"].Value.Trim().Trim('"','“','”','\'','‘','’').Trim();
        if(label.Length is <2 or >80 || Regex.IsMatch(label,@"^(?:it|this|that|something|anything|he|she|they)$",Options))
            return (null,"Which exact words should I watch for?");
        if(Read(m) is not TimeSpan every)return (null,"Choose a time between 15 seconds and 1 hour.");
        return (new(label,m.Groups["gone"].Success,every),null);
    }

    internal static string? Command(string text){
        string q=Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        if(Regex.IsMatch(q,@"^(?:please )?(?:stop|cancel|end) (?:watching(?: (?:my |the )?screens?)?|(?:all |the |my )?(?:screen )?watch(?:es)?|(?:the |my )?screen checks?)$",Options))return "stop";
        if(Regex.IsMatch(q,@"^what are you watching(?: for)?$|^(?:show|list) (?:my |the )?(?:screen )?watches$",Options))return "list";
        return null;
    }
}

internal enum WatchResult{Waiting,Already,Appeared,NotThere,Disappeared,Expired}

// One reading is enough to report words that are present. Text recognition can
// miss words for a moment, so two readings must agree before they count as gone.
internal sealed class ScreenWatch(ScreenWatchRequest request,DateTimeOffset started){
    internal static readonly TimeSpan Lifetime=TimeSpan.FromHours(4);
    internal ScreenWatchRequest Request=>request;
    internal DateTimeOffset Ends=>started+Lifetime;
    internal int Unread{get;private set;}
    bool first=true,wasSeen;
    int absent;

    internal WatchResult Observe(bool? seen,DateTimeOffset now){
        if(now>=Ends)return WatchResult.Expired;
        // A failed reading is not evidence either way.
        if(seen==null){Unread++;return WatchResult.Waiting;}
        Unread=0;
        bool initial=first;first=false;
        if(!request.Gone)return seen==true?(initial?WatchResult.Already:WatchResult.Appeared):WatchResult.Waiting;
        if(seen==true){wasSeen=true;absent=0;return WatchResult.Waiting;}
        if(++absent<2)return WatchResult.Waiting;
        return wasSeen?WatchResult.Disappeared:WatchResult.NotThere;
    }

    internal string Message(WatchResult result)=>result switch{
        WatchResult.Already=>$"“{request.Label}” is already on your screen.",
        WatchResult.Appeared=>$"“{request.Label}” is on your screen now.",
        WatchResult.NotThere=>$"I couldn’t find “{request.Label}” on your screen, so I stopped watching.",
        WatchResult.Disappeared=>$"“{request.Label}” is no longer on your screen.",
        WatchResult.Expired=>$"I stopped watching for “{request.Label}” after {Lifetime.TotalHours:0} hours.",
        _=>""
    };
    internal static string Span(TimeSpan t)=>t.TotalSeconds<60?$"{t.TotalSeconds:0} seconds":t.TotalMinutes==1?"minute":t.TotalMinutes<60?$"{t.TotalMinutes:0} minutes":"hour";
}
