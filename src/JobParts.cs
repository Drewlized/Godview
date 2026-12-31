using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Takes a job apart: "open YouTube, search for lo-fi and play the first one". <see cref="SeveralThings"/> only splits when every part is known
/// by itself. One unfamiliar part made the whole sentence a single request, and then a quick route did one part of it or searched for all of it.
/// Here an unfamiliar part is a step for the window in front. Each part is still a turn of its own: it is done, the screen is looked at again, and
/// only then the next one starts. The first part that fails or asks ends or holds the job. Pure code: it approves nothing and presses nothing.
/// </summary>
internal static class JobParts
{
    internal const int Most=6;
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Verb=@"(?:open|launch|start|go (?:to|into|back)|head (?:to|over)|switch to|bring up|pull up|visit|find|look (?:up|for|at|in)|search|google|check|play|watch|pause|resume|skip|stop|mute|unmute|turn|switch (?:on|off)|enable|disable|set|change|make|create|move|copy|put|rename|delete|remove|empty|sort|filter|group|select|choose|pick|click|press|tap|add|scroll|zoom|show|hide|close|minimi[sz]e|maximi[sz]e|download|install|update|share|like|follow|subscribe|join|leave|archive|pin|star|save|bookmark|print|buy|order|pay|send|submit|book|take|get|grab|give me|tell me|read|expand|collapse|refresh|reload|connect|disconnect|empty|unzip|zip)";
    static readonly Regex starts=new("^"+Verb+@"\b",Loose);
    static readonly Regex cut=new(@"(?:\s*[,;.!]\s*(?:and\s+)?(?:then,?\s+|after that,?\s+|afterwards,?\s+|next,?\s+|finally,?\s+|also\s+)?|\s+and\s+(?:then\s+|also\s+|after that\s+)?|\s+(?:then|after that|afterwards)\s+)(?:please\s+)?(?="+Verb+@"\b)",Loose);
    // What stays undone. It is no step, and the last sentence says that it was kept.
    static readonly Regex limit=new(@"(?:\s*[,;.]\s*|\s+)(?:(?:and|but|then)\s+)*(?:(?:stop|wait|pause) (?:right )?before (?:you |i )?(?<not>pay\w*|buy\w*|order\w*|send\w*|submit\w*|check(?:ing)? ?out|the (?:payment|checkout)|book\w*|post\w*|confirm\w*)(?: \w+){0,3}|(?:don['’]?t|do not|never) (?:actually )?(?<not>(?:send|submit|post|buy|order|pay|book|check ?out|save|delete|close|play|confirm|share)\b(?: \w+){0,4}))(?: yet)?$",Loose);
    // A condition, a choice, a correction, another time or a repetition. Taking such a sentence apart would change what it means.
    static readonly Regex doubt=new(@"\b(?:unless|until|till|whenever|except|instead|without|not|\w+n['’]t|dont|never|or|either|every|each|all of them|one by one|actually|no wait|i mean|scratch that|before|while|later|tomorrow (?:morning|evening|night)|tonight|once|as soon as|(?<!\b(?:turn|switch) (?:on|off) |\b(?:enable|disable) )repeat|again and again|hold on|sorry|hang on)\b|[,;.]\s*(?:no|nope|wait|yeah|oh)\b|^if\b|[,;]\s*if\b|\b(?:and|then) if\b|(?<!\b(?:tell|show|give|read) me )\bwhen (?!(?:my|the|is|it|does|do|are)\b)",Loose);
    // The person's own text goes on to the end of the sentence, and it may hold any words. Those have routes of their own.
    static readonly Regex own=new(@"(?<!\b(?:the|a|an|my|his|her|their|last|first|second|third|top|next|newest|latest|oldest|new|unread|pinned) )\b(?:write|type|dictate|say|says|saying|remind|reminder|text|message|email|e-mail|reply|answer|comment|post|tweet|draw|paint (?:a|an|me)|sketch|note down|jot|translate|summari[sz]e|call it|work out|calculate) (?!(?:from|on|in|app|and)\b)\S|^(?:tell|ask) (?!me\b)",Loose);
    static readonly Regex asks=new(@"^(?:tell|show|give|read) me (?:what|when|where|who|whose|which|why|how|if|whether|the (?:\w+ )?(?:name|title|price|time|date|score|number|address|size|length|height|age|weather|temperature|answer|biggest|largest|smallest|newest|oldest|cheapest|first|last|total)|about)\b|^(?:check|see|find out) (?:what|when|where|who|which|how|if|whether)\b",Loose);
    static readonly Regex search=new(@"^(?:search(?: (?:it|there))?(?: for| up)|look(?: (?:it|there))?(?: for| up)|google|find) (?:me )?(?<what>\S.*)$",Loose);
    static readonly Regex searching=new(@"^(?:search|google|look (?:up|for)|find)\b",Loose);
    static readonly Regex goes=new(@"^(?:open(?: up)?|launch|start|go to|go into|head (?:over )?to|visit|bring up|pull up|switch to|find|click(?: on)?|select|choose) (?:the |my |a |an )?(?<what>\S.*)$",Loose);
    static readonly Regex opens=new(@"^(?:open(?: up)?|launch|start|go to|head (?:over )?to|visit|bring up|pull up|switch to) (?:the |my )?(?<what>\S.*?)(?: (?:app|website|site|homepage|web ?page))?$",Loose);
    // What can be done with a thing that was just named. "Sort it" and "close it" mean the window, and that is what is in front.
    static readonly Regex about=new(@"^(?<verb>open|play|watch|click|mute|unmute|share|delete|remove|like|follow|leave|archive|pin|star|download|install|update|rename|copy|move|put|add|disable|enable|turn|switch|set|print|send|zip|unzip)\b(?<mid>(?: on| off)?) (?<it>it|them|that|those|that one)\b(?<rest>.*)$",Loose);
    const string Thing=@"(?:files?|folders?|pdfs?|photos?|pictures?|images?|screen ?shots?|videos?|documents?|docs?|spreadsheets?|presentations?|zips?|downloads|desktop|invoices?|receipts?)";
    static readonly Regex files=new(@"\b"+Thing+@"\b",Loose);
    static readonly Regex vague=new(@"^(?:it|that|this|them|those|there|one|(?:the )?(?:first|second|third|fourth|fifth|last|top|next|best|newest|right|other|same)(?: (?:one|two|three|result|video|link|post|page|song|item))?)$",Loose);
    static readonly Regex browser=new(@"^(?:(?:google )?chrome|(?:microsoft )?edge|(?:mozilla )?firefox|brave|opera|vivaldi)$",Loose);
    static readonly string[] sites=["YouTube","Wikipedia"];

