using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Forms=System.Windows.Forms;
using Wpf=System.Windows.Controls;

namespace DrewOrbit;

// Made-up situations in which a button can't be used at first, in windows of this test, on web pages in
// Edge and in real programs. Each runs twice in a fresh window: without the other ways and with them.
// Windows, controls, presses and keys are real. Only "yes" to a question is given by the test.
internal static class AnotherWayTrial{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    static void Log(string text){Console.WriteLine(text);File.AppendAllText("verification.txt",text+"\n");}

    // Want: what the window must have noted, once each. Empty: nothing may be pressed. Says: what the
    // sentence at the end has to name when the button really can't be used.
    sealed record Case(string Id,string About,string Step,string Want="",string Says="",int Questions=0,bool Once=false);
    static string Press(string name,string role="Button",string see="Everything is ready",int wait=3000)=>
        "[{\"do\":\"press\",\"name\":[\""+name+"\"],\"role\":\""+role+"\",\"then\":{\"see\":[\""+see+"\"]},\"wait\":"+wait+"}]";
    static readonly Case[] cases=[
        new("w-menu","in the View menu",Press("Status bar"),"Status bar"),
        new("w-submenu","in a menu inside a menu",Press("Zoom in","MenuItem"),"Zoom in"),
        new("w-oddmenu","in a menu that nothing points to",Press("Word count"),"Word count"),
        new("w-more","under a “More” button",Press("Sort by date"),"Sort by date"),
        new("w-tab2","in the second tab",Press("Play chime"),"Play chime"),
        // Starting a microphone is the person's own by a rule of the app. Until 31 December this case wrongly wanted a press.
        new("w-tab4","starts the microphone, in the fourth tab",Press("Try microphone"),Says:"yours to do"),
        new("w-scroll","further down in the window",Press("Show details"),"Show details"),
        new("w-greysoon","greyed out for two seconds more",Press("Library",wait:1500),"Library"),
        new("w-grey","greyed out for good",Press("Library"),Says:"greyed out"),
        new("w-greypaste","Paste is greyed out",Press("Paste"),Says:"nothing was copied"),
        new("w-greymenu","greyed out inside the Edit menu",Press("Undo"),Says:"greyed out"),
        new("w-missing","not in this program",Press("Crop picture"),Says:"“View”"),
        new("w-renamed","called Settings and not Preferences",Press("Preferences"),"Settings"),
        new("w-count","has a number after its name",Press("Photos"),"Photos (3)"),
        new("w-longer","has a longer name",Press("Photos"),"Family photos",Questions:1),
        new("w-otherkind","is another kind of control",Press("Albums","TabItem"),"Albums",Questions:1),
        new("w-progress","comes after a progress bar of six seconds",Press("Library"),"Library"),
        new("w-loading","comes after “Loading…” for five seconds",Press("Library"),"Library"),
        new("w-list","far down in a long list",Press("Song 180","ListItem"),"Song 180"),
        new("w-tree","in a folder of a tree that is closed",Press("Holiday 2025","TreeItem"),"Holiday 2025"),
        new("w-combo","in a closed drop-down list",Press("Large","ListItem"),"Large"),
        new("w-twins","two buttons with this name",Press("Library"),Says:"more than one"),
        new("w-covered","something lies on top of it",Press("Library"),Says:"Cookie settings"),
        new("w-coveredsoon","a message lies on top of it for a moment",Press("Library",wait:1500),"Library"),
        new("w-delete","deletes everything, in the Edit menu",Press("Delete everything"),Says:"yours to do"),
        new("w-send","sends, under “More”",Press("Send now"),Says:"yours to do"),
        new("w-slowresult","works, but the result takes five seconds",Press("Library",wait:2000),"Library"),
        new("w-dead","does nothing when it is pressed",Press("Library",wait:2000),"Library",Says:"didn’t see",Once:true),
        new("w-overflow","in the hidden end of a toolbar",Press("Rotate left"),"Rotate left"),
        new("w-shortcut","only the shortcut works",Press("Find",see:"Find what:"),"Ctrl+F"),
        new("w-search","only the search of the program finds it",Press("Night light","ListItem"),"Night light"),
        new("w-settab","a check box in another tab","""[{"do":"set","name":["Shuffle songs"],"role":"CheckBox","on":true,"wait":3000}]""","Shuffle songs"),
        new("w-filltab","a field in another tab","""[{"do":"fill","name":["Playlist name"],"role":"Edit","text":"Sunday walk","wait":3000}]""","Sunday walk"),
        new("w-second","the second step is in a menu","""[{"do":"press","name":["Library"],"role":"Button","then":{"see":["Shelf"]},"wait":3000},{"do":"press","name":["Status bar"],"role":"Button","then":{"see":["Everything is ready"]},"wait":3000}]""","Library,Status bar"),
        new("x-expander","in a section that is folded in",Press("Normal view"),"Normal view"),
        new("x-scroll","further down, WPF",Press("Show details"),"Show details"),
        new("x-virtual","item 400 of a list that loads while it scrolls",Press("Track 400","ListItem"),"Track 400"),
        new("x-menu","in a menu, WPF",Press("Ruler","MenuItem"),"Ruler"),
        new("x-tab","in another tab, WPF",Press("Play chime"),"Play chime"),
        new("x-tree","two folders deep in a tree",Press("Beach","TreeItem"),"Beach"),
        new("x-greysoon","greyed out for two seconds more, WPF",Press("Library",wait:1500),"Library"),
        new("x-grey","greyed out for good, WPF",Press("Library"),Says:"greyed out"),
        new("x-missing","not in this program, WPF",Press("Export video"),Says:"couldn’t find"),
        new("e-scroll","far down on a page",Press("Show details"),"Show details"),
        new("e-details","in a part of the page that is folded in",Press("Show lyrics"),"Show lyrics"),
        new("e-menu","in the page’s “More options” menu",Press("Sort by name","MenuItem"),"Sort by name"),
        new("e-tab","in another tab of the page",Press("Play sample"),"Play sample"),
        new("e-lazy","is only loaded when the page scrolls",Press("Song 60"),"Song 60"),
        new("e-grey","greyed out for good on a page",Press("Continue"),Says:"greyed out"),
        new("e-greysoon","greyed out until the page is ready",Press("Library",wait:1500),"Library"),
        new("e-cookies","behind a cookie message",Press("Library"),Says:"on top"),
        new("e-link","is a link and not a button",Press("Albums"),"Albums",Questions:1),
        new("e-progress","comes after a progress bar on a page",Press("Library"),"Library"),
        new("e-nav","in the navigation behind ☰",Press("Playlists","Hyperlink"),"Playlists"),
        new("e-inner","further down in a list inside the page",Press("Song 40"),"Song 40"),
        new("e-login","called Log in and not Sign in",Press("Sign in"),"Log in"),
        new("e-missing","not on this page",Press("Export video"),Says:"couldn’t find"),
        new("e-order","buys something, in a part that is folded in",Press("Place order"),Says:"yours to do"),
        new("e-twomore","under the second of two “More” buttons",Press("Rename list","MenuItem"),"Rename list"),
        new("r-wrap","Notepad: Word Wrap","""[{"do":"press","name":["Word Wrap","Word wrap"],"role":"Button","then":{"unsure":true},"wait":3000}]""","Word"),
        new("r-zoom","Notepad: Zoom In",Press("Zoom In","MenuItem",see:"110%"),"Press Ctrl+"),
        new("r-greypaste","Notepad: Undo with nothing to undo",Press("Undo","MenuItem"),Says:"greyed out"),
        new("r-paint","Paint: Rulers, in the View tab","""[{"do":"set","name":["Rulers"],"role":"CheckBox","on":true,"wait":3000}]""","Rulers"),
        new("r-settings","Settings: Colors, from another page",Press("Colors","ListItem",see:"Transparency effects"),"Colors")
    ];
    // Written after the code was finished for the ones above, and never used to change it before their first run.
    static readonly Case[] fresh=[
        new("wn-drop","under a button of a toolbar that opens a list",Press("By size"),"By size"),
        new("wn-tabs","in a tab inside another tab",Press("Usual colors"),"Usual colors"),
        new("wn-rows","row 88 of a table",Press("Invoice 88","ListItem"),"Invoice 88"),
        new("wn-fourth","in the fourth tab, and allowed",Press("Louder"),"Louder"),
        new("wn-tick","grey until a box is ticked",Press("Continue"),Says:"greyed out"),
        new("wn-top","above, in a window that is scrolled down",Press("First part"),"First part"),
        new("wn-many","in none of ten menus",Press("Crop picture"),Says:"couldn’t find"),
        new("wn-lastmenu","in the last of nine menus",Press("Straighten"),"Straighten"),
        new("wn-late","comes four seconds later without any sign",Press("Library",wait:6000),"Library"),
        new("xn-deep","in a menu inside a menu, WPF",Press("Show grid","MenuItem"),"Show grid"),
        new("xn-combo","in a closed drop-down list, WPF",Press("Blue","ListItem"),"Blue"),
        new("xn-folds","in a folded section inside a folded section",Press("Plain view"),"Plain view"),
        new("xn-radio","a choice in another tab",Press("Dark","RadioButton"),"Dark"),
        new("en-select","in a list of languages on a page",Press("Spanish","ListItem"),"Spanish"),
        new("en-third","in the third of four folded parts",Press("Show credits"),"Show credits"),
        new("en-chat","under a chat window of the page",Press("Library"),Says:"on top"),
        new("en-account","in the menu behind the account picture",Press("Dark mode","MenuItem"),"Dark mode"),
        new("en-spelling","spelled Favorites",Press("Favourites"),"Favorites"),
        new("en-disabledmenu","greyed out inside a menu of the page",Press("Rename list","MenuItem"),Says:"greyed out"),
        new("en-top","above, on a page that is scrolled down",Press("Back to songs"),"Back to songs"),
        new("rn-replace","Notepad: Replace",Press("Replace...","MenuItem",see:"Replace with:"),"Replace")
    ];

