using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop{
    static readonly BoundedReader sharedReader=new();
    readonly record struct SharedSurface(nint Window,uint Process,string Title,Rectangle Area,bool Mask);

    // The caller authorizes one request and resolves the requested HWND. No
    // cached frames, additional displays, focus changes, retries or networking.
    internal static async Task<string?> SharedWindow(nint window,bool explicitWholeScreen,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(window==0)return null;
        try{
            return await sharedReader.TryRead(ct=>ShareOnce(window,explicitWholeScreen,ct)??"",
                TimeSpan.FromSeconds(6),token).ConfigureAwait(false) is {Length:>0} image?image:null;
        }catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
    static string? ShareOnce(nint window,bool display,CancellationToken token){
        if(!Viewable(window))return null;
        var target=new SharedSurface(window,Check(window,true),Name(window),Bounds(window),false);
        var layout=Monitors();
        var screen=Dominant(layout,target.Area);
        if(screen==null)return null;
        var area=display?screen.Bounds:target.Area;
        bool CurrentTarget()=>Viewable(window) && Check(window,true)==target.Process && Name(window)==target.Title &&
            Bounds(window)==target.Area && (!display || layout.SequenceEqual(Monitors()));
        SharedSurface[] Inspect(){
            token.ThrowIfCancellationRequested();
            if(!CurrentTarget())return [];
            var surfaces=display?SharedDisplay(area,token):new[]{target};
            foreach(var surface in surfaces){
                token.ThrowIfCancellationRequested();
                if(!surface.Mask && !ShareableFields(surface.Window,token))return [];
            }
            return CurrentTarget()?surfaces:[];
        }
        string? Take(SharedSurface[] surfaces){
            if(display)return SharedDisplayImage(area,surfaces,token);
            var frame=CaptureMoment(window);
            return frame.Window==window && frame.Process==target.Process && frame.Title==target.Title &&
                frame.Area==area && Current(frame)?frame.Image:null;
        }
        return VerifiedShare(Inspect,Take,image=>SharedPixelsSafe(image,token) && CurrentTarget(),token);
    }
    static string? VerifiedShare(Func<SharedSurface[]> inspect,Func<SharedSurface[],string?> take,
        Func<string,bool> pixelsSafe,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var before=inspect();
        if(before.Length==0 || before.All(s=>s.Mask))return null;
        token.ThrowIfCancellationRequested();
        var image=take(before);
        token.ThrowIfCancellationRequested();
        if(string.IsNullOrEmpty(image) || !before.SequenceEqual(inspect()) || !pixelsSafe(image))return null;
        token.ThrowIfCancellationRequested();
        return image;
    }

    static bool ShareableFields(nint window,CancellationToken token){
        var root=AutomationElement.FromHandle(window);
        if(root.Current.IsPassword || root.FindFirst(TreeScope.Children,Condition.TrueCondition)==null)return false;
        var fields=new OrCondition(new PropertyCondition(AutomationElement.IsPasswordProperty,true),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Spinner),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ComboBox),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
        bool document=false;
        foreach(AutomationElement element in root.FindAll(TreeScope.Descendants,fields)){
            token.ThrowIfCancellationRequested();
            if(element.Current.IsOffscreen)continue;
            if(CredentialControl(element))return false;
            if(element.Current.ControlType==ControlType.Document)document=true;
        }
        return document || !Browser(window);
    }
    // Check the exact JPEG locally too. A drawn field can lack a UIA peer.
    static bool SharedPixelsSafe(string image,CancellationToken token){
        using var data=new MemoryStream(Convert.FromBase64String(image));
        using var bitmap=new Bitmap(data);
        var text=DetailReader.Read(bitmap,"",token).GetAwaiter().GetResult().Text;
        return !string.IsNullOrWhiteSpace(text) && !CredentialText.Contains(text) &&
            !ScreenSecrets.Name.IsMatch(text) && !text.Split('\n').Any(CredentialLabel);
    }

    // Only the explicitly requested display. Its visible window order, owners
    // and bounds must survive the copy. Mask Godview itself and shell panes.
    static SharedSurface[] SharedDisplay(Rectangle area,CancellationToken token){
        var order=WindowsInOrder();
        if(order==null)return [];
        var surfaces=new List<SharedSurface>();
        var front=new List<Rectangle>();
        foreach(nint h in order){
            token.ThrowIfCancellationRequested();
            if(!IsWindowVisible(h) || IsIconic(h))continue;
            if(DwmGetWindowAttribute(h,14,out int cloaked,4)!=0)return [];
            if(cloaked!=0)continue;
            if(!GetWindowRect(h,out var rect))return [];
            if(rect.Right<=rect.Left || rect.Bottom<=rect.Top)continue;
            var clipped=Rectangle.Intersect(area,Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom));
            var visible=ScreenMask.Behind(clipped,front);
            if(visible.Length==0)continue;
            if(GetWindowThreadProcessId(h,out uint pid)==0)return [];
            ScreenMask.Pane? pane;
            lock(ownerGate)pane=Pane(h);
            if(pane==null || pane.Guarded || Rectangle.Intersect(area,pane.Area)!=clipped)return [];
            bool mask=pid==Environment.ProcessId || h==GetShellWindow() ||
                AutomationClass(h) is "WorkerW" or "Progman" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
            // A desktop-sized shell pane behind the target must not black out the target.
            if(mask)surfaces.AddRange(visible.Select(part=>new SharedSurface(h,pid,"",part,true)));
            else surfaces.Add(new(h,pid,Name(h),clipped,false));
            // A masked or transparent overlay never vouches for the pixels underneath it.
            if(!mask)front.AddRange(pane.Solid);
        }
        return surfaces.ToArray();
    }
    static string? SharedDisplayImage(Rectangle area,SharedSurface[] surfaces,CancellationToken token){
        if(area.Width<8 || area.Height<8 || (long)area.Width*area.Height>48000000)return null;
        using var bitmap=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
        using(var own=OwnOverlay.LeaveOut())
        using(var g=Graphics.FromImage(bitmap)){
            HiddenCover.Settle();
            token.ThrowIfCancellationRequested();
            g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            Blacken(g,ScreenMask.On(area,surfaces.Where(s=>s.Mask).Select(s=>s.Area)));
        }
        using var stream=new MemoryStream();
        bitmap.Save(stream,ImageFormat.Jpeg);
        return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
    }
}
