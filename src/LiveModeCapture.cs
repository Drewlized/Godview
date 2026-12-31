using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;
using MapFlags=Vortice.Direct3D11.MapFlags;

namespace DrewOrbit;

public static partial class Desktop
{
    internal interface IWindowEyes:ILiveEyes,IDisposable{}
    /// <summary>Live mode's eyes. The newer way of Windows is used only with ORBIT_LIVE_CAPTURE=wgc.</summary>
    internal static IWindowEyes WatchWindow(nint window)=>
        Environment.GetEnvironmentVariable("ORBIT_LIVE_CAPTURE")=="wgc"?new LiveCaptureEyes(window):new LiveWindowEyes(window);

    /// <summary>
    /// The same eyes with Windows.Graphics.Capture for the picture. Windows hands over what the window itself draws, each time it changes,
    /// and shows a colored border around it. Every rule about which window may be pictured is still asked from the ordinary eyes, and they
    /// take the picture whenever this way can't. A window on top isn't in the picture and doesn't hide anything, so Reaches decides about clicks.
    /// </summary>
    internal sealed class LiveCaptureEyes:IWindowEyes
    {
        const int Buffers=3;                 // One held as the newest, one being drawn, one to spare.
        const long FirstWait=600,Check=1500;
        readonly nint window;readonly LiveWindowEyes ordinary;readonly object gate=new();
        ID3D11Device? device;ID3D11DeviceContext? context;IDirect3DDevice? shared;ID3D11Texture2D? readable;Size readableSize;
        GraphicsCaptureItem? item;Direct3D11CaptureFramePool? pool;GraphicsCaptureSession? session;
        Direct3D11CaptureFrame? newest;Size poolSize;bool fresh,closed;
        long startedAt,frameAt,checkedAt;int odd;
        LiveFrame? compare;
        /// <summary>Why the newer way isn't used, or null while it is.</summary>
        internal string? Given {get;private set;}
        internal long Frames,Newer,Ordinary;

