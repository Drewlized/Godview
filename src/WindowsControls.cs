using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Reads a request for Wi-Fi, Bluetooth, screen brightness or music. Pure code: it changes nothing.
/// The whole request must match, so a longer or conditional sentence keeps its existing route.
/// </summary>
internal sealed record WindowsControl(string Kind,string Action,int Amount=0,string Scope="",string Title="")
{
    // Kind        Action                         Amount        Scope
    // wifi/bluetooth  on, off, restart, read
    // brightness  set, change, read              percent       "", laptop, external, all
    // media       play, pause, next, previous, replay, read    "" or an app name. "Resume Born to Run" has a Title

    const string Radio=@"(?:(?:the|my) )?(?<radio>wifi|bluetooth)";
    const string Screen=@"(?:the |my |this )?(?:(?<scope>all|every|both|laptop|external|screen|display|monitor|computer|pc)(?: (?:the |my |of my )?(?:screens?|displays?|monitors?))? )?(?:screen )?brightness";
    const string Bright=@"(?:the |my |this )?(?:(?<scope>all|every|both|laptop|external) )?(?:(?:the |my |of my )?(?:screens?|displays?|monitors?|laptop))";
    const string Song=@"(?:(?:the|my|this|that|current) )?(?:music|song|track|tune|tunes|playback|podcast|playlist|album)";
    const string Player=@"(?<app>spotify|vlc|apple music|itunes|tidal|deezer|amazon music|media player|chrome|edge|firefox|brave)";

    /// <param name="cmd">The person's own words after Actions.CommandText. Never model output or screen text.</param>
    /// <param name="number">Reads a spoken number, such as Actions.SpokenNumber.</param>
    internal static WindowsControl? Parse(string cmd,Func<string,int?> number)
    {
        if(cmd.Length>90 || cmd.IndexOfAny(new[]{'"','“','”','\n','\r'})>=0)return null;
        // Words() would erase the sign, so "-5" must not become "5".
        if(Regex.IsMatch(cmd,@"[-−–]\s*\d|\d[.,]\d"))return null;
        string q=WindowsSettings.RequestWords(cmd);
        return ParseRadio(q)??ParseBrightness(q,number)??ParseMedia(q);
    }
    static WindowsControl? ParseRadio(string q)
    {
        var m=Regex.Match(q,@"^(?:turn|switch|shut) (?:back )?(?<s>on|off) "+Radio+"$");
        if(!m.Success)m=Regex.Match(q,@"^(?:turn|switch|shut) "+Radio+@" (?:back )?(?<s>on|off)$");
        if(!m.Success)m=Regex.Match(q,@"^(?<s>enable|disable) "+Radio+"$");
        if(!m.Success)m=Regex.Match(q,@"^(?<radio>wifi|bluetooth) (?<s>on|off)$");
        if(m.Success)return new(m.Groups["radio"].Value,m.Groups["s"].Value is "on" or "enable"?"on":"off");
        m=Regex.Match(q,@"^(?:restart|reboot|power cycle) "+Radio+@"$|^(?:turn|switch) "+Radio+@" off and (?:then )?(?:back )?on$|^(?:turn|switch) off and (?:back )?on "+Radio+"$");
        if(m.Success)return new(m.Groups["radio"].Value,"restart");
        m=Regex.Match(q,@"^(?:is|check if|see if) "+Radio+@"(?: is)?(?: turned| switched)? (?:on|off|enabled|disabled)$");
        return m.Success?new(m.Groups["radio"].Value,"read"):null;
    }
    static WindowsControl? ParseBrightness(string q,Func<string,int?> number)
    {
        var m=Regex.Match(q,@"^(?:(?:set|change|turn|put|adjust|lower|raise|reduce|increase|decrease|drop|bring|dim) )?(?:(?:up|down) )?"+Screen+@"(?: (?:up|down))? (?:(?:to|at) )?(?<n>[a-z0-9 ]+?)(?: percent)?$");
        if(m.Success && Level(m.Groups["n"].Value,number) is int level)return new("brightness","set",level,Where(m));
        m=Regex.Match(q,@"^(?:dim|set|turn|brighten) "+Bright+@" (?:down |up )?(?:to|at) (?<n>[a-z0-9 ]+?)(?: percent)?(?: brightness)?$");
        if(m.Success && Level(m.Groups["n"].Value,number) is int dimmed)return new("brightness","set",dimmed,Where(m));

        const string by=@"(?: by (?<n>[a-z0-9 ]+?)(?: percent)?)?$";
        foreach(var (pattern,sign) in new[]{
            (@"^(?:(?:turn|bring|put) up|increase|raise|boost) "+Screen+by,1),(@"^(?:turn|bring|put) "+Screen+" up"+by,1),(@"^"+Screen+" up"+by,1),
            (@"^(?:make "+Bright+" (?:brighter|lighter)|brighten "+Bright+")"+by,1),
            (@"^(?:(?:turn|bring|put) down|decrease|lower|reduce|drop) "+Screen+by,-1),(@"^(?:turn|bring|put) "+Screen+" down"+by,-1),(@"^"+Screen+" down"+by,-1),
            (@"^(?:make "+Bright+" (?:dimmer|darker)|dim "+Bright+")"+by,-1)}){
            m=Regex.Match(q,pattern);
            if(!m.Success)continue;
            int? step=m.Groups["n"].Success?number(m.Groups["n"].Value):10;
            return step is >0 and <=100?new("brightness","change",sign*step.Value,Where(m)):null;
        }
        m=Regex.Match(q,@"^(?:what is|whats|check|read|tell me|how high is) "+Screen+@"(?: level)?$|^how bright is (?:the |my |this )?(?:screen|display|monitor)$");
        return m.Success?new("brightness","read",0,Where(m)):null;
    }
    static int? Level(string words,Func<string,int?> number)=>words switch{
        "max" or "maximum" or "full" or "the max" or "the maximum" or "all the way up"=>100,
        "half" or "halfway"=>50,"minimum" or "the minimum" or "the lowest" or "all the way down"=>0,
        _=>number(words) is >=0 and <=100 and int n?n:null};
    static string Where(Match m)=>m.Groups["scope"].Value switch{"all" or "every" or "both"=>"all","laptop"=>"laptop","external"=>"external",_=>""};

