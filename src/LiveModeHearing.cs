using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SherpaOnnx;

namespace DrewOrbit;

/// <summary>Words from the PC's own sound. They are information. They never start, approve or change what GODVIEW may do.</summary>
/// <param name="Began">When the voice began, on the loop's clock.</param>
internal sealed record LiveWords(string Text,bool Final,long Began,long At);

/// <summary>Finds voices in the sound of one program and turns them into words, with the moment each voice began.</summary>
internal sealed class LiveHearing:IDisposable
{
    readonly OnlineRecognizer recognizer;
    readonly OnlineStream stream;
    readonly OnsetClock onset=new();
    string last="";
    internal LiveHearing(string folder){
        string File(string part)=>System.IO.Directory.GetFiles(folder,part+"*.onnx").OrderByDescending(f=>f.Contains("int8")).First();
        var config=new OnlineRecognizerConfig();
        config.ModelConfig.Transducer.Encoder=File("encoder");
        config.ModelConfig.Transducer.Decoder=File("decoder");
        config.ModelConfig.Transducer.Joiner=File("joiner");
        config.ModelConfig.Tokens=System.IO.Path.Combine(folder,"tokens.txt");
        config.ModelConfig.NumThreads=2;
        config.EnableEndpoint=1;
        config.Rule1MinTrailingSilence=1.6f;config.Rule2MinTrailingSilence=.5f;config.Rule3MinUtteranceLength=20;
        recognizer=new(config);stream=recognizer.CreateStream();
    }
    /// <summary>Takes the next sound. <paramref name="at"/> is when its last sample was played.</summary>
    internal IEnumerable<LiveWords> Push(float[] sound,long at){
        onset.Push(sound,at);
        stream.AcceptWaveform(16000,sound);
        var heard=new List<LiveWords>();
        while(recognizer.IsReady(stream)){
            recognizer.Decode(stream);
            string text=recognizer.GetResult(stream).Text.Trim().ToLowerInvariant();
            bool end=recognizer.IsEndpoint(stream);
            if(text!="" && (text!=last || end))heard.Add(new(text,end,onset.Began,at));
            last=text;
            if(end){recognizer.Reset(stream);last="";}
        }
        return heard;
    }
    public void Dispose(){stream.Dispose();recognizer.Dispose();}
}

/// <summary>When the current voice began. The words come a little later than the voice, so the loudness is what counts.</summary>
internal sealed class OnsetClock
{
    const int Slice=160; // 10 ms
    readonly List<(long At,double Loud)> recent=new();
    readonly float[] rest=new float[Slice];int filled;
    double floor=.0004;long lastLoud=long.MinValue/2;
    internal long Began {get;private set;}
    bool open;
    internal void Push(float[] sound,long at){
        for(int i=0;i<sound.Length;i++){
            rest[filled++]=sound[i];
            if(filled<Slice)continue;
            filled=0;double sum=0;foreach(var v in rest)sum+=v*v;
            Slice10(Math.Sqrt(sum/Slice),at-(sound.Length-1-i)/16);
        }
    }
    void Slice10(double loud,long at){
        floor=Math.Clamp(floor+(loud-floor)*(loud<floor?.2:.002),.0001,.02);
        bool voice=loud>Math.Max(.003,floor*3);
        if(voice){
            // A new voice needs a real pause before it, or it is the next word of the same one.
            if(!open && at-lastLoud>=250){Began=at-10;}
            open=true;lastLoud=at;
        }
        else if(at-lastLoud>=250)open=false;
    }
}

