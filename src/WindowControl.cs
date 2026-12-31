using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    internal sealed record WindowRequest(string Kind,bool BrowserOnly,bool Previous=false,bool Current=false,string? App=null);
    // "Maximize this tab" means its containing window. Browsers use a different
    // operation for closed tabs. Never infer Ctrl+Shift+T from "restore it".
    internal static WindowRequest? WindowGoal(string q){
        if(q.Length>250 || Intent.IsDiscussion(q))return null;
        var s=Words(Actions.CommandText(q));
        s=Regex.Replace(s,@"^(?:(?:um+|uh+|actually|i mean|could we|can we|could you|please|just|let s|would you mind|do you mind|mind|i want to|i d like to) )+","");
        s=Regex.Replace(s,@" (?:again|please|for me|right now|thanks)$","");
        if(Regex.IsMatch(s,@"\b(?:never|don t|do not|without|unless|if|or|and|then|except|cancel|stop|instead of|other)\b"))return null;
        if(Regex.IsMatch(s,@"^(?:(?:recover|reopen|re open|restore|bring back|get back|undo closing|open|show me) (?:my |the |that )?(?:(?:(?:most )?recently |last |latest |just )?closed (?:browser )?tab|(?:last )?(?:browser )?tab (?:that )?(?:i|we|you) (?:just |accidentally )?(?:closed|shut(?: down)?))|(?:reopen|re open|recover) (?:the |my )?(?:last |previous )?(?:browser )?tab|(?:bring|get) (?:the |my |that )?(?:last closed tab|tab (?:i|we|you) (?:just )?closed) back|undo (?:that |the )?tab close)$"))
            return new("reopen",true);
        s=Regex.Replace(s,@"^(maximi[sz]e|minimi[sz]e|restore)(?: \1)+\b","$1");
        s=Regex.Replace(s,@"^(maximi[sz]|minimi[sz]|restor)ing\b","$1e");
        s=Regex.Replace(s,@"^(?:(?:no|not) full ?screen )(?=maximi[sz]e )| (?:not|no) full ?screen$","");
        string? app=null;
        var named=Regex.Match(s,@"^(?:maximi[sz]e|minimi[sz]e|restore|unmaximi[sz]e|unminimi[sz]e) (?:(?:the|my|this|current) )*(?<app>google chrome|chrome|edge|microsoft edge|firefox|brave|opera|vivaldi)(?: window| tab)?$");
        if(named.Success){
            app=named.Groups["app"].Value switch{ "google chrome"=>"chrome", "edge" or "microsoft edge"=>"msedge",var other=>other };
            s=s.Split(' ')[0]+" the browser";
        }
        const string item=@"(?:(?:(?:this|my|that|the|current|active|open|browser) ){0,3}(?:window|browser|tab|app|application)|it|this|that|this one|that one)";
        bool browser=Regex.IsMatch(s,@"\b(?:tab|browser)\b");
        if(Regex.IsMatch(s,@"^(?:maximi[sz]e(?: "+item+@")?|make "+item+@" (?:as big as possible|fill the screen|maximi[sz]ed)|expand (?:this |the |my )?(?:browser )?window(?: to fill the screen)?|fill the screen with (?:this|the) window)$"))return new("maximize",browser,App:app);
        if(Regex.IsMatch(s,@"^(?:minimi[sz]e(?: "+item+@")?|(?:send|put|move) "+item+@" (?:down )?(?:to|on) (?:the )?task ?bar|hide (?:the |my |this )?(?:browser )?window)$"))return new("minimize",browser,App:app);
        if(Regex.IsMatch(s,@"^(?:(?:restore|show|bring back|recover|open) (?:the |my |that |last |previous )*(?:minimi[sz]ed (?:window|app|browser|tab)|(?:window|app|browser|tab) (?:that )?(?:we|you|i) (?:just )?minimi[sz]ed)|(?:bring|get|put) (?:it|that window|the window|the browser|the tab) back(?: up)?|unminimi[sz]e(?: "+item+@")?)$"))
            return new("restore",browser,true,App:app);
        if(Regex.IsMatch(s,@"^(?:restore(?: down)?(?: "+item+@")?|unmaximi[sz]e(?: "+item+@")?|(?:restore|put|return|bring|take|make) "+item+@"(?: back)? (?:to )?(?:its |the )?(?:original|normal|previous|regular)(?: size)?|make (?:this |the )?(?:window|browser) smaller)$"))
            return new("restore",browser,false,Regex.IsMatch(s,@"\b(?:down|normal|original|size|smaller|unmaximi[sz]e|current|active|this)\b"),app);
        return null;
    }

    // The open window of the named browser, when another app is in front.
    internal static (NamedWindow Request,FoundWindow Window)? Elsewhere(nint target,string kind,string app){
        if(target!=0 && Candidate(target) && ProcessName(Check(target))==app)return null;
        var named=new NamedWindow(kind,app switch{"chrome"=>"google chrome","msedge"=>"microsoft edge",_=>app});
        return FindNamed(named) is {Window:{} window}?(named,window):null;
    }

    internal sealed record WindowMemory(nint Handle,uint Process,string Class,long Time){
        internal bool Fresh(long now)=>now-Time is >=0 and <90000;
    }
    internal sealed record WindowOutcome(string Reply,WindowMemory? Last=null);
    internal static WindowOutcome ChangeWindow(nint target,WindowRequest request,WindowMemory? previous,CancellationToken ct,Action guard){
        ct.ThrowIfCancellationRequested();
        var idle=Measure();
        bool remembered=request.Kind=="restore" && !request.Current && previous!=null && previous.Fresh(Environment.TickCount64) &&
            IsIconic(previous.Handle) && (!request.BrowserOnly || Browser(previous.Handle));
        if(request.Previous && !remembered)return new("I don’t have a recent minimized window to restore.");
        var h=remembered?previous!.Handle:target;
        if(h==0 || !Candidate(h))return new("Which window do you mean?");
        var pid=Check(h);
        var type=AutomationClass(h);
        if(remembered && (previous!.Process!=pid || previous.Class!=type))return new("That window changed. I left it alone.");
        if(request.BrowserOnly && !Browser(h) || request.App!=null && ProcessName(pid)!=request.App)
            return new("Bring the browser window you mean to the front.",previous);
        if(request.Kind=="reopen")return new(ReopenTab(h,ct,guard));
        var before=(Min:IsIconic(h),Max:IsZoomed(h));
        var (cmd,done)=request.Kind switch{
            "maximize"=>(3,"Maximized the window."),
            "minimize"=>(6,"Minimized the window."),
            "restore"=>(9,"Restored the window."),
            _=>throw Error("Unknown window request.")
        };
        bool Reached()=>cmd switch{
            6=>IsIconic(h),
            3=>!IsIconic(h) && IsZoomed(h),
            // SW_RESTORE on a minimized maximized window restores maximized state.
            _=>!IsIconic(h) && (before.Min || !IsZoomed(h))
        };
        if(Reached())return new(cmd==6?"Already minimized.":cmd==3?"Already maximized.":"The window is already at its normal size.",previous);
        if((!remembered && Target(target)!=h) || Check(h)!=pid || AutomationClass(h)!=type || before!=(IsIconic(h),IsZoomed(h)))
            throw Error("The window changed. I stopped.");
        idle.RequireUnchanged();guard();ct.ThrowIfCancellationRequested();
        if(!ShowWindowAsync(h,cmd))throw Error("Windows declined that window change.");
        for(var i=0;i<32;i++){
            if(ct.WaitHandle.WaitOne(45))ct.ThrowIfCancellationRequested();
            if(!Reached())continue;
            if(ct.WaitHandle.WaitOne(90))ct.ThrowIfCancellationRequested();
            if(Reached() && Check(h)==pid && AutomationClass(h)==type)
                return new(done,cmd==6?new WindowMemory(h,pid,type,Environment.TickCount64):null);
        }
        return new("I requested the window change once but couldn’t verify it.");
    }

    // Snapshot only the browser tab strip, excluding tab widgets inside websites.
    static (string[] Keys,string Selected) TabStrip(nint h){
        // A new tab or start page has tabs above it too. Nothing inside the page is used.
        var page=TabPage(h);
        var tabs=StripTabs(Controls(AutomationElement.FromHandle(h),ControlType.TabItem).Where(t=>!t.Current.IsOffscreen),
            BoxOf,BoxOf(page));
        var selected=tabs.Where(t=>t.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is true).ToArray();
        return (tabs.Select(t=>string.Join(".",t.GetRuntimeId())).ToArray(),
            selected.Length==1?string.Join(".",selected[0].GetRuntimeId()):"");
    }
    internal static bool AddedSelectedTab(string[] before,string[] after,string active)=>
        !string.IsNullOrEmpty(active) && after.Length==before.Length+1 && after.Contains(active) &&
        !before.Contains(active) && before.SequenceEqual(after.Where(id=>id!=active));
    static string ReopenTab(nint h,CancellationToken ct,Action guard){
        BrowserFocus(h,ct);
        var idle=Measure();
        var original=TabStrip(h);
        if(original.Selected.Length==0)return "I couldn’t verify the active browser tab.";
        var check=TabStrip(h);
        if(check.Selected!=original.Selected || !original.Keys.SequenceEqual(check.Keys))throw Error("The browser tabs changed. I stopped.");
        RequireFocus(h);idle.RequireUnchanged();guard();ct.ThrowIfCancellationRequested();
        try{Send(Key(17),Key(16),Key(84),Key(84,2),Key(16,2),Key(17,2));}
        catch{Send(Key(84,2),Key(16,2),Key(17,2));throw;}
        var after=Measure();
        if(after.Window!=h)throw new InputTakeoverException("The browser lost focus after the reopen request. Check the tab before retrying.",StopReason.NotInFront);
        for(int i=0;i<32;i++){
            if(ct.WaitHandle.WaitOne(100))ct.ThrowIfCancellationRequested();
            after.RequireUnchanged();
            try{
                var current=TabStrip(h);
                if(!AddedSelectedTab(original.Keys,current.Keys,current.Selected))continue;
                if(ct.WaitHandle.WaitOne(110))ct.ThrowIfCancellationRequested();
                var stable=TabStrip(h);
                if(current.Selected==stable.Selected && current.Keys.SequenceEqual(stable.Keys)){
                    RequireFocus(h);after.RequireUnchanged();ct.ThrowIfCancellationRequested();
                    return "The browser reopened a tab.";
                }
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
        }
        return "I asked the browser to reopen the last closed tab once. I couldn’t verify a new tab.";
    }
}

