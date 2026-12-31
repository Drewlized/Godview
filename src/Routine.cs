using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DrewOrbit;

// "When I say streaming time, open OBS and Discord, put OBS on the left screen and set the volume to 30."
// A routine is a saved job whose steps are plain requests, each one a thing that Godview already does by a
// fixed rule. Nothing in it is a permission: when it runs, every step is asked for in the normal way.
internal enum RoutineAsk{None,Make,List,Show,Change,Add,Take,Run,GoOn,Delete}
// No: not something a routine may hold. Asks: it will ask first each time.
internal enum StepKind{No,Yes,Asks}

internal static class RoutineText{
    internal const int Most=20;
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Verb=@"(?:open|launch|start|run|put|move|bring|send|set|turn|make|play|pause|resume|stop|skip|mute|unmute|close|quit|exit|minimi[sz]e|maximi[sz]e|restore|show|hide|lower|raise|increase|decrease|reduce|dim|brighten|enable|disable|switch|connect|disconnect|do|go to|crank|drop|bring up|pull up|fire up)";
    static readonly Regex starts=new("^(?:"+Verb+@"\b(?=.)|(?:un)?mute$|play$|pause$)",Options);
    static string Trim(string s)=>Regex.Replace(s,@"\s+"," ").Trim(' ',',',';',':','.','!','?','“','”','"');
    static string Bare(string s){
        s=Trim(s);
        for(string before="";before!=s;){before=s;
            s=Trim(Regex.Replace(s,@"^(?:and|then|also|plus|first|second|third|next|after that|finally|lastly|please|just|go ahead and|(?:can|could|would) you|i want you to|you should|you|it should|to)(?=[ ,])|(?<= )(?:please|for me|as well|too|also|afterwards?)$","",Options));}
        return s;
    }
    static string Lower(string s)=>s.Length>1 && char.IsUpper(s[0]) && !char.IsUpper(s[1])?char.ToLowerInvariant(s[0])+s[1..]:s;

    // --- What is asked for
    static readonly Regex make=new(@"^(?:please |ok(?:ay)?,? |so,? )*(?:from now on,? )?(?:when(?:ever)?|every time|each time|if|once) i (?:say|tell you|ask for)(?: the words?)? (?<rest>.+)$",Options|RegexOptions.Singleline);
    static readonly Regex build=new(@"^(?:please )?(?:make|create|add|set up|save|build|start)(?: me)?(?: a| my| the)?(?: new)? routine(?: (?:called|named|for))? (?<rest>.+)$",Options|RegexOptions.Singleline);
    // The name and what follows it. "Body" is empty when only the name was said.
    internal static (string Name,string Body)? Made(string text){
        text=Regex.Replace(text.Trim(),@"\s+"," ");
        bool named=false;
        var m=make.Match(text);
        if(!m.Success){m=build.Match(text);named=m.Success;}
        if(!m.Success)return null;
        string rest=m.Groups["rest"].Value,name,body;
        // "A routine that opens Steam and sets the volume to 20".
        if(named && Regex.IsMatch(rest,@"\b(?:that|which) \w+s\b",Options))rest=Regex.Replace(rest,@"(?<=(?:\b(?:that|which|and|then)|,) )(open|start|put|move|set|turn|play|pause|mute|close|show|lower|raise|minimi[sz]e|maximi[sz]e|quit|launch(?=e))e?s\b","$1",Options);
        const string link=@"(?:[,:;.]? *(?:then|i want you to|i'd like you to|you should|you|that|which|to|it should|please|just)\b)";
        var quoted=Regex.Match(rest,@"^[“""](?<name>[^”""]{2,60}?)[,.]?[”""][,:]? *(?<body>.*)$");
        // Without a pause in the words, the name ends where the first instruction begins.
        var pause=Regex.Match(rest,@"^(?<name>[^,:;]{2,60}?) *(?:[,:;]|\. ) *(?<body>.+)$");
        var linked=Regex.Match(rest,@"^(?<name>[^,:;]{2,60}?) "+link+@" +(?="+Verb+@"\b)(?<body>.+)$",Options);
        var verb=Regex.Match(rest,@"^(?<name>[^,:;]{2,60}?) (?<body>"+Verb+@" .+)$",Options);
        var hit=quoted.Success?quoted:pause.Success && Begins(pause.Groups["body"].Value)?pause:linked.Success?linked:verb.Success?verb:null;
        if(hit!=null){name=hit.Groups["name"].Value;body=Bare(hit.Groups["body"].Value);}
        else{
            // "When I say my browser, I mean Chrome" is about a word, and a question is no wish.
            if(text.EndsWith('?') || rest.IndexOfAny([',',':',';'])>=0 || !named && Regex.IsMatch(rest,@"\b(?:i mean|it means|means|that means|don'?t|do not|never)\b",Options))return null;
            // "Make me a routine for the gym" asks for ideas.
            if(named && !Regex.IsMatch(text,@"\broutine (?:called|named)\b",Options))return null;
            name=rest;body="";
        }
        if(body.Length>0 && (!starts.IsMatch(body) || Regex.IsMatch(body,@"^(?:stop|do) (?:not|talking|listening)\b",Options)))return null;
        return Name(Trim(name)) is {} good?(good,body):null;
    }
    static bool Begins(string body)=>starts.IsMatch(Bare(body));
    internal static string? Name(string said)=>JobPhrases.Name(Regex.Replace(said,@"^(?:the words? |my routine |it'?s )","",Options)) is {} name && !Regex.IsMatch(JobRules.Plain(name),
        @"^(?:hello|hi|hey|thanks?(?: you)?|please|continue|next|again|undo(?: that)?|help|wait|what|why|how|go|on|off|up|down|left|right|enter|open|close|play|pause|mute|start|stop.*|cancel.*|never ?mind|maybe|sure|yep|nah|right|routines?)$")?name:null;

