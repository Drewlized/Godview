using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Interop;
using F=System.Windows.Forms;

namespace DrewOrbit;

public static partial class Desktop{
    internal sealed record ReplyScreen(int Number,string Device,Rectangle Bounds,Rectangle Work,double Scale);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll",EntryPoint="GetWindowRect")] static extern bool ReplyRect(IntPtr h,out ReplyBox r);
    [StructLayout(LayoutKind.Sequential)] struct ReplyBox{public int L,T,R,B;}
    // Asked for each time. Null when the display went away meanwhile.
    static ReplyScreen? On(Monitor m)=>DockArea.At(new(m.Bounds.Left+m.Bounds.Width/2,m.Bounds.Top+m.Bounds.Height/2)) is {} now && now.Bounds==m.Bounds?
        new(m.Number,m.Device,m.Bounds,now.Work,now.Scale):null;
    internal static Rectangle? ReplyBoxOf(IntPtr h)=>ReplyRect(h,out var r) && r.R>r.L && r.B>r.T?Rectangle.FromLTRB(r.L,r.T,r.R,r.B):null;
    internal static ReplyScreen[] ReplyScreens()=>Monitors().Select(On).OfType<ReplyScreen>().ToArray();
    internal static ReplyScreen? ReplyScreenOf(IntPtr h){
        try{return h==0 || IsIconic(h)?null:Dominant(Monitors(),Bounds(h)) is {} m?On(m):null;}catch(InvalidOperationException){return null;}
    }
    // Throws with a plain question when the words fit no single display.
    internal static ReplyScreen? NamedScreen(string words,string? here){
        var all=Monitors();
        return SelectMonitor(words,all,all.FirstOrDefault(m=>m.Device==here)) is {} m?On(m):null;
    }
    static readonly Regex privateTitle=new(@"\binprivate\b|\bincognito\b|\bprivate browsing\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // The one place that decides this for the reply. Titles miss some private
    // windows, such as a page in Chrome, so the shared check adds what it found.
    internal static bool ReplyPrivate(IntPtr h)=>!Viewable(h) || Browser(h) && (privateTitle.IsMatch(Name(h)) || KnownPrivate(h));
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to,int x,int y,int w,int h,IntPtr from,int sx,int sy,int sw,int sh,uint how);
    [DllImport("user32.dll",EntryPoint="GetDC")] static extern IntPtr ScreenDC(IntPtr h);
    [DllImport("user32.dll",EntryPoint="ReleaseDC")] static extern int FreeDC(IntPtr h,IntPtr dc);
    // How busy each part of a display looks. Null when Windows gives no picture.
    internal static ReplyBusy? LookOver(Rectangle work){
        int w=Math.Max(1,work.Width/4),h=Math.Max(1,work.Height/4);
        using var small=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(small)){
            IntPtr from=ScreenDC(0),to=g.GetHdc();
            try{if(from==0 || !StretchBlt(to,0,0,w,h,from,work.X,work.Y,work.Width,work.Height,0x00CC0020))return null;}
            finally{g.ReleaseHdc(to);if(from!=0)FreeDC(0,from);}
        }
        var data=small.LockBits(new(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        try{
            var row=new byte[w*4];var gray=new byte[w*h];
            for(int y=0;y<h;y++){
                Marshal.Copy(data.Scan0+y*data.Stride,row,0,row.Length);
                for(int x=0;x<w;x++)gray[y*w+x]=(byte)((row[4*x]+2*row[4*x+1]+row[4*x+2])/4);
            }
            return new(gray,w,h,work);
        }finally{small.UnlockBits(data);}
    }
    // Front to back. A reply stays off private windows, protected apps and games.
    internal static ReplyPlace.Cover[] ReplyCovers(bool overGames=false){
        var front=GetForegroundWindow();
        bool asked=SHQueryUserNotificationState(out int state)==0;
        var list=new List<ReplyPlace.Cover>();
        foreach(var h in Windows()){
            if(IsIconic(h) || !ReplyRect(h,out var r) || r.R<=r.L || r.B<=r.T)continue;
            var box=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
            // 3: a game owns the display. 2: something fills it. That can also be a video or slides.
            bool game=!overGames && asked && h==front && (state==3 || state==2 && F.Screen.FromHandle(h).Bounds==box && !Watching(h));
            list.Add(new(box,game || ReplyPrivate(h)));
        }
        return [..list];
    }
    static bool Watching(IntPtr h){
        if(Browser(h))return true;
        try{GetWindowThreadProcessId(h,out uint pid);return ProcessName(pid) is "vlc" or "mpv" or "powerpnt" or "applicationframehost" or "acrord32" or "acrobat" or "mpc-hc64" or "wmplayer";}
        catch(Exception e) when(e is ArgumentException or InvalidOperationException or Win32Exception){return false;}
    }
    internal static bool StillThere(Pointing point)=>
        Viewable(point.Window) && !ReplyPrivate(point.Window) && Name(point.Window)==point.Title &&
        ReplyRect(point.Window,out var r) && Rectangle.FromLTRB(r.L,r.T,r.R,r.B).Contains(point.Cursor) && GetAncestor(WindowFromPoint(point.Cursor),2)==point.Window;
}

// Connects the floating reply to the rest: when it shows, on which display, and
// what it points at.
public partial class Popup{
    FloatingReply? floating;
    bool replyReady;
    readonly ReplyHome replyHome=new();
    Rectangle? replyAbout;                // What the answer is about, on the screen.
    Desktop.Pointing? replyPoint;         // The same, when the person pointed at it.
    Desktop.Pointing? ringWatch;
    bool replyWhere;                      // "Where is …" gets the arrow alone, without a ring.

