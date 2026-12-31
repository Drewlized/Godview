using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Box=System.Drawing.Rectangle;

namespace DrewOrbit;

/// <summary>The light around the displays, drawn by the graphics card on a thread of its own. As windows of Windows Presentation
/// Foundation it held up the small bar for a third of a second just when listening begins, and moved in 24 steps a second.
/// The colors and the movement are those of ListeningGlow.Surface. Hidden, nothing of it is left: no window, no thread.</summary>
internal sealed class GlowStage{
    [StructLayout(LayoutKind.Sequential)] struct Values{public float Start,Length,Move,Opacity,Red,W,H,Side;}
    /// <summary>One edge of one display. Side: 0 top, 1 right, 2 bottom, 3 left. Start and Length: its part of the way around the display.</summary>
    internal readonly record struct Band(Box At,int Side,float Start,float Length);
    /// <summary>There is no graphics card that can do it. The windows of before are used then.</summary>
    internal static volatile bool Unable;
    /// <summary>Drawn by the processor. For checks only.</summary>
    internal static bool Software{get;set;}

    readonly Band[] bands;readonly bool began;
    volatile bool stop,red,alive=true;
    readonly Thread thread;
    internal bool Alive=>alive;
    internal bool Red{get=>red;set=>red=value;}
    internal int Pictures;
    internal GlowStage(Band[] bands,bool serious){
        this.bands=bands;red=began=serious;
        thread=new(Run){IsBackground=true,Name="Edge light",Priority=ThreadPriority.AboveNormal};thread.SetApartmentState(ApartmentState.STA);thread.Start();
    }
    internal void End()=>stop=true;
    internal void Wait()=>thread.Join(1500);

    /// <summary>How strong it is at this second. It breathes.</summary>
    internal static double Breath(double t,bool serious)=>.66+.25*.5*(1-Math.Cos(Math.PI*t/(serious?1.15:1.85)));

    // --- The picture
    static readonly string Shader=$$"""
        cbuffer V:register(b0){float start,len,move,opacity,red,w,h,side;}
        static const float3 calm[10]={{{List(false)}}};
        static const float3 warm[10]={{{List(true)}}};
        static const float2 fade[6]={float2(0,1),float2(.065,.9725),float2(.13,.6275),float2(.31,.3059),float2(.62,.098),float2(1,0)};
        float4 around(uint i:SV_VertexID):SV_Position{return float4(i==1?3:-1,i==2?-3:1,0,1);}
        float4 light(float4 at:SV_Position):SV_Target{
            float x=at.x/w,y=at.y/h;
            float u=side<.5?x:side<1.5?y:side<2.5?1-x:1-y,deep=side<.5?y:side<1.5?1-x:side<2.5?1-y:x;
            float p=frac(start+u*len-move)*9;int n=min((int)p,8);float3 color=lerp(lerp(calm[n],calm[n+1],p-n),lerp(warm[n],warm[n+1],p-n),red);
            color=lerp(color,lerp(float3(1,1,1),float3(1,.1333,.1804),red),lerp(.6039,.3765,red)*saturate(1-deep/.095));
            float a=0;for(int i=0;i<5;i++)if(deep>=fade[i].x)a=lerp(fade[i].y,fade[i+1].y,saturate((deep-fade[i].x)/(fade[i+1].x-fade[i].x)));
            a*=opacity;return float4(color*a,a);
        }
        """;
    static string List(bool serious)=>string.Join(",",ListeningGlow.Palette(serious).Select(c=>string.Create(CultureInfo.InvariantCulture,$"float3({c.R/255.0:0.####},{c.G/255.0:0.####},{c.B/255.0:0.####})")));
    static readonly Lazy<(byte[] Vertex,byte[] Pixel)> programs=new(()=>(OpeningPainter.Compile(Encoding.ASCII.GetBytes(Shader),"around","vs_5_0"),OpeningPainter.Compile(Encoding.ASCII.GetBytes(Shader),"light","ps_5_0")));

