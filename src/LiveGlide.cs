using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

/// <summary>
/// Something that keeps moving slowly while the person talks: scrolling, zooming, a slider or the volume. "Faster", "a bit
/// more", "back a little" and "stop" take effect while the words are still being said. No model is asked.
/// </summary>
/// <param name="Kind">scroll, zoom, slider or volume.</param>
/// <param name="Way">1 is down for scrolling, and more, in or louder for the others.</param>
internal sealed record GlideRequest(string Kind,int Way,string Name,double Pace)
{
    const string Lead=@"^(?:(?:um+|uh+|hey|okay|ok|so|now|please|just|godview|can you|could you|would you|will you|let s|i want you to|i d like you to) )+";
    const string Adverb=@"(?:(?<very>very|really|super) )?(?<slow>slowly|slow|gently|gradually|smoothly)|(?<fast>quickly|fast)|bit by bit|little by little|automatically|by itself|on its own|for me|please|now";
    const string Until=@"(?:and )?(?:until|till|(?:and )?stop when) (?:i (?:say|tell you|ask you|said)(?: you)?(?: to)?(?: (?:stop|enough|so|when|to stop))?|(?:it|this|that) (?:looks|sounds|feels|is|s) (?:about |just )?(?:right|good|nice|okay|ok|fine|perfect|better|big enough|small enough|loud enough|quiet enough|bright enough|dark enough)|i m (?:done|finished|happy)|the (?:end|bottom|top))";
    const string While=@"(?:while|as|so) i (?:can )?(?:read|m reading|am reading|follow|look|watch|listen|m looking)(?: (?:it|this|that|along|at it|the (?:page|article|text)))?";
    static readonly Regex More=new(@"^(?:"+Until+"|"+While+"|"+Adverb+@")(?: |$)");
    static readonly Regex Talk=new(@"\b(?:don t|do not|never|how|why|what|did|does|if|example|means?)\b");
    static readonly (string Kind,Regex Start)[] Starts=[
        ("scroll",new(@"^(?<go>keep(?: on)? |start |carry on )?(?<auto>auto )?(?:scroll|scrolling|autoscroll)(?: (?<on>on))?(?: (?:through )?(?:the|this) (?:page|article|text|document|window|screen|list|website))?(?: (?<way>up|down))?(?: (?:the|this) (?:page|article|text|document|window|screen|list|website))?(?: |$)")),
        ("zoom",new(@"^(?<go>keep(?: on)? |start |carry on )?(?:zoom|zooming)(?: (?:the|this) (?:page|text|picture|window))?(?: (?<way>in|out))?(?: (?:on )?(?:the|this|it) ?(?:page|text|picture|window)?)?(?: |$)")),
        ("volume",new(@"^(?<go>keep(?: on)? |start |carry on )?(?:(?:turn|turning|bring|bringing|fade|fading|move|moving) (?:the |my )?(?:volume|sound|audio|music) (?<way>up|down)|(?:turn|turning|bring|bringing) (?<way>up|down) (?:the |my )?(?:volume|sound|audio|music)|(?<way>raise|raising|increase|increasing|lower|lowering|reduce|reducing|decrease|decreasing) (?:the |my )?(?:volume|sound|audio))(?: |$)")),
        ("slider",new(@"^(?<go>keep(?: on)? |start |carry on )?(?:drag|dragging|move|moving|slide|sliding|turn|turning|push|pushing) (?:(?:the|my) (?<name>[a-z][a-z ]{1,30}?) (?:slider|knob|dial)|(?<name>this|that)(?: (?:slider|knob|dial)))(?: (?:to the )?(?<way>up|down|left|right))?(?: |$)"))];
    /// <summary>Null when it isn't a request to keep something moving. Every word has to fit, so nothing else is taken for one.</summary>
    internal static GlideRequest? Read(string request){
        if(request.Length>200)return null;
        string said=Regex.Replace(SpokenOrder.Plain(request),Lead,"");
        if(Regex.Match(said,@"^(?:slowly|gently|gradually|smoothly) ") is {Success:true} early)said=said[early.Length..]+" slowly";
        foreach(var (kind,start) in Starts){
            var m=start.Match(said);if(!m.Success)continue;
            string rest=said[m.Length..].Trim();bool keeps=m.Groups["go"].Success || m.Groups["auto"].Success || said.StartsWith("autoscroll",StringComparison.Ordinal),slowly=false;double pace=1;
            while(rest!=""){
                var next=More.Match(rest);if(!next.Success)return null;
                if(next.Groups["slow"].Success){slowly=true;pace=next.Groups["very"].Success?.35:.6;}
                else if(next.Groups["fast"].Success)pace=2;
                else if(Regex.IsMatch(next.Value,@"^(?:and |until|till|stop when|while|as |so )"))keeps=true;
                rest=rest[next.Length..].Trim();
            }
            // "Scroll down slowly" is one careful step already. The others have no slow step, so there "slowly" is enough.
            if(!keeps && !(slowly && kind!="scroll") || Talk.IsMatch(Regex.Replace(said,Until,"")))return null;
            string way=m.Groups["way"].Value;
            int to=kind=="scroll"?(way=="up"?-1:1):way is "down" or "left" or "out" or "lower" or "lowering" or "reduce" or "reducing" or "decrease" or "decreasing"?-1:1;
            return new(kind,to,m.Groups["name"].Value,pace);
        }
        return null;
    }
}