    static WindowsControl? ParseMedia(string q)
    {
        string? app(Match m)=>m.Groups["app"].Success?m.Groups["app"].Value:"";
        var m=Regex.Match(q,@"^(?:pause|stop|stop playing) "+Song+"(?: (?:on|in) "+Player+")?$");
        if(!m.Success)m=Regex.Match(q,"^pause "+Player+"$");
        if(m.Success)return new("media","pause",0,app(m)!);
        m=Regex.Match(q,@"^(?:play|resume|unpause|continue|continue playing|keep playing|start) "+Song+"(?: (?:on|in) "+Player+")?$");
        if(!m.Success)m=Regex.Match(q,"^(?:resume|unpause) "+Player+"$|^(?:turn|put|switch) (?:back )?on "+Song+"$|^(?:turn|put|switch) "+Song+" (?:back )?on$");
        if(m.Success)return new("media","play",0,app(m)!);
        // Back to the start of what plays. A bare "restart" or "start over" can mean the PC or the conversation.
        const string whole=@"(?:"+Song+@"|(?:(?:the|my|this|that|current) )?(?:video|movie|clip|episode|audio ?book|chapter)|it|this|that)";
        m=Regex.Match(q,@"^replay(?: "+whole+@")?(?: from the (?:start|beginning))?$|^(?:start|play) "+whole+@" (?:over|(?:over |again )?from the (?:start|beginning|top))$|^restart (?!(?:it|this|that)$)"+whole+"$|^start over (?!(?:it|this|that)$)"+whole+"$|^(?:go|skip|jump|rewind)(?: back)? to the (?:start|beginning) of (?!(?:it|this|that)$)"+whole+"$");
        if(m.Success)return new("media","replay");
        const string piece=@"(?:song|track)";
        m=Regex.Match(q,@"^(?:(?:(?:play|go to|skip to|skip) )?(?:the )?next "+piece+"|skip (?:this |the |that )?"+piece+")(?: (?:on|in) "+Player+")?$");
        if(m.Success)return new("media","next",0,app(m)!);
        m=Regex.Match(q,@"^(?:skip|jump|go)(?: over| forward| ahead| past)?(?: by)?(?: the)?(?: next)? (?<n>two|2|three|3|four|4|five|5) (?:songs|tracks)(?: ahead| forward)?(?: (?:on|in) "+Player+")?$");
        if(m.Success)return new("media","next","two three four five".Split(' ').ToList().IndexOf(m.Groups["n"].Value) is >=0 and var word?word+2:int.Parse(m.Groups["n"].Value),app(m)!);
        m=Regex.Match(q,@"^(?:(?:(?:play|go to|go back to) )?(?:the )?previous|(?:play|go back to) the last) "+piece+"(?: (?:on|in) "+Player+")?$");
        if(m.Success)return new("media","previous",0,app(m)!);
        m=Regex.Match(q,@"^(?:(?:what|which) (?:song|track|music) is (?:this|that|playing|on)|(?:whats|what is) (?:this|that|the current) (?:song|track)|(?:whats|what is) playing|who sings this(?: song)?|(?:whos|who is) singing(?: this| that)?(?: song)?(?: right now)?|(?:whats|what is) (?:this|that) (?:song|track) called|(?:whats|what is) (?:the )?name of (?:this|that) (?:song|track))(?: on "+Player+")?$");
        if(m.Success)return new("media","read",0,app(m)!);
        // "Resume the two towers". Nothing happens unless a player shows that title, so other things to resume keep their route.
        m=Regex.Match(q,@"^(?:resume|unpause|continue playing|keep playing)(?: playing)? (?<title>\w.{2,60})$");
        return m.Success && !Regex.IsMatch(m.Groups["title"].Value,@"^(?:the |my |this |that |all )*(?:it|this|that|them|what|where|from|when|if|\w+ing|downloads?|uploads?|updates?|tasks?|work|session|meeting|call|timer|recorder|video|movie|music)$|^(?:what|where|from|when|if)\b")?new("media","play",0,"",m.Groups["title"].Value):null;
    }