    static ID3D11Buffer Ready(ID3D11Device device,ID3D11DeviceContext context,Stack<IDisposable> all){
        T Keep<T>(T item) where T:IDisposable{all.Push(item);return item;}
        var values=Keep(device.CreateBuffer((uint)Marshal.SizeOf<Values>(),BindFlags.ConstantBuffer));
        context.VSSetShader(Keep(device.CreateVertexShader(programs.Value.Vertex)));context.PSSetShader(Keep(device.CreatePixelShader(programs.Value.Pixel)));
        context.PSSetConstantBuffer(0,values);context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);context.RSSetState(Keep(device.CreateRasterizerState(RasterizerDescription.CullNone)));
        return values;
    }
    static void Draw(ID3D11DeviceContext context,ID3D11Buffer values,ID3D11RenderTargetView to,Band b,double move,double opacity,double red){
        var v=new Values{Start=b.Start,Length=b.Length,Move=(float)move,Opacity=(float)opacity,Red=(float)red,W=b.At.Width,H=b.At.Height,Side=b.Side};
        context.UpdateSubresource(v,values);context.OMSetRenderTargets(to);context.RSSetViewport(0,0,b.At.Width,b.At.Height);context.Draw(3,0);
    }
    /// <summary>One edge without a window, as blue, green, red and alpha for each pixel. For checks only.</summary>
    internal static byte[] Still(Band b,double move,double opacity,bool serious,bool software){
        var all=new Stack<IDisposable>();T Keep<T>(T item) where T:IDisposable{all.Push(item);return item;}
        try{
            var device=Keep(D3D11.D3D11CreateDevice(software?DriverType.Warp:DriverType.Hardware,DeviceCreationFlags.BgraSupport,[FeatureLevel.Level_11_0]));var context=Keep(device.ImmediateContext);var values=Ready(device,context,all);
            uint w=(uint)b.At.Width,h=(uint)b.At.Height;var picture=Keep(device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,w,h,1,1,BindFlags.RenderTarget)));
            Draw(context,values,Keep(device.CreateRenderTargetView(picture)),b,move,opacity,serious?1:0);
            var copy=Keep(device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,w,h,1,1,BindFlags.None,ResourceUsage.Staging,CpuAccessFlags.Read)));context.CopyResource(copy,picture);
            var map=context.Map(copy,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None);var pixels=new byte[w*h*4];
            for(int y=0;y<h;y++)Marshal.Copy(map.DataPointer+(int)(y*map.RowPitch),pixels,(int)(y*w*4),(int)w*4);
            context.Unmap(copy,0);return pixels;
        }finally{while(all.TryPop(out var item))item.Dispose();}
    }

    // --- Windows
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct WindowClass{
        public int Size;public uint Style;public nint Call;public int More,MoreWindow;public nint Module,Icon,Cursor,Back;public string? Menu;public string Name;public nint Small;
    }
    [StructLayout(LayoutKind.Sequential)] struct Note{public nint H;public uint Message;public nint W,L;public uint Time;public int X,Y;public uint More;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern ushort RegisterClassExW(ref WindowClass c);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateWindowExW(int more,string name,string title,int style,int x,int y,int w,int h,nint parent,nint menu,nint module,nint data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool PeekMessageW(out Note m,nint h,uint from,uint to,uint remove);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Note m);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint h,uint affinity);
    [DllImport("kernel32.dll")] static extern nint GetModuleHandleW(nint name);
    delegate nint WindowCall(nint h,uint message,nint w,nint l);
    // Clicks and the mouse belong to whatever is behind it.
    static readonly WindowCall call=(h,message,w,l)=>message==0x84?-1:DefWindowProcW(h,message,w,l);
    const string ClassName="GodviewEdgeLight";
    static readonly Lazy<bool> registered=new(()=>{
        var c=new WindowClass{Size=Marshal.SizeOf<WindowClass>(),Call=Marshal.GetFunctionPointerForDelegate(call),Module=GetModuleHandleW(0),Name=ClassName};return RegisterClassExW(ref c)!=0;
    });
    sealed class Edge:IDisposable{
        readonly Stack<IDisposable> all=new();T Keep<T>(T item) where T:IDisposable{all.Push(item);return item;}
        internal readonly nint Window;internal readonly Band Band;internal readonly ID3D11RenderTargetView Target;internal readonly IDXGISwapChain1 Chain;
        internal Edge(Band band,ID3D11Device device,IDXGIFactory2 factory,IDCompositionDevice composition){
            Band=band;var r=band.At;
            try{
                // Topmost, never in front for the keyboard, no button in the taskbar, and clicks go through it.
                Window=CreateWindowExW(0x00200000|0x08000000|0x80000|0x80|0x20|0x8,ClassName,"",unchecked((int)0x80000000),r.X,r.Y,r.Width,r.Height,0,0,GetModuleHandleW(0),0);
                if(Window==0)throw new Win32Exception();
                SetLayeredWindowAttributes(Window,0,255,2);SetWindowDisplayAffinity(Window,0x11);
                Chain=Keep(factory.CreateSwapChainForComposition(device,new SwapChainDescription1((uint)r.Width,(uint)r.Height,Format.B8G8R8A8_UNorm,false,Usage.RenderTargetOutput,2,Scaling.Stretch,SwapEffect.FlipSequential,AlphaMode.Premultiplied)));
                using(var picture=Chain.GetBuffer<ID3D11Texture2D>(0))Target=Keep(device.CreateRenderTargetView(picture));
                composition.CreateTargetForHwnd(Window,true,out var target).CheckError();Keep(target);var visual=Keep(composition.CreateVisual());visual.SetContent(Chain);target.SetRoot(visual);
            }catch{Dispose();throw;}
        }
        public void Dispose(){while(all.TryPop(out var item))item.Dispose();if(Window!=0)DestroyWindow(Window);}
    }

    void Run(){
        var edges=new List<Edge>();var all=new Stack<IDisposable>();T Keep<T>(T item) where T:IDisposable{all.Push(item);return item;}
        try{
            if(!registered.Value)throw new Win32Exception();
            var device=Keep(D3D11.D3D11CreateDevice(Software?DriverType.Warp:DriverType.Hardware,DeviceCreationFlags.BgraSupport,[FeatureLevel.Level_11_0]));var context=Keep(device.ImmediateContext);
            using var dxgi=device.QueryInterface<IDXGIDevice1>();using var adapter=dxgi.GetAdapter();using var factory=adapter.GetParent<IDXGIFactory2>();
            if(!Software && adapter.Description.VendorId==0x1414)throw new NotSupportedException("No graphics driver.");
            dxgi.MaximumFrameLatency=1;using var composition=DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi);
            var values=Ready(device,context,all);
            using var paused=GraphicsGuard.WhenPaused(End);
            foreach(var b in bands)if(!stop)edges.Add(new(b,device,factory,composition));
            var clock=Stopwatch.StartNew();var pace=new ReplyPace{Least=16};double mood=began?1:0,last=0,front=0;bool shown=false;
            while(!stop){
                while(PeekMessageW(out var m,0,0,0,1))DispatchMessageW(ref m);
                double t=clock.Elapsed.TotalSeconds,step=(t-last)/.29;last=t;mood=red?Math.Min(1,mood+step):Math.Max(0,mood-step);
                double start=ReplyPace.Moment;
                foreach(var e in edges){
                    Draw(context,values,e.Target,e.Band,t/(began?5.6:8.8)%1,Breath(t,began)*Math.Clamp(t/.21,0,1),mood);
                    e.Chain.Present(0,PresentFlags.None).CheckError();
                }
                Pictures++;pace.Worked(start);
                if(!shown){shown=true;composition.Commit();foreach(var e in edges)SetWindowPos(e.Window,-1,0,0,0,0,0x53);}
                else if(t-front>1){front=t;foreach(var e in edges)SetWindowPos(e.Window,-1,0,0,0,0,0x13);}
                pace.Wait();
            }
        }catch(Exception e){
            // Another display or a driver that starts again is no reason to give up for good.
            if(!GraphicsGuard.Lost(e))Unable=true;Trace.WriteLine("Edge light: "+e.GetType().Name+" "+e.Message);
        }finally{
            foreach(var e in edges)try{e.Dispose();}catch(SharpGen.Runtime.SharpGenException){}
            while(all.TryPop(out var item))try{item.Dispose();}catch(SharpGen.Runtime.SharpGenException){}
            alive=false;
        }
    }
}
