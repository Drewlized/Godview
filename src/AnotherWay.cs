using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// A control as Windows describes it, also when it can't be used now. Shown: on the screen, not scrolled
// away or folded in. Open: null when it holds nothing, else whether it is unfolded. Picked: the chosen tab.
// Keys: the shortcut that the app itself names. Page: inside a web page. Id: its place in this reading.
internal sealed record WayControl(string Name,string Kind,Rectangle Box=default,bool Enabled=true,bool Shown=true,bool? Open=null,bool Picked=false,string Keys="",bool Page=false,int Id=0,int Nth=0);
// Busy: the window says that it is loading. More: parts of the window that can be scrolled.
internal sealed record WayView(string Program,bool Browser,bool Busy,int More,IReadOnlyList<WayControl> Controls);

// What the loop needs to look for a control that is not there. None of this chooses, sends or changes anything.
internal interface IFastWays{
    Task<WayView?> Survey(CancellationToken token);
    // Scrolls it into view. No click and no key.
    Task<bool> Show(WayControl c,CancellationToken token);
    // One page further in this part of the window. First: from its top. False at the end.
    Task<bool> Page(int part,bool first,string name,CancellationToken token);
    // Where it was before.
    Task Return(int part,CancellationToken token);
    // Unfolds a menu or chooses a tab, only to see what is in it. False when today's rules would ask
    // about it, or when it did not work.
    Task<bool> Open(WayControl c,CancellationToken token);
    // False when it is still open.
    Task<bool> Close(WayControl c,CancellationToken token);
    // Empties the search field that was filled here.
    Task Clear(KnownStep filled,CancellationToken token);
    // What lies on top of it. Empty when that has no name, null when nothing does.
    Task<string?> Front(WayControl c,CancellationToken token);
}

internal enum WayDo{There,Wait,Show,Name,Key,Open,Tab,Page,Search}
// Sure: the same thing under a usual other name. If not, the person is asked.
internal sealed record Way(WayDo Do,WayControl? At=null,string Key="",int Ms=0,int Part=0,bool Sure=true){
    internal string Mark=>Do+"|"+At?.Kind+"|"+At?.Name+"|"+At?.Nth+"|"+Key+"|"+Part;
}
internal enum WayEnd{Missing,Grey,Covered,Stuck,Time,Near}

// Decides why a control can't be used and what to try next. It only reads what it is given.
internal static class Ways{
    internal const int Most=12,MostJob=30,StepMs=30_000,WordsMs=8000,JobMs=90_000,Pages=40,Deep=2;
    internal const int BusyMs=15_000,GreyMs=4000,CoveredMs=2000,ThereMs=1200;

    static string W(string s)=>FastScope.Words(s);
    // "Zoom in	Ctrl+Plus", "&Save as..." and "Photos (3)" without what is no part of the name.
    internal static string Plain(string name)=>W(Regex.Replace(Regex.Replace(name.Split('\t')[0].Replace("&",""),@"\((?:[A-Z]|\d+|(?:Ctrl|Alt|Shift|F\d)[^()]*)\)\s*$",""),@"(?:\s|^)(?:Ctrl|Alt|Shift)\+\S+$",""));
    static readonly string[][] same=[["settings","preferences","options"],["find","search"],["photos","pictures","images"],["sign in","log in","login"],["trash","bin","recycle bin"],
        ["bookmarks","favorites","favourites"],["full screen","fullscreen","enter full screen"],["dark mode","dark theme"],["about","about this app"],["home","home page","start page"],
        ["more","more options","more actions","see more"],["next","next page"],["previous","previous page"],["contacts","people"],["movies","films"],["tv shows","series"],["zoom in","enlarge"],["zoom out","reduce"]];
    internal static bool OtherWord(string a,string b)=>a!=b && same.Any(g=>g.Contains(a) && g.Contains(b));
    internal static string Called(string kind)=>kind switch{"Hyperlink"=>"a link","TabItem"=>"a tab","MenuItem"=>"in a menu","ListItem" or "TreeItem"=>"in a list","CheckBox"=>"a check box","RadioButton"=>"a choice",_=>"a button"};
    static readonly string[] pressable=["Button","SplitButton","MenuItem","TabItem","Hyperlink","ListItem","TreeItem","RadioButton","CheckBox"];
    static bool Kind(string role,string kind)=>role==""?kind!="Text" && kind!="ProgressBar" && kind!="Group":KnownSteps.Kinds(role).Contains(kind);
    internal static bool Named(KnownStep s,WayControl c)=>s.Name!.Any(n=>s.Match=="starts"?(W(c.Name)+" ").StartsWith(W(n)+" ",StringComparison.Ordinal):W(c.Name)==W(n) || Plain(c.Name)==Plain(n));
    internal static bool Matches(KnownStep s,WayControl c)=>Fits(s,c);
    static bool Fits(KnownStep s,WayControl c)=>Kind(s.Role,c.Kind) && Named(s,c);

