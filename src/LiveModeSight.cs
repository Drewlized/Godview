using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

/// <summary>A small copy of the window, one pixel for every block of <see cref="Block"/>. Three bytes a pixel.</summary>
internal sealed class SmallView
{
    internal const int Block=4;
    internal readonly int Width,Height;internal readonly byte[] Pixels;internal readonly long At;
    internal SmallView(LiveFrame f){
        Width=f.Width/Block;Height=f.Height/Block;Pixels=new byte[Width*Height*3];At=f.At;
        var from=f.Pixels;int stride=f.Width*4;
        for(int y=0,o=0;y<Height;y++)for(int x=0;x<Width;x++,o+=3){
            int b=0,g=0,r=0;
            // Four of the sixteen pixels are enough to smooth an edge.
            for(int j=1;j<Block;j+=2)for(int i=1;i<Block;i+=2){int p=(y*Block+j)*stride+(x*Block+i)*4;b+=from[p];g+=from[p+1];r+=from[p+2];}
            Pixels[o]=(byte)(b/4);Pixels[o+1]=(byte)(g/4);Pixels[o+2]=(byte)(r/4);
        }
    }
    /// <summary>How many pixels differ clearly, and the area they lie in.</summary>
    internal (int Count,Rectangle Area) Difference(SmallView other,int least=26){
        int count=0,left=Width,top=Height,right=-1,bottom=-1;
        for(int y=0,o=0;y<Height;y++)for(int x=0;x<Width;x++,o+=3){
            if(Math.Abs(Pixels[o]-other.Pixels[o])<least && Math.Abs(Pixels[o+1]-other.Pixels[o+1])<least && Math.Abs(Pixels[o+2]-other.Pixels[o+2])<least)continue;
            count++;if(x<left)left=x;if(x>right)right=x;if(y<top)top=y;if(y>bottom)bottom=y;
        }
        return (count,count==0?Rectangle.Empty:Rectangle.FromLTRB(left,top,right+1,bottom+1));
    }
}

/// <summary>Remembers what the window showed, one entry for every time the picture in it changed and stood still again.</summary>
internal sealed class PictureMemory
{
    internal sealed record Seen(SmallView View,long From);
    readonly List<Seen> seen=new();
    SmallView? before;long changedAt=-1;
    internal IReadOnlyList<Seen> All=>seen;
    internal bool Changing=>changedAt>=0;
    /// <summary>True when a new still picture was added.</summary>
    internal bool Look(SmallView now){
        if(before==null || seen.Count==0 || before.Width!=now.Width || before.Height!=now.Height){before=now;seen.Clear();seen.Add(new(now,now.At));return true;}
        int moved=now.Difference(before).Count;before=now;
        int all=now.Width*now.Height;
        // A blinking cursor or a progress bar is not a new picture.
        if(moved>all/60){if(changedAt<0)changedAt=now.At;return false;}
        if(changedAt<0)return false;
        long from=changedAt;changedAt=-1;
        if(now.Difference(seen[^1].View).Count<=all/60)return false;
        seen.Add(new(now,from));
        if(seen.Count>60)seen.RemoveAt(0);
        return true;
    }
    internal int At(long moment){for(int i=seen.Count-1;i>=0;i--)if(seen[i].From<=moment)return i;return -1;}
    /// <summary>Forget everything before this entry.</summary>
    internal void Forget(int before){if(before>0)seen.RemoveRange(0,Math.Min(before,seen.Count));}
}

