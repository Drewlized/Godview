using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What is in front of the person. Abilities that need it are only offered there.</summary>
internal enum Place{Anywhere,Browser,YouTube,Files,Text}

/// <summary>One thing Godview can do, in words the person can say.</summary>
/// <param name="Say">The exact words. Rule must accept them.</param>
/// <param name="Rule">The app's own rule for these words. An example that it no longer accepts is never offered.</param>
/// <param name="About">Words that name the subject of a request like this one.</param>
/// <param name="Verbs">Words that ask for it.</param>
/// <param name="Auto">The route needs automatic actions to be on.</param>
/// <param name="Sure">The subject nearly always means this PC, so a request that starts with one of the verbs is not small talk.</param>
internal sealed record Ability(string Say,Place Where,Func<string,bool> Rule,string About,string Verbs,bool Auto=false,bool Sure=true)
{
    internal bool Works()=>Rule(Say);
}

/// <summary>The one list behind "what can you do?", "what can I say here?" and "the closest thing I can do".
/// Add a new feature here once. It only reads words. Nothing in this file can start an action.</summary>
internal static class Abilities
{
    static bool Settings(string q)=>WindowsSettings.Parse(Actions.CommandText(q),false)!=null;
    static bool Key(string q)=>KeyRequest.Read(q) is {Key:not null};
    static bool Common(string q)=>CommonAction.Read(q)!=null;
    static bool Command(string q)=>Actions.Plan(q,0,out _)!=null;
    static string Plain(string q)=>Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant();

