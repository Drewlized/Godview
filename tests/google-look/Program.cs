// Looks at how Google Sheets and Google Docs answer Windows, with Google's own public samples. Read only, no sign-in, nothing is changed.
// Only for GitHub's computers.
using System.IO;using System.Diagnostics;using System.Runtime.InteropServices;using System.Text;using System.Windows.Automation;
var done=new ManualResetEvent(false);var thread=new Thread(()=>{try{Look.Run(args);}catch(Exception e){Look.Say("ERROR "+e);}done.Set();});thread.SetApartmentState(ApartmentState.STA);thread.Start();done.WaitOne(TimeSpan.FromMinutes(6));Environment.Exit(0);
static class Look
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);[DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(nint h,StringBuilder s,int n);
    static string Title(nint h){var s=new StringBuilder(300);GetWindowTextW(h,s,300);return s.ToString();}
    static string Cut(string? s,int n)=>(s??"").Replace("\r","\\r").Replace("\n","\\n").Replace("\t","\\t") is var t && t.Length>n?t[..n]+"…":(s??"").Replace("\r","\\r").Replace("\n","\\n").Replace("\t","\\t");
    static string Val(AutomationElement e){try{return e.TryGetCurrentPattern(ValuePattern.Pattern,out var p)?((ValuePattern)p).Current.Value+(((ValuePattern)p).Current.IsReadOnly?" (read only)":""):"-";}catch(Exception x){return x.GetType().Name;}}
    static string Tell(AutomationElement e){try{var c=e.Current;return $"{c.ControlType.ProgrammaticName[12..]} “{Cut(c.Name,90)}” id={c.AutomationId} class={Cut(c.ClassName,50)} value={Cut(Val(e),120)} focus={c.HasKeyboardFocus} at={c.BoundingRectangle}";}catch(Exception x){return x.GetType().Name;}}
    static readonly StreamWriter Log=new("look.txt"){AutoFlush=true};internal static void Say(string s)=>Log.WriteLine(s);
    static void Keys(string keys,int wait=700){System.Windows.Forms.SendKeys.SendWait(keys);Thread.Sleep(wait);}
    static void Focus(string after)=>Say($"   focus after {after}: "+Tell(AutomationElement.FocusedElement));
    static void Clip(string what,int html=2500)
    {
        for(int i=0;i<10;i++)try{
            var d=System.Windows.Forms.Clipboard.GetDataObject();if(d==null){Say(what+": clipboard empty");return;}
            Say(what+": formats "+string.Join(" | ",d.GetFormats(false)));Say("   text: "+Cut(d.GetData("UnicodeText") as string,600));Say("   html: "+Cut(d.GetData("HTML Format") as string,html));return;
        }catch(ExternalException){Thread.Sleep(200);}
    }
    static void Dump(AutomationElement root,int most)
    {
        var watch=Stopwatch.StartNew();var all=root.FindAll(TreeScope.Descendants,Condition.TrueCondition);Say($"   {all.Count} elements in {watch.ElapsedMilliseconds} ms");
        int n=0;foreach(AutomationElement e in all){string kind;try{kind=e.Current.ControlType.ProgrammaticName[12..];if(e.Current.Name=="" && Val(e) is "-" or "")continue;}catch{continue;}if(n++>=most)break;Say("   "+Tell(e));}
    }
    static nint Open(string chrome,string url,string profile,string wanted)
    {
        Process.Start(new ProcessStartInfo(chrome){UseShellExecute=true,ArgumentList={"--no-first-run","--no-default-browser-check","--start-maximized","--lang=en-US","--user-data-dir="+profile,url}});
        nint h=0;for(int i=0;i<80 && h==0;i++){Thread.Sleep(500);h=Process.GetProcessesByName("chrome").Select(p=>p.MainWindowHandle).FirstOrDefault(w=>w!=0 && Title(w).Contains(wanted));}
        if(h==0){h=Process.GetProcessesByName("chrome").Select(p=>p.MainWindowHandle).FirstOrDefault(w=>w!=0);Say("NOT the expected title: "+Title(h));}
        SetForegroundWindow(h);Thread.Sleep(6000);Say("window: "+Title(h)+" front="+(GetForegroundWindow()==h));return h;
    }
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    static AutomationElement? FindPage(nint h)=>AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"RootWebArea")).Cast<AutomationElement>().FirstOrDefault(e=>Val(e).Contains("docs.google.com"));
    static AutomationElement? NameBox(nint h)=>AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"t-name-box"));
    internal static void Run(string[] args)
    {
        string chrome=new[]{Environment.GetEnvironmentVariable("ProgramFiles"),Environment.GetEnvironmentVariable("ProgramFiles(x86)")}.Select(p=>p+@"\Google\Chrome\Application\chrome.exe").First(File.Exists);
        string profile=Path.Combine(Path.GetTempPath(),"google-look");
        // The sample of Google's own guide "Sheets API quickstart".
        nint h=Open(chrome,"https://docs.google.com/spreadsheets/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms/edit",profile,"Google Sheets");
        Say("== Sheets");FindPage(h);Thread.Sleep(5000);var page=FindPage(h);Say("   page: "+(page==null?"none":Tell(page)));if(page!=null)Dump(page,260);
        // How quickly it follows, and what the formula bar tells.
        AutomationElement? By(string id)=>AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,id));
        void Bar(string at){Go(at,300);foreach(string id in new[]{"t-formula-bar-input","t-formula-bar-input-container","waffle-rich-text-editor","formula-bar"})if(By(id) is {} e){Say($"   {at} {id}: "+Tell(e));foreach(AutomationElement c in e.FindAll(TreeScope.Descendants,Condition.TrueCondition))Say("      in it: "+Tell(c));}}
        void Go(string at,int wait){Keys("^j",60);Keys(at+"{ENTER}",wait);}
        Bar("A2");Bar("C5");Bar("H9");
        foreach(int wait in new[]{40,100,200,400}){Go("A3",wait);uint n=GetClipboardSequenceNumber();var w=Stopwatch.StartNew();Keys("^c",0);while(GetClipboardSequenceNumber()==n && w.ElapsedMilliseconds<3000)Thread.Sleep(5);long t=w.ElapsedMilliseconds;Thread.Sleep(100);string got="";try{got=System.Windows.Forms.Clipboard.GetText();}catch{}Say($"   wait {wait}: copied after {t} ms: {Cut(got,40)}");}
        Go("A1:V101",300);Keys("^c",1500);string all=System.Windows.Forms.Clipboard.GetText();Say($"   the whole grid: {all.Length} letters, {all.Split('\n').Length} lines, name box {(NameBox(h) is {} q?Val(q):"-")}, last: {Cut(all[Math.Max(0,all.Length-80)..],90)}");
        Go("ZZ900",500);Say("   a cell that isn't there: "+(NameBox(h) is {} q2?Tell(q2):"-"));Go("Class Data!B2:C3",500);Say("   with the sheet's name: "+(NameBox(h) is {} q3?Tell(q3):"-"));Go("B2:C3",300);
        Keys("{TAB}",300);Say("   Tab inside a selection: "+(NameBox(h) is {} q4?Val(q4):"-"));Keys("^+{END}",400);Say("   Ctrl+Shift+End: "+(NameBox(h) is {} q5?Val(q5):"-"));Go("H9",300);Keys("^a",400);Say("   Ctrl+A in an empty place: "+(NameBox(h) is {} q6?Val(q6):"-"));
        Keys("^h",1500);Focus("Ctrl+H");Keys("{ESC}",400);Keys("%/",1200);Focus("Alt+/");Keys("{ESC}{ESC}",400);
        // The sample of "Docs API quickstart".
        h=Open(chrome,"https://docs.google.com/document/d/195j9eDD3ccgjQRttHhJPymLJUCOUjs-jmwTrekvdjFE/edit",profile,"Google Docs");
        Say("== Docs");Keys("^{HOME}",300);Keys("^+{END}",500);Keys("^c",1200);Clip("copy",500);Focus("selecting all");FindPage(h);
        AutomationElement? docs=FindPage(h);if(docs!=null)foreach(AutomationElement e in docs.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty,true)))try{var t=(TextPattern)e.GetCurrentPattern(TextPattern.Pattern);Say("   text pattern: "+Tell(e)+" text “"+Cut(t.DocumentRange.GetText(300),300)+"” chosen “"+string.Join("|",t.GetSelection().Select(r=>Cut(r.GetText(80),80)))+"”");}catch(Exception x){Say("   "+x.GetType().Name);}
        Say("name: "+string.Join(" · ",docs==null?[]:docs.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>().Select(Tell)));
    }
}
