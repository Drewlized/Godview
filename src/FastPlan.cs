using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// One press of a named control, and what should be on the screen afterwards.
// Expect is empty when any change will do. Then the step is never "confirmed".
internal sealed record FastStep(string Label,string Expect="",bool Gone=false,int WaitMs=5000);
// The task is over when everything the person asked for was pressed, never because a planner says so.
internal sealed record FastPlan(IReadOnlyList<FastStep> Steps);

// Person: only the person does this step. Skipped and AlreadyDone stay inside the loop.
internal enum FastWhy{None,NotAsked,Approval,BadPlan,Ambiguous,NotFound,NoChange,NotConfirmed,Unexpected,WindowChanged,Refused,Repeat,TooManyPlans,Person,Skipped,AlreadyDone}
// Sent: a press went out and its result is unknown. Look before pressing again.
// Confirmed: every step showed what it was expected to show.
internal readonly record struct FastResult(FastWhy Why,int Done,bool Sent,bool Confirmed){
    internal bool Finished=>Why==FastWhy.None;
}

// What the fast helper may press by itself. Everything else goes back.
internal static class FastScope{
    internal const int MaxSteps=5,LongestWaitMs=30_000;
    // Answers to a question from Windows or an app. A person gives those.
    static readonly Regex Answers=new(@"^(?:ok|okay|yes|yes to all|allow|allow .*|always allow|accept|accept .*|agree|i agree|i accept|approve|approve .*|confirm|confirm .*|continue|continue anyway|proceed|proceed .*|run|run anyway|run as .*|more info|keep|keep .*|trust|trust .*|grant|grant .*|enable|enable .*|sign in|log in|install|install .*|update|update .*|finish|submit|send|apply|save|replace|replace .*|overwrite|aceptar|acepto|permitir|sí|si|continuar|enviar|guardar|instalar|aceitar|sim|salvar|accepter|autoriser|oui|continuer|envoyer|enregistrer|installer|akzeptieren|zulassen|ja|weiter|senden|speichern|installieren|accetta|consenti|sì|continua|invia|salva|installa)$",RegexOptions.CultureInvariant);
    // Such a label answers a question, so only the person may press it.
    internal static bool Answer(string label)=>Answers.IsMatch(Words(label));
    internal static string Words(string text)=>
        Regex.Replace(text.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[^\p{L}\p{M}\p{N}]+"," ").Trim();

    // The person must have asked for this press. Saying the name is not enough.
    internal static FastWhy Judge(string request,string label,Func<string,bool> lasting){
        string name=Words(label);
        if(name.Length<2)return FastWhy.NotAsked;
        if(Answers.IsMatch(name) || lasting(label))return FastWhy.Approval;
        return FastAsked.Read(request,[label])?.Contains(name)==true?FastWhy.None:FastWhy.NotAsked;
    }
    // The whole plan is judged before its first step, so it never stops halfway for this.
    // Together with what was pressed already, it must follow the request: same presses, same order.
    internal static FastWhy Judge(string request,FastPlan plan,Func<string,bool> lasting,IReadOnlyList<string> pressed){
        if(plan.Steps.Count is <1 or >MaxSteps || plan.Steps.Any(s=>s.WaitMs is <1 or >LongestWaitMs || s.Gone && Words(s.Expect).Length==0))return FastWhy.BadPlan;
        if(plan.Steps.Any(s=>Answers.IsMatch(Words(s.Label)) || lasting(s.Label)))return FastWhy.Approval;
        string[] all=[..pressed,..plan.Steps.Select(s=>s.Label)];
        var parts=FastAsked.Read(request,all);
        return parts!=null && FastAsked.Follows(parts,all)?FastWhy.None:FastWhy.NotAsked;
    }
}

// Reads a request that only asks for presses, such as "open Library, then click Recent".
// Every word must have a known place in it. A question, a report, "stop clicking", "tomorrow",
// another language or anything else unknown gives null, and the request takes today's path.
internal static class FastAsked{
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    const string Join="(?:,|and|then|after that)";
    static readonly Regex Token=new(@"[\p{L}\p{M}\p{N}]+|[,;!?](?!\d)|[.:](?=\s|$)|\n",Plain);
    static readonly Regex Lead=new(@"^(?:(?:,|please|hey|hi|ok|okay|so|now|just|um|uh|godview|first|can you|could you|would you|will you|go ahead and|i want you to|i need you to|i d like you to) )*",Plain);
    static readonly Regex Polite=new(@"\b(?:can|could|would|will) you\b",Plain);
    static readonly Regex Between=new(@"^(?:,|and|then|after that|next|also|please|thanks|thank you|now|just|finally|um|uh|can you|could you) ",Plain);
    static readonly Regex Verb=new(@"^(?:click|press|tap|hit|select|choose|pick|open up|open|go to|go into|switch to|show me|bring up) (?:on )?",Plain);
    static readonly Regex Article=new(@"^(?:(?:the|my) )?(?:(?:button|tab|link|option) (?:called|named|labelled|labeled|that says) )?",Plain);
    const string Tail=@"(?:(?:button|tab|link|page|menu|section|option|icon|item) )?(?:(?:please|now|for me|thanks|thank you|here|right away|on this page|in this window) )*";
    static readonly Regex Ends=new("^"+Tail+"(?:$|(?="+Join+" ))",Plain);
    static readonly Regex Object=new("^(.+? )"+Tail+"(?:$|(?="+Join+" ))",Plain);
    // Only for a part that is not the name of a known control.
    static readonly Regex Doubt=new(@"\b(?:don|dont|not|never|without|except|unless|if|avoid|instead|rather|but|skip|no|nope|only|until|till|when|once|before|after|later|tomorrow|tonight|today|again|twice|times|or|maybe|wait|stop|cancel|forget|leave|scratch|nevermind|undo|ignore|besides|everything|anything|nothing|kidding|joking|oops|hold on|hang on|actually|sorry|mean|said|says|told|let me|ask me|with me|(?:my|your) mind|it|that|this|one|ones|them|these|those)\b|^(?:play|pause|type|write|enter|search|find|look|scroll|close|quit|exit|delete|remove|clear|turn|set|make|mute|unmute|go|tell|show|read|send|say|drag|move|copy|paste|rename|save|start|run|do|put|add|buy|call|check|see|i|you|it|he|she|they|we|that|this)\b",Plain);