    // Where commands usually are. The first word that fits decides.
    static readonly (string Place,Regex What)[] usual=[
        ("view",new(@"zoom|full ?screen|status bar|ruler|grid|side ?bar|tool ?bar|layout|dark|theme|panel|pane|outline|thumbnail|details|show|hide|word wrap|line numbers|hidden|extensions|mode")),
        ("format",new(@"font|word wrap|bold|italic|underline|paragraph|align|colou?r|spacing|bullet|number|style|size|cell")),
        ("edit",new(@"find|replace|undo|redo|copy|cut|paste|select|go to|time|date|rotate|crop|resize|spelling|preferences")),
        ("file",new(@"open|save|print|new|page setup|export|import|recent|propert|close|share|info|account|exit|download|version|backup|sign")),
        ("insert",new(@"picture|image|table|chart|link|shape|header|footer|symbol|comment|page break|photo|video|text box|emoji")),
        ("tools",new(@"option|macro|add ?ins?|extension|language|spell|setting|word count|preferences|customi|devices")),
        ("help",new(@"about|update|feedback|support|tutorial|shortcuts|manual|what s new|licen")),
        ("window",new(@"arrange|split|tile|cascade|new window")),
        ("settings",new(@"account|privacy|notification|language|sound|display|general|appearance|about|theme|dark|password|backup|update")),
        ("history",new(@"recent|closed|visited")),
        ("library",new(@"playlist|album|song|artist|download|saved|liked|photo|recent"))
    ];
    static readonly Regex openers=new(@"^(?:more|more (?:options|actions|tools|commands|settings|items|menu)|see more|show more|menu|main menu|app menu|open menu|navigation|open navigation|navigation menu|show menu|overflow|all apps|tools and settings|settings and more|customize and control .*|toolbar options|show hidden (?:icons|items|controls|buttons))$");
    internal static bool Opener(string name)=>openers.IsMatch(W(name)) || name.Trim() is "…" or "..." or "⋯" or "⋮" or "☰" or "»" or ">>" or "≡";
    // 0 is the first place to look. 3: nothing points to it.
    static int Rank(WayControl c,string what){
        string name=Plain(c.Name);
        if(name.Length>0 && (what.StartsWith(name+" ",StringComparison.Ordinal) || usual.Any(u=>(name==u.Place || name.Split(' ').Contains(u.Place)) && u.What.IsMatch(what))))return 0;
        if(Opener(c.Name))return 1;
        return 2;
    }

