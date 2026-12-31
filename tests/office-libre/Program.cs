using System.Diagnostics;
using System.Runtime.InteropServices;
using DrewOrbit;
Office.On=true;

// The same jobs as in Word and PowerPoint, in a real LibreOffice with documents of its own.
// On Linux it starts LibreOffice without windows and talks to it through bridge.py. On Windows it uses the Automation bridge.
// It closes every document of the LibreOffice it works in, so it never starts beside one that somebody is using.
if(OperatingSystem.IsWindows() && (Process.GetProcessesByName("soffice.bin").Length>0 || Process.GetProcessesByName("soffice").Length>0)){Console.WriteLine("LibreOffice is open. Close it first: this test closes all its documents.");return 2;}
int failed=0,passed=0;Wire? wire=null;Process? office=null;string root=Path.Combine(AppContext.BaseDirectory,"libre-"+Guid.NewGuid().ToString("N"));
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name+(wire?.Last is {Length:>0} l?"\n   last error inside: "+l:""));}}
void Same(string? got,string want,string name)=>Check(got==want,$"{name}\n   got  {got}\n   want {want}");
void Run()
{
    Directory.CreateDirectory(root);
    if(!OperatingSystem.IsWindows()){
        const int port=2017;
        office=Process.Start(new ProcessStartInfo("soffice"){ArgumentList={"--headless","--norestore","--nologo","--nofirststartwizard",$"--accept=socket,host=127.0.0.1,port={port};urp;","-env:UserInstallation="+new Uri(Path.Combine(root,"profile")).AbsoluteUri},RedirectStandardOutput=true,RedirectStandardError=true})!;
        wire=new(Path.Combine(AppContext.BaseDirectory,"bridge.py"),port);
        LibreOffice.Entry=()=>new Far(wire,0);
    }
    // Without windows on the screen, every document gets a window of its own here.
    var numbers=new Dictionary<string,nint>();
    if(OperatingSystem.IsWindows())LibreOffice.Shown=()=>Windows.All();else LibreOffice.Shown=()=>{
        var titles=new List<(nint,string)>();
        foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents())){
            string title=(string)((dynamic)one).getCurrentController().getFrame().getTitle();
            if(!numbers.TryGetValue(title,out var n))numbers[title]=n=100+numbers.Count;
            if(!titles.Contains((n,title)))titles.Add((n,title));
        }
        return titles.ToArray();
    };
    {
        // Which window shows "Talk.odp", when "My Talk.odp" is open too.
        var real=LibreOffice.Shown;(nint,string) talk=(1,"Talk.odp — LibreOffice Impress"),mine=(2,"My Talk.odp — LibreOffice Impress"),talkShow=(3,"Presenting: Talk.odp"),mineShow=(4,"Presenting: My Talk.odp");
        nint Of(string name,params (nint,string)[] all){LibreOffice.Shown=()=>all;return LibreOffice.ShowOf(name);}
        Check(Of("Talk.odp",talk,mine,mineShow)==0,"another document's show is left alone");Check(Of("Talk.odp",talk,mine,talkShow,mineShow)==3 && Of("My Talk.odp",talk,mine,talkShow,mineShow)==4,"each show belongs to its document");
        Check(Of("Talk.odp",talk,talkShow)==3 && Of("Talk.odp",talk)==0 && Of("",talk,talkShow)==0,"one show, or none");LibreOffice.Shown=real;
    }
    try{
        if(args.Length==0 || args.Contains("writer"))WriterChecks.Run(Check,Same,root);
        if(args.Length==0 || args.Contains("impress"))ImpressChecks.Run(Check,Same,root);
        if(args.Length==0 || args.Contains("calc"))CalcChecks.Run(Check,Same,root);
        if(args.Length==0 || args.Contains("across"))AcrossChecks.Run(Check,Same,root);
        if(wire!=null)Console.WriteLine($"{wire.Calls} calls");
    }
    finally{
        try{foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents()).ToArray())((dynamic)one).close(true);LibreOffice.Desk().terminate();}catch(COMException){}
        wire?.End();
        if(office!=null && !office.WaitForExit(10000))office.Kill(true);
        Directory.Delete(root,true);
    }
}
var thread=new Thread(()=>{try{Run();}catch(Exception e){failed++;Console.WriteLine("FAIL stopped: "+e+"\n"+wire?.Last);}});
if(OperatingSystem.IsWindows())thread.SetApartmentState(ApartmentState.STA);
thread.Start();thread.Join();
Console.WriteLine($"{passed} checks passed, {failed} failed.");
return failed==0?0:1;

/// <summary>The real windows of LibreOffice on the screen, found the way GODVIEW finds them.</summary>
static class Windows
{
    delegate bool Each(IntPtr h,IntPtr more);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,IntPtr more);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h,char[] text,int most);
    internal static (nint,string)[] All(string app="")
    {
        var own=(app!=""?Process.GetProcessesByName(app):Process.GetProcessesByName("soffice.bin").Concat(Process.GetProcessesByName("soffice"))).Select(p=>(uint)p.Id).ToHashSet();var found=new List<(nint,string)>();
        EnumWindows((h,_)=>{var text=new char[400];if(IsWindowVisible(h) && GetWindowThreadProcessId(h,out uint p)!=0 && own.Contains(p) && GetWindowTextW(h,text,400) is >0 and var n)found.Add((h,new string(text,0,n)));return true;},0);
        return found.ToArray();
    }
}

namespace DrewOrbit{static class DirectTurns{internal static Func<string,string?>? StampOf=null;}public static partial class Desktop{internal static nint[] WindowsOf(string app)=>OperatingSystem.IsWindows()?Windows.All(app).Select(w=>w.Item1).ToArray():[];internal static string Name(nint h)=>"";static nint PartOf(nint a,nint b,string c,string? d)=>0;[DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint what,ref Guid kind,[MarshalAs(UnmanagedType.IUnknown)] out object? found);}}
