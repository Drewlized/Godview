using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>The last hour of the same talk. "It", "again" and "undo" still mean the last two minutes only.
/// Something older counts only when the words name it: an app, what was searched, "the notes", "the volume".</summary>
internal sealed partial class Conversation
{
    internal const int Keeps=3_600_000;
    readonly List<Step> past=[];  // Last one first.
    readonly List<Thing> kept=[]; // Last one first.
    bool wishes;                  // "I want to go back to Miami" is not about a search.
    Step? told;                   // The level the last answer was about, for "set it back to that".

    void Keep(Step step)
    {
        if(step.Brief)return;
        past.Insert(0,step);if(past.Count>60)past.RemoveAt(60);
        if(step.Thing is not {} t)return;
        kept.RemoveAll(x=>ReferenceEquals(x,t) || t.Window!=0 && x.Window==t.Window || t.Window==0 && x.Window==0 && Same(x.Name,t.Name));
        if(!(step.Kind=="close" && step.Done))kept.Insert(0,t);
        if(kept.Count>16)kept.RemoveAt(16);
    }
    void FadeEarlier(long now)
    {
        past.RemoveAll(x=>now-x.Time is <0 or >=Keeps);
        kept.RemoveAll(x=>now-x.Time is <0 or >=Keeps);
        if(told!=null && now-told.Time is <0 or >=Lasts)told=null;
    }

    static string? Noun(string x)=>
        Is(x,"(?:notes?|lists?|shopping list|to do list|note ?pad)")?"Notepad":
        Is(x,"(?:letter|document|doc|essay|paper|report|homework)")?"Word":
        Is(x,"(?:spread ?sheet|sheet|table|budget)")?"Excel":
        Is(x,"(?:presentation|slides?|slide ?show)")?"PowerPoint":
        Is(x,"(?:music|songs?|playlist)")?"Spotify":null;
    static string Bare(string x)=>Regex.Replace(Regex.Replace(x,"^(?:the|my|that|this) ",""),"(?: that)? (?:i|we) (?:made|wrote|opened|had|had open|was writing|were looking at|was looking at|looked at)$","");
    // An app by its name, or by what it holds when that app was used in the last hour.
    string? AppFor(string x,Pc pc)
    {
        x=Bare(x);
        if(pc.App(x) is {} app)return app;
        return Noun(x) is {} n && past.Any(p=>p.Thing!=null && Same(p.Thing.Name,n))?pc.App(n):null;
    }
    Desktop.WindowFact? Alive(string app,Pc pc)=>
        kept.Where(t=>Same(t.Name,app) && t.Window!=0).Select(t=>pc.Read(t.Window) is {} f && t.Is(f)?f:null).FirstOrDefault(f=>f!=null)??pc.Find(app);
    Follow Front(string app,Pc pc)=>Alive(app,pc) is {} f?Change(f.Min?"restore":"show",f,pc):new("open "+app);

