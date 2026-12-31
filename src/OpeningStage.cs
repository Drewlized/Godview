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
    /// <summary>The circle of the small bar on the screen, in physical pixels, and its main color. Every opening ends on
    /// these three things and knows nothing else about the circle.</summary>
    internal sealed record Circle(double X,double Y,double Radius,int Color=OpeningPainter.Blue);

    volatile bool leave,stop,covers;
    volatile OpeningPace.How how;                   // How much of the card this opening may take now.
    volatile bool full;                             // Something else needs all of it.
    volatile Circle? bar;
    int arrived;
    readonly Action? showBar;
    readonly TaskCompletionSource over=new(TaskCreationOptions.RunContinuationsAsynchronously);
    Opening opening;readonly bool sound,software;readonly string? cache;

    /// <summary>Completes when everything is gone, also after a problem.</summary>
    internal Task Over=>over.Task;
    /// <summary>What it is doing or why it ended. For the log and the check.</summary>
    internal string Note{get;private set;}="";
    /// <summary>Where to land. Until it is known, the usual place at the top of the main display.</summary>
    internal Circle? Bar{set=>bar=value;}
    /// <summary>The picture lies over the small bar, so the real one can go until it ends. The glass has the bar in its own picture.</summary>
    internal bool Covers=>covers;
    /// <summary>As if it was clicked: straight to the end.</summary>
    internal void Finish()=>leave=true;
    /// <summary>Gone with the next picture.</summary>
    internal void End()=>stop=true;

    /// <param name="showBar">Called once, on another thread, when the small bar should appear. Also after a problem.</param>
    /// <param name="software">Without a graphics card. For the check only.</param>
    /// <param name="brief">The short version. For the check only: otherwise the card decides.</param>
    OpeningStage(Opening opening,bool sound,string? cache,Action? showBar,bool software,bool brief){this.software=software;if(brief)how=OpeningPace.How.Short;this.opening=opening;this.sound=sound;this.cache=cache;this.showBar=showBar;}
    internal static OpeningStage Begin(Opening opening,bool sound,string? cache,Action? showBar,bool software=false,bool brief=false){
        var stage=new OpeningStage(opening,sound,cache,showBar,software,brief);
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
    [StructLayout(LayoutKind.Sequential)] struct Power{public byte Plugged,Battery,Percent,Saver;public int Left,Full;}
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power power);
    /// <summary>Runs from its battery now.</summary>
    internal static bool OnBattery=>GetSystemPowerStatus(out var p) && p.Plugged==0;
    internal static bool WindowsMotion=>!SystemParametersInfoW(0x1042,0,out int on,0) || on!=0;
    /// <summary>A program fills a whole display and is in front.</summary>
    internal static bool Filled(){
        nint h=GetForegroundWindow();
        if(h==0 || h==GetDesktopWindow() || !GetWindowRect(h,out var r))return false;
        var name=new char[64];int n=GetClassNameW(h,name,64);
        if(new string(name,0,n) is "Progman" or "WorkerW" or "Shell_TrayWnd" or ClassName)return false;
        return Displays().Any(d=>r.L<=d.At.X && r.T<=d.At.Y && r.R>=d.At.X+d.At.W && r.B>=d.At.Y+d.At.H && !Zoomed(h));
    }
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Spot at);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,uint which);
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(nint dc,int index);
    [StructLayout(LayoutKind.Sequential)] struct Spot{public int X,Y;}
    /// <summary>A game or a film fills another display, while something else is in front.</summary>
    static bool FilledElsewhere()=>Displays().Any(d=>{
        nint h=GetAncestor(WindowFromPoint(new(){X=d.At.X+d.At.W/2,Y=d.At.Y+d.At.H/2}),2);
        if(h==0 || h==GetDesktopWindow() || !GetWindowRect(h,out var r) || Zoomed(h))return false;
        var name=new char[64];int n=GetClassNameW(h,name,64);
        return new string(name,0,n) is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or ClassName) && r.L<=d.At.X && r.T<=d.At.Y && r.R>=d.At.X+d.At.W && r.B>=d.At.Y+d.At.H;
    });
    // Pictures a second of the main display.
    static int Hertz(){nint dc=GetDC(0);try{return GetDeviceCaps(dc,116);}finally{ReleaseDC(0,dc);}}
    // Looks twice a second at what else the card does, beside the pictures. The AI makes them fewer, a game ends them.
    void Watch(CardUse use,CancellationToken gone){
        int crowded=0,missed=0;
        while(!gone.WaitHandle.WaitOne(500)){
            // The list of programs can change while it is read. That is no reason to stop looking.
            if(use.Look() is not {} now){if(++missed>=3)return;continue;}
            missed=0;
            if(how!=OpeningPace.How.Short)how=now.Engine>=.15 || now.Others>=OpeningPace.Busy?OpeningPace.How.Gentle:OpeningPace.How.Whole;
            crowded=now.Others>=OpeningPace.Full?crowded+1:0;if(crowded>1)full=true;
        }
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

    // --- The real screen, for the glass
    [DllImport("user32.dll")] static extern nint GetDC(nint h);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint h,nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc,ref BitmapHead info,uint use,out nint bits,nint section,uint offset);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint what);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint what);
    [DllImport("gdi32.dll",SetLastError=true)] static extern bool BitBlt(nint to,int x,int y,int w,int h,nint from,int fromX,int fromY,uint how);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [StructLayout(LayoutKind.Sequential)] struct BitmapHead{public int Size,W,H;public short Planes,Bits;public int Kind,Bytes,X,Y,Used,Important;public int Color;}
    // A picture of each display goes straight to the graphics card's memory. It is never saved or sent, and goes with the painter.
    // Protected and excluded windows look as Windows shows them to any copy.
    static unsafe bool Photograph(OpeningPainter painter,OpeningPath.Display[] all,OpeningPath.View[] views){
        nint screen=GetDC(0),dc=0;bool light=false;
        if(screen==0)return false;
        try{
            dc=CreateCompatibleDC(screen);if(dc==0)return false;
            for(int i=0;i<all.Length;i++){
                var d=all[i];var head=new BitmapHead{Size=40,W=d.W,H=-d.H,Planes=1,Bits=32};
                nint map=CreateDIBSection(screen,ref head,0,out nint bits,0,0);if(map==0 || bits==0)return false;
                nint before=SelectObject(dc,map);
                try{
                    // 0x40CC0020: everything on it, also windows that are partly clear.
                    if(!BitBlt(dc,0,0,d.W,d.H,screen,d.X,d.Y,0x40CC0020))return false;
                    GdiFlush();
                    var row=new ReadOnlySpan<int>((void*)bits,d.W*d.H);
                    for(int n=0;n<row.Length && !light;n+=97)light=(row[n]&0xF0F0F0)!=0;
                    painter.Show(bits,new(d.W,d.H),views[i]);
                }finally{SelectObject(dc,before);DeleteObject(map);}
            }
            // Only black: Windows didn't give a picture.
            return light;
        }finally{if(dc!=0)DeleteDC(dc);ReleaseDC(0,screen);}
    }
    // An ordinary copy of a display with bright HDR colors looks different from the display itself.
    static bool Bright(IDXGIFactory1 factory){
        for(uint a=0;factory.EnumAdapters1(a,out var adapter).Success;a++)using(adapter)
            for(uint o=0;adapter.EnumOutputs(o,out var output).Success;o++)using(output){
                using var six=output.QueryInterfaceOrNull<IDXGIOutput6>();
                if(six!=null && six.Description1.ColorSpace==ColorSpaceType.RgbFullG2084NoneP2020)return true;
            }
        return false;
    }

    // --- Keys
    static readonly bool[] Counted=[..System.Linq.Enumerable.Range(0,255).Select(k=>k>7 && k is not (>=0xAD and <=0xB3))]; // Not the mouse, the sound keys or the media keys.
    readonly bool[] held=new bool[255];
    // True when a key goes down that was up. Keys that were held from the start don't count.
    bool Pressed(bool first){
        bool any=false;
        for(int k=0;k<held.Length;k++){
            if(!Counted[k])continue;
            int state=GetAsyncKeyState(k); // The lowest bit: a short press since the last picture.
            any|=(state&0x8001)!=0 && !held[k];held[k]=(state&0x8000)!=0;
        }
        return any && !first;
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
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint h,uint affinity);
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
        internal Screen(OpeningPainter painter,IDXGIFactory2 factory,IDCompositionDevice composition,OpeningPath.Display d,OpeningPath.View view,bool main,double share,bool copied){
            Main=main;
            try{
                // Topmost, no button in the taskbar, never in front for the keyboard, and drawn only by the graphics card.
                Window=CreateWindowExW(0x00200000|0x08000000|0x80|0x8,ClassName,"",unchecked((int)0x80000000),d.X,d.Y,d.W,d.H,0,0,GetModuleHandleW(0),0);
                if(Window==0)throw new Win32Exception();
                // A copy of the screen must never be read as the screen. The others are left out only while Godview looks.
                if(copied)SetWindowDisplayAffinity(Window,0x11);else OwnOverlay.Add(Window);
                Canvas=Keep(painter.Make(new(d.W,d.H),view,share));
                chain=Keep(factory.CreateSwapChainForComposition(painter.Device,new SwapChainDescription1((uint)d.W,(uint)d.H,Format.B8G8R8A8_UNorm,false,Usage.RenderTargetOutput,2,Scaling.Stretch,SwapEffect.FlipSequential,AlphaMode.Premultiplied)));
                // The card always draws into the first one. Windows turns them around.
                using(var picture=chain.GetBuffer<ID3D11Texture2D>(0))Target=Keep(painter.Device.CreateRenderTargetView(picture));
                composition.CreateTargetForHwnd(Window,true,out var target).CheckError();Keep(target);var visual=Keep(composition.CreateVisual());
                visual.SetContent(chain);target.SetRoot(visual);
            }catch{Dispose();throw;}
        }
        internal int Place;
        internal void Show(int every){chain.Present(Main?(uint)every:0u,PresentFlags.None).CheckError();}
        internal void Front(bool appear)=>SetWindowPos(Window,-1,0,0,0,0,0x13|(appear?0x40u:0));
        internal void LetClicksThrough(){
            SetWindowLongW(Window,-20,GetWindowLongW(Window,-20)|0x80000|0x20);SetLayeredWindowAttributes(Window,0,255,2);
        }
        public void Dispose(){
            while(all.TryPop(out var item))item.Dispose();
            if(Window!=0){OwnOverlay.Remove(Window);DestroyWindow(Window);HiddenCover.Note();}
        }
    }

    // --- The film
    void Run(){
        try{
            playing=this;
            // Without a picture of the screen there is nothing to break.
            if(!Film()){opening=Openings.All.First(o=>o.Id=="threads");string why=Note;Film();Note+=", instead of the glass: "+why;}
        }finally{playing=null;Trace.WriteLine("Opening: "+Note);Arrive();over.TrySetResult();}
    }
    /// <returns>False when another opening has to play instead.</returns>
    bool Film(){
        OpeningSound? music=null;var screens=new List<Screen>();
        CardUse? use=null;Task? watch=null;using var gone=new CancellationTokenSource();
        try{
            if(how!=OpeningPace.How.Short && FilledElsewhere())how=OpeningPace.How.Short;
            if(opening.Glass && how==OpeningPace.How.Short){Note="short";return false;}
            if(opening.Glass){using var look=DXGI.CreateDXGIFactory1<IDXGIFactory1>();if(Bright(look)){Note="HDR";return false;}}
            var film=opening;var pcm=sound?Task.Run(()=>OpeningScore.Render(film)):null;
            var displays=Displays();
            if(displays.Length==0 || !registered.Value){Note="no display";return true;}
            int main=Math.Max(0,Array.FindIndex(displays,d=>d.Main));
            var all=displays.Select(d=>d.At).ToArray();var views=OpeningPath.Views(all,main);
            using var painter=new OpeningPainter(opening,software,cache);
            using var paused=GraphicsGuard.WhenPaused(End);
            if(!software)use=new(painter.CardName);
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
                return new(p.X,p.Y,(float)(c.Radius*views[at].StepX),reach,wide,side,c.Color);
            }
            var scene=Landing();
            // A short trial decides how many threads this card draws well, so that nothing has to change halfway.
            double share=OpeningPace.Sharp(all[main].W,all[main].H,true),least=share*.5;int lines=OpeningPace.Lines,hertz=Hertz();
            double[] sides=[..all.Select((d,i)=>Math.Pow(Math.Max(d.W,d.H)*OpeningPace.Sharp(d.W,d.H,false)/(Math.Max(all[main].W,all[main].H)*share),2)).Where((_,i)=>i!=main)];
            double budget=OpeningPace.Budget((hertz>=24?hertz:60)/(double)OpeningPace.Every(hertz,false),sides),cost=0,quick=0,sharpest=share;
            using(var trial=painter.Make(new(all[main].W,all[main].H),views[main],share))painter.Still(trial,opening.Hit+.4f,lines,scene,false);
            var clock=Stopwatch.StartNew();
            for(int n=0;n<6 && how!=OpeningPace.How.Short && clock.ElapsedMilliseconds<450;n++){
                using var trial=painter.Make(new(all[main].W,all[main].H),views[main],share);
                painter.Still(trial,1,lines,scene,false);
                double before=clock.Elapsed.TotalMilliseconds;painter.Still(trial,1,lines,scene,false);cost=clock.Elapsed.TotalMilliseconds-before;
                // The first ones wait for the card to wake up. The quickest of three tells how often it can draw.
                if(cost<budget)for(quick=cost;n<6;n++){before=clock.Elapsed.TotalMilliseconds;painter.Still(trial,1,lines,scene,false);quick=Math.Min(quick,clock.Elapsed.TotalMilliseconds-before);if(n>2)break;}
                if(cost<budget)break;
                if(opening.Threads && lines>30000)lines=(int)(lines*.68);else if(share>least)share*=.8;else break;
            }
            // Busy with something else, or far too slow for a film: the short version, on the main display alone.
            if(how!=OpeningPace.How.Short && use?.Look() is {} busy)how=OpeningPace.Begin(busy.Others,busy.Engine,false);
            if(!software && cost>budget*4)how=OpeningPace.How.Short;
            bool brief=how==OpeningPace.How.Short;if(brief && opening.Glass){Note="card busy";return false;}
            if(stop || leave){Note="ended early";return true;}
            string seen="";
            if(opening.Glass){
                double before=clock.Elapsed.TotalMilliseconds;
                if(!Photograph(painter,all,views)){Note="no picture of the screen";return false;}
                seen=$", screen seen in {clock.Elapsed.TotalMilliseconds-before:0} ms";
            }
            for(int i=0;i<all.Length;i++)if(i==main || !brief)
                screens.Add(new(painter,factory,composition,all[i],views[i],i==main,i==main?share:OpeningPace.Sharp(all[i].W,all[i].H,false)*share/sharpest,opening.Glass){Place=screens.Count(s=>!s.Main)});
            // The main display last: its picture waits for the screen, the others don't.
            screens.Sort((a,b)=>a.Main.CompareTo(b.Main));
            int Lines(Screen s)=>s.Main?lines:(int)(lines*OpeningPace.SideLines);
            foreach(var s in screens){painter.Draw(s.Canvas,brief?opening.ShortFrom:0,Lines(s),scene,s.Target,brief?new(opening.Stands,true,0):null);s.Show(1);}
            composition.Commit();foreach(var s in screens)s.Front(true);
            if(pcm!=null && pcm.Wait(400))music=OpeningSound.Play(brief?OpeningScore.Tail(pcm.Result,opening.ShortFrom):pcm.Result);
            if(use!=null){var eye=use;watch=Task.Run(()=>Watch(eye,gone.Token));}
            clock.Restart();double shift=(music!=null?-.06:0)+(brief?opening.ShortFrom:0),last=0,late=0,most=lines,front=0;int slow=0,frames=0;bool free=false;Pressed(true);
            double real=hertz>=24?hertz:60;var beat=new OpeningPace.Beat();
            var room=OpeningPace.Choose(hertz,quick>0?quick:cost,sides,false);var less=OpeningPace.Choose(hertz,cost,sides,true);var rate=room;
            while(true){
                Messages();
                double now=clock.Elapsed.TotalSeconds;float t=(float)Math.Max(0,beat.Next(now,rate.Every,real)+shift);
                if(Pressed(false))leave=true;
                if(stop){Note="ended";break;}
                if(full){full=false;leave=true;Note="made room";}
                if(leave){
                    leave=false;
                    // Before the hit there is nothing to bring home. After it, the rest is the flight to the small bar.
                    if(t<opening.Hit){Note=Note==""?"skipped":Note;break;}
                    if(t<opening.Land-.05f){music?.Hush();shift+=opening.Land-t;t=opening.Land;}
                }
                if(t>=opening.Over || now>15){Note=Note==""?"played":Note;break;}
                if(t>=opening.Arrives)Arrive();
                if(!opening.Glass && t>.35f)covers=true;
                if(t<opening.Land)scene=Landing();
                if(!free && t>=opening.Free){free=true;foreach(var s in screens)s.LetClicksThrough();}
                if(now-front>.25){front=now;foreach(var s in screens)s.Front(false);}
                bool gentle=how==OpeningPace.How.Gentle;rate=gentle?less:room;
                foreach(var s in screens)if(OpeningPace.Turn(frames,s.Place,s.Main,rate.SidesToo)){
                    painter.Draw(s.Canvas,t,Lines(s),scene,s.Target,brief?new(opening.Stands,false,Math.Clamp((t-opening.ShortFrom)/.25f,0,1)):null);s.Show(rate.Every);
                }
                if(frames++>0){
                    double ms=(now-last)*1000;late=late*.9+(ms-1000d*rate.Every/real)*.1;
                    // Fewer and brighter threads when the card can't keep up. A computer that is far too slow gives up.
                    if(late>3 && t>.3){
                        // First back to the rate that every card holds, then fewer threads.
                        if(room!=less){room=less;late=0;}else most=Math.Max(OpeningPainter.FewestLines,most*.96);
                    }
                    // The AI gets its room from half of the threads, each brighter. That looks the same.
                    double goal=gentle?Math.Max(OpeningPainter.FewestLines,most*.5):most;lines=(int)(lines+(goal-lines)*.12);
                    slow=ms>220?slow+1:0;if(slow>4){Note="too slow";break;}
                }
                last=now;
            }
            Note+=(brief?", short":"")+$", {frames} pictures in {clock.Elapsed.TotalSeconds:0.0} s, every {rate.Every} of {hertz} Hz{(rate.SidesToo?", all displays":"")}, {quick:0.0} ms each, {lines} threads, {share:0.00} sharp{seen}";
        }
        // Any problem only means that there is no opening.
        catch(Exception e){GraphicsGuard.Lost(e);Note="failed: "+e.GetType().Name+" "+e.Message;}
        finally{
            gone.Cancel();watch?.Wait(1000);if(watch is null or {IsCompleted:true})use?.Dispose();
            music?.Hush();
            foreach(var s in screens)try{s.Dispose();}catch(Exception e) when(e is SharpGen.Runtime.SharpGenException or Win32Exception){}
        }
        return true;
    }
}
