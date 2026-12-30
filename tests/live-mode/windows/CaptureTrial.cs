using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Compares two ways of taking live mode's picture side by side: a copy of the screen (BitBlt) and Windows.Graphics.Capture (WGC).
// The moving windows show the time as 16 bars, light for 1 and dark for 0, so every picture tells how old it is.
static partial class LiveTrial
{
    const int Bars=16;
    static int Clock()=>(int)((DateTime.UtcNow-DateTime.UnixEpoch).TotalMilliseconds)&0xffff;
    static int ClockAt(double ms)=>(int)((long)ms&0xffff);
    static double Unix()=>(DateTime.UtcNow-DateTime.UnixEpoch).TotalMilliseconds;
    static bool Bit(int value,int bar)=>(value>>bar&1)==1;

    // ---- The moving windows, each a program of its own
    sealed class PaintForm:Forms.Form{
        internal PaintForm(){SetStyle(Forms.ControlStyles.AllPaintingInWmPaint|Forms.ControlStyles.UserPaint|Forms.ControlStyles.OptimizedDoubleBuffer,true);}
        protected override void OnPaint(Forms.PaintEventArgs e){
            int now=ClockAt(Unix());float w=(float)ClientSize.Width/Bars;
            for(int i=0;i<Bars;i++)e.Graphics.FillRectangle(Bit(now,i)?Brushes.White:Brushes.DarkSlateGray,i*w,0,w+1,ClientSize.Height);
        }
    }
    static void Moving(string kind,Rectangle at){
        using var form=kind=="paint"?new PaintForm():new Forms.Form();
        form.Text="Moving "+kind;form.StartPosition=Forms.FormStartPosition.Manual;form.Bounds=at;
        bool open=true;form.FormClosing+=(_,_)=>open=false;
        form.Shown+=(_,_)=>{
            Out("window "+form.Handle);nint h=form.Handle;
            if(kind=="paint")new Thread(()=>{while(open){try{form.BeginInvoke(()=>{form.Invalidate();form.Update();});}catch(InvalidOperationException){}Thread.Sleep(8);}}){IsBackground=true}.Start();
            else new Thread(()=>Draw3D(h,form.ClientSize,()=>open)){IsBackground=true}.Start();
        };
        new Thread(()=>{while(Console.In.ReadLine() is {} line){form.BeginInvoke(()=>{if(line=="front"){form.Activate();SetForegroundWindow(form.Handle);}Out("done "+line);});}form.BeginInvoke(form.Close);}){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
    // A game's way of drawing: its own swap chain, straight to the graphics card.
    static void Draw3D(nint window,Size size,Func<bool> open){
        ID3D11Device? device=null;string made="";
        foreach(var type in new[]{DriverType.Hardware,DriverType.Warp})
            try{device=D3D11.D3D11CreateDevice(type,DeviceCreationFlags.BgraSupport,FeatureLevel.Level_11_1,FeatureLevel.Level_11_0);made=type.ToString();break;}catch(SharpGen.Runtime.SharpGenException){}
        if(device==null){Out("none");return;}
        using(device){
            using var dxgi=device.QueryInterface<IDXGIDevice>();using var adapter=dxgi.GetAdapter();using var factory=adapter.GetParent<IDXGIFactory2>();
            using var chain=factory.CreateSwapChainForHwnd(device,window,new SwapChainDescription1{Width=(uint)size.Width,Height=(uint)size.Height,Format=Format.B8G8R8A8_UNorm,BufferCount=2,
                BufferUsage=Usage.RenderTargetOutput,SampleDescription=new(1,0),SwapEffect=SwapEffect.FlipDiscard});
            using var context=device.ImmediateContext.QueryInterface<ID3D11DeviceContext1>();
            using var back=chain.GetBuffer<ID3D11Texture2D>(0);using var target=device.CreateRenderTargetView(back);
            Out("drawing "+made+" "+adapter.Description.Description);
            while(open()){
                int now=ClockAt(Unix());float w=(float)size.Width/Bars;
                for(int i=0;i<Bars;i++)
                    context.ClearView(target,Bit(now,i)?new Vortice.Mathematics.Color4(1,1,1,1):new Vortice.Mathematics.Color4(.18f,.31f,.31f,1),
                        new[]{new Vortice.RawRect((int)(i*w),0,(int)((i+1)*w)+1,size.Height)});
                if(chain.Present(1,PresentFlags.None).Failure)return;
            }
        }
    }
    // The way browsers draw. The page reads the same clock.
    static string Page(){
        string file=Path.GetFullPath("moving.html");
        File.WriteAllText(file,"""
            <!doctype html><title>Moving page</title><style>html,body{margin:0;height:100%;overflow:hidden}body{display:flex}div{flex:1;height:100%}</style><body><script>
            const b=[...Array(16)].map(()=>document.body.appendChild(document.createElement('div')));
            const f=()=>{const t=Math.floor(performance.timeOrigin+performance.now())%65536;b.forEach((d,i)=>d.style.background=t>>i&1?'#fff':'#2f4f4f');requestAnimationFrame(f)};f();
            </script>
            """);
        return new Uri(file).AbsoluteUri;
    }

    // ---- Reading a picture
    /// <summary>The time a picture shows, or null when a bar is neither light nor dark. Torn: the top and the bottom show different times.</summary>
    static (int? Value,bool Torn,bool Black) Read(LiveFrame f){
        int? One(double height){
            int value=0,y=(int)(f.Height*height);
            for(int i=0;i<Bars;i++){
                int x=8+(int)((f.Width-16)*(i+.5)/Bars),o=(y*f.Width+x)*4;int g=f.Pixels[o+1],r=f.Pixels[o+2];
                if(g>200 && r>200)value|=1<<i;else if(!(g is >60 and <100 && r is >30 and <65))return null;
            }
            return value;
        }
        int? a=One(.25),b=One(.55),c=One(.9);int middle=((int)(f.Height*.55)*f.Width+f.Width/2+9)*4;
        return (b,a!=null && c!=null && (a!=b || b!=c),(f.Pixels[middle]|f.Pixels[middle+1]|f.Pixels[middle+2])==0);
    }
    static string Spread(List<double> all,string unit=" ms"){
        if(all.Count==0)return "none";
        all.Sort();return $"middle {all[all.Count/2]:0.0}{unit}, 95% within {all[(int)(all.Count*.95)]:0.0}{unit}, longest {all[^1]:0.0}{unit}";
    }
    static double Measure(string name,Desktop.IWindowEyes eyes,int pace,int ms){
        var frame=new LiveFrame();var each=new List<double>();var age=new List<double>();var seen=new HashSet<int>();
        int failed=0,torn=0,black=0,strange=0;var process=Process.GetCurrentProcess();
        process.Refresh();var cpu=process.TotalProcessorTime;var all=Stopwatch.StartNew();
        while(all.ElapsedMilliseconds<ms){
            long t=Stopwatch.GetTimestamp();bool ok=eyes.Look(frame);int now=Clock();
            double took=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            if(!ok){failed++;Thread.Sleep(5);continue;}
            each.Add(took);var (value,split,dark)=Read(frame);
            if(split)torn++;if(dark)black++;
            if(value is {} v){int old=(now-v)&0xffff;if(old<5000){age.Add(old);seen.Add(v);}else strange++;}else strange++;
            int left=(int)(pace-Stopwatch.GetElapsedTime(t).TotalMilliseconds);if(left>0)Thread.Sleep(left);
        }
        process.Refresh();double load=(process.TotalProcessorTime-cpu).TotalMilliseconds/all.ElapsedMilliseconds*100;
        age.Sort();double mid=age.Count==0?-1:age[age.Count/2];
        Log($"MEASURED {name} · {frame.Width} x {frame.Height} · {(pace>0?$"a look every {pace} ms":"as fast as it can")} · {each.Count*1000.0/all.ElapsedMilliseconds:0} looks/s, {seen.Count*1000.0/all.ElapsedMilliseconds:0} new pictures/s · a look: {Spread(each)} · age of what it shows: {Spread(age)} · processor {load:0}% of one core · failed {failed}, torn {torn}, black {black}, unreadable {strange}");
        return each.Count>0 && strange*10<each.Count?mid:-1;
    }
    static bool Forward(nint h,Action say){
        for(int i=0;i<10 && GetForegroundWindow()!=h;i++){SetForegroundWindow(h);say();Thread.Sleep(120);}
        Thread.Sleep(200);return GetForegroundWindow()==h;
    }

    static int CaptureTrial(){
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        Task.Run(()=>{
            SystemParametersInfo(0x2001,0,0,0);
            Log($"SETUP {Environment.OSVersion.VersionString} · displays {string.Join(" ",Forms.Screen.AllScreens.Select(s=>s.Bounds))} · processors {Environment.ProcessorCount}");
            string missing="";try{if(!Windows.Graphics.Capture.GraphicsCaptureSession.IsSupported())missing="Windows says it isn’t supported";}catch(Exception e){missing=$"0x{e.HResult:x8}";}
            if(missing.Length>0){skipped++;Log("NOT TESTED Windows.Graphics.Capture can’t be used by this account on this computer: "+missing);return;}
            void Part(string name,Action work){try{work();}catch(Exception e){Check(false,name,e.ToString().ReplaceLineEndings(" "));}}
            Part("Colors and rules",Rules);
            foreach(string size in new[]{"60 40 560 360","20 20 800 600","0 0 1024 740"})
                foreach(string kind in new[]{"paint","3d"})Part($"{kind} at {size}",()=>{
                    using var w=new Other(["--moving",kind,..size.Split(' ')]);
                    if(kind=="3d"){Until(()=>w.Lines.Any(l=>l.StartsWith("drawing") || l=="none"),4000);Log("NOTE the 3D window: "+(w.Lines.FirstOrDefault(l=>l.StartsWith("drawing"))??"it didn’t draw"));}
                    Check(Forward(w.Window,()=>w.Say("front")),$"The moving {kind} window is in front");
                    Both(kind,w.Window);
                });
            Part("Browser",Browser);
            Part("Open and close",Again);
        }).GetAwaiter().GetResult();
        Log("NOTE no real graphics card here. How fast a card copies a large picture, full-screen games, protected video and high refresh rates can only be measured on a PC with one.");
        Log($"{passed} passed, {failed} failed, {skipped} not tested");Log((failed==0?"PASS":"FAIL")+" capture trial");
        return failed;
    }
    static void Both(string kind,nint window){
        foreach(bool newer in new[]{false,true}){
            string name=kind+(newer?" · WGC":" · BitBlt");
            using Desktop.IWindowEyes eyes=newer?new Desktop.LiveCaptureEyes(window):new Desktop.LiveWindowEyes(window);
            var warm=new LiveFrame();for(int i=0;i<40;i++){eyes.Look(warm);Thread.Sleep(20);}
            double paced=Measure(name,eyes,15,4000);Measure(name,eyes,0,2500);
            Check(paced>=0,$"{name}: its pictures can be read");
            if(eyes is Desktop.LiveCaptureEyes w)Check(w.Given==null && w.Newer>w.Ordinary*5,$"{name}: the newer way was really used",$"{w.Frames} frames from Windows, {w.Newer} looks with it, {w.Ordinary} the other way{(w.Given is {} g?", given up: "+g:"")}");
        }
    }
    static void Rules(){
        using var behind=new Other("--window","Behind","40","30","760","560","Cyan","plain");
        using var main=new Other("--window","Live trial","90","70","560","360","White","main");
        var frame=new LiveFrame();Check(Front(main),"The test window is in front");
        var plain=new LiveFrame();using var old=new Desktop.LiveWindowEyes(main.Window);old.Look(plain);
        using var eyes=new Desktop.LiveCaptureEyes(main.Window);
        for(int i=0;i<40 && eyes.Newer==0 && eyes.Given==null;i++){eyes.Look(frame);Thread.Sleep(25);}
        Check(eyes.Newer>0,"The newer way gives a picture of a window that doesn’t move",eyes.Given??$"after {eyes.Ordinary} looks the other way");
        bool Newer(){long n=eyes.Newer;return eyes.Look(frame) && eyes.Newer>n;}
        void Colors(string when){
            var places=main.Places();bool used=Newer();
            foreach(var (n,c) in new[]{("Red",0xff0000u),("Lime",0x00ff00u),("Blue",0x0000ffu)}){double s=Share(frame,Middle(places[n]),c);Check(used && s==1,$"{when}: the {n} area has the right color in the right place",$"{s:P1}, newer way {used}");}
        }
        Colors("WGC");
        // How far the border of Windows reaches into a copy of the screen.
        var with=new LiveFrame();old.Look(with);int edge=0,inside=0;
        if(with.Width==plain.Width && with.Height==plain.Height)for(int y=0;y<with.Height;y++)for(int x=0;x<with.Width;x++){
            int o=(y*with.Width+x)*4;if(BitConverter.ToInt32(with.Pixels,o)==BitConverter.ToInt32(plain.Pixels,o))continue;
            if(x<8 || y<8 || x>=with.Width-8 || y>=with.Height-8)edge++;else inside++;
        }
        Log($"NOTE while WGC runs, a copy of the screen differs in {edge} points within 8 of the edge and in {inside} further inside. That is the border of Windows");
        var blue=main.Places()["Blue"];
        using(var cover=new Other("--window","Cover",(blue.X+30).ToString(),(blue.Y-60).ToString(),"300","260","Magenta","quiet")){
            Thread.Sleep(300);bool used=Newer();int seen=0;for(int i=0;i<frame.Width*frame.Height;i++)if((BitConverter.ToUInt32(frame.Pixels,i*4)&0xffffff)==0xff00ff)seen++;
            Check(used && seen==0,"A window on top is not in the picture",$"{seen} of its points");
            Check(Share(frame,Middle(blue),0x0000ff)==1,"What lies under it can still be seen");
            Check(!eyes.Reaches(new(blue.X+80,blue.Y+40)),"A click there is refused all the same");
        }
        Check(Front(behind) && !eyes.Look(frame),"No picture while another window is in front");
        Check(Front(main) && eyes.Look(frame),"A picture again when it is back in front");
        foreach(string size in new[]{"60 40 700 420","90 70 560 360"}){main.Say("size "+size);Thread.Sleep(400);eyes.Look(frame);Thread.Sleep(100);Colors("After a new size "+size[^7..]);}
        for(long end=Environment.TickCount64+6000;Environment.TickCount64<end;Thread.Sleep(15))eyes.Look(frame);
        Check(eyes.Given==null,"Six seconds without any change don’t make it give up",eyes.Given??"");
        Colors("After six quiet seconds");
    }
    static void Browser(){
        string? edge=new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
        if(edge==null){Skip("Browser","Edge isn’t here");return;}
        var before=Process.GetProcessesByName("msedge").Select(p=>p.Id).ToHashSet();
        var start=new ProcessStartInfo(edge){UseShellExecute=false};
        foreach(string a in new[]{"--user-data-dir="+Path.GetFullPath("edge"),"--no-first-run","--no-default-browser-check","--disable-sync","--app="+Page(),"--window-position=0,0","--window-size=1000,720"})start.ArgumentList.Add(a);
        using var p=Process.Start(start)!;
        try{
            nint h=0;Until(()=>{foreach(var q in Process.GetProcessesByName("msedge"))if(!before.Contains(q.Id) && q.MainWindowTitle.Contains("Moving page"))h=q.MainWindowHandle;return h!=0;},25000);
            if(h==0){Skip("Browser","its window didn’t open");return;}
            Thread.Sleep(1500);
            if(!Forward(h,()=>{})){Skip("Browser","its window didn’t come to the front");return;}
            Both("browser",h);
        }finally{foreach(var q in Process.GetProcessesByName("msedge"))if(!before.Contains(q.Id))try{q.Kill();}catch(Exception){}}
    }
    static void Again(){
        using var main=new Other("--window","Live trial","90","70","560","360","White","main");Front(main);
        var process=Process.GetCurrentProcess();var frame=new LiveFrame();
        void Round(){using var eyes=new Desktop.LiveCaptureEyes(main.Window);for(int i=0;i<8;i++){eyes.Look(frame);Thread.Sleep(15);}}
        for(int i=0;i<5;i++)Round();
        GC.Collect();GC.WaitForPendingFinalizers();process.Refresh();int handles=process.HandleCount;long memory=process.PrivateMemorySize64;
        for(int i=0;i<25;i++)Round();
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();process.Refresh();
        Check(process.HandleCount-handles<60,"Opening and closing it 25 times leaves nothing behind",$"{process.HandleCount-handles:+0;-0;0} handles, {(process.PrivateMemorySize64-memory)/1048576:+0;-0;0} MB");
        var closing=new Desktop.LiveCaptureEyes(main.Window);for(int i=0;i<20;i++){closing.Look(frame);Thread.Sleep(15);}
        main.Dispose();Thread.Sleep(500);bool look=closing.Look(frame);closing.Dispose();
        Check(!look,"A window that was closed gives no picture");
    }
}
