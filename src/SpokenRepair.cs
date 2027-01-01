using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// Turns what was said into what was finally meant, before any command parser sees it.
// A spoken correction has three parts: the words being replaced, an edit phrase ("no wait",
// "I mean") and the replacement. The replacement is aligned to the slot it changes, and the
// rest of the request is kept. Quoted and dictated text is never edited. When the alignment is
// not certain the result is Unclear, which asks instead of acting.
internal static partial class SpokenRepair{
    internal enum Kind{
        Same,       // nothing to repair, use the words unchanged
        Rewritten,  // the same request without its hesitations or replaced words
        Replace,    // corrects the earlier request, which must stop first
        Withdrawn,  // the request was taken back
        Unclear,    // a correction that does not say what should change
        Unfinished  // the speaker paused before naming the target
    }
    internal readonly record struct Turn(Kind Kind,string Text);

    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Verb=@"(?:(?!(?:play store|start menu|search bar|focus assist|google (?:chrome|maps|drive|docs|play|photos|calendar))\b)(?:open|launch|start|show|close|exit|quit|switch|go|scroll|click|press|tap|select|choose|pick|play|pause|resume|stop|skip|mute|unmute|turn|set|raise|lower|increase|decrease|adjust|change|search|google|look|find|type|write|dictate|insert|enter|copy|paste|move|drag|drop|minimi[sz]e|maximi[sz]e|restore|reload|refresh|zoom|bring|pull|take|visit|rename|save|delete|remove|send|create|make|draw|read|undo|redo|hide|run|reopen|navigate|jump|head|put|swap|flip|focus|use|cancel|download|upload|install|enable|disable|volume(?= (?:up|down|to|at|\d))))";
    const string Dictation=@"(?:type|dictate|insert|write|enter|copy|paste|rename|say|send)";
    const string Lookup=@"(?:search|google|look (?:up|for)|find)";
    // Each lead-in consumes exactly one phrase. A second way to consume
    // please or just here doubles the failed parses for every repetition.
    const string Polite=@"(?:please |just |kindly |go ahead and |(?:can|could|would|will) you |i (?:want|need|would like) (?:you )?to |i'd like (?:you )?to |let's |first,? )*";
    const string Pausing=@"(?:um+|uh+|erm*|hmm+|mm+)";
    // "mm" is also a unit and "er" also a name. In a title or a search only a pause makes them hesitations.
    const string PausingInTitle=@"(?:um+|uh+|erm+|hmm+|mmm+|(?:er|mm)(?=[,.]))";
    const string Media=@"(?:play|watch|put on|listen to)";
    const string Correcting=@"(?:no+|nope|wait|hold on|hang on|actually|sorry|oops|whoops|my (?:bad|mistake)|i mean|i meant|(?:or )?rather|scratch that|strike that|correction)";
    const string EditWord=@"(?:"+Correcting+@"|"+Pausing+@"|i said|oh|well)";
    // Punctuation separates only when it ends a word, so ".NET" and "-2" stay whole.
    const string Gap=@"(?:[,.;:!?\u2026\u2014\u2013]+(?=\s|$)\s*|\s+[\u2014\u2013-]+(?:\s+|$)|\s+)";
    static readonly Regex Leading=new(@"^(?<edit>(?:"+EditWord+Gap+@")*(?:"+EditWord+@"|instead))(?=[\s,.;:!?\u2026\u2014\u2013]|$)",Opt);
    static readonly Regex Explicit=new(@"^(?:actually|no[, ]+i meant|correction|scratch that|instead)\b",Opt);
    static readonly Regex Inner=new(@"(?<gap>\s*[,.;:!?\u2026\u2014\u2013]+\s*|\s+-+\s+|\s+)(?<edit>(?:(?:or|but) )?(?:"+EditWord+Gap+@")*"+EditWord+@")(?=[\s,.;:!?\u2026\u2014\u2013]|$)",Opt|RegexOptions.RightToLeft);
    static readonly Regex Strong=new(@"\b(?:no+,? (?:wait|sorry|actually|i mean)|(?:wait|hold on|actually|sorry),? no|i mean|i meant|or rather|scratch that|strike that)\b",Opt);
    static readonly Regex TakesBack=new(@"^(?:please )?(?:(?:don'?t|do not|never)(?: (?:do|bother|"+Verb+@")(?: (?:it|that|this|anything|any of (?:it|that)))?(?: at all)?)?|never ?mind(?: (?:that|it))?|forget (?:about )?(?:it|that)|cancel(?: (?:that|it))?|stop(?: (?:it|that))?|leave it(?: alone)?|nothing|not (?:that|this|now)(?: one)?|no+)(?: please| now)?$",Opt);
    static readonly Regex Chatter=new(@"^(?:thanks|thank you|problem|worries|way|idea|kidding|good|great|fine|ok|okay|yes|yeah|yep|right|really|cool|nice|perfect|wow|what|huh|please|it|that|this|\w+ly)\b[\w ']{0,12}$|\b(?:i|you|we|they|he|she|it|that|this|there)(?:'(?:s|m|re|ve|d|ll)| (?:is|was|are|were|am|did|do|does|has|have|had|think|know|guess|can|could|should|would|will|looks?|sounds?|seems?))\b",Opt);

    const string Number=@"(?:\d{1,3}|(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|(?:one |a )?hundred)";
    // Values that can only stand for another value of the same kind.
    static readonly string[] Slots=[
        @"(?:first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|next|previous|other|\d{1,2}(?:st|nd|rd|th))",
        Number,@"(?:up|down)",@"(?:faster|slower)",@"(?:back|forward|forwards)",@"(?:left|right)",@"(?:top|bottom)",@"(?:in|out)(?=$| a (?:bit|little))"];

    // Questions about what happened, and reports of it, are conversation. They may contain
    // a complete command. Polite requests ("can you", "is there a way") are not included.
    static readonly Regex Conversation=new(@"^(?:(?:"+EditWord+@"|so|okay|ok|hey|and|but|orbit)[,.!]*\s+)*(?:why|who|whose|when|did|was|were|have|has|had|does|what (?:does|did|was|were|happens?|happened|would)|how (?:come|did|does)|(?:is|are) (?:the|my|that|this|those|these|it)|i (?:already |just |have |had |have already |was )*(?:opened|closed|clicked|scrolled|switched|typed|searched|muted|unmuted|launched|started|played|paused|saved|deleted|went|pressed|selected|said i)|(?!i\b|you\b)(?:(?:my|the|our|his|her|their) )?\w+(?: \w+)? (?:told|asked|said|says|reminded|wanted|wants) (?:me |us |you |that |to |i ))\b",Opt);
    internal static bool IsConversation(string text)=>PlainSpeech.Remark(text) || Conversation.IsMatch(Mask(text.Trim().Replace('\u2019','\'')).Text) || ReportsCommand(text);

    // "She said open Notepad" may lack both quotation marks and a pause.
    // A direct request can itself contain reported words as a title or payload.
    static readonly Regex Report=new(@"\w\s+(?:said|says?|told|asked|heard)[\s,:;.!""“'’]+"
        +@"(?:(?:me|us|you|that|to|hey|god ?view|orbit)[\s,:;.!""“'’]+)*"
        +Polite+@"(?:"+Verb+@"|quotedspan\d+x)\b",Opt);
    internal static bool ReportsCommand(string words){
        if(!Report.IsMatch(words))return false;
        string lead=Lead(words.Trim().Replace('\u2019','\''));
        return !Command(lead) && !Is(lead,"^"+Polite+Dictation+@"\b");
    }

