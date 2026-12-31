using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

// "Tell me when the download is done", "when Smith answers, show me", "when the render finishes, open the folder".
// Pure code: what was asked, and what counts as proof. Nothing is read, kept or opened here.
internal enum WatchKind{Download,Reply,Progress,Value}
internal enum WatchThen{Tell,Show,Folder,File,Open}

/// <summary>What to watch. Who is a person ("" when nobody was named), App a named app, What the word for the work.</summary>
internal sealed record WatchAsk(WatchKind Kind,string Who,string App,string What,WatchThen Then,string Open,TimeSpan For,bool Shortened,ValueAsk? Value=null,bool Anyone=false){
    internal static readonly TimeSpan Usual=TimeSpan.FromHours(1),Longest=TimeSpan.FromHours(4),Shortest=TimeSpan.FromMinutes(1);
    internal const string OnlyThis="When it happens I can only tell you, show it or open something, so I’m not watching.";
    internal const string OnlyTell="When a number changes I can only tell you, so I’m not watching.";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Lead=@"^(?:(?:hey|ok|okay|please|just|now|so|also|um+|uh+|(?:can|could|would|will) you|i (?:want|need|would like|'d like) you to)[, ]+)*";
    const string When="(?:when|whenever|once|as soon as|the moment|after)";
    const string Tell="(?:tell|let|notify|alert|warn|ping|inform)(?: me)?(?: know)?|give me a (?:shout|heads up)|say (?:so|something)";
    const string Done=@"(?:(?:is|are|'s|has|have|gets)(?: (?:all|now|completely|finally|been))* (?:done|finished|complete|completed|ready|over|through)|finish(?:es)?|completes?|ends?|(?:is|are|'s) (?:done|finished))";
    const string The="(?:(?:all|both)(?: of)? )?(?:(?:the|my|this|that|these|those|its|a) )?";
    // The work that shows a progress bar.
    const string Work="(?:(?:video|movie|file|photo|image|song|audio|project|windows|game|app|3d) )?(?:render(?:ing)?|export(?:ing)?|upload(?:ing)?|encod(?:e|ing)|convert(?:ing)?|conversion|install(?:ation|ing)?|update|updating|copy(?:ing)?|transfer(?:ring)?|build(?:ing)?|backup|scan(?:ning)?|compress(?:ion|ing)|extract(?:ion|ing)|unzipping|processing|progress(?: bar)?|sync(?:ing)?|job|process|task)";
    const string InApp="(?: (?:in|on|of) (?:the )?(?<app>[a-z0-9][a-z0-9 .+&-]{1,30}?)(?: app)?)?";
    const string Person=@"(?<who>(?!(?:the|it|this|that|there|i|you|we|my|your|what|which|a|an|when|if|ready|done|all|no|nobody)\b)[\p{L}][\p{L}'-]*(?: (?:(?!(?:has|have|is|will|finally|just)\b)[\p{L}][\p{L}'-]*)){0,2}|my (?:boss|friend|brother|sister|mom|mum|dad|wife|husband|partner|client|teacher|colleague))";
    const string Answers=@"(?:(?:has|have|finally|just) )*(?:(?:writes?|wrote|sends?|sent|posts?|posted)(?: me)? (?:something|anything)|writes? to me|wrote to me|(?:pings?|pinged|dms?|dmed|contacts?|contacted|reach(?:es)?|reached) (?:out to )?me|answers?|answered|repl(?:y|ies|ied)|responds?|responded|writes?(?: me)?(?: back)?|wrote(?: me)?(?: back)?|written back|texts?(?: me)?(?: back)?|texted(?: me)?(?: back)?|messages? me(?: back)?|messaged me(?: back)?|gets? back to me|got back to me|sends? (?:me )?(?:a |an )?(?:message|reply|answer))(?: me| to me)?";
    static readonly Regex
        download=new("^"+The+@"(?:(?<name>(?!(?:the|my|this|that|these|those)\b)[\p{L}\p{N}]+(?: [\p{L}\p{N}]+)?) )?downloads? "+Done+"$|^"+The+@"(?:files?|it|they|(?<name>[\p{L}\p{N}]+)) (?:(?:is|are|'s) (?:done|finished|completely|fully)? ?download(?:ing|ed)|(?:has|have)(?: finished| been)? download(?:ing|ed)|finish(?:es)? downloading)$",Options),
        reply=new("^"+Person+" "+Answers+InApp+"$|^(?:i (?:get|receive|have|got)|there(?:'s| is)) (?:a |an |any |some )?(?:new )?(?:repl(?:y|ies)|answers?|responses?|messages?|texts?|e-?mails?|mails?|dms?)(?: (?:from|by) "+Person+")?"+InApp+"$|^(?:a |an |any |the )?(?:new )?(?:repl(?:y|ies)|answers?|responses?|messages?|texts?|e-?mails?|mails?|dms?)(?: from "+Person+")? (?:comes?(?: in| through)?|arrives?|pops? up|is there)"+InApp+"$",Options),
        // "It's finished": whatever runs in the window in front.
        vague=new(@"^(?:it|everything|(?:this|that)(?: thing| one)?) (?:(?:finally |ever )?"+Done+@"|stops?|loads?|(?:is|'s|has) (?:finally |now )?(?:loaded|stopped))(?: with (?:it|that|this|everything))?$|^(?:it|this|that|everything|the (?:ai|answer|page|site|computer|pc|program|app)) (?:(?:is|'s|has) (?:done|finished|stopped)|finish(?:es)?|stops?) (?:answering|writing|thinking|generating|loading|working|running|calculating|analy[sz]ing|searching|preparing|saving)$",Options),
        progress=new("^"+The+"(?<what>"+Work+") "+Done+InApp+"$|^"+The+"(?<what>"+Work+")"+InApp+" "+Done+@"$|^(?:the|my|this|that) [\p{L}\p{N}]+(?: [\p{L}\p{N}]+)? (?:(?:is|'s|has) (?:done|finished|through)(?: with)?|finish(?:es)?) (?<what>"+Work+")$|^(?:it|(?<app>(?!(?:the|my|this|that|he|she|they|everything|i|you|we)\b)[a-z0-9][a-z0-9 .+&-]{1,30}?)) (?:(?:is|'s|has) (?:done|finished|through)(?: with)?(?: the)?|finish(?:es)?(?: the)?) (?<what>"+Work+")$",Options);
    static readonly Regex
        first=new(Lead+"(?:"+Tell+")(?: (?:right away|immediately))? "+When+" (?<event>.+)$",Options),
        whenFirst=new(Lead+When+" (?<rest>.+)$",Options),
        // The word "download" is a thing here and an order there, so every place where an order can begin is tried.
        order=new("(?:, *(?:then |please |just )*| then | )(?=(?<act>(?:please )?(?:tell|let|notify|alert|warn|ping|inform|give me|say|show|bring|pop|take|switch|open|launch|go to|play|pull|"+Acts+@")\b.*)$)",Options),
        whenLast=new(Lead+"(?<act>(?:show|bring|pop|take|switch|open|launch|go to|play|pull|"+Acts+@")\b.*?),? "+When+" (?<event>.+)$",Options),
        eye=new(Lead+"(?:(?:watch(?: for)?|keep an eye on|monitor|keep watch(?:ing)?(?: on)?|wait for) (?<thing>.+?))(?: to (?:finish|complete|be done|end|be ready))?(?:,? and (?:then )?(?<act>.+))?$",Options),
        waitFor=new(Lead+"(?:watch|wait) for (?<thing>.+?) to (?:answer|reply|respond|write back)(?:,? and (?:then )?(?<act>.+))?$",Options);
    static readonly Regex iffy=new("(?<a>"+Lead+"(?:(?:watch|keep an eye on|monitor) .{2,60}?,? and )?(?:(?:"+Tell+") )?)if(?<b> .+)$",Options),
        AboutNow=new(@"^ (?:(?:the|this|that|its|my|it) )?(?:[\p{L}\p{N}'-]+ ){0,6}?(?:is|are|was|were|has|have|had|there|there's|it's|answered|replied|wrote|responded|texted|messaged|sent|changed|dropped|fell|got|came|went|i got)\b",Options);
    // Words that start something else than telling, showing or opening. They are refused, not guessed at.
    const string Acts=@"close|quit|shut|turn|send|reply|answer|write|type|click|press|delete|remove|move|copy|rename|run|start|install|buy|pay|order|post|upload|download|share|restart|log|lock|sleep|hibernate|pause|resume|stop|mute|unmute|set|call|email|forward|cancel|kill|save|print|put|unzip|extract|execute|remind|make|create|minimi[sz]e|maximi[sz]e";
    const string Number=@"(?:\d{1,3}(?:\.5)?|an?|one|two|three|four|five|six|seven|eight|nine|ten|fifteen|twenty|thirty|forty(?:[ -]five)?|fifty|sixty|ninety|a couple of)";
    static readonly Regex limit=new(@",? (?:for|within|for up to|for at most|for the next|in the next|up to|at most) (?<span>half an hour|"+Number+@"(?: and a half)? (?:seconds?|minutes?|mins?|hours?|hrs?)(?: and a half)?)$",Options);

