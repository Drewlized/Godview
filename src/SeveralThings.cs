using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum PartKind{App,Site,Folder,Settings,File,Control,Sound,Windows,Named,Front,Close,Type,Key,Scroll,Browse,Video,Search,Wait,Picture,Pointer,Copy,Quick,Files,Step,Ask,Start}

/// <summary>One part of a longer sentence. Name is the app, site or folder that it opens.</summary>
internal sealed record SentencePart(string Text,PartKind Kind,string Name="")
{
    /// <summary>Afterwards another window is in front.</summary>
    internal bool Opens=>Kind is PartKind.App or PartKind.Site or PartKind.Folder or PartKind.Settings or PartKind.File;
    /// <summary>It acts on whatever window is in front, so that has to be the right one.</summary>
    internal bool NeedsFront=>Kind is PartKind.Front or PartKind.Close or PartKind.Type or PartKind.Key or PartKind.Scroll or PartKind.Browse or PartKind.Video or PartKind.Copy or PartKind.Step or PartKind.Ask;
}

/// <summary>
/// Reads "open Chrome, go to YouTube and make it louder" as separate requests. It only splits a sentence when
/// every part is a request that GODVIEW already knows by itself, without the AI model. If a single word can't be
/// placed, the answer is null and the whole sentence takes the same way as before.
/// </summary>
internal static partial class SeveralThings
{
    internal const int Most=5;
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // "After you did that" only says that the next request comes second. "After you open Word" is a condition.
    const string AfterThat=@"(?:after that|afterwards|after (?:you(?:[’']ve| have)?|you[’']re|that[’']s|that is) (?:did|do|done|finished)(?: (?:that|with that))?|after doing that|(?:once|when) (?:you[’']ve|you have|you[’']re|you are) (?:done|finished)(?: (?:that|with that))?|(?:once|when) (?:that[’']s|that is) (?:done|finished))";
    const string Joins=@"(?:and|then|also|plus|as well as|while you[’']re at it|"+AfterThat+@"|next,|finally|lastly)";
    const string Hesitation=@"(?:u+m+|u+h+|uhm+|er+m*|a+h+|h+m+|mm+)";
    const string Filler=@"(?:"+Hesitation+@"|you know what|you know|okay|ok|so|well|all right|alright|anyway|basically|come on|hey|hi|yo|oh|yeah|now|please|just|kindly|first(?= \w+ .*\b(?:then|second)\b)|right(?= so\b)|look(?! (?:up|for|at)\b)|ugh|hello(?: again| there)?|good (?:morning|evening)|(?:hey |okay |all right |alright )?computer(?=[,\s]+\w))";
    const string Ask=@"(?:(?:could|can|would|will) you be (?:a dear|so kind) and|(?:can|could|would|will) you(?: maybe)?|(?:i (?:was|am) (?:thinking|wondering)(?: if)? )?maybe you c(?:ould|an)|i was (?:thinking|wondering)(?: if)? you could|i (?:also |just |really )?(?:want|need) you to|i(?:[’']d| would) (?:also |really )?like (?:you )?to|i (?:also |just )?(?:want to|wanna)|go ahead and|do me a favou?r and|let[’']s)";
    // Speech often comes without commas, so a new request may also start at its own verb.
    const string Starts=@"(?:open|launch|close|minimi[sz]e|maximi[sz]e|mute|unmute|pause|go to|make it|turn (?:up|down|on|off|it|the)|scroll|take a screen ?shot|type|quit|switch to|bring up|pull up|take me to|show me|show the desktop|(?:hit|press) play|play (?:the|some|my)|search (?:for|google|youtube|the web)|press (?:enter|escape|space|control|ctrl|the)|save (?:it|this)|copy (?:it|this|that)|paste (?:it|this|that)|zoom (?:in|out)|(?:volume|brightness) (?:up|down)|(?:bluetooth|wi-?fi) (?:on|off)|(?:snap|grab) a screen ?shot|set (?:a|the|my)|remind me|skip (?:this|the)|resume the|(?:lower|raise|increase|decrease) the)";
    // A stray remark between requests: "my roommate is asleep", "it's too loud in here", "for my class". Only these forms, and never with a word that could change a request.
    const string Any=@"(?:(?!(?:not|never|no|or|if|when|until|unless|except|instead|should|needs?|has|have|wants?|ask|asking|tell|telling|saying|texting|yelling|shouting|screaming|writing|typing|reading|singing|whispering|told|said|says|call|calls|calling|called|named|only|just|left|right|second|first|other|screen|monitor|display|version|close|closed|search|play|"+Starts+@")\b)[\w’']+)";
    const string Remark=@"(?:my (?:eyes|ears|head|\w*mates?|mom|mum|dad|kids?|baby|wife|husband|boss|brother|sister|parents|dog|friends?|teacher|neighbou?rs?|girlfriend|boyfriend) (?:is|are|hurts?|got|came|walked|fell)(?: "+Any+@"){0,3}|"+
        @"i missed (?:it|that|this|what (?:he|she|they|you|the "+Any+@")(?: "+Any+@"){1,3})|i can(?:[’']t| not|not) (?:hear|see) (?:anything|a thing|it|this)|"+
        @"(?:it|this|that)(?:[’']s| is) (?:(?:way |much |so |really |kinda |a bit |getting )*(?:too |so |really |kinda |getting )?(?:loud|quiet|dark|bright|late|noisy|blinding|annoying)(?: (?:in here|out here|outside|now))?|for (?:my|a|the) "+Any+@"(?: "+Any+@")?)|"+
        @"i(?:[’']m| am) (?:(?:all )?(?:done|finished)(?: (?:working|studying|gaming|for (?:today|the day|now)|with (?:this|that|it|work|school|homework|everything)))?|about to (?:start|begin|stream|record|present|study|work|leave|eat|sleep|game)(?: (?:working|streaming|recording|gaming|studying|playing|class|work))?|(?:so |really )?(?:tired|bored|busy|hungry|back|home|ready|late|leaving|working|studying|streaming|recording|gaming|in a meeting|in class|on a call|going to bed|heading out|heading to bed))|"+
        @"(?:(?:my |the )?(?:class|meeting|stream|lecture|movie|game|show|call) (?:is|[’']s) (?:starting|about to start|over|done|on)|(?:gaming|game|work|movie|study|bed|lunch|break|homework|school|meeting|nap|music|dinner) time|time (?:for|to) (?:work|bed|sleep|study|class|school|lunch|homework|relax|game))(?: now)?)";
    const string Gap=@"[,;.!?…\s]+";
    static readonly Regex separator=new(@"(?:(?:\s*(?:[,;.!?]+|…)\s+|\s+[—–-]+\s+)(?:"+Joins+@"[,\s]+)*|\s+(?:"+Joins+@"[,\s]+)+|(?<=\S)\s+(?=(?:(?:"+Filler+"|like|"+Ask+"|"+Remark+")"+Gap+")*"+Starts+@"\b))",Loose);
    // What may stand in front of a request without being part of it. "Like" is also something to do on a page.
    static readonly Regex lead=new("^(?:(?:"+Joins+"|"+Filler+"|"+Ask+"|"+Remark+"(?="+Gap+"(?:"+Filler+"|"+Joins+"|"+Ask+"|"+Starts+@")\b)|like(?=,|"+Gap+"(?:"+Filler+"|"+Ask+"|"+Starts+@")\b)|to(?= "+Starts+@"\b))"+Gap+@")+(?=\S)",Loose);
    static readonly Regex tail=new(@"(?:[,.…\s]+(?:please|for me|thanks|thank you|as well|too|also|you know|okay|ok|alright|all right|come on|right now|now|real quick|quick|quickly|good night|oh my god|"+Hesitation+"))+$",Loose);
    // The same after a request, with the reason for it: "so i can see", "i don't need them anymore".
    static readonly Regex remark=new(@"^(?<rest>.*?\S)[,.;\s]+(?:"+Remark+@"|so i can (?:see|hear|focus|sleep|think|concentrate|work|study|relax)(?: (?:it|better|this|that))?|(?:because |cause )?i don[’']?t need (?:it|them|that|this|those)(?: (?:anymore|any more|now|right now))?|for (?:my|the) (?:class|meeting|presentation|homework|project|call|stream|essay|report)|for the \w+ (?:guy|team|people|teacher))$",Loose);
    // Between the words of a request. These are taken out only when the request is known without them.
    static readonly Regex pause=new(@"(?<=\b(?:up|down)) like(?= a (?:lot|bit|little)\b)|(?<=\b(?:to|at)) (?:like|about|around) (?=(?:\d|(?:twen|thir|for|fif|six|seven|eigh|nine)ty|ten\b|half\b|max\b))|[,.…\s]+"+Hesitation+@"(?=[,.…\s])[,.…\s]*|[,\s]+please(?=[,\s])[,\s]*|(?<=^(?:open|close|launch|start|go to|make it|turn it|turn the \w+|scroll|mute|pause|minimi[sz]e|maximi[sz]e))[,\s]+(?:like|you know|basically)[,\s]+",Loose);
    static readonly Regex twice=new(@"\b(open|close|launch|start|go to|go|make it|make|turn it|turn the|turn|mute|unmute|pause|minimi[sz]e|maximi[sz]e|scroll|take|show|set|quit|exit|switch to|switch|bring|the|a|an|my|to|it)(?:[,\s]+\1\b)+",Loose);
    // "Up, uh, down" is a correction. Nobody can tell which one counts.
    static readonly Regex either=new(@"\b(?:up|down|left|right|on|off|in|out|louder|quieter|first|second|third|last|next|previous|\d+|(?:twen|thir|for|fif|six|seven|eigh|nine)ty|ten|hundred)[,.…\s]+"+Hesitation+@"[,.…\s]+(?:up|down|left|right|on|off|in|out|louder|quieter|first|second|third|last|next|previous|\d+|\w+ty|one|two|three|four|five|six|seven|eight|nine|ten)\b",Loose);
    static readonly Regex asking=new(@"\b(?:who|what|where|which|how|can|could|does|did|is|are|should)\b",Loose);
    // A condition, a choice, a correction or a negation changes what the other words mean.
    static readonly Regex doubt=new(@"\b(?:not|dont|don.t|do n.t|doesn.t|never|no|nope|without|except|unless|instead|rather|actually|wait|hold on|sorry|i mean|i meant|scratch that|or|if|when|whenever|while|until|till|before|once|every|each|later|tomorrow|tonight|but|only|maybe|why|how|because|same time)\b|\bafter (?!that\b)",Loose);
    // The other hand on the mouse: these belong to the longer jobs.
    static readonly Regex byHand=new(@"\b(?:drag|drop|double[- ]?click|right[- ]?click|draw|paint (?:a|an|the|me|some)|select all the|hold down)\b",Loose);
    static readonly Regex verb=new(@"^(?<verb>fire up|open up|open|launch|start|bring up|pull up|go to|close|quit|exit|minimi[sz]e|maximi[sz]e)\s+\S",Loose);
    // Words that can end a search or a title only by accident.
    static readonly Regex louder=new(@"^(?:make|turn) (?:it|the (?:volume|sound|music|video)) (?:(?:a (?:bit|little)|much) )?(?:louder|quieter|up|down)(?: (?:a (?:bit|little)|to \w+(?: percent|%)?))?$|^turn (?:up|down) the (?:volume|sound)$",Loose);

