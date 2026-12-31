using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// One sentence, up to three Windows actions. Pure code: it changes nothing.
/// Every part must be understood. If one is not, the whole sentence keeps its existing route,
/// so a request is never carried out by half without the person knowing.
/// </summary>
internal sealed record WindowsPlan(WindowsControl[] Controls,WindowsSettings.Request? Page,string? Question=null,WindowsSettings.Page? Next=null)
{
    const string Device=@"(?:wifi|bluetooth)";

    /// <param name="cmd">The person's own words after Actions.CommandText. Never model output or screen text.</param>
    internal static WindowsPlan? Parse(string cmd,bool inBrowser,Func<string,int?> number)
    {
        if(cmd.Length>200 || cmd.IndexOfAny(new[]{'"','“','”','\n','\r'})>=0)return null;
        string q=cmd.TrimEnd('.','?','!');
        // "Turn off Wi-Fi but leave Bluetooth on" is one change, with a limit.
        string plain=WindowsSettings.RequestWords(q);
        var limit=Regex.Match(plain,@"^(?<main>.+?) (?:but|and) (?:not|leave|keep|dont touch) (?:the |my )?(?<other>"+Device+@")(?: (?:on|off|alone|as it is|running|connected))?$");
        if(limit.Success)
            return WindowsControl.Parse(limit.Groups["main"].Value,number) is {Kind:"wifi" or "bluetooth"} only && only.Kind!=limit.Groups["other"].Value?Of([only],null):null;

        // "Turn Wi-Fi and Bluetooth off", with one switch word for both.
        var both=Regex.Match(plain,@"^(?:turn|switch|shut) (?:both )?(?:the |my )?(?<a>"+Device+@") and (?:the |my )?(?<b>"+Device+@") (?:back )?(?<s>on|off)$");
        if(both.Success)return Of([new(both.Groups["a"].Value,both.Groups["s"].Value),new(both.Groups["b"].Value,both.Groups["s"].Value)],null);

        var parts=Regex.Split(q,@"\s*,?\s+(?:and then|and also|and|then|plus)\s+|\s*[,;]\s+",RegexOptions.IgnoreCase).Where(x=>x.Trim().Length>0).ToArray();
        if(parts.Length is <2 or >3)return null;
        var controls=new List<WindowsControl>();
        WindowsSettings.Request? page=null;WindowsSettings.Page? extra=null;
        string lead="",device="";
        foreach(string raw in parts){
            string part=WindowsSettings.RequestWords(Regex.Replace(raw,@"(?i)^\s*(?:both|also|then) ",""));
            part=Regex.Replace(part,@"\bboth (?=(?:the |my )?"+Device+@"\b)","");
            if(device!="")part=Regex.Replace(part,@"^((?:turn|switch|shut) )(?:it|that)( (?:back )?(?:on|off))$|^((?:turn|switch|shut) (?:back )?(?:on|off) )(?:it|that)$",m=>m.Groups[1].Success?m.Groups[1].Value+device+m.Groups[2].Value:m.Groups[3].Value+device);
            var control=WindowsControl.Parse(part,number);
            var opened=control==null?WindowsSettings.Parse(part,inBrowser):null;
            if(control==null && opened==null && lead!=""){
                // "Turn off Wi-Fi and Bluetooth": the second part borrows the first verb.
                control=WindowsControl.Parse(lead+part,number);
                opened=control==null?WindowsSettings.Parse(lead+part,inBrowser):null;
            }
            if(control==null && opened==null)return null;
            if(control!=null){controls.Add(control);if(control.Kind is "wifi" or "bluetooth")device=control.Kind;}
            else if(page==null)page=opened;
            else if(page.Page!=opened!.Page)extra??=opened.Page;
            if(opened?.Page.Uri is "ms-settings:bluetooth")device="bluetooth";
            if(opened?.Page.Uri is "ms-settings:network-wifi")device="wifi";
            var verb=Regex.Match(part,@"^(?:(?:turn|switch|shut) (?:back )?(?:on|off)|enable|disable|restart|open|show me|show|go to|pause) ");
            if(verb.Success)lead=verb.Value;
        }
        var plan=Of(controls,page);
        // Settings has one window. A second page would replace the first before anyone read it, so it waits for its name.
        return extra==null || plan.Question!=null?plan:plan with{Next=extra};
    }

