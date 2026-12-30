using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace DrewOrbit;

/// <summary>Plays an opening over all displays, on its own thread, while Godview goes on loading. It never waits for
/// Godview and Godview never waits for it. Nothing of it is left afterwards.</summary>
internal sealed class OpeningStage
{
    /// <summary>The circle of the small bar on the screen, in physical pixels.</summary>
    internal sealed record Circle(double X,double Y,double Radius);

    volatile bool leave,stop;
    volatile Circle? bar;
    int arrived;
    readonly Action? showBar;
    readonly TaskCompletionSource over=new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly Opening opening;readonly bool sound,software;readonly string? cache;

    /// <summary>Completes when everything is gone, also after a problem.</summary>
    internal Task Over=>over.Task;
    /// <summary>What it is doing or why it ended. For the log and the check.</summary>
    internal string Note{get;private set;}="";
    /// <summary>Where to land. Until it is known, the usual place at the top of the main display.</summary>
    internal Circle? Bar{set=>bar=value;}
    /// <summary>As if it was clicked: straight to the end.</summary>
    internal void Finish()=>leave=true;
    /// <summary>Gone with the next picture.</summary>
    internal void End()=>stop=true;

    /// <param name="showBar">Called once, on another thread, when the small bar should appear. Also after a problem.</param>
    /// <param name="software">Without a graphics card. For the check only.</param>
    OpeningStage(Opening opening,bool sound,string? cache,Action? showBar,bool software){this.software=software;this.opening=opening;this.sound=sound;this.cache=cache;this.showBar=showBar;}
    internal static OpeningStage Begin(Opening opening,bool sound,string? cache,Action? showBar,bool software=false){
        var stage=new OpeningStage(opening,sound,cache,showBar,software);
        var thread=new Thread(stage.Run){IsBackground=true,Name="Opening",Priority=ThreadPriority.AboveNormal};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        return stage;
    }
    void Arrive(){if(Interlocked.Exchange(ref arrived,1)==0)try{showBar?.Invoke();}catch(Exception e) when(e is InvalidOperationException or TaskCanceledException){}}

