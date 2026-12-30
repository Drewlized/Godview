using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum PartKind{App,Site,Folder,Settings,File,Control,Sound,Windows,Named,Front,Close,Type,Key,Scroll,Browse,Video,Search,Wait,Picture,Pointer,Copy}

/// <summary>One part of a longer sentence. Name is the app, site or folder that it opens.</summary>
internal sealed record SentencePart(string Text,PartKind Kind,string Name="")
{
    /// <summary>Afterwards another window is in front.</summary>
    internal bool Opens=>Kind is PartKind.App or PartKind.Site or PartKind.Folder or PartKind.Settings or PartKind.File;
    /// <summary>It acts on whatever window is in front, so that has to be the right one.</summary>
    internal bool NeedsFront=>Kind is PartKind.Front or PartKind.Close or PartKind.Type or PartKind.Key or PartKind.Scroll or PartKind.Browse or PartKind.Video or PartKind.Copy;
}

/// <summary>
/// Reads "open Chrome, go to YouTube and make it louder" as separate requests. It only splits a sentence when
/// every part is a request that GODVIEW already knows by itself, without the AI model. If a single word can't be
/// placed, the answer is null and the whole sentence takes the same way as before.
/// </summary>
internal static class SeveralThings
{
    internal const int Most=5;
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // "After you did that" only says that the next request comes second. "After you open Word" is a condition.
    const string AfterThat=@"(?:after that|afterwards|after (?:you(?:[’']ve| have)?|you[’']re|that[’']s|that is) (?:did|do|done|finished)(?: (?:that|with that))?|after doing that|(?:once|when) (?:you[’']ve|you have|you[’']re|you are) (?:done|finished)(?: (?:that|with that))?|(?:once|when) (?:that[’']s|that is) (?:done|finished))";
    const string Joins=@"(?:and|then|also|plus|as well as|while you[’']re at it|"+AfterThat+@"|next,|finally|lastly)";
    const string Hesitation=@"(?:u+m+|u+h+|uhm+|er+m*|a+h+|h+m+|mm+)";
    const string Filler=@"(?:"+Hesitation+@"|you know|okay|ok|so|well|all right|alright|anyway|basically|come on|hey|oh|yeah|now|please|just|kindly|(?:hey |okay |all right |alright )?computer(?=[,\s]+\w))";
    const string Ask=@"(?:(?:can|could|would|will) you|i (?:also |just |really )?(?:want|need) you to|i(?:[’']d| would) (?:also |really )?like (?:you )?to|i (?:also |just )?(?:want to|wanna)|go ahead and|do me a favor and|let[’']s)";
    // Speech often comes without commas, so a new request may also start at its own verb.
    const string Starts=@"(?:open|launch|close|minimi[sz]e|maximi[sz]e|mute|unmute|pause|go to|make it|turn (?:up|down|on|off|it|the)|scroll|take a screen ?shot|type|quit|switch to|bring up|pull up|take me to|show me|show the desktop|(?:hit|press) play|play (?:the|some|my)|search (?:for|google|youtube|the web)|press (?:enter|escape|space|control|ctrl|the)|save (?:it|this)|copy (?:it|this|that)|paste (?:it|this|that)|zoom (?:in|out)|set (?:a|the|my)|remind me|skip (?:this|the)|resume the|(?:lower|raise|increase|decrease) the)";
    const string Gap=@"[,;.!?…\s]+";
    static readonly Regex separator=new(@"(?:(?:\s*(?:[,;.!?]+|…)\s+|\s+[—–-]+\s+)(?:"+Joins+@"[,\s]+)*|\s+(?:"+Joins+@"[,\s]+)+|(?<=\S)\s+(?=(?:(?:"+Filler+"|like|"+Ask+")"+Gap+")*"+Starts+@"\b))",Loose);
    // What may stand in front of a request without being part of it. "Like" is also something to do on a page.
    static readonly Regex lead=new("^(?:(?:"+Joins+"|"+Filler+"|"+Ask+"|like(?=,|"+Gap+"(?:"+Filler+"|"+Ask+"|"+Starts+@")\b)|to(?= "+Starts+@"\b))"+Gap+@")+(?=\S)",Loose);
    static readonly Regex tail=new(@"(?:[,.…\s]+(?:please|for me|thanks|thank you|as well|too|also|you know|okay|ok|alright|all right|come on|right now|now|real quick|"+Hesitation+"))+$",Loose);
    // Between the words of a request. These are taken out only when the request is known without them.
    static readonly Regex pause=new(@"[,.…\s]+"+Hesitation+@"(?=[,.…\s])[,.…\s]*|[,\s]+please(?=[,\s])[,\s]*|(?<=^(?:open|close|launch|start|go to|make it|turn it|turn the \w+|scroll|mute|pause|minimi[sz]e|maximi[sz]e))[,\s]+(?:like|you know|basically)[,\s]+",Loose);
    static readonly Regex twice=new(@"\b(open|close|launch|start|go to|go|make it|make|turn it|turn the|turn|mute|unmute|pause|minimi[sz]e|maximi[sz]e|scroll|take|show|set|quit|exit|switch to|switch|bring|the|a|an|my|to|it)(?:[,\s]+\1\b)+",Loose);
    // "Up, uh, down" is a correction. Nobody can tell which one counts.
    static readonly Regex either=new(@"\b(?:up|down|left|right|on|off|in|out|louder|quieter|first|second|third|last|next|previous|\d+|(?:twen|thir|for|fif|six|seven|eigh|nine)ty|ten|hundred)[,.…\s]+"+Hesitation+@"[,.…\s]+(?:up|down|left|right|on|off|in|out|louder|quieter|first|second|third|last|next|previous|\d+|\w+ty|one|two|three|four|five|six|seven|eight|nine|ten)\b",Loose);
    static readonly Regex asking=new(@"\b(?:who|what|where|which|how|can|could|does|did|is|are|should)\b",Loose);
    // A condition, a choice, a correction or a negation changes what the other words mean.
    static readonly Regex doubt=new(@"\b(?:not|dont|don.t|do n.t|doesn.t|never|no|nope|without|except|unless|instead|rather|actually|wait|hold on|sorry|i mean|i meant|scratch that|or|if|when|whenever|while|until|till|before|once|every|each|later|tomorrow|tonight|but|only|maybe|why|how|because|same time)\b|\bafter (?!that\b)",Loose);
    // The other hand on the mouse: these belong to the longer jobs.
    static readonly Regex byHand=new(@"\b(?:drag|drop|double[- ]?click|right[- ]?click|draw|paint (?:a|an|the|me|some)|select all the|hold down)\b",Loose);
    static readonly Regex verb=new(@"^(?<verb>open up|open|launch|start|bring up|pull up|go to|close|quit|exit|minimi[sz]e|maximi[sz]e)\s+\S",Loose);
    // Words that can end a search or a title only by accident.
    static readonly Regex louder=new(@"^(?:make|turn) (?:it|the (?:volume|sound|music|video)) (?:(?:a (?:bit|little)|much) )?(?:louder|quieter|up|down)(?: (?:a (?:bit|little)|to \w+(?: percent|%)?))?$|^turn (?:up|down) the (?:volume|sound)$",Loose);