public partial class Popup{
    Desktop.WindowMemory? recentMinimized;
    async Task<string> RunWindowGoal(Desktop.WindowRequest request,nint target,CancellationToken token,int traceId){
        predictions.Reset();
        State(2,request.Kind=="reopen"?"Recovering tab":"Adjusting window");
        Flow(traceId,"window "+request.Kind);
        await TaskCheckpoint(token);
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        var ct=deadline.Token;
        var last=recentMinimized;
        // "Maximize Chrome" names its window, so it doesn't have to be in front.
        if(request is {App:{} app,Kind:not "reopen"} && !(request.Kind=="restore" && last?.Fresh(Environment.TickCount64)==true) &&
            await Task.Run(()=>Desktop.Elsewhere(target,request.Kind,app),ct).WaitAsync(ct) is {} named)return await RunNamedWindow(new(named.Request,named.Window,""),token);
        Notice(request.Kind=="restore" && !request.Current && last?.Fresh(Environment.TickCount64)==true && Desktop.ReadWindow(last.Handle) is {Min:true}?last.Handle:target);
        var result=await Task.Run(()=>Desktop.ChangeWindow(target,request,last,ct,RequireReadyToDispatch),ct).WaitAsync(ct);
        token.ThrowIfCancellationRequested();
        recentMinimized=result.Last;
        return result.Reply;
    }
}
