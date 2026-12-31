using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
namespace DrewOrbit;

// Copied into a test build by RealTrial.ps1. Gives the real GODVIEW window everyday requests in real
// programs on a throwaway computer, and records what the program shows afterwards. Made-up content only.
internal static class RealTrial
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nint extra);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    delegate bool Each(nint h,nint extra);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint extra);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder text,int size);
    internal static readonly string Files=Environment.GetEnvironmentVariable("REAL_FILES")!;
    static readonly object gate=new();
    internal static void Log(string text){lock(gate)File.AppendAllText("verification.txt",text.Replace("\r"," ").Replace("\n"," / ")+Environment.NewLine);}

    [STAThread]
    static void Main(){
        try{
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
            Popup.StartReal();
        }catch(Exception e){Log("FAIL harness "+e);}
        Log("END real programs");
    }
    internal sealed record Ask(string App,string Words,string Expect,string Before="");
    internal static (string Process,string Start,Ask[] Asks)[] Plan(){
        var only=(Environment.GetEnvironmentVariable("REAL_APPS")??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        var apps=new List<(string,string,Ask[])>();
        string app="",process="",start="";var asks=new List<Ask>();
        void Close(){if(app!="" && only.Contains(app))apps.Add((process,start,asks.ToArray()));asks.Clear();}
        foreach(string raw in File.ReadAllLines(Environment.GetEnvironmentVariable("REAL_REQUESTS")!)){
            if(raw.Trim()=="" || raw[0]=='#')continue;
            var p=raw.Split(" | ").Select(x=>x.Trim()).ToArray();
            if(p[0]=="app"){Close();app=p[1];process=p[2];start=p[3];continue;}
            asks.Add(new(app,p[0],p[1],p.Length>2?p[2]:""));
        }
        Close();return apps.ToArray();
    }
    internal static string Title(nint h){var t=new StringBuilder(260);GetWindowText(h,t,260);return t.ToString();}
    internal static string ProcessOf(nint h){GetWindowThreadProcessId(h,out uint pid);try{using var p=Process.GetProcessById((int)pid);return p.ProcessName.ToLowerInvariant();}catch{return "";}}
    static nint[] Open(string process){
        var found=new List<nint>();
        EnumWindows((h,_)=>{if(IsWindowVisible(h) && Title(h)!="" && ProcessOf(h)==process)found.Add(h);return true;},0);
        return found.ToArray();
    }
    // Menus have no title.
    static nint[] Menus(string process){
        var found=new List<nint>();
        EnumWindows((h,_)=>{if(IsWindowVisible(h) && Title(h)!="VLC media player" && ProcessOf(h)==process)found.Add(h);return true;},0);
        return found.ToArray();
    }
    // "applicationframehost:Settings" also names the title, because many programs share that process.
    internal static nint[] WindowsOf(string who){var p=who.Split(':');return Open(p[0]).Where(h=>p.Length<2 || Regex.IsMatch(Title(h),p[1])).ToArray();}
    internal static void Keys(params byte[] keys){foreach(var k in keys)keybd_event(k,0,0,0);foreach(var k in keys.Reverse())keybd_event(k,0,2,0);System.Threading.Thread.Sleep(250);}
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint message,nint w,nint l);
    internal static void Ask2Close(nint h)=>PostMessage(h,0x10,0,0);
    internal static bool Front(string who){
        for(int i=0;i<8;i++){
            var all=WindowsOf(who);if(all.Length==0)return false;
            if(all.Contains(GetForegroundWindow()))return true;
            try{Desktop.FrontForTrial(all[0]);}catch(Exception){ShowWindow(all[0],9);}
            System.Threading.Thread.Sleep(200);
        }
        return WindowsOf(who).Contains(GetForegroundWindow());
    }
    // What every thread is waiting for, when a request takes far too long. Only the names of functions.
    internal static void Stacks(){
        try{
            var p=Process.Start(new ProcessStartInfo("dotnet-stack",$"report -p {Environment.ProcessId}"){RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true})!;
            foreach(var thread in p.StandardOutput.ReadToEnd().Split("Thread (").Where(t=>t.Contains("DrewOrbit!")))
                Log("  waiting: "+Cut(string.Join(" < ",thread.Split('\n').Skip(1).Select(l=>Regex.Replace(l.Trim(),@"^.*!|\(.*$","")).Where(l=>l.Length>0)),1500));
        }catch(Exception e){Log("  no stacks: "+e.GetType().Name);}
    }
    internal static void Start(string what){
        if(what=="")return;
        var p=what.Split(" :: ");
        string file=Environment.ExpandEnvironmentVariables(p[0]).Replace("$FILES",Files);
        if(file.Contains('*'))file=Directory.GetFiles(Path.GetDirectoryName(file)!,Path.GetFileName(file)).OrderBy(x=>x.Length).First();
        Process.Start(new ProcessStartInfo(file,p.Length>1?p[1].Replace("$FILES",Files):""){UseShellExecute=true,WorkingDirectory=File.Exists(file)?Path.GetDirectoryName(file)!:Files});
    }
    static T? Quick<T>(Func<T> read,int limit){
        var work=Task.Run(()=>{try{return read();}catch(Exception){return default;}});
        return work.Wait(limit)?work.Result:default;
    }
    sealed record Item(string Kind,string Name,string Value,bool Off);
    static Item[] Items(nint h)=>Quick(()=>{
        var want=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.Full};
        want.Add(AutomationElement.NameProperty);want.Add(AutomationElement.ControlTypeProperty);want.Add(AutomationElement.IsOffscreenProperty);want.Add(ValuePattern.ValueProperty);want.Add(TogglePattern.ToggleStateProperty);want.Add(SelectionItemPattern.IsSelectedProperty);
        using(want.Activate()){
            var all=AutomationElement.FromHandle(h).FindAll(TreeScope.Subtree,System.Windows.Automation.Condition.TrueCondition);
            var list=new List<Item>();
            foreach(AutomationElement a in all){
                string value=a.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string??"";
                if(a.GetCachedPropertyValue(TogglePattern.ToggleStateProperty,true) is ToggleState t)value+=" ["+t+"]";
                if(a.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true)value+=" [Selected]";
                list.Add(new(a.Cached.ControlType.ProgrammaticName.Replace("ControlType.",""),a.Cached.Name??"",value,a.Cached.IsOffscreen));
            }
            return list.ToArray();
        }
    },5000)??[];
    static AutomationElement? Named(nint h,string name,bool all=false)=>(all?AutomationElement.RootElement:AutomationElement.FromHandle(h)).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name));
    internal static void PressNamed(string who,string name){
        Quick(()=>{foreach(var h in WindowsOf(who))if(Named(h,name) is {} b && b.TryGetCurrentPattern(InvokePattern.Pattern,out var i))((InvokePattern)i).Invoke();return "";},3000);
        System.Threading.Thread.Sleep(400);
    }
    /// <summary>"View|Rulers": opens that menu again and reads the tick from the program itself.</summary>
    static bool Ticked(string who,string path)=>Quick(()=>{
        var p=path.Split('|');
        foreach(var h in WindowsOf(who)){
            if(Named(h,p[0]) is not {} menu || !menu.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var x))continue;
            ((ExpandCollapsePattern)x).Expand();System.Threading.Thread.Sleep(600);
            string on=Named(0,p[1],true) is {} entry && entry.TryGetCurrentPattern(TogglePattern.Pattern,out var t)?((TogglePattern)t).Current.ToggleState.ToString():"unknown";
            ((ExpandCollapsePattern)x).Collapse();Log($"  {path} reads {on}");
            return on=="On"?"yes":"";
        }
        return "";
    },6000)=="yes";
    static string Written(nint h)=>Quick(()=>{
        var all=new StringBuilder();
        foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Subtree,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document)))){
            if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var v))all.Append(((ValuePattern)v).Current.Value).Append(" · ");
            if(a.TryGetCurrentPattern(TextPattern.Pattern,out var t))all.Append(((TextPattern)t).DocumentRange.GetText(3000)).Append(" · ");
        }
        return all.ToString();
    },5000)??"";
    static string Marked(nint h)=>Quick(()=>{
        foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Subtree,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document))))
            if(a.TryGetCurrentPattern(TextPattern.Pattern,out var t) && string.Concat(((TextPattern)t).GetSelection().Select(r=>r.GetText(3000))) is {Length:>0} text)return text;
        return "";
    },5000)??"";
    internal static string Focus()=>Quick(()=>{var a=AutomationElement.FocusedElement;return a==null?"nothing":a.Current.ControlType.ProgrammaticName.Replace("ControlType.","")+" “"+Cut(a.Current.Name??"",50)+"”";},1500)??"unknown";
    internal static string Cut(string s,int n)=>s.Length>n?s[..n]+"…":s;

    /// <summary>One expectation about the computer after the request. "look" is judged by a person.</summary>
    static bool Holds(string expect,string who,string answer,string clip){
        var p=expect.Split(':',2);string value=p.Length>1?p[1]:"";
        nint front=GetForegroundWindow();
        bool Is(string text)=>Regex.IsMatch(text,value,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        switch(p[0]){
            case "front":return WindowsOf(value).Contains(front);
            case "open":return WindowsOf(value).Length>0;
            case "closed":return WindowsOf(value).Length==0;
            case "title":return WindowsOf(who).Append(front).Any(h=>Is(Title(h)));
            case "see":return Everything(who,front).Any(i=>!i.Off && Is(i.Name+(i.Value==""?"":" = "+i.Value)));
            case "ticked":return Ticked(who,value);
            case "gone":return !Everything(who,front).Any(i=>!i.Off && Is(i.Name));
            case "text":return WindowsOf(who).Append(front).Distinct().Any(h=>Is(Written(h)));
            case "file":return Directory.EnumerateFileSystemEntries(Files,"*",SearchOption.AllDirectories).Any(f=>Is(Path.GetRelativePath(Files,f)));
            case "nofile":return !Directory.EnumerateFileSystemEntries(Files,"*",SearchOption.AllDirectories).Any(f=>Is(Path.GetRelativePath(Files,f)));
            case "focus":return Is(Focus());
            case "sel":return WindowsOf(who).Any(h=>Is(Marked(h)));
            case "clip":return Is(clip);
            case "answer":return Is(answer);
            // VLC says in its menu whether it plays: the entry is called Pause while it does.
            case "playback":Front(who);Keys(0x12,0x4C);System.Threading.Thread.Sleep(500);
                try{return Quick(()=>Menus(who).SelectMany(Items).Any(i=>Is(i.Name)),4000);}finally{Keys(27);}
            case "min":return WindowsOf(who).Length>0 && !WindowsOf(who).Contains(front);
            // The page itself says how far it is scrolled.
            case "scrolled":return AutomationElement.FromHandle(front).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty,true)).Cast<AutomationElement>()
                .Any(a=>((ScrollPattern)a.GetCurrentPattern(ScrollPattern.Pattern)).Current.VerticalScrollPercent>0);
            // File Explorer itself says how many items are selected in its windows.
            case "picked":return Quick(()=>{
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;int most=0;
                foreach(dynamic w in shell.Windows())try{most=Math.Max(most,(int)w.Document.SelectedItems().Count);}catch(Exception){}
                return most;
            },4000)>=int.Parse(value);
            // What the program itself puts on the clipboard for its selection.
            case "copies":Front(who);Keys(17,67);System.Threading.Thread.Sleep(700);{string got="";var t=new System.Threading.Thread(()=>{try{got=Clipboard.GetText();}catch(Exception){}});t.SetApartmentState(System.Threading.ApartmentState.STA);t.Start();t.Join(3000);return Is(got);}
            case "dark":return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;
            case "fewer":return WindowsOf(who).Length<HadWindows;
            // How File Explorer itself says that it shows and sorts the files, such as "4 prop:System.ItemTypeText;".
            case "folder":return Is(Quick(()=>{
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;var all=new List<string>();
                foreach(dynamic w in shell.Windows())try{all.Add($"{w.Document.CurrentViewMode} {w.Document.SortColumns}");}catch(Exception){}
                Log("  folder view: "+string.Join(" | ",all));return string.Join(" | ",all);
            },5000)??"");
            // At least so many of a hundred places in the window look different than before. It says that something changed, not what.
            case "picture":var (now,had)=(Picture(front),HadPicture);int other=now.Length!=had.Length?0:now.Where((v,i)=>Math.Abs(v-had[i])>24).Count();
                Log($"  picture: {100.0*other/Math.Max(1,now.Length):0.0} of 100 places changed");return other*100.0/Math.Max(1,now.Length)>=double.Parse(value,System.Globalization.CultureInfo.InvariantCulture);
            default:return false;
        }
    }
    internal static void Clean(string who){
        for(int i=0;i<4;i++){
            var asks=WindowsOf(who).Where(h=>GetOwner(h,4)!=0).ToArray();
            if(asks.Length==0)return;
            Log("  put away: "+string.Join(", ",asks.Select(h=>Cut(Title(h),40))));
            foreach(var h in asks)Ask2Close(h);
            System.Threading.Thread.Sleep(700);
            if(WindowsOf(who).Any(h=>GetOwner(h,4)!=0))foreach(string no in new[]{"No","Cancel"})PressNamed(who,no);
            System.Threading.Thread.Sleep(500);
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindow")] static extern IntPtr GetOwner(IntPtr h,uint relation);
    internal static int HadWindows;internal static byte[] HadPicture=[];
    /// <summary>The window as 64 by 48 grey places.</summary>
    internal static byte[] Picture(nint h){
        try{
            var r=AutomationElement.FromHandle(h).Current.BoundingRectangle;
            using var full=new System.Drawing.Bitmap(Math.Max(1,(int)r.Width),Math.Max(1,(int)r.Height));
            using(var g=System.Drawing.Graphics.FromImage(full))g.CopyFromScreen((int)r.Left,(int)r.Top,0,0,full.Size);
            using var small=new System.Drawing.Bitmap(64,48);
            using(var g=System.Drawing.Graphics.FromImage(small)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;g.DrawImage(full,0,0,64,48);}
            return [..Enumerable.Range(0,64*48).Select(i=>small.GetPixel(i%64,i/64)).Select(c=>(byte)((c.R+c.G+c.B)/3))];
        }catch(Exception){return [];}
    }
    static IEnumerable<Item> Everything(string who,nint front)=>WindowsOf(who).Append(front).Distinct().Take(4).SelectMany(Items);
    /// <summary>Waits a little, because programs answer late. Alternatives are divided by " or ".</summary>
    internal static bool Reached(string expect,string who,Func<string> answer,Func<string> clip){
        for(long end=Environment.TickCount64+7000;;System.Threading.Thread.Sleep(250)){
            if(expect.Split(" && ").All(all=>all.Split(" or ").Any(e=>Holds(e.Trim(),who,answer(),clip()))))return true;
            if(Environment.TickCount64>end)return false;
        }
    }
    internal static void Describe(string who){
        Log("  numbers: "+Cut(string.Join(", ",Everything(who,GetForegroundWindow()).Where(i=>Regex.IsMatch(i.Name+i.Value,@"\d ?%")).Select(i=>$"{i.Kind} {Cut(i.Name,30)}={Cut(i.Value,30)}{(i.Off?" out of sight":"")}")),400));
        nint front=GetForegroundWindow();var all=Items(front);
        Log("  names in front ("+all.Length+" parts): "+Cut(string.Join(", ",all.Where(i=>!i.Off && i.Name!="").Select(i=>i.Kind+" "+Cut(i.Name,28)+(i.Value==""?"":"="+Cut(i.Value,20))).Distinct()),2500));
    }
}
public static partial class Desktop{internal static void FrontForTrial(IntPtr h)=>Focus(h);}

public partial class Popup
{
    internal static void StartReal(){
        Directory.CreateDirectory(Folder);
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        var window=new Popup();
        window.Loaded+=async(_,_)=>{
            try{await window.RunReal();}catch(Exception e){RealTrial.Log("FAIL harness "+e);}
            RealTrial.Log("END real programs");
            Environment.Exit(0);
        };
        app.Run(window);
    }
    async Task<bool> Settled(int limit){
        for(long end=Now+limit;Now<end;await Task.Delay(40))if(session==null)return true;
        return false;
    }
    async Task RunReal(){
        await Task.Delay(1500);
        Speak.IsChecked=false;Follow.IsChecked=false;Navigate.IsChecked=true;ListenEdges.IsChecked=false;
        for(long end=Now+30000;!Apps.CatalogReady && Now<end;)await Task.Delay(100);
        RealTrial.Log("installed list ready: "+Apps.CatalogReady);
        Desktop.MenuTrace=x=>RealTrial.Log("  "+RealTrial.Cut(x,1500));
        // The choice among menu names with the model that GODVIEW installs, on this computer's processor. The planner still has no model.
        if(Environment.GetEnvironmentVariable("TRIAL_ENGINE") is {Length:>0} engine){
            var http=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromMinutes(5)};
            EntryModel=async(rules,prompt,grammar,ct)=>{
                var body=System.Text.Json.JsonSerializer.Serialize(new{messages=new[]{new{role="system",content=rules},new{role="user",content=prompt}},temperature=0,max_tokens=8,grammar,cache_prompt=true});
                using var answer=await http.PostAsync(engine+"/v1/chat/completions",new System.Net.Http.StringContent(body,System.Text.Encoding.UTF8,"application/json"),ct);
                answer.EnsureSuccessStatusCode();
                using var read=System.Text.Json.JsonDocument.Parse(await answer.Content.ReadAsStringAsync(ct));
                return read.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()??"";
            };
        }
        int passed=0,total=0,unsure=0;
        // First everything without the model. Then the requests that needed it, with the smallest one on the processor.
        var later=new List<(string Process,string Start,RealTrial.Ask[] Asks)>();long deadline=long.MaxValue;
        for(int round=1;round<=2;round++){
        if(round==2){
            RealTrial.Log($"SUM all: {passed} of {total}, {unsure} needed the AI model");
            if(Environment.GetEnvironmentVariable("REAL_MODEL")!="2B" || later.Count==0)return;
            deadline=Now+60*60000;passed=total=unsure=0;
            try{
                var clock=Stopwatch.StartNew();
                await Task.Run(async()=>{await ModelInstaller.InstallEngineRuntimeAsync(null,default);await ModelSafety.Install("-2B");});
                RealTrial.Log($"MODEL 2B installed in {clock.ElapsedMilliseconds/1000} s");clock.Restart();
                brain.SetProfile("Gaming","2B");
                RealTrial.Log($"MODEL answered “{RealTrial.Cut(await brain.Ask("Say hello.",null,_=>{},default),60)}” after {clock.ElapsedMilliseconds} ms · {brain.Backend}");
            }catch(Exception e){RealTrial.Log("MODEL could not start: "+e.GetType().Name+" "+RealTrial.Cut(e.Message,300));return;}
        }
        foreach(var (who,start,asks) in round==1?RealTrial.Plan():later.ToArray()){
            int own=0;
            var missed=new List<RealTrial.Ask>();
            foreach(var ask in asks){
                if(Now>deadline){RealTrial.Log($"SKIPPED [{ask.App}] “{ask.Words}”: no time left");continue;}
                total++;
                try{
                    // Requests that don't build on each other each start without a leftover question.
                    if((ask==asks[0] || Regex.IsMatch(ask.App,"^(?:fresh|menu|open|late)-")) && !ask.Before.Contains("none"))await Task.Run(()=>RealTrial.Clean(who));
                    foreach(string step in ask.Before.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))await Task.Run(()=>{
                        switch(step.Split(' ')[0]){
                            case "esc":RealTrial.Front(who);RealTrial.Keys(27);RealTrial.Keys(27);break;
                            case "none":break;
                            // Another request may have renamed it.
                            case "files":System.IO.File.WriteAllText(System.IO.Path.Combine(RealTrial.Files,"notes.txt"),"Buy milk\nCall the plumber\nPancakes on Sunday");System.Threading.Thread.Sleep(1200);break;
                            case "run":RealTrial.Start(step[4..]);System.Threading.Thread.Sleep(5000);break;
                            case "keys":RealTrial.Front(who);RealTrial.Keys(step[5..].Split(' ').Select(byte.Parse).ToArray());break;
                            // A program that starts slowly: up to 25 more seconds for a window with that title.
                            case "until":for(int i=0;i<100 && !RealTrial.WindowsOf(who).Any(h=>Regex.IsMatch(RealTrial.Title(h),step[6..]));i++)System.Threading.Thread.Sleep(250);break;
                            case "wait":System.Threading.Thread.Sleep(3000);break;
                            // A question inside the program that Esc doesn't close.
                            case "press":RealTrial.PressNamed(who,step[6..]);break;
                            // A question that an earlier request left open would block all that follow.
                            case "clean":RealTrial.Clean(who);break;
                            case "shut":foreach(var h in RealTrial.WindowsOf(step[5..]))RealTrial.Ask2Close(h);System.Threading.Thread.Sleep(1200);break;
                        }
                    });
                    // A file that was written anew makes an open editor ask about it.
                    if(!ask.Before.Contains("none") && RealTrial.WindowsOf(who).Any(h=>RealTrial.Title(h)=="Reload"))await Task.Run(()=>RealTrial.Clean(who));
                    string help="";
                    if(!ask.Before.Contains("none") && !await Task.Run(()=>RealTrial.Front(who))){
                        await Task.Run(()=>{RealTrial.Start(start);for(int i=0;i<60 && !RealTrial.Front(who);i++)System.Threading.Thread.Sleep(500);System.Threading.Thread.Sleep(3000);RealTrial.Front(who);});
                        help=" (the test opened the program)";
                    }
                    // A hosted computer can open a terminal of its own in the middle of a test. Only that one: the computer's own work can run in another.
                    if(who!="windowsterminal")foreach(var stray in RealTrial.WindowsOf("windowsterminal").Where(h=>RealTrial.Title(h).EndsWith("wsl.exe",StringComparison.OrdinalIgnoreCase))){RealTrial.Log("  a stray terminal was put away");RealTrial.Ask2Close(stray);await Task.Delay(300);await Task.Run(()=>RealTrial.Front(who));}
                    await Task.Delay(350);
                    var front=RealTrial.GetForegroundWindow();string was=RealTrial.Title(front);
                    RealTrial.HadWindows=RealTrial.WindowsOf(who).Length;if(ask.Expect.Contains("picture:"))RealTrial.HadPicture=RealTrial.Picture(front);
                    Desktop.Witness? before=null;
                    try{before=await Task.Run(()=>Desktop.Watch(front,default));}catch(Exception){}
                    lock(turnLog)turnLog.Clear();
                    var clock=Stopwatch.StartNew();var questions=new List<string>();
                    string Said()=>Answer.Text;
                    async Task Give(string words){
                        if(words!="yes")ResetTurns();issuedAt=0;Run(words);await Task.Delay(30);
                        long slow=EntryModel!=null?0:Now+12000;
                        for(long end=Now+(EntryModel!=null?330000:brain.Ready?150000:45000);Now<end;await Task.Delay(40)){
                            if(slow>0 && Now>slow){slow=0;_=Task.Run(RealTrial.Stacks);}
                            if(session==null)return;
                            if(mode==4 && consent is {Task.IsCompleted:false} && ConfirmRow.Visibility==Visibility.Visible){
                                questions.Add("card: "+RealTrial.Cut(Said(),160));await Task.Delay(300);Accept(this,new());await Task.Delay(200);
                            }
                        }
                        StopSession();questions.Add("STOPPED after the limit");await Task.Delay(300);
                    }
                    await Give(ask.Words);
                    string first=Said();
                    if(first.Contains('?') && (WindowsQuestionOpen || Regex.IsMatch(first,"^“[^”]+”\\?$")) && questions.Count==0){questions.Add("spoken: "+RealTrial.Cut(first,160));await Give("yes");}
                    long took=clock.ElapsedMilliseconds;string answer=Said();
                    string clip="";
                    if(ask.Expect.Contains("clip:"))try{clip=Clipboard.GetText();}catch(Exception){}
                    bool ok=await Task.Run(()=>RealTrial.Reached(ask.Expect,who,()=>answer,()=>clip));
                    var change="unknown";
                    if(before!=null)try{change=(await Task.Run(()=>Desktop.SeeChange(front,before,-1000,-1000,default))).ToString();}catch(Exception){change="window gone";}
                    
                    string[] steps;lock(turnLog)steps=turnLog.ToArray();
                    var now=RealTrial.GetForegroundWindow();bool needsModel=answer.Contains("llama.cpp");if(needsModel){unsure++;missed.Add(ask);}else if(ok){passed++;own++;}
                    RealTrial.Log($"{(round==2?"2B ":"")}{(needsModel?ok?"MODEL (already so)":"MODEL":ok?"PASS":ask.Expect=="look"?"LOOK":"FAIL")} [{ask.App}] “{ask.Words}”{help} · {took} ms · says “{RealTrial.Cut(answer,220)}”"+(questions.Count>0?" · ASKED "+string.Join(" + ",questions):"")+$" · screen {change}");
                    if(!ok){
                        RealTrial.Log($"  wanted {ask.Expect} · in front “{RealTrial.Cut(was,60)}” → {RealTrial.ProcessOf(now)} “{RealTrial.Cut(RealTrial.Title(now),60)}” · focus {await Task.Run(RealTrial.Focus)}");
                        if(answer.Contains("covered") && Desktop.LastInFront!="")RealTrial.Log("  in front there: "+Desktop.LastInFront);
                        RealTrial.Log("  steps: "+RealTrial.Cut(string.Join(" > ",steps.Select(x=>Regex.Replace(x,@"^\d+ms -?\d+ ","").Trim())),420));
                        await Task.Run(()=>RealTrial.Describe(who));
                    }
                }catch(Exception e){RealTrial.Log($"FAIL [{ask.App}] “{ask.Words}” · harness {e.GetType().Name}: {e.Message}");}
            }
            RealTrial.Log($"SUM{(round==2?" 2B":"")} {asks.FirstOrDefault()?.App}: {own} of {asks.Length}");
            if(round==1 && missed.Count>0)later.Add((who,start,missed.ToArray()));
        }
        }
        RealTrial.Log($"SUM 2B all: {passed} of {total}");
    }
}
