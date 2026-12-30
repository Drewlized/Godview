using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;
public static partial class Desktop{
    static readonly object frameGate=new();
    static Dictionary<Rectangle,Bitmap> panels=new();
    static Dictionary<Rectangle,Bitmap> spare=new();
    static Monitor[] sampledLayout=[];
    static long sampled;
    static int sampling,epoch,skipped,frames;
    internal static int FrameRate=6;
    internal static string FrameStatus=>$"{FrameRate} Hz target · {frames} sets · {skipped} skipped · age {(sampled==0?-1:Environment.TickCount64-sampled)} ms";
    internal static void DropPanels(){
        PanelReader.Clear();
        lock(frameGate){epoch++;foreach(var b in panels.Values)b.Dispose();panels.Clear();foreach(var b in spare.Values)b.Dispose();spare.Clear();sampledLayout=[];sampled=0;}
    }
    internal static void SamplePanels(CancellationToken ct){
        if(Interlocked.Exchange(ref sampling,1)!=0){Interlocked.Increment(ref skipped);return;}
        long started=Environment.TickCount64;
        int version=Volatile.Read(ref epoch);
        _=Task.Run(()=>{
            var fresh=new Dictionary<Rectangle,Bitmap>();
            try{
                var layout=Monitors();
                foreach(var display in layout){
                    if(ct.IsCancellationRequested || version!=Volatile.Read(ref epoch))return;
                    var a=display.Bounds;
                    if(fresh.ContainsKey(a))continue;
                    Bitmap b;
                    lock(frameGate){b=spare.Remove(a,out var cached)?cached:new Bitmap(a.Width,a.Height,PixelFormat.Format32bppRgb);}
                    fresh[a]=b;
                    using var g=Graphics.FromImage(b);
                    g.CopyFromScreen(a.Location,Point.Empty,a.Size);
                }
                lock(frameGate){
                    if(ct.IsCancellationRequested || version!=epoch)return;
                    if(Environment.TickCount64-started>450 || started<=sampled){skipped++;return;}
                    (spare,panels,fresh)=(panels,fresh,spare);sampledLayout=layout;sampled=started;frames++;
                }
            }catch(Exception){DropPanels();}
            finally{foreach(var b in fresh.Values)b.Dispose();Volatile.Write(ref sampling,0);}
        });
    }
    internal static bool CopyPanelSet(Monitor[] selected,Bitmap?[] images,Monitor[] layout,
        IReadOnlyDictionary<Rectangle,Bitmap> source,long age,CancellationToken token){
        if(age is <0 or >=375 || !selected.All(m=>layout.Contains(m) && source.ContainsKey(m.Bounds)))return false;
        for(int i=0;i<selected.Length;i++){
            token.ThrowIfCancellationRequested();
            var area=selected[i].Bounds;
            images[i]=source[area].Clone(new Rectangle(Point.Empty,area.Size),PixelFormat.Format32bppRgb);
        }
        return true;
    }
    // Snapshot every requested panel from the same published sample, or acquire
    // the entire set afresh. No OCR or resizing runs under the capture lock.
    static void CaptureSet(Monitor[] selected,Bitmap?[] images,Action<Graphics,Rectangle>? draw,int version,CancellationToken token){
        if(draw==null){
            lock(frameGate){
                if(version!=epoch)throw Error("Display capture stopped. Ask again.");
                if(sampled!=0 && CopyPanelSet(selected,images,sampledLayout,panels,Environment.TickCount64-sampled,token))return;
            }
        }
        for(int i=0;i<selected.Length;i++){
            token.ThrowIfCancellationRequested();
            if(draw==null && version!=Volatile.Read(ref epoch))throw Error("Display capture stopped. Ask again.");
            var area=selected[i].Bounds;
            var image=images[i]=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb);
            using var dc=Graphics.FromImage(image);
            if(draw!=null)draw(dc,area);
            else dc.CopyFromScreen(area.Location,Point.Empty,area.Size);
        }
    }
    internal static IntPtr AtCursor(IntPtr fallback){
        if(!GetCursorPos(out var p))return fallback;
        var h=GetAncestor(WindowFromPoint(p),2);
        return Viewable(h)?h:fallback;
    }
    internal static string PointerInfo(){
        if(!GetCursorPos(out var p))return "";
        var m=Monitors().FirstOrDefault(s=>s.Bounds.Contains(p));
        return m==null?"":$"Mouse on Display {m.Number}, local pixel ({p.X-m.Bounds.X},{p.Y-m.Bounds.Y}) from top left.";
    }
}
