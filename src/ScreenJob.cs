using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// One request about several windows at once, or about a window and a screen: "minimize everything except this",
/// "make this full screen on the left monitor", "swap these two windows", "what's open on my right screen".
/// </summary>
/// <param name="What">The app that is meant. "" is the window in front.</param>
/// <param name="Screen">The screen as it was said, or "". For "from" it is where the windows are now.</param>
/// <param name="But">The app that stays as it is. "this" is the window in front, "" is none.</param>
/// <param name="At">The half or corner of that screen.</param>
internal sealed record ScreenJob(ScreenJob.Do Kind,string What="",string Screen="",string But="",string At="")
{
    internal enum Do{Minimize,Close,Gather,Move,Full,Fill,Snap,Swap,Pair,List,Where,OneMinimize,OneClose,OneMaximize,OneFull,OneRestore}

    const string It="(?:it|this|that|(?:the|this|that|my|current|active) (?:(?:current|active|open) )?(?:window|app|application|program|browser|tab|page|video|movie|film)(?: here)?|this one)";
    const string Side="(?:left|right|middle|center|centre|main|primary|other|different|another|second|secondary|first|third|fourth|laptop|top|upper|bottom|lower|vertical|portrait|external)";
    const string Panel="(?:screen|monitor|display)";
    // "The left screen", "screen two", "the screen on the left", "my other monitor over there".
    const string Where_="(?:(?:the |my |a |an )?"+Side+"(?:most)?(?: hand)?(?: side)? "+Panel+"|"+Panel+" (?:number )?(?:one|two|three|four|[1-4])|(?:the |my )?"+Panel+" (?:over )?(?:on|to) (?:the |my )?(?:left|right|middle|center|centre)(?: side)?)(?: over there)?";
    const string On="(?: over)? (?:on|onto|to|in|over to|over on) (?<s>"+Where_+")";
    const string Here="(?: (?:that (?:is|are) )?(?:open |showing )?(?:on|from|in) (?<s>"+Where_+"))?";
    const string All="(?:all(?: of)?(?: (?:the|my|these|open|other))*(?: open)? (?:windows|apps|applications|programs)|every(?: (?:open|other|single))* (?:window|app|program)|everything(?: else)?(?: open)?|(?:the |my )?(?:other|open) (?:windows|apps|programs)|(?:the|my) windows|all of them)";
    const string Except="(?: (?:except|except for|but|apart from|besides|other than)(?: for)? (?<but>"+It+"|(?:the |my )?[a-z0-9 ]{2,30}?))?";
    const string Name="(?<a>(?:the |my )?[a-z0-9+ ]{2,30}?)";

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Regex> patterns=new();
    static Match? Is(string q,string pattern)=>patterns.GetOrAdd(pattern,p=>new("^(?:"+p+")$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).Match(q) is {Success:true} m?m:null;

    internal static ScreenJob? Read(string text)
    {
        if(text.Length>120 || text.IndexOfAny(['"','“','”','\n','\r'])>=0)return null;
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:(?:can|could|would|will) (?:you|we)|go ahead and|ok|okay|now|hey|orbit|godview|i want you to|id like you to|quickly|just) (?:please |just )?)+","");
        q=Regex.Replace(q,"(?: (?:right now|if you can|real quick|quickly|at once|at the same time|on windows|in windows))+$","");
        q=Regex.Replace(Regex.Replace(q,"\\bfull ?screened\\b|\\bfullscreen\\b","full screen"),"\\bminimise\\b","minimize").Replace("maximise","maximize");
        if(!Regex.IsMatch(q,"\\b(?:windows?|apps?|applications?|programs?|everything|full screen|fill(?:s|ed)?|maximize|swap|switch|half|halves|corner|side|here|"+Panel+"s?)\\b"))return null;
        if(Regex.IsMatch(q,"\\b(?:never|dont|not|instead|unless|if|when|why|how|tutorial|article|settings?|screenshots?|slides?|tabs|files?|folders?|text|photos?|pictures?|images?)\\b"))return null;

        string S(Match m)=>Clean(m.Groups["s"].Value);
        string A(Match m)=>App(m.Groups["a"].Value);
        // What is open where.
        if(Is(q,"(?:whats|what is|what do i have|what apps are|what windows are|which apps are|which windows are|what (?:apps|windows|programs) do i have|show me whats|tell me whats)(?: (?:open|running))? on (?<s>"+Where_+")|(?:list|name)(?: all)? (?:the )?(?:windows|apps) on (?<s>"+Where_+")") is {} list &&
            Regex.IsMatch(q,"\\b(?:open|running|apps|windows|programs)\\b"))return new(Do.List,Screen:S(list));
        if(Is(q,"(?:which|what) "+Panel+" is "+Name+" on(?: now)?|on (?:which|what) "+Panel+" is "+Name) is {} where && !Mine(A(where)))return new(Do.Where,A(where));

        // Several windows. "Minimize everything" alone shows the desktop and belongs to that request.
        if(Is(q,"(?:minimize|hide|close|quit|exit|shut|(?:clear|clean) away)(?: down)? "+All+Here+Except+Here.Replace("<s>","<t>")) is {} many){
            string on=Clean(many.Groups["s"].Success?many.Groups["s"].Value:many.Groups["t"].Value),but=But_(many.Groups["but"]);
            if(but=="" && Regex.IsMatch(many.Value,"\\b(?:else|other)\\b"))but="this";
            bool closes=Regex.IsMatch(q,"^(?:close|quit|exit|shut)");
            // "Close everything except this tab" is about the tabs of one browser. Closing windows would take all the others with it.
            if(closes && Regex.IsMatch(many.Groups["but"].Value,"\\b(?:tabs?|pages?|sites?|websites?|videos?|movie|film|links?)\\b"))return null;
            return on=="" && but=="" && !closes?null:new(closes?Do.Close:Do.Minimize,Screen:on,But:but);
        }
        if(Is(q,"(?:move|bring|put|send|throw|gather|get|pull|collect) "+All+Except+On) is {} gather)return new(Do.Gather,Screen:S(gather),But:But_(gather.Groups["but"]));

        // Two windows.
        if(Is(q,"(?:swap|exchange|trade)(?: (?:around|over))? (?:(?:these|the|those|my|both|two) )*(?:windows|apps|programs|screens|monitors)(?: (?:around|over|places|positions))?|switch (?:(?:these|the|those|my|both) )*(?:two )?(?:windows|apps|programs) (?:around|over|places|positions)|swap (?:them|these|those)(?: around)? on (?:the |my )?(?:screens|monitors)") is {})return new(Do.Swap);
        if(Is(q,"(?:swap (?<a>[a-z0-9 ]{2,30}?) (?:and|with) (?<b>[a-z0-9 ]{2,30}?)(?: (?:around|over|places|positions))?|switch (?<a>[a-z0-9 ]{2,30}?) (?:and|with) (?<b>[a-z0-9 ]{2,30}?) (?:around|over|places|positions))") is {} two && !Loose(two.Groups["a"].Value) && !Loose(two.Groups["b"].Value))return new(Do.Swap,A(two)+"|"+App(two.Groups["b"].Value));
        const string half="(?: (?:half|side|part))?(?: of (?:the |my )?"+Panel+")?";
        if(Is(q,"(?:(?:put|snap|place|move|dock|have|i want) )?(?<a>[a-z0-9 ]{2,30}?) (?:to|on|in|onto) the (?<x>left|right)"+half+"(?: and| with)? (?<b>[a-z0-9 ]{2,30}?) (?:to|on|in|onto) the (?<y>left|right)"+half) is {} pair &&
            pair.Groups["x"].Value!=pair.Groups["y"].Value && !Loose(pair.Groups["a"].Value) && !Loose(pair.Groups["b"].Value)){
            string a=A(pair),b=App(pair.Groups["b"].Value);
            return new(Do.Pair,pair.Groups["x"].Value=="left"?a+"|"+b:b+"|"+a);
        }
        if(Is(q,"(?:(?:put|place|snap|show|arrange|position|line up|tile|set|get|have) )?(?:(?:these|the|my|both|last|open|two) )*(?:windows|apps|programs) (?:side by side|next to each other|beside each other)") is {})return new(Do.Pair);

        // The window on a screen, whichever it is.
        const string thing="(?:the |whatever (?:is )?|whats )?(?:(?:window|app|application|program|one|thing) )?(?:that is |thats )?(?:open )?on (?<s>"+Where_+")";
        if(Is(q,"(?<do>minimize|hide|close|quit|maximize|restore|full screen) "+thing+"|(?:make|put|turn) "+thing+" (?<do>full screen|maximized?|fill the "+Panel+"|go full screen)") is {} one && Regex.IsMatch(q,"\\b(?:window|app|application|program|one|thing|whatever|whats)\\b"))
            return new(one.Groups["do"].Value switch{"minimize" or "hide"=>Do.OneMinimize,"close" or "quit"=>Do.OneClose,"maximize" or "maximized"=>Do.OneMaximize,"restore"=>Do.OneRestore,_=>Do.OneFull},Screen:S(one));

        // One window that is to fill a screen.
        const string full="(?:go |be |in(?:to)? )?full screen";
        if((Is(q,"(?:(?:make|put|get|turn|set|open|show|have|take|bring|move) )?(?:"+It+"|"+Name+") "+full+On)??Is(q,"(?:go|switch to) full screen"+On)??Is(q,"full screen (?:"+It+"|"+Name+")"+On)??
            Is(q,"(?:make|put|get|move|bring|take|send) (?:"+It+"|"+Name+")"+On+"(?: and)?(?: (?:make it|go|in))? full screen")) is {} filled && !Loose(filled.Groups["a"].Value))return new(Do.Full,A(filled),S(filled));
        if((Is(q,"(?:maximize|expand|enlarge) (?:"+It+"|"+Name+")"+On)??Is(q,"(?:make|have|let) (?:"+It+"|"+Name+") (?:fill(?: up)?|take up|cover|use) (?:the )?(?:(?:entire|whole|full|all of) )?(?:the )?(?<s>"+Where_+")")??
            Is(q,"(?:fill(?: up)?|take up|use|cover) (?:the )?(?:(?:entire|whole|full|all of) )?(?:the )?(?:(?<s>"+Where_+")|(?:"+Panel+")"+On+")(?: with (?:"+It+"|"+Name+"))?")??
            Is(q,"(?:make|put|get) (?:"+It+"|"+Name+") (?:maximized|as big as possible)"+On)) is {} big && !Loose(big.Groups["a"].Value))return new(Do.Fill,A(big),S(big));

        // One window that goes to another screen, as large as it is.
        const string go="(?:move|put|send|throw|drag|bring|shift|push|slide|pull|place|get|take|transfer|toss|flick|switch|pop|stick|shove|kick|fling|chuck)";
        if(Is(q,go+"(?: over)? (?:"+It+"|"+Name+")(?: over)?"+On) is {} move && !Loose(move.Groups["a"].Value) && !Mine(move.Groups["a"].Value==""?"window":A(move)))return new(Do.Move,A(move),S(move));
        if(Is(q,"(?:bring|get|pull|move|put) "+Name+"(?: over| back)* (?:here|to (?:this|the current) "+Panel+"|(?:on|onto|to) (?:the )?"+Panel+" (?:im on|im using|im looking at|where i am))") is {} here && !Loose(here.Groups["a"].Value) && A(here) is {Length:>0} what && !Mine(what))return new(Do.Move,what,"here");

        // A half or a corner of one screen.
        const string part="(?<at>(?:(?:top|upper|bottom|lower) )?(?:left|right)(?: hand)?|top|bottom)?";
        if(Is(q,"(?:snap|dock|put|move|place|send|stick|tile) (?:"+It+"|"+Name+") (?:to|on|in|into|onto) (?:the |a )?"+part+" ?(?<k>half|side|corner|quarter|edge) (?:of|on) (?<s>"+Where_+")") is {} spot && !Loose(spot.Groups["a"].Value)){
            string at=Regex.Replace(Regex.Replace(spot.Groups["at"].Value," hand$",""),"^upper","top").Replace("lower","bottom");
            bool corner=spot.Groups["k"].Value is "corner" or "quarter";
            // Without a name, a corner is the one at the top right, where a small window is least in the way.
            at=corner?at switch{""=>"top right","left"=>"top left","right"=>"top right","top"=>"top right","bottom"=>"bottom right",_=>at}:at;
            return at is "left" or "right" || at.Contains(' ')?new(Do.Snap,A(spot),S(spot),At:at):null;
        }
        return null;
    }
    static string But_(Group g)=>!g.Success?"":Is(g.Value,It)!=null || Is(g.Value,"(?:this|the) one|(?:the )?(?:front|current|active) (?:one|window)|what im (?:using|in|working (?:in|on))|whats in front")!=null?"this":App(g.Value);
    static bool Mine(string s)=>s=="" || Is(s,"(?:you|yourself|your .*|orbit|godview|the (?:mouse|pointer|cursor).*|my mouse|mouse|cursor|pointer)")!=null;
    /// <summary>Words that name no window. A picture in a document can be "put on the left half" as well.</summary>
    static bool Loose(string s)=>s!="" && Regex.IsMatch(s,"\\b(?:them|these|those|everything|all|half|words?|title|chart|cursor|mouse|pointer|button|heading|table|menu|you|your|and|or|caption|captions|sound|music|volume|brightness|link|answers?)\\b") && !Regex.IsMatch(s,"^(?:microsoft )?word$|^(?:youtube|apple|amazon) music$");
    static string App(string s)=>Is(s.Trim(),It)!=null?"":Regex.Replace(Regex.Replace(s.Trim(),"^(?:the|my) ",""),"(?: (?:window|app|application|program))$","");
    static string Clean(string s)=>s==""?"":Regex.Replace(Regex.Replace(s,"^(?:the|my|an?) | over there$",""),"^(?:another|different|external)\\b","other");

