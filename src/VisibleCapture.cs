using System;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// CopyFromScreen reads the desktop, so validate both sides of the copy.
// A failed postcondition discards the frame before encoding or OCR.
internal static class VisibleCapture{
    // What really kept the picture back. Only the second one can be fixed by moving a window.
    internal const string Unknown="I couldn’t check what is in front of that window, so I didn’t take a picture.",
        Covered="Other windows cover more than a quarter of that window. Move them aside so I can read it.",
        Changed="Something moved in front of that window while I was reading it.";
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
    internal static void Copy(Func<bool> current,Func<bool> foreground,Func<string?> obstruction,
        Func<bool> ownsPoints,Action copy,Func<bool> blank){
        void Check(){
            if(!current())throw new InvalidOperationException("The window moved or became unavailable. Try again.");
            if(!foreground())throw new InvalidOperationException("Bring that window to the front so I can see it.");
            if(obstruction() is {} problem)throw new InvalidOperationException(problem);
            if(!ownsPoints())throw new InvalidOperationException("I couldn’t confirm that the whole picture belongs to that window, so I didn’t use it.");
        }
        Check();
        copy();
        Check();
        if(blank())throw new InvalidOperationException("That window returned an empty image.");
    }
}
