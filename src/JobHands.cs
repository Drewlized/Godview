using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// How a repeated job finds and uses controls. Every press goes through Execute, so the usual
// checks for a covered, moved or changed control apply here too.
public static partial class Desktop{
    internal static List<IntPtr> JobWindows(string app)=>Windows().Where(h=>GetWindow4(h)==IntPtr.Zero && JobAppOf(h)?.App==app).ToList();
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindow")] static extern IntPtr GetWindowRaw(IntPtr h,uint relation);
    // Some old programs give every window an owner that nobody sees.
    internal static bool JobDialog(IntPtr h)=>!Browser(h) && GetWindow4(h) is var owner && owner!=IntPtr.Zero && IsWindowVisible(owner);
    static IntPtr GetWindow4(IntPtr h)=>GetWindowRaw(h,4); // The owner. A dialog has one.
    internal static string JobTitle(IntPtr h)=>Clean(Name(h),60);
    // The window of the same app that a step was shown in, when it can be used right now: the one behind a small window
    // that doesn't hold it up, or the small window behind the big one. 0 when there is none.
    internal static IntPtr JobOther(IntPtr h,ShownStep step){
        if(step.Box!=JobRules.Main)return Windows().Where(w=>w!=h && JobDialog(w) && JobAppOf(w)?.App==step.App && JobBox(w)==step.Box).ToArray() is [var only]?only:0;
        for(int i=0;i<4 && JobDialog(h);i++)h=GetWindow4(h);
        return h!=0 && !JobDialog(h) && IsWindowEnabled(h) && JobAppOf(h)?.App==step.App?h:0;
    }
    internal static IntPtr JobFront()=>GetForegroundWindow();
    internal static string JobProgram(IntPtr h){GetWindowThreadProcessId(h,out uint pid);return BrowserImage(pid);}

