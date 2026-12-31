using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Where several windows go, said in one sentence: "Chrome left, Discord right", "Word on the left screen and everything
/// else on the right one", "Discord next to Chrome". Also "put everything back" and layouts with a name. Words only.
/// </summary>
internal sealed record Arrangement(Arrangement.Do Kind,Arrangement.Place[] Places,string Name="",bool Sure=true)
{
    internal enum Do{Put,Back,Save,Use,List,Delete}
    /// <param name="App">"" is the window in front, "*" every other one.</param>
    /// <param name="At">A part of the screen, or "" for a window that only changes the screen.</param>
    /// <param name="Screen">The screen as it was said, or "".</param>
    internal sealed record Place(string App,string At,string Screen="");
    internal const int Most=4;

    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Panel="(?:screen|monitor|display)";
    const string Side="(?:left|right|middle|center|centre|main|primary|other|second|secondary|first|third|fourth|laptop|top|upper|bottom|lower|vertical|portrait|external)";
    const string Which="(?:(?:the |my )?"+Side+"(?:most)?(?: hand)? "+Panel+"|"+Panel+" (?:number )?(?:one|two|three|four|[1-4])|(?:the |my )?"+Panel+" (?:on|to) (?:the |my )?(?:left|right))";
    const string Spot="(?:(?:top|upper|bottom|lower) )?(?:left|right)|top|bottom|upper|lower|middle|center|centre";
    const string Part="(?: hand)?(?: (?:two thirds|third|half|side|corner|quarter|part))?";
    // "On the left screen" is a screen, "on the left" a half. "On the left of my right screen" is both.
    const string Where_="(?:(?:(?:over )?(?:to|on|in|at|onto) )?(?<s>"+Which+")|(?:(?:over )?(?:to|on|in|at|onto) )?(?:the |my )?(?<at>(?:"+Spot+")"+Part+")(?: of (?:the |my )?"+Panel+"(?! (?:on|to|one|two|three|four|[1-4])\\b)| (?:of|on) (?<s>"+Which+"))?)";
    // The words of a place never belong to a name, or "Chrome on the left Discord on the right" could be one window.
    const string Word_="(?!(?:left|right|top|bottom|middle|center|centre|upper|lower|on|to|in|at|onto|of|and|then|with|half|side|corner|screen|monitor|display|main|goes|go|takes?|gets?|sits?|belongs|should|while|the)\\b)[a-z0-9+]+";
    const string Any_="(?:the )?"+Word_+"(?: "+Word_+"){0,3}",Name_="(?<a>"+Any_+")";
    const string Verb="(?:(?:put|place|snap|show|arrange|move|dock|have|set|get|keep|i want|send|tile|open|give|stick|make) )?";
    static readonly Regex One=new("\\G(?:(?:and|then|with|plus|and then) )?(?:(?:put|move|place|snap|send|give|stick|make) )?"+Name_+"(?: and (?<b>"+Any_+"))? (?:(?:should )?(?:goes|go|takes?|gets?|sits?|belongs) )?"+Where_+"(?: |$)",Loose);
    static readonly Regex Start=new("^"+Verb+"(?=.)",Loose);
    static readonly Regex Beside=new("^(?:put|place|snap|show|move|dock|have|get|i want) "+Name_+" (?:right )?(?:(?<n>next to|beside|alongside)|(?:to|on) the (?<x>left|right)(?: side)? of) (?<b>"+Any_+")$",Loose);
    static readonly Regex Both=new("^(?:(?:put|place|snap|show|arrange|have|get|set|tile|open|i want|stick) )?(?:"+Name_+" and (?<b>"+Any_+") (?:side by side|next to each other|beside each other)|split (?:the |my )?"+Panel+" (?:between|with|for) "+Name_+" and (?<b>"+Any_+"))$",Loose);
    static readonly Regex Twice=new("^(?:put|place|snap|show|arrange|have|get|tile) (?:both(?: of)?|(?:the |my )?two|my)(?: my| the)? (?<a>"+Word_+"(?: "+Word_+"){0,2}?) windows (?:side by side|next to each other|beside each other)$",Loose);
    // A window that is meant can't be one of these. In a document or a drawing the same sentences are about what is in it.
    static readonly Regex NoWindow=new("\\b(?:them|these|those|all|half|words?|titles?|charts?|cursor|mouse|pointer|buttons?|headings?|tables?|menus?|you|your|yourself|captions?|subtitles|sound|volume|brightness|links?|answers?|pictures?|images?|photos?|text|logo|columns?|rows?|cells?|lines?|pages?|each|files?|folders?|tabs?|icons?|go|turn|click|press|scroll|look|drive|walk|hands?|eyes?|foot|taskbar|dont|not|never|how|why|when|if|what|whats|who|i|he|she|we|they|is|are|was|were)\\b|^(?:(?:the|my|some) )?music$|^(?:write|type|say|tell|draw|add|insert|make|play|search|find|call|email|read|print|delete|remove|close) .",Loose);
    static readonly Regex Front=new("^(?:it|this|that|this one|(?:the|this|that|my|current|active) (?:(?:current|active|open) )?(?:window|app|application|program)|(?:this|that|(?:the|my) (?:current|active)) browser)$",Loose);
    static readonly Regex Rest=new("^(?:(?:everything|all) else|the rest|the others?(?: windows)?|(?:all )?the other (?:windows|apps|programs|ones)|every other window|all other windows)$",Loose);

