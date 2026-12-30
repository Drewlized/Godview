using System;
using System.Collections.Generic;
using System.Drawing;

namespace DrewOrbit;

internal static class SceneText{
    // Windows gives word boxes in deskewed coordinates. Turn each one back
    // around the picture's centre, then move it onto the desktop.
    internal static Rectangle Place(double x,double y,double width,double height,double radians,Rectangle crop){
        double sin=Math.Sin(radians),cos=Math.Cos(radians);
        double dx=x+width/2-crop.Width/2d,dy=y+height/2-crop.Height/2d;
        double w=Math.Abs(cos)*width+Math.Abs(sin)*height,h=Math.Abs(cos)*height+Math.Abs(sin)*width;
        double left=crop.Left+crop.Width/2d+cos*dx-sin*dy-w/2,top=crop.Top+crop.Height/2d+sin*dx+cos*dy-h/2;
        return Rectangle.FromLTRB((int)Math.Floor(left),(int)Math.Floor(top),(int)Math.Ceiling(left+w),(int)Math.Ceiling(top+h));
    }

    // OCR joins a row of separate buttons into one line. A gap wider than the
    // text is tall ends a phrase, so "Save" and "Cancel" do not become one name.
    internal static IEnumerable<SceneWord[]> Split(SceneWord[] line){
        var part=new List<SceneWord>();
        foreach(var word in line){
            if(part.Count>0){
                var last=part[^1].Box;
                if(Math.Abs(word.Box.Left-last.Right)>1.2*Math.Max(last.Height,word.Box.Height)){yield return part.ToArray();part.Clear();}
            }
            part.Add(word);
        }
        if(part.Count>0)yield return part.ToArray();
    }
}
