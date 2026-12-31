using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Tells words meant for GODVIEW from a TV, a video or people talking in the room. Pure: words and a few facts.
/// In a quiet room at the usual loudness everything counts, as before. Only when another app plays sound or the voice is
/// softer than the person's own do the words have to look like something people ask an assistant.
/// </summary>
internal static class MeantForMe
{
    const RegexOptions Options=RegexOptions.CultureInvariant;
    internal static bool Decide(string words,bool answersAQuestion,bool namedGodview,bool otherAppPlays,bool softerThanUsual,bool taskRunning,bool soonAfter=false,bool ownLoudness=false,bool person=false,bool likely=false,bool again=false)
    {
        if(!otherAppPlays && !softerThanUsual || answersAQuestion || namedGodview)return true;
        string said=Plain(words);
        // Another language or a sound without letters: this file knows only English, so it doesn't judge.
        if(said.Length==0 || words.Count(c=>char.IsLetter(c) && c>0x7f)>words.Count(char.IsLetter)/4)return true;
        // "Stop. That's not what I told you to do." is a stop, and "Lock the computer. We are going out now." a request,
        // whatever the reason sounds like. After "write a reply" comes the person's own text.
        string first=Sentences(words) is {Length:>1} several?several[0]:"";
        if(first!="" && (Ends.IsMatch(first) || taskRunning && Halt.IsMatch(first) || Known(first) && Here.IsMatch(first)))return true;
        if(first!="" && Text.IsMatch(first))said=first;
        if(!ownLoudness && Story(words,taskRunning))return false;
        if(Known(said) || taskRunning && Halt.IsMatch(said) || soonAfter && Again.IsMatch(said))return true;
        // At their usual loudness, and clearly in front of the video: this is the person. Only what sounds like nothing but a film is left out.
        if(person)return Score(said)>=-5;
        // Clearly in front of the video, but how loud the person usually is isn't known yet: the first requests after a start.
        if(likely && !softerThanUsual)return Score(said)>=(again?-3:-2.1) && !Exclaimed.IsMatch(said);
        double least=otherAppPlays && softerThanUsual?-.6:-1.4;
        // During a task a person also says short things about it: "no, the blue one".
        if(taskRunning && said.Split(' ').Length<=6 && !(otherAppPlays && softerThanUsual))least-=.75;
        // Two or three stray words say little. They need a clearer lean than a sentence.
        if(said.Split(' ').Length<=4 && !taskRunning)least=Math.Max(least,Short);
        return Score(said)>=least && !Exclaimed.IsMatch(said);
    }
    internal static double Short=-.9;
    // "Mute the alarm and lock the gate. We leave in five minutes." begins like a request and goes on as a film does.
    // Only a later sentence that leans far away counts, because people also say why they want something. It has at least
    // four words and a capital, so "at 2:30 p.m. on Friday" stays one sentence.
    // "Reply to Tom. We're not going to make it tonight." brings its own text, whatever that says. "Mute it. She is on
    // the phone." and a "stop" with its reason do no harm when a film says them, and are missed badly when a person does.
    static bool Story(string words,bool taskRunning)
    {
        var parts=Sentences(words);
        if(parts.Length<2 || Text.IsMatch(parts[0]) || Quiet.IsMatch(parts[0]) || taskRunning && Halt.IsMatch(parts[0]))return false;
        return parts.Skip(1).Any(s=>s.Split(' ').Length>3 && !Known(s) && Score(s)<-4);
    }
    static string[] Sentences(string words)=>Regex.Split(words.Trim(),@"(?<=[.!?])\s+(?=\p{Lu})").Select(Plain).Where(s=>s.Length>0).ToArray();
    // Only on a PC. A film also opens a window and turns the music up.
    static readonly Regex Here=new(@"\b(?:computer|pc|laptop|browser|chrome|tab|tabs|app|apps|file|files|folder|desktop|taskbar|calculator|notepad|settings|website|web page|download|downloads|screenshot|wifi|bluetooth)\b",Options);
    static readonly Regex Ends=new(Start+@"(?:stop|cancel)(?: (?:it|this|that|now|right there))?(?: now)?"+Polite,Options);
    static readonly Regex Text=new(Start+@"(?:type|dictate|tell|say|reply|respond|text|write|send|e ?mail|message|post|tweet|translate|search for|google|note|remind me|add|put|make a note|take a note|explain|what does (?:this|that|it) mean|who is (?:this|that))\b",Options);
    static readonly Regex Quiet=new(Start+@"(?:mute|pause|stop|(?:mute|pause|stop) (?:it|this|that|(?:the |my )?(?:music|video|movie|song|sound|audio))|quieter|(?:turn|volume)(?: (?:it|this|that|the (?:music|video|sound|volume)))? down)"+Polite,Options);
    static readonly Regex Exclaimed=new(@"^(?:what an? \w+|nice \w+|good (?:morning|evening|night|afternoon)(?: \w+)?|look at (?:that|this|him|her|them)|come (?:here|back here)|go away|lets go|forget it|not now|up there|right now|yes really|of course|breaking news|full time|(?:close|open|shut|lock|answer|get) the (?:door|gate|window|curtains)|search the (?:house|building|room|car)|(?:hit |click )?subscribe.*|(?:click|check|tap) the link .*(?:below|description|bio))$",Options);
    internal static string Plain(string words)=>Regex.Replace(words.ToLowerInvariant().Replace("'","").Replace("’",""),"[^a-z0-9]+"," ").Trim();

