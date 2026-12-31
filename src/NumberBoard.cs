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
        internal const int PerPage=60;
        internal int Pages=>(Items.Length+PerPage-1)/PerPage;
        internal Choice[] Page(int page)=>Items.Skip(page*PerPage).Take(PerPage).ToArray();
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
            if(item.Kind is not ("Button" or "Hyperlink" or "Edit" or "ComboBox" or "ListItem" or "MenuItem" or "TabItem" or "TreeItem" or "CheckBox" or "RadioButton" or "SplitButton" or "Image"))continue;
            var rect=new Rectangle((int)r.Left,(int)r.Top,(int)r.Width,(int)r.Height);
            if(!view.Bounds.Contains(rect.Left+rect.Width/2,rect.Top+rect.Height/2))continue;
            items.Add(new Choice(i+1,item.Label,rect));
        }
        if(items.Count==0)throw Error("No visible controls to number. Try describing what you see.");
        items=NumberWords.Worth(items.Select(c=>(view.Items[c.Id-1].Kind,c.Bounds)).ToArray()).Select(i=>items[i]).ToList();
        var sorted=items.OrderBy(c=>c.Bounds.Top/12).ThenBy(c=>c.Bounds.Left).ToArray();
        if(sorted.Length>Board.PerPage){
            var groups=sorted.GroupBy(c=>Math.Clamp((c.Bounds.Top-view.Bounds.Top)*6/Math.Max(1,view.Bounds.Height),0,5)).Select(x=>x.ToArray()).ToList();
            sorted=Enumerable.Range(0,sorted.Length).SelectMany(i=>groups.Where(g=>i<g.Length).Select(g=>g[i])).Chunk(Board.PerPage)
                .SelectMany(page=>page.OrderBy(c=>c.Bounds.Top/12).ThenBy(c=>c.Bounds.Left)).ToArray(); // On each page they count in reading order.
        }
        return new(h,view.Bounds,view.Title,view,sorted);
    }
    internal static bool BoardValid(Board b)=>Target(b.Window)==b.Window && Name(b.Window)==b.Title &&
        GetWindowRect(b.Window,out var r) && Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom)==b.Area && !IsIconic(b.Window);
    internal static bool GuideStillValid(Board board,Choice choice){
        try{
            var item=ResolveItem(board.Window,choice.Id.ToString(),0,0,board.State);
            if(item==null || !Unchanged(item) || !board.Items.Contains(choice))return false;
            var center=ActionPoint(item.Element);
            return Settled(()=>TopAt(center)==board.Window &&
                Receives(item.Element,center) && Unchanged(item) && BoardValid(board));
        }catch(InvalidOperationException){return false;}
        catch(System.Windows.Automation.ElementNotAvailableException){return false;}
        catch(System.Runtime.InteropServices.COMException){return false;}
    }
    static Item Chosen(Board b,Choice c){
        if(!BoardValid(b) || !b.Items.Contains(c))throw Error("The window changed. Ask for numbers again.");
        lock(viewLock){generation++;current=(View)b.State;}
        var item=ResolveItem(b.Window,c.Id.ToString(),0,0,b.State);
        return item!=null && Unchanged(item)?item:throw Error("That control changed. Ask for numbers again.");
    }
    /// <summary>Goes back to what was read when the numbers were shown. Throws when that control isn't the same any more.</summary>
    internal static void UseBoard(Board b,Choice c)=>Chosen(b,c);
    internal static bool Choose(Board b,Choice c){
        var item=Chosen(b,c);
        if(item.Kind is "ListItem" or "TreeItem" && !item.Element.TryGetCurrentPattern(System.Windows.Automation.SelectionItemPattern.Pattern,out _))return false;
        if(item.Kind=="Image")return !LastingEffect(item.Label);
        if(item.Source!=BorrowedName.From.Own && BorrowedAsks((View)b.State,item))return false;
        return OrdinaryClick(item.Kind,item.Label,"click "+item.Label,true,item.Element.TryGetCurrentPattern(System.Windows.Automation.TogglePattern.Pattern,out _));
    }
}

/// <summary>Small quiet numbers beside the controls, black with white digits. No boxes and no lines around anything.
/// LabelSurface keeps them out of screen copies and lets clicks and the keyboard through.</summary>
internal sealed class NumberBoard:LabelSurface
{
    readonly Desktop.Choice[] items;
    readonly Rectangle area;
    readonly int first;
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);OwnOverlay.Add(Handle);}
    protected override void OnHandleDestroyed(EventArgs e){OwnOverlay.Remove(Handle);base.OnHandleDestroyed(e);}
    public NumberBoard(Desktop.Board board,int page){
        Text="Godview numbers";
        items=board.Page(page);area=board.Area;first=page*Desktop.Board.PerPage+1;
    }
    // Position and size are set in Show. The size Windows suggests on another display would undo them.
    protected override void WndProc(ref Forms.Message m){
        if(m.Msg==0x02E0){m.Result=0;return;}
        base.WndProc(ref m);
    }
    internal new void Show(){
        if(area.Width<=0 || area.Height<=0)return;
        // Every number has the size of the display it stands on. A window can reach over two.
        using var image=Picture(area,items,first,ScaleAt);
        ShowGlyph(image,area.Location);
    }
    internal static Bitmap Picture(Rectangle area,Desktop.Choice[] items,int first,Func<Rectangle,double> scaleAt){
        var image=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var scales=items.Select(c=>Math.Clamp(scaleAt(c.Bounds),1,4)).ToArray();
        var spots=NumberWords.Spots(area,items.Select(c=>c.Bounds).ToArray(),i=>Chip((first+i).ToString().Length,scales[i]));
        using var black=new SolidBrush(Color.FromArgb(235,0,0,0));using var white=new SolidBrush(Color.White);using var edge=new Pen(Color.FromArgb(43,255,255,255));
        using var center=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip};
        for(int i=0;i<items.Length;i++){
            var spot=spots[i];spot.Offset(-area.Left,-area.Top);
            using var font=new Font("Segoe UI Semibold",(float)(12*scales[i]),FontStyle.Regular,GraphicsUnit.Pixel);
            using var shape=new System.Drawing.Drawing2D.GraphicsPath();
            int d=Math.Max(2,(int)(8*scales[i]));var r=new Rectangle(spot.X,spot.Y,spot.Width-1,spot.Height-1);
            shape.AddArc(r.X,r.Y,d,d,180,90);shape.AddArc(r.Right-d,r.Y,d,d,270,90);shape.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);shape.AddArc(r.X,r.Bottom-d,d,d,90,90);shape.CloseFigure();
            g.FillPath(black,shape);
            g.DrawPath(edge,shape); // The same faint edge as GODVIEW's other labels, so it can be seen on black.
            g.DrawString((first+i).ToString(),font,white,spot,center);
        }
        return image;
    }
    internal static Size Chip(int digits,double scale)=>new((int)Math.Round((9+7*digits)*scale),(int)Math.Round(17*scale));
}
