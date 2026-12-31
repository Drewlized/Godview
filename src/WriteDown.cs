using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Where the words come from: code works them out, the AI model writes them, or a search page holds them.</summary>
internal enum WriteFrom{Sum,Made,Look}
/// <summary>Note is a new Notepad window, Word a new document, Here the place of the cursor.</summary>
internal enum WriteTo{Note,Word,Here}

/// <summary>
/// "Work out 18 percent of 64 and write it in Notepad": something is made first, and then it is written down. This takes the sentence apart
/// into what is wanted and where it goes. Anything that is not both stays with the other routes. Pure code: it writes nothing.
/// </summary>
internal sealed record WriteDown(WriteFrom From,string Ask,WriteTo To,string Shape="")
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal static readonly bool On=Environment.GetEnvironmentVariable("ORBIT_WRITE_DOWN")!="0";
    static bool Is(string s,string pattern)=>Regex.IsMatch(s,pattern,Loose);

    const string Polite=@"^(?:(?:hey|hi|so|ok|okay|well|now|right|um|uh|please|just|also|quickly|god ?view|orbit|go ahead and|do me a favor and|(?:can|could|would|will) you(?: please| just| quickly)?|i(?:'d| would) like you to|i (?:want|need) you to|let's|help me(?: to)?)[,\s]+)+";
    const string Fresh=@"(?:(?:new|blank|empty|fresh|separate|another|quick|little|small|simple|plain|clean) )*";
    // The programs that something new can be started in. Everything else with a name keeps its own route.
    const string NoteWord=@"(?:(?:microsoft |windows )?note ?pad(?: (?:document|file|window|note|page|tab))?|(?:sticky|post-?it|text) notes?|notes?(?: app)?|text (?:file|document))",
        DocWord=@"(?:(?:microsoft |ms )?word(?: (?:document|doc|file|page))?|(?:libre ?office )?writer(?: (?:document|doc))?|documents?|docs?)";
    static readonly Regex place=new(@"\b(?:in|into|on|onto|to|as|inside|using|with)(?: (?<mine>the|this|that|my|a|an))? (?<fresh>"+Fresh+@")(?:(?<note>"+NoteWord+@")|(?<doc>"+DocWord+@"))(?<open>(?:,? (?:that(?:'s| is)|i have|i've got|which is))?(?: currently| already)? (?:open|in front)(?: right now)?)?(?= *(?:$|[,.;!?]|(?:and|then|please|for me|one|as an?|with|so)\b)|(?<=^.{0,40}) (?:write|draft|make|create|list|type|put|give|come|compose)\b)",Loose);
    static readonly Regex here=new(@"\b(?:right )?here$|\b(?:at|where) (?:the|my) cursor(?: is)?$",Loose);
    // A place of its own that this can't make: these sentences are not taken.
    static readonly Regex elsewhere=new(@"\b(?:in|into|on|onto|to|with|using) (?:(?:a|an|the|my|this) )?(?:"+Fresh+@")(?:google (?:docs?|sheets?|keep|slides?)|excel|spreadsheet|sheet|outlook|gmail|one ?note|notion|discord|slack|teams|whatsapp|power ?point|slides?|presentation|calendar|e-?mail|(?:shopping|grocery|to-?do|packing|wish) list|list|folder|desktop|clipboard|chat|cell|(?:comment|search|text) (?:box|field|bar)|form)\b|\b(?:called|named|titled)\b|\bnotepad ?\+\+",Loose);

    const string Puts=@"(?:write|put|jot|note|type|stick|save|store|add|enter|insert|record|pop|drop|place|list|throw|stuff|leave|keep|get|paste|copy|make (?:me )?a (?:quick |short |little )?note of|take (?:a )?note of|give (?:it|them|that) to me)";
    const string Thing=@"(?:it|that|this|them|those|these|the (?:\w+ ){0,2}?(?:results?|answers?|totals?|numbers?|figures?|sums?|amounts?|lists?|times?|dates?|texts?|names?|ideas?|info(?:rmation)?|facts?|things?|outcome|value|difference|share|height|size|hours|summary|steps|poem|letter|story|recipe)|the (?:[\w'-]+ ){0,3}?[\w'-]+|(?:what|how much|how many|how long|how far|when|where|who|which) [^,.;]{2,60}?|what(?:ever)? you (?:find|get|come up with)(?: out)?|everything|all of (?:it|them|that)|both|(?:my|your) answer|down)";
    // The second half: "…, and write it down". What stands behind it says how it should look.
    static readonly Regex writes=new(@"^(?<ask>.+?)(?:\s*[,;.!?]\s*(?:(?:and|then|also) )*|\s+(?:and|then)\s+(?:(?:then|also|please|just|after that) )*)(?:please )?(?<verb>"+Puts+@")(?<down> down)?(?<thing> "+Thing+@")?(?: (?:all )?(?<down>down|up|out))?(?: for me| please)?(?:,? (?<shape>"+Shaping+@"))?$",Loose);
    const string Shaping=@"(?:(?:as|in) (?:a |an )?(?:(?:short|bulleted|bullet|numbered|simple|nice|neat|tidy|clean) )*(?:lists?|bullets?|bullet points?|sentences?|paragraphs?|one (?:line|sentence))|(?:with )?(?:one|each)(?: \w+)? (?:per|on (?:each|its own|a separate|a new|every)|a) (?:line|row)|one below the other|(?:each )?on (?:separate|their own|its own|a new) lines?|line by line|in alphabetical order|numbered)";
    static readonly Regex shaped=new(@"[, ]+(?<shape>"+Shaping+")$",Loose);
    // The first half in other order: "write down how tall Everest is", "make a note of 12 times 8".
    static readonly Regex leads=new(@"^(?:(?:write|jot|note|put|type|take|get)(?: me)?(?: down)?|make (?:me )?a (?:quick |short |little )?note (?:of|with|about|saying)|take (?:a )?note of|put down)(?: for me)? (?!(?:up|out) )(?<ask>.+)$",Loose);
    static readonly Regex starts=new(@"^(?:open|start|launch|bring up|pull up|fire up|make|create|get|go to|switch to)(?: up)?(?: me)?(?: (?:a|an|the|my))? (?<fresh>"+Fresh+@")(?:(?<note>"+NoteWord+")|(?<doc>"+DocWord+@"))(?:\s*[,;.]\s*(?:(?:and|then) )*| (?:and|then) (?:then )?)(?:in (?:it|there),? )?(?<rest>.+)$",Loose);

    static readonly Regex uses=new(@"^(?:use|using|with) (?:the |my |a |an )?(?:(?<note>"+NoteWord+")|(?<doc>"+DocWord+@")),?(?: (?:to|and)(?: then)?)? (?<rest>.+)$",Loose);
    const string Text=@"(?:lists?|letters?|notes?|poems?|haikus?|limericks?|rhymes?|song|lyrics|story|stories|tales?|essays?|paragraphs?|speech(?:es)?|toasts?|recipes?|menus?|plans?|itinerar(?:y|ies)|schedules?|timetables?|agendas?|outlines?|checklists?|to-?dos?|invitations?|invites?|messages?|e-?mails?|texts?|cards?|wishes|greetings?|descriptions?|introductions?|intros?|bios?|biograph(?:y|ies)|summar(?:y|ies)|explanations?|instructions|steps|tips|reasons?|ideas?|suggestions?|names?|titles?|slogans?|headlines?|captions?|jokes?|riddles?|puns?|quotes?|questions?|facts?|examples?|excuses?|topics?|themes?|gifts?|games?|activit(?:y|ies)|exercises?|workouts?|routines?|rules|goals|resolutions|pros and cons|ways|things|words|sentences?|synonyms|review|reports?|articles?|announcements?|notices?|apolog(?:y|ies)|thank[- ]yous?|goodbyes?|cover letter|resume|complaints?|requests?|scripts?|dialogues?|scenes?|definitions?|flash ?cards|quiz(?:zes)?|vocabulary|meals?|snacks?|dinners?|breakfasts?|lunches|dishes|supplies|ingredients)";
    static readonly Regex makes=new(@"^(?:write|draft|compose|make|create|put together|come up with|think (?:of|up)|give me|list|brainstorm|prepare|plan|suggest|invent|generate|build|name|do|design|i need|i want|i'd like|get(?= (?:me|us)\b)|have|outline|sketch out|figure out|tell me|jot down|type(?: up| out)?|explain|describe)(?: down| out| up)?(?: me| us)? (?<what>.+)$",Loose);
    static readonly Regex fresh=new(@"^(?:(?:a|an|some|me|us|the|two|three|four|five|six|seven|eight|nine|ten|twelve|fifteen|twenty|\d{1,2}|a few|a couple(?: of)?|several|my|our|good) )(?:(?!(?:from|in|on|that|which|to|for|about|of|with)\b)[\w'’-]+[, ]+){0,5}?"+Text+@"\b",Loose);
    // "A cover letter for a barista job" is something to make. "A dog is barking" and "the meeting is at five" are the person's own words.
    static readonly Regex thing=new(@"^(?:(?:an?|some|\d{1,2}|two|three|four|five|six|seven|eight|nine|ten|a few|several) |the (?=[\w-]+ (?:times )?tables?\b|alphabet|lyrics|words to))(?!.*[:""“])(?!(?:(?!\b(?:about|for|that|who|which|where|why|how|with|to)\b).)*\b(?:is|are|was|were|will|can|has|have|had|i|you|we|he|she|they|don't|need|needs|at \d|by \d)\b)",Loose);
    // A window, or a part of a document. These have routes of their own.
    static readonly Regex part=new(@"^(?:(?:an?|some|the|one|two|three|\d{1,2}|another) )?(?:(?:new|blank|empty|bigger|smaller|different|other|fresh) )*(?:more|help|cop(?:y|ies)|pages?|tabs?|windows?|documents?|docs?|files?|notes?|tables?|pictures?|images?|charts?|headings?|headers?|footers?|fonts?|comments?|repl(?:y|ies)|answers?|lines?|links?|spaces?|columns?|rows?|bullets?|page breaks?|words?|numbers?|letters?(?= (?:bigger|smaller|bold)))(?: (?:in|on|here|there|of (?:this|that|it)|please)\b.*)?$",Loose);
    static readonly Regex looks=new(@"^(?:(?:look|search|check|see|find|google|go)(?: (?:it|this))? ?(?:up|out|for|online(?: for)?|on(?:line| the (?:web|internet))|the (?:web|internet)(?: for)?|(?:on )?google(?: for)?)?|find me|get me|get(?= the\b)|fetch(?: me)?|tell me|research)\s+(?:and see |and find out )?(?<what>.+)$",Loose);
    static readonly Regex asks=new(@"^(?:what|when|where|who|whose|which|how|is|are|does|do|did|was|were|can)(?:'s|'re)?\b",Loose);
    static readonly Regex sums=new(@"(?:^|[,.;?!] (?:(?:and|so|then|now|please) )*)(?:work out|calculate|compute|figure out|count(?: up)?|add(?: up| together)?|subtract|multiply|divide|split|convert|take|halve|double|total(?: up)?|sum(?: up)?|do the math (?:on|for)|(?:what(?:'s| is| are|'re)?|how (?:much|many))\b)",Loose);
    static readonly Regex number=new(@"\d|\b(?:two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|\w+teen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred|thousand|half|third|quarter|percent|dozen)\b",Loose);
    // Only the person, or a program of theirs, knows this. A web page would tell about somebody else.
    static readonly Regex personal=new(@"\b(?:my|mine|our|ours|his|her|their)\b(?! (?:local|nearest)\b)|\b(?:i|we|he|she|they) (?:have|had|need|wrote|said|sent|got|am|are|was|were|did|do)\b|\b(?:this|that|the current|the open) (?:page|site|article|video|e-?mail|message|window|screen|document|file|picture|photo)\b|\bon (?:my|the|this) (?:screen|page)\b",Loose);
    static readonly Regex vague=new(@"^(?:(?:the |my )?(?:it|this|that|these|those|them|everything|something|anything|stuff|things?|one|ones|answer|result|rest|same))$",Loose);

    /// <summary>Null when the sentence does not ask for something new that is then written down.</summary>
    internal static WriteDown? Read(string sentence)
    {
        if(sentence.Length is <12 or >500 || sentence.Any(char.IsControl) || WholeJob.ForLater(sentence))return null;
        string q=Regex.Replace(sentence.Trim().Replace('’','\'').Replace('‘','\''),@"\s+"," ").TrimEnd('.','!','?',' ');
        q=Regex.Replace(q,Polite,"",Loose);
        q=Regex.Replace(q,@"(?:[,\s]+(?:please|for me|thanks|thank you|will you|would you|if you can|real quick))+$","",Loose);
        // "But don't save it" is what happens anyway. Any other limit is for the routes that know how to keep it.
        q=Regex.Replace(q,@"[,;]? (?:but |and )?(?:don't|do not) (?:save|close|send|print) (?:it|that|anything)(?: yet)?$","",Loose);
        if(elsewhere.IsMatch(q) || Is(q,@"\b(?:don't|do not|never|unless|instead of|every (?:day|time|week|hour|morning)|whenever)\b"))return null;
        // A story about work that somebody did.
        if(DrewOrbit.Asked.Of(sentence)==DrewOrbit.Asked.Kind.Told)return null;
        WriteTo? to=null;string shape="";bool inDoc=false,fresh1=false,textOnly=false;
        if(starts.Match(q) is {Success:true} opened){
            to=opened.Groups["doc"].Success?WriteTo.Word:WriteTo.Note;q=opened.Groups["rest"].Value;
        }
        else if(uses.Match(q) is {Success:true} by){to=by.Groups["doc"].Success?WriteTo.Word:WriteTo.Note;q=by.Groups["rest"].Value;}
        // "Put a list of rhymes for note in Word": the last place is the one that is meant, and it stands at an end of a part.
        var spots=place.Matches(q);
        if(spots.Count>0){
            var m=spots[^1];
            var at=Place(m);
            if(at==null || to!=null && at!=to && at!=WriteTo.Here)return null;
            string rest=q[(m.Index+m.Length)..].Trim(' ',',','.');
            // "Find out when the meeting is in the note and write it down": the note is where to look.
            if(at==WriteTo.Here && m.Index>0 && Is(rest,"^(?:and|then)\\b"))return null;
            inDoc=at==WriteTo.Here;fresh1=m.Groups["fresh"].Value!="" || Is(m.Groups["mine"].Value,"^an?$");
            to??=at;
            q=(q[..m.Index].TrimEnd(' ',',')+(rest=="" || m.Index==0?rest:Is(rest,"^(?:and|then)\\b")?" "+rest:", "+rest)).Trim();
        }
        else if(here.Match(q) is {Success:true} cursor){if(to!=null)return null;to=WriteTo.Here;q=q[..cursor.Index].Trim(' ',',');}
        q=Regex.Replace(q,@"(?:[,\s]+(?:please|for me))+$","",Loose);
        if(shaped.Match(q) is {Success:true} form && !Is(q[..form.Index],"^(?:write|put|make|create)$")){shape=form.Groups["shape"].Value;q=q[..form.Index];}
        string ask="";
        if(writes.Match(q) is {Success:true} two && (two.Groups["thing"].Success || two.Groups["down"].Success)){
            // Without a place, only words that mean writing do: "find it and get it" writes nothing.
            if(to==null && !Is(two.Groups["verb"].Value,"^(?:write|jot|note|make|take|type)"))return null;
            to??=WriteTo.Note;ask=two.Groups["ask"].Value;
            if(two.Groups["shape"].Success)shape=two.Groups["shape"].Value;
            string thing=two.Groups["thing"].Value.Trim();
            // "Split 245 between four people and note what each one pays": the second half says what the number means.
            if(Is(thing,@"^(?:what|how|when|where|who|which)\b") && !Is(thing,@"^what(?:ever)? you\b"))shape=(shape+" (wanted: "+thing+")").Trim();
        }
        // "Get the date in the document" only asks. "Type the date in the document" writes.
        else if(to==WriteTo.Here && Is(q,"^(?:get|take) ") && !Is(q,"^take .*note of\\b"))return null;
        else if(to!=null && leads.Match(q) is {Success:true} first && !New(first.Groups["ask"].Value))ask=first.Groups["ask"].Value;
        else if(leads.Match(q) is {Success:true} down && Is(q,@"^(?:write|jot|note|put)(?: me)? down\b|^(?:make|take)\b.* note of\b") && (New(down.Groups["ask"].Value) && fresh.IsMatch(down.Groups["ask"].Value) || asks.IsMatch(down.Groups["ask"].Value) || sums.IsMatch(down.Groups["ask"].Value))){ask=down.Groups["ask"].Value;if(fresh.IsMatch(ask))ask="write "+ask;to=WriteTo.Note;}
        // One half alone needs a word for writing: "tell me who is mentioned in the document" and "get the date in the document" only ask.
        // "Give me ten facts in a new document" names a new one, so there it is as clear.
        else if(to!=null && Regex.Replace(q,Polite,"",Loose) is var whole && (Is(whole,"^"+Writing+"\\b") || fresh1 && Is(whole,"^(?:give me|i need|i want|i'd like|suggest|think of|get me) ")) && makes.IsMatch(whole)){ask=q;textOnly=true;}
        else return null;
        ask=Regex.Replace(ask.Trim(' ',',','.',';'),Polite,"",Loose);
        ask=Regex.Replace(ask,@"^(?:the (?:answer|result|solution) (?:to|of|for) )","",Loose);
        if(ask.Length<4 || ask.Length>300 || vague.IsMatch(ask) || Several(ask))return null;
        if(Source(ask) is not {} from)return null;
        if(textOnly && from!=WriteFrom.Made)return null;
        // "Write down who is mentioned in the document": the place belongs to the question.
        if(from==WriteFrom.Look && inDoc && !Is(q,@"(?:[,;.!?]|\b(?:and|then))\s+(?:(?:then|also|please|just|and) )*"+Puts+@"\b"))return null;
        // A summary or a title is about a text that is already there, and nobody here reads that one.
        if(from==WriteFrom.Made && Is(ask,@"\b(?:summar(?:y|ies)|conclusions?|introductions?|intros?|titles?|headlines?|headings?|captions?|abstracts?|overviews?|endings?|outlines?|table of contents|(?:next|last|first|another|closing|opening|final) (?:paragraph|sentence|line|chapter|part)|paragraphs?|sentences?)\b") &&
            (to==WriteTo.Here && !Is(ask,@"\b(?:paragraphs?|sentences?) (?:about|on)\b") || !Is(ask,@"\b(?:about|of|for|on|explaining|describing)\b")))return null;
        // "Give me a list of places in the document" asks about the document.
        if(from==WriteFrom.Made && to==WriteTo.Here && !Is(ask,"^(?:write|draft|compose|type)\\b") || from==WriteFrom.Made && to==WriteTo.Here && Is(ask,@"\b(?:reply|comment|message|e-?mail|post|answer|review)\b"))return null;
        return new(from,ask,to.Value,shape);
    }
    static WriteTo? Place(Match m)
    {
        bool doc=m.Groups["doc"].Success,made=m.Groups["fresh"].Value!="";string mine=m.Groups["mine"].Value.ToLowerInvariant(),word=(doc?m.Groups["doc"]:m.Groups["note"]).Value.ToLowerInvariant();
        if(m.Groups["open"].Success)return made?null:WriteTo.Here;
        // "With a note" and "to the note" hardly mean writing into one. "In the document" is the one that is open.
        if(Is(m.Value,"^(?:with|using|to)\\b") && !Is(word,"pad|word|writer") && !made && mine is not ("a" or "an") && !(mine=="my" && Is(word,"^notes")))return null;
        if(Is(word,"^(?:documents|docs)$") && mine!="")return null; // The folder.
        bool program=Is(word,@"pad|\bword\b|writer");
        if(!made && !program && mine is "this" or "the" or "that")return WriteTo.Here;
        if(!made && !program && doc && mine=="my")return WriteTo.Here;
        if(!made && program && mine is "this" or "that")return WriteTo.Here;
        return doc?WriteTo.Word:WriteTo.Note;
    }
    // A second job in the first half: "open Spotify and look up …". Then the parts are done one after the other.
    static bool Several(string ask)=>Is(ask,@"\b(?:and|then)\s+(?:then |also )?(?:open|play|send|delete|remove|close|buy|order|save|print|email|call|text|post|start|stop|turn|scroll|click|press|download)\b|^(?:open|play|send|delete|remove|close|buy|order|print|call|post|start|stop|turn|scroll|click|press|download|go to|copy|move|rename)\b");
    const string Writing=@"(?:write|draft|compose|type|put together|come up with|make|create|list|brainstorm|prepare|plan|outline|sketch out|jot down|invent|generate|design)";
    // What stands in something that is open. Neither the web nor the model knows it.
    static readonly Regex opened=new(@"\b(?:the|this|that|these|those|my) (?:open |current |whole |entire )?(?:documents?|docs?|notes?|pages?|files?|texts?|articles?|pdfs?|e-?mails?|letters?|sheets?|web ?sites?|sites?|windows?|screen|paragraphs?|selection|selected text)\b",Loose);
    static WriteFrom? Source(string ask)
    {
        if(opened.IsMatch(ask))return null;
        string cmd=Actions.CommandText(ask);
        if(!makes.IsMatch(ask) && sums.IsMatch(ask) && Regex.Matches(ask,number.ToString(),Loose).Count>1 && Quick(cmd)==null)return PrivateAsk(ask)?null:WriteFrom.Sum;
        bool made=makes.Match(ask) is {Success:true} m && ((Is(ask,"^(?:write|draft|compose|type|jot|come up|think|put together|prepare|brainstorm|invent|generate) ")?New(m.Groups["what"].Value):New(m.Groups["what"].Value) && fresh.IsMatch(m.Groups["what"].Value)) || Is(ask,"^(?:list|brainstorm|suggest|come up with|think (?:of|up)|explain|describe|plan|outline) ")) || New(ask);
        if(Quick(cmd)!=null)return WriteFrom.Sum;
        // "Figure out a menu for six" is no sum, although it has a number.
        if(made && !Is(ask,@"^(?:tell me|figure out)\b.*\b(?:cost|total|percent)\b"))return PrivateAsk(ask) || Is(ask,@"\b(?:python|javascript|html|css|sql|c\+\+|c#|bash|powershell|batch|code|function|program|macro|formula|picture|image|photo|drawing|painting|logo)\b")?null:WriteFrom.Made;
        if(sums.IsMatch(ask) && number.IsMatch(ask) && Regex.Matches(ask,number.ToString(),Loose).Count>1)return PrivateAsk(ask)?null:WriteFrom.Sum;
        if(personal.IsMatch(Regex.Replace(ask,@"\b(?:for|to|from|about|with|of) (?:my|our|his|her|their) [\w'-]+(?: [\w'-]+)?|^(?:write|draft|make|give|plan|create)\b.*?\b(?:my|our) (?=\w+$)","x",Loose)) && !makes.IsMatch(ask))return null;
        string what=looks.Match(ask) is {Success:true} l?l.Groups["what"].Value:Regex.Replace(ask,"^(?:work out|figure out) ","",Loose);
        if(vague.IsMatch(what) || personal.IsMatch(what) || PrivateAsk(ask))return null;
        return looks.IsMatch(ask) || asks.IsMatch(what)?WriteFrom.Look:null;
    }
    static bool New(string what)=>!Regex.IsMatch(what,"[:\"“]") && !part.IsMatch(what) && (fresh.IsMatch(what) && !Is(what,"^(?:the|my|our) ") || thing.IsMatch(what));
    static bool PrivateAsk(string ask)=>Is(ask,@"\b(?:passwords?|passcode|pin(?: code| number)?|credit card|card number|cvv|social security|bank account|account number|log ?in)\b");
    /// <summary>What code alone can answer: sums, units, days and dates.</summary>
    internal static string? Quick(string ask)
    {
        string cmd=Regex.Replace(QuickAnswer.Tidy(Actions.CommandText(ask)).TrimEnd('.','?','!'),"^(?:work out|figure out|find out|look up|tell me|count(?: up)?|see|check) ","",Loose);
        // "What a 20 percent tip on 86 dollars comes to" is the same question as "what is a 20 percent tip on 86 dollars".
        // "How many days are left until March 1st" is "how many days until March 1st".
        cmd=Regex.Replace(cmd,@"^(how many (?:days|weeks|months|hours|minutes)) (?:(?:are|is|do|we|i|have|there|left|still|more|remain|remaining|to go|it is) )+(?=until|till|to\b|before)","$1 ",Loose);
        string turned=Regex.Replace(Regex.Replace(Regex.Replace(cmd,@"^how many (\w+) (?:are|is) (?:there )?in ","how many $1 in ",Loose),@"^what (?!is\b|are\b|'s)(.+?) (?:is|are|comes? to|makes?|adds? up to|works? out (?:to|as|at)|would be|equals?)$","what is $1",Loose),@"^how (many|much) (.+?) (it is|there are|are left|is left|is) (until|till|to|in) (.+)$","how $1 $2 $4 $5",Loose);
        turned=Regex.Replace(turned,@"^how (?:much|many) (?!is\b|are\b)(.+?) (?:is|comes to|makes)$","what is $1",Loose);
        foreach(string words in new[]{cmd,turned,Regex.Replace(turned,"^what is ","",Loose)}.Distinct())
            if((QuickNumbers.Calculate(words)??QuickNumbers.Convert(words)??QuickDates.Read(words,Clock(),TimeZoneInfo.Local,CultureInfo.CurrentCulture)) is {} known)return known;
        return null;
    }
    /// <summary>For tests.</summary>
    internal static Func<DateTime> Clock=()=>DateTime.UtcNow;
    /// <summary>What to search for: the question without "look up" and "find out".</summary>
    internal string Search=>looks.Match(Ask) is {Success:true} m?m.Groups["what"].Value:Regex.Replace(Ask,"^(?:work out|figure out) ","",Loose);
}
