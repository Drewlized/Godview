using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;

namespace DrewOrbit;
// Is the same icon there a second time, such as a star on every row? The pixels answer that better than the model does.
internal static partial class SmallIcon{
    // A picture as three bytes per point, row by row without gaps.
    internal readonly record struct Pixels(byte[] Data,int Width,int Height){
        internal int Grey(int x,int y){int i=(y*Width+x)*3;return (Data[i]*29+Data[i+1]*150+Data[i+2]*77)>>8;}
        internal int Apart(int x,int y,int u,int v){int i=(y*Width+x)*3,j=(v*Width+u)*3;return Math.Max(Math.Abs(Data[i]-Data[j]),Math.Max(Math.Abs(Data[i+1]-Data[j+1]),Math.Abs(Data[i+2]-Data[j+2])));}
    }
    // Alike is the same drawing. Close may be a relative of it, such as a file and a file with a plus.
    internal const double Alike=.94,Close=.80;
    // The icon drawn around this point, without what stands beside it. Empty when nothing small is drawn there.
    internal static Rectangle Drawn(Pixels p,Point at,int reach=20){
        var area=Rectangle.Intersect(new(at.X-reach,at.Y-reach,2*reach,2*reach),new(0,0,p.Width,p.Height));
        if(area.Width<8 || area.Height<8)return default;
        // The commonest colour is what the icon stands on.
        var ground=(from y in Enumerable.Range(area.Y,area.Height) from x in Enumerable.Range(area.X,area.Width) select new Point(x,y))
            .GroupBy(q=>{int i=(q.Y*p.Width+q.X)*3;return (p.Data[i]>>3,p.Data[i+1]>>3,p.Data[i+2]>>3);}).MaxBy(g=>g.Count())!.First();
        var ink=new bool[area.Width,area.Height];
        for(int y=0;y<area.Height;y++)for(int x=0;x<area.Width;x++)ink[x,y]=p.Apart(area.X+x,area.Y+y,ground.X,ground.Y)>28;
        Point? start=null;double best=12*12;
        for(int y=0;y<area.Height;y++)for(int x=0;x<area.Width;x++)if(ink[x,y]){
            double far=Math.Pow(area.X+x-at.X,2)+Math.Pow(area.Y+y-at.Y,2);if(far<best){best=far;start=new(x,y);}}
        if(start is not {} first)return default;
        // Strokes up to three points apart belong to the same icon.
        var todo=new Stack<Point>([first]);ink[first.X,first.Y]=false;int l=first.X,r=l,t=first.Y,b=t;
        while(todo.TryPop(out var q)){
            l=Math.Min(l,q.X);r=Math.Max(r,q.X);t=Math.Min(t,q.Y);b=Math.Max(b,q.Y);
            for(int y=Math.Max(0,q.Y-3);y<=Math.Min(area.Height-1,q.Y+3);y++)for(int x=Math.Max(0,q.X-3);x<=Math.Min(area.Width-1,q.X+3);x++)
                if(ink[x,y]){ink[x,y]=false;todo.Push(new(x,y));}
        }
        return r-l<5 && b-t<5?default:new(area.X+l,area.Y+t,r-l+1,b-t+1);
    }
    // The colour of its lines. A red dot and a green one have the same shape and are not the same icon.
    static (int A,int B) Tint(Pixels p,Rectangle box,bool[] line){
        long r=0,g=0,b=0;int n=0;
        for(int y=0;y<box.Height;y++)for(int x=0;x<box.Width;x++)if(line[y*box.Width+x]){int i=((box.Y+y)*p.Width+box.X+x)*3;b+=p.Data[i];g+=p.Data[i+1];r+=p.Data[i+2];n++;}
        return n==0?(0,0):((int)((r-g)/n),(int)((g-b)/n));
    }
    // Every other place with that drawing, also lighter, darker or inverted as on a selected row. Best first.
    // In another colour it is only close.
    internal static List<(Rectangle Box,double Same)> Copies(Pixels p,Rectangle icon){
        var found=new List<(Rectangle Box,double Same)>();
        // One point of ground around it, so that a plain square isn't found inside every larger area.
        var box=Rectangle.Intersect(Rectangle.Inflate(icon,1,1),new(0,0,p.Width,p.Height));
        if(icon.IsEmpty || box.Width>p.Width/2)return found;
        int w=box.Width,h=box.Height,n=w*h;var grey=new int[p.Width*p.Height];
        Parallel.For(0,p.Height,y=>{for(int x=0;x<p.Width;x++)grey[y*p.Width+x]=p.Grey(x,y);});
        var want=new int[n];for(int y=0;y<h;y++)for(int x=0;x<w;x++)want[y*w+x]=grey[(box.Y+y)*p.Width+box.X+x];
        double mean=want.Average(),spread=want.Sum(v=>(v-mean)*(v-mean));
        if(spread<n*25)return found;
        // The lines are what differs most from the corner.
        int ground=want[0],most=want.Max(v=>Math.Abs(v-ground));var line=want.Select(v=>Math.Abs(v-ground)*2>most).ToArray();var tint=Tint(p,box,line);
        // A quick look at the darkest and lightest points first. Most places fail that.
        var order=Enumerable.Range(0,n).OrderBy(i=>want[i]).ToArray();int few=Math.Min(12,n/4);
        var low=order[..few].Select(i=>i/w*p.Width+i%w).ToArray();var high=order[^few..].Select(i=>i/w*p.Width+i%w).ToArray();
        double gap=(high.Average(i=>grey[box.Y*p.Width+box.X+i])-low.Average(i=>grey[box.Y*p.Width+box.X+i]))*.35;
        var all=new List<(Rectangle Box,double Same)>[p.Height];
        Parallel.For(0,p.Height-h+1,y=>{
            for(int x=0;x<=p.Width-w;x++){
                int from=y*p.Width+x,sum=0;
                for(int i=0;i<few;i++)sum+=grey[from+high[i]]-grey[from+low[i]];
                if(Math.Abs(sum)<gap*few)continue;
                long s=0,ss=0,sw=0;
                for(int v=0;v<h;v++){int a=from+v*p.Width,c=v*w;for(int u=0;u<w;u++){int g=grey[a+u];s+=g;ss+=g*g;sw+=g*want[c+u];}}
                double here=ss-(double)s*s/n;if(here<=0)continue;
                double same=Math.Abs(sw-s*mean)/Math.Sqrt(here*spread);
                if(same>=Close)(all[y]??=[]).Add((new(x,y,w,h),same));
            }
        });
        foreach(var one in all.Where(a=>a!=null).SelectMany(a=>a).OrderByDescending(a=>a.Same)){
            if(Math.Abs(one.Box.X-box.X)<w*3/4 && Math.Abs(one.Box.Y-box.Y)<h*3/4)continue;
            if(found.Any(f=>Math.Abs(one.Box.X-f.Box.X)<w*3/4 && Math.Abs(one.Box.Y-f.Box.Y)<h*3/4))continue;
            var other=Tint(p,one.Box,line);
            bool coloured=Math.Abs(other.A-tint.A)>60 || Math.Abs(other.B-tint.B)>60;
            found.Add(coloured?(one.Box,Math.Min(one.Same,.9)):one);if(found.Count==60)break;
        }
        return found.OrderByDescending(f=>f.Same).ToList();
    }
}