    static string Ask(string text)
    {
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:(?:can|could|would|will) (?:you|we)|go ahead and|ok|okay|now|so|hey|orbit|godview|i want you to|id like you to|quickly|just) (?:please |just )?)+","",Loose);
        return Regex.Replace(q,"(?: (?:right now|if you can|real quick|quickly|at once|instead))+$","",Loose);
    }
    internal static Arrangement? Read(string text)
    {
        if(text.Length>200 || text.IndexOfAny(['"','“','”','\n','\r','?'])>=0 && !Regex.IsMatch(text,"^[^\"“”\n\r]*\\blayouts\\?$|^(?:what|which) [^\"“”\n\r?]*\\b(?:layouts|arrangements)\\b[^\"“”\n\r?]*\\?$|^(?:can|could|would|will) you [^\"“”\n\r?]*\\?$",Loose))return null;
        string q=Ask(text);
        return Returned(q)??Named(q)??Put(q);
    }
    static Arrangement? Put(string q)
    {
        if(Beside.Match(q) is {Success:true} near){
            if(App(near.Groups["a"].Value) is not {} mover || App(near.Groups["b"].Value) is not {} stays || mover==stays || mover=="*" || stays=="*")return null;
            bool left=near.Groups["x"].Value.Equals("left",StringComparison.OrdinalIgnoreCase);
            // The one that is named last stays on its own screen, so it comes first.
            return new(Do.Put,[new(stays,left?"right":"left"),new(mover,left?"left":"right")]);
        }
        if(Both.Match(q) is {Success:true} pair){
            if(App(pair.Groups["a"].Value) is not {} one || App(pair.Groups["b"].Value) is not {} two || one==two || one=="*" || two=="*")return null;
            return new(Do.Put,[new(one,"left"),new(two,"right")]);
        }
        if(Twice.Match(q) is {Success:true} twins && App(twins.Groups["a"].Value) is {Length:>1} twin)return new(Do.Put,[new(twin,"left"),new(twin,"right")]);
        var places=new List<Place>();
        int at=Start.Match(q).Length;
        while(at<q.Length){
            var m=One.Match(q,at);
            if(!m.Success || places.Count==Most || App(m.Groups["a"].Value) is not {} app)return null;
            string spot=Tidy(m.Groups["at"].Value),screen=Regex.Replace(m.Groups["s"].Value,"^(?:the|my) ","",Loose);
            // Everything else can share a screen, never a half of one.
            if(app=="*" && (screen=="" || spot!=""))return null;
            places.Add(new(app,spot,screen));at=m.Index+m.Length;
            if(!m.Groups["b"].Success)continue;
            // "Chrome and Discord on the right monitor" share a screen, never a half. Alone, that sentence has its own way.
            if(spot!="" || screen=="" || app=="*" || places.Count==Most || at>=q.Length && places.Count==1 || App(m.Groups["b"].Value) is not {} mate || mate=="*")return null;
            places.Add(new(mate,spot,screen));
        }
        // "Chrome on the left and Discord on the right of my main monitor": the screen counts for both.
        if(places.Count>1 && places[^1] is {At:not "",Screen:not ""} end && places.SkipLast(1).All(p=>p.At!="" && p.Screen==""))
            for(int i=0;i<places.Count-1;i++)places[i]=places[i] with{Screen=end.Screen};
        if(places.Count<2 || places.Count(p=>p.App=="*")>1)return null;
        // Two windows at one spot would hide each other. The words were heard or meant differently.
        if(places.Where(p=>p.At!="").GroupBy(p=>(p.At,p.Screen)).Any(g=>g.Count()>1))return null;
        // "Left, middle, right" are thirds. Beside a middle one, a half would lie under it.
        foreach(var shared in places.GroupBy(p=>p.Screen).ToArray())
            if(shared.Any(p=>p.At=="middle") && shared.Any(p=>p.At is "left" or "right"))
                foreach(var p in shared.Where(p=>p.At is "left" or "right" or "middle"))places[places.IndexOf(p)]=p with{At=p.At+" third"};
        // Beside two thirds, only a third is left.
        foreach(var wide in places.Where(p=>p.At.EndsWith("two thirds",StringComparison.Ordinal)).ToArray()){
            string other=wide.At.StartsWith("left",StringComparison.Ordinal)?"right":"left";
            int i=places.FindIndex(p=>p.At==other && p.Screen==wide.Screen);if(i>=0)places[i]=places[i] with{At=other+" third"};
        }
        return new(Do.Put,[..places]);
    }
    static string? App(string said)
    {
        said=said.Trim();
        if(Regex.IsMatch(said,"^(?:my|make|the|a|an|one|some|any|have|put|keep)$",Loose))return null;
        if(Front.IsMatch(said))return "";
        if(Rest.IsMatch(said))return "*";
        if(NoWindow.IsMatch(said) && !Regex.IsMatch(said,"^(?:microsoft )?word$",Loose))return null;
        return Regex.Replace(Regex.Replace(said,"^(?:the|my|one|a) ","",Loose),"(?: (?:window|app|application|program))$","",Loose).ToLowerInvariant();
    }
    static string Tidy(string at)
    {
        at=Regex.Replace(at.ToLowerInvariant(),"\\b(?:hand|half|side|corner|quarter|part)\\b","");
        return Regex.Replace(Regex.Replace(at,"\\s+"," ").Trim().Replace("upper","top").Replace("lower","bottom"),"cent(?:er|re)","middle");
    }

    static readonly Regex Everything=new("^(?:(?:put|bring|get|move|set|change|turn|take|send|return|restore) (?:everything|it all|all(?: of)?(?: (?:the|my|of my))?(?: open)? windows|(?:the|my) windows|them all|all of them)(?: back| (?=(?:to )?where |(?:to )?how |to the way ))(?<sure> ?(?:(?:to )?(?:where|how) (?:it|they|everything) (?:was|were|belongs?)(?: before)?|(?:to )?the way (?:it|they|everything) (?:was|were)(?: before)?|(?:like|as) (?:it|they) (?:was|were)(?: before)?|(?:in|to) (?:its|their|the) (?:old )?(?:places?|spots?|positions?)|like before))?|undo (?:the |that |this |my )?(?:last )?(?<sure>(?:window )?(?:arrangement|layout(?: change)?)|window (?:move|change)s?)|(?:restore|bring back|go back to) (?:the |my )?(?:old|last|previous|earlier) (?<sure>(?:window )?(?:layout|arrangement|positions))|(?:restore|reset) (?:the |my )?(?<sure>window positions))$",Loose);
    static Arrangement? Returned(string q)=>Everything.Match(q) is {Success:true} m?new(Do.Back,[],Sure:m.Groups["sure"].Success):null;

    const string Kept="(?:(?:window|windows|screen|desktop|monitor) )?(?:layout|arrangement)";
    const string Own="(?:the |my |a |this )?(?<n>[a-z0-9][a-z0-9 ]{0,28}?)";
    static readonly Regex SaveAs=new("^(?:save|remember|store|keep|record) (?:(?:this|the|my|these|current|the current|my current) )?(?:"+Kept+"|(?:window |windows )positions|where (?:my|the|all my|all the) windows are)(?: here)? (?:as|called|named|under the name|under|with the name|and call it) "+Own+"(?: layout)?$|^(?:save|remember|store|keep) (?:this|it all|everything|how this looks|my windows|the windows) as "+Own+" "+Kept+"$|^(?:call|name) (?:this|the|my) "+Kept+" "+Own+"$",Loose);
    static readonly Regex SaveBare=new("^(?:save|remember|store) (?:this|my|my current|the current|these) (?:"+Kept+"|window positions)$",Loose);
    static readonly Regex UseIt=new("^(?:(?:open|load|use|apply|start|show|set|set up|bring up|bring back|switch(?: me| (?:my |the )?windows| everything)? to|change to|go to|go back to|restore|put on|give me|i want|arrange my windows (?:for|in|like)|put (?:everything|my windows) in) )?"+Own+" "+Kept+"(?: back)?$|^(?:open|load|use|apply|set up|switch to|restore) (?:the |my )?"+Kept+" (?:called |named )?(?<n>[a-z0-9][a-z0-9 ]{0,28}?)$",Loose);
    static readonly Regex Shows=new("^(?:(?:what|which) (?:"+Kept+"s) (?:do i have|have i saved|are (?:there|saved)|did i save|do you (?:have|know|remember))|(?:show|list|tell me|name)(?: me)?(?: all)? (?:the |my )(?:saved )?(?:"+Kept+"s))$",Loose);
    static readonly Regex Drop=new("^(?:delete|remove|forget|erase|get rid of) "+Own+" "+Kept+"$|^(?:delete|remove|forget|erase) (?:the |my )?"+Kept+" (?:called |named )?(?<n>[a-z0-9][a-z0-9 ]{0,28}?)$",Loose);
    // These layouts belong to a page, a keyboard or a program.
    static readonly Regex Foreign=new("^(?:(?:new|page|print|keyboard|slide|grid|web|email|mail|reading|site|default|different|other|another|list|card|room|house|old|last|previous|this|that|the|my|it|a|text|table|board|tablet|mobile|single|two column|column|normal|full|compact|saved)\\b ?)+$",Loose);
    // Nobody calls a layout this: the sentence is about something else.
    static readonly Regex NoName=new("\\b(?:the|a|an|this|that|these|my|is|are|was|what|whats|which|how|why|who|when|change|undo|redo|save|fix|edit|make|create|design|draw|add|insert|move|write|type|say|explain|describe|find|search|good|better|best|nice|file|page|slide|document|keyboard|i|you|it|not|dont)\\b",Loose);
    static Arrangement? Named(string q)
    {
        static bool Unfit(string name)=>Foreign.IsMatch(name) || NoName.IsMatch(name);
        static string Own_(Match m)=>m.Groups["n"].Value.Trim().ToLowerInvariant();
        if(SaveAs.Match(q) is {Success:true} save)return Unfit(Own_(save)) || NoWindow.IsMatch(Own_(save))?null:new(Do.Save,[],Own_(save));
        if(SaveBare.IsMatch(q))return new(Do.Save,[]);
        if(Shows.IsMatch(q))return new(Do.List,[]);
        if(Drop.Match(q) is {Success:true} drop)return Unfit(Own_(drop))?null:new(Do.Delete,[],Own_(drop));
        if(UseIt.Match(q) is {Success:true} use)return Unfit(Own_(use))?null:new(Do.Use,[],Own_(use));
        return null;
    }

    /// <summary>A half, a third, a quarter or the middle of the space that the taskbar leaves free.</summary>
    internal static Rectangle Area(Rectangle work,string at)
    {
        int third=work.Width/3,w=work.Width/2,h=work.Height/2;
        return at switch{
            "left third"=>new(work.X,work.Y,third,work.Height),"middle third"=>new(work.X+third,work.Y,work.Width-2*third,work.Height),"right third"=>new(work.Right-third,work.Y,third,work.Height),
            "left two thirds"=>new(work.X,work.Y,work.Width-third,work.Height),"right two thirds"=>new(work.X+third,work.Y,work.Width-third,work.Height),
            "middle"=>new(work.X+work.Width/6,work.Y+work.Height/12,work.Width*2/3,work.Height*5/6),
            // On an upright screen the halves stay left and right, as they were said.
            _=>new(at.Contains("right")?work.Right-w:work.X,at.StartsWith("bottom",StringComparison.Ordinal)?work.Bottom-h:work.Y,
                at.Contains("left") || at.Contains("right")?w:work.Width,at.StartsWith("top",StringComparison.Ordinal) || at.StartsWith("bottom",StringComparison.Ordinal)?h:work.Height)};
    }
    internal static bool Knows(string at)=>at is "left" or "right" or "top" or "bottom" or "middle" or "top left" or "top right" or "bottom left" or "bottom right" or
        "left third" or "middle third" or "right third" or "left two thirds" or "right two thirds";
}