    static readonly Regex Quoted=new("\"[^\"]*\"|\u201c[^\u201d]*\u201d",RegexOptions.CultureInvariant);
    static (string Text,List<string> Spans) Mask(string text){
        var spans=new List<string>();
        return (Quoted.Replace(text,m=>{spans.Add(m.Value);return "quotedspan"+(spans.Count-1)+"x";}),spans);
    }
    static string Restore(string text,List<string> spans){
        for(int i=0;i<spans.Count;i++)text=text.Replace("quotedspan"+i+"x",spans[i]);
        return text;
    }
    // One pair of quotation marks around the whole payload marks it as literal. It is not part of it.
    internal static string Unquote(string payload){
        var m=Rule("^(?:\"(?<q>[^\"]+)\"|\u201c(?<q>[^\u201c\u201d]+)\u201d)(?:[,.!? ]|\\b(?:please|for me|thanks|thank you)\\b)*$").Match(payload.Trim());
        return m.Success?m.Groups["q"].Value:payload;
    }
    // Words inside quotes are content, so they cannot turn a request into a discussion.
    internal static string OutsideQuotes(string text)=>
        text.IndexOfAny(['"','\u201c'])>=0 && Is(text.Trim(),"^"+Polite+@"(?:"+Dictation+"|"+Lookup+@")\b")?Quoted.Replace(text,"\"\""):text;

    // This grammar alone exceeds the shared regex cache. Keep only its fixed
    // rules here, never a request, a captured word, or a parsed result.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Regex> Rules=new(StringComparer.Ordinal);
    static Regex Rule(string pattern)=>Rules.GetOrAdd(pattern,static p=>new Regex(p,Opt));
    static bool Is(string text,string pattern)=>Rule(pattern).IsMatch(text);
    static string Swap(string text,string pattern,string to)=>Rule(pattern).Replace(text,to);
    static string Bare(string text)=>Swap(text.Trim(),"^"+Polite,"");
    // "Make that Paint" names a replacement. It is not an action of its own.
    static bool Command(string text)=>Is(text,"^"+Polite+@"(?!make that\b)"+Verb+@"\b");
    static string Trim(string text)=>text.Trim(' ',',','.','!','?',';',':','\u2026','\u2014','\u2013');

    const string Timing=@"(?:right |just )?(?:now|yet|today|tonight|anymore)";
    const string Asking=@"(?:(?:what|how)(?! about\b)(?:'s|'re)?(?! to\b)|who(?:'s)?|where(?:'s)?|when|why|which (?:is|are|one is)|(?:is|are|do|does|did|should|can|could|will|would) (?:i|we|it|this|that|there|they|he|she)|do you)\b";
    static readonly Regex Told=new("^"+Polite+@"(?:explain|summari[sz]e|tell me|describe|translate|remind me|help(?: me)?|give me|compare|calculate|teach me|convert|define|answer|repeat)\b(?: \S|$)",Opt);
    static readonly Regex Remark=new(@"^(?:about (?:that|this|it)|(?:one|another) (?:more|last|other|quick)? ?(?:thing|question))\b",Opt);
    // "Wait a second" asks for time. "Wait, the second" names a tab.
    static bool Pause(string edit,string rest,string prior)=>Is(edit,@"\b(?:wait|hold on|hang on|sorry)$") &&
        Is(Trim(rest),@"^(?:for |just )*(?:a|an|"+Number+@")(?: few| couple(?: of)?| more)? (?:sec(?:ond)?s?|min(?:ute)?s?|moments?|hours?|bit)(?: please)?$") &&
        !Is(Last(prior).Clause,@"\b(?:seconds?|minutes?|hours?)\b");
    // A new question or task after "actually" or "wait". It is not a new target for the earlier request.
    static bool Question(string edit,string body,string prior){
        // Songs and searches are often questions, so an outright "no" still corrects them.
        bool title=Is(Last(prior).Clause,"^"+Polite+"(?:"+Media+"|"+Lookup+@")\b");
        return Is(body,"^"+Asking) && !(title && Is(edit,@"\b(?:no+|nope|i mean|i meant|rather)\b") && !Is(body,@"\b(?:my screen|this (?:page|screen|window|video|button))\b"));
    }