    // Other words for the same step. "Go into settings, then apps, then startup": every name after "then" is one more place to go to.
    static readonly Regex goOn=new(@"(?<=^|[,;.] |\b(?:and|then) )(?:go|get|hop|jump|head) (?:on|onto|into|over to|on to) (?=(?:the |my )?[\p{L}\p{N}])",Loose);
    static readonly Regex places=new(@"(?<=\b(?:go to|open|visit) [^,;.]{2,40}?)(?<link>,? (?:and )?then |, (?=[^,]{2,30}, (?:and )?then ))(?:to |into )?(?!(?:"+Verb+@"|it|that|this|them|there|the (?:first|second|third|last|next|top)|put|hit|throw|just|also|please|then|and)\b)(?=(?:the |my )?[\w&'’-]+(?: [\w&'’-]+){0,2}(?:,| and\b| then\b|$))",Loose);
    static readonly Regex modes=new(@"(?<=^|[,;.] |\b(?:and|then) )(?:put|set|have|play) (?:it|this|that|them|the (?:song|track|playlist|album|video)) on (?<mode>repeat|loop|shuffle)\b|(?<=^|[,;.] |\b(?:and|then) )(?:hit|press) (?<mode>repeat|loop|shuffle)$",Loose);
    static readonly Regex putOn=new(@"(?<=^|[,;.] |\b(?:and|then) )(?:put|throw|stick) on (?=(?:the )?(?:first|second|third|fourth|fifth|last|top|next|newest)\b|(?:it|that|one|that one)\b)",Loose);
    static string Usual(string q)
    {
        q=putOn.Replace(modes.Replace(goOn.Replace(q,"go to "),"turn on ${mode}"),"play ");
        // Each name that gets its verb can be the start of the next one.
        for(int n=0;n<Most && places.Match(q) is {Success:true} m;n++)q=q[..m.Index]+", then go to "+q[(m.Index+m.Length)..];
        return q;
    }
    static string Plain(string text)=>Regex.Replace(text.Trim().Replace('’','\''),@"\s+"," ").TrimEnd('.','!',',',' ');