    static string Stem(string w)=>w.Length>3 && w.EndsWith('s')?w[..^1]:w;
    static readonly HashSet<string> empty=[.."the that this one ones a an my for of to in on and page pages search searches result results thing site website i we was were looking at looked searched about".Split(' ')];
    // The earlier search that holds every word that says something. "The search" by itself is the last one.
    Step? Found(string x)
    {
        var all=past.Where(p=>p.Done && p.Kind is "search" or "find" && p.Term!="");
        var said=x.Split(' ').Where(w=>!empty.Contains(w) && w is not ("that" or "those" or "these")).Select(Stem).ToArray();
        if(said.Length==0)return Regex.IsMatch(x,@"\b(?:search|results?)\b")?all.FirstOrDefault():null;
        return all.FirstOrDefault(p=>{var term=Words(p.Term).Split(' ').Select(Stem).ToArray();return said.All(w=>term.Contains(w));});
    }
    // A search on the page itself stays on that page. Google would leave it.
    static Follow Redo(Step p,Pc pc)=>p is {Kind:"find",Where:"",Thing.Site:"page"} && pc.Front is {Browser:true}?new("search this site for "+p.Term):Redo(p);
    static Follow Redo(Step p,string? where=null)=>new(Search(where??(p.Where==""?"Google":p.Where),p.Term));
    // One short question, because the words alone could also be talk in the room.
    const string Size="(?:too |so |very |that |this )?(?:big|small|large|little|loud|quiet|high|low|fast|slow|much|many|far|near|long|short|bright|dark|hot|cold|warm|soon|late|early|hard|easy|bad|good)(?:er)?";
    // "No, not that big" is about a size, not a search for "big".
    static Follow? MaySearch(string where,string term)=>PrivateText.Private(term) || Is(Words(term),Size)?null:new("search",Reply:"Search "+(where==""?"Google":where)+" for “"+term+"”?",Find:(where==""?"Google":where,term));
    // "Flights to Miami" and then "hotels": hotels in Miami. Then "for Orlando": hotels in Orlando.
    static string Joined(string term,string x,bool place)
    {
        var m=Regex.Match(term,@"^(?!(?:how|what|when|why|where|who|is|are|can)\b)(?<head>.+?) (?<by>to|in|near|from) (?<at>[\w ]+)$",RegexOptions.IgnoreCase);
        return !m.Success?x:place?m.Groups["head"].Value+" "+m.Groups["by"].Value+" "+x:x+" in "+m.Groups["at"].Value;
    }

    // "Dogs - YouTube - Google Chrome" is YouTube. "How to quit YouTube - Reddit" is not, and the browser's own name is not Google.
    static bool Shows(string title,string site)=>Regex.Split(title,@"\s+[-|\u2013\u2014\u2022]\s+").Any(x=>Regex.IsMatch(x.Trim(),@"^(?:\(\d+\+?\) )?"+Regex.Escape(site)+@"(?:\.\w{2,3}\b.*| search| and \d+ more pages?)?$",RegexOptions.IgnoreCase));