    /// <param name="prior">The last spoken request, when it is recent enough to correct.</param>
    /// <param name="active">That request has not finished.</param>
    /// <param name="expected">The previous turn was taken back, so a bare target is its replacement.</param>
    internal static Turn Resolve(string words,string prior="",bool active=false,bool expected=false){
        if(string.IsNullOrWhiteSpace(words) || words.Length>400 || words.IndexOfAny(['\r','\n','\0'])>=0)return new(Kind.Same,words);
        // Spoken quotation marks protect their text from every later repair.
        string quoted=SpokenQuotes(words.Replace('\u2019','\''));
        bool marked=quoted!=words.Replace('\u2019','\'');
        var turn=Repair(marked?quoted:words,prior,active,expected);
        if(turn.Kind is not (Kind.Same or Kind.Rewritten or Kind.Replace))return turn;
        string text=turn.Text.Replace('\u2019','\''),ended=DictationEnding(text);
        if(ended!=text)return new(turn.Kind==Kind.Same?Kind.Rewritten:turn.Kind,ended);
        return marked && turn.Kind==Kind.Same?new(Kind.Rewritten,turn.Text):turn;
    }
    static Turn Repair(string words,string prior,bool active,bool expected){
        var same=new Turn(Kind.Same,words);
        if(string.IsNullOrWhiteSpace(words) || words.Length>400 || words.IndexOfAny(['\r','\n','\0'])>=0)return same;
        var (text,spans)=Mask(words.Trim().Replace('\u2019','\''));
        Turn Done(Kind kind,string value){
            value=Restore(value.Trim(),spans);
            return kind==Kind.Rewritten && value==words.Trim().Replace('\u2019','\'')?same:new(kind,value);
        }

        if(Dangling(prior) && Is(prior,"^"+Polite+Dictation+@"\b") && !TakesBack.IsMatch(Trim(text)))
            return new(Kind.Rewritten,Trim(prior)+" "+words.Trim());
        if((active || prior.Length>0) && TakenBack.Alone(text,active))return new(Kind.Withdrawn,"");
        var lead=Leading.Match(text);
        string edit=lead.Success?lead.Groups["edit"].Value:"";
        if(edit.Length>0 && Is(edit,@"\b(?:"+Correcting+@"|instead)\b")){
            bool stated=Explicit.IsMatch(text);
            string rest=Swap(text[lead.Length..],@"^[\s,:]+","");
            if(Is(rest,@"^[\s,:.!?;\u2026\u2014\u2013-]*$")){
                // Alone, "no" only answers something. "Actually" and "scratch that" always take it back.
                return stated || active || prior.Length>0?new(Kind.Withdrawn,""):same;
            }
            rest=Swap(rest,@"^(?:[.!?;\u2026\u2014\u2013]+\s+)+","");
            // "No problem" is not a correction, and "no refresh" means do not refresh.
            if(!stated && Is(edit,@"^no+$") && !Is(text,@"^no+\s*[,.;:!?\u2026\u2014\u2013]|^no+ (?:the|not|don't|do not)\b"))return same;
            if(TakesBack.IsMatch(Trim(rest)) || StopRequest.Enough(rest))return TakeBack(rest);
            if(Remark.IsMatch(rest))return same;
            if(Pause(edit,rest,prior))return active?new(Kind.Withdrawn,""):same;
            if(Is(rest,@"^(?:also|and)\b"))return Done(Kind.Rewritten,Swap(rest,@"^(?:also|and(?: also)?)[, ]+",""));
            var inner=Within(rest,spans);
            if(inner.Kind is Kind.Withdrawn or Kind.Unclear)return inner;
            string body=inner.Kind==Kind.Rewritten?inner.Text:rest;
            if(!IsConversation(body) && !Negative(body)){
                if(Command(body))return Done(Kind.Replace,Generic(prior,body,active)??body);
                if(prior.Length>0 && Told.IsMatch(body))return Done(Kind.Replace,body);
                if(!Question(edit,body,prior) && Continue(prior,body,active) is {} merged)
                    return merged.Kind==Kind.Rewritten?Done(Kind.Replace,merged.Text):stated?Done(Kind.Replace,body):merged.Kind==Kind.Unclear?merged:same;
            }
            // "Wait, why did you do that?" stops what is pending, then gets its answer.
            if(active && Is(edit,@"\b(?:wait|hold on|hang on)\b"))return Done(Kind.Replace,body);
            return stated || Negative(body) && Is(body,@"\b"+Verb+@"\b")?Done(Kind.Replace,body):same;
        }

        if(active && (TakesBack.IsMatch(Trim(text)) || StopRequest.Enough(text)))return TakeBack(text);
        var resolved=Within(text,spans);
        if(resolved.Kind is Kind.Withdrawn or Kind.Unclear)return resolved;
        string request=resolved.Kind==Kind.Rewritten?resolved.Text:text;
        if(Dangling(prior)){
            // The rest of a request that was paused before its target.
            if(!Command(request) || Is(prior,"^"+Polite+Lookup+@"\b"))
                return Done(Kind.Rewritten,Tidy(Trim(prior)+" "+request));
        }
        else if(prior.Length>0 && !Command(request) && !IsConversation(request)){
            var next=Rule(@"^(?:and then|and|then|also|now)[, ]+(?<rest>.+)$").Match(request);
            if(expected || next.Success){
                string part=next.Success?next.Groups["rest"].Value:request;
                if(Slot(Last(prior).Clause,Fragment(part)) is {Length:>0} step)return Done(expected?Kind.Replace:Kind.Rewritten,step);
            }
        }
        if(prior.Length>0 && Is(text,@"^not\b") && resolved.Kind==Kind.Rewritten && !Command(request) &&
           Continue(prior,request,active) is {Kind:Kind.Rewritten} instead)return Done(Kind.Replace,instead.Text);
        if(Command(request)){
            if(!Is(request,"^"+Polite+Dictation+@"\b")){
                // "Scroll down and then..." is complete up to the pause.
                string complete=Swap(request,@"[,\s]+(?:and then|then|and also|and)[\s,.\u2026]*$","");
                if(complete.Length<request.Length)return Dangling(complete)?new(Kind.Unfinished,Restore(complete,spans)):Done(Kind.Rewritten,complete);
                string plain=Swap(request,@",? instead[.!?]*$","");
                if(plain.Length<request.Length && !Is(request,"^"+Polite+Lookup+@"\b"))return Done(active?Kind.Replace:Kind.Rewritten,plain);
            }
            if(Dangling(request))return new(Kind.Unfinished,Restore(Trim(request),spans));
        }
        return resolved.Kind==Kind.Rewritten?Done(Kind.Rewritten,request):same;
    }

    // "Don't" and "don't open" may still be followed by the rest. Pass them on so that is held too.
    static Turn TakeBack(string text)=>Is(Trim(text),@"^(?:please )?(?:don'?t|do not|never(?! ?mind))(?! (?:do|bother)\b)\b")?new(Kind.Replace,Trim(text)):new(Kind.Withdrawn,"");
    // Speech that begins like a correction. Pending input waits until the rest is understood.
    internal static bool Interrupts(string words)=>TakenBack.Alone(words) || StopRequest.Enough(words) || Leading.Match(words.TrimStart()) is {Success:true} m && Is(m.Groups["edit"].Value,@"\b"+Correcting+@"\b");

    static bool Negative(string text)=>Is(text,@"^(?:please |just )*(?:don'?t|do not|never|not)\b");

    // Ends where a target has to follow. "Turn it on" and "scroll up" are complete.
    internal static bool Dangling(string text){
        text=Trim(text);
        if(text.Length==0 || !Command(text))return false;
        string request=Bare(text);
        if(Is(request,@"^(?:open|launch|switch|search|type|dictate|set|select|show me|pull up|bring up|look up|look for)$"))return true;
        if(Is(request,"^"+Dictation+@"\b"))return false;
        return Is(request,@" (?:the|a|an|my)$") || Is(request,@" (?:to|for|of|with|into|from)$") && !EndsWhole(request);
    }
    // "Show me what this is for" and "play the song I was listening to" already name their target.
    static bool EndsWhole(string request)=>
        Is(request,@"\b(?:what|who|whom|which|where|why|how)\b.* \S+ \S+$|\b(?:i|you|we|they|he|she)(?:'(?:m|re|ve|d|s))? \S+.* \S+$|\b(?:i|you|we|they|he|she) \w+ (?:to|for|with|from)$") &&
        !Is(request,@"\b(?:how|where|what|who) to$|\bhow\b.* (?:to|from)$|\b(?:want|need|have|like|going) to$") &&
        (!Is(request,@" of$") || Is(request,@"\b(?:made|composed|full|afraid|scared|proud|think|heard|capable) of$"));

