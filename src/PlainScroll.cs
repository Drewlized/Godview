using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// Scrolling where nothing in the window offers UI Automation's scroll pattern. Firefox is one:
// its provider answers ScrollItem (bring an item into view) but not Scroll. One wheel message,
// one wheel turn or one key is sent, and what moved on screen is compared afterwards.
public static partial class Desktop
{
    /// <summary>Nothing in the window has the scroll pattern. A pattern that can't move is a different answer.</summary>
    sealed class NoScrollPatternException():InvalidOperationException(NothingScrolls);
    const string NothingScrolls="No visible scrollable area in this window.";
    const string KeysAreTaken="The cursor is in a box that uses those keys itself. Click an empty part of the page, then ask again.";

    internal enum PlainWay{None,Message,Pointer,Key,Taken}
    // A wheel changes the value of these, or the volume of a player, instead of scrolling.
    internal static bool WheelChangesValue(string kind)=>kind is "Slider" or "Spinner" or "ComboBox" or "ScrollBar" or "Thumb" or "ProgressBar";
    static bool WheelIsVolume(string process)=>Regex.IsMatch(process,"^(?:vlc|mpv|mpvnet|smplayer|wmplayer|mpc-(?:hc|be)(?:64)?|potplayer(?:mini)?(?:64)?|kmplayer(?:64)?)$");
    // Page Down scrolls from here. In a text box, list or menu it does something else.
    internal static bool PageKeysScroll(string kind)=>kind is "Page" or "Hyperlink" or "Button" or "CheckBox" or "Text" or "Group" or "Image" or "Pane";
    /// <summary>
    /// How to scroll once. Mozilla programs place a wheel message at the last mouse message, not at the point the
    /// message names, so there only a real wheel turn with the pointer already on the page, or a key, is safe.
    /// </summary>
    internal static PlainWay PlainScrollWay(string process,string windowClass,bool horizontal,bool valueAtCenter,bool pointerOnPage,string focus)
    {
        if(process is "chrome" or "msedge" or "brave" or "opera" or "vivaldi" || WheelIsVolume(process))return PlainWay.None;
        if(!windowClass.StartsWith("Mozilla",StringComparison.Ordinal))return valueAtCenter?PlainWay.None:PlainWay.Message;
        if(pointerOnPage)return PlainWay.Pointer;
        return horizontal?PlainWay.None:PageKeysScroll(focus)?PlainWay.Key:PlainWay.Taken;
    }
    /// <summary>True when something moved the right way, false when everything stayed, null when that can't be told. NaN: gone or changed.</summary>
    internal static bool? PlainMoved(double[] before,double[] after,bool up)
    {
        if(before.Length==0 || before.Length!=after.Length)return null;
        var by=before.Zip(after,(b,a)=>up?a-b:b-a).ToArray();
        if(by.Any(d=>d<=-8))return null;
        if(by.Any(d=>d>=8))return true;
        return by.Any(d=>!double.IsFinite(d) || Math.Abs(d)>1)?null:false;
    }
    internal static string PlainScrolled(bool? moved,string direction)=>moved switch{
        true=>"Scrolled "+direction+".",
        false=>"I scrolled "+direction+" once, but nothing I can see moved. This may be the end.",
        _=>"I sent one scroll "+direction+". I can’t see from here whether it moved."};

    sealed record ScrollMark(AutomationElement Node,string Name,double At);
    static double MarkAt(System.Windows.Rect box,bool horizontal)=>horizontal?box.Left:box.Top;
    static ScrollMark[] ScrollMarks(nint h,Rectangle area,Point pointer,bool horizontal,CancellationToken token)
    {
        var marks=new List<ScrollMark>();
        var points=new List<Point>();
        if(area.Contains(pointer))points.Add(pointer);
        foreach(double y in new[]{.5,.3,.7})foreach(double x in new[]{.5,.25,.75})points.Add(new((int)(area.Left+area.Width*x),(int)(area.Top+area.Height*y)));
        foreach(var p in points){
            RequireScrollLease(token);
            try{
                if(TopAt(p)!=h)continue;
                var node=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
                var box=node.Current.BoundingRectangle;
                // The page itself or a whole text area stays where it is while its contents move.
                if(box.IsEmpty || box.Height>area.Height*.6 || horizontal && box.Width>area.Width*.6 || marks.Any(m=>Automation.Compare(m.Node,node)))continue;
                marks.Add(new(node,node.Current.Name??"",MarkAt(box,horizontal)));
            }catch(Exception e)when(e is ElementNotAvailableException or ArgumentException or System.Runtime.InteropServices.COMException){}
        }
        return marks.ToArray();
    }
    static double MarkNow(ScrollMark mark,bool horizontal)
    {
        try{
            var box=mark.Node.Current.BoundingRectangle;
            // A list can show the next rows in the same row controls.
            return box.IsEmpty || (mark.Node.Current.Name??"")!=mark.Name?double.NaN:MarkAt(box,horizontal);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return double.NaN;}
    }
    static string KindName(AutomationElement e)=>e.Current.ControlType.ProgrammaticName.Replace("ControlType.","");
    static bool ValueAt(nint h,Point p)
    {
        var node=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
        for(int i=0;i<32 && node!=null;i++,node=TreeWalker.ControlViewWalker.GetParent(node)){
            if(WheelChangesValue(KindName(node)))return true;
            if(node.Current.NativeWindowHandle==h.ToInt64())break;
        }
        return false;
    }
    // "" when the cursor is outside the page, such as in the address bar.
    static string FocusInPage(AutomationElement page)
    {
        var focus=AutomationElement.FocusedElement;
        if(focus==null)return "";
        if(Automation.Compare(focus,page))return "Page";
        var node=TreeWalker.ControlViewWalker.GetParent(focus);
        for(int i=0;i<64 && node!=null;i++,node=TreeWalker.ControlViewWalker.GetParent(node))
            if(Automation.Compare(node,page))return KindName(focus);
        return "";
    }