/// <summary>
/// Decides from a sentence whether someone gives this order to "me". A quote, a "don't", an order to somebody else and
/// a sentence that only contains the word are not orders. When in doubt it says no.
/// </summary>
internal static class SpokenOrder
{
    static readonly Dictionary<string,string> Kinds=new(){
        ["stop"]=@"stop|halt|cease|quit|pause|freeze|hold (?:it|on|up|off)|wait|that (?:s|is) (?:far |quite |more than )?enough|far enough|enough|that (?:ll|will) do|cut it out|knock it off|cancel",
        ["go"]=@"go (?:right )?ahead|go for it|go on|go again|get going|get started|go|start|begin|continue|carry on|keep going|resume|proceed",
    };
    const string Filler="please|now|okay|ok|hey|hi|alright|right|oh|no|wait|whoa|woah|just|and|so|well|then|quick|quickly|immediately|you|can|could|would|will|may|must|should|need|to|have|everyone|everybody|guys|all|actually|uh|um|er|hmm|yes|yeah|yep|good|great|perfect|fine|listen|look|sorry|seriously|ready|steady|set|one|two|three|four|five";
    // Whole phrases that lead up to an order without saying anything about somebody else.
    const string Preamble=@"i (?:need|want|would like|d like|beg|am asking|m asking) you to|you (?:ve )?(?:got to|gotta)|that (?:s|is) (?:it|all|far enough|enough)|(?:it s )?your turn|you re (?:up|on|done)|i m (?:ready|done)|we re (?:all )?(?:ready|done|set)|that (?:ll|will) do|for (?:goodness|god s|heaven s) sake|thank you|thanks|on your marks?|get (?:ready|set)|do me a favou?r|not (?:any ?more|again)";
    static readonly Regex Refused=new(@"\b(?:don t|do not|dont|never|not|no need to|no reason to|without|(?:won|can|didn|doesn|isn|shouldn|mustn|wouldn|couldn|haven|hasn|hadn|wasn|aren|ain) ?t|cannot|nobody|no one|hardly|barely|almost|nearly|instead of|rather than|before you|until (?:i|we|you|they|he|she)|till (?:i|we|you)|unless|if|when|whenever|once|as soon as|(?:should|could|would|must) have|used to|why did|did)\b");
    const string Speech=@"said|says|say|saying|told|tells|tell|telling|asked|asks|ask|asking|called|calls|yell(?:s|ed|ing)?|shout(?:s|ed|ing)?|scream(?:s|ed|ing)?|whisper(?:s|ed|ing)?|cried|repl(?:ied|ies)|announced|warned|begged|ordered";
    static readonly Regex Reported=new(@"\b(?:"+Speech+@"|wrote|writes|written|reads|read|heard|hear|quote|quoted|word|words|sign|song|sings?|sang|singing|line|lyrics|title|titled|script|character|means|meant|spells|spelled|pretend|imagine|remember)\b");
    // "Stop anna, he said" and "stop, that's what she told me": the quote is only given away at the end.
    static readonly Regex ReportedAfter=new(@"\b(?:he|she|they|we|people|somebody|someone|everybody|everyone|the \w+) (?:just |always |then |had )?(?:"+Speech+@")\b|\b(?:said|says|yelled|shouted|cried) (?:he|she|they|the|my|her|his)\b|\b(?:i|you) (?:yelled|shouted|screamed|told (?:him|her|them))\b");
    static readonly Regex Condition=new(@"\b(?:if|when|whenever|once|unless|as soon as|every time)\b(?! (?:you|we) (?:re|are) ready)");
    const string Soon=@"$|now\b|please\b|right (?:now|away|this)\b|immediately\b|at once\b|okay\b|ok\b|thanks\b|thank\b|everyone\b|everybody\b|guys\b|all of you\b";
    // What may follow the order without turning it into a remark about something else. "Stop that" is an order to me,
    // "stop that car" and "stop there on the way home" are not.
    const string AfterStop="(?:"+Soon+@"|(?:it|that|this|there|here|right there|right here)(?= (?:"+Soon+@"|is|s|isn|was|looks?|before|or|and|you|we|i|no|stop|wait|enough|don|clicking|pressing|for (?:a|one|now))\b|$)|right$|for (?:a|one|just|now|today|the moment)\b|everything\b|working\b|and\b|or\b|before\b|because\b|we\b|i\b|you\b|stop\b|wait\b|halt\b|hold\b|enough\b|no\b|something\b|(?:a|one|just a) (?:moment|minute|second|sec|bit)\b|what you\b|doing (?:that|this|it|what)\b|(?:clicking|pressing|tapping|hitting|pushing)\b|don t (?!stop|wait|quit)|do not (?!stop|wait|quit)|that s\b|there s\b|it s\b|the (?:job|work|machine|run)\b|the \w+ (?:is|are|s|looks?)\b)";
    const string AfterGo="(?:"+Soon+@"|(?:it|this|that)(?= (?:"+Soon+@")|$)|go\b|start\b|then$|again\b|whenever you|when you|if you re ready|we re (?:all )?(?:ready|set)\b|you can\b|you re (?:up|on|good|clear)\b|i m ready\b|(?:and |clicking |pressing )?(?:click|press|tap|hit|push)\b|(?:clicking|pressing|tapping)\b)";

