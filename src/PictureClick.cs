using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// Steam, games and pages drawn as one picture don't tell Windows about their buttons. Each such spot
// is shown and approved on its own, then checked again right before one ordinary click.
public static partial class Desktop
{
    internal sealed record Spot(object View,int X,int Y,string Image,byte[] Patch,string Label,string? Problem=null,bool Plain=false);
    const string RiskySpot="That could change, send or pay for something, or it asks for something private. Please click it yourself.";
    internal const string SpotChanged="That spot looks different now. I didn’t click. Please ask again.";
    static Spot Refused(string why)=>new("",0,0,"",[],"",why);

    internal static async Task<Spot> ReadSpot(IntPtr h,int x,int y,string goal,CancellationToken token){
        var view=RequireView(h);
        var point=ImagePoint(view.Bounds,x,y);
        if(Risky(goal) || Risky(DirectLabel(goal)))return Refused(RiskySpot);
        if(TopAt(point)!=h)return Refused(Covering(h,point,"That spot"));
        if(UnderSpot(point) is string problem)return Refused(problem);
        string image=Operator.Capture(h,true);
        var words=new List<DetailReader.Word>();
        byte[] patch;
        PointF middle;
        using(var bytes=new MemoryStream(Convert.FromBase64String(image)))
        using(var picture=new Bitmap(bytes)){
            patch=Patch(picture,x,y);
            if(PictureSpot.Empty(patch))return Refused("I can’t see anything to click there. Please click it yourself.");
            var at=PicturePoint(picture,x,y);
            var near=Rectangle.Intersect(new Rectangle(at.X-260,at.Y-90,520,180),new Rectangle(Point.Empty,picture.Size));
            middle=new(at.X-near.X,at.Y-near.Y);
            // Twice the size reads small button text better. Word places are halved again below.
            using var crop=new Bitmap(near.Width*2,near.Height*2,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(crop)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(picture,new Rectangle(Point.Empty,crop.Size),near,GraphicsUnit.Pixel);
            }
            try{
                using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
                limit.CancelAfter(3000);
                await DetailReader.Read(crop,"",limit.Token,false,words).ConfigureAwait(false);
            }catch(Exception)when(!token.IsCancellationRequested){
                // Without the words I can't tell a harmless button from a risky one.
                return Refused("I couldn’t read what is there, so I left it alone. Please click it yourself.");
            }
        }
        token.ThrowIfCancellationRequested();
        var seen=words.Select(w=>(w.Text,new RectangleF(w.Bounds.X/2,w.Bounds.Y/2,w.Bounds.Width/2,w.Bounds.Height/2))).ToArray();
        string label=Clean(PictureSpot.Label(seen,middle),72);
        if(Risky(label) || PictureSpot.Phrases(seen,middle).Any(Risky) || Protected.IsMatch(string.Join(" ",seen.Select(w=>w.Text))))return Refused(RiskySpot);
        // Clear and harmless words that were asked for by name need no question. The whole window is read
        // once more for that, at its own size, so one misread word can't decide it.
        bool plain=false;
        string wanted=DirectLabel(goal);
        if(wanted.Length>0 && PictureSpot.Named(label,wanted)){
            var all=new List<DetailReader.Word>();
            try{
                using var bytes=new MemoryStream(Convert.FromBase64String(image));
                using var picture=new Bitmap(bytes);
                using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
                limit.CancelAfter(3000);
                await DetailReader.Read(picture,"",limit.Token,false,all).ConfigureAwait(false);
                plain=!Intent.IsDiscussion(goal) && PictureSpot.Plain(label,wanted,all.Select(w=>(w.Text,w.Bounds)).ToArray(),PicturePoint(picture,x,y));
            }catch(Exception)when(!token.IsCancellationRequested){} // Then the question stays.
        }
        return new(view,x,y,image,patch,label,Plain:plain);
    }
    static bool Risky(string text)=>text.Length>0 && (LastingEffect(text) || Protected.IsMatch(text));