/// <summary>What one sentence, or the part of it that was said so far, does to something that is moving.</summary>
/// <param name="Speed">Times the speed before the sentence.</param>
/// <param name="Way">1 or -1 for a named direction, 2 for the other way round, 0 for no change.</param>
/// <param name="Nudge">Small steps of their own. "More" goes on in the direction it moves, so it has no fixed sign.</param>
internal sealed record GlideSteer(double Speed=1,int Way=0,int Nudge=0,bool Relative=true,bool? Moves=null,bool Stop=false,bool Done=false,bool Maybe=false)
{
    internal static readonly GlideSteer Nothing=new();
    /// <summary>It waits because of a sound that nobody could read. If nothing more comes, it goes on by itself.</summary>
    static readonly GlideSteer Doubt=new(Moves:false,Maybe:true);
    const string Small=@"(?:just )?(?:(?:a )?(?:tiny |little |wee )?(?:little|bit|touch|tad|hair|smidge|smidgen|notch|step)(?: bit)?|one (?:notch|step|line)|(?:a )?(?:couple|few)(?: of)? (?:lines|notches|steps)|slightly|some)";
    const string Big=@"(?:(?:a )?(?:whole )?lot|much|way|far)";
    const string Verb=@"(?:(?:(?:start|keep(?: on)?|try) )?(?:(?:go|scroll|move|head|zoom|slide|pull|keep|come|coming|get|make|turn|bring|take|do|drag|push|nudge|bump|crank|ramp|ease|creep|back|send|speed|slow|going|scrolling|moving|zooming|turning|sliding|dragging|pulling)(?: (?:it|this|that))?)(?: (?:back|on|over|all the way))?|start|keep) ";
    const string Lead="(?:"+Verb+")?";
    const string Dirs=@"up|down|left|right|higher|lower|louder|quieter|softer|bigger|smaller|larger|closer|in|out|less|brighter|darker";
    const string Toward=@"(?:to|toward|towards) the (?<dir>top|bottom|end|start|beginning|left|right)";
    const string Is=@"(?:(?:that|it|this|you|we) (?:s|is|re|are|was|were)(?: going| still| moving)? )?";
    const string Moment=@"(?:second|moment|sec|minute|bit)";
    static readonly (string What,Regex Form)[] Forms=new (string,string)[]{
        ("stop",@"(?:stop|halt|cancel|abort)(?: (?:it|that|this|there|here|right there|now|scrolling|zooming|moving|everything))?|(?:that s |that is )?enough(?: (?:scrolling|zooming|moving|of that))?|no more|i m (?:done|finished)|that ll do|that will do|quit(?: (?:it|that|scrolling|zooming|moving))?|cut it out|knock it off|end it(?: (?:there|here|now))?"),
        ("go",@"going|(?:don t|do not|never) stop|keep (?:going|scrolling|moving|zooming|it going|on)|go (?:on|ahead)|carry on|(?:you can )?(?:continue|resume|proceed)|(?:i m (?:done|finished|good) |okay )?(?:with (?:that|this|it)(?: (?:part|bit|page))? )(?:carry on|go on|keep going|continue)|(?:i m )?ready(?: to go on)?|start (?:again|moving|scrolling)"),
        ("done",@"(?:(?:that|it|this) (?:s|is|looks|sounds|works) |looks |sounds )(?:about |just |pretty |really )?(?:right|good|great|fine|perfect|okay|ok|nice|it|the one|for me|lovely|ideal)|(?:that|this) works|perfect|just right|there (?:we|you) go|beautiful|lovely|excellent|we re good|that s the (?:one|spot|volume|size|level|zoom|look)(?: i (?:want|wanted|like))?|(?:leave|keep) it (?:like (?:that|this)|(?:right )?(?:there|here|at that))"),
        ("wait",@"(?:(?:wait|pause|hold (?:on|it|up)|hold|hang on|hang tight|freeze|stay|sit tight)(?: (?:it|right there|right here|there|here))?|give me (?:a|one|just a)(?: little)? "+Moment+"|(?:one|just a) "+Moment+@"|(?:right )?there)(?: for (?:a|one|just a) "+Moment+"| (?:a|one) "+Moment+@"| (?:let me|while i|so i can|i need to|i want to)(?: \w+){1,5}$)?"),
        ("toofar",Is+@"(?:"+Small+@" )?too (?:far|much)|(?:that|it) (?:s|is|was) (?:"+Small+@" )?much|(?:you |it |we )?(?:overshot|passed|missed|went (?:"+Small+@" )?(?:past|over|too far))(?: (?:it|that|the mark))?(?: "+Small+")?"),
        ("too",Is+@"(?:still )?(?:"+Small+" |"+Big+@" )?too (?<too>loud|quiet|soft|big|small|high|low|bright|dark)"),
        ("slower",Lead+@"(?:(?<small>"+Small+")|(?<big>"+Big+@"))? ?(?:slower|gentler|more (?:slowly|gently|gradually))(?: (?<small>"+Small+@"))?|slow(?: it)? down(?: (?:(?<small>"+Small+")|(?<big>"+Big+@")))?|slowly|gently|(?:ease (?:off|up)|slow it|take it (?:easy|slow(?:ly)?)|easy does it)(?: (?<small>"+Small+"))?|"+Is+@"(?:(?<small>"+Small+")|(?<big>"+Big+@"))? ?too (?:fast|quick)|not (?:so|that|too|as) (?:fast|quick(?:ly)?)|easy|(?:i )?can t keep up|you re (?:flying|racing|rushing)|creep it along"),
        ("faster",Lead+@"(?:(?:up|along|down) )?(?:(?<small>"+Small+")|(?<big>"+Big+@"))? ?(?:faster|quicker|more quickly)(?: than (?:that|this))?(?: (?<small>"+Small+@"))?|(?:i read|i m) faster than (?:that|this)|speed(?: it| things)? up(?: (?:(?<small>"+Small+")|(?<big>"+Big+@")))?|hurry(?: (?:it )?(?:up|along))?|pick (?:up the (?:pace|speed)|it up)|(?:move|step|get) (?:it|this) (?:along|moving)|step on it|"+Is+@"(?:(?<small>"+Small+")|(?<big>"+Big+@"))? ?(?:too slow|crawling|dragging)|not (?:so|that|too) slow(?:ly)?|(?:don t )?take all day(?: (?:with|on) it)?"),
        ("nudgeback",Lead+@"back(?:wards)? (?:"+Small+")|"+Lead+Small+@" back(?:wards)?"),
        ("nudge",Lead+@"(?:"+Small+@") (?:more|further|farther)|one more(?: (?:notch|step|bit|line))?"),
        ("nudgeway",Lead+"(?:"+Small+@") (?:more )?(?:to the )?(?<dir>"+Dirs+")|"+Lead+"(?:to the )?(?<dir>"+Dirs+") (?:"+Small+")"),
        ("reverse",Lead+"(?:"+Is+@")?(?:going |go )?(?:in )?(?:the )?(?:other|opposite|wrong) (?:way|direction)(?: round| around)?|reverse(?: (?:it|that|direction))?|(?:go )?back(?:wards)?|(?:turn|flip|switch)(?: (?:it|that))? (?:around|round)"),
        ("way",Lead+@"(?:back )?(?:to the )?(?<dir>"+Dirs+@")(?: again)?(?: (?:to|toward|towards) the (?:top|bottom|end|start|beginning))?|"+Lead+Toward+"|crank it"),
        ("more",Lead+@"more|go|again"),
        ("",@"please|now|okay|ok|hey|godview|um+|uh+|oh|ooh|whoa|woah|no|nope|yeah|yep|yes|and|then|so|just|well|thanks|thank you|right|good|great|nice|alright|all right|actually|instead|sorry|this time")
    }.Select(f=>(f.Item1,new Regex(@"^(?:"+f.Item2+@")(?= |$)",RegexOptions.CultureInvariant))).ToArray();
    // An unfinished sentence often ends in the middle of one of these.
    static readonly Regex Opening=new(@"^(?:(?:that|it|this|you|i)(?: (?:s|is|m|re|looks|sounds|was))?(?: (?:about|just|pretty|still|a|way|much|little|bit|too))*|(?:go|scroll|move|make it|make|turn it|turn|bring it|take it|zoom|keep|come|get|hold|hang|slow|slow it|speed|speed it|leave|leave it|don|don t|do|do not|never|not|not so|not that|not too|the|the other|to|to the|too|other|one|just|carry|all)(?: (?:"+Small+@"|a|a little|way|much|a lot))?|"+Small+"(?: too)?|"+Big+@"(?: too)?|a|a tiny|a whole|give me(?: a)?|let me|cut it?|knock it?|quit|pick(?: up| it)?(?: the)?|ease|i can t(?: keep)?|"+Verb.TrimEnd()+")$");

