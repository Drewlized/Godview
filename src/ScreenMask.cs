using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Which parts of the screen show a protected window. Rectangles only, so the
// rules can be checked without a desktop.
internal static class ScreenMask{
    // Solid is the part of a window that nothing behind it can show through. It
    // is empty when that is not certain.
    internal sealed record Pane(Rectangle Area,bool Guarded,Rectangle[] Solid);
    const int MostPieces=256;

    // Panes are listed from front to back.
    internal static Rectangle[] Hidden(IEnumerable<Pane> panes){
        var front=new List<Rectangle>();
        var hidden=new List<Rectangle>();
        foreach(var pane in panes){
            if(pane.Guarded)hidden.AddRange(Behind(pane.Area,front));
            front.AddRange(pane.Solid.Where(s=>s.Width>0 && s.Height>0));
        }
        return hidden.ToArray();
    }
    // Windows shows a small live copy of other windows in these system windows: the
    // taskbar preview, Alt + Tab, Task View and Snap.
    internal static bool Previews(string process,string kind)=>process=="explorer" &&
        kind is "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "TaskListThumbnailWnd" or "Xaml_WindowedPopupClass" or "TaskSwitcherWnd";
    // A browser or document title is written by the page or the person, so a word
    // in it says nothing about the program.
    internal static bool TitleNamesProgram(string process)=>process is not ("chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi" or "arc" or "zen" or "librewolf"
        or "winword" or "excel" or "powerpnt" or "onenote" or "outlook" or "olk" or "acrobat" or "acrord32");

    // A closing or minimized window fades out after Windows stops listing it. Keep
    // its last place hidden for a moment. Not thread safe.
    internal sealed class Fading{
        internal const int Fade=500,Settle=300,Gap=1000;
        readonly Dictionary<IntPtr,(Rectangle Area,long Seen)> last=new();
        long since,checkedAt=long.MinValue;
        // Shown holds the protected windows on screen now. Returns places they just left.
        internal Rectangle[] Update(IReadOnlyDictionary<IntPtr,Rectangle> shown,long now){
            if(checkedAt==long.MinValue || now-checkedAt>Gap)since=now;
            checkedAt=now;
            foreach(var (window,area) in shown)last[window]=(area,now);
            foreach(var old in last.Where(x=>now-x.Value.Seen>Fade).Select(x=>x.Key).ToArray())last.Remove(old);
            return last.Where(x=>!shown.ContainsKey(x.Key)).Select(x=>x.Value.Area).ToArray();
        }
        // A window that closed before the first look can still be fading. How long to
        // wait before a picture is safe.
        internal int Wait(long now)=>checkedAt==long.MinValue || now-checkedAt>Gap?Settle:(int)Math.Clamp(Settle-(now-since),0,Settle);
    }
    // A window's frame without its rounded corners.
    internal static Rectangle[] Rounded(Rectangle frame,int corner=12)=>
        [Rectangle.FromLTRB(frame.Left+corner,frame.Top+1,frame.Right-corner,frame.Bottom-1),
         Rectangle.FromLTRB(frame.Left+1,frame.Top+corner,frame.Right-1,frame.Bottom-corner)];
    // What is left of an area behind the windows in front of it. When that gets
    // too detailed, the whole area counts.
    internal static Rectangle[] Behind(Rectangle area,IEnumerable<Rectangle> front){
        if(area.Width<=0 || area.Height<=0)return [];
        var left=new List<Rectangle>{area};
        foreach(var f in front){
            left=left.SelectMany(r=>Without(r,f)).ToList();
            if(left.Count>MostPieces)return [area];
            if(left.Count==0)break;
        }
        return left.ToArray();
    }
    static IEnumerable<Rectangle> Without(Rectangle r,Rectangle cover){
        var c=Rectangle.Intersect(r,cover);
        if(c.Width<=0 || c.Height<=0){yield return r;yield break;}
        if(c.Top>r.Top)yield return Rectangle.FromLTRB(r.Left,r.Top,r.Right,c.Top);
        if(c.Bottom<r.Bottom)yield return Rectangle.FromLTRB(r.Left,c.Bottom,r.Right,r.Bottom);
        if(c.Left>r.Left)yield return Rectangle.FromLTRB(r.Left,c.Top,c.Left,c.Bottom);
        if(c.Right<r.Right)yield return Rectangle.FromLTRB(c.Right,c.Top,r.Right,c.Bottom);
    }
    // The hidden parts of one display, measured from its own top left corner.
    internal static Rectangle[] On(Rectangle display,IEnumerable<Rectangle> hidden)=>
        hidden.Select(r=>Rectangle.Intersect(display,r)).Where(r=>r.Width>0 && r.Height>0)
              .Select(r=>new Rectangle(r.X-display.X,r.Y-display.Y,r.Width,r.Height)).ToArray();
}
