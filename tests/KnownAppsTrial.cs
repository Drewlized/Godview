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

// Known steps and lists of presses in real Windows programs, on a disposable computer with a visible
// desktop. The controls, signals, presses and keys are real. Only "yes" to a question is given by the
// test, and every question is written down. No AI model runs. Everything typed is made up.
internal static class KnownAppsTrial{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    static int passed,failed;
    static readonly List<string> asked=[];
    static void Log(string text){Console.WriteLine(text);File.AppendAllText("verification.txt",text+"\n");}
    static void Check(bool ok,string what){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+what);}

    [STAThread]
    static int Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        if(!args.Contains("--disposable") || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"){Console.WriteLine("Only for a disposable GitHub computer.");return 2;}
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        Task.Run(Trials).GetAwaiter().GetResult();
        Log($"{passed} passed, {failed} failed");
        Log(failed==0?"PASS known apps":"FAIL known apps");
        return failed==0?0:1;
    }

    // One program for one trial. Closed by its window, and then only the process that was started here.
    sealed class App:IDisposable{
        readonly Process? started;internal readonly nint Window;
        internal App(string file,string arguments,string title){
            var before=Windows(title);
            started=Process.Start(new ProcessStartInfo(file,arguments){UseShellExecute=true});
            for(int i=0;i<150 && Window==0;i++){Thread.Sleep(100);Window=Windows(title).Except(before).FirstOrDefault();}
            if(Window==0)throw new Exception("no window called "+title);
            Thread.Sleep(1200);
            Front(Window);
        }
        internal static nint[] Windows(string title)=>AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>()
            .Where(w=>{try{return w.Current.Name.Contains(title,StringComparison.OrdinalIgnoreCase);}catch(ElementNotAvailableException){return false;}}).Select(w=>(nint)w.Current.NativeWindowHandle).Where(h=>h!=0).ToArray();
        // Closes a menu that a failed trial left open.
        internal static void Leave(){for(int i=0;i<3;i++){keybd_event(27,0,0,0);keybd_event(27,0,2,0);Thread.Sleep(80);}}
        internal static void Front(nint h){
            for(int i=0;i<10 && GetForegroundWindow()!=h;i++){
                // Windows lets a program come forward after it had a key.
                keybd_event(0x87,0,0,0);keybd_event(0x87,0,2,0);
                ShowWindow(h,5);SetForegroundWindow(h);Thread.Sleep(200);
            }
            Thread.Sleep(300);
        }
        public void Dispose(){
            PostMessage(Window,0x10,0,0);Thread.Sleep(600);
            try{if(started is {HasExited:false})started.Kill(true);}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            started?.Dispose();Thread.Sleep(300);
        }
    }
    sealed class Free:IDisposable{public void Dispose(){}}
    static Desktop.FastDesk Desk(nint h,List<string> did)=>Desktop.FastDesk.For(h,Desktop.Measure(),new(
        t=>{t.ThrowIfCancellationRequested();return Task.CompletedTask;},()=>{},_=>Task.FromResult<IDisposable>(new Free()),null,
        (question,_,_)=>{asked.Add(question);return Task.CompletedTask;},Did:(_,_,text)=>did.Add(text)))!;

    // Everything that is known about a failure, in names of controls only.
    static void Tell(nint h,FastNotes notes,List<string> did,Desktop.FastDesk? desk){
        Log("  trouble: "+desk?.Trouble);
        try{Log("  seen: "+string.Join(", ",desk?.Screen(default).GetAwaiter().GetResult()?.Controls.Take(60).Select(c=>c.Kind+" “"+c.Name+"”")??["nothing"]));}catch(Exception e){Log("  seen: "+e.GetType().Name);}
        foreach(var n in notes.Read())Log($"  note {n.What} {n.Label} {(n.Why==FastWhy.None?"":n.Why)}");
        foreach(string d in did)Log("  did "+d);
        try{
            var front=GetForegroundWindow();
            Log($"  in front: {(front==h?"the app":Desktop.Name(front))}");
            var all=AutomationElement.FromHandle(front==0?h:front).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsOffscreenProperty,false)).Cast<AutomationElement>().Take(120)
                .Select(a=>{var c=a.Current;return c.ControlType.ProgrammaticName.Replace("ControlType.","")+" “"+(c.Name.Length>50?c.Name[..50]:c.Name)+"”";});
            Log("  controls: "+string.Join(", ",all));
        }catch(Exception e){Log("  controls could not be read: "+e.GetType().Name);}
    }
    static async Task<T?> Run<T>(string what,nint h,Func<Desktop.FastDesk,FastNotes,CancellationToken,Task<T>> work,Func<T,List<string>,(bool,string)> judge){
        var notes=new FastNotes();var did=new List<string>();asked.Clear();
        SetCursorPos(1000,20);Thread.Sleep(50);
        Desktop.FastDesk? desk=null;
        var time=Stopwatch.StartNew();
        using var limit=new CancellationTokenSource(60_000);
        try{
            desk=Desk(h,did);
            var r=await work(desk,notes,limit.Token);
            var (ok,why)=judge(r,did);
            Check(ok,$"{what}: {why} {time.ElapsedMilliseconds} ms{(asked.Count==0?"":", asked: "+string.Join(" / ",asked))}");
            if(!ok)Tell(h,notes,did,desk);
            return r;
        }catch(Exception e){Check(false,what+": "+e.GetType().Name+" "+e.Message);Tell(h,notes,did,desk);return default;}
    }
    // All steps done, each checked, and nothing asked beyond what is expected.
    static Task<FastResult> Skill(string what,nint h,string json,int questions=0)=>Run(what,h,(desk,notes,t)=>{
        var steps=KnownSteps.Read(json);
        if(KnownSteps.Problems(steps,true) is {Count:>0} bad)throw new Exception(string.Join(" ",bad));
        return new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System).Carry(steps,true,notes,t);
    },(r,_)=>(r is {Finished:true,Confirmed:true} && asked.Count==questions,$"{r.Why}, {r.Done} done, {(r.Confirmed?"checked":"not checked")},"));
    static Task<FastResult> Says(string request,nint h,int presses)=>Run("“"+request+"”",h,(desk,notes,t)=>
        FastTask.Run(request,new FastPlanner(desk.Screen,null,Desktop.LastingEffect,TimeProvider.System),new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System),notes,t),
        (r,did)=>(r.Finished && did.Count==presses && asked.Count==0,$"{r.Why}, {did.Count} pressed,"));
    static async Task With(string name,Func<App> open,Func<nint,Task> work){
        Log("--- "+name);
        try{using var app=open();if(GetForegroundWindow()!=app.Window)Log("  the window is not in front");await work(app.Window);}
        catch(Exception e){Check(false,name+": "+e.GetType().Name+" "+e.Message);}
    }

    static async Task Trials(){
        string page=Path.GetFullPath("page.html"),text=Path.GetFullPath("made-up.txt");
        File.WriteAllText(text,"");
        File.WriteAllText(page,"""
            <!doctype html><meta charset=utf-8><title>Practice page</title><style>body{font:18px sans-serif}button,label,input{margin:12px;padding:8px}</style>
            <button onclick="setTimeout(()=>l.hidden=false,700)">Library</button>
            <button id=l hidden onclick="setTimeout(()=>r.hidden=false,400)">Photos</button>
            <button id=r hidden onclick="document.title='Recent photos';d.hidden=false">Recent</button>
            <p id=d hidden>Everything is ready</p>
            <label><input type=checkbox onchange="s.textContent=this.checked?'Shuffle is on':'Shuffle is off'"> Shuffle songs</label><p id=s>Shuffle is off</p>
            <label>Playlist name <input id=n></label>
            <button onclick="g.textContent='Deleted'">Delete playlist</button><p id=g></p>
            """);

        await With("Notepad",()=>new("notepad.exe","\""+text+"\"","made-up"),async h=>{
            await Skill("open the Font window and close it",h,"""
                [{"do":"press","name":["Format"],"role":"Button","then":{"see":["Font..."]}},
                 {"do":"press","name":["Font..."],"role":"MenuItem","then":{"see":["Font style:"]}},
                 {"do":"key","key":"Esc","then":{"gone":["Font style:"]}}]
                """,1);
            App.Front(h);App.Leave();
            await Skill("write a line and read it back",h,"""[{"do":"fill","name":["Text Editor","Text editor"],"role":"Document","text":"Milk, bread and 12 eggs"}]""");
            App.Front(h);App.Leave();
            await Skill("a key opens Find, and the field is filled",h,"""
                [{"do":"key","key":"Ctrl+F","then":{"see":["Find what:"]}},
                 {"do":"fill","name":["Find what:"],"role":"Edit","text":"bread"},
                 {"do":"key","key":"Esc","then":{"gone":["Find what:"]}}]
                """);
            App.Front(h);App.Leave();
            await Says("click View, then click Zoom, then click Zoom In",h,3);
            App.Front(h);App.Leave();
            await Run("undo needs a yes",h,(desk,notes,t)=>new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System).Carry(
                KnownSteps.Read("""[{"do":"key","key":"Ctrl+Z","then":{"unsure":true}}]"""),true,notes,t),(r,did)=>(r is {Finished:true,Confirmed:false} && did.Count==1 && asked.Count==1,"sent once, not called checked,"));
        });
        await With("Paint",()=>new("mspaint.exe","","Paint"),async h=>{
            foreach(AutomationElement tab in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem)))
                Log("  tab "+tab.Current.Name+": "+string.Join(", ",tab.GetSupportedPatterns().Select(p=>p.ProgrammaticName))+", "+tab.Current.FrameworkId+", "+tab.Current.ClassName);
            await Skill("the View tab and the rulers",h,"""
                [{"do":"press","name":["View"],"role":"TabItem","then":{"see":["Rulers"]}},
                 {"do":"set","name":["Rulers"],"role":"CheckBox","on":true},
                 {"do":"set","name":["Rulers"],"role":"CheckBox","on":false}]
                """,1);
        });
        await With("Settings",()=>new("ms-settings:personalization-colors","","Settings"),async h=>{
            await Skill("transparency on and off",h,"""
                [{"do":"set","name":["Transparency effects"],"role":"Button","on":true},
                 {"do":"set","name":["Transparency effects"],"role":"Button","on":false}]
                """,1);
        });
        foreach(string browser in new[]{"msedge.exe","chrome.exe"})
            await With(browser,()=>new(browser,"--no-first-run --no-default-browser-check --force-renderer-accessibility --user-data-dir=\""+Path.GetFullPath("profile-"+browser)+"\" --app=\"file:///"+page.Replace('\\','/')+"\"","Practice page"),async h=>{
                await Says("click Library, then click Photos and then open Recent",h,3);
                await Skill("a check box and a field on a page",h,"""
                    [{"do":"set","name":["Shuffle songs"],"role":"CheckBox","on":true},
                     {"do":"fill","name":["Playlist name"],"role":"Edit","text":"Sunday walk"},
                     {"do":"fill","name":["Playlist name"],"role":"Edit","text":"Sunday walk"}]
                    """,1);
                await Run("a button that deletes",h,(desk,notes,t)=>new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System).Carry(
                    KnownSteps.Read("""[{"do":"press","name":["Delete playlist"],"role":"Button","then":{"see":["Deleted"]},"wait":3000}]"""),false,notes,t),
                    (r,did)=>(r.Why is FastWhy.Person or FastWhy.Approval && did.Count==0,"found and left alone, "+r.Why+","));
                using var stop=new CancellationTokenSource(700);
                await Run("“stop” while a page is slow",h,async (desk,notes,t)=>{
                    try{await new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System).Carry(KnownSteps.Read("""[{"do":"wait","then":{"see":["Never there"]},"wait":20000}]"""),true,notes,stop.Token);return false;}
                    catch(OperationCanceledException){return true;}
                },(ended,did)=>(ended && did.Count==0,"ended,"));
            });
        for(int i=0;i<100 && Volatile.Read(ref Desktop.FastWatch.Listening)>0;i++)await Task.Delay(20);
        Check(Volatile.Read(ref Desktop.FastWatch.Listening)==0,"nothing is left listening");
    }
}
