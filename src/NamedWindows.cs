using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

/// <summary>Move, minimize, maximize, restore, show or close an open app by its name, even when another app is in front.</summary>
public static partial class Desktop
{
    internal sealed record NamedWindow(string Kind,string App,string? Display=null,nint Window=0,bool Sure=false,System.Drawing.Point? At=null,string? Ask=null);
    internal static NamedWindow? NamedWindowGoal(string q)
    {
        if(q.Length>120 || Intent.IsDiscussion(q) || q.IndexOfAny(['"','“','”'])>=0)return null;
        string s=Words(Actions.CommandText(q).Replace("+"," plus "));
        s=Regex.Replace(s,@"^(?:(?:um+|uh+|please|just|can you|could you|would you|let s|go ahead and|i want to|i want you to) )+| (?:please|for me|now|right now|thanks)$","");
        if(Regex.IsMatch(s,@"\b(?:then|or|not|don t|never|except|without|unless|if|instead|all|every|everything|both|other windows?|tabs?|folder|file)\b"))return null;
        string? display=null;
        var place=Regex.Match(s,@"^(?:move|bring|put|send|shift|drag|throw) (?<app>.+?)(?: over)? (?:to|onto|on) (?<display>(?:the |my )?(?:[a-z0-9]+ ){0,2}(?:screen|monitor|display|laptop)(?: (?:number )?[a-z0-9]+)?)$");
        string kind,app;
        if(place.Success && RequestedMonitor(place.Groups["display"].Value)!=null){
            kind="move";app=place.Groups["app"].Value;display=Regex.Replace(place.Groups["display"].Value,"^(?:the|my) ","");
        }
        else if(Regex.Match(s,@"^(?:bring|get|pull) (?<app>.+?) (?:back )?to the front$") is {Success:true} front){kind="show";app=front.Groups["app"].Value;}
        else if(Regex.Match(s,@"^(?<do>minimi[sz]e|maximi[sz]e|restore|close|quit|exit|shut) (?:out of )?(?<app>.+?)(?: down)?$") is {Success:true} change){
            kind=change.Groups["do"].Value[..3] switch{"min"=>"minimize","max"=>"maximize","res"=>"restore",_=>"close"};
            app=change.Groups["app"].Value;
        }
        else return null;
        app=Regex.Replace(Regex.Replace(app,@"^(?:(?:the|my) )+",""),@"(?: (?:window|app|application|program))+$","");
        // "Close Command and Conquer". Any other "and" is a second request.
        if(Regex.IsMatch(app,@"\band\b") && !(Apps.CatalogReady && Apps.Has(app)))return null;
        if(app.Length<2 || app.Split(' ').Length>4 || Regex.IsMatch(app,@"^(?:it|this|that|them|these|those|down|off|up|(?:down|off) .*|full ?screen.*|window|browser|app|application|program|settings|(?:this|that|current|active|open|last|minimi[sz]ed) .*)$"))return null;
        return new(kind,app,display);
    }
    internal sealed record FoundWindow(nint Handle,uint Process,string Class,string Name,int Count,bool Browser);
    // Null when the words do not name an app at all, so other routes can try.
    internal static (FoundWindow? Window,string? Missing)? FindNamed(NamedWindow request)
    {
        if(Exactly(request) is {} exact)return (exact,null);
        var hits=new List<(nint H,uint Pid,string Type,bool Browser)>();
        // EnumWindows lists the front window first.
        foreach(var h in Windows())
        {
            try{
                GetWindowThreadProcessId(h,out uint pid);
                string process=ProcessName(pid),type=AutomationClass(h);
                bool browser=Browser(h);
                if(AppWindows.NamesWindow(request.App,process,Name(h),type,browser) || ProgramNamed(request.App,pid))hits.Add((h,pid,type,browser));
            }catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        }
        string label=Apps.CanonicalName(request.App) ?? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(request.App);
        if(hits.Count>0)return (new(hits[0].H,hits[0].Pid,hits[0].Type,label,hits.Count,hits[0].Browser),null);
        return AppWindows.Programs.ContainsKey(request.App) || Apps.Has(request.App)?(null,label+" isn’t open."):null;
    }
    /// <summary>The open window whose name sounds like the one that was said, and a plain answer when it said "window" or "app"
    /// and none does. Null for something inside a program, such as "close the sidebar".</summary>
    internal static (FoundWindow? Window,string? Missing)? CloseByEar(NamedWindow request,string q)
    {
        var open=AppWindowList(out _).Select(w=>w.Fact).ToArray();
        if(CloseName.Heard(request.App,open.Select(o=>o.App).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()) is {} name){
            var same=open.Where(o=>o.App.Equals(name,StringComparison.OrdinalIgnoreCase)).ToArray();var f=same[0];
            return (new(f.Handle,f.Process,f.Class,f.App,same.Length,f.Browser),null);
        }
        return Regex.IsMatch(Words(Actions.CommandText(q)),@"\b(?:window|app|application|program)\b")?(null,"I don’t see an open window called “"+request.App+"”."):null;
    }
    internal static string CloseQuestion(string name,int count,bool browser)=>
        (count>1?$"Close the front {name} window? {count} are open.":$"Close {name}?")+(browser?AllTabs:"");
    internal const string AllTabs=" All tabs in that window will close.";
    static void SameWindow(FoundWindow w,bool closes)
    {
        if(!Candidate(w.Handle) || (closes?CheckToClose(w.Handle):Check(w.Handle))!=w.Process || AutomationClass(w.Handle)!=w.Class)throw Error("That window changed. I left it alone.");
    }
    internal static WindowOutcome ApplyNamed(NamedWindow request,FoundWindow w,CancellationToken ct,Action guard)
    {
        var h=w.Handle;
        SameWindow(w,request.Kind=="close");ct.ThrowIfCancellationRequested();guard();
        bool Wait(Func<bool> done){
            for(int i=0;i<30;i++){if(done())return true;if(ct.WaitHandle.WaitOne(50))ct.ThrowIfCancellationRequested();}
            return false;
        }
        switch(request.Kind)
        {
            case "close":
                // A second request would answer "Leave site?" for the person.
                if(w.Browser){h=BrowserWindow(h);if(BrowserAsks(h))return new(TabAsks);}
                if(!RequestClose(h,0x10,0,0))return new("Windows declined to close "+w.Name+".");
                // An app may ask about unsaved work, so an open window is not a failure.
                return new(Wait(()=>!IsWindowVisible(h) || !Candidate(h))?"Closed "+w.Name+".":"I asked "+w.Name+" to close. It may be waiting for you.");
            case "minimize":
                if(IsIconic(h))return new(w.Name+" is already minimized.");
                ShowWindowAsync(h,6);
                return Wait(()=>IsIconic(h))?new("Minimized "+w.Name+".",new(h,w.Process,w.Class,Environment.TickCount64)):new("I couldn’t verify that "+w.Name+" was minimized.");
            case "maximize":
                // Windows can keep another app in front. Making this one larger doesn’t need the keyboard.
                try{Focus(h);}catch(InvalidOperationException e) when(StopReasons.Of(e)==StopReason.WindowsRefused){}
                ct.ThrowIfCancellationRequested();
                ShowWindowAsync(h,3);
                return new(Wait(()=>IsZoomed(h))?"Maximized "+w.Name+".":"I couldn’t verify that "+w.Name+" was maximized.");
            case "restore":
                bool hidden=IsIconic(h);
                Focus(h);
                if(!hidden && IsZoomed(h))ShowWindowAsync(h,9);
                return new(Wait(()=>!IsIconic(h) && (hidden || !IsZoomed(h)))?"Restored "+w.Name+".":"I couldn’t verify that "+w.Name+" was restored.");
            case "show":
                Focus(h);return new("Brought "+w.Name+" to the front.");
            default:
                if(IsIconic(h)){ShowWindowAsync(h,9);if(!Wait(()=>!IsIconic(h)))return new("Windows did not restore "+w.Name+".");}
                return new(Place(h,"move it to the "+request.Display,ct,request.At));
        }
    }
    // "Open a new tab" is one shortcut in a browser. It is never a control called "a new".
    internal static bool NewTabGoal(string q)=>!Intent.IsDiscussion(q) &&
        Regex.IsMatch(Words(Actions.CommandText(q)),@"^(?:(?:open|make|create|start|add|give me|get me) (?:up )?)?(?:(?:a|another|one more) )?(?:(?:new|blank|empty|another) )(?:browser |chrome |edge )?tab(?: please| for me)?$|^(?:open|make|create|start|add|give me|get me) (?:up )?(?:another|one more) (?:browser )?tab$");
}
/// <summary>Which open window belongs to a spoken app name. Pure text rules.</summary>
internal static class AppWindows
{
    static string Plain(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    // The program names behind common spoken names. Everything else is compared with the installed
    // app list, the program's own name and the app name at the end of the window title.
    internal static readonly Dictionary<string,string[]> Programs=new(){
        ["chrome"]=["chrome"],["google chrome"]=["chrome"],["edge"]=["msedge"],["microsoft edge"]=["msedge"],["firefox"]=["firefox"],["brave"]=["brave"],["opera"]=["opera"],["vivaldi"]=["vivaldi"],
        ["word"]=["winword"],["microsoft word"]=["winword"],["excel"]=["excel"],["microsoft excel"]=["excel"],["powerpoint"]=["powerpnt"],["microsoft powerpoint"]=["powerpnt"],
        ["outlook"]=["outlook","olk"],["teams"]=["ms-teams","teams"],["microsoft teams"]=["ms-teams","teams"],["paint"]=["mspaint"],["notepad"]=["notepad"],
        ["file explorer"]=["explorer"],["explorer"]=["explorer"]};
    internal static bool NamesWindow(string app,string process,string title,string type,bool browser)
    {
        if(process=="explorer" && type!="CabinetWClass")return false;
        if(Programs.TryGetValue(app,out var programs))return programs.Contains(process);
        if(Plain(process).Replace(" ","")==app.Replace(" ",""))return true;
        // A page can be called anything, so a browser is never matched by its title.
        return !browser && Plain(Regex.Split(title,@"\s[-–—|]\s")[^1])==app;
    }
}
public partial class Popup
{
    const string AllTabs=Desktop.AllTabs;
    // Said on the first card already, so the close needs no second question about it.
    static bool ClosesTabs(string q)=>Desktop.NamedWindowGoal(q) is {Kind:"close",App:"chrome" or "google chrome" or "edge" or "microsoft edge" or "firefox" or "brave" or "opera" or "vivaldi"};
    sealed record NamedAsk(Desktop.NamedWindow Request,Desktop.FoundWindow Window,string Question)
    {
        internal string Program{get;init;}="";
        /// <summary>Something that runs in it could be lost: a recording, a call, a game, a job. A program nobody listed counts too.</summary>
        internal bool Loses=>Request.Kind=="close" && !CloseRequest.LosesNothing(Program);
    }
    async Task<string?> NamedWindowTurn(string q,IntPtr target,CancellationToken token,bool click=false)
    {
        if(Navigate.IsChecked==true && Desktop.NewTabGoal(q)){
            var browser=Desktop.Browser(target)?target:0;
            // Explorer and Notepad have their own new tab button. Leave those to the visible controls.
            if(browser==0){
                browser=await Task.Run(()=>BrowserForTab(target,token),token);
                if(browser==0)return null;
            }
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Navigating");
            return await Task.Run(()=>Desktop.NavigateSeen(browser,"new tab",token),token);
        }
        if(WindowsControl.OnlyAsks(q) || Desktop.NamedWindowGoal(q) is not {} request)return null;
        return await NamedWindowStep(q,request,target,token,click,named:!reworded);
    }
    // A player or another program without tabs is in front: the new tab belongs to the one browser that is open. 0 leaves it to the controls in view.
    static IntPtr BrowserForTab(IntPtr front,CancellationToken token)
    {
        try{
            if(front!=0 && (Regex.IsMatch(Desktop.ProcessOf(front),"^(?:explorer|notepad|notepad\\+\\+|windowsterminal|code|devenv|figma)$",RegexOptions.IgnoreCase) || Desktop.FindNamed(front,new NamedPress(["new tab","add tab"],null,""),token)!=null))return 0;
            return Desktop.BrowserTarget(front);
        }catch(Exception e)when(e is InvalidOperationException or System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException or ArgumentException){return 0;}
    }
    // Target is the window in front, which has its own close route. 0 when the request already says which window it means.
    async Task<string?> NamedWindowStep(string q,Desktop.NamedWindow request,IntPtr target,CancellationToken token,bool click=false,bool named=false)
    {
        var found=await Task.Run(()=>Desktop.FindNamed(request),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        // A close never goes to the AI model as a click. A window whose name was heard slightly wrong is found by its sound.
        if(found==null && request.Kind=="close"){
            found=await Task.Run(()=>Desktop.CloseByEar(request,q),token).WaitAsync(TimeSpan.FromSeconds(4),token);
            named=named && found?.Window is {} heardAs && heardAs.Name.Equals(request.App,StringComparison.OrdinalIgnoreCase); // Not quite the name: it is asked.
        }
        if(found is not {} result)return null;
        if(result.Window is not {} window)return result.Missing;
        // The app in front already has its own close route.
        if(request.Kind=="close" && window.Handle==target && Desktop.CloseGoal(Actions.CommandText(q).ToLowerInvariant())!=null)return null;
        // It is clear which window is meant, and its app asks about unsaved work itself. "Close Spotify" with one Spotify open is as clear.
        if(named && request.Kind=="close" && !request.Sure && window.Count==1 && !window.Browser && ClearlyNamed(q,request.App) && await Task.Run(()=>Desktop.ReadWindow(window.Handle),token) is {} known && CloseRequest.Safe(known.Program))request=request with{Sure=true};
        string program=request.Kind=="close"?await Task.Run(()=>Desktop.ReadWindow(window.Handle)?.Program??"",token):"";
        // One window, asked about once already: "Close Discord?" and a yes.
        if(request.Kind=="close" && !request.Sure && window.Count==1 && (!window.Browser || ClosesTabs(q)) && AgreedTo(q,program))request=request with{Sure=true};
        string question=request.Kind=="close" && !request.Sure?Desktop.CloseQuestion(window.Name,window.Count,window.Browser):request.Ask??"";
        if(Navigate.IsChecked!=true)
            await Review(q,question!=""?question:char.ToUpperInvariant(request.Kind[0])+request.Kind[1..]+" "+window.Name+(request.Display==null?"":" to "+Conversation.Place(request.Display))+"?","Continue",token);
        else if(question!=""){
            Ask(new(null,0,null,false,new(request,window,question){Program=program}),45);
            return question;
        }
        // Nothing else asks before this one closes, and the name came as an answer over another app's sound.
        else if(click && request.Kind=="close")await Review(q,"Close "+window.Name+"?","Close",token,true);
        return await RunNamedWindow(new(request,window,question),token);
    }
    // The request is only that, with the app's own name in it. A longer sentence, a question or a correction still asks.
    bool reworded; // "Close it" and "Word too" were filled in from the talk before. Those may be about another window.
    static bool ClearlyNamed(string q,string app)=>Regex.IsMatch(Actions.CommandText(q).Trim().TrimEnd('.','!'),"^(?:(?:please|now|okay|ok|and|then|can you|could you|go ahead and) )*(?:close|quit|exit|shut)(?: down)? (?:the |my )?"+Regex.Escape(app)+"(?: (?:app|window|now|please))*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    async Task<string> RunNamedWindow(NamedAsk ask,CancellationToken token)
    {
        await TaskCheckpoint(token);
        State(2,"Adjusting window");Notice(ask.Window.Handle);
        var result=await Task.Run(()=>Desktop.ApplyNamed(ask.Request,ask.Window,token,RequireReadyToDispatch),token);
        if(result.Last!=null)recentMinimized=result.Last;
        return result.Reply;
    }
}
