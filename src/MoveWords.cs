using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// A small move or a sound step that the model chose, compared with the direction and the thing in the person's
/// own words. "A little higher on the page" never scrolls down. The words win, so nobody is asked anything.
/// Without such words the choice stands only if the request could mean it. Pure code: no model and no window.
/// </summary>
internal static class MoveWords
{
    const RegexOptions Options=RegexOptions.CultureInvariant;
    static bool Has(string q,string pattern)=>Regex.IsMatch(q,@"\b(?:"+pattern+@")\b",Options);
    static string Plain(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant(),@"['\u2019]",""),@"[^\p{L}\p{N}]+"," ").Trim();
    const string Sound="volume|audio|sound|music|speakers?|headphones?|loud|louder|quiet|quieter|softer|mute|unmute",
        Film="video|movie|film|clip|player|stream",Song="song|track|tune",
        // A request for something else. "Click the button on the left" and "open the mail below" move nothing.
        Other="click|press|tap|hit|select|choose|tick|check|open|launch|type|write|jot|send|reply|search|google|look up|draw|sketch|buy|order|delete|remove|sign|log|call|email|copy|paste|save|rename|close|shut|minimi[sz]e|remind|book|mark|decline|accept";
    // Words that name nothing. A request made only of these is about the page itself: "a bit further up", "keep going".
    static readonly HashSet<string> Small=new(("a an the i im id me my we us it its this that these those here there one some any is are was be do does did have has can could would will you your please to of on in at for from with and or so well "+
        "ok okay alright hey yo um uh oh now then just only let lets want need like get got take bring go going goes keep move moves continue carry see show look read reading more less bit little tad touch much too again further farther another other next last same rest way back forward "+
        "scroll scrolling page pages screen text part parts thing things up down upwards downwards above below beneath underneath under higher lower top bottom left right over all whats what comes first before after half whole couple few lines line paragraph slide slides nudge jump hop step head start end beginning website site article list comments reviews results footer header stuff").Split(' '));
    static bool Bare(string q)=>q.Split(' ').All(Small.Contains);
    // Told, asked about or quoted, not wanted.
    static bool Told(string q)=>Has(q,"says?|said|told|heard|he|she|they|(?<!i )was|were|nobody|everybody|always|yesterday") || Regex.IsMatch(q,@"^(?:(?:so|well|ok|okay|alright|hey|yo|um+|uh+|please|now|and|then|just) )*(?:is|are|does|do|did|why|how|who|when|i (?!need)\w+ed)\b",Options);

    const string Upward="up|upwards|above|higher|top",Downward="down|downwards|below|beneath|underneath|lower|bottom";
    // "Scroll down to the bigger picture", "go up to the video", "page down to the sound section": the way that was said, and what comes behind it is only the place.
    // Whoever only tells about it ("she said scroll down", "we scroll all day") does so before the way, so only that part is looked at.
    static bool Way(string text,string way)=>Regex.Split(text,@"[,.;!?]+\s").Select(Plain).Any(q=>{
        bool asks=Regex.IsMatch(q,Please,Options);
        var m=Regex.Match(q,@"\bscroll\w*(?: \w+){0,3}? (?:"+way+@")\b",Options);
        if(!m.Success && asks)m=Regex.Match(q,@"\b(?:page|go|get|move|jump|hop|head|skip|slide)(?: (?:me|us|back|right|just|further|all|the|way|a|bit|little|tad))* (?:"+way+@")(?: (?:a|bit|little|tad|more|further|again|back|page|screen))*(?: (?:to|until|till|past)\b(?! \d)|$)",Options);
        if(!m.Success)return false;
        string before=q[..m.Index].Trim();
        return !Told(before) && !Has(before,"never|dont|do not|not|without|instead") && (asks || !Regex.IsMatch(before,@"\b(?:we|they|you|i|people|users|always|often|usually|to|who|when|if)$",Options));
    });
    // "Back to the headline" stays on the page. "Back to the start page" leaves it.
    static readonly Regex Beginning=new(@"\b(?:back|return)(?: up)?(?: over)? to (?:the |its |this )?(?:(?:very )?(?:beginning|start|top|headline|title|heading|introduction|intro|opening)|first (?:paragraph|line|sentence|section|part|heading|row))\b(?! (?:page|screen|menu|site|tab|song|track|video)|(?: of)? (?:the |this |that )?(?:song|track|video|movie|film|album|playlist))",Options);
    // The wish is about the sound itself: "turn the music down", "louder", "too loud". "Down to the sound section" is a place.
    static bool Sounded(string q)=>Has(q,"louder|quieter|softer|(?:too|so|very) (?:loud|quiet|soft)|mute|unmute|silence|(?:turn|crank|keep) (?:it|this|that|them) (?:up|down)|(?:volume|sound|audio|music) (?:up|down|higher|lower|on|off|back)") ||
        Has(q,"(?:turn|bring|put|crank|drop|lower|raise|increase|decrease|reduce|boost|lift|cut|set|make|get|take|give|keep|want|need|more|less|higher|lower|up|down)(?: (?!to|until|past|page|scroll|go|find)\\w+){0,3} (?:volume|sound|audio|music|song|video|movie|speakers?|headphones?|playback)") && !Way(q,Upward+"|"+Downward);
    // The step's own words are in the sentence: "scroll" with its direction, "pause", "zoom in". Nothing else there overrules it.
    static bool Named(string text,string q,string value)=>value switch{
        "scroll up" or "page up"=>Way(text,Upward) || Has(q,"page up") && !Told(q) || Has(q,"(?:previous|last) page|page before"),
        "scroll down" or "page down"=>Way(text,Downward) || Has(q,"page down") && !Told(q) || Has(q,"next page|page after"),
        _ when Told(q) || Has(q,"never|dont|do not|not|without|instead")=>false,
        "zoom in" or "zoom out"=>Has(q,"zoom\\w*(?: \\w+)? "+value[5..]),
        "pause"=>Has(q,"pause"),
        "play"=>Has(q,"(?:play|start|resume|continue)(?: \\w+){0,3} (?:"+Film+")") && !Has(q,"full ?screen|next|previous|another|(?:fill|whole|entire) screen"),
        "find"=>Has(q,"find|look for|locate"),
        _=>false};

    // "I missed that paragraph, go up": the last part is the request when the first only tells why.
    static string Last(string text)
    {
        int cut=text.LastIndexOfAny([',',';','.','!','?'],Math.Max(0,text.Length-2));
        return cut>0 && Told(Plain(text[..cut])) && !Told(Plain(text[(cut+1)..])) && Regex.IsMatch(Plain(text[(cut+1)..]),Please,Options)?text[(cut+1)..]:text;
    }

    /// <summary>What the words themselves ask for. Empty when they name no direction, several when they name more than one.</summary>
    internal static HashSet<string> Said(string text)
    {
        var found=new HashSet<string>(StringComparer.Ordinal);
        string q=Plain(Last(text));
        int length=q.Split(' ').Length;
        // The way comes first, and what stands behind it is a place: "scroll down to where it says delete". Words about size
        // count beside it only as a wish of their own: "zoom in and scroll down".
        if(length<=20 && text.IndexOfAny(['"','“','”'])<0){
            if(Way(text,Upward))found.Add("scroll up");
            if(Way(text,Downward))found.Add("scroll down");
            if(length<=14 && !Told(q) && Beginning.IsMatch(q)){found.Remove("scroll down");found.Add("scroll up");}
        }
        if(found.Count>0){
            if(Has(q,"zoom\\w*(?: \\w+)? in|(?:make|get)(?: \\w+){1,3} (?:bigger|larger)"))found.Add("zoom in");
            if(Has(q,"zoom\\w*(?: \\w+)? out|(?:make|get)(?: \\w+){1,3} smaller"))found.Add("zoom out");
            return found;
        }
        // A long sentence tells a story or holds several jobs. A quote is somebody else's.
        if(length is 0 or >14 || text.IndexOfAny(['"','“','”'])>=0 || Told(q) || Has(q,"never|dont|do not|not|without|instead"))return found;
        bool tab=Has(q,"tabs?"),song=Has(q,Song) || Has(q,"play the one (?:after|before)"),film=Has(q,Film),sound=Has(q,Sound),other=Has(q,Other);
        if(tab){
            if(Has(q,"new|fresh|another|blank|extra|one more"))found.Add("new tab");
            if(Has(q,"next|further|forward|following|after|right(?! now| away)"))found.Add("next tab");
            if(Has(q,"previous|prior|back|before|earlier|last|left"))found.Add("previous tab");
            // "The tab to the left of this one", and "close the last tab" is another job.
            if(Has(q,"close|mute|pin|move|drag|which|name"))found.Clear();
            return found;
        }
        if(song && !Has(q,"search|find|look|called|about|volume|loud|louder|quieter|soft|softer|turn (?:up|down)|down|up")){
            if(Has(q,"next|skip|following|after"))found.Add("next track");
            if(Has(q,"previous|back|before"))found.Add("previous track");
            if(found.Count>0)return found;
        }
        if(!other && !sound && (film || song)){
            if(Has(q,"pause|freeze|hold")|| Has(q,"stop (?:the|this|that)"))found.Add("pause");
            else if(Has(q,"resume|continue|unpause"))found.Add("play");
            if(film && Has(q,"exit|leave|smaller|shrink|out of"))found.Add("exit full screen");
            else if(film && (Has(q,"full ?screen|fill (?:\\w+ ){0,3}screen|(?:whole|entire) screen") || !Has(q,"play|start|watch|resume|see|show") && Has(q,"bigger|larger|(?:make|get|want|need|put)(?: \\w+){1,3} (?:big|full)")))found.Add("full screen");
            return found;
        }
        if(Regex.IsMatch(q,"^(?:please |ok |okay |now |and )*(?:go )?back to (?!(?:the )?(?:last |first |next )?(?:"+Song+"|"+Film+@")\b)",Options) && !sound){found.Add("back");return found;}
        if(other || sound || song || film)return found;
        // "Find the bigger number" and "the page with the bigger pictures" name a thing by its size.
        bool thing=Has(q,"find|look for|where|locate|with (?:the |a |those )?(?:bigger|larger|smaller)") && !Has(q,"zoom|make|enlarge|magnify|shrink");
        if(!thing && Has(q,"zoom (?:\\w+ )?in|zoom closer|closer|bigger|larger|enlarge|magnify|blow (?:\\w+ ){0,3}up|(?:too|so|very) (?:\\w+ )?(?:small|tiny)|(?:hardly|barely|cant|cannot) (?:\\w+ )?read|is tiny"))found.Add("zoom in");
        if(!thing && Has(q,"zoom (?:\\w+ )?out|smaller|shrink|(?:too|so) (?:big|large|huge)|more of (?:the|this) page"))found.Add("zoom out");
        // "Zoom out, the pictures are too big" says it itself. The rest only tells why.
        if(found.Count>1 && Has(q,"zoom\\w*(?: \\w+)? in"))found.Remove("zoom out");
        else if(found.Count>1 && Has(q,"zoom\\w*(?: \\w+)? out"))found.Remove("zoom in");
        if(found.Count>0)return found;
        bool bare=Bare(q);
        bool asks=Regex.IsMatch(q,Please,Options);
        // "The stairs go up to the roof" asks for nothing. "Scroll" always does.
        bool Toward(string way)=>asks && Has(q,"(?:page|go|move|slide|nudge|jump|head)(?: (?!to)\\w+){0,3} (?:"+way+")") || bare && Has(q,way);
        if(Toward(Upward))found.Add("scroll up");
        if(Toward(Downward) || bare && Has(q,"comes (?:after|next)"))found.Add("scroll down");
        if(found.Count>0)return found;
        if(Has(q,"(?:go|take me|bring me|get me|hop|jump|return|head|step|move)(?: \\w+){0,3} (?:back|previous page|page before)|return to|previous page|(?:the )?page before|(?:page|where) (?:that )?i (?:came from|was)|last page") || q is "back" or "back please")found.Add("back");
        if(Has(q,"(?:go|take me|bring me|hop|jump|step|move)(?: \\w+){0,3} forward|page after") || q is "forward" or "forward please")found.Add("forward");
        return found;
    }

    static readonly string[] Moves=["scroll up","scroll down","page up","page down","next tab","previous tab","new tab","zoom in","zoom out","back","forward"];
    static readonly string[] Media=["next track","previous track","play","pause","full screen","exit full screen"];
    static string Family(string value)=>value.Replace("page ","scroll ");
    // "Again", "a bit more", "keep going": the words can't settle those, so the choice stands.
    static bool Could(string q,string value)=>Bare(q) || value switch{
        "find"=>Has(q,"find|look for|search|locate|where"),
        "zoom in" or "zoom out"=>Has(q,"zoom\\w*|text|size|letters|font|magnif\\w*"),
        "back" or "forward"=>Has(q,"(?:go|take me|bring me|get me|head|step) back|return|previous|undo|forward"),
        _ when value.EndsWith(" tab",StringComparison.Ordinal)=>Has(q,"tabs?"),
        _=>!Has(q,Other+"|"+Sound) && Has(q,"scroll\\w*|page (?:up|down)|further|rest of|end of|bottom|top of")};
    /// <summary>"Pon la siguiente" shares no word with "next track" and can still mean it.</summary>
    internal static bool Foreign(string text)=>!English(text,Plain(text));
    // Only sentences this can read. For another language the model's choice stands.
    static bool English(string text,string q)=>text.All(c=>c<0x80 || c is '\u2019' or '…' or '“' or '”') && !Has(q,"der|und|ist|bitte|nicht|ein|eine|mach|seite|nach|unten|oben|por|favor|el|los|una|pagina|baja|sube|abajo|arriba|les|vers|haut|bas|naar") && Has(q,"the|a|an|i|im|my|me|this|that|it|is|to|of|on|in|for|and|please|you|up|down|back|page|tab|next|more|less|at|was|were|let|lets|go|what|whats|why|thats|dont|no|id|good|okay|well|hey|alright|resume|stop|press|open|play|how|explain|show|find|see|read|could|can");
    const string Please=@"^(?:(?:so|well|ok|okay|alright|hey|yo|um+|uh+|please|now|and|then|just) )*(?:(?:can|could|would|will) you|i want|i need|id like|i would like|let me|let us|lets|get|put|make|show|take|bring|give|start|stop|continue|resume|go|play|pause|skip|move|slide|nudge|jump|head|page|scroll|find|turn|set|add|read|(?:"+Other+@"))\b";

    /// <summary>The step to do for this request. The model's own choice when the words agree or say nothing against it.</summary>
    /// <param name="audio">Whether the request supports this sound step (Intent.SupportsAudio).</param>
    internal static (string Kind,string Value) Settle(string kind,string value,string text,Func<string,string,bool> audio)
    {
        string v=value.ToLowerInvariant(),q=Plain(Last(text));
        bool sound=v is "volume up" or "volume down" or "mute" or "unmute",clock=v is "time" or "date",move=Moves.Contains(v) || v=="find";
        // Any other view is a button of the page and has its own checks.
        if(kind is not ("navigation" or "system" or "view") || !sound && !clock && !move && !Media.Contains(v) || q.Length==0)return (kind,value);
        bool heard=Sounded(q);
        // "Go up to the video" is no wish about the volume, whatever the model says.
        if(sound && audio(text,v) && (heard || !Way(text,Upward+"|"+Downward)))return (kind,value);
        if(move && Named(text,q,v) || kind=="view" && Named(text,q,v))return (kind,value);
        var said=Said(text);
        if(said.Any(s=>Family(v)==s))return (kind,value);
        if(clock && (said.Count==0 && !English(text,q) || Has(q,v=="time"?"time|late|clock|hours?|minutes?|oclock|(?:until|till) (?:midnight|noon|midday|\\d+|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)":"date|days?|today|tomorrow|month|year|week\\w*|until|till")))return (kind,value);
        if(said.Count==1)return Step(said.First());
        var other=!heard || Told(q) || !Regex.IsMatch(q,Please,Options) && q.Split(' ').Length>5?null:new[]{"volume up","volume down","unmute","mute"}.FirstOrDefault(a=>audio(text,a));
        if(other!=null)return ("system",other);
        if(sound)return (kind,value); // The caller refuses it, as before.
        if(kind=="view" || !clock && (said.Count>1 || !English(text,q) || (!Told(q) || v.EndsWith(" tab",StringComparison.Ordinal)) && Could(q,v)))return (kind,value);
        // Nothing in the request is about such a step. A request goes to the planner, which looks at the window. The rest is talk.
        return (Regex.IsMatch(q,Please,Options)?"control":"chat","");
    }
    static (string,string) Step(string value)=>(Media.Contains(value)?"view":"navigation",value);
    /// <summary>The first scroll of a task: "up" or "down". Later ones may need either direction.</summary>
    internal static string Scroll(string goal,string way)=>Said(goal) is {Count:1} said && said.First() is "scroll up" or "scroll down"?Said(goal).First()[7..]:way;
}
