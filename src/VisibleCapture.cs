using System;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// CopyFromScreen reads the desktop, so validate both sides of the copy.
// A failed postcondition discards the frame before encoding or OCR.
internal static class VisibleCapture{
    // The pixels under at least one cover, each counted once.
    internal static long CoveredArea(Rectangle[] covers){
        long area=0;
        var edges=covers.SelectMany(c=>new[]{c.Left,c.Right}).Distinct().Order().ToArray();
        for(int i=1;i<edges.Length;i++){
            long height=0,below=long.MinValue;
            foreach(var c in covers.Where(c=>c.Left<edges[i] && c.Right>edges[i-1]).OrderBy(c=>c.Top)){
                height+=Math.Max(0,c.Bottom-Math.Max(below,c.Top));
                below=Math.Max(below,c.Bottom);
            }
            area+=height*((long)edges[i]-edges[i-1]);
        }
        return area;
    }
    internal static void Copy(Func<bool> current,Func<bool> foreground,Func<bool> uncovered,
        Func<bool> ownsPoints,Action copy,Func<bool> blank){
        void Check(){
            if(!current())throw new InvalidOperationException("The window moved or became unavailable. Try again.");
            if(!foreground())throw new InvalidOperationException("Bring that window to the front so I can see it.");
            if(!uncovered())throw new InvalidOperationException("Uncover the entire window before sharing.");
            if(!ownsPoints())throw new InvalidOperationException("Uncover the window so I can read it.");
        }
        Check();
        copy();
        Check();
        if(blank())throw new InvalidOperationException("That window returned an empty image.");
    }
}
