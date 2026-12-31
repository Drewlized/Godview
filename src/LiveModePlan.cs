using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// What live mode was asked to do, in a few fixed words. The model fills it in once, before anything starts. After that
/// it isn't asked again, and nothing heard or seen can change it.
/// </summary>
internal sealed record LivePlan(string Do,string Start,string Press,string Me,string Order,string Then,string Thing,string Among,string Cue)
{
    /// <summary>Whether the person spoke of pressing letters or keys. Otherwise the mouse is used. The model has no say in this.</summary>
    internal bool Keys {get;init;}
    /// <summary>Something that keeps moving while the person talks. It never comes from the model.</summary>
    internal GlideRequest? Glide {get;init;}
    /// <summary>One thing to wait for and one thing to do. It never comes from the model.</summary>
    internal ReactAsk? React {get;init;}
    internal static LivePlan For(ReactAsk react)=>new("react","","","","","","","",""){React=react};
    internal static LivePlan For(GlideRequest glide)=>new("glide","","","","","","","",""){Glide=glide};
    internal const string Instructions=
        "You turn a request into one short plan for a helper that watches one window, hears its sound and reacts fast. "+
        "It can do only these jobs:\n"+
        "repeat: press the same control again and again until a voice gives an order. "+
        "Fields: press = the name written on that control, me = the name the voice calls the helper by, "+
        "order = what the voice orders, then = the name written on the control to press when the order comes. Names of controls, not of keys.\n"+
        "recall: a slideshow. Pictures, slides or photos are shown one at a time. A voice means one of them, for example this one or the previous one, and it must be picked afterwards.\n"+
        "follow: several lookalike objects are on the screen together and swap places. One of them has to be tracked with the eyes and picked at the end. No voice is needed. "+
        "Fields: thing = one word for what is hidden or marked, among = one word for the lookalike objects, cue = one word that the window shows when it is time to pick.\n"+
        "match: a sign is shown and the button with the same sign has to be pressed, or it is shown what belongs to whom, and later the right one has to be pressed for each. Often both in one request, with several rounds. A voice may change what belongs to whom. All of it is done by pressing buttons.\n"+
        "beat: play along in time. Marks, notes or arrows travel towards a row of labelled keys, and each key must be pressed when its mark arrives. It can also repeat what a partner played before. Not for recognizing a melody or adding sounds to a film.\n"+
        "none: the request needs anything else, such as dragging, drawing, typing, comparing melodies, making a plan, or moving through menus.\n"+
        "start = the name of the button to press once at the beginning. Use \"\" for anything the request doesn't say. "+
        "Copy words from the request and never invent any. A request can have numbered steps, extra rules and a game's name around the job. That changes nothing. Choose none only when no job fits. Reply with JSON only.\n"+
        "Examples:\n"+
        "\"Press Deal as soon as it lights up, and hit Leave the moment the dealer calls Max to stop\" -> {\"do\":\"repeat\",\"start\":\"\",\"press\":\"Deal\",\"me\":\"Max\",\"order\":\"stop\",\"then\":\"Leave\"}\n"+
        "\"Click Begin. A guide shows paintings and at some point says that one, or the one before. Pick the painting from the wall afterwards\" -> {\"do\":\"recall\",\"start\":\"Begin\"}\n"+
        "\"Three hats swap places and a coin is under one of them. Choose the right hat when it says guess\" -> {\"do\":\"follow\",\"start\":\"\",\"thing\":\"coin\",\"among\":\"hats\",\"cue\":\"guess\"}\n"+
        "\"Press Open. 1. Learn which key each guest has. 2. Signs come up, press the button with the same sign. 3. A voice may give two guests each other's key. 4. At the end press the right key for every guest\" -> {\"do\":\"match\",\"start\":\"Open\"}\n"+
        "\"Hit Go. Arrows drop down the screen, tap the matching key when each one lands on the row at the bottom\" -> {\"do\":\"beat\",\"start\":\"Go\"}\n"+
        "\"Listen to the guests and plan a table and a time for each of them\" -> {\"do\":\"none\"}\n"+
        "\"Open Settings, then Sound, then Output\" -> {\"do\":\"none\"}\n"+
        "\"Hit the drum on every beat of the song\" -> {\"do\":\"none\"}";
    static readonly (string Do,string[] Fields)[] Jobs=[("none",[]),("repeat",["start","press","me","order","then"]),("recall",["start"]),("match",["start"]),("beat",["start"]),("follow",["start","thing","among","cue"])];
    /// <summary>The only shapes the model can answer in, one for each job.</summary>
    internal static object Format{get{
        object Job((string Do,string[] Fields) job){
            var parts=new Dictionary<string,object>{["do"]=new Dictionary<string,object>{["const"]=job.Do}};
            foreach(string f in job.Fields)parts[f]=f=="order"?new Dictionary<string,object>{["type"]="string",["enum"]=new[]{"stop","go"}}:
                new Dictionary<string,object>{["type"]="string",["minLength"]=f is "press" or "among"?1:0,["maxLength"]=40};
            return new{type="object",properties=parts,required=(string[])["do",..job.Fields],additionalProperties=false};
        }
        return new{type="json_schema",json_schema=new{name="live",strict=true,schema=new{anyOf=Jobs.Select(Job).ToArray()}}};
    }}
    /// <summary>
    /// Reads an answer. Null when it is not a plan that can be carried out, or when it names something the request doesn't.
    /// The model can choose among the person's words, never add its own.
    /// </summary>
    internal static LivePlan? Read(string json,string request){
        try{
            using var doc=JsonDocument.Parse(json);
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)return null;
            string Get(string name)=>root.TryGetProperty(name,out var v) && v.ValueKind==JsonValueKind.String?Regex.Replace(v.GetString()!,@"[\p{C}\s]+"," ").Trim():"";
            string said=" "+SpokenOrder.Plain(request)+" ";
            bool Said(string words)=>words=="" || words.Length<=40 && SpokenOrder.Plain(words) is {Length:>0} w && (said.Contains(" "+w+" ",StringComparison.Ordinal) || w.EndsWith('s') && said.Contains(" "+w[..^1]+" ",StringComparison.Ordinal));
            var plan=new LivePlan(Get("do"),Get("start"),Get("press"),Get("me"),Get("order"),Get("then"),Get("thing"),Get("among"),Get("cue"));
            // A name for me, a cue or a second control can be left out. What is pressed again and again can't.
            if(!Said(plan.Start))plan=plan with{Start=""};
            if(!Said(plan.Press) || !Said(plan.Then) || !Said(plan.Among))return null;
            if(!Said(plan.Thing))plan=plan with{Thing=""};
            // Someone who gives the order isn't the one it is for: "until the lady says stop".
            if(!Said(plan.Me) || plan.Me!="" && !Regex.IsMatch(said,$@"\b(?:tells?|told|telling|calls?|asks?|asking|orders?|to|for|you are|you re|i am|i m|my name is|your name is|named|as) (?:out )?{Regex.Escape(SpokenOrder.Plain(plan.Me))}\b"))plan=plan with{Me=""};
            if(!Said(plan.Cue))plan=plan with{Cue=""};
            if(Same(plan.Press,plan.Start))plan=plan with{Start=""}; // The same control again and again needs no first press.
            if(Same(plan.Then,plan.Press) || Same(plan.Then,plan.Start))plan=plan with{Then=""};
            bool Same(string a,string b)=>SpokenOrder.Plain(a)==SpokenOrder.Plain(b);
            return plan.Do switch{
                "repeat" when plan.Press!="" && plan.Order is "stop" or "go" && !Same(plan.Press,"start") && !Key(plan.Press) && !Key(plan.Then) && Ordered(said,plan.Order)=>plan,
                "match" when Matched.IsMatch(said) && !Handwork.IsMatch(said)=>plan,
                "recall" when Heard.IsMatch(said)=>plan,
                "beat" when Travels.IsMatch(said)=>plan with{Keys=Regex.IsMatch(said,@"\b(?:letters?|keys?|keyboard)\b")},
                "follow" when plan.Among!=""=>plan,
                _=>null};
        }catch(JsonException){return null;}
    }
    // Playing along needs something that arrives somewhere, such as "when a note reaches the keys". They come from above only.
    static readonly Regex Travels=new(@"\b(?:when|as|once|moment|time|each|every)\b.{0,50}\b(?:reach(?:es)?|lands?|arrives?|touch(?:es)?|hits?|gets? to|falls? on|drops? on)\b.{0,25}\b(?:keys?|letters?|it|its|line|bottom|row|squares?|buttons?|pads?)\b");
    // Waiting for a voice only makes sense when the request speaks of one.
    static readonly Regex Heard=new(@"\b(?:hear|heard|hears|listen|listening|voice|voices|told|tells?|says?|said|speaks?|speaker|spoken|calls?|audio|sound)\b");
    // Matching is only done when the request speaks of it.
    static readonly Regex Matched=new(@"\b(?:match|matches|matching|matched|same|pairs?|belongs?|goes with|remember|memori[sz]e|which \w+ (?:each|every)|(?:right|correct) \w+ (?:for|to) (?:each|every)|swap|swapped)\b");
    // It only presses buttons. A request that also needs typing or dragging isn't done by half.
    static readonly Regex Handwork=new(@"\b(?:type|types|typing|write|writing|fill (?:in|out)|cells?|spreadsheet|drag|drags|dragging|draw|draws|drawing)\b");
    // The order has to be in the request as something that is said, such as "until she says stop".
    static bool Ordered(string said,string order)=>Regex.IsMatch(said,
        $@"\b(?:hear|hears|told|tells?|says?|said|calls?|asks?|orders?|voice)\b.{{0,40}}\b{(order=="go"?"(?:go|start|begin|continue|resume)":"(?:stop|halt|quit|pause|wait|enough)")}\b");
    /// <summary>Whether the person named live mode itself.</summary>
    internal static bool Asked(string request)=>Regex.IsMatch(SpokenOrder.Plain(request),@"\blive mode\b");
    /// <summary>Whether a request may be one for live mode at all. Only then is the model asked for a plan, so nothing else gets slower.</summary>
    internal static bool Likely(string request){
        string said=SpokenOrder.Plain(request);
        if(Asked(request))return true;
        if(!Regex.IsMatch(said,@"\b(?:click|clicking|press|pressing|tap|tapping|hit|hitting|pick|choose|select|find|play|point)\b"))return false;
        return Heard.IsMatch(said) && Regex.IsMatch(said,@"\b(?:until|till|when|whenever|once|while|as soon as|the moment|listen|afterwards|then)\b") ||
            Regex.IsMatch(said,@"\b(?:follow|track|keep (?:an eye|your eyes|watching)|watch|remember|memori[sz]e|match|matching|swap|swaps|swapped|shuffle|shuffles|shuffled|changes? places)\b") ||
            Travels.IsMatch(said);
    }
    static bool Key(string name)=>Regex.IsMatch(SpokenOrder.Plain(name),@"^(?:space|spacebar|enter|return|tab|esc|escape|shift|ctrl|control|alt|key|arrow|up|down|left|right|backspace|delete)$");
    internal bool Listens=>Do is "repeat" or "recall" or "match";
    /// <summary>Every control the plan may press by name. Nothing else is ever pressed by name.</summary>
    internal IEnumerable<string> Names(){foreach(string n in new[]{Start,Press,Then}.Concat(React?.Names()??[]))if(n!="")yield return n;}
    /// <summary>What the person agrees to before it starts.</summary>
    internal string Question(string window){
        string first=Start==""?"":$"press “{Start}” once, then ";
        string rest=Do switch{
            "repeat"=>$"keep pressing “{Press}” until a voice in this window tells {(Me==""?"me":Me)} to {(Order=="go"?"go on":"stop")}"+(Then==""?"":$", then press “{Then}”"),
            "match"=>"remember what belongs to whom, take changes that a voice in this window asks for, and click the button that fits what is shown",
            "recall"=>"watch the pictures, listen for which one is meant, and click that one",
            "beat"=>(Keys?"press the letters, digits or arrow keys that this window shows on its keys":"click the keys that this window shows")+", each one when its mark arrives",
            _=>$"watch the {(Thing==""?Among:Thing)}, follow it among the {Among}, and click it when it’s time"};
        return $"In “{window}”, I’ll {first}{rest}. If it starts again, so do I. I only use this window, and I stop when you say stop, press Esc, use the mouse or switch windows.";
    }
}
