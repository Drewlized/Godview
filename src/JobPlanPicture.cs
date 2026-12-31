using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace DrewOrbit;

/// <summary>Finds the thing on a plain background, so that it can be cut out. A photo with things everywhere is left alone.</summary>
internal static class JobPicture
{
    /// <summary>The usual names of colors, by hue. Shades of one color count together.</summary>
    internal static string Called(Color c){
        float h=c.GetHue(),s=c.GetSaturation(),l=c.GetBrightness();
        if(l<.16)return "black";if(l>.93)return "white";if(s<.16)return "gray";
        return h switch{<15 or >=345=>"red",<42=>l<.4?"brown":"orange",<68=>"yellow",<165=>"green",<260=>"blue",<295=>"purple",_=>l>.6?"pink":"purple"};
    }
    static string Same(string color)=>color.ToLowerInvariant() switch{"grey"=>"gray","violet"=>"purple","golden" or "gold"=>"yellow","navy" or "turquoise" or "cyan"=>"blue",var c=>c};
    internal static bool Known(string color)=>Same(color) is "black" or "white" or "gray" or "red" or "brown" or "orange" or "yellow" or "green" or "blue" or "purple" or "pink";
    /// <summary>The part of the picture with the thing. Null with the reason when it isn't clear.</summary>
    internal static Rectangle? Find(int width,int height,Func<int,int,Color> at,string color,out string why){
        why="";color=Same(color);
        int step=Math.Max(1,Math.Max(width,height)/400),w=(width+step-1)/step,h=(height+step-1)/step;
        var dots=new Color[w,h];for(int x=0;x<w;x++)for(int y=0;y<h;y++)dots[x,y]=at(Math.Min(width-1,x*step),Math.Min(height-1,y*step));
        static int Off(Color a,Color b)=>a.A<30 && b.A<30?0:Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
        var rim=new List<Color>();for(int x=0;x<w;x++){rim.Add(dots[x,0]);rim.Add(dots[x,h-1]);}for(int y=0;y<h;y++){rim.Add(dots[0,y]);rim.Add(dots[w-1,y]);}
        var back=rim.GroupBy(c=>(c.R/12,c.G/12,c.B/12,c.A/64)).OrderByDescending(g=>g.Count()).First().First();
        if(rim.Count(c=>Off(c,back)<=36)<rim.Count*.8){why="The background of this picture isn’t plain, and I can only cut things out of a plain one. I changed nothing.";return null;}
        // Parts that lie two dots apart belong together, such as a wheel under a car.
        var part=new int[w,h];var found=new List<(Rectangle Box,int Dots,int Match)>();
        for(int x0=0;x0<w;x0++)for(int y0=0;y0<h;y0++){
            if(part[x0,y0]!=0 || Off(dots[x0,y0],back)<=36)continue;
            int l=x0,r=x0,t=y0,b=y0,n=0,match=0,id=found.Count+1;var todo=new Stack<(int X,int Y)>();todo.Push((x0,y0));part[x0,y0]=id;
            while(todo.Count>0){
                var (x,y)=todo.Pop();n++;l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);if(color!="" && Called(dots[x,y])==color)match++;
                for(int dx=-2;dx<=2;dx++)for(int dy=-2;dy<=2;dy++){int i=x+dx,j=y+dy;if(i>=0 && j>=0 && i<w && j<h && part[i,j]==0 && Off(dots[i,j],back)>36){part[i,j]=id;todo.Push((i,j));}}
            }
            found.Add((Rectangle.FromLTRB(l,t,r+1,b+1),n,match));
        }
        var things=found.Where(f=>f.Dots>=Math.Max(12,w*h/4000)).ToArray();
        if(color!="")things=[..things.Where(f=>f.Match>=f.Dots*.3)];
        if(things.Length==0){why=color==""?"I can’t find a single thing in this picture. I changed nothing.":$"I can’t find anything {color} by itself in this picture. I changed nothing.";return null;}
        var best=things.OrderByDescending(f=>f.Dots).ToArray();
        if(best.Length>1 && best[1].Dots>best[0].Dots*.3){why=$"There is more than one {(color==""?"":color+" ")}thing in this picture, so I can’t tell which one you mean. I changed nothing.";return null;}
        int edge=step+Math.Max(4,Math.Max(width,height)/200);var box=best[0].Box;
        var area=Rectangle.FromLTRB(Math.Max(0,box.Left*step-edge),Math.Max(0,box.Top*step-edge),Math.Min(width,box.Right*step+edge),Math.Min(height,box.Bottom*step+edge));
        if(area.Width>=width*.97 && area.Height>=height*.97){why="It fills the whole picture already, so there is nothing to cut away.";return null;}
        return area;
    }
}