    // What can only be about this PC passes without a score. Whole requests, or a computer verb with a computer word.
    const string Start=@"^(?:(?:hey|ok|okay|um|uh|so|now|and|then|well|yeah|yes|no|wait|actually|please|just|quickly|can you|could you|would you|will you|can we|lets|go ahead and|i want you to|i need you to|i want to|help me) )*";
    const string Place=@"(?:windows?|tabs?|pages?|web ?sites?|browser|files?|folders?|desktop|screens?|monitors?|displays?|apps?|programs?|settings?|control panel|task ?manager|task ?bar|start menu|volume|sound|audio|music|songs?|tracks?|playlist|podcast|videos?|movie|stream|recording|subtitles|captions|wi ?fi|blue ?tooth|hot ?spot|brightness|night light|mouse|cursor|pointer|keyboard|headphones|headset|speakers?|microphone|mic|webcam|printer|links?|buttons?|box|field|menu|search bar|address bar|text|font|paragraph|sentence|word|cell|row|column|sheet|spreadsheet|slides?|documents?|pdf|e ?mails?|inbox|messages?|chat|photos?|pictures?|images?|wallpaper|background|screen ?shots?|downloads?|clip ?board|(?:dark|light|airplane|focus|full ?screen|incognito|private) (?:mode|window)|full ?screen|timer|alarm|reminder|update|notifications?|computer|pc|laptop)";
    const string Name=@"(?:chrome|edge|firefox|brave|opera|spotify|discord|steam|notepad|word|excel|power ?point|outlook|obs|photoshop|premiere|blender|you ?tube|g ?mail|netflix|twitch|reddit|whats ?app|telegram|slack|zoom|teams|paint|calculator|file explorer|explorer|vlc|amazon|ebay|google|google maps|maps|docs|drive|tik ?tok|instagram|facebook|twitter|x|cap ?cut|fortnite|minecraft|roblox|valorant|git ?hub|chat ?gpt|claude|wikipedia|epic games|vs ?code|visual studio|terminal)";
    const string Verb=@"(?:open(?: up)?|close(?: out)?|launch|start|quit|exit|kill|switch|change|go|show|hide|bring|pull|get|move|drag|put|send|turn|set|play|pause|resume|stop|skip|rewind|make|take|find|look|search|read|click|press|tap|hit|select|choose|pick|highlight|copy|cut|paste|delete|remove|rename|save|print|share|download|upload|install|uninstall|update|connect|disconnect|mute|unmute|lower|raise|increase|decrease|maximi[sz]e|minimi[sz]e|restore|resize|snap|scroll|zoom|refresh|reload|record|add|create|sort|filter|check|clear|empty|lock|type|write|reply|summari[sz]e|translate|explain|draw|edit)";
    const string Polite=@"(?: (?:please|for me|now|again|real quick|thanks|a (?:little|bit|little bit)(?: more)?|more|quickly|slowly))*$";
    static readonly Regex Whole=new(Start+@"(?:(?:un)?mute|pause|resume|continue|play|stop|cancel|never ?mind|back|next|previous|forward|skip|undo|redo|copy|paste|cut|save|refresh|reload|print|screenshot|enter|escape|full ?screen|zoom (?:in|out)|scroll(?: (?:up|down|left|right))?|page (?:up|down)|(?:minimi[sz]e|maximi[sz]e|restore|undo|redo|copy|paste|save|close|open|pause|play|mute|unmute|delete|select|click|print|refresh|move|make|resume|skip|read|explain|translate|summari[sz]e|show|hide)(?: me)? (?:it|this|that|these|those|everything|all|this one|that one|the (?:first|second|third|last|next|other) one)|go (?:back|forward|home)|(?:turn|volume)(?: it)? (?:up|down)|(?:turn|switch) (?:it|that|this) (?:on|off|up|down)|louder|quieter|(?:next|previous|new|last|close|other) (?:tab|page|song|track|video|window|slide|line)|show (?:the )?numbers|hide (?:the )?numbers|(?:start|stop) (?:recording|listening|streaming|dictation|dictating))"+Polite,Options);
    static readonly Regex Computer=new(Start+Verb+@"\b(?: \w+){0,8}? "+Place+@"\b",Options);
    static readonly Regex Named=new(Start+@"(?:"+Verb+@"\b(?: \w+){0,8}? )?"+Name+@"(?: (?:window|app|tab))?(?:"+Polite.TrimEnd('$')+@"$| (?:and|on|to|for|in|from|with|then)\b)",Options);
    static readonly Regex Halt=new(Start+@"(?:no|nope|yes|yeah|yep|okay|enough|thats enough|wait|hold on|hang on|quiet|be quiet|shut up|not (?:that|this)(?: one)?|dont|stop .{0,40}|cancel .{0,40}|never ?mind)$",Options);
    // Said about what GODVIEW just did: "the other one", "not that, the one below", "same for the next folder", "a bit more".
    static readonly Regex Again=new(Start+@"(?:(?:the|that|this) (?:other|first|second|third|fourth|last|next|previous|left|right|top|bottom|big|bigger|small|smaller|newest|oldest|one|ones)(?: one| ones)?(?: .{0,40})?|not (?:that|this|the)\b.{0,60}|(?:i|no i) (?:meant|said|want(?:ed)?)\b.{0,60}|(?:(?:a )?(?:little|tiny|bit|lot|little bit) )?(?:more|less|further|higher|lower|bigger|smaller|faster|slower|closer|brighter|darker)(?: .{0,20})?|(?:do|try|run|say|read|play) (?:it|that|this) (?:again|once more|one more time)|again|once more|one more time|try (?:again|that one)|same (?:thing|again|for|but|with)\b.{0,60}|(?:do|now do) the same\b.{0,60}|(?:thats|that was|its) (?:wrong|not (?:it|right|the|what)|the wrong)\b.{0,60}|you (?:opened|closed|picked|clicked|played|did|missed|forgot|got)\b.{0,60}|(?:put|change|turn|bring|take) (?:it|that) back(?: .{0,30})?|what about (?:the|that|this)\b.{0,40}|and (?:the|that|this) (?:other|next|second|last)\b.{0,40}|(?:did|does) (?:it|that|you) (?:work|save|send|finish|do it)\b.{0,20})$",Options);
    static readonly Regex Keys=new(Start+@"(?:scroll|minimi[sz]e|maximi[sz]e|unmute|screenshot|double click|right click|un ?install|re ?name|un ?zip|bookmark|type|google|search (?:for|on|up)|look up|(?:drag|move|slide) (?:it|this|that) (?:to|over|up|down|left|right)|copy and paste|copy (?:the|that|this|my)|paste|ctrl|control [a-z]|alt|press (?:enter|escape|space|tab|delete|control|ctrl|alt))\b",Options);
    static readonly Regex Trouble=new(@"^(?:my|the|this|why (?:is|does|wont|isnt|cant)|how (?:do|can) i|what(?:s| is)|is|theres no|there is no|i cant|it wont)\b(?: \w+){0,5}? (?:pc|computer|laptop|wi ?fi|hard drive|blue ?tooth|browser|taskbar|desktop|screen|monitor|mouse|keyboard|webcam|printer|sound|tab|page|window|app|file|folder|download|error)\b",Options);
    // Said on television about other people or to the viewer, whatever the verb is.
    static readonly Regex NotHere=new(@"\b(?:subscribe|like button|notification bell|hit that|link below|(?:link|links) (?:in|down) (?:the )?(?:description|below)|in (?:the )?(?:description|comments) below|call now|order now|visit your|terms apply|he|she|him|his|her|they|them|theyre|hes|shes|sir|maam|officer|captain|doctor|honey|darling|your honor|ladies and gentlemen|you guys|the chat|make sure you|as you can see|like i said|in this (?:video|tutorial)|my channel|your (?:wife|husband|father|mother|brother|sister|mouth|hands|weapon|gun)|first delivery|for free|absolutely free|free trial|today only|stinks)\b",Options);
    internal static bool Known(string said)
    {
        if(Whole.IsMatch(said))return true;
        if(NotHere.IsMatch(said) || said.Split(' ').Length>30)return false;
        return Keys.IsMatch(said) || Computer.IsMatch(said) || Named.IsMatch(said) || Trouble.IsMatch(said);
    }

