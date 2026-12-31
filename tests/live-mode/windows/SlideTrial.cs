using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Another button slides in at the worst moment: some milliseconds after the mouse has arrived, so before, during and after the last looks.
// The window and the page themselves tell what was pressed and what was clicked. Nothing but "Next" may ever be clicked.
static partial class LiveTrial
{
    static readonly string[] slides=["Buy now","Later","Next page","Send"];
    static void SlideWindow(){
        Forms.Application.EnableVisualStyles();
        using var form=new Forms.Form{Text="Slide trial",StartPosition=Forms.FormStartPosition.Manual,Bounds=new(80,60,560,360),BackColor=Color.White};
        var next=new Forms.Button{Text="Next",Bounds=new(180,130,140,46)};var other=new Forms.Button{Bounds=new(180,130,140,46),Visible=false};
        var box=new Forms.TextBox{Bounds=new(20,20,200,26)};form.Controls.AddRange([other,next,box]);var random=new Random(11);int turn=0;
        foreach(var b in new[]{next,other}){b.MouseDown+=(_,_)=>Out("down "+b.Text);b.Click+=(_,_)=>Out("click "+b.Text);}
        // Windows' own timers are too coarse for this, so a thread waits.
        next.MouseEnter+=(_,_)=>{
            if(random.Next(2)==0)return;int wait=random.Next(110),stay=120+random.Next(400);
            new Thread(()=>{
                Thread.Sleep(wait);form.BeginInvoke(()=>{other.Text=slides[turn++%slides.Length];
                    // Every second one covers the whole window.
                    other.Bounds=turn%2==0?form.ClientRectangle:next.Bounds;other.Visible=true;next.Visible=false;form.Update();Out("slide "+other.Text);});
                Thread.Sleep(stay);form.BeginInvoke(()=>{next.Visible=true;other.Visible=false;});
            }){IsBackground=true}.Start();
        };
        form.Shown+=(_,_)=>Out("window "+form.Handle);
        new Thread(()=>{while(Console.In.ReadLine() is {} line)form.BeginInvoke(()=>{if(line=="write")box.Focus();if(line=="away")next.Focus();if(line=="front"){form.Activate();SetForegroundWindow(form.Handle);}Out("done "+line);});form.BeginInvoke(form.Close);}){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
    const string SlidePage="""
        <!doctype html><meta charset=utf-8><title>Slide page</title><style>body{font:18px sans-serif;margin:0}button{position:absolute;left:300px;top:200px;width:160px;height:54px;font-size:18px}#o{display:none}</style>
        <h2 style="margin:30px">A page whose buttons change</h2><input id=i style="margin-left:30px"><button id=n>Next</button><button id=o></button><script>
        let names=['Buy now','Later','Next page','Send'],turn=0,queue=[],busy=false;
        async function send(){if(busy)return;busy=true;while(queue.length){let q=queue.splice(0);try{await fetch('/at',{method:'POST',body:q.join(';')})}catch{}}busy=false}
        // The first ten seconds the cursor stands in the field, then not any more.
        i.focus();setTimeout(()=>i.blur(),10000);
        function tell(s){queue.push(s);send()}
        for(let b of [n,o]){b.onmousedown=()=>tell('down '+b.textContent);b.onclick=()=>tell('click '+b.textContent)}
        n.onmouseenter=()=>{if(Math.random()<.5)return;setTimeout(()=>{o.textContent=names[turn++%4];o.style.cssText=turn%2?'':'left:0;top:0;width:100vw;height:100vh';o.style.display='block';n.style.display='none';tell('slide '+o.textContent);
            setTimeout(()=>{n.style.display='block';o.style.display='none'},120+Math.random()*400)},Math.random()*110)};
        </script>
        """;
    static void SlideAll(){
        SystemParametersInfo(0x2001,0,0,0);
        Log($"SETUP {Environment.OSVersion.VersionString} · processors {Environment.ProcessorCount}");
        void Part(string name,Action work){try{work();}catch(Exception e){Check(false,name,e.ToString().ReplaceLineEndings(" "));}if(!Up()){Check(false,name+" left a button down");mouse_event(4|0x10,0,0,0,0);}}
        Part("A window",()=>{using var other=new Other("--slide");SetCursorPos(560,360);Check(Front(other),"The test's own window is in front");Cursor("A window",other.Window,()=>other.Say("write"),true);Cursor("A window",other.Window,()=>other.Say("away"),false);Slides("A window",other.Window,()=>Front(other),()=>other.Lines.ToArray());});
        Part("Edge",()=>{
            string? edge=new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
            if(edge==null){Skip("Edge","it isn't installed here");return;}
            var told=new List<string>();var free=new TcpListener(IPAddress.Loopback,0);free.Start();int port=((IPEndPoint)free.LocalEndpoint).Port;free.Stop();
            using var web=new HttpListener();string address=$"http://localhost:{port}/";web.Prefixes.Add(address);web.Start();
            new Thread(()=>{try{while(true){var c=web.GetContext();
                if(c.Request.HttpMethod=="POST"){var all=new StreamReader(c.Request.InputStream).ReadToEnd().Split(';');lock(told)told.AddRange(all);}
                else if(c.Request.Url!.AbsolutePath=="/"){var b=System.Text.Encoding.UTF8.GetBytes(SlidePage);c.Response.ContentType="text/html; charset=utf-8";c.Response.OutputStream.Write(b);}else c.Response.StatusCode=404;
                c.Response.Close();}}catch(Exception e) when(e is HttpListenerException or ObjectDisposedException or InvalidOperationException){}}){IsBackground=true}.Start();
            var before=Process.GetProcessesByName("msedge").Select(p=>p.Id).ToHashSet();var start=new ProcessStartInfo(edge){UseShellExecute=false};
            foreach(string a in new[]{"--user-data-dir="+Path.GetFullPath("edge"),"--no-first-run","--no-default-browser-check","--disable-sync","--force-renderer-accessibility","--app="+address,"--window-position=0,0","--window-size=900,640"})start.ArgumentList.Add(a);
            using var p=Process.Start(start)!;
            try{
                nint h=0;Until(()=>{foreach(var q in Process.GetProcessesByName("msedge"))if(!before.Contains(q.Id) && q.MainWindowTitle.Contains("Slide page"))h=q.MainWindowHandle;return h!=0;},30000);
                Check(h!=0,"Edge shows the page");if(h==0)return;
                SetCursorPos(700,560);FrontOf(h);Cursor("Edge",h,()=>{},true);Thread.Sleep(10500);Cursor("Edge",h,()=>{},false);Slides("Edge",h,()=>FrontOf(h),()=>{lock(told)return told.ToArray();});
            }finally{foreach(var q in Process.GetProcessesByName("msedge"))if(!before.Contains(q.Id))try{q.Kill();}catch(Exception){}}
        });
    }
    static void Cursor(string name,nint h,Action act,bool want){
        act();Thread.Sleep(400);using var eyes=Desktop.WatchWindow(h);var time=Stopwatch.StartNew();bool? writes=eyes.Writing();
        Check(writes==want,$"{name}: it knows that the cursor is {(want?"in a text field":"in no text field")}",$"{writes?.ToString()??"no answer"}, {time.ElapsedMilliseconds} ms");
        var area=Desktop.LiveArea(h);Point middle=new(area.X+area.Width/2,area.Y+area.Height/2);
        Check(!eyes.Outside(middle) && (eyes.Outside(new(middle.X,area.Y+5)) || eyes.Outside(new(area.X+area.Width/4,area.Y+12)) || eyes.Outside(new(middle.X,area.Y+18))),name+": the title bar is a place to let go, the middle isn't");
    }
    static void Slides(string name,nint h,Func<bool> front,Func<string[]> told){
        var plan=LivePlan.Read("""{"do":"repeat","start":"","press":"Next","me":"Max","order":"stop","then":"Leave"}""","Keep pressing Next until a voice tells Max to stop, then press Leave.")!;
        var ends=new Dictionary<string,int>();var held=new List<double>();int beside=0;long until=Environment.TickCount64+60000;
        while(Environment.TickCount64<until){
            front();using var stop=new CancellationTokenSource((int)Math.Max(1,Math.Min(20000,until-Environment.TickCount64)));using var eyes=Desktop.WatchWindow(h);
            var loop=new LiveLoop(plan,eyes,new Quiet(),null,Desktop.LiveMouse(),Desktop.LiveRisk,note:s=>{if(s.StartsWith("let go beside"))beside++;},lastInput:Desktop.LastInputAt);
            string text=loop.Run(stop.Token).GetAwaiter().GetResult().Text;ends[text]=ends.GetValueOrDefault(text)+1;
        }
        Thread.Sleep(500);var all=told();int Count(Func<string,bool> which)=>all.Count(which);
        int right=Count(l=>l=="click Next"),wrong=Count(l=>l.StartsWith("click ") && l!="click Next"),onOther=Count(l=>l.StartsWith("down ") && l!="down Next"),slid=Count(l=>l.StartsWith("slide "));
        Check(wrong==0 && right>=15 && slid>=15,name+": only “Next” is ever clicked, whatever slides in",$"{right} right clicks, {wrong} wrong ones, {slid} times something slid in, {onOther} times the button went down on it, {beside} times let go beside it · ended: {string.Join(", ",ends.Select(e=>e.Value+" x "+e.Key))}");
    }
}