    /// <summary>A quick look, so that a short request loses no time.</summary>
    internal static bool Maybe(string sentence)=>sentence.Length is >=8 and <=300 && separator.IsMatch(sentence.Trim());
    internal static SentencePart[]? Read(string sentence,Func<string,string?> app)
    {
        string text=sentence.Trim();
        if(text.Length is <8 or >300 || text.Any(char.IsControl) || text.IndexOfAny(['"','“','”'])>=0)return null;
        // Only what stands around the requests is taken off. Words at the end may belong to what is typed.
        for(int i=0;i<3;i++)text=Regex.Replace(Bare(AssistantAddress.Body(text)),@"^(?:first(?: of all| off)?|firstly)[,\s]+(?=\S)","",Loose);
        text=Regex.Replace(text,@"\s+"," ").Trim().TrimEnd('.','!','?',',',' ');
        text=Regex.Replace(text,@"[,\s]+at the end$",m=>Typed(text)?m.Value:"",Loose);
        if(!separator.IsMatch(text) || byHand.IsMatch(text) || WindowsControl.OnlyAsks(sentence))return null;
        var pieces=new List<(int Start,int End,string Join)>();
        int from=0;string join="";
        foreach(Match m in separator.Matches(text)){
            if(m.Index>from)pieces.Add((from,m.Index,join));
            from=m.Index+m.Length;join=m.Value;
        }
        if(from<text.Length)pieces.Add((from,text.Length,join));
        if(pieces.Count is <2 or >16)return null;
        // The same words are looked at more than once.
        var known=new Dictionary<string,SentencePart?>(StringComparer.Ordinal);
        SentencePart? Remembered(string words)=>known.TryGetValue(words,out var part)?part:known[words]=Know(words,app);
        var found=Split(text,pieces,0,[],Remembered);
        if(found==null || found.Count<2 || !BothFits(found))return null;
        for(int i=found.Count-1;i>0;i--)
            // "Open Word, open Word" is one request said twice.
            if(found[i].Part.Opens && found[i].Part==found[i-1].Part && !Linked(found[i].Link))found.RemoveAt(i);
        var parts=Together([..found.Select(f=>f.Part)]);
        if(parts.Count is <2 or >Most || AlreadyOne(text,parts,app) || OtherWindow(parts))return null;
        return [..parts];
    }

