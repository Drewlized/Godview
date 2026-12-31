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

namespace DrewOrbit;

// Copied into a throwaway build by SkillTrial.ps1. Every row of a plan asks for a skill in words, in the real
// program, lets GODVIEW's own finder and step runner do it, and then looks at the program by itself:
// "PROVEN" needs what the row expects, whatever the runner said. Only "yes" to a question is given by the test,
// and every question is written down. Made-up pages, folders and words only. No AI model, microphone or account.
internal static class SkillTrial{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int t,uint flags);
    [DllImport("user32.dll")] static extern nint FindWindow(string kind,string? title);
    // How far down the screen is free. The last line of Paint once lay under the taskbar, and there GODVIEW rightly presses nothing.
    static int Desk(){nint bar=FindWindow("Shell_TrayWnd",null);return bar!=0 && GetWindowRect(bar,out var b) && b.T>400?b.T:768;}
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int which);
    [DllImport("user32.dll")] static extern int GetClassName(nint h,StringBuilder name,int most);
    [DllImport("user32.dll")] static extern nint GetWindow(nint h,uint which);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint h,int how);
    [DllImport("user32.dll")] static extern int GetWindowLong(nint h,int which);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint what,int x,int y,uint data,nuint extra);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box box);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    delegate bool Each(nint h,nint extra);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint extra);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,uint which);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int what,out int value,int size);

    static readonly string Plan=Environment.GetEnvironmentVariable("SKILL_PLAN")!,Files=Environment.GetEnvironmentVariable("SKILL_FILES")!;
    static void Log(string text){text=text.Replace("\r"," ").Replace("\n"," / ");Console.WriteLine(text);File.AppendAllText("verification.txt",text+"\n");}
    static string Cut(string s,int n)=>s.Length>n?s[..n]+"…":s;

    [STAThread]
    static int Main(){
        Console.OutputEncoding=Encoding.UTF8;
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"){Console.WriteLine("Only for a disposable GitHub computer.");return 2;}
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
        Task.Run(Rows).GetAwaiter().GetResult();
        Log("END skills");
        return 0;
    }
    sealed record Row(string App,string Id,string Setup,string Words,string[] Expect);
    static async Task Rows(){
        int proven=0,wrong=0,open=0;
        foreach(string line in File.ReadAllLines(Plan)){
            if(line.Trim()=="" || line[0]=='#')continue;
            var c=line.Split('\t');
            if(c[0]=="probe"){try{Probe(c[1]);}catch(Exception e){Log($"  harness {e.GetType().Name}: {Cut(e.Message,300)}");}continue;}
            var row=new Row(c[0],c[1],c[2],c[3],c.Length>4?c[4].Split(" ; ",StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries):[]);
            if(Environment.GetEnvironmentVariable("SKILL_ONLY") is {Length:>0} only && !only.Split(',').Any(o=>row.Id.Replace("refuse:","").StartsWith(o)))continue;
            if(Environment.GetEnvironmentVariable("SKILL_NEW")=="1" && SkillBook.All.Any(k=>k.Id==row.Id && k.Tested!="none"))continue;
            string result;
            try{result=await Task.Run(()=>One(row)).WaitAsync(TimeSpan.FromSeconds(150));}
            // A program that stopped answering holds everything that asks it. Ending it frees the next row.
            catch(TimeoutException){result="WRONG";Log("  harness: no answer for 150 seconds, "+string.Join(" | ",Open_()));foreach(var p in Process.GetProcessesByName(process[row.App]))using(p)try{Log($"  ended {p.ProcessName}, answers {p.Responding}");p.Kill();}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}await Task.Delay(3000);}
            catch(Exception e){result="WRONG";Log($"  harness {e.GetType().Name}: {Cut(e.Message,300)}");}
            Log($"RESULT\t{row.App}\t{row.Id}\t{result}");
            if(result=="PROVEN")proven++;else if(result=="OPEN")open++;else wrong++;
        }
        Log($"{proven} proven, {wrong} wrong, {open} not judged");
    }

    // ---- What is on the screen, read apart from GODVIEW's own reader ----
    static string Process_(nint h){GetWindowThreadProcessId(h,out uint pid);try{using var p=Process.GetProcessById((int)pid);return p.ProcessName.ToLowerInvariant();}catch(Exception){return "";}}
    static nint[] Windows(string process,string title=""){
        var found=new List<nint>();
        EnumWindows((h,_)=>{if(IsWindowVisible(h) && Desktop.Name(h) is {Length:>0} n && Process_(h)==process && Regex.IsMatch(n,title))found.Add(h);return true;},0);
        return found.ToArray();
    }
    // Windows has kinds that .NET does not know.
    static string Kind(ControlType? t)=>t?.ProgrammaticName.Replace("ControlType.","")??"Unknown";
    // The first levels of the tree as GODVIEW walks it, to see where its reading ends.
    static void Tree(AutomationElement e,int depth,ref int left){
        for(var a=TreeWalker.ControlViewWalker.GetFirstChild(e);a!=null && left-->0;a=TreeWalker.ControlViewWalker.GetNextSibling(a))try{
            var c=a.Current;var r=c.BoundingRectangle;
            Log($"  tree {new string('.',depth*2)}{Kind(c.ControlType)} “{Cut(c.Name??"",40)}” {c.ClassName} off={c.IsOffscreen} {(r.IsEmpty?"empty":$"{r.Left:0},{r.Top:0},{r.Width:0}x{r.Height:0}")}");
            if(depth<9)Tree(a,depth+1,ref left);
        }catch(ElementNotAvailableException){}
    }
    // What Windows answers at the middle of a few toolbar buttons, and what is around that.
    static void Hits(AutomationElement top){
        foreach(string n in new[]{"View","New","Add New Tab","Address Bar"})try{
            var a=top.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,n));
            if(a==null){Log("  hit "+n+": not found");continue;}
            var r=a.Current.BoundingRectangle;var p=new System.Windows.Point(r.Left+r.Width/2,r.Top+r.Height/2);
            var c=new StringBuilder(120);GetClassName(WindowFromPoint(new Point((int)p.X,(int)p.Y)),c,120);
            string line=$"  hit {n} at {p.X:0},{p.Y:0} window {c}:";
            var hit=AutomationElement.FromPoint(p);
            for(int i=0;hit!=null && i<12;i++,hit=TreeWalker.RawViewWalker.GetParent(hit))line+=$" < {Kind(hit.Current.ControlType)} “{Cut(hit.Current.Name??"",30)}” {hit.Current.ClassName}{(Automation.Compare(hit,a)?" SAME":"")}";
            Log(line);
        }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){Log("  hit "+n+": "+e.GetType().Name+" "+Cut(e.Message,100));}
    }
    sealed record Item(string Kind,string Name,string State,string Id,double Left=0,double Top=0);
    static Item[] Items(nint h){
        var read=Task.Run(()=>{
            // Found before the cache is on. What comes from inside it can only be read, not searched.
            var root=AutomationElement.FromHandle(h);
            var want=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.Full};
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.AutomationIdProperty,AutomationElement.IsPasswordProperty,AutomationElement.BoundingRectangleProperty})want.Add(p);
            AutomationElementCollection all;
            using(want.Activate())all=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
            int read=0;var clock=Stopwatch.StartNew();
            return all.Cast<AutomationElement>().Select(a=>{
                string s="",kind=Kind(a.Cached.ControlType);
                if(!a.Cached.IsPassword && kind is "CheckBox" or "RadioButton" or "Button" or "MenuItem" or "TabItem" or "ListItem" or "ComboBox" or "Edit" or "Slider" or "Spinner" && read<250 && clock.ElapsedMilliseconds<5000)try{
                    read++;
                    if(a.TryGetCurrentPattern(TogglePattern.Pattern,out var t))s+="["+((TogglePattern)t).Current.ToggleState+"]";
                    if(a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var i) && ((SelectionItemPattern)i).Current.IsSelected)s+="[Selected]";
                    if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var v) && ((ValuePattern)v).Current.Value is {Length:>0} text)s+="="+Cut(text,80);
                    if(kind=="ComboBox" && a.TryGetCurrentPattern(SelectionPattern.Pattern,out var c) && ((SelectionPattern)c).Current.GetSelection() is {Length:1} chosen)s+="="+chosen[0].Current.Name;
                    if(a.TryGetCurrentPattern(RangeValuePattern.Pattern,out var r))s+="="+((RangeValuePattern)r).Current.Value;
                }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
                return new Item(kind,a.Cached.Name??"",s,a.Cached.AutomationId??"",a.Cached.BoundingRectangle is {IsEmpty:false} box?box.Left:-1,a.Cached.BoundingRectangle is {IsEmpty:false} high?high.Top:-1);
            }).ToArray();
        });
        try{return read.Wait(8000)?read.Result:[];}catch(AggregateException e){Log("  not read: "+e.InnerException?.GetType().Name+" "+Cut(e.InnerException?.Message??"",120));return [];}
    }
    static string Focus(){
        var read=Task.Run(()=>{var a=AutomationElement.FocusedElement;return a==null?"":Kind(a.Current.ControlType)+" “"+a.Current.Name+"”";});
        try{return read.Wait(3000)?read.Result:"";}catch(AggregateException){return "";}
    }
    sealed record Scene(nint Front,string Title,string Focus,Box Place,Item[] Items,int Count,double Line=0);
    static Scene Look(string process){var f=GetForegroundWindow();
        // A menu or an explanation of File Explorer can be in front. What it did shows in the window behind it.
        if(process=="explorer" && GetWindow(f,4) is var owner && owner!=0){var c=new StringBuilder(120);GetClassName(f,c,120);if(c.ToString().Contains("PopupWindowSiteBridge"))f=owner;}
        GetWindowRect(f,out var b);return new(f,Desktop.Name(f),Focus(),b,Items(f),Windows(process).Length,process=="notepad"?Line(f):0);}
    // How tall the first line of the text is. Notepad's zoom shows in nothing else that can be read.
    static double Line(nint h){
        var read=Task.Run(()=>AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document)) is {} d && d.TryGetCurrentPattern(TextPattern.Pattern,out var t)?
            ((TextPattern)t).DocumentRange.GetBoundingRectangles().Select(r=>r.Height).DefaultIfEmpty(0).First():0);
        try{return read.Wait(3000)?read.Result:0;}catch(AggregateException){return 0;}
    }
    // Programs with Windows' own menus say themselves which entries are ticked.
    [DllImport("user32.dll")] static extern nint GetMenu(nint h);
    [DllImport("user32.dll")] static extern int GetMenuItemCount(nint m);
    [DllImport("user32.dll")] static extern nint GetSubMenu(nint m,int at);
    [DllImport("user32.dll")] static extern uint GetMenuState(nint m,uint at,uint how);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetMenuString(nint m,uint at,StringBuilder text,int most,uint how);
    [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern nint Ask(nint h,uint what,nint a,nint b);
    static bool Ticked(nint menu,string name){
        for(int i=0;menu!=0 && i<GetMenuItemCount(menu);i++){
            var t=new StringBuilder(200);GetMenuString(menu,(uint)i,t,200,0x400);
            if(t.ToString().Split('\t')[0].Replace("&","").Equals(name,StringComparison.OrdinalIgnoreCase)){Log($"  menu “{name}” {GetMenuState(menu,(uint)i,0x400)&0xFF:X}");return (GetMenuState(menu,(uint)i,0x400)&8)!=0;}
            if(GetSubMenu(menu,i) is var inner && inner!=0 && Ticked(inner,name))return true;
        }
        return false;
    }
    static nint Editor(nint h){
        nint found=0;EnumChildWindows(h,(w,_)=>{var c=new StringBuilder(60);GetClassName(w,c,60);if(found==0 && IsWindowVisible(w) && c.ToString()=="Scintilla")found=w;return found==0;},0);return found;
    }
    [DllImport("user32.dll")] static extern bool EnumChildWindows(nint h,Each each,nint extra);
    static bool Pixel(string v){
        var m=Regex.Match(v,@"^(\d+),(\d+)=(\w+)$");Press("Ctrl+S");Thread.Sleep(1500);
        using var b=new Bitmap(new MemoryStream(File.ReadAllBytes(Path.Combine(Files,"made-up.png"))));
        int x=int.Parse(m.Groups[1].Value),y=int.Parse(m.Groups[2].Value);string now=x<b.Width && y<b.Height?$"{b.GetPixel(x,y).ToArgb()&0xFFFFFF:X6}":"";
        Log($"  picture {b.Width}x{b.Height}, at {x},{y}: {now}");return now==m.Groups[3].Value;
    }

    static bool Log_(string line){Log(line);return true;}
    static double Gap(Scene s){var rows=s.Items.Where(i=>i.Kind=="ListItem" && i.Top>0).Select(i=>i.Top).Distinct().OrderBy(y=>y).ToArray();return rows.Length<2?0:rows.Zip(rows.Skip(1),(a,b)=>b-a).Min();}
    static double Slide(Scene s)=>s.Items.FirstOrDefault(i=>i.Kind=="Slider" && i.State.StartsWith('=') && double.TryParse(i.State[1..],out var at) && at>0)?.State[1..] is {} t?double.Parse(t):0;
    static int Bright(Scene s,string v){
        var at=v.Split(',').Select(int.Parse).ToArray();using var b=new Bitmap(1,1);
        using(var g=Graphics.FromImage(b))g.CopyFromScreen(s.Place.L+at[0],s.Place.T+at[1],0,0,new Size(1,1));
        int now=b.GetPixel(0,0).G;Log($"  brightness at {v}: {now}");return now;
    }
    // "View>Word wrap=Off": opens that menu and reads the switch of the entry.
    static bool Tick(nint front,string v){
        string menu=v.Split('>')[0],entry=v.Split('>')[1].Split('=')[0],want=v.Split('=')[1];string found="not found";
        var read=Task.Run(()=>{
            var top=AutomationElement.FromHandle(front);
            PropertyCondition Is(string n)=>new(AutomationElement.NameProperty,n);
            var head=top.FindFirst(TreeScope.Descendants,new AndCondition(Is(menu),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem)));
            if(head==null || !head.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var open))return;
            ((ExpandCollapsePattern)open).Expand();Thread.Sleep(700);
            var item=top.FindFirst(TreeScope.Descendants,Is(entry));
            foreach(AutomationElement w in AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,top.Current.ProcessId)))item??=w.FindFirst(TreeScope.Descendants,Is(entry));
            if(item!=null)found=item.TryGetCurrentPattern(TogglePattern.Pattern,out var t)?((TogglePattern)t).Current.ToggleState.ToString():"no switch";
        });
        try{read.Wait(8000);}catch(AggregateException e){found=e.InnerException?.GetType().Name??"";}
        Press("Esc");Press("Esc");Log($"  {menu} > {entry}: {found}");return found==want;
    }
    static string Saved(){Press("Ctrl+S");Thread.Sleep(500);string s=Regex.Replace(File.ReadAllText(Path.Combine(Files,opened)),@"\s+"," ");Log("  saved: "+Cut(s,120));return s;}
    static string Raw(){Press("Ctrl+S");Thread.Sleep(500);return File.ReadAllText(Path.Combine(Files,opened),Encoding.Latin1);}
    static string Clip(){string s="";var t=new Thread(()=>{try{s=System.Windows.Clipboard.GetText();}catch(COMException){}});t.SetApartmentState(ApartmentState.STA);t.Start();t.Join();Log("  clipboard: "+Cut(s,120));return s;}
    // Calculator: what comes back out of its memory.
    static bool Recalled(string n){Press("Ctrl+R");Thread.Sleep(500);string s=string.Join(",",Items(GetForegroundWindow()).Select(i=>i.Name).Where(x=>x.StartsWith("Display is")));Log("  memory: "+s);return s=="Display is "+n;}
    static string opened="";
    static string Undo(){
        nint h=GetForegroundWindow();Press("Alt+E");Thread.Sleep(500);
        string text="";
        EnumWindows((w,_)=>{var c=new StringBuilder(120);GetClassName(w,c,120);if(text=="" && IsWindowVisible(w) && c.ToString()=="#32768")text=Items(w).FirstOrDefault(i=>i.Kind=="MenuItem")?.Name??"";return true;},0);
        Press("Esc");Press("Esc");Log("  can undo: "+text);return text;
    }
    // +Name: there. -Name: not there. on:/off: a switch or choice by name. value:Name=text. title: focus: is a pattern.
    // full/notfull: covers the display. windows: one more or less. new: was not there before.
    static bool Holds(string e,Scene was,Scene now){
        bool Named(Item i,string n)=>i.Name.Equals(n,StringComparison.OrdinalIgnoreCase) || n.EndsWith('*') && i.Name.StartsWith(n[..^1],StringComparison.OrdinalIgnoreCase);
        if(e[0]=='+')return now.Items.Any(i=>Named(i,e[1..]));
        if(e[0]=='-')return now.Items.Length>0 && !now.Items.Any(i=>Named(i,e[1..]));
        var p=e.Split(':',2);string v=p.Length>1?p[1]:"";
        bool full=now.Place is {L:<=0,T:<=0} && now.Place.R>=GetSystemMetrics(0) && now.Place.B>=GetSystemMetrics(1) && now.Items.All(i=>i.Kind!="TitleBar");
        double Tab(string n)=>now.Items.FirstOrDefault(i=>i.Kind=="TabItem" && i.Name.StartsWith(n,StringComparison.OrdinalIgnoreCase))?.Left??-1;
        int Tabs(Scene s)=>s.Items.Count(i=>i.Kind=="TabItem");
        return p[0] switch{
            "new"=>now.Items.Any(i=>Named(i,v)) && !was.Items.Any(i=>Named(i,v)),
            "tree"=>now.Items.Any(i=>i.Kind=="TreeItem" && Named(i,v)) && !was.Items.Any(i=>i.Kind=="TreeItem" && Named(i,v)),
            "on"=>now.Items.Any(i=>Named(i,v) && (i.State.Contains("[On]") || i.State.Contains("[Selected]"))),
            "off"=>now.Items.Any(i=>Named(i,v)) && !now.Items.Any(i=>Named(i,v) && (i.State.Contains("[On]") || i.State.Contains("[Selected]"))),
            "value"=>now.Items.Any(i=>Named(i,v.Split('=')[0]) && i.State.Contains("="+v.Split('=',2)[1],StringComparison.OrdinalIgnoreCase)),
            "title"=>Regex.IsMatch(now.Title,v,RegexOptions.IgnoreCase),"focus"=>Regex.IsMatch(now.Focus,v,RegexOptions.IgnoreCase),
            "left"=>Tab(v.Split('<')[0]) is >=0 and var a && a<Tab(v.Split('<')[1]),"tabs"=>Tabs(now)-Tabs(was)==int.Parse(v),
            "full"=>full,"notfull"=>!full,"windows"=>now.Count-was.Count==int.Parse(v),
            // What the program itself offers to undo, first entry of its Edit menu.
            "saved"=>Regex.IsMatch(Saved(),v),"clip"=>Regex.IsMatch(Clip(),v),
            "memory"=>Recalled(v),
            "text"=>now.Items.Any(i=>Regex.IsMatch(i.Name,v)) && !was.Items.Any(i=>Regex.IsMatch(i.Name,v)),
            "id"=>now.Items.Any(i=>i.Id==v) && !was.Items.Any(i=>i.Id==v),"kind"=>now.Items.Any(i=>i.Kind==v) && !was.Items.Any(i=>i.Kind==v),
            "state"=>now.Items.Any(i=>Named(i,v.Split('=')[0]) && i.State.Contains(v.Split('=',2)[1])),"nostate"=>now.Items.Any(i=>Named(i,v.Split('=')[0])) && !now.Items.Any(i=>Named(i,v.Split('=')[0]) && i.State.Contains(v.Split('=',2)[1])),
            "topmost"=>(GetWindowLong(now.Front,-20)&8)!=0 && now.Front!=0,"taller"=>was.Line>0 && now.Line>0 && Math.Sign(now.Line-was.Line)==int.Parse(v),
            "menu"=>Ticked(GetMenu(now.Front),v),"raw"=>Regex.IsMatch(Raw(),v),"pixel"=>Pixel(v),
            "ask"=>Regex.Match(v,@"^(\d+),(\d+)=(.*)$") is var q && Regex.IsMatch(Ask(Editor(now.Front),uint.Parse(q.Groups[1].Value),nint.Parse(q.Groups[2].Value),0).ToString(),"^(?:"+q.Groups[3].Value+")$"),
            "undo"=>Undo().Contains(v,StringComparison.OrdinalIgnoreCase),
            // A slider moved by about so much. A file came. An entry of a menu is on or off. How bright the window is at a place.
            "slide"=>v.Split(',') is var d && Slide(now)-Slide(was) is var moved && Log_($"  slider moved {moved:0}") && moved>=double.Parse(d[0]) && moved<=double.Parse(d[1]),
            "file"=>Directory.EnumerateFiles(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),v).Any(f=>File.GetLastWriteTime(f)>DateTime.Now.AddSeconds(-20)),
            "denser"=>Gap(was) is >0 and var wide && Gap(now) is >0 and var close && Log_($"  rows {wide:0} apart, now {close:0}") && close<wide,
            "tick"=>Tick(now.Front,v),"bright"=>Bright(now,v)>30,"dark"=>Bright(now,v)<=20,
            _=>throw new Exception("unknown expectation "+e)};
    }
    static string Show(Item i)=>i.Kind+" “"+Cut(i.Name,60)+"”"+(i.Id!="" && i.Id.Length<40 && !Regex.IsMatch(i.Id,@"^\d+$|^view_")?" #"+i.Id:"")+(i.State!=""?" "+Cut(i.State,60):"");
    static void Difference(Scene was,Scene now){
        var a=was.Items.Select(Show).ToHashSet();var b=now.Items.Select(Show).ToHashSet();
        Log($"  now: “{Cut(now.Title,80)}” focus {Cut(now.Focus,80)}, windows {was.Count} to {now.Count}, place {now.Place.L},{now.Place.T},{now.Place.R},{now.Place.B}");
        Log("  came: "+Cut(string.Join(", ",b.Except(a).Take(70)),3500));
        Log("  went: "+Cut(string.Join(", ",a.Except(b).Take(25)),900));
    }

    // ---- Programs in a known state ----
    static void Press(string combo){
        var keys=combo.Split('+').Select(k=>(byte)(k switch{"Ctrl"=>17,"Shift"=>16,"Alt"=>18,"Enter"=>13,"Tab"=>9,"Esc"=>27,"Down"=>40,"Up"=>38,"Left"=>37,"Right"=>39,"Home"=>36,"End"=>35,"Space"=>32,"PageDown"=>34,"PageUp"=>33,"Plus"=>0xBB,"Minus"=>0xBD,
            {Length:1}=>char.ToUpperInvariant(k[0]),_ when k[0]=='F'=>111+int.Parse(k[1..]),_=>throw new Exception("key "+k)})).ToArray();
        foreach(byte k in keys)keybd_event(k,0,k is >=33 and <=40?1u:0,0);
        foreach(byte k in keys.Reverse())keybd_event(k,0,(k is >=33 and <=40?1u:0)|2,0);
        Thread.Sleep(350);
    }
    static void Type(string words){foreach(char c in words)Press(c==' '?"Space":c.ToString());}
    static void Front(nint h){
        for(int i=0;i<10 && GetForegroundWindow()!=h;i++){
            // On a computer that nobody used yet, the search of the Start menu opens by itself and keeps the keyboard.
            if(Process_(GetForegroundWindow()) is var menu && menu is "searchhost" or "startmenuexperiencehost")foreach(var p in Process.GetProcessesByName(menu))using(p)try{p.Kill();}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            keybd_event(0x87,0,0,0);keybd_event(0x87,0,2,0);ShowWindowAsync(h,5);SetForegroundWindow(h);Thread.Sleep(200);}
        Thread.Sleep(250);
    }
    static nint Wait(string process,string title,nint[] before,int ms=25000){
        for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<ms;Thread.Sleep(150))if(Windows(process,title).Except(before).FirstOrDefault() is var h && h!=0)return h;
        throw new Exception("no window of "+process+", but "+string.Join(" | ",Open_()));
    }
    static string[] Open_(){var all=new List<string>();EnumWindows((w,_)=>{if(IsWindowVisible(w) && Desktop.Name(w)!="")all.Add(Process_(w)+" “"+Cut(Desktop.Name(w),40)+"”");return true;},0);return all.ToArray();}
    static void CloseAll(string process){
        foreach(nint h in Windows(process))PostMessage(h,0x10,0,0);
        for(int i=0;i<20 && Windows(process).Length>0;i++)Thread.Sleep(150);
        if(process!="explorer")foreach(var p in Process.GetProcessesByName(process))using(p)try{p.Kill();}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        Thread.Sleep(300);
    }
    static int profile;static bool drawn;static Process? obs;
    static string Url(string page)=>"file:///"+Path.Combine(Files,page).Replace('\\','/');
    static readonly Dictionary<string,string> process=new(){["chrome"]="chrome",["edge"]="msedge",["explorer"]="explorer",["settings"]="systemsettings",["obs"]="obs64",["youtube"]="chrome",["firefox"]="firefox",["vlc"]="vlc",["audacity"]="audacity",["npp"]="notepad++",["handbrake"]="handbrake",["calculator"]="applicationframehost",["mediaplayer"]="applicationframehost",["snipping"]="snippingtool",["notepad"]="notepad",["paint"]="mspaint",["photos"]="photos"};
    // The programs that come with Windows 11: how they start, the program to end, and their window.
    static readonly Dictionary<string,(string Id,string Ends,string Title)> store=new(){["calculator"]=("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App","calculatorapp","^Calculator$"),["mediaplayer"]=("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic","microsoft.media.player","Media Player$"),["snipping"]=("Microsoft.ScreenSketch_8wekyb3d8bbwe!App","snippingtool","Snipping Tool"),
        ["notepad"]=("Microsoft.WindowsNotepad_8wekyb3d8bbwe!App","notepad","Notepad$"),["paint"]=("Microsoft.Paint_8wekyb3d8bbwe!App","mspaint","Paint$"),["photos"]=("Microsoft.Windows.Photos_8wekyb3d8bbwe!App","photos","Photos|Photo Viewer|made-up")};

    static IEnumerable<string> pagesOf(int count)=>Enumerable.Range(1,count).Select(i=>"\""+Url($"page{i}.html")+"\"");
    static nint Open(Row row){
        string name=process[row.App],first=row.Setup.Split(' ')[0];
        nint h;
        if(row.App is "chrome" or "edge"){
            CloseAll(name);
            // Every row starts with a browser that nobody has used, so that no row can help another.
            string data=Path.GetFullPath($"{name}-{++profile}");
            var pages=Enumerable.Range(1,int.Parse(first)).Select(i=>"\""+Url($"page{i}.html")+"\"");
            using(Process.Start(new ProcessStartInfo(name+".exe","--no-first-run --no-default-browser-check --disable-features=msEdgeSidebarV2 --force-renderer-accessibility --window-position=0,0 --window-size=1000,700 --user-data-dir=\""+data+"\" "+string.Join(" ",pages)){UseShellExecute=true})){}
            h=Wait(name,"Page one",[]);
            Thread.Sleep(1800);
        }else if(row.App=="firefox"){
            CloseAll(name);
            string data=Path.GetFullPath($"firefox-{++profile}");Directory.CreateDirectory(data);
            // Only the pages of a first start are answered already.
            File.WriteAllLines(Path.Combine(data,"user.js"),["user_pref(\"browser.aboutwelcome.enabled\", false);","user_pref(\"browser.shell.checkDefaultBrowser\", false);","user_pref(\"datareporting.policy.dataSubmissionEnabled\", false);","user_pref(\"termsofuse.bypassNotification\", true);","user_pref(\"browser.startup.homepage_override.mstone\", \"ignore\");","user_pref(\"app.update.enabled\", false);","user_pref(\"browser.tabs.closeWindowWithLastTab\", false);"]);
            using(Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Mozilla Firefox\firefox.exe"),"--no-remote --profile \""+data+"\" "+string.Join(' ',pagesOf(int.Parse(first)))){UseShellExecute=true})){}
            h=Wait(name,"Page one",[],40000);
            SetWindowPos(h,0,0,0,1000,700,4);Thread.Sleep(2500);
        }else if(row.App=="vlc"){
            CloseAll(name);
            string file=Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\VideoLAN\VLC\vlc.exe");
            string media=first=="-"?"":" --repeat \""+Path.Combine(Files,first)+"\"";
            using(Process.Start(new ProcessStartInfo(file,"--no-qt-privacy-ask --no-qt-updates-notif --no-qt-video-autoresize --qt-continue=0"+media){UseShellExecute=true})){}
            h=Wait(name,"VLC media player$",[],40000);Thread.Sleep(first=="-"?1200:2500);SetWindowPos(h,0,0,0,1000,700,4);Thread.Sleep(600);
        }else if(row.App=="audacity"){
            CloseAll(name);
            string file=Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Audacity\audacity.exe");
            // It was stopped, so it would ask about the project from before. Its questions at the start hold everything else back.
            try{Directory.Delete(Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\Audacity\SessionData"),true);}catch(IOException){}
            using(Process.Start(new ProcessStartInfo(file,first=="-"?"":"\""+Path.Combine(Files,first)+"\""){UseShellExecute=true})){}
            for(int i=0;i<40 && !Windows(name).Any(w=>Regex.IsMatch(Desktop.Name(w),first=="-"?"^Audacity$":"^tone"));i++){
                foreach(nint w in Windows(name).Where(w=>Regex.IsMatch(Desktop.Name(w),"^App updates|Crash Recovery|^Welcome")))PostMessage(w,0x10,0,0);
                Thread.Sleep(700);
            }
            h=Wait(name,first=="-"?"^Audacity":"^tone",[],20000);Thread.Sleep(first=="-"?2500:4000);
            // Its greeting and its question about updates are windows of their own.
            foreach(nint w in Windows(name).Where(w=>w!=h)){Log("  closed first: "+Desktop.Name(w));PostMessage(w,0x10,0,0);}
            Thread.Sleep(500);
        }else if(row.App=="handbrake"){
            CloseAll(name);
            using(Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\HandBrake\HandBrake.exe"),first=="-"?"":"\""+Path.Combine(Files,first)+"\""){UseShellExecute=true})){}
            h=Wait(name,"HandBrake",[],60000);Thread.Sleep(first=="-"?3000:7000);SetWindowPos(h,0,0,0,1100,720,4);Thread.Sleep(600);
        }else if(row.App=="npp"){
            CloseAll(name);opened=first;
            File.WriteAllText(Path.Combine(Files,"lines.txt"),"pear\r\napple\r\n\r\nbanana\r\napple");File.WriteAllText(Path.Combine(Files,"blanks.txt"),"\tpear   \r\napple");File.WriteAllText(Path.Combine(Files,"ansi.txt"),"caf\u00e9 pear apple caf\u00e9",Encoding.Latin1);
            File.WriteAllText(Path.Combine(Files,"code.py"),"def one():\r\n    return 1\r\n\r\ndef two():\r\n    return 2\r\n");
            using(Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Notepad++\notepad++.exe"),"-nosession \""+Path.Combine(Files,first)+"\""){UseShellExecute=true})){}
            h=Wait(name,@"Notepad\+\+",[],30000);SetWindowPos(h,0,0,0,1200,760,4);Thread.Sleep(1200);
        }else if(store.TryGetValue(row.App,out var win)){
            foreach(nint w in Windows(name,win.Title))PostMessage(w,0x10,0,0);
            Thread.Sleep(700);CloseAll(win.Ends);
            if(first!="-")opened=first;
            if(first.StartsWith("made-up")){using var b=new Bitmap(400,300);b.SetPixel(50,50,Color.Red);b.Save(Path.Combine(Files,first));}
            if(row.App=="notepad" && first!="-")File.WriteAllText(Path.Combine(Files,first),first=="head.md"?"# abc":"abc");
            using(Process.Start(new ProcessStartInfo(first=="-"?@"shell:AppsFolder\"+win.Id:row.App=="photos"?"ms-photos:viewer?fileName="+Uri.EscapeDataString(Path.Combine(Files,first)):row.App is "paint" or "notepad"?name+".exe":Path.Combine(Files,first),first!="-" && row.App is ("paint" or "notepad")?"\""+Path.Combine(Files,first)+"\"":""){UseShellExecute=true})){}
            h=Wait(name,win.Title,[],40000);Thread.Sleep(3500);
            SetWindowPos(h,0,0,0,1200,Math.Min(760,Desk()-8),4);Thread.Sleep(600);
        }else if(row.App=="youtube"){
            CloseAll(name);
            string data=Path.GetFullPath($"youtube-{++profile}"),page=first=="home"?"https://www.youtube.com/":"https://www.youtube.com/watch?v=aqz-KE-bpKQ";
            using(Process.Start(new ProcessStartInfo("chrome.exe","--no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required --mute-audio --force-renderer-accessibility --window-position=0,0 --window-size=1020,740 --user-data-dir=\""+data+"\" "+page){UseShellExecute=true})){}
            h=Wait(name,"YouTube",[]);
            Thread.Sleep(first=="home"?4000:7000);
        }else if(row.App=="explorer"){
            CloseAll(name);
            using(Process.Start(new ProcessStartInfo("explorer.exe","\""+Path.Combine(Files,"Made-up folder","Inner")+"\""){UseShellExecute=true})){}
            h=Wait(name,"^Inner",[]);
            SetWindowPos(h,0,0,0,1000,700,4);Thread.Sleep(1500);
        }else if(row.App=="settings"){
            CloseAll("systemsettings");return Windows("explorer").FirstOrDefault();
        }else{
            // Windows that an earlier row left open, such as the multiview, are closed first.
            foreach(nint w in Windows(name))if(!Regex.IsMatch(Desktop.Name(w),@"^OBS (Studio )?\d"))PostMessage(w,0x10,0,0);
            Thread.Sleep(400);
            h=Windows(name,@"^OBS (Studio )?\d").FirstOrDefault();
            if(h==0){
                foreach(var p in Process.GetProcessesByName(name))using(p)Log($"  still runs, answers {p.Responding}, windows "+string.Join(" | ",Windows(name).Select(Desktop.Name)));
                if(obs is {HasExited:true})Log($"  OBS ended by itself at {obs.ExitTime:HH:mm:ss} with {obs.ExitCode:X}");
                CloseAll(name);
            }
            if(h==0){
                string file=Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\obs-studio\bin\64bit\obs64.exe");
                obs=Process.Start(new ProcessStartInfo(file,"--disable-shutdown-check --disable-updater --disable-missing-files-check"){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(file)});
                h=Wait(name,@"^OBS (Studio )?\d",[],60000);Thread.Sleep(6000);
                Log("  windows: "+string.Join(" | ",Windows(name).Select(Desktop.Name)));
            }
        }
        // The first program of Windows 11 disappears for a moment while the first-start window goes.
        if(Consoles() && store.TryGetValue(row.App,out var own)){Thread.Sleep(2500);if(!IsWindowVisible(h))h=Wait(name,own.Title,[],20000);}
        Front(h);
        if(row.App=="explorer" && !drawn){drawn=true;int left=130;var top=AutomationElement.FromHandle(h);Tree(top,0,ref left);Hits(top);}
        foreach(string key in row.Setup.Split(' ').Skip(1)){if(key[0]=='<')SetWindowPos(h,0,0,0,int.Parse(key[1..]),700,4);else if(key[0]=='"')Type(key.Trim('"').Replace('_',' '));else if(key[0]=='~')Thread.Sleep(int.Parse(key[1..]));else Press(key);}
        Thread.Sleep(500);
        if(Consoles()){Front(h);Thread.Sleep(300);}
        nint last=GetForegroundWindow();
        if(Desktop.SkillPlace(last).Length==0){var c=new StringBuilder(120);GetClassName(last,c,120);Log($"  in front: {last:X} “{Desktop.Name(last)}” {c} of {Process_(last)}, wanted {h:X} “{Desktop.Name(h)}” of {Process_(h)}, visible {IsWindowVisible(h)}");}
        return last;
    }
    // GitHub's Windows 11 opens windows of its own now and then, in front of the program.
    static bool Consoles(){
        bool any=false;
        // Its first-start window about a Microsoft account covers the whole screen. This computer is thrown away afterwards.
        foreach(var p in Process.GetProcessesByName("WWAHost"))using(p)try{p.Kill();any=true;Log("  closed first: the first-start window about an account");}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        // OneDrive asks to sign in on a new computer.
        foreach(var p in Process.GetProcessesByName("OneDrive"))using(p)try{p.Kill();any=true;Log("  closed first: OneDrive");}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        // "How do you want to open this?" stays in front of everything that comes later.
        foreach(var p in Process.GetProcessesByName("OpenWith"))using(p)try{p.Kill();any=true;Log("  closed first: the question which program opens a file");}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        EnumWindows((w,_)=>{if(IsWindowVisible(w) && (GetWindowLong(w,-16)&0x20000000)==0 && Desktop.Name(w).EndsWith(@"\wsl.exe",StringComparison.OrdinalIgnoreCase)){any=true;ShowWindowAsync(w,6);}return true;},0);
        return any;
    }

    // Every control with this name in every window of the program, and what Windows says is at its middle.
    static void Where(nint h,string name){
        GetWindowThreadProcessId(h,out uint pid);
        var windows=new List<nint>();EnumWindows((w,_)=>{GetWindowThreadProcessId(w,out uint p);if(p==pid && IsWindowVisible(w))windows.Add(w);return true;},0);
        foreach(nint w in windows)try{
            var c=new StringBuilder(120);GetClassName(w,c,120);GetWindowRect(w,out var b);
            if(b.R-b.L<5)continue;
            Log($"  place {w:X} {c} {b.L},{b.T},{b.R},{b.B} owner {GetWindow(w,4):X}");
            foreach(AutomationElement a in AutomationElement.FromHandle(w).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase))){
                var r=a.Current.BoundingRectangle;
                if(r.IsEmpty){Log($"    {Kind(a.Current.ControlType)} without a place");continue;}
                var p=new Point((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2));
                var at=new StringBuilder(120);nint under=WindowFromPoint(p);GetClassName(under,at,120);
                var hit=AutomationElement.FromPoint(new(p.X,p.Y));
                DwmGetWindowAttribute(GetAncestor(under,2),14,out int cloaked,4);
                Log($"    on top: {Process_(under)} “{Cut(Desktop.Name(GetAncestor(under,2)),40)}” cloaked {cloaked} style {GetWindowLong(GetAncestor(under,2),-20):X}");
                Log($"    {Kind(a.Current.ControlType)} {a.Current.ClassName} {r.Left:0},{r.Top:0},{r.Right:0},{r.Bottom:0} off={a.Current.IsOffscreen} on={a.Current.IsEnabled}, there: {under:X} {at}, {Kind(hit.Current.ControlType)} “{Cut(hit.Current.Name??"",30)}” {hit.Current.ClassName}");
            }
        }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){Log("    "+e.GetType().Name);}
    }
    // Watches a menu inside a menu of File Explorer after it is opened in one of four ways.
    static void Probe(string way){
        Log("--- probe "+way);
        if(way.StartsWith("ms-settings:")){
            CloseAll("systemsettings");using(Process.Start(new ProcessStartInfo(way){UseShellExecute=true})){}
            Thread.Sleep(5000);
            nint page=Windows("applicationframehost","^Settings").FirstOrDefault();if(page==0)page=Windows("systemsettings").FirstOrDefault();
            Log("  "+Cut(string.Join(", ",Items(page).Where(i=>i.Name!="").Select(Show).Distinct()),5000));
            return;
        }
        nint h=Open(new("explorer","probe","-","",[]));
        SetCursorPos(1000,745);
        var top=AutomationElement.FromHandle(h);
        AutomationElement? By(string name,ControlType kind){
            var c=new AndCondition(new PropertyCondition(AutomationElement.NameProperty,name),new PropertyCondition(AutomationElement.ControlTypeProperty,kind));
            foreach(nint w in Small().Prepend(h))try{if(AutomationElement.FromHandle(w).FindFirst(TreeScope.Descendants,c) is {} a)return a;}catch(ElementNotAvailableException){}
            return null;
        }
        nint[] Small(){var found=new List<nint>();EnumWindows((w,_)=>{var c=new StringBuilder(120);GetClassName(w,c,120);if(IsWindowVisible(w) && c.ToString().Contains("PopupWindowSiteBridge"))found.Add(w);return true;},0);return found.ToArray();}
        var view=By("View",ControlType.Button);
        if(view==null){Log("  no View button");return;}
        ((InvokePattern)view.GetCurrentPattern(InvokePattern.Pattern)).Invoke();Thread.Sleep(900);
        var show=By("Show",ControlType.MenuItem);
        if(show==null){Log("  no Show");return;}
        Log("  Show can: "+string.Join(", ",show.GetSupportedPatterns().Select(p=>p.ProgrammaticName)));
        var r=show.Current.BoundingRectangle;
        if(way=="expand")((ExpandCollapsePattern)show.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand();
        else if(way=="focus"){show.SetFocus();Thread.Sleep(150);((ExpandCollapsePattern)show.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand();}
        else if(way=="keys"){show.SetFocus();Thread.Sleep(150);Press("Right");}
        else if(way is "mouse" or "click"){
            // The real mouse, as a hand moves it.
            for(int i=0;i<=12;i++){SetCursorPos((int)(r.Left+20+i*4),(int)(r.Top+r.Height/2));mouse_event(1,1,0,0,0);Thread.Sleep(12);}
            if(way=="click"){mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);}
        }
        else if(way=="hover")SetCursorPos((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2));
        var time=Stopwatch.StartNew();string last="";
        while(time.ElapsedMilliseconds<3000){
            string now="";
            try{
                now=$"front {GetForegroundWindow():X}, Show {((ExpandCollapsePattern)show.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Current.ExpandCollapseState}, focus {Focus()}";
            }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException){now="Show is gone, focus "+Focus();}
            foreach(nint w in Small()){GetWindowRect(w,out var b);now+=$"; {w:X} {b.L},{b.T},{b.R},{b.B}: "+string.Join("/",Items(w).Where(i=>i.Kind is "MenuItem" or "ToolTip").Select(i=>i.Name));}
            if(now!=last)Log($"  {time.ElapsedMilliseconds} ms {now}");
            last=now;Thread.Sleep(60);
        }
        for(int i=0;i<3;i++)Press("Esc");
    }

    sealed class Free:IDisposable{public void Dispose(){}}
    static readonly Stopwatch clock=Stopwatch.StartNew();
    static async Task<string> One(Row row){
        Log($"--- {row.App} {row.Id}: “{row.Words}” at {clock.Elapsed:mm\\:ss}");
        nint h=Open(row);
        // "refuse:" in front of a skill: something lies over its control, so it has to stop, and the expectations say what is still there.
        bool refuse=row.Id.StartsWith("refuse:");if(refuse)row=row with{Id=row.Id[7..]};
        string app=SkillBook.All.Single(s=>s.Id==row.Id).Apps.Contains(row.App)?row.App:row.Id.Split('.')[0];
        var front=Desktop.SkillPlace(h);
        if(SkillFinder.Find(row.Words,front) is not {} found){Log("  no skill found, in front: "+string.Join(",",front));return "WRONG";}
        if(found.Skill.Id!=row.Id || found.Mode!=SkillMode.Do){Log($"  found {found.Mode} {found.Skill.Id}");return "WRONG";}
        LongerJobs.On=found.Skill.UsesMouse;
        SetCursorPos(1000,745);
        var was=Look(process[row.App]);
        var asked=new List<string>();string ran="page";
        string go=SkillApps.Address(found.Skill.Go,found.Values);
        if(go!=""){
            var known=WindowsSettings.Pages.Value.FirstOrDefault(p=>p.Uri==go);
            if(!SkillApps.Allowed(go,_=>known!=null)){Log("  page not allowed "+go);return "WRONG";}
            using(Process.Start(new ProcessStartInfo(go){UseShellExecute=true})){}
            nint page=0;
            for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<12000 && page==0;await Task.Delay(200)){var x=GetForegroundWindow();if(Desktop.SkillPlace(x).Contains(found.App))page=x;}
            if(page==0){Log($"  the page is not in front: “{Desktop.Name(GetForegroundWindow())}” of {Process_(GetForegroundWindow())}");return "WRONG";}
            h=page;await Task.Delay(1500);
        }
        if(found.Skill.Steps.Length>0){
            var notes=new FastNotes();var did=new List<string>();string saw="";
            using var limit=new CancellationTokenSource(45_000);
            var desk=Desktop.FastDesk.For(h,Desktop.Measure(),new(t=>{t.ThrowIfCancellationRequested();return Task.CompletedTask;},()=>{},_=>Task.FromResult<IDisposable>(new Free()),null,
                (q,_,_)=>{asked.Add(q);return Task.CompletedTask;},Saw:tree=>saw=tree,Did:(_,_,text)=>did.Add(text)))!;
            var time=Stopwatch.StartNew();
            try{
                var r=await new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System).Carry(KnownSteps.Fill(found.Skill.Steps,found.Values)!,true,notes,limit.Token);
                ran=$"{(r.Finished?"finished":r.Why.ToString())}, {r.Done} of {found.Skill.Steps.Length}, {(r.Confirmed?"checked":"not checked")}, {time.ElapsedMilliseconds} ms";
                if(!r.Finished){Log("  trouble "+desk.Trouble);foreach(var n in notes.Read())Log($"  note {n.What} {n.Label} {n.Why}");Log("  godview saw: "+Cut(saw,2500));
                    if(row.App=="explorer")EnumWindows((w,_)=>{var c=new StringBuilder(120);GetClassName(w,c,120);if(IsWindowVisible(w) && c.ToString().Contains("PopupWindowSiteBridge"))try{int left=40;Log("  menu");Tree(AutomationElement.FromHandle(w),1,ref left);}catch(ElementNotAvailableException){}return true;},0);
                    if(notes.Read().LastOrDefault(n=>n.What==FastEvent.HandedBack) is {Label.Length:>0} stuck)Where(h,stuck.Label);
                    // Menus and panels are windows of their own. Which ones GODVIEW counts as part of the program depends on this.
                    EnumWindows((w,_)=>{if(IsWindowVisible(w) && Process_(w)==process[row.App]){var c=new StringBuilder(120);GetClassName(w,c,120);Log($"  window {c} owner {(GetWindow(w,4)==0?"none":"yes")} style {GetWindowLong(w,-16):X}");}return true;},0);}
            }catch(Exception e) when(e is not OutOfMemoryException){ran=e.GetType().Name+" "+Cut(e.Message,200);Log("  trouble "+desk.Trouble);}
        }
        Log("  ran: "+ran+(asked.Count>0?", asked: "+string.Join(" / ",asked):""));
        // Looked at for up to six seconds, because programs take their time.
        Scene now;string[] missing;
        for(var t=Stopwatch.StartNew();;await Task.Delay(400)){
            now=Look(process[row.App]);
            missing=row.Expect.Where(e=>!Holds(e,was,now)).ToArray();
            if(row.Expect.Length==0?t.ElapsedMilliseconds>1500:missing.Length==0 || t.ElapsedMilliseconds>6000)break;
        }
        bool good=row.Expect.Length>0 && missing.Length==0;
        if(missing.Length>0)Log("  missing: "+string.Join(" ; ",missing));
        if(!good || Environment.GetEnvironmentVariable("SKILL_SHOW")=="1"){
            Difference(was,now);
            if(row.Expect.Length>0)Log("  all: "+Cut(string.Join(", ",now.Items.Where(i=>i.Name!="").Select(Show).Distinct().Take(110)),5000));
        }
        // Leaves menus and dialogs, whatever happened.
        for(int i=0;i<2;i++)Press("Esc");
        if(refuse)return good && !ran.StartsWith("finished")?"PROVEN":"WRONG";
        // A last step that is the person's own ends there, and that is right.
        bool carried=found.Skill.Steps.Length==0 || ran.StartsWith("finished") || ran.StartsWith("Person") && found.Skill.Steps[^1].Do==KnownDo.Yours;
        return good?(carried?"PROVEN":"WRONG"):row.Expect.Length==0?(carried?"OPEN":"WRONG"):"WRONG";
    }
}