    // Only shortcuts that mean the same in all of these programs, and only move, look or open. In a browser
    // only names that can't mean something of the page.
    static readonly (string What,string Key,string Where)[] shortcuts=[
        ("find","Ctrl+F","app"),("find on page","Ctrl+F","browser"),("zoom in","Ctrl+Plus","notepad code"),("zoom out","Ctrl+Minus","notepad code"),
        ("full screen","F11","explorer"),("refresh","F5","explorer"),("new tab","Ctrl+T","browser explorer"),
        ("address bar","Ctrl+L","browser explorer"),("bookmarks bar","Ctrl+Shift+B","browser"),("bold","Ctrl+B","winword wordpad outlook onenote"),("italic","Ctrl+I","winword wordpad outlook onenote"),("underline","Ctrl+U","winword wordpad outlook onenote")];
    static string Shortcut(WayView v,KnownStep s,IEnumerable<WayControl> mine){
        if(s.Do!=KnownDo.Press)return "";
        // The app's own word for it comes first.
        string own=mine.Where(c=>c.Enabled).Select(c=>c.Keys.Replace("Control","Ctrl").Replace(" ","")).FirstOrDefault(k=>k.Contains('+') && KnownSteps.Allowed(k))??"";
        if(own.Length>0)return own;
        foreach(string n in s.Name!.Select(Plain))
            foreach(var (what,key,where) in shortcuts)
                if(n==what && (where=="app" && !v.Browser || v.Browser && where.StartsWith("browser",StringComparison.Ordinal) || where.Split(' ').Contains(v.Program.ToLowerInvariant())))return key;
        return "";
    }
    static readonly Regex search=new(@"^(?:search box )?(?:find a setting|(?:search|find|filter)(?: (?:in|all|for))? (?:a )?(?:settings?|options?|preferences?|commands?|menus?|tools|features|actions)|tell me what you want to do.*)$");
    // A plain "Search" looks for songs, people or files in most programs. Only in Settings it looks for commands.
    static bool Commands(WayView v,string name)=>search.IsMatch(name) || v.Program.Equals("SystemSettings",StringComparison.OrdinalIgnoreCase) && name is "search" or "find";
    // Each tab of these holds a document, a folder or a chat. Another one is somewhere else, not another part of the same thing.
    static readonly HashSet<string> documents=new(StringComparer.OrdinalIgnoreCase){"explorer","notepad","notepad++","code","cursor","devenv","rider64","idea64","sublime_text","windowsterminal","wt","openconsole","slack","teams","ms-teams","discord","whatsapp","telegram","signal","acrobat","acrord32","sumatrapdf","foxitpdfreader","photoshop","illustrator","figma","obsidian","notion","putty","mstsc"};
    static readonly HashSet<string> office=new(StringComparer.OrdinalIgnoreCase){"winword","excel","powerpnt","outlook","onenote","msaccess","mspub","visio","winproj"};
    static readonly HashSet<string> ribbon=["home","insert","draw","design","layout","page layout","references","mailings","review","view","help","formulas","data","transitions","animations","slide show","record","developer","table design","picture format","shape format","format"];
    internal static bool Turnable(WayView v,WayControl tab){
        if(documents.Contains(v.Program) || v.Browser && !tab.Page)return false;
        if(office.Contains(v.Program))return ribbon.Contains(Plain(tab.Name));
        // A tab that can be closed or added, or has the name of a file, holds a document too.
        return !v.Controls.Any(c=>c.Page==tab.Page && (c.Kind=="TabItem" && Regex.IsMatch(c.Name,@"(?i)\.[a-z][a-z0-9]{1,4}\*?$|^\*|^untitled|^sheet ?\d+$|^new tab$") ||
            c.Kind is "Button" or "SplitButton" && Regex.IsMatch(W(c.Name),@"^(?:(?:close|new|add|open)(?: a)?(?: new)? (?:tab|sheet|document)s?|close tab .*)$")));
    }