    // These words answer something, end something or already ask for something. As a name they would lose that.
    internal static bool Taken(string name)=>Regex.IsMatch(JobRules.Plain(name),"^(?:"+
        "(?:number )?(?:one|two|three|four|five|six|seven|eight|nine|ten)|both|none|neither|either|(?:all|both|none|one) of (?:them|it|these|those)|all|everything|nothing|"+
        "(?:the )?(?:first|second|third|fourth|fifth|last|next|previous|other|left|right)(?: one)?|(?:this|that|these|those)(?: one)?|(?:the )?(?:one|ones)|"+
        "fine|alright|all right|correct|exactly|absolutely|definitely|certainly|of course|perfect|no way|not (?:now|yet|today|really)|later|"+
        "(?:hold|hang) on.*|wait.*|(?:just )?(?:a|one) (?:moment|second|minute)|enough|that s (?:enough|wrong|right|it|all|not right)|that is (?:enough|wrong|right)|wrong|no more|"+
        "go (?:on|ahead|back|away|to sleep)|carry on|keep (?:going|it|them|that|watching|looking)|try again|ask me|look away|leave it.*|drop it|scrap.*|scratch that|forget.*|discard.*|never mind|i changed my mind|"+
        "finish(?:ed)?|i m done|be quiet|quiet(?: please)?|shut up|silence|louder|quieter|softer|faster|slower|brighter|darker|back|forward|skip|save|send|quit|exit|end|leave|abort|"+
        "restart|reboot|sleep|lock|log (?:off|out)|sign (?:out|off)|screenshot|dictate|translate|scroll|click|type|search|godview|orbit|hey.*|hello .*|hi .*|excuse me|sorry|oh.*|thank.*|so|well|you know|i (?:mean|see|know|said|think)|"+
        // Whole requests and questions.
        "(?:what|who|whose|when|where|why|which|how)(?: .*|s)|(?:is|are|am|was|do|does|did|can|could|would|will|should|have|has) (?:i|you|it|we|they|there|the|my|this|that)(?: .*)?|"+
        "(?:close|shut|open|delete|remove|send|type|click|scroll|unmute|mute|undo|redo|turn|copy|paste|restart|reboot|tell|email|text|buy|download|install|maximize|minimize|rename|translate|dictate|search) .*|"+
        "(?:play|pause|resume|show|hide|read|take|make|put|move|bring|set|save|lock|log|sign|skip|repeat|clear|switch|call|write|give|let|watch|keep|find|look|get) (?:it|this|that|them|me|us|the|my|a|an|on|off|up|down|back|out|to|all|everything|volume|brightness)(?: .*)?|skip .*)$",Options);
    // A step in these words would start a routine, this one or another.
    internal static bool Starts(string step,IEnumerable<string> names)=>Read(step,names.ToList()).Ask is RoutineAsk.Run or RoutineAsk.GoOn;
    // Clear enough for one sentence about where routines are switched on.
    internal static bool Wanted(string text)=>Made(text) is {} made && (made.Body.Length>0 || build.IsMatch(Regex.Replace(text.Trim(),@"\s+"," ")));
    // "Stop streaming time", "cancel the routine". Null for the name means any routine.
    internal static bool Stops(string text,string? name){
        var m=Regex.Match(Trim(Regex.Replace(Trim(text),@"^(?:(?:please|no|okay|ok|hey|wait|godview|orbit|(?:can|could|would|will) you|i want you to),? )+| (?:please|now|right now|again|thanks|thank you)$","",Options)),@"^(?:stop|cancel|end|quit|abort|halt|kill|drop|exit|leave|turn off|don'?t (?:do|run|start|continue|finish)|do not (?:do|run|start|continue|finish))(?: (?:doing|running|with))? (?<what>.+)$",Options);
        if(!m.Success)return false;
        string what=JobRules.Plain(Regex.Replace(m.Groups["what"].Value,"^(?:the|my|this|that|your) ","",Options)),bare=Regex.Replace(what,"(?: ?routine)$","");
        return bare.Length==0 || name!=null && bare==JobRules.Plain(name);
    }
    // "Wait" is no new request, but nothing more may happen after it.
    internal static bool Pauses(string text)=>Regex.IsMatch(JobRules.Plain(text.Replace('’','\'')),"^(?:(?:no|oh|okay|ok|please|actually) )*(?:wait(?: a (?:second|moment|minute))?|hold on|hang on|(?:just )?(?:a|one) (?:second|moment|minute)|that s (?:wrong|not right|not what i (?:want|wanted|said|meant))|that is wrong|wrong(?: one)?)(?: please)?$");
    // "Continue" without a name.
    internal static bool GoesOn(string text)=>Regex.IsMatch(Trim(text),@"^(?:please )?(?:continue|go on|carry on|keep going|resume|go ahead)(?: (?:please|with it|with the routine|the routine))?$",Options);
    // While it asks whether to save. Dropping is always safe, so more words count than for a yes.
    internal static bool Drops(string text){
        string q=JobRules.Plain(text.Replace('’','\''));
        const string it="(?: (?:it|this|that|them|the routine|that routine|this routine|the change|that change|anything))?";
        return Regex.IsMatch(q,@"\b(?:don ?t|dont|do not|never|not) (?:want to |wanna |bother to )?(?:save|saving|keep|keeping|store|remember|make)\b") ||
            Regex.IsMatch(q,"^(?:(?:no|nope|nah|yes|yeah|okay|ok|oh|um|uh|well|actually|sorry|please|and|but|wait|then|just|let s) )*(?:"+
                "(?:scrap|discard|drop|cancel|delete|remove|erase|forget|forget about|scratch|throw away|throw out|stop|lose|ditch|abort|dismiss|undo|leave|skip)"+it+"(?: alone| away| out)?|throw"+it+" (?:away|out)|"+
                "i (?:(?:ve |have )?changed my mind|don ?t want"+it+"|do not want"+it+")|(?:but )?(?:maybe |perhaps )?(?:not (?:yet|now|today|really|right now|like that|this|that|this time)|later|another time|some other time)|never ?mind"+it+"|"+
                "(?:that s|thats|that is|it s|its|it is|this is) (?:all )?(?:wrong|not (?:right|it|what i (?:want|wanted|said|meant)))|wrong|"+
                "wait(?: a (?:second|moment|minute))?|hold on|hang on|one (?:second|moment)|no way|no|nope|nah|no more|enough|that s enough|go back|quit|exit|stop)(?: (?:please|thanks|thank you|now|for now|yet|then|at all))*$");
    }