    // Repairs contained in one utterance.
    static Turn Within(string text,List<string> spans){
        var same=new Turn(Kind.Same,text);
        if(IsConversation(text) || Is(text,@"^(?:what|where|how|which|if|suppose|imagine)\b"))return same;
        // "Click Library and scrap that" is over before it starts. "Scrap that, click Photos" goes on.
        string clean=Tidy(text);
        bool dictated=Is(clean,"^"+Polite+Dictation+@"\b");
        var words=TakenBack.Sort(text);
        if(TakenBack.In(text,words,Command) is {} back){
            // Words to type or to send may really end like this, so it asks.
            if(back.Length==0)return new(words is TakenBack.Words.Dictated or TakenBack.Words.Message?Kind.Unclear:Kind.Withdrawn,"");
            return Within(back,spans) is {Kind:not Kind.Same} again?again:back.Contains(TakenBack.Instead,StringComparison.Ordinal)?new(Kind.Unclear,""):new(Kind.Rewritten,Tidy(Trim(back)));
        }
        if(dictated){
            // Dictated words may well contain "no wait". Only a restarted command replaces them.
            var restart=Rule(@"^.*[,.;!?\u2026\u2014\u2013]\s*(?:"+EditWord+Gap+@")*"+Correcting+Gap+@"(?:please |just )?(?<again>(?:type|dictate|insert|write|enter)\s+\S.*)$").Match(text);
            if(restart.Success)return new(Kind.Rewritten,restart.Groups["again"].Value);
            // A dictation that ends by taking itself back could be either. Do not type it.
            foreach(Match edit in Inner.Matches(text)){
                string rest=Trim(text[(edit.Index+edit.Length)..]);
                if(Strong.IsMatch(edit.Groups["edit"].Value) && (TakesBack.IsMatch(rest) || rest.Length==0 && edit.Groups["gap"].Value.Trim().Length>0))
                    return new(Kind.Unclear,"");
            }
            return Lead(text) is var plain && plain!=text?new(Kind.Rewritten,plain):same;
        }
        bool lookup=Is(clean,"^"+Polite+Lookup+@"\b");
        foreach(Match edit in Inner.Matches(text)){
            string mark=edit.Groups["edit"].Value,head=text[..edit.Index],tail=text[(edit.Index+edit.Length)..];
            if(!Is(mark,@"\b"+Correcting+@"\b"))continue;
            bool paused=edit.Groups["gap"].Value.Trim().Length>0;
            if(!paused && (lookup || !Strong.IsMatch(mark)))continue;
            // The last correction applies to whatever the earlier ones produced.
            var before=Within(head,spans);
            if(before.Kind is Kind.Unclear)return before;
            if(before.Kind==Kind.Withdrawn)head="";else if(before.Kind==Kind.Rewritten)head=before.Text;
            tail=Trim(tail);
            // "No. Yes, open Paint" takes the no back.
            if(Rule(@"^(?:yes|yeah|yep)[,. ]+(?<rest>.+)$").Match(tail) is {Success:true} yes && Command(yes.Groups["rest"].Value))tail=yes.Groups["rest"].Value;
            if(tail.Length==0){
                if(Is(mark,@"^actually$"))return new(Kind.Rewritten,Tidy(head));
                return new(Kind.Withdrawn,"");
            }
            // "Click Library, wait, don't click Library" names what not to do. Nothing is left to do.
            if(TakesBack.IsMatch(tail) || Command(head) && Is(tail,@"^(?:please )?(?:don'?t|do not|never) "+Verb+@"\b[^,.;!?]*[.!]*$"))return new(Kind.Withdrawn,"");
            var replacement=Within(tail,spans);
            if(replacement.Kind is Kind.Withdrawn or Kind.Unclear)return replacement;
            if(replacement.Kind==Kind.Rewritten)tail=replacement.Text;
            head=Tidy(Trim(head));
            if(head.Length==0 || Is(head,"^"+Polite+"$"))return new(Kind.Rewritten,Tidy(tail));
            if(!Command(head) && !Negative(head))return same;
            if(Negative(head))return Command(tail)?new(Kind.Rewritten,Tidy(tail)):new(Kind.Unclear,"");
            // Without a pause, "no wait" may belong to a title. Only a restart or a matching value is a repair.
            if(!paused && !Command(tail) && string.IsNullOrEmpty(Slot(Last(head).Clause,Fragment(tail))))continue;
            return Merge(head,tail,true);
        }
        if(Rule(@"^(?<said>.+?)[,.;!?]\s*(?:and |but )?(?<back>[^,.;!?]+)[.!?]*$").Match(clean) is {Success:true} ending && Command(clean) &&
           Is(ending.Groups["back"].Value,@"^(?:please )?(?:never ?mind|forget (?:it|that)|(?:cancel|stop)(?: (?:it|that))?|don'?t(?: do (?:it|that))?)$"))return new(Kind.Withdrawn,"");
        // "Open Notepad, not now" puts it off. Without a pause those words may end a title.
        if(Command(clean) && !lookup && Is(clean,"(?:[,.;!?]"+(Is(clean,"^"+Polite+Media+@"\b")?"":"|\\w")+@")\s+(?:but )?not "+Timing+"[.!?]*$"))return new(Kind.Withdrawn,"");
        // "The sixth tab, not the sixth, the fifth" takes back what was just said and names its replacement.
        var retold=Rule(@"^(?<head>[^,]+), (?:no,? )?not (?<drop>[^,]{1,60}), (?:but |just |make (?:it|that) )?(?<keep>[^,]+)$").Match(clean);
        if(retold.Success && Command(clean) && !lookup){
            string head=retold.Groups["head"].Value,drop=Swap(Fragment(retold.Groups["drop"].Value),@"^(?:the|my) | ones?$",""),keep=Trim(retold.Groups["keep"].Value);
            // Only what the request really contained can be exchanged. Otherwise both halves disagree.
            if(Contrast(retold,spans).Kind==Kind.Unclear ||
                !new Regex(@"(?<![\w-])"+Regex.Escape(drop)+@"(?![\w-])",Opt).IsMatch(Last(head).Clause))return new(Kind.Unclear,"");
            return Merge(head,keep,true);
        }
        // "The third, not the second" and "not the second, the third" name what is rejected.
        var contrast=Rule(@"^(?<keep>[^,]+), (?:and )?not (?<drop>[^,]{1,60})$").Match(clean);
        if(contrast.Success && Command(clean) && !lookup){
            // A repeated phrase can be the title itself ("play Sorry, Not Sorry").
            if(Is(clean,"^"+Polite+Media+@"\b") && Trim(contrast.Groups["keep"].Value).EndsWith(" "+Trim(contrast.Groups["drop"].Value),StringComparison.OrdinalIgnoreCase))return same;
            return Contrast(contrast,spans);
        }
        contrast=Rule(@"^not (?!"+Verb+@"\b)(?<drop>[^,.]{1,60})[,.] (?:but )?(?<keep>[^,]+)$").Match(clean);
        if(contrast.Success)return Contrast(contrast,spans);
        // One rejected action followed by one wanted action. A list under the negation stays rejected.
        contrast=Rule(@"^(?:i said )?"+Polite+@"(?:don'?t|do not|never) (?!disturb\b)(?<drop>[^,.]{1,80})(?:[,.;]| but)+ (?:but |instead,? |just |please )*(?<keep>"+Verb+@"\b[^,;]*)$").Match(clean);
        if(contrast.Success && !Is(contrast.Groups["keep"].Value,@"\b(?:or|nor|either)\b"))return Contrast(contrast,spans,explicitActions:true);
        // "Open Notepad but don't type anything". Opening it cannot break the restriction.
        contrast=Rule(@"^(?<keep>"+Polite+@"(?:open|launch|start|show|go|switch|scroll)\b[^,]*?),? but (?:please )?(?:don'?t|do not|without) (?<drop>type|write|typing|writing|click|clicking|press|pressing|scroll|scrolling|touch|touching|do|doing)\b[^,]*$").Match(clean);
        if(contrast.Success && !Regex.IsMatch(contrast.Groups["keep"].Value,@"\b(?:and|then)\b|\b"+Regex.Escape(contrast.Groups["drop"].Value),Opt))return new(Kind.Rewritten,contrast.Groups["keep"].Value);
        return clean==text?same:new(Kind.Rewritten,clean);
    }