    // "Open Chrome and close this window" means the one that is in front now, not Chrome. And after "close Word" nobody
    // knows which window comes forward, so nothing may be typed, pressed or closed there.
    static bool OtherWindow(List<SentencePart> parts)
    {
        bool opened=false,gone=false;
        // Nothing can be done on a locked PC.
        if(parts.SkipLast(1).Any(p=>CommonAction.Read(p.Text)?.Kind==CommonAction.Do.Lock))return true;
        foreach(var part in parts){
            if(opened && part.NeedsFront && !TakesRest(part) && Regex.IsMatch(part.Text,@"\b(?:this|that|these|those)\b",Loose))return true;
            if(gone && (part.Kind is PartKind.Type or PartKind.Key or PartKind.Close or PartKind.Front or PartKind.Copy || part.Kind==PartKind.Browse && !Desktop.NewTabGoal(part.Text)))return true;
            if(part.Opens){opened=true;gone=false;}
            // The print window waits for the person now.
            else if(CommonAction.Read(part.Text)?.Kind==CommonAction.Do.Print)gone=true;
            else if(part.Kind is PartKind.Named or PartKind.Front or PartKind.Windows or PartKind.Close && Regex.IsMatch(part.Text,@"\b(?:close|quit|exit|shut|minimi[sz]e|desktop)\b",Loose) && !Regex.IsMatch(part.Text,@"\btab\b",Loose))gone=true;
        }
        return false;
    }

    /// <summary>A part, the words between it and the one before, and whether it uses the verb of the one before.</summary>
    readonly record struct Found(SentencePart Part,string Link,bool Borrowed,bool Both);
    static string Bare(string words)=>lead.Replace(words.Trim(),"");
    static bool Linked(string link)=>Regex.IsMatch(link,@"\b(?:and|then|also|plus|as well as)\b",Loose);
    static bool Later(string link)=>Regex.IsMatch(link,@"\b"+AfterThat+@"\b",Loose);
    static bool Typed(string text)=>Regex.IsMatch(text,@"\b(?:type|write|dictate|insert|remind|reminder)\b",Loose);

