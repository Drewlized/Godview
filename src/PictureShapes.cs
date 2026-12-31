using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Buttons and boxes that an app draws without telling Windows about them. Works on brightness values
// and the words already read from the same picture. Nothing here reads a window or sends input.
internal static class PictureShapes
{
    internal readonly record struct Shape(Rectangle Box,string Words);
    internal sealed record Found(IReadOnlyList<Shape> Icons,IReadOnlyList<Shape> Boxes);
    internal const int Most=40;
    const int Edge=36;

    internal static Found Find(byte[] gray,int width,int height,IReadOnlyList<(string Text,RectangleF Box)> words){
        if(width<40 || height<40 || gray.Length!=width*height)return new([],[]);
        var ink=new bool[gray.Length];
        for(int y=0;y<height-1;y++)for(int x=0;x<width-1;x++){
            int i=y*width+x;
            ink[i]=Math.Abs(gray[i]-gray[i+1])+Math.Abs(gray[i]-gray[i+width])>=Edge;
        }
        var boxes=Fields(gray,ink,width,height,words);
        var icons=new List<Rectangle>();
        foreach(var part in Parts(ink,width,height)){
            if(part.Width is <10 or >72 || part.Height is <8 or >72 || part.Width>part.Height*3 || part.Height>part.Width*3)continue;
            // Letters are words, not icons.
            if(words.Any(w=>RectangleF.Intersect(w.Box,part) is {Width:>0,Height:>0} o && o.Width*o.Height>=part.Width*part.Height*.3f))continue;
            icons.Add(part);
        }
        // A frame and the drawing inside it are one button.
        var outer=icons.Where(i=>!icons.Any(o=>o!=i && o.Contains(i))).OrderBy(i=>i.Top/24).ThenBy(i=>i.Left).ToList();
        return new(outer.Take(Most).Select(i=>new Shape(i,Beside(words,i))).ToArray(),boxes);
    }

    // The closest words, as the only hint for what a drawing may mean.
    static string Beside(IReadOnlyList<(string Text,RectangleF Box)> words,Rectangle box){
        float Gap(RectangleF w)=>Math.Max(0,Math.Max(w.Left-box.Right,box.Left-w.Right))+Math.Max(0,Math.Max(w.Top-box.Bottom,box.Top-w.Bottom));
        var near=words.Where(w=>w.Text.Trim().Length>0 && Gap(w.Box)<=60).OrderBy(w=>Gap(w.Box)).FirstOrDefault();
        return near.Text==null?"":PictureSpot.Label(words,new(near.Box.Left+near.Box.Width/2,near.Box.Top+near.Box.Height/2));
    }

    // Groups of drawn pixels no more than two apart.
    static IEnumerable<Rectangle> Parts(bool[] ink,int width,int height){
        const int reach=2;
        var seen=new bool[ink.Length];
        var queue=new Queue<int>();
        for(int start=0;start<ink.Length;start++){
            if(!ink[start] || seen[start])continue;
            int left=start%width,right=left,top=start/width,bottom=top;
            seen[start]=true;queue.Enqueue(start);
            while(queue.Count>0){
                int at=queue.Dequeue(),x=at%width,y=at/width;
                left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                for(int dy=-reach;dy<=reach;dy++)for(int dx=-reach;dx<=reach;dx++){
                    int nx=x+dx,ny=y+dy;
                    if(nx<0 || ny<0 || nx>=width || ny>=height)continue;
                    int next=ny*width+nx;
                    if(ink[next] && !seen[next]){seen[next]=true;queue.Enqueue(next);}
                }
            }
            yield return Rectangle.FromLTRB(left,top,right+1,bottom+1);
        }
    }

    // A box to type in: a long upper and lower line of the same place, one text line apart, and little inside.
    static Shape[] Fields(byte[] gray,bool[] ink,int width,int height,IReadOnlyList<(string Text,RectangleF Box)> words){
        const int shortest=110;
        var runs=new List<(int Y,int Left,int Right)>();
        for(int y=0;y<height-1;y++){
            int start=-1;
            for(int x=0;x<width;x++){
                bool line=x<width-1 && Math.Abs(gray[y*width+x]-gray[(y+1)*width+x])>=Edge/3;
                if(line && start<0)start=x;
                if(!line && start>=0){if(x-start>=shortest && x-start<width*95/100)runs.Add((y,start,x));start=-1;}
            }
        }
        var found=new List<Shape>();
        foreach(var top in runs){
            var bottom=runs.FirstOrDefault(r=>r.Y-top.Y is >=20 and <=80 && Math.Abs(r.Left-top.Left)<=8 && Math.Abs(r.Right-top.Right)<=8);
            if(bottom==default)continue;
            var box=Rectangle.FromLTRB(top.Left,top.Y,top.Right,bottom.Y+1);
            if(found.Any(f=>Rectangle.Intersect(f.Box,box) is {Width:>0,Height:>0}))continue;
            int busy=0,area=0;
            for(int y=box.Top+4;y<box.Bottom-4;y++)for(int x=box.Left+box.Width/2;x<box.Right-4;x++){area++;if(ink[y*width+x])busy++;}
            // Text fields are empty towards their end. A row of text or a picture is not.
            if(area==0 || busy*100>area*4)continue;
            var inside=words.Where(w=>box.Contains((int)(w.Box.Left+w.Box.Width/2),(int)(w.Box.Top+w.Box.Height/2))).ToArray();
            string label=inside.Length>0?PictureSpot.Label(words,new(inside[0].Box.Left+1,inside[0].Box.Top+inside[0].Box.Height/2)):Beside(words,box);
            found.Add(new(box,label));
            if(found.Count==12)break;
        }
        return found.ToArray();
    }
}
