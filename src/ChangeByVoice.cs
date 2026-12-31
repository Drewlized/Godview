using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum Part{
    None,Aloud,Loudness,Pace,Voice,Microphone,MicrophoneLevel,Cue,KeepListening,Glow,GlowMoves,LessMotion,WindowsMotion,Orb,Light,OnTop,KeepTimers,
    Answers,AskFirst,Memory,Model,LargeModel,Open,List,Back
}
/// <summary>One change to Godview itself. On is for switches. Level is a whole number to go to, Step a number to add.</summary>
/// <param name="Name">The voice, microphone, model, answer style or page that was named. "" means the next one.</param>
internal sealed record SettingChange(Part Part,bool On=false,int? Level=null,int Step=0,string Name="");

/// <summary>Reads requests that change Godview itself, such as "talk quieter" or "use the other microphone".
/// It only reads words. The whole request must match, so "read this page out loud" keeps its own meaning.</summary>
internal static class ChangeByVoice
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    const string Your="(?:the |your |its |godviews? )?";
    const string Voices="(?:voice|speech|talking|speaking|spoken (?:replies|answers|voice))(?: (?:volume|loudness|level))?";
    const string Mic="(?:the |my |your )?(?:microphone|mic|mike)";
    const string MicSize=Mic+"(?: (?:volume|level|sensitivity|gain))?";
    // "Your" is what makes it about Godview. "Read my messages out loud" is about the screen.
    const string Yours="(?:your |godviews? )";
    const string Said="(?:your (?:replies|answers|messages|text))",Spoken="(?:"+Said+"|(?:all )?(?:things|stuff|everything))";
    const string Aloud="(?:out loud|aloud|to me|out)";
    const string Ai="(?:ai|ai model|model|brain|language model)";
    const string Always="(?: (?:from now on|all the time|always|every time|anymore|any more|any longer))?";
    static Regex R(string form)=>new("^(?:"+form+")"+Always+"$",Opt);

    static readonly (Regex Form,Func<Match,SettingChange?> Read)[] forms=[
        // Reading replies aloud.
        (R($"(?:stop|quit|no more|dont|do not|never) (?:read|reading|say|saying|speak|speaking) (?:{Spoken} )?(?:out loud|aloud|to me)|(?:stop|quit|dont|do not|never) (?:read|reading|speak|speaking|say|saying) your (?:replies|answers)(?: {Aloud})?"
            +$"|(?:turn|switch) off (?:{Yours}(?:voice|speech)|the voice|{Your}spoken (?:replies|answers|voice))|(?:turn|switch) (?:{Yours}(?:voice|speech)|the voice|{Your}spoken (?:replies|answers)) off|mute (?:yourself|your voice|godview)|(?:answer|reply) (?:me )?(?:in|with) (?:text|words) only|(?:only|just) (?:show|write) (?:me )?your (?:answers|replies|text|words)"),_=>new(Part.Aloud)),
        (R($"(?:start )?(?:read|reading|say|saying|speak|speaking) (?:{Said}|replies|all replies) (?:out loud|aloud|to me)|always read everything (?:out loud|aloud|to me)|read everything (?:out loud|aloud|to me) (?:from now on|always|every time|all the time)|(?:answer|reply|talk|speak)(?: to me)? (?:out loud|aloud)|(?:read|speak) your (?:replies|answers)"
            +$"|(?:turn|switch) on (?:{Yours}(?:voice|speech)|the voice|{Your}spoken (?:replies|answers|voice))|(?:turn|switch) (?:{Yours}(?:voice|speech)|the voice|{Your}spoken (?:replies|answers))(?: back)? on|unmute (?:yourself|your voice|godview)"),_=>new(Part.Aloud,true)),

        // How loud it talks. The PC's own volume is a different request.
        (R($"(?:talk|speak|be|say it|say things) (?:(?:much|way|even|a lot) )?(?:quieter|softer|less loud|less loudly|more (?:quietly|softly))|(?:talk|speak) (?:quietly|softly)|(?:turn|bring) down your {Voices}|(?:turn|bring) your {Voices} (?:way )?down|(?:lower|reduce|decrease) your {Voices}"
            +$"|make your {Voices} (?:quieter|softer|lower)|(?:you|your voice)(?: (?:are|re|is|s|talk|speak|sounds?))* (?:(?:way|much) )?too loud(?:ly)?|(?:dont|do not) (?:talk|speak|be) (?:so|that) loud(?:ly)?|keep your voice down"),_=>new(Part.Loudness,Step:-20)),
        (R($"(?:talk|speak|be|say it|say things) (?:(?:much|way|even|a lot) )?(?:louder|more loudly)|(?:talk|speak) (?:loudly|up)|(?:turn|bring) up your {Voices}|(?:turn|bring) your {Voices} (?:way )?up|(?:raise|increase) your {Voices}"
            +$"|make your {Voices} louder|(?:you|your voice)(?: (?:are|re|is|s|talk|speak|sounds?))* (?:(?:way|much) )?too (?:quiet|soft|quietly|softly)"),_=>new(Part.Loudness,Step:20)),
        (R($"(?:set|turn|put|change|make) your {Voices} (?:up |down )?(?:to |at )?(?<n>[a-z0-9 ]+?)(?: percent)?"),m=>Number(m) is int n?new(Part.Loudness,Level:n):null),

        // How fast it talks.
        (R("(?:talk|speak|read) (?:(?:much|way|even|a lot) )?(?:slower|more slowly|less fast)|(?:talk|speak) slowly|slow down your (?:voice|speech|talking)|slow your (?:voice|speech|talking) down|make your (?:voice|speech) slower"
            +"|(?:you|your voice)(?: (?:are|re|is|s|talk|speak|talking|speaking))+ (?:(?:way|much) )?too (?:fast|quick|quickly)|(?:dont|do not) (?:talk|speak) (?:so|that) fast"),_=>new(Part.Pace,Step:-1)),
        (R("(?:talk|speak|read) (?:(?:much|way|even|a lot) )?(?:faster|quicker|more quickly)|(?:talk|speak) (?:fast|quickly)|speed up your (?:voice|speech|talking)|speed your (?:voice|speech|talking) up|make your (?:voice|speech) faster"
            +"|(?:you|your voice)(?: (?:are|re|is|s|talk|speak|talking|speaking))+ (?:(?:way|much) )?too (?:slow|slowly)"),_=>new(Part.Pace,Step:1)),
        (R("(?:talk|speak) (?:at )?(?:a |your )?(?:normal|normally|regular|default)(?: speed| pace)?"),_=>new(Part.Pace,Level:100)),

        // Which voice.
        (R("(?:use|try|pick|choose|give me|switch to|change to|talk with|speak with|talk in|speak in) (?:a |an |another |the )?(?:(?:different|other|new|next|another) )?voice|(?:change|switch) (?:your|the) voice"),
            m=>Regex.IsMatch(m.Value,"different|other|new|next|another|^change|^switch your|^switch the")?new(Part.Voice):null),
        (R("(?:change|switch|set) (?:your|the) voice to (?:a |an |the )?(?<name>[a-z0-9 ]+?)(?: voice)?|(?:use|try|pick|choose|switch to|change to) (?:a |an |the )?(?<name>[a-z0-9 ]+?) voice"),
            // A writing style, a product and "my own voice" are something else.
            m=>Regex.IsMatch(m.Groups["name"].Value,@"^(?:active|passive|google|text|a|the|your|same|.*\bhundred\b.*|(?:my|his|her|their)\b.*|own)$|\b(?:in|on|for)\b")?null:new(Part.Voice,Name:Which(m.Groups["name"].Value,"different|other|new|next|another"))),

        // Which microphone, and how loud it is.
        (R($"(?:use|try|pick|choose|switch to|change to) (?:the |my |a |an )?(?:other|another|next|different|second) (?:microphone|mic|mike)|(?:change|switch) {Mic}s?|(?:change|switch) (?:the |my )?(?:microphones|mics)"),_=>new(Part.Microphone)),
        (R($"(?:change|switch|set) {Mic} to (?:the |my )?(?<name>[a-z0-9 ]+?)(?: (?:microphone|mic|mike|one))?|(?:use|try|pick|choose|switch to|change to|listen to|listen with) (?:the |my )?(?<name>[a-z0-9 ]+?) (?:microphone|mic|mike)"),
            // "In Discord" is that app's own setting.
            m=>Number(m,"name")==null && !Regex.IsMatch(m.Groups["name"].Value,@"\b(?:in|on|for|inside)\b")?new(Part.Microphone,Name:Which(m.Groups["name"].Value,"other|another|next|different|second")):null),
        (R($"(?:turn|bring) down {MicSize}|(?:turn|bring) {MicSize} (?:way )?down|(?:lower|reduce|decrease) {MicSize}|make {MicSize} (?:quieter|softer|lower|less loud|less sensitive)|{MicSize}(?: (?:is|s))? (?:(?:way|much) )?too (?:loud|sensitive|high)"),_=>new(Part.MicrophoneLevel,Step:-1)),
        (R($"(?:turn|bring) up {MicSize}|(?:turn|bring) {MicSize} (?:way )?up|(?:raise|increase|boost) {MicSize}|make {MicSize} (?:louder|higher|more sensitive)|{MicSize}(?: (?:is|s))? (?:(?:way|much) )?too (?:quiet|soft|low)"),_=>new(Part.MicrophoneLevel,Step:1)),
        (R($"(?:set|turn|put|change) {MicSize} (?:up |down )?(?:to |at )(?<n>[a-z0-9 ]+?)(?: percent)?"),m=>Number(m) is >0 and int n?new(Part.MicrophoneLevel,Level:n):null),

        (R("(?:turn|switch) off (?:the |your )?(?:beeps?|chime|listening sound|start sound|microphone sound)|(?:turn|switch) (?:the |your )?(?:beeps?|chime|listening sound|start sound|microphone sound) off|(?:stop|no more|quit) (?:the )?(?:beeping|beeps?|chime|listening sound)|(?:dont|do not) beep(?: when you listen)?"),_=>new(Part.Cue)),
        (R("(?:turn|switch) on (?:the |your |a )?(?:beeps?|chime|listening sound|start sound|microphone sound)|(?:turn|switch) (?:the |your )?(?:beeps?|chime|listening sound|start sound|microphone sound) on|(?:beep|play a sound|make a sound) when you(?: (?:are|re|start))? listen(?:ing)?"),_=>new(Part.Cue,true)),

        (R($"(?:keep listening|keep {Mic} on|leave {Mic} on|stay on) (?:all the time|always|after (?:each|every|a|one|my) (?:request|reply|answer)|until i (?:stop you|say stop))|always listen|always keep listening|always keep {Mic} on"),_=>new(Part.KeepListening,true)),
        (R("(?:stop listening|turn off|close the microphone) after (?:each|every|a|one|my) (?:request|reply|answer|thing)|(?:only|just) listen (?:when|if|after) i (?:press|click|ask|tap|say so|press the button|click the microphone|press the microphone)|(?:dont|do not) (?:always listen|keep listening|listen all the time)"),_=>new(Part.KeepListening)),

        // Looks.
        (R("(?:turn|switch) on (?:the )?moving glow|(?:turn|switch) (?:the )?moving glow on|(?:make|let) the glow move"),_=>new(Part.GlowMoves,true)),
        (R("(?:turn|switch) off (?:the )?moving glow|(?:turn|switch) (?:the )?moving glow off|stop the glow (?:from )?moving|make the glow (?:still|steady|stand still)|keep the glow still"),_=>new(Part.GlowMoves)),
        (R("(?:use |show )?(?:less|fewer) (?:motion|movement|animations?)|reduce your (?:motion|movement|animations?)|(?:turn|switch) off your (?:animations?|motion)|(?:turn|switch) your (?:animations?|motion) off|(?:stop|no more of) your animations?"),_=>new(Part.LessMotion,true)),
        (R("(?:use |show )?more (?:motion|movement|animations?)|(?:turn|switch) on your (?:animations?|motion)|(?:turn|switch) your (?:animations?|motion)(?: back)? on|bring back your animations?"),_=>new(Part.LessMotion)),
        (R("(?:follow|use|copy) (?:the )?windows (?:animation|motion)(?: settings?)?"),_=>new(Part.WindowsMotion,true)),
        (R("(?:dont|do not|stop) (?:follow|following|using|copying) (?:the )?windows (?:animation|motion)(?: settings?)?"),_=>new(Part.WindowsMotion)),
        (R("(?:hide|remove|get rid of|turn off|lose) (?:(?:the |your )?orb|your (?:circle|ball))|turn (?:(?:the |your )?orb|your (?:circle|ball)) off|(?:use|show|give me) (?:(?:the |a |only the |just the )?plain|(?:only |just )?your (?:plain|small|simple)) bar|make (?:the|your) bar plain"),_=>new(Part.Orb)),
        (R("(?:show|bring back|turn on|use) (?:me )?(?:(?:the |your )?orb|your (?:circle|ball))|turn (?:(?:the |your )?orb|your (?:circle|ball))(?: back)? on"),_=>new(Part.Orb,true)),
        (R("(?:make|turn) (?:the |your )?(?:(?:godview|settings) )?(?:bar|panel|bar and panel) (?:white|light|bright)|use (?:the |a )?(?:white|light) (?:bar|panel)"),_=>new(Part.Light,true)),
        (R("(?:make|turn) (?:the |your )?(?:(?:godview|settings) )?(?:bar|panel|bar and panel) (?:black|dark)|use (?:the |a )?(?:black|dark) (?:bar|panel)"),_=>new(Part.Light)),
        (R("(?:keep|leave|put) (?:the |your )(?:godview )?bar (?:on top|in front|above everything)|keep yourself (?:always )?on top"),_=>new(Part.OnTop,true)),
        (R("(?:dont|do not|stop) (?:keep|keeping|leave|leaving) (?:the |your )(?:godview )?bar (?:on top|in front|above everything)|(?:dont|do not|stop) (?:stay|staying|being) (?:always )?on top|let (?:other )?(?:windows|apps) cover (?:the |your |you)(?:bar)?"),_=>new(Part.OnTop)),
        (R("(?:keep|remember|save) (?:my |the )?(?:timers|reminders|timers and reminders) (?:after|through|when) (?:a |i |the |you )?(?:pc |computer )?(?:restarts?|reboots?|close)"),_=>new(Part.KeepTimers,true)),
        (R("(?:dont|do not|stop) (?:keep|keeping|remember|remembering|save|saving) (?:my |the )?(?:timers|reminders|timers and reminders) (?:after|through|when) (?:a |i |the |you )?(?:pc |computer )?(?:restarts?|reboots?|close)"),_=>new(Part.KeepTimers)),

        // How it answers.
        (R("(?:give me|give|use) (?:me )?(?:(?:much|even) )?(?:short|shorter|brief|briefer) (?:answers|replies)|write your (?:answers|replies) (?:short|shorter|brief|briefer)|(?:keep|make) your (?:answers|replies) (?:(?:much|even) )?(?:short|shorter|brief|briefer)|(?:answer|reply) (?:me )?(?:more briefly|briefly|shorter|short)|your (?:answers|replies) are too long"),_=>new(Part.Answers,Name:"short")),
        (R("(?:give me|give|use) (?:me )?(?:(?:much|even) )?(?:long|longer|more detailed|detailed) (?:answers|replies)|make your (?:answers|replies) (?:(?:much|even) )?(?:long|longer|more detailed|detailed)|(?:answer|reply) (?:me )?(?:in more detail|with more detail)|your (?:answers|replies) are too short"),_=>new(Part.Answers,Name:"long")),
        (R("(?:give me|give|use) (?:me )?(?:normal|regular) (?:answers|replies)|(?:keep|make) your (?:answers|replies) normal|(?:answer|reply) normally"),_=>new(Part.Answers,Name:"normal")),

        // These are about safety, privacy, online services or keys. Turning a guard on is free, anything else needs a click.
        (R("(?:always )?ask me (?:first )?before (?:you )?(?:do|doing|act|acting|click|clicking)(?: (?:anything|something|things|on anything|on things))?|always ask (?:me )?first|(?:always )?ask me first|(?:dont|do not) (?:do|click) anything without asking(?: me)?"),_=>new(Part.AskFirst,true)),
        (R("(?:stop|quit) asking (?:me )?(?:for permission|for approval|before (?:everything|you act|you do (?:things|anything|something))|all the time|every time|first)|(?:dont|do not) ask me (?:every time|all the time|first|before (?:everything|you act|you do (?:things|anything|something)))|(?:act|do things|work) without asking(?: me)?"),_=>new(Part.AskFirst)),
        (R("(?:turn|switch) off (?:your |the )?memory|(?:turn|switch) (?:your |the )?memory off"),_=>new(Part.Memory)),
        (R("(?:turn|switch) on (?:your |the )?memory|(?:turn|switch) (?:your |the )?memory(?: back)? on"),_=>new(Part.Memory,true)),
        (R($"(?:use|switch to|change to|go to) (?:the |your |a )?(?:small|smaller|smallest|light|lighter|lightest|gaming) {Ai}|(?:use|switch to|change to|go to|turn on) your gaming (?:profile|mode)|use gaming mode"),_=>new(Part.Model,Name:"Gaming")),
        (R($"(?:use|switch to|change to|go to|go back to) (?:the |your |a )?(?:normal|everyday|regular|balanced|usual) {Ai}|(?:use|switch to|change to|go to|go back to) your (?:normal|everyday|regular|balanced|usual) profile|turn off your gaming mode"),_=>new(Part.Model,Name:"Balanced")),
        (R($"(?:use|allow|turn on) (?:the |your |a )?(?:very |really )?(?:large|largest|big|biggest|huge|27b|smartest) (?:{Ai})(?: for (?:hard|difficult|big) (?:questions|things|tasks))?"),_=>new(Part.LargeModel,true)),
        (R($"(?:dont use|do not use|stop using|turn off|never use) (?:the |your |a )?(?:very |really )?(?:large|largest|big|biggest|huge|27b|smartest) (?:{Ai})"),_=>new(Part.LargeModel)),
        (R("(?:use|switch to|turn on|connect|set up) (?:an? |the )?(?:online|cloud|internet) (?:"+Ai+"|provider|service)|(?:use|switch to|connect) (?:openai|open ai|chatgpt|claude|anthropic|gemini|google|openrouter|groq) (?:for (?:your |the )?(?:answers|replies|ai|brain)|as (?:your|the) (?:ai|model|brain))"),_=>new(Part.Open,Name:"online")),
        (R("(?:add|change|set|set up|enter|paste|delete|remove|replace|save) (?:my |the |an |a |your )?(?:[a-z]+ )?api keys?"),_=>new(Part.Open,Name:"key")),
        (R("(?:turn on|start|use|enable) (?:the |your )?(?:hand tracking|hand gestures|gestures|hand control)"),_=>new(Part.Open,Name:"hands")),
        (R("(?:learn|train|recogni[sz]e|remember) my voice|(?:only|just) (?:listen to|obey|answer) (?:me|my voice)|voice training"),_=>new(Part.Open,Name:"training")),
        (R("(?:change|set|pick|choose) (?:the |your |my )?(?:godview )?(?:shortcut|hotkey|hot key|shortcut keys?|keyboard shortcut)(?: to talk)?"),_=>new(Part.Open,Name:"shortcut")),

        (R("(?:what|which)(?: (?:settings|things|options|stuff|else))?(?: about you| about yourself)? can (?:i|you) (?:change|adjust|set|customi[sz]e)(?: (?:about (?:you|yourself)|here|in godview|by voice|by talking|with my voice|in you|on you))?|what settings (?:do you have|are there)|(?:tell me|show me) what (?:i|you) can change|how (?:can|do) i change (?:you|your settings|godview)"),_=>new(Part.List)),
        (R("(?:change|set|switch|turn) (?:it|that) back(?: (?:to (?:how|what|the way) it was|to before|how it was|the way it was))?|(?:go|put it|put that) back to (?:how|what|the way) it was(?: before)?|(?:the way|how|like) it was before|put (?:it|that) back|undo (?:that|this|the|the last|my last|that last) (?:setting|change)|i liked it (?:better )?before|(?:back|return) to (?:how|the way) it was"),_=>new(Part.Back))
    ];
    static string Which(string name,string next)=>Regex.IsMatch(name,"^(?:"+next+")(?: one)?$")?"":name;
    static int? Number(Match m,string group="n"){
        string said=m.Groups[group].Value;
        if(said is "full" or "max" or "maximum" or "the maximum" or "the max")return 100;
        if(said is "half" or "halfway")return 50;
        return Actions.SpokenNumber(said) is int n && n is >=0 and <=100?n:null;
    }

    internal static SettingChange? Read(string text){
        if(text.Length>100 || text.IndexOfAny(['"','“','”'])>=0)return null;
        // "-20" and "2.5" are not guessed at.
        if(Regex.IsMatch(text,@"[-−]\s*\d|\d[.,/]\d"))return null;
        string q=Regex.Replace(WindowsSettings.RequestWords(Actions.CommandText(text)),"^(?:(?:hey|ok|okay|now|so|and|but|well|godview|orbit|can you|could you|would you|will you|you can|you should|i want you to|i need you to|i d like you to|id like you to|try to|go ahead and|please|just) )+","");
        q=Regex.Replace(WindowsSettings.RequestWords(q),"^you ?re (?=way |much |too )","you are ");
        SettingChange? found=null;
        foreach(var (form,read) in forms)
            if(form.Match(q) is {Success:true} m && read(m) is {} change){found=change;break;}
        if(found==null)return null;
        if(found.Part is Part.List or Part.Back)return found.Part==Part.Back && WindowsControl.OnlyAsks(text)?null:found;
        if(WindowsControl.OnlyAsks(text))return null;
        // "A little" and "a lot" change the size of a step.
        if(found.Step!=0 && found.Part==Part.Loudness){
            string words=WindowsSettings.Words(text);
            if(Regex.IsMatch(words,@"\b(?:a (?:little |tiny )?bit|a little|slightly)\b"))found=found with{Step=found.Step/2};
            else if(Regex.IsMatch(words,@"\b(?:much|a lot|way)\b"))found=found with{Step=found.Step*2};
        }
        return found;
    }

    // Loudness of the voice, in percent. Never silent: "stop reading things out loud" does that.
    internal const int Quietest=10;
    internal static int Loudness(int now,SettingChange change)=>Math.Clamp(change.Level??now+change.Step,Quietest,100);
    internal static double Pace(double now,SettingChange change)=>change.Level!=null?1:Math.Clamp(Math.Round(now+change.Step*.1,2),.85,1.25);

    /// <summary>The next item, or the one whose name has all the words. Null when there is none, or more than one that fits.</summary>
    internal static ListItem? Pick(IReadOnlyList<ListItem> items,string now,string name){
        if(items.Count==0)return null;
        if(name==""){
            int at=items.ToList().FindIndex(i=>i.Id==now);
            var next=items[(at+1)%items.Count];
            return next.Id==now?null:next;
        }
        // "Male" is not part of "female" here.
        string[] words=name.Split(' ',StringSplitOptions.RemoveEmptyEntries).Except(["the","my","a","an","one","voice"]).ToArray();
        if(words.Length==0)return null;
        var fit=items.Where(i=>words.All(w=>Regex.IsMatch(WindowsSettings.Words(i.Name),$@"\b{Regex.Escape(w)}"))).ToArray();
        if(fit.Length==1)return fit[0];
        // Several fit "a British voice": any of them will do, but not the one in use.
        return fit.FirstOrDefault(i=>i.Id!=now);
    }

    internal const string What="Almost everything. For example:\n“Talk quieter” or “use another voice”\n“Use the other microphone”\n“Move the mouse slower”\n“Stop reading things out loud”\n“Hide the orb” or “make the bar white”\n“Put it back” undoes the last change. “Open your settings” shows them all.";
}
