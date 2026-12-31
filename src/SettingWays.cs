using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>More ways to say each setting, on top of <see cref="OwnWords"/>. One line for each row of the settings, by its name.
/// Names are words that can only mean this setting, so freer sentences around them are safe.
/// On, Off, Up and Down are whole sentences of their own. It only reads.</summary>
internal static class SettingWays
{
    sealed record Way(string Row,string Names,string On="",string Off="",string Up="",string Down="",string Even="");
    const string Answers="(?:answers?|repl(?:y|ies)|floating (?:text|words))",Your="(?:your |the |my )?";
    const string Bar="(?:bar|small bar|little bar|godview bar|talk bar)",Talk="(?:talking|speaking|speech)";
    static readonly Way[] all=[
        new("Read replies aloud","read(?:ing)? (?:replies |answers |your answers |your replies )?(?:aloud|out loud)|spoken (?:replies|answers)",
            On:"(?:read|say|speak) (?:me )?(?:your|all|all your|every) (?:answers?|repl(?:y|ies)) (?:out loud|aloud|to me)|talk back(?: to me)?|answer (?:me )?with your voice|start talking to me(?: again)?|(?:i want (?:you )?to )?talk (?:to me )?when you answer|i want to hear your (?:answers|replies|voice)|(?:i want )?spoken (?:answers|replies)",
            Off:"(?:be|stay) (?:silent|quiet) when you answer|answer (?:me )?(?:silently|without (?:talking|your voice|sound))|(?:stop|quit|no more) talking (?:to me|out loud)|stop reading (?:it )?(?:out loud|aloud)|i dont want (?:you to talk|to hear your (?:answers|replies|voice))|(?:dont|do not) (?:talk|speak) (?:to me|out loud)"),
        new("Talking volume",Your+"(?:talking volume|voice volume|speech volume)",Up:"i can(?:t| not|not) hear your voice|your voice should be louder|i want your voice louder",Down:"your voice should be quieter|i want your voice quieter|not so loud|talk (?:in a )?(?:softer|quieter) voice"),
        new("Talking speed",Your+"(?:talking speed|voice speed|speech speed|speech rate|speaking speed)",Up:"i want you to talk faster|dont talk so slow(?:ly)?|read (?:the |your )?(?:answers|replies) faster",Down:"i want you to talk slower|slow down when you (?:talk|speak)|read (?:the |your )?(?:answers|replies) slower"),
        new("Hear this voice","your voice|this voice|voice sample|sample of your voice",On:"(?:how do you sound|what do you sound like|say something so i (?:can )?hear (?:you|your voice)|test (?:the |your )?voice)"),
        new("Test how well it hears you","microphone test|mic test|hearing test",On:"test (?:the |my )?(?:microphone|mic|hearing|voice recognition)|(?:test|check) (?:how well|if|whether) you (?:can )?hear me(?: well)?|(?:do|start|run) a (?:microphone|mic|hearing) test"),
        new("Keep listening","always listening|continuous listening|constant listening|live voice|keeping the microphone on",
            On:"(?:dont|never|do not) stop listening|listen (?:all the time|always|constantly|continuously|the whole time)|leave the (?:microphone|mic) on|keep (?:the |my |your )?(?:microphone|mic) (?:on|open)",
            Off:"(?:stop|quit) listening (?:all the time|constantly|the whole time)|listen only (?:once|when i (?:ask|press|click|tap))|(?:(?:only|just) )?listen once|(?:dont|do not) keep (?:the |my |your )?(?:microphone|mic) (?:on|open)"),
        new("Sound when it listens","listening (?:sound|beep|noise|chime|cue)s?|beep(?:s|ing)?|chimes?|start sound|ready sound",
            On:"(?:beep|chime|make a (?:sound|noise)|play a (?:sound|beep)) (?:when|before|once) you(?: (?:are|re|start))? (?:listen(?:ing)?|ready)",
            Off:"(?:listen|start) (?:without (?:a |the )?(?:sound|beep|noise)|silently)|(?:dont|do not|stop) (?:beep|beeping|mak(?:e|ing) (?:a |that )?(?:sound|noise|beep)) (?:when|before) you(?: (?:are|re|start))? (?:listen(?:ing)?)"),
        new("Opening and window sounds","(?:opening|menu|intro)(?: and (?:window|menu))? sounds?|sounds? (?:of|for|in) (?:the |your )?(?:opening|menu|intro)|your (?:own |window |start |startup )?sounds?|your sound effects",
            On:"play your sounds|(?:open|start) with sound",Off:"(?:stop|quit|no more) (?:playing|making) (?:your |those |these |any )?sounds?|(?:dont|do not) (?:play|make) (?:your |those |these |any )?(?:sounds?|noises?)|(?:open|start) (?:silently|without (?:a )?sound)"),
        new("Glow while listening","(?:listening |screen |edge |border |neon )?glow|edge lights?|glowing (?:edges?|border|screen)|light around (?:the|my) screen",
            On:"(?:light up|glow around) (?:the |my )?(?:screen|edges|edges of (?:the|my) screen) when you(?: are)? listen(?:ing)?|glow when you(?: are)? listen(?:ing)?",
            Off:"stop glowing|(?:dont|do not) glow|(?:dont|do not) light up (?:the |my )?screen"),
        new("Moving glow","moving glow|glow (?:movement|animation)|animated (?:glow|edges)|moving edges",On:"(?:animate|move) the (?:glow|edges|edge lights)|let the (?:glow|edges) move",Off:"(?:freeze|hold) the glow|(?:stop|dont) (?:animate|animating|move|moving) the (?:glow|edges|edge lights)|(?:a )?steady glow"),
        new("Less motion","less motion|reduced motion|fewer animations|calm mode",On:"(?:your|godview) animations are too much|(?:calm|tone) down (?:your|the) animations|look calmer|i want (?:less motion|fewer animations)|your (?:orb|screen) moves too much",Off:"(?:all|full) your (?:animations|motion)|i want (?:more motion|more animations|all your animations)|animate (?:more|normally|like before)"),
        new("Follow the Windows animation setting","(?:same )?(?:animations? as windows|windows animations? settings?)",On:"do (?:the )?same (?:animations )?as windows with animations|use the same animations? (?:setting )?as windows|match (?:the )?windows animations?(?: settings?)?",Off:"(?:ignore|(?:dont|do not) (?:follow|use|copy)) (?:the )?windows animations?(?: settings?)?|use your own animations?(?: setting)?"),
        new("Keep the bar on top",Bar+" (?:always )?on top",On:"(?:always )?(?:show|keep|leave|put) (?:the |your )?"+Bar+" (?:above|over|in front of|on top of) (?:everything|all windows|other windows|my windows)|(?:dont|do not|never) (?:let )?(?:windows |other windows )?(?:cover|hide) (?:the |your )?"+Bar+"|always keep (?:the |your )"+Bar+" on top",
            Off:"let (?:my |other |all )?windows (?:cover|go over|go in front of) (?:the |your )?"+Bar+"|(?:put|move) (?:the |your )?"+Bar+" behind (?:my |other )?windows|(?:the |your )?"+Bar+" (?:doesnt|does not) (?:have|need) to (?:be|stay) on top"),
        new("Act without asking each time","acting without asking|automatic mode|auto(?:matic)? navigation",On:"(?:just )?do (?:it|things|everything) without asking(?: me)?(?: first| every time)?|you (?:dont|do not) (?:have|need) to ask(?: me)?(?: every time| first| each time)|no need to ask(?: me)?(?: every time| first| each time)",
            Off:"(?:always )?check with me (?:first|before you (?:do|click) (?:anything|something|things))|(?:always )?ask (?:me (?:for permission|every time|each time)|(?:me )?for my permission)(?: before you (?:act|do anything|click))?|wait for my (?:ok|okay|yes|permission)(?: first| before you (?:act|do anything|click))?|get my permission first"),
        new("Keep timers after a restart","(?:keeping|saving|remembering) (?:my )?timers|timers after (?:a )?restart",
            On:"(?:dont|do not|never) (?:lose|forget|delete) my (?:timers|reminders|timers and reminders) (?:when|after|if) .{0,12}(?:restarts?|reboots?|restart|close you)|my (?:timers|reminders) should (?:survive|stay after) (?:a )?restart|save (?:my )?timers and reminders",
            Off:"(?:forget|clear|drop|delete) my (?:timers|reminders|timers and reminders) (?:when|after) .{0,12}(?:restarts?|reboots?|restart|close you)|my (?:timers|reminders) (?:can|should) end (?:when|after) .{0,12}(?:restarts?|restart|close you)"),
        new("Very large AI for hard questions","(?:very )?(?:large|big|huge|biggest|largest|27b) (?:ai|brain)|very large model",On:"use your (?:biggest|largest) brain|(?:think|answer) with the (?:biggest|largest|27b) (?:ai|model)",Off:"(?:only|just) use the (?:everyday|normal|regular) (?:ai|model)"),
        new("Watch for something","watch(?:ing)? for (?:something|things)",On:"let me (?:ask|tell) you to watch (?:for )?(?:something|things)|allow yourself to watch (?:for )?(?:something|things)",Off:"(?:dont|do not) watch for (?:something|things|anything)(?: anymore)?|never watch (?:for )?(?:something|things|anything)"),
        new("Learn jobs you show once","(?:learning|teaching|taught) jobs|learning (?:jobs )?from me|jobs i show(?: you)?(?: once)?",On:"let me (?:teach|show) you jobs|(?:allow yourself to|let yourself) learn (?:jobs )?from me|(?:you (?:may|can)) learn (?:jobs )?from me",Off:"(?:dont|do not|never|stop) learn(?:ing)? (?:jobs )?from me|(?:dont|do not) learn (?:any )?jobs"),
        new("Routines with a name","(?:my |named )?routines(?: with a name)?",On:"let me (?:make|have|use) routines|(?:allow yourself to|let yourself) (?:keep|use|run) (?:my )?routines",Off:"(?:dont|do not|never|stop) (?:keep|use|run|keeping|using|running) (?:my |any )?routines"),
        new("Layouts with a name","(?:my |named |window )?layouts(?: with a name)?",On:"let me (?:save|keep|make|use) (?:my |window )?layouts|(?:allow yourself to|let yourself) (?:keep|save|use) (?:my )?layouts",Off:"(?:dont|do not|never|stop) (?:keep|save|use|keeping|saving|using) (?:my |any )?layouts"),
        new("Taught jobs","taught jobs(?: list| window)?|list of (?:my )?(?:taught )?jobs",On:"(?:what|which) jobs (?:did i|have i) (?:teach|taught|show|shown) you|show (?:me )?(?:the jobs i (?:taught|showed) you|my taught jobs)|(?:which|what) jobs (?:do you know|have you learned|did you learn)"),
        new("Edit text by talking","(?:text|voice) editing|editing (?:my )?text(?: by (?:talking|voice))?",On:"let me (?:edit|change) (?:my )?text (?:by (?:talking|voice)|with my voice)|(?:i want to )?edit (?:my )?text (?:by (?:talking|voice)|with my voice)",Off:"(?:dont|do not|stop) (?:let(?:ting)? me )?edit(?:ing)? (?:my )?text (?:by (?:talking|voice)|with my voice)"),
        new("Show before and after","before and after(?: view| look| preview)?",On:"show (?:me )?(?:the )?before and after (?:when|after) (?:you change|you edit|changing|editing) (?:my )?text|show (?:me )?(?:the )?(?:old|before) and (?:the )?(?:new|after) text",Off:"(?:dont|do not|stop) (?:show|showing) (?:me )?(?:the )?(?:before and after|old and (?:the )?new text)"),
        new("Drag, draw and longer jobs","(?:dragging|drawing) and (?:drawing|dragging|longer jobs)|long(?:er)? jobs",On:"(?:allow yourself to|let yourself) (?:drag|draw|double click)(?: things)?|(?:you (?:may|can)|allow yourself to|let yourself) (?:(?:drag|draw|double click) (?:and|or) (?:drag|draw|double click)(?: things)?|(?:do|work through) long(?:er)? jobs)|use my mouse for long(?:er)? jobs",
            Off:"(?:dont|do not|never) (?:(?:drag|draw|double click)(?: (?:and|or) (?:drag|draw|double click)(?: things)?(?: anymore)?|(?: things)? anymore)|(?:do|use my mouse for) long(?:er)? jobs(?: anymore)?)|(?:only|just) do short jobs"),
        new("LibreOffice","(?:working (?:directly )?in )?libre ?office",On:"work directly in libre ?office",Off:"(?:dont|do not|stop) work(?:ing)? directly in libre ?office"),
        new("Google Sheets","(?:working (?:directly )?in )?google sheets?",On:"work directly in google sheets?",Off:"(?:dont|do not|stop) work(?:ing)? directly in google sheets?"),
        new("Word and PowerPoint","(?:working (?:directly )?in )?(?:(?:microsoft )?word and power ?point|microsoft office)",On:"work directly in (?:microsoft )?(?:word and power ?point|office)",Off:"(?:dont|do not|stop) work(?:ing)? directly in (?:microsoft )?(?:word and power ?point|office)"),
        new("Stay quiet during calls","quiet (?:during|in|on) calls|(?:godviews? |your )call mode",On:"answer in text (?:when|while) (?:i am|im) (?:on|in) a call",Off:"talk (?:to me )?(?:when|while) (?:i am|im) (?:on|in) a call"),
        new("Stay quiet in full screen","quiet (?:during|in) (?:games|movies|films|games and (?:movies|films)|full ?screen)"),
        new("Do less on battery","less on battery|your battery saving",On:"(?:do less|slow down|go easy) (?:when|while|if) (?:i am|im|this is|the laptop is) on battery|(?:do less|go easy) on (?:the |my )?battery|save (?:my )?battery yourself|use less battery|use less power(?: on battery)?",Off:"(?:run|work) at full speed on battery|(?:dont|do not) (?:slow down|do less) on battery|full speed on battery|(?:dont|do not) hold back on battery|(?:be|stay) fast on battery"),
        new("Particles","particles?|sparkles?|orb (?:dust|sparks?)",On:"(?:add|give the orb) (?:some )?(?:particles|sparkles)(?: to (?:the|your) orb)?",Off:"(?:the |your )?orb without (?:particles|sparkles|dust)"),
        new("Orb glow","orb glow|glow (?:of|around) (?:the|your) orb|(?:window |menu )?border glow|shine (?:of|around) (?:the|your) orb",On:"(?:make|let) (?:the |your )?orb (?:glow|shine)",Off:"(?:make|let) (?:the |your )?orb (?:stop glowing|not glow|not shine)|(?:dont|do not) (?:make|let) the orb glow"),
        new("Answer size",Your+Answers+" size|size of "+Your+Answers,Up:"(?:i cant|i can not|i cannot) read (?:your|the) (?:answers|replies)|(?:write|show) (?:your |the )?(?:answers|replies) (?:bigger|larger|in (?:bigger|larger) (?:text|letters))|(?:bigger|larger) (?:answers|replies|answer text)|(?:your|the) (?:answers|replies) (?:are|look) too small",
            Down:"(?:write|show) (?:your |the )?(?:answers|replies) (?:smaller|in smaller (?:text|letters))|smaller (?:answers|replies|answer text)|(?:your|the) (?:answers|replies) (?:are|look) too (?:big|large)"),
        new("Writing speed","writing speed|typing speed of "+Your+Answers+"|speed of "+Your+Answers,Up:"(?:show|write|give me) (?:your |the )?(?:answers|replies) (?:faster|quicker|more quickly)|you write too slow(?:ly)?|make your writing faster",Down:"(?:show|write|give me) (?:your |the )?(?:answers|replies) (?:slower|more slowly)|you write too (?:fast|quickly)|make your writing slower"),
        new("Bar size",Bar+" size|size of (?:the |your )?"+Bar,Even:"make (?:the |your )?"+Bar+" (?:the )?(?:normal|regular|usual|original)(?: size)?(?: again)?|(?:the )?(?:normal|usual) "+Bar+"(?: size)?",Up:"(?:make|get|turn) (?:the |your )?"+Bar+" (?:a (?:little |bit )?(?:bit )?|much |even )?(?:bigger|larger|big|large)|(?:enlarge|grow) (?:the |your )?"+Bar+"|(?:i want )?(?:a )?(?:bigger|larger) "+Bar+"|(?:the |your )"+Bar+" is too (?:small|tiny)|i want (?:a |the |your )?"+Bar+" bigger",
            Down:"(?:make|get|turn) (?:the |your )?"+Bar+" (?:a (?:little |bit )?(?:bit )?|much |even )?(?:smaller|small|tiny|tinier)|shrink (?:the |your )?"+Bar+"|(?:i want )?(?:a )?smaller "+Bar+"|(?:the |your )"+Bar+" is too (?:big|large)|i want (?:a |the |your )?"+Bar+" smaller"),
        new("Round corners","(?:round|window|menu)? ?corners?(?: size| roundness)?|roundness(?: of the corners)?",Up:"(?:make )?(?:the |your )?(?:window |menu )?corners (?:rounder|more round)|rounder (?:window |menu )?corners|round (?:the |your )?(?:window |menu )?corners more",Down:"(?:make )?(?:the |your )?(?:window |menu )?corners (?:sharper|less round|more square)|(?:sharper|squarer) (?:window |menu )?corners"),
        new("Pointer speed","(?:pointer|mouse|cursor) speed"),
        new(ColorRow,"(?:colou?r |light )?palette|(?<=your |godviews? )colou?rs?"),new(ThemeRow,"(?:window |menu )?theme|(?:window|menu) (?:background|colou?r)"),
        new(ShapeRow,"(?:small )?bar (?:shape|style)|mini view|shape of the bar"),new(AnswerColorRow,"(?:answer|reply) (?:text )?colou?r|(?:answer|reply) text|colou?r of (?:the |your )?(?:answers|replies)"),
        new("Quit Godview","",On:"(?:close|exit|quit|shut down|turn off|end) (?:godview|yourself)(?: completely)?"),
        new("Hide Godview","",On:"(?:(?:hide|minimize) yourself|(?:go|disappear) (?:to|into) the tray|(?:hide|disappear) from my screen)"),
        new("Full menu","(?:full|big) (?:menu|window)",On:"(?:open|show)(?: me)? (?:your|the godview) menu|(?:make|get) yourself big|open yourself"),
        new("Recent activity","(?:recent )?activity|history of what you did",On:"show me (?:what you did|your history|your recent (?:actions|jobs))|(?:open|show) (?:me )?your (?:history|log)"),
        new("Godview updates","(?:godview )?updates? (?:for|of) (?:you|yourself|godview)|new version of (?:you|yourself|godview)",On:"(?:check|look) (?:if there is|whether there is|for) (?:an? )?(?:new version|update)s? (?:of|for) (?:you|yourself|godview)|update (?:yourself|godview)|are you up to date|is there a new version of (?:you|godview)"),
        new("AI model","(?:ai )?models? page|ai settings|(?:list of )?ai models",On:"(?:open|show(?: me)?) (?:(?:the |your )?(?:ai models?|ai settings)|your models?)|(?:choose|pick|change) (?:(?:the |your )?(?:ai model|ai)|your model)"),
        new("Remember what I ask you to","remembering(?: things| facts| what i (?:ask|tell) you)?|memory of what i (?:ask|tell) you",On:"start remembering(?: things| what i (?:ask|tell) you(?: to)?)?|you may remember things(?: again)?",Off:"stop remembering(?: things| what i (?:ask|tell) you(?: to)?)?|(?:dont|do not) remember (?:anything|things)(?: any ?more)?"),
        new("Memory and rules","",On:"(?:open|show(?: me)?) (?:the |your )?memory|show me what you (?:remember|know about me|remember about me)|what do you remember(?: about me)?"),
        new("Hand tracking","",On:"(?:open|show|start|turn on) (?:the |your )?(?:camera control|hand control|hand tracking|hand gestures)|let me use my hands|control (?:you|the pc|the computer) with my hands"),
        new("Speakers and calibration","",On:"(?:open|show(?: me)?) (?:your (?:audio|sound|speakers?) settings|(?:the )?(?:audio|sound|speakers?) settings (?:in|of|for) godview)|(?:choose|change|pick) (?:your speakers?|(?:the )?speakers? (?:you use|for your voice))|change (?:your|the) recognition language|change the language you (?:hear|understand)|calibrate (?:the |my )?(?:microphone|mic|voice)"),
        new("Speech models","",On:"(?:open|show(?: me)?) (?:the |your )?speech models?|(?:get|download|install) (?:the |your )?speech (?:models?|files)|(?:change|choose|pick) (?:the |your )?speech (?:model|recognition)"),
        new("Colors and bar shape","",On:"(?:open|show(?: me)?) (?:the |your )?(?:colors?|color settings|bar shapes?)|(?:change|choose|pick) (?:your|the godview) colors?"),
    ];
    // Said about a setting, not to it: a question, a condition, a report, or something for later.
    static readonly Regex about=new(@"\b(?:if|why|whether|because|think|thinking|thought|heard|maybe|perhaps|might|should i|could i|was|were|did|used to|yesterday|tomorrow|later|someday|tonight|he|she|they|people|friend|friends|somebody|someone|told|said|says|example|sentence|word(?! and power ?point)|phrase|supposed|not sure|idea)\b",RegexOptions.CultureInvariant);
    internal static bool About(string q)=>about.IsMatch(q);
    internal static bool Elsewhere(string q)=>elsewhere.IsMatch(q);
    // Words that Windows, a picture, a document or a page has too. They mean this app only with "your", or with a name that only it has.
    static readonly Regex elsewhere=new(@"^(?!.*\b(?:your|godviews?|menu|window)\b)(?:.*\bcorners?\b.*|(?:set|change|switch|make|put|turn) (?:the )?colou?rs .+|.*\b(?:next|another|different|other|new|black)\b.*\btheme|.*\btheme (?:to )?black|.*\b(?:next|another|different|other|new)\b.*\bpalette|add (?:a |an |the |some )*(?:glow|particles?|sparkles?))$|^show (?:me )?(?:the |a )?before and after$",RegexOptions.CultureInvariant);
    // The whole request, right after a setting was changed.
    internal static bool PlainUndo(string text)=>text.Length<60 && Is(Regex.Replace(OwnWords.Plain(text),"^(?:(?:hey|ok|okay|no|oh|oops|wait|godview|please|can you|could you|actually|sorry) )+|(?: (?:please|again|now))+$",""),"undo(?: (?:it|that|this|that one))?|take (?:that|it) back|reverse (?:that|it)|i (?:didnt|did not) want that|i dont (?:like|want) (?:that|it)(?: like that)?|not like that(?: undo it)?|undo (?:the |my )?(?:setting|settings change|last change)");
    // A whole request that begins with "don't". What it forbids decides OwnWords and ChangeByVoice.
    internal static bool Ban(string text)=>Regex.IsMatch(OwnWords.Plain(text),"^(?:(?:hey|ok|okay|godview|please|and|so|now|can you|could you) )*(?:dont|do not|never|i dont want|i do not want|you dont|you do not|no) ");
    static bool Is(string q,string form)=>form!="" && Regex.IsMatch(q,"^(?:"+form+")$",RegexOptions.CultureInvariant);