    // Runs inside NavigateScroll's lease, after the window was brought to the front.
    static string PlainScroll(nint h,uint pid,Rectangle bounds,Activity idle,bool up,bool horizontal,bool small,bool smooth,ScrollStep? repeated,string expired,CancellationToken token,Action? before)
    {
        bool browser=Browser(h);
        string process=ProcessName(pid);
        var root=browser?ReadingPage(h):AutomationElement.FromHandle(h);
        var identity=browser?ScrollPage(h,root,token):new ScrollPageIdentity(Name(h),"","");
        if(repeated!=null && (repeated.Owner!="plain" || repeated.Page!=identity))throw Error(expired);
        var box=System.Windows.Rect.Intersect(root.Current.BoundingRectangle,new(bounds.Left,bounds.Top,bounds.Width,bounds.Height));
        if(box.IsEmpty || box.Width<48 || box.Height<48)throw Error(NothingScrolls);
        var area=new Rectangle((int)box.X,(int)box.Y,(int)box.Width,(int)box.Height);
        var center=new Point(area.Left+area.Width/2,area.Top+area.Height/2);
        void Guard(bool dispatched){
            if(!dispatched)before?.Invoke();
            RequireScrollLease(token);RequireFocus(h);
            if(bounds!=Bounds(h))throw Error("The window moved. I stopped scrolling.");
            GuardLinkInput(idle,bounds,true,dispatched);
        }
        bool PointerReady()=>GetCursorPos(out var at) && area.Contains(at) && TopAt(at)==h && !ValueAt(h,at);
        PlainWay Way()=>PlainScrollWay(process,AutomationClass(h),horizontal,ValueAt(h,center),PointerReady(),FocusInPage(root));
        var way=Way();
        if(way==PlainWay.Taken && browser && FocusInPage(root)==""){
            // The address bar or a toolbar button has the keys. The page can take them without losing anything typed.
            Guard(false);root.SetFocus();
            for(int i=0;i<10 && FocusInPage(root)=="";i++)if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
            way=Way();
        }
        if(way==PlainWay.Taken)throw Error(KeysAreTaken);
        if(way==PlainWay.None)throw Error(NothingScrolls);
        if(way==PlainWay.Message){
            if(TopAt(center)!=h)throw Error(Covering(h,center,"The middle of that window"));
            AnnounceIndependent(center,token);
        }
        GetCursorPos(out var pointer);
        var marks=ScrollMarks(h,area,pointer,horizontal,token);
        if(browser && ScrollPage(h,ReadingPage(h),token)!=identity || !browser && Name(h)!=identity.WindowOrUrl)throw Error("The page changed. I stopped scrolling.");
        // Everything that chose this way has to be true still.
        if(Way()!=way)throw Error("The scroll target changed. I stopped scrolling.");
        Guard(false);token.ThrowIfCancellationRequested();
        int delta=(horizontal?(up?-1:1):(up?1:-1))*(small?120:smooth?240:360);
        if(way==PlainWay.Message){
            var child=TopAt(center)==h?WindowFromPoint(center):0;
            if(child==0 || GetAncestor(child,2)!=h || center.X is <short.MinValue or >short.MaxValue || center.Y is <short.MinValue or >short.MaxValue)throw Error("The scroll target changed. I stopped scrolling.");
            if(ButtonMessage(child,horizontal?0x020Eu:0x020Au,delta<<16,(center.X&65535)|(center.Y<<16),0x22,300,out _)==0)
                throw Error("The program didn’t acknowledge scrolling. I didn’t retry.");
        }else if(way==PlainWay.Pointer){
            Send(Mouse(horizontal?0x1000:0x0800,delta));idle=Measure();
        }else{
            int key=small?(up?38:40):(up?33:34);
            Send(Enumerable.Range(0,small?3:1).SelectMany(_=>new[]{Key(key,1),Key(key,3)}).ToArray());idle=Measure();
        }
        Guard(true);
        bool? moved=null;double[]? last=null;
        for(long began=Environment.TickCount64;Environment.TickCount64-began<1500;){
            if(token.WaitHandle.WaitOne(70))token.ThrowIfCancellationRequested();
            Guard(true);
            var now=marks.Select(m=>MarkNow(m,horizontal)).ToArray();
            moved=PlainMoved(marks.Select(m=>m.At).ToArray(),now,up);
            bool still=last!=null && last.SequenceEqual(now);
            last=now;
            if(marks.Length==0 || still && (moved==true || Environment.TickCount64-began>900))break;
        }
        // New content under the same names isn't proof of a scroll.
        if(browser && ScrollPage(h,ReadingPage(h),token)!=identity)moved=null;
        Guard(true);
        if(moved==true)lock(scrollLeaseLock){
            RequireScrollLease(token);
            lastScroll=new(h,pid,bounds,"plain",identity,up,horizontal,small,smooth,0,0,Environment.TickCount64);
        }
        return PlainScrolled(moved,horizontal?(up?"left":"right"):(up?"up":"down"));
    }
}
