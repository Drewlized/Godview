using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;
// Small icons get lost in a picture of a whole window. All of them side by side and enlarged, they don't.
internal static partial class SmallIcon{
    internal const int Cell=64,Shown=48,Columns=20,MostIcons=220;
    // Everything of icon size that is drawn in the window, by its edges, so any background will do.
    internal static List<Rectangle> Icons(Pixels p){
        int w=p.Width,h=p.Height;var edge=new bool[w*h];
        for(int y=1;y<h;y++)for(int x=1;x<w;x++)if(p.Apart(x,y,x-1,y)>30 || p.Apart(x,y,x,y-1)>30)edge[y*w+x]=true;
        var found=new List<Rectangle>();var todo=new Stack<int>();
        for(int start=0;start<edge.Length;start++){
            if(!edge[start])continue;
            edge[start]=false;todo.Push(start);int l=w,r=0,t=h,b=0;
            while(todo.TryPop(out int q)){
                int qx=q%w,qy=q/w;l=Math.Min(l,qx);r=Math.Max(r,qx);t=Math.Min(t,qy);b=Math.Max(b,qy);
                // Strokes up to three points apart belong together, as in Drawn. Letters of a word do, too, and make it too wide for an icon.
                for(int y=Math.Max(0,qy-3);y<=Math.Min(h-1,qy+3);y++)for(int x=Math.Max(0,qx-3);x<=Math.Min(w-1,qx+3);x++)
                    if(edge[y*w+x]){edge[y*w+x]=false;todo.Push(y*w+x);}
            }
            // The edge on the right and below lies one point outside.
            var box=Rectangle.FromLTRB(l,t,Math.Max(l+1,r),Math.Max(t+1,b));
            if(Math.Max(box.Width,box.Height) is >=9 and <=56 && Math.Min(box.Width,box.Height)>=3 && box.Width<=box.Height*2.4)found.Add(box);
        }
        // The same drawing is shown once. Its copies are found afterwards.
        var seen=new HashSet<string>();
        return found.Where(f=>seen.Add(Print(p,f))).OrderBy(f=>f.Top/24).ThenBy(f=>f.Left).Take(MostIcons).ToList();
    }
    static string Print(Pixels p,Rectangle box){
        var hash=new HashCode();
        for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++)hash.Add(p.Grey(x,y)>>2);
        return $"{box.Width} {box.Height} {hash.ToHashCode()}";
    }
    internal static Size SheetSize(int icons)=>new(Columns*Cell,Math.Max(4,(icons+Columns-1)/Columns)*Cell);
    // Where the icon with this number goes, and which one lies under an answer from 0 to 1000.
    internal static Rectangle OnSheet(int number,Rectangle icon){
        double times=Math.Min(3,(double)Shown/Math.Max(icon.Width,icon.Height));int w=Math.Max(1,(int)(icon.Width*times)),h=Math.Max(1,(int)(icon.Height*times));
        return new(number%Columns*Cell+(Cell-w)/2,number/Columns*Cell+(Cell-h)/2,w,h);
    }
    internal static int Under((int X,int Y) at,int icons){
        var size=SheetSize(icons);int number=Math.Min(size.Height-1,at.Y*size.Height/1000)/Cell*Columns+Math.Min(size.Width-1,at.X*size.Width/1000)/Cell;
        return number<icons?number:-1;
    }
}