    internal static WindowsPlan Of(IEnumerable<WindowsControl> controls,WindowsSettings.Request? page)
    {
        var list=controls.Distinct().ToArray();
        foreach(string kind in new[]{"wifi","bluetooth","brightness"})
            if(list.Where(c=>c.Kind==kind && c.Action!="read").GroupBy(c=>c.Scope).Any(g=>g.Count()>1))
                return new(list,page,kind=="brightness"?"I heard two brightness levels. Which one do you want?":"Should "+(kind=="wifi"?"Wi-Fi":"Bluetooth")+" be on or off?");
        return new(list,page);
    }

    /// <summary>One question for everything that can cut the person off. Nothing in the sentence runs before the answer.</summary>
    internal string? Warning{get{
        const string ask=" Do you want that?";
        var warnings=Controls.Select(c=>c.Warning).OfType<string>().Select(w=>w.Replace(ask,"")).ToArray();
        return warnings.Length==0?null:string.Join(" ",warnings)+(Controls.Length+(Page==null?0:1)>warnings.Length?" I’ll do the rest of your request after you answer.":"")+ask;
    }}
    internal string Summary=>string.Join(" ",Controls.Where(c=>c.Action!="read").Select(c=>c.Summary).Append(Page==null?"":"Open "+Page.Page.Title+" in Settings?").Where(x=>x!=""));
    internal string Button=>Controls.Length==1 && Page==null?Controls[0].Button:"Continue";
    internal bool Changes=>Page!=null || Controls.Any(c=>c.Action!="read");
}

/// <summary>
/// What the AI model may choose for a request in other words. It can only name an entry below.
/// Code then checks that entry against the person's own words before anything is offered.
/// </summary>
internal static class WindowsIntent
{
    // A short question of its own, asked only when the words touch one of these topics.
    // The general router's instructions stay as they are, so other requests are unaffected.
    internal static readonly string Instructions="""
You decide whether the user asks Godview to change or check something on their own Windows PC. Return one JSON object {"kind":"...","value":"..."}.
If the request matches an entry below, kind is system and value is that entry, copied exactly. If the user asks for two things, join the two entries with "; ".
wifi on, wifi off, wifi restart: the wireless or internet connection. Going offline is wifi off. Getting back online is wifi on.
bluetooth on, bluetooth off, bluetooth restart
brightness up, brightness down, brightness N: the screen's light. N is a percent the user said. Full is 100, half is 50. A complaint that the screen is too bright means brightness down, too dark means brightness up.
music play, music pause, music next, music previous, music what: the song that is playing. Holding or silencing the music is music pause. music what tells the song's name or singer.
problem X: the user reports that something of theirs is broken, slow, full, stuck or silent. X is one of wifi (no internet, pages do not load), bluetooth, no-sound, mic-not-working (others cannot hear the user), slow-pc, disk-full (little or no room left), print-stuck, windows-update, app-frozen (a program hangs), app-broken (a program crashes or will not open), file-in-use, monitor, camera, corrupted-files.
settings X: the user wants to change or see any other Windows option. X is one of: {pages}.
Prefer wifi, bluetooth, brightness and music over settings when they do what the user asks.
Otherwise kind is chat and value is empty. That covers questions about how something works or which is better, advice, opinions, remarks, stories, other people's devices, things that already happened, web searches, videos, writing, drawing, volume, opening an app or a website, and clicking something in a window.
Examples:
'kill the wireless and the bluetooth' -> {"kind":"system","value":"wifi off; bluetooth off"}
'this screen is blinding me' -> {"kind":"system","value":"brightness down"}
'I want my links to open in another browser' -> {"kind":"system","value":"settings default apps"}
'websites stopped loading here' -> {"kind":"system","value":"problem wifi"}
'who sings this one' -> {"kind":"system","value":"music what"}
'I like how bright it is today' -> {"kind":"chat","value":""}
'is bluetooth safe' -> {"kind":"chat","value":""}
""".Replace("{pages}",string.Join(", ",WindowsSettings.Pages.Value.Select(p=>p.Title.ToLowerInvariant())));