    /// <summary>q is lower case without signs, as OwnWords prepares it.</summary>
    internal static OwnAsk? Read(string q,IReadOnlyList<SettingRow> rows){
        // "Those sentences of its own" may hold such a word themselves, so they are compared first.
        var found=new List<OwnAsk>();
        foreach(var way in all){
            if(rows.FirstOrDefault(r=>r.Name==way.Row) is not {} row)continue;
            if(Whole(q,way,row) is {} ask || !About(q) && (ask=Free(q,way,row))!=null)found.Add(ask);
        }
        if(found.Count==0 && !About(q) && Kindless(q,rows) is {} pick)return pick;
        return found.Count==1?found[0]:null;
    }
    static OwnAsk? Whole(string q,Way way,SettingRow row){
        if(row is SwitchRow)return Is(q,way.On)?new(row,true):Is(q,way.Off)?new(row,false):null;
        if(row is SliderRow)return Is(q,way.Up)?new(row,Step:1):Is(q,way.Down)?new(row,Step:-1):Is(q,way.Even)?new(row,Number:1):null;
        return row is ButtonRow && Is(q,way.On)?new(row):null;
    }
    static OwnAsk? Free(string q,Way way,SettingRow row){
        if(way.Names=="")return null;
        string name="(?:the |your |my |any |a |an |some |this |that |those |these |godviews? )*(?:"+way.Names+")";
        switch(row){
            case SwitchRow:
                if(Is(q,$"(?:i want|give me|let me have|can i have|bring back|start|use|show(?: me)?|add|put on|turn on|switch on|activate|enable|allow) {name}(?: back| on| again)?|(?:turn|switch|set|put) {name} (?:back )?(?:to )?on|{name} (?:back )?on|{name} should be on"))return new(row,true);
                if(Is(q,$"(?:stop|no|no more|quit|remove|hide|kill|lose|drop|cut|get rid of|take away|turn off|switch off|disable|deactivate|i dont want|dont use|dont show(?: me)?|do not use|do not show(?: me)?) {name}(?: anymore| any more)?|i dont want {name} on|(?:turn|switch|set|put|leave|keep) {name} (?:to )?off|{name} off|{name} should be off"))return new(row,false);
                return null;
            case SliderRow s:{
                if(Is(q,$"(?:more|raise|increase|higher|bigger|turn up|speed up|bring up) {name}|{name} (?:up|higher|bigger|faster|louder)|make {name} (?:higher|bigger|larger|faster|louder|more)|(?:put|turn|bring) {name} up"))return new(row,Step:1);
                if(Is(q,$"(?:less|lower|reduce|decrease|smaller|turn down|slow down|bring down) {name}|{name} (?:down|lower|smaller|slower|quieter)|make {name} (?:lower|smaller|slower|quieter|less)|(?:put|turn|bring) {name} down"))return new(row,Step:-1);
                var m=Regex.Match(q,$"^(?:(?:set|change|turn|put|make|i want|use|give me) )?{name} (?:up |down |back )?(?:to |at |on )?(?<v>[a-z0-9. ]+?)(?: percent| times)?$",RegexOptions.CultureInvariant);
                if(m.Success && Value(s,m.Groups["v"].Value) is double v)return new(row,Number:v);
                m=Regex.Match(q,$"^(?:(?:use|give me|i want|set|make) )?(?:the |a |your )?(?<v>[a-z]+) (?:{way.Names})$",RegexOptions.CultureInvariant);
                return m.Success && Value(s,m.Groups["v"].Value) is double v2?new(row,Number:v2):null;
            }
            case ChoiceRow c:{
                string options=string.Join("|",c.Options.Select(o=>Regex.Escape(OwnWords.Plain(o))));
                var m=Regex.Match(q,$"^(?:(?:set|change|switch|make|put|turn|use|i want|give me) )?{name} (?:to |on )?(?<v>{options})$|^(?:(?:use|i want|give me|switch to|change to|set) )?(?:the |a |an |your )?(?<v>{options}) {name}$|^(?:use|choose|pick|take) (?<v>{options}) (?:as|for) {name}$",RegexOptions.CultureInvariant);
                if(m.Success)return new(row,Value:c.Options.First(o=>OwnWords.Plain(o)==m.Groups["v"].Value));
                return Is(q,$"(?:(?:use|show|show me|try|give me|i want) )?(?:the )?(?:next|another|a different|different|other|a new) {name}")?new(row,Next:true):null;
            }
            case ButtonRow:
                return Is(q,$"(?:open|show|show me|start|run|do|play|check|check for|let me hear|let me see|i want|i want to hear|i want to see|go to|take me to|bring up|look at) {name}")?new(row):null;
        }
        return null;
    }
    static double? Value(SliderRow s,string said){
        said=Regex.Replace(said,"^(?:the |its |a )|(?: size| speed| again)$","");
        for(double v=s.Least;v<=s.Most+s.Step/2;v+=s.Step)if(OwnWords.Plain(s.Say(v))==said && !double.TryParse(said,out _))return v;
        double? n=said switch{
            "normal" or "regular" or "default" or "usual" or "standard"=>s.Least<=1 && s.Most>=1?1:null,
            "full" or "max" or "maximum" or "the highest" or "highest" or "the maximum"=>s.Most,"lowest" or "the lowest" or "minimum" or "the minimum" or "min"=>s.Least,
            "half" or "halfway"=>s.Least+(s.Most-s.Least)/2,
            _=>double.TryParse(said,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double d)?d:Actions.SpokenNumber(said)};
        return n>=s.Least-1e-6 && n<=s.Most+1e-6?n:null;
    }
    // "Use the jellyfish", without the word orb. Only for names that are not everyday words in other programs.
    static readonly string[] everyday=["original","infinity","lens","knot","facet","veil","storm","swarm","nova"];
    static OwnAsk? Kindless(string q,IReadOnlyList<SettingRow> rows){
        if(rows.OfType<PicksRow>().FirstOrDefault(r=>r.Picks.Name=="Orb") is not {} orbs)return null;
        foreach(var one in orbs.Picks.All()){
            string name=OwnWords.Names(Regex.Replace(one.Name,"^[Tt]he ",""),""); // Not "stars" or "lightning": those need the word orb.
            if(everyday.Contains(OwnWords.Plain(one.Name)))continue;
            if(Is(q,$"(?:use|choose|pick|give me|i want|bring back|go back to|change to|turn into|change into) (?:the |a |an )?{name}(?: again| instead)?"))return new(orbs,Value:one.Id);
        }
        return null;
    }

