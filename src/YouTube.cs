using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Diagnostics;

namespace DrewOrbit;

internal sealed record VideoGoal(string Mode,string Terms="",int Index=0)
{
    internal bool SeparateTab {get;init;}
    public static string Clean(string q)=>Regex.Replace(q.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    /// <summary>The same words. "C++" and "C#" are two searches, although both are only a C without their signs.</summary>
    internal static bool SameSearch(string one,string other)
    {
        static string Signs(string q)=>string.Concat(q.Where(c=>c is '+' or '#'));
        return Clean(one)==Clean(other) && Signs(one)==Signs(other);
    }
    internal static VideoGoal? FollowTitle(string speech,bool waiting){
        if(!waiting||Intent.IsDiscussion(speech))return null;
        string q=Actions.CommandText(speech).Trim().TrimEnd('.','?','!');
        var m=Regex.Match(q,@"(?i)^(?:with|by|featuring|called|titled|the one with|the one by|a video with|one by|i meant)\s+(.{2,150})$");
        if(!m.Success||Regex.IsMatch(q,@"(?i)\b(?:not|don.t|never|without|stop|cancel|instead of|then|password|my account)\b|[\p{Cc}\p{Cf}]"))return null;
        return new("search",m.Groups[1].Value.Trim());
    }
    public static VideoGoal? Read(string speech,bool active)
    {
        // Explicit page-wide search belongs to the general browser path.
        if(Regex.IsMatch(Actions.CommandText(speech),@"(?i)^(?:search|find|look for) (?:this|the current) (?:site|website|page|tab) (?:for |about )"))return null;
        // A correction can begin with a rejected reference. Only discard the
        // rejection if a concrete replacement follows in the same utterance.
        if(active)speech=Regex.Replace(speech,@"(?i)^(?:no[, ]+)?not (?:this|that)(?: one| video)?[, .]+(?=(?:play |choose |switch to |i meant |the )?(?:the )?(?:other|first|second|third|next|previous)\b)","");
        if(Intent.IsDiscussion(speech)||Regex.IsMatch(speech,@"(?i)\b(never|without|avoid|not|why|how do|example|did you|already|wish you had|you keep|you should|used to)\b"))return null;
        string q=Actions.CommandText(speech).ToLowerInvariant().Trim(' ','.','?','!');
        q=Regex.Replace(q,@"\byou tube\b","youtube");
        q=Regex.Replace(q,@"^(?:(?:oh|uh|um|like|okay|hey|so|well|yeah|now|actually|no|instead|please|just)[, ]+)+","");
        q=Actions.CommandText(q);
        if(Regex.IsMatch(q,@"^(?:open|go to|launch|visit|show|start|take me to) youtube(?:\.com)?$"))return new("home");
        if(!active && !q.Contains("youtube"))return null;
        if(Regex.IsMatch(q,@"\b(google|the web|the internet|vimeo|reddit|twitch|netflix|spotify|bing)\b") && !q.Contains("youtube") && !q.StartsWith("play "))return null;
        q=Regex.Replace(q,@"^(?:(?:open|go to|launch)[, ]+)*youtube(?: homepage| home page)?[, ]+(?:and then |and |then )?","");
        q=Regex.Replace(q,@"\s+(?:(?:on|in|from|using) )?youtube(?:\.com)?$","");
        q=Regex.Replace(q,@"^(?:i (?:want|wanna|would like|need) (?:to )?|i['’]d (?:like|love) to |let['’]s |how about |can we |could we )","");
        q=Regex.Replace(q,@"^(?:really |maybe |just |please |actually |go ahead and |i mean |i meant |i said |you know[, ]+)+","");
        q=Regex.Replace(q,@"^(?:can|could|would|will) (?:we|you) (?:please )?","");
        q=Regex.Replace(q,@"(?:[, ]+(?:please|instead|for me|right now|real quick|a second|a sec|a moment|for a bit|for a moment|for a second|for a sec|for now|if you can|thanks))+$","");
        var local=Clean(q);
        var direct=Regex.Match(local,@"^(?:open|click(?: on)?|play|watch|bring up|pull up|show me) (?:it|(?:this|that) (?:one|video|clip|thumbnail))(?: (?:right here|over there))?(?<tab> (?:in|on|into) (?:a |another |a separate )?(?:new |separate )tab)?$");
        if(direct.Success)return new VideoGoal("pointed"){SeparateTab=direct.Groups["tab"].Success};
        var refer=Regex.Match(local,@"^(?:click(?: on)?|open|tap(?: on)?|choose|watch|select|play|pick|hit|start|press|put on|show me) (?:(?:(?:this|that|the) )?(?:video|clip|thumbnail|one)(?: (?:right |over )?(here|there|at the bottom|at the top|on the left|on the right|under my cursor|i m pointing at|i am pointing at))?|what i (?:am|m) pointing (?:at|to))$");
        if(refer.Success && (refer.Groups[1].Success || Regex.IsMatch(local,@"\b(this|that|thumbnail|pointing)\b"))){
            var where=refer.Groups[1].Value;
            return where is "at the bottom" or "at the top" or "on the left" or "on the right"
                ?new("region",where):new("pointed");
        }
        var visibleTitle=Regex.Match(local,@"^(?:click(?: on)?|select|tap(?: on)?|open|choose|pick|play|watch) (?:(?:the|this|that) )?(?:video|clip|thumbnail|one) (?:called|titled|named|that says|with the (?:title|name)(?: of)?) (.{2,160})$");
        if(visibleTitle.Success && !Regex.IsMatch(local,@"\b(?:then|instead of|without|except|or)\b"))
            return new(Regex.IsMatch(Clean(speech),@"\b(?:open|launch|go to) you ?tube (?:and )?(?:then )?(?:play|watch)\b")?"play":"visible",visibleTitle.Groups[1].Value);
        var turn=Regex.Replace(Clean(q),@"^(?:(?:please |just |actually |i meant |i mean |try |skip |give me |go back |go |switch |change |move |jump |put on |play |choose |open |show me |start |select |watch |let s |let me see |take me |pick |put |get |putting on )(?:it |this |that |the video |the song |the player )?(?:over )?(?:to |with |on )?)*(?:the |a |an )?","");
        if(Regex.IsMatch(turn,@"^(?:previous|earlier|last|prior)(?: one| video| song| clip| track| result)?$") || Regex.IsMatch(q,@"^(?:go|take me) back to (?:the )?(?:one|video) (?:before|we were (?:playing|watching))$"))return new("previous");
        if(Regex.IsMatch(turn,@"^(?:next|another|different)(?: one| video| song| clip| track| result)?$") || q is "skip this video" or "skip this one" or "skip to the next one")return new("next");
        if(Regex.IsMatch(turn,@"^other(?: one| video| song| clip| track| result)?$"))return new("other");
        if(q is "play" or "play a video" or "open a video" or "play a song" or "start the video")return new("point");
        string basic=Clean(q);
        if(Regex.IsMatch(basic,@"^(?:(?:hit|press|click|tap) (?:on )?(?:the )?)?(pause|play|resume)(?: button| icon)?$"))
            return new(basic.Contains("pause")?"pause":"resume");
        if(Regex.IsMatch(basic,@"^(?:(?:pause|stop|hold) (?:(?:that|this|the|my|current|this current|that current) )?(?:video|clip|player|music|track|song|playback|movie|youtube video|podcast)|pause what(?: s| is) playing|(?:put|place) (?:it|this|that|this video|that video|the video|the music|the song) on (?:pause|hold)|stop playing (?:that|that one|this one)|pause (?:it|that|this))$"))return new("pause");
        if(Regex.IsMatch(basic,@"^(?:(?:play|resume|unpause|continue|start|keep playing|continue playing|start playing) (?:it|this|that|the video|this video|that video|the song|the music|the current video|the clip|playback)(?: again| back up| up| now| where (?:we|i) left off)?|go on playing|keep (?:it|the video) (?:going|playing)|let it play|pick up where (?:i|we) left off|get (?:it|the video|the music) going(?: again)?)$") && !Regex.IsMatch(basic,@"^play (this|that)( video)?$"))return new("resume");
        if(Regex.IsMatch(q,@"^(?:pause|stop playing)(?: (?:it|this|that|the|this video|the video|the player))?$"))return new("pause");
        if(Regex.IsMatch(q,@"^(?:resume|unpause|keep playing|continue playing)(?: (?:it|the video|this|that))?$"))return new("resume");
        var ordinalText=Regex.Replace(Clean(q),@"^(?:let s (?:watch|try|go with)|how about|bring up|pull up|put on|hit|tap on|tap|give me|take me to|let me see|i ll take|i d go with) ","play ");
        ordinalText=Regex.Replace(ordinalText,@"\b(?:thumbnail|clip|suggestion|choice)\b","video");
        ordinalText=Regex.Replace(ordinalText,@" (?:you see|you listed|you showed me|you mentioned|in the list|down|on the screen|in the results)$","");
        ordinalText=Regex.Replace(ordinalText,@"\b(?:video|result|option) number ","number ");
        var order=Regex.Match(ordinalText,@"^(?:(?:play|watch|click|select|open|pick|choose|go (?:to|with)|i meant|i mean|try|put on|show me|start|(?:change|switch|move|skip)(?: it| this| that| the video)? to)(?: on)? )?(?:the )?(?:(?:one|number|video|result|option) )?(first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|one|two|three|four|five|six|seven|eight|nine|ten|[1-9]|10)(?:st|nd|rd|th)?(?: (?:one|video|result|option|from the top|on the list|instead|there))*$");
        if(order.Success && !Regex.IsMatch(ordinalText,@"^(one|two|three|four|five|six|seven|eight|nine|ten|\d+)$")){
            string[] names=["first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth"];
            var word=order.Groups[1].Value;
            int n=Array.IndexOf(names,word)+1;
            return new("index","",n>0?n:Actions.SpokenNumber(word)??0);
        }
        var search=Regex.Match(q,@"^(?:find|look up|look for|search(?: youtube)?(?: for)?|show me videos (?:about|of|on)) (.+)$");
        if(search.Success)return new("search",SpokenRepair.Unquote(search.Groups[1].Value));
        q=Regex.Replace(q,@"^(?:(?:change|switch|skip)(?: it| this| that| the video)?|move) to ","play ");
        q=Regex.Replace(q,@"^(?:(?:let me|i want to) )?(?:put on|start playing|let me (?:see|hear)|play me) ","play ");
        if(Regex.IsMatch(q,@"^(?:the|that|this) (?:one|video|song|clip) (?:with (?:the )?title|with (?:the )?name|called|titled|named|that says|about) "))q="play "+q;
        var play=Regex.Match(q,@"^(?:play|watch|open|start|put on|listen to|hear|show me|click on) (.+)$");
        if(!play.Success)return null;
        string t=play.Groups[1].Value.Trim();
        if(Regex.IsMatch(t,@"^(?:it|this|that|this one|that one|this video|that video|the video|the song|this song|that song|the music|this clip|that clip|the current video|the video here|the one here|the one i(?:'m| am) pointing (?:at|to))$"))return new("point");
        if(Regex.IsMatch(t,@"^(?:the )?(?:next|previous|last|another|other)(?: |$)|\b(?:and then|then click|in a new tab|and subscribe)\b"))return null;
        if(!speech.Contains("youtube",StringComparison.OrdinalIgnoreCase) &&
           !Regex.IsMatch(q,@"^(play|watch|put on|listen to|hear) |^(open|start|show me|click on) (?:the |this |that |a )?(video|clip|one) "))return null;
        t=Regex.Replace(t,@"^(?:(?:this|that|the|a) )?(?:music video|video|clip|one|song)(?: (?:with (?:the )?(?:title|name)(?: of)?|that says|named|titled|called|about|for|of|by|where))?[\s,:]+","");
        t=Regex.Replace(t,@"^(?:with )?(?:the )?title(?: of)?[\s,:]+","").Trim(' ','"','“','”','\'','.',',');
        if(Regex.IsMatch(q,@"\b(?:song|video|one|clip) with "))t=Regex.Replace(t,@"^with +","");
        if(t.Length<2)return null;
        if(Regex.IsMatch(t,@"\b(?:right here|over there|pointing at|on my screen|under my cursor|on this page|on the screen)\b"))return new("pointed");
        return new(q.StartsWith("click ")?"visible":"play",t);
    }
}

public static partial class Desktop
{
    internal static bool VideoWindow(IntPtr h){
        try{return h!=0 && Name(h).Contains("YouTube",StringComparison.OrdinalIgnoreCase) && ProcessName(Check(h)) is "chrome" or "msedge" or "brave" or "firefox" or "vivaldi" or "opera";}
        catch{return false;}
    }
    /// <summary>A window that plays films, videos or music. "Back to the start" is about what plays there.</summary>
    internal static bool PlayerWindow(IntPtr h)=>VideoWindow(h) || h!=0 && (ProcessOf(h).ToLowerInvariant() is "spotify" or "vlc" or "mpv" or "mpc-hc64" or "mpc-hc" or "potplayermini64" or "itunes" or "applemusic" or "microsoft.media.player" or "video.ui" or "foobar2000" or "musicbee" or "tidal" or "deezer" or "plex" or "netflix" ||
        Browser(h) && Regex.IsMatch(SafeName(h),@"\b(?:Netflix|Twitch|Prime Video|Disney\+|Hulu|HBO Max|Vimeo|Crunchyroll|Paramount\+|Peacock|Apple TV|Dailymotion|SoundCloud|Spotify|YouTube Music|Deezer|TIDAL)(?!\w)",RegexOptions.IgnoreCase));
    static string SafeName(IntPtr h){try{return Name(h);}catch(Exception){return "";}}
    internal static IntPtr FindVideoWindow()=>Windows().FirstOrDefault(VideoWindow);
    internal static bool VideoUri(string value,out Uri address){
        return Uri.TryCreate(value,UriKind.Absolute,out address!) && address.Scheme=="https" &&
               address.Host is "www.youtube.com" or "youtube.com" or "m.youtube.com" && address.IsDefaultPort && address.UserInfo.Length==0;
    }
    internal static string VideoId(string value){
        if(!VideoUri(value,out var uri))return "";
        string id=uri.AbsolutePath=="/watch"?Regex.Match(uri.Query,@"[?&]v=([\w-]{11})(?:&|$)").Groups[1].Value:
            Regex.Match(uri.AbsolutePath,@"^/(?:shorts|live)/([\w-]{11})/?$").Groups[1].Value;
        return id;
    }
    internal sealed record Clip(string Id,string Title,System.Windows.Rect Area,bool Visible,AutomationElement? Link);
    static string Val(AutomationElement e)=>e.TryGetCurrentPattern(ValuePattern.Pattern,out var p)?((ValuePattern)p).Current.Value:"";
    static AutomationElement[] Controls(AutomationElement e,params ControlType[] kinds){
        var conditions=kinds.Select(x=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,x)).ToArray();
        return e.FindAll(TreeScope.Descendants,conditions.Length==1?conditions[0]:new OrCondition(conditions)).Cast<AutomationElement>().ToArray();
    }
    static AutomationElement Page(IntPtr h){
        if(!VideoWindow(h))throw Error("I lost the YouTube window.");
        var doc=Controls(AutomationElement.FromHandle(h),ControlType.Document).FirstOrDefault(x=>!x.Current.IsOffscreen && VideoUri(Val(x),out _));
        return doc??throw Error("I couldn’t verify an active YouTube page. I left the tab alone.");
    }
    static void Press(AutomationElement e){
        if(!e.Current.IsEnabled || !e.TryGetCurrentPattern(InvokePattern.Pattern,out var p))throw Error("That player control isn’t available.");
        ((InvokePattern)p).Invoke();
    }
    internal static List<Clip> Clips(AutomationElement doc){
        var output=new List<Clip>();
        var cache=new CacheRequest();
        foreach(var prop in new[]{AutomationElement.NameProperty,AutomationElement.AutomationIdProperty,AutomationElement.IsOffscreenProperty,AutomationElement.IsEnabledProperty,AutomationElement.BoundingRectangleProperty,ValuePattern.ValueProperty})cache.Add(prop);
        AutomationElement[] links;
        using(cache.Activate())links=Controls(doc,ControlType.Hyperlink);
        var viewport=doc.Current.BoundingRectangle;
        var thumbnails=new List<Clip>();
        foreach(var e in links){
            var area=e.Cached.BoundingRectangle;
            if(e.Cached.IsOffscreen || !e.Cached.IsEnabled || area.IsEmpty || area.Width<2 || area.Height<2 ||
                !viewport.Contains(area.Left+area.Width/2,area.Top+area.Height/2))continue;
            var url=e.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string??"";
            var id=VideoId(url);
            if(id=="" || output.Any(v=>v.Id==id))continue;
            string title=e.Cached.Name.Trim();
            if(title.Length<3 || Regex.IsMatch(title,@"(?i)^(watch|play|watch now|ad|sponsored|[\d: ]+)$"))continue;
            if(e.Cached.AutomationId is "thumbnail" && !url.Contains("/shorts/")){
                thumbnails.Add(new(id,title,area,true,e));continue;
            }
            title=Regex.Replace(title,@"(?i)\s+(?:\d+ (?:hours?|minutes?|seconds?)(?:,? and)?\s*)+$","").Trim();
            output.Add(new(id,title,e.Cached.BoundingRectangle,!e.Cached.IsOffscreen,e));
        }
        foreach(var thumb in thumbnails)if(!output.Any(v=>v.Id==thumb.Id))output.Add(thumb);
        return output.OrderBy(v=>Math.Round(v.Area.Top/12)).ThenBy(v=>v.Area.Left).ToList();
    }
    internal static double Similarity(string terms,string title){
        string a=VideoGoal.Clean(terms),b=VideoGoal.Clean(title);
        if(a.Length<2||b.Length==0)return 0;
        if(a==b)return 1.4;
        if((" "+b+" ").Contains(" "+a+" "))return 1.15;
        string[] Tokens(string t)=>t.Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>!Regex.IsMatch(w,"^(the|a|an|of|on|in|to|about|from|and|by|video|official|with|for)$")).Distinct().ToArray();
        var source=Tokens(a);var dest=Tokens(b);
        if(source.Length<2)return 0;
        var common=source.Intersect(dest).Count();
        return common/(double)source.Length + .08*common/Math.Max(1,dest.Length);
    }
    internal static Clip? MatchTitle(List<Clip> clips,string terms){
        var exact=clips.Where(c=>string.Equals(c.Title.Trim(),terms.Trim(),StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(exact.Length==1)return exact[0];
        var ranks=clips.Select(x=>(clip:x,v:Similarity(terms,x.Title))).OrderByDescending(r=>r.v).ToArray();
        if(ranks.Length==0 || ranks[0].v<.78 || ranks.Length>1 && ranks[0].v-ranks[1].v<.09)return null;
        return ranks[0].clip;
    }
}