    /// <summary>"Harry potter book 5" fits "Harry Potter and the Order of the Phoenix": more than half of the words, and never only small ones.</summary>
    internal static bool Fits(string said,string title)
    {
        static string[] Words(string s)=>Regex.Replace(s.ToLowerInvariant().Replace("'","").Replace("’",""),@"[^\p{L}\p{N}]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries)
            .Where(w=>w is not ("the" or "a" or "an" or "of" or "and" or "to" or "in" or "my" or "by" or "song" or "book" or "audiobook" or "podcast" or "album" or "playlist" or "episode" or "chapter")).Distinct().ToArray();
        string[] asked=Words(said),shown=Words(title);
        return asked.Length>0 && asked.Count(shown.Contains)*2>asked.Length;
    }
    /// <summary>The question to ask before a change that can cut the person off, or null when none is needed.</summary>
    internal string? Warning=>(Kind,Action) switch{
        ("wifi","off")=>"Turning Wi-Fi off can disconnect this PC from the internet, and online AI stops until it is back. Do you want that?",
        ("bluetooth","off")=>"Turning Bluetooth off disconnects Bluetooth headphones, microphones, mice and keyboards. Do you want that?",
        ("wifi","restart")=>"Restarting Wi-Fi drops the connection for a few seconds. Do you want that?",
        ("bluetooth","restart")=>"Restarting Bluetooth disconnects Bluetooth headphones, microphones, mice and keyboards for a moment. Do you want that?",
        ("brightness","set") when Amount<10=>$"At {Amount}% the screen can be too dark to read. Do you want that?",
        _=>null};
    internal string Button=>Kind=="brightness"?"Set brightness":Kind=="media" || Action=="restart"?"Continue":"Turn "+Action;
    internal string Summary=>Kind switch{
        "wifi" or "bluetooth"=>(Action=="restart"?"Restart ":"Turn ")+(Kind=="wifi"?"Wi-Fi":"Bluetooth")+(Action=="restart"?"":" "+Action)+"?",
        "brightness"=>Action=="set"?$"Set brightness to {Amount}%?":$"Change brightness by {Amount:+0;-0}%?",
        _=>Action switch{"next"=>"Skip to the next track?","previous"=>"Go to the previous track?","replay"=>"Start it again from the beginning?","play"=>"Resume the music?",_=>"Pause the music?"}};

    /// <summary>"Okay" is not clear enough to cut someone off.</summary>
    internal static bool Heard(string cmd)=>WindowsSettings.Words(cmd) is "ok" or "okay" or "alright" or "all right";
    /// <summary>Too easily said to someone else to approve anything that disconnects or changes this PC.</summary>
    internal static bool Unclear(string cmd)=>Heard(cmd) || YesNo(cmd)==true && !clear.IsMatch(WindowsSettings.Words(cmd));
    internal enum OneReply{Yes,No,Unclear,Other}
    internal const int SoonMs=8000;
    /// <summary>The answer to a question that is asked only once. "Okay" or "do it" on its own is a yes right after it, with no
    /// other sound playing. Later it may be meant for somebody else. Other: a request of its own.</summary>
    internal static OneReply ReadOnce(string cmd,long after,bool sound){
        string said=WindowsSettings.Words(cmd);
        if(YesNo(cmd)==false || said is "absolutely not" or "definitely not" or "of course not" or "please no" or "please don t" or "please dont")return OneReply.No;
        // The same words with a sound in front, or said twice. Alone, "correct" and the like may answer somebody else as well.
        if(Regex.IsMatch(said,@"^(?:(?:oh|uh|um|well|so) (?:yes|yeah|yep|sure|okay|ok)|yeah yeah|absolutely|definitely|of course|correct)$"))said="do it";
        if(said=="do it" || Heard(cmd) || YesNo(cmd)==true && !Regex.IsMatch(said,@"\b(?:yes|confirm|approve)\b"))return !sound && after is >=0 and <=SoonMs?OneReply.Yes:OneReply.Unclear;
        if(YesNo(cmd)==true)return OneReply.Yes;
        return Regex.IsMatch(said,@"^(?:h?u?m+|uh+|er+|ah+|oh|well|maybe|perhaps|possibly|i guess(?: so)?|i think(?: so)?|not sure|i ?m not sure|i don ?t know|dunno|whatever|wait|hold on|hang on|one moment|one second|right|fine|cool|good|great|nice|what|huh|yes (?:and|or) no|yes no|no yes)$")?OneReply.Unclear:OneReply.Other;
    }
    /// <summary>A question mark without "can you" or "please" asks about the state.</summary>
    internal static bool OnlyAsks(string q)=>q.Contains('?') && !Regex.IsMatch(q,@"(?i)\b(?:(?:can|could|would|will) (?:you|we)|please|mind)\b");
    // The whole reply has to be the answer. "Yes, but not now" and "of course, but mute it first" are requests of
    // their own, and "okay" alone only says that the question was heard.
    const string Filler=@"(?:(?:oh|well|um+|uh+|ok|okay) )*",Polite=@"(?: (?:please|thanks|thank you|ok|okay))*$";
    // Said to GODVIEW, and what people say to each other all day.
    const string Clear=@"yes|please do|(?:please )?(?:do it|do that|go ahead|confirm|approve)|go for it|i do";
    const string Casual=@"yeah|yep|yup|sure|sure thing|for sure|of course|absolutely|definitely|certainly|correct|exactly|that(?:s| is) (?:right|correct)";
    static readonly Regex yes=new("^"+Filler+"(?:"+Clear+"|"+Casual+")(?: (?:"+Clear+"|"+Casual+"))*"+Polite,RegexOptions.CultureInvariant);
    static readonly Regex clear=new(@"\b(?:"+Clear+@")\b",RegexOptions.CultureInvariant);
    static readonly Regex no=new("^"+Filler+@"(?:(?:no|nope|nah) )*(?:no|nope|nah|no way|not (?:now|yet|right now|really)|(?:absolutely|definitely|certainly|of course) not|"+
        @"(?:leave|keep) (?:it|that|them|this)(?: alone| open| on| running| there| as it is)?|forget it|skip(?: it| this| that)?|i (?:dont|do not))"+Polite,RegexOptions.CultureInvariant);
    /// <summary>Reads the reply to a question. A null answer means the person moved on.</summary>
    internal static bool? YesNo(string cmd){string q=WindowsSettings.Words(cmd);return yes.IsMatch(q)?true:no.IsMatch(q)?false:null;}
}