    internal static string Plain(string words)=>Regex.Replace(Regex.Replace(words.ToLowerInvariant().Replace("’","'"),@"[^\p{L}\p{N}]+"," ").Trim(),@"\s+"," ");

    /// <param name="me">The name I go by, or empty when anyone who gives the order means me.</param>
    /// <param name="work">What I'm doing, such as "print", so that "stop printing" counts.</param>
    internal static bool IsFor(string sentence,string order,string me,string work=""){
        // Some recognisers leave the apostrophe out.
        string text=Regex.Replace(Plain(sentence),@"\b(that|there|it|what|let)s\b|\b(you|we)re\b|\b(do|wo|ca|did|does|is|should|would|could)nt\b",
            m=>m.Groups[1].Success?m.Groups[1].Value+" s":m.Groups[2].Success?m.Groups[2].Value+" re":m.Groups[3].Value+"n t");
        text=Regex.Replace(text,@"\bplea(?:s|d|sed)?\b","please"); // Recognised a little short.
        string kind=Plain(order);bool go=kind=="go",stop=!go;
        if(!Kinds.TryGetValue(kind,out var verbs))verbs=Regex.Escape(kind);
        me=Plain(me);
        if(me!="")text=NameIn(text,me,kind=="stop");
        // "Save" becomes "saving", "click" becomes "clicking".
        var stems=Plain(work).Split(' ').Where(w=>w.Length>3).Select(w=>Regex.Escape(w.EndsWith('e') || w.Length>4?w[..^1]:w)).ToList();
        string doing=stems.Count==0?"(?!)":$@"(?:the |all (?:the |that )?)?(?:{stems[0]}|(?:{string.Join('|',stems)})\w*ing\b)";
        // "Don't click any more" is another way to say stop.
        if(kind=="stop")verbs=$@"(?:don t|do not) (?:\w+ing |{(stems.Count==0?"click":stems[0])}\w* |(?:click|press|tap|hit|push|touch|do) )(?:it |that |this |anything |\w+ )?(?:any ?more|again|any further)|no more (?:clicking|pressing|tapping)|{verbs}";
        foreach(Match hit in Regex.Matches(text,$@"\b(?:{verbs})\b")){
            string before=text[..hit.Index].Trim(),after=text[(hit.Index+hit.Length)..].Trim();
            string tail=Regex.Replace(after,@"\bmyname\b"," ").Trim();tail=Regex.Replace(tail,@"\s+"," ");
            // "I said stop" is an order said twice, as long as nothing else is told.
            if(Regex.IsMatch(tail,"^(?:"+Soon+")"))before=Regex.Replace(before,@"\bi (?:said|say|am telling you to|m telling you to)$","").Trim();
            string scope=Regex.Replace(before,@"\b(?:"+Preamble+@")\b"," ");
            if(Refused.IsMatch(scope) || Reported.IsMatch(scope) || ReportedAfter.IsMatch(tail) || Condition.IsMatch(tail))continue;
            bool named=me!="" && (Regex.IsMatch(before,@"\bmyname\b") || Regex.IsMatch(after,@"\bmyname\b"));
            if(!named && me!="")continue;
            // "Hold on... okay, go." What was said before the "okay" is over.
            string over=go?@"|(?:stop|hold (?:on|it|off|up)|pause)(?=.*\b(?:okay|ok|alright|right|now|no)\b)":"";
            // Everything before the order has to be my name or a filler. "Sam stop" and "the bus will stop" are not for me.
            string left=Regex.Replace(scope,@"\b(?:myname|"+Filler+"|"+verbs+over+@")\b"," ").Trim();
            if(left!="" && !(stop && Regex.IsMatch(before,@"^(?:(?:"+Filler+@") )*myname and \w+$"))){
                // "Nova, the paper is wrong. Stop." My name opened the sentence, and the order stands at its end.
                if(!(stop && named && tail=="" && hit.Value is "stop" or "halt" && Regex.IsMatch(before,@"^(?:(?:"+Filler+@")\s)*myname\b(?! (?:is|was|has|had|s|and|will|always|gets?|wants?|makes?)\b)")
                    && Regex.IsMatch(before,@"\b(?:is|are|s|re|m|was|were|looks?|got|went|goes|has|have|see|broke|broken|jammed|wrong|done|finished|enough)\b")
                    && !Regex.IsMatch(before,@"\b(?:where|how|what|who|which|why)\b")
                    && !Regex.IsMatch(before,@"\b(?:the|a|an|to|will|ll|would|d|can|could|may|might|must|should|and|or|of|at|every|each|next|last|first|second|only|bus|tram|train|truck|pit|rest|full|non|my|your|his|her|our|their|this|that|same|no|i|he|she|it|they|we|you|me|him|them|us|people|always|just|finally)$")))continue;
            }
            // "You have to go, Nova" sends someone home. "You can go" and "go ahead" do not.
            if(hit.Value=="go" && Regex.IsMatch(before,@"\b(?:to|must|should|will|would|could)$"))continue;
            if(!Regex.IsMatch(tail,"^"+(go?AfterGo:AfterStop)) && !(stop && Regex.IsMatch(tail,"^"+doing))
                && !(go && stems.Count>0 && Regex.IsMatch(tail,$@"^(?:and |with )?{doing}")) && !(stop && hit.Value=="wait" && Regex.IsMatch(tail,@"^for (?:me|us|it|my)\b")))continue;
            // "Nova, stop? No, keep going." The last word counts.
            if(Regex.IsMatch(tail,@"\b(?:keep|continue|carry on|never mind|don t stop|do not stop|just kidding|not you|i meant|i mean)\b"))continue;
            if(stop && Regex.IsMatch(tail,@"\bgo(?: on| ahead)?$"))continue;
            if(go && Regex.IsMatch(tail,@"\b(?:stop|wait|hold (?:on|it|off)|not|no|don t|do not)\b"))continue;
            return true;
        }
        return false;
    }
    /// <summary>Whether a sentence that isn't over yet turns to me, and what I should do is still to come: "nova", "nova please".</summary>
    internal static bool Addressed(string sentence,string me){
        me=Plain(me);if(me=="")return false;
        string text=NameIn(Plain(sentence),me,false);
        return Regex.IsMatch(text,@"\bmyname(?: \w+){0,2}$") && !Refused.IsMatch(text) && !Reported.IsMatch(text) && !Regex.IsMatch(text,@"\b(?:keep|continue|carry on)\b");
    }
    // Speech recognition writes unusual names in its own way, such as "no va" or "nover".
    // Stopping once too often does no harm, so for "stop" a name may also begin with another sound, such as "zova".
    static string NameIn(string text,string me,bool loose){
        var words=text.Split(' ').ToList();string sound=Sound(me);
        for(int i=0;i<words.Count;i++){
            if(i+1<words.Count && me.Length>3 && (words[i]+words[i+1]==me || me.Length>5 && Sound(words[i]+words[i+1])==sound)){words[i]="myname";words.RemoveAt(i+1);continue;}
            if(words[i]==me || words[i].Length>2 && Sound(words[i])==sound || me.Length>3 && Math.Abs(words[i].Length-me.Length)<=1 && (loose || words[i][0]==me[0]) && Distance(words[i],me)<=1)words[i]="myname";
        }
        return string.Join(' ',words);
    }
    // One spelling for names that sound the same: Marcus and Markus, Priya and Pria, Sarah and Sara, Tom and Thom.
    static string Sound(string name)=>Regex.Replace(Regex.Replace(name.Replace("ph","f").Replace("ck","k").Replace('c','k').Replace('y','i').Replace('z','s'),"(?<=.)h",""),@"(.)\1+","$1");
    internal static int Distance(string a,string b){
        var row=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=1;i<=a.Length;i++){
            int corner=row[0];row[0]=i;
            for(int j=1;j<=b.Length;j++){int next=Math.Min(Math.Min(row[j],row[j-1])+1,corner+(a[i-1]==b[j-1]?0:1));corner=row[j];row[j]=next;}
        }
        return row[^1];
    }
}