    // The most useful ones come first in each place.
    internal static readonly Ability[] All=[
        new("play the second video",Place.YouTube,q=>VideoGoal.Read(q,true)!=null,"videos?|clips?","play|watch|start|put|open",Auto:true,Sure:false),
        new("pause the video",Place.YouTube,q=>VideoGoal.Read(q,true)!=null,"videos?|music|songs?|playback","pause|stop|halt|freeze|hold",Auto:true),
        new("next video",Place.YouTube,q=>VideoGoal.Read(q,true)!=null,"videos?|songs?|tracks?","next|skip|change|switch",Auto:true),

        new("scroll down",Place.Browser,q=>Desktop.ScrollRequest(q)!=null,"pages?|down|up|bottom|top","scroll|move|go|swipe|slide",Auto:true,Sure:false),
        new("open a new tab",Place.Browser,q=>Desktop.NewTabGoal(q),"tabs?","open|new|add|create|make|start",Auto:true),
        new("show numbers",Place.Browser,q=>Popup.NumberRequest(q),"buttons?|links?|icons?|menus?|options?|checkbox|box","numbers?|numbered",Sure:false),
        new("open the second link",Place.Browser,q=>Desktop.LinkNumber(q)!=0,"links?|results?","open|follow|visit|click|go",Auto:true),
        new("go back",Place.Browser,q=>Desktop.NavigationGoal(Plain(q),"")!=null,"back|previous|last|page","go|return|take|back",Auto:true,Sure:false),
        new("zoom in",Place.Browser,q=>Desktop.ZoomGoal(q)!=null,"page|text|letters|font|print","zoom|enlarge|magnify|increase|bigger|blow",Auto:true,Sure:false),
        new("open a private window",Place.Browser,q=>BrowserCommand.Read(q) is {Kind:"private"},"private|incognito|inprivate","open|start|go|browse|switch|use"),
        new("refresh the page",Place.Browser,q=>Desktop.ToolbarIntent(q)!=null,"page|site|website|tab","refresh|reload|update",Auto:true),

        new("bookmark this page",Place.Browser,Common,"bookmarks?|favou?rites?","bookmark|save|add|keep",Sure:false),
        new("print this page",Place.Browser,Common,"page|site|website|paper","print",Sure:false),
        new("make the browser full screen",Place.Browser,Common,"full screen|fullscreen|browser","make|go|fill|expand",Sure:false),

        new("select all",Place.Text,Key,"text|words|everything|all|page","select|highlight|mark",Sure:false),
        new("undo that",Place.Text,Key,"typing|changes?|mistakes?|edits?|that","undo|revert|reverse|fix",Sure:false),
        new("save it",Place.Text,Key,"files?|documents?|doc|work|changes","save|store|keep",Sure:false),
        new("type hello, how are you?",Place.Text,q=>Desktop.Dictated(q)!=null,"text|words?|sentences?|letters?|message|note","type|write|enter|insert|put|dictate|add|jot",Auto:true,Sure:false),
        new("paste it",Place.Text,Key,"clipboard|copied","paste|insert|put|drop",Sure:false),

        new("open Downloads",Place.Files,Command,"folders?|downloads|explorer","open|show|go|bring|browse"),
        new("find the PDF I downloaded yesterday",Place.Anywhere,q=>FileRequest.Read(q,false,DateTime.Now)!=null,"files?|documents?|docs?|pdfs?|spreadsheets?|folders?|presentations?","find|locate|look|search|get|fetch|hunt|dig|pull"),
        new("attach the PDF I downloaded yesterday",Place.Anywhere,q=>AttachRequest.Read(q,DateTime.Now)!=null,"files?|documents?|pdfs?|photos?|pictures?|attachments?","attach|upload|include",Sure:false),
        new("put a picture of this chart in my reply",Place.Anywhere,q=>ShotRequest.Read(q)!=null,"screenshots?|pictures?|charts?|clips?|videos?|recordings?","put|attach|insert|add|record|paste",Sure:false),
        new("read what I’m holding up",Place.Anywhere,q=>PaperRequest.Read(q)!=null,"camera|webcam|paper|recipe","read|scan|look|hold|holding",Sure:false),
        new("turn the volume down a little",Place.Anywhere,q=>SoundRequest.Resolve(q)!=null,"volume|sounds?|audio|loud|louder|loudness|quiet|quieter|speakers?","turn|set|lower|raise|crank|change|drop|boost|reduce|increase|adjust|bump|knock|dial",Auto:true),
        new("set a timer for five minutes",Place.Anywhere,Waits,"timers?|alarms?|countdown|stopwatch","set|start|make|wake|put|give|run|create|add"),
        new("take a screenshot",Place.Anywhere,q=>Desktop.WantsShot(Plain(q)),"screenshots?|snapshots?|screen|display","take|grab|capture|snap|record|snip|photograph"),
        new("remind me in ten minutes to stretch",Place.Anywhere,Waits,"reminders?|me|calendar","remind|set|nudge|ping|create|make|add|schedule"),
        new("what do you remember?",Place.Anywhere,q=>PersonalMemory.Parse(q)!=null,"memory|facts?|rules?|preferences?|habits?","remember|memori[sz]e|learn|know|keep|forget|show"),
        new("open Notepad",Place.Anywhere,Command,"apps?|programs?|applications?|software","open|launch|start|boot|fire"),
        new("minimize this window",Place.Anywhere,q=>Desktop.WindowGoal(q)!=null,"windows?|apps?|programs?","minimi[sz]e|hide|shrink|tuck",Auto:true),
        new("search the web for chocolate cake",Place.Anywhere,Command,"web|internet|online|google","search|look|research|browse"),
        new("show the desktop",Place.Anywhere,q=>DesktopRequest.Read(q)==true,"desktop|windows|everything","show|hide|clear|minimi[sz]e|reveal|clean"),
        new("open Bluetooth settings",Place.Anywhere,Settings,"bluetooth|headphones|earbuds|headset|airpods|controller","connect|pair|open|set|add|link|hook|turn|switch"),
        new("my internet is not working",Place.Anywhere,q=>WindowsProblems.Match(q)!=null,"internet|wi ?fi|network|connection|router","fix|repair|restore|troubleshoot|reset|restart|solve|reconnect"),
        new("make the mouse slower",Place.Anywhere,q=>PointerPaceRequest.Read(q,PointerPace.Normal)!=null,"mouse|pointer|cursor|arrow","make|slow|speed|smooth|adjust|change|set"),
        new("tell me when Done appears",Place.Anywhere,q=>ScreenWatchRequest.Parse(q).Request!=null,"finished|done|says|finishes|ready|completes?|appears?|changes","tell|watch|notify|alert|let|warn|ping",Sure:false),
        new("tell me when the download is done",Place.Anywhere,q=>NewParts.Watch && WatchAsk.Read(Actions.CommandText(q)).Ask!=null,"downloads?|renders?|exports?|uploads?|replies|reply|answers?|messages?","tell|watch|notify|alert|let|warn|ping",Sure:false),
        new("every time I open OBS, mute",Place.Anywhere,q=>WheneverAsk.Read(Actions.CommandText(q))?.Kind!=null,"automation|automations|rules?|routines?","automate|every",Sure:false),
        new("search YouTube for piano music",Place.Anywhere,q=>VideoGoal.Read(q,false)!=null,"youtube|videos?|songs?|music","search|find|look|play|listen|hear",Sure:false),
        new("maximize this window",Place.Anywhere,q=>Desktop.WindowGoal(q)!=null,"windows?|apps?|programs?","maximi[sz]e|expand|enlarge|grow|stretch|fill",Auto:true),
        new("close this window",Place.Anywhere,q=>Desktop.CloseGoal(Plain(q))!=null,"windows?|apps?|programs?|tabs?","close|kill|quit|exit|end|shut|terminate|dismiss",Auto:true),
        new("mute the sound",Place.Anywhere,q=>SoundRequest.Resolve(q)!=null,"sounds?|audio|volume|speakers?|noise","mute|silence|kill|cut|hush|stop",Auto:true),
        new("open display settings",Place.Anywhere,Settings,"brightness|resolution|display|monitors?|screen|hdr","dim|brighten|darken|turn|lower|raise|change|set|adjust|reduce|increase|rotate|flip"),
        new("what time is it in Tokyo",Place.Anywhere,q=>QuickAnswer.Knows(Actions.CommandText(q)),"times?|clock|time ?zones?","tell|know|check",Sure:false),
        new("what's 15% of 80",Place.Anywhere,q=>QuickAnswer.Knows(Actions.CommandText(q)),"sums?|percent|percentages?|maths?","calculate|compute|add|subtract|multiply|divide",Sure:false),
        new("what's the weather",Place.Anywhere,q=>PageAnswer.Read(Actions.CommandText(q))!=null,"weather|forecast|temperature","tell|check|know",Sure:false),
        new("add milk to my shopping list",Place.Anywhere,q=>ListAsk.Read(Actions.CommandText(q))!=null,"lists?|groceries|to-?dos?|notes?","add|put|remove|read|note",Sure:false),
        new("find a coffee shop near me",Place.Anywhere,q=>QuickPage.Read(Actions.CommandText(q),DateTime.Now)!=null,"directions?|route|traffic|news|headlines|recipes?|restaurants?","find|show|get|give|check",Sure:false),
        new("what's my IP address",Place.Anywhere,q=>QuickPc.Read(Actions.CommandText(q))!=null,"ip|processor|memory|ram|graphics","tell|know|check",Sure:false),
        new("open Windows Update",Place.Anywhere,Settings,"updates?|windows|pc|computer|drivers?","update|check|install|upgrade"),
        new("lock the computer",Place.Anywhere,Common,"pc|computer|laptop|screen","lock|secure"),
        new("open background settings",Place.Anywhere,Settings,"background|wallpaper","change|set|make|replace|pick|switch"),
        new("open printer settings",Place.Anywhere,Settings,"printers?|scanner","print|add|connect|set|install|fix|turn|open")
    ];
    static bool Waits(string q)=>DelayRequest.Read(q,DateTimeOffset.Now,TimeZoneInfo.Local).Request!=null;

