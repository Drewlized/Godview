using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace DrewOrbit;

// Windows' own live view of one display (Desktop Duplication). Windows says which places changed and wakes this thread
// only then. The picture itself stays on the graphics card: it is given back unread. So a still screen costs nothing.
// One thread opens, asks and closes it.
internal sealed class ScreenFeed:IDisposable{
    internal enum Now{Still,Changed,Pointer,Lost}
    readonly ID3D11Device device;readonly IDXGIOutputDuplication view;
    RawRect[] dirty=new RawRect[64];OutduplMoveRect[] moved=new OutduplMoveRect[16];
    internal Rectangle Display{get;}

    ScreenFeed(ID3D11Device device,IDXGIOutputDuplication view,Rectangle display){this.device=device;this.view=view;Display=display;}

    // The card that drives this display. A laptop can have two, and Windows refuses the other one.
    internal static ScreenFeed Open(Rectangle display){
        using var factory=DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for(uint a=0;factory.EnumAdapters1(a,out var adapter).Success;a++)using(adapter)
            for(uint o=0;adapter.EnumOutputs(o,out var output).Success;o++)using(output){
                var r=output.Description.DesktopCoordinates;
                if(!output.Description.AttachedToDesktop || Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom)!=display)continue;
                D3D11.D3D11CreateDevice(adapter,DriverType.Unknown,DeviceCreationFlags.None,[FeatureLevel.Level_11_0,FeatureLevel.Level_10_0],out ID3D11Device? device).CheckError();
                try{using var one=output.QueryInterface<IDXGIOutput1>();return new(device!,one.DuplicateOutput(device!),display);}
                catch{device!.Dispose();throw;}
            }
        throw new InvalidOperationException("No graphics card shows that display.");
    }

    // Waits until something changed, up to the given time. Places are display-local and may be a little too large.
    // Shown is when Windows put it on the screen, in Stopwatch ticks.
    internal Now Wait(int ms,List<Rectangle> places,out long shown){
        places.Clear();shown=0;
        var result=view.AcquireNextFrame((uint)Math.Max(0,ms),out var frame,out var picture);
        if(result==Vortice.DXGI.ResultCode.WaitTimeout)return Now.Still;
        if(result.Failure)return Now.Lost;
        try{
            if(frame.LastPresentTime==0)return Now.Pointer; // Only the mouse moved.
            shown=frame.LastPresentTime;
            if(frame.TotalMetadataBufferSize==0){places.Add(new(Point.Empty,Display.Size));return Now.Changed;}
            if(!Moves(places) || !Dirty(places)){places.Clear();places.Add(new(Point.Empty,Display.Size));}
            return places.Count>0?Now.Changed:Now.Still;
        }finally{picture?.Dispose();view.ReleaseFrame();}
    }
    unsafe bool Dirty(List<Rectangle> places){
        for(int round=0;round<2;round++){
            var got=view.GetFrameDirtyRects((uint)(dirty.Length*sizeof(RawRect)),dirty,out uint bytes);
            if(got.Success){for(int i=0;i<bytes/sizeof(RawRect);i++)Add(dirty[i]);return true;}
            if(got!=Vortice.DXGI.ResultCode.MoreData)return false;
            dirty=new RawRect[bytes/sizeof(RawRect)+16];
        }
        return false;
        void Add(RawRect r)=>places.Add(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));
    }
    // What was pushed along, such as a page that scrolls. Where it came from was overwritten or is listed as changed.
    unsafe bool Moves(List<Rectangle> places){
        for(int round=0;round<2;round++){
            var got=view.GetFrameMoveRects((uint)(moved.Length*sizeof(OutduplMoveRect)),moved,out uint bytes);
            if(got.Success){
                for(int i=0;i<bytes/sizeof(OutduplMoveRect);i++){var r=moved[i].DestinationRect;places.Add(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));}
                return true;
            }
            if(got!=Vortice.DXGI.ResultCode.MoreData)return false;
            moved=new OutduplMoveRect[bytes/sizeof(OutduplMoveRect)+8];
        }
        return false;
    }
    public void Dispose(){view.Dispose();device.Dispose();}
}