    // Near: a name like it is on the screen, so whoever planned this decides. In: only what this menu brought.
    internal static Way? Next(WayView v,KnownStep s,HashSet<string> tried,HashSet<string>? before,int depth,int changes,bool questions,out WayEnd end){
        end=WayEnd.Missing;
        Way? Once(Way w)=>tried.Contains(w.Mark)?null:w;
        if(v.Busy && Once(new(WayDo.Wait,Key:"busy",Ms:BusyMs)) is {} busy)return busy;
        var mine=v.Controls.Where(c=>Fits(s,c)).ToArray();
        var now=mine.Where(c=>c.Shown).ToArray();
        if(now.Length>0){
            if(now.Any(c=>c.Enabled)){
                // "Photos (3)" for "Photos". The press looks for the whole name.
                if(s.Match=="" && now.Where(c=>c.Enabled).ToArray() is {Length:1} one && !s.Name!.Any(n=>W(n)==W(one[0].Name)) && Once(new(WayDo.Name,one[0])) is {} full)return full;
                // The reading of today does not take it, so something is on top.
                // Some windows also call a control shown that is scrolled away. It was just looked for, so that comes first.
                if(changes>0 && Once(new(WayDo.There,Ms:ThereMs,Part:changes)) is {} there)return there;
                if(Once(new(WayDo.Show,now.First(c=>c.Enabled))) is {} free)return free;
                if(Once(new(WayDo.There,Ms:ThereMs,Part:changes)) is {} still)return still;
                if(Once(new(WayDo.Wait,Key:"covered",Ms:CoveredMs)) is {} wait)return wait;
                end=WayEnd.Covered;
                return null;
            }
            end=WayEnd.Grey;
            // Greyed out is the app's own no. No other way around it.
            return Once(new(WayDo.Wait,Key:"grey",Ms:GreyMs));
        }
        foreach(var c in mine)if(Once(new(WayDo.Show,c)) is {} show)return show;
        var inside=before==null?v.Controls:v.Controls.Where(c=>!before.Contains(c.Kind+"|"+c.Name)).ToArray();
        // In a browser everything else is looked for in the page. "Previous" of a form is not the browser's own Back.
        var usable=inside.Where(c=>c.Shown && c.Enabled && c.Name.Length>0 && (!v.Browser || c.Page)).ToArray();
        string what=Plain(s.Name![0]);
        // The same thing under a usual other name. One of them, and nothing more in its name.
        if(s.Match=="" && s.In=="" && s.Do is KnownDo.Press or KnownDo.Set or KnownDo.Fill){
            var other=usable.Where(c=>Kind(s.Role,c.Kind) && s.Name.Any(n=>OtherWord(Plain(n),Plain(c.Name)) || FastAsked.Extra(Plain(n),c.Name)==0)).ToArray();
            if(other.Length==1 && Once(new(WayDo.Name,other[0])) is {} alike)return alike;
            var near=usable.Where(c=>Kind(s.Role,c.Kind) && c.Kind!="Hyperlink" && c.Kind!="Text" && s.Name.Any(n=>FastAsked.Extra(Plain(n),c.Name) is 1 or 2)).ToArray();
            var kind=s.Do==KnownDo.Press && s.Role!=""?usable.Where(c=>pressable.Contains(c.Kind) && Named(s,c)).ToArray():[];
            if(!questions && before==null && other.Length==0 && near.Length>0){end=WayEnd.Near;return null;}
            if(questions && other.Length==0){
                if(kind.Length==1 && Once(new(WayDo.Name,kind[0],Sure:false)) is {} turned)return turned;
                if(kind.Length==0 && near.Length==1 && Once(new(WayDo.Name,near[0],Sure:false)) is {} perhaps)return perhaps;
            }
        }
        var places=usable.Where(c=>depth<Deep && (c.Open==false || c.Open==null && Opener(c.Name) && c.Kind is "Button" or "MenuItem" or "SplitButton" && Opener(c.Name)) &&
                (c.Kind!="ComboBox" || s.Role is "ListItem" or "") && !FastScope.Answer(c.Name))
            .GroupBy(c=>(c.Kind,c.Name)).SelectMany(g=>g.Select((c,n)=>c with{Nth=n}))
            .Select((c,i)=>(c,i)).OrderBy(x=>Rank(x.c,what)).ThenBy(x=>x.c.Kind=="MenuItem"?0:1).ThenBy(x=>x.i).Select(x=>x.c).ToArray();
        Way? Place(int rank)=>places.Where(c=>Rank(c,what)<=rank).Select(c=>Once(new(WayDo.Open,c))).FirstOrDefault(w=>w!=null);
        if(before!=null)return Place(3);
        if(Shortcut(v,s,mine) is {Length:>0} key && Once(new(WayDo.Key,Key:key)) is {} press)return press;
        if(Place(0) is {} likely)return likely;
        Way? Turn(int rank)=>usable.Where(c=>c.Kind=="TabItem" && !c.Picked && Turnable(v,c) && Rank(c,what)<=rank).Select(c=>Once(new(WayDo.Tab,c))).FirstOrDefault(w=>w!=null);
        if(Turn(0) is {} tab)return tab;
        Way? Further(){for(int i=0;i<Math.Min(2,v.More);i++)if(Once(new(WayDo.Page,Part:i)) is {} page)return page;return null;}
        if((s.Role is "ListItem" or "TreeItem" or "DataItem" || v.Browser) && Further() is {} list)return list;
        if(Place(1) is {} more)return more;
        if(Turn(3) is {} next)return next;
        if(Place(3) is {} any)return any;
        if(Further() is {} far)return far;
        // The app's own search, for its own commands. Never a search on the web.
        if(!v.Browser && s.Do==KnownDo.Press && usable.FirstOrDefault(c=>c.Kind=="Edit" && Commands(v,W(c.Name))) is {} field && Once(new(WayDo.Search,field)) is {} find)return find;
        return null;
    }
    internal static HashSet<string> Names(WayView v)=>v.Controls.Where(c=>c.Shown).Select(c=>c.Kind+"|"+c.Name).ToHashSet();
    // What the search brought up. Any kind that can be pressed will do.
    internal static WayControl? Result(WayView v,KnownStep s,HashSet<string> before)=>
        v.Controls.Where(c=>c.Shown && c.Enabled && pressable.Contains(c.Kind) && !before.Contains(c.Kind+"|"+c.Name) &&
            (Named(s,c) || s.Name!.Any(n=>FastAsked.Extra(Plain(n),Regex.Replace(c.Name,@"(?i)\s+settings$",""))==0))).ToArray() is {Length:1} one?one[0]:null;
}