    static string Clean(string text)=>Regex.Replace(text.Trim().Replace('’','\''),@"\s+"," ").TrimEnd(' ','.','!','?',',');
    /// <summary>A request with a null problem means that it can be watched. Both null: the words are about something else.</summary>
    internal static (WatchAsk? Ask,string? Problem) Read(string text){
        // "Tell me if the price drops" waits. "Tell me if the price is below 50" and "if anyone wrote" ask about now.
        if(iffy.Match(Clean(text)) is {Success:true} m){
            var later=Read(m.Groups["a"].Value+"when"+m.Groups["b"].Value);
            return later is {Ask.Kind:WatchKind.Value or WatchKind.Reply} && !AboutNow.IsMatch(m.Groups["b"].Value)?later:default;
        }
        string q=Clean(text);
        if(q.Length is <8 or >200 || q.IndexOfAny(['"','“','”'])>=0 || q.Contains('\n'))return default;
        q=Regex.Replace(q,@"(?:,? (?:please|thanks|thank you|for me))+$","",Options);
        var span=Usual;bool shortened=false,timed=false;
        // "Tell me within an hour when …" is rare. The time is nearly always last, or before the comma.
        void Limit(ref string s){
            var m=limit.Match(s);
            if(!m.Success || SpanOf(m.Groups["span"].Value) is not {} t)return;
            s=s[..m.Index];timed=true;
            if(t>Longest){t=Longest;shortened=true;}
            span=t<Shortest?Shortest:t;
        }
        Limit(ref q);
        string happens,act="";bool loose=false;
        if(first.Match(q) is {Success:true} a){
            happens=a.Groups["event"].Value;
            // "Tell me when the download is done and open the folder".
            var more=Regex.Match(happens,@"^(?<event>.+?)(?:,? and (?:then )?|, (?:then )?)(?<act>(?:show|bring|pop|take|switch|open|launch|go to|play|pull|tell|let|"+Acts+@")\b.*)$",Options);
            if(more.Success){happens=more.Groups["event"].Value;act=more.Groups["act"].Value;}
        }
        else if(waitFor.Match(q) is {Success:true} w){happens=w.Groups["thing"].Value+" answers";act=w.Groups["act"].Value;}
        else if(whenFirst.Match(q) is {Success:true} b){
            string rest=b.Groups["rest"].Value;
            var at=order.Matches(rest).FirstOrDefault(m=>Event(rest[..m.Index])!=null || ValueAsk.Read(Clean(rest[..m.Index]))!=default);
            if(at==null)return default;
            happens=rest[..at.Index];act=at.Groups["act"].Value;
        }
        else if(whenLast.Match(q) is {Success:true} c){happens=c.Groups["event"].Value;act=c.Groups["act"].Value;loose=true;}
        else if(eye.Match(q) is {Success:true} e){
            string thing=e.Groups["thing"].Value;act=e.Groups["act"].Value;
            // "Watch the price", "keep an eye on this price and tell me when it drops below 50".
            if(ValueAsk.Read(thing+" changes").Ask is {What:not ""} number){
                if(first.Match(act) is {Success:true} later){
                    string event1=Clean(later.Groups["event"].Value);
                    if(!timed)Limit(ref event1);
                    number=ValueAsk.Read(Regex.Replace(event1,"^(?:it|that|this)\\b",thing,Options)).Ask;
                    act="";
                }
                if(number==null)return default;
                return Ending(act,WatchKind.Value) is {Do:WatchThen.Tell}?(new(WatchKind.Value,"","","",WatchThen.Tell,"",span,shortened,number),null):(null,OnlyTell);
            }
            happens=Regex.IsMatch(thing,@"\b(?:reply|answer|response|message)\b",Options)?thing+" comes":thing+" is done";
            // "Watch the video" and "watch the installation video" are about something to look at.
            if(Regex.IsMatch(thing,@"\b(?:how|video|tutorial|movie|clip|stream|episode)\b",Options) && !Regex.IsMatch(thing,@"\b(?:render|export|upload|download)",Options))return default;
        }
        else return default;
        happens=Clean(happens);act=Clean(act);
        if(!timed)Limit(ref happens);
        if(Event(happens) is not {} known){
            // A number or a price. "In Chrome" at its end names the window.
            string app1="";
            var (number,why)=ValueAsk.Read(happens);
            if(number==null && Regex.Match(happens,"^(?<event>.+?)"+InApp+"$",Options) is {Success:true} inApp && inApp.Groups["app"].Success){(number,why)=ValueAsk.Read(inApp.Groups["event"].Value);app1=inApp.Groups["app"].Value;}
            if(number==null)return (null,why);
            // "Write an email about when the price drops", "show me when it goes up": the end of another request. "Buy it when the price drops" is refused.
            if(loose && !Regex.IsMatch(act,@"\b(?:it|this|that|them|one|some)$|^\p{L}+$|^(?:click|press|buy|order|pay)\b",Options))return default;
            return Ending(act,WatchKind.Value) is {Do:WatchThen.Tell}?(new(WatchKind.Value,"",app1,"",WatchThen.Tell,"",span,shortened,number),null):(null,OnlyTell);
        }
        var (kind,who,app,what)=known;
        // "Remind me when it's done", "write …": what "it" is has to be named for anything but telling.
        if(Ending(act,kind) is not {} then)return kind==WatchKind.Progress && what==""?default:loose && !Regex.IsMatch(act,"^(?:"+Acts+@")\b",Options)?default:(null,OnlyThis);
        // What runs in front is only told. Opening or showing needs the name of the work.
        if(kind==WatchKind.Progress && what=="" && then.Do!=WatchThen.Tell)return default;
        return (new(kind,Name(who),app,what,then.Do,then.Open,span,shortened,Anyone:kind==WatchKind.Reply && who=="" && app=="" && then.Do==WatchThen.Tell && !Regex.IsMatch(happens,"^(?:he|she|they)\\b",Options)),null);
    }
    // The event has to be known. "When he answers the phone" and "when I say …" are not.
    internal static (WatchKind Kind,string Who,string App,string What)? Event(string happens){
        happens=Regex.Replace(Clean(happens),@"(?<=\p{L})'s (?=(?:all |now |finally |completely )*(?:done|finished|complete|completed|ready|over|through|downloaded)\b)"," is ",Options);
        if(limit.Match(happens) is {Success:true} timed)happens=happens[..timed.Index];
        WatchKind kind;string who="",app="",what="";
        if(download.Match(happens) is {Success:true} d){kind=WatchKind.Download;what=d.Groups["name"].Value;if(Regex.IsMatch(what,"^(?:it|they|file|files|big|large|last|current|new|whole|chrome|browser|steam|all|running)$",Options))what="";}
        else if(progress.Match(happens) is {Success:true} p){kind=WatchKind.Progress;what=p.Groups["what"].Value.ToLowerInvariant();app=p.Groups["app"].Value;}
        else if(reply.Match(happens) is {Success:true} r){
            kind=WatchKind.Reply;who=r.Groups["who"].Value;app=r.Groups["app"].Value;
            if(Regex.IsMatch(who,"^(?:he|she|they|someone|somebody|anyone|anybody|people)$",Options))who="";
        }else if(vague.IsMatch(happens.Replace("'s "," is ")))kind=WatchKind.Progress;
        else return null;
        if(app.Length>0 && Regex.IsMatch(app,"^(?:chat|conversation|group|channel|it|here|there|time|this|that|full|screen|(?:this|that|my) .*)$",Options))app="";
        return (kind,who,app,what);
    }
    static string Name(string s)=>s.Length>1 && char.IsLower(s[0]) && !s.StartsWith("my ",StringComparison.OrdinalIgnoreCase)?char.ToUpperInvariant(s[0])+s[1..]:s;
    // Null: something that a watch may not do.
    internal static (WatchThen Do,string Open)? Ending(string act,WatchKind kind){
        (WatchThen Do,string Open) done=(WatchThen.Tell,"");
        foreach(string raw in Regex.Split(act,@",? and (?:then )?|, (?:then )?|,? then ",Options)){
            string a=Regex.Replace(raw.Trim(),@"^(?:(?:please|then|also|just) )+| (?:please|for me|right away|immediately|automatically)$","",Options);
            if(a=="" || Regex.IsMatch(a,"^(?:"+Tell+")(?: (?:about it|right away|immediately|so))?$",Options))continue;
            (WatchThen Do,string Open) one;
            const string thing="(?:it|that|this|them|(?:the|that|its|my) (?:chat|conversation|window|message|messages|reply|answer|app|program|page))";
            if(Regex.IsMatch(a,"^(?:show|take)(?: (?:me|it|"+thing+"))?(?: (?:it|there|to (?:it|me)|what (?:it|he|she|they) (?:says?|said|wrote)|"+thing+"))?$",Options) || Regex.IsMatch(a,"^(?:bring|pop|pull|switch|go)(?: (?:to|up|over))* ?"+thing+"(?: (?:up|back|forward|to the front|to the foreground|to me))?$",Options) ||
               kind==WatchKind.Reply && Regex.IsMatch(a,"^open(?: up)? "+thing+"$",Options))one=(WatchThen.Show,"");
            else if(kind!=WatchKind.Reply && Regex.IsMatch(a,"^(?:open(?: up)?|show(?: me)?|go to|bring up|pull up) (?:the|its|that|my|their) (?:(?:output|download|downloads|downloaded|render|export|destination|target|containing|finished|video) )?(?:folder|directory|location)(?: (?:it's|its|it is) in)?$",Options))one=(WatchThen.Folder,"");
            else if(kind!=WatchKind.Reply && Regex.IsMatch(a,"^(?:open(?: up)?|play) (?:it|them|(?:the|that|my) (?:(?:finished|new|downloaded|rendered|exported) )?(?:file|files|video|movie|picture|photo|image|document|pdf|song|result|render|export|download))$",Options))one=(WatchThen.File,"");
            else if(Regex.Match(a,@"^(?:open(?: up)?|launch|go to|pull up|bring up) (?<what>[\p{L}\p{N}].{0,80})$",Options) is {Success:true} m && !Regex.IsMatch(m.Groups["what"].Value,"^(?:it|them|that|this)$",Options))one=(WatchThen.Open,"open "+m.Groups["what"].Value);
            else return null;
            if(done.Do!=WatchThen.Tell && done!=one)return null; // One thing at the end, not a list of things.
            done=one;
        }
        return done;
    }
    internal static TimeSpan? SpanOf(string s)=>DelayRequest.SpanOf(s);

