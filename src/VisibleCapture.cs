using System;

namespace DrewOrbit;

// CopyFromScreen reads the desktop, so validate both sides of the copy.
// A failed postcondition discards the frame before encoding or OCR.
internal static class VisibleCapture{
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