    // --- When not to play
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint action,uint value,out int result,uint how);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern nint GetDesktopWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(nint h,[Out] char[] text,int size);
    /// <summary>Null when an opening may play. Otherwise the reason it stays away.</summary>
    internal static string? Hindered(bool lessMotion){
        if(lessMotion)return "less motion";
        if(GraphicsGuard.Paused)return "graphics card resting";
        if(GetSystemMetrics(0x1000)!=0)return "remote desktop";
        // 1: locked or a screen saver. 2: something fills the screen. 3: a game. 4: a presentation.
        if(SHQueryUserNotificationState(out int state)==0 && state is 1 or 2 or 3 or 4)return "full screen "+state;
        return Filled()?"full screen":null;
    }
    internal static bool WindowsMotion=>!SystemParametersInfoW(0x1042,0,out int on,0) || on!=0;
    static bool Filled(){
        nint h=GetForegroundWindow();
        if(h==0 || h==GetDesktopWindow() || !GetWindowRect(h,out var r))return false;
        var name=new char[64];int n=GetClassNameW(h,name,64);
        if(new string(name,0,n) is "Progman" or "WorkerW" or "Shell_TrayWnd" or ClassName)return false;
        return Displays().Any(d=>r.L<=d.At.X && r.T<=d.At.Y && r.R>=d.At.X+d.At.W && r.B>=d.At.Y+d.At.H && !Zoomed(h));
    }
    // A maximized window with a title can cover a display that has no taskbar.
    static bool Zoomed(nint h)=>(GetWindowLongW(h,-16)&0x01C00000)==0x01C00000;

    // --- Displays
    delegate bool MonitorCall(nint monitor,nint dc,nint box,nint data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc,nint clip,MonitorCall call,nint data);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(nint monitor,ref MonitorInfo info);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint monitor,int kind,out uint x,out uint y);
    [StructLayout(LayoutKind.Sequential)] struct Box4{public int L,T,R,B;}
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo{public int Size;public Box4 All,Work;public uint Flags;}
    internal static (OpeningPath.Display At,Rectangle Work,bool Main)[] Displays(){
        var all=new List<(OpeningPath.Display,Rectangle,bool)>();
        MonitorCall call=(m,_,_,_)=>{
            var i=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
            if(GetMonitorInfoW(m,ref i) && i.All.R>i.All.L && i.All.B>i.All.T)
                all.Add((new(i.All.L,i.All.T,i.All.R-i.All.L,i.All.B-i.All.T,GetDpiForMonitor(m,0,out uint dpi,out _)==0?dpi/96d:1),Rectangle.FromLTRB(i.Work.L,i.Work.T,i.Work.R,i.Work.B),(i.Flags&1)!=0));
            return true;
        };
        EnumDisplayMonitors(0,0,call,0);GC.KeepAlive(call);
        return [..all];
    }

    // --- Windows
    const string ClassName="GodviewOpening";
    delegate nint WindowCall(nint h,uint message,nint w,nint l);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct WindowClass{
        public int Size;public uint Style;public nint Call;public int More,MoreWindow;public nint Module,Icon,Cursor,Back;public string? Menu;public string Name;public nint Small;
    }
    [StructLayout(LayoutKind.Sequential)] struct Note1{public nint H;public uint Message;public nint W,L;public uint Time;public int X,Y;public uint More;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern ushort RegisterClassExW(ref WindowClass c);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateWindowExW(int more,string name,string title,int style,int x,int y,int w,int h,nint parent,nint menu,nint module,nint data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool PeekMessageW(out Note1 m,nint h,uint from,uint to,uint remove);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref Note1 m);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Note1 m);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLongW(nint h,int index,int value);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box4 r);
    [DllImport("user32.dll")] static extern nint LoadCursorW(nint module,nint name);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] static extern nint GetModuleHandleW(nint name);
    static readonly WindowCall call=Answer;
    static readonly Lazy<bool> registered=new(()=>{
        var c=new WindowClass{Size=Marshal.SizeOf<WindowClass>(),Call=Marshal.GetFunctionPointerForDelegate(call),Module=GetModuleHandleW(0),Cursor=LoadCursorW(0,32512),Name=ClassName};
        return RegisterClassExW(ref c)!=0;
    });
    [ThreadStatic] static OpeningStage? playing;
    static nint Answer(nint h,uint message,nint w,nint l){
        switch(message){
            case 0x21:return 3;                 // A click never takes the focus from the app in front.
            case 0x201 or 0x204 or 0x207:playing?.Finish();return 0;
            case 0x14:return 1;
            case 0x7E:playing?.End();break;     // The displays changed.
        }
        return DefWindowProcW(h,message,w,l);
    }
    static void Messages(){while(PeekMessageW(out var m,0,0,0,1)){TranslateMessage(ref m);DispatchMessageW(ref m);}}

    sealed class Screen:IDisposable{
        readonly Stack<IDisposable> all=new();
        internal readonly nint Window;internal readonly bool Main;
        internal readonly OpeningPainter.Canvas Canvas;
        readonly IDXGISwapChain1 chain;internal readonly ID3D11RenderTargetView Target;
        T Keep<T>(T item) where T:IDisposable{all.Push(item);return item;}
        internal Screen(OpeningPainter painter,IDXGIFactory2 factory,IDCompositionDevice composition,OpeningPath.Display d,OpeningPath.View view,bool main,double share){
            Main=main;
            try{
                // Topmost, no button in the taskbar, never in front for the keyboard, and drawn only by the graphics card.
                Window=CreateWindowExW(0x00200000|0x08000000|0x80|0x8,ClassName,"",unchecked((int)0x80000000),d.X,d.Y,d.W,d.H,0,0,GetModuleHandleW(0),0);
                if(Window==0)throw new Win32Exception();
                OwnOverlay.Add(Window);
                Canvas=Keep(painter.Make(new(d.W,d.H),view,share));
                chain=Keep(factory.CreateSwapChainForComposition(painter.Device,new SwapChainDescription1((uint)d.W,(uint)d.H,Format.B8G8R8A8_UNorm,false,Usage.RenderTargetOutput,2,Scaling.Stretch,SwapEffect.FlipSequential,AlphaMode.Premultiplied)));
                // The card always draws into the first one. Windows turns them around.
                using(var picture=chain.GetBuffer<ID3D11Texture2D>(0))Target=Keep(painter.Device.CreateRenderTargetView(picture));
                composition.CreateTargetForHwnd(Window,true,out var target).CheckError();Keep(target);var visual=Keep(composition.CreateVisual());
                visual.SetContent(chain);target.SetRoot(visual);
            }catch{Dispose();throw;}
        }
        internal void Show(){chain.Present(Main?1u:0u,PresentFlags.None).CheckError();}
        internal void Front(bool appear)=>SetWindowPos(Window,-1,0,0,0,0,0x13|(appear?0x40u:0));
        internal void LetClicksThrough(){
            SetWindowLongW(Window,-20,GetWindowLongW(Window,-20)|0x80000|0x20);SetLayeredWindowAttributes(Window,0,255,2);
        }
        public void Dispose(){
            while(all.TryPop(out var item))item.Dispose();
            if(Window!=0){OwnOverlay.Remove(Window);DestroyWindow(Window);}
        }
    }

    // --- The film
    void Run(){
        OpeningSound? music=null;var screens=new List<Screen>();
        try{
            playing=this;
            var pcm=sound?Task.Run(()=>OpeningScore.Render(opening)):null;
            var displays=Displays();
            if(displays.Length==0 || !registered.Value){Note="no display";return;}
            int main=Math.Max(0,Array.FindIndex(displays,d=>d.Main));
            var all=displays.Select(d=>d.At).ToArray();var views=OpeningPath.Views(all,main);
            using var painter=new OpeningPainter(opening,software,cache);
            using var paused=GraphicsGuard.WhenPaused(End);
            using var dxgi=painter.Device.QueryInterface<IDXGIDevice>();
            using var adapter=dxgi.GetAdapter();using var factory=adapter.GetParent<IDXGIFactory2>();
            using var composition=DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi);
            float reach=views.Select((v,i)=>new[]{v.At(0,0),v.At(all[i].W,all[i].H)}.Max(p=>MathF.Sqrt(p.X*p.X+p.Y*p.Y))).Max()*1.4f+1;
            float side=OpeningPath.Side(views,all,main);bool wide=all.Length>1;
            OpeningPainter.Scene Landing(){
                var m=all[main];
                var c=bar??new Circle(displays[main].Work.X+displays[main].Work.Width/2d,displays[main].Work.Y+90.5*m.Scale,49*m.Scale);
                int at=Array.FindIndex(all,d=>c.X>=d.X && c.X<d.X+d.W && c.Y>=d.Y && c.Y<d.Y+d.H);if(at<0)at=main;
                var p=views[at].At(c.X-all[at].X,c.Y-all[at].Y);
                return new(p.X,p.Y,(float)(c.Radius*views[at].StepX),reach,wide,side);
            }
            var scene=Landing();
            // A short trial decides how many threads this card draws well, so that nothing has to change halfway.
            double share=1;int lines=OpeningPainter.MostLines;double budget=11d/all.Length;
            using(var trial=painter.Make(new(all[main].W,all[main].H),views[main],1))painter.Still(trial,opening.Hit+.4f,lines,scene,false);
            var clock=Stopwatch.StartNew();
            for(int n=0;n<6 && clock.ElapsedMilliseconds<450;n++){
                using var trial=painter.Make(new(all[main].W,all[main].H),views[main],share);
                painter.Still(trial,1,lines,scene,false);
                double before=clock.Elapsed.TotalMilliseconds;painter.Still(trial,1,lines,scene,false);double cost=clock.Elapsed.TotalMilliseconds-before;
                if(cost<budget)break;
                if(lines>30000)lines=(int)(lines*.68);else if(share>.5)share*=.8;else break;
            }
            if(stop || leave)return;
            for(int i=0;i<all.Length;i++)screens.Add(new(painter,factory,composition,all[i],views[i],i==main,i==main?share:share*.75));
            // The main display last: its picture waits for the screen, the others don't.
            screens.Sort((a,b)=>a.Main.CompareTo(b.Main));
            foreach(var s in screens){painter.Draw(s.Canvas,0,lines,scene,s.Target);s.Show();}
            composition.Commit();foreach(var s in screens)s.Front(true);
            if(pcm!=null && pcm.Wait(400))music=OpeningSound.Play(pcm.Result);
            clock.Restart();double shift=music!=null?-.06:0,last=0,pace=8,most=lines,front=0;int slow=0,frames=0;bool free=false;
            while(true){
                Messages();
                double now=clock.Elapsed.TotalSeconds;float t=(float)Math.Max(0,now+shift);
                if((GetAsyncKeyState(0x1B)&0x8000)!=0)leave=true;
                if(stop){Note="ended";break;}
                if(leave){
                    leave=false;
                    // Before the hit there is nothing to bring home. After it, the rest is the flight to the small bar.
                    if(t<opening.Hit){Note="skipped";break;}
                    if(t<opening.Land-.05f){music?.Hush();shift+=opening.Land-t;t=opening.Land;}
                }
                if(t>=opening.Over || now>15){Note="played";break;}
                if(t>=opening.Arrives)Arrive();
                if(t<opening.Land)scene=Landing();
                if(!free && t>=(opening.Mode<0?opening.Land:opening.Back+1.25f)){free=true;foreach(var s in screens)s.LetClicksThrough();}
                if(now-front>.25){front=now;foreach(var s in screens)s.Front(false);}
                foreach(var s in screens){painter.Draw(s.Canvas,t,lines,scene,s.Target);s.Show();}
                if(frames++>0){
                    double ms=(now-last)*1000;pace=pace*.9+ms*.1;
                    // Fewer and brighter threads when the card can't keep up. A computer that is far too slow gives up.
                    if(pace>19.5 && t>.3)most=Math.Max(OpeningPainter.FewestLines,most*.96);
                    lines=(int)(lines+(most-lines)*.12);
                    slow=ms>220?slow+1:0;if(slow>4){Note="too slow";break;}
                }
                last=now;
            }
            Note+=$", {frames} pictures in {clock.Elapsed.TotalSeconds:0.0} s, {lines} threads, {share:0.00} sharp";
        }
        // Any problem only means that there is no opening.
        catch(Exception e){GraphicsGuard.Lost(e);Note="failed: "+e.GetType().Name+" "+e.Message;}
        finally{
            music?.Hush();
            foreach(var s in screens)try{s.Dispose();}catch(Exception e) when(e is SharpGen.Runtime.SharpGenException or Win32Exception){}
            playing=null;Trace.WriteLine("Opening: "+Note);
            Arrive();over.TrySetResult();
        }
    }
}