        internal LiveCaptureEyes(nint window){
            this.window=window;ordinary=new(window);
            try{Start();}catch(Exception e) when(e is not OutOfMemoryException){Give(e.GetType().Name+" "+e.HResult.ToString("x8"));}
        }
        void Start(){
            if(!GraphicsCaptureSession.IsSupported())throw new NotSupportedException();
            device=MakeDevice(DriverType.Hardware)??MakeDevice(DriverType.Warp)??throw new NotSupportedException();
            context=device.ImmediateContext;
            // Windows uses the same device from its own thread.
            using(var threads=device.QueryInterface<ID3D11Multithread>())threads.SetMultithreadProtected(true);
            using(var dxgi=device.QueryInterface<IDXGIDevice>()){
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi.NativePointer,out nint made));
                try{shared=MarshalInterface<IDirect3DDevice>.FromAbi(made);}finally{Marshal.Release(made);}
            }
            item=ItemFor(window);poolSize=new(item.Size.Width,item.Size.Height);
            pool=Direct3D11CaptureFramePool.CreateFreeThreaded(shared,DirectXPixelFormat.B8G8R8A8UIntNormalized,Buffers,item.Size);
            pool.FrameArrived+=Arrived;item.Closed+=Gone;
            session=pool.CreateCaptureSession(item);
            session.IsCursorCaptureEnabled=false;
            Quicker(session);
            // THE BORDER STAYS ON. It is Windows' own sign that a window is being recorded, and it is on unless a program asks otherwise.
            // This is the only place where it could be switched off, and only after the person said yes in Windows' own question:
            // GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless), then session.IsBorderRequired=false.
            // It needs Windows build 20348 or later and the capability graphicsCaptureWithoutBorder. GODVIEW doesn't ask.
            startedAt=checkedAt=Environment.TickCount64;
            session.StartCapture();
        }
        static ID3D11Device? MakeDevice(DriverType kind){
            try{return D3D11.D3D11CreateDevice(kind,DeviceCreationFlags.BgraSupport,FeatureLevel.Level_11_0,FeatureLevel.Level_10_0);}
            catch(SharpGen.Runtime.SharpGenException){return null;}
        }
        // Runs on a thread of Windows' own. It only keeps the newest frame, so a pause of the loop never leaves old ones waiting.
        void Arrived(Direct3D11CaptureFramePool from,object _){
            lock(gate){
                if(closed || pool==null)return;
                try{
                    Direct3D11CaptureFrame? last=null;
                    for(Direct3D11CaptureFrame? next;(next=from.TryGetNextFrame())!=null;){last?.Dispose();last=next;}
                    if(last==null)return;
                    Frames++;newest?.Dispose();newest=last;fresh=true;frameAt=Environment.TickCount64;
                    var size=new Size(last.ContentSize.Width,last.ContentSize.Height);
                    if(size!=poolSize && size.Width>0 && size.Height>0){
                        // The window has another size now. This frame is cut off, the next ones fit.
                        newest.Dispose();newest=null;poolSize=size;
                        from.Recreate(shared,DirectXPixelFormat.B8G8R8A8UIntNormalized,Buffers,new SizeInt32{Width=size.Width,Height=size.Height});
                    }
                }catch(Exception e) when(e is not OutOfMemoryException){newest=null;broken=e.GetType().Name;}
            }
        }
        string? broken;
        void Gone(GraphicsCaptureItem _,object __){lock(gate)broken??="closed";}

        public bool Look(LiveFrame into){
            if(!ordinary.Allowed(out var area))return false;
            if(Given==null && broken!=null)Give(broken);
            long now=Environment.TickCount64;
            if(Given==null){
                bool taken=false;
                try{taken=Take(into,area);}catch(Exception e) when(e is SharpGen.Runtime.SharpGenException or COMException or InvalidOperationException or ObjectDisposedException){Give(e.GetType().Name);}
                if(taken){
                    if(now-Math.Max(frameAt,checkedAt)>Check && !Agrees(into,area,now)){Give("no new pictures");return LookOrdinary(into);}
                    Newer++;return ordinary.Still(area);
                }
                if(Given==null && Frames==0 && now-startedAt>FirstWait)Give("no picture");
            }
            return LookOrdinary(into);
        }
        bool LookOrdinary(LiveFrame into){Ordinary++;return ordinary.Look(into);}
        bool Take(LiveFrame into,Rectangle area){
            lock(gate){
                // Only a frame of exactly this window size fits the places on the screen. A window that is partly off the screen is left to the other way.
                if(newest==null || context==null || device==null || poolSize!=area.Size)return false;
                if(readable==null || readableSize!=poolSize){
                    readable?.Dispose();readable=null;
                    readable=device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,(uint)poolSize.Width,(uint)poolSize.Height,1,1,BindFlags.None,ResourceUsage.Staging,CpuAccessFlags.Read));
                    readableSize=poolSize;fresh=true;
                }
                if(fresh){using var picture=TextureOf(newest.Surface);context.CopyResource(readable,picture);fresh=false;}
                into.Size(area.Width,area.Height);into.Origin=area.Location;
                var map=context.Map(readable,0,MapMode.Read,MapFlags.None);
                try{
                    for(int y=0;y<area.Height;y++)Marshal.Copy(map.DataPointer+(nint)(y*map.RowPitch),into.Pixels,y*area.Width*4,area.Width*4);
                }finally{context.Unmap(readable,0);}
                into.At=Environment.TickCount64;return true;
            }
        }
        /// <summary>No news for a while can mean that nothing changed, or that Windows stopped sending. A look the other way tells.</summary>
        bool Agrees(LiveFrame mine,Rectangle area,long now){
            checkedAt=now;compare??=new();
            if(!ordinary.Look(compare) || compare.Width!=mine.Width || compare.Height!=mine.Height)return true;
            int all=0,other=0;
            // Not the edge, because the border of Windows is there.
            for(int y=12;y<mine.Height-12;y+=Math.Max(1,mine.Height/40))for(int x=12;x<mine.Width-12;x+=Math.Max(1,mine.Width/40)){
                bool covered=false;foreach(var c in ordinary.Covers)covered|=c.Contains(area.X+x,area.Y+y);
                if(covered)continue;
                int o=(y*mine.Width+x)*4;all++;
                if(Math.Abs(mine.Pixels[o]-compare.Pixels[o])+Math.Abs(mine.Pixels[o+1]-compare.Pixels[o+1])+Math.Abs(mine.Pixels[o+2]-compare.Pixels[o+2])>60)other++;
            }
            // Once can be a change that happened just between the two.
            odd=other*20>all?odd+1:0;
            if(odd>0)checkedAt=now-Check+200;
            return odd<3;
        }
        void Give(string why){Given=why;Close();}
        void Close(){
            Direct3D11CaptureFramePool? oldPool;GraphicsCaptureSession? oldSession;
            lock(gate){
                closed=true;oldPool=pool;oldSession=session;pool=null;session=null;
                if(item!=null)item.Closed-=Gone;
                item=null;newest?.Dispose();newest=null;
            }
            // Outside the lock, because a frame that arrives right now waits for it.
            if(oldPool!=null)oldPool.FrameArrived-=Arrived;
            try{oldSession?.Dispose();}catch(Exception e) when(e is COMException or ObjectDisposedException){}
            try{oldPool?.Dispose();}catch(Exception e) when(e is COMException or ObjectDisposedException){}
            lock(gate){readable?.Dispose();readable=null;(shared as IDisposable)?.Dispose();shared=null;context?.Dispose();context=null;device?.Dispose();device=null;}
        }
        public IReadOnlyList<LiveControl>? Controls()=>ordinary.Controls();
        public bool Reaches(Point at)=>ordinary.Reaches(at);
        public bool Outside(Point at)=>ordinary.Outside(at);
        public bool? Writing()=>ordinary.Writing();
        public IReadOnlyList<LiveControl>? Under(Point at)=>ordinary.Under(at);
        public void Dispose(){Close();ordinary.Dispose();}

        // ---- What the older description of Windows that this program is built with doesn't name
        static unsafe GraphicsCaptureItem ItemFor(nint window){
            const string name="Windows.Graphics.Capture.GraphicsCaptureItem";
            Marshal.ThrowExceptionForHR(WindowsCreateString(name,name.Length,out nint text));
            nint factory=0,made=0;
            try{
                var interop=new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");var kind=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
                Marshal.ThrowExceptionForHR(RoGetActivationFactory(text,ref interop,out factory));
                var forWindow=(delegate* unmanaged[Stdcall]<nint,nint,Guid*,nint*,int>)(*(void***)factory)[3];
                Marshal.ThrowExceptionForHR(forWindow(factory,window,&kind,&made));
                return GraphicsCaptureItem.FromAbi(made);
            }finally{if(made!=0)Marshal.Release(made);if(factory!=0)Marshal.Release(factory);WindowsDeleteString(text);}
        }
        static unsafe ID3D11Texture2D TextureOf(IDirect3DSurface surface){
            nint known=MarshalInterface<IDirect3DSurface>.FromManaged(surface),access=0;
            try{
                var id=new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(known,in id,out access));
                var kind=typeof(ID3D11Texture2D).GUID;nint texture=0;
                var get=(delegate* unmanaged[Stdcall]<nint,Guid*,nint*,int>)(*(void***)access)[3];
                Marshal.ThrowExceptionForHR(get(access,&kind,&texture));
                return new(texture);
            }finally{if(access!=0)Marshal.Release(access);if(known!=0)Marshal.Release(known);}
        }
        // Windows 11 24H2 can hold pictures back to about 50 a second unless a shortest pause is named. Older versions don't know this setting.
        static unsafe void Quicker(GraphicsCaptureSession session){
            nint known=((IWinRTObject)session).NativeObject.ThisPtr;var id=new Guid("67C0EA62-1F85-5061-925A-239BE0AC09CB");
            if(Marshal.QueryInterface(known,in id,out nint five)<0)return;
            // After the six methods that every Windows object has: read it, then set it. Counted in steps of 100 ns.
            try{((delegate* unmanaged[Stdcall]<nint,long,int>)(*(void***)five)[7])(five,10_000);}finally{Marshal.Release(five);}
        }
        [DllImport("d3d11.dll",ExactSpelling=true)] static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi,out nint made);
        [DllImport("combase.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int WindowsCreateString(string text,int length,out nint made);
        [DllImport("combase.dll",ExactSpelling=true)] static extern int WindowsDeleteString(nint text);
        [DllImport("combase.dll",ExactSpelling=true)] static extern int RoGetActivationFactory(nint name,ref Guid id,out nint factory);
    }
}