    // Compare the two targets before discarding a negation. Use these keys only to
    // refuse an ambiguous edit. A clear replacement keeps its original wording.
    static Turn Contrast(Match change,List<string> spans,bool explicitActions=false){
        string keep=change.Groups["keep"].Value,drop=change.Groups["drop"].Value;
        const string destination=@"^send (?:it )?to ";
        bool recipients=explicitActions && (Is(keep,destination) || Is(drop,destination));
        if(recipients && (!Is(keep,destination) || !Is(drop,destination)))return new(Kind.Unclear,"");
        string TargetKey(string phrase){
            string text=Bare(Trim(phrase)).ToLowerInvariant();
            // "Send it to Anna" names Anna as the destination. Compare the two
            // destinations even when only one half includes the word "it".
            text=Swap(text,recipients?destination:"^"+Verb+@"\s+(?:(?:over |back )?to )?","");
            text=Swap(text,@"^(?:the|my|a|an) |(?:,? (?:instead|please|for me|thanks|thank you))+$","");
            if(recipients && Is(text,@"\b(?:"+Verb+@"|and|then|or|but|also|instead|never|not)\b"))return "";
            // Distinct quote placeholders can name the same target. Only unmask the
            // comparison key so literal text never goes back through the command grammar.
            if(spans.Count!=0)text=Unquote(Restore(text,spans)).Trim().ToLowerInvariant();
            if(recipients && (!Is(text,@"^[\p{L}\p{M}\d'-]+(?: [\p{L}\p{M}\d'-]+){0,4}$") ||
                Is(text,@"^(?:(?:the )?other|him|her|me|you|us|anyone|anybody|everyone|everybody|someone|somebody|nobody|no one|one|there)\b")))return "";
            if(Is(text,@"^(?:it|that|this|those|these|them|one i (?:said|meant))\b"))return "";
            text=Swap(text,@"^tab (?:number )?| (?:tab|ones?)$|(?<=\d)(?:st|nd|rd|th)\b","");
            return text switch{
                "one" or "first"=>"1","two" or "second"=>"2","three" or "third"=>"3","four" or "fourth"=>"4",
                "five" or "fifth"=>"5","six" or "sixth"=>"6","seven" or "seventh"=>"7","eight" or "eighth"=>"8",
                "nine" or "ninth"=>"9","ten" or "tenth"=>"10",_=>text
            };
        }
        string a=TargetKey(keep),b=TargetKey(drop);
        // A refused gesture may be vague when the replacement is self-contained.
        // Keep a narrow set of changes that retain the same implicit object.
        if(explicitActions && !recipients && b.Length==0){
            string rejected=Trim(drop).ToLowerInvariant(),wanted=Trim(keep).ToLowerInvariant();
            if(Is(rejected,@"^(?:click|press|tap) (?:that|it|this)$") &&
                 (Is(wanted,@"^scroll (?:up|down)$") ||
                  a.Length>0 && Is(wanted,@"^(?:click|press|tap) ") && !Is(wanted,@"\b(?:then|and|but|don'?t|not|never)\b")) ||
               rejected=="send it" && Is(wanted,@"^save it as (?:a )?draft$") ||
               rejected=="mute it" && wanted=="turn it down")return new(Kind.Rewritten,keep);
        }
        if(a.Length==0 || b.Length==0 || a.Replace(" ","")==b.Replace(" ","") ||
           (" "+a+" ").Contains(" "+b+" ") || (" "+b+" ").Contains(" "+a+" "))return new(Kind.Unclear,"");
        return new(Kind.Rewritten,keep);
    }

    static (string Before,string Clause,bool Open) Last(string request){
        var open=Rule(@"[,\s]+(?:and then|then|and)[\s,]*$").Match(request);
        if(open.Success)request=request[..open.Index];
        var joins=Rule(@"\s*[,;]?\s+(?:and then|then|and)\s+(?=(?:please |just )?"+Verb+@"\b)|[,;.]\s+(?=(?:then |please |just )?"+Verb+@"\b)").Matches(request);
        if(joins.Count==0)return ("",Trim(request),open.Success);
        int at=joins[^1].Index+joins[^1].Length;
        return (request[..at],Trim(request[at..]),open.Success);
    }
    static string Fragment(string text)=>Swap(Swap(Trim(text),@"^(?:just |please |to |(?:what|how) about |make (?:that|it) (?=(?:the |my |a )?\w)|(?:i (?:want|need)|i'd like|let's (?:do|try)|try|do) (?=the\b))+",""),@"(?:,? (?:instead|please|then|thanks))+$","");

    internal static bool BareSlot(string words)=>IsSlot(Fragment(words));
    static bool IsSlot(string part)=>Slots.Any(s=>Is(part,@"^(?:the |my )?"+s+@"(?: ones?)?$"));
    // A generic verb only repeats the action: "scroll up, actually go down".
    static string? Generic(string prior,string body,bool active){
        if(prior.Length==0)return null;
        var m=Rule(@"^(?:go|do|try|use|pick|make it|turn it)(?: to)? (?<rest>.+)$").Match(Bare(body));
        if(!m.Success)return null;
        var (before,clause,_)=Last(prior);
        return Slot(clause,Fragment(m.Groups["rest"].Value)) is {Length:>0} step?(active?before:"")+step:null;
    }
    static Turn Merge(string head,string tail,bool active){
        var (before,clause,open)=Last(head);
        if(Is(tail,@"^(?:also|and then|and|then) "))return new(Kind.Rewritten,Tidy(head+" and then "+Swap(tail,@"^(?:also|and then|and|then) ","")));
        if(Generic(head,tail,active) is {} aligned)return new(Kind.Rewritten,Tidy(aligned));
        if(Command(tail)){
            string restart=Tidy(Swap(Swap(tail,@"^("+Verb+@"),\s+","$1 "),@"(?:,? instead)$",""));
            string First(string s)=>Rule(@"^\w+").Match(Bare(s)).Value.ToLowerInvariant();
            if(open || before.Length==0)return new(Kind.Rewritten,restart);
            if(First(clause)==First(restart))return new(Kind.Rewritten,Tidy(before+restart));
            return Is(tail,@"^just ")?new(Kind.Rewritten,restart):new(Kind.Unclear,"");
        }
        if(IsConversation(tail))return new(Kind.Unclear,"");
        return Continue(head,tail,active)??new(Kind.Unclear,"");
    }
    // Put a bare replacement into the last step of a request. Null when it is not a replacement.
    static Turn? Continue(string prior,string body,bool active){
        if(prior.Length==0)return null;
        if(Dangling(prior))return new(Kind.Rewritten,Tidy(Trim(prior)+" "+body));
        string part=Fragment(body);
        if(part.Length==0 || !Command(prior))return null;
        var (before,clause,open)=Last(prior);
        if(open)return new(Kind.Unclear,"");
        string? step=Slot(clause,part);
        if(step=="")return new(Kind.Unclear,"");
        if(step==null){
            if(IsSlot(part))return null;
            if(Chatter.IsMatch(part))return active?new(Kind.Unclear,""):null;
            step=Target(clause,part);
            if(step==null)return new(Kind.Unclear,"");
        }
        return new(Kind.Rewritten,Tidy((active?before:"")+step));
    }
    // Null when the replacement is not of a kind this step contains, empty when it fits more than one place.
    static string? Slot(string clause,string part){
        foreach(string slot in Slots){
            var value=Rule(@"^(?<det>the |my )?(?<value>"+slot+@")(?!\w)(?<rest>(?: [\w%']+){0,3} ?%?)$").Match(part);
            if(!value.Success)continue;
            var places=Rule(@"(?<![\w-])(?<det>the |my )?(?<value>"+slot+@")(?![\w-])").Matches(clause)
                .Where(m=>!Is(clause[..m.Index],@"(?:\b(?:this|that|the|which|"+Slots[0]+@")) $")).ToArray();
            if(places.Length==0)continue;
            if(places.Length>1)return "";
            var at=places[0];
            string after=clause[(at.Index+at.Length)..],rest=value.Groups["rest"].Value.Trim();
            if(rest is not ("" or "one" or "ones") && !after.TrimStart().StartsWith(rest,StringComparison.OrdinalIgnoreCase))after=" "+rest;
            string det=value.Groups["det"].Success?value.Groups["det"].Value:at.Groups["det"].Value;
            return clause[..at.Index]+det+value.Groups["value"].Value+after;
        }
        return null;
    }
    static string? Target(string clause,string part){
        string place="";
        if(Rule(@"^(?<name>[^,]+), (?<place>(?:on|in|from) .+)$").Match(part) is {Success:true} moved){part=moved.Groups["name"].Value;place=" "+moved.Groups["place"].Value;}
        if(part.Contains(',') || part.Split(' ').Length>6 || Is(part,@"\bones?\b"))return null;
        var named=Rule(@"^(?<lead>.* (?:for|about|called|named|titled) )(?<old>.+?)(?<place> (?:on|in) (?:youtube|google|wikipedia|github|reddit|amazon|bing|spotify|netflix|this \w+|the (?:web|internet|page|site)))?$").Match(clause);
        var direct=Rule("^(?<lead>"+Polite+@"(?:open(?: up)?|launch|start|show(?: me)?|close|switch(?: over)?(?: to)?|go(?: over| back)? to|visit|play|select|click(?: on)?|pull up|bring up|take me to|look up|google) (?:the |my )?)(?<old>(?:(?! (?:on|in|into|at|from|with|onto) ).)+)$").Match(clause);
        var m=named.Success?named:direct;
        if(!m.Success)return null;
        string lead=m.Groups["lead"].Value;
        if(Is(part,@"^(?:the|my|a) "))lead=Swap(lead,@"(?:the|my|a) $","");
        return lead+part+(place.Length>0?place:Is(part,@" (?:on|in) ")?"":m.Groups["place"].Value);
    }