/// <summary>Finds a picture seen earlier among several smaller or larger ones on the screen now.</summary>
internal static class PictureMatch
{
    const int W=36,H=24;
    /// <summary>
    /// Where one picture after another was shown. It leaves out frames, page numbers and progress marks around it, and
    /// moments when the whole page changed instead of the picture.
    /// </summary>
    internal static Rectangle Changing(IReadOnlyList<SmallView> views){
        var parts=new List<Rectangle>();
        for(int i=1;i<views.Count;i++)if(Dense(views[i],views[i-1]) is {IsEmpty:false} d)parts.Add(d);
        if(parts.Count==0)return Rectangle.Empty;
        // The same place again and again is where the pictures are. Two pictures that are partly alike give a smaller one.
        static bool Same(Rectangle a,Rectangle b)=>Math.Abs(a.Left-b.Left)<=4 && Math.Abs(a.Top-b.Top)<=4 && Math.Abs(a.Right-b.Right)<=4 && Math.Abs(a.Bottom-b.Bottom)<=4;
        return parts.Select(p=>parts.Where(o=>Same(p,o)).ToList()).OrderByDescending(g=>g.Count).ThenByDescending(g=>g[0].Width*g[0].Height).First().Aggregate(Rectangle.Union);
    }
    /// <summary>The rows and columns in which much of the picture changed.</summary>
    static Rectangle Dense(SmallView a,SmallView b){
        var columns=new int[a.Width];var rows=new int[a.Height];
        for(int y=0,o=0;y<a.Height;y++)for(int x=0;x<a.Width;x++,o+=3)
            if(Math.Abs(a.Pixels[o]-b.Pixels[o])>=26 || Math.Abs(a.Pixels[o+1]-b.Pixels[o+1])>=26 || Math.Abs(a.Pixels[o+2]-b.Pixels[o+2])>=26){columns[x]++;rows[y]++;}
        var (top,bottom)=Span(rows);var (left,right)=Span(columns);
        return right<=left || bottom<=top?Rectangle.Empty:Rectangle.FromLTRB(left,top,right,bottom);
        // The longest stretch without a gap. Small marks beside the picture are separate stretches.
        static (int From,int To) Span(int[] counts){
            int least=Math.Max(1,counts.Max()/8),best=0,at=0,from=0,gap=0;(int,int) result=(0,0);
            for(int i=0;i<=counts.Length;i++){
                if(i<counts.Length && counts[i]>=least){if(at==0)from=i;at=i-from+1;gap=0;}
                else if(at>0 && (++gap>2 || i==counts.Length)){if(at>best){best=at;result=(from,from+at);}at=0;gap=0;}
            }
            return result;
        }
    }
    static byte Pixel(LiveFrame f,double x,double y,int c)=>f.Pixels[(Math.Clamp((int)y,0,f.Height-1)*f.Width+Math.Clamp((int)x,0,f.Width-1))*4+c];
    /// <summary>The same for places in one picture: what differs between them, as fractions of their size.</summary>
    static RectangleF ChangingInside(LiveFrame f,IReadOnlyList<Rectangle> places){
        const int n=64;int left=n,top=n,right=-1,bottom=-1;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            bool differs=false;
            for(int k=1;k<places.Count && !differs;k++)for(int c=0;c<3 && !differs;c++)
                differs=Math.Abs(Pixel(f,places[0].X+(x+.5)*places[0].Width/n,places[0].Y+(y+.5)*places[0].Height/n,c)-Pixel(f,places[k].X+(x+.5)*places[k].Width/n,places[k].Y+(y+.5)*places[k].Height/n,c))>=26;
            if(!differs)continue;
            left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        return right<0?new(0,0,1,1):RectangleF.FromLTRB((float)left/n,(float)top/n,(right+1f)/n,(bottom+1f)/n);
    }
    /// <summary>Which place shows the picture. -1 when none is clearly the best.</summary>
    internal static int Find(SmallView view,Rectangle area,LiveFrame now,IReadOnlyList<Rectangle> places,out double[] far){
        var inside=ChangingInside(now,places);var a=area;
        far=places.Select(p=>{
            // The two cut-outs are never exactly alike. Slide and stretch one a little until they fit best.
            double best=255;(float X,float Y,float W,float H) at=(inside.X,inside.Y,inside.Width,inside.Height);
            foreach(float step in new[]{.05f,.025f,.012f})for(bool better=true;better;){
                better=false;var from=at;
                foreach(var (dx,dy,dw,dh) in new[]{(0,0,0,0),(1,0,0,0),(-1,0,0,0),(0,1,0,0),(0,-1,0,0),(0,0,1,0),(0,0,-1,0),(0,0,0,1),(0,0,0,-1),(-1,0,1,0),(1,0,-1,0),(0,-1,0,1),(0,1,0,-1)}){
                    var t=(from.X+dx*step,from.Y+dy*step,from.W+dw*step,from.H+dh*step);
                    if(Math.Abs(t.Item1-inside.X)>.15 || Math.Abs(t.Item2-inside.Y)>.15 || Math.Abs(t.Item3-inside.Width)>.2 || Math.Abs(t.Item4-inside.Height)>.2)continue;
                    double d=Far(p,new(t.Item1,t.Item2,t.Item3,t.Item4));
                    if(d<best-.05){best=d;at=t;better=true;}
                }
            }
            return best;
        }).ToArray();
        double Far(Rectangle p,RectangleF inside){
            double sum=0;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int o=(Math.Clamp((int)(a.Y+(y+.5)*a.Height/H),0,view.Height-1)*view.Width+Math.Clamp((int)(a.X+(x+.5)*a.Width/W),0,view.Width-1))*3;
                double px=p.X+(inside.X+inside.Width*(x+.5)/W)*p.Width,py=p.Y+(inside.Y+inside.Height*(y+.5)/H)*p.Height;
                for(int c=0;c<3;c++)sum+=Math.Abs(view.Pixels[o+c]-Pixel(now,px,py,c));
            }
            return sum/(W*H*3);
        }
        int best=0;for(int i=1;i<far.Length;i++)if(far[i]<far[best])best=i;
        var d=far;double second=Enumerable.Range(0,d.Length).Where(i=>i!=best).Select(i=>d[i]).DefaultIfEmpty(255).Min();
        return far[best]<30 && far[best]<second*.8?best:-1;
    }
}