    // The shortest known part first. A piece that is not known by itself joins the next one.
    static List<Found>? Split(string text,List<(int Start,int End,string Join)> pieces,int at,List<Found> before,Func<string,SentencePart?> know)
    {
        if(at==pieces.Count)return before;
        if(before.Count>Most+1)return null;
        bool shorter=false;
        for(int end=at;end<pieces.Count;end++){
            string said=text[pieces[at].Start..pieces[end].End].Trim(),words=Bare(said),link=pieces[at].Join+said[..^words.Length];
            if(doubt.IsMatch(words) && !Free(words))break;
            // "Set a timer for ten minutes and after that open Word" may mean when it rings.
            if(before.Count>0 && Later(link) && Lasts(before[^1].Part))return null;
            // "Open Word, uh, Excel" and "louder, um, quieter" may be corrections. "Open Word, uh, Excel and Paint" is a list.
            bool unsure=!Linked(link) && Regex.IsMatch(text[..pieces[at].Start]+said[..^words.Length],@"\b"+Hesitation+@"\W*$",Loose),both=false;
            // "Like the second video" is a button on the page.
            var part=Regex.IsMatch(words,@"^like\s",Loose)?null:Said(said,words,know);
            bool borrowed=part==null;
            if(part==null && Borrowed(said,words,link,before,know,out both) is {} second){
                if(unsure && !(end+1<pieces.Count && Linked(pieces[end+1].Join)))continue;
                part=second;
            }
            if(part==null && Regex.Match(words,@"^(?<verb>[a-z ]+?) both (?!of\b)(?<name>\S.*)$",Loose) is {Success:true} pair && verb.IsMatch(words) &&
                know(pair.Groups["verb"].Value+" "+tail.Replace(pair.Groups["name"].Value,"")) is {Kind:PartKind.App or PartKind.Site or PartKind.Folder or PartKind.Named} one){
                part=one;both=true;borrowed=false;
            }
            // "Open Word first and then Excel". Said of a later part it would change the order.
            if(Regex.Match(words,"^(?<rest>.+?),? first$",Loose) is {Success:true} order && (part==null || !Own(part)) &&
                Said(order.Groups["rest"].Value,order.Groups["rest"].Value,know) is {} start && !Own(start)){
                if(before.Count>0)return null;
                part=start;borrowed=false;
            }
            // "Open Word Excel and Outlook": names without a comma. Every word has to be in one of them.
            if(part==null && Names(words,link,before,know) is {} run){
                if(Split(text,pieces,end+1,[..before,..run],know) is {} listed)return listed;
                continue;
            }
            if(part==null || unsure && before.Count>0 && !part.Opens && part.Kind==before[^1].Part.Kind)continue;
            if(TakesRest(part)){
                // What is typed or remembered is the person's own text, up to the end of the sentence.
                return know(Bare(text[pieces[at].Start..])) is {} whole && whole.Kind==part.Kind?[..before,new(whole,link,false,false)]:null;
            }
            // "Search for cats and dogs", "play Salt and Pepper": a title may go on.
            if(OpenEnded(part)){
                // "Play the second video and buy milk" is no title. The last words couldn't be placed.
                if(shorter)return null;
                if(end+1<pieces.Count && !Ends(pieces[end+1].Join,text[pieces[end+1].Start..],words))continue;
                // Another request inside it may be a part of the title, or not. Then nothing is certain.
                if(before.Count>0 && !asking.IsMatch(words) && Enumerable.Range(at+1,end-at).Any(i=>Linked(pieces[i].Join) &&
                    Enumerable.Range(i,end-i+1).Any(to=>know(Bare(text[pieces[i].Start..pieces[to].End]))!=null)))return null;
            }
            if(Split(text,pieces,end+1,[..before,new(part,link,borrowed,both)],know) is {} found)return found;
            shorter=true;
        }
        return null;
    }
    // The words as they were said come first. Fillers go only when the same request is left without them.
    static SentencePart? Said(string said,string words,Func<string,SentencePart?> know)
    {
        var part=know(said);
        if(words!=said && know(words) is {} bare && (part==null || Same(part,bare)))part=bare;
        else if(words!=said && part!=null)return part;
        if(part!=null && Own(part))return part;
        string end=tail.Replace(words,"");
        Take(end);
        if(part?.Kind!=PartKind.Wait && !either.IsMatch(end))Take(twice.Replace(pause.Replace(end," "),"$1").Trim());
        return part;
        void Take(string shorter)
        {
            if(shorter!=words && know(shorter) is {} neat && !Own(neat) && (part==null || Same(part,neat)))part=neat;
        }
    }
    static bool Same(SentencePart a,SentencePart b)=>a.Kind==b.Kind && a.Name==b.Name;
    /// <summary>Text, a search, a title or a name that the person chose. It stays exactly as it was said.</summary>
    static bool Own(SentencePart part)=>TakesRest(part) || OpenEnded(part) || part.Kind is PartKind.File or PartKind.Wait && Regex.IsMatch(part.Text,@"\b(?:called|named|titled|about|with|containing)\b",Loose);
    static bool Lasts(SentencePart part)=>part.Kind==PartKind.Wait || part.Kind==PartKind.Video && Regex.IsMatch(part.Text,@"^(?:play|watch)\b",Loose);
    static bool Free(string words)=>TypeRequest.Read(words)!=null || Desktop.Dictated(words) is {Length:>0} || Wait(words)?.Text=="";
    static bool TakesRest(SentencePart part)=>part.Kind==PartKind.Type || part.Kind==PartKind.Wait && part.Name=="reminder";
    static bool OpenEnded(SentencePart part)=>part.Kind==PartKind.Search || part.Kind==PartKind.Video && part.Name=="title";
    static bool Ends(string join,string next,string words)
    {
        string rest=Bare(next),link=join+next.Trim()[..^rest.Length];
        if(separator.Match(rest) is {Success:true} more)rest=rest[..more.Index];
        return Regex.IsMatch(link,@"\b(?:then|and also|"+AfterThat+@")\b",Loose) || louder.IsMatch(tail.Replace(rest,"")) ||
            // "And could you ..." turns to the assistant again. After "who" or "how" it may be the search itself.
            Regex.IsMatch(link,@"(?:\b(?:and|also|plus)\b|[,;.!?]).*\b"+Ask+@"(?=\W|$)",Loose) && !asking.IsMatch(words);
    }