    // Lead-in words before an actual request.
    static string Lead(string text){
        for(int i=0;i<6;i++){
            string next=Swap(text,@"^(?:"+Pausing+@"|so|like|okay|ok|alright|all right|well|yeah|yep|hey|oh|basically|let'?s see|let me see|now|also|maybe|you know|i guess|i said)(?:\s*[,.\u2026]+\s*|\s+)(?=(?:"+Pausing+@"|so|like|okay|ok|alright|well|yeah|hey|basically|maybe|you know|please|just|let'?s see|i (?:want|need|actually|really|just)|i'd like|(?:can|could|would|will) you|"+Verb+@")\b)","");
            next=Swap(next,@"^((?:(?:can|could|would|will) you|i))(?:[,\s]+(?:maybe|like|just|possibly|kindly|actually|really|basically|"+Pausing+@"))+[,\s]+(?=(?:please|want|need|would like|"+Verb+@")\b)","$1 ");
            if(next==text)break;
            text=next;
        }
        return text;
    }
    // Remove hesitation and restarted words. A search or a name can repeat a word on purpose,
    // so only words that carry structure are collapsed.
    static readonly Regex OwnText=new(@"^(?<head>.+?(?:[,;.]|\b(?:and|then))\s+(?:(?:"+Pausing+@"|like|also|then|please)[\s,]+)*)(?<own>(?:type|dictate|remind me)\s+\S.*)$",Opt);
    static readonly string Structure=@"and|(?:can|could|would|will) you|i want to|go to|switch to|on|in|this|that|then|up|down|left|right|back|tabs?|window|page|please|"+Slots[0]+"|"+Verb;
    static Regex RepeatWords(string words)=>new(@"(?<![\w'])("+words+@")(?:\s+\1(?![\w']))+",Opt);
    static readonly Regex RepeatedAnd=RepeatWords("and"),RepeatedStructure=RepeatWords(Structure);
    static Regex Pauses(string words)=>new(@"\s*,?\s*(?<![\w'])(?!mm\b(?<=(?:\d|\b"+Number+@") mm))"+words+@"\b[,.]*\s+(?!"+Correcting+@"\b)",Opt);
    static readonly Regex TitlePause=Pauses(PausingInTitle),CommandPause=Pauses(Pausing);
    static string Tidy(string text){
        string original=text;
        // "Open Notepad and type um hello": what a later request types or remembers is the person's own text.
        if(OwnText.Match(text) is {Success:true} own && !Is(text,"^"+Polite+Dictation+@"\b") && !Is(text,"^"+Polite+Lookup+@"\b")){
            string tidy=Tidy(own.Groups["head"].Value).TrimEnd()+" "+own.Groups["own"].Value;
            return tidy==original?original:tidy;
        }
        text=Swap(text,@"(?<=\w)\s*(?:\.{2,}|\u2026)\s*(?="+Correcting+@"\b)",", ");
        text=Swap(text,@"(?<=\w)\s*(?:\.{2,}|\u2026)\s*(?=\w)"," ");
        text=Lead(text);
        if(Is(text,"^"+Polite+Dictation+@"\b"))return text;
        bool lookup=Is(text,"^"+Polite+Lookup+@"\b"),media=Is(text,"^"+Polite+Media+@"\b");
        text=(lookup || media?TitlePause:CommandPause).Replace(text," ").Trim();
        text=Lead(text);
        lookup=Is(text,"^"+Polite+Lookup+@"\b");media=Is(text,"^"+Polite+Media+@"\b");
        if(!lookup)text=Swap(text,@"\s*,\s*(?:like|you know|basically|i guess|maybe|well)\s*,\s*"," ");
        // A restarted request for one fixed target is one request. Stepping twice can be meant.
        if(!lookup)text=Swap(text,@"^("+Polite+@"(?:open|launch|switch to|go to|show)\b(?:(?!\b(?:next|previous|other|another|new|back)\b)[^.!?,])+)(?:[.!?,]+\s*\1)+(?=[.!?,]*$)","$1");
        text=Swap(text,@"(?<![\w'])(the|a|an|to|my|for|of)(?:[\s,]+\1(?![\w']))+","$1");
        // Titles repeat words: "play turn turn turn".
        if(media)text=Swap(text,"^("+Polite+@")(play|watch)(?:\s+\2)+(?=\s)","$1$2");
        text=(lookup || media?RepeatedAnd:RepeatedStructure).Replace(text,"$1");
        if(!lookup)text=Swap(text,@",\s*(?:you know|i guess|i think|or something|or whatever)[.!?]*$","");
        // The reason for closing or deleting something is not part of the request.
        text=Swap(text,"^("+Polite+@"(?:close|exit|quit|delete|remove)\b[^,.;!?]+)[,.;]\s*(?:because |'?cause |since )?(?:i|we) (?:don'?t|do not) (?:need|want|use) (?:it|this|that|them)(?: (?:anymore|any more|any longer|now|right now))?[.!]*$","$1");
        return text==original?original:text.Trim();
    }
}

