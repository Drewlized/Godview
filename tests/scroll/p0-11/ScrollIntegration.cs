using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DrewOrbit;

// Calls the actual production scroll path; the browser publishes synthetic
// pixel offsets independently of UIA. No real profiles, external sites or input hooks.
internal static class ScrollIntegration
{
    sealed record Sample(string Page, int Y, int A, int B);
    static volatile Sample? latest;
    static volatile bool navigate;
    static int received;
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);

    static void Require(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static Sample Await(Func<Sample,bool> predicate,string reason,int ms=6000){
        Require(SpinWait.SpinUntil(()=>latest is {} s && predicate(s),ms),reason);
        return latest!;
    }

    static async Task Serve(HttpListener server,string fixture){
        const string telemetry = """
<script>
let sending=false;
async function report(){
 if(sending)return;sending=true;
 try{
  let q=new URLSearchParams({page:new URLSearchParams(location.search).get('page')||'A',
   y:Math.round(scrollY),a:Math.round(document.getElementById('a')?.scrollTop??0),
   b:Math.round(document.getElementById('b')?.scrollTop??0)});
  if(await (await fetch('/state?'+q,{cache:'no-store'})).text()==='navigate'){
   let next=new URL(location.href);next.searchParams.set('page','B');location.assign(next.href);
  }
 }finally{sending=false;}
}
setInterval(report,40);report();
</script>
""";
        while(server.IsListening){
            HttpListenerContext c;
            try{c=await server.GetContextAsync();}catch(HttpListenerException) when(!server.IsListening){return;}
            string path=c.Request.Url!.AbsolutePath;
            string reply;
            if(path=="/state"){
                var q=c.Request.QueryString;
                latest=new Sample(q["page"]??"",int.Parse(q["y"]!),int.Parse(q["a"]!),int.Parse(q["b"]!));
                Interlocked.Increment(ref received);
                reply=navigate && latest.Page=="A"?"navigate":"ok";
                c.Response.ContentType="text/plain";
            }else{
                reply=fixture+telemetry;
                c.Response.ContentType="text/html; charset=utf-8";
            }
            var bytes=Encoding.UTF8.GetBytes(reply);
            c.Response.Headers["Cache-Control"]="no-store";
            c.Response.ContentLength64=bytes.Length;
            try{await c.Response.OutputStream.WriteAsync(bytes);}catch(HttpListenerException){}
            finally{c.Response.Close();}
        }
    }

    [STAThread]
    public static int Main(string[] args){
        if(args.Length!=3)throw new ArgumentException("Chrome, temporary user, fixture file required");
        string password=Console.ReadLine()??throw new Exception("Missing temporary account input");
        using var port=new TcpListener(IPAddress.Loopback,0);port.Start();
        string root="http://127.0.0.1:"+((IPEndPoint)port.LocalEndpoint).Port+"/";port.Stop();
        using var server=new HttpListener();server.Prefixes.Add(root);server.Start();
        var serving=Serve(server,File.ReadAllText(args[2]));
        var area=Screen.PrimaryScreen!.WorkingArea;
        Require(area.Width>=700 && area.Height>=500,"Display too small for scroll fixture");
        string profile=Path.Combine(@"C:\Users",args[1],"AppData","Local",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo(args[0]){UseShellExecute=false,UserName=args[1],
            Domain=Environment.MachineName,PasswordInClearText=password,LoadUserProfile=true,
            WorkingDirectory=Path.GetDirectoryName(args[0])!};
        foreach(var a in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check",
            "--disable-background-networking","--force-renderer-accessibility","--disable-features=Translate",
            "--window-position="+(area.X+10)+","+(area.Y+10),"--window-size=740,530",root+"?layout=page"})
            start.ArgumentList.Add(a);
        using var chrome=Process.Start(start)??throw new Exception("Chrome startup failed");
        try{
            Require(SpinWait.SpinUntil(()=>{
                chrome.Refresh();return chrome.HasExited || chrome.MainWindowTitle.Contains("Godview P0-11");
            },30000)&&!chrome.HasExited,"Fixture Chrome unavailable");
            nint h=chrome.MainWindowHandle;
            Require(h!=0&&SetWindowPos(h,0,area.X+10,area.Y+10,area.Width-20,area.Height-20,0x0014),"Cannot place fixture");
            Await(s=>s.Page=="A"&&s.Y==0,"Initial page telemetry unavailable");
            Thread.Sleep(800);
            Console.WriteLine($"Chrome={chrome.MainModule?.FileVersionInfo.FileVersion} display={area}");
            string Run(string phrase,Action? before=null,CancellationToken token=default){
                string parsed=Desktop.ScrollRequest(phrase)??throw new Exception("Parser rejected: "+phrase);
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(15000);
                var clock=Stopwatch.StartNew();
                string result=Desktop.NavigateScroll(h,parsed,timeout.Token,before);
                Console.WriteLine($"SCROLL phrase={phrase} parsed={parsed} reply={result} ms={clock.ElapsedMilliseconds}");
                return result;
            }
            Require(GetCursorPos(out var pointer),"Cannot sample physical pointer");
            Require(Run("scroll down")=="Scrolled down.","Down not verified");
            var down=Await(s=>s.Y>0,"No real downward movement");
            Require(Run("keep scrolling")=="Scrolled down.","Continuation not verified");
            var repeat=Await(s=>s.Y>down.Y,"No real continuation movement");
            Require(Run("scroll up")=="Scrolled up.","Up not verified");
            var up=Await(s=>s.Y<repeat.Y,"No real upward movement");
            Require(GetCursorPos(out var end)&&pointer==end,"Physical cursor moved");
            Console.WriteLine($"PASS production page down={down.Y} repeat={repeat.Y} up={up.Y} cursor_unchanged=True");

            using(var stop=new CancellationTokenSource()){
                int calls=0;bool cancelled=false;
                try{Run("scroll down",()=>{if(++calls==3)stop.Cancel();},stop.Token);}
                catch(OperationCanceledException) when(stop.IsCancellationRequested){cancelled=true;}
                Require(cancelled&&calls>=3,"Cancellation did not reach final dispatch guard");
                Thread.Sleep(700);
                Require(latest?.Y==up.Y,"Cancelled scroll moved the document");
                Console.WriteLine("PASS cancellation at final dispatch guard; offset unchanged");
            }
            bool rejected=false;
            try{Run("keep scrolling");}catch(InvalidOperationException e){rejected=e.Message.Contains("context changed");}
            Require(rejected,"Cancelled request left stale continuation");
            Console.WriteLine("PASS cancelled request invalidates continuation");

            int guards=0;bool changed=false;rejected=false;
            try{Run("scroll down",()=>{
                if(++guards!=3)return;
                navigate=true;
                Await(s=>s.Page=="B"&&s.Y==0,"Mutation did not reach new page");
                Thread.Sleep(450);
                changed=true;
            });}catch(InvalidOperationException e){
                Console.WriteLine("Mutation refusal: "+e.Message);
                rejected=e.Message.Contains("changed")||e.Message.Contains("verify")||e.Message.Contains("no longer visible");
            }
            Thread.Sleep(700);
            Require(changed&&rejected&&latest is {Page:"B",Y:0},"Changed page was not safely refused");
            Console.WriteLine("PASS page navigation at final dispatch guard; new document unchanged");
            Require(Volatile.Read(ref received)>10 && !serving.IsFaulted,"Telemetry server failed");
            return 0;
        }finally{
            if(!chrome.HasExited)chrome.Kill(true);
            if(!chrome.WaitForExit(10000))throw new Exception("Fixture Chrome did not exit");
            try{if(Directory.Exists(profile))Directory.Delete(profile,true);}
            catch(IOException){Console.WriteLine("Temporary profile cleanup deferred to disposable session");}
            catch(UnauthorizedAccessException){Console.WriteLine("Temporary profile cleanup deferred to disposable session");}
            server.Stop();
        }
    }
}