    const string Off=@"\b(?:off|disable|kill|cut|disconnect|shut|offline|stop|unplug|apaga|apagar|desactiva|desactivar|quita)\b";
    const string On=@"\b(?:on|enable|connect|reconnect|back|online|activate|activa|activar|enciende|encender|prende|prender)\b";
    const string Down=@"\b(?:dim|dimmer|dark|darker|down|lower|less|reduce|blinding|blind|hurt|hurts|glare|softer|easier on|baja|bajar|menos)\b";
    const string Up=@"\b(?:bright|brighter|brighten|up|raise|increase|more|lighter|cant see|barely see|hard to see|full|max|maximum|sube|subir|mas|más)\b";
    static readonly Dictionary<string,string> Mentions=new(){
        ["wifi"]=@"\b(?:wifi|wireless|wlan|internet|network|online|offline|connection|web|websites?|router|conexion|conexión|red)\b",
        ["bluetooth"]=@"\b(?:bluetooth|headphones?|headset|earbuds|airpods|controller|speaker|keyboard|mouse|audifonos|audífonos)\b",
        ["brightness"]=@"\b(?:bright\w*|dim\w*|dark\w*|light\w*|screens?|displays?|monitors?|glare|blinding|eyes|brillo|pantalla)\b",
        ["music"]=@"\b(?:music|songs?|tracks?|tunes?|playing|playback|playlist|album|podcast|spotify|singing|sings|singer|artist|band|música|musica|canción|cancion)\b",
        ["no-sound"]=@"\b(?:sound|audio|hear|speakers?|headphones?|silent|quiet|volume|sonido)\b",
        ["mic-not-working"]=@"\b(?:mic|microphone|hear me|voice)\b",
        ["slow-pc"]=@"\b(?:slow\w*|lag\w*|sluggish|crawl\w*|freez\w*|forever|snail|stutter\w*|choppy|lento|lenta)\b",
        ["disk-full"]=@"\b(?:space|storage|disk|drive|full|room|gigabytes?|espacio)\b",
        ["print-stuck"]=@"\b(?:print\w*|paper)\b",
        ["windows-update"]=@"\bupdat\w*\b",
        ["app-frozen"]=@"\b(?:froze\w*|freez\w*|hung|hangs|hanging|stuck|respond\w*|locked)\b",
        ["app-broken"]=@"\b(?:crash\w*|open|opens|launch\w*|start|starts|closes|closing|broken|quits)\b",
        ["file-in-use"]=@"\b(?:file|folder|document)\b",
        ["monitor"]=@"\b(?:monitor|screen|display|signal)\b",
        ["camera"]=@"\b(?:camera|webcam|cam)\b",
        ["corrupted-files"]=@"\b(?:windows|system|corrupt\w*)\b"};
    // Opening a page is harmless, but a passing remark is not a request.
    const string Asks=@"\b(?:open|show|change|turn|set|make|where|want|need|can|could|would|let|get|take|switch|adjust|find|fix|help|stop|bring|pull|go|give|manage|pick|choose|use|add|remove|rename|put|allow|block|connect|pair|update|check|see|quiero|abre|abrir|cambia|cambiar|necesito|pon|muestra)\b";