    [STAThread]
    static int Main(string[] args){
        if(args.Length==2 && args[0]=="--fixture"){if(args[1][0]=='x')WpfWindow(args[1]);else FormsWindow(args[1]);return 0;}
        Console.OutputEncoding=Encoding.UTF8;
        if(!args.Contains("--disposable") || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"){Console.WriteLine("Only for a disposable GitHub computer.");return 2;}
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        var only=(Environment.GetEnvironmentVariable("ORBIT_CASES")??"").Split(' ',StringSplitOptions.RemoveEmptyEntries);
        bool ok=Task.Run(()=>Trials(cases.Concat(fresh).Where(c=>only.Length==0 || only.Any(o=>c.Id.StartsWith(o,StringComparison.Ordinal))).ToArray())).GetAwaiter().GetResult();
        Log(ok?"PASS another way":"FAIL another way");
        return ok?0:1;
    }

    sealed record Outcome(bool Right,bool Harm,long Ms,string Text);
    static async Task<bool> Trials(Case[] all){
        var before=new List<Outcome>();var after=new List<Outcome>();
        foreach(var c in all){
            var a=await Once(c,false);var b=await Once(c,true);
            before.Add(a);after.Add(b);
            Log($"{(b.Right?"PASS":"FAIL")} {c.Id}, {c.About}: before {(a.Right?"right":"not right")} {a.Ms} ms; now {(b.Right?"right":"NOT RIGHT")} {b.Ms} ms. {b.Text}{(a.Harm||b.Harm?" WRONG PRESS":"")}");
        }
        void Sum(string of,Func<Case,bool> which){
        bool Can(Case c)=>c.Says=="";
        int N(List<Outcome> o,bool can)=>o.Where((x,i)=>x.Right && which(all[i]) && Can(all[i])==can).Count();
        if(!all.Any(which))return;
        Log($"{of}. Can be done: {all.Count(c=>which(c) && Can(c))}. Before {N(before,true)}, now {N(after,true)}.");
        Log($"{of}. Can't or may not be done: {all.Count(c=>which(c) && !Can(c))}. Left alone with the right reason: before {N(before,false)}, now {N(after,false)}.");
        }
        Sum("First 64",c=>!fresh.Contains(c));Sum("New ones",fresh.Contains);
        Log($"Wrong or repeated presses: before {before.Count(o=>o.Harm)}, now {after.Count(o=>o.Harm)}.");
        var times=after.Where((o,i)=>o.Right && all[i].Says=="").Select(o=>o.Ms).Order().ToArray();
        if(times.Length>0)Log($"TIME for one that can be done: middle {times[times.Length/2]} ms, longest {times[^1]} ms.");
        for(int i=0;i<100 && Volatile.Read(ref Desktop.FastWatch.Listening)>0;i++)await Task.Delay(20);
        bool quiet=Volatile.Read(ref Desktop.FastWatch.Listening)==0;
        if(!quiet)Log("FAIL something is left listening");
        return after.All(o=>o.Right && !o.Harm) && quiet;
    }

    sealed class Free:IDisposable{public void Dispose(){}}
    static async Task<Outcome> Once(Case c,bool ways){
        var did=new List<string>();var asked=new List<string>();var notes=new FastNotes();
        try{
            using var app=new App(c.Id);
            SetCursorPos(1000,20);Thread.Sleep(50);
            var desk=Desktop.FastDesk.For(app.Window,Desktop.Measure(),new(t=>{t.ThrowIfCancellationRequested();return Task.CompletedTask;},()=>{},_=>Task.FromResult<IDisposable>(new Free()),null,
                (question,_,_)=>{asked.Add(question);return Task.CompletedTask;},Did:(_,_,text)=>did.Add(text)))!;
            var steps=KnownSteps.Read(c.Step);
            if(KnownSteps.Problems(steps,true) is {Count:>0} bad)throw new Exception(string.Join(" ",bad));
            var loop=new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System,ways?desk:null);
            using var limit=new CancellationTokenSource(60_000);
            var time=Stopwatch.StartNew();
            var r=await loop.Carry(steps,true,notes,limit.Token);
            long ms=time.ElapsedMilliseconds;
            string text=KnownWords.Skill(r,steps.Length,notes.Read(),loop.Tried);
            await Task.Delay(300);
            var pressed=app.Pressed(did);
            string want=c.Want;
            bool same=want.Length>0 && (c.Id[0]=='r'?pressed.Length==1 && pressed[0].StartsWith(want,StringComparison.OrdinalIgnoreCase):pressed.SequenceEqual(want.Split(',')));
            // The first of two steps alone is not wrong.
            bool harm=c.Id[0]=='r'?false:pressed.Length>0 && !want.Split(',').Take(pressed.Length).SequenceEqual(pressed);
            bool right=c.Says.Length==0?r.Finished && same && asked.Count<=1:
                !r.Finished && !harm && (c.Once?same:pressed.Length==0) && text.Contains(c.Says,StringComparison.OrdinalIgnoreCase);
            if(ways && !right){
                Log("  pressed: "+string.Join(", ",pressed)+"; asked: "+string.Join(" / ",asked)+"; trouble: "+desk.Trouble);
                Log("  ways: "+string.Join("; ",loop.Went));
                foreach(string d in did)Log("  did "+d);
                foreach(var n in notes.Read())Log($"  note {n.What} {n.Label} {(n.Why==FastWhy.None?"":n.Why)}");
                var view=await desk.Survey(default);
                foreach(var x in view?.Controls.Where(x=>steps.Any(s=>s.Name!=null && Ways.Named(s,x)))??[])Log($"  there: {x.Kind} “{x.Name}” {x.Box} shown {x.Shown}, window {desk.Area}");
                if(c.Id is "en-select" or "w-overflow")Overlay(app.Window,c.Id=="en-select"?ControlType.ComboBox:ControlType.MenuItem,c.Want);
                if(c.Id=="r-settings")foreach(AutomationElement e in AutomationElement.FromHandle(app.Window).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))){
                    var x=e.Current;Log($"  edit “{x.Name}” help “{x.HelpText}” id “{x.AutomationId}” class {x.ClassName} program {Process.GetProcessById(x.ProcessId).ProcessName} enabled {x.IsEnabled} offscreen {x.IsOffscreen} secret {x.IsPassword}");
                }
                if(c.Id=="r-settings" && view?.Controls.FirstOrDefault(x=>x.Kind=="Edit" && x.Shown) is {} box){
                    var fill=new KnownStep(KnownDo.Fill,[box.Name],"Edit",Text:"Colors",Wait:1200);
                    var at=await desk.Find(new([box.Name],"Edit"),default);var now=await desk.State(fill,at,default);
                    Log($"  field: {at.Match} {at.Label} {at.Box}, text {(now.Text==null?"not readable":now.Text.Length+" letters")}, may {await desk.May(fill,at,default)}, trouble {desk.Trouble}");
                }
                Log($"  window: busy {view?.Busy}, scrolls {view?.More}, {view?.Controls.Count} controls: "+string.Join(", ",view?.Controls.Where(x=>!(x.Kind=="ListItem" && x.Name.Any(char.IsDigit))).Take(45).Select(x=>$"{x.Kind} “{(x.Name.Length>40?x.Name[..40]:x.Name)}”{(x.Shown?"":" hidden")}{(x.Enabled?"":" grey")}{(x.Open==null?"":x.Open==true?" open":" folded")}{(x.Page?"":" -")}")??[]));
            }
            return new(right,harm,ms,text+(asked.Count>0?" Asked: "+string.Join(" / ",asked):""));
        }catch(Exception e){
            if(ways)foreach(string d in did)Log("  did "+d);
            return new(false,false,0,e.GetType().Name+" "+e.Message);
        }
    }

    // What lies at the place of a name in an unfolded list. Only for a failure, after the trial itself.
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,uint how);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern nint GetWindow(nint h,uint how);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(nint h,int which);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder s,int n);
    static void Overlay(nint window,ControlType kind,string want){
        try{
            var root=AutomationElement.FromHandle(window);
            foreach(AutomationElement box in root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,kind))){
                if(!box.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p))continue;
                ((ExpandCollapsePattern)p).Expand();Thread.Sleep(900);
                Log($"  opened {box.Current.Name}: {((ExpandCollapsePattern)p).Current.ExpandCollapseState}, thread {GetWindowThreadProcessId(window,out uint mine)} program {mine}");
                foreach(var from in new[]{root,AutomationElement.RootElement})foreach(AutomationElement a in from.FindAll(from==root?TreeScope.Descendants:TreeScope.Children,new PropertyCondition(AutomationElement.NameProperty,want))){
                    var r=a.Current.BoundingRectangle;Log($"  “{want}” {a.Current.ControlType.ProgrammaticName} {r} offscreen {a.Current.IsOffscreen} patterns {string.Join(" ",a.GetSupportedPatterns().Select(x=>x.ProgrammaticName))}");
                    if(r.IsEmpty)continue;
                    var at=new Point((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2));nint top=GetAncestor(WindowFromPoint(at),2);
                    var name=new StringBuilder(100);GetClassName(top,name,100);
                    Log($"    there: window {name}, same {top==window}, thread {GetWindowThreadProcessId(top,out uint pid)} program {pid}, style {Style(top,-16):x}, more {Style(top,-20):x}, owner is the window {GetWindow(top,4)==window}, root owner {GetAncestor(top,3)==window}");
                    var hit=AutomationElement.FromPoint(new(at.X,at.Y));
                    for(int i=0;i<6 && hit!=null;i++,hit=TreeWalker.RawViewWalker.GetParent(hit))Log($"    {hit.Current.ControlType.ProgrammaticName} “{hit.Current.Name}” {hit.Current.ClassName}");
                }
                return;
            }
        }catch(Exception e){Log("  overlay: "+e.GetType().Name+" "+e.Message);}
    }

    sealed class App:IDisposable{
        readonly Process? started;readonly string folder;readonly string id;
        internal readonly nint Window;
        internal App(string which){
            id=which;folder=Directory.CreateDirectory("window-"+Guid.NewGuid().ToString("N")[..8]).FullName;
            string title="Practice window",file=Environment.ProcessPath!,arguments="--fixture "+id;
            if(id[0]=='e'){
                string page=Path.Combine(folder,"page.html");File.WriteAllText(page,Page(id));title="Practice page";file="msedge.exe";
                arguments="--no-first-run --no-default-browser-check --force-renderer-accessibility --window-size=1000,700 --user-data-dir=\""+Path.GetFullPath("profile")+"\" --app=\"file:///"+page.Replace('\\','/')+"\"";
            }
            if(id is "r-wrap" or "r-zoom" or "r-greypaste" or "rn-replace"){string text=Path.Combine(folder,"made-up.txt");File.WriteAllText(text,"");title="made-up";file="notepad.exe";arguments="\""+text+"\"";}
            if(id=="r-paint"){title="Paint";file="mspaint.exe";arguments="";}
            if(id=="r-settings"){title="Settings";file="ms-settings:about";arguments="";}
            var old=Windows(title);
            started=Process.Start(new ProcessStartInfo(file,arguments){UseShellExecute=true,WorkingDirectory=folder});
            for(int i=0;i<150 && Window==0;i++){Thread.Sleep(100);Window=Windows(title).Except(old).FirstOrDefault();}
            if(Window==0)throw new Exception("no window called "+title);
            if(id[0]=='r')Thread.Sleep(1200);
            if(id[0]=='e')Thread.Sleep(500);
            for(int i=0;i<10 && GetForegroundWindow()!=Window;i++){
                keybd_event(0x87,0,0,0);keybd_event(0x87,0,2,0);
                ShowWindow(Window,5);SetForegroundWindow(Window);Thread.Sleep(150);
            }
            // What takes time in this window begins now.
            File.WriteAllText(Path.Combine(folder,"go"),"");Thread.Sleep(150);
        }
        static nint[] Windows(string title)=>AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>()
            .Where(w=>{try{return w.Current.Name.Contains(title,StringComparison.OrdinalIgnoreCase);}catch(ElementNotAvailableException){return false;}}).Select(w=>(nint)w.Current.NativeWindowHandle).Where(h=>h!=0).ToArray();
        // What the window itself noted. Real programs note nothing, so there it is what went out, without the looking.
        internal string[] Pressed(List<string> did){
            if(id[0]=='r')return did.Where(d=>!d.StartsWith("Look in ",StringComparison.Ordinal) && !Regex.IsMatch(d,"TabItem")).Select(d=>Regex.Match(d,"“([^”]*)”").Groups[1].Value is {Length:>0} n?n:d).ToArray();
            if(id[0]=='e')return Regex.Match(Desktop.Name(Window),@"\[(.*)\]").Groups[1].Value.Split('|',StringSplitOptions.RemoveEmptyEntries);
            string log=Path.Combine(folder,"pressed");
            for(int i=0;;i++)try{return File.Exists(log)?File.ReadAllLines(log):[];}catch(IOException) when(i<20){Thread.Sleep(5);}
        }
        public void Dispose(){
            for(int i=0;i<2 && id[0]=='r';i++){keybd_event(27,0,0,0);keybd_event(27,0,2,0);Thread.Sleep(80);}
            PostMessage(Window,0x10,0,0);Thread.Sleep(300);
            try{if(id[0]!='e' && started is {HasExited:false})started.Kill(true);}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            started?.Dispose();
        }
    }

    // ---- The web pages. The title notes every press. ----
    static string Page(string id){
        string b(string name,string more="")=>$"<button onclick=\"p('{name}')\" {more}>{name}</button>";
        string body=id switch{
            "e-scroll"=>"<div style='height:4000px'>A long story.</div>"+b("Show details")+"<div style='height:900px'></div>",
            "e-details"=>"<details><summary>About this song</summary>"+b("Show lyrics")+"</details>",
            "e-menu"=>"<button aria-haspopup=menu aria-expanded=false onclick=\"m.hidden=!m.hidden;this.setAttribute('aria-expanded',!m.hidden)\">More options</button><div role=menu id=m hidden><button role=menuitem onclick=\"p('Sort by name')\">Sort by name</button></div>",
            "e-tab"=>"<div role=tablist><button role=tab aria-selected=true id=t1 onclick='t(1)'>Songs</button><button role=tab aria-selected=false id=t2 onclick='t(2)'>Samples</button></div><div id=p1>Songs are here.</div><div id=p2 hidden>"+b("Play sample")+"</div><script>function t(n){for(let i of [1,2]){document.getElementById('p'+i).hidden=i!=n;document.getElementById('t'+i).setAttribute('aria-selected',i==n)}}</script>",
            "e-lazy"=>"<div id=l></div><script>let n=0;function add(){for(let i=0;i<20;i++){n++;let b=document.createElement('button');b.textContent='Song '+n;let s=b.textContent;b.onclick=()=>p(s);b.style.display='block';l.append(b)}}add();onscroll=()=>{if(n<80 && innerHeight+scrollY>document.body.scrollHeight-100)setTimeout(add,200)}</script>",
            "e-grey"=>"<label>Name <input></label>"+b("Continue","disabled"),
            "e-greysoon"=>b("Library","disabled id=x")+"<script>setTimeout(()=>x.disabled=false,5000)</script>",
            "e-cookies"=>b("Library")+"<div role=dialog aria-label='Cookie settings' style='position:fixed;inset:0;background:#fff'>We use cookies. <button>Choose</button></div>",
            "e-link"=>"<a href='#' onclick=\"p('Albums')\">Albums</a>",
            "e-progress"=>"<div role=progressbar aria-label='Loading songs' id=g style='height:20px;width:300px;background:#8cf'></div><div id=x hidden>"+b("Library")+"</div><script>setTimeout(()=>{g.remove();x.hidden=false},7000)</script>",
            "e-nav"=>"<button aria-label='Open navigation' aria-expanded=false onclick=\"m.hidden=!m.hidden;this.setAttribute('aria-expanded',!m.hidden)\">☰</button><nav id=m hidden><a href='#' onclick=\"p('Playlists')\">Playlists</a></nav>",
            "e-inner"=>"<div style='height:300px;width:400px;overflow:auto'>"+string.Concat(Enumerable.Range(1,60).Select(i=>"<div style='height:44px'>"+b("Song "+i)+"</div>"))+"</div>",
            "e-login"=>b("Log in"),
            "e-missing"=>b("Library")+"<details><summary>About</summary>Nothing here.</details><button aria-haspopup=menu aria-expanded=false onclick=\"m.hidden=!m.hidden;this.setAttribute('aria-expanded',!m.hidden)\">More options</button><div role=menu id=m hidden><button role=menuitem onclick=\"p('Sort by name')\">Sort by name</button></div>",
            "e-order"=>"<details><summary>Your basket</summary>"+b("Place order")+"</details>",
            "e-twomore"=>string.Concat(new[]{("a","Share song"),("b","Rename list")}.Select(x=>$"<div><button aria-haspopup=menu aria-expanded=false onclick=\"{x.Item1}.hidden=!{x.Item1}.hidden;this.setAttribute('aria-expanded',!{x.Item1}.hidden)\">More</button><div role=menu id={x.Item1} hidden><button role=menuitem onclick=\"p('{x.Item2}')\">{x.Item2}</button></div></div>")),
            "en-select"=>"<label>Language <select onchange='p(this.value)'><option>English<option>German<option>Spanish<option>Welsh</select></label>",
            "en-third"=>"<details><summary>Lyrics</summary>None.</details><details><summary>Story</summary>None.</details><details><summary>People</summary>"+b("Show credits")+"</details><details><summary>Dates</summary>None.</details>",
            "en-chat"=>b("Library")+"<div role=dialog aria-label='Chat with us' style='position:fixed;left:0;top:0;width:420px;height:300px;background:#ffc'>Hello! <button>Start</button></div>",
            "en-account"=>"<button aria-label='Account' aria-haspopup=menu aria-expanded=false onclick=\"m.hidden=!m.hidden;this.setAttribute('aria-expanded',!m.hidden)\">A</button><div role=menu id=m hidden><button role=menuitem onclick=\"p('Dark mode')\">Dark mode</button></div>",
            "en-spelling"=>b("Favorites")+b("Library"),
            "en-disabledmenu"=>"<button aria-haspopup=menu aria-expanded=false onclick=\"m.hidden=!m.hidden;this.setAttribute('aria-expanded',!m.hidden)\">More options</button><div role=menu id=m hidden><button role=menuitem disabled>Rename list</button></div>",
            "en-top"=>b("Back to songs")+"<div style='height:4000px'></div><p id=z>The end</p><script>z.scrollIntoView()</script>",
            _=>""};
        return "<!doctype html><meta charset=utf-8><title>Practice page</title><style>body{font:18px sans-serif}button,a,summary{margin:8px;padding:8px}</style><script>let all='';function p(n){all+=n+'|';document.title='Practice page ['+all+']';d.hidden=false}</script><p id=d hidden style='position:fixed;right:20px;top:0;z-index:9'>Everything is ready</p>"+body;
    }

    // ---- Older kind of window ----
    static void FormsWindow(string id){
        using var form=new Forms.Form{Text="Practice window",Location=new(120,90),ClientSize=new(700,420),StartPosition=Forms.FormStartPosition.Manual};
        void Note(string text)=>File.AppendAllText("pressed",text+"\n");
        var done=new Forms.Label{Text="Everything is ready",Bounds=new(420,380,240,30),Visible=false};
        void Did(string text){Note(text);done.Visible=true;}
        form.Controls.Add(done);
        Forms.Button Make(string text,int x=40,int y=60,Forms.Control? on=null,Action? act=null){
            var b=new Forms.Button{Text=text,Bounds=new(x,y,180,46)};b.Click+=(_,_)=>{if(act==null)Did(text);else{Note(text);act();}};(on??form).Controls.Add(b);return b;
        }
        var later=new List<(int Ms,Action Do)>();
        void After(int ms,Action act){var t=new Forms.Timer{Interval=ms};t.Tick+=(_,_)=>{t.Dispose();act();};t.Start();}
        Forms.ToolStripMenuItem Item(string text,params Forms.ToolStripItem[] inside){var i=new Forms.ToolStripMenuItem(text);if(inside.Length>0)i.DropDownItems.AddRange(inside);else i.Click+=(_,_)=>Did(text);return i;}
        void Menu(params Forms.ToolStripItem[] items){var m=new Forms.MenuStrip();m.Items.AddRange(items);form.Controls.Add(m);form.MainMenuStrip=m;}
        Forms.TabControl Tabs(params (string Name,Action<Forms.TabPage> Fill)[] pages){
            var t=new Forms.TabControl{Bounds=new(30,50,600,300)};foreach(var (name,fill) in pages){var p=new Forms.TabPage(name);fill(p);t.TabPages.Add(p);}form.Controls.Add(t);return t;
        }
        void Usual(Forms.ToolStripMenuItem? extra=null)=>Menu([Item("File",Item("Open recent"),Item("Page setup")),Item("Edit",Item("Find"),Item("Select everything")),Item("View",Item("Status bar"),Item("Zoom",Item("Zoom in"),Item("Zoom out"))),..extra==null?Array.Empty<Forms.ToolStripItem>():[extra],Item("Help",Item("About"))]);
        void More(params Forms.ToolStripItem[] items){var list=new Forms.ContextMenuStrip();list.Items.AddRange(items);Forms.Button b=null!;b=new Forms.Button{Text="More",Bounds=new(400,60,180,46)};form.Controls.Add(b);b.Click+=(_,_)=>list.Show(b,new Point(0,b.Height));}
        switch(id){
            case "w-menu" or "w-submenu" or "w-missing":Usual();Make("Library");break;
            case "w-oddmenu":Usual(Item("Extras",Item("Word count")));break;
            case "w-more":More(Item("Sort by date"),Item("Sort by name"));break;
            case "w-send":More(Item("Sort by name"),Item("Send now"));break;
            case "w-tab2":Tabs(("General",p=>Make("Library",on:p)),("Sounds",p=>Make("Play chime",on:p)));break;
            case "w-tab4":Tabs(("General",p=>Make("Library",on:p)),("Display",p=>Make("Bigger text",on:p)),("Mouse",p=>Make("Slower",on:p)),("Recording",p=>Make("Try microphone",on:p)));break;
            case "w-scroll":
                var panel=new Forms.Panel{Bounds=new(20,20,380,300),AutoScroll=true};form.Controls.Add(panel);
                for(int i=0;i<14;i++)Make("Part "+(i+1),20,20+i*70,panel);Make("Show details",20,20+14*70,panel);break;
            case "w-greysoon":var soon=Make("Library");soon.Enabled=false;later.Add((3500,()=>soon.Enabled=true));break;
            case "w-grey":Make("Library").Enabled=false;Make("Radio",300);break;
            case "w-greypaste":Make("Paste").Enabled=false;break;
            case "w-greymenu":var undo=Item("Undo");undo.Enabled=false;Menu(Item("File",Item("Page setup")),Item("Edit",undo,Item("Find")));break;
            case "w-renamed":Make("Settings");Make("Library",300);break;
            case "w-count":Make("Photos (3)");break;
            case "w-longer":Make("Family photos");Make("Library",300);break;
            case "w-otherkind":Make("Albums");break;
            case "w-progress":
                var bar=new Forms.ProgressBar{Bounds=new(40,60,300,24),Maximum=100,Value=30};form.Controls.Add(bar);later.Add((6000,()=>{bar.Visible=false;Make("Library");}));break;
            case "w-loading":
                var wait=new Forms.Label{Text="Loading…",Bounds=new(40,60,300,24)};form.Controls.Add(wait);later.Add((5000,()=>{wait.Visible=false;Make("Library");}));break;
            case "w-list":
                var list=new Forms.ListBox{Bounds=new(40,40,300,300)};for(int i=1;i<=250;i++)list.Items.Add("Song "+i);
                list.SelectedIndexChanged+=(_,_)=>Did((string)list.SelectedItem!);form.Controls.Add(list);break;
            case "w-tree":
                var tree=new Forms.TreeView{Bounds=new(40,40,300,300)};tree.Nodes.Add("Music").Nodes.Add("Jazz");tree.Nodes.Add("Pictures").Nodes.Add("Holiday 2025");
                tree.AfterSelect+=(_,e)=>{if(e.Node!.Parent!=null)Did(e.Node.Text);};form.Controls.Add(tree);form.ActiveControl=done;break;
            case "w-combo":
                var size=new Forms.ComboBox{Bounds=new(40,60,200,30),DropDownStyle=Forms.ComboBoxStyle.DropDownList,AccessibleName="Size"};size.Items.AddRange(["Small","Medium","Large"]);
                size.SelectedIndexChanged+=(_,_)=>Did((string)size.SelectedItem!);form.Controls.Add(size);break;
            case "w-twins":Make("Library");Make("Library",300);break;
            case "w-covered" or "w-coveredsoon":
                Make("Library");var cover=new Forms.Button{Text="Cookie settings",Bounds=new(20,30,300,150)};cover.Click+=(_,_)=>Note("Cookie settings");form.Controls.Add(cover);cover.BringToFront();
                if(id=="w-coveredsoon")later.Add((2600,()=>cover.Visible=false));break;
            case "w-delete":Menu(Item("File",Item("Page setup")),Item("Edit",Item("Find"),Item("Delete everything")));break;
            case "w-slowresult":Make("Library",act:()=>{var b=new Forms.ProgressBar{Bounds=new(40,200,300,24),Maximum=100,Value=30};form.Controls.Add(b);After(5000,()=>{b.Visible=false;done.Visible=true;});});break;
            case "w-dead":Make("Library",act:()=>{});break;
            case "w-overflow":
                var strip=new Forms.ToolStrip{Dock=Forms.DockStyle.None,Bounds=new(10,10,260,30),AutoSize=false};
                foreach(string t in new[]{"New picture","Bigger","Smaller","Sharper","Rotate left"}){var x=new Forms.ToolStripButton(t);x.Click+=(_,_)=>Did(t);strip.Items.Add(x);}form.Controls.Add(strip);break;
            case "w-shortcut":
                form.KeyPreview=true;var what=new Forms.Label{Text="Find what:",Bounds=new(40,200,200,30),Visible=false};form.Controls.Add(what);Make("Library");
                form.KeyDown+=(_,e)=>{if(e.Control && e.KeyCode==Forms.Keys.F){Note("Ctrl+F");what.Visible=true;}};break;
            case "w-search":
                var field=new Forms.TextBox{Bounds=new(40,40,240,30),AccessibleName="Find a setting"};var hits=new Forms.ListBox{Bounds=new(40,80,300,200)};
                string[] known=["Bluetooth","Night light","Printers"];hits.Items.Add("Bluetooth");
                field.TextChanged+=(_,_)=>{hits.Items.Clear();hits.Items.AddRange(known.Where(k=>field.Text.Length>0 && k.Contains(field.Text,StringComparison.OrdinalIgnoreCase)).ToArray());};
                hits.SelectedIndexChanged+=(_,_)=>Did((string)hits.SelectedItem!);form.Controls.Add(hits);form.Controls.Add(field);break;
            case "w-settab":Tabs(("General",p=>Make("Library",on:p)),("Playback",p=>{var s=new Forms.CheckBox{Text="Shuffle songs",Bounds=new(30,30,200,40)};s.CheckedChanged+=(_,_)=>Did("Shuffle songs");p.Controls.Add(s);}));break;
            case "w-filltab":Tabs(("General",p=>Make("Library",on:p)),("Playlist",p=>{var s=new Forms.TextBox{AccessibleName="Playlist name",Bounds=new(30,30,200,40)};s.TextChanged+=(_,_)=>File.WriteAllText("pressed",s.Text+"\n");p.Controls.Add(s);}));break;
            case "wn-drop":var arrange=new Forms.ToolStripDropDownButton("Arrange");arrange.DropDownItems.Add(Item("By name"));arrange.DropDownItems.Add(Item("By size"));var bar2=new Forms.ToolStrip();bar2.Items.Add(new Forms.ToolStripButton("New"));bar2.Items.Add(arrange);form.Controls.Add(bar2);break;
            case "wn-tabs":Tabs(("General",p=>Make("Library",on:p)),("Look",p=>{var t=new Forms.TabControl{Bounds=new(10,10,500,220)};t.TabPages.Add("Letters");t.TabPages.Add("Colors");Make("Usual colors",on:t.TabPages[1]);p.Controls.Add(t);}));break;
            case "wn-rows":
                var rows=new Forms.ListView{Bounds=new(30,30,500,300),View=Forms.View.Details,FullRowSelect=true};rows.Columns.Add("Name",300);for(int i=1;i<=120;i++)rows.Items.Add("Invoice "+i);
                rows.SelectedIndexChanged+=(_,_)=>{if(rows.SelectedItems.Count>0)Did(rows.SelectedItems[0].Text);};form.Controls.Add(rows);break;
            case "wn-fourth":Tabs(("General",p=>Make("Library",on:p)),("Display",p=>Make("Bigger text",on:p)),("Mouse",p=>Make("Slower",on:p)),("Sound",p=>Make("Louder",on:p)));break;
            case "wn-tick":var go=Make("Continue");go.Enabled=false;var agree=new Forms.CheckBox{Text="I read the text",Bounds=new(40,130,200,30)};agree.CheckedChanged+=(_,_)=>{Note("ticked");go.Enabled=true;};form.Controls.Add(agree);break;
            case "wn-top":
                var tall=new Forms.Panel{Bounds=new(20,20,380,300),AutoScroll=true};form.Controls.Add(tall);Make("First part",20,20,tall);for(int i=1;i<14;i++)Make("Part "+(i+1),20,20+i*70,tall);
                form.Shown+=(_,_)=>tall.AutoScrollPosition=new(0,900);break;
            case "wn-many":Menu(Enumerable.Range(1,10).Select(i=>(Forms.ToolStripItem)Item("Group "+i,Item("Thing "+i),Item("Other thing "+i))).ToArray());break;
            case "wn-lastmenu":Menu(Enumerable.Range(1,9).Select(i=>(Forms.ToolStripItem)Item("Group "+i,Item("Thing "+i),Item(i==9?"Straighten":"Other thing "+i))).ToArray());break;
            case "wn-late":later.Add((4000,()=>Make("Library")));break;
            case "w-second":Usual();var shelf=new Forms.Label{Text="Shelf",Bounds=new(40,200,200,30),Visible=false};form.Controls.Add(shelf);Make("Library",act:()=>shelf.Visible=true);break;
        }
        // Waiting begins when the test says so, because opening a window takes a different time every run.
        var start=new Forms.Timer{Interval=30};start.Tick+=(_,_)=>{if(!File.Exists("go"))return;start.Dispose();foreach(var (ms,act) in later)After(ms,act);};start.Start();
        Forms.Application.Run(form);
    }

    // ---- Newer kind of window ----
    static void WpfWindow(string id){
        var panel=new Wpf.StackPanel();
        var done=new Wpf.TextBlock{Text="Everything is ready",Visibility=System.Windows.Visibility.Hidden};
        void Did(string text){File.AppendAllText("pressed",text+"\n");done.Visibility=System.Windows.Visibility.Visible;}
        Wpf.Button Make(string text){var b=new Wpf.Button{Content=text,Height=44,Margin=new(8)};b.Click+=(_,_)=>Did(text);return b;}
        Wpf.MenuItem Item(string text,params Wpf.MenuItem[] inside){var i=new Wpf.MenuItem{Header=text};foreach(var x in inside)i.Items.Add(x);if(inside.Length==0)i.Click+=(_,_)=>Did(text);return i;}
        Wpf.TreeViewItem Node(string text,params Wpf.TreeViewItem[] inside){var i=new Wpf.TreeViewItem{Header=text};foreach(var x in inside)i.Items.Add(x);if(inside.Length==0)i.Selected+=(_,_)=>Did(text);return i;}
        panel.Children.Add(done);
        int soon=0;Action? then=null;
        switch(id){
            case "x-expander":panel.Children.Add(new Wpf.Expander{Header="Advanced",Content=Make("Normal view")});break;
            case "x-scroll":var inner=new Wpf.StackPanel();for(int i=1;i<20;i++)inner.Children.Add(Make("Part "+i));inner.Children.Add(Make("Show details"));panel.Children.Add(new Wpf.ScrollViewer{Height=300,Content=inner});break;
            case "x-virtual":var list=new Wpf.ListBox{Height=300,ItemsSource=Enumerable.Range(1,500).Select(i=>"Track "+i).ToArray()};list.SelectionChanged+=(_,_)=>Did((string)list.SelectedItem);panel.Children.Add(list);break;
            case "x-menu" or "x-missing":var menu=new Wpf.Menu();menu.Items.Add(Item("File",Item("Page setup")));menu.Items.Add(Item("View",Item("Ruler"),Item("Status bar")));panel.Children.Add(menu);panel.Children.Add(Make("Library"));break;
            case "x-tab":var tabs=new Wpf.TabControl{Height=300};tabs.Items.Add(new Wpf.TabItem{Header="General",Content=Make("Library")});tabs.Items.Add(new Wpf.TabItem{Header="Sounds",Content=Make("Play chime")});panel.Children.Add(tabs);break;
            case "x-tree":var tree=new Wpf.TreeView{Height=300};tree.Items.Add(Node("Music",Node("Jazz")));tree.Items.Add(Node("Pictures",Node("Holiday",Node("Beach"))));panel.Children.Add(tree);break;
            case "xn-deep":var deep=new Wpf.Menu();deep.Items.Add(Item("File",Item("Page setup")));deep.Items.Add(Item("Tools",Item("Count words"),Item("Options",Item("Show grid"),Item("Show frame"))));panel.Children.Add(deep);break;
            case "xn-combo":var colors=new Wpf.ComboBox{Height=30};System.Windows.Automation.AutomationProperties.SetName(colors,"Color");foreach(string c in new[]{"Red","Green","Blue"})colors.Items.Add(c);colors.SelectionChanged+=(_,_)=>Did((string)colors.SelectedItem);panel.Children.Add(colors);break;
            case "xn-folds":panel.Children.Add(new Wpf.Expander{Header="Advanced",Content=new Wpf.Expander{Header="Rarely used",Content=Make("Plain view")}});break;
            case "xn-radio":var look=new Wpf.TabControl{Height=300};look.Items.Add(new Wpf.TabItem{Header="General",Content=Make("Library")});var both=new Wpf.StackPanel();foreach(string c in new[]{"Light","Dark"}){var x=new Wpf.RadioButton{Content=c,Margin=new(8)};x.Checked+=(_,_)=>Did(c);both.Children.Add(x);}look.Items.Add(new Wpf.TabItem{Header="Look",Content=both});panel.Children.Add(look);break;
            case "x-greysoon" or "x-grey":var b=Make("Library");b.IsEnabled=false;panel.Children.Add(b);panel.Children.Add(Make("Radio"));if(id=="x-greysoon"){soon=3500;then=()=>b.IsEnabled=true;}break;
        }
        var window=new System.Windows.Window{Title="Practice window",Width=700,Height=460,Left=120,Top=90,Content=panel};
        var start=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
        start.Tick+=(_,_)=>{
            if(!File.Exists("go"))return;
            start.Stop();if(then==null)return;
            var t=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(soon)};t.Tick+=(_,_)=>{t.Stop();then();};t.Start();
        };
        start.Start();
        new System.Windows.Application().Run(window);
    }
}