    // --- What Godview says. Never a name of a file, a title or anything that was read.
    internal string Thing=>Kind switch{
        WatchKind.Download=>"your downloads",
        WatchKind.Reply=>Who.Length>0?$"an answer from {Who}":"a new message",
        WatchKind.Value=>Value!.Thing,
        WatchKind.Progress when What==""=>"the work in that window",
        _=>"the "+Regex.Replace(What,"^progress bar$","progress")+(App.Length>0?" in "+App:"")};
    internal string Row=>"Watching: "+Thing;
    internal string Promise=>Then switch{WatchThen.Tell=>"tell you",WatchThen.Show=>"tell you and show it",WatchThen.Folder=>"tell you and open the folder",WatchThen.File=>"tell you and open it",_=>"tell you and "+Open};
    internal static string Long(TimeSpan t)=>t.TotalHours==1?"one hour":t.TotalMinutes==1?"one minute":t.TotalHours>1 && t.TotalMinutes%30==0?t.TotalHours.ToString(System.Globalization.CultureInfo.InvariantCulture)+" hours":Math.Round(t.TotalMinutes)+" minutes";
}

/// <summary>"Stop watching", "stop watching the download", "what are you watching?". Kind and Who narrow it down.</summary>
internal sealed record WatchCommand(string Action,WatchKind? Kind=null,string Who=""){
    const RegexOptions Options=RegexOptions.CultureInvariant;
    internal static WatchCommand? Read(string text){
        string q=Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace("’","'"),@"[^\p{L}\p{N}']+"," ").Trim(),"^(?:(?:please|ok|okay|now|hey|can you|could you|you can) )+| (?:please|now|for me)$","");
        if(q.Length>80)return null;
        if(Regex.IsMatch(q,"^(?:what(?:'s| is| are) (?:you |still )*(?:watching|being watched)(?: for)?|are you (?:still )?watching(?: (?:anything|something))?|(?:show|list)(?: me)? (?:the |my |your |all )*watches)$",Options))return new("list");
        if(Halts(text))return new("stop");
        // The screen watch keeps its own words.
        if(Regex.IsMatch(q,@"\bscreens?\b",Options))return null;
        if(Regex.IsMatch(q,"^(?:stop|cancel|end|quit|forget|drop) (?:all )?(?:(?:the |my |your )?watching(?: (?:everything|anything|it|that|this|there|for (?:it|that|this|anything|everything|me)|all of (?:it|them)))?|(?:about )?(?:the |my |all |your |every |that |this )*watch(?:es)?)(?: (?:any ?more|already|again|right now))*$|^(?:don't|do not) (?:keep )?watch(?:ing)?(?: (?:it|that|anything|for (?:it|that|anything)))?(?: any ?more)?$|^(?:no more watching|(?:that's |that is )?enough watching|(?:i )?(?:don't|do not) (?:need|want) (?:you to )?(?:watch|(?:the |that )?watch)(?: (?:it|that|any ?more))*)$",Options))return new("stop");
        var m=Regex.Match(q,"^(?:(?:stop|cancel|end|quit) (?:watching|waiting)(?: (?:for|on))?|stop the watch (?:for|on)|(?:don't|do not) (?:watch|wait for)) (?<what>.+?)(?: any ?more)?$",Options);
        if(!m.Success)return null;
        string what=m.Groups["what"].Value;
        if(Regex.IsMatch(what,@"\bdownloads?\b",Options))return new("stop",WatchKind.Download);
        if(ValueAsk.Read(what+" changes").Ask is {What:not ""})return new("stop",WatchKind.Value);
        if(Regex.IsMatch(what,@"\b(?:render|export|upload|progress|install|update|copy|conversion|build|encod|transfer)",Options))return new("stop",WatchKind.Progress);
        var from=Regex.Match(what,"^(?:(?:the |an? |his |her |their |any )?(?:new )?(?:reply|answer|replies|message|messages|response|chat|conversation)(?: (?:from|with) (?<who>.+))?|(?<who>him|her|them)|(?<who>.+?) to (?:answer|reply|respond))$",Options);
        if(from.Success)return new("stop",WatchKind.Reply,Regex.IsMatch(from.Groups["who"].Value,"^(?:him|her|them|he|she|they|someone)?$",Options)?"":from.Groups["who"].Value);
        return new("stop",WatchKind.Reply,what); // "Stop watching Smith". Only when such a watch runs.
    }
    // Said alone, these end every watch. Better one watch too few than one that nobody wants any more.
    internal static bool Halts(string text)=>Regex.IsMatch(Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim(),"^(?:(?:no|oh|please|okay|ok) )*(?:wait|wait a (?:second|minute|moment|sec)|hold on|hang on|not now|never ?mind|forget it|cancel(?: (?:it|that))?)(?: (?:please|now))?$",Options);
    internal bool Means(WatchAsk ask)=>(Kind==null || Kind==ask.Kind) && (Who=="" || ask.Who.Equals(Who,StringComparison.OrdinalIgnoreCase));
}