    sealed record JobTarget(View View,Item Item);
    internal static JobFound JobFind(IntPtr h,ShownStep step,CancellationToken token,Action<string> sight){
        InspectFor(h,"",out _);
        token.ThrowIfCancellationRequested();
        var view=RequireView(h);
        sight(JobRules.Hash(h+Name(h)+string.Join("|",view.Items.Select(i=>i.Kind+Named(i)))));
        if(step.Role=="MenuItem")JobOpenMenu(h,view);
        // The id is asked only for controls that could be the one.
        var items=view.Items.Where(i=>i.Kind==step.Role && (Named(i).Trim()==step.Name.Trim() || JobRules.Plain(Named(i))==JobRules.Plain(step.Name) || JobRules.Uncounted(Named(i))==JobRules.Uncounted(step.Name))).Take(40).ToArray();
        int at=JobRules.Pick(step,items.Select(i=>(i.Kind,Named(i),i.Element.Current.AutomationId??"")).ToArray(),i=>JobAround(h,items[i].Element,Named(items[i])).Near);
        if(at==-2)return new(JobSight.Many);
        if(at<0){
            if(view.Unusable.Any(u=>u.Off && JobRules.Plain(u.Label)==JobRules.Plain(step.Name)))return new(JobSight.Off);
            JobReveal(h,step);
            // One control with nearly the same name is only something to ask about.
            if(step.Do==JobDo.Open || step.Starts || view.Items.Where(i=>i.Kind==step.Role && JobRules.Alike(step.Role,step.Name,Named(i))).Take(2).ToArray() is not [var like])return new(JobSight.None);
            return Seen(like) with{Sight=JobSight.Near};
        }
        return Seen(items[at]);
        JobFound Seen(Item item){
            string? text=item.Kind is "Edit" or "ComboBox" && !item.Element.Current.IsPassword?JobText(item.Element,JobRules.MaxWords+1):null;
            string near=step.Place.Length==0 || step.Do==JobDo.Key?"":JobAround(h,item.Element,Named(item)).Near;
            return new(JobSight.One,Named(item),JobOn(item.Element),text,new JobTarget(view,item),step.Place.Length==0 || JobRules.SamePlace(step.Place,near)?null:near,Open:JobOpened(item.Element));
        }
    }
    // The window, its title without counts and signs for unsaved work, the control, and what is chosen or can be written in.
    // Two chats in one window differ only there.
    internal static string JobHere(IntPtr h,JobFound? found,string address){
        string title=Regex.Replace(JobRules.Uncounted(Name(h)),@"^\s*(?:\(\d+\+?\)|[*•●])\s*|\s*[*•●]\s*$","");
        var here=new List<string>{h.ToString(),title,address};
        try{
            if(found?.Handle is JobTarget t){
                var c=t.Item.Element.Current;
                here.Add(t.Item.Kind+"|"+Named(t.Item)+"|"+c.AutomationId+"|"+JobAround(h,t.Item.Element,Named(t.Item)).Near);
                int rows=0;
                foreach(var i in t.View.Items){
                    if(i.Kind is "Edit" or "Document")here.Add(Named(i));
                    else if(i.Kind is "ListItem" or "DataItem" or "TreeItem" or "TabItem" && rows++<60 && i.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s) && ((SelectionItemPattern)s).Current.IsSelected)here.Add(i.Kind=="TabItem"?TabName(Named(i)):Named(i)); // Chrome adds "Memory usage" to a tab's name.
                }
            }
        }catch(Exception e) when(JobGone(e)){here.Add(Guid.NewGuid().ToString());} // Can't be told, so it is asked again.
        return string.Join("\n",here);
    }
    internal static bool JobMenuOpen(IntPtr h)=>JobMenus(h).Count>0;
    // Only by the way that lets Godview's own stop key step aside.
    // Windows sometimes lets only the program that was used last change what is in front. Then the window can still
    // take the keyboard itself. False: it stays behind, and the person has to click it.
    // Windows counts that as input, so "input" says when it comes (false) and when it is over (true).
    internal static bool JobForward(IntPtr h,Action<bool> input){
        try{Focus(h);return true;}
        catch(InvalidOperationException e) when(StopReasons.Of(e)==StopReason.WindowsRefused){}
        input(false);
        try{AutomationElement.FromHandle(h).SetFocus();}catch(Exception e) when(JobGone(e)){}finally{input(true);}
        return SpinWait.SpinUntil(()=>GetForegroundWindow()==h && !IsIconic(h),500);
    }
    internal static void JobEscape(IntPtr h,Action<Action> escape)=>escape(()=>{RequireFocus(h);Send(Key(27),Key(27,2));});
    internal static void JobFold(IntPtr h){
        foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem)))
            if(a.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p) && ((ExpandCollapsePattern)p).Current.ExpandCollapseState==ExpandCollapseState.Expanded){((ExpandCollapsePattern)p).Collapse();return;}
    }
    // An old kind of menu is a window of its own. Windows can call it hidden when it is read through the app.
    static void JobOpenMenu(IntPtr h,View view){
        foreach(var menu in JobMenus(h)){
            var cache=new CacheRequest();
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.IsOffscreenProperty,AutomationElement.IsEnabledProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.ControlTypeProperty})cache.Add(p);
            using(cache.Activate())foreach(AutomationElement a in AutomationElement.FromHandle(menu).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem))){
                var c=a.Cached;string label=Clean(c.Name??"",72);
                if(label.Length==0 || c.IsOffscreen || c.BoundingRectangle.IsEmpty || view.Items.Any(i=>i.Kind=="MenuItem" && i.Rect==c.BoundingRectangle))continue;
                if(!c.IsEnabled){view.Unusable.Add((Clean(c.Name??"",300),true));continue;}
                view.Items.Add(new(a,"MenuItem",label,c.BoundingRectangle){Full=label.EndsWith('…')?Clean(c.Name??"",300):""});
            }
        }
    }
    static List<IntPtr> JobMenus(IntPtr h){
        var open=new List<IntPtr>();
        EnumWindows((w,_)=>{if(IsWindowVisible(w) && AutomationClass(w)=="#32768" && PopupOf(h,w))open.Add(w);return true;},IntPtr.Zero);
        return open;
    }
    // Scrolls to a control that exists further down. Scrolling changes nothing else.
    static void JobReveal(IntPtr h,ShownStep step){
        if(step.Name.Length==0)return;
        var type=new[]{ControlType.Button,ControlType.Hyperlink,ControlType.CheckBox,ControlType.RadioButton,ControlType.TabItem,ControlType.ListItem,ControlType.TreeItem,ControlType.DataItem,ControlType.ComboBox,ControlType.Edit,ControlType.SplitButton}
            .FirstOrDefault(t=>t.ProgrammaticName=="ControlType."+step.Role);
        if(type==null)return;
        var found=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,type),
            new PropertyCondition(AutomationElement.NameProperty,step.Name),new PropertyCondition(AutomationElement.IsOffscreenProperty,true)));
        if(found.Count==1 && found[0].TryGetCurrentPattern(ScrollItemPattern.Pattern,out var scroll))((ScrollItemPattern)scroll).ScrollIntoView();
    }
    static string JobNumber(JobFound found,out View view){
        var target=(JobTarget)found.Handle!;
        view=target.View;
        return (view.Items.IndexOf(target.Item)+1).ToString();
    }
    internal static void JobClick(IntPtr h,JobFound found,CancellationToken token,Action<bool> input){
        string id=JobNumber(found,out var view);
        Execute(h,"click",id,0,0,token,true,null,input,view);
    }
    internal static bool JobOldMenu(JobFound found)=>found.Handle is JobTarget t && t.Item.Element.Current.FrameworkId=="Win32";
    // What a double click does: open the row, not only choose it.
    internal static void JobOpen(IntPtr h,JobFound found,CancellationToken token,Action<bool> input){
        var item=((JobTarget)found.Handle!).Item;
        if(!item.Element.TryGetCurrentPattern(InvokePattern.Pattern,out var open))throw Error("That item can’t be opened without a double click.");
        var view=RequireView(h);
        InspectionGuard.RequireSame(((JobTarget)found.Handle!).View,view);
        var p=ActionPoint(item.Element);
        void Same(){if(!Settled(()=>Unchanged(item) && TopAt(p)==h && Receives(item.Element,p),token))throw Error(Unchanged(item)?Covering(h,p,node:item.Element):"That item changed or moved.");}
        Same();
        AnnounceIndependent(p,token);
        input(false);
        if(!ReferenceEquals(view,RequireView(h)))throw Error("The window changed.");
        Same();
        token.ThrowIfCancellationRequested();
        input(false);
        ((InvokePattern)open).Invoke();input(true);
    }
    // Right before keys are sent. The keyboard must be in the field that was found, or in a part of it.
    internal static void JobInField(JobFound found){
        var field=((JobTarget)found.Handle!).Item.Element;
        // A browser needs a moment before it says where the keyboard is.
        for(int wait=0;;wait++){
            var node=AutomationElement.FocusedElement;
            for(int i=0;i<5 && node!=null;i++,node=TreeWalker.RawViewWalker.GetParent(node))if(Automation.Compare(node,field))return;
            if(wait==25)throw Error("The keyboard isn’t in that field.");
            Thread.Sleep(50);
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetClipboardSequenceNumber")] internal static extern uint ClipboardCount();
    // Execute compares with the last look at the window. A key without a control had none yet.
    static void JobLook(IntPtr h){try{RequireView(h);}catch(InvalidOperationException){InspectFor(h,"",out _);}}
    internal static void JobType(IntPtr h,string words,CancellationToken token,Action<bool> input){JobLook(h);Execute(h,"type",words,0,0,token,true,null,input);}
    internal static void JobKey(IntPtr h,string key,CancellationToken token,Action<bool> input){
        if(key is "Enter" or "Ctrl+A" or "Ctrl+F"){JobLook(h);Execute(h,"key",key,0,0,token,true,null,input);return;}
        uint pid=Check(h);
        if(ProcessName(pid) is "explorer" || JobShell(ProcessName(pid)))throw Error("I don’t press keys in File Explorer.");
        Focus(h);RequireFocus(h);
        var focus=AutomationElement.FocusedElement;
        if(focus==null || focus.Current.IsPassword || !InWindow(h,focus))throw Error("I can’t tell where that key would go.");
        if(key=="Ctrl+V" && (JobRules.Private(focus.Current.Name) || JobRules.Private(focus.Current.AutomationId)))throw Error("I don’t paste into a private field.");
        input(false);
        token.ThrowIfCancellationRequested();RequireFocus(h);
        if(!Automation.Compare(focus,AutomationElement.FocusedElement))throw Error("The input field changed.");
        int code=JobKeys.Code(key);
        Send(Key(17),Key(code),Key(code,2),Key(17,2));
        input(true);
    }
    // The label decides, as everywhere else. A saved name is never proof of what a button does now.
    internal static bool JobAsks(string role,string label)=>LastingEffect(label) || UnclearCommand(role,label) ||
        Regex.IsMatch(label,@"(?i)\.(?:exe|msi|msix|bat|cmd|com|ps1|vbs|js|jar|lnk|reg|scr|hta|url)\s*$") || role is "Button" or "MenuItem" or "SplitButton" && JobRules.Private(label);
}

internal sealed class JobHands:IJobWorld{
    readonly Popup owner;
    readonly Func<CancellationToken,Task> checkpoint;
    readonly Action ready;
    // The person's last input. Anything newer that isn't Godview's own means they took over.
    Desktop.Activity idle;
    IntPtr window;
    bool maybe,menu;
    long pressed=long.MinValue/2; // When this job last pressed something. A page can need a while after it.
    public bool Sent{get;private set;}

    JobHands(Popup owner,Func<CancellationToken,Task> checkpoint,Action ready,Desktop.Activity idle){this.owner=owner;this.checkpoint=checkpoint;this.ready=ready;this.idle=idle;}
    // Of two windows of one app, the one the person used last counts.
    internal static async Task<JobHands> Start(Popup owner,IntPtr last,Func<CancellationToken,Task> checkpoint,Action ready,CancellationToken token)=>
        new(owner,checkpoint,ready,await Desktop.ReadyForRequest(token)){window=last};

    // Windows opened by the job itself may come to the front. The person's input may not.
    void Quiet(){
        if(Desktop.InputHeld() || !idle.SameInput(Desktop.Measure()))throw new InputTakeoverException("You took over. I stopped.");
    }
    // Bringing a window forward can count as input. The person's hand on the mouse, or a held key, still wins.
    long coming;
    void Coming(bool done){
        if(!done){Quiet();ready();coming=Environment.TickCount64;return;}
        var now=Desktop.Measure();
        // An app that hangs can take seconds, and what the person did in that time can't be told apart.
        if(Environment.TickCount64-coming>300 || Desktop.InputHeld() || now.Cursor!=idle.Cursor)throw new InputTakeoverException("You took over. I stopped.");
        idle=now;
    }
    public async Task Hold(CancellationToken token){token.ThrowIfCancellationRequested();Quiet();await checkpoint(token);token.ThrowIfCancellationRequested();Quiet();}
    public async Task Wait(int ms,CancellationToken token){
        for(int left=ms;left>0;left-=50){await Task.Delay(Math.Min(50,left),token);Quiet();}
    }
    static async Task<T> Off<T>(Func<T> work,CancellationToken token){
        try{return await Task.Run(work,token);}
        catch(Exception ex) when(ex is not InvalidOperationException && Desktop.JobGone(ex)){throw new InvalidOperationException("The app didn’t answer.");}
    }

    readonly HashSet<IntPtr> normal=new();
    // A window never changes from normal to private, so a clear answer holds for this repeat.
    bool Private(CancellationToken token){
        if(normal.Contains(window))return false;
        if(Desktop.JobPrivateWindow(window,token)==true)return true;
        normal.Add(window);return false;
    }
    // A small window is in front, and this step was shown in the app's own one.
    bool InWay(ShownStep step)=>step.Box==JobRules.Main && Desktop.JobDialog(window);
    // Shown in a small window, and none is there.
    bool NoBox(ShownStep step)=>step.Box.Length==8 && !Desktop.JobDialog(window);
    public Task<string?> InTheWay(ShownStep step,CancellationToken token)=>Off(()=>Front(step.App) && step.Box.Length>0 && Desktop.JobDialog(window) && Desktop.JobBox(window)!=step.Box?Desktop.JobTitle(window):null,token);
    public Task<bool> Lost(ShownStep step,CancellationToken token)=>Off(()=>!Front(step.App) || NoBox(step),token);
    bool Front(string app){
        var h=Desktop.JobFront();
        if(Desktop.JobAppOf(h)?.App!=app)return false;
        window=h;return true;
    }
    // Whether nothing stands between Godview and this step any more. It only looks, and brings nothing forward.
    internal static async Task<bool> Clear(ShownStep step){
        try{
            return await Task.Run(()=>{
                var h=Desktop.JobFront();
                return Desktop.JobAppOf(h)?.App==step.App && Desktop.JobAllowed(h) && (step.Box!=JobRules.Main || !Desktop.JobDialog(h)) && (step.Box.Length!=8 || Desktop.JobDialog(h)) &&
                    JobRules.OnSite(step,Desktop.JobAddress(h));
            });
        }catch(Exception ex) when(ex is InvalidOperationException || Desktop.JobGone(ex)){return false;}
    }
    async Task<bool> Until(Func<bool> done,int ms,CancellationToken token){
        for(int spent=0;;spent+=150){
            if(await Off(done,token))return true;
            if(spent>=ms)return false;
            await Wait(150,token);
        }
    }
    public async Task<JobWindow> Bring(ShownStep step,CancellationToken token){
        // The window in front counts first: it is what the person looks at, or a dialog of the step before.
        // A box that an own press opens takes the front a moment later. Until then the window behind it is switched off already.
        bool Usable()=>Front(step.App) && Desktop.JobAllowed(window);
        if(!await Off(()=>Front(step.App),token) && !(Environment.TickCount64-pressed<30000 && await Off(()=>Desktop.JobWindows(step.App) is {Count:1} only && !Desktop.JobAllowed(only[0]),token) && await Until(Usable,ShownRun.BoxMs,token))){
            var open=await Off(()=>Desktop.JobWindows(step.App),token);
            if(open.Count>1 && open.Contains(window))open=[window];
            if(open.Count>1)return JobWindow.Several;
            ready();
            if(open.Count==1){
                if(!Desktop.JobAllowed(open[0]))return JobWindow.Refused;
                if(!await Off(()=>Desktop.JobForward(open[0],Coming),token))return JobWindow.Behind;
            }else{
                string? app=await Off(()=>Apps.CanonicalName(step.AppName),token);
                if(app==null || app=="G-Helper")return JobWindow.NotOpen;
                await Off(()=>{Apps.Open(app);return true;},token);
            }
            if(!await Until(()=>Front(step.App),12000,token))return JobWindow.NotOpen;
        }
        // While a box opens after an own press, the window behind it is already switched off.
        if(Environment.TickCount64-pressed<30000 && !await Until(Usable,ShownRun.BoxMs,token))return JobWindow.Refused;
        // A small window that lets the one behind it be used, such as Find, only has to make room, or come forward again.
        if((InWay(step) || NoBox(step)) && await Off(()=>Desktop.JobOther(window,step),token) is var other && other!=0){
            await Hold(token);ready();
            await Off(()=>{Desktop.Focus(other);return true;},token);
            window=other;
        }
        if(!await Off(()=>Desktop.JobAllowed(window),token))return JobWindow.Refused;
        // Repeating a job never works in a private window, because none was shown there.
        if(await Off(()=>Private(token),token))return JobWindow.Private;
        string address=page=await Off(()=>Desktop.JobAddress(window),token);
        if(JobRules.PrivatePage(address))return JobWindow.Private;
        if(JobRules.OnSite(step,address))return JobWindow.Ready;
        // The step before may still be loading this page.
        if(step.Do!=JobDo.Go)return await Until(()=>Front(step.App) && JobRules.OnSite(step,Desktop.JobAddress(window)),Environment.TickCount64-pressed<30000?ShownRun.SlowMs:5000,token)?JobWindow.Ready:JobWindow.Elsewhere;
        string browser=await Off(()=>Desktop.JobProgram(window),token);
        if(browser.Length==0 || !Desktop.Browser(window))return JobWindow.Elsewhere;
        await Hold(token);ready();
        var start=new ProcessStartInfo(browser){UseShellExecute=false};start.ArgumentList.Add(step.Site);
        using(Process.Start(start)){}
        // The same address, or, when the site moved it, at least another page of the same site after a while.
        // The page that was there before proves nothing: a slow one can still be on its way.
        long asked=Environment.TickCount64;
        bool there=await Until(()=>{
            if(!Front(step.App))return false;
            string now=Desktop.JobAddress(window);
            return JobRules.Address(now)==step.Site || Environment.TickCount64-asked>=5000 && now!=address && JobRules.Host(now)==JobRules.Host(step.Site);
        },ShownRun.SlowMs,token);
        if(!there)return JobWindow.Elsewhere;
        return await Off(()=>Private(token) || JobRules.PrivatePage(Desktop.JobAddress(window)),token)?JobWindow.Private:JobWindow.Ready;
    }
    public Task<JobFound> Find(ShownStep step,CancellationToken token)=>Off(()=>{
        // A dialog of the same app may have opened since.
        if(!Front(step.App) || step.Site.Length>0 && !JobRules.OnSite(step,page=Desktop.JobAddress(window))){Sight="elsewhere";return new JobFound(JobSight.None);}
        // The same name in a small window that came up is about something else.
        if(InWay(step) || NoBox(step)){Sight="box";return new JobFound(JobSight.None);}
        try{
            var found=Desktop.JobFind(window,step,token,s=>Sight=s);
            return found.Sight is JobSight.One or JobSight.Near && step.Box.Length==8 && Desktop.JobBox(window)!=step.Box?found with{Box=Desktop.JobTitle(window)}:found;
        }
        catch(InvalidOperationException){return new JobFound(JobSight.None);} // Changed while it was read. It is read again.
    },token);
    public string Sight{get;private set;}="";
    string page="";
    public Task<string> Here(JobFound? found,CancellationToken token)=>Off(()=>Desktop.JobHere(window,found,Desktop.JobAddress(window)),token);
    public string Mark(ShownStep step,JobFound? found){
        if(step.Site.Length>0)return JobRules.Mark(page);
        string field=found?.Label??"";
        return JobRules.Partner(field)!=field.Trim()?JobRules.Hash(JobRules.Uncounted(field)):"";
    }
    // Leaves a menu as it is. Folding it needs no key. An old kind only knows Escape.
    public async Task Close(CancellationToken token){
        await Hold(token);ready();
        await Off(()=>{Desktop.JobFold(window);return true;},token);
        for(int i=0;i<4 && await Off(()=>Desktop.JobMenuOpen(window),token);i++){
            Quiet();
            await Task.Run(()=>Desktop.JobEscape(window,send=>owner.JobEscape(send,token)),token);
            await Task.Delay(120,token);idle=Desktop.Measure();
        }
    }
    public uint Clip=>Desktop.ClipboardCount();
    // "Cancel" in a small window that belongs to the app only closes it again. In a page it can end an order.
    public bool Asks(ShownStep step,string label)=>(Desktop.JobAsks(step.Role,label) || JobRules.Lasts(step.Role,label)) && !(step.Role=="Button" && JobRules.Plain(label)=="cancel" && Desktop.JobDialog(window));

    readonly WindowsFiles sight=new();
    public string? FileId(string path)=>sight.Id(path);
    public string? FileNow(string id)=>sight.Where(id);
    public Task<(string? Why,string Path)> File(FileStep step,string path,string? name,CancellationToken token){
        Sent=false;
        return JobFileWork.Do(owner.JobExplorer,step,path,name,()=>{token.ThrowIfCancellationRequested();Quiet();ready();});
    }
    // Pressing a control sends no mouse or keyboard input, so any that appears is the person's.
    void Pressed(bool sent){
        if(sent){
            Sent=true;
            // To open an old kind of menu, Windows itself presses Alt and a letter. That isn't the person,
            // unless the mouse moved too or a key stays down.
            if(menu){
                for(int i=0;i<20 && Desktop.InputHeld();i++)Thread.Sleep(15);
                var now=Desktop.Measure();
                if(Math.Abs(now.Cursor.X-idle.Cursor.X)<=3 && Math.Abs(now.Cursor.Y-idle.Cursor.Y)<=3)idle=now;
            }
            Quiet();return;
        }
        Quiet();ready();maybe=true;
    }
    void Typed(bool sent){
        if(sent){Sent=true;return;}
        Quiet();ready();maybe=true;
    }
    public async Task Act(ShownStep step,JobFound found,string? words,CancellationToken token){
        Sent=maybe=menu=false;
        var h=window;
        if(step.Do is JobDo.Press or JobDo.Open or JobDo.Key)pressed=Environment.TickCount64;
        using var clear=await ClearView.Begin(owner,h,token);
        try{
            await Task.Run(()=>{
                menu=step.Role=="MenuItem" && Desktop.JobOldMenu(found);
                if(step.Do==JobDo.Open){Desktop.JobOpen(h,found,token,Pressed);return;}
                if(step.Do is JobDo.Press or JobDo.Set){Desktop.JobClick(h,found,token,Pressed);return;}
                if(found.Handle!=null){Desktop.JobClick(h,found,token,_=>{Quiet();ready();});Quiet();Desktop.JobInField(found);}
                if(step.Do==JobDo.Key){Desktop.JobKey(h,step.Name,token,Typed);return;}
                if(found.Text is {Length:>0}){Desktop.JobKey(h,"Ctrl+A",token,b=>{if(!b){Quiet();ready();}});idle=Desktop.Measure();}
                if(found.Handle!=null)Desktop.JobInField(found);
                Desktop.JobType(h,words!,token,Typed);
            },token);
            Sent=true;
        }catch(Exception ex) when(ex is not (InputTakeoverException or OperationCanceledException) && Desktop.JobGone(ex)){
            // Godview's own checks say why and come before the input. Anything else can come after it.
            if(ShownRun.Own(ex))throw;
            Sent|=maybe;
            throw new InvalidOperationException("The app didn’t answer.");
        }finally{
            // Godview's own keys are input too, so start counting again after them.
            if(Sent && step.Do is JobDo.Key or JobDo.Fill)idle=Desktop.Measure();
        }
    }
}