    // The same after a search. In a song title nobody can tell.
    static readonly Regex afterSearch=new(@"^(?:set|turn) the volume (?:up |down )?to (?:\d+|\w+ty|ten|max)(?: ?%| percent)?$|^mute the (?:sound|volume)$|^dim the screen$|^make it full screen$",Loose);

    /// <summary>A quick look, so that a short request loses no time.</summary>
    internal static bool Maybe(string sentence)=>sentence.Length is >=8 and <=300 && separator.IsMatch(sentence.Trim());
    internal static SentencePart[]? Read(string sentence,Func<string,string?> app)
    {
        sentence=Plainly(sentence);
        if(Parts(sentence,app) is {} parts)return parts;
        // "My boss just walked in, close Steam and open Excel. I have to look busy." The talk around the requests goes, but only
        // when no word in it could say anything about them.
        string text=Regex.Replace(sentence,@"\s+"," ").Trim();
        if(text.Length is <8 or >300 || Typed(text) && !Regex.IsMatch(text,@"\btimer\b",Loose))return null;
        string end="";
        if(startsAt.Match(text) is {Success:true,Index:>0} first && Talk(text[..first.Index],false,app)){
            text=text[first.Index..];
            if(Parts(text,app) is {} later)return later;
        }
        foreach(Match m in talkStarts.Matches(text)){
            end=text[(m.Index+m.Length)..];
            if(m.Index<8 || !Talk(end,true,app))continue;
            if(Parts(text[..m.Index],app) is {} earlier)return Own(earlier[^1])?null:earlier;
        }
        // "Turn on Bluetooth, my headphones are finally charged, and then start Spotify". The same talk between two requests, at most twice.
        for(int round=0;round<2;round++){
            bool cut=false;
            foreach(Match m in talkStarts.Matches(text)){
                if(m.Index<8 || startsAt.Match(text,m.Index+m.Length) is not {Success:true} go)continue;
                string middle=text[(m.Index+m.Length)..go.Index];
                if(!Regex.IsMatch(middle,@"(?:^|[,.;!\s])(?:"+Joins+"|"+Filler+@"|"+Ask+@")[,\s]*$",Loose) && !Regex.IsMatch(middle,@"[,.;!]\s*$") || !Talk(middle,false,app))continue;
                text=text[..m.Index].TrimEnd(' ',',','.','!',';')+" and then "+text[go.Index..];cut=true;
                break;
            }
            if(!cut)break;
            // Words of the person's own, such as a search or a title, may have held the talk.
            if(Parts(text,app) is {} around)return around.Any(Own)?null:around;
        }
        return null;
    }
    static readonly Regex startsAt=new(@"\b(?:"+Ask+"|"+Starts+@"|fire up|google|dim the|put the)\b",Loose);
    static readonly Regex talkStarts=new(@"[,.;!\s]+(?=(?:i|i[’'](?:m|ve|ll|d)|it[’']?s|we|we[’']re|he|she|they|he[’']s|she[’']s|they[’']re|there[’']s|thanks|love|(?:the|my|our|this|that)(?: (?!(?:the|my|our|this|that)\b)[\w’']+){0,3}? (?:[\w]+[’']s|is|are|just|has|have|needs?|hurts?|walked|came|got|keeps?))\b)",Loose);
    // A word that rejects, limits, corrects, times, quotes or names something. With one of these the talk may be a part of the request.
    static readonly Regex tells=new(@"\b(?:not|\w+n[’']?t|cannot|never|no|nope|none|without|or|if|when|whenever|while|until|till|unless|except|instead|rather|actually|wait|sorry|mean|meant|but|only|before|after|once|every|each|both|any|later|soon|tomorrow|tonight|yesterday|today|morning|second|seconds|minutes?|hours?|o[’']clock|"+
        @"said|says?|saying|told|tells?|telling|asks?|asked|asking|goes|heard|hears?|saw|seen|sees?|watch|watched|watching|reads?|reading|wrote|writes?|written|called|calls?|named|titled|tries|try|trying|tried|wants?|wanted|wish|hope|should|must|would|could|might|maybe|supposed|remember|forgot|learn\w*|teach\w*|explain\w*|show\w*|step|steps|way|how|why|what|which|who|where|let|lets|make|makes|made|help|helps|helped|keep|keeps|happens?|happened|"+
        @"kidding|jok\w+|fake|pretend\w*|idea|plan|plans|test|testing|example|poem|story|lyrics?|line|quote|sentence|words?|phrase|command|password|message|messag\w+|text|texts|texted|texting|speak\w*|talk\w*|yell\w*|scream\w*|shout\w*|whisper\w*|sing\w*|chant\w*|repeat\w*|mention\w*|suggest\w*|recommend\w*|think\w*|thought|guess|believe|know|knows|knew|mind|"+
        @"them|us(?:e|es|ed|ing)|has it|have it|need it|love it|like it|it (?:back|there|here|up|on|off)|already|though|although|anyway|because|cause|since|about|again|still|yet|"+
        @"left|right|top|bottom|first|last|next|other|another|same|screens?|monitors?|displays?|windows?|tabs?|apps?|files?|folders?|pages?|versions?|documents?|volume|sound|brightness|bluetooth|wi-?fi|timer|music|songs?|videos?|"+
        @"open\w*|clos\w+|play\w*|paus\w+|mut\w+|sav\w+|delet\w+|send\w*|typ\w+|search\w*|minimi\w+|maximi\w+|scroll\w*|start\w*|stop\w*|turn\w*|quit\w*|launch\w*|copy\w*|paste\w*|undo\w*|shut\w*|restart\w*|\d+)\b",Loose);
    static readonly Regex unfinished=new(@"\b(?:i|you|we|he|she|they|me|us|him|her|them|people|someone|somebody|everyone|guy|to|gonna|wanna|gotta|is|are|was|were|be|been|being|like|by|of|for|with|from|in order|and|then|that|than|the|a|an|my|your|his|our|their|this|at|on|as|about|into|do|does|did|can|will|\w+ly|always|often|sometimes|still|normally|mostly|have|has|had|get|gets|got|because|cause|so that)$",Loose);
    static bool Talk(string words,bool end,Func<string,string?> app)
    {
        string said=words.Trim(' ',',','.','!',';','…');
        if(!end)said=Regex.Replace(said,@"(?:[,.\s]+(?:"+Joins+"|"+Filler+"))+$","",Loose).Trim();
        said=Bare(said);
        string[] all=said.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(all.Length is <2 or >10 || said.Contains('?') || tells.IsMatch(said) || !end && unfinished.IsMatch(said))return false;
        // An app or a site in it is a reason to leave the sentence to the AI model.
        return !all.Any(w=>w.Trim(',','.','!') is {Length:>2} name && (app("open "+name)!=null || Intent.Sites.ContainsKey(name)));
    }
    // "Would you mind opening Spotify and turning the volume down".
    static string Plainly(string sentence)
    {
        if(Regex.Match(sentence,@"\b(?:would|do) you mind (?=(?:please )?[a-z]+ing\b)",Loose) is not {Success:true} mind || Typed(sentence) || Regex.IsMatch(sentence,@"\b(?:search|google|look)",Loose))return sentence;
        return sentence[..mind.Index]+"can you "+Regex.Replace(sentence[(mind.Index+mind.Length)..],@"(?<=^|\b(?:and|then|also|please) )(?<verb>open|clos|turn|mut|paus|minimiz|maximiz|launch|start|scroll|show|play)ing\b",
            m=>m.Groups["verb"].Value+(m.Groups["verb"].Value.ToLowerInvariant() is "clos" or "mut" or "paus" or "minimiz" or "maximiz"?"e":""),Loose);
    }
    static SentencePart[]? Parts(string sentence,Func<string,string?> app)
    {
        string text=SwitchList.Named(sentence.Trim());
        if(text.Length is <8 or >300 || text.Any(char.IsControl) || text.IndexOfAny(['"','“','”'])>=0)return null;
        // Only what stands around the requests is taken off. Words at the end may belong to what is typed.
        for(int i=0;i<3;i++)text=Regex.Replace(Bare(AssistantAddress.Body(text)),@"^(?:first(?: of all| off)?|firstly)[,\s]+(?=\S)","",Loose);
        text=Regex.Replace(text,@"\s+"," ").Trim().TrimEnd('.','!','?',',',' ');
        text=Regex.Replace(text,@"[,\s]+at the end$",m=>Typed(text)?m.Value:"",Loose);
        // "Play the game and mute the world, I think it was called" is one title.
        if(Regex.IsMatch(text,@"\bi think\b|\b(?:is|was|it[’']?s) called\b",Loose))return null;
        if(!separator.IsMatch(text) || byHand.IsMatch(text) || WindowsControl.OnlyAsks(sentence))return null;
        text=SwitchList.Expand(text,words=>Know(words,app)!=null);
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
        if(parts.Count is <2 or >Most || AlreadyOne(text,sentence,parts,app) || OtherWindow(parts) || Unplaced(parts) || OnAnswer(parts))return null;
        return [..parts.Select(p=>TakesRest(p)?p:p with{Text=SwitchList.Said(p.Text)})];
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
            string said=text[pieces[at].Start..pieces[end].End].Trim(),words=Bare(said),front=said[..^words.Length],link=pieces[at].Join+front;
            // "Close Paint my roommate is asleep": the remark goes, when a known request is left.
            if(remark.Match(words) is {Success:true} extra && extra.Groups["rest"].Value is var rest && (Said(rest,rest,know) is {} left?!Own(left):
                before.Count>0 && !verb.IsMatch(rest) && know("open "+tail.Replace(rest,"")) is {Kind:PartKind.App or PartKind.Site or PartKind.Folder}))said=words=rest;
            if(doubt.IsMatch(words) && !Free(words) && !Looks(words))break;
            // "Set a timer for ten minutes and after that open Word" may mean when it rings.
            if(before.Count>0 && Later(link) && Lasts(before[^1].Part))return null;
            // "Open Word, uh, Excel" and "louder, um, quieter" may be corrections. "Open Word, uh, Excel and Paint" is a list.
            bool unsure=!Linked(link) && Regex.IsMatch(text[..pieces[at].Start]+front,@"\b"+Hesitation+@"\W*$",Loose),both=false;
            // "Like the second video" is a button on the page.
            var part=Regex.IsMatch(words,@"^like\s",Loose)?null:Said(said,words,know);
            if(part==null && before.Count>0 && Regex.IsMatch(tail.Replace(words,""),@"^open (?:up )?(?:a new|another) one$",Loose) && Regex.IsMatch(before[^1].Part.Text,@"\btab$",Loose))part=know("open a new tab");
            bool borrowed=part==null;
            if(part==null && Borrowed(said,words,link,before,know,out both) is {} second){
                if(unsure && !(end+1<pieces.Count && Linked(pieces[end+1].Join)))continue;
                part=second;
            }
            if(part==null && before.Count>0 && Leaning(words,before[^1].Part,know) is {} leaning)part=leaning;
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
                // "Type buy milk and then save it". Only this ending, and only when it is the last thing said.
                if(part.Kind==PartKind.Type && Regex.Match(text[pieces[at].Start..],@"^(?<typed>.+?)[,\s]+and then save it$",Loose) is {Success:true} saved && know(Bare(saved.Groups["typed"].Value)) is {Kind:PartKind.Type} typed && know("save it") is {} save)
                    return [..before,new(typed,link,false,false),new(save," and then ",false,false)];
                // What is typed or remembered is the person's own text, up to the end of the sentence.
                return know(Bare(text[pieces[at].Start..])) is {} whole && whole.Kind==part.Kind?[..before,new(whole,link,false,false)]:null;
            }
            // "Search for cats and dogs", "play Salt and Pepper": a title may go on.
            if(OpenEnded(part)){
                // "Play the second video and buy milk" is no title. The last words couldn't be placed.
                if(shorter)return null;
                if(end+1<pieces.Count && !Ends(pieces[end+1].Join,text[pieces[end+1].Start..],words,know))continue;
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
    static bool Free(string words)=>TypeRequest.Read(words)!=null || Desktop.Dictated(words) is {Length:>0} || Wait(words)?.Text=="" || Quick(words)!=null;
    // "Search YouTube for how to tie a tie": in a search these words decide nothing.
    static bool Looks(string words)=>plainSearch.IsMatch(words) && !doubt.IsMatch(Regex.Replace(words,@"\b(?:how|why|when|no|every|each|only|before|while)\b","",Loose));
    static bool TakesRest(SentencePart part)=>part.Kind==PartKind.Type || part is {Kind:PartKind.Wait,Name:"reminder"} or {Kind:PartKind.Quick,Name:"own"};
    static bool OpenEnded(SentencePart part)=>part.Kind==PartKind.Search || part is {Kind:PartKind.Video or PartKind.Quick,Name:"title"};
    static bool Ends(string join,string next,string words,Func<string,SentencePart?> know)
    {
        string rest=Bare(next),link=join+next.Trim()[..^rest.Length];
        // "Turn the brightness up" may be cut in the middle, so every length is tried.
        return separator.Matches(rest).Select(m=>rest[..m.Index]).Append(rest).Where(r=>r.Trim().Length>0).Any(Closes);
        bool Closes(string rest)=>Regex.IsMatch(link,@"\b(?:then|and also|"+AfterThat+@")\b",Loose) || louder.IsMatch(tail.Replace(rest,"")) || plainSearch.IsMatch(words) && afterSearch.IsMatch(tail.Replace(rest,"")) ||
            // "Google the weather in Chicago and turn the brightness up". A search that itself holds a request, or a question, stays unclear.
            plainSearch.IsMatch(words) && Linked(link) && !asking.IsMatch(words) && !inside.IsMatch(plainSearch.Replace(words,"")) && know(tail.Replace(rest,"")) is {} next1 && !Own(next1) ||
            // "Traffic to the airport and open Spotify". The place or the topic holds no request, and what follows is one.
            Linked(link) && !Regex.IsMatch(words,@"\b(?:tweet|post|event)\b",Loose) && Quick(words) is {Name:"title"} && !inside.IsMatch(Regex.Replace(words,@"^\S+ ","")) && know(tail.Replace(rest,"")) is {} next2 && !Own(next2) ||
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
            if(know("open "+item) is not {} thing || !(thing.Kind is PartKind.App or PartKind.Site or PartKind.Folder || thing.Kind==PartKind.Settings && Regex.IsMatch(item,@"\bsettings$",Loose)))return null;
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

    // "Open Chrome and close this window" means the one that is in front now, not Chrome. And after "close Word" nobody
    // knows which window comes forward, so nothing may be typed, pressed or closed there.
    static bool OtherWindow(List<SentencePart> parts)
    {
        bool opened=false,gone=false,tab=false,saved=false;
        // "Search for night light and dark mode": a name alone belongs to the search.
        if(parts.Zip(parts.Skip(1)).Any(p=>OpenEnded(p.First) && SwitchList.OnlyName(p.Second.Text)))return true;
        // Nothing can be done on a locked PC.
        if(parts.SkipLast(1).Any(p=>CommonAction.Read(p.Text)?.Kind==CommonAction.Do.Lock))return true;
        foreach(var part in parts){
            if(opened && part.NeedsFront && !TakesRest(part) && Regex.IsMatch(part.Text,@"\b(?:this|that|these|those)\b",Loose))return true;
            if(gone && (part.Kind is PartKind.Type or PartKind.Key or PartKind.Close or PartKind.Front or PartKind.Copy || part.Kind==PartKind.Browse && !Desktop.NewTabGoal(part.Text)))return true;
            // The tab next to it is in front now.
            if(tab && (part.Kind is PartKind.Type or PartKind.Copy or PartKind.Key || part.Kind is PartKind.Close or PartKind.Front && !Regex.IsMatch(part.Text,@"\btab\b",Loose)))return true;
            if(part.Kind==PartKind.Close && Regex.IsMatch(part.Text,@"\btab\b",Loose))tab=true;
            // The print window waits for the person now, and the bookmark's name is open for changes.
            var common=CommonAction.Read(part.Text)?.Kind;
            if(saved && (part.Kind is PartKind.Type or PartKind.Copy || part.Kind==PartKind.Key && common==null))return true;
            if(common==CommonAction.Do.Bookmark)saved=true;
            if(part.Opens){opened=true;gone=tab=saved=false;}
            // Nobody knows which window an icon on the taskbar brings forward.
            else if(common==CommonAction.Do.Print || part.Kind==PartKind.Named && BarRequest.Read(part.Text)!=null)gone=true;
            else if(part.Kind is PartKind.Named or PartKind.Front or PartKind.Windows or PartKind.Close && Regex.IsMatch(part.Text,@"\b(?:close|quit|exit|shut|minimi[sz]e|desktop)\b",Loose) && !Regex.IsMatch(part.Text,@"\btab\b",Loose))gone=true;
        }
        return false;
    }

    static bool AlreadyOne(string text,string sentence,List<SentencePart> parts,Func<string,string?> app)
    {
        string cmd=text.ToLowerInvariant();
        // "Chrome on the left and Discord on the right" is one arrangement.
        if(Arrangement.Read(text) is {Kind:Arrangement.Do.Put})return true;
        // The page that is meant is not the one in front yet, and only YouTube has a fixed way to search it.
        for(int i=1;i<parts.Count;i++)
            // A search opens in the browser that Windows uses for links, so that one may be opened first.
            if(parts[i].Kind==PartKind.Search && parts[i].Name=="" && parts[i-1] is {Kind:PartKind.Site or PartKind.App or PartKind.Folder or PartKind.File} place &&
                !(place.Kind==PartKind.Site && place.Name=="Google" || place.Kind==PartKind.App && place.Name.Length>0 && place.Name==LinkBrowser()))return true;
        // Two parts of one thing are planned together, with one question.
        // That route reads the sentence as it was said. With fillers in it, it reads nothing, and then these parts are better than none.
        string asSaid=Actions.CommandText(sentence).TrimEnd('.','?','!').ToLowerInvariant();
        // For a switch that GODVIEW can press itself, that route would only open its page.
        if(WindowsPlan.Parse(asSaid,false,Actions.SpokenNumber)!=null && !parts.Any(p=>(SystemJob.Read(p.Text) is {Reads:false} || QuickPc.Read(Actions.CommandText(p.Text))?.Kind=="look")) || WindowsControl.Parse(asSaid,Actions.SpokenNumber)!=null)return true;
        // "Take a screenshot and copy it" is one picture and where it goes.
        if(SystemJob.Read(asSaid) is {Kind:SystemJob.Do.Shot})return true;
        // Two pages follow each other with a pause.
        if(WindowsSettings.Several(asSaid,false)!=null)return true;
        if(DelayRequest.Read(text,DateTimeOffset.Now,TimeZoneInfo.Local).Request?.Kind==DelayKind.Action)return true;
        if(app(text)!=null || Desktop.Destination(cmd)!=null || Desktop.ContinueOnTab(text)!=null || Desktop.TabWork(text) is {Query:not null})return true;
        if(VideoGoal.Read(text,true) is {Mode:"search"} && parts.Count==1)return true;
        return FileRequest.Read(text,false,DateTime.Now)!=null && !parts.Any(p=>p.Kind==PartKind.File);
    }

    /// <summary>The browser that opens links on this PC. Replaced in tests.</summary>
    static Func<string> LinkBrowser=()=>{
        if(!OperatingSystem.IsWindows())return "";
        try{
            using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice");
            return (key?.GetValue("ProgId") as string) switch{"ChromeHTML"=>"Google Chrome","MSEdgeHTM"=>"Microsoft Edge",_=>""};
        }catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException){return "";}
    };
    // Other words for a request that GODVIEW knows. The part then runs with the words that it knows.
    static string Usual(string text)=>Reworded(text,usuals);
    static string Reworded(string text,(Regex,string)[] table)
    {
        foreach(var (said,usual) in table)if(said.IsMatch(text)){text=said.Replace(text,usual);break;}
        return text;
    }
    /// <summary>"Head over to Amazon", "bump the brightness up to full": one request in everyday words, in the words the app knows. Null when nothing changes.</summary>
    internal static string? Everyday(string sentence,Func<string,string?> app)
    {
        // "Do you know what this song is called" is "what's playing". Every word of it is known.
        if(sentence.Length<=120 && QuickFree.Usual(Actions.CommandText(sentence),DateTime.Now) is {} free && Quick(sentence)==null && !(free.StartsWith("turn the volume",StringComparison.Ordinal) && Usual(sentence)!=sentence) &&
            // "Play the song called Yellow" alone names no place to play it. With the place it is a request of its own.
            (Known(sentence,app) is not {} already || already.Kind==PartKind.Video && free.EndsWith(" on YouTube",StringComparison.Ordinal)) &&
            // "Set a timer" gets the answer that says what is missing, and clearing a list asks first.
            (free is "set a timer" or "set an alarm" || ListAsk.Read(free) is {Kind:ListAsk.Do.Clear,Mine:true} || (Known(free,app) ?? Quick(free))!=null))return free;
        if(sentence.Length>90 || Typed(sentence) || sentence.Contains('?') || doubt.IsMatch(sentence))return null;
        string words=Bare(Regex.Replace(sentence,@"\s+"," ").Trim().TrimEnd('.','!',','));
        words=Regex.Replace(words,@"(?:[,\s]+(?:please|thanks|thank you|now|for me|would you|will you))+$","",Loose);
        string usual=Usual(words);if(usual==words)usual=Reworded(words,looser);
        return usual!=words && Known(words,app)==null && Known(usual,app) is {} part && !Own(part)?part.Text:null;
    }
    /// <summary>The wish inside a long, natural sentence, when that is a request the app can do by itself. Null when nothing is won by it.</summary>
    internal static string? Wish(string sentence,Func<string,string?> app)
    {
        if(PlainWish.Of(sentence) is not {} wish || Typed(wish) || Taken(sentence,app))return null;
        return Everyday(wish,app) ?? (Taken(wish,app)?wish:null);
    }
    static bool Taken(string words,Func<string,string?> app)=>Know(words,app)!=null || BrowserCommand.Read(words)!=null || Desktop.WindowGoal(words)!=null || SkillFinder.Find(words,skillApps) is {Mode:SkillMode.Do};
    static readonly string[] skillApps=SkillApps.All.Select(a=>a.Id).ToArray();
    // These may also fit words that the app knows already, so they come last.
    static readonly (Regex,string)[] looser=[
        // Going to a place and bringing an app to the front. The result must still be a site or an installed app.
        // "Switch on the TV" is no place to go.
        (new(@"^(?:(?:head|pop|jump|hop|swap|switch|flip|get|go)(?: (?:back|over|across|on))* (?:to|onto)|(?:jump|hop)(?: back)? on) (?<name>\S.*)$",Loose),"open ${name}"),
        (new(@"^(?:get|have|bring|put|pull) (?:me )?(?<name>\S.*?) (?:back )?(?:up|open|going|running)(?: (?:on the screen|again|for me))?$",Loose),"open ${name}"),
        (new(@"^(?:get|give|find|grab) me (?:the |my )?(?<name>\S+(?: \S+)?)$",Loose),"open ${name}"),
        (new(@"^(?:get rid of|kill|shut) (?:that |the |this |my )?(?<name>(?!(?:that|the|this|my|it|front|other|last|first|next|current|active)\b)\S+(?: \S+)?) window$",Loose),"close ${name}")];
    static readonly (Regex,string)[] usuals=[
        (new(@"^(?:(?:bump|pop|crank|put|turn|make|take|bring|stick|have|get|push|set) )?(?:the |my )?(?:screen )?(?<what>brightness|volume) (?:up |down )?(?:to |at |on )?(?:a|one) hundred(?: percent)?$",Loose),"set the ${what} to 100"),
        (new(@"^(?<go>go|head|get|open) (?:to |over to |on )?(?<name>\w+) dot com$",Loose),"open ${name}"),
        // Brightness and volume, with a number or without one.
        (new(@"^(?:bump|pop|crank|put|turn|make|take|bring|stick|have|get|push|knock|drop) (?:the |my )?(?:screen )?brightness (?:up |down )?(?:to |at |on )?(?<n>max|full|maximum|zero|\d+(?: ?%| percent)?|(?:\w+ty|\w+teen|ten|five|a hundred|one hundred)(?:[- ]\w+)?(?: percent)?)$",Loose),"set the brightness to ${n}"),
        (new(@"^(?:the )?(?:screen )?brightness (?:to |at |on )(?<n>max|full|maximum|zero|\d+(?: ?%| percent)?|(?:\w+ty|\w+teen|ten|five|a hundred|one hundred)(?:[- ]\w+)?(?: percent)?)$",Loose),"set the brightness to ${n}"),
        (new(@"^(?:bump|pop|crank|put|turn|make|take|bring|stick|have|get|push|knock|drop) (?:the |my )?(?:volume|sound) (?:up |down )?(?:to |at |on )?(?<n>max|full|maximum|zero|\d+(?: ?%| percent)?|(?:\w+ty|\w+teen|ten|five|a hundred|one hundred)(?:[- ]\w+)?(?: percent)?)$",Loose),"set the volume to ${n}"),
        (new(@"^(?:the )?(?:volume|sound) (?:at |on )(?<n>max|full|maximum|zero|\d+(?: ?%| percent)?|(?:\w+ty|\w+teen|ten|five|a hundred|one hundred)(?:[- ]\w+)?(?: percent)?)$",Loose),"set the volume to ${n}"),
        (new(@"^(?:turn|bring|take|knock|put) (?:the |my )?(?<what>volume|sound|brightness) (?<how>up|down) (?:a|just a|by a) (?:touch|notch|tad|smidge|hair|little bit|wee bit)$",Loose),"turn the ${what} ${how} a bit"),
        (new(@"^(?:turn|bring|take|knock|put) (?<how>up|down) (?:the |my )?(?<what>volume|sound|brightness) (?:a|just a|by a) (?:touch|notch|tad|smidge|hair|little bit|wee bit)$",Loose),"turn the ${what} ${how} a bit"),
        (new(@"^(?:drop|lower|reduce) (?:the |my )?(?<what>volume|sound|brightness) (?:a|just a|by a) (?:touch|notch|tad|smidge|hair|little bit|wee bit)$",Loose),"turn the ${what} down a bit"),
        (new(@"^(?:crank|pump|bump|jack|whack|bring|knock) (?:up the (?<what>volume|sound|brightness)|the (?<what>volume|sound|brightness) up)$",Loose),"turn the ${what} up"),
        (new(@"^(?:do|run) a (?:quick )?(?:web |google )?search for (?<name>\S.*)$",Loose),"search for ${name}"),
        // Windows has one volume, so the music's is the PC's. The name of an app is something else.
        (new(@"^(?:turn|bring|crank|pump|put) (?:the |my )?(?:music|song)(?: volume| sound)? (?<how>up|down)(?<bit> a (?:bit|little)| a little bit)?$|^(?:turn|bring|crank|pump) (?<how>up|down) (?:the |my )?(?:music|song)(?: volume| sound)?(?<bit> a (?:bit|little)| a little bit)?$",Loose),"turn the volume ${how}${bit}"),
        (new(@"^(?<how>mute|unmute|silence) (?:the |my )?(?:speakers?|head ?phones?|headset)$",Loose),"${how} the sound"),
        (new(@"^(?:carry on with|continue|resume) (?:the |my )?(?:music|song|podcast|video)$",Loose),"hit play"),
        (new(@"^(?:press|hit) play again$",Loose),"hit play"),
        (new(@"^undo the last (?:two|2) (?:things|changes|edits)(?: i did)?$",Loose),"undo that twice"),
        (new(@"^(?:blow up|enlarge|expand|make) (?:this|the) window(?: (?:as )?(?:big|bigger|huge|full size))?$",Loose),"maximize this window"),
        (new(@"^(?:snap|grab|take|get)(?: me)? a (?:quick )?screen ?shot(?: of (?:this|that|it))?$",Loose),"take a screenshot"),
        (new(@"^(?:kill|cut) the (?:sound|volume|audio)$",Loose),"mute the sound"),
        (new(@"^show (?:me )?(?:my )?desktop$",Loose),"show the desktop"),
        (new(@"^play$",Loose),"hit play"),
        (new(@"^(?:fire|boot|load) up (?<name>\S.*)$",Loose),"open ${name}"),
        (new(@"^make the (?:volume|sound|music) (?<how>louder|quieter)$",Loose),"make it ${how}"),
        (new(@"^put the volume (?:on|to|at) (?<how>max|\d+|\w+ty)$",Loose),"set the volume to ${how}"),
        (new(@"^pause (?:it|this|that)$",Loose),"hit pause"),
        (new(@"^(?:get rid of|kill) (?:this|the) tab$",Loose),"close this tab"),
        (new(@"^(?:switch over|go over|hop over|jump over) to (?<name>\S.*)$",Loose),"open ${name}")];

    static readonly Regex folder=new(@"^(?:open(?: up)?|show(?: me)?|go to|bring up|pull up) (?:the |my )?(?<name>downloads|documents|pictures|music|videos)(?: folder)?$",Loose);
    static readonly Regex loudness=new(@"^(?:(?:turn|make|bring|bump|drop|lower|raise|increase|decrease|reduce|crank|keep|cut|put|mute|unmute|silence|quieter|louder|softer|volume|sound|sounds|audio|speakers?|computer|windows|system|pc|laptop|master|everything|all|it|it.s|that|that.s|this|the|my|up|down|off|on|back|a|bit|little|lot|tad|much|more|way|too|loud|quiet|again|just|some|slightly|please|now)(?:[,\s]+|$))+$",Loose);
    static readonly Regex inside=new(@"\b"+Starts+@"\b",Loose);
    static readonly Regex plainSearch=new(@"^(?:google|search google for|search the web for|search youtube for|search for|look up) (?=\S)",Loose);

    /// <summary>What these words do by themselves, or null when only the AI model could tell.</summary>
    internal static SentencePart? Know(string words,Func<string,string?> app)
    {
        string text=words.Trim().TrimEnd('.','!','?',',',' ');
        text=Usual(text);
        var part=Known(text,app);
        // Dark mode is switched by itself now. Its page in Settings no longer opens.
        if(part?.Kind==PartKind.Settings && Quick(text) is {Kind:PartKind.Control} look)return look;
        if((part ?? Quick(text)) is {} sure)return sure;
        if(QuickFree.Usual(Actions.CommandText(text),DateTime.Now) is {} free && (Known(free,app) ?? Quick(free)) is {} same)return same;
        return (Reworded(text,looser) is var usual && usual!=text?Known(usual,app):null);
    }
    static SentencePart? Known(string text,Func<string,string?> app)
    {
        if(text.Length is <4 or >240)return null;
        string q=SpokenSites.Normalize(Desktop.FluentAction(text)),cmd=Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant();
        if(Desktop.AtPointer(cmd))return null;
        SentencePart Is(PartKind kind,string name="")=>new(text,kind,name);
        if(TypeRequest.Read(q)!=null || Desktop.Dictated(q) is {Length:>0})return Is(PartKind.Type);
        if(Wait(q) is {} wait)return wait.Text==""?Is(PartKind.Wait,wait.Kind):null;
        if(Intent.IsDiscussion(q) || q.Contains('?'))return null;
        if(CommonAction.Read(q) is {} common)return Is(common.Kind==CommonAction.Do.Lock?PartKind.Windows:PartKind.Key);
        if(BarRequest.Read(q) is {} bar)return bar.Act is BarRequest.Do.List or BarRequest.Do.Window?null:Is(PartKind.Named);
        if(SystemJob.Read(q) is {Reads:false} job)return job.InList is {} kind?Is(kind):null;
        if(KeyRequest.Read(q) is {Key:not null})return Is(PartKind.Key);
        if(PlayerJob.Read(cmd)!=null)return Is(PartKind.Control);
        if(VolumeRequest.Read(q)!=null)return Is(PartKind.Sound);
        // This one also accepts words that it doesn't know. Here every word has to be placed.
        if(SoundRequest.Resolve(q) is {} sound)return sound.StartsWith("set ",StringComparison.Ordinal) || loudness.IsMatch(cmd)?Is(PartKind.Sound):null;
        if(ScreenJob.Read(q) is {Reads:false} arranged)return arranged.InList is {} among?Is(among):null;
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
        // "Close Command and Conquer". The window rules know such a name only once the list of apps is read.
        if(Regex.Match(cmd,@"^(?:close|quit|exit|minimi[sz]e|maximi[sz]e) (?<name>\S+(?: \S+)? and \S+)$",Loose) is {Success:true} pair && app("open "+pair.Groups["name"].Value)!=null)return Is(PartKind.Named,pair.Groups["name"].Value);
        if(Desktop.CloseGoal(cmd) is {} goal)return Is(goal is "calculator" or "paint" or "notepad" or "file explorer" || goal.StartsWith("settings")?PartKind.Named:PartKind.Close,goal);
        if(Desktop.WindowGoal(q) is {Previous:false,Kind:not "reopen"} || Desktop.DisplayMove(cmd)!=null)return Is(PartKind.Front);
        if(Desktop.ScrollRequest(q)!=null || PlaceWish.Read(q) is {Sure:true})return Is(PartKind.Scroll);
        if(PointerPaceRequest.Read(q,PointerPace.Normal)!=null)return Is(PartKind.Pointer);
        if(Desktop.WantsShot(cmd))return Is(PartKind.Picture);
        if(Desktop.NewTabGoal(q) || Desktop.RelativeTab(q)!=0 || Desktop.TabPosition(cmd)!=0 || Desktop.ZoomGoal(q)!=null || Desktop.ToolbarIntent(q)!=null ||
            Desktop.NavigationGoal(cmd,"")!=null || Desktop.LinkNumber(cmd)!=0)return Is(PartKind.Browse);
        if(plainSearch.IsMatch(cmd))return Is(PartKind.Search,cmd.Contains("youtube")?"YouTube":cmd.Contains("google") || cmd.Contains("the web")?"Google":"");
        if(Desktop.DirectLabel(q) is "full screen" or "exit full screen")return Is(PartKind.Browse);
        if(cmd is "copy this" or "copy that" or "copy it")return Is(PartKind.Copy);
        if(Conversation.Part(cmd))return Is(PartKind.Front);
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
        @"^(?:which|what|where|no|bring|please|click|say|point|focus|select|i (?:need|lost|don.t)|this pc|there.s no|that (?:tab|window|page)|the (?:tab|cursor|page|window|display|active|layout|video list|results?|list)[\w ]* (?:changed|moved|has))\b|\?\s*$",Loose);
    /// <summary>The answer says that this part was not done, or asks something, so the next part must not run.</summary>
    internal static bool Failed(SentencePart part,string answer)
    {
        // A title or a file name may say anything.
        string text=Regex.Replace(answer,"“[^”]*”|\"[^\"]*\"","“”").Trim();
        if(text.Length==0)return true;
        // "This PC has no battery" is the whole answer to a question. What was asked for beside it still runs.
        if(part.Kind==PartKind.Quick && Asked(part.Text))return false;
        // "Close Word" is done when Word was never open.
        if(part.Kind==PartKind.Named && Regex.IsMatch(part.Text,@"\b(?:close|quit|exit|shut)\b",Loose) && Regex.IsMatch(text,@"^[^.]{1,60} isn.t open\.$",Loose))return false;
        // Opening is asked of Windows. A remark about where the window went does not undo it.
        // The answer to a question may say "it won't rain". Only GODVIEW's own "I can't" ends the job.
        if(part.Kind==PartKind.Ask)return Regex.IsMatch(text,@"^(?:stopped\b|i (?:can|could|did)(?: ?n.t| not|not)\b)",Loose);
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