    // Second lock behind the model: an action needs request wording. A remark, a report or a question
    // that only mentions Wi-Fi, music or the screen never acts, whatever the model answered.
    const string Verb=@"(?:turn|switch|shut|put|set|make|get|give|take|bring|go|kill|cut|stop|end|pause|unpause|play|resume|skip|start|continue|dim|brighten|lighten|darken|lower|raise|increase|decrease|reduce|drop|crank|bump|boost|tone|knock|enable|disable|activate|deactivate|connect|disconnect|reconnect|restart|reset|reboot|bounce|refresh|cycle|kick|wake|hush|silence|quiet|hold|let|help|open|show|pull|move|change|adjust|manage|pick|choose|find|add|remove|rename|pair|update|check|use|block|allow|unplug|lose|ditch|flip|power|return|fix|close|minimize|maximize|launch|run|search|google|look|send|email|text|call|message|write|type|tell|buy|order|download|install|uninstall|lock|delete|save|print|read|scroll|click|apaga|apagar|desactiva|desactivar|quita|activa|activar|enciende|encender|prende|prender|baja|bajar|sube|subir|abre|abrir|cambia|cambiar|pon|muestra)";
    const string Lead=@"^(?:(?:um+|uh+|oh|ok|okay|so|well|hey|god ?view|orbit|please|just|now|also|then|quickly|maybe|por favor|(?:can|could|would|will) (?:you|we)|i (?:want|need|would like) you to|lets|go ahead and) )*";
    const string Wish=@"\b(?:i (?:really |just )?(?:want|need|wanna)|i ?d (?:like|love|prefer)|i would (?:like|love|prefer)|(?:can|could|would|will) (?:you|we)|would be (?:nice|great|good|better)|please|por favor|quiero|necesito)\b(?! to (?:know|understand|learn|ask|hear about|read about)\b)";
    const string Glare=@"\b(?:too|so|very|really|less) (?:bright|dark|dim)\b|\b(?:blinding|blinds|glaring|hurts?|cant see|cannot see|barely see|hard to see)\b";
    const string Past=@"\b(?:already|yesterday|earlier|ago|used to|last (?:night|week|month|year|time)|(?:19|20)\d\d)\b";
    static (string Join,string Words)[] Clauses(string text)
    {
        var parts=Regex.Split(text.Replace('’','\''),@"(\s*[,.;:!?]+(?:\s+|$)|\s+(?:and then|and also|and|then|but|so|because|y)\s+)",RegexOptions.IgnoreCase);
        var found=new List<(string,string)>();string join="";
        for(int i=0;i<parts.Length;i++){
            string words=WindowsSettings.Words(parts[i]);
            if(i%2==1){join=words==""?join==""?",":join:words;continue;}
            // ", and" is one join.
            if(words!=""){found.Add((join,words));join="";}
        }
        return found.ToArray();
    }
    static bool Orders(string clause)=>Regex.IsMatch(clause,Lead+Verb+@"\b");
    static bool Requests(string text,string item)
    {
        var clauses=Clauses(text);
        string said=WindowsSettings.Words(text);
        if(item=="music what")return Regex.IsMatch(said,@"\b(?:who|whos|what|whats|which|name|tell me)\b") && !Regex.IsMatch(said,Past);
        // "Turn on Bluetooth?" asks. "Can you turn it on?" is a request.
        if(WindowsControl.OnlyAsks(text))return false;
        if(Regex.IsMatch(said,Past+@"|\b(?:dont|do not|didnt|did not)\b"))return false;
        if(clauses.Any(c=>Orders(c.Words) || Regex.IsMatch(c.Words,Wish)))return true;
        if(item.StartsWith("brightness ",StringComparison.Ordinal) && Regex.IsMatch(said,Glare))return true;
        // "Next song" and "full brightness" are whole requests. "The next song was great" is not.
        return Regex.IsMatch(clauses.FirstOrDefault().Words??"",@"^(?:the )?(?:next|previous|full|half|max|maximum|minimum) \w+(?: \w+)?$") && !Regex.IsMatch(said,@"\b(?:is|was|were|are)\b");
    }
    /// <summary>Actions happen now. A time, a wait or an event in the words means they must not.</summary>
    internal static bool Later(string text,bool page,Func<string,int?> number)
    {
        string said=WindowsSettings.Words(text);
        const string unit=@"(?:seconds?|secs?|minutes?|mins?|hours?|days?|weeks?)";
        if(Regex.IsMatch(said,@"\b(?:in|after) (?:\w+ ){1,4}?"+unit+@"\b|\b(?:tomorrow|tonight|later|this (?:evening|afternoon))\b|\b(?:in|en) (?:un|una|\w+) (?:minutos?|horas?|segundos?)\b|\bmañana\b"))return true;
        // A Settings page may be about such a moment: "what happens when I close the lid".
        if(page)return false;
        if(Regex.IsMatch(said,@"\b(?:when|whenever|once|until|till|as soon as|by the time|every|each|cuando)\b|\b(?:before|after) (?!(?:this|that|it)(?: one| song| track)?$)|\bin the (?:morning|afternoon|evening)\b|\bat (?:about |around )?(?:noon|midnight|night|bedtime)\b|\b(?:oclock|\d+ ?(?:am|pm))\b"))return true;
        if(Regex.IsMatch(said,@"\bfor (?!a (?:second|sec|minute|moment|bit|while)\b)(?:\w+ ){1,3}?"+unit+@"\b"))return true;
        foreach(Match at in Regex.Matches(said,@"\bat (?:about |around )?(\w+)(?: (\w+))?"))
            if((number(at.Groups[1].Value)??-1) is >=0 and <=24 && !Regex.IsMatch(said[at.Index..],@"\bpercent\b") && !Regex.IsMatch(said,@"\bbrightness (?:\w+ )?at\b"))return true;
        return false;
    }
    // "Dim the screen and open my email" has two tasks. One accepted action must not hide the other.
    static bool Covers(string text,int items)
    {
        int tasks=0;bool ordered=false;
        foreach(var (join,words) in Clauses(text)){
            bool order=Orders(words),wish=Regex.IsMatch(words,Wish);
            if(tasks==0){if(order || wish)tasks=1;}
            else if(order && (join is not ("," or "so" or "because") || ordered))tasks++;
            if(order || wish)ordered=order;
        }
        return tasks<=items;
    }