    // Clear by itself, whatever happened last.
    Follow? Clear(string q,string s,Step? last,Pc pc,bool only)
    {
        Match m;
        if(Is(s,"what (?:was|were) (?:i|we) (?:searching(?: for)?|looking (?:for|up|at)|googling)(?: before| earlier| again| last)?|what did (?:i|we) (?:search(?: for)?|google|look up|look for)(?: before| earlier| again| last)?|what was (?:my|the|our) last search|what (?:was|is|s) the last thing (?:i|we) (?:searched|googled|looked up|looked for)(?: for)?"))
{
            if(past.FirstOrDefault(p=>p.Kind is "search" or "find" && p.Term!="") is not {} searched)return null;
            if(!only)told=searched with{Time=pc.Now};
            return new(s,Reply:Tell(searched));
        }
        if((m=Regex.Match(s,"^what (?:did|have) (?:i|we|you) (?:set|put|turn|turned|change|changed) the (?<x>volume|sound|brightness|screen) (?:to|at)(?: before| earlier| again)?$")).Success){
            string kind=m.Groups["x"].Value is "volume" or "sound"?"volume":"brightness";
            if(past.FirstOrDefault(p=>p.Kind==kind && p.Level!=null) is not {} set)return null;
            if(!only)told=set with{Time=pc.Now};
            return new(s,Reply:Tell(set));
        }
        if(((m=Regex.Match(s,"^where (?:is|s|are|re|did|has|have) (?!(?:i|you|we) )(?<x>.+?)(?: go| gone| now)?$")).Success || (m=Regex.Match(s,"^where did (?:i|you|we) (?:put|leave|move) (?<x>.+)$")).Success || (m=Regex.Match(s,"^(?:what|which) (?:screen|monitor|display) (?:is|s|are) (?<x>.+?) on(?: now)?$")).Success) && !Is(m.Groups["x"].Value,"it|that|this|everything")){
            if(AppFor(m.Groups["x"].Value,pc) is not {} app || Alive(app,pc) is not {} f)return null;
            // Now "it" is that window.
            if(!only){var t=Known(f,app);t.Time=pc.Now;things.Remove(t);things.Insert(0,t);frontBefore=frontAfter=0;}
            return new(s,Reply:f.App+(f.Min?" is minimized.":" is on screen "+f.Screen+"."));
        }
        if((m=Regex.Match(s,@"^(?:the )?(?<x>volume|sound|brightness) (?:back )?(?:to|at) (?<n>\d{1,3}|[a-z]+(?: [a-z]+)?)(?: percent)?$")).Success && Number(m.Groups["n"].Value) is int level)
            return new("set the "+(m.Groups["x"].Value=="brightness"?"brightness":"volume")+" to "+level);
        // "Too small, zoom in": the reason and then the request.
        if((m=Regex.Match(q.Trim(),@"^(?:it[’']?s |that[’']?s |this is )?(?:way |a (?:bit|little) |much )?too (?:small|big|large|tiny|huge|loud|quiet|bright|dark|dim|high|low|far|wide|narrow)[,.] ?(?<rest>(?:zoom|make|turn|scroll|set|put|move|go|open|mute) .+)$",RegexOptions.IgnoreCase)).Success)return new(m.Groups["rest"].Value);
        // The window, also in a browser. "Make it bigger" there is the page.
        if((m=Regex.Match(s,"^(?:make|get) (?:the|this|that) (?:whole )?window"+Fine+" (?<to>bigger|larger|huge|full ?screen|smaller|normal(?: size)?)(?: again)?$")).Success && Subject(pc) is {} window)
            return Change(m.Groups["to"].Value is "smaller" or "normal" or "normal size"?"restore":"maximize",window.Now,pc);
        if((m=Regex.Match(s,"^(?:make|get) (?<x>.+?)"+Fine+" (?<to>bigger|larger|huge|full ?screen|smaller|normal(?: size)?)(?: again)?$")).Success && AppFor(m.Groups["x"].Value,pc) is {} sized && Alive(sized,pc) is {} big)
            return Change(m.Groups["to"].Value is "smaller" or "normal" or "normal size"?"restore":"maximize",big,pc);
        if((m=Regex.Match(s,"^(?:put|get|move) (?<x>.+?) (?:away|out of (?:the|my) way)$")).Success && !Is(m.Groups["x"].Value,It) && AppFor(m.Groups["x"].Value,pc) is {} off && Alive(off,pc) is {} aside)
            return Change("minimize",aside,pc);
        // "Move the notes to the other screen", "minimize my essay": the app that holds them.
        if((m=Regex.Match(s,"^(?<do>move|put|send|bring|throw|minimi[sz]e|maximi[sz]e|hide|close|restore) (?:the|my) (?<x>notes?|list|shopping list|letter|document|essay|paper|report|homework|spread ?sheet|sheet|table|budget|presentation|slides|music)(?<rest>(?: .+)?)$")).Success && pc.App(m.Groups["x"].Value)==null && AppFor(m.Groups["x"].Value,pc) is {} holder &&
            (m.Groups["rest"].Value=="" || Regex.IsMatch(m.Groups["rest"].Value,"(?:screen|monitor|display)")))
            return new((m.Groups["do"].Value=="hide"?"minimize":m.Groups["do"].Value is "bring" or "send" or "throw" or "put"?"move":m.Groups["do"].Value)+" "+holder+m.Groups["rest"].Value);
        if((m=Regex.Match(s,"^(?:turn|put|switch) on (?<x>.+)$")).Success && !Is(m.Groups["x"].Value,"wifi|bluetooth|(?:the )?(?:music|sound|volume)")){
            if(pc.Site(m.Groups["x"].Value) is {} channel)return new("go to "+channel);
            if(pc.App(m.Groups["x"].Value) is {} started)return new("open "+started);
        }
        // "The TV screen", "the big monitor": no such name in Windows. With two screens it is the other one. It was a YouTube search before.
        if((m=Regex.Match(s,"^(?:move|put|send|bring|throw) (?:it|that|this)(?: over)? (?:to|on|onto) (?:the |my |our )(?<at>(?:[a-z]+ ){0,2}(?:screen|monitor|display|tv|television))$")).Success && !pc.Screen(m.Groups["at"].Value) && Subject(pc) is {} sent)
            return pc.Screens==2?Change("move",sent.Now,pc,"other display"):new(s,Reply:pc.Screens<2?"There is only one screen.":"I see "+pc.Screens+" screens, with the numbers 1 to "+pc.Screens+".");
        // The page in front says its own name, so that tab is the one.
        if((m=Regex.Match(s,"^(?:close|shut|get rid of) (?:the |my )?(?<x>.+)$")).Success && SiteFor(m.Groups["x"].Value,pc) is {} site && pc.Front is {Browser:true} page &&
            (pc.App(site)==null || pc.Find(site)==null) && pc.Title?.Invoke(page.Handle) is {} title && Shows(title,site))return new("close it");
        // "Open Notepad too", "and open Notepad on this one": the app, wherever the last thing went.
        if((m=Regex.Match(s,"^(?:open|launch|start) (?<x>.+?)(?<here> (?:on this (?:one|screen|monitor)|(?:over )?here|next to (?:it|that|this)|beside (?:it|that|this)|on the side))?(?: (?:again|instead))?$")).Success && (m.Groups["here"].Success || Is(Words(q),".+ (?:too|also|as well|instead|again)")) && pc.App(Bare(m.Groups["x"].Value)) is {} another)
            return new("open "+another);
        if((m=Regex.Match(s,"^(?:open|go to) (?<x>.+) in (?:another|a new|a different|a separate|a second) tab$")).Success && pc.Site(m.Groups["x"].Value) is {} tab)return new("go to "+tab);
        if(Is(s,"(?:go |switch |back )*(?:to )?the other tab"))return new("switch to the other tab");
        if(Is(s,"turn (?:the |my )?(?:music|songs?|playlist) off(?: for a (?:second|minute|moment))?|turn off (?:the |my )?(?:music|songs?|playlist)"))return new("pause the music");
        if(Is(s,"(?:play|start|turn on) (?:the |my )?(?:music|songs?|playlist) again|turn (?:the |my )?music (?:back )?on"))return new("resume the music");
        if(s=="scroll")return new("scroll down");
        // "No, not ethanol, methanol" changes that one word of the search.
        return null;
    }
    // "Not ethanol, methanol" and "methanol, not ethanol". The comma tells it from other talk.
    Follow? Exchange(string q,Pc pc)
    {
        var m=Regex.Match(q.Trim(),@"^(?:(?:no|sorry|wait|i said|i meant|i mean)[,\s]+)*(?:not (?<a>[\w' ]{2,30}?)(?:,(?: but)?| but) (?:i (?:said|meant) )?(?<b>[\w' ]{2,30})|(?<b>[\w' ]{2,30}), not (?<a>[\w' ]{2,30}))[.!]?$",RegexOptions.IgnoreCase);
        if(m.Success && steps.FirstOrDefault() is {Kind:"site" or "open",Thing:{} wrong} && Same(wrong.Name,m.Groups["a"].Value) && Words(m.Groups["b"].Value) is var right)
            return pc.Site(right) is {} page?new("go to "+page):pc.App(right) is {} program?new("open "+program):null;
        if(!m.Success || steps.FirstOrDefault(p=>p.Kind is not ("scroll" or "zoom")) is not {Kind:"search" or "find"} last)return null;
        // "Open Word, not Excel" and "it's a tiger, not a lion" say more than the word to change.
        string said=Words(m.Groups["b"].Value);
        if(Regex.IsMatch(said,Verbs) || Regex.IsMatch(said,Tasks) || Regex.IsMatch(said,Talk))return null;
        string term=Regex.Replace(last.Term,@"\b"+Regex.Escape(m.Groups["a"].Value.Trim())+@"\b",_=>m.Groups["b"].Value.Trim(),RegexOptions.IgnoreCase);
        return term==last.Term?null:new(Search(last.Where,term));
    }
    // "Do it again for the next one", "and the last one": in the order in which they were opened.
    Follow? Next(string s,bool linked,Step? last,Pc pc)
    {
        var m=Regex.Match(s,"^(?<do>(?:(?:do |now )?(?:the )?same(?: thing)?|do (?:it|that|this)|again)(?: again)?(?: (?:with|for|to|on))? )?(?:the )?(?<w>next|last)(?: (?:one|app|window))?$");
        if(!m.Success || !linked && !m.Groups["do"].Success || last is not {Thing:{} at,Kind:"maximize" or "minimize" or "restore" or "show" or "move" or "close"})return null;
        var row=past.Where(p=>p.Kind=="open" && p.Thing!=null).Reverse().Select(p=>p.Thing!.Name).Distinct().ToList();
        int i=row.FindIndex(x=>Same(x,at.Name));
        if(i<0 || row.Count<2)return null;
        string to=m.Groups["w"].Value=="last"?row[^1]:i+1<row.Count?row[i+1]:"";
        if(to=="" || Same(to,at.Name))return new(s,Reply:"That was the last one.");
        return Named(last.Kind,to,pc,last.Kind=="move"?"display "+last.To:null);
    }
    // When the last two minutes don't say it.
    // Runs first: after a search, "google that" would otherwise mean the older words.
    Follow? OfQuestion(string s,Pc pc)
    {
        Match m;
        // "Google that" right after a question is about the question.
        // The words of a private question are never kept, and a search for "that" helps nobody.
        if(aside && question==Kept && pc.Now-questionTime<Lasts && Is(s,"(?:search(?: for)?|google|look up) (?:that|it|this)|look (?:that|it|this) up"))
            return new(s,Reply:"That sounded private, so I didn’t keep the words. Say what to look up.");
        if(aside && question is not ("" or Kept) && pc.Now-questionTime<Lasts && (m=Regex.Match(s,"^(?:(?:search(?: for)?|google|look up) (?:that|it|this)|look (?:that|it|this) up)(?: (?:on|in) (?<x>.+))?$")).Success)
            return (m.Groups["x"].Success?Engine(pc.Site(m.Groups["x"].Value)):"Google") is {} place?new(Search(place,question)):null;
        return null;
    }
    Follow? Earlier(string s,bool linked,Step? last,Pc pc)
    {
        Match m;
        // Two screens: the other one is clear, also after a question about where it is.
        if((m=Regex.Match(s,"^(?:(?:move|put|send|bring|throw) (?<it>it|that|this)(?: over)? (?:to|on|onto) the other(?: one| side)?|(?:on |to )?(?:the )?other (?:screen|monitor|display))$")).Success && pc.Screens==2 && past.Count>0 && (m.Groups["it"].Success || steps.Count+things.Count==0) && Subject(pc) is {} mover)
            return Change("move",mover.Now,pc,"other display");
        // Levels.
        if(aside && pc.Now-questionTime<Lasts && Regex.Match(question,@"\b(?:volume|brightness)\b",RegexOptions.IgnoreCase) is {Success:true} level && (m=Regex.Match(s,@"^(?:set|put|turn|make) (?:it|that)(?: up| down)? (?:to )?(?<n>\d{1,3}|[a-z]+(?: [a-z]+)?)(?: percent)?$")).Success && Number(m.Groups["n"].Value) is int amount)
            return new("set the "+level.Value.ToLowerInvariant()+" to "+amount);
        if(Is(s,"(?:set|put|turn|change|make) (?:it|that|the (?:volume|brightness)) back to (?:that|what it was|how it was|where it was|before)|same as before|(?:back )?(?:to )?(?:how|what|where|the way) it was(?: before)?|like (?:it was )?before")){
            if(told?.Level!=null)return new("set the "+told.Kind+" to "+told.Level);
            string named=Regex.Match(s,"volume|brightness").Value;
            var set=past.FirstOrDefault(p=>p.Kind is "volume" or "brightness" && (named=="" || p.Kind==named));
            if(set==null || named=="" && last!=null && !ReferenceEquals(last,set))return null;
            int? was=set.From>0?set.From:past.SkipWhile(p=>!ReferenceEquals(p,set)).Skip(1).FirstOrDefault(p=>p.Kind==set.Kind)?.Level;
            return was is int back?new("set the "+set.Kind+" to "+back):null;
        }
        if((m=Regex.Match(s,"^turn it back (?<w>up|down)$")).Success)
            return past.FirstOrDefault(p=>p.Kind is "volume" or "brightness" or "mute") is {} turned?new("turn the "+(turned.Kind=="brightness"?"brightness":"volume")+" "+m.Groups["w"].Value):null;
        // Searches.
        if(told is {Term:not ""} asked && Is(s,"(?:pull|bring|open|show(?: me)?|look) (?:it|that)(?: back)?(?: up)?(?: again)?|(?:go )?back to (?:it|that)"))return Redo(asked);
        if(Is(s,"search (?:for )?(?:it|that|this|the same(?: thing)?)(?: again)?|search again|(?:do|repeat) (?:that|the|my last) search(?: again)?"))
            return past.FirstOrDefault(p=>p.Kind is "search" or "find" && p.Term!="") is {} same?Redo(same,pc):
                last==null && !Is(s,"search (?:for )?(?:this|it|that)")?new(s,Reply:"I don’t remember a search from the last hour."):null;
        if((m=Regex.Match(s,"^(?:(?:try|do|look|look for|search|search for|find|show me) )?(?:it |that |this |the same(?: thing)? )?(?:up )?on (?<x>.+)$")).Success && Engine(pc.Site(m.Groups["x"].Value)) is {} engine)
            return (last==null || last.Kind is "search" or "find" or "scroll" or "zoom") && past.FirstOrDefault(p=>p.Kind is "search" or "find" && p.Term!="") is {} there?Redo(there,engine):null;
        if((m=Regex.Match(s,"^(?:(?:i want|show me|give me|search(?: for)?|find|look up|google|open|(?:(?:go|take me) )?back to|go to) )?(?<x>.+?)(?: (?<again>again|from before|from earlier|i searched(?: for)?(?: before)?))?$")).Success && Found(m.Groups["x"].Value) is {} found &&
            !wishes &&
            (m.Groups["again"].Success || Regex.IsMatch(s,@"^(?:(?:go|take me) )?back to\b") || Regex.IsMatch(s,"^(?:go to|open|show me) the .+ one$")))return Redo(found);
        if(last!=null && Searched(pc) is {} on){
            if(Is(s,"near me|near(?:by| here)|around here|open now"))return new(Search(on.Where,on.Term+" "+s));
        }
        // "Now Word again".
        if(linked && (m=Regex.Match(s,"^(?<x>.+) again$")).Success && pc.App(m.Groups["x"].Value) is {} seen && past.Any(p=>p.Thing!=null && Same(p.Thing.Name,seen)))return Front(seen,pc);
        if((m=Regex.Match(s,"^(?:open|show me|show) (?:the|my) (?<x>\\w+)$")).Success && pc.App(m.Groups["x"].Value)==null && pc.Site(m.Groups["x"].Value)==null && SiteFor(m.Groups["x"].Value,pc) is {} used)return new("go to "+used);
        // Windows and apps.
        if((m=Regex.Match(s,"^(?:(?:(?:go|switch|jump|take me|get)(?: me)?(?: back)? to|back to|bring(?: me)? (?:up|back)|pull up|open up) (?<x>.+?)|(?:show|open|give|bring|get|put)(?: me)? (?<x>.+?) (?:again|back(?: up)?|up)|(?:open|show me|find) (?<x>(?:the|my) .+? (?:i|we) .+))(?: again)?$")).Success){
            string x=m.Groups["x"].Value;
            if(AppFor(x,pc) is {} app)return Front(app,pc);
            if(SiteFor(Bare(x),pc) is {} web && past.Any(p=>p.Kind=="site" && Same(p.Where,web)))return new("go to "+web);
        }
        if(Is(s,"(?:open |show me |go (?:back )?to |bring (?:up|back) )?the (?:one|window|app) (?:from )?(?:before|earlier)")){
            return Before(pc,pc.Front?.Handle??0) is {} f?Change(f.Min?"restore":"show",f,pc):null;
        }
        // "And back" after going to another window.
        if(s=="back" && joined!="" && last?.Kind is "show" or "open" or "restore")return Before(pc,pc.Front?.Handle??0) is {} prior?Change(prior.Min?"restore":"show",prior,pc):null;
        // The other of two screens. With three it would be a guess.
        if((m=Regex.Match(s,"^(?:bring|put|move|get|pull|send) (?:(?<it>it|that|that one)|(?<x>.+?))(?: back)?(?: over)? here$")).Success && pc.Screens==2 && (!pc.Answer || things.Count>0 || m.Groups["x"].Success)){
            var f=m.Groups["it"].Success?Subject(pc)?.Now:AppFor(m.Groups["x"].Value,pc) is {} moved?Alive(moved,pc):null;
            return f==null?null:Change("move",f,pc,"other display");
        }
        if(last?.Kind=="closetab" && Is(s,"(?:open|bring|get|put|reopen) (?:it|that|that one)(?: back)?(?: up)?(?: again)?") && !Is(s,"(?:open|bring|get|put) (?:it|that|that one)"))return new("reopen the closed tab");
        if(last?.Kind=="type" && Is(s,"(?:go to )?(?:a |the )?(?:new|next) line"))return new("press Enter");
        // In a browser "bigger" by itself is the page.
        if(s is "bigger" or "larger" or "smaller" && pc.Front is {Browser:true} && (last==null?!pc.Answer:last.Kind is "search" or "find" or "scroll" or "site" or "tab" or "newtab" or "back"))return new(s=="smaller"?"zoom out":"zoom in");
        // Nothing was done lately, so "it" is the window the person looks at. A floating answer comes first.
        if(steps.Count+things.Count==0 && past.Count>0 && !pc.Answer && pc.Front is {} front){
            if((m=Regex.Match(s,"^make (?:it|that|this)"+Fine+" (?<to>bigger|larger|full ?screen|smaller|normal(?: size)?)(?: again)?$")).Success){
                string to=m.Groups["to"].Value;bool big=to is "bigger" or "larger",wide=to.StartsWith("full");
                return front.Browser && !wide?big || to=="smaller"?new(big?"zoom in":"zoom out"):null:Change(big || wide?"maximize":"restore",front,pc);
            }
            if((m=Regex.Match(s,"^(?:move|put|send|bring|throw) (?:it|that|this)(?: back| over)? (?:to|on|onto) (?:the |my )?(?<at>.+)$")).Success && pc.Screen(m.Groups["at"].Value))return Change("move",front,pc,m.Groups["at"].Value);
            if(Is(s,"minimi[sz]e (?:it|that|this)"))return Change("minimize",front,pc);
        }
        if(Is(s,"(?:bring|get|put|open|show(?: me)?) (?:it|that|that one)(?: back(?: up)?| up again| again| up)|bring back (?:it|that)") && Subject(pc) is {Thing:not null,Now:{Min:true} hidden})return Change("restore",hidden,pc);
        // "Bring it back" long after: the window that was put away last, if it still is away.
        if(Is(s,"(?:bring|get|put|open|show(?: me)?) (?:it|that|that one)(?: back(?: up)?| up again| again)|bring back (?:it|that)") && past.FirstOrDefault(p=>p.Thing!=null) is {Kind:"minimize",Done:true} away && pc.Read(away.Thing!.Window) is {Min:true} low && away.Thing.Is(low))return Change("restore",low,pc);
        // The same for a move, also after typing or searching in between.
        if(Is(s,"(?:bring|get|put|move|send) (?:it|that|that one) back|bring back (?:it|that)") && past.FirstOrDefault(p=>p.Thing is {Site:null}) is {Kind:"move",Done:true} gone && gone.From>0 && gone.From<=pc.Screens && pc.Read(gone.Thing!.Window) is {} was2 && gone.Thing.Is(was2))
            return Change("move",was2,pc,"display "+gone.From);
        return null;
    }
    // "And close Spotify" is "close Spotify".
    // "Pause it, the pizza's here" is "pause it". Only for things that lose nothing.
    static Follow? Tied(string q)=>Regex.Match(q.Trim(),@"^(?:(?:okay|ok|so|oh|hey|please)[,\s]+)*(?<do>(?:pause|mute|unmute|play|resume|minimi[sz]e|hide|turn (?:it|that|the (?:volume|sound|music)) (?:up|down)|scroll (?:up|down))(?: (?:it|that|this|the (?:music|video|sound)))?)(?: please)?[,.;:] (?!(?:no|not|wait|and|then|or|but|actually|never|don)\b)(?=[^,]*(?:[’']s |[’']re |[’']m |\b(?:is|are|i|we|he|she|they|there|somebody|someone)\b)).{4,60}$",RegexOptions.IgnoreCase) is {Success:true} why?new(why.Groups["do"].Value):
        Regex.Match(q.Trim(),@"^(?:(?:okay|ok|so|oh|yeah)[,\s]+)*(?:(?:and|also|then)[,\s]+)+(?:(?:please|just|now)[,\s]+)*(?<rest>(?:open|close|minimi[sz]e|maximi[sz]e|restore|show|hide|move|put|mute|unmute|scroll|zoom|pause|play|type|search|google|turn|set)\s+\S.*)$",RegexOptions.IgnoreCase) is {Success:true} m?new(m.Groups["rest"].Value):null;
    // "The calendar" is Google Calendar when that was opened.
    string? SiteFor(string x,Pc pc)=>pc.Site(x)??past.Where(p=>p.Kind=="site").Select(p=>p.Where).FirstOrDefault(w=>x.Length>3 && Words(w).Split(' ').Contains(x));
    // The search whose page the person still reads: nothing else was done since.
    Step? Searched(Pc pc)=>past.FirstOrDefault(p=>p.Kind is not ("scroll" or "zoom")) is {Kind:"search" or "find"} on && steps.All(p=>p.Kind!="other") && pc.Front!=null && page!=0 && pc.Front.Handle==page?on:null;
    // "How about hiking boots", some minutes into reading the results. Right after the search it needs no question.
    Follow? About(string s,Pc pc)
    {
        if(Regex.Match(s,"^(?:what|how) about (?:the )?(?<x>.+)$") is {Success:true} m && Topic(m.Groups["x"].Value,pc) && steps.Count>0 && Searched(pc) is {} on)return MaySearch(on.Where,m.Groups["x"].Value);
        // "Now dogs", some minutes after a search in the page that is still in front. A question, because it may be talk.
        if(joined=="now" && Topic(s,pc) && s.Split(' ') is var said &&  pc.Front is {Browser:true} && past.FirstOrDefault(p=>p.Kind is "search" or "find") is {} looked && (said.Length==1 || said.Length<=4 && said.Intersect(Words(looked.Term).Split(' ')).Any(w=>w.Length>2)) && pc.Now-looked.Time<300_000 &&
            past.TakeWhile(p=>!ReferenceEquals(p,looked)).All(p=>p.Thing==null))return MaySearch(looked.Where,s);
        return null;
    }
    // The window used before this one, up to an hour ago.
    Desktop.WindowFact? Before(Pc pc,nint now)
    {
        foreach(var t in kept){
            if(t.Window==0 && t.Site==null)Seek(t,pc);
            if(t.Window!=0 && t.Window!=now && pc.Read(t.Window) is {} f && t.Is(f))return f;
        }
        return null;
    }
    // A few words that can be searched and are no talk or a request of their own.
    static bool Topic(string x,Pc pc)=>x.Split(' ').Length<=4 && pc.App(x)==null && pc.Site(x)==null && !Regex.IsMatch(x,Talk) && !Regex.IsMatch(x,Private) && !Regex.IsMatch(x,Tasks) && !Regex.IsMatch(x,Verbs) &&
        !Regex.IsMatch(x,@"\b(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday|january|february|april|june|july|august|september|october|november|december|week|weekend|month|year|minute|minutes|hour|hours|noon|o clock|one|two|three|four|five|six|seven|eight|nine|ten|\d+|first|second|third|next|last|other|same|here|there|let s|then|now|wait|hello|hi|bye|everybody|everyone|guys|dude|bro|man|honey|sure|maybe|really|please|sorry|hmm|wow|haha|look|see|listen|again|instead|both|all)\b");
}
