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
    static HashSet<Rectangle> partlyHidden=new();
    static long sampled;
    static int sampling,epoch;
    internal static int FrameRate=6;
    static readonly PanelCadence cadence=new();
    static readonly PanelTimings timings=new();
    internal static string FrameStatus{
        get{
            lock(frameGate){
                long last=sampled,now=Environment.TickCount64;
                string rate=cadence.Rate(now) is double hz?$"{hz:F1} Hz over 5 s":"measuring";
                string age=last==0?"no frame":$"age {now-last} ms";
                string duration=timings.P95() is long p95?$"capture p95 {p95} ms":"no capture timing";
                return $"Displays · {FrameRate} Hz target · {rate} · {timings.Published} sets · {timings.Skipped} skipped · {age} · {duration} · busy {timings.Busy} · expired {timings.Expired} · failures {timings.Failures}";
            }
        }
    }
    static void ClearFrames(){
        foreach(var b in panels.Values)b.Dispose();panels.Clear();
        foreach(var b in spare.Values)b.Dispose();spare.Clear();sampledLayout=[];partlyHidden=new();sampled=0;cadence.Reset();
    }
    internal static void DropPanels(){
        PanelReader.Clear();
        lock(frameGate){epoch++;ClearFrames();timings.Reset();}
        shadow?.Clear();
    }
    internal static void SamplePanels(CancellationToken ct){
        if(ct.IsCancellationRequested)return;
        if(Interlocked.Exchange(ref sampling,1)!=0){lock(frameGate){timings.SkipBusy();}return;}
        long started=Environment.TickCount64;
        int version=Volatile.Read(ref epoch);
        _=Task.Run(()=>{
            var fresh=new Dictionary<Rectangle,Bitmap>();
            try{
                var layout=Monitors();
                var before=ProtectedAreas();
                // Just started watching. The next set comes in a moment.
                if(UnsettledFor()>0){lock(frameGate){timings.SkipExpired();}return;}
                var unread=shadow?.Unread()??[];
                foreach(var display in layout){
                    if(ct.IsCancellationRequested || version!=Volatile.Read(ref epoch))return;
                    var a=display.Bounds;
                    if(fresh.ContainsKey(a))continue;
                    Bitmap b;
                    lock(frameGate){
                        if(!timings.CanCopy(Environment.TickCount64-started,version,epoch,ct.IsCancellationRequested))return;
                        b=spare.Remove(a,out var cached)?cached:new Bitmap(a.Width,a.Height,PixelFormat.Format32bppRgb);
                    }
                    fresh[a]=b;
                    using var g=Graphics.FromImage(b);
                    // Allocation and graphics setup can outlast the remaining budget.
                    lock(frameGate){
                        if(!timings.CanCopy(Environment.TickCount64-started,version,epoch,ct.IsCancellationRequested))return;
                    }
                    g.CopyFromScreen(a.Location,Point.Empty,a.Size);
                }
                // Black out protected windows before anything can use these pictures.
                var hidden=before.Concat(ProtectedAreas()).ToArray();
                unread=[..unread,..shadow?.Unread()??[]];
                var touched=new HashSet<Rectangle>();
                foreach(var (area,picture) in fresh){
                    var parts=ScreenMask.On(area,hidden);
                    if(parts.Length==0)continue;
                    using var g=Graphics.FromImage(picture);
                    Blacken(g,parts);touched.Add(area);
                }
                bool sameLayout=layout.SequenceEqual(Monitors());
                lock(frameGate){
                    if(ct.IsCancellationRequested || version!=epoch)return;
                    if(!sameLayout){
                        timings.SkipExpired();
                        ClearFrames();
                        return;
                    }
                    if(fresh.Count==0){timings.SkipExpired();return;}
                    long completed=Environment.TickCount64;
                    if(!timings.TryPublish(started,completed,sampled))return;
                    (spare,panels,fresh)=(panels,fresh,spare);sampledLayout=layout;sampled=started;partlyHidden=touched;
                    cadence.Record(completed);
                }
                shadow?.Observe(layout,version,unread);
            }catch(Exception){lock(frameGate){if(version==epoch){epoch++;ClearFrames();timings.Fail();}}}
            finally{foreach(var b in fresh.Values)b.Dispose();Volatile.Write(ref sampling,0);}
        });
    }
    // Returns true when a protected window was blacked out.
    static bool Latest(Graphics dc,Rectangle area,Monitor[] layout){
        lock(frameGate){
            if(CanReusePanels(sampledLayout,layout,Environment.TickCount64-sampled) && panels.TryGetValue(area,out var frame)){
                dc.DrawImageUnscaled(frame,0,0);return partlyHidden.Contains(area);
            }
        }
        HiddenCover.Settle();
        var before=SettledAreas();
        dc.CopyFromScreen(area.Location,Point.Empty,area.Size);
        var parts=ScreenMask.On(area,before.Concat(ProtectedAreas()));
        Blacken(dc,parts);
        return parts.Length>0;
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