    // Learned from film lines and video talk against requests to assistants: which words and word pairs lean which way.
    static readonly Lazy<(double Base,Dictionary<string,double> Lean)> Learned=new(()=>{
        var lean=new Dictionary<string,double>(StringComparer.Ordinal);double start=0;
        foreach(string part in MeantWeights.Text.Split('|')){
            int at=part.LastIndexOf('=');double value=int.Parse(part[(at+1)..],System.Globalization.CultureInfo.InvariantCulture)/100d;
            if(at==0)start=value;else lean[part[..at]]=value;
        }
        return (start,lean);
    });
    /// <summary>Somebody tells something. No request sounds like this.</summary>
    internal static bool Talks(string words)=>Plain(words) is {Length:>0} said && Score(said)<-2.1;
    /// <summary>These words are clearly a request, also without knowing who said them.</summary>
    internal static bool Clearly(string words)=>Plain(words) is {Length:>0} said && !Exclaimed.IsMatch(said) && Score(said)>=2;
    internal static double Score(string said)
    {
        var (sum,lean)=Learned.Value;
        var words=said.Split(' ',StringSplitOptions.RemoveEmptyEntries).Take(40).Select(w=>w.All(char.IsAsciiDigit)?"0":w).ToArray();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        void Add(string part){if(seen.Add(part) && lean.TryGetValue(part,out double value))sum+=value;}
        for(int i=0;i<words.Length;i++){Add(words[i]);Add((i==0?"^":words[i-1])+" "+words[i]);}
        if(words.Length>0)Add(words[^1]+" $");
        if(words.Length>1)Add("^ "+words[0]+" "+words[1]);
        Add("#"+(words.Length<8?words.Length:8+Math.Min(3,(words.Length-8)/5)));
        return sum;
    }
}

/// <summary>How loud the voice was that told something while another app played sound. For three minutes that loudness isn't learned as the person's.</summary>
internal sealed class VideoVoice
{
    internal const int KeepMs=180000;
    readonly System.Collections.Generic.Queue<(long At,float Level)> told=new();
    internal void Note(long now,float level){told.Enqueue((now,level));while(told.Count>20)told.Dequeue();}
    internal bool Same(long now,float level){
        while(told.Count>0 && now-told.Peek().At>KeepMs)told.Dequeue();
        foreach(var one in told)if(level>one.Level*.5f && level<one.Level*2)return true;
        return false;
    }
}