/// <summary>
/// Keeps an eye on one of several lookalike objects that stand in a row and change places. It learns the places while
/// everything stands still. An object that leaves alone and comes back was shown to us: that is the one. When two leave
/// together, they change places. It says so when it can no longer be sure.
/// </summary>
internal sealed class LookalikeTracker
{
    const double Empty=.6,Full=.25;const long Memory=5000,Together=90;
    sealed class Spot(Rectangle place,bool[] solid,byte[] there,byte[] behind){
        internal readonly Rectangle Place=place;internal long OpenAt=-1;internal bool Refilled;internal double Gone;
        /// <summary>How much of the object is gone and shows what is behind it. Something passing in front doesn't count.</summary>
        internal double Missing(SmallView v){
            int all=0,gone=0;
            for(int y=0,i=0;y<Place.Height;y++)for(int x=0;x<Place.Width;x++,i++){
                if(!solid[i])continue;
                all++;int o=((Place.Y+y)*v.Width+Place.X+x)*3;
                bool Near(byte[] b)=>Math.Abs(v.Pixels[o]-b[i*3])<34 && Math.Abs(v.Pixels[o+1]-b[i*3+1])<34 && Math.Abs(v.Pixels[o+2]-b[i*3+2])<34;
                if(Near(behind) && !Near(there))gone++;
            }
            return all==0?0:(double)gone/all;
        }
    }
    readonly List<SmallView> recent=new();
    Spot[] spots=[];SmallView? before;int target=-1;long stillSince=-1,learned=-1,strange=-1,movedAt=-1;
    internal Action<string>? Note;
    /// <summary>Where the thing is now, in pixels of the small view. Null when it isn't known.</summary>
    internal Rectangle? Target=>target>=0?spots[target].Place:null;
    internal int Places=>spots.Length;
    internal bool Moving=>spots.Any(s=>s.OpenAt>=0);
    internal long MovedAt=>movedAt;
    /// <summary>How often two of them changed places so far.</summary>
    internal int Changes {get;private set;}
    /// <summary>Whether the object can be seen standing in its place right now.</summary>
    internal bool InPlace=>target>=0 && spots[target].Gone<Full;