    static bool Fits(Ability a,Place here)=>a.Where==Place.Anywhere || a.Where==here || a.Where==Place.Browser && here==Place.YouTube;
    static bool Works(Ability a){
        // A rule that fails to read its own example is not something to offer.
        try{return a.Works();}catch(Exception){return false;}
    }
    internal static Ability[] Here(Place here,bool automatic)=>All.Where(a=>Fits(a,here) && (automatic || !a.Auto) && Works(a)).ToArray();

    internal const int Shown=4;
    /// <summary>Four examples: three for this place while there are any, and the rest from everywhere. The next page has others.</summary>
    internal static string[] Examples(Place here,bool automatic,int page=0)
    {
        var able=Here(here,automatic);
        var near=new Queue<Ability>(able.Where(a=>a.Where!=Place.Anywhere));
        var far=new Queue<Ability>(able.Where(a=>a.Where==Place.Anywhere));
        var order=new List<string>();
        while(near.Count+far.Count>0){
            var from=(order.Count%Shown<Shown-1 && near.Count>0 || far.Count==0)?near:far;
            order.Add(from.Dequeue().Say);
        }
        int pages=Math.Max(1,order.Count/Shown);
        return order.Skip(page%pages*Shown).Take(Shown).ToArray();
    }

    /// <summary>The ability closest to a request that nothing understood, or null when none is close.</summary>
    /// <param name="certain">False when the request may be ordinary conversation. Then it has to start like a request and name something on the PC.</param>
    internal static Ability? Closest(string text,Place here,bool automatic,bool certain)
    {
        if(text.Length>160 || Intent.IsDiscussion(text) || Intent.MicCheck(text) || !certain && WindowsControl.OnlyAsks(text))return null;
        string q=Regex.Replace(WindowsSettings.RequestWords(Actions.CommandText(text)),"^(?:(?:can|could|would|will) you|go ahead and|i want you to|help me(?: to)?|try to) (?:please |just )?","");
        var words=q.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length is 0 or >16)return null;
        static int Count(string q,string any)=>Regex.Matches(q,$@"\b(?:{any})\b").Select(m=>m.Value).Distinct().Count();
        Ability? best=null;int most=0;
        foreach(var a in All){
            if(!Fits(a,here) || !automatic && a.Auto || !certain && !a.Sure)continue;
            // "Update the planner" names no subject. Its first word only counts as the verb.
            int about=Count(certain?q:string.Join(' ',words.Skip(1)),a.About),verbs=Count(q,a.Verbs);
            if(about==0 || !certain && !Regex.IsMatch(words[0],$"^(?:{a.Verbs})$"))continue;
            int score=2*about+3*Math.Min(verbs,1)+(a.Where==here && here!=Place.Anywhere?1:0);
            if(score>most && Works(a)){best=a;most=score;}
        }
        return best;
    }
    internal static string NotSure(Ability near)=>$"I’m not sure how to do that.\nThe closest thing I can do is “{near.Say}”. Say that if it’s what you want.";
    internal static string Instead(string problem,Ability near)=>$"{problem.TrimEnd()}\nThe closest thing I can do is “{near.Say}”. Say that if it’s what you want.";
    // A yes to a suggestion is still not the request. The example names things that may not be the ones meant.
    internal static string SayIt(Ability near)=>$"I only suggested it. Say “{near.Say}”, with your own words where they differ, and I’ll do it.";
}