    internal static (RoutineAsk Ask,string Name,string Text) Read(string text,IReadOnlyList<string> names){
        string raw=Regex.Replace(text.Trim(),@"\s+"," ");
        if(Made(raw) is {} made)return (RoutineAsk.Make,made.Name,made.Body);
        string q=Regex.Replace(Trim(raw),@"^(?:(?:please|ok(?:ay)?|hey|so|now|godview|orbit|(?:can|could|would|will) you|i want you to|i want to|let'?s|go ahead and),? )+|(?: (?:please|now|for me|thanks|thank you|again|once more|one more time))+$","",Options);
        if(Regex.IsMatch(q,@"^(?:what|which)(?: are)?(?: my)? routines(?: do i have| do you (?:know|have)| are there| have i made| can i (?:say|use))?$|^(?:show|list|tell me)(?: me)?(?: all)?(?: my| the)? routines$|^(?:my routines|do i have(?: any)? routines)$",Options))return (RoutineAsk.List,"","");
        string? Known(string said){
            string key=JobRules.Plain(Regex.Replace(Regex.Replace(Trim(said),@"^(?:my|the) ","",Options),@" (?:routine|job)$","",Options));
            return names.FirstOrDefault(n=>JobRules.Plain(n)==key)??names.FirstOrDefault(n=>JobRules.Plain(n)==JobRules.Plain(said));
        }
        // The name alone is the usual way. It has to be the whole sentence.
        if(Known(q) is {} said)return (RoutineAsk.Run,said,"");
        Match m;
        (RoutineAsk,string,string)? With(string pattern,RoutineAsk ask){
            m=Regex.Match(q,pattern,Options);
            return m.Success && Known(m.Groups["name"].Value) is {} name?(ask,name,m.Groups["text"].Success?Trim(m.Groups["text"].Value):""):null;
        }
        return With(@"^(?:do|run|start|begin|launch|activate|repeat|redo|perform|play back|it'?s|it is|time for|go to|go into) (?<name>.+)$",RoutineAsk.Run)??
            With(@"^(?:continue|resume|go on with|carry on with|finish)(?: with)? (?<name>.+)$",RoutineAsk.GoOn)??
            With(@"^(?:what (?:does|do) (?<name>.+?) do|what(?:'?s| is) in (?<name>.+)|what happens when i say (?<name>.+)|(?:show|read|tell)(?: me)? (?<name>.+))$",RoutineAsk.Show)??
            With(@"^(?:forget|delete|remove|erase)(?: about)? (?<name>.+)$",RoutineAsk.Delete)??
            With(@"^(?:change|edit|update|fix) (?<name>.+?) (?:to|so (?:that )?(?:it|you)|and) (?<text>.+)$",RoutineAsk.Change)??
            With(@"^(?:change|edit|update|fix) (?<name>.+)$",RoutineAsk.Change)??
            With(@"^(?:add (?<text>.+) (?:to|in|into)|put (?<text>.+) (?:to|in|into)(?= (?:my|the) .| .+ routine$)) (?<name>.+)$",RoutineAsk.Add)??
            With(@"^(?:in|for|to) (?<name>.+?),? (?:also|add) (?<text>.+)$",RoutineAsk.Add)??
            With(@"^(?:remove|take|delete|drop|leave) (?<text>.+?)(?: out)? (?:from|of|out of) (?<name>.+)$",RoutineAsk.Take)??
            (RoutineAsk.None,"","");
    }
    // Only for the routine that was talked about a moment ago.
    internal static bool ForgetIt(string text)=>Regex.IsMatch(Trim(text),@"^(?:please )?(?:forget|delete|remove|erase) (?:it|that|this|(?:that|this|the) routine)(?: please)?$",Options);
    internal static bool ChangeIt(string text)=>Regex.IsMatch(Trim(text),@"^(?:please )?(?:change|edit) (?:it|that|this|(?:that|this|the) routine)(?: please)?$",Options);
    internal static bool LeaveOut(string text)=>Regex.IsMatch(Trim(text),@"^(?:ok(?:ay)?,? |just |then )*(?:leave|skip|drop|forget|take)(?: (?:it|that|this|that one|this one|that step|the step))?(?: out)?$|^without (?:it|that)$",Options);