internal enum WatchEnd{None,Done,New,Stopped,Unclear,Closed,Expired}
/// <summary>How a watch ended. Sure is the only result after which something is shown or opened.</summary>
internal sealed record WatchNews(WatchEnd End,string Text,string Path=""){
    internal bool Sure=>End is WatchEnd.Done or WatchEnd.New;
}

// --- Downloads. Browsers write to a file with an ending of its own, and give it its real name at the end.
// Id is Windows' own number of a file. It stays when the file gets its real name.
internal sealed record SeenFile(string Name,long Size,string? Id=null,bool FromWeb=false);
internal sealed class DownloadWatch{
    sealed class One{public string Name="";public string? Id;public string Final="";public long Size=-1;public int Gone,Same;public int State;} // 0 runs, 1 done, 2 stopped
    internal static bool Partial(string name)=>HalfFile.Is(name);
    const int Looks=3; // A name can be missing for a moment while Windows changes it.
    readonly List<One> all=new();
    Dictionary<string,long>? before;
    bool begun;
    internal bool Begun=>begun;
    internal int Count=>all.Count;
    /// <summary>Where says where a file with that number is now, or null. Called only for a download that left the folder.</summary>
    internal WatchNews? Look(IReadOnlyList<SeenFile> files,Func<string,string?> where){
        var parts=files.Where(f=>Partial(f.Name)).ToArray();
        if(before==null){
            before=files.ToDictionary(f=>f.Name,f=>f.Size,StringComparer.OrdinalIgnoreCase);
            foreach(var f in parts)Add(f);
            begun=all.Count>0;
            return null;
        }
        if(!begun){
            // The next one that begins. A quick one can be over before it was ever seen running.
            foreach(var f in parts)Add(f);
            foreach(var f in files)if(!Partial(f.Name) && f.FromWeb && f.Size>0 && !before.ContainsKey(f.Name))all.Add(new(){Name=f.Name,Id=f.Id,Final=f.Name});
            begun=all.Count>0;
            if(!begun)return null;
        }
        foreach(var one in all.Where(o=>o.State==0)){
            if(one.Final=="" && parts.Any(f=>Same(f.Name,one.Name))){one.Gone=0;continue;}
            var now=one.Final!=""?files.FirstOrDefault(f=>Same(f.Name,one.Final)):
                files.FirstOrDefault(f=>one.Id!=null && f.Id==one.Id) ??
                // "film.mp4.part" becomes "film.mp4". Only a file that is new, or no longer empty, counts.
                files.FirstOrDefault(f=>Same(f.Name,HalfFile.Bare(one.Name)) && f.Size>0 && (!before.TryGetValue(f.Name,out long was) || was!=f.Size));
            if(now!=null && Partial(now.Name)){one.Name=now.Name;one.Gone=0;continue;}
            if(now==null){
                if(++one.Gone<Looks)continue;
                // Saved somewhere else on this PC. In the Recycle Bin it is not a finished download.
                string? there=one.Id==null?null:where(one.Id);
                one.State=there!=null && !Partial(there) && !there.Contains("$Recycle.Bin",StringComparison.OrdinalIgnoreCase)?1:2;
                if(one.State==1)one.Final=there!;
                continue;
            }
            one.Gone=0;one.Final=now.Name;
            // Finished means that it no longer grows. An empty file is no download.
            one.Same=now.Size==one.Size && now.Size>0?one.Same+1:0;
            one.Size=now.Size;
            if(one.Same>=1)one.State=1;
        }
        if(all.Any(o=>o.State==0))return null;
        int good=all.Count(o=>o.State==1),bad=all.Count-good;
        string path=good==1?all.First(o=>o.State==1).Final:"";
        return bad==0?new(WatchEnd.Done,good==1?"The download is done.":$"All {good} downloads are done.",path):
            good==0?new(WatchEnd.Stopped,bad==1?"The download stopped before it was done.":$"All {bad} downloads stopped before they were done."):
            new(WatchEnd.Stopped,$"{good} of {all.Count} downloads {(good==1?"is":"are")} done. {(bad==1?"One":bad.ToString())} stopped before the end.");
    }
    void Add(SeenFile f)=>all.Add(new(){Name=f.Name,Id=f.Id});
    static bool Same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase);
}