/// <summary>
/// Which one of several things seen in a row someone means: 0 is the one on screen when they began to speak, -1 the one
/// before it, 2 the second after it. If they change their mind, the last wish counts. Null when they name none.
/// </summary>
internal static class SpokenReference
{
    const string Seen="pictures?|photos?|photographs?|pics?|images?|slides?|cards?|frames?|shots?";
    const string One="(?:one|picture|photo|photograph|pic|image|slide|card|frame|shot)";
    const string Count="one|two|three|four|five|1|2|3|4|5|(?:a )?couple(?: of)?";
    const string Thing=$"(?: (?<thing>{Seen}|ones?)| (?:steps?|items?|places?|spots?|more|further))?";
    // What may come after "the previous" or "back" when no picture word follows. "The next week" and "back home" are something else.
    const string Free=@"(?= ?(?:$|(?:please|no|nope|not|wait|sorry|actually|i|and|but|or|is|was|looks?|looked|instead|again|now|then|better|thanks|thank|okay|ok|right|uh|um|yes)\b))";
    const string Current=$"(?:this|the current|the present)(?: {One})?";
    // Someone who points says little else. "I'll be" and "nobody told me about" are not on this list.
    static readonly Regex Pointing=new($@"^(?:(?:no|nope|not|wait|actually|sorry|i|d|ll|mean|meant|want|like|liked|love|need|prefer|think|take|pick|choose|show|give|me|us|go|going|step|jump|move|skip|see|use|keep|make|it|is|it s|s|to|the|a|and|then|please|okay|ok|um|uh|er|hmm|well|oh|yes|yeah|let|lets|can|could|would|you|we|just|maybe|rather|now|hey|hold|stop|on|from|was|that|this|by|again|for|first|instead|{Seen}|ones?) ?)*$");
    static int Number(string word)=>word.Contains("couple",StringComparison.Ordinal)?2:word switch{"one" or "1"=>1,"two" or "2" or "second"=>2,"three" or "3" or "third"=>3,"four" or "4" or "fourth"=>4,_=>5};
    static int Way(Match m)=>m.Groups["way"].Value=="before"?-1:1;
    static int Beyond(Match m)=>m.Groups["prev"].Success?-1:m.Groups["next"].Success?1:0;

