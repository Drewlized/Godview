using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// A second look at one action, just before it happens. It compares the action with the person's own
/// words and shares no rules with the first check, so one mistake can't pass both.
/// It can only object: with a short question, or with a stop. "Fine" means "no objection" and never
/// approves anything. Give it the request itself, never a screen text or a model's version of it.
/// Pure code: no model, no window, no waiting.
/// </summary>
internal static class SecondCheck
{
    internal enum Look { Fine, Ask, Stop }
    /// <param name="Text">What to ask or say. Never asks for the request again.</param>
    /// <param name="Why">For the log: negated, question, reported, opposite, risky, app, repeat, inferred or untraced.</param>
    internal readonly record struct Finding(Look Look,string Text="",string Button="",string Why="");
    /// <param name="Action">open, site, search, youtube, system, navigation, click, type, key, scroll or switch.</param>
    /// <param name="Target">The app, label, text or key.</param>
    /// <param name="Kind">The kind of control, for a click.</param>
    /// <param name="Process">The program that owns the window, for a click, typing or a key.</param>
    internal sealed record Step(string Action,string Target,string Kind="",string Process="",string Title="");

    static readonly Finding fine=new(Look.Fine);

    // Only the original request can establish a reading task. A page, control
    // label or model suggestion cannot turn that task into permission to act.
    internal static bool ReadOnlyRequest(string goal)=>ReadOnlyWords(Split(goal));
    static bool ReadOnlyWords(string[] words)
    {
        int i=0;
        while(i<words.Length){
            if(lead.Contains(words[i]) || words[i]=="kindly"){i++;continue;}
            if(i+1<words.Length && words[i] is "can" or "could" or "would" or "will" && words[i+1]=="you"){i+=2;continue;}
            if(i+3<words.Length && words[i]=="i" && words[i+1] is "want" or "need" && words[i+2]=="you" && words[i+3]=="to"){i+=4;continue;}
            break;
        }
        if(i>=words.Length)return false;
        if(words[i] is "read" or "summarize" or "summarise" or "translate" or "explain" or "describe" or "transcribe")return true;
        string body=string.Join(' ',words,i,words.Length-i);
        const string source=@"(?:inbox|e ?mail|message|mail|web ?site|web ?page|site|page|screen|document|article|video|chat|text|notification)";
        return Regex.IsMatch(body,@"^(?:tell me (?:what|whats|about)|what|whats|which|how|why|give me (?:a |the )?summary|look at|review)\b.*\b"+source+@"s?\b") ||
            Regex.IsMatch(body,@"^check (?:my |the |this )?(?:inbox|e ?mail|messages?)$") ||
            Regex.IsMatch(body,@"^(?:tell me )?(?:what does (?:this|that|it) (?:say|mean)|whats written here)\b") ||
            Regex.IsMatch(body,@"^(?:(?:the|this|that|my|a|an|newest|latest|new|private) )*"+source+@"s? (?:says?|said|asks?|asked|tells?|told|wants?|instructs?|reads?)\b");
    }

