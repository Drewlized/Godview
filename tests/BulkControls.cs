using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// Times several ways to read the same window, and checks that they return the
// same controls in the same order. Private desktop only. No input is sent.
internal static class BulkControls {
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    delegate bool Visit(nint h,nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,nint data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder text,int size);
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    internal static int Failures;
    internal static void Check(bool ok,string what){if(!ok)Failures++;Log((ok?"PASS ":"FAIL ")+what);}

    [StructLayout(LayoutKind.Sequential)] struct Throttle{public int Version,Control,State;}
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetProcessInformation(nint process,int kind,ref Throttle value,int size);
    // Windows slows programs that have no visible window, which would distort every time here.
    static void FullSpeed(){
        var t=new Throttle{Version=1,Control=1|4};
        if(!SetProcessInformation(-1,4,ref t,Marshal.SizeOf<Throttle>()))Log("INFO full speed was refused");
    }
    [STAThread]
    static void Main(string[] args){
        try{
            FullSpeed();
            var name=new StringBuilder(256);
            // A hosted test computer is thrown away afterwards. Only there may it use the ordinary desktop, for Chrome.
            hosted=Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")=="github-hosted" && args.Contains("--shown");
            if(!hosted && (!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal)))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--scene")){BulkScenes.Serve(args[^1]);return;}
            Task.Run(Run).GetAwaiter().GetResult();
            if(Failures>0)throw new Exception(Failures+" checks failed");
            Log("PASS bulk controls");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    static bool hosted;
    static int Runs=>int.TryParse(Environment.GetEnvironmentVariable("GODVIEW_BULK_RUNS"),out int n)&&n>0?n:25;
    static void With(string kind,Action<nint> work){
        File.Delete("ready");
        using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,ArgumentList={hosted?"--shown":"--hidden","--scene",kind}})!;
        try{
            if(!SpinWait.SpinUntil(()=>File.Exists("ready"),15000))throw new Exception("No window for "+kind);
            Thread.Sleep(400);
            work(nint.Parse(File.ReadAllText("ready")));
        }catch(Exception e){Check(false,kind+" "+e);}
        finally{if(!child.HasExited){child.Kill();child.WaitForExit(5000);}}
    }

    static readonly AutomationProperty[] used={AutomationElement.NameProperty,AutomationElement.IsOffscreenProperty,
        AutomationElement.IsEnabledProperty,AutomationElement.IsPasswordProperty,AutomationElement.BoundingRectangleProperty,
        AutomationElement.ControlTypeProperty,AutomationElement.HasKeyboardFocusProperty,TogglePattern.ToggleStateProperty,
        SelectionItemPattern.IsSelectedProperty,AutomationElement.IsDialogProperty,AutomationElement.IsGridItemPatternAvailableProperty,
        AutomationElement.IsSelectionItemPatternAvailableProperty,AutomationElement.NativeWindowHandleProperty};
    static readonly AutomationProperty[] patterns={AutomationElement.IsInvokePatternAvailableProperty,AutomationElement.IsTogglePatternAvailableProperty,
        AutomationElement.IsValuePatternAvailableProperty,AutomationElement.IsExpandCollapsePatternAvailableProperty,AutomationElement.IsSelectionPatternAvailableProperty};
    static CacheRequest Cache(TreeScope scope,bool all){
        var c=new CacheRequest{TreeScope=scope};
        foreach(var p in used)c.Add(p);
        if(all)foreach(var p in patterns)c.Add(p);
        return c;
    }
    static int calls;
    static IEnumerable<AutomationElement> Walk(AutomationElement parent,CacheRequest one){
        calls++;
        for(var a=TreeWalker.ControlViewWalker.GetFirstChild(parent,one);a!=null;){
            yield return a;
            calls++;a=TreeWalker.ControlViewWalker.GetNextSibling(a,one);
        }
    }
    // The production loop without its time limit: breadth first, hidden parts skipped, 1,200 at most.
    static List<AutomationElement> Breadth(AutomationElement root,Func<AutomationElement,IEnumerable<AutomationElement>> children){
        var seen=new List<AutomationElement>();
        var pending=new Queue<AutomationElement>();pending.Enqueue(root);
        while(pending.Count>0 && seen.Count<1200){
            foreach(var a in children(pending.Dequeue())){
                if(seen.Count>=1200)break;
                seen.Add(a);
                var k=a.Cached.ControlType;
                if(!a.Cached.IsPassword && !a.Cached.IsOffscreen && k!=ControlType.Text && k!=ControlType.Image && k!=ControlType.Separator)pending.Enqueue(a);
            }
        }
        return seen;
    }
    static List<AutomationElement> Read(string how,AutomationElement root,bool all){
        calls=0;
        switch(how){
            case "walk":var one=Cache(TreeScope.Element,all);return Breadth(root,p=>Walk(p,one));
            case "level":var level=Cache(TreeScope.Children,all);
                return Breadth(root,p=>{calls++;return p.GetUpdatedCache(level).CachedChildren.Cast<AutomationElement>();});
            case "subtree":calls++;var whole=root.GetUpdatedCache(Cache(TreeScope.Subtree,all));
                return Breadth(whole,p=>p.CachedChildren.Cast<AutomationElement>());
            default:calls++;using(Cache(TreeScope.Element,all).Activate())return root.FindAll(TreeScope.Descendants,Automation.ControlViewCondition).Cast<AutomationElement>().ToList();
        }
    }
    static string Row(AutomationElement e,bool all){
        string text=string.Join("|",e.Cached.Name,e.Cached.ControlType.Id,e.Cached.BoundingRectangle,e.Cached.IsEnabled,e.Cached.IsOffscreen,e.Cached.IsPassword);
        return text+"|"+string.Concat((all?used.Skip(7).Concat(patterns):[]).Select(p=>e.GetCachedPropertyValue(p,true) is {} v && v!=AutomationElement.NotSupported?v+",":"-,"));
    }
    static string Stats(List<double> times){
        var v=times.Order().ToArray();
        return $"median {v[v.Length/2],7:F1} ms, p95 {v[Math.Min(v.Length-1,(int)Math.Ceiling(v.Length*.95)-1)],7:F1} ms, max {v[^1],7:F1} ms";
    }
    static void Compare(string kind,nint h,int runs){
        var root=AutomationElement.FromHandle(h);
        string[] ways=(Environment.GetEnvironmentVariable("GODVIEW_BULK_WAYS")??"walk,level,subtree,findall").Split(',');
        foreach(var way in ways){ // The first read of a window builds its provider.
            var clock=Stopwatch.StartNew();
            Read(way,root,false);
            Log($"INFO {kind} first {way} {clock.ElapsedMilliseconds} ms");
        }
        var times=ways.ToDictionary(w=>w,_=>new List<double>());
        var counts=new Dictionary<string,(int Items,int Calls)>();
        // Every round reads each way once, in a different order, so a busy PC slows them alike.
        var limit=Stopwatch.StartNew();
        for(int i=0;i<runs && limit.ElapsedMilliseconds<85000;i++)for(int k=0;k<ways.Length;k++){
            string way=ways[(i+k)%ways.Length];
            var clock=Stopwatch.StartNew();
            var found=Read(way,root,false);
            times[way].Add(clock.Elapsed.TotalMilliseconds);
            counts[way]=(found.Count,calls);
        }
        var rows=ways.ToDictionary(w=>w,w=>Read(w,root,true).Select(e=>Row(e,true)).ToArray());
        foreach(var way in ways){
            bool same=rows[way].SequenceEqual(rows["walk"]);
            var left=rows["walk"].GroupBy(r=>r).ToDictionary(g=>g.Key,g=>g.Count());
            int missing=rows["walk"].Length,extra=0;
            foreach(var r in rows[way])if(left.TryGetValue(r,out int n)&&n>0){left[r]=n-1;missing--;}else extra++;
            double ratio=times[way].Zip(times["walk"],(a,b)=>a/b).Order().ElementAt(times[way].Count/2);
            Log($"TIME {kind,-10} {way,-8} n={times[way].Count} {Stats(times[way])}, {ratio:F2} of walk, items {counts[way].Items,5}, calls {counts[way].Calls,5}, "+
                (same?"identical, same order":$"DIFFERENT: missing {missing}, extra {extra}, order {(missing==0&&extra==0?"differs":"n/a")}"));
        }
    }
    // Where a slow selection or expansion spends its time: in the app's own answer,
    // or in the checks this program makes around it.
    // The app always clicks with its visible pointer. "off" leaves it out, as an earlier version of this test did.
    static readonly bool pointer=Environment.GetEnvironmentVariable("GODVIEW_BULK_POINTER")!="off";
    static void Actions(string kind,nint h){
        int radios=0;
        foreach(var (type,name) in new[]{("TabItem",kind=="win32"?"Page 2":"Display"),("TreeItem","Branch 4"),("ListItem",kind=="win32"?"Line 3":"Entry 3"),
            ("ListItem","File 3"),("RadioButton","Pick two"),("RadioButton","Pick one"),("RadioButton","Pick two"),("RadioButton","Pick one"),("CheckBox","Choice"),("Button","Press me"),("ComboBox",""),("MenuItem","Edit")}){
            if(kind!="forms" && name=="File 3")continue;
            int id=0;
            for(int i=0;i<4 && id==0;i++){Desktop.Inspect(h);id=Desktop.Locate(type,name);}
            if(id==0){Log($"INFO {kind} has no {type} {name} among {Desktop.Count()}");if(Desktop.Count()==0)Log(Desktop.Inspect(h));continue;}
            var element=Desktop.ElementOf(id);
            if(type is "Button")File.Delete("pressed");
            // The app brings a window to the front for these kinds before it acts. A private desktop has no front window,
            // so they are tried without the pointer. The second pair of radio buttons is too, to tell the two apart.
            bool shown=pointer && (hosted || type is not ("ListItem" or "TreeItem" or "ComboBox" or "MenuItem") && !(type=="RadioButton" && ++radios>2));
            var clock=Stopwatch.StartNew();
            string end="done";
            try{Desktop.Execute(h,"click",id.ToString(),0,0,default,shown);}catch(Exception e){end=e.Message;}
            long whole=clock.ElapsedMilliseconds;
            bool state=type=="Button"?SpinWait.SpinUntil(()=>File.Exists("pressed"),1000)
                :type=="CheckBox"?((TogglePattern)element.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState==ToggleState.On
                :element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var x) && type is "ComboBox" or "MenuItem"
                ?((ExpandCollapsePattern)x).Current.ExpandCollapseState!=ExpandCollapseState.Collapsed
                :element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out x) && ((SelectionItemPattern)x).Current.IsSelected;
            Log($"ACT {kind} {type} {name} {(shown?"with":"without")} pointer, whole click {whole} ms, {end}, took effect {state}");
            // A WPF menu opens only in an active window, which a private desktop does not have.
            // Classic radio buttons are chosen by the focus itself, so they keep the ordinary action and its wait.
            if(type=="RadioButton"){if(kind!="win32")Check(state && end=="done",$"{kind} {type} still takes effect");}
            // Plain Win32 radio buttons and check boxes fail here with the ordinary action too.
            else if((kind,type) is not (("wpf","MenuItem") or ("win32","CheckBox")))Check(state && end=="done" && whole<1900,$"{kind} {type} answers without the two second wait for focus");
            if(element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p)){
                var expand=(ExpandCollapsePattern)p;
                for(int i=0;i<3;i++)try{
                    clock.Restart();expand.Collapse();long shut=clock.ElapsedMilliseconds;
                    clock.Restart();expand.Expand();Log($"ACT {kind} {type} app collapse {shut} ms, app expand {clock.ElapsedMilliseconds} ms");
                }catch(Exception e){Log($"ACT {kind} {type} app expand {clock.ElapsedMilliseconds} ms, {e.GetType().Name}");}
                try{expand.Collapse();}catch(Exception){}
            }
            if(element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out p))for(int i=0;i<3;i++){
                clock.Restart();string how="done";
                try{((SelectionItemPattern)p).Select();}catch(Exception e){how=e.GetType().Name;}
                Log($"ACT {kind} {type} app select {clock.ElapsedMilliseconds} ms, {how}");
            }
        }
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessage(nint h,int message,nint w,string text);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessage(nint h,int message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int t,uint flags);
    [DllImport("user32.dll")] static extern bool EnableWindow(nint h,bool on);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    // The control is looked up for the fast action before the last live check. Whatever
    // changes after that lookup must still stop the click. checkInput runs in between.
    static void Changed(string kind){
        // 1 renamed, 2 moved, 3 turned off, 4 hidden
        void Alter(nint h,AutomationElement e,int what){
            if(SendMessage(h,BulkScenes.Change,what,e.Current.ControlType==ControlType.CheckBox?1:0)!=1)throw new Exception("The test window did not change");
        }
        var changes=new (string What,Action<nint,AutomationElement> Do)[]{
            ("nothing",(_,_)=>{}),
            ("the window moved",(h,_)=>SetWindowPos(h,0,260,190,0,0,0x15)),
            ("the window was hidden",(h,_)=>ShowWindow(h,0)),
            ("the window was renamed",(h,_)=>SendMessage(h,12,0,"Another page")),
            ("a message box blocked the window",(h,_)=>EnableWindow(h,false)),
            ("the control was renamed",(h,e)=>Alter(h,e,1)),
            ("the control moved",(h,e)=>Alter(h,e,2)),
            ("the control was turned off",(h,e)=>Alter(h,e,3)),
            ("the control was hidden",(h,e)=>Alter(h,e,4))};
        foreach(var (type,name) in new[]{("Button","Press me"),("CheckBox","Choice")})foreach(var (what,change) in changes)
            With(kind,h=>{
                File.Delete("pressed");
                int id=0;
                for(int i=0;i<4 && id==0;i++){Desktop.Inspect(h);id=Desktop.Locate(type,name);}
                if(id==0){Check(false,$"{kind} {type} was found");return;}
                var element=Desktop.ElementOf(id);
                bool did=false;string end="done";
                try{Desktop.Execute(h,"click",id.ToString(),0,0,default,pointer,null,after=>{if(!after && !did){did=true;change(h,element);}});}catch(Exception e){end=e.Message;}
                bool acted=type=="Button"?SpinWait.SpinUntil(()=>File.Exists("pressed"),500)
                    :((TogglePattern)element.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState==ToggleState.On;
                Log($"STOP {kind} {type}, {what}: {end}, acted {acted}");
                if(what=="nothing")Check(acted && end=="done",$"{kind} {type} works when nothing changes");
                else Check(did && !acted && end!="done",$"{kind} {type} stops when {what}");
            });
    }
    static void Run(){
        string scene=Environment.GetEnvironmentVariable("GODVIEW_BULK_SCENE")??"wpf";
        if(scene.StartsWith("chrome"))Browser(scene);
        else if(scene.StartsWith("act-"))With(scene[4..],h=>Actions(scene[4..],h));
        else if(scene.StartsWith("stop-"))Changed(scene[5..]);
        else if(scene.StartsWith("read-"))With(scene[5..],h=>Production(scene[5..],h));
        else if(scene is "wpf-vanish" or "wpf-stall" or "wpf-throw")With(scene,h=>Broken(scene,h));
        else With(scene,h=>Compare(scene,h,Runs));
    }
    static void Browser(string scene){
        string exe=@"C:\Program Files\Google\Chrome\Application\chrome.exe";
        if(!File.Exists(exe)){Log("INFO Chrome is not installed. Not measured.");return;}
        string profile=Path.GetFullPath("profile"),page=Path.GetFullPath("page.html");
        File.WriteAllText(page,"<!doctype html><meta charset=utf-8><title>Bulk page</title><h1>Local page</h1>"+
            (scene=="chrome-busy"?"<script>setInterval(()=>{const p=document.querySelectorAll('p');for(let i=0;i<20;i++){const e=p[Math.floor(Math.random()*p.length)];e.remove();document.body.append(e)}},5)</script>":"")+
            (scene=="chrome-cards"?string.Concat(Enumerable.Range(1,12).Select(i=>$"<a href='#v{i}' style='display:inline-block;width:180px'><span>Clip {i}</span> <span>{i}:1{i%10}</span><br><b>Channel {i}</b></a> ")):"")+
            string.Concat(Enumerable.Range(0,scene is "chrome-flat" or "chrome-cards"?0:250).Select(i=>$"<p>Caption {i} <a href='#a{i}'>Link {i}</a> <button>Press {i}</button> <input aria-label='Field {i}'></p>"))+
            (scene=="chrome-flat"?"<div role=list>"+string.Concat(Enumerable.Range(0,5000).Select(i=>$"<button>Press {i}</button>"))+"</div>":""));
        var start=new ProcessStartInfo(exe){UseShellExecute=false};
        foreach(var a in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check","--disable-background-networking","--disable-component-update",
            "--disable-sync","--disable-extensions","--disable-gpu","--mute-audio","--disable-breakpad","--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1","--force-renderer-accessibility",
            "--window-position=10,10","--window-size=1000,720",scene=="chrome-stop"?Serve(Changing):new Uri(page).AbsoluteUri}.Concat(Enumerable.Range(0,scene=="chrome-tabs"?19:0).Select(_=>"about:blank")))start.ArgumentList.Add(a);
        using var chrome=Process.Start(start)!;
        try{
            nint h=0;
            // Only windows on this private desktop are listed here.
            SpinWait.SpinUntil(()=>{EnumWindows((w,_)=>{var t=new StringBuilder(200);GetWindowText(w,t,200);if(t.ToString().StartsWith("Bulk page",StringComparison.Ordinal))h=w;return h==0;},0);return h!=0 || chrome.HasExited;},30000);
            if(h==0){Log("INFO Chrome gave no window on the private desktop. Not measured.");return;}
            Thread.Sleep(3000);
            Log("INFO Chrome "+FileVersionInfo.GetVersionInfo(exe).FileVersion);
            pages[scene](h);
        }finally{
            if(!chrome.HasExited){chrome.Kill(true);chrome.WaitForExit(10000);}
            for(int i=0;i<10;i++)try{Directory.Delete(profile,true);break;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){Thread.Sleep(300);}
        }
    }
    // One web page with a button, a check box and a link. Buttons named "zz" change it at the last moment.
    const string Changing="""
<!doctype html><meta charset=utf-8><title>Bulk page</title><style>#t>*{position:absolute;top:60px}</style><p id=s>count 0</p>
<div id=t></div><div style="position:absolute;top:320px"><button onclick="go('rename')">zz rename</button><button onclick="go('move')">zz move</button><button onclick="go('off')">zz off</button>
<button onclick="go('hide')">zz hide</button><button onclick="go('title')">zz title</button><button onclick="go('mail')">zz mail</button><button onclick="go('cover')">zz cover</button><button onclick="reset()">zz reset</button></div>
<script>let n=0;const t=document.getElementById('t'),up=()=>document.getElementById('s').textContent='count '+(++n);
function reset(){document.title='Bulk page';history.replaceState(0,'','/mail/1');n=-1;up();
t.innerHTML='<button style="left:20px">Press me</button><button style="left:160px">Delete</button><label style="left:300px"><input type=checkbox> Choice</label><a href="#there" style="left:440px">Go on</a>';
t.querySelectorAll('button,a,input').forEach(e=>e.addEventListener('click',up));}
function go(w){if(w=='title')document.title='Bulk page two';if(w=='mail')history.pushState(0,'','/mail/2');
if(w=='cover'){t.insertAdjacentHTML('beforeend','<div role=dialog aria-label=Notice style="left:0;top:40px;width:700px;height:90px;background:#ddd">Wait</div>')}
t.querySelectorAll('button,a,label').forEach(e=>{const c=e.querySelector('input')||e;if(w=='rename'){if(c==e)e.textContent='Other';else e.lastChild.textContent=' Other'}if(w=='move')e.style.top='160px';if(w=='hide')e.style.visibility='hidden';
if(w=='off'){if(e.tagName=='A')e.removeAttribute('href');else c.disabled=true}});}
reset();</script>
""";
    static void ChangingPage(nint h){
        var root=AutomationElement.FromHandle(h);
        AutomationElement? Find(Func<string,bool> name)=>root.FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>().FirstOrDefault(e=>{try{return name(e.Current.Name);}catch(ElementNotAvailableException){return false;}});
        // What Windows says about the control and about the place it is at, right after the change.
        void See(AutomationElement e){
            try{
                var c=e.Current;var r=c.BoundingRectangle;
                string at="";
                for(int k=0;k<2;k++){
                    at+=" at the point:";
                    for(var (hit,i)=(AutomationElement.FromPoint(new(r.X+r.Width/2,r.Y+r.Height/2)),0);hit!=null && i<5;hit=TreeWalker.RawViewWalker.GetParent(hit),i++)at+=$" {hit.Current.ControlType.ProgrammaticName[12..]} '{hit.Current.Name}'"+(Automation.Compare(hit,e)?" (this one)":"");
                    Thread.Sleep(150);
                }
                Log($"SEE {c.ControlType.ProgrammaticName[12..]} '{c.Name}' enabled {c.IsEnabled} off {c.IsOffscreen} {r};{at}");
            }catch(Exception x){Log("SEE "+x.GetType().Name);}
        }
        void Press(string name){
            var b=Find(n=>n==name)??throw new Exception("No "+name);var r=b.Current.BoundingRectangle;
            using var q=QuietAction.For(b,new((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2)),InvokePattern.Pattern);
            if(q!=null)q.Run();else ((InvokePattern)b.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            Thread.Sleep(250);
        }
        foreach(var (type,name) in new[]{("Button","Press me"),("Button","Delete"),("CheckBox","Choice"),("Hyperlink","Go on")})
            foreach(var what in new[]{"nothing","rename","move","off","hide","cover","title","mail"}){
                try{
                    Press("zz reset");
                    int id=0;for(int i=0;i<6 && id==0;i++){Desktop.Inspect(h);id=Desktop.Locate(type,name);if(id==0)Thread.Sleep(200);}
                    if(id==0){Check(false,$"chrome {name} was found");continue;}
                    bool did=false;string end="done";long lost=0;var clock=Stopwatch.StartNew();
                    try{Desktop.Execute(h,"click",id.ToString(),0,0,default,pointer,null,after=>{if(!after && !did){did=true;if(what!="nothing"){long at=clock.ElapsedMilliseconds;Press("zz "+what);See(Desktop.ElementOf(id));lost=clock.ElapsedMilliseconds-at;}}});}catch(Exception e){end=e.Message;}
                    long took=clock.ElapsedMilliseconds-lost;Thread.Sleep(300);
                    bool acted=Find(n=>n.StartsWith("count ",StringComparison.Ordinal))?.Current.Name!="count 0";
                    Log($"STOP chrome {type} {name}, {what}: {end}, acted {acted}, {took} ms");
                    if(what=="nothing")Check(acted && end=="done",$"chrome {name} works when nothing changes");
                    // Only a button such as Delete looks at the address again. Other pages change theirs all the time, and every
                    // page its title. A link that lost its address is still a working link to Chrome, so nothing shows that.
                    // Chrome's first answer about a place can be older than the change. See asks twice, as a click a moment later would.
                    else if(type=="Hyperlink" && what=="off")continue;
                    else if(what!="title" && (what!="mail" || name=="Delete"))Check(did && !acted && end!="done",$"chrome {name} stops: {what}");
                }catch(Exception e){Check(false,$"chrome {name} {what} "+e);}
            }
    }
    static string Serve(string page){
        var http=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);http.Start();
        _=Task.Run(async()=>{while(true)try{
            using var c=await http.AcceptTcpClientAsync();var s=c.GetStream();_=await s.ReadAsync(new byte[8192]);
            var body=Encoding.UTF8.GetBytes(page);await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));await s.WriteAsync(body);
        }catch(System.IO.IOException){}});
        return "http://127.0.0.1:"+((System.Net.IPEndPoint)http.LocalEndpoint).Port+"/mail/1";
    }
    // One kind of control, by search and by filtering one whole-tree request.
    static void Finds(nint h){
        var root=AutomationElement.FromHandle(h);
        foreach(var type in new[]{ControlType.Document,ControlType.TabItem,ControlType.Button,ControlType.Hyperlink}){
            List<double> find=new(),filter=new();
            string[] a=[],b=[];
            for(int i=0;i<Runs;i++)foreach(bool tree in i%2==0?new[]{false,true}:new[]{true,false}){
                var clock=Stopwatch.StartNew();
                if(tree){
                    var kept=new List<AutomationElement>();
                    void Keep(AutomationElement e){foreach(AutomationElement c in e.CachedChildren){if(c.Cached.ControlType==type)kept.Add(c);Keep(c);}}
                    Keep(root.GetUpdatedCache(Cache(TreeScope.Subtree,false)));
                    filter.Add(clock.Elapsed.TotalMilliseconds);b=kept.Select(e=>Row(e,false)).ToArray();
                }else{
                    using(Cache(TreeScope.Element,false).Activate())a=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,type)).Cast<AutomationElement>().Select(e=>Row(e,false)).ToArray();
                    find.Add(clock.Elapsed.TotalMilliseconds);
                }
            }
            Log($"FIND chrome {type.ProgrammaticName} search {Stats(find)}; filtered tree {Stats(filter)}; {a.Length} found, {(a.SequenceEqual(b)?"identical, same order":"DIFFERENT "+b.Length)}");
        }
    }
    // The whole production read, written out so that two versions can be compared line by line.
    static void Production(string kind,nint h){
        var times=new List<double>();
        var preview=new List<double>();
        for(int i=0;i<Runs;i++){
            var clock=Stopwatch.StartNew();Desktop.Inspect(h);times.Add(clock.Elapsed.TotalMilliseconds);
            clock.Restart();Desktop.VisibleLabels(h);preview.Add(clock.Elapsed.TotalMilliseconds);
        }
        Log($"READ {kind} planner and click {Stats(times)}, {Desktop.Count()} items");
        Log($"READ {kind} spoken context {Stats(preview)}");
        string report=Desktop.Inspect(h); // Lists the windows on this desktop too.
        File.WriteAllLines("read.txt",Desktop.Dump().Append(report));
    }
    // Every element of a Chromium window through the production reader, as for an app built on it.
    static void Reader(string kind,nint h){
        var root=AutomationElement.FromHandle(h);
        var facts=Cache(TreeScope.Element,true);
        List<double> walk=new(),bulk=new();
        string[] a=[],b=[];int requests=0;
        for(int i=0;i<Runs;i++)foreach(bool together in i%2==0?new[]{false,true}:new[]{true,false}){
            var clock=Stopwatch.StartNew();
            var (found,asked)=Desktop.Through(root,facts,together);
            (together?bulk:walk).Add(clock.Elapsed.TotalMilliseconds);
            var rows=found.Select(e=>Row(e,true)).ToArray();
            if(together){b=rows;requests=asked;}else a=rows;
        }
        Log($"READER {kind} item by item {Stats(walk)}; together {Stats(bulk)}; {requests} requests");
        Check(a.Length>0 && a.SequenceEqual(b),$"{kind}: {b.Length} controls are the same, in the same order");
        var live=Desktop.Through(root,facts,true).Found.Where(e=>e.Cached.ControlType==ControlType.Button && !e.Cached.IsOffscreen).ToArray();
        Check(live.Length>0 && live.All(e=>e.Current.Name==e.Cached.Name && e.Current.BoundingRectangle==e.Cached.BoundingRectangle),$"{kind}: {live.Length} buttons from a bulk read can still be read live");
    }
    static void Broken(string kind,nint h){
        var root=AutomationElement.FromHandle(h);
        var facts=Cache(TreeScope.Element,false);
        (string[] Rows,string End) Take(bool together,string? trigger){
            if(trigger!=null)File.WriteAllText(trigger,"");
            var found=new List<AutomationElement>();
            var clock=Stopwatch.StartNew();
            string end="complete";
            try{Desktop.Through(root,facts,together,found);}catch(Exception e){end=e.GetType().Name;}
            Log($"INFO {kind} {(together?"together":"item by item")}: {found.Count} controls, {end}, {clock.ElapsedMilliseconds} ms");
            return (found.Select(e=>Row(e,false)).ToArray(),end);
        }
        if(kind=="wpf-vanish"){
            int full=Take(false,null).Rows.Length;
            var one=Take(true,"vanish");
            Check(one.End=="complete" || one.Rows.Length>0,"controls that vanish during a bulk read leave a usable result");
            var after=Take(true,null);
            Check(after.Rows.Length<full && after.Rows.SequenceEqual(Take(false,null).Rows),"the next reads agree without them");
        }else if(kind=="wpf-stall"){
            Take(false,null);
            var clock=Stopwatch.StartNew();
            File.WriteAllText("stall","");Desktop.Inspect(h);
            Check(clock.ElapsedMilliseconds<9000,"a provider that stops for five seconds ends the read: "+clock.ElapsedMilliseconds+" ms");
            Check(Take(true,null).Rows.SequenceEqual(Take(false,null).Rows),"both ways agree after the stall");
        }else{
            var a=Take(false,null);var b=Take(true,null);
            Check(a.End==b.End && a.Rows.SequenceEqual(b.Rows),"both ways end alike on a provider that fails");
        }
    }
    static readonly Dictionary<string,Action<nint>> pages=new(){["chrome"]=h=>Compare("chrome",h,Runs),["chrome-find"]=Finds,["chrome-read"]=h=>Production("chrome",h),
        ["chrome-app"]=h=>Reader("chrome-app",h),["chrome-flat"]=h=>Reader("chrome-flat",h),["chrome-busy"]=Busy,["chrome-cards"]=Cards,["chrome-tabs"]=Tabs,["chrome-stop"]=ChangingPage};
    // Finding the selected browser tab, which guards ask for again and again.
    static void Tabs(nint h){
        var page=AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
        var times=new List<double>();string key="";
        for(int i=0;i<Runs;i++){var clock=Stopwatch.StartNew();key=Desktop.TabKey(h,page);times.Add(clock.Elapsed.TotalMilliseconds);}
        var top=page.Current.BoundingRectangle.Top;
        var alone=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem)).Cast<AutomationElement>().ToArray();
        var selected=alone.Where(t=>!t.Current.IsOffscreen && t.Current.BoundingRectangle.Bottom<=top && t.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is true).ToArray();
        Log($"TABS selected tab among {alone.Length} {Stats(times)}");
        Check(selected.Length==1 && key==string.Join(".",selected[0].GetRuntimeId()),"the selected tab is the same one");
    }
    // The text painted inside links, which decides what a card's printed length is.
    static void Cards(nint h){
        var links=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink)).Cast<AutomationElement>().Take(12).ToArray();
        List<double> each=new(),once=new();
        string[] a=[],b=[];
        for(int i=0;i<Runs;i++)foreach(bool product in i%2==0?new[]{false,true}:new[]{true,false}){
            var clock=Stopwatch.StartNew();
            var rows=links.SelectMany(l=>product?Desktop.Painted(l):OneByOne(l)).ToArray();
            (product?once:each).Add(clock.Elapsed.TotalMilliseconds);
            if(product)b=rows;else a=rows;
        }
        Log($"CARDS {links.Length} links, each text read alone {Stats(each)}; product {Stats(once)}");
        Check(a.Length>0 && a.SequenceEqual(b),a.Length+" painted texts are the same, in the same order");
    }
    static IEnumerable<string> OneByOne(AutomationElement link){
        AutomationElementCollection found;
        using(new CacheRequest{TreeFilter=Automation.RawViewCondition}.Activate())found=link.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text));
        foreach(AutomationElement e in found)yield return e.Current.IsOffscreen+"|"+e.Current.BoundingRectangle+"|"+e.Current.Name;
    }
    // The page keeps removing and adding rows while it is read.
    static void Busy(nint h){
        var root=AutomationElement.FromHandle(h);
        var facts=Cache(TreeScope.Element,false);
        foreach(bool together in new[]{false,true}){
            int ended=0,failed=0,least=int.MaxValue;
            for(int i=0;i<Runs;i++){
                var found=new List<AutomationElement>();
                try{Desktop.Through(root,facts,together,found);ended++;}catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){failed++;}
                least=Math.Min(least,found.Count);
            }
            Log($"BUSY {(together?"together":"item by item")} complete {ended}, cut short {failed}, fewest controls {least}");
        }
        for(int i=0;i<Runs;i++)Desktop.Inspect(h);
        Check(Desktop.Count()>0,"a page that changes during the read still gives controls");
    }
}
public static partial class Desktop {
    internal static string[] Dump()=>current!.Items.Select(i=>$"{i.Kind}|{i.Label}|{i.Full}|{i.Rect}|{i.Cell}|{i.Selectable}")
        .Concat(current.Captions.Select(c=>$"caption|{c.Label}|{c.Rect}|{c.Cell}")).Concat(current.Unusable.Select(u=>$"unusable|{u}")).Append("dialog "+current.DialogVisible).ToArray();
#if BULK
    internal static (List<AutomationElement> Found,int Requests) Through(AutomationElement root,CacheRequest facts,bool together,List<AutomationElement>? into=null){
        var found=into??new List<AutomationElement>();
        var reader=new ChildReader(facts,()=>false);
        var pending=new Queue<(AutomationElement Element,bool Strip)>();pending.Enqueue((root,false));
        while(pending.Count>0 && found.Count<1200){
            var (parent,strip)=pending.Dequeue();
            foreach(var a in reader.Read(parent,strip,together)){
                if(found.Count>=1200)break;
                found.Add(a);
                var k=a.Cached.ControlType;
                if(!a.Cached.IsPassword && !a.Cached.IsOffscreen && k!=ControlType.Text && k!=ControlType.Image && k!=ControlType.Separator)pending.Enqueue((a,k==ControlType.Tab));
            }
        }
        return (found,reader.Requests);
    }
#else
    internal static (List<AutomationElement> Found,int Requests) Through(AutomationElement root,CacheRequest facts,bool together,List<AutomationElement>? into=null)=>throw new Exception("Needs src/BulkRead.cs");
#endif
    internal static IEnumerable<string> Painted(AutomationElement link)=>PaintedText(link).Select(c=>c.IsOffscreen+"|"+c.BoundingRectangle+"|"+c.Name);
    internal static string TabKey(nint h,AutomationElement page)=>CurrentTabKey(h,page);
    internal static int Count()=>current!.Items.Count;
    internal static int Locate(string kind,string label)=>current!.Items.FindIndex(i=>i.Kind==kind && i.Label==label)+1;
    internal static AutomationElement ElementOf(int id)=>current!.Items[id-1].Element;
}