    /// <summary>Null when it isn't about the movement, such as somebody who reads aloud or talks to someone else.</summary>
    /// <param name="final">False while the sentence goes on. Then its last words may still be unfinished.</param>
    internal static GlideSteer? Read(string words,bool final,string kind){
        if(words==GlideWords.Unknown)return Doubt;
        string rest=Regex.Replace(SpokenOrder.Plain(words),@"\b(that|there|it|let)s\b|\bdont\b|\byoure\b",m=>m.Value switch{"dont"=>"don t","youre"=>"you re",_=>m.Groups[1].Value+" s"});
        if(rest=="")return null;
        if(rest.Split(' ').Length>12)return null;
        var all=new GlideSteer();bool any=false;string earlier="";
        while(rest!=""){
            Match? hit=null;string what="";
            foreach(var (w,form) in Forms){
                var m=form.Match(rest);
                // The longest one counts, so "slow down" isn't "down". Of two equal ones the first in the list.
                if(m.Success && (hit==null || m.Length>hit.Length)){hit=m;what=w;}
            }
            // "There" is where a slider should stay. While reading it is only a word.
            if(what=="wait" && kind!="slider" && hit!.Value=="there")hit=null;
            if(hit==null || kind=="scroll" && what is "way" or "nudgeway" && hit.Groups["dir"].Value is not ("" or "up" or "down" or "lower" or "higher" or "top" or "bottom" or "end" or "start" or "beginning")){
                if(!final && (any && !rest.Contains(' ') || Opening.IsMatch(rest)))return all;
                return null;
            }
            // "Too far, back a little" is one step back, not two.
            if(!(what=="nudgeback" && earlier=="toofar"))all=all.And(what,hit,kind);
            if(what!=""){any=true;earlier=what;}
            rest=rest[hit.Length..].Trim();
        }
        return any || !final?all:null;
    }
    // While something moves, only a few words are likely. So a short sentence that sounds like one of them is taken for it.
    static readonly (Regex Heard,string Meant)[] Sounds=new (string,string)[]{
        ("(?:[bvpfm]ast(?:er|a|o|ers)|bastard|foster|pastor|fast her)","faster"),("(?:slow|slur|solo)(?:er|her|ers|wer)","slower"),("(?:flow|slowed|snow|slow) down","slow down"),
        ("(?:wade|weight|way?t|weit)","wait"),("(?:st[oa]b(?: it)?|snob|stopped|stops)","stop"),("(?:quiet her|quite her|quieters)","quieter"),("loud her","louder")
    }.Select(f=>(new Regex(@"(?<=^|^(?:a|a bit|a little|much|a lot|bit) )"+f.Item1+@"(?= please$|$)",RegexOptions.CultureInvariant),f.Item2)).ToArray();
    /// <summary>Only for a sentence that has ended. The first word of a longer one may sound like anything.</summary>
    internal static string Meant(string words,string kind){
        string said=SpokenOrder.Plain(words);
        if(said.Split(' ').Length>4)return said;
        said=Regex.Replace(said,@"\b(going|little|more|back|faster|slower)s$","$1");
        said=Regex.Replace(said,@"^(?:s (?=a |that )|the (?=\w+er$))","");
        if(kind=="zoom")said=Regex.Replace(said,@"^(?:[zsjbl]\w{1,4}|ze them|some) ?(ou[td]|aud|in)$",m=>"zoom "+(m.Groups[1].Value=="in"?"in":"out"));
        foreach(var (heard,meant) in Sounds)said=heard.Replace(said,meant);
        return said;
    }
    GlideSteer And(string what,Match m,string kind){
        double By(double normal)=>m.Groups["big"].Success?normal*normal:m.Groups["small"].Success?Math.Sqrt(normal):normal;
        int Dir(string d)=>kind=="scroll"?d is "" or "down" or "lower" or "bottom" or "end"?1:-1:
            d is "" or "up" or "right" or "higher" or "louder" or "bigger" or "larger" or "closer" or "in" or "brighter" or "top" or "end"?1:-1;
        switch(what){
            case "stop":return this with{Stop=true};
            // A page has no place where it is right. "That's good" may mean the speed, but it may also mean enough.
            case "done":return kind!="scroll"?this with{Done=true}:Regex.IsMatch(m.Value,"^(?:that|it|this) (?:s|is) (?:just |pretty |really )?(?:good|enough)")?this with{Moves=false}:this;
            case "wait":return this with{Moves=false};
            case "go":case "more":return this with{Moves=true};
            case "faster":return this with{Speed=Speed*By(1.7),Moves=true};
            case "slower":return this with{Speed=Speed/By(1.7),Moves=true};
            case "reverse":return this with{Way=Way switch{0=>2,2=>0,_=>-Way},Moves=true};
            case "way":return this with{Way=Dir(m.Groups["dir"].Value),Moves=true};
            case "nudge":return Step(1,true);
            case "nudgeback":case "toofar":return Step(-1,true);
            case "nudgeway":return Step(Dir(m.Groups["dir"].Value),false);
            case "too":return Step(m.Groups["too"].Value is "loud" or "big" or "high" or "bright"?-1:1,false);
        }
        return this;
        // A slider that gets a last small step waits there. A page goes on.
        GlideSteer Step(int by,bool relative)=>this with{Nudge=Nudge+by,Relative=relative,Moves=kind=="scroll"?Moves:false};
    }
}

