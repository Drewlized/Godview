using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using DrewOrbit;

// A short, silent try of the real Word, Excel and PowerPoint, with new empty files only.
// It does nothing at all while one of the three is open. It closes only the copies that it started, without saving,
// and works in one new folder in the user folder, godview-office-..., that it removes. No sound, no questions, no internet, no other program.
// The windows are made small at once, so they are seen in the taskbar and for a moment on the screen.
// --stand-ins runs the same sentences against the stand-ins of the other tests, on any computer.
Office.On=true;bool fake=args.Contains("--stand-ins");
string[] names=["winword","excel","powerpnt"];
if(!fake){
    if(!OperatingSystem.IsWindows()){Console.WriteLine("The real programs are only on Windows. Try --stand-ins.");return 2;}
    var open=names.Where(n=>Process.GetProcessesByName(n).Length>0).ToArray();
    if(open.Length>0){Console.WriteLine("Not started, nothing was touched. Close this first: "+string.Join(", ",open));return 2;}
}
var results=new List<string>();int failed=0,passed=0,skipped=0;var clock=Stopwatch.StartNew();
void Say(string line){lock(results)results.Add(line);Console.WriteLine(line);}
void Check(bool ok,string name){if(ok){passed++;Say("PASS "+name.Split('\n')[0]);}else{failed++;Say("FAIL "+name);}}
// Not in the folder for temporary files: that one belongs to the programs, and GODVIEW saves nothing there.
string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"godview-office-"+Guid.NewGuid().ToString("N")[..8]);Directory.CreateDirectory(root);
foreach(string d in new[]{"Desktop","Downloads"})Directory.CreateDirectory(Path.Combine(root,d));
var kit=fake?Kit.StandIns(root):Kit.Real(root);
var work=new Thread(()=>{
    void Part(string name,Action run){
        try{run();}
        catch(Exception e){failed++;Say($"FAIL {name} stopped: {e.GetType().Name} {(uint)e.HResult:X8} {e.Message}\n{string.Join("\n",(e.StackTrace??"").Split('\n').Take(6))}");}
    }
    var run=new RealChecks(kit,Check,Say,root);
    foreach(var (name,what,ready) in new (string,Action,bool)[]{("Word",run.Word,kit.Has("Word")),("PowerPoint",run.Slides,kit.Has("PowerPoint")),("Excel",run.Excel,kit.Has("Excel")),("Across",run.Across,kit.Has("Word") && kit.Has("PowerPoint") && kit.Has("Excel"))}){
        if(!ready){skipped++;Say(name=="Across"?"SKIP the sentences across programs need all three":$"SKIP {name} isn’t installed");continue;}
        Say($"== {name} at {clock.Elapsed.TotalSeconds:0} s");Part(name,what);
    }
    Part("closing",kit.Quit);
}){IsBackground=true};
if(OperatingSystem.IsWindows())work.SetApartmentState(ApartmentState.STA);
work.Start();
if(!work.Join(TimeSpan.FromMinutes(5))){failed++;Say("FAIL it took more than five minutes, so it was stopped. A box may be open in Office, such as a sign-in or a first start. Nothing was closed by force.");}
if(!fake){
    foreach(string name in Kit.Left)Say($"NOTE {name} stays open, because something else was opened in it meanwhile. Close the empty test document yourself.");
    // None of them was open before, and these were told to close.
    foreach(var p in Kit.Closing.ToArray().SelectMany(Process.GetProcessesByName))if(!p.WaitForExit(8000)){Say($"NOTE {p.ProcessName} didn’t close by itself and was ended");try{p.Kill();}catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}}
}
for(int i=0;i<10 && Directory.Exists(root);i++)try{Directory.Delete(root,true);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){Thread.Sleep(300);}
Say($"{passed} checks passed, {failed} failed, {skipped} parts skipped, {clock.Elapsed.TotalSeconds:0} s.");
return failed>0?1:0;

namespace DrewOrbit
{
    static class DirectTurns{internal static Func<string,string?>? StampOf=null;}
    /// <summary>The same ways to find a window as in GODVIEW, without the rest of it.</summary>
    public static partial class Desktop
    {
        delegate bool Each(IntPtr h,IntPtr more);
        [DllImport("user32.dll")] static extern bool EnumWindows(Each each,IntPtr more);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h,StringBuilder text,int most);
        static string AutomationClass(IntPtr h){var text=new StringBuilder(256);GetClassNameW(h,text,256);return text.ToString();}
        internal static IntPtr[] WindowsOf(string app)
        {
            var own=Process.GetProcessesByName(app).Select(p=>(uint)p.Id).ToHashSet();var found=new List<IntPtr>();
            EnumWindows((h,_)=>{if(IsWindowVisible(h) && GetWindowThreadProcessId(h,out uint p)!=0 && own.Contains(p))found.Add(h);return true;},0);
            return found.ToArray();
        }
    }
}