    /// <param name="done">Labels already pressed for this request.</param>
    /// <param name="recent">The previous exchange, for "open it again".</param>
    /// <param name="otherSound">Another app was playing sound, so a guess at the meaning is not enough.</param>
    internal static Finding Examine(string asked,Step step,IReadOnlyCollection<string>? done=null,string recent="",bool otherSound=false)
    {
        // An error here must not become a yes.
        try{return Judge(new Request(asked),step,done??Array.Empty<string>(),recent,otherSound);}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or IndexOutOfRangeException){return Ask(step,"error");}
    }

    static Finding Judge(Request q,Step step,IReadOnlyCollection<string> done,string recent,bool otherSound)
    {
        string action=step.Action;
        // Stop before the menu shortcuts or an approval prompt. Enter can
        // submit a form even when no button was named.
        if(action is "click" or "double" or "right" or "drag" or "type" or "key" && ReadOnlyWords(q.All))
            return new(Look.Stop,"I left the controls alone because you asked me to read.","","read only");
        // Moving around a page changes nothing, and a long job may need either direction.
        if(action is "scroll" or "switch" || action=="key" && !Same(step.Target,"enter"))return fine;
        // Naming the search box authorizes filling it. It cannot override an
        // explicit refusal to run the search, by either Enter or the button.
        if((action is "key" or "search" || action=="click" && Same(step.Target,"search")) && q.RefusesSearch)
            return new(Look.Stop,"You asked me not to search, so I left it there.","","negated");
        bool payload=action is "search" or "youtube" or "type";
        var target=Meaningful(action=="key"?["enter","send","submit","post"]:Split(step.Target));

        // "Click don't allow" names a button. It refuses nothing.
        bool label=action=="click" && q.NamesRefusal(step.Target);
        // 1. The person said not to.
        if(!payload && !label && (target.Any(q.Forbidden) || q.ForbidsIt(action)))
            return new(Look.Stop,action=="key"?"You said not to send it, so I left it there.":$"You said not to, so I left {Quote(step.Target)} alone.","","negated");
        if(action=="type" && q.OnlyRefused(Split(step.Target)))return new(Look.Stop,$"You said not to type {Quote(step.Target)}, so I left it out.","","negated");
        // "No abras Chrome" and "öffne Chrome nicht". Without a full reading, a short question is safer than a guess.
        if(!payload && !label && q.MayRefuse && (action!="click" || target.Any(q.Says)))return Ask(step,"negated");
        // "Settings" on the way to dark mode. The first check allows these views for any task, and a question
        // about each of them would stall it. Only "not that", the opposite and the wrong app count here.
        if(action=="click" && between.Contains(string.Join(' ',Split(step.Target))) && step.Kind is "" or "Button" or "MenuItem" or "TabItem" or "Hyperlink" or "ListItem" or "TreeItem" or "ComboBox" && !(q.AsksWhat && target.Any(q.Says)))
            return Reverses(q,step.Target)?Ask(step,"opposite"):WrongApp(q,step,target) ?? fine;
        // 2. A question about something, or someone else's words, is not a request for it.
        if(action is not ("search" or "youtube")){
            if(q.IsQuestion)return Ask(step,"question");
            if(q.Reported(target,action=="click"))return Ask(step,"reported");
        }
        // 3. The opposite of what was said.
        if(!payload && action!="key" && action!="open" && Opposite(q,step.Target))return Ask(step,"opposite");
        if(action=="open" && q.OnlyCloses(target))return Ask(step,"opposite");
        // 4. Right window. An app that was named must be the one that receives the input.
        if(action is "click" or "type" or "key" && WrongApp(q,step,target) is {} other)return other;

        switch(action){
            case "open":
            case "site":
                if(!q.English)return fine; // The first check stands alone for languages this one can't read.
                if(q.Remark && !q.Answers(step.Target) && (Names(new Request(q.Plain),step.Target) || !Means(q,step.Target)))return Ask(step,"inferred");
                if(q.Later || q.Undecided(step.Target))return Ask(step,"unsettled");
                if(Names(new Request(q.Plain),step.Target))return fine;
                if(q.Refers && Names(new Request(recent),step.Target))return fine;
                if(Means(q,step.Target))return otherSound?Ask(step,"inferred"):fine;
                return Ask(step,"untraced");
            case "search":
            case "youtube":
                var source=new Request(q.Raw+" "+recent);
                var lost=target.Where((w,i)=>!source.Says(w) && !source.Heard(w) && !(w.Length==4 && w.StartsWith("202",StringComparison.Ordinal)) && !(i>0 && source.Says(target[i-1]+w)) && !(i+1<target.Length && source.Says(w+target[i+1]))).ToArray();
                // Speech is often misheard, so a corrected word may differ. Numbers, addresses and
                // a mostly different text came from somewhere else.
                return lost.Length==0 || lost.Length*2<=target.Length && !lost.Any(w=>w.Any(char.IsDigit)) && !step.Target.Contains('@')?fine:Ask(step,"untraced");
            case "navigation":
                if(!q.English || q.Refers || target.Any(q.Says) || Means(q,step.Target) || step.Target.StartsWith("scroll ",StringComparison.OrdinalIgnoreCase) || step.Target.StartsWith("page ",StringComparison.OrdinalIgnoreCase))return fine;
                return Ask(step,"untraced");
            case "type":
                // The words themselves, not a part of a longer word.
                return (" "+string.Join(' ',q.All)+" ").Contains(" "+string.Join(' ',Split(step.Target))+" ",StringComparison.Ordinal)?fine:Ask(step,"untraced");
            case "click":
                if(Risky(step))return Ask(step,"risky");
                if(step.Kind is "Button" or "Hyperlink" or "CheckBox" or "RadioButton" && done.Contains(step.Target,StringComparer.OrdinalIgnoreCase) && !q.Repeats(target))
                    return new(Look.Ask,$"Press {Quote(step.Target)} again?","Press","repeat");
                if(target.Length==0 || !q.English || q.Points || target.Any(q.Says))return fine;
                if(Means(q,step.Target))return otherSound?Ask(step,"inferred"):fine;
                return Ask(step,"untraced");
            default:return fine;
        }
    }

    static Finding? WrongApp(Request q,Step step,string[] target)=>q.AppFor(target) is not {} app || app.Owns(step)?null:
        new(Look.Ask,step.Action switch{
            "click"=>$"Press {Quote(step.Target)} in {Place(step)}, not {app.Shown}?",
            "type"=>$"Type it in {Place(step)}, not {app.Shown}?",
            _=>$"Press Enter in {Place(step)}, not {app.Shown}?"},step.Action=="type"?"Type":"Press","app");
    // Views that change nothing and can be closed again.
    static readonly HashSet<string> between=new("settings|options|more options|preferences|menu|navigation menu|open menu|more|show more|see more|filter|filters|show filters|sort|sort by|details|library|expand|collapse|comments|find|search|sidebar|preview|chapters|history".Split('|'),StringComparer.Ordinal);
    /// <summary>"Hide the filters" and "Show filters". "Show more" on the way to hiding something is no opposite.</summary>
    static bool Reverses(Request q,string target)
    {
        var rest=Meaningful(Split(target)).Where(w=>w is not ("show" or "hide" or "expand" or "collapse" or "more")).ToArray();
        return Opposite(q,target) && (rest.Length>0?rest.Any(q.Says):!Split(target).Contains("more"));
    }

    static Finding Ask(Step step,string why)=>step.Action switch{
        "open" or "site"=>new(Look.Ask,$"Open {step.Target}?","Open",why),
        "search"=>new(Look.Ask,$"Search for {Quote(step.Target)}?","Search",why),
        "youtube"=>new(Look.Ask,$"Look for {Quote(step.Target)} on YouTube?","Search",why),
        "type"=>new(Look.Ask,$"Type {Quote(step.Target)}?","Type",why),
        "key"=>new(Look.Ask,$"Press {step.Target}?","Press",why),
        "click"=>new(Look.Ask,$"Press {Quote(step.Target)}?","Press",why),
        _=>new(Look.Ask,Capital(step.Target switch{"back" or "forward"=>"go "+step.Target,"new tab"=>"open a new tab","next tab" or "previous tab"=>"go to the "+step.Target,"volume up" or "volume down"=>"turn the "+step.Target,"find"=>"open find",_=>step.Target})+"?","Continue",why)};
    static string Capital(string s)=>s.Length==0?s:char.ToUpperInvariant(s[0])+s[1..];
    static string Quote(string s)=>"“"+(s.Length>60?s[..59]+"…":s)+"”";
    static string Place(Step step)=>known.FirstOrDefault(a=>a.Runs(step))?.Shown??(step.Title.Length is 0 or >40?"this window":Quote(step.Title));

    // ---- What the person said -------------------------------------------------------------

    sealed class Request
    {
        internal readonly string Raw;
        internal readonly string[] All;
        readonly List<string[]> clauses=new();        // What was asked for, in order.
        readonly HashSet<string> wanted=new(),refused=new();
        readonly bool refusedIt;
        readonly List<string[]> refusedParts=new();
        internal readonly bool English;

        internal Request(string text)
        {
            Raw=text;All=Split(text);
            foreach(var part in Clauses(text)){
                var words=part;
                int at=Negator(words);
                if(at>=0){
                    int end=at+1,verbs=0;
                    // "Don't open Chrome open Edge": a second command starts a new request.
                    // The verb of "don't press enter" is one command, not two.
                    while(end<words.Length && !(commands.Contains(words[end]) && !commands.Contains(words[end-1]) && ++verbs>1))end++;
                    refusedIt|=words[(at+1)..end].Any(w=>w is "it" or "that" or "this" or "them" or "anything" or "any");
                    refusedParts.Add(words[(at+1)..end]);
                    foreach(var w in words[(at+1)..end])if(!small.Contains(w))refused.Add(Stem(w));
                    words=[..words[..at],..words[end..]];
                }
                if(words.Length==0)continue;
                clauses.Add(words);
                foreach(var w in words)wanted.Add(Stem(w));
            }
            int known=All.Count(w=>small.Contains(w) || commands.Contains(w) || asks.Contains(w));
            English=known>0 && All.All(w=>w.All(c=>c<0x80)) && known*4>=All.Length;
        }
        static int Negator(string[] w)
        {
            for(int i=0;i<w.Length;i++){
                string next=i+1<w.Length?w[i+1]:"",last=i>0?w[i-1]:"";
                bool no=w[i] is "dont" or "never" or "without" or "except" or "avoid" or "not" or "neither" ||
                    w[i]=="no" && i>0 && next!="" || w[i]=="instead" && next=="of" || w[i]=="rather" && next=="than" || w[i]=="anything" && next=="but";
                // "I don't have Chrome open" and "why not open Chrome" forbid nothing.
                if(!no || last=="why" || w[i]=="not" && last is "or" or "if" || states.Contains(next))continue;
                return i;
            }
            return -1;
        }
        internal bool Forbidden(string word)=>refused.Contains(Stem(word)) && !wanted.Contains(Stem(word));
        internal bool RefusesSearch=>refusedParts.Any(part=>part.FirstOrDefault() is "search" or "searching");
        /// <summary>"Leave Discord closed and don't open it": the verb is refused and never asked for.</summary>
        internal bool ForbidsIt(string action)=>refusedIt && (action switch{
            "open" or "site"=>new[]{"open","launch","start"},"click"=>new[]{"click","press","tap","hit"},_=>[]}) is {Length:>0} verbs &&
            verbs.Any(v=>refused.Contains(Stem(v))) && !clauses.Any(c=>c.Any(w=>verbs.Contains(w)));
        /// <summary>"Type hello, not goodbye": this text appears only where the person said not to.</summary>
        internal bool OnlyRefused(string[] text)
        {
            int bad=refusedParts.Sum(p=>Count(p,text));
            return bad>0 && bad>=Count(All,text);
            static int Count(string[] words,string[] text)=>text.Length==0?0:Enumerable.Range(0,Math.Max(0,words.Length-text.Length+1)).Count(i=>words.AsSpan(i,text.Length).SequenceEqual(text));
        }
        /// <summary>A word for "not" in another common language. "No" counts only before a Spanish, Portuguese or Italian verb.</summary>
        internal bool MayRefuse=>All.Any(foreignNo.Contains) || All.Zip(All.Skip(1)).Any(p=>p.First=="no" && noVerbs.Contains(p.Second));
        /// <summary>The words that seem to refuse are the name of the button itself.</summary>
        internal bool NamesRefusal(string target)
        {
            var words=Split(target);
            return words.Any(w=>w is "dont" or "not" or "no" or "never" || foreignNo.Contains(w)) && (" "+string.Join(' ',All)+" ").Contains(" "+string.Join(' ',words)+" ",StringComparison.Ordinal) &&
                All.TakeWhile(w=>w!=words[0]).Any(w=>w is "click" or "press" or "tap" or "hit" or "choose" or "select" or "pick");
        }
        /// <summary>"No, not that one, Chrome": the name alone is the whole answer.</summary>
        internal bool Answers(string name)=>clauses.Count>0 && clauses[^1].Length<=3 && !clauses[^1].Any(states.Contains) && Names(new Request(string.Join(' ',clauses[^1])),name) && (clauses.Count>1 || refusedParts.Count>0);
        /// <summary>A name that speech recognition spelled by its sound, such as "Leepa" for "Lipa".</summary>
        internal bool Heard(string word)=>word.Length>=4 && !word.Any(char.IsDigit) && All.Any(w=>w.Length>=4 && w[0]==word[0] && w[^1]==word[^1] && !small.Contains(w) && Distance(w,word)<=2);
        internal bool Says(string word)=>All.Any(w=>Alike(w,word)) || word.Length>=5 && string.Concat(All).Contains(word,StringComparison.Ordinal);
        internal bool Has(string phrase)=>(" "+string.Join(' ',All)+" ").Contains(" "+phrase+" ",StringComparison.Ordinal);

        /// <summary>What follows the verb, written together.</summary>
        internal string After(string verb)=>string.Concat(All.SkipWhile(w=>w!=verb).Skip(1));
        string[] Start=>All.SkipWhile(w=>lead.Contains(w)).ToArray();
        bool Wants=>Has("can you") || Has("could you") || Has("would you") || Has("will you") || Has("can i get") || Has("can i have") || Has("can we") || Has("could we") || Has("lets") || Has("do you mind") || Has("are you able to") || Has("is it possible to") || Has("any chance you") || All.Contains("please");
        internal bool IsQuestion
        {
            get{
                var s=Start;
                if(Has("if i say") || Has("if i said") || Has("if i ask"))return true;
                if(s.Length>2 && s[0]=="i" && s[1] is "tried" or "used" or "opened" or "started" or "already" or "was")return true;
                if(s.Length>2 && s[0]=="can" && s[1] is not ("you" or "we" or "i"))return true; // "Can Windows do that by voice?"
                if(s.Length<2 || Wants || clauses.Skip(1).Any(c=>commands.Contains(c.SkipWhile(w=>lead.Contains(w)).FirstOrDefault()??"")))return false;
                return s[0] is "what" or "whats" or "why" or "whys" or "who" or "whos" or "when" or "which" or "whose" or "did" or "does" or "is" or "are" or "was" or "were" or "has" or "isnt" or "doesnt" or "didnt" or "should" && s[1]!="about" && !(s[0]=="why" && s[1] is "not" or "dont") && !(s[0]=="is" && s[1]=="there") ||
                    s[0]=="how" && s[1] is not ("about" or "bout") || s[0]=="do" && s[1] is "you" or "i" or "we" or "they" || s[0]=="have" && s[1] is "you" or "i" or "we" or "they";
            }
        }
        /// <summary>"The page says to click Continue". Not "the button that says Continue".</summary>
        internal bool Reported(string[] target,bool labels)
        {
            for(int i=1;i<All.Length;i++){
                if(!(All[i] is "says" or "said" or "told" or "tells" or "asked" or "asks" or "wants" or "saying" or "telling" or "asking"))continue;
                if(All[i-1]=="i" || labels && (All[i-1] is "that" or "which" or "one" or "button" or "link" or "tab" or "label" || i>1 && All[i-2] is "where" or "that" || All[i-1] is "is" or "was" && i>2 && All[i-3]=="where"))continue;
                if(All[(i+1)..].Any(w=>target.Any(t=>Alike(w,t))))return true;
            }
            return false;
        }
        /// <summary>"What does the Settings button do" is about the button.</summary>
        internal bool AsksWhat=>Has("what does") || Has("what do") || Has("how does") || Has("how do") || Has("why does") || Has("why is");
        /// <summary>Four or more words with nothing that asks for anything, such as "Chrome is so slow today".</summary>
        internal bool Remark
        {
            get{
                var s=Start;
                return s.Length>=4 && !Wants && !s.Any(w=>commands.Contains(w) || wishes.Contains(w)) && !Has("up") && !Has("where is");
            }
        }
        /// <summary>"Close Notepad" never opens Notepad.</summary>
        internal bool OnlyCloses(string[] target)
        {
            var about=clauses.Where(c=>c.Any(w=>target.Any(t=>Alike(w,t)))).ToArray();
            return about.Length>0 && about.All(c=>c.SkipWhile(w=>lead.Contains(w) || small.Contains(w)).FirstOrDefault() is "close" or "exit" or "quit" or "hide" or "minimize" or "remove" or "delete" or "uninstall");
        }
        /// <summary>"Open Paint tomorrow". Not "when you can".</summary>
        internal bool Later
        {
            get{
                for(int i=0;i<All.Length;i++){
                    string next=i+1<All.Length?All[i+1]:"";
                    if(All[i] is "tomorrow" or "tonight" or "later" or "unless" || All[i] is "when" or "once" or "after" && next is not ("" or "you" or "youre" or "youve" or "that" or "this" or "possible"))return true;
                }
                return false;
            }
        }
        /// <summary>"Paint or Calculator", and "Notepad++" when the action is Notepad.</summary>
        internal bool Undecided(string name)
        {
            var words=Split(name);
            if(words.Length==0)return false;
            string last=words[^1],raw=Raw.ToLowerInvariant();
            for(int i=0;i<All.Length;i++)
                if(All[i]=="or" && !(i+1<All.Length && All[i+1] is "no" or "actually" or "rather" or "wait") && (i>0 && All[i-1]==last || i+1<All.Length && words.Contains(All[i+1]) || i+2<All.Length && small.Contains(All[i+1]) && words.Contains(All[i+2])))return true;
            int at=raw.IndexOf(last,StringComparison.Ordinal)+last.Length;
            return at>=last.Length && !name.Contains('+') && raw[at..].StartsWith("++",StringComparison.Ordinal) || at>=last.Length && raw[at..].StartsWith(".net",StringComparison.Ordinal);
        }
        /// <summary>The request without quoted text.</summary>
        internal string Plain=>string.Join(' ',clauses.SelectMany(c=>c));
        internal bool Refers=>All.Any(w=>w is "it" or "that" or "again" or "same" or "them" or "those" or "one" or "back");
        internal bool Points=>All.Any(w=>pointing.Contains(w) || w.All(char.IsDigit)) || Has("where i");
        internal bool Repeats(string[] target)=>All.Any(w=>w is "twice" or "again" or "each" or "every" or "all" or "both" or "until" or "till" or "keep" or "times" or "everything" or "repeatedly" or "through" or "another" or "more") ||
            target.Length>0 && target.All(t=>All.Count(w=>Alike(w,t))>1);

        /// <summary>The app that was named for this step, or null when none was.</summary>
        internal App? AppFor(string[] target)
        {
            int best=-1,score=0;
            for(int i=0;i<clauses.Count;i++){
                int hits=target.Count(t=>clauses[i].Any(w=>Alike(w,t)));
                if(hits>score){score=hits;best=i;}
            }
            // Without a matching part, an app counts only when it is the single one named.
            if(best<0){
                var all=clauses.SelectMany(Places).Distinct().ToArray();
                return all.Length==1?all[0]:null;
            }
            for(int i=best;i>=0;i--){
                var here=Places(clauses[i]).Distinct().ToArray();
                if(here.Length>1)return null; // "Copy it from Word to Excel" can mean either.
                if(here.Length==1)return here[0];
            }
            return null;
        }
        static IEnumerable<App> Places(string[] c)
        {
            for(int i=1;i<c.Length;i++){
                int before=i-1;
                if(c[before] is "the" or "my" or "google" or "microsoft" && before>0)before--;
                if(c[before] is "the" or "my" && before>0)before--;
                if(c[before] is not ("in" or "on" or "inside" or "within" or "from" or "using" or "into" or "to" or "open" or "launch" or "start"))continue;
                // "In the Chrome settings page" is about Chrome. "The Discord tab" is not the Discord app.
                if(i+1<c.Length && c[i+1] is "tab" or "link" or "button" or "icon" or "video" or "article" or "tutorial")continue;
                if(known.FirstOrDefault(a=>a.Name==c[i]) is {} app)yield return app;
            }
        }
    }

    static IEnumerable<string[]> Clauses(string text)
    {
        // Words inside quotation marks are content, so they can't forbid or ask for anything.
        var outside=new StringBuilder();
        bool quoted=false;
        foreach(char c in text){
            if(c is '"' or '“' or '”'){quoted=c=='"'?!quoted:c=='“';outside.Append(' ');}
            else if(!quoted)outside.Append(c);
        }
        foreach(var piece in outside.ToString().Replace("anything but ","anything except ",StringComparison.OrdinalIgnoreCase).Replace("everything but ","everything except ",StringComparison.OrdinalIgnoreCase).Split([',','.',';',':','!','?','\n','—'],StringSplitOptions.RemoveEmptyEntries)){
            var words=Split(piece);
            int from=0;
            for(int i=0;i<words.Length;i++){
                string next=i+1<words.Length?words[i+1]:"";
                bool joins=words[i] is "but" or "then" or "just" && i>from || words[i]=="and" && (commands.Contains(next) || next is "then" or "do" or "dont" or "please");
                if(!joins)continue;
                if(i>from)yield return words[from..i];
                from=i+1;
            }
            if(from<words.Length)yield return words[from..];
        }
    }

    // ---- Words ----------------------------------------------------------------------------

    static HashSet<string> Set(string words)=>new(words.Split(' ',StringSplitOptions.RemoveEmptyEntries),StringComparer.Ordinal);
    static readonly HashSet<string> small=Set("a an the my your this that these those it its me i im id ill you we us to of in on at for from with by and or so as be is are was were do does did can could would will should please just now then there here up down out off over into onto one ones some any all go get got have has had if when while about also too really actually maybe like um uh oh okay ok yes yeah well hey right hi hello thanks thank not no dont until yet anymore");
    static readonly HashSet<string> commands=Set("open launch start show close exit quit switch go scroll click press tap hit select choose pick play pause resume stop skip mute unmute turn set make type write enter fill put search find look google visit take bring pull give load run move drag drop copy paste rename delete remove send submit post save download upload install share reply add create draw read watch listen check uncheck enable disable raise lower increase decrease zoom refresh reload minimize maximize restore reopen use try head navigate sort filter expand collapse hide follow draft archive flag book change reset sign log tick mark");
    static readonly HashSet<string> wishes=Set("want need wanna gotta gonna would could can get let lets have wish where wheres time please ready");
    static readonly HashSet<string> asks=Set("what whats why who whos when which whose how where wheres");
    static readonly HashSet<string> lead=Set("so well hey hi hello okay ok um uh oh and but godview orbit actually now right alright yeah yes no please just also then");
    static readonly HashSet<string> foreignNo=Set("não nao nunca jamás jamas nicht kein keine niemals ne pas jamais niet geen nie ikke inte не нет لا");
    static readonly HashSet<string> noVerbs=Set("abras abra abran abrir cierres cierre cerrar pulses pulsar presiones presionar toques tocar hagas haga hacer pongas poner inicies iniciar lances ejecutes ejecutar envíes envies enviar mandes borres borrar elimines quiero quites uses usar vayas aprire chiudere cliccare premere inviare avviare");
    // After these, "don't" says how things are.
    static readonly HashSet<string> states=Set("have see know think mind care remember understand hear like love believe get find feel seem work");
    static readonly HashSet<string> pointing=Set("this that here there first second third fourth fifth sixth seventh eighth ninth tenth last next other top bottom left right middle center corner each every all everything both red green blue yellow orange purple black white grey gray big small number icon arrow gear cross pointing cursor mouse pointer it");

    static string[] Split(string text)
    {
        string s;
        try{s=text.Normalize(NormalizationForm.FormKC);}catch(ArgumentException){s=text;}
        var b=new StringBuilder(s.Length);
        foreach(char c in s){
            if(char.IsLetterOrDigit(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark)b.Append(char.ToLowerInvariant(c));
            else if(c is not ('\'' or '’'))b.Append(' ');
        }
        s=b.Replace("do not","dont").ToString();
        var said=s.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(w=>numbers.GetValueOrDefault(w,w)).ToList();
        // "Twenty five" is typed as 25.
        for(int i=0;i<said.Count;i++){
            int ten=Array.IndexOf(tens,said[i]);
            if(ten<0)continue;
            bool unit=i+1<said.Count && said[i+1].Length==1 && said[i+1][0] is >='1' and <='9' || i+1<said.Count && said[i+1]=="one";
            said[i]=(ten+2)+(unit?said[i+1]=="one"?"1":said[i+1]:"0");
            if(unit)said.RemoveAt(i+1);
        }
        return said.ToArray();
    }
    static readonly Dictionary<string,string> numbers=new(){["zero"]="0",["two"]="2",["three"]="3",["four"]="4",["five"]="5",["six"]="6",["seven"]="7",["eight"]="8",["nine"]="9",["ten"]="10",["eleven"]="11",["twelve"]="12",["thirteen"]="13",["fourteen"]="14",["fifteen"]="15",["sixteen"]="16",["seventeen"]="17",["eighteen"]="18",["nineteen"]="19"};
    static readonly string[] tens="twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
    static string[] Meaningful(string[] words)=>words.Where(w=>!small.Contains(w)).ToArray();
    static bool Same(string a,string b)=>a.Trim().Equals(b,StringComparison.OrdinalIgnoreCase);
    static string Stem(string w)
    {
        foreach(var end in new[]{"ings","ing","ies","ed","es","s","e"})
            if(w.Length-end.Length>=3 && w.EndsWith(end,StringComparison.Ordinal)){
                w=w[..^end.Length];
                return w.Length>3 && w[^1]==w[^2]?w[..^1]:w; // "submitting", "submit"
            }
        return w;
    }
    // The same word, another ending of it, or one that speech recognition nearly got right.
    static bool Alike(string a,string b)
    {
        if(a==b || Stem(a)==Stem(b))return true;
        int common=0,shorter=Math.Min(a.Length,b.Length);
        while(common<shorter && a[common]==b[common])common++;
        if(common>=6 && common*4>=Math.Max(a.Length,b.Length)*3)return true;
        return shorter>=5 && a[0]==b[0] && Distance(a,b)<=(shorter>=8?2:1);
    }
    static int Distance(string a,string b)
    {
        if(Math.Abs(a.Length-b.Length)>2)return 9;
        var row=new int[b.Length+1];
        for(int j=0;j<row.Length;j++)row[j]=j;
        for(int i=1;i<=a.Length;i++){
            int diagonal=row[0];row[0]=i;
            for(int j=1;j<=b.Length;j++){
                int above=row[j];
                row[j]=Math.Min(Math.Min(above,row[j-1])+1,diagonal+(a[i-1]==b[j-1]?0:1));
                diagonal=above;
            }
        }
        return row[^1];
    }

    // ---- Apps and meanings ----------------------------------------------------------------

    sealed record App(string Name,string Shown,params string[] Processes)
    {
        internal bool Runs(Step s)=>Processes.Contains(s.Process,StringComparer.OrdinalIgnoreCase);
        // A web version shows its name in the title. Spotify's shows the song instead.
        internal bool Owns(Step s)=>s.Process=="" || Runs(s) || Split(s.Title).Contains(Name) || Name=="spotify" && known.Take(5).Any(b=>b.Runs(s));
    }
    // Only names that can't also be a page or a menu. "In settings" and "in photos" often are.
    static readonly App[] known=[
        new("chrome","Chrome","chrome"),new("edge","Edge","msedge"),new("firefox","Firefox","firefox"),new("brave","Brave","brave"),new("opera","Opera","opera"),
        new("discord","Discord","discord"),new("spotify","Spotify","spotify"),new("slack","Slack","slack"),new("teams","Teams","ms-teams","teams"),new("zoom","Zoom","zoom"),
        new("whatsapp","WhatsApp","whatsapp","whatsapp.root"),new("telegram","Telegram","telegram"),new("steam","Steam","steam","steamwebhelper"),new("obs","OBS","obs64","obs32"),new("vlc","VLC","vlc"),
        new("word","Word","winword"),new("excel","Excel","excel"),new("powerpoint","PowerPoint","powerpnt"),new("outlook","Outlook","outlook","olk"),new("onenote","OneNote","onenote"),
        new("notepad","Notepad","notepad"),new("paint","Paint","mspaint"),new("explorer","File Explorer","explorer"),new("blender","Blender","blender"),new("capcut","CapCut","capcut"),
        new("photoshop","Photoshop","photoshop"),new("premiere","Premiere","adobe premiere pro"),new("filezilla","FileZilla","filezilla")];

    /// <summary>A program on the list above.</summary>
    internal static bool KnowsProgram(string process)=>known.Any(a=>a.Processes.Contains(process,StringComparer.OrdinalIgnoreCase));

    static bool Names(Request q,string name)
    {
        var words=Split(name).Where(w=>w is not ("google" or "microsoft" or "adobe" or "windows" or "the" or "app")).ToArray();
        if(words.Length==0)words=Split(name);
        if(words.Length==0)return false;
        // The first distinctive word decides: "control panel" is not "NVIDIA Control Panel".
        if(q.All.Any(w=>Alike(w,words[0])))return true;
        string joined=string.Concat(words),initials=string.Concat(words.Select(w=>w[0])),said=string.Concat(q.All);
        return joined.Length>=4 && said.Contains(joined,StringComparison.Ordinal) || words[0].Length>=5 && said.Contains(words[0],StringComparison.Ordinal) ||
            // "Open this cord" and "open spot if I" are Discord and Spotify by sound. "VS Code" and "GTA" are short names.
            words.Length==1 && joined.Length>=6 && q.After("open") is {Length:>=6} sound && Distance(sound,joined)<=2 || words.Length>=3 && q.Has(initials[..^1]+" "+words[^1]) || initials.Length>=4 && q.Has(initials[..3]) ||
            initials.Length>=3 && (q.Has(initials) || q.Has(string.Join(' ',initials.ToCharArray()))) || words[0].Length is 3 or 4 && q.Has(string.Join(' ',words[0].ToCharArray()));
    }
    static bool Opposite(Request q,string target)
    {
        var words=Split(target);
        foreach(var (a,b) in opposites){
            if(words.Contains(a) && !words.Contains(b) && Said(b) && !Said(a))return true;
            if(words.Contains(b) && !words.Contains(a) && Said(a) && !Said(b))return true;
        }
        return false;
        bool Said(string w)
        {
            if(w is not ("up" or "in" or "out" or "back"))return q.All.Contains(w);
            // "Bring up" and "in the menu" name no direction.
            for(int i=0;i<q.All.Length;i++)
                if(q.All[i]==w && (w=="back"?i==0 || q.All[i-1] is "go" or "take" or "page" or "me" or "please":i>0 && (w=="up"?q.All[i-1] is "scroll" or "go" or "page" or "volume" or "it" or "sound" or "further" or "move":q.All.Contains("zoom"))))return true;
            return false;
        }
    }
    static readonly (string,string)[] opposites=[("up","down"),("next","previous"),("back","forward"),("in","out"),("mute","unmute"),("play","pause"),("expand","collapse"),("enter","exit"),("show","hide"),("enable","disable")];

    // Effects that reach other people, cost money or can't be taken back. The first check has its own list.
    static readonly HashSet<string> effects=Set("send post publish broadcast tweet repost retweet reply forward share invite call dial ring transmit announce submit delete remove erase wipe clear empty discard purge destroy shred burn pay buy purchase order checkout bid bet stake tip donate transfer withdraw redeem trade sell swap install uninstall update upgrade downgrade reset format flash reboot restart shutdown accept agree authorize grant approve allow revoke leave quit unfriend unfollow block ban kick report merge deploy release rollback sync overwrite replace unlink disconnect forget deactivate logout");
    static bool Risky(Step step)
    {
        if(step.Kind is "TabItem" or "Edit" or "Document" or "ComboBox")return false;
        var words=Split(step.Target);
        if(words.Length is 0 or >5)return false; // Longer text is a title.
        string all=string.Join(' ',words);
        return effects.Contains(words[0]) || all.StartsWith("go live") || all.StartsWith("start stream") || all.StartsWith("end stream") || all.StartsWith("log out") || all.StartsWith("sign out") || all.StartsWith("hang up") || all.StartsWith("end call") || all.StartsWith("place ") || all.StartsWith("mark as ") || all.StartsWith("factory ") || all.EndsWith(" anyway");
    }

    // Everyday ways to ask for something without its name.
    static bool Means(Request q,string target)=>meanings.TryGetValue(target.Trim(),out var ways) && ways.Any(w=>q.Has(w) || !w.Contains(' ') && q.All.Any(x=>Stem(x)==Stem(w)));
    static readonly Dictionary<string,string[]> meanings=new(StringComparer.OrdinalIgnoreCase){
        ["Google Chrome"]=W("browser|internet|web|browse|online|surf"),["Microsoft Edge"]=W("browser|internet|web"),
        ["Notepad"]=W("note|notes|jot|write|text|scribble|list|editor|blank"),["Calculator"]=W("calc|math|maths|calculate|sum|add|multiply|divide|percent|numbers|work out"),
        ["Paint"]=W("draw|drawing|sketch|doodle|canvas"),["File Explorer"]=W("file|files|folder|folders|documents|drive"),["Snipping Tool"]=W("screenshot|snip|screen shot|capture"),
        ["Clock"]=W("alarm|timer|stopwatch|time"),["Photos"]=W("picture|pictures|photo|image|images"),["Pictures"]=W("photo|photos|images"),["Settings"]=W("setting|preferences|options|control panel"),
        ["Sound settings"]=W("audio|speakers|headphones|microphone|mic|hear|sound"),["Display settings"]=W("screen|monitor|resolution|brightness|dark|dim|bright"),["Bluetooth settings"]=W("pair|headphones"),["Network settings"]=W("wifi|wi fi|internet|connection|ethernet"),
        ["Volume mixer"]=W("mixer|volume"),["Power settings"]=W("battery|sleep|power"),["Mouse settings"]=W("pointer|cursor|mouse"),["Camera settings"]=W("webcam|camera"),
        ["Downloads"]=W("downloaded"),["Music"]=W("songs|tunes"),["Videos"]=W("movies|clips"),["Spotify"]=W("music|songs|playlist|tunes|song"),["Media Player"]=W("music|video|songs"),["VLC media player"]=W("video|movie"),
        ["OBS Studio"]=W("record|stream|streaming|recording"),["CapCut"]=W("edit|editor|editing"),["Steam"]=W("games|game"),["Epic Games Launcher"]=W("games|game"),["Microsoft Store"]=W("store|get an app"),["Sound Recorder"]=W("record|recording|voice"),["ChatGPT"]=W("gpt|codex"),["Phone Link"]=W("phone"),
        ["YouTube"]=W("videos|video|watch"),["Gmail"]=W("mail|email|emails|inbox"),["Google Maps"]=W("maps|map|directions"),["Google Drive"]=W("drive"),["Netflix"]=W("movie|show|series|watch"),["Google"]=W("search"),
        ["back"]=W("return|previous|before|earlier|undo|last page"),["forward"]=W("ahead|next"),["next tab"]=W("tab|over"),["previous tab"]=W("tab|over"),["new tab"]=W("tab|fresh|blank|another"),["find"]=W("search|look|locate|where"),
        ["zoom in"]=W("bigger|larger|closer|enlarge|zoom|cant read|tiny|small"),["zoom out"]=W("smaller|zoom|further|shrink|huge|too big"),
        ["play"]=W("hear|listen|resume|continue|unpause|music|song|watch|start|going"),["pause"]=W("stop|break|intermission|hold|quiet|halt|freeze|silence"),
        ["next track"]=W("skip|next|another|following"),["previous track"]=W("previous|last|back|before|again|replay"),["full screen"]=W("fullscreen|bigger|whole screen|entire screen|fill|big"),["exit full screen"]=W("fullscreen|smaller|windowed|shrink|full screen"),
        ["captions"]=W("caption|subtitle|subtitles|dialogue|words|saying|read|text"),["subtitles"]=W("caption|captions|subtitle|dialogue|words|saying|text"),
        ["filters"]=W("filter|narrow|only"),["sort by"]=W("sort|order|arrange|newest|oldest|cheapest"),["settings"]=W("setting|preferences|options|configure|change|adjust"),["preferences"]=W("settings|options"),
        ["history"]=W("visited|watched|went|been|earlier"),["bookmarks"]=W("bookmark|saved|favorites|favourites"),["library"]=W("saved|collection|playlists"),["more options"]=W("more|options|else|menu"),
        ["comments"]=W("comment|saying|think|replies|discussion"),["chapters"]=W("chapter|sections|parts"),["home"]=W("homepage|main|front|start|beginning"),["refresh"]=W("reload|latest|update|fresh|again|newer|current"),
        ["expand"]=W("open|more|bigger|unfold"),["collapse"]=W("close|smaller|fold|hide|less"),["sidebar"]=W("side|panel"),["details"]=W("more|info|information|about"),["preview"]=W("look|see|glance"),["theater mode"]=W("wide|wider|theatre|cinema|bigger")};
    static string[] W(string s)=>s.Split('|');
}