/// <summary>
/// Whether something the person said ends live mode. While it presses things, a wrong end only costs asking again and a missed one keeps
/// clicking. So everything that begins like a stop counts, whatever follows, and so does a "stop" at the end.
/// </summary>
internal static class LiveStop
{
    const string Lead=@"(?:(?:please|okay|ok|hey|oh|uh|um|ah|now|just|well|and|but|so|then|right|alright|all right|god ?view|orbit|i said to|i said|i say|i told you to|i told you|can you|could you|would you|you can|you should|you need to|you have to|i want you to|i need you to|let s|whoa|woah|yeah|yes|sorry|actually|quick|quickly) )*";
    static readonly Regex Start=new("^"+Lead+@"(?:stop\w*|stob|halt|wait|hold (?:on|it|up|off)|hang on|paus\w*|enough|(?:that s|that is|that was|it s|this is) (?:enough|it|all|wrong|not)|that (?:ll|will) do|quit|cancel|abort|freeze|no|nope|don t|do not|dont|never mind|nevermind|leave (?:it|that|this)|end (?:it|this|that|the|live)|cut it out|knock it off|give it a rest|turn (?:it|that|this|live mode) off|turn off live mode|switch (?:it|that|live mode) off|get off|let go|take your hands off|i m done|we re done|finish(?: up| it| now)?$)(?: |$)",RegexOptions.CultureInvariant);
    // "Don't stop" is the opposite.
    static readonly Regex GoOn=new("^"+Lead+@"(?:no )*(?:don t|do not|dont|never) (?:you )?(?:ever )?(?:stop|pause|quit|wait|halt)\b",RegexOptions.CultureInvariant);
    // "Robin stop", "I told you to wait". Not "the next stop" or "until they stop".
    internal static bool Said(string words){
        string said=Regex.Replace(SpokenOrder.Plain(words),@"\b(that|it|let)s\b",m=>m.Groups[1].Value+" s");
        return said!="" && !GoOn.IsMatch(said) && (Start.IsMatch(said) || GlideWords.Halts(said));
    }
}