    /// <summary>What this is inside a longer request. Null when it asks first, or when only a look at the open windows can tell whether it is a window at all.</summary>
    internal PartKind? InList=>Kind is Do.Close or Do.OneClose || What!=""?null:Kind is Do.Move or Do.Full or Do.Fill or Do.Snap?PartKind.Front:PartKind.Windows;
    internal bool Reads=>Kind is Do.List or Do.Where;
}

public static partial class Desktop
{
    /// <summary>The screen that was said. "The other one" of three is the next one to the right of where the window is.</summary>
    static Monitor? Panel_(string said,Monitor[] screens,Monitor? now)
    {
        if(said.StartsWith("other") || said.StartsWith("second")){
            var row=screens.OrderBy(s=>s.Bounds.X).ThenBy(s=>s.Bounds.Y).ToArray();
            var from=now??screens.FirstOrDefault(s=>s.Primary);int i=Array.IndexOf(row,from);
            if(screens.Length>2 && i>=0 && said.StartsWith("other"))return row[(i+1)%row.Length];
        }
        return SelectMonitor(Regex.IsMatch(said,"^(?:one|two|three|four)$")?"screen "+said:said,screens,now);
    }
    /// <summary>"left screen", "middle screen" where the screens stand in a row, otherwise their number.</summary>
    internal static string ScreenName(Rectangle at)=>ScreenName(at,Monitors().Select(m=>m.Bounds).ToArray());
    internal static string ScreenName(Rectangle at,Rectangle[] all)
    {
        var row=all.OrderBy(b=>b.X).ToArray();int i=Array.IndexOf(row,at);
        bool inRow=row.Zip(row.Skip(1),(a,b)=>b.X>=a.Right-40 && Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top)>0).All(x=>x);
        if(i<0 || all.Length<2)return "screen";
        if(inRow && all.Length<4)return i==0?"left screen":i==row.Length-1?"right screen":"middle screen";
        return "display "+(Array.IndexOf(all,at)+1);
    }
    /// <summary>Ordinary windows of apps, the front one first. What can't be touched is left out and counted.</summary>
    static List<(WindowFact Fact,Monitor? On)> AppWindowList(out int kept)
    {
        var screens=Monitors();var found=new List<(WindowFact,Monitor?)>();kept=0;
        foreach(var h in Windows()){
            if((NativeStyle(h,-16)&0x20000)==0 || ReadWindow(h) is not {} f)continue;
            try{Check(h);}catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){if(!f.Min)kept++;continue;}
            found.Add((f,screens.FirstOrDefault(s=>s.Number==f.Screen)));
        }
        return found;
    }
    static bool Called(WindowFact f,string app){
        try{return f.App.Equals(app,StringComparison.OrdinalIgnoreCase) || AppWindows.NamesWindow(app,f.Program,Name(f.Handle),f.Class,f.Browser);}
        catch(InvalidOperationException){return false;}
    }
    static FoundWindow Found(WindowFact f)=>new(f.Handle,f.Process,f.Class,f.App,1,f.Browser);
    static string Names(IEnumerable<string> apps,bool every=false)
    {
        var all=apps.GroupBy(a=>a).Select(g=>g.Count()>1?g.Count()+" "+g.Key+" windows":g.Key).ToArray();
        return all.Length switch{0=>"",1=>all[0],_ when every || all.Length<=5=>string.Join(", ",all[..^1])+" and "+all[^1],_=>string.Join(", ",all[..4])+" and "+(all.Length-4)+" more"};
    }
    /// <param name="Reply">Set when there is nothing left to do.</param>
    /// <param name="Question">Set when a yes is needed first.</param>
    internal sealed record ScreenPlan(string? Reply,string? Question=null,Func<CancellationToken,Action,string>? Run=null,nint[]? Minimized=null,nint Window=0);

    /// <summary>Looks at the windows as they are now and says what the request comes to. It changes nothing.</summary>
    internal static ScreenPlan? PlanScreens(ScreenJob job,nint target)
    {
        nint one=0;
        var plan=PlanScreens(job,target,ref one);
        return plan?.Run==null?plan:plan with{Window=one};
    }
    /// <param name="one">The one window that the job is about.</param>
    static ScreenPlan? PlanScreens(ScreenJob job,nint target,ref nint one)
    {
        var screens=Monitors();
        var windows=AppWindowList(out int kept);
        var front=windows.FirstOrDefault(w=>w.Fact.Handle==target);
        Monitor? chosen=null;
        if(job.Screen!=""){
            if(screens.Length<2)return new("I only see one screen.");
            // For a window that is already named, "the other screen" is seen from there.
            var from=job.What==""?front.On:windows.FirstOrDefault(w=>Called(w.Fact,job.What)).On??front.On;
            chosen=job.Screen=="here"?screens.FirstOrDefault(s=>s.Bounds.Contains(System.Windows.Forms.Cursor.Position)):Panel_(job.Screen,screens,from);
            if(chosen==null)return null;
        }
        string on=chosen==null?"":ScreenName(chosen.Bounds);
        string left=kept==0?"":kept==1?" One protected window stays as it is.":$" {kept} protected windows stay as they are.";
        (WindowFact Fact,Monitor? On)? One(string app)=>windows.FirstOrDefault(w=>Called(w.Fact,app)) is {Fact:not null} w?w:null;
        switch(job.Kind){
            case ScreenJob.Do.List:
                var there=windows.Where(w=>!w.Fact.Min && w.On==chosen).Select(w=>w.Fact.App).ToArray();
                return new(there.Length==0?$"Nothing is open on the {on}.":$"On the {on}: {Names(there)}.");
            case ScreenJob.Do.Where:
                return One(job.What) is not {} seen?null:new(seen.Fact.App+(seen.Fact.Min?" is minimized.":screens.Length<2?" is on your only screen.":" is on the "+ScreenName(seen.On!.Bounds)+"."));
            case ScreenJob.Do.Minimize or ScreenJob.Do.Close or ScreenJob.Do.Gather:
                bool closes=job.Kind==ScreenJob.Do.Close,gathers=job.Kind==ScreenJob.Do.Gather;
                if(job.But!="" && job.But!="this" && One(job.But)==null)return new($"I don’t see {job.But} open, so I left everything as it is.");
                if(job.But=="this" && front.Fact==null)return new("Click the window that should stay first, then ask again.");
                var those=windows.Where(w=>(closes || !w.Fact.Min) && (gathers?w.On!=chosen:chosen==null || w.On==chosen) &&
                    !(job.But=="this"?w.Fact.Handle==target:job.But!="" && Called(w.Fact,job.But))).Select(w=>w.Fact).ToArray();
                if(those.Length==0)return new((gathers?$"Everything is on the {on} already.":chosen!=null?$"No window is open on the {on}.":"No other window is open.")+left);
                // A yes to closing can't be taken back, so its question leaves no window out.
                string names=Names(those.Select(f=>f.App),closes);
                if(closes)return new(null,(those.Length==1?$"Close {names}?":$"Close {those.Length} windows: {names}?")+(those.Any(f=>f.Browser)?" All their tabs close, too.":""),(ct,guard)=>{
                    var stayed=new List<string>();int gone=0;
                    foreach(var f in those){
                        ct.ThrowIfCancellationRequested();
                        string said;try{said=ApplyNamed(new("close",f.App,null,f.Handle),Found(f),ct,guard).Reply;}catch(InvalidOperationException e){said=e.Message;}
                        if(said.StartsWith("Closed ",StringComparison.Ordinal))gone++;else stayed.Add(f.App);
                    }
                    return (gone==0?"":gone==1?"Closed one window.":$"Closed {gone} windows.")+(stayed.Count==0?"":$" {Names(stayed)} didn’t close yet. It may be asking you something.")+left;
                });
                if(gathers)return new(null,null,(ct,guard)=>{
                    var not=new List<string>();int moved=0;
                    foreach(var f in those.Reverse()){
                        ct.ThrowIfCancellationRequested();guard();
                        string said;try{said=Place(f.Handle,"display "+chosen!.Number,ct);}catch(InvalidOperationException e){said=e.Message;}
                        if(said.StartsWith("Moved",StringComparison.Ordinal))moved++;else not.Add(f.App);
                    }
                    return (moved==0?"":moved==1?$"Moved {names} to the {on}.":$"Moved {moved} windows to the {on}.")+(not.Count==0?"":$" {Names(not)} didn’t move.")+left;
                });
                return new(null,null,(ct,guard)=>{
                    guard();
                    foreach(var f in those)ShowWindowAsync(f.Handle,6);
                    bool all=Until(()=>those.All(f=>IsIconic(f.Handle)),1500,ct);
                    return (all?those.Length==1?$"Minimized {names}.":$"Minimized {those.Length} windows. Say “bring everything back” to undo it.":$"{Names(those.Where(f=>!IsIconic(f.Handle)).Select(f=>f.App))} didn’t minimize.")+left;
                },[..those.Select(f=>f.Handle)]);
            case ScreenJob.Do.Swap:
                WindowFact a,b;
                if(job.What!=""){
                    string[] apps=job.What.Split('|');
                    if(One(apps[0]) is not {} first || One(apps[1]) is not {} second)return null;
                    (a,b)=(first.Fact,second.Fact);
                }else{
                    // The two that can be seen best: the front one of two different screens, else the two in front.
                    var open=windows.Where(w=>!w.Fact.Min).ToArray();
                    if(open.Length<2)return new("I need two open windows for that.");
                    var me=front.Fact!=null && !front.Fact.Min?front:open[0];
                    var other=open.FirstOrDefault(w=>w.Fact.Handle!=me.Fact.Handle && w.On!=me.On);
                    if(other.Fact==null)other=open.First(w=>w.Fact.Handle!=me.Fact.Handle);
                    (a,b)=(me.Fact,other.Fact);
                }
                if(a.Handle==b.Handle)return new("Those are the same window, so I moved nothing.");
                return new(null,null,(ct,guard)=>Trade(a,b,ct,guard));
            default:
                nint h=target;string app="the window";
                if(job.What!=""){
                    if(One(job.What) is not {} named)return AppWindows.Programs.ContainsKey(job.What) || Apps.Has(job.What)?new((Apps.CanonicalName(job.What)??job.What)+" isn’t open."):null;
                    (h,app)=(named.Fact.Handle,named.Fact.App);
                }else if(job.Kind>=ScreenJob.Do.OneMinimize){
                    if(windows.FirstOrDefault(w=>!w.Fact.Min && w.On==chosen) is not {Fact:not null} top)return new($"No window is open on the {on}.");
                    (h,app)=(top.Fact.Handle,top.Fact.App);
                }else if(front.Fact==null)return new("Click the window you mean first, then ask again.");
                else app=front.Fact.App;
                var it=windows.First(w=>w.Fact.Handle==h).Fact;one=h;
                string? act=job.Kind switch{ScreenJob.Do.OneMinimize=>"minimize",ScreenJob.Do.OneClose=>"close",ScreenJob.Do.OneMaximize=>"maximize",ScreenJob.Do.OneRestore=>"restore",_=>null};
                if(act!=null)return new(null,act=="close"?CloseQuestion(it.App,1,it.Browser):null,(ct,guard)=>ApplyNamed(new(act,it.App,null,h),Found(it),ct,guard).Reply,act=="minimize"?[h]:null);
                if(job.Kind==ScreenJob.Do.Move)return new(null,null,(ct,guard)=>{
                    if(!it.Min && Dominant(screens,Bounds(h))==chosen)return $"{app} is on the {on} already.";
                    if(FillsScreen(h))return $"{app} is in full screen. Leave full screen first.";
                    if(IsIconic(h)){guard();ShowWindowAsync(h,9);if(!Until(()=>!IsIconic(h),900,ct))return $"Windows didn’t bring {app} back.";}
                    guard();string said=Dominant(screens,Bounds(h))==chosen?"Moved":Place(h,"display "+chosen!.Number,ct);
                    if(said.StartsWith("Moved",StringComparison.Ordinal) && job.Screen=="here")SetForegroundWindow(h);
                    return said.StartsWith("Moved",StringComparison.Ordinal)?$"Moved {app} to the {on}.":said;
                });
                if(job.Kind==ScreenJob.Do.Snap)return new(null,null,(ct,guard)=>{
                    var work=System.Windows.Forms.Screen.FromRectangle(chosen!.Bounds).WorkingArea;
                    return PutAt(h,work,job.At,ct,guard)??$"{app} is on the {job.At}{(job.At.Contains(' ')?"":" half")} of the {on}.";
                });
                return new(null,null,(ct,guard)=>{
                    bool film=job.Kind is ScreenJob.Do.Full or ScreenJob.Do.OneFull;
                    // Only browsers go in and out with F11. Any other window fills the screen when it is maximized.
                    var keys=film && it.Browser?ReadKeyTarget(h):null;
                    bool was=FillsScreen(h),stays=chosen==null || job.Kind==ScreenJob.Do.OneFull || Dominant(screens,Bounds(h))==chosen;
                    if(was && stays)return $"{app} is in full screen there already.";
                    var f11=new KeyRequest("F11",122);
                    if(was){
                        if(!it.Browser)return $"{app} is in full screen. Leave full screen first.";
                        ToFullScreen(f11,keys??ReadKeyTarget(h),true,ct,guard);
                        if(FillsScreen(h))return $"{app} didn’t leave full screen, so I couldn’t move it.";
                    }
                    if(!stays){
                        if(IsIconic(h)){ShowWindowAsync(h,9);if(!Until(()=>!IsIconic(h),900,ct))return $"Windows didn’t bring {app} back.";}
                        guard();string said=Place(h,"display "+chosen!.Number,ct);
                        if(!said.StartsWith("Moved",StringComparison.Ordinal))return said;
                    }
                    if(keys!=null){
                        string said=ToFullScreen(f11,ReadKeyTarget(h),false,ct,guard);
                        return FillsScreen(h)?$"{app} is in full screen on the {on}.":said;
                    }
                    ShowWindowAsync(h,3);
                    return Until(()=>IsZoomed(h),1500,ct)?$"{app} fills the {on}.":$"I moved {app} to the {on}, but it didn’t get bigger.";
                });
        }
    }
    /// <summary>Each window goes where the other one is, with that size, and stays maximized only if the other was.</summary>
    static string Trade(WindowFact a,WindowFact b,CancellationToken ct,Action guard)
    {
        Check(a.Handle);Check(b.Handle);guard();
        if(FillsScreen(a.Handle) || FillsScreen(b.Handle))return "One of them is in full screen. Leave full screen first.";
        var (one,two)=(Spot_(a.Handle),Spot_(b.Handle));
        bool Move(nint h,(Rectangle At,bool Max) to){
            if(IsZoomed(h) || IsIconic(h)){ShowWindowAsync(h,9);if(!Until(()=>!IsZoomed(h) && !IsIconic(h),900,ct))return false;}
            SetWindowPos(h,0,to.At.X,to.At.Y,to.At.Width,to.At.Height,0x14);
            // A screen with another scale changes the size on the way in.
            Until(()=>Bounds(h)==to.At,250,ct);
            if(Bounds(h)!=to.At)SetWindowPos(h,0,to.At.X,to.At.Y,to.At.Width,to.At.Height,0x14);
            if(to.Max)ShowWindowAsync(h,3);
            return Until(()=>to.Max?IsZoomed(h):Math.Abs(Bounds(h).X-to.At.X)<40 && Math.Abs(Bounds(h).Y-to.At.Y)<40,900,ct);
        }
        return Move(a.Handle,two) & Move(b.Handle,one)?$"Swapped {a.App} and {b.App}.":"One of the windows didn’t move all the way.";
    }
    static (Rectangle At,bool Max) Spot_(nint h)
    {
        var now=Bounds(h);if(!IsZoomed(h))return (now,false);
        // Inside the same screen, so that it is maximized there and not next door.
        var work=System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
        return (new(work.X+work.Width/8,work.Y+work.Height/8,work.Width*3/4,work.Height*3/4),true);
    }
    /// <summary>Brings back only what was minimized together a moment ago.</summary>
    internal static string? BringBack(nint[] those,CancellationToken ct,Action guard)
    {
        var still=those.Where(h=>Candidate(h) && IsIconic(h)).ToArray();
        if(still.Length==0)return null;
        guard();foreach(var h in still.Reverse())ShowWindowAsync(h,9);
        return Until(()=>still.All(h=>!IsIconic(h)),1500,ct)?still.Length==1?"It’s back.":$"{still.Length} windows are back.":"Some windows didn’t come back.";
    }
}