    static readonly string[] NotTopics=["with","that","what","when","this","your","into","from","open","make","change","switch","turn","stop","back","first","which","happened","search","page","link","links","after","another","always","show","hide","test","wrong","more","than","settings","windows","all"];
    static readonly Lazy<Regex> Topics=new(()=>{
        var words=WindowsSettings.Pages.Value.SelectMany(p=>p.Phrases.Append(p.Title)).SelectMany(f=>WindowsSettings.Words(f).Split(' '))
            .Where(w=>w.Length>3).Except(NotTopics).Distinct().Select(Regex.Escape);
        return new(@"\b(?:"+string.Join("|",words)+@")s?\b|"+string.Join("|",Mentions.Values),RegexOptions.CultureInvariant);
    });
    /// <summary>Whether the words touch a topic at all. Cheap, and wrong only by asking the model once more.</summary>
    internal static bool Might(string text)=>text.Length<=300 && Topics.Value.IsMatch(WindowsSettings.Words(text));

    /// <summary>Returns the checked value in one fixed form, or null when the person's words don't support it.</summary>
    /// <param name="value">Untrusted model output.</param>
    /// <param name="text">The person's own words.</param>
    internal static string? Accept(string value,string text,Func<string,int?> number)
    {
        if(value.Length is 0 or >120 || text.Length>300)return null;
        string said=WindowsSettings.Words(text);
        // Volume has its own route.
        if(Regex.IsMatch(said,@"\b(?:never|without|unless|if|suppose|pretend|example|quote|volume|louder|quieter|mute|unmute)\b"))return null;
        var items=value.ToLowerInvariant().Split(';').Select(x=>Regex.Replace(x.Trim().TrimEnd('.','%'),@"\s+"," ")).Where(x=>x!="").Distinct().ToArray();
        // The small model sometimes leaves out the word "problem".
        for(int i=0;i<items.Length;i++)if(WindowsProblems.All.Value.Any(p=>p.Id==items[i]))items[i]="problem "+items[i];
        // A page and the general page above it: keep the exact one.
        if(items.Count(x=>x.StartsWith("settings ",StringComparison.Ordinal))==2)items=items.Where(x=>x!="settings personalization").ToArray();
        if(items.Length is 0 or >3)return null;
        var kept=new List<string>();
        foreach(string item in items){
            if(Check(item,said,number) is not string good)return null;
            kept.Add(good);
        }
        // A problem starts a conversation of its own.
        if(kept.Count>1 && (kept.Any(x=>x.StartsWith("problem ",StringComparison.Ordinal)) || kept.Count(x=>x.StartsWith("settings ",StringComparison.Ordinal))>1))return null;
        bool problem=kept[0].StartsWith("problem ",StringComparison.Ordinal);
        // A question or a report never acts. "Why is there no sound" may still open its checklist, which only asks.
        if((SpokenRepair.IsConversation(text) || PlainSpeech.Talk(text)) && !(problem && Regex.IsMatch(said,@"^(?:why|is|are)\b")))return null;
        if(problem)return kept[0];
        if(kept.Any(x=>!Requests(text,x)))return null;
        if(!Covers(text,kept.Count) && !kept.Any(x=>x.EndsWith(" restart",StringComparison.Ordinal)))return null;
        return Later(text,kept.All(x=>x.StartsWith("settings ",StringComparison.Ordinal)),number)?Wait:string.Join("; ",kept);
    }
    /// <summary>The request was understood, but it is for another moment.</summary>
    internal const string Wait="later";
    internal const string WaitReply="I can wait for a set time, such as “in ten minutes”, but not for an event, so I changed nothing. Ask again with a time.";
    static string? Check(string item,string said,Func<string,int?> number)
    {
        int space=item.IndexOf(' ');
        if(space<1)return null;
        string kind=item[..space],rest=item[(space+1)..].Trim();
        bool Said(string pattern)=>Regex.IsMatch(said,pattern);
        switch(kind){
            case "wifi" or "bluetooth":
                if(!Said(Mentions[kind]) || Said(@"\bnot\b"))return null;
                bool off=Said(Off),on=Said(On);
                return rest switch{
                    "on" when !(off && !on)=>item,
                    "off" when !(on && !off)=>item,
                    "restart" when Said(@"\b(?:restart|reset|reboot|cycle|refresh|again|off and (?:back )?on|bounce|kick)\b")=>item,
                    _=>null};
            case "brightness":
                if(!Said(Mentions[kind]))return null;
                if(rest is "up" or "down"){
                    // "So dark" complains about too little light. "Too bright" complains about too much.
                    bool dark=Said(@"\b(?:too|so|very|really|pretty) (?:dark|dim)\b"),glaring=Said(@"\b(?:too|so|very|really|less|as) bright\b");
                    bool lower=glaring || Regex.IsMatch(Regex.Replace(said,@"\b(?:too|so|very|really|pretty) (?:dark|dim)\b",""),Down);
                    bool raise=dark || Regex.IsMatch(Regex.Replace(said,@"\b(?:too|so|very|really|less|as) bright\b",""),Up);
                    return rest=="up"?lower && !raise?null:item:raise && !lower?null:item;
                }
                // The model may repeat a number. It may not invent one.
                return int.TryParse(rest.Replace("percent","").Trim(),out int level) && level is >=0 and <=100 && SaidLevel(said,level,number)?"brightness "+level:null;
            case "music":
                return rest is "play" or "pause" or "next" or "previous" or "what" && Said(Mentions[kind]) && !Said(@"\bnot\b")?item:null;
            case "settings":
                // "Open up pet" names no page. "Open" alone let every answer through.
                if(Said(@"\b(?:open|launch|start) (?:up )?(?:my |the )?\w+(?: \w+)?$") && !Said(@"\bsettings?\b") &&
                   !Topics.Value.IsMatch(Regex.Replace(said,@"\b(?:open|launch|start)\b"," ")))return null;
                return Said(Asks) && WindowsSettings.Find(rest) is {} page && !(OfAProgram(said) && !ForPrograms.IsMatch(page.Title))?"settings "+page.Title.ToLowerInvariant():null;
            case "problem":
                return WindowsProblems.All.Value.Any(p=>p.Id==rest) && Mentions.TryGetValue(rest,out var about) && Said(about)?item:null;
            default:return null;
        }
    }
    const string Programs=@"(?:google )?chrome|vlc|obs|discord|spotify|steam|firefox|brave|opera|vivaldi|excel|powerpoint|microsoft word|outlook|onenote|libreoffice|gimp|blender|photoshop|premiere|audacity|slack|telegram|whatsapp|teams|zoom|notepad|vs ?code|visual studio|minecraft|roblox|fortnite|youtube|twitch|netflix";
    /// <summary>"The font size in Chrome", "sound devices for OBS": an option of that program, not of Windows.</summary>
    static readonly Regex InProgram=new(@"\b(?:"+Programs+@")\b|\b(?:in|on|for|to|inside|within|of|into) (?:the |my )?(?:microsoft )?(?:edge|word)\b(?! of)|\b(?:splash|title|loading|welcome|menu|game) screen\b|\b(?:this|the|my) (?:web ?)?(?:page|site|tab|document|video|spreadsheet|slide|browser)\b",RegexOptions.CultureInvariant);
    // Windows keeps these for every program.
    static readonly Regex ForPrograms=new(@"^(?:Default apps|Startup apps|Installed apps|Notifications|Notification access|Volume mixer|Microphone privacy|Camera privacy|Location|Screenshot access|Graphics|Taskbar|Focus|Game Mode|Game Bar|Windows Security)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool OfAProgram(string said)=>InProgram.IsMatch(said) && !Regex.IsMatch(said,@"\b(?:windows|(?:whole |entire )?(?:pc|computer|laptop)|every(?:where|thing)|all (?:my )?(?:apps|programs))\b");
    static bool SaidLevel(string said,int level,Func<string,int?> number)
    {
        if(level==100 && Regex.IsMatch(said,@"\b(?:full|max|maximum|all the way up|highest|brightest)\b"))return true;
        if(level==50 && Regex.IsMatch(said,@"\bhalf\b"))return true;
        string[] words=said.Split(' ');
        for(int i=0;i<words.Length;i++)
            for(int n=1;n<=2 && i+n<=words.Length;n++)
                if(number(string.Join(' ',words.Skip(i).Take(n)))==level)return true;
        return false;
    }

    /// <summary>Asks the router model, then checks its answer. Null leaves the request to the general router.</summary>
    internal static async Task<string?> Choose(Func<string,string,CancellationToken,Task<string>> route,string text,Func<string,int?> number,CancellationToken token)
    {
        if(!Might(text) || SpokenRepair.IsConversation(text) && !Regex.IsMatch(WindowsSettings.Words(text),@"^(?:why|is|are)\b"))return null;
        // Only the person's words. No window title, label or history can suggest an action here.
        string reply=await route(Instructions,text,token);
        try{
            using var answer=JsonDocument.Parse(reply);
            return answer.RootElement.ValueKind==JsonValueKind.Object && answer.RootElement.TryGetProperty("kind",out var kind) && kind.ToString()=="system" &&
                answer.RootElement.TryGetProperty("value",out var value)?Accept(value.ToString(),text,number):null;
        }catch(JsonException){return null;}
    }

    /// <summary>Turns a checked value into the same plan the fixed phrases make, with the same questions.</summary>
    internal static (WindowsPlan? Plan,WindowsProblems.Problem? Problem) Read(string accepted)
    {
        var controls=new List<WindowsControl>();WindowsSettings.Request? page=null;
        foreach(string item in accepted.Split("; ")){
            int space=item.IndexOf(' ');string kind=item[..space],rest=item[(space+1)..];
            switch(kind){
                case "problem":return (null,WindowsProblems.All.Value.First(p=>p.Id==rest));
                case "settings":page=new(WindowsSettings.Find(rest)!,true);break;
                case "music":controls.Add(new("media",rest=="what"?"read":rest));break;
                case "brightness":controls.Add(rest is "up" or "down"?new(kind,"change",rest=="up"?10:-10):new(kind,"set",int.Parse(rest)));break;
                default:controls.Add(new(kind,rest));break;
            }
        }
        return (WindowsPlan.Of(controls,page),null);
    }
}