    // --- From one sentence to steps
    // Each step stands alone afterwards: "open OBS, Discord and Spotify" is three, and "it" gets its name back.
    internal static async Task<List<string>> Split(string body,Func<string,Task<StepKind>> known){
        async Task<bool> Knows(string s)=>await known(s)!=StepKind.No;
        body=Regex.Replace(body.Trim(),@"\s+"," ");
        var steps=new List<string>();
        foreach(string piece in Regex.Split(body,@"\s*(?:[,;]|\.(?=\s|$))\s*|\s+(?:and then|then|and also|and|plus|after that|also)\s+",Options)){
            string part=Bare(piece);
            if(part.Length==0)continue;
            string step=Lower(Regex.Replace(part,@"^(?:make|set|turn|put|change|bring) (?:the )?(volume|brightness)(?: level)? (?:to |at |up to |down to )?(\d+ ?%?(?: percent)?)$","set the $1 to $2",Options));
            if(!starts.IsMatch(part) && steps.Count>0){
                string before=steps[^1];
                // "Turn on Wi-Fi and Bluetooth", "set the volume to 30 and brightness to 50".
                string verb=Regex.Match(before,@"^(?:(?:turn|switch) (?:on|off|up|down)|"+Verb+")",Options).Value;
                step=verb+" "+part;
                if(!await Knows(step) && await Knows(before+" and "+part)){steps[^1]=before+" and "+part;continue;}
            }
            steps.AddRange(await Whole(step));
        }
        string app="";
        var opened=new List<string>();
        var clear=new List<string>();
        foreach(string step in steps){
            string s=step;
            if(Opens(s) is {} name){app=name;opened.Add(name);}
            var it=Regex.Match(s,@"^(?<verb>put|move|bring|send|maximi[sz]e|minimi[sz]e|restore|close|quit) (?<it>it|that|this|them|both|both of them|all of them|those|these)(?<rest>| .+)$",Options);
            if(it.Success && app.Length>0){
                bool all=Regex.IsMatch(it.Groups["it"].Value,"^(?:them|both|all|those|these)",Options);
                foreach(string one in all?opened.Distinct().ToArray():[app])clear.Add(it.Groups["verb"].Value+" "+one+it.Groups["rest"].Value);
                continue;
            }
            if(About(s) is {Length:>0} other && Opens(s)==null)app=other;
            clear.Add(s);
        }
        return clear;

        // Speech can come without commas: "open OBS Discord and Spotify", "open Spotify set the volume to 30".
        async Task<List<string>> Whole(string step){
            if(await Knows(step))return [step];
            foreach(Match m in Regex.Matches(step,@"(?<=\S) (?="+Verb+@"\b)",Options)){
                string left=step[..m.Index],right=step[(m.Index+1)..];
                if(await Knows(left))return [left,..await Whole(right)];
            }
            var open=Regex.Match(step,@"^(open|launch|start|close|quit) (.+)$",Options);
            var words=open.Groups[2].Value.Split(' ');
            if(open.Success && words.Length is >1 and <=8){
                var found=new List<string>();
                for(int i=0;i<words.Length;){
                    int n=Math.Min(3,words.Length-i);
                    for(;n>0;n--)if(await Knows(open.Groups[1].Value+" "+string.Join(" ",words[i..(i+n)])))break;
                    if(n==0)return [step];
                    found.Add(open.Groups[1].Value+" "+string.Join(" ",words[i..(i+n)]));i+=n;
                }
                return found;
            }
            return [step];
        }
    }
    // The app that a step opens, without a screen after it.
    internal static string? Opens(string step)=>Regex.Match(step,@"^(?:open(?: up)?|launch|start|run|pull up|bring up|fire up) (?:my |the )?(?<app>.+?)(?: (?:app|application))?(?: (?:on|to|in|over on) (?:the |my )?(?:\S+ ){0,2}(?:screen|monitor|display|laptop)(?: \S+)?)?$",Options) is {Success:true} m?m.Groups["app"].Value:null;
    // The app that a step works with after it is open.
    internal static string About(string step)=>Opens(step)??(
        Regex.Match(step,@"^(?:put|move|bring|send|shift) (?:my |the )?(?<app>.+?)(?: over)? (?:to|onto|on) (?:the |my )?(?:.+)$",Options) is {Success:true} m?m.Groups["app"].Value:
        Regex.Match(step,@"^(?:maximi[sz]e|minimi[sz]e|restore|close|quit|exit) (?:my |the )?(?<app>.+?)(?: (?:app|window))?$",Options) is {Success:true} n?n.Groups["app"].Value:"");
    // Two steps about the same thing: the later wish replaces the earlier one.
    internal static string Subject(string step){
        string q=" "+JobRules.Plain(step)+" ";
        foreach(string thing in new[]{"volume","sound","brightness","bluetooth","wi fi","wifi","night light","airplane mode","dark mode","energy saver"})if(q.Contains(" "+thing+" "))return thing is "sound"?"volume":thing=="wifi"?"wi fi":thing;
        if(Regex.IsMatch(q,"^ (?:un)?mute "))return "volume";
        string app=JobRules.Plain(About(step));
        return app.Length==0?q.Trim():(Opens(step)!=null?"open ":Regex.IsMatch(q,"^ (?:close|quit|exit) ")?"close ":"place ")+app;
    }