    // The app may still say something about the place, even when it offers no way to press it.
    static string? UnderSpot(Point point){
        AutomationElement? node;
        try{
            node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
            for(int i=0;i<8 && node!=null;i++,node=TreeWalker.RawViewWalker.GetParent(node)){
                var c=node.Current;
                if(c.IsPassword)return RiskySpot;
                var kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                // A box without a name can still say what it is for in its description or identifier.
                // The name of a whole window says nothing about the place, such as a game's title.
                if((i==0 || Clickable(kind)) && PrivateBox((Clickable(kind)?c.Name:"")+" "+c.HelpText+" "+c.AutomationId))return RiskySpot;
                if(!Clickable(kind))continue;
                if(!c.IsEnabled)return "That control is turned off right now.";
                return Risky(c.Name??"")?RiskySpot:null;
            }
        }catch(ElementNotAvailableException){return "The window changed. Please ask again.";}
        return null;
    }
    static bool PrivateBox(string text)=>Protected.IsMatch(Regex.Replace(Regex.Replace(text,@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[_\-]+"," "));
    static Point PicturePoint(Bitmap picture,int x,int y)=>new((int)Math.Round(x*(picture.Width-1)/1000d),(int)Math.Round(y*(picture.Height-1)/1000d));
    // The pixels stay in memory for this one check. They are never saved, logged or sent.
    static byte[] OnScreen(Point point){
        int wide=PictureSpot.Across*4,high=PictureSpot.Down*4;
        using var small=new Bitmap(wide,high,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(small))g.CopyFromScreen(point.X-wide/2,point.Y-high/2,0,0,small.Size);
        return Patch(small,new Point(wide/2,high/2));
    }
    static byte[] Patch(Bitmap picture,int x,int y)=>Patch(picture,PicturePoint(picture,x,y));
    static byte[] Patch(Bitmap picture,Point at){
        const int cell=4;
        var result=new byte[PictureSpot.Size];
        for(int row=0;row<PictureSpot.Down;row++)for(int column=0;column<PictureSpot.Across;column++){
            int red=0,green=0,blue=0;
            for(int i=0;i<cell*cell;i++){
                int px=Math.Clamp(at.X+(column-PictureSpot.Across/2)*cell+i%cell,0,picture.Width-1);
                int py=Math.Clamp(at.Y+(row-PictureSpot.Down/2)*cell+i/cell,0,picture.Height-1);
                var c=picture.GetPixel(px,py);
                red+=c.R;green+=c.G;blue+=c.B;
            }
            int cellAt=3*(row*PictureSpot.Across+column);
            result[cellAt]=(byte)(red/(cell*cell));result[cellAt+1]=(byte)(green/(cell*cell));result[cellAt+2]=(byte)(blue/(cell*cell));
        }
        return result;
    }

    // The place was judged in an earlier picture of the same window. Is it still what was judged?
    internal static bool StillShows(string judged,Spot spot){
        using var a=new MemoryStream(Convert.FromBase64String(judged));using var before=new Bitmap(a);
        using var b=new MemoryStream(Convert.FromBase64String(spot.Image));using var now=new Bitmap(b);
        return before.Size==now.Size && PictureSpot.Same(Patch(before,spot.X,spot.Y),spot.Patch);
    }

    internal static void ClickSpot(IntPtr h,Spot spot,CancellationToken token,Action ready){
        if(spot.Problem!=null)throw Error(spot.Problem);
        var before=Measure();
        InspectionGuard.RequireSame(spot.View,RequireView(h));
        Focus(h);
        var start=Measure();
        // Bringing the window forward is not input. Anything else in that moment is.
        if(InputHeld() || !before.SameInput(start))throw new InputTakeoverException("New input stopped the task before activation.");
        var point=ImagePoint(Bounds(h),spot.X,spot.Y);
        if(TopAt(point)!=h)throw Error(Covering(h,point,"That spot"));
        AnnounceIndependent(point,token);
        // The slow questions come first: the words there, and what the app says about the place.
        var again=ReadSpot(h,spot.X,spot.Y,"",token).GetAwaiter().GetResult();
        if(again.Problem!=null)throw Error(again.Problem);
        if(again.Label!=spot.Label)throw Error(SpotChanged);
        ready();
        token.ThrowIfCancellationRequested();
        InspectionGuard.RequireSame(spot.View,RequireView(h));
        // A picture of a large window takes a moment. Two instant looks at the spot alone, one before
        // that picture and one right before the click, show that nothing moved in meanwhile.
        using var own=OwnOverlay.LeaveOut();
        byte[] settled;
        for(int i=0;;i++){
            var first=OnScreen(point);
            using(var bytes=new MemoryStream(Convert.FromBase64String(Operator.Capture(h,true))))
            using(var picture=new Bitmap(bytes))
                if(!PictureSpot.Same(spot.Patch,Patch(picture,spot.X,spot.Y)))throw Error(SpotChanged);
            token.ThrowIfCancellationRequested();
            if(PictureSpot.Same(first,OnScreen(point))){settled=first;break;}
            if(i==2)throw Error("That spot keeps changing, so I didn’t click. Please click it yourself.");
        }
        RequireFocus(h);
        start.RequireUnchanged();
        if(TopAt(point)!=h)throw Error(Covering(h,point,"That spot"));
        var area=System.Windows.Forms.SystemInformation.VirtualScreen;
        // With the mouse buttons swapped in Windows, the main button is the right one.
        bool swapped=System.Windows.Forms.SystemInformation.MouseButtonsSwapped;
        var inputs=new[]{
            new SpotInput{X=PictureSpot.Absolute(point.X,area.X,area.Width),Y=PictureSpot.Absolute(point.Y,area.Y,area.Height),Flags=0x1|0x4000|0x8000},
            new SpotInput{Flags=swapped?0x8:0x2},new SpotInput{Flags=swapped?0x10:0x4}
        };
        // One call, so nothing can come between moving, pressing and letting go.
        if(!PictureSpot.Same(settled,OnScreen(point)))throw Error(SpotChanged);
        uint sent=SendSpot(3,inputs,Marshal.SizeOf<SpotInput>());
        if(sent==2)SendSpot(1,[inputs[2]],Marshal.SizeOf<SpotInput>());
        if(sent!=3)throw Error("Windows blocked that click.");
        // The app reads the click after this returns. Then give the mouse back where it was.
        token.WaitHandle.WaitOne(90);
        if(GetCursorPos(out var now) && Math.Abs(now.X-point.X)<=1 && Math.Abs(now.Y-point.Y)<=1)PlaceCursor(start.Cursor.X,start.Cursor.Y);
        token.ThrowIfCancellationRequested();
    }
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct SpotInput{[FieldOffset(0)]public int Type;[FieldOffset(8)]public int X;[FieldOffset(12)]public int Y;[FieldOffset(16)]public int Data;[FieldOffset(20)]public int Flags;[FieldOffset(24)]public int Time;[FieldOffset(32)]public nint Extra;}
    [DllImport("user32.dll",EntryPoint="SendInput")] static extern uint SendSpot(uint count,SpotInput[] input,int size);
    [DllImport("user32.dll",EntryPoint="SetCursorPos")] static extern bool PlaceCursor(int x,int y);
}