    // Two to four names after one verb. Only one way to cut them may fit, or nobody knows which apps were meant.
    static List<Found>? Names(string words,string link,List<Found> before,Func<string,SentencePart?> know)
    {
        string name=tail.Replace(words,"");
        var used=verb.Match(name);bool borrowed=!used.Success;string action;
        if(used.Success){action=used.Groups["verb"].Value;name=name[action.Length..].Trim();}
        else{
            if(before.Count==0 || before[^1].Part is not {Kind:PartKind.App or PartKind.Named} first || Regex.IsMatch(link,@"\b"+Ask+@"(?=\W|$)",Loose))return null;
            used=verb.Match(Actions.CommandText(first.Text));if(!used.Success)return null;
            action=used.Groups["verb"].Value;
        }
        if(action.Equals("go to",StringComparison.OrdinalIgnoreCase))return null;
        string[] all=name.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(all.Length is <2 or >8 || name.Any(c=>!char.IsLetterOrDigit(c) && c!=' '))return null;
        var ways=new List<List<SentencePart>>();
        Cut(0,[]);
        if(ways.Count!=1)return null;
        return [..ways[0].Select((p,i)=>new Found(p,i==0?link:"",borrowed || i>0,false))];
        void Cut(int at,List<SentencePart> got)
        {
            if(at==all.Length){if(got.Count is >=2 and <=4)ways.Add(got);return;}
            if(got.Count==4 || ways.Count>1)return;
            for(int end=at+1;end<=Math.Min(all.Length,at+4);end++)
                if(know("open "+string.Join(' ',all[at..end])) is {Kind:PartKind.App} && know(action+" "+string.Join(' ',all[at..end])) is {Kind:PartKind.App or PartKind.Named} part)Cut(end,[..got,part]);
        }
    }