    internal void Look(SmallView v){
        bool still=before!=null && before.Width==v.Width && before.Height==v.Height && v.Difference(before,14).Count<v.Width*v.Height/2500;
        before=v;
        if(!still)stillSince=-1;else if(stillSince<0)stillSince=v.At;
        Follow(v);
        if(!still || v.At-stillSince<50 || v.At-learned<90)return;
        learned=v.At;
        recent.RemoveAll(r=>v.At-r.At>Memory);recent.Add(v);
        bool fits=spots.Length>0 && spots.Count(s=>s.Gone<Full)>=spots.Length-1;
        if(fits)strange=-1;else if(strange<0)strange=v.At;
        var row=Row(v);
        if(row.Count<2 || fits && row.Count<=spots.Length || !fits && spots.Length>0 && v.At-strange<700 && row.Count<=spots.Length)return;
        spots=row.Select(r=>Learn(v,r)).ToArray();target=-1;strange=-1;
        Note?.Invoke($"{spots.Length} lookalikes at {string.Join(" ",row.Select(r=>r.X+r.Width/2))}");
        // It may have been shown a moment ago, before all of them could be seen.
        foreach(var r in recent){
            var gone=spots.Select(s=>s.Missing(r)).ToArray();
            if(gone.Count(g=>g>Empty)==1 && gone.Count(g=>g<Full)==gone.Length-1)Shown(Array.FindIndex(gone,g=>g>Empty));
        }
    }
    void Shown(int place){if(target!=place){target=place;Note?.Invoke($"it is under number {place+1}");}}
    void Follow(SmallView v){
        foreach(var s in spots){
            s.Gone=s.Missing(v);
            if(s.OpenAt<0 && s.Gone>Empty){s.OpenAt=v.At;s.Refilled=false;movedAt=v.At;}
            else if(s.OpenAt>=0){if(s.Gone<Full)s.Refilled=true;else if(s.Gone>Empty)s.Refilled=false;}
        }
        while(true){
            var back=spots.Where(s=>s.OpenAt>=0 && s.Refilled).ToList();
            if(back.Count==0)return;
            var first=back.MinBy(s=>s.OpenAt)!;
            var with=spots.Where(s=>s!=first && s.OpenAt>=0 && Math.Abs(s.OpenAt-first.OpenAt)<=Together).ToList();
            if(with.Any(s=>!s.Refilled) && v.At-first.OpenAt<4000)return; // Its partner is still on the way.
            int a=Array.IndexOf(spots,first);
            movedAt=v.At;
            if(with.Count==0)Shown(a);
            else if(with.Count==1){
                Changes++;
                int b=Array.IndexOf(spots,with[0]);
                if(target==a)target=b;else if(target==b)target=a;
                Note?.Invoke($"{a+1} and {b+1} changed places, it is under {target+1}");
            }
            else if(target<0 || first==spots[target] || with.Contains(spots[target])){target=-1;Note?.Invoke("too many moved at once, I lost it");}
            first.OpenAt=-1;foreach(var s in with)s.OpenAt=-1;
        }
    }
    static Spot Learn(SmallView v,Rectangle r){
        var solid=new bool[r.Width*r.Height];byte[] there=new byte[solid.Length*3],behind=new byte[solid.Length*3];
        for(int y=0,i=0;y<r.Height;y++){
            int left=((r.Y+y)*v.Width+Math.Max(0,r.X-2))*3,right=((r.Y+y)*v.Width+Math.Min(v.Width-1,r.Right+1))*3;
            for(int x=0;x<r.Width;x++,i++){
                int o=((r.Y+y)*v.Width+r.X+x)*3;bool differs=false;
                for(int c=0;c<3;c++){
                    there[i*3+c]=v.Pixels[o+c];
                    behind[i*3+c]=(byte)(v.Pixels[left+c]+(v.Pixels[right+c]-v.Pixels[left+c])*(x+1)/(r.Width+1));
                    differs|=Math.Abs(there[i*3+c]-behind[i*3+c])>=40;
                }
                solid[i]=differs;
            }
        }
        return new(r,solid,there,behind);
    }
    /// <summary>The largest group of equally big things that stand side by side at the same height.</summary>
    internal static List<Rectangle> Row(SmallView v){
        int w=v.Width,h=v.Height;var p=v.Pixels;
        // Surfaces first: neighbours with almost the same color belong together. Big surfaces are the background.
        var area=Fill((a,b)=>Math.Abs(p[a*3]-p[b*3])<=7 && Math.Abs(p[a*3+1]-p[b*3+1])<=7 && Math.Abs(p[a*3+2]-p[b*3+2])<=7,_=>true,out var sizes,out _);
        bool Back(int i)=>sizes[area[i]]>w*h/40;
        Fill((_,_)=>true,i=>!Back(i),out var counts,out var boxes);
        var things=boxes.Where((b,i)=>b.Width>=8 && b.Height>=8 && b.Width<w/5 && b.Height<h/2 && counts[i]>b.Width*b.Height/3).ToList();
        var best=new List<Rectangle>();
        foreach(var t in things){
            var same=things.Where(o=>Math.Abs(o.Width-t.Width)<=Math.Max(2,t.Width/7) && Math.Abs(o.Height-t.Height)<=Math.Max(2,t.Height/7) && Math.Abs(o.Y-t.Y)<=2).OrderBy(o=>o.X).ToList();
            if(same.Count>=2 && (same.Count*t.Height*t.Width>best.Sum(b=>b.Width*b.Height)))best=same;
        }
        return best;
        int[] Fill(Func<int,int,bool> join,Func<int,bool> take,out List<int> count,out List<Rectangle> box){
            var id=new int[w*h];Array.Fill(id,-1);count=[];box=[];var todo=new Stack<int>();
            for(int s=0;s<id.Length;s++){
                if(id[s]>=0 || !take(s))continue;
                int n=count.Count,c=0,l=w,t=h,r=0,b=0;id[s]=n;todo.Push(s);
                while(todo.Count>0){
                    int i=todo.Pop(),x=i%w,y=i/w;c++;l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
                    if(x>0)Try(i,i-1);if(x<w-1)Try(i,i+1);if(y>0)Try(i,i-w);if(y<h-1)Try(i,i+w);
                }
                count.Add(c);box.Add(Rectangle.FromLTRB(l,t,r+1,b+1));
                void Try(int from,int to){if(id[to]<0 && take(to) && join(from,to)){id[to]=n;todo.Push(to);}}
            }
            return id;
        }
    }
}