/// <summary>One window of a layout: which program, and which part of which screen. Never a title, a page or a file.</summary>
/// <param name="X">All four are parts of the free space of that screen.</param>
internal sealed record LayoutSpot(string Program,string Class,string App,int Screen,int Screens,Rectangle Panel,double X,double Y,double W,double H,bool Max)
{
    internal static LayoutSpot Of(string program,string type,string app,Rectangle window,bool max,Rectangle work,Rectangle panel,Rectangle[] panels)=>
        new(program,type,app,Row(panels).IndexOf(panel),panels.Length,panel,(window.X-work.X)/(double)work.Width,(window.Y-work.Y)/(double)work.Height,window.Width/(double)work.Width,window.Height/(double)work.Height,max);
    static List<Rectangle> Row(Rectangle[] all)=>[..all.OrderBy(b=>b.X).ThenBy(b=>b.Y)];
    /// <summary>The same screen as before. After a change of the screens, the one at the same place in the row, if there are still as many.</summary>
    internal Rectangle? On(Rectangle[] panels)=>panels.Contains(Panel)?Panel:panels.Length==Screens && Screen>=0 && Screen<panels.Length?Row(panels)[Screen]:null;
    internal Rectangle In(Rectangle work)
    {
        int w=Math.Clamp((int)Math.Round(W*work.Width),120,work.Width+40),h=Math.Clamp((int)Math.Round(H*work.Height),80,work.Height+40);
        // Some of the title bar always stays where it can be reached.
        return new(Math.Clamp(work.X+(int)Math.Round(X*work.Width),work.X-w+120,work.Right-120),Math.Clamp(work.Y+(int)Math.Round(Y*work.Height),work.Y-20,work.Bottom-60),w,h);
    }
    internal bool Valid=>Program is {Length:>0 and <=80} && Class is {Length:<=200} && App is {Length:>0 and <=80} && double.IsFinite(X+Y+W+H) && W is >0 and <10 && H is >0 and <10 && Math.Abs(X)<10 && Math.Abs(Y)<10;
}