// What was tried for one control, for one sentence to the person.
internal sealed class WayTrail(string name){
    internal readonly List<string> Opened=[],Tabs=[],Shut=[];
    internal bool Waited,Scrolled,Searched;
    internal string Key="",Stuck="";
    internal string? Front="";
    internal WayEnd End;
    static string List(List<string> names){
        var few=names.Distinct().Select(n=>"“"+Short(n)+"”").ToList();
        if(few.Count>4)return string.Join(", ",few.Take(3))+$" and {few.Count-3} more";
        return few.Count<2?string.Concat(few):string.Join(", ",few.Take(few.Count-1))+" and "+few[^1];
    }
    static string Short(string n){n=n.Split('\t')[0].Trim();return n.Length>40?n[..39]+"…":n;}
    static string And(List<string> parts)=>parts.Count<2?string.Concat(parts):string.Join(", ",parts.Take(parts.Count-1))+" and "+parts[^1];
    static string Usually(string name)=>Ways.Plain(name) switch{
        var n when Regex.IsMatch(n,@"^paste\b")=>" That usually means that nothing was copied.",
        var n when Regex.IsMatch(n,@"^(?:cut|copy|delete|bold|italic|rename)\b")=>" That usually means that nothing is selected.",
        var n when Regex.IsMatch(n,@"^(?:undo|redo)\b")=>" That usually means that there is nothing to "+n.Split(' ')[0]+".",
        var n when Regex.IsMatch(n,@"^(?:save|apply)\b")=>" That usually means that nothing was changed.",
        var n when Regex.IsMatch(n,@"^(?:next|continue|submit|sign in|log in)\b")=>" That usually means that something on this page still has to be filled in.",
        _=>""};
    internal string Say(){
        string it="“"+Short(name)+"”";
        if(End==WayEnd.Grey)return it+" is greyed out, so the app doesn’t allow it now. I waited, and left it alone."+Usually(name);
        if(End==WayEnd.Covered && Front==null)return it+" is there, but I couldn’t use it safely, so I left it alone.";
        if(End==WayEnd.Covered)return it+" is there, but "+(Front!.Length>0?"“"+Short(Front)+"”":"something")+" is on top of it. Close that, and I can go on.";
        var did=new List<string>();
        if(Waited)did.Add("waited for the page");
        if(Key.Length>0)did.Add("tried "+Key);
        if(Opened.Count>0)did.Add("looked in "+List(Opened));
        if(Tabs.Count>0)did.Add("looked at the "+(Tabs.Distinct().Count()==1?"tab ":"tabs ")+List(Tabs));
        if(Scrolled)did.Add("scrolled through the window");
        if(Searched)did.Add("used the app’s own search");
        string stuck=(Shut.Count>0?" I didn’t open "+List(Shut)+", because I wasn’t sure what that would do.":"")+(Stuck.Length>0?" “"+Short(Stuck)+"” is still open.":"");
        if(did.Count==0)return $"I couldn’t find {it} in this window."+stuck;
        return $"I couldn’t find {it}. I {And(did)}, and it isn’t there."+(End==WayEnd.Time?" I stopped there so that it wouldn’t take too long.":"")+stuck;
    }
}