public partial class Popup
{
    (nint[] Windows,long Time) minimizedTogether=([],0);
    // Null when the words are about something else, or name a window that isn't there under that name.
    async Task<string?> ScreenJobTurn(string q,IntPtr target,CancellationToken token)
    {
        if(DesktopRequest.Read(q)==false && minimizedTogether is {Windows.Length:>0} last && Environment.TickCount64-last.Time is >=0 and <600000 && Navigate.IsChecked==true){
            await TaskCheckpoint(token);RequireReadyToDispatch();
            minimizedTogether=([],0);
            if(await Task.Run(()=>Desktop.BringBack(last.Windows,token,RequireReadyToDispatch),token) is {} back)return back;
        }
        if(ScreenJob.Read(q) is not {} job || WindowsControl.OnlyAsks(q) && !job.Reads || Intent.IsDiscussion(q) && !job.Reads)return null;
        return await RunScreens(job,q,target,token);
    }
    /// <summary>The only place that moves these windows. A test that must not touch Windows replaces it.</summary>
    async Task<string?> RunScreens(ScreenJob job,string q,IntPtr target,CancellationToken token)
    {
        if(job.Kind==ScreenJob.Do.Pair)return await Everyday(q,null,"Put the two windows side by side?","Continue",ct=>RunSystem(job.What==""?new(SystemJob.Do.Pair,"last"):new(SystemJob.Do.Pair,"named",job.What),q,target,ct),token);
        var plan=await Task.Run(()=>Desktop.PlanScreens(job,target),token).WaitAsync(TimeSpan.FromSeconds(5),token);
        if(plan==null || plan.Reply!=null)return plan?.Reply;
        return await Everyday(q,plan.Question,job.Kind+"?","Continue",async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Arranging windows");
            if(plan.Window!=0)Notice(plan.Window); // "It" and "undo that" afterwards are about this window.
            Task<string> Run()=>Task.Run(()=>plan.Run!(ct,RequireReadyToDispatch),ct);
            // What was minimized comes back another way, and what was closed doesn't.
            string said=plan.Minimized!=null || job.Kind is ScreenJob.Do.Close or ScreenJob.Do.OneClose?await Run():await Rearranging(target,ct,Run);
            if(plan.Minimized!=null)minimizedTogether=(plan.Minimized,Environment.TickCount64);
            return said;
        },token);
    }
}