    /// <summary>The parts, or null when the sentence is one request, talk, or something only its own route may take.</summary>
    /// <param name="know">What the words do by themselves (<see cref="SeveralThings.Know"/>), or null.</param>
    /// <param name="now">The time, for words such as "from yesterday".</param>
    internal static Plan? Read(string sentence,Func<string,SentencePart?> know,DateTime now)
    {
        string q=Plain(sentence);
        if(q.Length is <12 or >320 || sentence.Any(char.IsControl) || q.IndexOfAny(['"','“','”'])>=0)return null;
        q=Regex.Replace(q,@"^(?:(?:hey|hi|ok|okay|so|now|well|please|just|also|go ahead and|(?:can|could|would|will) you(?: please)?|i(?:'d| would) like you to|i (?:want|need) you to|i (?:want|wanna)(?: to)?|let's|help me(?: to)?)[,\s]+)+","",Loose);
        q=Regex.Replace(q,@"(?:[,\s]+(?:please|for me|thanks|thank you))+\??$","",Loose).TrimEnd('?',' ');
        string heard=q;q=Usual(q);
        if(!starts.IsMatch(q) || q.Contains('?'))return null;
        string left="";
        if(limit.Match(q) is {Success:true} kept){left=kept.Groups["not"].Value.Trim();q=q[..kept.Index].TrimEnd(',',' ');}
        // "How to pack and move" is one search: what is looked up is how something is done.
        if(doubt.IsMatch(q) || own.IsMatch(q) || Intent.IsDiscussion(Regex.Replace(q,@"(?<=\b(?:search|look up|look for|google|find)\b[^,;]{0,30}?)\bhow (?:to|do|does|can)\b","about",Loose)) || WindowsControl.OnlyAsks(q))return null;
        var said=new List<string>();int from=0;
        foreach(Match m in cut.Matches(q)){
            string part=q[from..m.Index],next=q[(m.Index+m.Length)..];
            if(m.Index<=from || !Closed(part,m.Value,next))continue;
            said.Add(part);from=m.Index+m.Length;
        }
        said.Add(q[from..]);
        said=said.Select(s=>s.Trim(' ',',')).Where(s=>s.Length>0).ToList();
        if(said.Count is <2 or >Most || said.Any(s=>!s.Contains(' ') && !Regex.IsMatch(s,"^(?:refresh|reload|unzip)$",Loose)))return null;
        // "Tell me if it rains tomorrow" asks about tomorrow. "Put them on the desktop tomorrow" is a job for tomorrow.
        if(WholeJob.ForLater(q) && !asks.IsMatch(said[^1]))return null;
        var parts=Join(said,know,now);
        // "Go into the kitchen and get me a drink", "go into display": in these other words only a place that is known counts.
        // "Go to Insert, then Table" is a way through a menu, and that has a route of its own.
        if(heard!=q && parts is [{Kind:PartKind.Start},..] && (!heard.StartsWith("go to ",StringComparison.OrdinalIgnoreCase) && q.StartsWith("go to ",StringComparison.OrdinalIgnoreCase) || parts.Skip(1).All(p=>(p.Kind==PartKind.Step || p.Opens) && Regex.IsMatch(p.Text,"^(?:go to|open) ",Loose))))return null;
        // What is left inside a search and tells to do something is no search word.
        if(heard!=q && said.Any(s=>searching.IsMatch(s) && Regex.IsMatch(s,@", (?:call|read) out\b",Loose)))return null;
        // Several presses in the window in front have a route of their own, which looks for all of them at once.
        // The same thing twice is somebody repeating it.
        if(parts!=null && parts.Zip(parts.Skip(1)).Any(p=>p.First.Text.Equals(p.Second.Text,StringComparison.OrdinalIgnoreCase)))return null;
        if(parts==null || parts.Count==0 || !parts.Any(p=>p.Opens || p.Kind is PartKind.Start or PartKind.Search or PartKind.Files || p is {Kind:PartKind.Quick,Name:"page" or "title"}))return null;
        return Asked.Of(sentence) is Asked.Kind.Told or Asked.Kind.Passed?null:new([..parts],left);
    }
    /// <summary>One part took in what comes after it: "google the weather in Lisbon and click on the forecast" as one search. Then this reader looks at the sentence too.</summary>
    internal static bool Swallows(SentencePart[] parts)=>parts.Any(p=>p.Kind is PartKind.Search or PartKind.File or PartKind.Start or PartKind.Video && Cuts(p.Text));
    static bool Cuts(string text)=>cut.Matches(text) is var links && links.Any(m=>m.Index>0 && Closed(text[..m.Index],m.Value,text[(m.Index+m.Length)..]));
    /// <summary>The steps in order, and what the person wants to keep undone.</summary>
    internal sealed record Plan(SentencePart[] Parts,string Left);