    // Beside the small bar and beside the open window alike. The window also keeps the full text.
    bool FloatAllowed=>!check && !fieldMode && !standby && mode!=4 && !modal && IsVisible;
    // Returns false when the words should be shown the usual way.
    bool FloatReply(string words,bool sample=false){
        if(!sample && (!FloatAllowed || cardReview || SmallBar.Progress(words)))return false;
        try{
            if(Scene() is not {} scene)return false;
            floating??=NewFloating();
            (floating.Style,floating.Speed,floating.TextSize)=(replyChoice.Style,replyChoice.Speed,replyChoice.Size);
            if(!floating.Show(words,scene,sample))return false;
            if(scene.Ring!=null && replyPoint is {} point && ringWatch!=point)_=WatchRing(point);
            floatingWords?.Hide();stepWords?.Clear();
            if(!guarding)_=KeepOffPrivate();
            replyScene=scene;
            if(!sample)Remember(words,scene.Work);
            return true;
        }catch(Exception e) when(e is InvalidOperationException or Win32Exception or ExternalException or ArgumentException){
            Trace.WriteLine("Floating reply unavailable: "+e.GetType().Name);
            EndReply();return false;
        }
    }
    // A private window or a game that comes to the front later must not stay covered.
    bool guarding;
    async Task KeepOffPrivate(){
        guarding=true;nint front=0;
        try{
            while(floating is {Visible:true} reply){
                await Task.Delay(400);
                bool talks=TalksToGodview;
                var covers=await Task.Run(()=>{
                    nint now=Desktop.Target(0);
                    if(now!=front){front=now;Desktop.CheckPrivate();}
                    return Desktop.ReplyCovers(talks);
                });
                if(floating==reply && reply.Where is {} box && ReplyPlace.Blocked(box,covers))reply.Drop();
            }
        }catch(Exception e) when(e is InvalidOperationException or Win32Exception or ExternalException or ArgumentException){Trace.WriteLine("Reply guard ended: "+e.GetType().Name);}
        finally{guarding=false;}
    }
    FloatingReply NewFloating(){
        if(!replyReady){replyReady=true;Closed+=(_,_)=>EndReply();}
        return new(()=>mode!=2);
    }
    static Point Middle(Rectangle r)=>new(r.Left+r.Width/2,r.Top+r.Height/2);
    List<Rectangle> SeenBar(){
        var seen=new List<Rectangle>();
        if(!mini || !Pill.IsVisible)return seen;
        foreach(var part in Pill.Children.OfType<System.Windows.FrameworkElement>()){
            if(!part.IsVisible || part.ActualWidth<1 || part.ActualHeight<1)continue;
            var a=part.PointToScreen(new(0,0));var z=part.PointToScreen(new(part.ActualWidth,part.ActualHeight));
            seen.Add(Rectangle.FromLTRB((int)a.X,(int)a.Y,(int)Math.Ceiling(z.X),(int)Math.Ceiling(z.Y)));
        }
        return seen;
    }
    FloatingReply.Scene? Scene(string? on=null){
        var screens=Desktop.ReplyScreens();
        Desktop.ReplyScreen? Named(string? device)=>screens.FirstOrDefault(s=>s.Device==device);
        // Words about a drawing that has gone point at nothing.
        if(replyPoint is {} p && !Desktop.StillThere(p)){replyPoint=null;replyAbout=null;}
        Rectangle? about=replyAbout;
        var asked=Named(on)??Named(replyHome.Once)??Named(replyHome.Home);
        var place=asked??(about is {} a && GuideLayout.Aim(a,screens.Select(s=>s.Bounds).ToArray()).Display is >=0 and var seenOn?screens[seenOn]:null)??
            Named(Desktop.ReplyScreenOf(Desktop.Target(previous))?.Device)??screens.FirstOrDefault(s=>s.Bounds==F.Screen.PrimaryScreen?.Bounds);
        if(place==null)return null;
        ReplyPlace.Cover[] covers=[..quietDisplays.Select(q=>new ReplyPlace.Cover(q,true)),..Desktop.ReplyCovers(TalksToGodview)];
        var clear=new List<Rectangle>();
        nint own=new WindowInteropHelper(this).Handle;
        Rectangle? bar=own!=0 && IsVisible?Desktop.ReplyBoxOf(own):null;
        // The small bar's window is mostly see-through. Only what is seen counts.
        if(bar is {} b){var seen=SeenBar();if(seen.Count>0)clear.AddRange(seen);else clear.Add(b);}
        if(stepWords?.Where is {} step)clear.Add(step);
        if(guideArrow is {IsDisposed:false} guide)clear.Add(guide.Bounds);
        // A drawing over most of the display leaves no "beside".
        if(about is {} r && (long)r.Width*r.Height>(long)place.Work.Width*place.Work.Height*2/5)about=null;
        // On a named display, or beside the thing. Without a wish, any display will do.
        foreach(var s in asked!=null?[place]:screens.OrderBy(s=>s==place?0:1).ToArray()){
            var beside=about is {} t && t.IntersectsWith(s.Work)?about:null;
            var probe=new Size((int)(220*s.Scale*replyChoice.Size),(int)(34*s.Scale*replyChoice.Size));
            if(ReplyPlace.Choose(s.Work,probe,s.Scale,beside,clear,covers)==null)continue;
            return new(s.Work,s.Scale,beside,[..clear],covers,
                replyPoint!=null?replyAbout:null,Busy(s.Work,covers),ArrowOnly:replyWhere);
        }
        return null;
    }
    // Text without a background goes where little is behind it. The picture is a small
    // gray one, taken only when a reply starts, and it is dropped right after.
    Func<Rectangle,int>? Busy(Rectangle work,ReplyPlace.Cover[] covers){
        if(replyChoice.Style.Plate.A>0 || covers.Any(c=>c.Avoid && c.Bounds.IntersectsWith(work)))return null;
        ReplyBusy? seen=null;bool tried=false;
        return place=>{
            if(!tried){tried=true;seen=Desktop.LookOver(work);}
            return seen?.Level(place)??0;
        };
    }
    // Stop, an interruption or a new turn: the writing ends at once and is wiped away.
    void CutReply(){floating?.Stop();stepWords?.Stop();ringWatch=null;}
    // Stop also takes back an open question about the reply.
    void DropReplyAsk(){replyHome.Forget();askedColor=0;lastFloat=null;}
    // The window opened over the words. It shows the same answer, so they make way.
    void MakeWay(){
        if(!mini && floating?.Where is {} words && Desktop.ReplyBoxOf(new WindowInteropHelper(this).Handle) is {} own && own.IntersectsWith(words))EndReply();
    }
    void EndReply(){var old=floating;floating=null;ringWatch=null;old?.Dispose();}
    void NewReplyTurn(){Desktop.CheckPrivate();replyActed=replyChanged=replyTold=false;replyHome.NewTurn();replyAbout=null;replyPoint=null;ringWatch=null;replyWhere=false;floating?.Clear();stepWords?.Clear();}
    void PointReply(string q,Desktop.Pointing? point){
        if(!VisualMemory.AskAboutPoint(q) || point==null || Now-point.At>10000)return;
        replyPoint=point;replyWhere=false;
        int size=(int)(DrewOrbit.ReplyStyle.Target*2*LabelSurface.ScaleAt(F.Screen.FromPoint(point.Cursor).Bounds));
        replyAbout=new(point.Cursor.X-size/2,point.Cursor.Y-size/2,size,size);
    }
    // The ring goes away when the page scrolls or the window moves.
    async Task WatchRing(Desktop.Pointing point){
        ringWatch=point;
        void Remove(){if(ringWatch==point){ringWatch=null;replyPoint=null;replyAbout=null;floating?.DropMarks();}}
        try{
            var watch=await Task.Run(()=>GuideWatch.Begin(point.Cursor));int moved=0;
            while(ringWatch==point && floating?.Visible==true){
                await Task.Delay(moved>0?100:300);
                if(ringWatch!=point)return;
                bool gone=!Desktop.StillThere(point) || watch!=null && await Task.Run(watch.Moved);
                moved=gone?moved+1:0;
                if(moved>=2){Remove();return;}
            }
            if(ringWatch==point)ringWatch=null;
        }catch(Exception e){
            Trace.WriteLine("Ring watch ended: "+e.GetType().Name);
            try{Remove();}catch(Exception x) when(x is InvalidOperationException or ExternalException){}
        }
    }

    // "Go to monitor 1", also with something to do there.
    string? ReplyPlaceTurn(ref string q)=>replyHome.Turn(ref q,()=>Desktop.ReplyScreens().Select(s=>new ReplyHome.Screen(s.Number,s.Device,s.Bounds)).ToArray(),
        words=>Desktop.NamedScreen(words,Here())?.Device,Desktop.DisplayQuestion,Now,()=>F.Screen.FromPoint(F.Cursor.Position).DeviceName);
    string? Here()=>replyHome.Home??Desktop.ReplyScreenOf(Desktop.Target(previous))?.Device;
}