// The other ways, each tried once and each followed by a new look. They only bring a control onto the
// screen. The press itself then goes through the same checks and questions as any other.
internal sealed partial class FastLoop{
    int wayTries;
    long wayMs;
    string? calls;
    // What was tried for the step that could not be done. Empty when nothing was.
    internal string Tried{get;private set;}="";
    // The app itself does not allow this step now, so no other path can do it either.
    internal bool AppRefuses{get;private set;}
    internal int Solved{get;private set;}
    // Every way that was tried, for tests.
    internal IReadOnlyCollection<string> Went{get;private set;}=[];

    async Task<((FastWhy Why,long Before,bool Already,FastSeen At) Reached,KnownStep Step)> Another(KnownStep step,FastTarget? next,Proof proof,FastNotes notes,int left){
        long start=Active;
        // For a request in the person's own words another path is waiting, so that search is shorter.
        int most=questions?Ways.StepMs:Ways.WordsMs;
        var trail=new WayTrail(Label(step));
        var tried=new HashSet<string>();Went=tried;
        var open=new List<(WayControl At,HashSet<string> Before)>();
        WayControl? home=null;
        int tries=0,changes=0,blind=0;
        ((FastWhy,long,bool,FastSeen),KnownStep) End(FastWhy why)=>((why,0,false,default),step);
        async Task<(FastWhy Why,long Before,bool Already,FastSeen At)> Again(KnownStep s,int ms)=>await Reach(Same(s,s with{Wait=ms}),next,proof,notes);
        try{
            while(true){
                if(!await Ready())return End(FastWhy.WindowChanged);
                if(tries>=Ways.Most || wayTries>=Ways.MostJob || Active-start>=most || wayMs+Active-start>=Ways.JobMs){trail.End=WayEnd.Time;break;}
                long seen=inbox.Version;
                var view=await ways!.Survey(token);
                if(view==null){
                    if(++blind>2)break;
                    await Next(seen,LookMs);
                    continue;
                }
                var way=Ways.Next(view,step,tried,open.Count>0?open[^1].Before:null,open.Count,changes,questions,out var end);
                if(way==null){
                    trail.End=end;
                    if(end is WayEnd.Grey or WayEnd.Covered or WayEnd.Near){
                        if(end==WayEnd.Covered)trail.Front=await ways.Front(view.Controls.First(c=>c.Shown && c.Enabled && Ways.Named(step,c)),token);
                        break;
                    }
                    if(open.Count==0)break;
                    var last=open[^1];open.RemoveAt(open.Count-1);
                    if(!await ways.Close(last.At,token)){trail.Stuck=last.At.Name;break;}
                    changes++;
                    continue;
                }
                tried.Add(way.Mark);
                if(way.Do is not (WayDo.There or WayDo.Wait)){tries++;wayTries++;}
                var use=step;
                switch(way.Do){
                    case WayDo.There:break;
                    case WayDo.Wait:trail.Waited|=way.Key=="busy";break;
                    case WayDo.Show:
                        // Some windows say no although they have scrolled, so it is looked at again either way.
                        changes++;
                        if(!await ways.Show(way.At!,token))continue;
                        trail.Scrolled=true;
                        await Next(inbox.Version,StillMs);
                        break;
                    case WayDo.Name:
                        // The same name on another kind of control needs no second yes.
                        bool renamed=!Ways.Named(step,way.At!);
                        if(!way.Sure && (renamed || !agreed.ContainsKey(step)))
                            await Consent(renamed?$"I don’t see “{Label(step)}”. Use “{way.At!.Name}” instead?":$"“{way.At!.Name}” is {Ways.Called(way.At.Kind)} here. Press it?",renamed?"Use it":"Press");
                        use=step with{Name=[way.At!.Name],Role=step.Role==""?"":way.At.Kind};
                        if(!way.Sure)agreed[use]=way.At!.Name;
                        break;
                    case WayDo.Key:
                        trail.Key=way.Key;
                        use=new(KnownDo.Key,Key:way.Key,Then:step.Then);
                        break;
                    case WayDo.Open or WayDo.Tab:
                        var before=Ways.Names(view);
                        long was=inbox.Version;
                        // The tab that was chosen has been searched already. It is only chosen again at the end.
                        if(way.Do==WayDo.Tab && home==null && (home=view.Controls.FirstOrDefault(c=>c.Kind=="TabItem" && c.Picked))!=null)tried.Add(new Way(WayDo.Tab,home).Mark);
                        if(!await ways.Open(way.At!,token)){trail.Shut.Add(way.At!.Name);continue;}
                        (way.Do==WayDo.Tab?trail.Tabs:trail.Opened).Add(way.At!.Name);
                        changes++;
                        if(way.Do==WayDo.Open)open.Add((way.At!,before));
                        // Until it has unfolded and is still.
                        long from=Active;
                        while(Active-from<NoChangeMs && (inbox.Version==was || inbox.QuietMs<StillMs)){
                            if(!await Ready())return End(FastWhy.WindowChanged);
                            await Next(inbox.Version,StillMs);
                            if(inbox.Version==was && Active-from>=LookMs)break;
                        }
                        continue;
                    case WayDo.Page:
                        trail.Scrolled=true;
                        bool found=false;
                        for(int i=0;i<Ways.Pages && Active-start<most;i++){
                            if(!await Ready())return End(FastWhy.WindowChanged);
                            if(!await ways.Page(way.Part,i==0,step.Name![0],token))break;
                            await Next(inbox.Version,StillMs);
                            if(found=(await world.Find(Target(step)!,token)).There)break;
                        }
                        changes++;
                        if(!found){await ways.Return(way.Part,token);continue;}
                        break;
                    case WayDo.Search:
                        var fill=new KnownStep(KnownDo.Fill,[way.At!.Name],"Edit",Text:Label(step),Wait:Ways.ThereMs);
                        var field=await world.Find(Target(fill)!,token);
                        // Something of the person is in it, or it can't be read.
                        if(field.Match!=SceneMatch.Unique || await world.State(fill,field,token) is not {Text:{} there} || there.Trim().Length>0)continue;
                        var names=Ways.Names(view);
                        if(await Quietly(fill)!=FastWhy.None)continue;
                        trail.Searched=true;
                        WayControl? hit=null;
                        for(long since=Active;hit==null && Active-since<3000;){
                            await Next(inbox.Version,StillMs*2);
                            if(!await Ready())return End(FastWhy.WindowChanged);
                            if(await ways.Survey(token) is {} result)hit=Ways.Result(result,step,names);
                        }
                        if(hit==null){await ways.Clear(fill,token);continue;}
                        use=Same(step,step with{Name=[hit.Name],Role=hit.Kind});
                        break;
                }
                // For words of the person, the note keeps the name that they said.
                calls=questions || ReferenceEquals(use,step)?null:Label(step);
                var r=await Again(use,way.Ms>0?way.Ms:Ways.ThereMs);
                calls=null;
                // Not there, or not without a question that can't be asked here. Nothing was sent.
                if(r.Why is FastWhy.NotFound or FastWhy.Refused || !questions && r.Why==FastWhy.Approval && !ReferenceEquals(use,step))continue;
                if(r.Why==FastWhy.None)Solved++;
                return (r,use);
            }
            // Nothing was found. Leave the window as it was.
            for(int i=open.Count-1;i>=0;i--)if(!await ways!.Close(open[i].At,token)){trail.Stuck=open[i].At.Name;break;}
            if(home!=null && trail.Tabs.Count>0)await ways!.Open(home,token);
            // The rest of the time that this step has anyway.
            if(trail.End==WayEnd.Missing && left-(Active-start) is > 200 and var rest){
                var r=await Again(step,(int)rest);
                if(r.Why!=FastWhy.NotFound)return (r,step);
            }
            if(trail.End!=WayEnd.Near)Tried=trail.Say();
            AppRefuses=trail.End==WayEnd.Grey;
            return End(FastWhy.NotFound);
        }finally{wayMs+=Active-start;}
    }
    // Fills the search field. It asks nothing: a field that needs a question is not used.
    async Task<FastWhy> Quietly(KnownStep fill){
        bool ask=questions;questions=false;
        try{
            var r=await Reach(fill,null,default,new());
            if(r.Why!=FastWhy.None)return r.Why;
            return await ReadBack(fill,r.At);
        }finally{questions=ask;}
    }
}