    static readonly (Regex Form,Func<Match,int> Offset,bool Weak)[] Forms=[
        // "The one before the previous one", "two after this", "the picture right before it".
        (new($@"\b(?:(?<n>{Count}|second|third|fourth|fifth)(?<!\b(?:a|one) second){Thing}|(?:the )?{One}) (?:that came |that was )?(?:just |right |immediately |directly )?(?<way>before|after|previous to|prior to)(?: (?:{Current}|(?<that>that|it)(?: {One})?|(?:the )?(?:(?<prev>previous|last)|(?<next>next))(?: {One})?|(?:the )?{One} (?:(?<prev>before)|(?<next>after))(?: (?:this|that|it))?)\b|{Free})"),
            m=>(m.Groups["n"].Success?Number(m.Groups["n"].Value):1)*Way(m)+Beyond(m),false),
        (new($@"\b(?<n>{Count}|second|third|fourth|fifth)(?<!\b(?:a|one) second){Thing} (?:back(?:wards?)?|earlier|ago|previous|prior)\b"),m=>-Number(m.Groups["n"].Value),true),
        (new($@"\b(?:(?:go|going|step|jump|move|skip) )?back(?:wards?)?(?: by)? (?<n>{Count}){Thing}\b"),m=>-Number(m.Groups["n"].Value),true),
        (new($@"\b(?<n>{Count}|second|third|fourth|fifth)(?<!\b(?:a|one) second){Thing} (?:ahead|later|forwards?|onward|further|next|(?<!\bone )on)\b"),m=>Number(m.Groups["n"].Value),true),
        (new($@"\b(?:(?:(?:go|going|step|jump|move|skip) )?(?:forwards?|ahead)(?: by)?|skip) (?<n>{Count}){Thing}\b"),m=>Number(m.Groups["n"].Value),true),
        (new($@"\b(?:the )?{One} (?:that |which )?(?:(?:we|i|you) (?:just |only just )(?:saw|had|seen|showed|looked at|passed|skipped)|(?:we|i|you) (?:saw|had|showed|looked at) (?:just )?(?:before|a (?:second|moment) ago)|that just (?:went|passed|disappeared|was))\b"),_=>-1,false),
        (new($@"\b(?:the )?{One} (?:(?:that s |that is |which is )?(?:showing|shown|(?:up )?on (?:the |my )?screen|up (?:right )?now|in front of (?:me|us|you))|(?:you|we|i) (?:see|(?:re|m|are|am) (?:showing|seeing|looking at|on)))\b"),_=>0,false),
        (new($@"\b(?:the )?(?:previous|preceding|prior|last|earlier) {One}\b"),_=>-1,false),
        (new($@"\b(?:the )?(?:(?:next|following|upcoming) {One}|{One} (?:coming up|coming next|that comes next|that follows))\b"),_=>1,false),
        (new($@"\b(?:the )?(?:previous|preceding){Free}"),_=>-1,true),
        (new($@"\b(?:the )?(?:next|following){Free}"),_=>1,true),
        (new($@"\b(?:just |right )?(?<way>before|after) (?:{Current}|that|it)\b{Free}"),Way,true),
        (new($@"\b(?:(?:go|step|jump|move) )?back(?:wards)?{Free}"),_=>-1,true),
        (new($@"\b(?:go|step|jump|move) forwards?{Free}"),_=>1,true),
        (new($@"\b(?:(?:this|that|the current|the same) {One}\b(?! (?:time|day|night|week|month|year|guy|person|thing)\b)|(?:this|that) (?:is|s) (?:the {One}|my favou?rite|it$))"),_=>0,false),
        (new($@"\b(?:this|that|right (?:here|there))(?= ?$| (?:please|no|wait|here|there|right|now|sorry|actually|instead)\b)"),_=>0,true),
    ];
    internal static int? Find(string sentence){
        // "Back to pictures" is how speech recognition writes "back two pictures".
        string text=Regex.Replace(SpokenOrder.Plain(sentence),@"\b(?:to|too)(?= (?:pictures|photos|images|slides|cards|frames|ones|items|steps|back|ahead|before|after|later|earlier)\b)|(?<=\bback )(?:to|too)$","two");
        text=Regex.Replace(text,@"\bfor(?= (?:pictures|photos|images|slides|back|ahead)\b)","four");
        text=Regex.Replace(Regex.Replace(text,@"\bpreviews(?= )","previous"),@"(?<=\b(?:previous|next|this|that|last) )won\b","one");
        var found=new List<(int At,int End,int Offset,Match Words,bool Weak,bool Refused)>();
        foreach(var (form,offset,weak) in Forms)
            foreach(Match m in form.Matches(text)){
                // "Two before that one" is one wish. An earlier form already took these words.
                if(found.Any(f=>m.Index<f.End && m.Index+m.Length>f.At))continue;
                // "This one is nicer than the previous one" and "not that one" name a picture without wanting it.
                bool refused=Regex.IsMatch(text[..m.Index].TrimEnd(),@"\b(?:not|isn t|instead of|rather than|than|forget|never mind|(?:looks?|looked|just|exactly) like|same as|similar to|(?:don t|do not|didn t) (?:want|like|mean|need|take|use|pick|choose|show me))$");
                found.Add((m.Index,m.Index+m.Length,offset(m),m,weak && !m.Groups["thing"].Success,refused));
            }
        int? wish=null;int end=0,named=0;bool any=false;
        foreach(var f in found.OrderBy(f=>f.At)){
            string between=text[end..f.At];
            if(f.Weak && !Pointing.IsMatch(between.Trim()))continue;
            int at=f.Offset;
            // "Before that" counts from the one just named. A bare "the one before" does so only when it would otherwise
            // repeat what was just taken back.
            bool open=f.Words.Groups["way"].Success && !Regex.IsMatch(f.Words.Value,@"\b(?:this|current|present|previous|last|next)\b") && Beyond(f.Words)==0;
            if(any && open && (f.Words.Groups["that"].Success || at==named))at+=named;
            any=true;named=at;
            if(!f.Refused &&
                // "Go back two, keep that one": the last words only point at what was already named. After "no" or
                // "actually" they are a new wish.
                (wish is null or 0 || at!=0 || f.Offset!=0 || Regex.IsMatch(between,@"\b(?:no|nope|now|wait|actually|sorry|instead|rather|mean|meant|make it|better|changed my mind|scratch that|correction)\b")))wish=at;
            end=f.End;
        }
        return wish;
    }
}
