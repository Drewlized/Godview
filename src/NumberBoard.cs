using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

public static partial class Desktop
{
    internal sealed record Choice(int Id,string Label,Rectangle Bounds);
    internal sealed record Board(IntPtr Window,Rectangle Area,string Title,object State,Choice[] Items)
    {
        internal int Pages=>(Items.Length+23)/24;
        internal Choice[] Page(int page)=>Items.Skip(page*24).Take(24).ToArray();
    }
    static readonly BoundedReader boards=new();
    // One deadline covers the wait and the worker. Null means the app did not answer.
    internal static Task<Board?> ReadNumbers(IntPtr h,CancellationToken token)=>
        boards.TryRead(stop=>NumberControls(h,stop),TimeSpan.FromSeconds(5),token);
    internal static Board NumberControls(IntPtr h,CancellationToken ct=default){
        Inspect(h,ct);
        var view=RequireView(h);
        var items=new List<Choice>();
        for(int i=0;i<view.Items.Count;i++){
            var item=view.Items[i];var r=item.Rect;
            if(item.Kind is not ("Button" or "Hyperlink" or "Edit" or "ComboBox" or "ListItem" or "MenuItem" or "TabItem" or "TreeItem" or "CheckBox" or "RadioButton" or "Image"))continue;
            var rect=new Rectangle((int)r.Left,(int)r.Top,(int)r.Width,(int)r.Height);
            if(!view.Bounds.Contains(rect.Left+rect.Width/2,rect.Top+rect.Height/2))continue;
            items.Add(new Choice(i+1,item.Label,rect));
        }
        if(items.Count==0)throw Error("No visible controls to number. Try describing what you see.");
        var sorted=items.OrderBy(c=>c.Bounds.Top/12).ThenBy(c=>c.Bounds.Left).ToArray();
        if(sorted.Length>24){
            var groups=sorted.GroupBy(c=>Math.Clamp((c.Bounds.Top-view.Bounds.Top)*6/Math.Max(1,view.Bounds.Height),0,5)).Select(x=>x.ToArray()).ToList();
            sorted=Enumerable.Range(0,sorted.Length).SelectMany(i=>groups.Where(g=>i<g.Length).Select(g=>g[i])).ToArray();
        }
        return new(h,view.Bounds,view.Title,view,sorted);
    }
    internal static bool BoardValid(Board b)=>Target(b.Window)==b.Window && Name(b.Window)==b.Title &&
        GetWindowRect(b.Window,out var r) && Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom)==b.Area && !IsIconic(b.Window);
    internal static bool GuideStillValid(Board board,Choice choice){
        try{
            var item=ResolveItem(board.Window,choice.Id.ToString(),0,0,board.State);
            if(item==null || !Unchanged(item) || !board.Items.Contains(choice))return false;
            var center=new Point(choice.Bounds.Left+choice.Bounds.Width/2,choice.Bounds.Top+choice.Bounds.Height/2);
            return Settled(()=>TopAt(center)==board.Window &&
                Receives(item.Element,center) && Unchanged(item) && BoardValid(board));
        }catch(InvalidOperationException){return false;}
        catch(System.Windows.Automation.ElementNotAvailableException){return false;}
        catch(System.Runtime.InteropServices.COMException){return false;}
    }
    internal static bool Choose(Board b,Choice c){
        if(!BoardValid(b) || !b.Items.Contains(c))throw Error("The window changed. Ask for numbers again.");
        lock(viewLock){generation++;current=(View)b.State;}
        var item=ResolveItem(b.Window,c.Id.ToString(),0,0,b.State);
        if(item==null || !Unchanged(item))throw Error("That control changed. Ask for numbers again.");
        if(item.Kind is "ListItem" or "TreeItem" && !item.Element.TryGetCurrentPattern(System.Windows.Automation.SelectionItemPattern.Pattern,out _))return false;
        if(item.Kind=="Image")return !LastingEffect(item.Label);
        if(item.Source!=BorrowedName.From.Own && BorrowedAsks((View)b.State,item))return false;
        return OrdinaryClick(item.Kind,item.Label,"click "+item.Label,true,item.Element.TryGetCurrentPattern(System.Windows.Automation.TogglePattern.Pattern,out _));
    }
}

internal sealed class NumberBoard:Forms.Form
{
    readonly Desktop.Choice[] items;
    readonly Rectangle area;
    protected override bool ShowWithoutActivation=>true;
    protected override Forms.CreateParams CreateParams{
        get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80|0x20|0x80000;return p;}
    }
    // Left out while Godview copies the screen, so the numbers never cover the page being read.
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);OwnOverlay.Add(Handle);}
    protected override void OnHandleDestroyed(EventArgs e){OwnOverlay.Remove(Handle);base.OnHandleDestroyed(e);}
    public NumberBoard(Desktop.Board board,int page){
        items=board.Page(page);area=board.Area;
        FormBorderStyle=Forms.FormBorderStyle.None;ShowInTaskbar=false;
        StartPosition=Forms.FormStartPosition.Manual;AutoScaleMode=Forms.AutoScaleMode.None;
        BackColor=TransparencyKey=Color.Magenta;TopMost=true;Bounds=area;
    }
    protected override void OnPaint(Forms.PaintEventArgs args){
        base.OnPaint(args);PaintLabels(args.Graphics,area,items,DeviceDpi);
    }
    internal static void PaintLabels(Graphics g,Rectangle area,Desktop.Choice[] items,int dpi){
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        float scale=Math.Clamp(dpi/96f,1,2);
        int size=(int)(24*scale);
        using var ink=new SolidBrush(Color.FromArgb(9,18,33));
        using var fill=new SolidBrush(Color.FromArgb(96,244,255));
        using var edge=new Pen(Color.FromArgb(13,47,76),2);
        using var link=new Pen(Color.FromArgb(85,200,227),2);
        using var font=new Font("Segoe UI",13*scale,FontStyle.Bold,GraphicsUnit.Pixel);
        using var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        var used=new List<Rectangle>();
        for(int i=0;i<items.Length;i++){
            var r=items[i].Bounds;
            int x=Math.Clamp(r.Left-area.Left,2,Math.Max(2,area.Width-size-2));
            int y=Math.Clamp(r.Top-area.Top-size/2,2,Math.Max(2,area.Height-size-2));
            var spot=new Rectangle(x,y,size,size);
            for(int offset=1;offset<36 && used.Any(p=>p.IntersectsWith(spot));offset++){
                int nx=x+(offset%6)*(size+2),ny=y+offset/6*(size+2);
                spot.Location=new Point(nx+size>=area.Width?Math.Max(2,2*x-nx):nx,ny+size>=area.Height?Math.Max(2,2*y-ny):ny);
            }
            if(spot.X!=x || spot.Y!=y)g.DrawLine(link,x,y+size/2,spot.X+size/2,spot.Y+size/2);
            used.Add(spot);
            g.FillEllipse(fill,spot);g.DrawEllipse(edge,spot);
            g.DrawString((i+1).ToString(),font,ink,spot,center);
        }
    }
}