    // --- Changing
    internal sealed record Edit(List<string> Steps,string Why="");
    internal static async Task<Edit> Change(IReadOnlyList<string> steps,string text,RoutineAsk ask,Func<string,Task<StepKind>> known){
        string q=Trim(text);
        var next=steps.ToList();
        var take=Regex.Match(q,@"^(?:please )?(?:remove|delete|drop|take out|leave out|skip|without|no more|don'?t|do not|no|take) (?<what>.+?)(?: out| anymore| any more)?$",Options);
        if(ask==RoutineAsk.Take || ask==RoutineAsk.Change && take.Success){
            string what=ask==RoutineAsk.Take?q:take.Groups["what"].Value;
            var hit=Named(next,what);
            if(hit.Count==0)return new(next,$"I see no step with “{what}” in it.");
            if(hit.Count==next.Count)return new(next,"That would leave no steps. Say “forget it” to delete the routine.");
            foreach(int i in hit.OrderDescending())next.RemoveAt(i);
            return new(next);
        }
        var swap=Regex.Match(q,@"^(?<new>.+?) instead of (?<old>.+)$|^(?:replace|swap|change) (?<old>.+?) (?:with|for|to) (?<new>.+)$",Options);
        if(swap.Success && Named(next,swap.Groups["old"].Value) is [int at,..] olds){
            string with=swap.Groups["new"].Value;
            if(!Begins(with))with=Regex.Match(next[at],"^"+Verb,Options).Value+" "+with;
            string old=About(next[at]);
            var put=await Split(Bare(with),known);
            string app=put.Count==1?Opens(put[0])??"":"";
            next[at]=put[0];next.InsertRange(at+1,put.Skip(1));
            // What was done with the old app is now done with the new one.
            foreach(int i in olds.Skip(1).OrderDescending().Select(i=>i+put.Count-1))
                if(app.Length>0 && old.Length>0)next[i]=Regex.Replace(next[i],Regex.Escape(old),app.Replace("$","$$"),Options);else next.RemoveAt(i);
            return new(next);
        }
        bool first=Regex.IsMatch(q,@"\b(?:first|at the (?:start|beginning|top))$",Options);
        bool adds=ask==RoutineAsk.Add || Regex.IsMatch(q,@"^(?:please )?(?:also|add|and|then|plus)\b",Options);
        string wish=Bare(Regex.Replace(Regex.Replace(q,@"^(?:please )?(?:also|add|make sure (?:to|you)|it should(?: also)?|make it)\s+|\s+(?:instead|first|at the (?:start|beginning|top|end))$","",Options),"^(?:opening|starting) ","open ",Options));
        if(wish.Length==0)return new(next,"What should I change?");
        if(!Begins(wish))wish=await known("set "+wish)!=StepKind.No?"set "+wish:"open "+wish;
        var more=await Split(wish,known);
        int where=first?0:next.Count;
        foreach(string step in more){
            int same=next.FindIndex(s=>Subject(s)==Subject(step));
            if(same>=0){next[same]=step;continue;}
            next.Insert(where++,step);
        }
        return new(next);
    }
    // "Step 2", "the second step", "Discord", "the volume".
    static List<int> Named(List<string> steps,string what){
        string q=JobRules.Plain(Regex.Replace(what,@"^(?:the|my) ","",Options));
        var number=Regex.Match(q,@"^step (?:number )?(\d+|one|two|three|four|five|six|seven|eight|nine|ten)$|^(first|second|third|fourth|fifth|last)(?: step| one)?$");
        if(number.Success){
            string n=number.Groups[1].Success?number.Groups[1].Value:number.Groups[2].Value;
            int i=n=="last"?steps.Count:int.TryParse(n,out int d)?d:Array.IndexOf(["one","two","three","four","five","six","seven","eight","nine","ten"],n)+1 is >0 and var w?w:Array.IndexOf(["first","second","third","fourth","fifth"],n)+1;
            return i>=1 && i<=steps.Count?[i-1]:[];
        }
        var words=Regex.Replace(q,@"\b(?:step|steps|part|app|opening|open|closing|setting|the|and)\b"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length==0)return [];
        return Enumerable.Range(0,steps.Count).Where(i=>{var s=JobRules.Plain(steps[i]).Split(' ');return words.All(w=>s.Contains(w));}).ToList();
    }