/// <summary>"What can you do?", "what can I say here?", "what can you do on YouTube?"</summary>
/// <param name="Where">A place the person named, or null for the app in front.</param>
/// <param name="More">Asks for other examples than last time.</param>
internal sealed record AbilityQuestion(Place? Where,bool More)
{
    internal static AbilityQuestion? Read(string text,bool shown)
    {
        if(text.Length>120)return null;
        string q=WindowsSettings.Words(AssistantAddress.Body(text));
        q=Regex.Replace(q,"^(?:(?:so|well|ok|okay|hey|hi|um+|uh+|please|orbit|god ?view|and|now) )+","");
        q=Regex.Replace(q,"^(?:can|could|would|will) you (?:please )?(?=tell me|show me|give me|list)","");
        q=Regex.Replace(q,"^(?:tell|show) me (?=what |which |how )","");
        q=Regex.Replace(q,"(?: (?:please|for me|exactly|really|actually|right now|today|orbit|god ?view|thanks|thank you))+$","");
        if(shown && Regex.IsMatch(q,"^(?:what else|anything else|(?:show|tell|give) me (?:some )?more(?: examples)?|more(?: examples| ideas)?)$"))return new(null,true);
        if(q is "help" or "show commands" or "show me commands" or "show me your commands" or "show me the commands" or "list commands" or "list your commands" or "voice commands" or "commands")return new(null,false);
        var m=Regex.Match(q,"^(?:what (?<else>else )?(?:things |kinds? of things |stuff )?(?:can|could) (?:you|i|we|god ?view) (?:actually |really )?(?:do|say|ask|ask you|say to you|tell you|tell you to do|ask you to do|use you for)|what (?<else>else )?(?:are you able to|do you know how to) do|what (?<else>else )?(?:commands|words) (?:can i (?:say|use)|do you (?:know|have|understand))|(?:give|show) me (?:some )?(?<else>more |other )?(?:examples|ideas)(?: of what (?:you can do|i can (?:say|ask)))?|what (?:do you|does god ?view) (?:actually |really )?do|what (?:are you|you are|you ?re|is god ?view) good (?:for|at)|what (?:are you|is god ?view) for|what are your (?:main |best )?(?:functions|features|abilities|skills)|(?:what|which) (?:functions|features|abilities|skills) do you have|what you (?:can )?(?:actually |really )?do|what i can (?:say|ask)|how do i use (?:you|this|orbit|god ?view))(?: (?:here|(?:in|on|with|for|inside) (?<place>[a-z ]+)))?$");
        if(!m.Success)return null;
        Place? where=null;
        if(m.Groups["place"].Success){
            string name=Regex.Replace(m.Groups["place"].Value,"^(?:the|my|a|an|this|google|microsoft) ","");
            where=name switch{
                "app" or "window" or "page" or "place" or "this" or "it"=>null,
                "youtube" or "you tube" or "videos"=>Place.YouTube,
                "chrome" or "edge" or "firefox" or "brave" or "browser" or "web" or "internet" or "website" or "websites" or "web page"=>Place.Browser,
                "files" or "folders" or "file explorer" or "explorer" or "folder"=>Place.Files,
                "word" or "notepad" or "document" or "documents" or "text" or "text box"=>Place.Text,
                "pc" or "computer" or "windows" or "laptop" or "desktop"=>Place.Anywhere,
                _=>(Place)(-1)};
            // "What can you do in Paris?" is a different question.
            if(where==(Place)(-1))return null;
        }
        return new(where,m.Groups["else"].Success);
    }
    internal static Place From(string process,bool browser,bool video)=>
        video?Place.YouTube:browser?Place.Browser:process.ToLowerInvariant() switch{
            "explorer"=>Place.Files,
            "winword" or "notepad" or "wordpad" or "notepad++" or "onenote" or "soffice.bin" or "code" or "obsidian"=>Place.Text,
            _=>Place.Anywhere};
}