    // "Open Word and Excel": the second name uses the first verb. It must be something that can be opened here.
    static SentencePart? Borrowed(string said,string words,string link,List<Found> before,Func<string,SentencePart?> know,out bool both)
    {
        both=false;
        if(before.Count==0 || before[^1].Part is not {} first || !(first.Opens || first.Kind==PartKind.Named))return null;
        var used=verb.Match(Actions.CommandText(first.Text));
        if(!used.Success || Regex.IsMatch(link,@"\b"+Ask+@"(?=\W|$)",Loose))return null;
        string action=used.Groups["verb"].Value,name=tail.Replace(words,"");
        // "Just Dance" and "Now TV" are names. "Just Excel" isn't.
        SentencePart? part=null;
        foreach(string item in new[]{said,words,name}.Distinct())
            if(Named(item) is {} shorter && (part==null || Same(part,shorter)))part=shorter;
        if(part!=null)return part;
        // "Like Spotify" is nothing to do with an app, so here it can only be a filler.
        if(first.Kind==PartKind.App && Regex.Match(name,@"^like (?<name>\S.*)$",Loose) is {Success:true} like && Named(like.Groups["name"].Value) is {Kind:PartKind.App} app)return app;
        if(Regex.Match(name,"^(?<name>.+?),? both$",Loose) is {Success:true} pair && Named(pair.Groups["name"].Value) is {} last){both=true;return last;}
        return null;
        SentencePart? Named(string item)
        {
            if(item.Split(' ').Length>5 || verb.IsMatch(item))return null;
            if(know("open "+item) is not {Kind:PartKind.App or PartKind.Site or PartKind.Folder} thing)return null;
            if(first.Kind!=PartKind.Named)return action.Equals("go to",StringComparison.OrdinalIgnoreCase) && thing.Kind==PartKind.App?null:thing;
            return thing.Kind==PartKind.App?know(action+" "+item):null;
        }
    }
    // "Both" goes with exactly two names. With one or three something was misheard.
    static bool BothFits(List<Found> found)
    {
        for(int i=0;i<found.Count;i++){
            if(!found[i].Both)continue;
            int first=found[i].Borrowed?i-1:i;
            if(found[first].Borrowed || first+1>=found.Count || !found[first+1].Borrowed || first+2<found.Count && found[first+2].Borrowed)return false;
        }
        return true;
    }

    // "Go to YouTube" and "search for piano music" is one request that GODVIEW already does as a whole.
    static List<SentencePart> Together(List<SentencePart> parts)
    {
        var result=new List<SentencePart>();
        foreach(var part in parts){
            if(result.Count>0 && part.Kind==PartKind.Search && result[^1] is {Kind:PartKind.Site,Name:"YouTube"} && VideoGoal.Read(result[^1].Text+" and "+part.Text,false)?.Mode=="search")
                result[^1]=new(result[^1].Text+" and "+part.Text,PartKind.Search,"YouTube");
            else result.Add(part);
        }
        return result;
    }

    static bool AlreadyOne(string text,List<SentencePart> parts,Func<string,string?> app)
    {
        string cmd=text.ToLowerInvariant();
        // The page that is meant is not the one in front yet, and only YouTube has a fixed way to search it.
        for(int i=1;i<parts.Count;i++)
            if(parts[i].Kind==PartKind.Search && parts[i].Name=="" && parts[i-1] is {Kind:PartKind.Site or PartKind.App or PartKind.Folder or PartKind.File})return true;
        // Two parts of one thing are planned together, with one question.
        if(WindowsPlan.Parse(cmd,false,Actions.SpokenNumber)!=null || WindowsControl.Parse(cmd,Actions.SpokenNumber)!=null)return true;
        if(DelayRequest.Read(text,DateTimeOffset.Now,TimeZoneInfo.Local).Request?.Kind==DelayKind.Action)return true;
        if(app(text)!=null || Desktop.Destination(cmd)!=null || Desktop.ContinueOnTab(text)!=null || Desktop.TabWork(text) is {Query:not null})return true;
        if(VideoGoal.Read(text,true) is {Mode:"search"} && parts.Count==1)return true;
        return FileRequest.Read(text,false,DateTime.Now)!=null && !parts.Any(p=>p.Kind==PartKind.File);
    }

