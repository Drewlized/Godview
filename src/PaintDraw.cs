using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// Draws in Paint with the mouse. Only on a canvas that was just opened and is empty, or in the empty
// part of the open picture when the person said "here". It never saves and never closes anything.
public static partial class Desktop
{
    internal static bool IsPaint(IntPtr h){
        if(h==0)return false;
        GetWindowThreadProcessId(h,out uint pid);
        try{return pid!=0 && ProcessName(pid)=="mspaint";}catch(ArgumentException){return false;}
    }
    /// <summary>Opens Paint and gives the window that was not there before. A picture that was already open is never used.</summary>
    internal static IntPtr NewPaint(string request,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var before=Windows().ToHashSet();
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\mspaint.exe");
        if(!File.Exists(exe))exe=Path.Combine(Environment.SystemDirectory,"mspaint.exe");
        using(Process.Start(new ProcessStartInfo(exe){UseShellExecute=true})){}
        for(int i=0;i<60;i++){
            if(token.WaitHandle.WaitOne(150))token.ThrowIfCancellationRequested();
            var h=Windows().FirstOrDefault(w=>!before.Contains(w) && IsPaint(w));
            if(h==0 || GetForegroundWindow()!=h)continue;
            Place(h,LaunchDisplay(request),token);
            // The canvas appears a moment after the window.
            if(token.WaitHandle.WaitOne(700))token.ThrowIfCancellationRequested();
            if(GetForegroundWindow()!=h)Focus(h);
            return h;
        }
        throw Error(Windows().Any(w=>before.Contains(w) && IsPaint(w))?
            "Paint didn’t open a new canvas, and I don’t draw over your open picture. Say “draw it in this picture” if you want that.":"Paint didn’t open.");
    }