    // The names in the order they were asked for. A control's own name may hold "and" or a comma,
    // so names that are known are read first.
    internal static string[]? Read(string request,IEnumerable<string> labels)=>Read(request,labels,out _);
    // Said: whether that part had its own "click", "open" or the like.
    internal static string[]? Read(string request,IEnumerable<string> labels,out bool[] said){
        var verbs=new List<bool>();said=[];
        string rest;
        try{rest=request.Normalize(NormalizationForm.FormKC).ToLowerInvariant();}catch(ArgumentException){return null;}
        if(rest.Length>400)return null;
        rest=string.Concat(Token.Matches(rest).Select(m=>(char.IsLetterOrDigit(m.Value[0])?m.Value:m.Value=="?"?"?":",")+" "));
        if(rest.Contains('?') && !Polite.IsMatch(rest))return null;
        rest=rest.Replace('?',',');
        var names=labels.Select(FastScope.Words).Where(n=>n.Length>1).Distinct().OrderByDescending(n=>n.Length).ToArray();
        string? Known(string text)=>names.FirstOrDefault(n=>text.StartsWith(n+" ",StringComparison.Ordinal) && Ends.IsMatch(text[(n.Length+1)..]));
        var parts=new List<string>();
        rest=rest[Lead.Match(rest).Length..];
        while(true){
            bool word=false,verb=false;
            string? name=null;
            if(parts.Count>0)
                while((name=Known(rest))==null && Between.Match(rest) is {Success:true} between){word|=between.Value!=", ";rest=rest[between.Length..];}
            if(rest.Length==0)break;
            if(name==null && Verb.Match(rest) is {Success:true} ask){verb=true;rest=rest[ask.Length..];name=Known(rest);}
            if(name==null){rest=rest[Article.Match(rest).Length..];name=Known(rest);}
            if(parts.Count==0 && !verb)return null;
            if(name!=null)rest=rest[(name.Length+1)..];
            else{
                if(!verb && !word || Object.Match(rest) is not {Success:true} found)return null;
                name=found.Groups[1].Value.Trim();
                if(name.Contains(',') || name.Count(c=>c==' ')>3 || Doubt.IsMatch(name))return null;
                parts.Add(name);verbs.Add(verb);rest=rest[found.Length..];
                continue;
            }
            parts.Add(name);verbs.Add(verb);rest=rest[Ends.Match(rest).Length..];
        }
        said=verbs.ToArray();
        return parts.Count==0?null:parts.ToArray();
    }
    // Names that today's other ways understand better than a search through the menus: keys, "all", the third
    // of something, and what only a look at the picture can find.
    static readonly Regex elsewhere=new(@"^(?:esc|escape|enter|return|tab|space|space ?bar|backspace|caps lock|print screen|f\d{1,2}|(?:ctrl|control|alt|shift|win|windows|command|cmd)(?: .+)?|(?:up|down|left|right)(?: arrow)?(?: key)?|page (?:up|down)|.+ key|all|(?:whole|entire) .+|(?:first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|\d+(?:st|nd|rd|th)?)(?: .+)?|(?:.+ )?(?:gear|cog|heart|star|arrow|dots?|circle|triangle|square|cross|x|plus|minus|bell|magnifying glass|thumbs? ?(?:up|down)?|logo|thumbnail|(?:red|green|blue|yellow|orange|black|white|grey|gray|pink|purple)(?: .+)?))$",Plain);
    internal static bool Elsewhere(string name)=>elsewhere.IsMatch(FastScope.Words(name));
    // A quick look at the first words, before anything is read from the screen.
    internal static bool Possible(string request){
        string said=FastScope.Words(request)+" ";
        return request.Length<=400 && Verb.IsMatch(said[Lead.Match(said).Length..]);
    }
    // The name together with a "page", "tab" or "menu" that was said after it. Null when nothing like that was said.
    internal static string? Longer(string request,string label)=>
        Regex.Match(FastScope.Words(request),@"\b"+Regex.Escape(FastScope.Words(label))+@" (?:button|tab|link|page|menu|section|option|icon|item)\b",Plain) is {Success:true} m?m.Value:null;
    // "click Rulers" when the request names this one exactly and once, such as "click View, then Rulers". Empty for a name
    // that is only like it, that was said for two things, or in a request that also says what not to do.
    internal static string Named(string request,string label)=>
        !Regex.IsMatch(FastScope.Words(request),@"\b(?:never|without|except|avoid|not|dont|don t|or)\b",Plain) &&
        Read(request,[label]) is {} parts && parts.Count(p=>p==FastScope.Words(label))==1 && (Longer(request,label)??" button").EndsWith(" button",StringComparison.Ordinal)?"click "+label:"";
    // Only presses, and the last name is whole: a control has exactly this name and none has a longer one that starts with it, or it has a "click" of its own in a list.
    internal static bool Whole(string request,IEnumerable<string> labels){
        var names=labels.ToArray();
        return Read(request,names,out var said) is {Length:>0} parts && parts.Length<=FastScope.MaxSteps &&
            (parts.Length>1 && said[^1] || names.Count(n=>FastScope.Words(n)==parts[^1])==1 && !names.Any(n=>FastScope.Words(n).StartsWith(parts[^1]+" ",StringComparison.Ordinal)) &&
             Regex.IsMatch(FastScope.Words(request),@"\b"+Regex.Escape(parts[^1])+"(?: button)?$",Plain));
    }
    // What is said after a list: "and then Print" is "click print". Anything that isn't more of the same stays as it is.
    internal static string More(string words){
        if(Regex.Match(words,@"^\s*(?:(?:and|then|next|after that|also)\b[\s,]*)+",RegexOptions.IgnoreCase|Plain) is not {Success:true} join)return words;
        string rest=words[join.Length..].Trim();
        if(Read(rest,[])!=null)return rest;
        return rest.Length>0 && Read("click "+rest,[])!=null?"click "+rest:words;
    }
    internal static bool Finished(string request,IReadOnlyList<string> pressed)=>Read(request,pressed) is {} parts && parts.Length==pressed.Count && Follows(parts,pressed);
    // The labels are the first parts of the request, in order.
    internal static bool Follows(string[] parts,IReadOnlyList<string> labels)=>
        labels.Count<=parts.Length && labels.Select((l,i)=>parts[i]==FastScope.Words(l) || Near(parts[i],l)).All(x=>x);

