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
    static AutomationElement? NameBox(nint h)=>AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"t-name-box"));
    internal static void Run(string[] args)
    {
        string chrome=new[]{Environment.GetEnvironmentVariable("ProgramFiles"),Environment.GetEnvironmentVariable("ProgramFiles(x86)")}.Select(p=>p+@"\Google\Chrome\Application\chrome.exe").First(File.Exists);
        string profile=Path.Combine(Path.GetTempPath(),"google-look");
        // The sample of Google's own guide "Sheets API quickstart".
        nint h=Open(chrome,"https://docs.google.com/spreadsheets/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms/edit",profile,"Google Sheets");
        Say("== Sheets");Dump(AutomationElement.FromHandle(h),170);Focus("opening");
        var box=NameBox(h);Say("   name box: "+(box==null?"not found by id":Tell(box)));
        Keys("^j");Focus("Ctrl+J");Say("   titles: "+Title(h));
        if(box!=null){try{box.SetFocus();Thread.Sleep(400);Focus("SetFocus on the name box");}catch(Exception e){Say("   SetFocus: "+e.Message);}}
        Keys("^a",300);Keys("A1:F5{ENTER}",1000);Focus("A1:F5");Say("   name box now: "+(NameBox(h) is {} b?Tell(b):"none"));
        Keys("^c",1200);Clip("copy of A1:F5");
        Keys("^{END}",900);Say("   name box after Ctrl+End: "+(NameBox(h) is {} c?Tell(c):"none"));Keys("^{HOME}",700);Say("   name box after Ctrl+Home: "+(NameBox(h) is {} d?Tell(d):"none"));
        Keys("^a",700);Say("   name box after Ctrl+A: "+(NameBox(h) is {} f?Tell(f):"none"));Keys("^c",1500);Clip("copy of everything",700);
        Keys("^{HOME}",500);Keys("{DOWN}{RIGHT}",700);Focus("moving");Say("   name box: "+(NameBox(h) is {} g?Tell(g):"none"));
        Keys("x",900);Focus("typing x in a read-only sheet");Keys("{ESC}",400);
        // The sample of "Docs API quickstart".
        h=Open(chrome,"https://docs.google.com/document/d/195j9eDD3ccgjQRttHhJPymLJUCOUjs-jmwTrekvdjFE/edit",profile,"Google Docs");
        Say("== Docs");Dump(AutomationElement.FromHandle(h),120);Focus("opening");Keys("^a",700);Keys("^c",1500);Clip("copy of the document");
        Keys("{LEFT}",400);Keys("^%z",2500);Say("-- after Ctrl+Alt+Z, for screen readers");Focus("Ctrl+Alt+Z");Dump(AutomationElement.FromHandle(h),60);
        Keys("^f",1200);Focus("Ctrl+F");
    }
}