// A request that the same breath takes back: "click Library and scrap that", "click Library actually don't".
// Speech is often written without its pauses, so the words themselves have to tell.
internal static class TakenBack{
    // Who chose the last words: the person asking, or a title, a search, a reminder, a text.
    internal enum Words{Request,Title,Sought,Message,Dictated}
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Pause=@"\s*(?:[,.;:!?\u2026\u2014\u2013]+(?=\s)|\s-+(?=\s))\s*(?:(?:and|but|or|then) )?";
    const string Joined=@" (?:and|but)(?: then)? ";
    const string Turn=@"(?:(?:oh|no+|nope|wait|hold on|hang on|hmm+|um+|uh+|ah|sorry|actually|well|okay|ok|you know what|on second thoughts?)[,.\u2026]* )";
    const string Drop=@"(?:(?:never ?min[de]|nvm)(?: (?:that|it|all that|about (?:it|that)))?|forget (?:about )?(?:it|that)|(?:scrap|scratch|strike|scrab|scrub|scraped|scrapped|scratched|crap) (?:that|dat|it|all that))";
    const string Dont=@"(?:(?:don'?t|do not)(?: (?:do (?:it|that|this|anything)|bother))?)";
    // Can only mean the request itself, also in the middle of a sentence without any pause.
    const string Sure=@"(?:"+Turn+"+(?:"+Drop+"|"+Dont+"|cancel (?:it|that)|no+|stop(?: (?:it|that))?)|"+Turn+"*(?:(?:scrap|scratch|strike|scrab|scrub|scraped|scrapped|scratched|crap) (?:that|dat|all that)|i(?:'ve| have)? changed my mind|i take (?:that|it) back|(?:forget|ignore|disregard) (?:that )?(?:i (?:just )?said (?:that|it|anything)|what i (?:just )?said)|disregard that))";
    // In the middle "no, don't close it" goes on, so "don't" needs its own pause there.
    const string Middle=@"(?:"+Turn+"*(?:"+Drop+@"|i(?:'ve| have)? changed my mind|i take (?:that|it) back|disregard that)|"+Turn+"+(?:"+Dont+@"|cancel (?:it|that))(?=[,.;:!\u2026]))";
    // With nothing running, "never mind" and "stop" may be about a timer or a checklist. Those have their own answer.
    const string Late=@"(?:"+Turn+@"*(?:(?:scrap|scratch|strike|scrab|scrub|scraped|scrapped|scratched|crap) (?:that|dat|all that)|i(?:'ve| have)? changed my mind|i take (?:that|it) back|disregard that))";
    // After a pause these take a request back too. Without one they may belong to it.
    const string Paused=@"(?:"+Turn+"*(?:"+Drop+"|"+Dont+@"|please don'?t|(?:drop|skip|ignore|leave|cancel) (?:it|that)|leave it alone|call (?:it|that) off|(?:just |i'?m )?(?:just )?kidding|maybe not|let'?s not|no thanks?(?: you)?|(?:i )?changed my mind|(?:i )?take (?:that|it) back|i (?:don'?t|do not) want (?:that|it|to)(?: anymore)?|i didn'?t mean (?:that|it|to)|(?:that|it) was a mistake|not (?:that|this)(?: one)?))";
    const string Tail=@"(?: (?:please|now|thanks|thank you|sorry|okay|ok|for now))*[\s.!\u2026]*$";
    // Nothing new is asked: "no, don't close it", "scrap that, keep it open".
    static readonly Regex Kept=new(@"^(?:please |just )*(?:(?:don'?t|do not|never) \w+ (?<what>.+?)|(?:keep|leave) (?:it|that|this|them)\b.*)"+Tail,Opt);
    static readonly Regex Refused=new("^(?<said>.+?)(?:"+Pause+"|"+Joined+"| )(?:"+Turn+"+(?=(?:please |just )*(?:don'?t|do not|never) )|"+Turn+"*(?:"+Drop+@"|i(?:'ve| have)? changed my mind)[,.;:!\u2026]* )(?<rest>(?:please |just )*(?:don'?t|do not|never|keep|leave) .+)$",Opt);
    // A finished request, also with a verb that is not on the list: "send it", "buy this".
    static readonly Regex Single=new("^(?:please )?(?:mute|unmute|pause|resume|undo|redo|refresh|reload|save|copy|paste|minimize|maximize|shutdown|restart|reboot)(?:"+Pause+"|"+Joined+"| )"+Turn+"*(?:"+Drop+"|"+Dont+")"+Tail,Opt);
    static readonly Regex Whole=new(@"\b(?:it|this|that|these|those|them)$|"+Ask+@"(?:buy|order|pay|book|submit|shut|restart|reboot|empty|sign|log|power|lock|uninstall|format|wipe|erase|reset)\b.* ",Opt);
    static readonly Regex EndBare=new("^(?<said>.+?) (?:"+Turn+"*(?:(?:cancel|ignore) that|maybe not|just kidding)|actually not)"+Tail,Opt);
    // "Open the album Nevermind" and "click the button called forget it" name what they want.
    static readonly Regex Named=new(@"(?:^(?:(?:please|just|orbit|now|can|could|will|would|you|hey|okay|ok)[, ]+)*[\w']+|\b(?:called|named|titled|labell?ed|says|saying|reads|reading|with|album|song|track|playlist|the|a|an|my|your|on|to|for|of|in|at|by|from|and|or|then|how|you|i|we|they|he|she|people|to not|not|don'?t|never|said))$",Opt);
    static readonly Regex Moving=new(@"^(?:please |just )*(?:drag|pick|grab|hold|move|pull|carry)\b",Opt);
    static readonly Regex EndSure=new("^(?<said>.+?)(?:"+Pause+"|"+Joined+"| )(?:"+Sure+")"+Tail,Opt);
    static readonly Regex EndJoined=new("^(?<said>.+?)(?:"+Joined+"| )(?<back>"+Drop+"|"+Dont+")"+Tail,Opt);
    static readonly Regex EndPaused=new("^(?<said>.+?)"+Pause+"(?<back>"+Sure+"|"+Paused+")"+Tail,Opt);
    // "Close this tab, I don't want it" and "undo that, it was a mistake" say why, and take nothing back.
    // "Close the window, I don't want that" can mean either, so nothing is closed.
    static readonly Regex Rid=new(Ask+@"(?:close|quit|exit|delete|remove|trash|discard|clear|empty|uninstall|cancel|stop|skip|mute|hide|minimi[sz]e|dismiss|turn (?:it |that |this |the [\w' ]+ )?off|turn off|switch off|disable|get rid of|take (?:it|that|this) (?:off|out|away))\b",Opt);
    static readonly Regex Reason=new(@"^(?:"+Turn+@"*(?:i (?:don'?t|do not) want (?:it|(?:it|that) anymore)))$",Opt);
    static readonly Regex Back=new(Ask+@"(?:undo|revert|go back)\b",Opt);
    static readonly Regex Slip=new(@"^(?:"+Turn+@"*(?:i (?:don'?t|do not) want (?:that|it)(?: anymore)?|i didn'?t mean (?:that|it|to)|(?:that|it) was a mistake))$",Opt);
    static readonly Regex MidPaused=new("^(?<said>.+?)"+Pause+Middle+@"(?:[,.;:!\u2026\u2014\u2013]+\s*| )(?:(?:and|but|just|instead|please|then|let'?s)[, ]+)*(?<rest>.+)$",Opt);
    static readonly Regex MidSure=new("^(?<said>.+?)(?:"+Joined+"| )"+Middle+@"(?:[,.;:!\u2026\u2014\u2013]+\s*| )(?:(?:and|but|just|instead|please|then|let'?s)[, ]+)*(?<rest>.+)$",Opt);
    // "Click library, scrap that, photos": a pause on both sides, and then no request of its own.
    static readonly Regex Other=new("^(?<said>.+?)"+Pause+"(?:"+Turn+"*(?:"+Drop+@"|i(?:'ve| have)? changed my mind|i take (?:that|it) back|disregard that))[,.;:!\u2026\u2014\u2013]+\s*(?<rest>.+)$",Opt);
    static readonly Regex Piece=new(@"^(?!(?:thanks|thank you|okay|ok|sorry|fine|good|it|that|this|please|yes|no|never|don'?t|keep|leave)\b)(?!.*\b(?:i|you|we)\b)(?!.*'(?:s|ll|m|re|ve|d)\b)(?:[\w'-]+)(?: [\w'-]+){0,3}[.!]*$",Opt);
    // "Don't close Excel" after "close Word, scrap that" takes the first one back too.
    static readonly Regex Ends=new(@"^(?:please |just )*(?:don'?t|do not|never)\b",Opt);
    internal const string Instead=", no wait, ";
    static readonly Regex Only=new("^(?:and |but |please )*(?:"+Late+"|"+Turn+"*"+Drop+")"+Tail,Opt);
    static readonly Regex OnlyLate=new("^(?:and |but |please )*"+Late+Tail,Opt);

