using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
namespace DrewOrbit;
// Drawn with real transparency. A form with one see-through color mixes that pink into every soft edge, which showed as red lines around the arrow.
internal sealed class GuideOverlay:LabelSurface{
    readonly Point tip;
    readonly string title;
    readonly double scale;
    readonly Rectangle place;
    Rectangle display;double displayScale;
    // False when its display is gone, or has another size now.
    internal bool Stands=>Forms.Screen.AllScreens.Any(s=>s.Bounds==display) && ScaleAt(display)==displayScale;
    readonly Forms.Timer timer=new(){Interval=9500};
    // Left out while Godview copies the screen, so the arrow is never read back as part of the page.
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);OwnOverlay.Add(Handle);}
    protected override void OnHandleDestroyed(EventArgs e){OwnOverlay.Remove(Handle);base.OnHandleDestroyed(e);}
    internal static GuideOverlay? Create(Rectangle r,string label){
        var screens=Forms.Screen.AllScreens;
        var (p,on)=GuideLayout.Aim(r,screens.Select(s=>s.Bounds).ToArray());
        if(on<0)return null;
        var screen=screens[on];
        // A display with too little room for the larger arrow gets the small one.
        double scale=LabelSurface.ScaleAt(screen.Bounds),real=scale;
        var frame=GuideLayout.Frame(p,screen.WorkingArea,screen.Bounds,scale);
        if(frame.IsEmpty && scale>1)frame=GuideLayout.Frame(p,screen.WorkingArea,screen.Bounds,scale=1);
        return frame.IsEmpty?null:new GuideOverlay(frame,p,label,scale){display=screen.Bounds,displayScale=real};
    }
    GuideOverlay(Rectangle frame,Point p,string label,double scale){
        this.scale=scale;
        Bounds=place=frame;
        tip=new(p.X-frame.Left,p.Y-frame.Top);title=label;
        timer.Tick+=(_,_)=>Close();timer.Start();
    }
    // Close as soon as the page scrolls or the window moves, so the arrow never
    // points at something else. A slow app cannot hold it past the timer.
    protected override void OnShown(EventArgs e){base.OnShown(e);_=Follow(new(place.X+tip.X,place.Y+tip.Y));}
    internal static Bitmap Picture(Size size,Point tip,string title,double scale){
        var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Draw(g,tip,title,size,scale);
        return image;
    }
    internal new void Show(){
        using var image=Picture(place.Size,tip,title,scale);
        if(!ShowGlyph(image,place.Location))Close();
    }
    // Position and size are set above. The size Windows suggests on another display would undo them.
    protected override void WndProc(ref Forms.Message m){
        if(m.Msg==0x02E0){m.Result=0;return;}
        base.WndProc(ref m);
    }
    async Task Follow(Point target){
        try{
            var watch=await Task.Run(()=>GuideWatch.Begin(target));
            int moved=0;
            while(watch!=null && !IsDisposed){
                await Task.Delay(moved>0?100:300);
                if(IsDisposed)return;
                // One odd answer can be a redraw. Two in a row mean it moved.
                moved=await Task.Run(watch.Moved)?moved+1:0;
                if(moved<2)continue;
                if(!IsDisposed)Close();
                return;
            }
        }catch(Exception ex){System.Diagnostics.Trace.WriteLine("Guide arrow watch ended: "+ex.GetType().Name);}
    }
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    internal static void Draw(Graphics g,Point tip,string title,Size? size=null,double scale=1){
        int S(int length)=>GuideLayout.At(scale,length);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var frame=size??new Size(450,200);
        if(frame.Width<S(120) || frame.Height<S(160))return;
        var plate=GuideLayout.Plate(tip,frame,scale);
        int x=plate.X,y=plate.Y,w=plate.Width;
        using var font=new Font("Segoe UI",S(14),FontStyle.Bold,GraphicsUnit.Pixel);
        var start=new Point(x+w/2,y+S(20));
        var end=new Point(tip.X,tip.Y+(tip.Y>=frame.Height/2?-S(8):S(8)));
        // One shape with a dark rim that follows the head too.
        using(var arrow=new GraphicsPath()){
            double far=Math.Max(1,Math.Sqrt(Math.Pow(end.X-start.X,2)+Math.Pow(end.Y-start.Y,2))),dx=(end.X-start.X)/far,dy=(end.Y-start.Y)/far;
            PointF At(double back,double side)=>new((float)(end.X-dx*back*scale-dy*side*scale),(float)(end.Y-dy*back*scale+dx*side*scale));
            double tail=far/scale;
            arrow.AddPolygon([At(0,0),At(17,9),At(14,2.2),At(tail,2.2),At(tail,-2.2),At(14,-2.2),At(17,-9)]);
            using var rim=new Pen(Color.FromArgb(10,17,37),(float)(5*scale)){LineJoin=LineJoin.Round};
            using var fill=new SolidBrush(Color.FromArgb(85,239,254));
            g.DrawPath(rim,arrow);g.FillPath(fill,arrow);
        }
        using var path=new GraphicsPath();
        int round=S(40);path.AddArc(x,y,round,round,90,180);path.AddArc(x+w-round,y,round,round,270,180);path.CloseFigure();
        using var bg=new LinearGradientBrush(new Point(x,y),new Point(x+w,y),Color.FromArgb(8,44,62),Color.FromArgb(40,21,75));
        using var edge=new Pen(Color.Aqua,S(2));g.FillPath(bg,path);g.DrawPath(edge,path);
        using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(title,font,Brushes.White,new RectangleF(x+S(10),y,w-S(20),S(40)),fmt);
    }
}
public static partial class Desktop{
    internal static string? GuideLabel(string q){
        var m=Regex.Match(q,@"^(?:(?:please|can you|could you|orbit) )*(?:point (?:me )?(?:to|at|out)|highlight|show me where(?: to click| i should click)?|where (?:do i|can i|should i) click|where is)(?: (?:to|on|for|the|a|find|open|enable|turn on))*\b\s*(.*)$");
        if(!m.Success)return null;
        var name=m.Groups[1].Value;
        if(q.StartsWith("where is ") && !Regex.IsMatch(name,@"\b(button|menu|option|icon|tab|link|field|setting|control)\b"))return null;
        return DirectLabel("click "+name);
    }
}
public partial class Popup{
    string? teachTarget,missedName;
    long missedAt;
    GuideOverlay? guideArrow;
    void HideGuide(){guideArrow?.Close();guideArrow=null;}
    async Task<string> PointGuide(string label,IntPtr h,CancellationToken ct){
        HideGuide();
        if(label.Length<2)return "What should I point at?";
        var board=await Desktop.ReadNumbers(h,ct);
        ct.ThrowIfCancellationRequested();
        if(board==null)return "I couldn’t list the controls in time. Please try again.";
        if(!Desktop.BoardValid(board))return "The window changed. Ask again.";
        var match=Desktop.MatchGuide(board.Items,label,
            check ? null : ()=>Lessons.Mine.Suggest(label,board.Items.Select(c=>c.Label).ToArray()));
        // Several fit: an arrow can't do harm, so it goes to the best one.
        match??=await Task.Run(()=>Desktop.BestGuide(board,label),ct);
        if(match==null){missedName=label;missedAt=Now;return "I can’t see “"+label+"” in this window.";}
        bool fresh=await Task.Run(()=>Desktop.GuideStillValid(board,match),ct)
            .WaitAsync(TimeSpan.FromSeconds(4),ct); // Looking for a free spot can take 1.6 of them.
        ct.ThrowIfCancellationRequested();
        if(!fresh || !Desktop.BoardValid(board))return Desktop.BoardValid(board)?await Task.Run(()=>Desktop.Covering(h,new Point(match.Bounds.Left+match.Bounds.Width/2,match.Bounds.Top+match.Bounds.Height/2)),ct).WaitAsync(TimeSpan.FromSeconds(2),ct):"The window changed. Ask again.";
        guideArrow=GuideOverlay.Create(match.Bounds,match.Label);
        if(guideArrow==null)return "I found "+match.Label+" but couldn’t fit an arrow on that display.";
        guideArrow.Show();replyAbout=match.Bounds;
        return "I marked "+match.Label+" with an arrow.";
    }
}
