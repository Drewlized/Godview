using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
namespace DrewOrbit;

/// <summary>Where Godview's own windows stand. All of it is in physical pixels of the display they are on, because
/// displays can differ in size and SystemParameters.WorkArea only knows the main one.</summary>
internal static class OwnPlaces
{
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint h,uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    static event Action? changed;
    /// <summary>The displays or the taskbar changed: every open dialog looks at its place again.</summary>
    internal static void Again()=>changed?.Invoke();
    internal static nint Handle(Window w)=>new WindowInteropHelper(w).Handle;
    internal static Rectangle? Read(Window? w){
        if(w is not {IsVisible:true} || Handle(w) is var h && h==0 || !GetWindowRect(h,out var r) || r.R<=r.L || r.B<=r.T)return null;
        return Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
    }
    /// <summary>All of it in the free part, above the taskbar. A box that is too big starts at the top left.</summary>
    internal static Rectangle Inside(Rectangle box,Rectangle work)=>new(
        Math.Max(work.Left,Math.Min(box.X,work.Right-box.Width)),Math.Max(work.Top,Math.Min(box.Y,work.Bottom-box.Height)),box.Width,box.Height);
    /// <summary>The lower right corner, or beside what already stands there.</summary>
    internal static Rectangle Corner(System.Drawing.Size size,Rectangle work,int gap,params Rectangle?[] taken){
        var at=Inside(new(work.Right-size.Width-gap,work.Bottom-size.Height-gap,size.Width,size.Height),work);
        foreach(var one in taken){
            if(one is not {} there || !there.IntersectsWith(at))continue;
            int above=there.Top-gap-size.Height,left=there.Left-gap-size.Width;
            if(above>=work.Top)at.Y=above;else if(left>=work.Left)at.X=left;
        }
        return at;
    }
    internal static void Move(Window w,Rectangle to){if(Handle(w) is var h && h!=0)SetWindowPos(h,0,to.X,to.Y,0,0,0x15);}
    /// <summary>Keeps a dialog inside its display, also after it grows or goes to a display of another size.</summary>
    internal static void Keep(Window dialog){
        // The same slim scroll bar as the menu, instead of the wide white one of Windows.
        if(dialog is AudioSetup or Gestures && dialog.Owner?.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] is Style slim)
            dialog.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=slim;
        double smallest=dialog.MinHeight,narrowest=dialog.MinWidth;
        void Fit(){
            nint h=Handle(dialog);
            if(h==0 || dialog.WindowState!=WindowState.Normal || DockArea.Of(MonitorFromWindow(h,2)) is not {} on)return;
            double high=on.Work.Height/on.Scale,wide=on.Work.Width/on.Scale;
            dialog.MinHeight=Math.Min(smallest,high);dialog.MinWidth=Math.Min(narrowest,wide);
            dialog.MaxHeight=high;dialog.MaxWidth=wide;
            // A person who drags it decides where it goes.
            if(Mouse.LeftButton==MouseButtonState.Pressed || Read(dialog) is not {} now)return;
            var good=Inside(now,on.Work);
            if(good.Location!=now.Location)Move(dialog,good);
        }
        void Later()=>dialog.Dispatcher.BeginInvoke(Fit);
        dialog.SourceInitialized+=(_,_)=>Fit();
        dialog.Loaded+=(_,_)=>Fit();
        dialog.SizeChanged+=(_,_)=>Later();
        dialog.DpiChanged+=(_,_)=>Later();
        void Again()=>Later();
        changed+=Again;dialog.Closed+=(_,_)=>changed-=Again;
    }
}