    const string Ask=@"^(?:(?:please|just|orbit|now|then|and|so|hey|okay|ok|can you|could you|will you|would you|can i|i want to|i want you to|i need you to|let'?s|go ahead and)[, ]+)*";
    internal static Words Sort(string text)=>
        Regex.IsMatch(text,Ask+@"(?:type|dictate|insert|write|enter|say)\b",Opt)?Words.Dictated:
        Regex.IsMatch(text,Ask+@"(?:tell|ask|message|text|email|reply|answer|post(?! (?:it|this|that)\b)|tweet|note|comment|call|name|rename)\b|"+Ask+@"send (?!(?:it|this|that|the|my)\b(?: [\w']+){0,3}?(?:[,.;:!\u2026]| [\u2014\u2013-]| (?:and|but|no|oh|wait|actually|sorry|hold|cancel|ignore|maybe|just|never ?min[de]|nvm|forget|disregard|scrap(?:p?ed)?|scratch(?:ed)?|strike|scrab|scrub|crap|don'?t|do not|i|on)\b))",Opt)?Words.Message:
        Regex.IsMatch(text,Ask+@"(?:search|google|look (?:up|for)|find|remind|remember|set (?:a|an|the|my) (?:reminder|timer|alarm)|show me|what|how|why|who|where|when|which|translate|explain|define|spell|read)\b",Opt)?Words.Sought:
        Regex.IsMatch(text,Ask+@"(?:play|watch|put on|listen to)\b",Opt)?Words.Title:Words.Request;
    static readonly Regex Marked=new("^(?<said>.+?)(?:"+Pause+"|"+Joined+@"| )(?:(?:oh|no+|sorry)[, ]+)*(?:actually|wait|hold on|hang on|on second thoughts?)[,. ]+(?:(?:no+|wait|actually)[,. ]+)*"+Drop+Tail,Opt);

    // Most requests hold none of these words, and then nothing else is looked at.
    static readonly Regex Hint=new(@"\b(?:never ?min[de]|nvm|forget|scrap(?:p?ed)?|scratch(?:ed)?|strike|scrab|scrub|crap|don.?t|do not|cancel|no+|nope|not|stop|mind|back|ignore|disregard|drop|skip|leave|call|kidding|want|mean|mistake)\b",Opt);
    static string Plain(string text)=>Regex.Replace(text.Trim().Replace('\u2019','\''),@"\s+"," ");
    // The whole utterance, about the request before it.
    internal static bool Alone(string text,bool running=true)=>text.Length<=80 && Hint.IsMatch(text) && (running?Only:OnlyLate).IsMatch(Plain(text));

    // Null when nothing was taken back, empty when all of it was, otherwise the request that replaces it.
    internal static string? In(string text,Words kind,Func<string,bool> command){
        if(text.Length>400 || !Hint.IsMatch(text) || text.TrimEnd().EndsWith('?'))return null;
        text=Plain(text);
        if(kind==Words.Dictated)return EndPaused.Match(text) is {Success:true} typed && Regex.IsMatch(typed.Groups["back"].Value,"^(?:"+Sure+")$",Opt)?"":null;
        bool Asked(Match m)=>m.Success && Regex.Replace(m.Groups["said"].Value,@"[\s\p{P}]+$","") is {Length:>0} said && !Named.IsMatch(said);
        if(EndPaused.Match(text) is {Success:true} paused && paused.Groups["said"].Value.Contains(' ') &&
           !(Rid.IsMatch(paused.Groups["said"].Value) && Reason.IsMatch(paused.Groups["back"].Value) || Back.IsMatch(paused.Groups["said"].Value) && Slip.IsMatch(paused.Groups["back"].Value)) &&
           !(Moving.IsMatch(text) && Regex.IsMatch(paused.Groups["back"].Value,"^(?:drop|leave)",Opt)))return "";
        if(Single.IsMatch(text))return "";
        if(kind!=Words.Message && Asked(Marked.Match(text)))return "";
        if(kind is Words.Request or Words.Title && Asked(EndSure.Match(text)))return "";
        if(kind==Words.Request && EndJoined.Match(text) is {} joined && Asked(joined) && (command(joined.Groups["said"].Value) || Whole.IsMatch(joined.Groups["said"].Value)))return "";
        if(kind==Words.Request && EndBare.Match(text) is {} bare && Asked(bare) && (command(bare.Groups["said"].Value) || Whole.IsMatch(bare.Groups["said"].Value)))return "";
        if(kind==Words.Request && Refused.Match(text) is {} refused && Asked(refused) && (command(refused.Groups["said"].Value) || Whole.IsMatch(refused.Groups["said"].Value)) &&
           Kept.Match(refused.Groups["rest"].Value) is {Success:true} kept &&
           (kept.Groups["what"].Value is "" or "it" or "that" or "this" or "them" || refused.Groups["said"].Value.TrimEnd(' ',',','.').EndsWith(" "+kept.Groups["what"].Value,StringComparison.OrdinalIgnoreCase)))return "";
        if(MidPaused.Match(text) is {Success:true} mid && mid.Groups["said"].Value.Contains(' ') && command(mid.Groups["rest"].Value))return mid.Groups["rest"].Value;
        if(kind==Words.Request && MidSure.Match(text) is {Success:true} run && Asked(run) && command(run.Groups["rest"].Value))return run.Groups["rest"].Value;
        if(kind is Words.Title or Words.Sought && MidSure.Match(text) is {Success:true} same && Asked(same) &&
           same.Groups["rest"].Value.Split(' ')[0].Equals(same.Groups["said"].Value.Split(' ')[0],StringComparison.OrdinalIgnoreCase))return same.Groups["rest"].Value;
        // One or a few words name another target. Anything else says why, and nothing is left to do.
        if(kind==Words.Request && Other.Match(text) is {Success:true} other && Asked(other) && command(other.Groups["said"].Value) && (!Kept.IsMatch(other.Groups["rest"].Value) || Ends.IsMatch(other.Groups["rest"].Value)))
            return Piece.IsMatch(other.Groups["rest"].Value) || Ends.IsMatch(other.Groups["rest"].Value)?other.Groups["said"].Value+Instead+other.Groups["rest"].Value:"";
        return null;
    }
}