// --- One window
/// <summary>A row of a chat. Key is a number made from its words, never the words. Own is null when nobody can tell.</summary>
internal sealed record SeenRow(ulong Key,bool? Own=null);
/// <summary>One look at the watched window. Readable is false while it is minimized, on another page or busy.</summary>
internal sealed record WindowSight(bool Open,bool Readable,string Title="",IReadOnlyList<SeenRow>? Rows=null,double? Bar=null,int Bars=0,bool DoneWord=false,bool PersonThere=false,bool More=false,bool Busy=false,SeenNumber? Number=null){
    /// <summary>Something there shows that work is going on.</summary>
    internal bool Runs=>Bars>0 || Busy || Bar!=null || WatchTitle.Percent(Title)!=null;
}

internal static class WatchTitle{
    // "(3) Chat", "Chat (3)", "Inbox (3) - Mail". A year or a long number is no count.
    static readonly Regex count=new(@"^\((?<n>\d{1,3})\+?\) ?|(?<= )\((?<n>\d{1,3})\+?\)(?= [-–—|]|$)",RegexOptions.CultureInvariant);
    internal static int Unread(string title)=>count.Match(title) is {Success:true} m?int.Parse(m.Groups["n"].Value):0;
    // The same chat with another number in front is the same chat.
    internal static string Page(string title)=>Regex.Replace(Regex.Replace(count.Replace(title,""),@"^[•●*]\s*|\s*[•●]\s*$",""),@"\s+"," ").Trim();
    internal static double? Percent(string title)=>Regex.Match(title,@"(?<![\d.,])(?<n>\d{1,3})(?:[.,]\d+)? ?%") is {Success:true} m && int.Parse(m.Groups["n"].Value) is <=100 and int n?n:null;
    static readonly Regex done=new(@"^(?:(?:render(?:ing)?|export(?:ing)?|upload(?:ing)?|encod(?:e|ing)|conver(?:sion|ting)|install(?:ation|ing)?|update|copy(?:ing)?|transfer|build|backup|scan|compression|extraction|processing|media|file|video) )?(?:is |has |was |successfully )*(?:done|finished|completed?|succeeded|100 ?%)(?: successfully)?[.!]?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>A short label that says the work is over. A sentence with the word in it is not proof.</summary>
    internal static bool Done(string label)=>label.Length<=60 && done.IsMatch(label.Trim());
    // "Rendering… 45%", "Uploading 3 files", "2 minutes left". "Loading dock" and "Running shoes" are none.
    const string Doing="(?:re-?)?(?:render|export|import|upload|download|encod|convert|install|updat|copy|transferr|build|compil|link|back|scann|compress|extract|unzipp|unpack|process|sync(?:hroni[sz])?|load|generat|think|analy[sz]|prepar|sav|calculat|creat|apply|optimi[sz]|search|index|archiv|burn|format|print|train|fetch|writ|work)ing(?: up)?";
    static readonly Regex busy=new("^"+Doing+@"(?: .{1,50})?(?:…|\.\.\.)$|^"+Doing+@"\b.{0,50}?\d{1,3}(?:[.,]\d+)? ?%.{0,20}$|^(?:about |less than )?(?:an?|\d+)(?: (?:hours?|minutes?|mins?|seconds?|secs?|h|m|s))?(?:,? (?:and )?\d+ (?:minutes?|mins?|seconds?|secs?))? (?:left|remaining)$|^(?:(?:time|estimated time) )?(?:left|remaining): .{1,30}$|^please wait\b.{0,30}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        stop=new("^(?:stop|cancel|interrupt) (?:"+Doing+"|streaming|responding|answering|the (?:render|export|upload|build|scan))(?: response)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        share=new(@"^(?:"+Doing+@"\b.{0,50}?|.{0,30}?\b(?:progress|complete[d]?|done|finished):? ?)?(?<![\d.,])(?<n>\d{1,3})(?:[.,]\d+)? ?%(?: (?:complete[d]?|done|finished))?(?: ?[(–-].{0,30})?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Busy(string label,bool button)=>label.Trim() is {Length:>0 and <=80} s && (button?stop:busy).IsMatch(s);
    /// <summary>"Rendering 45%", "45% complete". A bare "45%" can be the battery or the zoom, so it is none.</summary>
    internal static double? Share(string label)=>label.Trim() is {Length:<=80} s && share.Match(s) is {Success:true} m && s.Any(char.IsLetter) && int.Parse(m.Groups["n"].Value) is <=100 and int n?n:null;
    // "File 1 of 3": the bar can be at its end and the work not.
    static readonly Regex part=new(@"\b(?:steps?|parts?|pass(?:es)?|files?|items?|stages?|phases?|jobs?|clips?|videos?|images?|tracks?|scenes?|tasks?|disks?) ?#?(?<n>\d{1,5}) ?(?:of|/) ?(?<m>\d{1,5})\b|(?<![\d/:.])(?<n>\d{1,5}) of (?<m>\d{1,5}) (?:steps|parts|passes|files|items|stages|phases|jobs|clips|videos|images|tracks|scenes|tasks)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool MoreToCome(string label)=>label.Length<=120 && part.Match(label) is {Success:true} m && int.Parse(m.Groups["n"].Value)<int.Parse(m.Groups["m"].Value);
    static readonly Regex own=new(@"^(?:you|me)(?: (?:said|sent|wrote|replied)\b| ?[:,\n])|\b(?:sent by you|message sent|your message)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Only behind a time or a comma. "Which one did you read" is a message.
    static readonly Regex delivered=new(@"(?:\d(?: ?[ap]\.?m\.?)?|,) ?(?:delivered|read|seen|sent)[.]?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool? Own(string row,string who){
        row=row.Trim();
        // "Smith: hello", "Smith , hello" or the name on a line of its own. "Smith, are you there" can be said to them.
        if(who.Length>0 && Regex.IsMatch(row,@"^(?:message from |from )?"+Regex.Escape(who)+@"(?: [\p{L}'’.-]+)?(?: *[:\n]| +,| +(?:said|sent|wrote|replied)\b)",RegexOptions.IgnoreCase))return false;
        return own.IsMatch(row) || delivered.IsMatch(row)?true:null;
    }
    internal static bool Typing(string row)=>Regex.IsMatch(row,@"\b(?:is|are) typing\b|^typing\b",RegexOptions.IgnoreCase);
    // Times and ticks change under a message that is already there.
    internal static string Lasting(string row)=>Regex.Replace(Regex.Replace(row.ToLowerInvariant(),@"\b\d{1,2}[:.]\d\d(?: ?[ap]\.?m\.?)?|\b(?:\d+|an?|one) (?:seconds?|minutes?|mins?|hours?|days?)(?: ago)?|\b(?:just now|now|today|yesterday|delivered|read|seen|sending|sent|edited)\b",""),@"[^\p{L}\p{N}]+"," ").Trim();
}

internal sealed class ReplyWatch(string who){
    string page="";
    bool begun;
    readonly Dictionary<string,int> counts=new(); // The number in the title, for each page it showed.
    SeenRow[]? last;
    int closed;
    internal WatchNews? Look(WindowSight now){
        if(!now.Open)return ++closed<2?null:new(WatchEnd.Closed,"The chat window was closed, so I stopped watching.");
        closed=0;
        string there=WatchTitle.Page(now.Title);int count=WatchTitle.Unread(now.Title);
        if(!begun){begun=true;page=there;counts[there]=count;last=now.Readable?now.Rows?.ToArray():null;return null;}
        bool known=counts.TryGetValue(there,out int unread);
        counts[there]=count;
        // The number in the title can be read whatever the window shows. It doesn't say who wrote.
        // A page that the person has just turned to has a number of its own. One that turns up by itself is news.
        if(count>unread && (known || !now.PersonThere && count>counts[page]))return Someone();
        // Another chat, tab or page. What is in it isn't what was named.
        if(there!=page || !now.Readable || now.Rows is not {Count:>0} rows)return null;
        var old=last;last=rows.ToArray();
        if(old is not {Length:>0})return null;
        // How far did the rows move up? The end of the old list has to fit, but not every row of it: the words
        // of a row can change, by a tick or a correction. The same words can also stand there twice.
        int size=Math.Min(5,old.Length),extra=-1,best=0;
        for(int up=0;up<=last.Length;up++){
            int fit=0;
            for(int i=1;i<=size;i++){int at=last.Length-up-i;if(at>=0 && last[at].Key==old[^i].Key)fit++;}
            if(fit>best)(best,extra)=(fit,up);
        }
        if(best*2<size)return null; // Scrolled far away. This is the new start.
        if(extra<=0)return null;
        var fresh=last[^extra..].Where(r=>r.Own!=true).ToArray();
        if(fresh.Length==0)return null;
        if(fresh.Any(r=>r.Own==false) && who.Length>0)return new(WatchEnd.New,$"{who} answered.");
        // Without a mark, a row that appears while the person is typing there is most likely their own.
        if(fresh.All(r=>r.Own==null) && now.PersonThere)return null;
        return Someone();
    }
    WatchNews Someone()=>new(WatchEnd.New,who.Length>0?$"Something new arrived. I can’t tell whether it is from {who}.":"Something new arrived in the chat.");
}

/// <summary>"When somebody writes": the unread number in the title of every open window. Who wrote can't be told, only where.</summary>
internal sealed record SeenTitle(IntPtr Window,string App,string Title,bool PersonThere=false);
internal sealed class TitlesWatch{
    readonly Dictionary<(IntPtr,string),int> counts=new();
    internal WatchNews? Look(IReadOnlyList<SeenTitle> all){
        WatchNews? news=null;
        foreach(var t in all){
            var at=(t.Window,WatchTitle.Page(t.Title));int now=WatchTitle.Unread(t.Title);
            // A window or a page that was not seen before brings its old number along.
            if(counts.TryGetValue(at,out int was) && now>was && !t.PersonThere)news??=new(WatchEnd.New,$"Something new arrived in {t.App}.");
            counts[at]=now;
        }
        foreach(var gone in counts.Keys.Where(k=>all.All(t=>t.Window!=k.Item1)).ToArray())counts.Remove(gone);
        return news;
    }
}

internal sealed class ProgressWatch(string thing){
    bool barred,began,wordBefore,first=true;
    double? high;
    int full,lost,closed;
    internal bool Began=>began;
    internal WatchNews? Look(WindowSight now){
        if(!now.Open)return ++closed<2?null:new(WatchEnd.Unclear,$"The window with {thing} was closed. I didn’t see it finish.");
        closed=0;
        double? value=(now.Readable?now.Bar:null)??WatchTitle.Percent(now.Title);
        bool word=now.Readable && now.DoneWord || WatchTitle.Done(WatchTitle.Page(now.Title));
        if(first){first=false;wordBefore=word;}
        if(!word)wordBefore=false;
        if(value!=null || now.Readable && (now.Bars>0 || now.Busy)){
            lost=0;barred|=value!=null || now.Bars>0;
            // A bar that stood at its end before anything ran is an old one.
            if(value>=99.95 && !began)return null;
            began=true;
            if(value!=null)high=Math.Max(high??0,value.Value);
            // Three looks, because a bar can rest at its end between two parts of the work.
            // While the window says that more parts follow, the bar proves nothing.
            bool more=now.Readable && now.More || WatchTitle.MoreToCome(now.Title);
            full=value>=99.95 && !more?full+1:0;
            // A word can be about one part, or about something else in the window. The bar itself has to agree.
            return full>=3 || word && !wordBefore && !more && !(value<99.95)?Finished():null;
        }
        if(!began)return word && !wordBefore && !first && now.Readable?Finished():null;
        // The bar is gone. Only words that weren't there before prove how it ended.
        if(word && !wordBefore)return Finished();
        if(!now.Readable)return null;
        // It was at its end and didn't come back for another part.
        if(++lost>=2 && full>0)return Finished();
        if(lost>=3 && !barred)return new(WatchEnd.Unclear,"It no longer shows that it is working, so it has most likely finished. Have a look.");
        return lost<3?null:new(WatchEnd.Unclear,$"I can’t see {thing} any more, and I didn’t see it reach the end. Have a look.");
    }
    WatchNews Finished()=>new(WatchEnd.Done,char.ToUpperInvariant(thing[0])+thing[1..]+" is done.");
}

// --- What Windows has to answer. The real one is in WatchForEyes.cs.
// The window that is watched, and the one bar in it.
internal sealed record WatchPlace(IntPtr Window,uint Process,string App){internal string Bar{get;set;}="";internal string Page{get;set;}="";internal SeenNumber? Number{get;set;}}

/// <summary>What a watch may see. Only numbers, a title and yes or no come back. Words of a message never do.</summary>
internal interface IWatchEyes{
    // Null when the folder can't be read now. Known names are not looked at more closely.
    IReadOnlyList<SeenFile>? Downloads(ISet<string>? known);
    string? Where(string id);
    // A place, or one plain reason why it can't be watched.
    (WatchPlace? Place,WindowSight? First,string Problem) Find(WatchAsk ask,IntPtr front,CancellationToken token);
    WindowSight Look(WatchPlace place,WatchAsk ask,CancellationToken token);
    bool Show(WatchPlace place);
    // The titles of the windows that may be looked at.
    IReadOnlyList<SeenTitle> Titles(CancellationToken token)=>[];
    string DownloadsFolder{get;}
    // The newest picture, video or sound that was written since then in the person's own folders, or null.
    string? Newest(DateTime since,CancellationToken token);
    string? OpenFolder(string folder);
    string? OpenFile(string path);
}