    // --- Settings that are not on the panel. They stand in the full menu, or only change by words.
    internal const string ColorRow="Colors",ThemeRow="Window theme",ShapeRow="Bar shape",AnswerColorRow="Answer color",Default="Normal";
    internal static readonly string[] Colors=["Aurora","Glacier","Sunset","Tidal","Prism","Eclipse","Solstice","Iris","Polar","Citrus","Rose","Ember","Jade","Pearl","Cobalt"],
        Themes=["Black","Nebula","Lagoon","Copper"],Shapes=["Original","Halo","Dock"],BarSizes=["Small","Normal","Big","Bigger"];
    internal static readonly double[] BarScale=[.85,1,1.2,1.4];
    internal static SettingRow[] More(Func<string,object> get,Action<string,object> set){
        SwitchRow On(string name,string words)=>new(name,()=>(bool)get(name),v=>set(name,v)){Words=words};
        ChoiceRow Of(string name,string words,string[] options)=>new(name,options,()=>(string)get(name),v=>set(name,v)){Words=words};
        SliderRow Slide(string name,string words,double most,Func<double,string> say)=>new(name,0,most,1,say,()=>(double)get(name),v=>set(name,v)){Words=words};
        return [
            On("Stay quiet during calls","(?:being |staying )?quiet (?:during|in|on) calls"),On("Stay quiet in full screen","(?:being |staying )?quiet (?:during|in) (?:games|movies|films|full ?screen)"),On("Do less on battery","(?:saving|doing less on) (?:the )?battery|battery saving"),On("Particles","particles|sparkles"),On("Orb glow","glow of the orb"),
            Of(ColorRow,"(?:colou?r |light )?palette",Colors),Of(ThemeRow,"(?:window|menu) (?:theme|background|colou?r)|theme|background of the menu",Themes),
            Of(ShapeRow,"(?:bar|mini view|small bar) (?:shape|style)|shape of the bar|mini view",Shapes),
            Of(AnswerColorRow,"answer text|(?:answers?|repl(?:y|ies)|answer text) colou?rs?|colou?r of (?:the |your )?(?:answers|replies)",[Default,..ReplyStyle.Colors.Select(c=>char.ToUpperInvariant(c.Name[0])+c.Name[1..])]),
            Slide("Bar size","",BarSizes.Length-1,v=>BarSizes[Math.Clamp((int)Math.Round(v),0,BarSizes.Length-1)]),Slide("Round corners","corners",36,v=>v.ToString("0",CultureInfo.InvariantCulture))];
    }
}