    // "Play Stop and Stare" and "search for drag and drop": one word behind an "and" is mostly a part of the name.
    static bool Closed(string part,string link,string next)
    {
        if(Regex.IsMatch(link,@"[,;.!]|\b(?:then|after that|afterwards|next|finally|also)\b",Loose))return true;
        string rest=cut.Match(next) is {Success:true} m?next[..m.Index]:next;
        // "Play it and make it full screen": no name goes on after "it".
        if(Regex.IsMatch(part,@"^(?:play|watch) (?!(?:it|that|this|them|(?:the )?(?:first|second|third|last|top|next)(?: \w+)?)$)",Loose))return false;
        // "How to pack and move" is one search. It ends where something is done with what was found: "and play the second one".
        if(searching.IsMatch(part) && Regex.IsMatch(part,@"\bhow (?:to|do|does|can)\b",Loose))return Regex.IsMatch(rest,@"^(?:play|watch|open|start|click(?: on)?|pick|choose|select|show me|read(?: me)?) (?:it|that|one|(?:the )?(?:first|second|third|fourth|fifth|last|top|next)(?: (?:one|two|three|result|video|link|post|page|hit|article))?)$|^(?:tell|show|read) me (?:what|how|who|when|where)\b|^(?:sort|scroll) ",Loose);
        // "Search YouTube for open the jar and close it again" is one search.
        if(searching.Match(part) is {Success:true} looks && Regex.IsMatch(part[looks.Length..],@"\b(?:open|close|play|pause|start|stop|turn|mute)\b",Loose))return false;
        return rest.Contains(' ') && !(search.IsMatch(part) && !Regex.IsMatch(rest,@"\b(?:it|them|the|my|me|that|this|by|to|there|on|off|up|down)\b",Loose));
    }