/// <summary>
/// Joins the ways the same words arrive: the ordinary one, and the quick one that reads a short order the moment the voice falls
/// quiet. "Stop" is the one word that must never be missed, so everything that sounds like it makes it wait. A wrong pause costs
/// little: "keep going" goes on, and a sentence that goes on as ordinary talk does so by itself.
/// </summary>
internal sealed class GlideWords(string kind)
{
    /// <summary>A short sound that could have been anything. Nobody could read it, so it counts as "wait".</summary>
    internal const string Unknown="?";
    /// <summary>The same, but something in it sounded like "stop". Then it waits until the person says more.</summary>
    internal const string Likely="?!";
    const string Pause="wait";
    // What speech models write for "stop", "wait", "enough", "hold on" and "that's good". Words that are common in ordinary talk aren't here.
    const string Like=@"(?:un)?st[ao][bp]+(?:it|er|ed|ing|s)?|stu[bmp]*|sto|snob|snub|daub|wait|wade|weight|pause|paws|enough|enuf|hold on|cold on|old on|halt|cancel|quit|that s good|that s enough|that good|freeze|whoa|woah";
    static readonly Regex Whole=new(@"^(?:(?:please|okay|ok|hey|no|oh|uh|um|now|just|but|and|the|a|i|it|he|god ?view) ){0,3}(?:"+Like+@")(?: (?:it|that|this|now|please|there|on|a|second|moment|here)){0,3}$",RegexOptions.CultureInvariant);
    static readonly Regex Tail=new(@"(?:^| )(?:st[ao]p+(?: it| now| please)?|wait|enough|hold on|pause|that s good|that s enough)$",RegexOptions.CultureInvariant);
    static readonly Regex Other=new(@"\b(?:don t|do not|not|never|can t|won t|didn t|doesn t|without|how|when|where|why|if|until|who|let|bus|train|next|last|full|non|to|the|a) (?:\w+ )?$",RegexOptions.CultureInvariant);
    static readonly string[] Kinds=["scroll","zoom","slider","volume"];
    string quick="";bool halted;
    static string Plain(string words)=>Regex.Replace(SpokenOrder.Plain(words),@"^(?:o k(?:ay)?|o|kay|k)(?= )","okay");
    static bool Stops(string plain)=>Whole.IsMatch(plain);
    static bool EndsWithStop(string plain)=>Tail.Match(plain) is {Success:true} m && !Other.IsMatch(plain[..m.Index]+" ");
    static int Count(string plain)=>plain==""?0:plain.Split(' ').Length;
    static bool Orders(string words,string kind)=>GlideSteer.Read(words,true,kind) is {} g && g!=GlideSteer.Nothing;
    /// <summary>Clearly "stop" or one of the others at the end, for sound that is read over music, again and again.</summary>
    internal static bool Halts(string words)=>EndsWithStop(Plain(words));
    /// <summary>Clear enough to act on. Anything else that is short is worth a second, more careful reading.</summary>
    internal static bool Clear(string words)=>Plain(words) is var plain && (Stops(plain) || EndsWithStop(plain) || Kinds.Any(k=>Orders(GlideSteer.Meant(plain,k),k)));
    /// <summary>One word that begins like "stop", or is close to "wait".</summary>
    internal static bool Near(string words)=>Plain(words) is var one && Regex.IsMatch(one,"^(?:s(?:t[aeiou]|c[aou]|l[ao]p|n[aou])[a-z]{1,3}|white|way|wave)$") && !Stops(one) && !Kinds.Any(k=>Orders(GlideSteer.Meant(one,k),k));
    /// <summary>No word at all, or one that sounds a little like "stop".</summary>
    internal static bool Doubtful(string words)=>Plain(words).Replace(" ","") is var one && (one.Length<=1 || Count(Plain(words))==1 && Regex.IsMatch(one,"^(?:s[tcpkn]|[sdt]h?[aou][mnpbf])"));
    /// <summary>One or two short words. "Yeah" and "okay" are what the reader likes to hear in any video, so they don't count.</summary>
    internal static bool Brief(string words)=>Plain(words) is var said && Count(said)<=2 && said.Length<=10 && !Regex.IsMatch(said,"^(?:yeah|okay|o k|ok|mm.*)$");
    internal static bool Short(string words)=>Count(Plain(words))<=4;
    // What the readers make of a "stop" they didn't catch: stuff, still, stalk, scope, snap, start, dop, shot.
    static readonly Regex Alike=new(@"\b(?:s[tckpn][a-z]{1,6}|sh?[aou][bptd]|[dt][aou][pb]{1,2})\b",RegexOptions.CultureInvariant);
    internal static bool CouldBeStop(string words)=>Plain(words) is var said && Count(said)<=3 && Alike.IsMatch(said);
    /// <summary>The words that count now, or null when they bring nothing new.</summary>
    internal string? Take(string words,bool final,bool early){
        if(words==Likely){halted=true;return quick=Pause;}
        if(words==Unknown){halted=true;return quick=quick==Pause?Pause:Unknown;}
        string plain=Plain(words),meant=GlideSteer.Meant(plain,kind);
        if(early){
            if(Orders(meant,kind)){halted=GlideSteer.Read(meant,true,kind) is {Moves:false} or {Stop:true} or {Done:true};return quick=meant;}
            if(!Stops(plain) && !EndsWithStop(plain))return null;
            halted=true;return quick=Pause;
        }
        string now=final?meant:plain;
        if(quick!=""){
            if(quick==Unknown && CouldBeStop(plain))quick=Pause;
            // The ordinary way is a little behind, and says the same words again from their beginning.
            if(!final && quick.StartsWith(plain,StringComparison.Ordinal))return null;
            // It may also have heard a short order less well. A longer sentence was no order, and takes it back.
            if((EndsWithStop(plain) || Count(plain)<=(halted?5:Math.Max(2,Count(quick)))) && !Orders(now,kind))now=quick;
            // One bare word at the end of something like "stop" is no order to go on. "Keep going" is.
            else if(halted && Regex.IsMatch(plain,"^(?:go|more|again|on|start|got|top)$"))now=quick;
        }
        else if(!Orders(now,kind) && (Stops(plain) || final && EndsWithStop(plain)))now=Pause;
        if(final){quick="";halted=false;}
        return now==Unknown?null:now; // It already waits for that, or has gone on.
    }
}

