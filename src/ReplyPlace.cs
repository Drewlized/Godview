using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Decides where a reply goes. Screen pixels.
internal static class ReplyPlace{
    // One window, front to back. Avoid: private browsing, a protected app or a game.
    internal readonly record struct Cover(Rectangle Bounds,bool Avoid);
    // Only the window that is really seen at a spot counts.
    internal static bool Blocked(Rectangle r,IReadOnlyList<Cover> windows){
        const int across=6,down=4;
        for(int i=0;i<=across;i++)for(int j=0;j<=down;j++){
            var p=new Point(r.Left+(r.Width-1)*i/across,r.Top+(r.Height-1)*j/down);
            foreach(var w in windows)if(w.Bounds.Contains(p)){if(w.Avoid)return true;break;}
        }
        return false;
    }
    // Is there still a display with this room and this scaling?
    internal static bool Stands(Rectangle work,double scale,IEnumerable<(Rectangle Work,double Scale)> displays)=>displays.Any(d=>d.Work==work && d.Scale==scale);
    static long Overlap(Rectangle a,Rectangle b){var r=Rectangle.Intersect(a,b);return (long)r.Width*r.Height;}

    // Null means that there is no good place on this display. busy tells how much is
    // behind a place, from 0 to 10. spot is a place that the person chose. room is the part of
    // the width at the right that only the circle uses. The words are what is centered.
    internal static Rectangle? Choose(Rectangle work,Size size,double scale,Rectangle? about,IReadOnlyList<Rectangle> keepClear,IReadOnlyList<Cover> windows,Func<Rectangle,int>? busy=null,Func<Size,Point>? spot=null,int room=0){
        int S(double n)=>(int)Math.Round(n*scale);
        var area=Rectangle.Inflate(work,-S(ReplyStyle.Margin),-S(ReplyStyle.Margin));
        if(size.Width>area.Width || size.Height>area.Height)return null;
        var wanted=new List<(Point At,int Cost)>();
        if(spot!=null){
            // A place the person named counts more than anything else. When the small bar or the
            // thing it explains is there, the reply goes right next to it.
            var at=spot(new(size.Width-room,size.Height));wanted.Add((at,-100000));
            var there=new Rectangle(new(Math.Clamp(at.X,area.Left,area.Right-size.Width),Math.Clamp(at.Y,area.Top,area.Bottom-size.Height)),size);
            int gap=S(ReplyStyle.Away)/2;
            foreach(var k in about is {} thing?keepClear.Append(thing):keepClear)if(k.IntersectsWith(there))
                foreach(var p in new Point[]{new(there.X,k.Bottom+gap),new(there.X,k.Top-gap-size.Height),new(k.Right+gap,there.Y),new(k.Left-gap-size.Width,there.Y)})
                    wanted.Add((p,-90000+Math.Abs(p.X-there.X)+Math.Abs(p.Y-there.Y)));
        }
        void Add(int cost,params Point[] places){foreach(var p in places)wanted.Add((p,cost++));}
        if(about is {} a && a.IntersectsWith(work)){
            int gap=S(ReplyStyle.Away);
            int x=a.Left+a.Width/2-(size.Width-room)/2,y=a.Top+a.Height/2-size.Height/2;
            Add(-40,new(a.Right+gap,y),new(a.Left-gap-size.Width,y),new(x,a.Bottom+gap),new(x,a.Top-gap-size.Height),
                new(a.Right+gap,a.Bottom+gap),new(a.Left-gap-size.Width,a.Bottom+gap),new(a.Right+gap,a.Top-gap-size.Height),new(a.Left-gap-size.Width,a.Top-gap-size.Height));
        }
        int center=Center(work,size.Width-room),low=work.Bottom-S(ReplyStyle.Bottom)-size.Height;
        // The middle is left only for a place that is clearly calmer.
        Add(-6,new Point(center,low));
        Add(1,new(center,area.Top+S(60)),new(area.Right-size.Width,low),new(area.Left,low),
            new(area.Right-size.Width,area.Top+S(60)),new(area.Left,area.Top+S(60)),new(center,work.Top+(work.Height-size.Height)/2));
        Rectangle? best=null;long cost=long.MaxValue;
        for(int i=0;i<wanted.Count;i++){
            var p=new Point(Math.Clamp(wanted[i].At.X,area.Left,area.Right-size.Width),Math.Clamp(wanted[i].At.Y,area.Top,area.Bottom-size.Height));
            var r=new Rectangle(p,size);
            if(Blocked(r,windows))continue;
            long hit=keepClear.Sum(k=>Overlap(k,r));
            if(about is {} b)hit+=Overlap(b,r)*4;
            hit=hit*1000+wanted[i].Cost+(busy==null?0:3*busy(r));
            if(hit<cost){best=r;cost=hit;}
        }
        return best;
    }
    // A place in words: 0,0 is the top left corner and 1,1 the bottom right.
    internal static Func<Size,Point> At(Rectangle work,double scale,double x,double y){
        var area=Rectangle.Inflate(work,-(int)Math.Round(ReplyStyle.Margin*scale),-(int)Math.Round(ReplyStyle.Margin*scale));
        return size=>new(area.Left+(int)((area.Width-size.Width)*x),area.Top+(int)((area.Height-size.Height)*y));
    }
    internal static int Center(Rectangle work,int width)=>work.Left+(work.Width-width)/2;
    // When a streamed reply grows, its left edge stays where it is if it can.
    internal static Point Grow(Point at,Size size,Rectangle work,double scale){
        int m=(int)Math.Round(ReplyStyle.Margin*scale);
        return new(Math.Max(work.Left+m,Math.Min(at.X,work.Right-m-size.Width)),Math.Max(work.Top+m,Math.Min(at.Y,work.Bottom-m-size.Height)));
    }
    // From the edge of the plate to the edge of the ring, or null when they are close.
    internal static (Point Tail,Point Tip)? Arrow(Rectangle plate,Rectangle ring,double scale){
        var c=new Point(ring.Left+ring.Width/2,ring.Top+ring.Height/2);
        var from=new Point(Math.Clamp(c.X,plate.Left,plate.Right-1),Math.Clamp(c.Y,plate.Top,plate.Bottom-1));
        double dx=c.X-from.X,dy=c.Y-from.Y,d=Math.Sqrt(dx*dx+dy*dy),r=Math.Min(ring.Width,ring.Height)/2d;
        double start=5*scale,end=d-r-4*scale;
        if(end-start<14*scale)return null;
        Point On(double at)=>new((int)Math.Round(from.X+dx*at/d),(int)Math.Round(from.Y+dy*at/d));
        return (On(start),On(end));
    }
}

// How much there is to see at each spot of a display, from a small gray picture.
// Only used to find a calm spot for text without a background. Never kept.
internal sealed class ReplyBusy(byte[] gray,int width,int height,Rectangle display){
    internal int Level(Rectangle place){
        double sx=width/(double)display.Width,sy=height/(double)display.Height;
        int l=Math.Clamp((int)((place.Left-display.Left)*sx),0,width-1),r=Math.Clamp((int)((place.Right-display.Left)*sx),0,width-1);
        int t=Math.Clamp((int)((place.Top-display.Top)*sy),0,height-1),b=Math.Clamp((int)((place.Bottom-display.Top)*sy),0,height-1);
        long edges=0,all=0;
        for(int y=t;y<b;y++)for(int x=l;x<r;x++){
            int c=gray[y*width+x];all++;
            if(Math.Abs(c-gray[y*width+x+1])+Math.Abs(c-gray[(y+1)*width+x])>28)edges++;
        }
        return all==0?0:(int)Math.Min(10,Math.Ceiling(edges*40d/all));
    }
}