    static readonly HashSet<string> glue=[.."the my your our a an and more of to all for".Split(' ')];
    // An extra word like these makes it another action: "Clear recent" is not "recent".
    static readonly Regex Acts=new(@"^(?:un.+|dis.+|clear.*|clos.*|delet.*|remov.*|eras.*|empt.*|reset.*|forget.*|hid.*|leav.*|end|quit|exit|cancel.*|stop.*|buy|pay|order.*|purchas.*|send.*|shar.*|post.*|publish.*|report.*|block.*|add|creat.*|new|edit.*|renam.*|mov.*|sync.*|download.*|upload.*|import.*|export.*|record.*|call.*|join.*|sign|log|manag.*|turn|enabl.*|allow.*|install.*|updat.*|restor.*|mark.*|no|not|without|except|private|incognito)$",Plain);
    // Nearly the same name: every word that was said is in it, give or take one letter in a long
    // word, and it has at most two more words.
    internal static bool Near(string part,string label)=>Extra(part,label) is >=0 and <=2;
    // How many words the name has that were not said, or that differ in a letter: "resent" is not "recent",
    // so that is a question and not a yes. 0 is only an ending, British or American spelling, or a small
    // word: "picture" and "Pictures". -1 is another name.
    internal static int Extra(string part,string label){
        static string[] Main(string text)=>FastScope.Words(text).Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>!glue.Contains(w)).ToArray();
        // "Inbox (3)" and "Library (Ctrl+L)"
        var said=Main(part);var has=Main(Regex.Replace(label,@"\([^()]*\)\s*$","")).ToList();
        if(said.Length==0)return -1;
        int doubts=0;
        foreach(string w in said){
            int at=has.FindIndex(h=>h==w);
            if(at<0)at=has.FindIndex(h=>Same(h,w));
            if(at<0 && (at=has.FindIndex(h=>Alike(h,w)))>=0)doubts++;
            if(at<0)return -1;
            has.RemoveAt(at);
        }
        return has.Any(Acts.IsMatch)?-1:has.Count+doubts;
    }
    static bool Same(string a,string b){
        a=Spelled(a);b=Spelled(b);
        return a==b || a+"s"==b || b+"s"==a;
    }
    static string Spelled(string w)=>Regex.Replace(Regex.Replace(Regex.Replace(w,@"(?<=^(?:col|fav|behavi|neighb|hon|lab|harb|hum))our","or",Plain),@"(?<=\p{L}{4})is(?=e[sd]?$|ing$|ation)","iz",Plain),@"(?<=cen|thea|me)tre(?=s?$)","ter",Plain);
    static bool Alike(string a,string b){
        if(Math.Min(a.Length,b.Length)<5 || Math.Abs(a.Length-b.Length)>1 || a[0]!=b[0] || a.Any(char.IsDigit) || b.Any(char.IsDigit))return false;
        int from=0,end=0,most=Math.Min(a.Length,b.Length);
        while(from<most && a[from]==b[from])from++;
        while(end<most-from && a[^(end+1)]==b[^(end+1)])end++;
        return Math.Max(a.Length,b.Length)-from-end<=1;
    }
}

internal enum FastEvent{Planned,Pressed,Confirmed,Changed,HandedBack,Skipped}
internal readonly record struct FastNote(FastEvent What,string Label,FastWhy Why);
// What both helpers know about the task. In memory only, and emptied when it ends.
internal sealed class FastNotes{
    internal const int Most=64;
    readonly object gate=new();
    readonly Queue<FastNote> notes=new();
    internal void Add(FastEvent what,string label="",FastWhy why=FastWhy.None){
        lock(gate){while(notes.Count>=Most)notes.Dequeue();notes.Enqueue(new(what,label,why));}
    }
    internal FastNote[] Read(){lock(gate)return notes.ToArray();}
    internal string[] Pressed(){lock(gate)return notes.Where(n=>n.What==FastEvent.Pressed).Select(n=>n.Label).ToArray();}
    internal void Clear(){lock(gate)notes.Clear();}
}