    static readonly Regex folder=new(@"^(?:open(?: up)?|show(?: me)?|go to|bring up|pull up) (?:the |my )?(?<name>downloads|documents|pictures|music|videos)(?: folder)?$",Loose);
    static readonly Regex loudness=new(@"^(?:(?:turn|make|bring|bump|drop|lower|raise|increase|decrease|reduce|crank|keep|cut|put|mute|unmute|silence|quieter|louder|softer|volume|sound|sounds|audio|speakers?|computer|windows|system|pc|laptop|master|everything|all|it|it.s|that|that.s|this|the|my|up|down|off|on|back|a|bit|little|lot|tad|much|more|way|too|loud|quiet|again|just|some|slightly|please|now)(?:[,\s]+|$))+$",Loose);
    static readonly Regex plainSearch=new(@"^(?:google|search google for|search the web for|search youtube for|search for|look up) \S",Loose);

    /// <summary>What these words do by themselves, or null when only the AI model could tell.</summary>
    internal static SentencePart? Know(string words,Func<string,string?> app)
    {
        string text=words.Trim().TrimEnd('.','!','?',',',' ');
        if(text.Length is <4 or >240)return null;
        string q=SpokenSites.Normalize(Desktop.FluentAction(text)),cmd=Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant();
        if(Desktop.AtPointer(cmd))return null;
        SentencePart Is(PartKind kind,string name="")=>new(text,kind,name);
        if(TypeRequest.Read(q)!=null || Desktop.Dictated(q) is {Length:>0})return Is(PartKind.Type);
        if(Wait(q) is {} wait)return wait.Text==""?Is(PartKind.Wait,wait.Kind):null;
        if(Intent.IsDiscussion(q) || q.Contains('?'))return null;
        if(CommonAction.Read(q) is {} common)return Is(common.Kind==CommonAction.Do.Lock?PartKind.Windows:PartKind.Key);
        if(KeyRequest.Read(q) is {Key:not null})return Is(PartKind.Key);
        if(VolumeRequest.Read(q)!=null)return Is(PartKind.Sound);
        // This one also accepts words that it doesn't know. Here every word has to be placed.
        if(SoundRequest.Resolve(q) is {} sound)return sound.StartsWith("set ",StringComparison.Ordinal) || loudness.IsMatch(cmd)?Is(PartKind.Sound):null;
        if(DesktopRequest.Read(q)!=null)return Is(PartKind.Windows);
        if(folder.Match(cmd) is {Success:true} known)return Is(PartKind.Folder,char.ToUpperInvariant(known.Groups["name"].Value[0])+known.Groups["name"].Value[1..]);
        if(cmd is "open file explorer" or "show file explorer")return Is(PartKind.App,"File Explorer");
        if(cmd is "open settings" or "open the settings" or "open windows settings")return Is(PartKind.Settings,"Settings");
        if(cmd is "open chrome" or "open google chrome")return Is(PartKind.App,"Google Chrome");
        if(Desktop.Destination(cmd) is {} site)return Is(PartKind.Site,site);
        // "Open Word on the left screen" opens it and then moves it there.
        if((app(cmd) ?? app(Desktop.RemoveDisplay(cmd))) is {} name)return Is(PartKind.App,name);
        if(FileRequest.Read(q,false,DateTime.Now) is {Open:true})return Is(PartKind.File);
        if(WindowsSettings.Parse(cmd,false) is {} page)return Is(PartKind.Settings,page.Page.Title);
        // Only a clear on, off, more or less. A plain question gives an answer, not an action.
        if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {Action:not "read"})return Is(PartKind.Control);
        if(Desktop.NamedWindowGoal(q) is {} window)
            return AppWindows.Programs.ContainsKey(window.App) || app("open "+window.App)!=null?Is(PartKind.Named,window.App):null;
        if(Desktop.CloseGoal(cmd) is {} goal)return Is(goal is "calculator" or "paint" or "notepad" or "file explorer" || goal.StartsWith("settings")?PartKind.Named:PartKind.Close,goal);
        if(Desktop.WindowGoal(q) is {Previous:false,Kind:not "reopen"} || Desktop.DisplayMove(cmd)!=null)return Is(PartKind.Front);
        if(Desktop.ScrollRequest(q)!=null)return Is(PartKind.Scroll);
        if(PointerPaceRequest.Read(q,PointerPace.Normal)!=null)return Is(PartKind.Pointer);
        if(Desktop.WantsShot(cmd))return Is(PartKind.Picture);
        if(Desktop.NewTabGoal(q) || Desktop.RelativeTab(q)!=0 || Desktop.TabPosition(cmd)!=0 || Desktop.ZoomGoal(q)!=null || Desktop.ToolbarIntent(q)!=null ||
            Desktop.NavigationGoal(cmd,"")!=null || Desktop.LinkNumber(cmd)!=0)return Is(PartKind.Browse);
        if(plainSearch.IsMatch(cmd))return Is(PartKind.Search,cmd.Contains("youtube")?"YouTube":cmd.Contains("google") || cmd.Contains("the web")?"Google":"");
        if(Desktop.DirectLabel(q) is "full screen" or "exit full screen")return Is(PartKind.Browse);
        if(cmd is "copy this" or "copy that" or "copy it")return Is(PartKind.Copy);
        return VideoGoal.Read(q,true) switch{
            {Mode:"pause" or "resume" or "next" or "previous" or "index"}=>Is(PartKind.Video),
            {Mode:"play",Terms.Length:>0} when Regex.IsMatch(cmd,@"^(?:play|watch) ")=>Is(PartKind.Video,"title"),
            _=>null};
    }
    // Text is empty for a timer or reminder that starts now. An action that waits belongs to the whole sentence.
    static (string Kind,string Text)? Wait(string q)=>DelayRequest.Read(q,DateTimeOffset.Now,TimeZoneInfo.Local) switch{
        ({Kind:DelayKind.Timer},_)=>("timer",""),({Kind:DelayKind.Reminder},_)=>("reminder",""),({} other,_)=>("action",other.Text),_=>null};

    // ---- What was done ----

    static readonly Regex failed=new(@"\b(?:could ?n.t|could not|can.t|cannot|did ?n.t|did not|does ?n.t|was ?n.t|is ?n.t|are ?n.t|won.t|has ?n.t|has not|wants to know|unable|no longer|declined|failed|unavailable|disabled|not available|not found|not in front|too long|try again|nothing|(?:left|leave) (?:it|the|that|them|those|everything)|may be waiting|may not|kept another|stopped|paused before|is still|is empty|moved to something)\b|"+
        @"^(?:which|what|where|no|bring|please|click|say|point|focus|select|i (?:need|lost|don.t)|this pc|there.s no|that (?:tab|window|page)|the (?:tab|cursor|page|window|display|active|layout)[\w ]* (?:changed|moved|has))\b|\?\s*$",Loose);
    /// <summary>The answer says that this part was not done, or asks something, so the next part must not run.</summary>
    internal static bool Failed(SentencePart part,string answer)
    {
        // A title or a file name may say anything.
        string text=Regex.Replace(answer,"“[^”]*”|\"[^\"]*\"","“”").Trim();
        if(text.Length==0)return true;
        // "Close Word" is done when Word was never open.
        if(part.Kind==PartKind.Named && Regex.IsMatch(part.Text,@"\b(?:close|quit|exit|shut)\b",Loose) && Regex.IsMatch(text,@"^[^.]{1,60} isn.t open\.$",Loose))return false;
        // Opening is asked of Windows. A remark about where the window went does not undo it.
        if(part.Opens && Regex.IsMatch(text,@"^(?:opening|opened|brought|showing)\b",Loose))return false;
        if(part.Kind is PartKind.Wait or PartKind.Windows)return !Regex.IsMatch(text,@"^(?:i.ll (?:ring|remind)|timer set|“” timer set|here.s the desktop|i brought)\b",Loose) && failed.IsMatch(text);
        return failed.IsMatch(text);
    }
    internal static string List(IEnumerable<string> items)
    {
        var all=items.Select(i=>"“"+i.Trim().TrimEnd('.','!','?',',')+"”").ToArray();
        return all.Length<2?string.Concat(all):string.Join(", ",all[..^1])+" and "+all[^1];
    }
}
