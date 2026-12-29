using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
namespace DrewOrbit;
internal sealed class GuideOverlay:Forms.Form{
    readonly Point tip;
    readonly string title;
    readonly Forms.Timer timer=new(){Interval=9500};
    protected override bool ShowWithoutActivation=>true;
    protected override Forms.CreateParams CreateParams{
        get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80|0x20|0x80000;return p;}
    }
    internal GuideOverlay(Rectangle r,string label){
        var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
        var a=Forms.Screen.FromPoint(p).WorkingArea;
        FormBorderStyle=Forms.FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=Forms.FormStartPosition.Manual;AutoScaleMode=Forms.AutoScaleMode.None;
        BackColor=TransparencyKey=Color.Magenta;DoubleBuffered=true;
        Bounds=new Rectangle(Math.Clamp(p.X-225,a.X,a.Right-450),Math.Clamp(p.Y-100,a.Y,a.Bottom-200),450,200);
        tip=new(p.X-Left,p.Y-Top);title=label.Length>41?label[..40]+"…":label;
        timer.Tick+=(_,_)=>Close();timer.Start();
    }
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    internal static void Draw(Graphics g,Point tip,string title){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int x=Math.Clamp(tip.X-132,6,180),y=tip.Y>=100?10:148;
        using var font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        using var line=new Pen(Color.FromArgb(85,239,254),4);
        using var cap=new AdjustableArrowCap(4,5);
        line.CustomEndCap=cap;
        using var shadow=new Pen(Color.FromArgb(10,17,37),8);
        var start=new Point(x+132,y+20);
        var end=new Point(tip.X,tip.Y+(tip.Y>=100?-8:8));
        g.DrawLine(shadow,start,end);g.DrawLine(line,start,end);
        using var path=new GraphicsPath();
        path.AddArc(x,y,40,40,90,180);path.AddArc(x+224,y,40,40,270,180);path.CloseFigure();
        using var bg=new LinearGradientBrush(new Point(x,y),new Point(x+264,y),Color.FromArgb(8,44,62),Color.FromArgb(40,21,75));
        using var edge=new Pen(Color.Aqua,2);g.FillPath(bg,path);g.DrawPath(edge,path);
        using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(title,font,Brushes.White,new RectangleF(x+10,y,244,40),fmt);
    }
    protected override void OnPaint(Forms.PaintEventArgs e)=>Draw(e.Graphics,tip,title);
}
public static partial class Desktop{
    internal static string? GuideLabel(string q){
        var m=Regex.Match(q,@"^(?:(?:please|can you|could you|orbit) )*(?:point (?:me )?(?:to|at|out)|highlight|show me where(?: to click| i should click)?|where (?:do i|can i|should i) click|where is)(?: (?:to|on|for|the|a|find|open|enable|turn on))*\b\s*(.*)$");
        if(!m.Success)return null;
        var name=m.Groups[1].Value;
        if(q.StartsWith("where is ") && !Regex.IsMatch(name,@"\b(button|menu|option|icon|tab|link|field|setting|control)\b"))return null;
        return DirectLabel("click "+name);
    }
    internal static Choice? MatchGuide(Choice[] items,string name){
        var ranked=items.Select(x=>(x,n:LabelScore(name,x.Label))).Where(x=>x.n>0).OrderByDescending(x=>x.n).Take(2).ToArray();
        return ranked.Length==0 || ranked.Length>1 && ranked[0].n==ranked[1].n?null:ranked[0].x;
    }
}
public partial class Popup{
    string? teachTarget;
    GuideOverlay? guideArrow;
    void HideGuide(){guideArrow?.Close();guideArrow=null;}
    async Task<string> PointGuide(string label,IntPtr h,CancellationToken ct){
        HideGuide();
        if(label.Length<2)return await Numbers("show numbers",h,ct);
        var board=await Task.Run(()=>Desktop.NumberControls(h),ct).WaitAsync(TimeSpan.FromSeconds(5),ct);
        var match=Desktop.MatchGuide(board.Items,label);
        ct.ThrowIfCancellationRequested();
        if(!Desktop.BoardValid(board))return "The window changed. Ask again.";
        if(match==null && !check && Lessons.Mine.Suggest(label,board.Items.Select(c=>c.Label).ToArray()) is string prior)
            match=Desktop.MatchGuide(board.Items,prior);
        if(match==null){
            var msg=await Numbers("show numbers",h,ct);teachTarget=label;return msg;
        }
        guideArrow=new GuideOverlay(match.Bounds,match.Label);guideArrow.Show();
        return "I marked "+match.Label+" with an arrow.";
    }
}