    // --- Saved as a job
    internal static bool Is(ShownJob job)=>job.Steps.Count>0 && job.Steps[0].Do==JobDo.Say;
    internal static List<ShownStep> Steps(IEnumerable<string> steps)=>steps.Select(s=>new ShownStep(JobDo.Say,"","",Name:s)).ToList();
    internal static string List(IReadOnlyList<string> steps,IReadOnlyList<StepKind>? kinds=null)=>string.Join("\n",steps.Select((s,i)=>$"{i+1}. {char.ToUpperInvariant(s[0])+s[1..]}"+(kinds?[i]==StepKind.Asks?" (asks first)":"")));
}

internal enum StepEnd{Waiting,Done,Failed,Left,Declined,Unsure}

// One run of one routine. It decides which step comes next and what is said at the end. A step that fails
// takes only the steps with it that need the same app.
internal sealed class RoutineRun(string name,IReadOnlyList<string> steps,Guid id=default,DateTimeOffset saved=default){
    readonly StepEnd[] ends=new StepEnd[steps.Count];
    readonly string[] why=new string[steps.Count];
    internal string Name=>name;
    internal IReadOnlyList<string> Steps=>steps;
    internal Guid Id=>id;
    // False after it was changed, renamed or made again. The old steps are then never done.
    internal bool Same(ShownJob? job)=>job!=null && job.Id==id && job.Saved==saved && job.Name==name && job.Steps.Select(s=>s.Name).SequenceEqual(steps);
    internal int At{get;private set;}
    internal StepEnd End(int i)=>ends[i];
    static string App(string step)=>JobRules.Plain(RoutineText.About(step));
    // Opened by this routine before step i, so its window can still be on its way.
    internal bool OpenedHere(int i)=>App(steps[i]) is {Length:>0} app && RoutineText.Opens(steps[i])==null && Enumerable.Range(0,i).Any(n=>RoutineText.Opens(steps[n])!=null && App(steps[n])==app);
    // Null when everything is done.
    internal int? Next(){
        for(;At<steps.Count;At++){
            if(ends[At]!=StepEnd.Waiting)continue;
            string app=App(steps[At]);
            int bad=app.Length==0?-1:Enumerable.Range(0,At).FirstOrDefault(n=>RoutineText.Opens(steps[n])!=null && App(steps[n])==app && ends[n] is StepEnd.Failed or StepEnd.Declined && App(steps[n])==app,-1);
            if(bad<0)return At;
            ends[At]=StepEnd.Left;why[At]="it needs “"+steps[bad]+"”";
        }
        return null;
    }
    internal void Ended(int i,StepEnd end,string reason=""){ends[i]=end;why[i]=reason;if(i==At)At++;}
    // What Godview's own answer to a step means.
    internal static (StepEnd End,string Why) Read(string answer){
        string a=Regex.Replace(answer,@"\s+"," ").Trim();
        if(a.Length==0)return (StepEnd.Failed,"nothing happened");
        string first=Regex.Match(a,@"^.*?[.!?](?= |$)").Value is {Length:>0} s?s:a;
        if(Regex.IsMatch(a,@"^Okay\. (?:I (?:left|stopped|won’t)|Nothing)"))return (StepEnd.Declined,"you said no");
        if(Regex.IsMatch(a,@"^(?:I (?:can['’]?t|couldn['’]?t|could not|cannot|don['’]t|didn['’]t)|That (?:isn['’]t|took too long|window|is no longer)|There (?:is|are) no|Windows (?:did not|didn['’]t|declined|kept|blocked|refused)|No (?:action|music|video|app)|Which |What |Those are|Bring the browser |The (?:display|local|window|app)\b.*\b(?:changed|not|isn['’]t|didn['’]t)|.{2,40} isn['’]t (?:open|installed)|Stopped · )",RegexOptions.IgnoreCase))return (StepEnd.Failed,first);
        // Windows' own words for an error, such as a PC without speakers.
        if(Regex.IsMatch(a,@"\(0x[0-9A-Fa-f]{8}\)$"))return (StepEnd.Failed,"Windows gave an error");
        string quiet=a; // Names in it can hold any words, also a quoted one inside another.
        for(string before="";before!=quiet;){before=quiet;quiet=Regex.Replace(quiet,"“(?!…”)(?:[^“”]|“…”)*”","“…”");}
        string[] said=Regex.Split(quiet,@"(?<=[.!?…])\s+");
        // The wish was not carried out, although something else may have opened.
        if(Regex.Match(a,@"[^.!?]*\b(?:I haven['’]t changed anything|(?:it|a screen) still re(?:ports|ads) [^.]+|didn['’]t work: [^.]+|I did \d+ of \d+ steps\b[^.]*)(?:\.|$)",RegexOptions.IgnoreCase) is {Success:true} m)return (StepEnd.Failed,m.Value.Trim());
        return said.All(s=>known.IsMatch(s)) && said.Any(s=>!aside.IsMatch(s))?(StepEnd.Done,""):(StepEnd.Unsure,"");
    }
    // The answers of Godview's own rules after something worked. Any other answer counts as not sure.
    const string Aside=@"If Windows shows a different page, this PC may not support it|The last step was “…”|Check that it did what you wanted";
    static readonly Regex aside=new("^(?:"+Aside+@")\.$"),known=new("^(?:"+Aside+@"|Done|Here['’]s the desktop|I brought the windows back|(?:System )?volume(?: is| now)? \d+ ?%(?:(?: and|,) (?:un)?muted)?|Volume (?:up|down)|Audio (?:un)?muted|"+
        @"Opening [^?…]+|Opened [^?…]+|YouTube is open|Verified on [^?…]+|Already on display \d+|Already (?:minimized|maximized)|The window is already at its normal size|Moved to display \d+|(?:Closed|Minimized|Maximized|Restored) [^?…]+|[^?…]{2,60} is already (?:minimized|maximized|open|on|off|playing|paused)|Brought [^?…]+ to the front|"+
        @"(?:Wi-?Fi|Bluetooth|Night light|Energy saver|Airplane mode|Dark mode) is (?:now )?(?:on|off)|I turned (?:Wi-?Fi|Bluetooth) off and on|It is on again|Brightness now reads \d+%|Brightness on \d+ screens now reads [\d%, ]+|"+
        @"(?:Playing|Paused)(?: in)? (?:“…”|[^?…]+)|Now [^?…]+|Nothing is playing(?: in [^?…]+)?|I did (?:the one step|all \d+ steps) of “…”(?: for (?:“…”|[^?…]+))?|I did “…” for all \d+: .+)[.!]$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static string Why(string reason){
        reason=reason.TrimEnd('.');
        return reason.Length==0?"":": "+(Regex.IsMatch(reason,@"^(?:I |[A-Z]{2})")?reason:char.ToLowerInvariant(reason[0])+reason[1..]);
    }
    internal string Summary(){
        int done=ends.Count(e=>e==StepEnd.Done);
        var all=Enumerable.Range(0,steps.Count).ToArray();
        string text=done==steps.Count?$"“{name}” is done"+(steps.Count>1?$", all {steps.Count} steps.":"."):$"“{name}”: {done} of {steps.Count} steps are done.";
        foreach(int i in all.Where(i=>ends[i]==StepEnd.Failed))text+=$" “{steps[i]}” didn’t work{Why(why[i])}.";
        foreach(int i in all.Where(i=>ends[i]==StepEnd.Left))text+=$" I left out “{steps[i]}”, because {why[i]}.";
        foreach(int i in all.Where(i=>ends[i]==StepEnd.Declined))text+=$" I left out “{steps[i]}”, as you said.";
        foreach(int i in all.Where(i=>ends[i]==StepEnd.Unsure))text+=$" I couldn’t confirm “{steps[i]}”.";
        if(ends.Contains(StepEnd.Waiting))text+=" Say “continue "+name+"” for the rest.";
        return text;
    }
}