/// <summary>
/// A pause for a sound that nobody could read. A real "stop" is mostly recognized a moment later, and then it stays. Otherwise the
/// movement goes on by itself, but only once: whoever says something again soon after means it.
/// </summary>
internal sealed class DoubtfulPause
{
    internal const int Lasts=1200,Again=4000;
    long at=-1,went=-Again;
    internal void Starts(long now){if(at<0 && now-went>=Again)at=now;}
    internal void Ends()=>at=-1;
    /// <summary>True once, when it is time to go on.</summary>
    internal bool Over(long now){if(at<0 || now-at<Lasts)return false;at=-1;went=now;return true;}
}

/// <summary>What is moved. Everything about the window itself is checked by the loop before each step.</summary>
internal interface IGlideHand:IDisposable
{
    /// <summary>The smallest step worth sending, in points for scrolling, in percent for a slider or the volume, in clicks for zooming.</summary>
    double Least {get;}
    /// <summary>Whether a step is real keyboard input, which mustn't be taken for the person's.</summary>
    bool Presses {get;}
    /// <summary>Moves by this much. False when it is already as far as it goes that way.</summary>
    bool Move(double by);
}

internal sealed partial class LiveLoop
{
    internal IGlideHand? Hand {get;init;}
    LiveEnd? over;
    /// <summary>Keeps something moving at one speed, and changes that the moment the person says so.</summary>
    sealed class GlideSkill(LiveLoop loop,GlideRequest want):LiveSkill(loop)
    {
        const long Settle=350,Rest=120_000;const double Slowest=.12,Fastest=9;
        // Before the sentence that is being said now, so that a sentence which turns into something else can be taken back.
        sealed record State(double Speed,int Way,bool Moves);
        State now=new(want.Pace,want.Way,true),before=new(want.Pace,want.Way,true);
        long sentence=long.MinValue,at=-1,rested=-1,doneAt=-1;double owed,nudge,stepped;int limit;readonly DoubtfulPause doubt=new();
        // Points or percent a second, clicks a second for zooming.
        readonly double pace=want.Kind switch{"scroll"=>55,"zoom"=>1.2,"slider"=>8,_=>6},small=want.Kind switch{"scroll"=>110,"zoom"=>1,"slider"=>3,_=>4};
        internal override void Heard(LiveWords words){
            if(words.Began!=sentence){sentence=words.Began;before=now;stepped=0;}
            doneAt=-1;
            var steer=GlideSteer.Read(words.Text,words.Final,want.Kind);
            if(steer is {Maybe:true}){if(now.Moves){now=now with{Moves=false};doubt.Starts(Loop.Now);}return;}
            doubt.Ends();
            // Somebody reads aloud or talks to someone else. Whatever its first words did is taken back.
            if(steer==null){now=before;Step(0);return;}
            if(steer.Stop){Loop.over=new("Stopped.",true);return;}
            if(steer.Done){doneAt=words.Final?Loop.Now-Settle:Loop.Now;now=now with{Moves=false};return;}
            now=new(Math.Clamp(before.Speed*steer.Speed,Slowest,Fastest),steer.Way switch{0=>before.Way,2=>-before.Way,_=>steer.Way},steer.Moves??before.Moves);
            Step(steer.Nudge*small*(steer.Relative?before.Way:1));
            limit=0;
            Loop.note?.Invoke($"speed {now.Speed:0.00}, way {now.Way}, {(now.Moves?"moves":"waits")}, step {stepped:0}");
            void Step(double total){nudge+=total-stepped;stepped=total;}
        }
        internal override void See(LiveFrame frame,CancellationToken token){
            long t=Loop.Now;double passed=at<0?0:Math.Min(100,t-at)/1000.0;at=t;
            if(doneAt>=0 && t-doneAt>=Settle){Loop.over=new("Okay, I left it there.",true);return;}
            if(Loop.hold?.Invoke()==true)return;
            if(doubt.Over(t)){now=now with{Moves=true};before=before with{Moves=true};Loop.note?.Invoke("nothing more came, so it goes on");}
            if(now.Moves && limit!=now.Way){owed+=now.Way*pace*now.Speed*passed;Loop.useful=t;rested=-1;}
            else{
                if(rested<0)rested=t;
                if(t-rested<Rest)Loop.useful=t;
                else{Loop.over=new("Nothing more came for two minutes, so I stopped.",true);return;}
            }
            if(nudge!=0){
                double part=Math.Sign(nudge)*Math.Min(Math.Abs(nudge),Math.Max(Loop.Hand!.Least,small*4*passed));
                nudge-=part;owed+=part;
            }
            if(Math.Abs(owed)<Loop.Hand!.Least)return;
            Loop.Guard(token);
            double by=Math.Truncate(owed/Loop.Hand.Least)*Loop.Hand.Least;owed-=by;
            bool moved=Loop.Hand.Move(by);
            if(Loop.Hand.Presses)Loop.Acted();
            if(moved){Loop.presses++;return;}
            owed=nudge=0;
            if(want.Kind=="scroll"){Loop.over=new(by>0?"That’s the end of the page.":"That’s the top of the page.",true);return;}
            limit=Math.Sign(by);Loop.note?.Invoke("as far as it goes");
        }
    }
}
