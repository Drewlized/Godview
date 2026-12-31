using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Which parts of the screen show a protected window. Rectangles only, so the
// rules can be checked without a desktop.
internal static class ScreenMask{
    // Solid is the part of a window that nothing behind it can show through. It
    // is empty when that is not certain.
    internal sealed record Pane(Rectangle Area,bool Guarded,Rectangle[] Solid);
    const int MostPieces=256;

    // Panes are listed from front to back.
    internal static Rectangle[] Hidden(IEnumerable<Pane> panes){
        var front=new List<Rectangle>();
        var hidden=new List<Rectangle>();
        foreach(var pane in panes){
            if(pane.Guarded)hidden.AddRange(Behind(pane.Area,front));
            front.AddRange(pane.Solid.Where(s=>s.Width>0 && s.Height>0));
        }
        return hidden.ToArray();
    }
    // A window's frame without its rounded corners.
    internal static Rectangle[] Rounded(Rectangle frame,int corner=12)=>
        [Rectangle.FromLTRB(frame.Left+corner,frame.Top+1,frame.Right-corner,frame.Bottom-1),
         Rectangle.FromLTRB(frame.Left+1,frame.Top+corner,frame.Right-1,frame.Bottom-corner)];
    // What is left of an area behind the windows in front of it. When that gets
    // too detailed, the whole area counts.
    internal static Rectangle[] Behind(Rectangle area,IEnumerable<Rectangle> front){
        if(area.Width<=0 || area.Height<=0)return [];
        var left=new List<Rectangle>{area};
        foreach(var f in front){
            left=left.SelectMany(r=>Without(r,f)).ToList();
            if(left.Count>MostPieces)return [area];
            if(left.Count==0)break;
        }
        return left.ToArray();
    }
    static IEnumerable<Rectangle> Without(Rectangle r,Rectangle cover){
        var c=Rectangle.Intersect(r,cover);
        if(c.Width<=0 || c.Height<=0){yield return r;yield break;}
        if(c.Top>r.Top)yield return Rectangle.FromLTRB(r.Left,r.Top,r.Right,c.Top);
        if(c.Bottom<r.Bottom)yield return Rectangle.FromLTRB(r.Left,c.Bottom,r.Right,r.Bottom);
        if(c.Left>r.Left)yield return Rectangle.FromLTRB(r.Left,c.Top,c.Left,c.Bottom);
        if(c.Right<r.Right)yield return Rectangle.FromLTRB(c.Right,c.Top,r.Right,c.Bottom);
    }
    // The hidden parts of one display, measured from its own top left corner.
    internal static Rectangle[] On(Rectangle display,IEnumerable<Rectangle> hidden)=>
        hidden.Select(r=>Rectangle.Intersect(display,r)).Where(r=>r.Width>0 && r.Height>0)
              .Select(r=>new Rectangle(r.X-display.X,r.Y-display.Y,r.Width,r.Height)).ToArray();
}
