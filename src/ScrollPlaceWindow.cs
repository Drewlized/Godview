using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace DrewOrbit;

// Goes to a place on the page: its top or end, the next section, or what somebody named. Nothing is pressed and no wheel is turned.
// The window moves one part of itself, once, and then it is read again to see whether the place is really there.
public static partial class Desktop
{
    /// <summary>What stands on the page, from top to bottom. Kept only for this one request.</summary>
    internal sealed record PlaceView(PlaceSpot[] Spots,AutomationElement[] At,double High,bool Web);
    const int PlaceReadMs=2500,MostSpots=6000;

    // Where the page was before a jump, for "back to where I was". Only a position, never a word of the page.
    sealed record PlaceLeft(nint Window,string Owner,ScrollPageIdentity Page,double Position,long When);
    static volatile PlaceLeft? placeLeft;

    /// <summary>These programs have their own words for places: cells, slides, minutes.</summary>
    internal static bool OwnPlacesIn(nint h){
        GetWindowThreadProcessId(h,out uint pid);
        return ProcessName(pid) is "excel" or "powerpnt" or "vlc" or "code" or "windowsterminal";
    }
    /// <summary>In a text that is being written, "the top" is also where the cursor should be. Its own keys do both.</summary>
    internal static bool WritingIn(nint h){
        if(Browser(h) || PageApp(h))return false;
        try{return AutomationElement.FocusedElement is {} a && InWindow(h,a) && (a.Current.ControlType==ControlType.Edit || a.Current.ControlType==ControlType.Document);}
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return false;}
    }

    static (AutomationElement Owner,Point Point) PlaceOwner(nint h,string part,Rectangle bounds,CancellationToken token)
    {
        if(part=="")return VisibleScroll(h,bounds,token);
        if(part=="here"){
            if(!GetCursorPos(out var mouse) || TopAt(mouse)!=h)throw Error("The mouse isn\u2019t over that window, so I didn\u2019t scroll. Point at the part you mean.");
            return (ScrollOwner(mouse,h,token)??throw Error("I can\u2019t scroll the part under the mouse by itself."),mouse);
        }
        var root=Browser(h)?FirstPage(h,token,ReadingPage):AutomationElement.FromHandle(h);
        var shown=new AndCondition(new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty,true),new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsEnabledProperty,true));
        (AutomationElement Owner,Point Point)? best=null;double most=0;
        foreach(var node in root.FindAll(TreeScope.Subtree,shown).Cast<AutomationElement>().Take(40)){
            RequireScrollLease(token);
            if(!node.TryGetCurrentPattern(ScrollPattern.Pattern,out var raw) || !AxisScrollable((ScrollPattern)raw,false))continue;
            var box=System.Windows.Rect.Intersect(node.Current.BoundingRectangle,new(bounds.Left,bounds.Top,bounds.Width,bounds.Height));
            if(box.IsEmpty || box.Width<48 || box.Height<48 || !PanelAt(part,box.Left-bounds.Left,box.Width,bounds.Width) || box.Width*box.Height<=most)continue;
            var p=new Point((int)(box.X+box.Width/2),(int)(box.Y+box.Height/2));
            if(!OwnsScroll(node,p,h,token))continue;
            best=(node,p);most=box.Width*box.Height;
        }
        return best??throw Error(part=="side"?"I see no side panel here that scrolls.":$"I see no panel on the {part} that scrolls.");
    }
    /// <summary>A panel at a side is narrower than half the window and lies on that side.</summary>
    internal static bool PanelAt(string part,double left,double width,double window)
    {
        if(window<=0 || width>window*.55)return false;
        double middle=(left+width/2)/window;
        return part switch{"left"=>middle<.45,"right"=>middle>.55,_=>middle is <.35 or >.65};
    }

    // Moves to one position and waits until the window says that it is there.
    static (double Position,double Size) MoveTo(ScrollPattern scroll,double to,CancellationToken token,Action<bool> guard)
    {
        guard(false);RequireScrollLease(token);
        scroll.SetScrollPercent(ScrollPattern.NoScroll,Math.Clamp(to,0,100));
        double last=double.NaN,size=0;int still=0;
        for(long began=Environment.TickCount64;Environment.TickCount64-began<1800;){
            if(token.WaitHandle.WaitOne(50))token.ThrowIfCancellationRequested();
            guard(true);
            double now=AxisPosition(scroll,false);size=AxisSize(scroll,false);
            still=now==last?still+1:0;last=now;
            // Some pages glide there and rest for a moment on the way.
            if(Math.Abs(now-to)<.5 && still>=1 || still>=8)break;
        }
        return (last,size);
    }

    /// <summary>The top, the end, the middle, or where it was before. Null when this window doesn\u2019t say how far it is scrolled.</summary>
    internal static string? PlaceEdge(nint h,PlaceWish wish,CancellationToken token,Action? before=null)
    {
        BeginScroll(token);
        try{
            uint pid=Check(h);var bounds=Bounds(h);
            before?.Invoke();RequireScrollLease(token);BrowserFocus(h,token);RequireFocus(h);
            var idle=Measure();
            AutomationElement owner;Point point;
            try{(owner,point)=PlaceOwner(h,wish.Part,bounds,token);}catch(NoScrollPatternException){return null;}
            var scroll=(ScrollPattern)owner.GetCurrentPattern(ScrollPattern.Pattern);
            var page=ScrollPage(h,owner,token);string key=string.Join(".",owner.GetRuntimeId());
            double start=AxisPosition(scroll,false);
            if(!double.IsFinite(start) || start is <0 or >100)return null;
            double to=wish.To switch{"top"=>0,"bottom"=>100,"middle"=>50,_=>-1};
            if(to<0){
                if(placeLeft is not {} left || left.Window!=h || left.Owner!=key || !SameScrollPage(left.Page,page) || Environment.TickCount64-left.When>1_800_000)
                    return "I don\u2019t know where you were on this page. I only remember the place before I scrolled.";
                to=left.Position;
            }
            if(Math.Abs(start-to)<.05)return wish.To switch{"top"=>"It\u2019s already at the top.","bottom"=>"It\u2019s already at the end.",_=>"It\u2019s already there."};
            void Guard(bool dispatched){
                if(!dispatched)before?.Invoke();
                RequireScrollLease(token);
                if(bounds!=Bounds(h))throw Error("The window moved. I stopped scrolling.");
                GuardLinkInput(idle,bounds,true,dispatched);
            }
            AnnounceIndependent(point,token);
            RequireScrollTarget(h,point,owner,page,bounds,token);
            var (now,size)=MoveTo(scroll,to,token,Guard);
            RequireScrollTarget(h,point,owner,page,bounds,token);
            if(!double.IsFinite(now) || now==start)throw Error("I tried to scroll, but nothing moved.");
            lock(scrollLeaseLock)lastScroll=new(h,pid,bounds,key,page,now<start,false,false,false,now,size,Environment.TickCount64,wish.Part==""?null:point);
            placeLeft=new(h,key,page,start,Environment.TickCount64);
            return PlaceSaid(wish.To,now,start);
        }finally{EndScroll();}
    }
    /// <summary>Only what the position shows. A page that loads more at its end isn\u2019t at its end any longer.</summary>
    internal static string PlaceSaid(string to,double now,double start)=>to switch{
        "top"=>now<.5?"At the top.":"I scrolled up, but it stopped before the top.",
        "bottom"=>now>99.5?"At the end.":"I scrolled to the end, and the page loaded more below it.",
        "middle"=>"About halfway.",
        _=>"Back where you were."};

    /// <summary>The names of what stands on the page, in view or not. It only reads. Null when it takes too long or can\u2019t be read.</summary>
    internal static async Task<PlaceView?> ReadPlaces(nint h,CancellationToken token)
    {
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);end.CancelAfter(PlaceReadMs);
        try{return await Task.Run(()=>Places(h,end.Token),end.Token).WaitAsync(end.Token);}
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return null;}
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException && e is not InputTakeoverException){return null;}
    }
    static PlaceView? Places(nint h,CancellationToken token)
    {
        Check(h);
        bool browser=Browser(h),web=browser || PageApp(h);
        var root=browser?FirstPage(h,token,ReadingPage):web?VisiblePage(AutomationElement.FromHandle(h))??AutomationElement.FromHandle(h):AutomationElement.FromHandle(h);
        ControlType[] kinds=[ControlType.Text,ControlType.Header,ControlType.HeaderItem,ControlType.Table,ControlType.DataGrid,ControlType.Image,ControlType.Hyperlink,ControlType.Button,ControlType.ListItem,ControlType.TreeItem,ControlType.DataItem,ControlType.Group];
        var wanted=new AndCondition(new PropertyCondition(AutomationElement.IsPasswordProperty,false),new NotCondition(new PropertyCondition(AutomationElement.NameProperty,"")),
            new OrCondition(kinds.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray()));
        var facts=new CacheRequest();
        foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsOffscreenProperty,AutomationElement.HeadingLevelProperty})facts.Add(p);
        AutomationElementCollection all;
        using(facts.Activate())all=root.FindAll(TreeScope.Descendants,wanted);
        token.ThrowIfCancellationRequested();
        var view=root.Current.BoundingRectangle;var window=Bounds(h);
        double top=Math.Max(view.Top,window.Top),high=Math.Min(view.Bottom,window.Bottom)-top;
        if(!(high>40))return null;
        var spots=new List<PlaceSpot>();var at=new List<AutomationElement>();var heads=new HashSet<string>();
        foreach(AutomationElement a in all){
            token.ThrowIfCancellationRequested();
            if(spots.Count>=MostSpots)break;
            string name=Clean(a.Cached.Name??"",300);
            if(name.Length==0 || Sensitive(name))continue;
            var kind=a.Cached.ControlType;var box=a.Cached.BoundingRectangle;
            string what=PlaceKind(kind.ProgrammaticName.Replace("ControlType.",""),HeadingOf(a.GetCachedPropertyValue(AutomationElement.HeadingLevelProperty,true)));
            // The words inside a heading come once more as plain text.
            if(what=="heading")heads.Add(name);else if(what=="text" && heads.Contains(name))continue;
            spots.Add(new(what,name,box.IsEmpty?double.NaN:box.Top-top,!a.Cached.IsOffscreen && !box.IsEmpty && box.Top>=top-2 && box.Top<top+high));
            at.Add(a);
        }
        return new([..spots],[..at],high,web);
    }
    static bool HeadingOf(object? level)=>level switch{null=>false,AutomationHeadingLevel l=>l!=AutomationHeadingLevel.None,int n=>n is >80050 and <=80059,_=>false};
    internal static string PlaceKind(string kind,bool heading)=>heading || kind=="Header"?"heading":kind switch{"Table" or "DataGrid"=>"table","Image"=>"picture","Hyperlink"=>"link","Button"=>"button","Group"=>"region",_=>"text"};

    static (AutomationElement Owner,ScrollPattern Scroll)? ScrollAround(AutomationElement a,nint h,CancellationToken token)
    {
        var node=TreeWalker.ControlViewWalker.GetParent(a);
        for(int i=0;i<48 && node!=null;i++,node=TreeWalker.ControlViewWalker.GetParent(node)){
            RequireScrollLease(token);
            if(node.TryGetCurrentPattern(ScrollPattern.Pattern,out var p) && AxisScrollable((ScrollPattern)p,false))return (node,(ScrollPattern)p);
            if(node.Current.NativeWindowHandle==h.ToInt64())break;
        }
        return null;
    }
    /// <summary>Brings that place into view, near the top, so that what belongs to it can be read. Says only what it saw afterwards.</summary>
    internal static string BringPlace(nint h,PlaceView view,int index,CancellationToken token,Action? before=null)
    {
        BeginScroll(token);
        try{
            uint pid=Check(h);var bounds=Bounds(h);
            var a=view.At[index];var spot=view.Spots[index];
            before?.Invoke();RequireScrollLease(token);BrowserFocus(h,token);RequireFocus(h);
            var idle=Measure();
            void Guard(bool dispatched){
                if(!dispatched)before?.Invoke();
                RequireScrollLease(token);RequireFocus(h);
                if(bounds!=Bounds(h))throw Error("The window moved. I stopped scrolling.");
                GuardLinkInput(idle,bounds,true,dispatched);
            }
            bool Same()=>Clean(a.Current.Name??"",300)==spot.Text;
            if(!Same())throw Error("The page changed. I stopped scrolling.");
            var around=ScrollAround(a,h,token);
            double start=around is {} o?AxisPosition(o.Scroll,false):0;
            bool In(){var c=a.Current;return !c.IsOffscreen && !c.BoundingRectangle.IsEmpty && c.BoundingRectangle.Top>=bounds.Top-2 && c.BoundingRectangle.Top<bounds.Bottom-20;}
            if(In() && spot.Y>=0 && spot.Y<view.High*.6)return PlaceThere(spot,true);
            if(!In()){
                if(!a.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var item))throw Error("I found it, but this window doesn\u2019t let me scroll to it.");
                // The reads above can take a moment. A click, a key or a spoken stop since then must win.
                Guard(false);
                ((ScrollItemPattern)item).ScrollIntoView();
                var last=System.Windows.Rect.Empty;
                for(int i=0;i<30;i++){
                    if(token.WaitHandle.WaitOne(60))token.ThrowIfCancellationRequested();
                    Guard(true);
                    var now=a.Current.BoundingRectangle;
                    if(In() && now==last)break;
                    last=now;
                }
            }
            // Many programs stop as soon as the first line shows at the lower edge. What was asked for stands below it.
            if(around is {} part && In()){
                var box=part.Owner.Current.BoundingRectangle;double size=AxisSize(part.Scroll,false),at=AxisPosition(part.Scroll,false);
                double to=PlaceNearTop(at,size,a.Current.BoundingRectangle.Top-box.Top,box.Height);
                if(Math.Abs(to-at)>.01)MoveTo(part.Scroll,to,token,Guard);
            }
            Guard(true);
            if(!Same() || !In())throw Error("I tried to scroll there, but I can\u2019t see it now.");
            if(around is {} left){
                var page=ScrollPage(h,left.Owner,token);string key=string.Join(".",left.Owner.GetRuntimeId());double now=AxisPosition(left.Scroll,false);
                placeLeft=new(h,key,page,start,Environment.TickCount64);
                var b=left.Owner.Current.BoundingRectangle;
                lock(scrollLeaseLock)lastScroll=new(h,pid,bounds,key,page,now<start,false,false,false,now,AxisSize(left.Scroll,false),Environment.TickCount64,new Point((int)(b.X+b.Width/2),(int)(b.Y+b.Height/2)));
            }
            return PlaceThere(spot,false);
        }finally{EndScroll();}
    }
    /// <summary>Where to scroll so that something now this far below the upper edge stands near it. It stays put when it is high enough or the size isn\u2019t known.</summary>
    internal static double PlaceNearTop(double at,double size,double below,double high)
    {
        if(!(size is >0 and <100) || !(high>0) || !double.IsFinite(at) || at<0 || below>=0 && below<=high*.4)return at;
        return Math.Clamp(at+(below/high-.12)*size/(100-size)*100,0,100);
    }
    internal static string PlaceThere(PlaceSpot spot,bool already)
    {
        string name=spot.Text.Length>60?spot.Text[..60].TrimEnd()+"\u2026":spot.Text;
        // A link of that name is not the place itself.
        if(spot.Kind is "link" or "button")return $"I only found the {spot.Kind} \u201c{name}\u201d. It\u2019s in view now, and I didn\u2019t press it.";
        return already?$"\u201c{name}\u201d is in view already.":$"Here is \u201c{name}\u201d.";
    }

    /// <summary>Words in a document or a text window of a program. Nothing is selected and the cursor stays. Null when they aren\u2019t there.</summary>
    internal static string? PlaceInText(nint h,string name,CancellationToken token,Action? before=null)
    {
        BeginScroll(token);
        try{
            Check(h);before?.Invoke();RequireScrollLease(token);BrowserFocus(h,token);RequireFocus(h);
            var idle=Measure();var bounds=Bounds(h);
            var papers=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty,true),
                new PropertyCondition(AutomationElement.IsPasswordProperty,false),new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))));
            foreach(var paper in papers.Cast<AutomationElement>().OrderByDescending(p=>p.Current.BoundingRectangle.Height).Take(3)){
                RequireScrollLease(token);
                var words=(TextPattern)paper.GetCurrentPattern(TextPattern.Pattern);
                if(words.DocumentRange.FindText(name,false,true) is not {} found)continue;
                before?.Invoke();GuardLinkInput(idle,bounds,true,false);
                found.ScrollIntoView(true);
                if(token.WaitHandle.WaitOne(200))token.ThrowIfCancellationRequested();
                GuardLinkInput(idle,bounds,true,true);
                return found.GetBoundingRectangles().Length>0?$"Here is \u201c{name}\u201d.":"I tried to scroll there, but I can\u2019t see it now.";
            }
            return null;
        }finally{EndScroll();}
    }
}