    internal static string DrawInPaint(IntPtr h,PaintSketch sketch,PointF[][][] drawings,Point? at,Action ready,Action<string>? trace,CancellationToken token){
        Check(h);
        if(!IsPaint(h))throw Error("That isn’t Paint.");
        ready();
        Focus(h);
        // A fill tool or a selection would change much more than one line. In your own picture the pencil must be certain.
        bool pressed=false;
        // Classic Paint moves the focus into its own toolbar when a button is pressed without the mouse. A real click doesn't.
        void Press(Point p){
            if(!pressed)AnnounceIndependent(p,token);
            pressed=true;ready();
            MouseGesture.Click(new WindowsMouse(ready),p,1,false,()=>{RequireFocus(h);if(TopAt(p)!=h)throw Error(Covering(h,p,"Paint’s toolbar"));},token);
            if(token.WaitHandle.WaitOne(120))token.ThrowIfCancellationRequested();
        }
        bool pencil=PickInPaint(h,["Pencil","Brushes","Brush"],Press,token);
        if(sketch.Here && !pencil)throw Error("I couldn’t choose the pencil in Paint, so I didn’t touch your picture. Choose it once and ask again.");
        bool color=PickInPaint(h,PaintSketch.InkNames(sketch.Ink),Press,token) || PickFromPalette(h,sketch.Ink,Press);
        trace?.Invoke($"paint tool {(pencil?"chosen":"unknown")}, color {(color?"chosen":"unknown")}");
        if(token.WaitHandle.WaitOne(pressed?450:150))token.ThrowIfCancellationRequested(); // A button's tip can cover the canvas for a moment.
        RequireFocus(h);
        var area=Bounds(h);
        Rectangle room;
        using(var picture=Screen(area)){
            var data=new PaintPixels(picture);
            room=PaintSketch.Blank(area.Width,area.Height,(x,y)=>data.At(x,y) is {R:255,G:255,B:255});
        }
        if(room.Width<140 || room.Height<140)throw Error(sketch.Here?"I can’t find enough empty white space in that picture.":"I can’t find the empty canvas in Paint.");
        room.Offset(area.Location);
        var lines=PaintSketch.Place(drawings,room,sketch.Size,sketch.Pointed?at:null)
            ??throw Error(sketch.Pointed?"There isn’t enough empty space around your mouse. Point at an empty spot and ask again.":"There isn’t enough empty space for that.");
        bool Same()=>GetForegroundWindow()==h && Bounds(h)==area;
        void Ready(){
            RequireFocus(h);
            if(!Same() || TopAt(lines[0][0])!=h)throw Error(Covering(h,lines[0][0],"The canvas"));
        }
        AnnounceIndependent(lines[0][0],token);
        ready();
        string seen="";
        MouseGesture.Strokes(new WindowsMouse(ready),lines,Ready,n=>{
            if(!Same())throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);
            if(n>0)return;
            // The first line must be there and must be only a line. Otherwise another tool was active.
            if(token.WaitHandle.WaitOne(120))token.ThrowIfCancellationRequested();
            using var now=Screen(room);
            var data=new PaintPixels(now);
            int ink=0,marked=0,near=0;
            for(int y=3;y<room.Height;y+=6)for(int x=3;x<room.Width;x+=6)if(data.At(x,y) is not {R:255,G:255,B:255})marked++;
            foreach(var p in lines[0].Where((_,i)=>i%Math.Max(1,lines[0].Length/24)==0)){
                near++;
                for(int d=0;d<49;d++){
                    int x=p.X-room.X+d%7-3,y=p.Y-room.Y+d/7-3;
                    if(x<0 || y<0 || x>=room.Width || y>=room.Height || data.At(x,y) is {R:>238,G:>238,B:>238})continue;
                    ink++;if(PaintSketch.LooksLike(sketch.Ink,data.At(x,y)))seen=sketch.Ink;
                    break;
                }
            }
            trace?.Invoke($"paint first line {ink} of {near}");
            if(ink<near*.7)throw Error("Paint didn’t draw the first line, so I stopped. Choose the pencil in Paint and ask again.");
            if(marked>room.Width/6*(room.Height/6)/3)throw Error("That changed much more than one line, so I stopped. Press Ctrl+Z in Paint to undo it.");
        },token);
        string what=Regex.Replace(sketch.Subject,@"\s+"," ");
        string note=sketch.Ink!="" && seen!=sketch.Ink?$" I couldn’t set the color to {sketch.Ink}.":"";
        return $"I drew “{what}” in {(sketch.Here?"your picture":"a new Paint canvas")}.{note} It isn’t saved.";
    }

    static Bitmap Screen(Rectangle area){
        using var own=OwnOverlay.LeaveOut();
        var picture=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try{using var g=Graphics.FromImage(picture);HiddenCover.Settle();g.CopyFromScreen(area.Location,Point.Empty,area.Size);return picture;}
        catch{picture.Dispose();throw;}
    }
    // GetPixel takes seconds for a whole window. This copies the picture once.
    readonly struct PaintPixels{
        readonly int[] data;readonly int width;
        internal PaintPixels(Bitmap b){
            width=b.Width;data=new int[b.Width*b.Height];
            var bits=b.LockBits(new(0,0,b.Width,b.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try{for(int y=0;y<b.Height;y++)Marshal.Copy(bits.Scan0+y*bits.Stride,data,y*width,width);}finally{b.UnlockBits(bits);}
        }
        internal Color At(int x,int y)=>Color.FromArgb(data[y*width+x]);
    }

    // Chooses a tool or a color by its exact name. False when it isn't there or didn't take.
    static bool PickInPaint(IntPtr h,string[] names,Action<Point> press,CancellationToken token){
        try{
            var root=AutomationElement.FromHandle(h);
            foreach(string name in names){
                token.ThrowIfCancellationRequested();
                foreach(AutomationElement e in root.FindAll(TreeScope.Descendants,new AndCondition(
                    new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase),new PropertyCondition(AutomationElement.IsEnabledProperty,true)))){
                    if(!InWindow(h,e))continue;
                    RequireFocus(h);
                    if(e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select)){
                        var item=(SelectionItemPattern)select;
                        if(!item.Current.IsSelected)item.Select();
                        if(Settled(()=>item.Current.IsSelected,token))return true;
                    }else if(e.TryGetCurrentPattern(TogglePattern.Pattern,out var toggle)){
                        var button=(TogglePattern)toggle;
                        if(button.Current.ToggleState!=ToggleState.On)button.Toggle();
                        if(Settled(()=>button.Current.ToggleState==ToggleState.On,token))return true;
                    }else if(e.TryGetCurrentPattern(InvokePattern.Pattern,out _)){
                        var r=e.Current.BoundingRectangle;
                        if(r.IsEmpty || r.Width<6 || r.Height<6)continue;
                        press(new((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2)));return true;
                    }
                }
            }
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
        return false;
    }
    // Classic Paint doesn't name the squares of its palette. They lie between "Color 2" and "Edit colors".
    static bool PickFromPalette(IntPtr h,string ink,Action<Point> press){
        try{
            System.Windows.Rect? Of(string name)=>AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name)) is {} e && !e.Current.BoundingRectangle.IsEmpty?e.Current.BoundingRectangle:null;
            if(Of("Color 1") is not {} first || Of("Color 2") is not {} second || Of("Edit colors") is not {} last || last.Left-second.Right<40)return false;
            var squares=Rectangle.FromLTRB((int)second.Right,(int)second.Top,(int)last.Left,(int)second.Bottom);
            if(!Bounds(h).Contains(squares))return false;
            Point? at;
            using(var picture=Screen(squares)){var data=new PaintPixels(picture);at=PaintSketch.Swatch(squares.Width,squares.Height,data.At,ink);}
            if(at is not {} spot)return false;
            press(new((int)(first.X+first.Width/2),(int)(first.Y+first.Height/2))); // The pencil draws with the first color.
            press(new(squares.X+spot.X,squares.Y+spot.Y));
            return true;
        }catch(Exception e)when(e is ElementNotAvailableException or COMException){return false;}
    }
}