/// <summary>Layouts with a name. Encrypted, on this PC, and only while the person has switched them on.</summary>
internal sealed class LayoutStore(string path,Func<byte[],byte[]> protect,Func<byte[],byte[]> unprotect)
{
    internal const int Most=20,Windows=40;
    internal sealed record Layout(string Name,LayoutSpot[] Spots);
    sealed record Saved(int Version,Layout[] Layouts);
    readonly object gate=new();
    static bool Same(string a,string b)=>Regex.Replace(a.ToLowerInvariant(),"[^\\p{L}\\p{N}]","")==Regex.Replace(b.ToLowerInvariant(),"[^\\p{L}\\p{N}]","");
    internal Layout[] All()
    {
        lock(gate){
            if(!File.Exists(path))return [];
            if(new FileInfo(path).Length>512*1024)throw new InvalidDataException("The layouts are too large.");
            Saved? saved;
            try{saved=JsonSerializer.Deserialize<Saved>(unprotect(File.ReadAllBytes(path)));}catch(JsonException e){throw new InvalidDataException("The layouts are not readable.",e);}
            if(saved?.Version!=1 || saved.Layouts==null || saved.Layouts.Length>Most || saved.Layouts.Any(l=>l?.Name is not {Length:>0 and <=40} || l.Spots is not {Length:>0 and <=Windows} || l.Spots.Any(s=>s is not {Valid:true})))
                throw new InvalidDataException("The layouts are not readable.");
            return saved.Layouts;
        }
    }
    internal Layout? Find(string name)=>All().FirstOrDefault(l=>Same(l.Name,name));
    /// <summary>False when there is no room for another one. A file that can't be read is never written over.</summary>
    internal bool Keep(Layout one)
    {
        lock(gate){
            var all=All().Where(l=>!Same(l.Name,one.Name)).Append(one).ToArray();
            if(all.Length>Most)return false;
            Write(all);return true;
        }
    }
    internal bool Drop(string name)
    {
        lock(gate){
            var all=All();var left=all.Where(l=>!Same(l.Name,name)).ToArray();
            if(left.Length==all.Length)return false;
            if(left.Length==0)File.Delete(path);else Write(left);
            return true;
        }
    }
    void Write(Layout[] all)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+".tmp";
        try{
            // On the disk before it takes the place of the old one, or a power cut could leave an empty file.
            using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){file.Write(protect(JsonSerializer.SerializeToUtf8Bytes(new Saved(1,all))));file.Flush(true);}
            File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