    static List<SentencePart>? Join(List<string> said,Func<string,SentencePart?> know,DateTime now)
    {
        var parts=new List<SentencePart>();
        string thing="",topic="",place="";bool inApp=false,file=false,looked=false,program=false;
        for(int i=0;i<said.Count;i++){
            string words=said[i];
            string? next=i+1<said.Count?said[i+1]:null;
            // ---- Files. "Find the newest PDF in Downloads and put it on the desktop" is one move, and it needs no window at all.
            if(next!=null && Regex.Match(words,@"^(?:find|get|grab|take|look for) (?:me )?(?<what>.+)$",Loose) is {Success:true} found && files.IsMatch(found.Groups["what"].Value) && about.Match(next) is {Success:true} does){
                string merged=Carried(does.Groups["verb"].Value,found.Groups["what"].Value,does.Groups["rest"].Value);
                if(File(merged,now) is {} one){parts.Add(one);thing=Renamed(merged,found.Groups["what"].Value);file=true;i++;continue;}
                // A thing on the PC that no file job fits: another route may know the whole sentence.
                if(place=="")return null;
            }
            bool made=parts.LastOrDefault() is {Kind:PartKind.Files} && Regex.IsMatch(words,@"\b(?:in|into|to|inside) (?:it|there)$|\bin there$",Loose);
            if((file || made) && !made && about.Match(words) is {Success:true} same && thing!="" && Carried(same.Groups["verb"].Value,thing,same.Groups["rest"].Value) is var carried && File(carried,now) is {} again){
                parts.Add(again);thing=Renamed(carried,thing);continue;
            }
            if(place=="" || made)if((File(words,now) ?? (made?File(ByName(words),now):null)) is {} job){
                parts.Add(job);thing=Subject(words);thing=Renamed(words,thing);file=true;continue;
            }
            if(place=="" && !asks.IsMatch(words) && i==0 && files.IsMatch(words) && Regex.IsMatch(words,@"^(?:move|copy|put|rename|delete|find|make|create|zip|unzip)\b",Loose))return null;
            // "Go to my pictures, make a new folder called Beach trip and open it": it belongs into the folder that was just opened.
            if(parts.LastOrDefault() is {Kind:PartKind.Folder,Name:{Length:>0} inside} && Regex.Match(words,@"^(?:make|create|add) (?:a |another )?(?:new )?folder (?:called|named) (?<name>[^,;]{1,60})$",Loose) is {Success:true} fresh &&
                !Regex.IsMatch(words,@"\b(?:in|on|inside) (?:my |the )?\w+$",Loose) && File(words+" in my "+inside.ToLowerInvariant(),now) is {} own1){
                parts.Add(own1);thing="the folder called "+fresh.Groups["name"].Value;
                if(next!=null && Regex.IsMatch(next,@"^(?:open|go (?:in)?to) (?:it|that|that one|the new one|the folder)$",Loose)){parts.Add(new("open "+thing,PartKind.Step));i++;}
                continue;
            }
            // A file for the new folder that no rule can name. Half a job with somebody's files is worse than another route.
            if(made)return null;
            file=false;
            // ---- A question about what is in front by then.
            if(asks.IsMatch(words)){
                if(parts.Count==0)return null;
                string about1=topic!=""?topic:thing;
                // A chat goes on at the bottom. Mail and forums have the newest at the top, so this is only said for a chat program.
                bool chat=Regex.IsMatch(place.Trim(),@"^(?:discord|slack|whatsapp|telegram|signal|(?:microsoft )?teams|messenger|element|zoom)$",Loose) && Regex.IsMatch(words,@"\b(?:last|latest|newest|most recent)\b",Loose) && Regex.IsMatch(words,@"\b(?:messages?|wrote|written|said|says|posted|sent|texted)\b",Loose);
                parts.Add(new((chat?"On this page, where the lowest message is the newest, ":"On this page, ")+Lower(about1==""?words:Regex.Replace(words,@"\b(?:it|that)\b(?= (?:is|was|are|were|has|costs?|takes|opens|closes|starts|ends|lasts|weighs|means|does|will)\b)",about1,Loose)),PartKind.Ask));
                continue;
            }
            // ---- Searching belongs to the site or the program that the job is in, not to Google.
            bool afterSearch=looked;looked=false;
            // "Find the one from the dentist" in a list is that entry, not a search for these words.
            if(place!="" && inApp && Regex.Match(words,@"^(?:find|look for|get) (?:me )?(?<what>the (?:one|e-?mail|mail|message|chat|note|post|entry|file) (?:from|about|with|called|named) .+)$",Loose) is {Success:true} entry){
                thing=entry.Groups["what"].Value;parts.Add(new("open "+thing,PartKind.Step));continue;
            }
            if(search.Match(words) is {Success:true} looks && looks.Groups["what"].Value is var what && !vague.IsMatch(what)){
                looked=true;topic=Regex.Replace(what,@"^(?:a |some |the )?(?:videos?|articles?|pages?|recipes?|information|info|something) (?:about|on|for|of) ","",Loose);thing=what;
                string term=Regex.Replace(what,@"^(?:a |an |some |the )?(?:videos?|clips?|articles?|pages?) (?:about|on|for|of) ","",Loose);
                if(place!="" && Site(place,term) is {} there && know(there) is {} sure){
                    // The search page opens by itself, so the empty page before it is not needed.
                    if(parts.LastOrDefault() is {} empty && Same(empty,place))parts.RemoveAt(parts.Count-1);
                    parts.Add(sure with{Text=there,Name=sure.Name==""?"page":sure.Name});place=place+" ";continue;
                }
                if(inApp){parts.Add(new("search for "+term+" on this page",PartKind.Step));continue;}
                if(Regex.IsMatch(words,"^find",Loose))return null;
                parts.Add(new("search for "+term,PartKind.Search,"Google"));place="Google ";continue;
            }
            // ---- Settings: the page by its name, and then "it" is what the page is about.
            if(place=="Settings" && goes.Match(words) is {Success:true} page && know("open "+page.Groups["what"].Value+" settings") is {Kind:PartKind.Settings} opened){
                if(parts.LastOrDefault() is {Kind:PartKind.Settings})parts.RemoveAt(parts.Count-1);
                parts.Add(opened);thing=page.Groups["what"].Value;continue;
            }
            bool named=false;
            // "Open it" after a search is the thing that was looked for. After anything else it is what is in front.
            // "Play it" after a search of videos is the first one that was found.
            if(afterSearch && place.Trim().Equals("YouTube",StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(words,@"^(?:play|open|watch|click|start) (?:it|that|one|one of them|the video)$",Loose))words="play the first one";
            if(about.Match(words) is {Success:true} it && thing!="" && !vague.IsMatch(thing) && (afterSearch || !Regex.IsMatch(words,"^(?:open|play|watch|click)",Loose))){
                string verb=it.Groups["verb"].Value,rest=it.Groups["rest"].Value;
                // "Turn it up" is the sound, also after a song was named.
                if(!Regex.IsMatch(verb+rest,@"^(?:turn|switch|set) ?(?: (?:up|down|to|back)\b|$)",Loose)){words=verb+it.Groups["mid"].Value+" "+thing+rest;named=true;}
            }
            var part=know(words);
            // "Go to settings" opens what "open settings" does.
            if(part==null && opens.Match(words) is {Success:true} other && know("open "+other.Groups["what"].Value) is {Opens:true} opener)part=opener;
            // "Search" without a place would leave the program, and "it" would be the whole PC.
            // Neither may a song go to YouTube from another player, nor something on a page into GODVIEW's own lists.
            if(part!=null && parts.Count>0 && inApp && (named && !part.Opens && part.Kind is not PartKind.Control || part.Kind is PartKind.Search or PartKind.Quick ||
                part is {Kind:PartKind.Video,Name:"title"} && !place.Trim().Equals("YouTube",StringComparison.OrdinalIgnoreCase)))part=null;
            // "Open my liked songs" in Spotify is no file on this PC, and "the first one" in a folder is no video.
            if(part!=null && program && (part.Kind==PartKind.File && !place.Equals("File Explorer",StringComparison.OrdinalIgnoreCase) || part is {Kind:PartKind.Video,Name:""} && Regex.IsMatch(words,@"\b(?:first|second|third|fourth|fifth|last)\b",Loose)))part=null;
            if(part is {Kind:PartKind.App or PartKind.Site or PartKind.Folder or PartKind.Settings}){
                program=part.Kind!=PartKind.Site && !browser.IsMatch(part.Name);
                place=part.Kind==PartKind.Settings && part.Name=="Settings"?"Settings":part.Kind==PartKind.App && Site(part.Name,"x")!=null && !part.Name.Equals("Steam",StringComparison.OrdinalIgnoreCase)?part.Name:part.Name==""?words:part.Name;
                // A browser alone is no place to search in. "Open Edge and search for pizza" is a search of the web.
                inApp=!browser.IsMatch(part.Name);thing="";topic="";parts.Add(part);continue;
            }
            // "Open the calculator what else" is no name.
            if(part==null && parts.Count==0 && opens.IsMatch(words) && !Name(opens.Match(words).Groups["what"].Value))return null;
            if(part==null && parts.Count==0 && opens.IsMatch(words)){place=opens.Match(words).Groups["what"].Value;inApp=!browser.IsMatch(place);parts.Add(new(words,PartKind.Start));continue;}
            if(goes.Match(words) is {Success:true} went && !vague.IsMatch(went.Groups["what"].Value))thing="the "+went.Groups["what"].Value;
            else if(goes.IsMatch(words))thing="";
            if(part is {Kind:PartKind.Quick,Name:"page"} && parts.Count==0){place=" ";inApp=true;} // "Open my email" is a page to work in.
            // A shop has no button that names the thing and the cart. It is opened first. Paying is never part of this.
            if(part==null && parts.Count>0 && Regex.Match(words,@"^(?:put|add) (?<what>.+?) (?:in|into|to) (?:the |my )?(?<to>cart|basket|bag)$",Loose) is {Success:true} cart){
                if(!vague.IsMatch(cart.Groups["what"].Value) && parts[^1].Kind!=PartKind.Browse)parts.Add(new("open "+cart.Groups["what"].Value,PartKind.Step));
                parts.Add(new("click add to "+cart.Groups["to"].Value.ToLowerInvariant(),PartKind.Step));continue;
            }
            // Two requests without a word between them, or a remark in front of one.
            if(part==null && (!starts.IsMatch(words) || Regex.IsMatch(words,@"^\S+ .*\b(?:open|launch|go to|i['’]m|they|he|she|it['’]s)\b",Loose)))return null;
            parts.Add(part ?? new(words,PartKind.Step));
            // From here "it" is the thing that was opened, and no longer all that was searched for.
            if(part is {Kind:PartKind.Browse or PartKind.Video} && Regex.IsMatch(words,@"\b(?:first|second|third|fourth|fifth|last|top|next)\b",Loose)){topic="";thing="";}
            // The first part has to be able to begin somewhere. The window in front is only meant when nothing was opened.
            if(place=="")place=" ";
        }
        return parts;
    }
    /// <summary>"Open YouTube and search for lo-fi" as the one search that it is, which needs no look for the right box.</summary>
    internal static SentencePart Direct(SentencePart part)=>part.Kind==PartKind.Search && Regex.Match(part.Text,@"^(?:open(?: up)?|go to|launch|start) (?<place>[\w ]+?),? and (?:then )?(?:search|look)(?: for| up) (?<what>.+)$",Loose) is {Success:true} m &&
        Site(m.Groups["place"].Value,m.Groups["what"].Value) is {} there?part with{Text=there}:part;
    static string Bare(string text)=>Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    /// <summary>May the next part go on in this window? A page is in a browser. A press stays in its program. Only what was opened by name may be another one, and then its title says so.</summary>
    /// <param name="stood">This window stood there with this title before the part began, and the part did not begin in it. So the part changed nothing in it, and the person went there.</param>
    internal static bool SamePlace(SentencePart last,bool browser,string program,string before,string title,bool stood=false)
    {
        // A player shows only the song in its title. Then the name of its program says which one it is.
        if(last.Kind is PartKind.Step or PartKind.Start && opens.Match(last.Text) is {Success:true} named && Bare(program) is {Length:>1} runs && Bare(named.Groups["what"].Value) is var called &&
            (runs.Replace(" ","")==called.Replace(" ","") || last.Kind==PartKind.Start && called.Split(' ').Any(w=>w.Length>2 && w==runs)))return true;
        // Two windows of one browser are told apart by this. Only a step that names what the title says may end in a window that was there.
        // The very page that was searched for may have been open already.
        if(stood && !(last.Kind is PartKind.Step or PartKind.Start))
            return browser && last.Text.StartsWith("search ",StringComparison.OrdinalIgnoreCase) && Bare(last.Text).Split(' ').Where(w=>w.Length>2 && w is not ("search" or "for" or "the")).All(w=>(" "+Bare(title)+" ").Contains(" "+w+" "));
        if(!stood && last.Kind==PartKind.Step && program!="" && program==before)return true;
        if(last.Kind is PartKind.Step or PartKind.Start)
            return browser && !stood && last.Kind==PartKind.Start || Regex.Match(last.Text,@"^(?:open(?: up)?|launch|start|run|go to|visit|bring up|pull up|switch to) (?:the |my |a )?(?<what>\S.*)$",Loose) is {Success:true} m &&
                Bare(m.Groups["what"].Value).Split(' ').Where(w=>w.Length>2 && w is not ("app" or "page" or "site" or "website" or "one" or "the" or "from" or "with" or "called" or "first" or "last" or "top")).ToArray() is {Length:>0} words &&
                words.All(w=>(" "+Bare(title)+" ").Contains(" "+w+" "));
        return browser;
    }
    static bool Name(string what)=>what.Count(c=>c==' ')<4 && !Regex.IsMatch(what,@"\b(?:and|then|like|uh|um|what|i|you|go|refresh|scroll|open|close|get|tell|read)\b",Loose);
    static string Lower(string words)=>char.ToLowerInvariant(words[0])+words[1..];
    static bool Same(SentencePart part,string place)=>part.Kind is PartKind.App or PartKind.Site or PartKind.Start && (part.Name.Equals(place,StringComparison.OrdinalIgnoreCase) || part.Text.EndsWith(" "+place,StringComparison.OrdinalIgnoreCase));
    static string? Site(string place,string term)
    {
        string name=place.Trim();
        if(sites.FirstOrDefault(s=>s.Equals(name,StringComparison.OrdinalIgnoreCase)) is {} known)return "search "+known+" for "+term;
        return QuickPage.Searches(name)?"search for "+term+" on "+name:null;
    }
    static SentencePart? File(string words,DateTime now)=>ExplorerRequest.Read(words,FrontApp.Other,now) is {Verb:FileVerb.Create or FileVerb.Move or FileVerb.Copy or FileVerb.Rename or FileVerb.Recycle or FileVerb.Zip}?new(words,PartKind.Files):null;
    // "Put the newest PDF in Downloads on the desktop" can be read as the folder "Downloads" on the desktop. With "move ... to" only one reading is left.
    static string Carried(string verb,string what,string rest)=>
        verb.Equals("put",StringComparison.OrdinalIgnoreCase)?"move "+what+Regex.Replace(rest,"^ (?:in|on|into|onto|inside) "," to ",Loose):verb+" "+what+rest;
    // "Both invoices from my downloads": no kind of file, so it is a word of the names. The place has to be said, or it could be any folder.
    static string ByName(string words)=>Regex.Match(words,@"^(?:move|put|copy) (?<all>(?:all|both)(?: of)? )?(?:(?:the|my) )?(?<name>[\w'’ -]{3,40}?) (?<from>(?:in|from) (?:my |the )?(?:downloads|desktop|documents|pictures|videos|music)(?: folder)?) (?<to>(?:in|into|to|inside) (?:it|there)|in there)$",Loose) is {Success:true} m && !Regex.IsMatch(m.Groups["name"].Value,@"\b(?:one|ones|other|others|stuff|things?|rest|everything|and)\b",Loose)?
        (words.StartsWith("copy",StringComparison.OrdinalIgnoreCase)?"copy ":"move ")+(m.Groups["all"].Value.StartsWith("both",StringComparison.OrdinalIgnoreCase)?"the two files":m.Groups["all"].Success || Regex.IsMatch(m.Groups["name"].Value,"[^s]s$",Loose)?"all files":"the file")+" with "+Regex.Replace(m.Groups["name"].Value,"(?<=[^s])s$","")+" in the name "+m.Groups["from"].Value+" "+m.Groups["to"].Value:words;
    static string Subject(string words)=>Regex.Match(words,@"^\w+ (?<what>.+?) (?:to|into|onto|as|in|on) ",Loose) is {Success:true} m?m.Groups["what"].Value:"";
    static string Renamed(string words,string thing)=>Regex.Match(words,@"^rename .+ (?:to|as) (?<name>.+)$",Loose) is {Success:true} m?"the file called "+m.Groups["name"].Value+(Regex.Match(thing,@" (?:in|from) (?:my |the )?(?:downloads|desktop|documents|pictures|videos|music)(?: folder)?$",Loose) is {Success:true} at?at.Value:""):thing;
}
