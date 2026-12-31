using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;

// Usage: PasswordBoxPc <built app folder> [starts of the sign-in page, 6]
// The first question to a new browser must never be answered with "may leave" while a password box shows.
// Everything runs on a hidden desktop. Only the guard is asked, so nothing can go to an online AI.
static class Program{
    record Page(string Name,bool Secret,string Body,int Starts=1);
    static string folder="";static int port;static StreamWriter? log;
    static void Say(string s){Console.WriteLine(s);log?.WriteLine(s);log?.Flush();}
    static int Main(string[] a){
        SetProcessDpiAwarenessContext(-4);
        if(a.Length==0){Console.WriteLine("PasswordBoxPc <built app folder> [starts]");return 2;}
        folder=Path.GetFullPath(a[0]);
        return a.Contains("--inside")?Inside(a[1],int.Parse(a[2])):Outside(a.Length>1?int.Parse(a[1]):6);
    }
    // Starts this program again on a desktop of its own, which nobody sees.
    static int Outside(int starts){
        string name="OrbitFixture"+Guid.NewGuid().ToString("N"),report=Path.Combine(Path.GetTempPath(),name+".txt");
        nint desk=CreateDesktopW(name,0,0,0,0x01ff,0);if(desk==0)throw new Win32Exception();
        try{
            var info=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop=name};
            if(!CreateProcessW(null,new StringBuilder($"\"{Environment.ProcessPath}\" \"{folder.TrimEnd('\\')}\" \"{report}\" {starts} --inside"),0,0,false,0x08000000,0,null,ref info,out var p))throw new Win32Exception();
            if(WaitForSingleObject(p.Process,900000)!=0){TerminateProcess(p.Process,3);Console.WriteLine("Out of time.");}
            GetExitCodeProcess(p.Process,out int code);CloseHandle(p.Process);CloseHandle(p.Thread);
            Console.WriteLine(File.Exists(report)?File.ReadAllText(report):"No report.");Console.WriteLine("Report: "+report);
            return code;
        }finally{CloseDesktop(desk);}
    }
    static int Inside(string report,int starts){
        log=new StreamWriter(report);
        try{return Run(starts);}catch(Exception e){Say("BROKEN "+e);return 4;}finally{log.Dispose();}
    }
    static int Run(int starts){
        AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
        const BindingFlags any=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        var desktop=Assembly.LoadFrom(Path.Combine(folder,"Godview.dll")).GetType("DrewOrbit.Desktop",true)!;
        var may=desktop.GetMethod("MayLeave",any)!;var live=desktop.GetMethod("ShowsSecret",any);
        // The two reads that wait for a page, timed on their own once the page is there.
        var look=desktop.GetMethod("PageDocs",any);var whole=desktop.Assembly.GetType("DrewOrbit.ScreenReader")?.GetMethod("Controls",any);
        string Time(MethodInfo? m,nint h){
            if(m==null)return "not in this app";
            var times=new List<string>();
            for(int i=0;i<3;i++){var c=Stopwatch.StartNew();try{m.Invoke(null,[h,CancellationToken.None]);times.Add(c.ElapsedMilliseconds+" ms");}catch(TargetInvocationException e){times.Add(e.InnerException?.GetType().Name??"error");}}
            return string.Join(", ",times);
        }
        Task<bool> Online(nint h)=>(Task<bool>)may.Invoke(null,[h,false,CancellationToken.None])!;
        async Task<bool> Live(nint h)=>!await (Task<bool>)live!.Invoke(null,[h,CancellationToken.None])!;
        port=Serve();
        const string text="<h1>Garden club</h1><p>We meet on Sunday.</p><a href='#x'>Read more</a>",box="<input type='password' value='madeup'>";
        string near=$"http://127.0.0.1:{port}/",far=$"http://localhost:{port}/"; // Two addresses, so the second frame gets a process of its own.
        string Frame(string from,string what)=>$"{text}<iframe width=420 height=220 src='{from}{what}'></iframe>";
        Page[] pages=[
            new("sign-in",true,text+box,starts),
            new("sign-in, box made by a script",true,text+"<div id=d></div><script>setTimeout(()=>d.innerHTML=\"<input type='password' value='madeup'>\",1500)</script>",2),
            new("frame of the same address",true,Frame(near,"box"),3),
            new("frame of another address",true,Frame(far,"box"),3),
            new("frame of another address, 'presentation'",true,Frame(far,"box").Replace("<iframe","<iframe role=presentation title=x"),3),
            new("password showing",true,text+"<label>Password <input type='text' value='madeup'></label>"),
            new("ordinary",false,text,3),
            new("long page",false,text+string.Concat(Enumerable.Range(0,1500).Select(i=>$"<p>Line {i} <a href='#{i}'>more {i}</a></p>"))),
            new("ordinary with a search box",false,text+"<input type='search' aria-label='Search'>"),
            new("ordinary with frames",false,Frame(near,"words")+Frame(far,"words")),
            new("ordinary with an empty place and a counter",false,text+"<iframe width=300 height=250></iframe><iframe width=1 height=1></iframe>"),
        ];
        foreach(var p in pages)bodies[Uri.EscapeDataString(p.Name)]=p.Body;
        bodies["box"]=box;bodies["words"]="<p>Some words.</p>";
        int wrong=0,done=0;
        foreach(var (browser,exe) in Browsers())foreach(var p in pages)foreach(bool reading in live==null?new[]{false}:[false,true])for(int start=0;start<(reading?Math.Min(p.Starts,2):p.Starts);start++){
            bool fox=browser=="Firefox";if(fox && start>1)break;
            string profile=Directory.CreateTempSubdirectory("password-box").FullName;
            nint h=0;uint pid=0;
            try{
                if(fox)File.WriteAllText(Path.Combine(profile,"user.js"),"user_pref(\"browser.aboutwelcome.enabled\",false);user_pref(\"browser.shell.checkDefaultBrowser\",false);user_pref(\"datareporting.policy.dataSubmissionEnabled\",false);user_pref(\"termsofuse.bypassNotification\",true);");
                string options=fox?$"-no-remote -profile \"{profile}\"":$"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --disable-sync --window-size=1100,800";
                var info=new Startup{Size=Marshal.SizeOf<Startup>()}; // The same hidden desktop as this program.
                if(!CreateProcessW(null,new StringBuilder($"\"{exe}\" {options} {near}{Uri.EscapeDataString(p.Name)}"),0,0,false,0,0,null,ref info,out var started))throw new Win32Exception();
                pid=started.Id;CloseHandle(started.Process);CloseHandle(started.Thread);
                // Only its title is looked at. A question about its controls would already wake it.
                for(int i=0;i<150 && h==0;i++){Thread.Sleep(100);h=Find("PWTEST");}
                if(h==0){Say($"NOT RUN {browser}: {p.Name}, no window");wrong++;continue;}
                Thread.Sleep(6000);
                var clock=Stopwatch.StartNew();var said=new List<string>();bool bad=false,allowed=false;
                for(int ask=0;ask<(p.Secret?6:12) && !(allowed && !p.Secret);ask++){
                    long from=clock.ElapsedMilliseconds;
                    bool yes=(reading?Live(h):Online(h)).GetAwaiter().GetResult();
                    said.Add((yes?"may leave":"stays")+" "+from+"-"+clock.ElapsedMilliseconds);
                    allowed|=yes;bad|=p.Secret && yes;
                    Thread.Sleep(300);
                }
                // Firefox and a very long page may stay here for good. That is safe, so it is only told.
                bool told=!p.Secret && !allowed && (fox || p.Name=="long page");
                bad|=!p.Secret && !allowed && !told;done++;if(bad)wrong++;
                Say($"{(bad?"FAIL":told?"NOTE":"ok  ")} {browser} {(reading?"live view":"online AI")}: {p.Name} | {string.Join(", ",said)}");
                if(p.Name is "ordinary" or "long page" && start==0 && !reading)Say($"     one look at the page: {Time(look,h)}; all controls for an answer: {Time(whole,h)}");
            }finally{
                // Firefox goes on in another process. The window is on this hidden desktop, so it is always one of ours.
                if(h!=0){GetWindowThreadProcessId(h,out uint own);if(own!=0)try{Process.GetProcessById((int)own).Kill(true);}catch(Exception e)when(e is ArgumentException or InvalidOperationException or Win32Exception){}}
                if(pid!=0)try{Process.GetProcessById((int)pid).Kill(true);}catch(Exception e)when(e is ArgumentException or InvalidOperationException or Win32Exception){}
                for(int i=0;i<10;i++)try{Directory.Delete(profile,true);break;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){Thread.Sleep(300);}
            }
        }
        if(done==0){Say("NOT RUN: no browser found");return 5;}
        Say($"{done} starts, {wrong} wrong");return wrong==0?0:1;
    }
    static IEnumerable<(string,string)> Browsers(){
        string[] roots=[Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)];
        foreach(var (name,path) in new[]{("Chrome",@"Google\Chrome\Application\chrome.exe"),("Edge",@"Microsoft\Edge\Application\msedge.exe"),("Firefox",@"Mozilla Firefox\firefox.exe")})
            if(roots.Select(r=>Path.Combine(r,path)).FirstOrDefault(File.Exists) is {} exe)yield return (name,exe);
    }
    static nint Find(string title){
        nint found=0;
        EnumWindows((h,_)=>{
            var s=new StringBuilder(300);GetWindowTextW(h,s,300);
            if(IsWindowVisible(h) && s.ToString().StartsWith(title,StringComparison.Ordinal))found=h;
            return found==0;
        },0);
        return found;
    }
    static readonly Dictionary<string,string> bodies=new();
    static int Serve(){
        var ear=new TcpListener(IPAddress.Loopback,0);ear.Start();
        _=Task.Run(async()=>{
            while(true){
                var c=await ear.AcceptTcpClientAsync();
                _=Task.Run(async()=>{
                    try{
                        using var _=c;using var s=c.GetStream();using var r=new StreamReader(s);
                        string path=((await r.ReadLineAsync())??"").Split(' ') is [_,var asked,..]?asked.TrimStart('/'):"";
                        while(await r.ReadLineAsync() is {Length:>0}){}
                        bool known=bodies.TryGetValue(path,out var body);
                        var page=Encoding.UTF8.GetBytes(known?"<!doctype html><meta charset=utf-8><title>PWTEST</title>"+body:"");
                        await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(known?"200 OK":"404 Not Found")}\r\nContent-Type: text/html\r\nContent-Length: {page.Length}\r\nConnection: close\r\n\r\n"));
                        await s.WriteAsync(page);
                    }catch(IOException){}
                });
            }
        });
        return ((IPEndPoint)ear.LocalEndpoint).Port;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup{public int Size;public string? Reserved,Desktop,Title;public int X,Y,W,H,Cols,Rows,Fill,Flags;public short Show,Bytes;public nint Extra,In,Out,Error;}
    [StructLayout(LayoutKind.Sequential)] struct Started{public nint Process,Thread;public uint Id,ThreadId;}
    delegate bool Each(nint h,nint state);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(nint value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateDesktopW(string name,nint device,nint mode,uint flags,uint access,nint security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint h);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint state);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint process);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(nint h,StringBuilder text,int most);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcessW(string? exe,StringBuilder command,nint process,nint thread,bool inherit,uint flags,nint environment,string? folder,ref Startup info,out Started started);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint h,uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(nint h,out int code);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(nint h,uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
}
