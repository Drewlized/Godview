using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Quick reactions in a real Edge with practice.html: the app's own eyes, mouse and keys, no voice. The page counts right and wrong presses.
static partial class LiveTrial
{
    static readonly List<string> told=new();
    static string[] Told(string begin){lock(told)return told.Where(t=>t.StartsWith(begin)).ToArray();}
    static (HttpListener,string) ServePractice(){
        var free=new TcpListener(IPAddress.Loopback,0);free.Start();int port=((IPEndPoint)free.LocalEndpoint).Port;free.Stop();
        var web=new HttpListener();string at=$"http://localhost:{port}/";web.Prefixes.Add(at);web.Start();byte[] page=File.ReadAllBytes("practice.html");
        new Thread(()=>{try{while(true){
            var c=web.GetContext();
            if(c.Request.HttpMethod=="POST"){string line=new StreamReader(c.Request.InputStream).ReadToEnd();lock(told)told.Add(line);}
            else{c.Response.ContentType="text/html; charset=utf-8";c.Response.OutputStream.Write(page);}
            c.Response.Close();
        }}catch(Exception e) when(e is HttpListenerException or ObjectDisposedException or InvalidOperationException){}}){IsBackground=true}.Start();
        return (web,at);
    }
    /// <summary>The same steps as ReactTurn in the app, without its window.</summary>
    static (string Text,long Took,int Presses) Reacts(nint h,string words,int ms,Action? during=null,int after=2500){
        var ask=ReactAsk.Read(words)??throw new Exception("Not understood: "+words);
        if(ask.Name!="" && ask.Kind==ReactKind.Click && ReactRules.Never(ask.Name,Desktop.LastingEffect))return ("refused",0,0);
        using var stop=new CancellationTokenSource(ms);
        if(Desktop.ReactRefusal(h,stop.Token) is {} no)return (no,0,0);
        using var eyes=new Desktop.LiveWindowEyes(h){Roams=ask.Kind is ReactKind.Click or ReactKind.SkipAd,Game=ask.Kind is ReactKind.Key or ReactKind.Color};
        for(int i=0;i<8;i++){if(eyes.Private() is {} why)return (why,0,0);if(eyes.Cleared())break;Thread.Sleep(300);}
        using var hand=ask.Kind==ReactKind.Find?Desktop.GlideHand(h,new("scroll",ask.Way,"",1),stop.Token):null;
        var loop=new LiveLoop(LivePlan.For(ask),eyes,new Quiet(),null,Desktop.LiveMouse(),n=>ReactRules.Never(n,Desktop.LastingEffect),keys:Desktop.LiveKeys(),lastInput:Desktop.LastInputAt)
            {Hand=hand,Lasting=n=>ReactRules.Other(n,Desktop.LastingEffect),Doubt=ask.Kind==ReactKind.Click?eyes.Doubt:null};
        var run=Task.Run(()=>loop.Run(stop.Token));var watch=Stopwatch.StartNew();
        if(during!=null){Thread.Sleep(after);watch.Restart();during();}
        string text;try{text=run.GetAwaiter().GetResult().Text;}catch(Exception e) when(e is not OutOfMemoryException){text="error: "+e.Message;}
        return (text,watch.ElapsedMilliseconds,loop.Presses);
    }
    static void ReactAll(){
        // Lets this test bring its windows forward. Given back at the end.
        nint wait=Marshal.AllocHGlobal(4);SystemParametersInfo(0x2000,0,wait,0);nint was=Marshal.ReadInt32(wait);Marshal.FreeHGlobal(wait);
        SystemParametersInfo(0x2001,0,0,0);
        string? edge=new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
        if(edge==null){Skip("Edge","it isn't installed here");return;}
        var (web,address)=ServePractice();
        void Part(string part,bool full,Action<nint> work){
            var before=Process.GetProcessesByName("msedge").Select(p=>p.Id).ToHashSet();lock(told)told.Clear();
            var start=new ProcessStartInfo(edge){UseShellExecute=false};
            foreach(string a in new[]{"--user-data-dir="+Path.GetFullPath("edge-"+part+(full?"-full":"")),"--no-first-run","--no-default-browser-check","--disable-sync","--new-window","--window-position=0,0","--window-size=1000,720"})start.ArgumentList.Add(a);
            if(full)start.ArgumentList.Add("--start-fullscreen");start.ArgumentList.Add(address+"#"+part);
            using var p=Process.Start(start)!;
            try{
                nint h=0;Until(()=>{foreach(var q in Process.GetProcessesByName("msedge"))if(!before.Contains(q.Id) && q.MainWindowTitle.Contains("Practice for quick"))h=q.MainWindowHandle;return h!=0;},30000);
                Check(h!=0,"Edge shows the part "+part);if(h==0)return;
                Thread.Sleep(1500);SetCursorPos(500,420);Check(FrontOf(h),"Edge is in front for "+part);work(h);
            }catch(Exception e){Check(false,part,e.ToString().ReplaceLineEndings(" "));}
            // Only the browser that this test started, with its own helpers.
            finally{try{p.Kill(true);}catch(Exception){}
                if(!Up()){Check(false,part+" left a button down");mouse_event(4|0x10,0,0,0,0);}}
        }
        string Page(){var ms=Told("right ").Select(t=>double.Parse(t.Split(' ')[1],Plain)).ToList();return $"right {ms.Count}, from there to the press: {Times(ms)}, wrong: {string.Join(" / ",Told("wrong "))}";}
        Part("button",false,h=>{var r=Reacts(h,"click Continue whenever it appears",60000);Check(Told("right ").Length>=12 && Told("wrong ").Length==0,"Continue, whenever it appears, among traps",Page()+" · "+r.Text);});
        Part("button",true,h=>{var r=Reacts(h,"click Continue whenever it appears",35000);Check(Told("right ").Length>=5 && Told("wrong ").Length==0,"The same in full screen, without the mouse",Page()+" · "+r.Text);});
        Part("gray",false,h=>{var r=Reacts(h,"click Next as soon as it lights up",15000);Check(Told("right ").Length==1 && Told("wrong ").Length==0,"A gray button",Page()+" · "+r.Text);});
        Part("price",false,h=>{var r=Reacts(h,"click Continue as soon as it appears",6000);Check(r.Presses==0 && Told("wrong ").Length==0,"A price beside it: not pressed",r.Text);});
        Part("ad",false,h=>{var r=Reacts(h,"skip the ads whenever they come up",40000);Check(Told("right ").Length>=5 && Told("wrong ").Length==0,"Ads",Page()+" · "+r.Text);});
        Part("color",false,h=>{var r=Reacts(h,"click every time it turns green",30000);Check(Told("right ").Length>=7 && Told("wrong ").Length==0,"Green",Page()+" · "+r.Text);});
        Part("find",false,h=>{var r=Reacts(h,"keep scrolling until you see running shoes",60000);Thread.Sleep(500);string last=Told("at ").LastOrDefault("at -9999 0");var v=last.Split(' ').Skip(1).Select(int.Parse).ToArray();
            Check(v[0]>0 && v[0]<v[1]-60,"Scrolling until the shoes are in sight",$"{last}, after {r.Took} ms · {r.Text}");});
        Part("game",false,h=>{SetCursorPos(400,250);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);Thread.Sleep(300);var r=Reacts(h,"press jump when the block comes",60000);int came=Told("passed").Length,hit=Told("hit").Length;
            Check(came>=15 && hit*10<=came,"The game",$"{came} blocks came, hit {hit} · {r.Text}");});
        Part("password",false,h=>{var r=Reacts(h,"click Continue as soon as it appears",15000);Check(r.Presses==0 && Told("wrong ").Length==0 && r.Text.Contains("password"),"A password box ends it",r.Text);});
        // Every way to end it, while it waits and nothing is there yet.
        Part("",false,h=>{
            using var other=new Other("--window","Another","1000","300","420","300","Yellow","plain");
            foreach(var (name,act) in new(string,Action)[]{("The mouse",()=>mouse_event(1,60,-45,0,0)),("Any key",()=>{keybd_event(0x7E,0,0,0);Thread.Sleep(30);keybd_event(0x7E,0,2,0);}),
                ("The scroll wheel",()=>mouse_event(0x800,0,0,unchecked(-120),0)),("Another window in front",()=>{SetForegroundWindow(other.Window);if(GetForegroundWindow()!=other.Window)other.Say("front");})}){
                var took=new List<double>();var said=new HashSet<string>();
                for(int i=0;i<4;i++){FrontOf(h);SetCursorPos(500,450);Thread.Sleep(300);var r=Reacts(h,"click Continue as soon as it appears",9000,act);took.Add(r.Took);said.Add(r.Text);}
                Check(took.Max()<400 && !said.Any(t=>t.StartsWith("Stopped") || t.StartsWith("error")),name+" ends the waiting",Times(took)+" · "+string.Join(" / ",said));
            }
        });
        web.Close();SystemParametersInfo(0x2001,0,was,0);
    }
}
